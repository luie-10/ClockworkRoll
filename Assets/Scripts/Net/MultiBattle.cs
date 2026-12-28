using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 멀티 전투의 라운드 맞추기 (BattleManager ↔ NetClient 다리).
///  - 계획을 마치면 commit {battle, round, node=내 자리, cmds, choice=지정한 적}을 보낸다.
///  - 서버가 모두에게 같은 순서로 돌려준 commit을 (전투, 라운드, 자리)마다 처음 것만 모아 둔다 — 내 것도 돌아온 것을 쓴다.
///  - 이번 라운드에 내야 할 자리가 모두 모이면 BattleManager.ApplyCommits.
///  - 라운드를 시작할 때 상태 요약(hash)을 주고받아 다르면 경고한다.
///  - 방장은 끊긴 지 오래된 자리의 commit을 "auto"로 대신 낸다 (모두 그 자리를 자동 배치로 돌린다).
/// </summary>
public class MultiBattle : MonoBehaviour
{
    public static MultiBattle Instance { get; private set; }

    /// <summary>끊긴 자리를 방장이 대신 낼 때까지 기다리는 시간 (초)</summary>
    public const float AutoAfter = 8f;

    /// <summary>멀티 판 안의 전투인가 (BattleManager가 commit을 보내고 기다릴지 정한다)</summary>
    public static bool Running { get { return Instance != null && MultiSession.Active && NetClient.Instance != null && NetClient.Instance.RoomCode != null; } }

    /// <summary>이 판에서 몇 번째 전투 (1부터 — 모두가 같은 순서로 전투에 들어간다)</summary>
    public static int Battle { get; private set; }
    public static int Round { get; private set; }

    private readonly Dictionary<long, Dictionary<int, NetPayload>> commits = new Dictionary<long, Dictionary<int, NetPayload>>();
    private readonly Dictionary<long, Dictionary<int, string>> hashes = new Dictionary<long, Dictionary<int, string>>();
    private readonly Dictionary<int, float> goneSince = new Dictionary<int, float>();   // 자리 → 끊긴 것을 본 때
    private readonly HashSet<long> autoSent = new HashSet<long>();
    private string myHash, myState;
    private bool warned;

    private static long Key(int battle, int round) { return (long)battle * 100000 + round; }
    private static long SeatKey(int battle, int round, int seat) { return Key(battle, round) * 10 + seat; }

    public static MultiBattle Ensure()
    {
        if (Instance != null) return Instance;
        NetClient net = NetClient.Ensure();
        Instance = net.gameObject.AddComponent<MultiBattle>();
        return Instance;
    }

    void OnEnable()
    {
        NetClient net = NetClient.Instance;
        if (net != null) net.Received += OnReceived;
        MultiSession.Began += OnSessionBegan;
    }

    void OnDisable()
    {
        if (NetClient.Instance != null) NetClient.Instance.Received -= OnReceived;
        MultiSession.Began -= OnSessionBegan;
    }

    private void OnSessionBegan()
    {
        Battle = 0;
        Round = 0;
        commits.Clear();
        hashes.Clear();
        autoSent.Clear();
        goneSince.Clear();
    }

    // ─────────────────────────── BattleManager가 부른다 ───────────────────────────

    public static void BattleStarted()
    {
        Ensure();
        Battle++;
        Round = 0;
        Instance.warned = false;
        Debug.Log($"[멀티] {Battle}번째 전투");
    }

    public static void RoundStarted(int round, string hash)
    {
        if (Instance == null) return;
        Round = round;
        Instance.myHash = hash;
        Instance.myState = BattleManager.Instance != null ? BattleManager.Instance.StateText() : "";
        Instance.goneSince.Clear();
        NetClient.Instance.Send(new NetPayload { kind = "hash", battle = Battle, round = round, node = MultiSession.MySeat, text = hash });
        Instance.CompareHashes(Key(Battle, round));
    }

    public static void Commit(int round, NetCmd[] cmds, int focusSlot)
    {
        if (Instance == null) return;
        NetClient.Instance.Send(new NetPayload
        {
            kind = "commit", battle = Battle, round = round, node = MultiSession.MySeat,
            cmds = cmds, choice = focusSlot,
        });
        Instance.TryApply();   // 이미 모두 와 있을 수도 (내 것은 돌아와야 모인다)
    }

