using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 그래픽 · 화면 설정 — 느린 컴퓨터에서 가볍게 돌릴 수 있게 무거운 연출을 끄고 줄인다.
/// 값은 PlayerPrefs에 저장되고, 게임을 켜는 순간(첫 씬보다 먼저) 적용된다. 창은 SettingsPanel.
///
///   품질 단계(낮음 · 보통 · 높음)를 고르면 아래 세부 항목이 한꺼번에 바뀌고, 세부 항목을 직접 바꾸면 '직접'이 된다.
///     화면 효과   : 블룸 · 비네트 · 색 보정 · 필름 입자 · FXAA (StagePostFX) — 가장 무겁다
///     그림자      : 끔 / 단순(딱딱한 그림자) / 부드럽게 — 배경의 가로등 · 용광로 불빛이 드리우는 그림자
///     조명 수     : 한 물체를 동시에 비추는 점광원 수 (배경마다 불빛이 여러 개)
///     충격 이펙트 : 맞물림 · 충격 때 튀는 불꽃 양
///     계단 제거   : 3D 배경 모서리의 계단 현상을 지우는 다중 샘플링(MSAA)
/// </summary>
public static class GraphicsOptions
{
    public enum Preset { Low, Medium, High, Custom }

    public static Preset Quality { get; private set; } = Preset.High;
    public static bool PostFX { get; private set; } = true;
    public static int Shadows { get; private set; } = 2;        // 0 끔 · 1 단순 · 2 부드럽게
    public static int LightCount { get; private set; } = 4;     // 점광원 동시 개수
    public static int Effects { get; private set; } = 2;        // 0 적게 · 1 보통 · 2 많이
    public static int AntiAliasing { get; private set; } = 0;   // 0 · 2 · 4
    public static int FrameCap { get; private set; } = 60;      // 0 = 제한 없음
    public static bool VSync { get; private set; } = true;     // 처음 켜는 사람은 화면 찢어짐 없이
    public static bool Fullscreen { get; private set; } = true;
    // 고른 해상도 (0 = 모니터 그대로). 목록 번호로 저장하면 모니터가 바뀔 때 다른 크기가 된다
    public static int ResolutionWidth { get; private set; } = 0;
    public static int ResolutionHeight { get; private set; } = 0;
    public static bool CameraShake { get; private set; } = true;
    public static bool ShowFps { get; private set; } = false;
    /// <summary>번쩍임 줄이기: 보스 연출의 흰 번쩍임 · 띠 흔들림, 맞물림 빛, 무대 충격을 1/4로 (빛에 민감한 사람)</summary>
    public static bool ReduceFlash { get; private set; } = false;

    /// <summary>값이 바뀔 때마다 (화면 효과 · FPS 표시처럼 씬 안의 것이 따라 바뀐다)</summary>
    public static event Action Changed;

    /// <summary>충격 불꽃 수에 곱하는 값</summary>
    public static float EffectScale => Effects == 0 ? 0.35f : Effects == 1 ? 0.65f : 1f;
    /// <summary>번쩍임 · 흔들림에 곱하는 값 (번쩍임 줄이기를 켜면 1/4)</summary>
    public static float FlashScale => ReduceFlash ? 0.25f : 1f;

    public static readonly int[] FrameCaps = { 30, 60, 120, 144, 165, 0 };
    public static readonly int[] LightCounts = { 1, 2, 4, 8 };
    public static readonly int[] AntiAliasLevels = { 0, 2, 4 };

    private const string Key = "gfx.";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        Load();
#if DEVELOPMENT_BUILD
        string[] args = Environment.GetCommandLineArgs();   // 점검용 빌드: -gfx 0~2 로 품질 단계를 정해 잰다 (저장하지 않는다)
        int at = Array.IndexOf(args, "-gfx"), level;
        if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out level)) SetPresetSilently((Preset)Mathf.Clamp(level, 0, 2));
