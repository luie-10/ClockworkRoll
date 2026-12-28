using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 덱 보기 — 전투 화면 왼쪽 아래 [덱 보기] 버튼 (또는 Tab 키)으로 연다.
/// 지도 · 이벤트 · 승리 화면에서도 그 화면 위에 열린다 (보기만. 네 칸에 덱 전체를 나눠 담는다).
///
///   ┌ 보유 덱 14장 ──────────────────────────────────────────────────┐
///   │ 뽑을 더미 (6)     손패 (5)         시계판 위 (1)    버림패 (2)   │
///   │ ┌────────────┐  ┌────────────┐                                 │
///   │ ▌가드 ×2  기력1│  ▌천공   기력1  │   ← 태엽판 하나 = 상자 하나       │
///   │ │ 가3~7       │  │ 관1~6        │      (왼쪽 띠 = 등급 색)          │
///   │ └────────────┘  └────────────┘                                 │
///   └────────────────────────────────────────── 닫기 (Tab / Esc) ───┘
///
/// 뽑을 더미는 순서를 감추려고 이름순으로 묶어서 보여준다. ◈ = 흡수한 태엽판 (뒤틀림 수치 함께 표시).
/// 칸마다 마우스 휠로 스크롤된다.
/// 직접 붙일 필요 없음 — 창은 씬이 열릴 때 생기고, 전투 HUD 안 버튼은 BattleManager의 DeckViewer.Ensure()가 만든다.
/// </summary>
public class DeckViewer : MonoBehaviour
{
    private const float EntryHeight = 70f;

    private static DeckViewer instance;

    private GameObject panelRoot;
    private Text titleText;
    private GameObject hudButton, outsideButton;
    private readonly Column[] columns = new Column[4];

    private class Column
    {
        public Text title;
        public RectTransform content;   // 상자들이 위에서부터 쌓이는 곳
        public string signature;        // 내용이 바뀌었을 때만 상자를 다시 만든다
    }

    public static bool IsOpen { get { return instance != null && instance.panelRoot.activeSelf; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureWindow();   // 이어하기로 지도부터 시작해도 Tab이 먹도록
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { EnsureWindow(); }

    /// <summary>창(전용 Canvas)을 없으면 만든다</summary>
    private static void EnsureWindow()
    {
        if (instance != null) return;

        // 창: 전투 UI · 지도 · 승리 화면(600) 위, 튜토리얼(640) 아래
        GameObject canvasGO = new GameObject("DeckViewerCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 620;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        UIScale.Limit(scaler, UIScale.FullScreenMax);   // 화면을 꽉 채우는 배치라 더 키우면 잘린다
        canvasGO.AddComponent<GraphicRaycaster>();

        instance = canvasGO.AddComponent<DeckViewer>();

        // 지도 · 승리 화면용 버튼 (전투 HUD가 가려진 곳). 창보다 먼저 만들어 창이 덮게 한다
        Button outside = UIBuilder.Button("DeckButtonOutside", canvasGO.transform, "덱 보기 (Tab)", UITheme.InkSolid, 22);
        UITheme.StyleButton(outside, false, 22);
        UIBuilder.Place((RectTransform)outside.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(UITheme.S6, 48f), new Vector2(220f, 52f));
        outside.onClick.AddListener(Toggle);
        instance.outsideButton = outside.gameObject;
        outside.gameObject.SetActive(false);

        instance.Build(canvasGO.transform);
    }

    /// <summary>창과 전투 HUD 안 버튼을 없으면 만든다.</summary>
    public static void Ensure()
    {
        EnsureWindow();
        if (instance.hudButton != null) return;

        // 버튼: 전투 HUD 안 (스토리 중엔 같이 숨겨짐). HUD가 없으면 창 Canvas에 둔다
        BattleHUD hud = FindAnyObjectByType<BattleHUD>();
        Transform buttonParent = hud != null ? hud.transform : instance.transform;
        Button open = UIBuilder.Button("DeckButton", buttonParent, "덱 보기 (Tab)", UITheme.InkSolid, 26);
        UITheme.StyleButton(open, false, 22);
        HudLayout.Put(HudLayout.Part.Deck, (RectTransform)open.transform, Vector2.zero, new Vector2(252f, 52f));   // 기력 · 장력 바로 위 (오른쪽 아래 버튼 단과 짝)
        open.onClick.AddListener(Toggle);
        if (hud == null) open.transform.SetAsFirstSibling();   // 창보다 아래에
        instance.hudButton = open.gameObject;
    }

    /// <summary>지도 · 이벤트 · 승리 화면: 덱 전체를 보는 때</summary>
    private static bool Outside
    {
        get
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || TitleScreen.IsOpen || LoadingScreen.IsOpen) return false;
            return VictoryScreen.IsOpen || (gm.State == GameManager.GameState.Route && RouteScreen.IsOpen);
        }
    }

    public static void Toggle()
    {
        if (instance == null) return;
        if (IsOpen) instance.panelRoot.SetActive(false);
        else instance.Open();
    }

    void Update()
    {
        bool outside = Outside;
        bool inBattle = !TitleScreen.IsOpen && (GameManager.Instance == null || GameManager.Instance.State == GameManager.GameState.Battle);
        bool button = outside && !IsOpen;
        if (outsideButton.activeSelf != button) outsideButton.SetActive(button);
        if (!inBattle && !outside)
        {
            if (panelRoot.activeSelf) panelRoot.SetActive(false);
            return;
        }

        if (PauseMenu.IsOpen || PauseMenu.EscConsumed || TutorialCoach.IsOpen) return;   // 멈춤 메뉴가 열려 있으면 Tab · Esc는 그쪽 몫

        if (Input.GetKeyDown(KeyCode.Tab)) Toggle();
        else if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) panelRoot.SetActive(false);

        if (IsOpen) Refresh();   // 열어 둔 채로 카드를 뽑거나 써도 바로 반영
    }

