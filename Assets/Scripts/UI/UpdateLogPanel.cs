using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 업데이트 로그 — 버전마다 바뀐 점을 새것부터 죽 보여 주는 창 (내용은 UpdateHistory).
///   업데이트한 뒤 처음 켜면 시작 화면에서 저절로 한 번 뜨고, 그 뒤에는 시작 화면 오른쪽 아래의 [업데이트 로그]로 연다.
///   지난번에 본 버전보다 새로운 것에는 "새로 바뀜" 표시가 붙는다. 휠 · ↑ ↓ 로 내리고 Esc · [닫기]로 닫는다.
/// </summary>
public class UpdateLogPanel : MonoBehaviour
{
    private static UpdateLogPanel instance;
    public static bool IsOpen { get { return instance != null; } }

    private const string SeenKey = "update.seen";
    private const float Width = 1040f, Height = 840f, Side = 48f, VersionW = 184f;

    private ScrollRect scroll;
    private float openedAt;

    /// <summary>이 버전의 바뀐 점을 아직 안 봤다 (업데이트한 뒤 처음 켰다)</summary>
    public static bool Unseen { get { return PlayerPrefs.GetString(SeenKey, "") != UpdateHistory.Current; } }

    /// <summary>parent(시작 화면 바탕) 위에 띄운다. 띄운 순간 이 버전은 본 것이 된다</summary>
    public static void Open(Transform parent)
    {
        if (instance != null) return;
        string seen = PlayerPrefs.GetString(SeenKey, "");
        instance = Build(parent, seen);
        instance.openedAt = Time.unscaledTime;
        PlayerPrefs.SetString(SeenKey, UpdateHistory.Current);
        PlayerPrefs.Save();
    }

    public static void Close()
    {
        if (instance == null) return;
        Destroy(instance.gameObject);
        instance = null;
    }

    void Update()
    {
        // 뜨는 동안(글 높이가 정해지고 창이 커지는 사이) 스크롤 막대의 처음 값이 목록을 끌어내리지 않게 맨 위에 붙잡아 둔다
        if (Time.unscaledTime - openedAt < 0.3f) { scroll.verticalNormalizedPosition = 1f; return; }
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }

