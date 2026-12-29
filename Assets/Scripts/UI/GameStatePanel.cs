using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 결과 화면: 패배(GameOver) · 스토리 클리어(Clear) · 무한 모드가 끝났을 때.
///   제목, 이번 판의 기록(어디까지 · 이긴 전투 · 플레이 시간 · 가장 큰 한 방 · 덱 · 부품), [다시 시작] [시작 화면으로].
///   스토리에서 쓰러졌고 저장이 있으면 [다시 도전] [처음부터] [시작 화면으로].
///   앞 화면에서 연타하던 키와 클릭이 넘어오지 않게 뜨고 나서 0.8초는 아무것도 받지 않는다.
///   ← → (Tab)로 버튼을 고르고 Enter로 누른다. Enter는 고른 버튼에만 듣는다.
/// 항상 켜져 있는 오브젝트에 붙인다. 화면은 전용 Canvas에 코드로 만든다.
/// </summary>
public class GameStatePanel : MonoBehaviour
{
    // 씬에 놓인 옛 결과 패널: 쓰지 않고 꺼 둔다 (씬의 연결을 깨지 않으려고 남긴다)
    public GameObject panel;
    public Text titleText;
    public Text messageText;

    private const int SortingOrder = 700;   // 시계판(50)·손패·툴팁(500)·승리 화면(600)보다 위, 멈춤 메뉴(850) 아래
    private const float InputDelay = 0.8f, FadeTime = 0.3f;
    private const float Left = 152f, LabelW = 208f, ValueW = 960f;   // 시작 화면과 같은 왼쪽 선

    /// <summary>기록 아래에 덧붙일 한 줄 (무한 모드 랭킹 — 서버 응답이 늦게 와도 그때 채워진다)</summary>
    public static string ExtraLine;

    private GameManager.GameState shownState = GameManager.GameState.Story;
    private GameObject screen;
    private CanvasGroup group, buttonGroup;
    private Text extraText;
    private readonly List<Button> buttons = new List<Button>();
    private readonly List<System.Action> actions = new List<System.Action>();
    private int focus;
    private float shownAt;

    void Start()
    {
        if (panel != null) panel.SetActive(false);
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        GameManager.GameState state = gm.State;
        if (state != shownState)
        {
            shownState = state;
            if (screen != null) Destroy(screen);
            screen = null;
            if (state == GameManager.GameState.GameOver || state == GameManager.GameState.Clear) Show(gm, state == GameManager.GameState.Clear);
        }
        if (screen == null) return;

        group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime / FadeTime);
        string extra = ExtraLine ?? "";
        if (extraText.text != extra) extraText.text = extra;

