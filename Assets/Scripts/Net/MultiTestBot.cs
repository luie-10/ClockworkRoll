using UnityEngine;

/// <summary>
/// 멀티 시험용 자동 조종 (빌드를 둘째 · 셋째 플레이어로 띄울 때). 명령줄로만 켠다:
///   -mpjoin CODE   시작 화면이 뜨면 그 방에 들어가 준비한다
///   -mpstart N     방장이면 N명이 모두 준비됐을 때 시작한다
///   -mpfast        전투 연출을 끄고 시계를 빨리 돌린다 (시험을 빨리)
///   -mpauto        판이 시작되면 알아서 논다: 자동 배치 → 시계 진행 · 지도 첫 칸 · 보상 첫 장 · 대전 다시 하기 한 번
///   -mphost MODE   시작 화면이 뜨면 그 모드(adventure · duel)의 방을 만든다 (방장)
///   -mpdirect      Relay 없이 직접 연결 (같은 컴퓨터 127.0.0.1 · 다른 주소는 -mpaddr IP) — 직접 연결 방 코드는 LOCAL
///   -mpver X       게임 버전을 속인다 (버전이 다른 사람을 돌려보내는지 시험)
///   -mpslot N      같은 컴퓨터에서 여럿을 띄울 때 플레이어 id를 나눈다 (NetClient.MyId)
/// </summary>
public class MultiTestBot : MonoBehaviour
{
    public static bool Auto, Fast;
    /// <summary>시험 봇이 이 게임을 조종하고 있다</summary>
    public static bool Running { get; set; }
    private string joinCode, hostMode;
    private int startAt;
    private float timer;
    private bool joined, readied;
    private float retryIn = 5f;
    private static int rematches;

#if UNITY_EDITOR || DEVELOPMENT_BUILD   // 시험용 조종은 출시 빌드에서 켜지지 않는다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string code = Arg("-mpjoin");
        string host = Arg("-mphost");
        bool auto = HasArg("-mpauto");
        if (code == null && host == null && !auto) return;
        GameObject go = new GameObject("MultiTestBot");
        DontDestroyOnLoad(go);
        MultiTestBot bot = go.AddComponent<MultiTestBot>();
        bot.joinCode = code;
        Running = true;
        bot.hostMode = host;
        int n;
        bot.startAt = int.TryParse(Arg("-mpstart"), out n) ? n : 0;
        Auto = auto;
        Fast = HasArg("-mpfast");
        if (auto) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = 20; TutorialCoach.Suppressed = true; }   // 한 컴퓨터에 여럿 띄워도 버티게
        Debug.Log($"[시험 봇] 방 {code ?? "-"} · 자동 {auto} · 방장 {host ?? "-"} · {(NetClient.Direct ? "직접 연결" : "Relay")}");
    }
#endif

    private static string Arg(string name)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }

    private static bool HasArg(string name) { return System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0; }

    void Update()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 0.5f;

        if (!joined && joinCode != null && TitleScreen.IsOpen)
        {
            joined = true;
            MultiLobby.JoinCode(joinCode);
            return;
        }
        if (!joined && hostMode != null && TitleScreen.IsOpen)
        {
            joined = true;
            MultiLobby.HostCode(hostMode);
            return;
        }
        // 들어가다 실패했으면 (느린 컴퓨터에서 시간 초과 등) 잠시 뒤 다시
        if (joined && !MultiSession.Active && !NetClient.InRoom)
        {
            if (MultiLobby.Busy) return;   // 인터넷 방은 만드는 데 몇 초 걸린다
            retryIn -= 0.5f;
            if (retryIn <= 0f) { joined = false; readied = false; retryIn = 5f; Debug.Log("[시험 봇] 다시 들어간다"); }
            return;
        }
        if (joined && !readied && NetClient.Instance != null && NetClient.Instance.Status == NetClient.Link.Online && NetClient.Instance.Seat >= 0)
        {
            readied = true;
            MultiLobby.ReadyUp();
            return;
        }
        if (startAt > 0 && readied && !MultiSession.Active) { MultiLobby.StartIfReady(startAt); return; }
        if (!Auto) return;

        if (Fast && BattleManager.Instance != null && BattleManager.Instance.clashFx)
        {
            BattleManager fast = BattleManager.Instance;
            fast.clashFx = false;
            fast.hourTickTime = 0.05f;
            fast.busyHourTime = 0.1f;
            fast.emptyHourTime = 0.05f;
        }

        if (VictoryScreen.IsOpen) { VictoryScreen.AutoPick(); return; }
        if (DuelResult.IsOpen) { if (rematches < 1) { rematches++; DuelResult.AutoRematch(); } return; }   // 대전: 한 번만 다시 하기 (그 길을 시험)
        if (RouteScreen.IsOpen) RouteScreen.AutoPick();

        BattleManager bm = BattleManager.Instance;
        if (bm != null && bm.Phase == BattleManager.BattlePhase.PlayerTurn && !bm.IsBusy && !bm.WaitingForOthers)
        {
            bm.AutoPlace();
            bm.EndPlayerTurn();
            timer = 1f;
        }
    }
}
