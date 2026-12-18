using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 잠시 멈춤 메뉴 — 화면 오른쪽 위의 [메뉴] 버튼 또는 Esc · F10.
///   [계속하기] / [저장하고 나가기] (시작 화면으로 — 거기서 '이어하기'로 돌아온다)
/// 저장은 진행하는 동안 알아서 남는다 (챕터가 시작될 때 · 갈래길에서 칸 하나를 마칠 때).
/// 전투 한복판에서 나가면 그 전투를 시작하기 전 지점부터 이어진다 — 메뉴에 그렇게 적어 둔다.
/// 직접 붙일 필요 없음 — GameManager가 PauseMenu.Ensure()로 만든다 (전용 Canvas).
/// </summary>
public class PauseMenu : MonoBehaviour
{
    private const int SortingOrder = 850;   // 게임 UI 전부의 위, 시작 화면(900) · 로딩 화면(950) 아래

    private static PauseMenu instance;

    /// <summary>메뉴 창이 열려 있는 동안 true</summary>
    public static bool IsOpen { get { return instance != null && instance.panel.activeSelf; } }

    private GameObject panel, openButton;
    private Text openLabel;
    private Text noteText;

    public static void Ensure()
    {
        if (instance != null || !Application.isPlaying) return;

        GameObject go = new GameObject("PauseMenuCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        instance = go.AddComponent<PauseMenu>();
        instance.Build(go.transform);
    }

    private void Build(Transform canvas)
    {
        // 오른쪽 위의 작은 버튼
        Button open = UIBuilder.Button("MenuButton", canvas, "메뉴 (Esc)", UITheme.InkSolid, 20);
        UITheme.StyleButton(open, false, 20);
        HudLayout.Put(HudLayout.Part.Menu, (RectTransform)open.transform, Vector2.zero, new Vector2(152f, 44f));
        open.onClick.AddListener(() => SetOpen(true));
        openButton = open.gameObject;

        // 어두운 바탕 + 가운데 창
        Image dim = UIBuilder.Panel("Dim", canvas, UITheme.Scrim, false);
        dim.sprite = null;
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;   // 뒤의 게임 화면을 누르지 못하게
        panel = dim.gameObject;

        Vector2 center = new Vector2(0.5f, 0.5f);
        RectTransform fit = UIFit.Wrap(dim.transform, new Vector2(560f, 580f));   // UI 크기를 키워도 화면 밖으로 잘리지 않게
        windowRoot = fit.gameObject;
        dimImage = dim;
        Image window = UIBuilder.Panel("Window", fit, UITheme.Window);
        UIBuilder.Place(window.rectTransform, center, center, center, Vector2.zero, new Vector2(560f, 528f));

        UITheme.Elevate(window, 0.7f);

        Text title = UIBuilder.Label("Title", window.transform, "잠시 멈춤", 40, UITheme.Brass, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(0f, 56f));

        noteText = UIBuilder.Label("Note", window.transform, "", 20, UITheme.TextMuted, TextAnchor.MiddleCenter);
        UIBuilder.Place(noteText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(-60f, 64f));

        Button resume = UIBuilder.Button("Resume", window.transform, "계속하기", UITheme.BrassFill, 28);
        UITheme.StyleButton(resume, true, 28);
        UIBuilder.Place((RectTransform)resume.transform, center, center, center, new Vector2(0f, 46f), new Vector2(380f, 72f));
        resume.onClick.AddListener(() => SetOpen(false));

        // 설정: 그래픽 · 화면 · 소리 (UI 스타일 · 크기 · 음량도 여기로 모았다)
        Button settings = UIBuilder.Button("Settings", window.transform, "설정", UITheme.InkSolid, 26);
        UITheme.StyleButton(settings, false, 26);
        UIBuilder.Place((RectTransform)settings.transform, center, center, center, new Vector2(0f, -38f), new Vector2(380f, 64f));
        settings.onClick.AddListener(SettingsPanel.Open);

        Button quit = UIBuilder.Button("SaveAndQuit", window.transform, "저장하고 나가기", UITheme.InkSolid, 26);
        UITheme.StyleButton(quit, false, 26);
        UIBuilder.Place((RectTransform)quit.transform, center, center, center, new Vector2(0f, -114f), new Vector2(380f, 64f));
        quit.onClick.AddListener(SaveAndQuit);

        // 튜토리얼: 켬 / 끔 (켤 때는 본 설명도 처음부터 다시)
        Text tutLabel = UIBuilder.Label("Tutorial Label", window.transform, "튜토리얼", 22, UITheme.TextMain, TextAnchor.MiddleLeft);
        UIBuilder.Place(tutLabel.rectTransform, center, center, center, new Vector2(-94f, -200f), new Vector2(192f, 44f));
        Button tut = UIBuilder.Button("Tutorial", window.transform, "", UITheme.InkSolid, 22);
        UITheme.StyleButton(tut, false, 22);
        UIBuilder.Place((RectTransform)tut.transform, center, center, center, new Vector2(98f, -200f), new Vector2(184f, 44f));
        Text tutValue = tut.GetComponentInChildren<Text>();
        System.Action refreshTut = () => { if (tutValue != null) tutValue.text = TutorialCoach.Enabled ? "켬" : "끔"; };
        refreshTut();
        refreshOnOpen = refreshTut;   // 설명 상자에서 껐을 수도 있으니 열 때마다 다시 읽는다
        tut.onClick.AddListener(() =>
        {
            if (TutorialCoach.Enabled) TutorialCoach.Enabled = false;
            else TutorialCoach.ResetProgress();   // 다시 켜면 처음부터 다시 보여 준다
            refreshTut();
        });

        UIPop.Ensure(panel, 1f, 0.16f);
        UIPop.Ensure(window.gameObject, 0.95f, 0.18f);
        panel.SetActive(false);

        // 화면 위쪽 가운데에 잠깐 뜨는 알림 (F8로 스타일을 바꿨을 때)
        toast = UIBuilder.Label("Toast", canvas, "", 24, UITheme.BrassBright, TextAnchor.MiddleCenter);
        UIBuilder.Place(toast.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(1000f, 72f));   // 긴 알림은 두 줄까지
        toast.raycastTarget = false;
        toast.horizontalOverflow = HorizontalWrapMode.Wrap;
        Canvas toastCanvas = toast.gameObject.AddComponent<Canvas>();   // 시작 화면(900) · 로딩 화면(950) 위에서도 보이게
        toastCanvas.overrideSorting = true;
        toastCanvas.sortingOrder = 960;
        UIPrefs.BindText(toast, 24);
        toast.gameObject.SetActive(false);
    }

    private GameObject windowRoot;
    private Image dimImage;

    /// <summary>전투 화면 배치를 고치는 동안 멈춤 창을 감춘다 (열린 상태는 그대로라 게임은 계속 멈춰 있다)</summary>
    public static void Cover(bool covered)
    {
        if (instance == null) return;
        instance.windowRoot.SetActive(!covered);
        instance.dimImage.enabled = !covered;
    }

    private Text toast;
    private float toastTime;

    private void ShowToast(string message, float seconds)
    {
        if (toast == null) return;
        toast.text = message;
        toast.gameObject.SetActive(true);
        toastTime = seconds;
    }

    /// <summary>화면 위쪽 가운데에 잠깐 뜨는 알림 (다른 기능이 쓴다). seconds = 떠 있는 시간</summary>
    public static void Toast(string message, float seconds = 1.6f)
    {
        if (instance == null) Ensure();
        if (instance != null) instance.ShowToast(message, seconds);
    }


    /// <summary>메뉴를 쓸 수 있는 때인가 (시작 · 로딩 · 결과 화면에서는 숨긴다)</summary>
    private static bool Available()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || TitleScreen.IsOpen || LoadingScreen.IsOpen) return false;
        return gm.State != GameManager.GameState.GameOver && gm.State != GameManager.GameState.Clear;
    }

    void Update()
    {
        // F8: UI 스타일 기본 ↔ 픽셀 (어느 화면에서나 바로 비교할 수 있게)
        if (Input.GetKeyDown(KeyCode.F8))
        {
            PixelStyle.Toggle();
            ShowToast(PixelStyle.On ? "UI 스타일: 픽셀  (F8 = 기본으로)" : "UI 스타일: 기본  (F8 = 픽셀로)", 1.6f);
        }
        if (toast != null && toastTime > 0f)
        {
            toastTime -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // 한 프레임이 길게 멈춰도(로딩 · 창 전환) 알림이 보이기 전에 사라지지 않게
            toast.color = UITheme.Alpha(UITheme.BrassBright, Mathf.Clamp01(toastTime / 0.25f));   // 마지막 0.25초 동안 사라진다
            if (toastTime <= 0f) toast.gameObject.SetActive(false);
        }

        bool available = Available();
        HudLayout.SetMenuInBattle(GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Battle && !VictoryScreen.IsOpen);
        if (openButton.activeSelf != (available && !panel.activeSelf)) openButton.SetActive(available && !panel.activeSelf);

        // 대사 · 덱 보기처럼 Esc를 먼저 쓰는 창이 떠 있으면 Esc로는 메뉴가 안 열린다 — 그때는 F10을 알려 준다
        if (openLabel == null) openLabel = openButton.GetComponentInChildren<Text>(true);
        if (openLabel != null)
        {
            string want = OthersWantEsc() ? "메뉴 (F10)" : "메뉴 (Esc)";
            if (openLabel.text != want) openLabel.text = want;
        }

        if (!available)
        {
            if (panel.activeSelf) SetOpen(false);
            return;
        }
        if (SettingsPanel.IsOpen || settingsWasOpen) return;   // 설정 창이 먼저 Esc를 쓴다 (한 번에 둘 다 닫히지 않게)
        if (Input.GetKeyDown(KeyCode.F10)) SetOpen(!panel.activeSelf);
        else if (Input.GetKeyDown(KeyCode.Escape))
        {
            // Esc: 열려 있으면 닫는다. 닫혀 있으면 — Esc를 먼저 쓰는 창(대사 · 덱 보기 · 시계판 · 승리 화면)이
            // 이번 프레임에도, 직전 프레임에도 없을 때만 연다 (Update 순서와 상관없이 한 번의 Esc가 두 번 쓰이지 않게)
            if (panel.activeSelf) { SetOpen(false); escFrame = Time.frameCount; }
            else if (!othersWantedEsc && !OthersWantEsc()) { SetOpen(true); escFrame = Time.frameCount; }
        }
    }

    void LateUpdate()
    {
        othersWantedEsc = OthersWantEsc();
        settingsWasOpen = SettingsPanel.IsOpen;
    }

    private bool othersWantedEsc, settingsWasOpen;
    private int escFrame = -1;

    /// <summary>이번 프레임의 Esc를 멈춤 메뉴가 썼다 — 다른 창은 이 Esc에 반응하지 않는다</summary>
    public static bool EscConsumed { get { return instance != null && instance.escFrame == Time.frameCount; } }

    /// <summary>다른 곳이 Esc를 받아야 하는 상태인가 (그동안은 멈춤 메뉴가 Esc로 열리지 않는다)</summary>
    private static bool OthersWantEsc()
    {
        return DeckViewer.IsOpen || ClockDial.IsOpen || VictoryScreen.IsOpen
            || (DialogueManager.Instance != null && DialogueManager.Instance.IsPlaying);
    }

    private System.Action refreshOnOpen;

    private void SetOpen(bool open)
    {
        if (panel.activeSelf == open) return;
        panel.SetActive(open);
        Time.timeScale = open && !MultiSession.Active ? 0f : 1f;   // 열려 있는 동안 전투 · 대사가 흘러가지 않게 (멀티는 멈추지 않는다)

        if (open && refreshOnOpen != null) refreshOnOpen();
        if (open && GameManager.Instance != null && GameManager.Instance.IsEndless)
            noteText.text = $"무한 모드 {GameManager.Instance.EndlessLoop}회차 · 제약: {GameManager.Instance.ConstraintSummary()}\n무한 모드는 저장되지 않는다. 나가면 이번 도전은 끝난다.";
        else if (open && GameManager.Instance != null)
        {
            noteText.text = GameManager.Instance.State == GameManager.GameState.Battle
                ? $"지금 나가면 <color={UITheme.HexBrass}>이 전투를 시작하기 전</color>부터 이어진다.\n(전투 한복판은 저장되지 않는다)"
                : "여기까지의 진행은 저장되어 있다.";
        }
    }

    private void SaveAndQuit()
    {
        Time.timeScale = 1f;
        if (GameManager.Instance != null) GameManager.Instance.QuitToTitle();
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            Time.timeScale = 1f;
        }
    }
}