    private void Open()
    {
        foreach (Column c in columns) c.signature = null;   // 열 때마다 새로 그린다
        panelRoot.SetActive(true);
        Refresh();
    }

    private void Refresh()
    {
        if (Outside) { RefreshOwned(); return; }

        BattleManager bm = BattleManager.Instance;
        HandManager hm = bm != null ? bm.handManager : null;
        if (hm == null) return;

        List<DeckEntry> hand = new List<DeckEntry>();
        foreach (CardInstance c in hm.Hand) hand.Add(c.entry);
        List<DeckEntry> onClock = new List<DeckEntry>();
        foreach (TimedAction a in bm.PlayerActions) onClock.Add(a.card.entry);

        int owned = GameManager.Instance != null && GameManager.Instance.OwnedDeck != null ? GameManager.Instance.OwnedDeck.Count : 0;
        titleText.text = $"보유 덱 {owned}장";

        Fill(columns[0], "뽑을 더미", hm.DrawPile);
        Fill(columns[1], "손패", hand);
        Fill(columns[2], "시계판 위", onClock);
        Fill(columns[3], "버림패", hm.DiscardPile);
    }

    /// <summary>덱 전체를 이름순으로 네 칸에 고르게 나눈다 (같은 태엽판은 한 칸에)</summary>
    private void RefreshOwned()
    {
        List<DeckEntry> all = new List<DeckEntry>();
        if (GameManager.Instance != null && GameManager.Instance.OwnedDeck != null)
            foreach (DeckEntry e in GameManager.Instance.OwnedDeck) if (e != null && e.data != null) all.Add(e);
        all.Sort((a, b) => string.CompareOrdinal(a.data.cardName, b.data.cardName));
        titleText.text = $"보유 덱 {all.Count}장";

        SortedDictionary<string, List<DeckEntry>> groups = new SortedDictionary<string, List<DeckEntry>>();
        foreach (DeckEntry e in all)
        {
            string key = (e.absorbed ? "❖ " : "") + e.data.cardName;
            if (!groups.TryGetValue(key, out List<DeckEntry> g)) groups[key] = g = new List<DeckEntry>();
            g.Add(e);
        }
        List<DeckEntry>[] parts = { new List<DeckEntry>(), new List<DeckEntry>(), new List<DeckEntry>(), new List<DeckEntry>() };
        int per = Mathf.Max(1, Mathf.CeilToInt(groups.Count / 4f)), k = 0;
        foreach (List<DeckEntry> g in groups.Values) parts[Mathf.Min(3, k++ / per)].AddRange(g);
        for (int i = 0; i < 4; i++) Fill(columns[i], "태엽판", parts[i]);
    }

