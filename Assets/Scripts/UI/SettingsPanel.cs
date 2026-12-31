using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설정 창 — 탭 다섯: 그래픽 · 화면 · UI · 소리 · 조작. 시작 화면의 [설정]과 일시정지 메뉴의 [설정]에서 연다.
///   그래픽 : 품질 단계 · 화면 효과 · 그림자 · 조명 수 · 충격 이펙트 · 계단 현상 제거
///   화면   : 화면 모드 · 해상도 · 프레임 제한 · 수직 동기 · 화면 흔들림 · 번쩍임 줄이기 · FPS 표시
///   UI     : 전투 화면 배치(HudEditor) · 스타일(픽셀 · 기본) · UI 크기 · 글자 크기 · 판 진하기 · 또렷한 테두리
///   소리   : 전체 · 효과음 · 배경음(음악 · 환경음) 크기 + 효과음 들어 보기 + 창을 벗어나면 끄기
///   조작   : 전투 배속 + 키 목록 + 기록 폴더 열기
/// 줄마다 왼쪽에 이름, 오른쪽에 누를 때마다 다음 값으로 넘어가는 버튼 (크기는 [−] 값 [+]).
/// 줄에 마우스를 올리면 그 줄이 밝아지고, 창 아래 한 자리에 그 설정의 설명이 나온다.
/// 바꾸는 즉시 적용 · 저장된다. Esc 또는 [닫기]로 닫는다.
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    private const int SortingOrder = 920;   // 시작 화면(900) · 일시정지(850) 위, 로딩 화면(950) 아래

    private static SettingsPanel instance;
    public static bool IsOpen => HudEditor.IsOpen || (instance != null && instance.gameObject.activeSelf);

    private static bool covered;

    /// <summary>전투 화면 배치를 고치는 동안 창을 감췄다가 다시 연다</summary>
    public static void Cover(bool cover)
    {
        if (instance == null) { covered = false; return; }
        if (cover) { covered = instance.gameObject.activeSelf; instance.gameObject.SetActive(false); }
        else if (covered) { covered = false; Open(); }
    }

    private readonly List<Action> refreshers = new List<Action>();
    private readonly List<GameObject> pages = new List<GameObject>();
    private readonly List<Button> tabs = new List<Button>();
    private Text noteText;
    private int page;
    private float refreshAt;

    public static void Open()
    {
        if (instance == null) instance = Create();
        instance.gameObject.SetActive(true);
        instance.ShowPage(instance.page);
        instance.RefreshAll();
    }

    public static void Close()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    void Update()
    {
        if (keepBox != null) { TickKeep(); return; }   // 유지할지 묻는 동안 Esc는 되돌리기
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        // 단축키(F8 스타일 · Ctrl +/- 크기)로 바뀐 값도 따라가게 가끔 다시 읽는다
        if (Time.unscaledTime >= refreshAt) { refreshAt = Time.unscaledTime + 0.25f; RefreshAll(); }
    }

    void OnDisable()
    {
        if (keepBox != null) Keep(false);   // 확인 없이 창이 닫히면 되돌린다
    }

    void OnDestroy()
    {
        GraphicsOptions.Changed -= RefreshAll;
        PixelStyle.Changed -= RefreshAll;
        if (instance == this) instance = null;
    }

    private void RefreshAll()
    {
        foreach (Action a in refreshers) a();
    }

    private void ShowPage(int i)
    {
        page = Mathf.Clamp(i, 0, pages.Count - 1);
        for (int k = 0; k < pages.Count; k++)
        {
            pages[k].SetActive(k == page);
            UITheme.StyleToggle(tabs[k], k == page, 24);   // 꽉 찬 황동은 [닫기] 하나만
        }
        if (noteText != null) noteText.text = "";
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private static SettingsPanel Create()
    {
        GameObject go = new GameObject("SettingsCanvas");
        DontDestroyOnLoad(go);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        SettingsPanel p = go.AddComponent<SettingsPanel>();

        Image dim = UIBuilder.Panel("Dim", go.transform, UITheme.Scrim, false);
        dim.sprite = null;
        dim.raycastTarget = true;
        UIBuilder.Stretch(dim.rectTransform);

        Vector2 center = new Vector2(0.5f, 0.5f), tl = new Vector2(0f, 1f);
        Vector2 size = new Vector2(860f, 792f);
        RectTransform fit = UIFit.Wrap(dim.transform, size);   // UI 크기를 키워도 화면 밖으로 잘리지 않게
        Image window = UIBuilder.Panel("Window", fit, UITheme.Window);
        UIBuilder.Place(window.rectTransform, center, center, center, Vector2.zero, size);
        UITheme.Elevate(window, 0.7f);

        Text title = UIBuilder.Label("Title", window.transform, "설정", 40, UITheme.Brass, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, tl, tl, tl, new Vector2(48f, -28f), new Vector2(300f, 56f));

        // 탭 (고른 탭은 황동 글자)
        string[] names = { "그래픽", "화면", "UI", "소리", "조작" };
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            Button tab = UIBuilder.Button("Tab " + names[i], window.transform, names[i], UITheme.InkSolid, 24);
            UIBuilder.Place((RectTransform)tab.transform, tl, tl, tl, new Vector2(48f + i * 156f, -96f), new Vector2(140f, 48f));
            tab.onClick.AddListener(() => p.ShowPage(k));
            p.tabs.Add(tab);

            RectTransform pg = UIBuilder.Rect("Page " + names[i], window.transform);
            pg.anchorMin = Vector2.zero; pg.anchorMax = Vector2.one; pg.offsetMin = Vector2.zero; pg.offsetMax = Vector2.zero;
            p.pages.Add(pg.gameObject);
        }
        Image rule = UIBuilder.Panel("Tab Rule", window.transform, UITheme.BrassLine, false);
        rule.sprite = null;
        rule.raycastTarget = false;
        UIBuilder.Place(rule.rectTransform, tl, new Vector2(1f, 1f), tl, new Vector2(48f, -152f), new Vector2(-96f, 1f));

        // ── 그래픽 ──
        Transform g = p.pages[0].transform;
        float y = -176f;
        p.Row(g, "품질 단계", "아래 다섯 가지를 한꺼번에 맞춘다", ref y,
            () => GraphicsOptions.Quality == GraphicsOptions.Preset.Low ? "낮음" : GraphicsOptions.Quality == GraphicsOptions.Preset.Medium ? "보통"
                : GraphicsOptions.Quality == GraphicsOptions.Preset.High ? "높음" : "직접",
            () => GraphicsOptions.SetPreset(GraphicsOptions.Quality == GraphicsOptions.Preset.Low ? GraphicsOptions.Preset.Medium
                : GraphicsOptions.Quality == GraphicsOptions.Preset.Medium ? GraphicsOptions.Preset.High : GraphicsOptions.Preset.Low));
        p.Row(g, "화면 효과", "빛 번짐, 색 보정, 필름 입자. 가장 무겁다", ref y,
            () => GraphicsOptions.PostFX ? "켬" : "끔", () => GraphicsOptions.SetPostFX(!GraphicsOptions.PostFX));
        p.Row(g, "그림자", "가로등 · 용광로 불빛이 드리우는 그림자", ref y,
            () => GraphicsOptions.Shadows == 0 ? "끔" : GraphicsOptions.Shadows == 1 ? "단순" : "부드럽게",
            () => GraphicsOptions.SetShadows((GraphicsOptions.Shadows + 1) % 3));
        p.Row(g, "조명 수", "한 물체를 동시에 비추는 불빛 수", ref y,
            () => GraphicsOptions.LightCount + "개", () => GraphicsOptions.SetLightCount(Next(GraphicsOptions.LightCounts, GraphicsOptions.LightCount)));
        p.Row(g, "충격 이펙트", "맞물림 · 충격 때 튀는 불꽃과 번쩍임", ref y,
            () => GraphicsOptions.Effects == 0 ? "적게" : GraphicsOptions.Effects == 1 ? "보통" : "많이",
            () => GraphicsOptions.SetEffects((GraphicsOptions.Effects + 1) % 3));
        p.Row(g, "계단 현상 제거", "3D 배경 모서리를 매끄럽게 (MSAA)", ref y,
            () => GraphicsOptions.AntiAliasing == 0 ? "끔" : GraphicsOptions.AntiAliasing + "배",
            () => GraphicsOptions.SetAntiAliasing(Next(GraphicsOptions.AntiAliasLevels, GraphicsOptions.AntiAliasing)));

        // ── 화면 ──
        Transform s = p.pages[1].transform;
        y = -176f;
        string buildOnly = Application.isEditor ? "빌드한 게임에서만 바뀐다" : "";
        p.Row(s, "화면 모드", buildOnly, ref y,
            () => GraphicsOptions.Fullscreen ? "전체 화면" : "창",
            () => p.ChangeScreen(!GraphicsOptions.Fullscreen, GraphicsOptions.ResolutionWidth, GraphicsOptions.ResolutionHeight));
        p.Row(s, "해상도", buildOnly, ref y,
            () => GraphicsOptions.ResolutionWidth > 0 ? $"{GraphicsOptions.ResolutionWidth} × {GraphicsOptions.ResolutionHeight}" : "모니터 그대로",
            () =>
            {
                List<Resolution> res = GraphicsOptions.Resolutions();
                int i = res.FindIndex(r => r.width == GraphicsOptions.ResolutionWidth && r.height == GraphicsOptions.ResolutionHeight) + 1;
                bool native = i >= res.Count;
                p.ChangeScreen(GraphicsOptions.Fullscreen, native ? 0 : res[i].width, native ? 0 : res[i].height);
            });
        p.Row(s, "프레임 제한", "낮출수록 노트북 발열 · 배터리가 줄어든다", ref y,
            () => GraphicsOptions.VSync ? "수직 동기" : GraphicsOptions.FrameCap <= 0 ? "제한 없음" : GraphicsOptions.FrameCap + " FPS",
            () =>
            {
                if (GraphicsOptions.VSync) GraphicsOptions.SetVSync(false);   // 수직 동기 중에는 먼저 제한을 직접 고르는 쪽으로
                else GraphicsOptions.SetFrameCap(Next(GraphicsOptions.FrameCaps, GraphicsOptions.FrameCap));
            });
        p.Row(s, "수직 동기", "켜면 화면 찢어짐이 없고 모니터 주사율에 맞춘다", ref y,
            () => GraphicsOptions.VSync ? "켬" : "끔", () => GraphicsOptions.SetVSync(!GraphicsOptions.VSync));
        p.Row(s, "화면 흔들림", "큰 충격 때 카메라가 흔들린다", ref y,
            () => GraphicsOptions.CameraShake ? "켬" : "끔", () => GraphicsOptions.SetCameraShake(!GraphicsOptions.CameraShake));
        p.Row(s, "번쩍임 줄이기", "보스 연출의 번쩍임과 흔들림, 맞물림 빛, 무대 충격을 약하게", ref y,
            () => GraphicsOptions.ReduceFlash ? "켬" : "끔", () => GraphicsOptions.SetReduceFlash(!GraphicsOptions.ReduceFlash));
        p.Row(s, "FPS 표시", "왼쪽 아래에 초당 프레임과 프레임 시간", ref y,
            () => GraphicsOptions.ShowFps ? "켬" : "끔", () => GraphicsOptions.SetShowFps(!GraphicsOptions.ShowFps));

        // ── UI ──
        Transform u = p.pages[2].transform;
        y = -176f;
        p.Row(u, "전투 화면 배치", "손패, 시계판, 버튼을 끌어서 옮기고 크기를 바꾼다", ref y,
            () => HudLayout.IsDefault ? "편집하기" : "편집하기 (바뀜)", HudEditor.Open);
        p.Row(u, "UI 스타일", "판, 테두리, 시계판을 픽셀로 그릴지 매끈하게 그릴지 (F8)", ref y,
            () => PixelStyle.On ? "픽셀" : "기본", PixelStyle.Toggle);
        p.Stepper(u, "UI 크기", "판과 글자를 함께 키운다 (Ctrl과 + 또는 -). 지도처럼 꽉 찬 화면은 110%까지", ref y,
            () => Percent(UIScale.Value), d => UIScale.Value += d * UIScale.Step,
            d => d < 0 ? UIScale.Value > UIScale.Min + 0.01f : UIScale.Value < UIScale.Max - 0.01f);
        p.Stepper(u, "글자 크기", "카드, 설명창, 머리 위 이름표, 대사, 알림의 글자만 키운다", ref y,
            () => Percent(UIPrefs.TextScale), d => UIPrefs.TextScale += d * UIPrefs.TextStep,
            d => d < 0 ? UIPrefs.TextScale > UIPrefs.TextMin + 0.01f : UIPrefs.TextScale < UIPrefs.TextMax - 0.01f);
        p.Stepper(u, "판 진하기", "전투 화면 위의 판이 뒤 배경을 얼마나 가리는지", ref y,
            () => UIPrefs.StrongEdges ? "100%" : Percent(UIPrefs.PanelOpacity), d => UIPrefs.PanelOpacity += d * UIPrefs.PanelStep,
            d => !UIPrefs.StrongEdges && (d < 0 ? UIPrefs.PanelOpacity > UIPrefs.PanelMin + 0.01f : UIPrefs.PanelOpacity < UIPrefs.PanelMax - 0.01f));
        p.Row(u, "또렷한 테두리", "전투 화면 판의 바탕을 막고 테두리를 밝게 해서 윤곽이 잘 보인다", ref y,
            () => UIPrefs.StrongEdges ? "켬" : "끔", () => UIPrefs.StrongEdges = !UIPrefs.StrongEdges);

        // ── 소리 ──
        Transform a = p.pages[3].transform;
        y = -176f;
        p.Stepper(a, "전체", "모든 소리의 크기", ref y,
            () => Mathf.RoundToInt(AudioDirector.MasterVolume * 100f) + "%",
            d => AudioDirector.MasterVolume = Step10(AudioDirector.MasterVolume, d));
        p.Stepper(a, "효과음", "맞물림, 충격, 시계, 버튼", ref y,
            () => Mathf.RoundToInt(Sfx.Volume * 100f) + "%",
            d => { Sfx.Volume = Step10(Sfx.Volume, d); Sfx.Play(SfxId.Tock); });
        p.Stepper(a, "배경음", "음악과 비, 바람, 물 같은 환경음", ref y,
            () => Mathf.RoundToInt(AudioDirector.MusicVolume * 100f) + "%",
            d => AudioDirector.MusicVolume = Step10(AudioDirector.MusicVolume, d));
        int sample = 0;
        SfxId[] samples = { SfxId.Clash, SfxId.HitBlunt, SfxId.Guard, SfxId.HitSlash, SfxId.ClockStart, SfxId.Buff, SfxId.Debuff, SfxId.Heal, SfxId.Chime, SfxId.Break };
        p.Row(a, "효과음 들어 보기", "누를 때마다 다른 효과음 (같은 소리도 칠 때마다 조금씩 다르다)", ref y,
            () => SampleName(samples[sample % samples.Length]),
            () => { Sfx.Play(samples[sample % samples.Length]); sample++; });
        p.Row(a, "창을 벗어나면 끄기", "다른 창을 보는 동안 소리를 멈춘다", ref y,
            () => FocusMute.On ? "켬" : "끔", () => FocusMute.On = !FocusMute.On);

        // ── 조작 ──
        Transform c = p.pages[4].transform;
        y = -176f;
        p.Row(c, "전투 배속", "시계가 도는 빠르기", ref y,
            () => GameTime.Speed + "배", () => GameTime.NextSpeed());
        p.Row(c, "기력을 다 쓰면 진행", "낼 태엽판이 없으면 잠시 뒤 시계가 돈다. 그 사이 시계판을 열면 멈춘다", ref y,
            () => AutoAdvance.On ? "켬" : "끔", () => AutoAdvance.On = !AutoAdvance.On);
        p.KeyList(c, y);

        // 설명은 창 아래 한 자리에서만: 마우스를 올린 줄의 것
        p.noteText = UIBuilder.Label("Note", window.transform, "", 20, UITheme.TextMuted, TextAnchor.MiddleCenter);
        UIBuilder.Place(p.noteText.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(-96f, 32f));

        Button close = UIBuilder.Button("Close", window.transform, "닫기", UITheme.BrassFill, 26);
        UITheme.StyleButton(close, true, 26);
        UIBuilder.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(300f, 60f));
        close.onClick.AddListener(Close);

        Button reset = UIBuilder.Button("Reset", window.transform, "처음으로", UITheme.InkSolid, 22);
        UITheme.StyleButton(reset, false, 22);
        UIBuilder.Place((RectTransform)reset.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(48f, 34f), new Vector2(160f, 48f));
        reset.onClick.AddListener(p.ResetPage);

        UIPop.Ensure(window.gameObject, 0.95f, 0.16f);
        GraphicsOptions.Changed += p.RefreshAll;
        PixelStyle.Changed += p.RefreshAll;
        p.ShowPage(0);
        go.SetActive(false);
        return p;
    }

    // ─────────────────────────── 처음으로 ───────────────────────────

    /// <summary>지금 보고 있는 탭만 처음 값으로</summary>
    private void ResetPage()
    {
        switch (page)
        {
            case 0: GraphicsOptions.SetPreset(GraphicsOptions.Recommended); break;
            case 1:
                GraphicsOptions.SetFrameCap(60);
                GraphicsOptions.SetVSync(true);
                GraphicsOptions.SetCameraShake(true);
                GraphicsOptions.SetReduceFlash(false);
                GraphicsOptions.SetShowFps(false);
                if (!GraphicsOptions.Fullscreen || GraphicsOptions.ResolutionWidth > 0) ChangeScreen(true, 0, 0);
                break;
            case 2:
                UIScale.Value = 1f;
                UIPrefs.ResetAll();
                HudLayout.ResetAll();
                break;
            case 3:
                AudioDirector.MasterVolume = 1f;
                Sfx.Volume = 0.8f;
                AudioDirector.MusicVolume = 0.6f;
                FocusMute.On = false;
                break;
            default: GameTime.Speed = 1f; AutoAdvance.On = true; break;
        }
        RefreshAll();
        noteText.text = "이 탭을 처음 값으로 되돌렸다";
    }

    // ─────────────────────────── 화면 설정 유지 확인 ───────────────────────────

    private const float KeepSeconds = 10f;
    private GameObject keepBox;
    private Text keepBody;
    private float keepUntil;
    private int keepFrame;
    private bool oldFull;
    private int oldWidth, oldHeight;

    /// <summary>창 모드나 해상도를 바꾸고, 10초 안에 [유지]를 누르지 않으면 되돌린다 (화면이 안 보이게 되는 것을 막는다)</summary>
    private void ChangeScreen(bool full, int width, int height)
    {
        oldFull = GraphicsOptions.Fullscreen;
        oldWidth = GraphicsOptions.ResolutionWidth;
        oldHeight = GraphicsOptions.ResolutionHeight;
        GraphicsOptions.SetScreen(full, width, height);
        OpenKeepBox();
    }

    private void OpenKeepBox()
    {
        Vector2 center = new Vector2(0.5f, 0.5f), br = new Vector2(1f, 0f), tl = new Vector2(0f, 1f);
        Image dim = UIBuilder.Panel("Keep Dim", transform, UITheme.Scrim, false);
        dim.sprite = null;
        dim.raycastTarget = true;
        UIBuilder.Stretch(dim.rectTransform);
        keepBox = dim.gameObject;

        Vector2 size = new Vector2(640f, 280f);
        RectTransform fit = UIFit.Wrap(dim.transform, size);
        Image window = UIBuilder.Panel("Window", fit, UITheme.Window);
        UIBuilder.Place(window.rectTransform, center, center, center, Vector2.zero, size);
        UITheme.Elevate(window, 0.7f);

        Text head = UIBuilder.Label("Title", window.transform, "이 화면 설정을 유지할까?", 30, UITheme.TextMain, TextAnchor.UpperLeft);
        head.fontStyle = FontStyle.Bold;
        UIBuilder.Place(head.rectTransform, tl, tl, tl, new Vector2(40f, -32f), new Vector2(560f, 44f));
        keepBody = UIBuilder.Label("Body", window.transform, "", 22, UITheme.TextMuted, TextAnchor.UpperLeft);
        UIBuilder.Place(keepBody.rectTransform, tl, tl, tl, new Vector2(40f, -96f), new Vector2(560f, 64f));
        UIPrefs.BindText(keepBody, 22);

        Button keep = UIBuilder.Button("Keep", window.transform, "유지", UITheme.BrassFill, 24);
        UITheme.StyleButton(keep, true, 24);
        UIBuilder.Place((RectTransform)keep.transform, br, br, br, new Vector2(-40f, 32f), new Vector2(240f, 60f));
        keep.onClick.AddListener(() => Keep(true));
        Button back = UIBuilder.Button("Revert", window.transform, "되돌리기", UITheme.InkSolid, 24);
        UITheme.StyleButton(back, false, 24);
        UIBuilder.Place((RectTransform)back.transform, br, br, br, new Vector2(-296f, 32f), new Vector2(200f, 60f));
        back.onClick.AddListener(() => Keep(false));

        keepUntil = Time.unscaledTime + KeepSeconds;
        keepFrame = Time.frameCount;
        TickKeep();
    }

    private void TickKeep()
    {
        float left = keepUntil - Time.unscaledTime;
        if (left <= 0f || (keepFrame != Time.frameCount && Input.GetKeyDown(KeyCode.Escape))) { Keep(false); return; }
        keepBody.text = $"{Mathf.CeilToInt(left)}초 뒤 이전 설정으로 되돌린다";
    }

    private void Keep(bool keep)
    {
        if (keepBox == null) return;
        Destroy(keepBox);
        keepBox = null;
        if (!keep) GraphicsOptions.SetScreen(oldFull, oldWidth, oldHeight);
        RefreshAll();
    }

    // ─────────────────────────── 키 목록 ───────────────────────────

    // 실제로 키를 읽는 곳: BattleManager, DeckViewer, ClockDial, BattleCamera, PauseMenu, UIScale, DialogueManager
    private static readonly string[][] Keys =
    {
        new[] { "전투" },
        new[] { "Enter", "시계 진행" },
        new[] { "A", "자동 배치" },
        new[] { "1 ~ 9", "노릴 적 고르기" },
        new[] { "V", "전투 배속 바꾸기" },
        new[] { "Space, 왼쪽 Ctrl", "누르고 있으면 시계를 빨리 감기" },
        new[] { "Tab", "덱 보기" },
        new[] { "시계판" },
        new[] { "내 칸 위에서 1 ~ 9", "그 칸만 다른 적에게" },
        new[] { "Esc", "고른 태엽판 내려놓기" },
        new[] { "카메라" },
        new[] { "오른쪽 끌기", "돌려 보기" },
        new[] { "휠 누르고 끌기", "옮겨 보기" },
        new[] { "휠", "당기고 밀기" },
        new[] { "Home, 휠 클릭", "처음 시점" },
        new[] { "메뉴" },
        new[] { "Esc", "메뉴 열기, 창 닫기" },
        new[] { "F10", "메뉴" },
        new[] { "F8", "UI 스타일" },
        new[] { "Ctrl + 또는 -", "UI 크기" },
        new[] { "Ctrl + 0", "UI 크기 처음으로" },
        new[] { "대사" },
        new[] { "클릭, Space, Enter", "다음 줄" },
        new[] { "Ctrl 누르고 있기", "빨리 넘기기" },
    };

    /// <summary>키 목록 (글자를 키워도 넘치지 않게 스크롤). 맨 아래에 기록 폴더 열기</summary>
    private void KeyList(Transform parent, float top)
    {
        Vector2 tl = new Vector2(0f, 1f);
        Image frame = UIBuilder.Panel("Keys", parent, Color.clear, false);
        frame.raycastTarget = true;
        frame.rectTransform.anchorMin = Vector2.zero;
        frame.rectTransform.anchorMax = Vector2.one;
        frame.rectTransform.offsetMin = new Vector2(48f, 136f);
        frame.rectTransform.offsetMax = new Vector2(-48f, top);
        frame.gameObject.AddComponent<RectMask2D>();

        RectTransform content = UIBuilder.Rect("Content", frame.transform);
        content.anchorMin = tl;
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        VerticalLayoutGroup list = content.gameObject.AddComponent<VerticalLayoutGroup>();
        list.spacing = 4f;
        list.childControlWidth = list.childControlHeight = true;
        list.childForceExpandWidth = true;
        list.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        foreach (string[] k in Keys)
        {
            RectTransform line = UIBuilder.Rect("Key", content);
            HorizontalLayoutGroup h = line.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16f;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            if (k.Length == 1) { KeyText(line, k[0], UITheme.Brass, 0f, 1f).fontStyle = FontStyle.Bold; continue; }
            KeyText(line, k[0], UITheme.TextMain, 300f, 0f);
            KeyText(line, k[1], UITheme.TextMuted, 0f, 1f);
        }

        Button logs = UIBuilder.Button("Logs", content, "기록 폴더 열기", UITheme.InkSolid, 20);
        UITheme.StyleButton(logs, false, 20);
        logs.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
        logs.onClick.AddListener(ErrorLog.OpenFolder);

        ScrollRect scroll = frame.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = frame.rectTransform;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
    }

    private static Text KeyText(Transform line, string text, Color color, float width, float flex)
    {
        Text t = UIBuilder.Label("Text", line, text, 20, color, TextAnchor.UpperLeft);
        LayoutElement e = t.gameObject.AddComponent<LayoutElement>();
        e.preferredWidth = width;
        e.flexibleWidth = flex;
        UIPrefs.BindText(t, 20);
        return t;
    }

    private static string SampleName(SfxId id)
    {
        switch (id)
        {
            case SfxId.Clash: return "▶ 맞물림 (쇠와 쇠)";
            case SfxId.HitBlunt: return "▶ 둔기 충격";
            case SfxId.Guard: return "▶ 방어";
            case SfxId.HitSlash: return "▶ 베기 충격";
            case SfxId.ClockStart: return "▶ 시계 진행";
            case SfxId.Buff: return "▶ 강화";
            case SfxId.Debuff: return "▶ 약화";
            case SfxId.Heal: return "▶ 회복";
            case SfxId.Chime: return "▶ 정각";
            default: return "▶ 칸 파괴";
        }
    }

    private static float Step10(float v, int dir) { return Mathf.Round(Mathf.Clamp01(v + dir * 0.1f) * 10f) / 10f; }

    private static int Next(int[] steps, int current)
    {
        int i = Array.IndexOf(steps, current);
        return steps[(i + 1) % steps.Length];
    }

    private static string Percent(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }

    /// <summary>한 줄의 바탕 + 이름(왼쪽). 마우스를 올리면 밝아지고 설명이 창 아래에 나온다</summary>
    private Transform Line(Transform parent, string name, string note, ref float y)
    {
        Image row = UIBuilder.Panel(name + " Row", parent, Color.clear, false);
        row.raycastTarget = true;
        UIBuilder.Place(row.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-2f * UITheme.S8, 56f));
        Text label = UIBuilder.Label("Label", row.transform, name, 24, UITheme.TextMain, TextAnchor.MiddleLeft);
        UIBuilder.Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(UITheme.S4, 0f);
        SettingsRowHover hover = row.gameObject.AddComponent<SettingsRowHover>();
        hover.back = row;
        hover.onEnter = () => noteText.text = note;
        hover.onExit = () => { if (noteText.text == note) noteText.text = ""; };
        y -= 62f;
        return row.transform;
    }

    private static readonly Vector2 Right = new Vector2(1f, 0.5f);

    /// <summary>누를 때마다 다음 값으로 넘어가는 줄</summary>
    private void Row(Transform parent, string name, string note, ref float y, Func<string> value, Action next)
    {
        Transform row = Line(parent, name, note, ref y);
        Button b = UIBuilder.Button(name, row, "", UITheme.InkSolid, 22);
        UITheme.StyleButton(b, false, 22);
        UIBuilder.Place((RectTransform)b.transform, Right, Right, Right, new Vector2(-UITheme.S4, 0f), new Vector2(220f, 48f));
        Text v = b.GetComponentInChildren<Text>();
        Action refresh = () =>
        {
            if (v == null) return;
            v.text = value();
            v.color = v.text == "끔" ? UITheme.TextMuted : UITheme.TextMain;   // 꺼진 것은 한눈에 가라앉아 보이게
        };
        refreshers.Add(refresh);
        b.onClick.AddListener(() => { next(); refresh(); });
    }

    /// <summary>[−] 값 [+] 줄 (크기 · 음량). can = 그 방향으로 더 갈 수 있는가 (끝이면 버튼이 흐려진다)</summary>
    private void Stepper(Transform parent, string name, string note, ref float y, Func<string> value, Action<int> step, Func<int, bool> can = null)
    {
        Transform row = Line(parent, name, note, ref y);
        Button down = UIBuilder.Button(name + " Down", row, "−", UITheme.InkSolid, 26);
        UITheme.StyleButton(down, false, 26);
        UIBuilder.Place((RectTransform)down.transform, Right, Right, Right, new Vector2(-UITheme.S4 - 164f, 0f), new Vector2(56f, 48f));
        Text v = UIBuilder.Label(name + " Value", row, "", 24, UITheme.TextMain, TextAnchor.MiddleCenter);
        UIBuilder.Place(v.rectTransform, Right, Right, Right, new Vector2(-UITheme.S4 - 56f, 0f), new Vector2(108f, 48f));
        Button up = UIBuilder.Button(name + " Up", row, "+", UITheme.InkSolid, 26);
        UITheme.StyleButton(up, false, 26);
        UIBuilder.Place((RectTransform)up.transform, Right, Right, Right, new Vector2(-UITheme.S4, 0f), new Vector2(56f, 48f));
        Action refresh = () =>
        {
            v.text = value();
            if (can == null) return;
            down.interactable = can(-1);
            up.interactable = can(1);
        };
        refreshers.Add(refresh);
        down.onClick.AddListener(() => { step(-1); refresh(); });
        up.onClick.AddListener(() => { step(1); refresh(); });
    }
}

/// <summary>설정 한 줄에 마우스가 올라갔는지 (줄 안의 버튼 위에 있어도 올라간 것으로 친다)</summary>
public class SettingsRowHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    public Image back;
    public Action onEnter, onExit;

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { back.color = UITheme.Alpha(UITheme.TextMain, 0.06f); onEnter(); }
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { Leave(); }
    void OnDisable() { Leave(); }

    private void Leave()
    {
        if (back != null) back.color = Color.clear;
        if (onExit != null) onExit();
    }
}

/// <summary>창을 벗어나면 소리를 멈추는 설정 (runInBackground라서 그냥 두면 뒤에서 계속 들린다)</summary>
public class FocusMute : MonoBehaviour
{
    private const string Key = "audio.muteunfocused";

    public static bool On
    {
        get { return PlayerPrefs.GetInt(Key, 0) == 1; }
        set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); if (!value) AudioListener.pause = false; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("FocusMute");
        DontDestroyOnLoad(go);
        go.AddComponent<FocusMute>();
    }

    void OnApplicationFocus(bool focus) { AudioListener.pause = !focus && On; }
}
