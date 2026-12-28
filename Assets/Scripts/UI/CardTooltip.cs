using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 손패 카드에 마우스를 올리면 카드 옆(오른쪽, 자리가 없으면 왼쪽)에 뜨는 자세한 정보창.
/// 카드 면에는 주사위 그림과 범위만 있고, 효과 전문은 여기서 본다.
///
///   초침 찌르기                     ← 이름
///   2칸   고철   기력 0             ← 칸 · 등급 · 기력 (장력 · 소멸 · 선천)
///   "맞물린 톱니는 놓아주지 않는다."
///   (천) 천공 1~3                   ← 주사위 그림 + 종류 + 범위
///        [맞물림 승리시] 다음 칸 위력 +2   ← 그 주사위의 효과 (줄마다)
///   (천) 천공 2~4
///   용어
///   위력: 주사위 눈에 더한다
///
/// 직접 붙일 필요 없음 — CardView가 마우스 올림/내림 때 Show/Hide를 부르면 전용 Canvas를 알아서 만든다.
/// </summary>
public class CardTooltip : MonoBehaviour
{
    private const float PanelWidth = 380f;
    private const float IconSize = 36f;

    private static CardTooltip instance;

    private RectTransform canvasRect, panel;
    private Text head, flavor, footer;
    private readonly List<GameObject> rows = new List<GameObject>();
    private RectTransform current;   // 정보창을 띄운 카드 (손패 카드나 보상 타일)

    public static void Show(CardView view)
    {
        if (view == null || view.BoundCard == null || view.BoundCard.data == null) return;
        Show((RectTransform)view.transform, view.BoundCard.data, view.BoundCard.entry);
    }

    public static void Hide(CardView view)
    {
        if (view != null) Hide((RectTransform)view.transform);
    }

    /// <summary>카드(손패 카드 · 보상 화면의 타일) 옆에 띄운다 (entry = 덱에 있는 카드면 뒤틀림 표시용)</summary>
    public static void Show(RectTransform tile, CardData card, DeckEntry entry = null)
    {
        if (tile == null || card == null) return;
        if (instance == null) instance = Create();
        instance.current = tile;
        instance.Fill(card, entry);
    }

    public static void Hide(RectTransform tile)
    {
        if (instance != null && instance.current == tile) instance.current = null;
    }