#endif
        Apply();
        ApplyScreen();
    }

    // ─────────────────────────── 바꾸기 ───────────────────────────

    public static void SetPreset(Preset p)
    {
        if (p == Preset.Custom) return;
        SetPresetSilently(p);
        Commit();
    }

    public static void SetPostFX(bool on) { PostFX = on; Custom(); }
    public static void SetShadows(int v) { Shadows = Mathf.Clamp(v, 0, 2); Custom(); }
    public static void SetLightCount(int v) { LightCount = Mathf.Max(1, v); Custom(); }
    public static void SetEffects(int v) { Effects = Mathf.Clamp(v, 0, 2); Custom(); }
    public static void SetAntiAliasing(int v) { AntiAliasing = v; Custom(); }
    public static void SetFrameCap(int v) { FrameCap = Mathf.Max(0, v); Commit(); }
    public static void SetVSync(bool on) { VSync = on; Commit(); }
    public static void SetFullscreen(bool on) { SetScreen(on, ResolutionWidth, ResolutionHeight); }
    public static void SetResolution(int width, int height) { SetScreen(Fullscreen, width, height); }
    /// <summary>창 모드와 해상도를 한꺼번에 (되돌리기용). 해상도는 여기와 게임을 켤 때만 바꾼다</summary>
    public static void SetScreen(bool fullscreen, int width, int height)
    {
        Fullscreen = fullscreen;
        ResolutionWidth = width;
        ResolutionHeight = height;
        Commit();
        ApplyScreen();
    }
    public static void SetCameraShake(bool on) { CameraShake = on; Commit(); }
    public static void SetShowFps(bool on) { ShowFps = on; Commit(); }
    public static void SetReduceFlash(bool on) { ReduceFlash = on; Commit(); }

    /// <summary>세부 항목을 직접 바꾸면, 그 값이 어느 단계와 똑같은지 보고 아니면 '직접'</summary>
    private static void Custom()
    {
        Quality = Preset.Custom;
        foreach (Preset p in new[] { Preset.Low, Preset.Medium, Preset.High })
            if (Matches(p)) Quality = p;
        Commit();
    }

    private static bool Matches(Preset p)
    {
        switch (p)
        {
            case Preset.Low:    return !PostFX && Shadows == 0 && LightCount == 1 && Effects == 0 && AntiAliasing == 0;
            case Preset.Medium: return PostFX && Shadows == 1 && LightCount == 2 && Effects == 1 && AntiAliasing == 0;
            default:            return PostFX && Shadows == 2 && LightCount == 4 && Effects == 2 && AntiAliasing == 2;
        }
    }

    private static void Commit()
    {
        Save();
        Apply();
        Changed?.Invoke();
    }

    // ─────────────────────────── 적용 ───────────────────────────

    /// <summary>화면은 늘 16:9. 비율이 다른 모니터에서는 남는 자리가 검게 비고, 무대와 UI의 짜임은 어디서나 같다</summary>
    private const float Aspect = 16f / 9f;

    private static bool IsWide(int w, int h) { return h > 0 && Mathf.Abs(w / (float)h - Aspect) < 0.015f; }   // 1366x768처럼 반올림된 것까지

    /// <summary>모니터가 지원하는 16:9 해상도 (같은 크기는 하나로, 큰 것부터)</summary>
    public static List<Resolution> Resolutions()
    {
        List<Resolution> list = new List<Resolution>();
        foreach (Resolution r in Screen.resolutions)
        {
            if (r.width < 1024 || r.height < 576 || !IsWide(r.width, r.height)) continue;
            if (list.Exists(x => x.width == r.width && x.height == r.height)) continue;
            list.Add(r);
        }
        list.Sort((a, b) => (b.width * b.height).CompareTo(a.width * a.height));
        return list;
    }

    public static void Apply()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        Application.targetFrameRate = VSync || FrameCap <= 0 ? -1 : FrameCap;
        QualitySettings.shadows = Shadows == 0 ? ShadowQuality.Disable : Shadows == 1 ? ShadowQuality.HardOnly : ShadowQuality.All;
        QualitySettings.shadowResolution = Shadows == 2 ? ShadowResolution.Medium : ShadowResolution.Low;
        QualitySettings.shadowDistance = Shadows == 2 ? 40f : 25f;
        QualitySettings.pixelLightCount = LightCount;
        QualitySettings.antiAliasing = AntiAliasing;

        FpsCounter.Sync();
    }

    private static void ApplyScreen()
    {
        // 실행 인자로 창 모드를 정해 띄웠으면(-screen-fullscreen 0, 멀티 시험 등) 저장된 화면 설정으로 덮지 않는다
        if (Application.isEditor || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screen-fullscreen") >= 0) return;
        FullScreenMode mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        int w = ResolutionWidth, h = ResolutionHeight;
        if (w <= 0 || h <= 0)
        {
            // 모니터 그대로. 창은 제목 줄이 화면 밖으로 나가지 않게 80% 크기
            w = Display.main.systemWidth;
            h = Display.main.systemHeight;
            if (!Fullscreen) { w = Mathf.RoundToInt(w * 0.8f); h = Mathf.RoundToInt(h * 0.8f); }
            if (!IsWide(w, h))   // 그 안에 들어가는 가장 큰 16:9
            {
                if (w > h * Aspect) w = Mathf.RoundToInt(h * Aspect);
                else h = Mathf.RoundToInt(w / Aspect);
            }
        }
        Screen.SetResolution(w, h, mode);
    }

    // ─────────────────────────── 저장 ───────────────────────────

    private static void Load()
    {
        try
        {
            if (!PlayerPrefs.HasKey(Key + "quality")) { SetPresetSilently(Recommended); return; }
            Quality = (Preset)PlayerPrefs.GetInt(Key + "quality", (int)Preset.High);
            PostFX = PlayerPrefs.GetInt(Key + "postfx", 1) == 1;
            Shadows = PlayerPrefs.GetInt(Key + "shadows", 2);
            LightCount = PlayerPrefs.GetInt(Key + "lights", 4);
            Effects = PlayerPrefs.GetInt(Key + "effects", 2);
            AntiAliasing = PlayerPrefs.GetInt(Key + "aa", 2);
            FrameCap = PlayerPrefs.GetInt(Key + "fps", 60);
            VSync = PlayerPrefs.GetInt(Key + "vsync", 1) == 1;
            Fullscreen = PlayerPrefs.GetInt(Key + "fullscreen", 1) == 1;
            ResolutionWidth = PlayerPrefs.GetInt(Key + "resw", 0);
            ResolutionHeight = PlayerPrefs.GetInt(Key + "resh", 0);
            MigrateResolution();
            CameraShake = PlayerPrefs.GetInt(Key + "shake", 1) == 1;
            ShowFps = PlayerPrefs.GetInt(Key + "showfps", 0) == 1;
            ReduceFlash = PlayerPrefs.GetInt(Key + "lessflash", 0) == 1;
        }
        catch { SetPresetSilently(Recommended); }
    }

    /// <summary>예전 저장값(해상도 목록 번호)을 너비와 높이로 옮긴다</summary>
    private static void MigrateResolution()
    {
        if (!PlayerPrefs.HasKey(Key + "res")) return;
        int i = PlayerPrefs.GetInt(Key + "res", -1);
        List<Resolution> res = Resolutions();
        if (i >= 0 && i < res.Count)
        {
            ResolutionWidth = res[i].width;
            ResolutionHeight = res[i].height;
            PlayerPrefs.SetInt(Key + "resw", ResolutionWidth);
            PlayerPrefs.SetInt(Key + "resh", ResolutionHeight);
        }
        PlayerPrefs.DeleteKey(Key + "res");
    }

    /// <summary>
    /// 이 컴퓨터에 맞는 품질 단계 (처음 켤 때와 [처음으로]). CPU에 든 내장 그래픽은 '낮음'으로 시작한다:
    /// 재 보니 인텔 UHD에서는 '낮음'의 1280x720이 47fps였다 (AutoPlayBench)
    /// </summary>
    public static Preset Recommended
    {
        get
        {
            string gpu = SystemInfo.graphicsDeviceName ?? "";
            bool intel = gpu.Contains("Intel") && !gpu.Contains("Arc");
            bool radeon = gpu.Contains("Radeon") && gpu.Contains("Graphics") && !gpu.Contains("RX");   // 라이젠에 든 것: "AMD Radeon(TM) Graphics"
            if (intel || radeon) return Preset.Low;
            return SystemInfo.graphicsMemorySize < 3000 ? Preset.Medium : Preset.High;
        }
    }

    private static void SetPresetSilently(Preset p)
    {
        Quality = p;
        switch (p)
        {
            case Preset.Low:    PostFX = false; Shadows = 0; LightCount = 1; Effects = 0; AntiAliasing = 0; break;
            case Preset.Medium: PostFX = true;  Shadows = 1; LightCount = 2; Effects = 1; AntiAliasing = 0; break;
            default:            PostFX = true;  Shadows = 2; LightCount = 4; Effects = 2; AntiAliasing = 2; break;
        }
    }

    private static void Save()
    {
        try
        {
            PlayerPrefs.SetInt(Key + "quality", (int)Quality);
            PlayerPrefs.SetInt(Key + "postfx", PostFX ? 1 : 0);
            PlayerPrefs.SetInt(Key + "shadows", Shadows);
            PlayerPrefs.SetInt(Key + "lights", LightCount);
            PlayerPrefs.SetInt(Key + "effects", Effects);
            PlayerPrefs.SetInt(Key + "aa", AntiAliasing);
            PlayerPrefs.SetInt(Key + "fps", FrameCap);
            PlayerPrefs.SetInt(Key + "vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt(Key + "fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(Key + "resw", ResolutionWidth);
            PlayerPrefs.SetInt(Key + "resh", ResolutionHeight);
            PlayerPrefs.SetInt(Key + "shake", CameraShake ? 1 : 0);
            PlayerPrefs.SetInt(Key + "showfps", ShowFps ? 1 : 0);
            PlayerPrefs.SetInt(Key + "lessflash", ReduceFlash ? 1 : 0);
            PlayerPrefs.Save();
        }
        catch { }
    }
}

/// <summary>화면 왼쪽 아래의 작은 FPS 표시 (설정에서 켠다)</summary>
public class FpsCounter : MonoBehaviour
{
    private static FpsCounter instance;
    private UnityEngine.UI.Text label;
    private float acc, shownAt;
    private int frames;

    public static void Sync()
    {
        if (!Application.isPlaying) return;
        if (GraphicsOptions.ShowFps && instance == null)
        {
            GameObject go = new GameObject("FpsCounter");
            DontDestroyOnLoad(go);
            UnityEngine.Canvas canvas = go.AddComponent<UnityEngine.Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 980;
            UnityEngine.UI.CanvasScaler scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            instance = go.AddComponent<FpsCounter>();
            instance.label = UIBuilder.Label("Fps", go.transform, "", 18, UITheme.TextMuted, TextAnchor.LowerLeft);
            instance.label.raycastTarget = false;
            UIBuilder.Place(instance.label.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(14f, 10f), new Vector2(240f, 26f));
        }
        else if (!GraphicsOptions.ShowFps && instance != null)
        {
            Destroy(instance.gameObject);
            instance = null;
        }
    }

    void Update()
    {
        acc += Time.unscaledDeltaTime;
        frames++;
        if (acc - shownAt < 0.5f) return;
        float fps = frames / Mathf.Max(0.0001f, acc);
        label.text = $"{fps:0} FPS · {1000f / Mathf.Max(1f, fps):0.0} ms";
        acc = 0f; frames = 0; shownAt = 0f;
    }
}
