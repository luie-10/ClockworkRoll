using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 대전에 들고 가는 덱 (대기실의 pick에 JSON으로 실려 간다).
/// 직접 만든 태엽판은 정의(customs)를 같이 보낸다 — 받는 쪽은 자기 편집기 내용이 아니라 이것으로 만든다.
/// 두 컴퓨터가 같은 덱을 갖도록 내 덱도 이 JSON에서 다시 만든다.
/// </summary>
[Serializable]
public class DuelDeck
{
    public string name;
    public string character;       // CharacterData.characterName
    public bool starter;           // 그 캐릭터의 시작 덱 (cards는 비움)
    public List<string> cards = new List<string>();          // "b:<에셋>" · "c:<id>"
    public List<CustomCard> customs = new List<CustomCard>();

    public const int MaxCards = 40;

    public static DuelDeck Starter(CharacterData ch)
    {
        string n = ch != null ? ch.characterName : "";
        return new DuelDeck { name = n + " 시작 덱", character = n, starter = true };
    }

    public static DuelDeck From(CustomDeck d)
    {
        DuelDeck x = new DuelDeck { name = string.IsNullOrWhiteSpace(d.name) ? "이름 없는 덱" : d.name.Trim(), character = d.character };
        foreach (string r in d.cards)
        {
            if (x.cards.Count >= MaxCards) break;
            CustomCard c = CustomContent.FindCard(r);
            if (c != null)
            {
                if (!x.customs.Exists(o => o.id == c.id)) x.customs.Add(c);
            }
            else if (CustomContent.FindBuiltinCard(r) == null) continue;   // 지워진 태엽판은 뺀다
            x.cards.Add(r);
        }
        if (x.cards.Count == 0) x.starter = true;
        return x;
    }

    public static DuelDeck Parse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonUtility.FromJson<DuelDeck>(json); }
        catch (Exception e) { Debug.LogWarning($"[대전] 덱을 읽지 못했다: {e.Message}"); return null; }
    }

    public CharacterData Character
    {
        get
        {
            CharacterData ch = string.IsNullOrEmpty(character) ? null : CharacterData.All.Find(c => c != null && c.characterName == character);
            return ch != null ? ch : CharacterData.Default;
        }
    }

    /// <summary>전투에 쓸 덱 (모든 컴퓨터에서 같은 순서 · 같은 내용)</summary>
    public List<DeckEntry> Build()
    {
        GameManager gm = GameManager.Instance;
        List<DeckEntry> deck = new List<DeckEntry>();
        if (!starter)
        {
            Dictionary<string, CardData> built = new Dictionary<string, CardData>();
            foreach (string r in cards)
            {
                if (deck.Count >= MaxCards) break;
                CardData c = CustomContent.FindBuiltinCard(r);
                if (c == null && r != null && r.StartsWith(CustomContent.CustomPrefix))
                {
                    string id = r.Substring(CustomContent.CustomPrefix.Length);
                    if (!built.TryGetValue(id, out c))
                    {
                        CustomCard def = customs.Find(x => x.id == id);
                        c = def != null ? CustomContent.BuildCard(def) : null;
                        built[id] = c;
                    }
                }
                if (c != null) deck.Add(new DeckEntry(c, false, 0));
            }
        }
        if (deck.Count == 0 && gm != null) deck = gm.StartingDeckOf(Character);
        return deck;
    }

    public int Count { get { return starter ? -1 : cards.Count; } }
}

/// <summary>
/// 멀티 대전 (1:1): 대기실이 시작하면 각자 고른 덱으로 같은 씨앗의 전투를 연다.
/// 끝나면 결과 화면 — 둘 다 [다시 하기]를 누르면 새 씨앗으로 같은 덱끼리 다시 (씬을 다시 불러 깨끗하게).
/// </summary>
public static class DuelRun
{
    public static bool Active { get { return MultiSession.IsDuel; } }

    /// <summary>이 방에서 몇 번째 판 (1부터 — 모두가 같은 순서로 센다)</summary>
    public static int Match { get; private set; }
    public static int Wins { get; private set; }
    public static int Losses { get; private set; }
    public static int Draws { get; private set; }

    private static bool hooked, rematchPending;
    private static readonly Dictionary<int, HashSet<int>> again = new Dictionary<int, HashSet<int>>();   // 판 → 다시 하자고 한 자리

    /// <summary>판이 시작될 때 (MultiSession.Begin)</summary>
    public static void Reset()
    {
        Match = 0;
        Wins = Losses = Draws = 0;
        rematchPending = false;
        again.Clear();
        if (!hooked && NetClient.Instance != null)
        {
            NetClient.Instance.Received += OnReceived;
            hooked = true;
        }
    }

