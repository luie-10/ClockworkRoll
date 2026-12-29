using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

/// <summary>
/// 멀티 방 연결 (씬이 바뀌어도 남는다). 서버 없이: 방을 만든 사람의 게임이 곧 방이다 (LocalRoom).
///   NetClient.Ensure().CreateRoom("adventure", lan, (code, err) => …)   방 만들기 (같은 와이파이 = 내 주소 / 인터넷 서버 = Relay 여섯 글자 코드)
///   NetClient.Ensure().Join(code)                                   들어가기 (방장은 자기 방에, 참가자는 Relay로 방장에게)
///   Send(payload) · SetReady · StartGame · Leave
///
/// 연결은 Unity Relay (RelayLink). Unity 서비스에 익명으로 로그인한다 — 플레이어는 계정이 필요 없다.
/// 시험용 직접 연결: 실행 인자 -mpdirect (또는 PlayerPrefs "mp.direct" = 1) → Relay 없이 UDP, 주소는 -mpaddr / "mp.addr" (기본 127.0.0.1).
/// 이벤트는 모두 메인 스레드(Update)에서 불린다.
/// 참가자가 끊기면 같은 id로 다시 붙는다(1 · 2 · 4 · 8초 간격). 방장은 같은 자리를 돌려주고, 시작된 판이면 지난 메시지를 다시 보내 준다(replay).
/// start · msg는 seq로 거른다 — 같은 메시지를 두 번 처리하지 않는다.
/// 방장이 나가면 방이 끝난다 (host_left).
/// 한 컴퓨터에서 여럿을 띄워 시험할 때는 실행 인자 -mpslot 2 처럼 주면 다른 사람으로 들어간다.
/// </summary>
public class NetClient : MonoBehaviour
{
    public enum Link { Idle, Connecting, Online, Reconnecting, Closed }

    private const float PingEvery = 10f, DeadAfter = 40f, ConnectTimeout = 8f, KickDelay = 0.5f;
    private const int RetryFirst = 2, RetryInRoom = 6;
    public const string DirectCode = "LOCAL";

    public static NetClient Instance { get; private set; }

