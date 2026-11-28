using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설정 창 — 그래픽 · 화면 (GraphicsOptions). 시작 화면과 일시정지 메뉴의 [설정]에서 연다.
/// 줄마다 왼쪽에 이름과 한 줄 설명, 오른쪽에 누를 때마다 다음 값으로 넘어가는 버튼.
/// 바꾸는 즉시 적용 · 저장된다. Esc 또는 [닫기]로 닫는다.
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    private const int SortingOrder = 920;   // 시작 화면(900) · 일시정지(850) 위, 로딩 화면(950) 아래

    private static SettingsPanel instance;
    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;

    private readonly List<Action> refreshers = new List<Action>();

    public static void Open()
    {
        if (instance == null) instance = Create();
        instance.gameObject.SetActive(true);
        instance.RefreshAll();
    }

    public static void Close()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    void OnDestroy()
    {
        GraphicsOptions.Changed -= RefreshAll;
        if (instance == this) instance = null;
    }

    private void RefreshAll()
    {
        foreach (Action a in refreshers) a();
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

        Vector2 center = new Vector2(0.5f, 0.5f);
        Image window = UIBuilder.Panel("Window", dim.transform, UITheme.Window);
        UIBuilder.Place(window.rectTransform, center, center, center, Vector2.zero, new Vector2(860f, 980f));
        UITheme.Elevate(window, 0.7f);

        Text title = UIBuilder.Label("Title", window.transform, "설정", 40, UITheme.Brass, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -26f), new Vector2(400f, 56f));

        float y = -100f;
        p.Section(window.transform, "그래픽", ref y);
        p.Row(window.transform, "품질 단계", "아래 다섯 가지를 한꺼번에 맞춘다", ref y,
            () => GraphicsOptions.Quality == GraphicsOptions.Preset.Low ? "낮음" : GraphicsOptions.Quality == GraphicsOptions.Preset.Medium ? "보통"
                : GraphicsOptions.Quality == GraphicsOptions.Preset.High ? "높음" : "직접",
            () => GraphicsOptions.SetPreset(GraphicsOptions.Quality == GraphicsOptions.Preset.Low ? GraphicsOptions.Preset.Medium
                : GraphicsOptions.Quality == GraphicsOptions.Preset.Medium ? GraphicsOptions.Preset.High : GraphicsOptions.Preset.Low));
        p.Row(window.transform, "화면 효과", "빛 번짐 · 색 보정 · 필름 입자. 가장 무겁다", ref y,
            () => GraphicsOptions.PostFX ? "켬" : "끔", () => GraphicsOptions.SetPostFX(!GraphicsOptions.PostFX));
        p.Row(window.transform, "그림자", "가로등 · 용광로 불빛이 드리우는 그림자", ref y,
            () => GraphicsOptions.Shadows == 0 ? "끔" : GraphicsOptions.Shadows == 1 ? "단순" : "부드럽게",
            () => GraphicsOptions.SetShadows((GraphicsOptions.Shadows + 1) % 3));
        p.Row(window.transform, "조명 수", "한 물체를 동시에 비추는 불빛 수", ref y,
            () => GraphicsOptions.LightCount + "개", () => GraphicsOptions.SetLightCount(Next(GraphicsOptions.LightCounts, GraphicsOptions.LightCount)));
        p.Row(window.transform, "타격 이펙트", "합 · 타격 때 튀는 불꽃과 번쩍임", ref y,
            () => GraphicsOptions.Effects == 0 ? "적게" : GraphicsOptions.Effects == 1 ? "보통" : "많이",
            () => GraphicsOptions.SetEffects((GraphicsOptions.Effects + 1) % 3));
        p.Row(window.transform, "계단 현상 제거", "3D 배경 모서리를 매끄럽게 (MSAA)", ref y,
            () => GraphicsOptions.AntiAliasing == 0 ? "끔" : GraphicsOptions.AntiAliasing + "배",
            () => GraphicsOptions.SetAntiAliasing(Next(GraphicsOptions.AntiAliasLevels, GraphicsOptions.AntiAliasing)));

        y -= 14f;
        p.Section(window.transform, "화면", ref y);
        p.Row(window.transform, "프레임 제한", "낮출수록 노트북 발열 · 배터리가 줄어든다", ref y,
            () => GraphicsOptions.VSync ? "수직 동기" : GraphicsOptions.FrameCap <= 0 ? "제한 없음" : GraphicsOptions.FrameCap + " FPS",
            () => GraphicsOptions.SetFrameCap(Next(GraphicsOptions.FrameCaps, GraphicsOptions.FrameCap)));
        p.Row(window.transform, "수직 동기", "켜면 화면 찢어짐이 없고 모니터 주사율에 맞춘다", ref y,
            () => GraphicsOptions.VSync ? "켬" : "끔", () => GraphicsOptions.SetVSync(!GraphicsOptions.VSync));
        p.Row(window.transform, "화면 모드", Application.isEditor ? "빌드한 게임에서만 바뀐다" : "", ref y,
            () => GraphicsOptions.Fullscreen ? "전체 화면" : "창", () => GraphicsOptions.SetFullscreen(!GraphicsOptions.Fullscreen));
        p.Row(window.transform, "해상도", Application.isEditor ? "빌드한 게임에서만 바뀐다" : "", ref y,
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
        p.Row(window.transform, "화면 흔들림", "큰 타격 때 카메라가 흔들린다", ref y,
            () => GraphicsOptions.CameraShake ? "켬" : "끔", () => GraphicsOptions.SetCameraShake(!GraphicsOptions.CameraShake));
        p.Row(window.transform, "FPS 표시", "왼쪽 아래에 초당 프레임과 프레임 시간", ref y,
            () => GraphicsOptions.ShowFps ? "켬" : "끔", () => GraphicsOptions.SetShowFps(!GraphicsOptions.ShowFps));

        Button close = UIBuilder.Button("Close", window.transform, "닫기", UITheme.BrassFill, 26);
        UITheme.StyleButton(close, true, 26);
        UIBuilder.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(300f, 60f));
        close.onClick.AddListener(Close);

        UIPop.Ensure(window.gameObject, 0.95f, 0.16f);
        GraphicsOptions.Changed += p.RefreshAll;
        go.SetActive(false);
        return p;
    }

    private static int Next(int[] steps, int current)
    {
        int i = Array.IndexOf(steps, current);
        return steps[(i + 1) % steps.Length];
    }

    private void Section(Transform window, string name, ref float y)
    {
        Text t = UIBuilder.Label(name, window, name, 22, UITheme.TextMuted, TextAnchor.MiddleLeft);
        UIBuilder.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(48f, y), new Vector2(-96f, 30f));
        Image rule = UIBuilder.Panel(name + " Rule", window, UITheme.Hairline, false);
        rule.sprite = null;
        rule.raycastTarget = false;
        UIBuilder.Place(rule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(48f, y - 34f), new Vector2(-96f, 1f));
        y -= 46f;
    }

    private void Row(Transform window, string name, string note, ref float y, Func<string> value, Action next)
    {
        Vector2 tl = new Vector2(0f, 1f);
        Text label = UIBuilder.Label(name + " Label", window, name, 24, UITheme.TextMain, TextAnchor.UpperLeft);
        UIBuilder.Place(label.rectTransform, tl, tl, tl, new Vector2(48f, y - 2f), new Vector2(500f, 30f));
        if (!string.IsNullOrEmpty(note))
        {
            Text n = UIBuilder.Label(name + " Note", window, note, 17, UITheme.TextDim, TextAnchor.UpperLeft);
            UIBuilder.Place(n.rectTransform, tl, tl, tl, new Vector2(48f, y - 30f), new Vector2(520f, 22f));
        }

        Button b = UIBuilder.Button(name, window, "", UITheme.InkSolid, 22);
        UITheme.StyleButton(b, false, 22);
        Vector2 tr = new Vector2(1f, 1f);
        UIBuilder.Place((RectTransform)b.transform, tr, tr, tr, new Vector2(-48f, y + 2f), new Vector2(210f, 46f));
        Text v = b.GetComponentInChildren<Text>();
        Action refresh = () => { if (v != null) v.text = value(); };
        refreshers.Add(refresh);
        b.onClick.AddListener(() => { next(); refresh(); Sfx.Play(SfxId.Tock); });
        y -= 56f;
    }
}