        float move = (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);
        float hidden = scroll.content.rect.height - scroll.viewport.rect.height;
        if (move != 0f && hidden > 1f)
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition - move * 900f * Time.unscaledDeltaTime / hidden);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private static UpdateLogPanel Build(Transform parent, string seen)
    {
        Vector2 topLeft = new Vector2(0f, 1f), bottomRight = new Vector2(1f, 0f);

        Image dim = UIBuilder.Panel("UpdateLog", parent, UITheme.Scrim, false);
        dim.sprite = null;
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        UpdateLogPanel panel = dim.gameObject.AddComponent<UpdateLogPanel>();

        Image window = UIBuilder.Panel("Window", UIFit.Wrap(dim.transform, new Vector2(Width, Height)), UITheme.Window);
        UIBuilder.Stretch(window.rectTransform);
        UITheme.Elevate(window, 0.7f);
        UIPop.Ensure(window.gameObject, 0.95f, 0.16f);

        Text title = UIBuilder.Label("Title", window.transform, "업데이트 로그", 40, UITheme.Brass, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, topLeft, topLeft, topLeft, new Vector2(Side, -32f), new Vector2(600f, 56f));

        // 버전 목록 (스크롤)
        RectTransform viewport = UIBuilder.Rect("Viewport", window.transform);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(Side, 108f);
        viewport.offsetMax = new Vector2(-Side - UITheme.S6, -112f);
        viewport.gameObject.AddComponent<RectMask2D>();
        Image hit = viewport.gameObject.AddComponent<Image>();
        hit.color = Color.clear;   // 글 사이 빈 곳에서도 휠이 먹게

        RectTransform content = UIBuilder.Rect("Content", viewport);
        content.anchorMin = topLeft;
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        VerticalLayoutGroup v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = UITheme.S6;
        v.childControlWidth = v.childControlHeight = v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 처음 깐 사람에게는 모두 새것이라 표시하지 않는다
        int fresh = string.IsNullOrEmpty(seen) ? 0 : UpdateHistory.All.FindIndex(e => e.version == seen);
        for (int i = 0; i < UpdateHistory.All.Count; i++)
        {
            if (i > 0) Line(content);
            Section(content, UpdateHistory.All[i], i < fresh);
        }

        Image barBg = UIBuilder.Panel("Scrollbar", window.transform, UITheme.Hairline, false);
        RectTransform bar = barBg.rectTransform;
        bar.anchorMin = bottomRight;
        bar.anchorMax = Vector2.one;
        bar.offsetMin = new Vector2(-Side - UITheme.S2, 108f);
        bar.offsetMax = new Vector2(-Side, -112f);
        RectTransform slide = UIBuilder.Rect("Sliding Area", bar);
        UIBuilder.Stretch(slide);
        Image handle = UIBuilder.Panel("Handle", slide, UITheme.Alpha(UITheme.Brass, 0.7f), false);
        UIBuilder.Stretch(handle.rectTransform);
        Scrollbar sb = barBg.gameObject.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;
        sb.handleRect = handle.rectTransform;
        sb.targetGraphic = handle;
        sb.value = 1f;   // 맨 위부터

        panel.scroll = viewport.gameObject.AddComponent<ScrollRect>();
        panel.scroll.viewport = viewport;
        panel.scroll.content = content;
        panel.scroll.horizontal = false;
        panel.scroll.movementType = ScrollRect.MovementType.Clamped;
        panel.scroll.scrollSensitivity = 40f;
        panel.scroll.verticalScrollbar = sb;

        Button close = UIBuilder.Button("Close", window.transform, "닫기 (Esc)", UITheme.BrassFill, 22);
        UITheme.StyleButton(close, true, 22);
        UIBuilder.Place((RectTransform)close.transform, bottomRight, bottomRight, bottomRight, new Vector2(-Side, 32f), new Vector2(200f, 52f));
        close.onClick.AddListener(Close);
        return panel;
    }

    /// <summary>버전 하나: 왼쪽에 버전과 날짜, 오른쪽에 제목과 바뀐 점</summary>
    private static void Section(RectTransform content, UpdateHistory.Entry e, bool isNew)
    {
        RectTransform row = UIBuilder.Rect("v" + e.version, content);
        HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = UITheme.S4;
        h.childAlignment = TextAnchor.UpperLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        int head = UIPrefs.Size(26), body = UIPrefs.Size(20), small = UIPrefs.Size(18);
        string left = $"<size={head}><b><color={UITheme.HexBrass}>{e.version}</color></b></size>\n<color={UITheme.HexMuted}>{e.date}</color>";
        if (isNew) left += $"\n<color={UITheme.HexGold}><b>새로 바뀜</b></color>";
        Text version = UIBuilder.Label("Version", row, left, small, UITheme.TextMain, TextAnchor.UpperLeft);
        version.lineSpacing = 1.15f;
        LayoutElement vl = version.gameObject.AddComponent<LayoutElement>();
        vl.minWidth = vl.preferredWidth = VersionW;

        StringBuilder s = new StringBuilder($"<size={head}><b>{e.title}</b></size>");
        foreach (string line in e.lines) s.Append("\n<color=").Append(UITheme.HexBrass).Append(">·</color> ").Append(line);
        Text text = UIBuilder.Label("Text", row, s.ToString(), body, UITheme.TextMain, TextAnchor.UpperLeft);
        text.lineSpacing = 1.25f;
        LayoutElement tl = text.gameObject.AddComponent<LayoutElement>();
        tl.minWidth = 0f;
        tl.preferredWidth = 0f;
        tl.flexibleWidth = 1f;
    }

    private static void Line(RectTransform content)
    {
        Image line = UIBuilder.Panel("Line", content, UITheme.Line, false);
        line.sprite = null;
        line.raycastTarget = false;
        LayoutElement le = line.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 1f;
    }
}