        if (Time.unscaledTime - shownAt < InputDelay || gm.Leaving || ConfirmBox.IsOpen) return;
        buttonGroup.blocksRaycasts = true;
        if (Input.GetKeyDown(KeyCode.LeftArrow)) Focus(focus - 1);
        else if (Input.GetKeyDown(KeyCode.RightArrow)) Focus(focus + 1);
        else if (Input.GetKeyDown(KeyCode.Tab)) Focus((focus + 1) % buttons.Count);
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            Sfx.Play(SfxId.Click);
            actions[focus]();
        }
    }

    private void Focus(int index)
    {
        index = Mathf.Clamp(index, 0, buttons.Count - 1);
        if (index == focus) return;
        focus = index;
        Sfx.Play(SfxId.Hover);
        PaintButtons();
    }

    /// <summary>고른 버튼 하나만 황동</summary>
    private void PaintButtons()
    {
        for (int i = 0; i < buttons.Count; i++) UITheme.StyleButton(buttons[i], i == focus, 26);
    }

    // ─────────────────────────── 만들기 ───────────────────────────

    private void Show(GameManager gm, bool clear)
    {
        shownAt = Time.unscaledTime;
        if (clear) Sfx.Play(SfxId.Victory, 1f, 0f);   // 패배 소리는 전투가 낸다

        screen = new GameObject("ResultCanvas");
        Canvas canvas = screen.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = screen.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        UIScale.Limit(scaler, UIScale.FullScreenMax);
        screen.AddComponent<GraphicRaycaster>();
        group = screen.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        Image dim = UIBuilder.Panel("Dim", screen.transform, UITheme.InkDeep, false);
        dim.sprite = null;
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        bool test = GameManager.IsTestBattle;
        string retry = gm.RetryInfo;
        List<KeyValuePair<string, string>> rows = test ? new List<KeyValuePair<string, string>>() : Summary(gm, clear);
        if (retry != null) rows.Add(new KeyValuePair<string, string>("다시 도전할 곳", retry));

        // 제목 + 기록 + 버튼을 한 덩어리로 세로 가운데에 (왼쪽 정렬). 높이는 다 쌓은 뒤에 정한다
        const float headH = 88f, rowH = 44f, buttonH = 60f;
        float y = 0f;
        Vector2 left = new Vector2(0f, 0.5f), topLeft = new Vector2(0f, 1f);
        RectTransform column = UIBuilder.Rect("Column", dim.transform);
        UIBuilder.Place(column, left, left, left, new Vector2(Left, 0f), new Vector2(LabelW + ValueW, 800f));

        Text head = UIBuilder.Label("Title", column, clear ? "스토리 클리어" : gm.IsEndless ? "무한 모드 종료" : "패배", 64, UITheme.Brass, TextAnchor.MiddleLeft);
        head.fontStyle = FontStyle.Bold;
        UIBuilder.Place(head.rectTransform, topLeft, topLeft, topLeft, new Vector2(-4f, y), new Vector2(1160f, headH));
        y -= headH + UITheme.S8;

        foreach (KeyValuePair<string, string> row in rows)
        {
            Text label = UIBuilder.Label("Label", column, row.Key, UIPrefs.Size(22), UITheme.TextMuted, TextAnchor.UpperLeft);
            UIBuilder.Place(label.rectTransform, topLeft, topLeft, topLeft, new Vector2(0f, y), new Vector2(LabelW, rowH));
            Text value = UIBuilder.Label("Value", column, row.Value, UIPrefs.Size(22), UITheme.TextMain, TextAnchor.UpperLeft);
            UIBuilder.Place(value.rectTransform, topLeft, topLeft, topLeft, new Vector2(LabelW, y), new Vector2(ValueW, rowH));
            float h = Mathf.Max(rowH, value.preferredHeight + UITheme.S3);   // 부품이 많으면 여러 줄이 된다
            value.rectTransform.sizeDelta = new Vector2(ValueW, h);
            y -= h;
        }

        y -= UITheme.S3;
        extraText = UIBuilder.Label("Extra", column, "", UIPrefs.Size(22), UITheme.TextMain, TextAnchor.MiddleLeft);
        UIBuilder.Place(extraText.rectTransform, topLeft, topLeft, topLeft, new Vector2(0f, y), new Vector2(LabelW + ValueW, 36f));
        y -= 36f + UITheme.S8;

        RectTransform bar = UIBuilder.Rect("Buttons", column);
        UIBuilder.Place(bar, topLeft, topLeft, topLeft, new Vector2(0f, y), new Vector2(LabelW + ValueW, buttonH));
        column.sizeDelta = new Vector2(LabelW + ValueW, buttonH - y);
        buttonGroup = bar.gameObject.AddComponent<CanvasGroup>();
        buttonGroup.blocksRaycasts = false;   // InputDelay가 지나면 켠다
        buttons.Clear();
        actions.Clear();
        if (retry != null)
        {
            AddButton(bar, "다시 도전", gm.RetryStory);
            AddButton(bar, "처음부터", () => ConfirmBox.Open("이야기를 처음부터 시작한다", $"지금 저장은 더 이어할 수 없게 된다.\n{retry}", "처음부터 시작", gm.RestartScene));
        }
        else if (!MultiSession.Active) AddButton(bar, "다시 시작", gm.RestartScene);   // 멀티 판은 혼자 다시 시작할 수 없다
        AddButton(bar, "시작 화면으로", gm.QuitToTitle);
        focus = clear ? buttons.Count - 1 : 0;   // 끝까지 본 사람은 시작 화면이 먼저다
        PaintButtons();
    }

    private void AddButton(RectTransform bar, string label, System.Action action)
    {
        Vector2 topLeft = new Vector2(0f, 1f);
        Button b = UIBuilder.Button(label, bar, label, UITheme.InkSolid, 26);
        UIBuilder.Place((RectTransform)b.transform, topLeft, topLeft, topLeft, new Vector2(buttons.Count * 276f, 0f), new Vector2(260f, 60f));
        b.onClick.AddListener(() => action());
        buttons.Add(b);
        actions.Add(action);
    }

    private static List<KeyValuePair<string, string>> Summary(GameManager gm, bool clear)
    {
        List<KeyValuePair<string, string>> rows = new List<KeyValuePair<string, string>>();
        void Add(string label, string value) { rows.Add(new KeyValuePair<string, string>(label, value)); }

        if (gm.IsEndless)
        {
            Add("도달", $"{gm.EndlessLoop}회차");
            if (gm.SavesRun && GameManager.EndlessBest > 0) Add("최고 기록", $"{GameManager.EndlessBest}회차");
        }
        else if (!clear && gm.ChapterIndex >= 0 && gm.ChapterIndex < gm.chapters.Count && gm.chapters[gm.ChapterIndex] != null)
            Add("도달", gm.chapters[gm.ChapterIndex].chapterTitle);
        Add("이긴 전투", $"{RunStats.Fights}번");
        Add("플레이 시간", RunStats.PlayTime);
        if (RunStats.BiggestHit > 0) Add("가장 큰 한 방", $"{RunStats.BiggestHit}");
        Add("덱", $"{(gm.OwnedDeck != null ? gm.OwnedDeck.Count : 0)}장");
        Add("부품", gm.OwnedItems.Count > 0 ? string.Join(", ", gm.OwnedItems.ConvertAll(i => i.name)) : "없음");
        return rows;
    }
}
