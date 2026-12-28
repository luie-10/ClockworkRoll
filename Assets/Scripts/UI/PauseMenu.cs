using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 잠시 멈춤 메뉴 — 화면 오른쪽 위의 [메뉴] 버튼 또는 Esc · F10.
///   [계속하기] / [설정] / 튜토리얼 / [저장하고 나가기] (시작 화면으로 — 거기서 '이어하기'로 돌아온다) / [게임 끝내기]
/// 저장은 진행하는 동안 알아서 남는다 (챕터가 시작될 때 · 큰 싸움을 이긴 뒤 · 갈래길에서 칸 하나를 마칠 때).
/// 나가면 어디서부터 이어지는지를 모드와 장면마다 사실대로 적고, 저장되지 않는 판(대전 · 협동)은 나가기 전에 묻는다.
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
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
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
        Vector2 topLeft = new Vector2(0f, 1f);
        fitRect = UIFit.Wrap(dim.transform, new Vector2(WindowW, 560f));   // UI 크기를 키워도 화면 밖으로 잘리지 않게 (높이는 Layout이 안내 글에 맞춘다)
        windowRoot = fitRect.gameObject;
        dimImage = dim;
        Image window = UIBuilder.Panel("Window", fitRect, UITheme.Window);
        windowRect = window.rectTransform;
        UIBuilder.Place(windowRect, center, center, center, Vector2.zero, new Vector2(WindowW, 560f));

        UITheme.Elevate(window, 0.7f);

        Text title = UIBuilder.Label("Title", window.transform, "잠시 멈춤", 40, UITheme.Brass, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, topLeft, topLeft, topLeft, new Vector2(Pad, -32f), new Vector2(WindowW - Pad * 2f, 56f));

        noteText = UIBuilder.Label("Note", window.transform, "", 20, UITheme.TextMuted, TextAnchor.UpperLeft);
        noteText.lineSpacing = 1.15f;
        UIBuilder.Place(noteText.rectTransform, topLeft, topLeft, topLeft, new Vector2(Pad, -NoteTop), new Vector2(WindowW - Pad * 2f, 32f));
        UIPrefs.BindText(noteText, 20);

        // 버튼 묶음: 안내 글 바로 아래에 붙는다
        list = UIBuilder.Rect("List", window.transform);
        UIBuilder.Place(list, topLeft, topLeft, topLeft, new Vector2(Pad, -NoteTop - 56f), new Vector2(WindowW - Pad * 2f, ListH));
        Button Row(string id, string label, bool primary, float y, float h)
        {
            Button b = UIBuilder.Button(id, list, label, primary ? UITheme.BrassFill : UITheme.InkSolid, 26);
            UITheme.StyleButton(b, primary, 26);
            UIBuilder.Place((RectTransform)b.transform, topLeft, topLeft, topLeft, new Vector2(0f, -y), new Vector2(WindowW - Pad * 2f, h));
            return b;
        }

        Row("Resume", "계속하기", true, 0f, 64f).onClick.AddListener(() => SetOpen(false));
        // 설정: 그래픽 · 화면 · 소리 (UI 스타일 · 크기 · 음량도 여기로 모았다)
        Row("Settings", "설정", false, 76f, 56f).onClick.AddListener(SettingsPanel.Open);
        Button quit = Row("SaveAndQuit", "저장하고 나가기", false, 224f, 56f);
        quitLabel = quit.GetComponentInChildren<Text>(true);
        quit.onClick.AddListener(() => Quit(false));
        Row("QuitToDesktop", "게임 끝내기", false, 292f, 56f).onClick.AddListener(() => Quit(true));

        // 튜토리얼: 켬 / 끔 (켤 때는 본 설명도 처음부터 다시)
        Text tutLabel = UIBuilder.Label("Tutorial Label", list, "튜토리얼", 22, UITheme.TextMain, TextAnchor.MiddleLeft);
        UIBuilder.Place(tutLabel.rectTransform, topLeft, topLeft, topLeft, new Vector2(0f, -148f), new Vector2(240f, 48f));
        Button tut = UIBuilder.Button("Tutorial", list, "", UITheme.InkSolid, 22);
        UITheme.StyleButton(tut, false, 22);
        UIBuilder.Place((RectTransform)tut.transform, Vector2.one, Vector2.one, Vector2.one, new Vector2(0f, -148f), new Vector2(184f, 48f));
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

    private const float WindowW = 560f, Pad = 40f, NoteTop = 100f, ListH = 348f;
    private RectTransform fitRect, windowRect, list;
    private Text quitLabel;

    /// <summary>안내 글이 몇 줄이든 버튼이 그 아래에 붙고 창 높이가 따라간다</summary>
    private void Layout()
    {
        float note = Mathf.Max(28f, noteText.preferredHeight);
        noteText.rectTransform.sizeDelta = new Vector2(WindowW - Pad * 2f, note);
        list.anchoredPosition = new Vector2(Pad, -NoteTop - note - 24f);
        Vector2 size = new Vector2(WindowW, NoteTop + note + 24f + ListH + Pad);
        windowRect.sizeDelta = size;
        fitRect.sizeDelta = size;
        fitRect.GetComponent<UIFit>().size = size;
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // F8: UI 스타일 기본 ↔ 픽셀 (어느 화면에서나 바로 비교할 수 있게). 플레이어는 설정에서 고른다
        if (Input.GetKeyDown(KeyCode.F8))
        {
            PixelStyle.Toggle();
            ShowToast(PixelStyle.On ? "UI 스타일: 픽셀  (F8 = 기본으로)" : "UI 스타일: 기본  (F8 = 픽셀로)", 1.6f);
        }
#endif
        if (toast != null && toastTime > 0f)
        {
            toastTime -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // 한 프레임이 길게 멈춰도(로딩 · 창 전환) 알림이 보이기 전에 사라지지 않게
            toast.color = UITheme.Alpha(UITheme.BrassBright, Mathf.Clamp01(toastTime / 0.25f));   // 마지막 0.25초 동안 사라진다
            if (toastTime <= 0f) toast.gameObject.SetActive(false);
        }

        bool available = Available();
        HudLayout.SetMenuInBattle(GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Battle && !VictoryScreen.IsOpen);
        if (openButton.activeSelf != (available && !panel.activeSelf)) openButton.SetActive(available && !panel.activeSelf);

        // 덱 보기처럼 Esc를 먼저 쓰는 창이 떠 있으면 Esc로는 메뉴가 안 열린다 — 그때는 F10을 알려 준다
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
        if (SettingsPanel.IsOpen || settingsWasOpen || ConfirmBox.IsOpen) return;   // 설정 창과 확인 창이 먼저 Esc를 쓴다 (한 번에 둘 다 닫히지 않게)
        if (GameManager.Instance.Leaving) return;
        if (Input.GetKeyDown(KeyCode.F10)) SetOpen(!panel.activeSelf);
        else if (Input.GetKeyDown(KeyCode.Escape))
        {
            // Esc: 열려 있으면 닫는다. 닫혀 있으면 — Esc를 먼저 쓰는 창(덱 보기 · 시계판 · 승리 화면 · 확인 창)이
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
        return DeckViewer.IsOpen || ClockDial.IsOpen || VictoryScreen.IsOpen || ConfirmBox.IsOpen;
    }

    private System.Action refreshOnOpen;

    private void SetOpen(bool open)
    {
        if (panel.activeSelf == open) return;
        panel.SetActive(open);
        GameTime.Pause(this, open && !MultiSession.Active);   // 열려 있는 동안 전투 · 대사가 흘러가지 않게 (멀티는 멈추지 않는다)

        if (open && refreshOnOpen != null) refreshOnOpen();
        GameManager gm = GameManager.Instance;
        if (!open || gm == null) return;
        noteText.text = (gm.IsEndless ? $"무한 모드 {gm.EndlessLoop}회차\n제약: {gm.ConstraintSummary()}\n" : "") + LeaveNote(gm);
        quitLabel.text = MultiSession.IsDuel ? "대전에서 나가기" : GameManager.IsTestBattle ? "시험 전투 끝내기"
                       : !gm.SavesRun ? "모험에서 나가기" : SaveSystem.LastWriteOk ? "저장하고 나가기" : "나가기";
        Layout();
    }

    /// <summary>지금 나가면 무엇이 남고 무엇이 사라지는가</summary>
    private static string LeaveNote(GameManager gm)
    {
        if (MultiSession.IsDuel) return "나가면 이 대전은 끝난다.";
        if (GameManager.IsTestBattle) return "시험 전투는 저장되지 않는다.";
        if (!gm.SavesRun) return "함께하는 모험은 저장되지 않는다. 나가면 내 모험은 여기서 끝난다.";
        if (!SaveSystem.LastWriteOk) return $"<color={UITheme.HexBad}>마지막 저장에 실패했다.</color> 나가면 그 앞에 저장된 곳부터 이어진다.";
        switch (gm.State)
        {
            case GameManager.GameState.Battle: return "지금 나가면 이 전투를 시작하기 전부터 이어진다.";
            case GameManager.GameState.Story:  return "지금 나가면 이 장면의 처음부터 이어진다.";
            default: return RouteScreen.SavedHere ? "여기까지 저장되어 있다." : "지금 나가면 이 칸에 들어오기 전부터 이어진다.";
        }
    }

    /// <summary>시작 화면으로 / 바탕 화면으로. 잃는 것이 있거나 게임을 끄는 것이면 먼저 묻는다</summary>
    private void Quit(bool desktop)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Leaving) return;
        bool loses = !GameManager.IsTestBattle && (!gm.SavesRun || !SaveSystem.LastWriteOk);
        System.Action go = () => { if (desktop) GameManager.QuitToDesktop(); else gm.QuitToTitle(); };
        if (!desktop && !loses) { go(); return; }
        ConfirmBox.Open(desktop ? "게임을 끝낸다" : "시작 화면으로 나간다", LeaveNote(gm), desktop ? "끝내기" : "나가기", go, loses);
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            GameTime.Pause(this, false);
        }
    }
}
