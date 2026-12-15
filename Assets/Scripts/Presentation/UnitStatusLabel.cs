using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 유닛 머리 위의 이름표 + 체력바 (+ 녹 · 상태이상).
///
///   ┌─────────────────┐
///   │  골목 쥐         │  ← 이름 (아군 하늘색 / 적 주황)
///   │ [⚙]2+1  [⚔]1    │  ← 상태이상 아이콘 + 수치 (있을 때만, +n = 다음 턴에 들어올 수치)
///   │ ████████░░ 24/30 │  ← 체력바 (초록→노랑→빨강) + 깎인 만큼 흰 잔상이 천천히 줄어듦
///   └─────────────────┘
/// 아이콘은 StatusIcons가 그린다. 이번 턴엔 없고 다음 턴에만 들어오는 상태는 아이콘이 흐리게 보인다.
/// 어두운 상자를 뒤에 깔아서 어떤 배경에서도 잘 보인다.
/// 직접 붙일 필요 없음 — BattleManager가 전투 시작 때 UnitStatusLabel.AttachTo()로 붙인다.
/// </summary>
public class UnitStatusLabel : MonoBehaviour
{
    public Unit target;
    public float heightOffset = 0.3f;

    private const float Width = 1.6f;
    private const float BarWidth = 1.4f;
    private const float BarHeight = 0.17f;

    private SpriteRenderer box, barBg, barTrail, barFill;
    private TextMesh nameText, hpText, intentTitle, intentDice;
    private float shownRatio = 1f;    // 체력바 (즉시)
    private float trailRatio = 1f;    // 흰 잔상 (천천히 따라감)
    private string lastStatus;

    // 상태이상 아이콘 줄 (이름 바로 아래)
    private const float StatusRowH = 0.29f;   // 상태이상 줄이 있으면 이름 · 장착 태엽판이 이만큼 위로
    private const float IconSize = 0.24f;
    private const float NameY = 0.13f;
    private const float IntentY = 0.5f;
    private class StatusCell { public GameObject root; public SpriteRenderer icon; public TextMesh amount; public MeshRenderer amountRenderer; }
    private readonly List<StatusCell> cells = new List<StatusCell>();
    private readonly List<float> cellWidths = new List<float>();          // 매 프레임 배열을 새로 만들지 않게 다시 쓴다
    private readonly System.Text.StringBuilder statusKey = new System.Text.StringBuilder();
    private MeshRenderer nameRenderer, intentTitleRenderer, intentDiceRenderer;   // GetComponent를 매 프레임 부르지 않게
    private int statusTick;   // 상태이상 목록은 몇 프레임에 한 번만 다시 모은다 (이름표마다 어긋나게)
    private static readonly List<DiceInfo.StatusEntry> NoEntries = new List<DiceInfo.StatusEntry>();
    private int activeCells;
    private float statusRowWidth;
    private int lastHp = -1;
    private bool hasIntent, hasStatus;
    private static Color boxColor { get { return UITheme.Alpha(UITheme.Window, UIPrefs.StrongEdges ? 1f : UIPrefs.PanelOpacity); } }
    private const float BarDepth = 0.6f;   // 체력바 색을 눌러서 그 위의 흰 숫자가 4.5:1 이상으로 읽히게

    private static readonly Dictionary<Unit, UnitStatusLabel> labels = new Dictionary<Unit, UnitStatusLabel>();
    private static bool allVisible = true;

    /// <summary>
    /// 상태창 맨 위에 장착 태엽판을 표시한다.
    /// 적: "3~4시 ▶ 물어뜯기" + "참1~4 타1~4"
    /// </summary>
    public void SetIntent(string title, CardData card)
    {
        if (card == null) { ClearIntent(); return; }
        hasIntent = true;
        // 언제 무엇을 쓰는지: "3~4시 · 물어뜯기" (주사위 자세한 내용은 시계판 · 정보창에서)
        intentTitle.text = string.IsNullOrEmpty(title)
            ? card.cardName
            : $"<color={UITheme.HexBrass}>{title}</color> · {card.cardName}";
        intentDice.text = "";
        intentTitle.gameObject.SetActive(true);
        intentDice.gameObject.SetActive(false);
        RefreshBox();
    }

    public void ClearIntent()
    {
        hasIntent = false;
        intentTitle.gameObject.SetActive(false);
        intentDice.gameObject.SetActive(false);
        RefreshBox();
    }

