using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI 테마 — 설정 [화면] 탭에서 고른다. 고르면 저장되고, 다음 실행부터 처음부터 그 테마로 만들어진다.
///   밤(기본 · 어두움) · 낮(밝음) · 황혼(따뜻한 어두움) · 심해(푸른 어두움) · 고대비
///
/// 바꾸는 순간 이미 떠 있는 UI도 다시 칠한다: 화면의 모든 그림 · 글자의 색과 글 안의 색 코드(#rrggbb) 중
/// 이전 테마의 색과 같은 것을 새 테마의 같은 자리 색으로 바꾼다 (투명도는 그대로). 그 뒤에 만들어지는 UI는 처음부터 새 색.
/// 주사위 종류 · 등급 색처럼 뜻이 정해진 분류 색(DiceInfo)과 글 안에 직접 적은 색은 테마와 상관없이 그대로다.
/// </summary>
public static partial class UITheme
{
    private const string ThemeKey = "ui.theme";

    /// <summary>테마 이름 (설정에 보이는 순서)</summary>
    public static readonly string[] ThemeNames = { "밤 (기본)", "낮 (밝게)", "황혼", "심해", "고대비" };

    /// <summary>지금 테마 번호</summary>
    public static int ThemeIndex { get; private set; }

    /// <summary>밝은 테마인가 (글자가 어둡다)</summary>
    public static bool IsLightTheme { get { return ThemeIndex == 1; } }

    /// <summary>테마가 바뀐 뒤 (다시 그릴 것이 있는 화면이 구독)</summary>
    public static event Action ThemeChanged;

    // 테마가 정하는 색들 (UITheme의 public static Color 필드 이름, 아래 팔레트와 같은 순서)
    private static readonly string[] Slots =
    {
        "Backdrop", "Ink", "InkSolid", "Window", "Raised", "InkDeep", "Scrim", "Inset", "Hairline", "Shadow",
        "BrassBright", "Brass", "BrassButton", "BrassFill", "BrassDeep", "BrassLine", "Gold",
        "TextMain", "TextMuted", "TextDim", "TextOnBrass",
        "Ki", "Player", "Enemy", "Good", "Bad", "Danger", "Tension", "Absorb", "AbsorbText", "AbsorbFill", "Spent",
        "Line", "LineStrong",   // 중립 테두리 (글자색과 같은 빛, 옅게)
    };

    private static Color C(float r, float g, float b, float a = 1f) { return new Color(r, g, b, a); }

    private static Color[] nightPalette;   // 처음 값 = 밤 (UITheme.cs에 적힌 그대로)

