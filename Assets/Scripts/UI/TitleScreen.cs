using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 시작 화면 — 게임을 켜면 가장 먼저 뜬다.
///
///   천천히 도는 톱니와 시계판 위에 제목, [시작하기] / [끝내기] 버튼.
///   시작하기(또는 Enter · Space)를 누르면 onStart를 부르고 걷힌다.
///
/// 직접 붙일 필요 없음 — GameManager가 TitleScreen.Show()로 띄운다 (전용 Canvas를 알아서 만든다).
/// GameManager의 Show Title Screen을 끄면 건너뛴다. 패배 뒤 '다시 시작'도 건너뛴다.
/// </summary>
public class TitleScreen : MonoBehaviour
{
    private static TitleScreen instance;

    /// <summary>떠 있는 동안 true</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>씬을 다시 불렀을 때 (시작 화면으로 나갔다 올 때) 지난 씬의 '열려 있음'을 잊는다</summary>
    public static void ForgetScene() { IsOpen = false; }

    private CanvasGroup group;
    private RectTransform gearA, gearB, gearC, hourHand, minuteHand, secondHand;
    private Text hintText;
    private Button startButton;
    private Action onStart, onContinue, onEndless;
    private bool closing;
    private float shownAt;

    // ─────────────────────────── 진입 ───────────────────────────

    /// <summary>title = 큰 제목, subtitle = 그 아래 이야기 이름, tagline = 한 줄 소개</summary>
    /// continueInfo / onContinue = 저장이 있을 때: '이어하기' 버튼과 그 아래 한 줄 (어디까지 왔는가)
    /// onEndless / endlessInfo = 무한 모드 버튼과 그 아래 한 줄 (최고 기록). 비우면 버튼이 없다
    public static void Show(string title, string subtitle, string tagline, Action onStart, string continueInfo = null, Action onContinue = null,
                            Action onEndless = null, string endlessInfo = null)
    {
        if (instance == null) instance = Create(title, subtitle, tagline, onContinue != null ? continueInfo ?? "" : null, onEndless != null ? endlessInfo ?? "" : null);
        instance.onStart = onStart;
        instance.onContinue = onContinue;
        instance.onEndless = onEndless;
        instance.closing = false;
        instance.shownAt = Time.unscaledTime;
        instance.group.alpha = 0f;
        instance.group.interactable = true;
        instance.gameObject.SetActive(true);
        IsOpen = true;
    }

    /// <summary>시작하기 (버튼 · Enter · Space · 테스트 자동 진행)</summary>
    public static void Begin()
    {
        if (instance == null || !IsOpen || instance.closing) return;
        instance.closing = true;
        instance.group.interactable = false;
        instance.StartCoroutine(instance.Close());
    }

    /// <summary>이어하기 (버튼 · 저장이 있을 때의 Enter · Space)</summary>
    public static void Continue()
    {
        if (instance == null || !IsOpen || instance.closing || instance.onContinue == null) return;
        instance.onStart = instance.onContinue;
        Begin();
    }

    /// <summary>무한 모드로 시작 (버튼)</summary>
    public static void Endless()
    {
        if (instance == null || !IsOpen || instance.closing || instance.onEndless == null) return;
        // 고를 캐릭터가 둘 이상이면 먼저 고른다
        if (CharacterData.All.Count > 1)
        {
            CharacterSelect.Open(instance.group.transform.GetChild(0), pick =>
            {
                GameManager.ChosenCharacter = pick;
                if (instance == null || instance.closing) return;
                instance.onStart = instance.onEndless;
                Begin();
            });
            return;
        }
        GameManager.ChosenCharacter = CharacterData.Default;
        instance.onStart = instance.onEndless;
        Begin();
    }

