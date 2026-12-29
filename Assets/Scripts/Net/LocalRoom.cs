using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// 방장 게임 안에서 도는 멀티 방 (서버 없이). Server/cloudflare/src/room.js 와 같은 규칙:
///   규칙은 모른다 — 들어온 start · msg에 순번(seq)을 붙여 모두에게 같은 순서로 뿌린다 (lockstep).
///   hello → 자리 배정 (같은 id면 같은 자리 · 시작된 방이면 replay) · ready · start(방장만, 씨앗) · msg · ping
/// 다른 점 하나: 방장이 곧 방이라 방장이 나가면 방이 끝난다 (모두에게 error host_left).
///
/// 연결 번호(conn): 방장 자신 = HostConn, 나머지 = RelayLink가 매긴 번호.
/// 보내기는 생성자에 넘긴 send(conn, 글)로 한다 — 방장 자신에게 가는 것은 NetClient가 직접 받는다.
/// </summary>
public sealed class LocalRoom
{
    public const int HostConn = 0;
    private const int MaxMsgBytes = 32 * 1024;
    private const int ReplayChunk = 256 * 1024;
    private const int MaxName = 16;
    private static readonly Regex IdPattern = new Regex(@"^[A-Za-z0-9_.:-]{1,64}$");

    private class Member { public string id, name; public int seat; public bool ready; }

    public string Code { get; private set; }
    public string Mode { get; private set; }
    public bool Started { get; private set; }

    private readonly int max;
    private readonly string hostId;
    private readonly Action<int, string> send;
    private readonly Action<int> kick;
    private readonly List<Member> members = new List<Member>();
    private readonly Dictionary<int, string> connId = new Dictionary<int, string>();   // hello를 마친 연결 → 플레이어 id
    private readonly List<string> log = new List<string>();                          // 시작 뒤 뿌린 start · msg (재접속 replay)
    private int seq, seed;

    public LocalRoom(string code, string mode, string hostId, Action<int, string> send, Action<int> kick)
    {
        Code = code;
        Mode = mode;
        max = NetModes.Max(mode);
        this.hostId = hostId;
        this.send = send;
        this.kick = kick;
    }

    /// <summary>지금 이어져 있는 사람 수</summary>
    public int ConnectedCount { get { return new HashSet<string>(connId.Values).Count; } }

    // ─────────────────────────── 받기 ───────────────────────────

    public void OnMessage(int conn, string text)
    {
        if (string.IsNullOrEmpty(text) || Encoding.UTF8.GetByteCount(text) > MaxMsgBytes) return;
        NetMessage m;
        try { m = JsonUtility.FromJson<NetMessage>(text); } catch { return; }
        if (m == null || string.IsNullOrEmpty(m.t)) return;

        if (m.t == "ping") { send(conn, "{\"t\":\"pong\"}"); return; }
        if (m.t == "hello") { if (!connId.ContainsKey(conn)) Hello(conn, m); return; }
        if (!connId.TryGetValue(conn, out string id)) return;   // hello 전에는 ping만
        Member me = members.Find(x => x.id == id);
        if (me == null) return;

        switch (m.t)
        {
            case "ready":
                me.ready = m.ready;
                SendMembers();
                break;
            case "start":
                if (Started || id != hostId) return;
                Started = true;
                seed = RandomSeed();
                seq++;
                Broadcast(Record(new NetMessage { t = "start", seq = seq, seed = seed, payload = m.payload ?? new NetPayload() }));
                break;
            case "msg":
                seq++;
                string out_ = JsonUtility.ToJson(new NetMessage { t = "msg", seq = seq, from = me.seat, payload = m.payload ?? new NetPayload() });
                if (Started) log.Add(out_);
                Broadcast(out_);
                break;
        }
    }

    private string Record(NetMessage m)
    {
        string s = JsonUtility.ToJson(m);
        log.Add(s);
        return s;
    }

