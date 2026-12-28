using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 전투 화면 배치 편집기 — 설정 창 [UI] 탭의 [전투 화면 배치]에서 연다.
///   끌기 = 옮기기 (다른 자리 · 화면 가장자리 · 가운데 선에 가까우면 붙는다) · 모서리 네모 또는 휠 = 크기 · 방향키 = 조금씩
///   Ctrl+Z = 되돌리기 · Tab = 다음 자리 고르기 · Esc / [완료] = 저장하고 설정 창으로
/// 전투 중에 열면 실제 화면이 그대로 따라 움직이고, 시작 화면에서 열면 자리 이름만 적힌 빈 화면에서 고친다.
/// 서로 겹친 자리는 빨간 테두리와 "겹침" 글로 알려 준다 (막지는 않는다).
/// </summary>
public class HudEditor : MonoBehaviour
{
    private const int SortingOrder = 930;   // 설정 창(920) 위, 로딩 화면(950) 아래
    private const float Snap = 10f;

    private static HudEditor instance;
    public static bool IsOpen { get { return instance != null; } }

    private class Box
    {
        public HudLayout.Item item;
        public RectTransform rt, handle;
        public Image fill, frame, plate;
        public Text label;
        public bool overlap;
    }

    private readonly List<Box> boxes = new List<Box>();
    private readonly List<string> history = new List<string>();
    private RectTransform canvasRect, boxRoot, bar;
    private CanvasGroup barGroup;
    private Image guideX, guideY;
    private Text selectedName, sizeValue;
    private Button undoButton, resetOneButton, resetAllButton, sizeDown, sizeUp;
    private Box selected;
    private bool inBattle, dragging, closing;
    private Vector2 lastScreen;

    public static void Open()
    {
        if (instance != null) return;
        GameObject go = new GameObject("HudEditorCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f) / UIScale.Value;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        UIScale.Adopt(scaler, new Vector2(1920f, 1080f));
        instance = go.AddComponent<HudEditor>();
        instance.Build();
    }

    private Vector2 Screen2D { get { return canvasRect.rect.size; } }

    // ─────────────────────────── 생성 ───────────────────────────

    private void Build()
    {
        canvasRect = (RectTransform)transform;
        inBattle = !TitleScreen.IsOpen && GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Battle;
        SettingsPanel.Cover(true);
        PauseMenu.Cover(true);

        // 바탕: 전투 중이면 실제 화면이 비치게 옅게, 아니면 완전히 가린다
        Image back = UIBuilder.Panel("Back", transform, inBattle ? UITheme.Alpha(UITheme.Backdrop, 0.45f) : UITheme.Backdrop, false);
        back.sprite = null;
        UIBuilder.Stretch(back.rectTransform);
        back.raycastTarget = true;

        guideX = Guide("Guide X", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(2f, 0f));
        guideY = Guide("Guide Y", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 2f));

        boxRoot = UIBuilder.Rect("Boxes", transform);
        UIBuilder.Stretch(boxRoot);
        foreach (HudLayout.Item i in HudLayout.Items) { HudLayout.Get(i.part); boxes.Add(NewBox(i)); }

        BuildBar();
        Select(boxes.Find(b => b.item.part == HudLayout.Part.Actions));
        Place();
    }