    /// <summary>[시계 진행] 자리에 띄울 글자</summary>
    public static string WaitText
    {
        get
        {
            BattleManager bm = BattleManager.Instance;
            if (Instance == null || bm == null) return "기다리는 중…";
            List<int> need = bm.SeatsToCommit();
            Dictionary<int, NetPayload> got;
            Instance.commits.TryGetValue(Key(Battle, Round), out got);
            int have = 0;
            foreach (int s in need) if (got != null && got.ContainsKey(s)) have++;
            return $"기다리는 중 ({have}/{need.Count})";
        }
    }

    public static void ReportDesync(string why)
    {
        if (Instance == null) return;
        Instance.Warn(why);
    }

    // ─────────────────────────── 받기 ───────────────────────────

    private void OnReceived(NetMessage m)
    {
        if (m == null || m.t != "msg" || m.payload == null) return;
        NetPayload p = m.payload;
        if (p.kind == "commit")
        {
            Dictionary<int, NetPayload> dict;
            long key = Key(p.battle, p.round);
            if (!commits.TryGetValue(key, out dict)) commits[key] = dict = new Dictionary<int, NetPayload>();
            if (!dict.ContainsKey(p.node)) dict[p.node] = p;   // (전투, 라운드, 자리)마다 처음 것만 — 모두에게 같은 순서라 같은 것이 남는다
            TryApply();
        }
        else if (p.kind == "hash")
        {
            Dictionary<int, string> dict;
            long key = Key(p.battle, p.round);
            if (!hashes.TryGetValue(key, out dict)) hashes[key] = dict = new Dictionary<int, string>();
            dict[p.node] = p.text;
            CompareHashes(key);
        }
    }

    private void TryApply()
    {
        BattleManager bm = BattleManager.Instance;
        if (bm == null || !bm.WaitingForOthers) return;
        Dictionary<int, NetPayload> got;
        if (!commits.TryGetValue(Key(Battle, Round), out got)) return;
        foreach (int s in bm.SeatsToCommit()) if (!got.ContainsKey(s)) return;
        bm.ApplyCommits(got);
    }

    private void CompareHashes(long key)
    {
        if (key != Key(Battle, Round) || string.IsNullOrEmpty(myHash)) return;
        Dictionary<int, string> dict;
        if (!hashes.TryGetValue(key, out dict)) return;
        foreach (KeyValuePair<int, string> kv in dict)
        {
            if (kv.Key == MultiSession.MySeat || kv.Value == myHash) continue;
            Debug.LogWarning($"[멀티] 상태가 어긋났다 — 전투 {Battle} 라운드 {Round}: 나 {myHash} · 자리 {kv.Key} {kv.Value}\n내 상태: {myState}");
            Warn($"라운드 {Round}에 자리 {kv.Key + 1}과(와) 상태가 다르다");
        }
    }

    private void Warn(string why)
    {
        if (warned) return;   // 전투마다 한 번만 띄운다 (기록은 계속 남는다)
        warned = true;
        if (BattleManager.Instance != null) BattleManager.Instance.Notice($"<color={UITheme.HexEnemy}>⚠ 동기화가 어긋났다: {why}</color>");
        PauseMenu.Toast("다른 플레이어와 전투가 어긋났다. 결과가 서로 다를 수 있다", 5f);   // 전투 기록은 화면에 없다
    }

    // ─────────────────────────── 방장: 끊긴 자리 대신 내기 ───────────────────────────

    void Update()
    {
        BattleManager bm = BattleManager.Instance;
        NetClient net = NetClient.Instance;
        if (bm == null || net == null || !Running || !bm.WaitingForOthers || !net.IsHost) return;

        Dictionary<int, NetPayload> got;
        commits.TryGetValue(Key(Battle, Round), out got);
        foreach (int s in bm.SeatsToCommit())
        {
            if (got != null && got.ContainsKey(s)) { goneSince.Remove(s); continue; }
            if (IsConnected(net, s)) { goneSince.Remove(s); continue; }
            float since;
            if (!goneSince.TryGetValue(s, out since)) { goneSince[s] = Time.unscaledTime; continue; }
            if (Time.unscaledTime - since < AutoAfter) continue;
            long sk = SeatKey(Battle, Round, s);
            if (autoSent.Contains(sk)) continue;
            autoSent.Add(sk);
            Debug.Log($"[멀티] 자리 {s}이(가) 끊겨 있다 — 이번 라운드는 자동 배치로 대신 낸다");
            net.Send(new NetPayload { kind = "commit", battle = Battle, round = Round, node = s, text = "auto" });
        }
    }

    private static bool IsConnected(NetClient net, int seat)
    {
        foreach (NetMember m in net.Members) if (m != null && m.seat == seat) return m.connected;
        return false;   // 명단에 없으면 나간 사람
    }
}
