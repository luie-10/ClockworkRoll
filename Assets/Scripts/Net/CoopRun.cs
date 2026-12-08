using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>모험(협동)에서 한 사람이 들고 있는 것 — 지도 칸마다 모두에게 알린다 (다음 전투에서 그 사람의 자리를 세운다)</summary>
[Serializable]
public class CoopState
{
    public string name;
    public string character;
    public int hp, maxHp, maxKi;
    public List<SavedCard> deck = new List<SavedCard>();
    public List<string> items = new List<string>();
}

/// <summary>
/// 멀티 모험 (협동, 최대 3명): 무한 모드의 지도 → ??? 보스 흐름을 함께 걷는다.
///  - 지도 칸에 설 때마다 각자 state(덱 · 체력 · 기력 · 부품)를 보낸다. 모두 모이면 방장이 다음 칸을 고른다 (route).
///  - 모두가 같아야 하는 무작위(지도 · 적 무리 · 배경 · 보스 · 전투 씨앗)는 판의 씨앗으로 만든 공용 난수에서.
///    각자의 무작위(이벤트 · 보상 후보)는 따로 — 공용 난수를 건드리지 않는다.
///  - 전투: 다른 사람의 state로 동료 자리를 세우고, 같은 씨앗으로 같은 전투를 계산한다 (MultiBattle이 라운드를 맞춘다).
///  - 보상 · 휴식 · 이벤트는 각자. 다음 칸으로 가기 전에 모두를 기다린다.
/// </summary>
public static class CoopRun
{
    public static bool Active { get { return MultiSession.IsAdventure; } }

    /// <summary>지도에서 몇 번째 칸 고르기인지 (1부터 — 모두가 같은 순서로 지난다)</summary>
    public static int Step { get; private set; }

    public const int BossCode = 9999;

    private static System.Random rng;
    private static bool hooked;
    private static readonly Dictionary<int, CoopState> latest = new Dictionary<int, CoopState>();        // 자리 → 마지막으로 받은 것
    private static readonly Dictionary<int, HashSet<int>> arrived = new Dictionary<int, HashSet<int>>();  // 칸 → state를 낸 자리
    private static readonly Dictionary<int, int> routes = new Dictionary<int, int>();                    // 칸 → 고른 칸 번호
    private static readonly Dictionary<int, Dictionary<int, CoopState>> snapshots = new Dictionary<int, Dictionary<int, CoopState>>();
    private static readonly Dictionary<int, float> goneSince = new Dictionary<int, float>();
    private static int routeSentFor;

    /// <summary>판이 시작될 때 (MultiSession.Begin)</summary>
    public static void Reset()
    {
        rng = new System.Random(MultiSession.Seed);
        Step = 0;
        routeSentFor = 0;
        latest.Clear();
        arrived.Clear();
        routes.Clear();
        snapshots.Clear();
        goneSince.Clear();
        if (!hooked && NetClient.Instance != null)
        {
            NetClient.Instance.Received += OnReceived;
            hooked = true;
        }
    }

    /// <summary>대기실을 닫고 내가 고른 캐릭터로 무한 모드 흐름을 연다</summary>
    public static void StartRun()
    {
        NetPick mine = MultiSession.PickOf(MultiSession.MySeat);
        CharacterData ch = FindCharacter(mine != null ? mine.character : null);
        MultiLobby.Close();
        if (!TitleScreen.EndlessAs(ch)) Debug.LogWarning("[모험] 시작 화면이 열려 있지 않아 판을 열지 못했다");
    }

    private static CharacterData FindCharacter(string name)
    {
        CharacterData ch = string.IsNullOrEmpty(name) ? null : CharacterData.All.Find(c => c != null && c.characterName == name);
        return ch != null ? ch : CharacterData.Default;
    }

    // ─────────────────────────── 공용 난수 ───────────────────────────

    /// <summary>[min, max) — UnityEngine.Random.Range(int)과 같은 범위</summary>
    public static int Range(int min, int max) { return max <= min ? min : rng.Next(min, max); }

    /// <summary>회차의 지도 씨앗</summary>
    public static int MapSeed(int loop) { return Mathf.Max(1, (int)((uint)(MultiSession.Seed * 31 + loop * 7919) & 0x7fffffff)); }

    public static int NextBattleSeed() { return rng.Next(1, int.MaxValue); }

    // ─────────────────────────── 지도 칸마다 ───────────────────────────

    /// <summary>지도에서 다음 칸을 고를 차례가 됐다: 내 상태를 알린다</summary>
    public static void ArriveAtStep()
    {
        Step++;
        goneSince.Clear();
        NetClient.Instance.Send(new NetPayload { kind = "state", node = Step, text = JsonUtility.ToJson(MyState()) });
    }

    /// <summary>방장: 이 칸으로 간다고 모두에게</summary>
    public static void ChooseRoute(int code)
    {
        if (!CanChoose) return;
        routeSentFor = Step;
        NetClient.Instance.Send(new NetPayload { kind = "route", node = Step, choice = code });
    }

    public static bool CanChoose
    {
        get
        {
            int have, need;
            return NetClient.Instance != null && NetClient.Instance.IsHost && routeSentFor != Step && !routes.ContainsKey(Step) && EveryoneHere(out have, out need);
        }
    }

