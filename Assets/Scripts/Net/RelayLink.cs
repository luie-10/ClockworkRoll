using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

/// <summary>
/// 멀티 연결 한 겹 (Unity Transport). 방장은 여러 사람을 받고(Listen), 참가자는 방장 하나에 붙는다(Connect).
///   Relay: Unity가 중계해 준다 (포트를 열 필요 없음) — RelayServerData를 넣어 만든다.
///   직접 연결(시험용): 일반 UDP — 같은 컴퓨터(127.0.0.1)나 같은 와이파이에서.
///
/// 주고받는 것은 UTF-8 글 한 통씩. 한 패킷(약 1KB)보다 긴 글은 잘게 나눠 보내고 받는 쪽에서 붙인다
/// (각 조각 맨 앞 1바이트: 1 = 아직 더 있다, 0 = 마지막). 순서 보장 파이프라인이라 조각은 차례대로 온다.
/// 보낼 줄이 가득 차면 남겨 두었다가 다음 Tick에 이어서 보낸다.
/// 모든 이벤트는 Tick()을 부른 쪽(메인 스레드)에서 난다.
/// </summary>
public sealed class RelayLink : IDisposable
{
    public const ushort DirectPort = 7777;
    private const int Chunk = 1000;          // 조각 하나의 글 바이트 (헤더를 빼고도 한 패킷에 들어가게)
    private const int Window = 128;          // 확인 없이 날아가 있을 수 있는 조각 수 (긴 replay도 빨리 가게)

    public bool IsServer { get; private set; }
    /// <summary>참가자: 방장과 이어졌다 / 방장: 받을 준비가 됐다</summary>
    public bool Ready { get; private set; }

    /// <summary>Relay가 내 자리를 거두었다 (인터넷이 오래 끊겼다) — 이 연결로는 더 받을 수 없다</summary>
    public bool Lost { get { return !disposed && driver.IsCreated && driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid; } }

    public event Action<int> Connected;
    public event Action<int> Disconnected;
    public event Action<int, string> Received;

    private NetworkDriver driver;
    private NetworkPipeline pipe;
    private readonly Dictionary<int, NetworkConnection> conns = new Dictionary<int, NetworkConnection>();
    private readonly Dictionary<int, Queue<byte[]>> outgoing = new Dictionary<int, Queue<byte[]>>();
    private readonly Dictionary<int, List<byte>> incoming = new Dictionary<int, List<byte>>();
    private int nextId = 1;
    private bool disposed;

    private RelayLink() { }

    // ─────────────────────────── 만들기 ───────────────────────────

    /// <summary>방장: Relay 할당으로 받을 준비를 한다</summary>
    public static RelayLink Host(RelayServerData relay)
    {
        NetworkSettings settings = new NetworkSettings(Allocator.Temp);
        settings.WithRelayParameters(ref relay);
        return Listen(settings, NetworkEndpoint.AnyIpv4);
    }

    /// <summary>방장 (직접 연결): 이 컴퓨터의 포트를 연다</summary>
    public static RelayLink HostDirect(ushort port)
    {
        return Listen(new NetworkSettings(Allocator.Temp), NetworkEndpoint.AnyIpv4.WithPort(port));
    }

    /// <summary>참가자: Relay로 방장에게 붙는다</summary>
    public static RelayLink Join(RelayServerData relay)
    {
        NetworkSettings settings = new NetworkSettings(Allocator.Temp);
        settings.WithRelayParameters(ref relay);
        return Connect(settings, relay.Endpoint);
    }

    /// <summary>참가자 (직접 연결): 주소 · 포트로 붙는다</summary>
    public static RelayLink JoinDirect(string address, ushort port)
    {
        if (!NetworkEndpoint.TryParse(address, port, out NetworkEndpoint ep)) ep = NetworkEndpoint.LoopbackIpv4.WithPort(port);
        return Connect(new NetworkSettings(Allocator.Temp), ep);
    }

    private static RelayLink Listen(NetworkSettings settings, NetworkEndpoint bindAt)
    {
        RelayLink l = new RelayLink { IsServer = true };
        l.Create(settings);
        if (l.driver.Bind(bindAt) != 0) { l.Dispose(); throw new Exception("포트를 열지 못했다 (" + bindAt.Port + ")"); }
        if (l.driver.Listen() != 0) { l.Dispose(); throw new Exception("받을 준비를 하지 못했다"); }
        l.Ready = true;
        return l;
    }

    private static RelayLink Connect(NetworkSettings settings, NetworkEndpoint to)
    {
        RelayLink l = new RelayLink { IsServer = false };
        l.Create(settings);
        if (l.driver.Bind(NetworkEndpoint.AnyIpv4) != 0) { l.Dispose(); throw new Exception("연결을 준비하지 못했다"); }
        NetworkConnection c = l.driver.Connect(to);
        l.Add(c);
        return l;
    }