    /// <summary>같은 태엽판은 "이름 ×장수" 상자 하나로 묶어 이름순으로 쌓는다.</summary>
    private static void Fill(Column column, string label, IReadOnlyList<DeckEntry> entries)
    {
        column.title.text = $"{label} <color={UITheme.HexBrass}>({entries.Count})</color>";

        SortedDictionary<string, int> counts = new SortedDictionary<string, int>();
        Dictionary<string, DeckEntry> sample = new Dictionary<string, DeckEntry>();
        foreach (DeckEntry e in entries)
        {
            if (e == null || e.data == null) continue;
            string key = (e.absorbed ? "❖ " : "") + e.data.cardName;
            counts.TryGetValue(key, out int n);
            counts[key] = n + 1;
            sample[key] = e;
        }

        // 바뀐 게 없으면 그대로 (매 프레임 상자를 다시 만들지 않게)
        StringBuilder sig = new StringBuilder();
        foreach (KeyValuePair<string, int> kv in counts) sig.Append(kv.Key).Append(kv.Value).Append(sample[kv.Key].corruption).Append('|');
        if (sig.ToString() == column.signature) return;
        column.signature = sig.ToString();

        for (int i = column.content.childCount - 1; i >= 0; i--) Destroy(column.content.GetChild(i).gameObject);

        if (counts.Count == 0)
        {
            Text empty = UIBuilder.Label("Empty", column.content, "(없음)", 20, UITheme.TextDim, TextAnchor.MiddleCenter, false);
            UIPrefs.BindText(empty, 20);
            empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            return;
        }

        foreach (KeyValuePair<string, int> kv in counts) BuildEntry(column.content, kv.Key, kv.Value, sample[kv.Key]);
    }

    /// <summary>태엽판 상자 하나: 왼쪽 등급 색 띠 + 1줄 이름·장수·기력(·뒤틀림) + 2줄 주사위</summary>
    private static void BuildEntry(RectTransform parent, string name, int count, DeckEntry e)
    {
        Color stripe = e.absorbed ? UITheme.Absorb : DiceInfo.RarityColor(e.data.rarity);

        Image box = UIBuilder.Panel("Entry " + name, parent, UITheme.Raised, false);
        box.raycastTarget = false;
        box.gameObject.AddComponent<LayoutElement>().preferredHeight = EntryHeight;

        Image band = UIBuilder.Panel("Stripe", box.transform, stripe, false);
        band.raycastTarget = false;
        band.sprite = null;   // 가는 띠는 둥근 상자 대신 단색 사각형
        band.type = Image.Type.Simple;
        UIBuilder.Place(band.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(8f, -12f));

        string nameHex = "#" + ColorUtility.ToHtmlStringRGB(stripe);
        string line1 = $"<color={nameHex}><b>{name}</b></color>" + (count > 1 ? $" <color={UITheme.HexText}>×{count}</color>" : "") +
                       $"   <color={UITheme.HexKi}>기력 {e.data.cost}</color>" +
                       (e.absorbed ? $"  <color={UITheme.HexAbsorb}>뒤틀림 {e.corruption}</color>" : "");

        Text top = UIBuilder.Label("Name", box.transform, line1, 21, UITheme.TextMain, TextAnchor.MiddleLeft, false);
        UIBuilder.Place(top.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(-24f, 0f));
        top.horizontalOverflow = HorizontalWrapMode.Overflow;
        FitLine(top, 21);

        Text dice = UIBuilder.Label("Dice", box.transform, DiceInfo.Summary(e.data), 19, UITheme.TextMain, TextAnchor.MiddleLeft, false);
        UIBuilder.Place(dice.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(-24f, 0f));
        dice.horizontalOverflow = HorizontalWrapMode.Overflow;
        FitLine(dice, 19);
    }

