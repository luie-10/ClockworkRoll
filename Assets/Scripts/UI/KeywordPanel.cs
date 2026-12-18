using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 키워드와 정렬 — 누르는 단추를 묶음마다 늘어놓은 판 (사전 · 편집기의 고르기 창이 같이 쓴다).
/// 누를 때마다 조건(SearchQuery)을 바꾸고 changed를 부른다. 찾는 일은 ContentSearch가 한다.
/// </summary>
public class KeywordPanel : MonoBehaviour
{
    private const float ChipH = 44f, Gap = 8f, GroupGap = 16f, LabelW = 104f, FootH = 68f;
    private const int FontSize = 18;

    private RectTransform content;
    private ScrollRect scroll;
    private Button clear;
    private SearchQuery query;
    private Action changed;

    private class Chip { public Button button; public Func<bool> on; }
    private readonly List<Chip> chips = new List<Chip>();

    /// <summary>parent를 채우는 판을 만든다</summary>
    public static KeywordPanel Create(RectTransform parent, Action changed)
    {
        RectTransform root = UIBuilder.Rect("Keywords", parent);
        UIBuilder.Stretch(root);
        KeywordPanel p = root.gameObject.AddComponent<KeywordPanel>();
        p.changed = changed;

        RectTransform view = UIBuilder.Rect("Viewport", root);
        view.anchorMin = Vector2.zero;
        view.anchorMax = Vector2.one;
        view.offsetMin = new Vector2(0f, FootH);
        view.offsetMax = Vector2.zero;
        view.gameObject.AddComponent<RectMask2D>();
        Image hit = view.gameObject.AddComponent<Image>();
        hit.color = Color.clear;   // 빈 곳에서도 휠이 먹게
        p.content = UIBuilder.Rect("Content", view);
        p.content.anchorMin = new Vector2(0f, 1f);
        p.content.anchorMax = Vector2.one;
        p.content.pivot = new Vector2(0.5f, 1f);
        p.content.anchoredPosition = Vector2.zero;
        p.content.sizeDelta = Vector2.zero;
        p.scroll = view.gameObject.AddComponent<ScrollRect>();
        p.scroll.viewport = view;
        p.scroll.content = p.content;
        p.scroll.horizontal = false;
        p.scroll.movementType = ScrollRect.MovementType.Clamped;
        p.scroll.scrollSensitivity = 40f;

        p.clear = UIBuilder.Button("Clear", root, "고른 키워드 지우기", UITheme.InkSolid, 20);
        UITheme.StyleButton(p.clear, false, 20);
        UIBuilder.Place((RectTransform)p.clear.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(232f, 48f));
        p.clear.onClick.AddListener(() => { Sfx.Play(SfxId.Click); p.query.picked.Clear(); p.Restyle(); p.changed(); });
        return p;
    }

    /// <summary>이 목록에 맞는 단추를 깐다 (width = 판의 안쪽 너비)</summary>
    public void Show(SearchKind kind, SearchQuery q, List<SearchEntry> entries, float width)
    {
        query = q;
        chips.Clear();
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            GameObject old = content.GetChild(i).gameObject;
            old.SetActive(false);
            Destroy(old);
        }