    public static UnitStatusLabel AttachTo(Unit unit)
    {
        if (unit == null) return null;
        if (labels.TryGetValue(unit, out UnitStatusLabel existing) && existing != null) return existing;

        UnitStatusLabel label = new GameObject("StatusLabel " + unit.unitName).AddComponent<UnitStatusLabel>();
        label.target = unit;
        label.Build();
        label.gameObject.SetActive(allVisible);
        labels[unit] = label;
        return label;
    }

    /// <summary>이 유닛 이름표 상자의 위쪽 끝 (월드). 말풍선이 이름표를 덮지 않고 그 위에 뜨게 쓴다. 이름표가 안 보이면 false</summary>
    public static bool TryGetTop(Unit unit, out Vector3 top)
    {
        top = Vector3.zero;
        if (unit == null || !labels.TryGetValue(unit, out UnitStatusLabel l) || l == null || l.box == null || !l.isActiveAndEnabled) return false;
        Bounds b = l.box.bounds;
        top = new Vector3(b.center.x, b.max.y, b.center.z);
        return true;
    }

    /// <summary>모든 이름표를 켜고 끈다 (스토리 중에는 BattleHUD가 끈다).</summary>
    public static void SetAllVisible(bool visible)
    {
        allVisible = visible;
        foreach (UnitStatusLabel l in labels.Values)
        {
            if (l != null) l.gameObject.SetActive(visible);
        }
    }

    private void Build()
    {
        Color nameColor = target.isPlayer ? UITheme.Ki : Color.Lerp(UITheme.Enemy, UITheme.TextMain, 0.3f);

        box = ProceduralSprites.WorldBox(transform, "Box", new Vector2(Width, 0.5f), boxColor, 20);
        // 이름만 크게 (종류 · 특성은 마우스를 올리면 뜨는 정보창에)
        string number = target.slotNumber > 0 ? $"<color={UITheme.HexGold}>[{target.slotNumber}]</color> " : "";   // 숫자 키로 대상 지정
        string display = number + target.unitName;
        nameText = NewText("Name", display, new Vector3(0f, NameY, -0.01f), 0.027f, nameColor, 24);

        barBg = NewBar("BarBg", new Color(0.12f, 0.02f, 0.02f, 1f), 21);
        barTrail = NewBar("BarTrail", new Color(1f, 1f, 1f, 0.85f), 22);
        barFill = NewBar("BarFill", UITheme.Good, 23);
        hpText = NewText("Hp", "", new Vector3(0f, -0.11f, -0.02f), 0.0215f, Color.white, 25);

        // 장착 태엽판 (상자 위쪽 두 줄) — 처음엔 숨김
        intentTitle = NewText("IntentTitle", "", new Vector3(0f, IntentY, -0.01f), 0.0235f, Color.white, 24);
        intentDice = NewText("IntentDice", "", new Vector3(0f, 0.32f, -0.01f), 0.018f, Color.white, 24);
        intentTitle.gameObject.SetActive(false);
        intentDice.gameObject.SetActive(false);

        foreach (SpriteRenderer bar in new[] { barBg, barTrail, barFill })
            bar.transform.localPosition = new Vector3(-BarWidth * 0.5f, -0.11f, -0.005f);
        barBg.transform.localScale = new Vector3(BarWidth, BarHeight, 1f);
    }

    void LateUpdate()
    {
        if (target == null) { Destroy(gameObject); return; }   // 유닛이 사라지면(다음 무대) 같이 사라짐

        // 위치: 유닛 머리 위, 카메라를 정면으로. 다른 이름표와 화면에서 겹치면 위로 비켜 선다
        Camera cam = Camera.main;
        Vector3 pos = BasePosition();
        ResolveOverlaps(cam);
        lift = Mathf.Lerp(lift, targetLift, 1f - Mathf.Exp(-Time.deltaTime * 14f));
        if (cam != null) pos += cam.transform.up * lift;
        transform.position = pos;

        if (cam != null) transform.rotation = cam.transform.rotation;
        transform.localScale = Vector3.one * ScreenScale(cam, pos);

        UpdateBar();
        UpdateStatus();
        UpdateTargeted();
        RefreshBox();   // 글자 폭이 바뀐 직후 메시 크기를 다시 재서 상자를 맞춘다
    }

    // ─────────────────────────── 겹침 피하기 ───────────────────────────

    private float lift, targetLift;          // 위로 비켜 선 거리 (월드, 카메라 위쪽 방향). lift는 targetLift를 부드럽게 따라간다
    private static int resolvedFrame = -1;