    public static bool TryGetRoute(out int code) { return routes.TryGetValue(Step, out code); }

    /// <summary>이번 칸에 모두 왔는가 (끊긴 지 오래된 사람은 빼고 센다)</summary>
    public static bool EveryoneHere(out int have, out int need)
    {
        have = 0;
        need = 0;
        HashSet<int> got;
        arrived.TryGetValue(Step, out got);
        NetClient net = NetClient.Instance;
        foreach (NetPick p in MultiSession.Picks)
        {
            need++;
            if (got != null && got.Contains(p.seat)) { have++; goneSince.Remove(p.seat); continue; }
            if (net != null && Connected(net, p.seat)) { goneSince.Remove(p.seat); continue; }
            float since;
            if (!goneSince.TryGetValue(p.seat, out since)) { goneSince[p.seat] = Time.unscaledTime; continue; }
            if (Time.unscaledTime - since >= MultiBattle.AutoAfter) { have++; }   // 끊긴 채 오래 — 기다리지 않는다
        }
        return have >= need;
    }

    private static bool Connected(NetClient net, int seat)
    {
        foreach (NetMember m in net.Members) if (m != null && m.seat == seat) return m.connected;
        return false;
    }

    /// <summary>지도 위 안내 한 줄</summary>
    public static string WaitLine()
    {
        int have, need;
        bool all = EveryoneHere(out have, out need);
        bool host = NetClient.Instance != null && NetClient.Instance.IsHost;
        if (!all) return $"<color={UITheme.HexKi}>동료를 기다리는 중 ({have}/{need})</color>";
        return host ? $"<color={UITheme.HexGold}>모두 모였다 — 다음 칸을 고른다 (방장)</color>"
                    : $"<color={UITheme.HexKi}>방장이 다음 칸을 고르는 중…</color>";
    }

    // ─────────────────────────── 받기 ───────────────────────────

    private static void OnReceived(NetMessage m)
    {
        if (!Active || m == null || m.t != "msg" || m.payload == null) return;
        NetPayload p = m.payload;
        if (p.kind == "state")
        {
            CoopState st = null;
            try { st = JsonUtility.FromJson<CoopState>(p.text); } catch (Exception e) { Debug.LogWarning($"[모험] 상태를 읽지 못했다: {e.Message}"); }
            if (st == null) return;
            latest[m.from] = st;
            HashSet<int> set;
            if (!arrived.TryGetValue(p.node, out set)) arrived[p.node] = set = new HashSet<int>();
            set.Add(m.from);
        }
        else if (p.kind == "route")
        {
            if (routes.ContainsKey(p.node)) return;   // 칸마다 처음 것만
            routes[p.node] = p.choice;
            snapshots[p.node] = new Dictionary<int, CoopState>(latest);   // 이 칸의 전투는 이때까지 받은 상태로 (모두에게 같은 순서)
        }
    }

    // ─────────────────────────── 상태 ↔ 자리 ───────────────────────────

    private static CoopState MyState()
    {
        GameManager gm = GameManager.Instance;
        NetPick mine = MultiSession.PickOf(MultiSession.MySeat);
        CoopState s = new CoopState
        {
            name = mine != null && !string.IsNullOrEmpty(mine.name) ? mine.name : "동료",
            character = gm.Character != null ? gm.Character.characterName : "",
            hp = gm.playerUnit != null ? gm.playerUnit.Hp : 0,
            maxHp = gm.playerUnit != null ? gm.playerUnit.MaxHp : 0,
            maxKi = gm.MaxKi,
            deck = gm.SavedDeck(),
        };
        foreach (RunItem item in gm.OwnedItems) if (item != null) s.items.Add(item.name);
        return s;
    }

    /// <summary>다음 전투에 함께 설 동료 자리 (나 말고 모두). 상태를 못 받은 사람은 그 캐릭터의 처음 상태로</summary>
    public static List<BattleSeat> BuildAllies()
    {
        Dictionary<int, CoopState> src;
        if (!snapshots.TryGetValue(Step, out src)) src = latest;
        List<BattleSeat> list = new List<BattleSeat>();
        foreach (NetPick p in MultiSession.Picks)
        {
            if (p.seat == MultiSession.MySeat) continue;
            CoopState st;
            src.TryGetValue(p.seat, out st);
            CharacterData ch = FindCharacter(st != null && !string.IsNullOrEmpty(st.character) ? st.character : p.character);
            BattleSeat seat = new BattleSeat
            {
                index = p.seat,
                name = !string.IsNullOrEmpty(p.name) ? p.name : st != null ? st.name : "동료",
                character = ch,
                ai = false,
                baseMaxKi = st != null && st.maxKi > 0 ? st.maxKi : GameManager.Instance.startingMaxKi,
                maxHp = st != null ? st.maxHp : 0,
                hp = st != null ? Mathf.Max(1, st.hp) : 0,
            };
            if (st != null && st.deck.Count > 0) seat.deck = GameManager.Instance.DeckFromSaved(st.deck);
            else seat.deck = GameManager.Instance.StartingDeckOf(ch);
            if (st != null)
                foreach (string n in st.items)
                {
                    RunItem item = RunItems.All.Find(i => i.name == n);
                    if (item != null && !seat.items.Contains(item)) seat.items.Add(item);
                }
            list.Add(seat);
        }
        return list;
    }
}
