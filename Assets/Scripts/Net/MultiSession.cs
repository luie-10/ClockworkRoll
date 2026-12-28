using System;
using System.Collections.Generic;

/// <summary>
/// 시작된 멀티 판 하나의 정보 (모두가 같은 값을 갖는다): 모드 · 씨앗 · 자리마다 고른 것 · 내 자리.
/// 대기실(MultiLobby)이 서버의 start를 받아 채우고, 판을 여는 쪽(모험 · 대전)이 Began을 듣는다.
/// 판이 도는 동안 누가 끊기거나 돌아오면, 방장이 나가 방이 끝나면 남은 사람 모두에게 화면 위쪽 알림으로 알린다
/// (대기실은 자기 목록에 따로 보여 준다).
/// </summary>
public static class MultiSession
{
    public static bool Active { get; private set; }
    public static string Mode { get; private set; }
    public static int Seed { get; private set; }
    public static int MySeat { get; private set; }
    public static NetPick[] Picks { get; private set; } = new NetPick[0];

    /// <summary>판이 시작됐다 (메인 스레드)</summary>
    public static event Action Began;

    public static int PlayerCount { get { return Picks.Length; } }
    public static bool IsDuel { get { return Active && Mode == NetModes.Duel; } }
    public static bool IsAdventure { get { return Active && Mode == NetModes.Adventure; } }

    public static NetPick PickOf(int seat)
    {
        foreach (NetPick p in Picks) if (p.seat == seat) return p;
        return null;
    }

    public static void Begin(NetMessage start, int mySeat)
    {
        Active = true;
        Mode = start.payload != null && !string.IsNullOrEmpty(start.payload.mode) ? start.payload.mode : NetClient.Instance.Mode;
        Seed = start.seed;
        MySeat = mySeat;
        Picks = start.payload != null && start.payload.picks != null ? start.payload.picks : new NetPick[0];
        Array.Sort(Picks, (a, b) => a.seat.CompareTo(b.seat));
        Watch(true);
        MultiBattle.Ensure();   // 전투의 라운드 맞추기 (Began보다 먼저 — 전투 번호를 0으로)
        UnityEngine.Debug.Log($"[멀티] 판 시작 — {NetModes.Label(Mode)} · {Picks.Length}명 · 내 자리 {mySeat} · 씨앗 {Seed}");
        CoopRun.Reset();        // 모험: 공용 난수 · 칸 순번을 처음부터
        DuelRun.Reset();        // 대전: 판 번호 · 전적 · 다시 하기를 처음부터
        Began?.Invoke();
    }

    public static void End()
    {
        Active = false;
        Picks = new NetPick[0];
        Watch(false);
    }

    // ─────────────────────────── 끊김 알림 ───────────────────────────

    private const float NoticeSeconds = 4f;
    private static bool watching;
    private static NetClient.Link lastLink;
    private static readonly Dictionary<string, bool> wasOnline = new Dictionary<string, bool>();

    private static void Watch(bool on)
    {
        NetClient net = NetClient.Instance;
        if (net == null || on == watching) return;
        watching = on;
        wasOnline.Clear();
        if (on)
        {
            foreach (NetMember m in net.Members) if (m != null) wasOnline[m.id] = m.connected;
            lastLink = net.Status;
            net.RosterChanged += OnRoster;
            net.StatusChanged += OnStatus;
            net.Failed += OnFailed;
        }
        else
        {
            net.RosterChanged -= OnRoster;
            net.StatusChanged -= OnStatus;
            net.Failed -= OnFailed;
        }
    }

    /// <summary>명단이 바뀌었다: 나 말고 누가 끊겼거나 돌아왔으면 알린다</summary>
    private static void OnRoster()
    {
        NetClient net = NetClient.Instance;
        if (!Active || net == null) return;
        foreach (NetMember m in net.Members)
        {
            if (m == null) continue;
            bool before = wasOnline.TryGetValue(m.id, out bool b) ? b : m.connected;
            wasOnline[m.id] = m.connected;
            if (m.seat == net.Seat || before == m.connected) continue;
            Notice(m.connected ? $"{m.name}의 연결이 돌아왔다" : $"{m.name}의 연결이 끊겼다");
        }
    }

    /// <summary>내 연결: 방장에게서 끊겨 다시 잇는 중 · 다시 이어짐 (방장 자신은 끊기지 않는다)</summary>
    private static void OnStatus()
    {
        NetClient net = NetClient.Instance;
        if (!Active || net == null) return;
        NetClient.Link now = net.Status;
        if (now == lastLink) return;
        if (now == NetClient.Link.Reconnecting) Notice("방장과의 연결이 끊겼다. 다시 잇는 중");
        else if (now == NetClient.Link.Online && lastLink == NetClient.Link.Reconnecting) Notice("방장과 다시 이어졌다");
        lastLink = now;
    }

    /// <summary>방이 끝났다 (방장이 나갔다 · 방장에게 닿지 못한다)</summary>
    private static void OnFailed(string code)
    {
        if (!Active) return;
        string text = code == "host_left" ? "방장의 연결이 끊겼다. 방이 닫혔다" : "방장에게 닿지 못해 연결이 끊겼다";
        Notice(text);
        // 방이 없으면 다음 라운드는 오지 않는다. 알림만 띄우면 '기다리는 중'에 갇히므로 나갈 길을 내민다
        ConfirmBox.Open("연결이 끊겼다", text + ".", "시작 화면으로",
                        () => { if (GameManager.Instance != null) GameManager.Instance.QuitToTitle(); }, false, null);
    }

    private static void Notice(string text)
    {
        UnityEngine.Debug.Log("[멀티] " + text);
        PauseMenu.Toast(text, NoticeSeconds);
    }
}