    private Image Guide(string name, Vector2 min, Vector2 max, Vector2 size)
    {
        Image g = UIBuilder.Panel(name, transform, UITheme.Alpha(UITheme.Gold, 0.8f), false);
        g.sprite = null;
        g.raycastTarget = false;
        UIBuilder.Place(g.rectTransform, min, max, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        g.enabled = false;
        return g;
    }

    private Box NewBox(HudLayout.Item item)
    {
        Box b = new Box { item = item };
        b.fill = UIBuilder.Panel("Box " + item.part, boxRoot, UITheme.Ink, false);
        b.rt = b.fill.rectTransform;
        b.rt.anchorMin = b.rt.anchorMax = b.rt.pivot = Vector2.zero;
        b.fill.raycastTarget = true;
        b.frame = UITheme.Border(b.fill, UITheme.LineStrong, true);

        // 이름표: 어떤 배경에서도 읽히게 작은 어두운 판 위에
        b.plate = UIBuilder.Panel("Name", b.rt, UITheme.Window, false);
        b.plate.raycastTarget = false;
        b.label = UIBuilder.Label("Label", b.plate.transform, item.name, 20, UITheme.TextMain, TextAnchor.MiddleCenter);
        b.label.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIBuilder.Stretch(b.label.rectTransform);
        Vector2 mid = new Vector2(0.5f, 0.5f), top = new Vector2(0.5f, 1f);
        bool tall = item.size.y > 200f;   // 큰 자리는 이름을 위쪽에 (시계판 아래쪽은 손패에 가린다)
        UIBuilder.Place(b.plate.rectTransform, tall ? top : mid, tall ? top : mid, tall ? top : mid, new Vector2(0f, tall ? -UITheme.S3 : 0f), new Vector2(120f, 32f));

        // 크기 손잡이: 붙잡은 모서리의 맞은편 (자리는 Place가 잡는다)
        Image handle = UIBuilder.Panel("Handle", b.rt, UITheme.Brass, false);
        handle.sprite = null;
        handle.raycastTarget = true;
        b.handle = handle.rectTransform;

        HudEditGrip move = b.fill.gameObject.AddComponent<HudEditGrip>();
        Vector2 grab = Vector2.zero;
        move.down = p => { Select(b); grab = p - HudLayout.RectOf(item, Screen2D).center; };
        move.begin = p => { Remember(); dragging = true; };
        move.drag = p => Move(b, p - grab);
        move.end = End;
        move.scroll = d => { Select(b); Remember(); Resize(b, item.scale + (d > 0f ? 0.05f : -0.05f)); HudLayout.Save(); };

        HudEditGrip grow = handle.gameObject.AddComponent<HudEditGrip>();
        float startScale = 1f, startDistance = 1f;
        grow.down = p =>
        {
            Select(b);
            startScale = item.scale;
            startDistance = Mathf.Max(20f, Vector2.Distance(p, HudLayout.HoldPoint(item, Screen2D)));
        };
        grow.begin = p => { Remember(); dragging = true; };
        grow.drag = p => Resize(b, startScale * Vector2.Distance(p, HudLayout.HoldPoint(item, Screen2D)) / startDistance);
        grow.end = End;
        return b;
    }

    private void BuildBar()
    {
        Vector2 top = new Vector2(0.5f, 1f), tl = new Vector2(0f, 1f), tr = Vector2.one;
        Vector2 size = new Vector2(936f, 168f);
        Image window = UIBuilder.Panel("Bar", transform, UITheme.Window);
        UITheme.Elevate(window, 0.7f);
        window.raycastTarget = true;
        bar = window.rectTransform;
        UIBuilder.Place(bar, top, top, top, new Vector2(0f, -96f), size);
        barGroup = bar.gameObject.AddComponent<CanvasGroup>();

        // 편집 막대가 자리를 가리면 막대를 끌어 비킨다
        HudEditGrip grip = bar.gameObject.AddComponent<HudEditGrip>();
        Vector2 grab = Vector2.zero;
        grip.down = p => grab = p - bar.anchoredPosition;
        grip.drag = p =>
        {
            Vector2 s = Screen2D, half = new Vector2(size.x * 0.5f * bar.localScale.x, size.y * bar.localScale.y), at = p - grab;
            bar.anchoredPosition = new Vector2(Mathf.Clamp(at.x, half.x - s.x * 0.5f, s.x * 0.5f - half.x), Mathf.Clamp(at.y, half.y - s.y, 0f));
        };

        Text title = UIBuilder.Label("Title", bar, "전투 화면 배치", 28, UITheme.Brass, TextAnchor.MiddleLeft);
        UITheme.Display(title);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, tl, tl, tl, new Vector2(UITheme.S6, -UITheme.S3), new Vector2(360f, 40f));
        Text help = UIBuilder.Label("Help", bar, "끌어서 옮기고, 모서리를 끌거나 휠로 크기를 바꾼다", 18, UITheme.TextMuted, TextAnchor.MiddleLeft);
        UIBuilder.Place(help.rectTransform, tl, tl, tl, new Vector2(UITheme.S6, -52f), new Vector2(480f, 28f));

        selectedName = UIBuilder.Label("Selected", bar, "", 22, UITheme.TextMain, TextAnchor.MiddleRight);
        UIBuilder.Place(selectedName.rectTransform, tr, tr, tr, new Vector2(-256f, -UITheme.S6), new Vector2(180f, 48f));
        sizeDown = BarButton("Size Down", "−", tr, new Vector2(-184f, -UITheme.S6), 56f, false, () => Step(-0.1f));
        sizeValue = UIBuilder.Label("Size", bar, "", 22, UITheme.Brass, TextAnchor.MiddleCenter);
        UIBuilder.Place(sizeValue.rectTransform, tr, tr, tr, new Vector2(-88f, -UITheme.S6), new Vector2(88f, 48f));
        sizeUp = BarButton("Size Up", "+", tr, new Vector2(-UITheme.S6, -UITheme.S6), 56f, false, () => Step(0.1f));

        Vector2 bl = Vector2.zero, br = new Vector2(1f, 0f);
        float x = UITheme.S6;
        undoButton = BarButton("Undo", "되돌리기", bl, new Vector2(x, UITheme.S4), 132f, false, Undo); x += 144f;
        resetOneButton = BarButton("Reset One", "이것만 처음으로", bl, new Vector2(x, UITheme.S4), 184f, false, ResetOne); x += 196f;
        resetAllButton = BarButton("Reset All", "모두 처음으로", bl, new Vector2(x, UITheme.S4), 168f, false, ResetEverything); x += 180f;
        BarButton("Mirror", "좌우 바꾸기", bl, new Vector2(x, UITheme.S4), 152f, false, Mirror);
        BarButton("Done", "완료", br, new Vector2(-UITheme.S6, UITheme.S4), 168f, true, () => closing = true);
    }

