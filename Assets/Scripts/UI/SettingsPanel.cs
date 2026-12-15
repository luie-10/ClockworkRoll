using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설정 창 — 탭 넷: 그래픽 · 화면 · UI · 소리. 시작 화면의 [설정]과 일시정지 메뉴의 [설정]에서 연다.
///   그래픽 : 품질 단계 · 화면 효과 · 그림자 · 조명 수 · 충격 이펙트 · 계단 현상 제거
///   화면   : 화면 모드 · 해상도 · 프레임 제한 · 수직 동기 · 화면 흔들림 · 번쩍임 줄이기 · FPS 표시
///   UI     : 전투 화면 배치(HudEditor) · 스타일(픽셀 · 기본) · UI 크기 · 글자 크기 · 판 진하기 · 또렷한 테두리 · 처음으로
///   소리   : 전체 · 효과음 · 배경음(음악 · 환경음) 크기 + 효과음 들어 보기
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
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        // 단축키(F8 스타일 · Ctrl +/- 크기)로 바뀐 값도 따라가게 가끔 다시 읽는다
        if (Time.unscaledTime >= refreshAt) { refreshAt = Time.unscaledTime + 0.25f; RefreshAll(); }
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
        scaler.matchWidthOrHeight = 0.5f;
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
        string[] names = { "그래픽", "화면", "UI", "소리" };
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            Button tab = UIBuilder.Button("Tab " + names[i], window.transform, names[i], UITheme.InkSolid, 24);
            UIBuilder.Place((RectTransform)tab.transform, tl, tl, tl, new Vector2(48f + i * 172f, -96f), new Vector2(160f, 48f));
            tab.onClick.AddListener(() => { p.ShowPage(k); Sfx.Play(SfxId.Click); });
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
            () => GraphicsOptions.Fullscreen ? "전체 화면" : "창", () => GraphicsOptions.SetFullscreen(!GraphicsOptions.Fullscreen));
        p.Row(s, "해상도", buildOnly, ref y,
            () =>
            {
                List<Resolution> res = GraphicsOptions.Resolutions();
                int i = GraphicsOptions.ResolutionIndex;
                return i >= 0 && i < res.Count ? $"{res[i].width} × {res[i].height}" : "모니터 그대로";
            },
            () =>
            {
                int count = GraphicsOptions.Resolutions().Count;
                int i = GraphicsOptions.ResolutionIndex + 1;
                GraphicsOptions.SetResolution(i >= count ? -1 : i);
            });
        p.Row(s, "프레임 제한", "낮출수록 노트북 발열 · 배터리가 줄어든다", ref y,
            () => GraphicsOptions.VSync ? "수직 동기" : GraphicsOptions.FrameCap <= 0 ? "제한 없음" : GraphicsOptions.FrameCap + " FPS",
            () => GraphicsOptions.SetFrameCap(Next(GraphicsOptions.FrameCaps, GraphicsOptions.FrameCap)));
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
        p.Stepper(u, "UI 크기", "판과 글자를 함께 키운다 (Ctrl과 + 또는 -). 시작 화면은 그대로, 지도와 보상은 110%까지", ref y,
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
        p.Row(u, "UI 처음으로", "이 탭의 크기, 진하기, 테두리와 전투 화면 배치를 모두 되돌린다 (스타일은 그대로)", ref y,
            () => "되돌리기", () =>
            {
                UIScale.Value = 1f;
                UIPrefs.ResetAll();
                HudLayout.ResetAll();
                p.RefreshAll();
                p.noteText.text = "UI 설정을 처음으로 되돌렸다";
            });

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
            () => { Sfx.Play(samples[sample % samples.Length]); sample++; }, false);

        // 설명은 창 아래 한 자리에서만: 마우스를 올린 줄의 것
        p.noteText = UIBuilder.Label("Note", window.transform, "", 20, UITheme.TextMuted, TextAnchor.MiddleCenter);
        UIBuilder.Place(p.noteText.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(-96f, 32f));

        Button close = UIBuilder.Button("Close", window.transform, "닫기", UITheme.BrassFill, 26);
        UITheme.StyleButton(close, true, 26);
        UIBuilder.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(300f, 60f));
        close.onClick.AddListener(Close);

        UIPop.Ensure(window.gameObject, 0.95f, 0.16f);
        GraphicsOptions.Changed += p.RefreshAll;
        PixelStyle.Changed += p.RefreshAll;
        p.ShowPage(0);
        go.SetActive(false);
        return p;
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
    private void Row(Transform parent, string name, string note, ref float y, Func<string> value, Action next, bool tock = true)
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
        b.onClick.AddListener(() => { next(); refresh(); if (tock) Sfx.Play(SfxId.Click); });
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