    private void Hello(int conn, NetMessage m)
    {
        string id = m.id != null && IdPattern.IsMatch(m.id) ? m.id : null;
        if (id == null) { Reject(conn, "bad_id"); return; }
        // 버전이 다르면 카드와 적의 수치가 달라 첫 라운드부터 어긋난다
        if (conn != HostConn && m.ver != NetClient.GameVersion) { Reject(conn, "version"); return; }
        string name = CleanName(m.name);

        Member member = members.Find(x => x.id == id);
        if (member != null)
        {
            // 재접속 — 같은 자리. 같은 id로 열려 있던 옛 연결은 끊는다
            if (name != null) member.name = name;
            foreach (int old in new List<int>(connId.Keys))
            {
                if (old == conn || connId[old] != id) continue;
                connId.Remove(old);
                if (old != HostConn) kick(old);
            }
        }
        else
        {
            if (Started) { Reject(conn, "started"); return; }
            if (members.Count >= max)
            {
                // 시작 전이면 연결이 끊긴 사람의 자리를 내준다
                HashSet<string> on = new HashSet<string>(connId.Values);
                Member gone = null;
                foreach (Member x in members) if (!on.Contains(x.id) && x.id != hostId && (gone == null || x.seat > gone.seat)) gone = x;
                if (gone == null) { Reject(conn, "full"); return; }
                members.Remove(gone);
            }
            int seat = 0;
            while (members.Exists(x => x.seat == seat)) seat++;
            member = new Member { id = id, name = name ?? $"P{seat + 1}", seat = seat };
            members.Add(member);
        }

        connId[conn] = id;
        send(conn, JsonUtility.ToJson(new NetMessage
        {
            t = "welcome", seat = member.seat, mode = Mode, host = hostId, members = MemberList(), started = Started,
        }));
        if (Started) SendReplay(conn);
        SendMembers();
    }

    /// <summary>연결이 끊겼다 (자리는 남는다 — 같은 id로 다시 붙으면 돌려준다)</summary>
    public void OnDisconnected(int conn)
    {
        if (!connId.Remove(conn)) return;
        SendMembers();
    }

    /// <summary>방장이 방을 닫는다 — 남은 사람에게 알리고 끊는다</summary>
    public void Close()
    {
        string bye = "{\"t\":\"error\",\"code\":\"host_left\"}";
        foreach (int c in connId.Keys) if (c != HostConn) send(c, bye);
        connId.Clear();
    }

    // ─────────────────────────── 보내기 ───────────────────────────

    private NetMember[] MemberList()
    {
        HashSet<string> on = new HashSet<string>(connId.Values);
        List<Member> sorted = new List<Member>(members);
        sorted.Sort((a, b) => a.seat.CompareTo(b.seat));
        NetMember[] list = new NetMember[sorted.Count];
        for (int i = 0; i < sorted.Count; i++)
        {
            Member x = sorted[i];
            list[i] = new NetMember { id = x.id, name = x.name, seat = x.seat, ready = x.ready, connected = on.Contains(x.id) };
        }
        return list;
    }

    private void SendMembers()
    {
        Broadcast(JsonUtility.ToJson(new NetMessage { t = "members", host = hostId, members = MemberList() }));
    }

    private void Broadcast(string text)
    {
        foreach (int c in new List<int>(connId.Keys)) send(c, text);
    }

    /// <summary>시작 뒤 뿌린 모든 메시지 — 아주 길면 여러 통으로 나눈다 (각 통 안의 seq 순서대로 처리하면 된다)</summary>
    private void SendReplay(int conn)
    {
        StringBuilder parts = new StringBuilder();
        int count = 0;
        foreach (string body in log)
        {
            if (count > 0 && parts.Length + body.Length > ReplayChunk) { FlushReplay(conn, parts); count = 0; }
            if (count > 0) parts.Append(',');
            parts.Append(body);
            count++;
        }
        FlushReplay(conn, parts);
    }

    private void FlushReplay(int conn, StringBuilder parts)
    {
        send(conn, "{\"t\":\"replay\",\"log\":[" + parts + "]}");
        parts.Length = 0;
    }

    private void Reject(int conn, string code)
    {
        send(conn, "{\"t\":\"error\",\"code\":\"" + code + "\",\"ver\":\"" + NetClient.GameVersion + "\"}");
        if (conn != HostConn) kick(conn);
    }

    // ─────────────────────────── 도우미 ───────────────────────────

    private static string CleanName(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        StringBuilder b = new StringBuilder();
        foreach (char c in name) if (c >= 0x20 && c != 0x7f && c != '<' && c != '>') b.Append(c);
        string n = b.ToString().Trim();
        if (n.Length > MaxName) n = n.Substring(0, MaxName);
        return n.Length > 0 ? n : null;
    }

    private static int RandomSeed()
    {
        byte[] b = new byte[4];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
        return BitConverter.ToInt32(b, 0);
    }
}