    private Button BarButton(string id, string label, Vector2 corner, Vector2 at, float width, bool primary, UnityEngine.Events.UnityAction act)
    {
        Button b = UIBuilder.Button(id, bar, label, UITheme.InkSolid, 20);
        UITheme.StyleButton(b, primary, 20);
        UIBuilder.Place((RectTransform)b.transform, corner, corner, corner, at, new Vector2(width, 48f));
        b.navigation = new Navigation { mode = Navigation.Mode.None };   // 눌렀던 버튼이 선택된 채 남아 Enter · 방향키를 가로채지 않게
        b.onClick.AddListener(act);
        return b;
    }

    // ─────────────────────────── 고치기 ───────────────────────────

    private void Select(Box b)
    {
        selected = b;
        Place();
    }

    private void Move(Box b, Vector2 center)
    {
        Vector2 screen = Screen2D, size = HudLayout.RectOf(b.item, screen).size, corner = center - size * 0.5f;
        float gx, gy;
        corner.x += SnapAxis(b, 0, corner.x, size.x, screen.x, out gx);
        corner.y += SnapAxis(b, 1, corner.y, size.y, screen.y, out gy);
        HudLayout.MoveTo(b.item, corner + size * 0.5f, screen);
        guideX.enabled = !float.IsNaN(gx);
        guideY.enabled = !float.IsNaN(gy);
        if (guideX.enabled) guideX.rectTransform.anchoredPosition = new Vector2(gx, 0f);
        if (guideY.enabled) guideY.rectTransform.anchoredPosition = new Vector2(0f, gy);
        Changed();
    }

    /// <summary>가까운 선(화면 여백 · 가운데 · 다른 자리의 변)에 붙는 만큼. 붙을 선이 없으면 line = NaN</summary>
    private float SnapAxis(Box me, int axis, float start, float size, float screen, out float line)
    {
        line = float.NaN;
        float best = Snap, shift = 0f;
        List<float> lines = new List<float> { UITheme.S6, screen - UITheme.S6, screen * 0.5f };
        foreach (Box b in boxes)
        {
            if (b == me || Pair(b, me)) continue;
            Rect r = HudLayout.RectOf(b.item, Screen2D);
            lines.Add(axis == 0 ? r.xMin : r.yMin);
            lines.Add(axis == 0 ? r.xMax : r.yMax);
        }
        for (int k = 0; k < 3; k++)
        {
            float edge = start + size * 0.5f * k;   // 왼쪽(아래) 변 · 가운데 · 오른쪽(위) 변
            for (int n = 0; n < lines.Count; n++)
            {
                if ((n == 2) != (k == 1)) continue;   // 가운데는 화면 가운데 선에만 붙는다
                float d = lines[n] - edge;
                if (Mathf.Abs(d) >= best) continue;
                best = Mathf.Abs(d); shift = d; line = lines[n];
            }
        }
        return shift;
    }

