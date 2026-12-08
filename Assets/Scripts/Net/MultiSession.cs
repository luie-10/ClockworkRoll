using System;

/// <summary>
/// 시작된 멀티 판 하나의 정보 (모두가 같은 값을 갖는다): 모드 · 씨앗 · 자리마다 고른 것 · 내 자리.
/// 대기실(MultiLobby)이 서버의 start를 받아 채우고, 판을 여는 쪽(모험 · 대전)이 Began을 듣는다.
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
    }
}
