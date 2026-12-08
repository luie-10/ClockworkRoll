using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 멀티 방 연결 (씬이 바뀌어도 남는다).
///   NetClient.Ensure().CreateRoom("adventure", (code, err) => …)   방 만들기 (HTTP)
///   NetClient.Ensure().Join("ABCD")                                 들어가기 (WebSocket)
///   Send(payload) · SetReady · StartGame · Leave
///
/// 소켓은 뒤의 작업(Task)이 붙들고, 받은 글은 줄(inbox)에 쌓았다가 Update에서 메인 스레드로 꺼낸다 — 이벤트는 모두 메인 스레드에서 불린다.
/// 끊기면 같은 id로 다시 붙는다(1 · 2 · 4 · 8초 간격). 서버는 같은 자리를 돌려주고, 시작된 판이면 지난 메시지를 다시 보내 준다(replay).
/// start · msg는 seq로 거른다 — 같은 메시지를 두 번 처리하지 않는다.
/// 서버 주소: PlayerPrefs "mp.server" (로컬 시험: http://127.0.0.1:8787) → 없으면 랭킹 서버와 같은 곳.
/// 한 컴퓨터에서 빌드를 여러 개 띄워 시험할 때는 실행 인자 -mpslot 2 처럼 주면 다른 사람으로 들어간다.
/// </summary>
public class NetClient : MonoBehaviour
{
    public enum Link { Idle, Connecting, Online, Reconnecting, Closed }

    private const float PingEvery = 20f, DeadAfter = 50f;
    private const int Timeout = 10;
    private const string OpenMark = "\u0000open", CloseMark = "\u0000closed";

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

    public static string ServerBase
    {
        get
        {
            string s = "";
            try { s = PlayerPrefs.GetString("mp.server", ""); } catch { }
            return (string.IsNullOrEmpty(s) ? Ranking.ServerUrl : s).TrimEnd('/');
        }
    }

    /// <summary>방에서 나를 가리키는 id (랭킹 id, 실행 인자 -mpslot이 있으면 뒤에 붙인다)</summary>
    public static string MyId
    {
        get
        {
            string id = Ranking.PlayerId;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-mpslot") return id + "-" + args[i + 1];
            return id;
        }
    }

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
    /// <summary>들어갈 수 없다 (full · started · gone · no_room · net) — 다시 붙지 않는다</summary>
    public event Action<string> Failed;

    // ── 소켓 ──
    private readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
    private readonly ConcurrentQueue<string> outbox = new ConcurrentQueue<string>();
    private readonly SemaphoreSlim outSignal = new SemaphoreSlim(0);
    private CancellationTokenSource cts;
    private int generation;          // 옛 소켓에서 늦게 온 표시는 버린다
    private float lastHeard, lastPing, retryAt;
    private int retries;

    // ─────────────────────────── 방 만들기 · 들어가기 ───────────────────────────

    /// <summary>방을 만든다 (들어가지는 않는다 — 받은 코드로 Join). 실패하면 code = null, error에 까닭</summary>
    public void CreateRoom(string mode, Action<string, string> done)
    {
        StartCoroutine(Http("POST", "/api/room/create", "{\"mode\":\"" + mode + "\"}", (status, info) =>
        {
            if (info != null && !string.IsNullOrEmpty(info.code)) done(info.code, null);
            else done(null, status == 429 ? "방을 너무 자주 만들었다. 잠시 뒤에 다시" : status == 0 ? "서버에 닿지 못했다" : "방을 만들지 못했다");
        }));
    }

    /// <summary>방 정보 (인원 · 모드 · 시작 여부). 없는 방이면 info = null</summary>
    public void RoomInfo(string code, Action<NetRoomInfo, string> done)
    {
        StartCoroutine(Http("GET", "/api/room/" + code, null, (status, info) =>
        {
            if (status == 200 && info != null) done(info, null);
            else done(null, status == 404 ? "그런 방이 없다" : status == 0 ? "서버에 닿지 못했다" : "방을 찾지 못했다");
        }));
    }

    /// <summary>방에 붙는다 (이미 다른 방에 있으면 먼저 나간다)</summary>
    public void Join(string code)
    {
        if (InRoom) Leave();
        RoomCode = code.ToUpperInvariant();
        Mode = null;
        HostId = null;
        Seat = -1;
        Members = new NetMember[0];
        Started = false;
        Seed = 0;
        LastSeq = 0;
        retries = 0;
        Open(Link.Connecting);
    }

    /// <summary>방에서 나간다 (자리는 시작 전이면 다른 사람에게 넘어간다)</summary>
    public void Leave()
    {
        CloseSocket();
        while (outbox.TryDequeue(out _)) { }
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

    /// <summary>방장만: 판을 시작한다 (서버가 씨앗을 붙여 모두에게 start를 뿌린다)</summary>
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
        outbox.Enqueue(json);   // 끊긴 동안 보낸 것도 다시 붙으면 hello 뒤에 나간다
        outSignal.Release();
    }

    // ─────────────────────────── 받기 (메인 스레드) ───────────────────────────