    /// <summary>글자 크기 설정을 따르되, 칸을 넘는 긴 줄은 18까지 줄인다</summary>
    private static void FitLine(Text t, int size)
    {
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 18;
        UIPrefs.BindText(t, size);
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private void Build(Transform canvas)
    {
        Image dim = UIBuilder.Panel("Dim", canvas, UITheme.Scrim, false);
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;   // 창이 열려 있는 동안 뒤 클릭 막기
        Button dimClose = dim.gameObject.AddComponent<Button>();
        dimClose.transition = Selectable.Transition.None;
        dimClose.onClick.AddListener(() => panelRoot.SetActive(false));   // 바깥 클릭 = 닫기
        panelRoot = dim.gameObject;

        RectTransform fitRoom = UIFit.Wrap(dim.transform, new Vector2(1640f, 860f));   // 4:3 · 5:4에서도 잘리지 않게
        Image window = UIBuilder.Panel("Window", fitRoom, UITheme.Window);
        UIBuilder.Place(window.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1640f, 860f));
        window.raycastTarget = true;
        UITheme.Elevate(window, 0.7f);
        window.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // 창 안 클릭이 바깥(닫기)으로 번지지 않게 여기서 받는다

        titleText = UIBuilder.Label("Title", window.transform, "", 34, UITheme.Brass, TextAnchor.MiddleLeft);
        UIBuilder.Place(titleText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-60f, 56f));
        UIPrefs.BindText(titleText, 34);

        // 네 칸: 뽑을 더미 / 손패 / 시계판 위 / 버림패
        for (int i = 0; i < 4; i++)
        {
            float x0 = 0.015f + i * 0.2425f;
            columns[i] = BuildColumn(window.transform, new Vector2(x0, 0.08f), new Vector2(x0 + 0.23f, 0.9f));
        }

        Button close = UIBuilder.Button("Close", window.transform, "닫기 (Tab / Esc)", UITheme.InkSolid, 24);
        UITheme.StyleButton(close, false, 20);
        UIBuilder.Place((RectTransform)close.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 16f), new Vector2(240f, 48f));
        close.onClick.AddListener(() => panelRoot.SetActive(false));

        UIPop.Ensure(panelRoot, 1f, 0.2f);                 // 어두운 바탕은 서서히
        UIPop.Ensure(window.gameObject, 0.96f, 0.22f);     // 창은 살짝 커지며
        panelRoot.SetActive(false);
    }

    /// <summary>칸 하나: 위쪽 제목 줄 + 그 아래 스크롤되는 상자 목록 (제목과 목록이 겹치지 않게 영역을 나눈다)</summary>
    private static Column BuildColumn(Transform window, Vector2 anchorMin, Vector2 anchorMax)
    {
        Column col = new Column();

        Image frame = UIBuilder.Panel("Column", window, UITheme.InkSolid);
        UIBuilder.Place(frame.rectTransform, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        // 제목 줄 (위 46px)
        col.title = UIBuilder.Label("Title", frame.transform, "", 24, UITheme.TextMain, TextAnchor.MiddleLeft);
        UIBuilder.Place(col.title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(-28f, 44f));
        UIPrefs.BindText(col.title, 24);

        // 목록 영역 (제목 아래 ~ 바닥): 이 밖으로 나간 상자는 잘린다
        RectTransform viewport = UIBuilder.Rect("Viewport", frame.transform);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(12f, 12f);
        viewport.offsetMax = new Vector2(-12f, -52f);
        viewport.gameObject.AddComponent<RectMask2D>();
        Image hit = viewport.gameObject.AddComponent<Image>();
        hit.color = Color.clear;   // 빈 곳에서도 휠 스크롤이 먹도록

        col.content = UIBuilder.Rect("Content", viewport);
        col.content.anchorMin = new Vector2(0f, 1f);
        col.content.anchorMax = Vector2.one;
        col.content.pivot = new Vector2(0.5f, 1f);
        col.content.anchoredPosition = Vector2.zero;
        col.content.sizeDelta = Vector2.zero;

        VerticalLayoutGroup list = col.content.gameObject.AddComponent<VerticalLayoutGroup>();
        list.spacing = 8f;
        list.childControlWidth = true;
        list.childControlHeight = true;
        list.childForceExpandWidth = true;
        list.childForceExpandHeight = false;
        ContentSizeFitter fit = col.content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = frame.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = col.content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        return col;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
