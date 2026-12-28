using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 코드로 UI를 만드는 공용 도우미 (런타임 TestBoot와 에디터 자동 세팅이 같이 쓴다).
/// 패널은 반투명 어두운 둥근 상자 — 3D 배경 위에서도 글자가 잘 보이게.
/// </summary>
public static class UIBuilder
{
    /// <summary>패널에 쓸 둥근 상자 스프라이트. 에디터에서는 저장된 PNG 에셋을 넣어준다 (씬에 저장되도록).</summary>
    public static Sprite BoxSprite;

    public static readonly Color PanelColor = UITheme.Ink;          // 먹색 반투명: 뒤의 무대가 은은하게 비친다
    public static readonly Color PanelBorder = UITheme.Line;   // 얇은 중립색 테두리 (황동은 강조에만)

    private static Font font;

    public static Font DefaultFont
    {
        get
        {
            if (font == null)
            {
                // 게임 글꼴 (Resources/Fonts). ◈ └ ─ 같은 몇몇 기호가 없어서 글 속에서는 ❖ ↳ ― 를 쓴다
                font = Resources.Load<Font>("Fonts/LevelUp-Regular");
                if (font != null) return font;
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            }
            return font;
        }
    }

    private static Sprite Box { get { return BoxSprite != null ? BoxSprite : ProceduralSprites.RoundedBox(); } }

    /// <summary>패널 상자 스프라이트 (에디터에서 저장한 에셋이 있으면 그것, 없으면 코드로 만든 것)</summary>
    public static Sprite BoxSpriteOrDefault { get { return Box; } }

    // ─────────────────────────── 기본 ───────────────────────────

    public static RectTransform Rect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    /// <summary>어두운 둥근 패널 + 얇은 황동 테두리.</summary>
    public static Image Panel(string name, Transform parent, Color? color = null, bool border = true)
    {
        RectTransform rt = Rect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = Box;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1.6f;   // 모서리를 조금 더 작게 → 덜 투박하게
        img.color = color ?? PanelColor;

        if (border)
        {
            if (Application.isPlaying) UITheme.Border(img, PanelBorder);   // 또렷한 테두리 선 (실행 중에 그리는 그림이라 실행 중에만)
            else
            {
                // 에디터에서 씬에 저장할 때는 Outline으로 — 실행하면 UITheme.StylePanel이 선 테두리로 바꾼다
                Outline o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = PanelBorder;
                o.effectDistance = new Vector2(UITheme.BorderWidth, -UITheme.BorderWidth);
            }
        }
        return img;
    }

    public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor anchor, bool outline = true)
    {
        RectTransform rt = Rect(name, parent);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = UITheme.FontFor(size);
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;   // 글자가 클릭(카드/적)을 가로채지 않게

        if (outline)
        {
            // 두꺼운 외곽선은 한글을 뭉개 보이게 해서 옅은 그림자로 대신한다
            Shadow s = rt.gameObject.AddComponent<Shadow>();
            s.effectColor = UITheme.Shadow;
            s.effectDistance = new Vector2(1f, -1.5f);
        }
        return t;
    }

    public static Button Button(string name, Transform parent, string label, Color color, int fontSize = 30)
    {
        Image img = Panel(name, parent, color);
        Button button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;

        ColorBlock cb = button.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        cb.disabledColor = UITheme.Spent;
        button.colors = cb;
        // 누른 버튼이 선택된 채 남으면 다음 Enter · Space가 그 버튼을 또 누른다
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        Text t = Label("Label", img.transform, label, fontSize, UITheme.TextMain, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform);
        UIButtonFeel.Ensure(button);   // 올리면 커지고 누르면 눌린다 (실행 중에만 붙는다)
        return button;
    }

    /// <summary>왼→오로 차오르는 게이지. 반환값은 채움 Image (fillAmount 0~1).</summary>
    public static Image Gauge(string name, Transform parent, Color fillColor)
    {
        Image bg = Panel(name, parent, UITheme.Inset, false);

        RectTransform fillRt = Rect("Fill", bg.transform);
        Stretch(fillRt, 4f);
        Image fill = fillRt.gameObject.AddComponent<Image>();
        fill.sprite = Box;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0f;
        fill.color = fillColor;
        fill.raycastTarget = false;
        return fill;
    }

    /// <summary>
    /// 마우스 휠/드래그로 스크롤되는 로그 패널. 반환값은 내용 Text (BattleManager.battleLogText에 연결).
    /// 구조: Panel(ScrollRect) → Title / Viewport(RectMask2D) → Content(Text + ContentSizeFitter) / Scrollbar
    /// </summary>
    public static Text ScrollLog(string name, Transform parent, string title)
    {
        Image panel = Panel(name, parent);
        RectTransform panelRt = panel.rectTransform;

        Text titleText = Label("Title", panelRt, title, 22, UITheme.Brass, TextAnchor.UpperLeft);
        Place(titleText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(-32f, 32f));

        RectTransform viewport = Rect("Viewport", panelRt);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(16f, 12f);
        viewport.offsetMax = new Vector2(-28f, -44f);
        viewport.gameObject.AddComponent<RectMask2D>();

        RectTransform content = Rect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        Text text = content.gameObject.AddComponent<Text>();
        text.font = UITheme.BodyFont;
        text.fontSize = 20;
        text.lineSpacing = 1.1f;
        text.color = UITheme.TextMain;
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 스크롤바 (오른쪽 얇은 막대)
        Image barBg = Panel("Scrollbar", panelRt, UITheme.Hairline, false);
        Place(barBg.rectTransform, new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0.5f), new Vector2(-8f, -16f), new Vector2(12f, -56f));
        RectTransform slide = Rect("Sliding Area", barBg.transform);
        Stretch(slide);
        Image handle = Panel("Handle", slide, UITheme.Alpha(UITheme.Brass, 0.8f), false);
        Stretch(handle.rectTransform);
        Scrollbar bar = barBg.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;

        // 패널 자체가 휠 입력을 받도록 (배경 Image가 raycast 대상)
        ScrollRect scroll = panel.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35f;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        scroll.verticalScrollbarSpacing = 4f;

        return text;
    }
}