    void Update()
    {
        while (inbox.TryDequeue(out string raw))
        {
            if (raw.StartsWith(OpenMark, StringComparison.Ordinal))
            {
                if (Tag(raw) != generation) continue;
                lastHeard = lastPing = Time.unscaledTime;
                continue;   // hello는 소켓 쪽이 붙자마자 먼저 보냈다 — welcome을 받으면 Online
            }
            if (raw.StartsWith(CloseMark, StringComparison.Ordinal))
            {
                if (Tag(raw) != generation) continue;
                Dropped();
                continue;
            }
            lastHeard = Time.unscaledTime;
            Handle(raw);
        }

        float now = Time.unscaledTime;
        if (Status == Link.Online)
        {
            if (now - lastPing > PingEvery) { lastPing = now; Post("{\"t\":\"ping\"}"); }
            if (now - lastHeard > DeadAfter) { Debug.Log("[멀티] 응답이 없어 다시 붙는다"); Dropped(); }
        }
        else if ((Status == Link.Reconnecting || Status == Link.Connecting) && cts == null && now >= retryAt)
        {
            Open(Status);
        }
    }

    private static int Tag(string mark)
    {
        int i = mark.IndexOf(':');
        return i >= 0 && int.TryParse(mark.Substring(i + 1), out int g) ? g : -1;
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
        CloseSocket();
        SetStatus(Link.Closed);
        Failed?.Invoke(string.IsNullOrEmpty(code) ? "net" : code);
    }

    private void Dropped()
    {
        CloseSocket();
        if (Status == Link.Idle || Status == Link.Closed) return;
        // 처음 붙을 때부터 안 되면 몇 번만, 방에 있다가 끊긴 것이면 계속 다시 붙는다
        if (Status == Link.Connecting && retries >= 2) { Fail("net"); return; }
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

    // ─────────────────────────── 소켓 (뒤의 작업) ───────────────────────────

    private void Open(Link state)
    {
        CloseSocket();
        SetStatus(state);
        int gen = ++generation;
        cts = new CancellationTokenSource();
        string url = ServerBase.Replace("https://", "wss://").Replace("http://", "ws://") + "/api/room/" + RoomCode + "/ws";
        string hello = JsonUtility.ToJson(new NetMessage { t = "hello", id = MyId, name = Ranking.PlayerName });
        CancellationToken token = cts.Token;
        Task.Run(() => SocketLoop(url, hello, gen, token));
    }

    private void CloseSocket()
    {
        if (cts == null) return;
        try { cts.Cancel(); } catch { }
        cts = null;
        generation++;   // 옛 소켓이 늦게 보내는 open · closed 표시는 버린다
    }

    private async Task SocketLoop(string url, string hello, int gen, CancellationToken token)
    {
        string why = "";
        using (ClientWebSocket ws = new ClientWebSocket())
        {
            try
            {
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                using (CancellationTokenSource connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    connectTimeout.CancelAfter(TimeSpan.FromSeconds(Timeout));
                    await ws.ConnectAsync(new Uri(url), connectTimeout.Token).ConfigureAwait(false);
                }
                await SendText(ws, hello, token).ConfigureAwait(false);
                inbox.Enqueue(OpenMark + ":" + gen);

                Task sender = SendLoop(ws, token);
                byte[] buffer = new byte[16 * 1024];
                using (MemoryStream message = new MemoryStream())
                {
                    while (!token.IsCancellationRequested && ws.State == WebSocketState.Open)
                    {
                        WebSocketReceiveResult r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                        if (r.MessageType == WebSocketMessageType.Close) { why = "closed " + ws.CloseStatus + " " + ws.CloseStatusDescription; break; }
                        message.Write(buffer, 0, r.Count);
                        if (!r.EndOfMessage) continue;
                        if (r.MessageType == WebSocketMessageType.Text)
                            inbox.Enqueue(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
                        message.SetLength(0);
                    }
                }
                try { await sender.ConfigureAwait(false); } catch { }
            }
            catch (OperationCanceledException) { why = "cancelled"; }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }

            if (ws.State == WebSocketState.Open)
            {
                try
                {
                    using (CancellationTokenSource bye = new CancellationTokenSource(1000))
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", bye.Token).ConfigureAwait(false);
                }
                catch { }
            }
        }
        if (why != "cancelled") Debug.Log("[멀티] 연결이 끊겼다: " + why);
        inbox.Enqueue(CloseMark + ":" + gen);
    }

    private async Task SendLoop(ClientWebSocket ws, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                await outSignal.WaitAsync(token).ConfigureAwait(false);
                // 줄에 남은 것은 꺼내지 않고 들여다본 뒤 보낸 다음에 뺀다 — 보내다 끊기면 다음 연결이 이어서 보낸다
                while (outbox.TryPeek(out string json))
                {
                    await SendText(ws, json, token).ConfigureAwait(false);
                    outbox.TryDequeue(out _);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Debug.Log("[멀티] 보내지 못했다: " + e.Message); }
    }

    private static Task SendText(ClientWebSocket ws, string text, CancellationToken token)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        return ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
    }

    // ─────────────────────────── HTTP ───────────────────────────

    private IEnumerator Http(string method, string path, string body, Action<int, NetRoomInfo> done)
    {
        using (UnityWebRequest req = new UnityWebRequest(ServerBase + path, method))
        {
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = Timeout;
            yield return req.SendWebRequest();

            int status = req.result == UnityWebRequest.Result.ConnectionError ? 0 : (int)req.responseCode;
            NetRoomInfo info = null;
            string text = req.downloadHandler != null ? req.downloadHandler.text : null;
            if (!string.IsNullOrEmpty(text))
            {
                try { info = JsonUtility.FromJson<NetRoomInfo>(text); } catch { }
            }
            if (status < 200 || status >= 300)
            {
                Debug.Log($"[멀티] {method} {path}: {status} {req.error} {text}");
                info = null;
            }
            done(status, info);
        }
    }

    void OnDestroy()
    {
        CloseSocket();
        if (Instance == this) Instance = null;
    }

    void OnApplicationQuit()
    {
        CloseSocket();
    }
}