    private void Resize(Box b, float scale)
    {
        b.item.scale = Mathf.Clamp(Mathf.Round(scale * 20f) / 20f, HudLayout.MinScale, HudLayout.MaxScale);
        HudLayout.MoveTo(b.item, HudLayout.RectOf(b.item, Screen2D).center, Screen2D);
        Changed();
    }

    private void Step(float d)
    {
        if (selected == null) return;
        Remember();
        Resize(selected, selected.item.scale + d);
        HudLayout.Save();
    }

    private void End()
    {
        dragging = false;
        guideX.enabled = guideY.enabled = false;
        HudLayout.Save();
        Place();
    }

    private void Changed()
    {
        HudLayout.ApplyAll();
        Place();
    }

    private void ResetOne()
    {
        if (selected == null) return;
        Remember();
        selected.item.Reset();
        HudLayout.Save();
        Changed();
    }

    private void ResetEverything()
    {
        Remember();
        HudLayout.ResetAll();
        Changed();
    }

    /// <summary>왼쪽과 오른쪽을 맞바꾼다 (왼손 마우스 등)</summary>
    private void Mirror()
    {
        Remember();
        Vector2 screen = Screen2D;
        List<Vector2> goals = new List<Vector2>();
        foreach (Box b in boxes)
        {
            Rect r = HudLayout.RectOf(b.item, screen);
            goals.Add(new Vector2(screen.x - r.center.x, r.center.y));
        }
        // 시계판은 손패를 따라가므로 손패부터 옮긴다
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < boxes.Count; i++)
                if ((boxes[i].item.part == HudLayout.Part.Hand) == (pass == 0)) HudLayout.MoveTo(boxes[i].item, goals[i], screen);
        HudLayout.Save();
        Changed();
    }

    private void Remember()
    {
        string now = HudLayout.Write();
        if (history.Count > 0 && history[history.Count - 1] == now) return;
        history.Add(now);
        if (history.Count > 50) history.RemoveAt(0);
    }

    private void Undo()
    {
        string now = HudLayout.Write();
        while (history.Count > 0)
        {
            string last = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            if (last == now) continue;
            HudLayout.Read(last);
            HudLayout.Save();
            break;
        }
        Changed();
    }

    // ─────────────────────────── 보여 주기 ───────────────────────────

    /// <summary>일부러 겹쳐 둔 짝: 시계판은 손패 뒤에 걸쳐 있고, 도는 시계판은 손패와 쉬는 시계판이 물러난 동안에만 보인다</summary>
    private static bool Pair(Box a, Box b)
    {
        return Rests(a.item.part) && Rests(b.item.part);
    }

    private static bool Rests(HudLayout.Part p) { return p == HudLayout.Part.Hand || p == HudLayout.Part.Dial || p == HudLayout.Part.DialRun; }

    private void Place()
    {
        if (bar == null) return;
        Vector2 screen = Screen2D;
        lastScreen = screen;
        foreach (Box b in boxes) b.overlap = false;
        for (int i = 0; i < boxes.Count; i++)
        {
            Rect r = HudLayout.RectOf(boxes[i].item, screen);
            boxes[i].rt.anchoredPosition = r.position;
            boxes[i].rt.sizeDelta = r.size;
            for (int k = i + 1; k < boxes.Count; k++)
            {
                if (Pair(boxes[i], boxes[k])) continue;
                Rect o = HudLayout.RectOf(boxes[k].item, screen);
                if (r.xMin < o.xMax - 1f && r.xMax > o.xMin + 1f && r.yMin < o.yMax - 1f && r.yMax > o.yMin + 1f) boxes[i].overlap = boxes[k].overlap = true;
            }
        }
        foreach (Box b in boxes)
        {
            bool on = b == selected;
            bool ghost = inBattle && b.item.part != HudLayout.Part.DialRun;   // 진짜가 비치는 자리
            b.fill.color = ghost ? UITheme.Alpha(on ? UITheme.Brass : UITheme.TextMain, on ? 0.14f : 0.05f) : on ? UITheme.BrassDeep : UITheme.InkSolid;
            b.frame.color = b.overlap ? UITheme.Bad : on ? UITheme.Brass : UITheme.Alpha(UITheme.TextMain, 0.5f);
            b.label.text = b.item.name + (b.overlap ? " (겹침)" : "");
            b.label.color = b.overlap ? UITheme.Bad : on ? UITheme.Brass : UITheme.TextMain;
            b.plate.rectTransform.sizeDelta = new Vector2(b.label.preferredWidth + UITheme.S6, 32f);
            b.plate.gameObject.SetActive(!ghost || b.overlap);   // 진짜가 비치면 이름표가 그것을 가린다 (고른 것의 이름은 위 막대에 나온다)
            Vector2 far = new Vector2(b.item.hold.x > 0.9f ? 0f : 1f, b.item.hold.y > 0.9f ? 0f : 1f);
            UIBuilder.Place(b.handle, far, far, far, Vector2.zero, new Vector2(24f, 24f));
            b.handle.gameObject.SetActive(on);
        }

        float fit = Mathf.Min(1f, (screen.x - 32f) / bar.sizeDelta.x);
        bar.localScale = new Vector3(fit, fit, 1f);
        barGroup.alpha = dragging ? 0.25f : 1f;
        barGroup.blocksRaycasts = !dragging;
        if (selected != null)
        {
            selectedName.text = selected.item.name;
            sizeValue.text = Mathf.RoundToInt(selected.item.scale * 100f) + "%";
            sizeDown.interactable = selected.item.scale > HudLayout.MinScale + 0.001f;
            sizeUp.interactable = selected.item.scale < HudLayout.MaxScale - 0.001f;
            resetOneButton.interactable = !selected.item.IsDefault;
        }
        undoButton.interactable = history.Count > 0;
        resetAllButton.interactable = !HudLayout.IsDefault;
    }

    void Update()
    {
        if (Screen2D != lastScreen) Changed();
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) closing = true;
        if (selected == null || dragging) return;

        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        if (ctrl && Input.GetKeyDown(KeyCode.Z)) { Undo(); return; }
        if (Input.GetKeyDown(KeyCode.Tab)) { Select(boxes[(boxes.IndexOf(selected) + 1) % boxes.Count]); return; }

        Vector2 step = Vector2.zero;
        if (Input.GetKeyDown(KeyCode.LeftArrow)) step.x = -1f;
        if (Input.GetKeyDown(KeyCode.RightArrow)) step.x = 1f;
        if (Input.GetKeyDown(KeyCode.UpArrow)) step.y = 1f;
        if (Input.GetKeyDown(KeyCode.DownArrow)) step.y = -1f;
        if (step == Vector2.zero) return;
        Remember();
        float far = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? UITheme.S6 : UITheme.S1;
        HudLayout.MoveTo(selected.item, HudLayout.RectOf(selected.item, Screen2D).center + step * far, Screen2D);
        HudLayout.Save();
        Changed();
    }

    void LateUpdate()
    {
        // 닫기는 프레임 끝에: 같은 Esc에 설정 창이나 멈춤 메뉴까지 닫히지 않게
        if (closing) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        HudLayout.Save();
        PauseMenu.Cover(false);
        SettingsPanel.Cover(false);
    }
}

/// <summary>편집기에서 끌 수 있는 것 (자리 · 크기 손잡이 · 편집 막대). 좌표는 화면 왼쪽 아래가 (0,0)인 기준 화면 단위</summary>
public class HudEditGrip : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    public System.Action<Vector2> down, begin, drag;
    public System.Action end;
    public System.Action<float> scroll;

    private Vector2 Point(PointerEventData e)
    {
        RectTransform root = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
        Vector2 p;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, e.position, null, out p);
        return p + root.rect.size * 0.5f;
    }

    public void OnPointerDown(PointerEventData e) { if (down != null) down(Point(e)); }
    public void OnBeginDrag(PointerEventData e) { if (begin != null) begin(Point(e)); }
    public void OnDrag(PointerEventData e) { if (drag != null) drag(Point(e)); }
    public void OnEndDrag(PointerEventData e) { if (end != null) end(); }
    public void OnScroll(PointerEventData e) { if (scroll != null && Mathf.Abs(e.scrollDelta.y) > 0.01f) scroll(e.scrollDelta.y); }
}