    private void Create(NetworkSettings settings)
    {
        settings.WithReliableStageParameters(windowSize: Window);
        driver = NetworkDriver.Create(settings);
        pipe = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
    }

    private int Add(NetworkConnection c)
    {
        int id = nextId++;
        conns[id] = c;
        outgoing[id] = new Queue<byte[]>();
        incoming[id] = new List<byte>();
        return id;
    }

    private void Remove(int id)
    {
        conns.Remove(id);
        outgoing.Remove(id);
        incoming.Remove(id);
    }

    // ─────────────────────────── 보내기 ───────────────────────────

    /// <summary>conn에게 글 한 통 (참가자는 conn = 아무 값, 방장에게 간다)</summary>
    public void Send(int conn, string text)
    {
        if (disposed) return;
        if (!IsServer) conn = FirstId();
        if (!outgoing.TryGetValue(conn, out Queue<byte[]> q)) return;

        byte[] all = Encoding.UTF8.GetBytes(text ?? "");
        int at = 0;
        do
        {
            int n = Math.Min(Chunk, all.Length - at);
            byte[] part = new byte[n + 1];
            part[0] = (byte)(at + n < all.Length ? 1 : 0);
            Buffer.BlockCopy(all, at, part, 1, n);
            q.Enqueue(part);
            at += n;
        } while (at < all.Length);
        Flush(conn);
    }

    /// <summary>conn을 끊는다 (보낼 줄에 남은 것은 버린다)</summary>
    public void Kick(int conn)
    {
        if (disposed || !conns.TryGetValue(conn, out NetworkConnection c)) return;
        driver.Disconnect(c);
        Remove(conn);
    }

    private int FirstId()
    {
        foreach (int id in conns.Keys) return id;
        return -1;
    }

    private void Flush(int id)
    {
        if (!conns.TryGetValue(id, out NetworkConnection c)) return;
        if (driver.GetConnectionState(c) != NetworkConnection.State.Connected) return;   // 이어지면 Tick에서 보낸다
        Queue<byte[]> q = outgoing[id];
        while (q.Count > 0)
        {
            byte[] part = q.Peek();
            if (driver.BeginSend(pipe, c, out DataStreamWriter w) != 0) return;   // 줄이 가득 찼다 — 다음에
            for (int i = 0; i < part.Length; i++) w.WriteByte(part[i]);
            if (driver.EndSend(w) < 0) return;
            q.Dequeue();
        }
    }

    // ─────────────────────────── 매 프레임 ───────────────────────────

    public void Tick()
    {
        if (disposed || !driver.IsCreated) return;
        driver.ScheduleUpdate().Complete();

        if (IsServer)
        {
            NetworkConnection c;
            while ((c = driver.Accept()) != default)
            {
                int id = Add(c);
                Connected?.Invoke(id);
            }
        }

        // 이벤트를 꺼내는 동안 사전이 바뀔 수 있어(끊김 · 콜백 안의 Kick) 목록을 먼저 떠 둔다
        List<int> ids = new List<int>(conns.Keys);
        foreach (int id in ids)
        {
            if (!conns.TryGetValue(id, out NetworkConnection c)) continue;
            NetworkEvent.Type e;
            while (conns.ContainsKey(id) && (e = driver.PopEventForConnection(c, out DataStreamReader r)) != NetworkEvent.Type.Empty)
            {
                switch (e)
                {
                    case NetworkEvent.Type.Connect:
                        Ready = true;
                        Connected?.Invoke(id);
                        break;
                    case NetworkEvent.Type.Data:
                        Read(id, ref r);
                        break;
                    case NetworkEvent.Type.Disconnect:
                        Remove(id);
                        if (!IsServer) Ready = false;
                        Disconnected?.Invoke(id);
                        break;
                }
            }
            if (conns.ContainsKey(id)) Flush(id);
        }
    }

    private void Read(int id, ref DataStreamReader r)
    {
        if (r.Length < 1) return;
        bool more = r.ReadByte() == 1;
        List<byte> buf = incoming[id];
        for (int i = 1; i < r.Length; i++) buf.Add(r.ReadByte());
        if (more) return;
        string text = Encoding.UTF8.GetString(buf.ToArray());
        buf.Clear();
        try { Received?.Invoke(id, text); }
        catch (Exception ex) { Debug.LogException(ex); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (driver.IsCreated)
        {
            foreach (NetworkConnection c in conns.Values) driver.Disconnect(c);
            driver.ScheduleUpdate().Complete();   // 끊는다는 소식이 나가게 한 번 더 돌린다
            driver.Dispose();
        }
        conns.Clear();
        outgoing.Clear();
        incoming.Clear();
        Ready = false;
    }
}