    private static Color[] Palette(int id)
    {
        switch (id)
        {
            case 1: return new[]   // 낮: 밝은 양피지 바탕 · 짙은 먹 글자 · 진한 황동
            {
                C(0.9f, 0.87f, 0.8f), C(0.95f, 0.93f, 0.88f, 0.9f), C(0.97f, 0.95f, 0.9f, 0.97f), C(0.98f, 0.96f, 0.92f, 0.98f), C(0.88f, 0.85f, 0.78f, 0.98f),
                C(0.88f, 0.85f, 0.78f, 0.9f), C(0.2f, 0.16f, 0.12f, 0.45f), C(0.3f, 0.22f, 0.12f, 0.12f), C(0f, 0f, 0f, 0.12f), C(1f, 1f, 1f, 0.45f),
                C(0.58f, 0.38f, 0.1f), C(0.52f, 0.34f, 0.1f), C(0.86f, 0.66f, 0.33f), C(0.78f, 0.58f, 0.26f), C(0.96f, 0.88f, 0.68f, 0.98f), C(0.55f, 0.38f, 0.15f, 0.45f), C(0.7f, 0.45f, 0f),
                C(0.13f, 0.1f, 0.07f), C(0.35f, 0.3f, 0.25f), C(0.43f, 0.38f, 0.32f), C(0.12f, 0.08f, 0.04f),
                C(0.05f, 0.4f, 0.72f), C(0.08f, 0.4f, 0.75f), C(0.75f, 0.2f, 0.12f), C(0.1f, 0.52f, 0.22f), C(0.78f, 0.15f, 0.1f), C(0.78f, 0.28f, 0.22f),
                C(0.8f, 0.4f, 0.05f), C(0.5f, 0.25f, 0.78f), C(0.42f, 0.18f, 0.68f), C(0.93f, 0.87f, 0.98f), C(0.6f, 0.58f, 0.55f, 0.6f),
                C(0.13f, 0.1f, 0.07f, 0.16f), C(0.13f, 0.1f, 0.07f, 0.3f),
            };
            case 2: return new[]   // 황혼: 붉은 기가 도는 갈색 어둠 · 구릿빛
            {
                C(0.07f, 0.045f, 0.04f), C(0.09f, 0.06f, 0.05f, 0.88f), C(0.11f, 0.07f, 0.06f, 0.97f), C(0.08f, 0.055f, 0.05f, 0.98f), C(0.16f, 0.1f, 0.08f, 0.98f),
                C(0.04f, 0.025f, 0.02f, 0.9f), C(0f, 0f, 0f, 0.66f), C(0f, 0f, 0f, 0.34f), C(1f, 1f, 1f, 0.08f), C(0f, 0f, 0f, 0.6f),
                C(1f, 0.82f, 0.55f), C(0.95f, 0.62f, 0.38f), C(0.92f, 0.58f, 0.32f), C(0.78f, 0.45f, 0.25f), C(0.26f, 0.12f, 0.06f, 0.98f), C(0.95f, 0.62f, 0.38f, 0.42f), C(1f, 0.72f, 0.3f),
                C(0.97f, 0.9f, 0.84f), C(0.72f, 0.62f, 0.56f), C(0.64f, 0.55f, 0.5f), C(0.1f, 0.05f, 0.03f),
                C(0.55f, 0.82f, 1f), C(0.5f, 0.78f, 1f), C(1f, 0.45f, 0.38f), C(0.5f, 0.88f, 0.5f), C(1f, 0.42f, 0.36f), C(0.66f, 0.2f, 0.16f),
                C(1f, 0.62f, 0.3f), C(0.78f, 0.48f, 0.95f), C(0.9f, 0.68f, 1f), C(0.18f, 0.08f, 0.18f), C(0.5f, 0.45f, 0.44f, 0.6f),
                C(0.97f, 0.9f, 0.84f, 0.14f), C(0.97f, 0.9f, 0.84f, 0.26f),
            };
            case 3: return new[]   // 심해: 푸른 어둠 · 은빛 청록
            {
                C(0.02f, 0.05f, 0.08f), C(0.03f, 0.07f, 0.1f, 0.88f), C(0.04f, 0.08f, 0.12f, 0.97f), C(0.03f, 0.065f, 0.1f, 0.98f), C(0.06f, 0.12f, 0.17f, 0.98f),
                C(0.01f, 0.03f, 0.05f, 0.9f), C(0f, 0f, 0.02f, 0.66f), C(0f, 0f, 0f, 0.34f), C(0.6f, 0.9f, 1f, 0.08f), C(0f, 0f, 0f, 0.6f),
                C(0.75f, 0.95f, 1f), C(0.55f, 0.82f, 0.9f), C(0.5f, 0.78f, 0.86f), C(0.35f, 0.62f, 0.72f), C(0.06f, 0.17f, 0.22f, 0.98f), C(0.55f, 0.82f, 0.9f, 0.42f), C(0.95f, 0.85f, 0.45f),
                C(0.9f, 0.95f, 0.97f), C(0.6f, 0.68f, 0.72f), C(0.54f, 0.62f, 0.66f), C(0.02f, 0.07f, 0.1f),
                C(0.55f, 0.88f, 1f), C(0.48f, 0.8f, 1f), C(1f, 0.5f, 0.42f), C(0.45f, 0.9f, 0.65f), C(1f, 0.42f, 0.4f), C(0.62f, 0.2f, 0.2f),
                C(1f, 0.66f, 0.35f), C(0.7f, 0.5f, 1f), C(0.82f, 0.7f, 1f), C(0.1f, 0.08f, 0.2f), C(0.42f, 0.48f, 0.52f, 0.6f),
                C(0.9f, 0.95f, 0.97f, 0.14f), C(0.9f, 0.95f, 0.97f, 0.26f),
            };
            case 4: return new[]   // 고대비: 순검정 바탕 · 흰 글자 · 노란 강조 (가장 잘 읽힌다)
            {
                C(0f, 0f, 0f), C(0f, 0f, 0f, 0.95f), C(0f, 0f, 0f), C(0f, 0f, 0f), C(0.12f, 0.12f, 0.12f),
                C(0f, 0f, 0f, 0.95f), C(0f, 0f, 0f, 0.8f), C(0.2f, 0.2f, 0.2f, 0.6f), C(1f, 1f, 1f, 0.3f), C(0f, 0f, 0f, 1f),
                C(1f, 1f, 0.4f), C(1f, 0.92f, 0.2f), C(1f, 0.9f, 0.15f), C(0.95f, 0.8f, 0.1f), C(0.25f, 0.22f, 0f), C(1f, 0.92f, 0.2f, 0.9f), C(1f, 1f, 0.3f),
                C(1f, 1f, 1f), C(0.88f, 0.88f, 0.88f), C(0.8f, 0.8f, 0.8f), C(0f, 0f, 0f),
                C(0.4f, 0.85f, 1f), C(0.4f, 0.85f, 1f), C(1f, 0.4f, 0.3f), C(0.3f, 1f, 0.4f), C(1f, 0.3f, 0.25f), C(0.8f, 0.1f, 0.1f),
                C(1f, 0.6f, 0.1f), C(0.85f, 0.5f, 1f), C(0.92f, 0.7f, 1f), C(0.2f, 0f, 0.3f), C(0.55f, 0.55f, 0.55f, 0.8f),
                C(1f, 1f, 1f, 0.3f), C(1f, 1f, 1f, 0.55f),
            };
            default: return nightPalette;
        }
    }