    public static NetClient Ensure()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("NetClient");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NetClient>();
        }
        return Instance;
    }

    /// <summary>지금 방에 들어가 있는가 (연결이 잠깐 끊겨 다시 붙는 중이어도 true)</summary>
    public static bool InRoom { get { return Instance != null && Instance.Status != Link.Idle && Instance.Status != Link.Closed; } }

    /// <summary>Relay 없이 직접 연결 (시험 · 같은 와이파이)</summary>
    public static bool Direct
    {
        get
        {
            if (HasArg("-mpdirect")) return true;
            try { return PlayerPrefs.GetInt("mp.direct", 0) == 1; } catch { return false; }
        }
    }

    /// <summary>방 코드가 주소(같은 와이파이 방)인가: 192.168.0.12 처럼 점으로 나뉜 IPv4</summary>
    public static bool IsAddress(string code)
    {
        if (string.IsNullOrEmpty(code) || code.IndexOf('.') < 0) return false;
        System.Net.IPAddress ip;
        return System.Net.IPAddress.TryParse(code, out ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
    }

    /// <summary>
    /// 이 컴퓨터의 같은 와이파이(내부망) 주소. 켜져 있고 바깥으로 나가는 길(게이트웨이)이 있는 실제 망을 먼저 고른다.
    /// 못 찾으면 null.
    /// </summary>
    public static string LanAddress()
    {
        string best = null;
        int bestScore = -1;
        try
        {
            foreach (System.Net.NetworkInformation.NetworkInterface ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback
                    || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Tunnel) continue;
                System.Net.NetworkInformation.IPInterfaceProperties props = ni.GetIPProperties();
                bool gateway = false;
                foreach (System.Net.NetworkInformation.GatewayIPAddressInformation g in props.GatewayAddresses)
                    if (g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !g.Address.Equals(System.Net.IPAddress.Any)) gateway = true;
                string name = (ni.Name + " " + ni.Description).ToLowerInvariant();
                bool virtualNic = name.Contains("virtual") || name.Contains("vethernet") || name.Contains("vmware") || name.Contains("hyper-v") || name.Contains("wsl") || name.Contains("vpn")
                                  || name.Contains("warp") || name.Contains("cloudflare") || name.Contains("tap-") || name.Contains("wireguard");
                foreach (System.Net.NetworkInformation.UnicastIPAddressInformation u in props.UnicastAddresses)
                {
                    if (u.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    string a = u.Address.ToString();
                    if (a.StartsWith("127.") || a.StartsWith("169.254.")) continue;
                    bool privateNet = a.StartsWith("192.168.") || a.StartsWith("10.") || (a.StartsWith("172.") && IsPrivate172(a));
                    int score = (gateway ? 4 : 0) + (virtualNic ? 0 : 2) + (privateNet ? 1 : 0)
                              + (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211 ? 1 : 0);
                    if (score > bestScore) { bestScore = score; best = a; }
                }
            }
        }
        catch (Exception e) { Debug.Log("[멀티] 내 주소를 찾지 못했다: " + e.Message); }
        return best;
    }

    private static bool IsPrivate172(string a)
    {
        string[] p = a.Split('.');
        int second;
        return p.Length > 1 && int.TryParse(p[1], out second) && second >= 16 && second <= 31;
    }

    /// <summary>지금 방이 같은 와이파이 방(주소로 들어오는 방)인가</summary>
    public bool LanRoom { get { return IsAddress(RoomCode) || RoomCode == DirectCode; } }

    private static string DirectAddress
    {
        get
        {
            string a = Arg("-mpaddr");
            if (string.IsNullOrEmpty(a)) { try { a = PlayerPrefs.GetString("mp.addr", ""); } catch { } }
            return string.IsNullOrEmpty(a) ? "127.0.0.1" : a;
        }
    }

    /// <summary>방에서 나를 가리키는 id (랭킹 id, 실행 인자 -mpslot이 있으면 뒤에 붙인다)</summary>
    public static string MyId
    {
        get
        {
            string slot = Arg("-mpslot");
            return slot != null ? Ranking.PlayerId + "-" + slot : Ranking.PlayerId;
        }
    }

    /// <summary>방에서 견주는 게임 버전 (시험: 개발 빌드의 실행 인자 -mpver로 바꿔 본다)</summary>
    public static string GameVersion
    {
        get
        {
            string test = Debug.isDebugBuild ? Arg("-mpver") : null;
            return test ?? UpdateHistory.Current;
        }
    }

    /// <summary>버전이 달라 거절당했을 때 방장의 버전</summary>
    public string HostVersion { get; private set; }

    // ── 방 상태 (welcome · members로 채운다) ──
    public Link Status { get; private set; }
    public string RoomCode { get; private set; }
    public string Mode { get; private set; }
    public string HostId { get; private set; }
    public int Seat { get; private set; } = -1;
    public NetMember[] Members { get; private set; } = new NetMember[0];
    public bool Started { get; private set; }
    public int Seed { get; private set; }
    public int LastSeq { get; private set; }
    public bool IsHost { get { return !string.IsNullOrEmpty(HostId) && HostId == MyId; } }

    /// <summary>start · msg (순서대로, 한 번씩)</summary>
    public event Action<NetMessage> Received;
    /// <summary>명단 · 방장이 바뀌었다 (welcome · members)</summary>
    public event Action RosterChanged;
    /// <summary>연결 상태가 바뀌었다</summary>
    public event Action StatusChanged;
    /// <summary>들어갈 수 없다 · 방이 끝났다 (full · started · version · no_room · host_left · relay_lost · no_service · net) — 다시 붙지 않는다</summary>
    public event Action<string> Failed;

    // ── 연결 ──
    private RelayLink link;
    private LocalRoom room;                                          // 방장만
    private bool hosting;
    private readonly Queue<string> toRoom = new Queue<string>();     // 방장 → 자기 방 (네트워크를 거치지 않는다)
    private readonly Queue<string> inbox = new Queue<string>();      // 자기 방 → 방장
    private readonly List<string> outbox = new List<string>();       // 참가자: 이어지기 전에 보낸 것 (hello 뒤에 나간다)
    private readonly List<KeyValuePair<int, float>> kicks = new List<KeyValuePair<int, float>>();
    private int generation;          // 옛 연결에서 늦게 온 소식은 버린다
    private bool opening, helloSent;
    private float lastHeard, lastPing, retryAt, openedAt;
    private int retries;

    // ─────────────────────────── 방 만들기 · 들어가기 ───────────────────────────

    /// <summary>방을 만든다 (들어가지는 않는다 — 받은 코드로 Join). 실패하면 code = null, error에 까닭</summary>
    /// <param name="lan">true = 같은 와이파이 방 (이 컴퓨터의 포트를 연다, 코드 = 내 주소) / false = 인터넷 서버 방 (Unity Relay, 여섯 글자 코드)</param>
    public void CreateRoom(string mode, bool lan, Action<string, string> done)
    {
        if (InRoom || hosting) Leave();
        HostRoom(mode, lan || Direct, done);
    }

    private async void HostRoom(string mode, bool lan, Action<string, string> done)
    {
        int gen = ++generation;
        RelayLink l = null;
        string code;
        try
        {
            if (lan)
            {
                l = RelayLink.HostDirect(RelayLink.DirectPort);
                code = LanAddress() ?? DirectCode;   // 망이 없으면 LOCAL (같은 컴퓨터만)
            }
            else
            {
                await EnsureServices();
                Allocation alloc = await RelayService.Instance.CreateAllocationAsync(NetModes.Max(mode) - 1);
                code = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
                l = RelayLink.Host(alloc.ToRelayServerData("dtls"));
            }
        }
        catch (Exception e)
        {
            if (l != null) l.Dispose();
            Debug.Log("[멀티] 방을 만들지 못했다: " + e.GetType().Name + ": " + e.Message);
            if (this != null && gen == generation) done(null, Explain(e, lan));
            return;
        }
        if (this == null || gen != generation) { l.Dispose(); return; }   // 그새 나갔다

        link = l;
        hosting = true;
        room = new LocalRoom(code, mode, MyId, RoomSend, id => kicks.Add(new KeyValuePair<int, float>(id, Time.unscaledTime + KickDelay)));
        l.Received += (id, text) => { if (room != null) room.OnMessage(id, text); };
        l.Disconnected += id => { if (room != null) room.OnDisconnected(id); };
        Debug.Log($"[멀티] 방을 열었다: {code} ({NetModes.Label(mode)}{(lan ? " · 같은 와이파이" : " · 인터넷")})");
        done(code, null);
    }

    private void RoomSend(int conn, string text)
    {
        if (conn == LocalRoom.HostConn) inbox.Enqueue(text);
        else if (link != null) link.Send(conn, text);
    }

    /// <summary>방에 붙는다 (이미 다른 방에 있으면 먼저 나간다)</summary>
    public void Join(string code)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        bool mine = hosting && room != null && code == room.Code;
        if (InRoom && !mine) Leave();
        RoomCode = code;
        Mode = null;
        HostId = null;
        Seat = -1;
        Members = new NetMember[0];
        Started = false;
        Seed = 0;
        LastSeq = 0;
        retries = 0;
        if (mine)
        {
            SetStatus(Link.Connecting);
            toRoom.Enqueue(Hello());
            return;
        }
        Open(Link.Connecting);
    }

    /// <summary>방에서 나간다 (방장이면 방이 끝난다)</summary>
    public void Leave()
    {
        if (hosting && room != null)
        {
            room.Close();
            if (link != null) { link.Tick(); link.Tick(); }   // 끝났다는 소식이 나가게
        }
        CloseLink();
        room = null;
        hosting = false;
        toRoom.Clear();
        inbox.Clear();
        outbox.Clear();
        kicks.Clear();
        RoomCode = null;
        Seat = -1;
        Members = new NetMember[0];
        Started = false;
        SetStatus(Link.Idle);
    }

    // ─────────────────────────── 보내기 ───────────────────────────

    public void SetReady(bool ready)
    {
        Post(ready ? "{\"t\":\"ready\",\"ready\":true}" : "{\"t\":\"ready\",\"ready\":false}");
    }

    /// <summary>방장만: 판을 시작한다 (방이 씨앗을 붙여 모두에게 start를 뿌린다)</summary>
    public void StartGame(NetPayload payload)
    {
        Post(JsonUtility.ToJson(new NetMessage { t = "start", payload = payload }));
    }

    /// <summary>모두에게 (나 포함) — 돌아온 순서가 모두에게 같은 순서다</summary>
    public void Send(NetPayload payload)
    {
        Post(JsonUtility.ToJson(new NetMessage { t = "msg", payload = payload }));
    }

    private void Post(string json)
    {
        if (!InRoom) return;
        if (hosting) { toRoom.Enqueue(json); return; }
        if (link != null && link.Ready && helloSent) link.Send(0, json);
        else outbox.Add(json);   // 끊긴 동안 보낸 것도 다시 붙으면 hello 뒤에 나간다
    }

    private static string Hello()
    {
        return JsonUtility.ToJson(new NetMessage { t = "hello", id = MyId, name = Ranking.PlayerName, ver = GameVersion });
    }

    // ─────────────────────────── 매 프레임 (메인 스레드) ───────────────────────────

    void Update()
    {
        if (link != null) link.Tick();

        if (hosting && room != null)
        {
            while (toRoom.Count > 0) room.OnMessage(LocalRoom.HostConn, toRoom.Dequeue());
            while (inbox.Count > 0) Handle(inbox.Dequeue());
            float t = Time.unscaledTime;
            for (int i = kicks.Count - 1; i >= 0; i--)
            {
                if (kicks[i].Value > t) continue;
                if (link != null) link.Kick(kicks[i].Key);
                kicks.RemoveAt(i);
            }
            // 중계가 끊긴 방에는 아무도 들어올 수 없다. 시작한 판은 방장 혼자서도 이어 가므로 그대로 둔다
            if (!room.Started && link != null && link.Lost)
            {
                hosting = false;
                room = null;
                Fail("relay_lost");
            }
            return;
        }

        float now = Time.unscaledTime;
        if (Status == Link.Online)
        {
            if (now - lastPing > PingEvery) { lastPing = now; Post("{\"t\":\"ping\"}"); }
            if (now - lastHeard > DeadAfter) { Debug.Log("[멀티] 응답이 없어 다시 붙는다"); Dropped(); }
        }
        else if (Status == Link.Reconnecting || Status == Link.Connecting)
        {
            if (link == null && !opening && now >= retryAt) Open(Status);
            else if (link != null && !link.Ready && now - openedAt > ConnectTimeout) { Debug.Log("[멀티] 방장에게 닿지 못했다"); Dropped(); }
        }
    }

    private void Handle(string raw)
    {
        NetMessage m;
        try { m = JsonUtility.FromJson<NetMessage>(raw); }
        catch (Exception e) { Debug.LogWarning("[멀티] 읽지 못한 메시지: " + e.Message); return; }
        if (m == null || string.IsNullOrEmpty(m.t)) return;

        switch (m.t)
        {
            case "welcome":
                Seat = m.seat;
                Mode = m.mode;
                HostId = m.host;
                Members = m.members ?? new NetMember[0];
                Started = m.started;
                retries = 0;
                SetStatus(Link.Online);
                RosterChanged?.Invoke();
                break;
            case "members":
                HostId = m.host;
                Members = m.members ?? new NetMember[0];
                RosterChanged?.Invoke();
                break;
            case "replay":
                NetReplay replay = null;
                try { replay = JsonUtility.FromJson<NetReplay>(raw); } catch (Exception e) { Debug.LogWarning("[멀티] replay: " + e.Message); }
                if (replay != null && replay.log != null)
                    foreach (NetMessage r in replay.log) Deliver(r);
                break;
            case "start":
            case "msg":
                Deliver(m);
                break;
            case "error":
                HostVersion = m.ver;
                Fail(m.code);
                break;
        }
    }

    private void Deliver(NetMessage m)
    {
        if (m == null || m.seq <= LastSeq) return;   // 다시 붙으며 받은 replay와 겹치는 것
        LastSeq = m.seq;
        if (m.t == "start") { Started = true; Seed = m.seed; }
        try { Received?.Invoke(m); }
        catch (Exception e) { Debug.LogException(e); }
    }

    private void Fail(string code)
    {
        Debug.Log("[멀티] 방에서 나왔다: " + (string.IsNullOrEmpty(code) ? "net" : code));
        CloseLink();
        SetStatus(Link.Closed);
        Failed?.Invoke(string.IsNullOrEmpty(code) ? "net" : code);
    }

    private void Dropped()
    {
        CloseLink();
        if (Status == Link.Idle || Status == Link.Closed) return;
        // 처음 붙을 때 안 되면 몇 번만, 방에 있다가 끊긴 것이면 조금 더 — 방장이 곧 방이라 오래 안 닿으면 방이 끝난 것이다
        if (Status == Link.Connecting && retries >= RetryFirst) { Fail("net"); return; }
        if (Status != Link.Connecting && retries >= RetryInRoom) { Fail("host_left"); return; }
        retries++;
        retryAt = Time.unscaledTime + Mathf.Min(8f, Mathf.Pow(2f, retries - 1));
        if (Status != Link.Connecting) SetStatus(Link.Reconnecting);
    }

    private void SetStatus(Link s)
    {
        if (Status == s) return;
        Status = s;
        StatusChanged?.Invoke();
    }

    // ─────────────────────────── 참가자 연결 ───────────────────────────

    private async void Open(Link state)
    {
        CloseLink();
        SetStatus(state);
        int gen = ++generation;
        opening = true;
        RelayLink l = null;
        try
        {
            if (IsAddress(RoomCode)) l = RelayLink.JoinDirect(RoomCode, RelayLink.DirectPort);   // 같은 와이파이 방: 코드가 곧 방장 주소
            else if (Direct || RoomCode == DirectCode) l = RelayLink.JoinDirect(DirectAddress, RelayLink.DirectPort);
            else
            {
                await EnsureServices();
                JoinAllocation join = await RelayService.Instance.JoinAllocationAsync(RoomCode);
                l = RelayLink.Join(join.ToRelayServerData("dtls"));
            }
        }
        catch (RelayServiceException e) when (e.Reason == RelayExceptionReason.JoinCodeNotFound || e.Reason == RelayExceptionReason.AllocationNotFound
                                               || e.Reason == RelayExceptionReason.InvalidRequest || e.Reason == RelayExceptionReason.EntityNotFound)
        {
            opening = false;
            if (l != null) l.Dispose();
            if (this == null || gen != generation) return;
            Debug.Log("[멀티] 방을 찾지 못했다: " + e.Reason);
            Fail(state == Link.Connecting ? "no_room" : "host_left");
            return;
        }
        catch (Exception e)
        {
            opening = false;
            if (l != null) l.Dispose();
            if (this == null || gen != generation) return;
            Debug.Log("[멀티] 붙지 못했다: " + e.GetType().Name + ": " + e.Message);
            if (IsServiceProblem(e)) { Fail("no_service"); return; }
            Dropped();
            return;
        }
        opening = false;
        if (this == null || gen != generation) { l.Dispose(); return; }

        link = l;
        helloSent = false;
        openedAt = Time.unscaledTime;
        l.Connected += _ =>
        {
            if (gen != generation) return;
            lastHeard = lastPing = Time.unscaledTime;
            l.Send(0, Hello());
            helloSent = true;
            foreach (string json in outbox) l.Send(0, json);
            outbox.Clear();
        };
        l.Received += (_, text) =>
        {
            if (gen != generation) return;
            lastHeard = Time.unscaledTime;
            Handle(text);
        };
        l.Disconnected += _ => { if (gen == generation) Dropped(); };
    }

    private void CloseLink()
    {
        generation++;   // 옛 연결이 늦게 보내는 소식은 버린다
        helloSent = false;
        if (link == null) return;
        try { link.Dispose(); } catch { }
        link = null;
    }

    // ─────────────────────────── Unity 서비스 ───────────────────────────

    private static Task servicesTask;

    private static Task EnsureServices()
    {
        if (servicesTask == null || servicesTask.IsFaulted || servicesTask.IsCanceled) servicesTask = InitServices();
        return servicesTask;
    }

    /// <summary>인터넷 방에 쓸 로그인을 미리 해 둔다 (대기실을 열 때). 실패해도 방을 만들 때 다시 한다</summary>
    public static async void WarmUp()
    {
        if (Direct) return;
        float from = Time.realtimeSinceStartup;
        try
        {
            await EnsureServices();
            Debug.Log($"[멀티] 인터넷 방 로그인 {Time.realtimeSinceStartup - from:0.0}초");
        }
        catch (Exception e) { Debug.Log("[멀티] 인터넷 방 로그인을 못 했다: " + e.GetType().Name + ": " + e.Message); }
    }

    private static async Task InitServices()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            InitializationOptions options = new InitializationOptions();
            string slot = Arg("-mpslot");
            if (!string.IsNullOrEmpty(slot)) options.SetProfile("slot" + slot);   // 한 컴퓨터에 여럿: 익명 계정을 나눈다
            await UnityServices.InitializeAsync(options);
        }
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private static bool IsServiceProblem(Exception e)
    {
        if (e is AuthenticationException || e is ServicesInitializationException) return true;
        if (e is RelayServiceException r && (r.Reason == RelayExceptionReason.Unauthorized || r.Reason == RelayExceptionReason.Forbidden || r.Reason == RelayExceptionReason.InactiveProject)) return true;
        string s = e.Message ?? "";
        return s.IndexOf("project", StringComparison.OrdinalIgnoreCase) >= 0 && (s.IndexOf("link", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("cloud", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    /// <summary>방을 만들지 못한 까닭 (대기실에 그대로 띄운다)</summary>
    private static string Explain(Exception e, bool lan)
    {
        if (lan) return "방을 열지 못했다 (이 컴퓨터에서 게임이 이미 방을 열고 있나?)";
        if (IsServiceProblem(e)) return "인터넷 서버를 쓸 수 없다 (게임이 Unity 클라우드에 연결되지 않음). 같은 와이파이로 해 보자";
        if (e is RelayServiceException r && r.Reason == RelayExceptionReason.NoSuitableRelay) return "가까운 중계 서버를 찾지 못했다. 잠시 뒤에 다시";
        if (e is RelayServiceException r2 && r2.Reason == RelayExceptionReason.Conflict) return "방을 너무 자주 만들었다. 잠시 뒤에 다시";
        return "인터넷에 닿지 못했다";
    }

    // ─────────────────────────── 도우미 ───────────────────────────

    private static string Arg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1];
        return null;
    }

    private static bool HasArg(string name)
    {
        return Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;
    }

    void OnDestroy()
    {
        if (Instance == this) { Leave(); Instance = null; }
    }

    void OnApplicationQuit()
    {
        Leave();
    }
}