    /// <summary>PV 모드: 캐릭터 선택 없이 정한 캐릭터로 무한 모드를 시작한다</summary>
    /// <summary>시작 화면을 걷으며 이것을 연다 (멀티 대전). 시작 화면이 열려 있지 않으면 false</summary>
    public static bool BeginWith(Action start)
    {
        if (instance == null || !IsOpen || instance.closing || start == null) return false;
        CharacterSelect.Close();
        instance.onStart = start;
        Begin();
        return true;
    }

    public static bool EndlessAs(CharacterData character)
    {
        if (instance == null || !IsOpen || instance.closing || instance.onEndless == null) return false;
        CharacterSelect.Close();
        GameManager.ChosenCharacter = character != null ? character : CharacterData.Default;
        instance.onStart = instance.onEndless;
        Begin();
        return true;
    }

    private IEnumerator Close()
    {
        yield return null;   // 누른 Enter · Space가 같은 프레임에 첫 대사까지 넘기지 않게
        if (onStart != null) onStart();

        // 로딩 화면이 위에서 덮는 동안은 그대로 있다가 걷힌다 (둘이 같이 흐려지면 뒤의 장면이 비친다)
        for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime) yield return null;
        while (group.alpha > 0f)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime / 0.2f);
            yield return null;
        }

        IsOpen = false;
        Destroy(gameObject);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (!closing)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 1f, dt / 0.35f);
            // 뜨자마자 눌린 키로 넘어가지 않게 잠깐 기다린 뒤부터 받는다
            if (Time.unscaledTime - shownAt > 0.25f && !RankingPanel.IsOpen && !CompendiumPanel.IsOpen && !CharacterSelect.IsOpen && !SettingsPanel.IsOpen && !ContentEditor.IsOpen && !PvMode.Active &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)))
            {
                if (onContinue != null) Continue();
                else Begin();
            }
        }

        // 톱니는 맞물린 듯 서로 반대로, 시곗바늘은 초침만 똑딱거리며 돈다
        gearA.Rotate(0f, 0f, -6f * dt);
        gearB.Rotate(0f, 0f, 9f * dt);
        gearC.Rotate(0f, 0f, -12f * dt);

        float now = Time.unscaledTime;
        float tick = Mathf.Floor(now) + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now % 1f) / 0.18f));   // 초마다 한 칸씩 툭
        secondHand.localRotation = Quaternion.Euler(0f, 0f, -6f * tick);
        minuteHand.localRotation = Quaternion.Euler(0f, 0f, -52f - 0.5f * now);
        hourHand.localRotation = Quaternion.Euler(0f, 0f, 62f - 0.04f * now);

        if (hintText != null)
        {
            Color c = hintText.color;
            c.a = 0.45f + 0.4f * (0.5f + 0.5f * Mathf.Sin(now * 2.4f));
            hintText.color = c;
        }
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private static TitleScreen Create(string title, string subtitle, string tagline, string continueInfo, string endlessInfo)
    {
        GameObject go = new GameObject("TitleScreenCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;   // 게임 화면 전부의 위, 로딩 화면(950) 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        UIScale.Limit(scaler, 1f);   // 세로를 꽉 채우는 단추 줄이라 키우면 맨 아래 [끝내기]가 잘린다
        go.AddComponent<GraphicRaycaster>();

        TitleScreen screen = go.AddComponent<TitleScreen>();
        screen.group = go.AddComponent<CanvasGroup>();
        Vector2 center = new Vector2(0.5f, 0.5f);

        // 바탕: 깊은 먹색 + 아래쪽이 더 어두운 그늘 (물에 잠긴 마을의 밤)
        Image bg = UIBuilder.Panel("Background", go.transform, UITheme.Backdrop, false);
        bg.sprite = null;
        UIBuilder.Stretch(bg.rectTransform);
        bg.raycastTarget = true;   // 뒤의 게임 화면을 누르지 못하게

        // 구석의 큰 톱니들 (화면 밖으로 반쯤 걸친다)
        Color dim = UITheme.Alpha(UITheme.Brass, 0.09f);
        screen.gearA = Emblem(bg.transform, IconPainter.Gear, new Vector2(0f, 0f), new Vector2(120f, 90f), 760f, dim, 256);
        screen.gearB = Emblem(bg.transform, IconPainter.GearSmall, new Vector2(0f, 0f), new Vector2(610f, 300f), 420f, dim, 256);
        screen.gearC = Emblem(bg.transform, IconPainter.GearSmall, new Vector2(1f, 1f), new Vector2(-150f, -110f), 520f,
                              UITheme.Alpha(UITheme.Brass, 0.07f), 256);

        // 오른쪽 뒤의 큰 시계판 + 바늘 (오른쪽 · 위아래는 화면 밖으로 넘친다).
        // 글자는 왼쪽 단에 모아 두어 바늘이 글자를 가로지르지 않는다
        Color faint = UITheme.Alpha(UITheme.Brass, 0.16f);
        RectTransform clock = Emblem(bg.transform, IconPainter.ClockFace, center, new Vector2(560f, 0f), 1320f, faint, 512);
        screen.hourHand = Hand(clock, 250f, 14f, faint);
        screen.minuteHand = Hand(clock, 360f, 9f, faint);
        screen.secondHand = Hand(clock, 420f, 3f, UITheme.Alpha(UITheme.Enemy, 0.35f));
        RectTransform pin = UIBuilder.Rect("Pin", clock);
        pin.anchorMin = pin.anchorMax = pin.pivot = center;
        pin.sizeDelta = new Vector2(26f, 26f);
        Image pinImg = pin.gameObject.AddComponent<Image>();
        pinImg.sprite = ProceduralSprites.Circle();
        pinImg.color = UITheme.Alpha(UITheme.Brass, 0.45f);
        pinImg.raycastTarget = false;

        Image shade = UIBuilder.Panel("Shade", bg.transform, UITheme.Alpha(Color.black, 0.75f), false);
        shade.sprite = ProceduralSprites.VerticalFade();
        shade.type = Image.Type.Simple;
        shade.raycastTarget = false;
        UIBuilder.Place(shade.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 620f));

        // 왼쪽 단: 제목 → 이야기 이름 → 한 줄 소개 → 메뉴 목록 (모두 왼쪽 정렬, 같은 왼쪽 선)
        Vector2 left = new Vector2(0f, 0.5f);
        const float colLeft = 152f;

        Text big = UIBuilder.Label("Title", bg.transform, title, 112, UITheme.Brass, TextAnchor.MiddleLeft);
        big.fontStyle = FontStyle.Bold;
        big.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIBuilder.Place(big.rectTransform, left, left, left, new Vector2(colLeft - 8f, 304f), new Vector2(1300f, 152f));

        Text sub = UIBuilder.Label("Subtitle", bg.transform, subtitle, 40, UITheme.TextMain, TextAnchor.MiddleLeft);
        UIBuilder.Place(sub.rectTransform, left, left, left, new Vector2(colLeft, 200f), new Vector2(1000f, 56f));

        Text line = UIBuilder.Label("Tagline", bg.transform, "", 24, UITheme.TextMuted, TextAnchor.UpperLeft);   // 회색 소개 글은 두지 않는다
        line.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIBuilder.Place(line.rectTransform, left, left, left, new Vector2(colLeft, 136f), new Vector2(960f, 72f));

        // 메뉴: 같은 너비의 버튼을 위에서 아래로, 하는 일끼리 묶어 사이를 띄운다 (놀기 · 둘러보기 · 설정).
        // 주 버튼(이어하기, 없으면 스토리) 하나만 황동으로 채우고 나머지는 중립색. 글자는 모두 같은 왼쪽 선에.
        // 이어하기 · 무한 모드 옆에는 그 버튼이 이어 줄 것(어디까지 왔는지 · 최고 기록)을 적는다
        bool hasSave = continueInfo != null;
        bool hasEndless = endlessInfo != null;
        const float btnW = 384f, btnH = 48f, step = 56f, groupGap = UITheme.S4;
        float y = 64f;

        Button MenuButton(string id, string label, bool primary, Action onClick, string note)
        {
            int size = primary ? 28 : 24;
            Button b = UIBuilder.Button(id, bg.transform, label, primary ? UITheme.BrassFill : UITheme.InkSolid, size);
            UITheme.StyleButton(b, primary, size);
            Text t = b.GetComponentInChildren<Text>(true);
            if (t != null)
            {
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.offsetMin = new Vector2(UITheme.S6, 0f);
                t.rectTransform.offsetMax = new Vector2(-UITheme.S4, 0f);
            }
            UIBuilder.Place((RectTransform)b.transform, left, left, left, new Vector2(colLeft, y), new Vector2(btnW, primary ? btnH + UITheme.S2 : btnH));
            b.onClick.AddListener(() => onClick());
            if (!string.IsNullOrEmpty(note))
            {
                Text n = UIBuilder.Label(id + "Note", bg.transform, note, 20, UITheme.TextMuted, TextAnchor.MiddleLeft);
                UIBuilder.Place(n.rectTransform, left, left, left, new Vector2(colLeft + btnW + UITheme.S6, y), new Vector2(560f, btnH));
            }
            y -= primary ? step + UITheme.S2 : step;
            return b;
        }

        // 놀기
        if (hasSave) MenuButton("ContinueButton", "이어하기", true, Continue, continueInfo);
        screen.startButton = MenuButton("StartButton", "스토리 모드", !hasSave, Begin, null);
        if (hasEndless) MenuButton("EndlessButton", "무한 모드", false, Endless, endlessInfo);
        MenuButton("MultiButton", "멀티 모드", false, MultiLobby.Open, null);
        y -= groupGap;
        // 둘러보기 · 만들기
        MenuButton("CompendiumButton", "사전", false, () => CompendiumPanel.Open(bg.transform), null);
        MenuButton("EditorButton", "편집기", false, ContentEditor.Open, null);
        MenuButton("PvButton", "PV 모드", false, PvMode.Begin, null);
        if (hasEndless) MenuButton("RankingButton", "랭킹", false, () => RankingPanel.Open(bg.transform), null);
        y -= groupGap;
        // 설정 · 끝내기 (끝내기는 떨어뜨려 실수로 누르지 않게)
        MenuButton("SettingsButton", "설정", false, SettingsPanel.Open, null);
        MenuButton("QuitButton", "끝내기", false, Quit, null);

        Text version = UIBuilder.Label("Version", bg.transform, "v" + Application.version, 18, UITheme.TextDim, TextAnchor.LowerRight);
        UIBuilder.Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-UITheme.S8, UITheme.S6), new Vector2(300f, 28f));

        go.SetActive(false);
        return screen;
    }

    /// <summary>문양 스프라이트 한 장 (anchor 한 점 기준 배치)</summary>
    private static RectTransform Emblem(Transform parent, string kind, Vector2 anchor, Vector2 pos, float size, Color color, int texture)
    {
        RectTransform rt = UIBuilder.Rect(kind, parent);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(size, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = RouteIcons.Get(kind, texture);
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    /// <summary>시곗바늘: 가운데에서 위로 뻗은 막대 (부모 가운데를 축으로 돈다)</summary>
    private static RectTransform Hand(RectTransform clock, float length, float width, Color color)
    {
        RectTransform pivot = UIBuilder.Rect("Hand", clock);
        pivot.anchorMin = pivot.anchorMax = pivot.pivot = new Vector2(0.5f, 0.5f);
        pivot.sizeDelta = Vector2.zero;

        RectTransform bar = UIBuilder.Rect("Bar", pivot);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0.5f);
        bar.pivot = new Vector2(0.5f, 0.12f);   // 축 뒤로 조금 튀어나온 꼬리
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(width, length);
        Image img = bar.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return pivot;
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; IsOpen = false; }
    }
}