    /// <summary>
    /// 분류 색(주사위 종류 · 등급 · 상태이상 · 내성)을 판 위 글자로 쓸 때: 밝은 테마에서는 진하게 눌러 대비 4.5:1을 지킨다.
    /// 무대 위에 뜨는 글자 · 카드 그림처럼 뒤가 늘 어두운 곳에는 쓰지 않는다 (원래 색 그대로).
    /// </summary>
    public static Color OnPanel(Color c)
    {
        if (!IsLightTheme) return c;
        return new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, c.a);
    }

    public static string OnPanel(string hex)
    {
        if (!IsLightTheme || !ColorUtility.TryParseHtmlString(hex, out Color c)) return hex;
        return Hex(OnPanel(c));
    }

    /// <summary>
    /// 무대(3D 장면) 위에 뜨는 효과 색: 튀어 오르는 숫자 · 불꽃 · 시계판 그림 위 표시.
    /// 뒤가 늘 어두운 무대라 테마와 상관없이 같다. 새 효과 색은 여기에 이름을 붙여 더한다.
    /// </summary>
    public static class Fx
    {
        public static readonly Color Water = new Color(0.5f, 0.8f, 1f);
        public static readonly Color Rewind = new Color(0.55f, 0.9f, 1f);
        public static readonly Color Night = new Color(0.55f, 0.65f, 1f);
        public static readonly Color Day = new Color(1f, 0.8f, 0.35f);
        public static readonly Color Tension = new Color(1f, 0.6f, 0.3f);
        public static readonly Color Flash = new Color(1f, 0.88f, 0.5f);
        public static readonly Color Ki = new Color(0.55f, 0.85f, 1f);
        public static readonly Color Burn = new Color(1f, 0.5f, 0.2f);
        public static readonly Color Glutton = new Color(1f, 0.78f, 0.38f);
        public static readonly Color Attack = new Color(1f, 0.55f, 0.45f);
        public static readonly Color Defense = new Color(0.55f, 0.8f, 1f);
        public static readonly Color Boosted = new Color(1f, 0.85f, 0.2f);
        public static readonly Color Damage = new Color(1f, 0.2f, 0.15f);
        public static readonly Color Rust = new Color(0.85f, 0.5f, 0.25f);
        public static readonly Color Heal = new Color(0.45f, 1f, 0.55f);
        public static readonly Color Buff = new Color(1f, 0.8f, 0.35f);
        public static readonly Color Debuff = new Color(0.75f, 0.55f, 1f);
        public static readonly Color Overwind = new Color(1f, 0.42f, 0.42f);
        public static readonly Color Resonance = new Color(1f, 0.82f, 0.35f);
        public static readonly Color Plating = new Color(0.62f, 0.77f, 0.88f);
        public static readonly Color OnTheHour = new Color(1f, 0.85f, 0.55f);
        public static readonly Color KiPopup = new Color(0.52f, 0.84f, 1f);
        public static readonly Color Spark = new Color(1f, 0.9f, 0.6f);
        public static readonly Color Clash = new Color(1f, 0.85f, 0.55f);
        public static readonly Color Slash = new Color(1f, 0.35f, 0.3f);
        public static readonly Color Thrust = new Color(0.55f, 0.85f, 1f);
        public static readonly Color Blunt = new Color(1f, 0.7f, 0.3f);
        public static readonly Color Elite = new Color(1f, 0.32f, 0.6f);
        public static readonly Color Band = new Color(0.02f, 0.022f, 0.032f);      // 연출 띠의 바탕 (순검정 대신 먹색)
        public static readonly Color BandInk = new Color(0.09f, 0.07f, 0.05f);     // 밝은 꼬리표 위 글자
        // 시계판 (판 그림이 어느 테마에서나 어둡다)
        public static readonly Color DialNightRing = new Color(0.56f, 0.66f, 1f, 0.55f);
        public static readonly Color DialNightInk = new Color(0.72f, 0.8f, 1f);
        public static readonly Color DialFoeRing = new Color(1f, 0.22f, 0.18f);
        public static readonly Color DialFoeGlow = new Color(1f, 0.2f, 0.15f, 0.42f);
    }

    private static FieldInfo Field(string name)
    {
        return typeof(UITheme).GetField(name, BindingFlags.Public | BindingFlags.Static);
    }

    private static Color[] Snapshot()
    {
        Color[] c = new Color[Slots.Length];
        for (int i = 0; i < Slots.Length; i++) c[i] = (Color)Field(Slots[i]).GetValue(null);
        return c;
    }

    private static void EnsureNight()
    {
        if (nightPalette == null) nightPalette = Snapshot();
    }

    private static void Load(Color[] palette)
    {
        for (int i = 0; i < Slots.Length && i < palette.Length; i++) Field(Slots[i]).SetValue(null, palette[i]);
    }

    /// <summary>게임을 켤 때: 저장된 테마로 (UI가 만들어지기 전에)</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadSavedTheme()
    {
        EnsureNight();
        int saved = 0;
        try { saved = PlayerPrefs.GetInt(ThemeKey, 0); } catch { }
        saved = Mathf.Clamp(saved, 0, ThemeNames.Length - 1);
        Load(Palette(saved));
        ThemeIndex = saved;
    }

    /// <summary>다음 테마로 (설정의 [UI 테마] 버튼)</summary>
    public static void NextTheme() { SetTheme((ThemeIndex + 1) % ThemeNames.Length); }

    /// <summary>테마를 바꾸고 저장한다. 이미 떠 있는 UI도 바로 다시 칠한다</summary>
    public static void SetTheme(int id)
    {
        EnsureNight();
        id = Mathf.Clamp(id, 0, ThemeNames.Length - 1);
        if (id == ThemeIndex) return;
        Color[] before = Snapshot();
        Load(Palette(id));
        Color[] after = Snapshot();
        ThemeIndex = id;
        try { PlayerPrefs.SetInt(ThemeKey, id); PlayerPrefs.Save(); } catch { }
        Repaint(before, after);
        ThemeChanged?.Invoke();
    }

    // ─────────────────────────── 떠 있는 UI 다시 칠하기 ───────────────────────────

    private static bool SameRgb(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < 0.004f && Mathf.Abs(a.g - b.g) < 0.004f && Mathf.Abs(a.b - b.b) < 0.004f;
    }

    private static void Repaint(Color[] before, Color[] after)
    {
        List<KeyValuePair<Color, Color>> map = new List<KeyValuePair<Color, Color>>();
        List<KeyValuePair<string, string>> hexMap = new List<KeyValuePair<string, string>>();
        for (int i = 0; i < before.Length; i++)
        {
            if (SameRgb(before[i], after[i])) continue;
            if (map.Exists(p => SameRgb(p.Key, before[i]))) continue;   // 같은 색이 두 자리에 있으면 앞자리 것으로
            map.Add(new KeyValuePair<Color, Color>(before[i], after[i]));
            hexMap.Add(new KeyValuePair<string, string>(Hex(before[i]), Hex(after[i])));
        }
        if (map.Count == 0) return;

        Color Remap(Color c)
        {
            foreach (KeyValuePair<Color, Color> p in map)
                if (SameRgb(c, p.Key)) return new Color(p.Value.r, p.Value.g, p.Value.b, c.a);
            return c;
        }

        foreach (Graphic g in UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            g.color = Remap(g.color);
            Text t = g as Text;
            if (t != null && t.supportRichText && !string.IsNullOrEmpty(t.text) && t.text.IndexOf('#') >= 0)
            {
                string s = t.text;
                foreach (KeyValuePair<string, string> h in hexMap) s = s.Replace(h.Key, h.Value);
                if (s != t.text) t.text = s;
            }
        }
        foreach (Shadow s in UnityEngine.Object.FindObjectsByType<Shadow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            s.effectColor = Remap(s.effectColor);   // Outline도 Shadow다
    }
}