    /// <summary>대기실을 닫고 대전을 연다</summary>
    public static void Start()
    {
        MultiLobby.Close();
        if (!TitleScreen.BeginWith(() => GameManager.Instance.StartDuel()))
            Debug.LogWarning("[대전] 시작 화면이 열려 있지 않아 판을 열지 못했다");
    }

    /// <summary>다음 판을 연다 (GameManager.StartDuel이 부른다): 판 번호 +1, 이 판의 씨앗</summary>
    public static int NextMatchSeed()
    {
        Match++;
        return Mathf.Max(1, (int)((uint)(MultiSession.Seed * 7919 + Match * 104729) & 0x7fffffff));
    }

    public static DuelDeck DeckOf(int seat)
    {
        NetPick p = MultiSession.PickOf(seat);
        DuelDeck d = p != null ? DuelDeck.Parse(p.deck) : null;
        if (d != null) return d;
        CharacterData ch = p != null && !string.IsNullOrEmpty(p.character) ? CharacterData.All.Find(c => c != null && c.characterName == p.character) : null;
        return DuelDeck.Starter(ch != null ? ch : CharacterData.Default);
    }

    /// <summary>상대 자리 번호 (없으면 -1)</summary>
    public static int OpponentSeat
    {
        get
        {
            foreach (NetPick p in MultiSession.Picks) if (p.seat != MultiSession.MySeat) return p.seat;
            return -1;
        }
    }

    public static string NameOf(int seat)
    {
        NetPick p = MultiSession.PickOf(seat);
        return p != null && !string.IsNullOrEmpty(p.name) ? p.name : seat == MultiSession.MySeat ? "나" : "상대";
    }

    // ─────────────────────────── 끝 · 다시 하기 ───────────────────────────

    /// <summary>BattleManager.EndDuel이 부른다: 1 이김 · 0 비김 · -1 짐</summary>
    public static void Finished(int result, int myHp, int foeHp, int rounds)
    {
        if (result > 0) Wins++; else if (result < 0) Losses++; else Draws++;
        Debug.Log($"[대전] {Match}판 끝 — {(result > 0 ? "이김" : result < 0 ? "짐" : "비김")} · 체력 {myHp} : {foeHp} · {rounds}라운드");
        DuelResult.Show(result, myHp, foeHp, rounds);
    }

    /// <summary>[다시 하기]</summary>
    public static void VoteRematch()
    {
        if (NetClient.Instance == null || !Active) return;
        NetClient.Instance.Send(new NetPayload { kind = "again", node = Match });
    }

    public static bool Voted(int seat)
    {
        HashSet<int> set;
        return again.TryGetValue(Match, out set) && set.Contains(seat);
    }

    public static bool OpponentGone
    {
        get
        {
            NetClient net = NetClient.Instance;
            int o = OpponentSeat;
            if (net == null || o < 0) return true;
            foreach (NetMember m in net.Members) if (m != null && m.seat == o) return !m.connected;
            return true;
        }
    }

    private static void OnReceived(NetMessage m)
    {
        if (!Active || m == null || m.t != "msg" || m.payload == null || m.payload.kind != "again") return;
        HashSet<int> set;
        if (!again.TryGetValue(m.payload.node, out set)) again[m.payload.node] = set = new HashSet<int>();
        set.Add(m.from);
        if (m.payload.node != Match || rematchPending) return;
        foreach (NetPick p in MultiSession.Picks) if (!set.Contains(p.seat)) return;
        // 둘 다 다시 하자고 했다 — 씬을 다시 불러 같은 덱으로 다음 판
        rematchPending = true;
        Debug.Log($"[대전] 다시 한다 — {Match + 1}판");
        GameManager.Instance.RestartDuel();
    }

    /// <summary>씬을 다시 불렀을 때: 다시 하기로 온 것이면 true (한 번만)</summary>
    public static bool ConsumeRematch()
    {
        if (!rematchPending || !Active) { rematchPending = false; return false; }
        rematchPending = false;
        return true;
    }
}

/// <summary>대전 결과 화면: 이김 · 짐 · 비김, 남은 체력, 이 방의 전적, [다시 하기] · [나가기]</summary>
public class DuelResult : MonoBehaviour
{
    private static DuelResult instance;
    public static bool IsOpen { get { return instance != null; } }

    private Text status;
    private Button againButton;
    private bool voted;