    private static CardTooltip Create()
    {
        GameObject go = new GameObject("CardTooltipCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 650;   // 손패 · 승리/갈림길 화면(600)보다 위, 결과 화면(700)보다 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        CardTooltip tip = go.AddComponent<CardTooltip>();
        tip.canvasRect = (RectTransform)go.transform;

        // 폭은 고정, 높이만 내용에 맞춰 늘어나는 패널
        Image bg = UIBuilder.Panel("Tooltip", go.transform, UITheme.Window);
        bg.raycastTarget = false;
        tip.panel = bg.rectTransform;
        tip.panel.pivot = new Vector2(0f, 1f);
        tip.panel.anchorMin = tip.panel.anchorMax = Vector2.zero;
        tip.panel.sizeDelta = new Vector2(PanelWidth, 100f);

        VerticalLayoutGroup layout = bg.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset((int)UITheme.S4, (int)UITheme.S4, (int)UITheme.S3, (int)UITheme.S3);
        layout.spacing = UITheme.S2;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = bg.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        tip.head = tip.NewText("Head", bg.transform);
        tip.flavor = tip.NewText("Flavor", bg.transform);
        tip.footer = tip.NewText("Footer", bg.transform);
        UIPrefs.Bind(tip.panel, () => tip.panel.sizeDelta = new Vector2(PanelWidth * UIPrefs.TextScale, tip.panel.sizeDelta.y));   // 글자가 커지면 폭도 같이 (한 줄에 들어가는 글자 수를 지킨다)

        UITheme.Elevate(bg, 0.7f);
        UIPop.Ensure(bg.gameObject, 0.96f, 0.1f);
        bg.gameObject.SetActive(false);
        return tip;
    }

    private Text NewText(string name, Transform parent)
    {
        Text t = UIBuilder.Label(name, parent, "", 18, UITheme.TextMain, TextAnchor.UpperLeft);
        UIPrefs.BindText(t, 18);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.supportRichText = true;
        t.lineSpacing = 1f;
        return t;
    }

    /// <summary>주사위 한 줄: 왼쪽에 둥근 그림, 오른쪽에 종류 · 범위와 그 아래 효과 줄들</summary>
    private Text Row(int index)
    {
        while (rows.Count <= index)
        {
            RectTransform row = UIBuilder.Rect("Die", panel);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = UITheme.S3;
            h.childAlignment = TextAnchor.UpperLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            RectTransform icon = UIBuilder.Rect("Art", row);
            Image img = icon.gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            LayoutElement ie = icon.gameObject.AddComponent<LayoutElement>();
            ie.minWidth = ie.preferredWidth = IconSize;
            ie.minHeight = ie.preferredHeight = IconSize;

            Text t = NewText("Text", row);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            rows.Add(row.gameObject);
        }
        return rows[index].GetComponentInChildren<Text>(true);
    }

    private void Fill(CardData d, DeckEntry entry)
    {
        bool absorbed = entry != null && entry.absorbed;

        // 머리: 이름 + 칸 · 등급 · 기력 (장력 · 소멸 · 선천)
        string rarityHex = "#" + ColorUtility.ToHtmlStringRGB(DiceInfo.RarityColor(d.rarity));
        string h = $"<size={UIPrefs.Size(22)}><b>{(absorbed ? "❖ " : "")}{d.cardName}</b></size>\n" +
                   $"<color={UITheme.HexGold}>{DiceInfo.LengthLabel(d)}</color>   <color={rarityHex}>{DiceInfo.RarityName(d.rarity)}</color>   <color={UITheme.HexKi}>기력 {d.cost}</color>";
        if (d.requireTension > 0) h += $"   <color={UITheme.HexTension}>장력 {d.requireTension}단계 필요</color>";
        if (d.exhaust) h += $"   <color={UITheme.HexBad}>소멸</color>";
        if (d.innate) h += $"   <color={UITheme.HexGold}>선천</color>";
        head.text = h;

        flavor.gameObject.SetActive(!string.IsNullOrEmpty(d.cardDescription));
        flavor.text = $"<color={UITheme.HexMuted}><i>{d.cardDescription}</i></color>";

        // 주사위마다 한 줄
        int n = 0;
        if (!d.instant && d.diceList != null)
        {
            foreach (DiceData die in d.diceList)
            {
                if (die == null) continue;
                Text t = Row(n);
                rows[n].GetComponentInChildren<Image>(true).sprite = Illustrator.DieArt(die.diceDetail);
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.Append($"<color={DiceInfo.ColorHex(die.diceDetail)}><b>{DiceInfo.Name(die.diceDetail)}</b></color>  <b>{die.minRoll}~{die.maxRoll}</b>");
                if (die.effects != null)
                    foreach (DiceEffect fx in die.effects)
                        if (fx != null) sb.Append($"\n<color={UITheme.HexEffect}>{fx.Describe()}</color>");
                t.text = sb.ToString();
                rows[n].SetActive(true);
                n++;
            }
        }
        for (int i = n; i < rows.Count; i++) rows[i].SetActive(false);
        // 순서: 머리 → 풍미 글 → 주사위 줄들 → 꼬리 (판에는 그림자 같은 다른 자식도 있으니 머리 자리부터 센다)
        int at = head.transform.GetSiblingIndex();
        flavor.transform.SetSiblingIndex(at + 1);
        for (int i = 0; i < rows.Count; i++) rows[i].transform.SetSiblingIndex(at + 2 + i);
        footer.transform.SetSiblingIndex(at + 2 + rows.Count);

        // 꼬리: 즉발 효과 · 용어 · 흡수한 기억
        System.Text.StringBuilder f = new System.Text.StringBuilder();
        if (d.instant) f.Append(DiceInfo.InstantLines(d));
        string baseTerms = DiceInfo.BaseTerms(d, absorbed);
        string keywords = DiceInfo.Keywords(d);
        string terms = baseTerms.Length > 0 && keywords.Length > 0 ? baseTerms + "\n" + keywords : baseTerms + keywords;
        if (terms.Length > 0)
        {
            if (f.Length > 0) f.Append('\n');
            f.Append($"<color={UITheme.HexBrass}><b>용어</b></color>\n{terms}");
        }
        if (absorbed)
        {
            if (f.Length > 0) f.Append('\n');
            f.Append($"<color={UITheme.HexAbsorb}>흡수한 기억 · 뒤틀림 {entry.corruption}. 쓸 때마다 기억이 새어 나와 나를 해칠 수 있다</color>");
        }
        footer.text = f.ToString();
        footer.gameObject.SetActive(f.Length > 0);
    }

    private static readonly Vector3[] Corners = new Vector3[4];

    void LateUpdate()
    {
        // 태엽판을 골라 시계판이 가운데로 나온 동안은 숨긴다 — 고른 카드 옆에 뜬 정보창이 시계판과 설명 줄을 덮었다
        // (고른 태엽판 이름은 시계판 가운데에 나온다)
        bool show = current != null && current.gameObject.activeInHierarchy && !ClockDial.IsOpen;
        if (panel.gameObject.activeSelf != show) panel.gameObject.SetActive(show);
        if (!show) return;

        // 카드 네 모서리의 화면 좌표 → 이 Canvas 좌표 (카드 Canvas가 Overlay든 Camera든 동작)
        Canvas cardCanvas = current.GetComponentInParent<Canvas>();
        Camera cam = cardCanvas != null && cardCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? cardCanvas.worldCamera : null;

        Vector3[] corners = Corners;   // 매 프레임 새 배열을 만들지 않게
        current.GetWorldCorners(corners);   // 0 왼쪽 아래, 1 왼쪽 위, 2 오른쪽 위, 3 오른쪽 아래
        Vector2 canvasSize = canvasRect.rect.size;
        Vector2 Local(Vector3 world)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 l);
            return l + canvasSize * 0.5f;   // 왼쪽 아래(0,0) 기준 좌표로
        }
        // 부채꼴로 기운 카드도 있으니 네 모서리 중 가장 오른쪽 · 왼쪽 · 위를 쓴다
        float right = float.MinValue, left = float.MaxValue, top = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 c = Local(corners[i]);
            right = Mathf.Max(right, c.x); left = Mathf.Min(left, c.x); top = Mathf.Max(top, c.y);
        }

        // 오른쪽에 두고, 화면 밖으로 나가면 왼쪽에
        Vector2 size = panel.rect.size;
        const float gap = 12f, edge = 8f;
        bool onRight = right + gap + size.x <= canvasSize.x - edge || left - gap - size.x < edge;
        panel.pivot = new Vector2(onRight ? 0f : 1f, 1f);
        Vector2 pos = new Vector2(onRight ? right + gap : left - gap, top);
        pos.y = Mathf.Clamp(pos.y, size.y + edge, canvasSize.y - edge);   // 아래 · 위 끝을 넘지 않게
        panel.anchoredPosition = pos;
    }

    /// <summary>한 덩어리 글 (편집기의 미리 보기)</summary>
    public static string BuildText(CardData d, DeckEntry entry)
    {
        bool absorbed = entry != null && entry.absorbed;

        string rarityHex = "#" + ColorUtility.ToHtmlStringRGB(DiceInfo.RarityColor(d.rarity));
        string s = $"<size={UIPrefs.Size(21)}><b>{(absorbed ? "❖ " : "")}{d.cardName}</b></size>   " +
                   $"<color={rarityHex}>{DiceInfo.RarityName(d.rarity)}</color>   <color={UITheme.HexKi}>기력 {d.cost}</color>   <color={UITheme.HexGold}>{DiceInfo.LengthLabel(d)}</color>";
        if (d.requireTension > 0)
            s += $"   <color={UITheme.HexTension}>장력 {d.requireTension}단계 필요</color>";

        if (d.exhaust) s += $"\n<color={UITheme.HexBad}>소멸</color>";
        if (d.innate) s += $"\n<color={UITheme.HexGold}>선천</color>";

        if (!string.IsNullOrEmpty(d.cardDescription))
            s += $"\n<color={UITheme.HexMuted}><i>{d.cardDescription}</i></color>";

        string detail = DiceInfo.Detail(d);
        if (detail.Length > 0) s += $"\n<color={UITheme.HexBrass}><b>칸</b></color>\n" + detail;

        // 용어: 이 태엽판에 나오는 낱말마다 한 줄 설명 (등급 · 흡수 · 뒤틀림 → 효과)
        string baseTerms = DiceInfo.BaseTerms(d, absorbed);
        string keywords = DiceInfo.Keywords(d);
        string terms = baseTerms.Length > 0 && keywords.Length > 0 ? baseTerms + "\n" + keywords : baseTerms + keywords;
        if (terms.Length > 0) s += $"\n<color={UITheme.HexBrass}><b>용어</b></color>\n" + terms;

        if (absorbed)
            s += $"\n<color={UITheme.HexAbsorb}>흡수한 기억 · 뒤틀림 {entry.corruption}. 쓸 때마다 기억이 새어 나와 나를 해칠 수 있다</color>";
        return s;
    }
}

/// <summary>
/// 보상 화면의 카드 타일에 붙인다: 마우스를 올리면 살짝 커지고 정보창(용어 설명 포함)이 뜬다.
/// 손패 카드와 같은 정보를 보여주어, 고르기 전에 무슨 카드인지 헷갈리지 않게 한다.
/// </summary>
public class CardHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    public CardData card;
    public DeckEntry entry;
    [Tooltip("평소 크기 (골라 둔 카드는 조금 크게)")]
    public float baseScale = 1f;
    public float hoverScale = 1.05f;

    private bool hovered;

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
    {
        hovered = true;
        CardTooltip.Show((RectTransform)transform, card, entry);
    }

    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
    {
        hovered = false;
        CardTooltip.Hide((RectTransform)transform);
    }

    void Update()
    {
        float target = baseScale * (hovered ? hoverScale : 1f);
        float s = Mathf.MoveTowards(transform.localScale.x, target, Time.unscaledDeltaTime * 1.5f);
        transform.localScale = new Vector3(s, s, 1f);
    }

    void OnDisable()
    {
        hovered = false;
        CardTooltip.Hide((RectTransform)transform);
    }
}