        float y = 0f;
        string[] sorts = ContentSearch.Sorts(kind);
        Group("정렬", sorts.Length, width, ref y, i => sorts[i], i => q.sort == i, i => q.sort = i);
        foreach (KeyValuePair<string, List<SearchTag>> g in ContentSearch.Options(kind, entries))
        {
            List<SearchTag> tags = g.Value;
            Group(g.Key, tags.Count, width, ref y, i => tags[i].label, i => q.picked.Contains(tags[i].Key),
                  i => { if (!q.picked.Remove(tags[i].Key)) q.picked.Add(tags[i].Key); });
        }
        content.sizeDelta = new Vector2(0f, y);
        content.anchoredPosition = Vector2.zero;
        Restyle();
    }

    private void Group(string title, int count, float width, ref float y, Func<int, string> label, Func<int, bool> on, Action<int> press)
    {
        Vector2 topLeft = new Vector2(0f, 1f);
        Text t = UIBuilder.Label("Group", content, title, FontSize, UITheme.TextMuted, TextAnchor.MiddleLeft);
        UIBuilder.Place(t.rectTransform, topLeft, topLeft, topLeft, new Vector2(0f, -y), new Vector2(LabelW - Gap, ChipH));

        float x = LabelW;
        for (int i = 0; i < count; i++)
        {
            int k = i;
            Button b = UIBuilder.Button("Chip " + label(i), content, label(i), UITheme.InkSolid, FontSize);
            UITheme.StyleToggle(b, false, FontSize);
            float w = Mathf.Max(52f, Mathf.Ceil(b.GetComponentInChildren<Text>().preferredWidth) + 28f);
            if (x > LabelW && x + w > width) { x = LabelW; y += ChipH + Gap; }
            UIBuilder.Place((RectTransform)b.transform, topLeft, topLeft, topLeft, new Vector2(x, -y), new Vector2(w, ChipH));
            x += w + Gap;
            b.onClick.AddListener(() => { Sfx.Play(SfxId.Click); press(k); Restyle(); changed(); });
            chips.Add(new Chip { button = b, on = () => on(k) });
        }
        y += ChipH + GroupGap;
    }

    private void Restyle()
    {
        foreach (Chip c in chips) UITheme.StyleToggle(c.button, c.on(), FontSize);
        clear.interactable = query != null && query.picked.Count > 0;
    }
}

/// <summary>찾는 글을 쓰는 칸. 글자를 치다 잠깐 멈추면 changed를 부른다 (칠 때마다 긴 목록을 다시 만들지 않게)</summary>
public class SearchBox : MonoBehaviour
{
    public InputField Field { get; private set; }
    private Action<string> changed;
    private Button clear;
    private float dueAt = -1f;
    private bool wasFocused;

    /// <summary>글을 쓰는 중이거나 방금 막 끝냈다 (Esc가 창까지 닫지 않게)</summary>
    public bool Typing { get { return Field.isFocused || wasFocused; } }

    public static SearchBox Create(Transform parent, Action<string> changed)
    {
        Image bg = UIBuilder.Panel("Search", parent, UITheme.Inset);
        SearchBox box = bg.gameObject.AddComponent<SearchBox>();
        box.changed = changed;

        Text text = UIBuilder.Label("Text", bg.transform, "", 20, UITheme.TextMain, TextAnchor.MiddleLeft, false);
        text.supportRichText = false;
        Text hint = UIBuilder.Label("Placeholder", bg.transform, "검색", 20, UITheme.TextDim, TextAnchor.MiddleLeft, false);
        foreach (Text t in new[] { text, hint })
        {
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(16f, 4f);
            t.rectTransform.offsetMax = new Vector2(-52f, -4f);
        }

        InputField f = box.Field = bg.gameObject.AddComponent<InputField>();
        f.targetGraphic = bg;
        f.textComponent = text;
        f.placeholder = hint;
        f.lineType = InputField.LineType.SingleLine;
        f.caretColor = UITheme.BrassBright;
        f.selectionColor = UITheme.Alpha(UITheme.Brass, 0.35f);

        box.clear = UIBuilder.Button("Clear", bg.transform, "×", UITheme.InkSolid, 22);
        UITheme.StyleButton(box.clear, false, 22);
        Vector2 right = new Vector2(1f, 0.5f);
        UIBuilder.Place((RectTransform)box.clear.transform, right, right, right, new Vector2(-4f, 0f), new Vector2(40f, 40f));
        box.clear.onClick.AddListener(() => { Sfx.Play(SfxId.Click); f.text = ""; });
        box.clear.gameObject.SetActive(false);

        f.onValueChanged.AddListener(_ =>
        {
            box.dueAt = Time.unscaledTime + 0.15f;
            box.clear.gameObject.SetActive(f.text.Length > 0);
        });
        return box;
    }

    /// <summary>조용히 글을 바꾼다 (changed를 부르지 않는다)</summary>
    public void Set(string s)
    {
        Field.SetTextWithoutNotify(s ?? "");
        clear.gameObject.SetActive(Field.text.Length > 0);
        dueAt = -1f;
    }

    void Update()
    {
        if (dueAt < 0f || Time.unscaledTime < dueAt) return;
        dueAt = -1f;
        changed(Field.text);
    }

    void LateUpdate() { wasFocused = Field.isFocused; }
}
