using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 손패에 표시되는 카드 UI 한 장.
/// - 등급(고철~금단)에 따라 배경 색이 달라진다.
/// - 적에게서 흡수한 카드(◈)는 보라색 톤과 뒤틀림 수치가 표시된다.
/// - 카드 면에는 대략만: 주사위마다 둥근 그림(Illustrator.DieArt) + 범위. 효과가 붙은 주사위는 분홍 점.
/// - 마우스를 올리면 카드가 커지며 맨 앞으로 오고, 옆에 자세한 정보창(CardTooltip: 주사위별 효과 전문 · 용어)이 뜬다.
/// - 기력이 모자라 지금 못 쓰는 카드는 흐려지고 기력 글자가 빨개진다.
/// - 클릭하면 BattleManager로 전달된다.
/// 프리팹 구조는 그대로 — 추가 연출(정렬용 Canvas, CanvasGroup 등)은 실행 중에 알아서 붙인다.
/// </summary>
public class CardView : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI 참조 (프리팹에 연결)")]
    [SerializeField] private Text nameText;
    [SerializeField] private Text costText;
    [SerializeField] private Text diceText;
    [SerializeField] private Image backgroundImage;

    [Header("선택 표시")]
    private static readonly Color selectedColor = UITheme.Gold;

    [Header("마우스 올림 연출")]
    [SerializeField] private float hoverScale = 1.15f;
    [SerializeField] private float selectedScale = 1.08f;
    [SerializeField] private float unusableAlpha = 0.55f;

    public CardInstance BoundCard { get; private set; }

    public bool IsHovered { get { return hovered; } }
    public bool IsSelected { get { return selected; } }

    private System.Action<CardView> onClicked;
    private Color normalColor = Color.white;
    private Color costNormalColor;
    private bool hovered, selected;
    private int usableState = -1;   // -1 = 아직 모름, 0 = 비용이 모자람, 1 = 장력만 모자람, 2 = 쓸 수 있음

    private Canvas sortCanvas;      // 마우스를 올렸을 때 옆 카드들보다 앞에 그리기 위한 Canvas
    private CanvasGroup group;
    private Image dimOverlay;       // 못 쓰는 카드를 덮는 어둠 (투명도로 흐리면 겹친 뒤 카드가 비쳐 지저분하다)

    private Image edge;             // 카드 테두리 선 (등급 색)
    private Text metaText;          // 이름 아래 "1칸 · 고철"
    private Image artImage;         // 이름 아래 그림 (카드 그림이 없으면 자동 일러스트)
    private RectTransform diceRow;  // 주사위 칸 (그림 + 범위, 한 줄에 셋)
    private Color edgeColor = Color.white;

    // 카드 몸통은 어두운 먹색 하나로 통일하고, 등급은 테두리 색으로만 구분한다 (밝은 바탕 + 밝은 글자 문제 해결)
    private static readonly Color cardInk = UITheme.Alpha(UITheme.InkSolid, 1f);
    private static readonly Color selectedInk = UITheme.Alpha(UITheme.BrassDeep, 1f);
    // 흡수 카드(◈) 전용 색
    private static readonly Color absorbedBgColor = UITheme.AbsorbFill;
    private static readonly Color absorbedNameColor = UITheme.AbsorbText;
    private static readonly Color absorbedEdgeColor = UITheme.Absorb;
    private static readonly Color unusableCostColor = UITheme.Bad;

    void Awake()
    {
        // 피벗을 아래쪽으로: 커질 때 손패 받침대 아래로 파고들지 않고 위로 솟는다 (레이아웃 그룹이 피벗을 고려해 배치함)
        RectTransform rect = (RectTransform)transform;
        rect.pivot = new Vector2(0.5f, 0.1f);

        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        sortCanvas = GetComponent<Canvas>();
        if (sortCanvas == null) sortCanvas = gameObject.AddComponent<Canvas>();
        if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();   // 중첩 Canvas는 자기 Raycaster가 있어야 클릭된다

        ApplyLayout();

        // 효과 줄이 많아도 판 밖으로 넘치지 않게 글자 크기 자동 맞춤
        // 프리팹에 저장된 글자도 게임 글꼴로
        foreach (Text t in GetComponentsInChildren<Text>(true)) UITheme.ApplyFont(t);

        FitText(diceText);
        if (diceText != null) UIPrefs.BindText(diceText, 18);
        FitText(nameText);
        FitText(costText);
    }

    /// <summary>
    /// 카드 배치 (프리팹 구조는 그대로 두고 자리/색만 잡는다):
    ///   ┌──────────────────┐  테두리 = 등급 색 (흡수 카드는 보라)
    ///  (2) 카드 이름       │  (2) = 왼쪽 위 모서리에 걸친 기력 배지
    ///   │     1칸 · 고철    │
    ///   │ [   그림    ]     │  cardArt (없으면 Illustrator가 주사위 종류로 그린 문양)
    ///   │ (칼) (방패)       │  주사위 칸: 둥근 그림 + 범위만 (효과가 있으면 분홍 점)
    ///   │ 2~6  3~7          │  효과 전문은 마우스를 올리면 옆에 뜨는 CardTooltip에
    ///   └──────────────────┘
    /// </summary>
    private void ApplyLayout()
    {
        RectTransform self = (RectTransform)transform;
        self.sizeDelta = new Vector2(self.sizeDelta.x, 250f);

        if (backgroundImage != null)
        {
            backgroundImage.color = cardInk;
            backgroundImage.pixelsPerUnitMultiplier = 1.6f;
            edge = UITheme.Border(backgroundImage, edgeColor);
            UITheme.Elevate(backgroundImage, 0.5f);   // 겹쳐 놓인 카드 사이에 그림자가 져서 한 장씩 구분된다
        }

        if (costText != null)
        {
            RectTransform plate = costText.transform.parent as RectTransform;
            if (plate != null && plate != transform)
            {
                plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(0f, 1f);
                plate.anchoredPosition = new Vector2(-12f, 12f);   // 왼쪽 위 모서리에 걸친다 (부채꼴로 겹쳐도 왼쪽은 보인다)
                plate.sizeDelta = new Vector2(46f, 46f);
                Image badge = plate.GetComponent<Image>();
                if (badge != null)
                {
                    badge.sprite = ProceduralSprites.Circle();
                    badge.type = Image.Type.Simple;
                    badge.color = Color.Lerp(UITheme.Backdrop, UITheme.Ki, 0.08f);   // 기력 배지: 바탕색에 기력의 푸른 기를 살짝
                    Outline ring = badge.GetComponent<Outline>();
                    if (ring == null) ring = badge.gameObject.AddComponent<Outline>();
                    ring.effectColor = UITheme.Alpha(UITheme.Ki, 0.7f);
                    ring.effectDistance = new Vector2(1.5f, -1.5f);
                }
            }
            UIBuilder.Stretch(costText.rectTransform);
            UITheme.StyleText(costText, 26, UITheme.Ki, FontStyle.Bold);
            costText.alignment = TextAnchor.MiddleCenter;
        }

        if (nameText != null)
        {
            RectTransform rt = nameText.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(40f, -8f);
            rt.sizeDelta = new Vector2(-46f, 26f);
            UITheme.StyleText(nameText, 19, UITheme.TextMain, FontStyle.Bold);
            nameText.alignment = TextAnchor.MiddleLeft;

            metaText = UIBuilder.Label("MetaText", transform, "", 16, UITheme.TextMuted, TextAnchor.MiddleLeft, false);
            RectTransform m = metaText.rectTransform;
            m.anchorMin = new Vector2(0f, 1f); m.anchorMax = Vector2.one; m.pivot = new Vector2(0f, 1f);
            m.anchoredPosition = new Vector2(40f, -33f);
            m.sizeDelta = new Vector2(-46f, 18f);
            metaText.supportRichText = true;
        }

        if (diceText != null)
        {
            RectTransform plate = diceText.transform.parent as RectTransform;
            if (plate != null && plate != transform)
            {
                plate.anchorMin = Vector2.zero; plate.anchorMax = Vector2.one;
                plate.offsetMin = new Vector2(8f, 8f);
                plate.offsetMax = new Vector2(-8f, -124f);   // 위로 이름(58) + 그림(62)
                Image bg = plate.GetComponent<Image>();
                if (bg != null) bg.color = UITheme.Inset;
            }
            UIBuilder.Stretch(diceText.rectTransform, 8f);
            UITheme.StyleText(diceText, 18, UITheme.TextMain);   // 즉발 효과 · 뒤틀림 줄
            diceText.alignment = TextAnchor.UpperLeft;
            diceText.lineSpacing = 1.05f;

            // 주사위 칸: 그림 위, 범위 아래. 효과 글은 마우스를 올린 정보창에서 본다
            if (plate != null && plate != transform)
            {
                diceRow = UIBuilder.Rect("DiceRow", plate);
                UIBuilder.Stretch(diceRow, 6f);   // 칸은 PlaceDice가 가운데 기준으로 놓는다
            }
        }

        // 그림 칸 (이름 아래, 테두리는 얇은 어둠)
        RectTransform art = UIBuilder.Rect("Art", transform);
        art.anchorMin = new Vector2(0f, 1f); art.anchorMax = Vector2.one; art.pivot = new Vector2(0.5f, 1f);
        art.anchoredPosition = new Vector2(0f, -58f);
        art.sizeDelta = new Vector2(-16f, 62f);
        artImage = art.gameObject.AddComponent<Image>();
        artImage.raycastTarget = false;
        Outline frame = art.gameObject.AddComponent<Outline>();
        frame.effectColor = UITheme.Alpha(Color.black, 0.8f);
        frame.effectDistance = new Vector2(1f, -1f);

        // 못 쓰는 카드 덮개: 카드 모양 그대로 어둡게 덮는다. 기력 배지는 그 위에 두어 빨간 숫자가 또렷하게 보인다
        RectTransform dim = UIBuilder.Rect("Dim", transform);
        UIBuilder.Stretch(dim);
        dimOverlay = dim.gameObject.AddComponent<Image>();
        dimOverlay.sprite = UIBuilder.BoxSpriteOrDefault;
        dimOverlay.type = Image.Type.Sliced;
        dimOverlay.pixelsPerUnitMultiplier = 1.6f;
        dimOverlay.color = UITheme.Alpha(UITheme.InkDeep, 1f - unusableAlpha);
        dimOverlay.raycastTarget = false;
        dim.gameObject.SetActive(false);
        if (costText != null && costText.transform.parent != null && costText.transform.parent != transform)
            costText.transform.parent.SetAsLastSibling();
    }

    /// <summary>
    /// 가장 작은 글자(MinTextSize)로도 상자를 넘치면 끝 줄부터 빼고 남은 마지막 줄에 …를 붙인다.
    /// (그냥 두면 Truncate가 줄 중간을 말없이 잘라 "[적중시] 태엽판"처럼 뜻이 끊긴다. 전체는 마우스를 올린 툴팁에 있다)
    /// </summary>
    private static void ElideToFit(Text t)
    {
        Rect r = t.rectTransform.rect;
        if (r.width <= 0f || r.height <= 0f || string.IsNullOrEmpty(t.text)) return;
        TextGenerationSettings set = t.GetGenerationSettings(r.size);
        set.resizeTextForBestFit = false;
        set.fontSize = Mathf.RoundToInt(t.resizeTextMinSize * t.pixelsPerUnit);
        set.verticalOverflow = VerticalWrapMode.Overflow;
        TextGenerator gen = new TextGenerator();
        List<string> lines = new List<string>(t.text.Replace("\r", "").Split('\n'));
        string fitted = t.text;
        while (gen.GetPreferredHeight(fitted, set) / t.pixelsPerUnit > r.height + 0.5f && lines.Count > 1)
        {
            lines.RemoveAt(lines.Count - 1);
            fitted = string.Join("\n", lines.ToArray()) + " …";
        }
        t.text = fitted;
    }

    private static void FitText(Text t)
    {
        if (t == null) return;
        t.supportRichText = true;
        t.resizeTextForBestFit = true;
        t.resizeTextMaxSize = t.fontSize;
        t.resizeTextMinSize = Mathf.Min(UITheme.MinTextSize, t.fontSize);   // 16 밑으로는 줄지 않는다
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
    }

    /// <summary>HandManager가 카드 데이터를 묶어줄 때 호출.</summary>
    public void Bind(CardInstance card, System.Action<CardView> onClicked)
    {
        BoundCard = card;
        card.view = this;
        this.onClicked = onClicked;

        if (card.data != null)
        {
            bool absorbed = card.entry != null && card.entry.absorbed;
            normalColor = absorbed ? absorbedBgColor : cardInk;
            Color rarity = DiceInfo.RarityColor(card.data.rarity);
            edgeColor = absorbed ? absorbedEdgeColor : UITheme.Alpha(rarity, 0.85f);
            SetSelected(selected);
        }
        if (costText != null) costNormalColor = costText.color;

        Refresh();
    }

    /// <summary>코드로 UI 요소를 직접 연결할 때 사용 (테스트 부트스트래퍼 등).</summary>
    public void Configure(Text nameText, Text costText, Text diceText, Image backgroundImage)
    {
        this.nameText = nameText;
        this.costText = costText;
        this.diceText = diceText;
        this.backgroundImage = backgroundImage;
    }

    public void Refresh()
    {
        if (BoundCard == null || BoundCard.data == null) return;

        CardData d = BoundCard.data;
        DeckEntry entry = BoundCard.entry;
        bool absorbed = entry != null && entry.absorbed;

        if (nameText != null)
        {
            nameText.text = absorbed ? $"❖ {d.cardName}" : d.cardName;
            nameText.color = absorbed ? absorbedNameColor : UITheme.TextMain;
        }

        if (costText != null) costText.text = d.cost.ToString();   // 배지 안의 숫자 = 기력

        if (metaText != null)
        {
            // 칸 = 시계판에서 차지하는 시간
            string rarityHex = ColorUtility.ToHtmlStringRGB(DiceInfo.RarityColor(d.rarity));
            string meta = $"{DiceInfo.LengthLabel(d)}   <color=#{rarityHex}>{DiceInfo.RarityName(d.rarity)}</color>";
            if (d.requireTension > 0) meta += $"   <color={UITheme.HexTension}>장력 {d.requireTension}</color>";
            string keys = DiceInfo.CardKeywords(d);
            if (keys.Length > 0) meta += $"   <color={UITheme.HexGold}>{keys}</color>";
            metaText.text = meta;
        }

        // 주사위 칸: 그림 + 범위만. 즉발 카드는 주사위가 없으니 효과 줄을, 흡수 카드는 뒤틀림을 글로
        bool instant = d.instant;
        if (diceRow != null)
        {
            for (int i = diceRow.childCount - 1; i >= 0; i--) Destroy(diceRow.GetChild(i).gameObject);
            diceRow.gameObject.SetActive(!instant);
            if (!instant && d.diceList != null) PlaceDice(diceRow, d.diceList);
        }
        if (diceText != null)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            if (instant) sb.AppendLine(DiceInfo.InstantLines(d));
            if (absorbed) sb.AppendLine($"<color={UITheme.HexAbsorb}>뒤틀림 {entry.corruption}</color>");
            diceText.alignment = instant || diceRow == null ? TextAnchor.UpperLeft : TextAnchor.LowerLeft;
            diceText.text = sb.ToString().TrimEnd('\n', '\r');
            ElideToFit(diceText);
        }

        if (artImage != null) artImage.sprite = d.cardArt != null ? d.cardArt : Illustrator.CardArt(d);

        usableState = -1;   // 다음 Update에서 사용 가능 여부를 다시 칠한다
    }

    /// <summary>
    /// 주사위 칸들을 판 가운데에 놓는다: 한 줄에 셋까지, 줄마다 따로 가운데 (넷이면 셋 + 하나), 줄 묶음도 위아래 가운데.
    /// 둘 이하면 칸을 키워 판이 비어 보이지 않게
    /// </summary>
    private static void PlaceDice(RectTransform row, List<DiceData> dice)
    {
        List<DiceData> list = new List<DiceData>();
        foreach (DiceData die in dice) if (die != null) list.Add(die);
        int n = list.Count;
        if (n == 0) return;
        bool big = n <= 2;
        Vector2 cell = big ? new Vector2(58f, 66f) : new Vector2(48f, 54f);
        float gap = big ? UITheme.S3 : UITheme.S1;
        const int perRow = 3;
        int rows = (n + perRow - 1) / perRow;
        float totalH = rows * cell.y + (rows - 1) * gap;
        for (int i = 0; i < n; i++)
        {
            int r = i / perRow, inRow = Mathf.Min(perRow, n - r * perRow), c = i % perRow;
            float rowW = inRow * cell.x + (inRow - 1) * gap;
            float x = -rowW * 0.5f + cell.x * 0.5f + c * (cell.x + gap);
            float y = totalH * 0.5f - cell.y * 0.5f - r * (cell.y + gap);
            DieChip(row, list[i], cell, big, new Vector2(x, y));
        }
    }

    /// <summary>주사위 한 칸: 둥근 그림 + 아래 범위. 효과가 붙었으면 그림 오른쪽 위에 분홍 점</summary>
    private static void DieChip(RectTransform row, DiceData die, Vector2 cell, bool big, Vector2 pos)
    {
        RectTransform chip = UIBuilder.Rect("Die", row);
        chip.anchorMin = chip.anchorMax = chip.pivot = new Vector2(0.5f, 0.5f);
        chip.anchoredPosition = pos;
        chip.sizeDelta = cell;

        float art = big ? 44f : 34f;
        RectTransform icon = UIBuilder.Rect("Art", chip);
        icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 1f);
        icon.anchoredPosition = Vector2.zero;
        icon.sizeDelta = new Vector2(art, art);
        Image img = icon.gameObject.AddComponent<Image>();
        img.sprite = Illustrator.DieArt(die.diceDetail);
        img.preserveAspect = true;
        img.raycastTarget = false;

        if (die.effects != null && die.effects.Count > 0)
        {
            RectTransform dot = UIBuilder.Rect("Effect", icon);
            dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(1f, 1f);
            dot.anchoredPosition = new Vector2(3f, 1f);
            dot.sizeDelta = new Vector2(10f, 10f);
            Image d = dot.gameObject.AddComponent<Image>();
            d.sprite = ProceduralSprites.Circle();
            ColorUtility.TryParseHtmlString(UITheme.HexEffect, out Color fx);
            d.color = fx;
            d.raycastTarget = false;
            Outline o = dot.gameObject.AddComponent<Outline>();
            o.effectColor = UITheme.Alpha(UITheme.InkDeep, 0.9f);
            o.effectDistance = new Vector2(1f, -1f);
        }

        Text range = UIBuilder.Label("Range", chip, $"{die.minRoll}~{die.maxRoll}", big ? 20 : 18, UITheme.TextMain, TextAnchor.MiddleCenter, false);
        range.fontStyle = FontStyle.Bold;
        range.horizontalOverflow = HorizontalWrapMode.Overflow;
        RectTransform rr = range.rectTransform;
        rr.anchorMin = new Vector2(0f, 0f); rr.anchorMax = new Vector2(1f, 0f); rr.pivot = new Vector2(0.5f, 0f);
        rr.anchoredPosition = Vector2.zero;
        rr.sizeDelta = new Vector2(0f, 20f);
    }

    /// <summary>대상 지정 대기 중 표시 (금색 테두리 + 따뜻한 바탕 + 살짝 커짐).</summary>
    public void SetSelected(bool selected)
    {
        this.selected = selected;
        if (backgroundImage != null)
            backgroundImage.color = selected ? selectedInk : normalColor;
        ApplyEdge();
    }

    /// <summary>테두리: 선택 = 금색 굵게 / 마우스 올림 = 등급 색이 밝고 굵게 / 평소 = 등급 색</summary>
    private void ApplyEdge()
    {
        if (edge == null) return;
        Color lit = Color.Lerp(edgeColor, Color.white, 0.35f);
        lit.a = 1f;
        edge.color = selected ? selectedColor : hovered ? lit : edgeColor;
        edge.sprite = ProceduralSprites.Frame(selected || hovered);   // 고르거나 올리면 굵은 선
    }

    void Update()
    {
        // 마우스를 올린 채 전투가 끝나 스토리로 넘어가면 (HUD가 숨겨짐) 올림 상태를 풀어 카드가 남아 보이지 않게
        if (hovered && GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Battle)
            OnPointerExit(null);

        // 크기: 마우스 올림 > 선택 > 기본, 부드럽게 따라감 (히트스톱 중에도 움직이도록 unscaled)
        float target = hovered ? hoverScale : selected ? selectedScale : 1f;
        float s = Mathf.Lerp(transform.localScale.x, target, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));   // 빠르게 다가가 부드럽게 멈춘다
        if (Mathf.Abs(s - target) < 0.001f) s = target;
        transform.localScale = new Vector3(s, s, 1f);

        // 고른 카드: 금색 테두리가 숨 쉬듯 밝아졌다 어두워진다 (대상 고르는 중임을 한눈에)
        if (selected && edge != null)
            edge.color = Color.Lerp(selectedColor, UITheme.BrassBright, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));

        UpdateUsable();

        // 못 쓰는 카드도 마우스를 올리면 읽을 수 있게 덮개를 걷는다
        if (dimOverlay != null && dimOverlay.gameObject.activeSelf)
        {
            float a = hovered ? 0.15f : 1f - unusableAlpha;
            Color c = dimOverlay.color;
            c.a = Mathf.MoveTowards(c.a, a, Time.unscaledDeltaTime * 4f);
            dimOverlay.color = c;
        }
    }

    /// <summary>지금 낼 수 있는 카드인지 (기력 · 장력)에 따라 흐리게 / 기력 글자 빨갛게.</summary>
    private void UpdateUsable()
    {
        if (BoundCard == null || BoundCard.data == null) return;

        BattleManager bm = BattleManager.Instance;
        bool affordable = bm == null || bm.CanAfford(BoundCard.data.cost);
        bool usable = affordable && (bm == null || bm.HasTensionFor(BoundCard.data));
        int state = usable ? 2 : affordable ? 1 : 0;
        if (state == usableState) return;
        usableState = state;

        if (group != null) group.alpha = 1f;
        if (dimOverlay != null) dimOverlay.gameObject.SetActive(!usable);
        if (costText != null) costText.color = affordable ? costNormalColor : unusableCostColor;   // 장력만 모자라면 비용은 그대로
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!hovered) Sfx.Play(SfxId.CardHover, 0.7f, 0.1f);
        hovered = true;
        // 들린 카드 아래쪽 빈자리까지 판정을 늘린다 (카드가 올라가며 마우스가 벗어나 떨리지 않게)
        if (backgroundImage != null) backgroundImage.raycastPadding = new Vector4(0f, -80f, 0f, 0f);
        SetOnTop(true);
        ApplyEdge();
        CardTooltip.Show(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        if (backgroundImage != null) backgroundImage.raycastPadding = Vector4.zero;
        SetOnTop(false);
        ApplyEdge();
        CardTooltip.Hide(this);
    }

    /// <summary>옆 카드들보다 앞에 그린다 (손패가 겹쳐 있어도 커진 카드가 가려지지 않게).</summary>
    private void SetOnTop(bool onTop)
    {
        if (sortCanvas == null) return;
        Canvas parent = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;
        sortCanvas.overrideSorting = onTop;
        if (onTop) sortCanvas.sortingOrder = (parent != null ? parent.sortingOrder : 0) + 10;

        // 전투 HUD는 반투명이지만, 보고 있는 카드만큼은 불투명하게 (HUD가 보일 때만 마우스가 닿으므로 스토리 중엔 해당 없음)
        if (group != null) group.ignoreParentGroups = onTop;
    }

    void OnDisable()
    {
        hovered = false;
        if (backgroundImage != null) backgroundImage.raycastPadding = Vector4.zero;
        SetOnTop(false);
        CardTooltip.Hide(this);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Sfx.Play(SfxId.CardPick);
        if (onClicked != null) onClicked(this);
    }
}