    // 겹침 계산용 목록 — 매 프레임 새로 만들면 쓰레기가 쌓여 GC가 잦아진다
    private static readonly List<UnitStatusLabel> overlapLabels = new List<UnitStatusLabel>();
    private static readonly List<Rect> overlapRects = new List<Rect>(), overlapPlaced = new List<Rect>();
    private static readonly List<float> overlapPpw = new List<float>();
    private static readonly List<int> overlapOrder = new List<int>();
    private static readonly System.Comparison<int> ByBottom = (a, b) => overlapRects[a].yMin.CompareTo(overlapRects[b].yMin);

    private Vector3 BasePosition()
    {
        if (target.bodyRenderer == null) return target.transform.position + Vector3.up * 2.2f;
        Bounds b = target.bodyRenderer.bounds;
        return new Vector3(b.center.x, b.max.y + heightOffset, b.center.z);
    }

    /// <summary>
    /// 한 프레임에 한 번: 모든 이름표의 화면 위 상자를 재서, 겹치는 것은 아래쪽(앞쪽) 이름표를 그대로 두고 위쪽 이름표를 위로 올린다.
    /// (적 둘이 가까이 서면 이름 · 상태이상 아이콘 · 다음 행동 줄이 서로 덮여 읽을 수 없었다)
    /// </summary>
    private static void ResolveOverlaps(Camera cam)
    {
        if (resolvedFrame == Time.frameCount) return;
        resolvedFrame = Time.frameCount;
        if (cam == null) return;

        const float marginPx = 4f;
        List<UnitStatusLabel> list = overlapLabels; list.Clear();
        List<Rect> rects = overlapRects; rects.Clear();
        List<float> pxPerWorld = overlapPpw; pxPerWorld.Clear();
        foreach (UnitStatusLabel l in labels.Values)
        {
            if (l == null || l.target == null || !l.isActiveAndEnabled || l.box == null) continue;
            Vector3 basePos = l.BasePosition();
            float depth = Vector3.Dot(basePos - cam.transform.position, cam.transform.forward);
            if (depth <= 0.01f) { l.targetLift = 0f; continue; }
            float ppw = cam.orthographic ? cam.pixelHeight / (2f * cam.orthographicSize)
                                         : cam.pixelHeight / (2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            float s = ScreenScale(cam, basePos);
            Vector2 size = l.box.size * s * ppw;
            Vector3 sp = cam.WorldToScreenPoint(basePos);
            float cy = sp.y + l.box.transform.localPosition.y * s * ppw;   // 상자 가운데는 이름표 기준점보다 위에 있다
            list.Add(l);
            rects.Add(new Rect(sp.x - size.x * 0.5f, cy - size.y * 0.5f, size.x, size.y));
            pxPerWorld.Add(ppw);
        }

        // 화면 아래쪽 이름표부터 자리를 잡는다
        List<int> order = overlapOrder; order.Clear();
        for (int i = 0; i < list.Count; i++) order.Add(i);
        order.Sort(ByBottom);

        List<Rect> placed = overlapPlaced; placed.Clear();
        foreach (int i in order)
        {
            Rect r = rects[i];
            float liftPx = 0f;
            for (int guard = 0; guard < 8; guard++)
            {
                bool moved = false;
                foreach (Rect p in placed)
                {
                    Rect cur = new Rect(r.x, r.y + liftPx, r.width, r.height);
                    if (cur.xMin < p.xMax && cur.xMax > p.xMin && cur.yMin < p.yMax + marginPx && cur.yMax > p.yMin - marginPx)
                    {
                        liftPx = p.yMax + marginPx - r.y;
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            placed.Add(new Rect(r.x, r.y + liftPx, r.width, r.height));
            list[i].targetLift = liftPx / pxPerWorld[i];
        }
    }

    /// <summary>이 거리에서 원래 크기(1배)로 보인다 — 기본 시점에서 무대 가운데까지의 거리쯤</summary>
    public const float ReferenceDistance = 8.5f;

    /// <summary>
    /// 머리 위 표시(이름표 · 칸 표시)의 배율: 카메라에서 멀면 키우고 가까우면 줄여서 화면에서는 비슷한 크기로 보이게 한다.
    /// (멀리 선 적의 글자가 깨알처럼 작아지거나, 맞물림 클로즈업 때 이름표가 화면을 덮지 않게)
    /// </summary>
    public static float ScreenScale(Camera cam, Vector3 worldPos)
    {
        if (cam == null) return 1f;
        float depth = Vector3.Dot(worldPos - cam.transform.position, cam.transform.forward);
        return Mathf.Clamp(depth / ReferenceDistance, 0.7f, 1.5f) * UIPrefs.TextScale;   // 설정의 글자 크기도 따라간다
    }

    /// <summary>지금 노리는 적이면 상자가 황동색으로 물든다</summary>
    private void UpdateTargeted()
    {
        BattleManager bm = BattleManager.Instance;
        bool targeted = bm != null && !target.isPlayer && bm.FocusTarget == target && target.IsAlive;
        box.color = targeted ? UITheme.Alpha(UITheme.BrassDeep, 0.95f) : boxColor;   // 진하기 설정이 바뀌면 바로 따라가게 늘 칠한다
    }

    private void UpdateBar()
    {
        float ratio = target.MaxHp > 0 ? Mathf.Clamp01((float)target.Hp / target.MaxHp) : 0f;
        shownRatio = ratio;
        // 잔상: 줄어들 땐 천천히, 회복할 땐 즉시
        trailRatio = ratio > trailRatio ? ratio : Mathf.MoveTowards(trailRatio, ratio, Time.deltaTime * 0.6f);

        barFill.transform.localScale = new Vector3(BarWidth * shownRatio, BarHeight, 1f);
        barTrail.transform.localScale = new Vector3(BarWidth * trailRatio, BarHeight, 1f);

        // 체력 비율에 따라 초록 → 노랑 → 빨강
        barFill.color = ratio > 0.5f
            ? Color.Lerp(UITheme.Gold, UITheme.Good, (ratio - 0.5f) * 2f)
            : Color.Lerp(UITheme.Bad, UITheme.Gold, ratio * 2f);
        Color bar = barFill.color * BarDepth;
        bar.a = 1f;
        barFill.color = bar;

        if (target.Hp != lastHp)
        {
            lastHp = target.Hp;
            hpText.text = target.IsAlive ? $"{target.Hp} / {target.MaxHp}" : "쓰러짐";
        }
    }

    private void UpdateStatus()
    {
        // 상태이상 목록은 4프레임에 한 번만 다시 모은다 (목록 · 글자 열쇠를 매 프레임 만들면 이름표마다 쓰레기가 쌓인다)
        if (statusTick == 0) statusTick = 1 + (GetInstanceID() & 3);
        bool rescan = lastStatus == null || cells.Count < activeCells || (Time.frameCount + statusTick) % 4 == 0;
        if (!rescan) { LayoutStatusRow(); return; }

        List<DiceInfo.StatusEntry> entries = target.IsAlive ? DiceInfo.StatusEntries(target) : NoEntries;

        // 바뀐 게 없으면 그대로 (매 프레임 글자를 새로 넣지 않게)
        System.Text.StringBuilder key = statusKey;
        key.Length = 0;
        foreach (DiceInfo.StatusEntry e in entries) key.Append((int)e.kind).Append(':').Append(e.now).Append('/').Append(e.next).Append(';');
        string status = key.ToString();
        if (cells.Count < activeCells) lastStatus = null;   // 플레이 중 스크립트 다시 불러오기로 칸 목록만 비었으면 다시 만든다
        if (status != lastStatus)
        {
            lastStatus = status;
            while (cells.Count < entries.Count) cells.Add(NewCell(cells.Count));
            for (int i = 0; i < cells.Count; i++)
            {
                bool on = i < entries.Count;
                cells[i].root.SetActive(on);
                if (!on) continue;

                DiceInfo.StatusEntry e = entries[i];
                cells[i].icon.sprite = StatusIcons.Get(e.kind);
                // 이번 턴엔 없고 다음 턴에만 들어오는 상태 = 흐린 아이콘
                cells[i].icon.color = e.now > 0 ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                string text = e.now > 0 ? $"<color={e.hex}>{e.now}</color>" : "";
                if (e.next > 0) text += $"<size=46><color=#c8d2e6>+{e.next}</color></size>";
                cells[i].amount.text = text;
            }
            activeCells = entries.Count;
            hasStatus = activeCells > 0;
        }

        LayoutStatusRow();
    }

    /// <summary>아이콘 + 수치 칸들을 이름 아래 한 줄로 가운데 정렬 (글자 폭은 매 프레임 다시 잰다)</summary>
    private void LayoutStatusRow()
    {
        float y = NameY + 0.035f;   // 이름이 위로 올라간 자리 바로 아래
        nameText.transform.localPosition = new Vector3(0f, NameY + (hasStatus ? StatusRowH : 0f), -0.01f);
        intentTitle.transform.localPosition = new Vector3(0f, IntentY + (hasStatus ? StatusRowH : 0f), -0.01f);
        intentDice.transform.localPosition = new Vector3(0f, IntentY - 0.15f + (hasStatus ? StatusRowH : 0f), -0.01f);
        if (!hasStatus) { statusRowWidth = 0f; return; }

        const float gapIconText = 0.03f, gapCells = 0.1f;
        float s = Mathf.Max(0.01f, transform.lossyScale.x);
        List<float> widths = cellWidths;
        widths.Clear();
        float total = 0f;
        for (int i = 0; i < activeCells; i++)
        {
            StatusCell cell = cells[i];
            if (cell.amountRenderer == null) cell.amountRenderer = cell.amount.GetComponent<MeshRenderer>();
            float textW = string.IsNullOrEmpty(cell.amount.text) ? 0f : cell.amountRenderer.bounds.size.x / s;
            widths.Add(IconSize + (textW > 0f ? gapIconText + textW : 0f));
            total += widths[i] + (i > 0 ? gapCells : 0f);
        }

        float x = -total * 0.5f;
        for (int i = 0; i < activeCells; i++)
        {
            cells[i].root.transform.localPosition = new Vector3(x, y, -0.01f);
            x += widths[i] + gapCells;
        }
        statusRowWidth = total;
    }

    private StatusCell NewCell(int index)
    {
        StatusCell c = new StatusCell();
        c.root = new GameObject("Status" + index);
        c.root.transform.SetParent(transform, false);

        GameObject iconGO = new GameObject("Icon");
        iconGO.transform.SetParent(c.root.transform, false);
        iconGO.transform.localPosition = new Vector3(IconSize * 0.5f, 0f, 0f);   // 칸의 왼쪽 끝 = 아이콘 왼쪽 끝
        iconGO.transform.localScale = Vector3.one * IconSize;
        c.icon = iconGO.AddComponent<SpriteRenderer>();
        c.icon.sortingOrder = 24;

        c.amount = NewText("Amount", "", Vector3.zero, 0.0235f, Color.white, 25);
        c.amount.transform.SetParent(c.root.transform, false);
        c.amount.transform.localPosition = new Vector3(IconSize + 0.03f, -0.005f, -0.005f);
        c.amount.anchor = TextAnchor.MiddleLeft;
        c.amount.alignment = TextAlignment.Left;
        return c;
    }

    /// <summary>
    /// 상자 크기: 기본(이름+체력) 위아래 ±0.25, 상태이상 아이콘 줄이 있으면 위로 0.27, 다음 행동 줄이 있으면 위로 0.33 더 늘린다.
    /// 장착 태엽판 글자 · 상태이상 줄이 길면 상자 폭도 넓힌다.
    /// </summary>
    private void RefreshBox()
    {
        float top = 0.25f + (hasStatus ? StatusRowH : 0f) + (hasIntent ? 0.38f : 0f);
        float bottom = -0.25f;

        // bounds는 월드 크기라 이름표 배율(ScreenScale)로 나눠서 잰다
        float s = Mathf.Max(0.01f, transform.lossyScale.x);
        if (nameRenderer == null) nameRenderer = nameText.GetComponent<MeshRenderer>();
        if (intentTitleRenderer == null) intentTitleRenderer = intentTitle.GetComponent<MeshRenderer>();
        if (intentDiceRenderer == null) intentDiceRenderer = intentDice.GetComponent<MeshRenderer>();
        float width = Mathf.Max(Width, nameRenderer.bounds.size.x / s + 0.24f);   // 긴 별명도 상자 안에
        if (hasIntent)
        {
            float textWidth = Mathf.Max(intentTitleRenderer.bounds.size.x, intentDiceRenderer.bounds.size.x) / s;
            width = Mathf.Max(width, textWidth + 0.24f);
        }
        if (hasStatus)
            width = Mathf.Max(width, statusRowWidth + 0.24f);

        box.size = new Vector2(width, top - bottom);
        box.transform.localPosition = new Vector3(0f, (top + bottom) * 0.5f, 0f);
    }

    private SpriteRenderer NewBar(string name, Color color, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ProceduralSprites.Square();   // 피벗이 왼쪽이라 X 스케일로 바 길이 조절
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    private TextMesh NewText(string name, string text, Vector3 localPos, float charSize, Color color, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;

        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontSize = 64;
        tm.characterSize = charSize;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;

        Font font = DamagePopup.GetBuiltinFont();
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (font != null)
        {
            tm.font = font;
            mr.sharedMaterial = font.material;
        }
        mr.sortingOrder = order;
        return tm;
    }

    void OnDestroy()
    {
        if (target != null && labels.TryGetValue(target, out UnitStatusLabel l) && l == this)
            labels.Remove(target);
    }
}