    public static void Show(int result, int myHp, int foeHp, int rounds)
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = Create(result, myHp, foeHp, rounds);
    }

    /// <summary>시험 봇: 다시 하기를 누른다</summary>
    public static void AutoRematch()
    {
        if (instance != null && !instance.voted) instance.Again();
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        if (status == null) return;
        int o = DuelRun.OpponentSeat;
        string want;
        if (DuelRun.OpponentGone) want = $"<color={UITheme.HexBad}>상대가 나갔다</color>";
        else if (voted && !DuelRun.Voted(o)) want = $"<color={UITheme.HexKi}>상대를 기다리는 중…</color>";
        else if (!voted && DuelRun.Voted(o)) want = $"<color={UITheme.HexGold}>{DuelRun.NameOf(o)}이(가) 한 판 더 하자고 한다</color>";
        else if (voted) want = $"<color={UITheme.HexGood}>다시 시작한다…</color>";
        else want = "";
        if (status.text != want) status.text = want;
        againButton.interactable = !voted && !DuelRun.OpponentGone;
    }

    private void Again()
    {
        if (voted) return;
        voted = true;
        Sfx.Play(SfxId.Click);
        DuelRun.VoteRematch();
    }

    private static DuelResult Create(int result, int myHp, int foeHp, int rounds)
    {
        GameObject go = new GameObject("DuelResultCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 880;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        DuelResult r = go.AddComponent<DuelResult>();

        Vector2 c = new Vector2(0.5f, 0.5f), top = new Vector2(0.5f, 1f), bottom = new Vector2(0.5f, 0f);
        Image dim = UIBuilder.Panel("Dim", go.transform, UITheme.Scrim, false);
        dim.sprite = null;
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image window = UIBuilder.Panel("Window", dim.transform, UITheme.Window);
        UIBuilder.Place(window.rectTransform, c, c, c, Vector2.zero, new Vector2(760f, 470f));
        UITheme.Elevate(window, 0.7f);
        UIPop.Ensure(window.gameObject, 0.92f, 0.2f);

        string head = result > 0 ? "승리" : result < 0 ? "패배" : "비김";
        Color headColor = result > 0 ? UITheme.Gold : result < 0 ? UITheme.Enemy : UITheme.TextMain;
        Text title = UIBuilder.Label("Title", window.transform, head, 76, headColor, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, top, top, top, new Vector2(0f, -36f), new Vector2(600f, 96f));

        int o = DuelRun.OpponentSeat;
        Text info = UIBuilder.Label("Info", window.transform,
            $"<color={UITheme.HexPlayer}>{DuelRun.NameOf(MultiSession.MySeat)}</color> 체력 {myHp}   vs   <color={UITheme.HexEnemy}>{DuelRun.NameOf(o)}</color> 체력 {foeHp}\n" +
            $"<color={UITheme.HexMuted}>{rounds}라운드 · 이 방의 전적 {DuelRun.Wins}승 {DuelRun.Losses}패" + (DuelRun.Draws > 0 ? $" {DuelRun.Draws}무" : "") + "</color>",
            24, UITheme.TextMain, TextAnchor.MiddleCenter);
        info.supportRichText = true;
        info.lineSpacing = 1.3f;
        UIBuilder.Place(info.rectTransform, top, top, top, new Vector2(0f, -170f), new Vector2(700f, 90f));

        r.status = UIBuilder.Label("Status", window.transform, "", 21, UITheme.TextMain, TextAnchor.MiddleCenter);
        r.status.supportRichText = true;
        UIBuilder.Place(r.status.rectTransform, bottom, bottom, bottom, new Vector2(0f, 120f), new Vector2(700f, 32f));

        Button leave = UIBuilder.Button("Leave", window.transform, "나가기", UITheme.InkSolid, 24);
        UITheme.StyleButton(leave, false, 24);
        UIBuilder.Place((RectTransform)leave.transform, bottom, bottom, bottom, new Vector2(-140f, 36f), new Vector2(240f, 58f));
        leave.onClick.AddListener(() => { Sfx.Play(SfxId.Click); GameManager.Instance.QuitToTitle(); });

        r.againButton = UIBuilder.Button("Again", window.transform, "다시 하기", UITheme.BrassFill, 24);
        UITheme.StyleButton(r.againButton, true, 24);
        UIBuilder.Place((RectTransform)r.againButton.transform, bottom, bottom, bottom, new Vector2(140f, 36f), new Vector2(240f, 58f));
        r.againButton.onClick.AddListener(r.Again);
        return r;
    }
}
