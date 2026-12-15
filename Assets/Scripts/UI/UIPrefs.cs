using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보기 설정 — 글자 크기 · 전투 판의 진하기 · 또렷한 테두리. 설정 창의 [UI] 탭에서 바꾸고 PlayerPrefs에 남는다.
/// (화면 전체 배율은 UIScale, 픽셀/기본 그림은 PixelStyle, 전투 화면 자리는 HudLayout이 맡는다)
///
///   글자 크기   : 카드 · 설명창 · 이름표 · 대사 · 알림의 글자만 키운다 (판 배치는 그대로). 새 글자는 BindText로 등록한다
///   판 진하기   : 전투 화면 위에 뜬 판(무대 이름 · 기력 · 장력 · 이름표)의 바탕이 뒤를 얼마나 가리는가
///   또렷한 테두리: 그 판들의 테두리를 밝게, 바탕을 완전히 막아서 어떤 배경에서도 윤곽이 보이게
/// 값이 바뀌면 이미 떠 있는 것에도 바로 적용된다.
/// </summary>
public static class UIPrefs
{
    public const float TextMin = 1f, TextMax = 1.5f, TextStep = 0.1f;
    public const float PanelMin = 0.3f, PanelMax = 1f, PanelStep = 0.1f, PanelDefault = 0.9f;

    private const string TextKey = "ui.text", PanelKey = "ui.panel", EdgeKey = "ui.edges";

    private static bool loaded;
    private static float text = 1f, panel = PanelDefault;
    private static bool edges;

    public static float TextScale { get { Load(); return text; } set { Load(); text = Round(value, TextMin, TextMax); Save(); } }
    public static float PanelOpacity { get { Load(); return panel; } set { Load(); panel = Round(value, PanelMin, PanelMax); Save(); } }
    public static bool StrongEdges { get { Load(); return edges; } set { Load(); edges = value; Save(); } }

    public static void ResetAll()
    {
        Load();
        text = 1f; panel = PanelDefault; edges = false;
        Save();
    }

    /// <summary>글자 크기 설정을 곱한 크기</summary>
    public static int Size(int size) { return Mathf.RoundToInt(size * TextScale); }

    /// <summary>전투 판 바탕색 (설정한 진하기)</summary>
    public static Color HudFill { get { return UITheme.Alpha(UITheme.Ink, StrongEdges ? 1f : PanelOpacity); } }
    /// <summary>전투 판 테두리색</summary>
    public static Color HudLine { get { return StrongEdges ? UITheme.Alpha(UITheme.TextMain, 0.85f) : UITheme.Line; } }

    // ─────────────────────────── 바뀔 때 다시 칠하기 ───────────────────────────

    private class Listener { public UnityEngine.Object owner; public Action apply; }
    private static readonly List<Listener> listeners = new List<Listener>();

    /// <summary>지금 한 번 부르고, 설정이 바뀔 때마다 다시 부른다. owner가 사라지면 저절로 빠진다</summary>
    public static void Bind(UnityEngine.Object owner, Action apply)
    {
        if (owner == null || apply == null) return;
        if (listeners.Count > 64) listeners.RemoveAll(l => l.owner == null);
        listeners.Add(new Listener { owner = owner, apply = apply });
        apply();
    }

    /// <summary>읽는 글: 설정한 글자 크기를 따라간다</summary>
    public static void BindText(Text t, int size)
    {
        Bind(t, () =>
        {
            t.fontSize = Size(size);
            if (t.resizeTextForBestFit) t.resizeTextMaxSize = t.fontSize;
        });
    }

    /// <summary>전투 화면 위에 뜬 판: 설정한 진하기와 테두리를 따라간다</summary>
    public static void BindPanel(Image img)
    {
        Bind(img, () => UITheme.StylePanel(img, HudFill, HudLine));
    }

    private static void Notify()
    {
        listeners.RemoveAll(l => l.owner == null);
        foreach (Listener l in listeners.ToArray()) l.apply();
    }

    // ─────────────────────────── 저장 ───────────────────────────

    private static float Round(float v, float min, float max) { return Mathf.Clamp(Mathf.Round(v * 10f) / 10f, min, max); }

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        text = Round(PlayerPrefs.GetFloat(TextKey, 1f), TextMin, TextMax);
        panel = Round(PlayerPrefs.GetFloat(PanelKey, PanelDefault), PanelMin, PanelMax);
        edges = PlayerPrefs.GetInt(EdgeKey, 0) == 1;
    }

    private static void Save()
    {
        PlayerPrefs.SetFloat(TextKey, text);
        PlayerPrefs.SetFloat(PanelKey, panel);
        PlayerPrefs.SetInt(EdgeKey, edges ? 1 : 0);
        PlayerPrefs.Save();
        Notify();
    }
}

/// <summary>화면보다 큰 창은 들어갈 만큼 줄인다 (UI 크기를 키워도 창이 화면 밖으로 잘리지 않게). 창을 감싼 빈 칸에 붙인다</summary>
public class UIFit : MonoBehaviour
{
    public Vector2 size;
    private const float Margin = 16f;

    /// <summary>parent 가운데에 size짜리 창이 들어갈 자리를 만든다. 돌려준 자리 안에 창을 넣는다</summary>
    public static RectTransform Wrap(Transform parent, Vector2 size)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        RectTransform rt = UIBuilder.Rect("Fit", parent);
        UIBuilder.Place(rt, center, center, center, Vector2.zero, size);
        UIFit fit = rt.gameObject.AddComponent<UIFit>();
        fit.size = size;
        return rt;
    }

    void OnEnable() { Apply(); }
    void LateUpdate() { Apply(); }

    private void Apply()
    {
        RectTransform parent = transform.parent as RectTransform;
        if (parent == null || size.x <= 0f || parent.rect.width < 1f) return;
        Vector2 room = parent.rect.size - Vector2.one * Margin * 2f;
        float s = Mathf.Min(1f, room.x / size.x, room.y / size.y);
        if (!Mathf.Approximately(transform.localScale.x, s)) transform.localScale = new Vector3(s, s, 1f);
    }
}
