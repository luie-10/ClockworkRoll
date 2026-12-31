using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 시계판 (1시~12시). 평소엔 손패 뒤에 작게 숨어 있고, 카드를 고르거나 시계를 누르면 화면 가운데로 커져 나온다.
/// 그동안 주변은 뿌옇게 흐려지고, 바깥을 누르면(또는 Esc) 다시 카드 뒤로 돌아간다. 카드를 놓아도 돌아간다.
/// 시계가 진행되는 동안에는 왼쪽 위로 올라가 바늘이 천천히 도는 모습을 보여준다.
///
///            12
///        11  ●  1         ● 칸 바깥쪽 패 = 그 칸의 적 주사위 / 안쪽 패 = 내 주사위 (하나뿐이면 가운데)
///      10    │    2       점 색 = 주사위 종류, 글자 = 절/천/충/가/회
///      9     ┼    3       금색 테두리 = 둘이 겹침 → 맞물림이 일어나는 칸
///      8          4       바늘 = 진행 중인 시각
///        7   6  5
///   ┌──────────────────────┐
///   │ 마우스를 올린 칸 설명  │
///   └──────────────────────┘
///
/// - 태엽판을 고른 채 칸에 마우스를 올리면 놓일 자리가 초록(가능)/빨강(불가)으로 미리 보인다.
/// - 칸 클릭: 고른 태엽판 배치 / 아무것도 안 골랐으면 그 칸의 내 행동 회수.
/// 직접 붙일 필요 없음 — BattleManager가 전투 시작 때 ClockDial.Ensure()로 전투 HUD 안에 만든다.
/// </summary>
public class ClockDial : MonoBehaviour
{
    private const int Hours = BattleManager.ClockHours;
    private const float Radius = 148f;
    private const float CellSize = 64f;      // 칸 한 자리의 폭 (원판 크기 계산용)
    private const float SocketSize = 58f;    // 칸 그림의 지름 (안쪽 황동 테에 닿지 않게 조금 작다)

    private static ClockDial instance;

    /// <summary>마우스가 올라가 있는 칸 (없으면 0). 숫자 키로 그 칸의 내 행동 대상을 바꿀 때 사용</summary>
    public static int HoveredHour { get { return instance != null ? instance.hoveredHour : 0; } }

    private readonly Cell[] cells = new Cell[Hours + 1];   // 1~12 사용
    private RectTransform hand, handShadow;
    private Text centerText, infoText;
    private Image infoBack;   // 설명 줄 뒤의 어두운 판
    private readonly Text[] timeLabels = new Text[2];   // 문자판의 "아침" / "밤" — 시간대 태엽판을 고를 때만 보인다
    private int hoveredHour;
    private Text nowArrow;
    private int drawnVersion = -1, drawnHover = -1, drawnHour = -1;
    private CardData drawnPending;

    // 카드 뒤 자리(평소) ↔ 화면 가운데(집중)
    private const int BadgeFontSize = 17;
    private const float DockY = 335f, DockScale = 0.62f, FocusScale = 1.65f, CornerScale = 0.85f, MoveTime = 0.2f;
    private const float BlurAlpha = 0.95f;

    /// <summary>화면 가운데로 나와 있는가</summary>
    public static bool IsOpen { get { return instance != null && instance.open; } }

    /// <summary>시계가 진행 중이라 왼쪽 위로 올라가 있는가</summary>
    public static bool IsRunning { get { return instance != null && instance.running; } }

    private static readonly Vector3[] corners = new Vector3[4];

    /// <summary>시계가 돌며 왼쪽 위에 서 있을 때 화면에서 차지하는 자리 (0~1). 아직 옮겨 가는 중이면 false</summary>
    public static bool TryGetRunRect(out Rect view)
    {
        view = default;
        if (instance == null || instance.corner < 1f || Screen.width <= 0) return false;
        ((RectTransform)instance.transform).GetWorldCorners(corners);   // 화면에 바로 그리는 캔버스라 픽셀 단위
        view = Rect.MinMaxRect(corners[0].x / Screen.width, corners[0].y / Screen.height, corners[2].x / Screen.width, corners[2].y / Screen.height);
        return true;
    }

    private bool open, running, bodyHovered;
    private float focus;   // 0 = 카드 뒤, 1 = 화면 가운데
    private float corner;  // 0 = 카드 뒤, 1 = 왼쪽 위 (시계가 진행될 때)
    private Canvas sortCanvas;
    private GraphicRaycaster raycaster;
    private Text dockHint;
    private GameObject overlay;
    private RawImage blur;
    private RenderTexture rtFull, rtHalf, rtSmall;

    private float rewindLeft, rewindLength = 1f;
    private bool wasCovered;   // 지난 프레임에 덱 보기 · 확인 창이 위에 떠 있었는가

    /// <summary>[역행] 시작 연출: 바늘이 거꾸로 (반시계 방향으로) 두 바퀴쯤 휘감긴다</summary>
    public static void PlayRewind(float seconds)
    {
        if (instance == null) return;
        instance.rewindLength = instance.rewindLeft = seconds;
    }

    /// <summary>시계를 화면 가운데로 꺼낸다 (카드를 고르거나 시계를 누를 때)</summary>
    public static void Open() { if (instance != null) instance.SetOpen(true); }

    /// <summary>시계를 카드 뒤로 돌려보낸다</summary>
    public static void Close() { if (instance != null) instance.SetOpen(false); }

    private void SetOpen(bool value)
    {
        if (open == value) return;
        open = value;
        for (int h = 1; h <= Hours; h++) cells[h].bg.raycastTarget = open;   // 카드 뒤에서는 칸을 못 누른다
        if (!open) hoveredHour = 0;
        infoText.gameObject.SetActive(open);
        infoBack.gameObject.SetActive(open);
    }

    public void OnBodyEnter() { bodyHovered = true; }
    public void OnBodyExit() { bodyHovered = false; }
    public void OnBodyClick() { if (!open && !running) SetOpen(true); }

    /// <summary>시계 바깥을 눌렀다 — 고르던 태엽판은 취소하고 카드 뒤로</summary>
    public void OnOutsideClick()
    {
        if (BattleManager.Instance != null) BattleManager.Instance.CancelSelection();
        SetOpen(false);
    }

    private void Animate()
    {
        bool inBattle = GameManager.Instance == null || GameManager.Instance.State == GameManager.GameState.Battle;
        if (open && !inBattle) SetOpen(false);
        // 위에 뜬 창이 Esc를 먼저 쓴다 (그 창이 이번 프레임에 이 Esc로 닫혔어도 — Update 순서와 상관없이)
        bool covered = DeckViewer.IsOpen || ConfirmBox.IsOpen;
        if (open && Input.GetKeyDown(KeyCode.Escape) && !PauseMenu.IsOpen && !PauseMenu.EscConsumed && !covered && !wasCovered) OnOutsideClick();
        wasCovered = covered;

        focus = Mathf.MoveTowards(focus, open ? 1f : 0f, Time.unscaledDeltaTime / MoveTime);
        float t = focus * focus * (3f - 2f * focus);

        BattleManager bm = BattleManager.Instance;
        running = bm != null && bm.Phase == BattleManager.BattlePhase.EnemyTurn;
        if (running && open) SetOpen(false);
        corner = Mathf.MoveTowards(corner, running ? 1f : 0f, Time.unscaledDeltaTime / MoveTime);
        float c = corner * corner * (3f - 2f * corner);
        dockHint.gameObject.SetActive(false);   // 설명 글은 두지 않는다 (시계판에 마우스를 올리면 커진다)

        // 움직이는 동안에는 흐린 막보다 위에, 카드 뒤로 돌아가면 손패보다 아래에
        bool onTop = focus > 0f || bookings.Count > 0;   // 예약하는 동안에도 잠깐 앞으로
        if (sortCanvas.overrideSorting != onTop)
        {
            sortCanvas.overrideSorting = onTop;
            if (onTop) sortCanvas.sortingOrder = 120;
        }
        raycaster.enabled = open || bookings.Count == 0;   // 앞으로 나와 있는 동안 손패를 누르는 것을 가로채지 않게

        RectTransform rt = (RectTransform)transform;
        Vector2 screen = rt.parent != null ? ((RectTransform)rt.parent).rect.size : new Vector2(1920f, 1080f);
        // 쉬는 자리(손패 뒤)와 도는 자리(왼쪽 위 무대 이름 밑)는 전투 화면 배치를 따른다
        HudLayout.Item rest = HudLayout.Get(HudLayout.Part.Dial), run = HudLayout.Get(HudLayout.Part.DialRun);
        Vector2 bottom = new Vector2(screen.x * 0.5f, 0f);
        Vector2 home = Vector2.Lerp(HudLayout.PivotPoint(rest, screen) - bottom, new Vector2(0f, screen.y * 0.5f + 50f), t);
        Vector2 topLeft = HudLayout.PivotPoint(run, screen) - bottom;
        rt.anchoredPosition = Vector2.Lerp(home, topLeft, c);
        booked = Mathf.MoveTowards(booked, bookings.Count > 0 ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);
        float dock = DockScale * rest.scale * (bodyHovered && !open ? 1.08f : 1f + 0.12f * booked);
        rt.localScale = Vector3.one * Mathf.Lerp(Mathf.Lerp(dock, FocusScale, t), CornerScale * run.scale, c);

        // 칸 바깥 표시(맞물림 · 일방 · !): 손패 뒤에 작게 있을 때는 읽을 수 없는 점으로만 보여서 감춘다
        bool badges = focus > 0f || corner > 0f;
        for (int h = 1; h <= Hours; h++) if (cells[h].badge.enabled != badges) cells[h].badge.enabled = badges;

        // 시계판이 작아져도(손패 위 0.62배) 칸 밖 표시 "맞물림 · 일방 · !"는 화면에서 최소 글자 크기 아래로 줄지 않게
        float badgeScale = Mathf.Max(1f, UITheme.MinTextSize / (BadgeFontSize * rt.localScale.x));
        for (int h = 1; h <= Hours; h++)
            if (cells[h] != null && cells[h].badge != null) cells[h].badge.rectTransform.localScale = Vector3.one * badgeScale;

        overlay.SetActive(focus > 0f);
        if (focus > 0f)
        {
            blur.color = UITheme.Alpha(UITheme.Fx.DialBlur, BlurAlpha * t);
            blur.raycastTarget = open;
        }
    }

    private int blurAge = -1;   // 흐린 배경을 찍은 뒤 지난 프레임 (-1 = 아직 안 찍음)

    void LateUpdate()
    {
        // 흐린 배경은 무대를 한 번 더 그리는 일이라 비싸다: 처음 열릴 때 바로 찍고, 그 뒤로는 3프레임에 한 번만 (뿌옇게 번진 그림이라 차이가 안 보인다)
        if (focus <= 0f) { blurAge = -1; return; }
        if (blurAge < 0 || ++blurAge >= 3)
        {
            RefreshBlur();
            blurAge = 0;
        }
    }

    /// <summary>무대를 작게 찍어 여러 번 줄인 뒤 크게 펼친다 → 뿌옇게 번진 배경 (셰이더 없이)</summary>
    private void RefreshBlur()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        RenderTexture before = cam.targetTexture;
        cam.targetTexture = rtFull;
        cam.Render();
        cam.targetTexture = before;
        Graphics.Blit(rtFull, rtHalf);
        Graphics.Blit(rtHalf, rtSmall);
    }

    private static RenderTexture NewTarget(int w, int h, int depth)
    {
        RenderTexture rt = new RenderTexture(w, h, depth) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        rt.Create();
        return rt;
    }

    /// <summary>시계 뒤에 깔리는 흐린 막 (전체 화면, 누르면 닫힘)</summary>
    private void BuildFocusOverlay()
    {
        sortCanvas = gameObject.AddComponent<Canvas>();
        raycaster = gameObject.AddComponent<GraphicRaycaster>();   // 중첩 Canvas는 자기 Raycaster가 있어야 클릭된다

        rtFull = NewTarget(480, 270, 16);
        rtHalf = NewTarget(240, 135, 0);
        rtSmall = NewTarget(120, 68, 0);

        overlay = new GameObject("ClockFocusCanvas");
        Canvas canvas = overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;   // 전투 UI 위, 시계(120) 아래, 정보창(490~) 아래
        overlay.AddComponent<GraphicRaycaster>();

        RectTransform rt = UIBuilder.Rect("Blur", overlay.transform);
        UIBuilder.Stretch(rt);
        blur = rt.gameObject.AddComponent<RawImage>();
        blur.texture = rtSmall;
        rt.gameObject.AddComponent<ClockDialOutside>().dial = this;
        overlay.SetActive(false);

        for (int h = 1; h <= Hours; h++) cells[h].bg.raycastTarget = false;
        infoText.gameObject.SetActive(false);
        infoBack.gameObject.SetActive(false);
    }

    private static readonly Color cellColor = UITheme.Raised;
    private static readonly Color ringIdle = UITheme.Alpha(UITheme.Brass, 0.55f);     // 칸 둘레의 얇은 황동 테
    private static readonly Color hourInk = Color.Lerp(UITheme.TextMain, UITheme.BrassBright, 0.5f);   // 숫자: 황동 기가 도는 글자색
    // 밤 칸 (7~12시): 푸른 기가 도는 바탕 · 테 · 숫자 — 아침 칸(1~6시)은 원래의 황동빛
    private static readonly Color nightCell = Color.Lerp(UITheme.Raised, UITheme.Fx.NightCell, 0.6f);
    private static readonly Color nightRing = UITheme.Fx.NightRing;
    private static readonly Color nightInk = UITheme.Fx.NightInk;
    private static readonly Color spentColor = UITheme.Spent;
    private static readonly Color enemyColor = UITheme.Enemy;
    private static readonly Color playerColor = UITheme.Player;
    private static readonly Color allyColor = UITheme.Good;   // 멀티: 동료의 칸 (내 칸이 없는 시각에만 그 자리에 보인다)
    private static readonly Color clashColor = UITheme.Gold;
    private static readonly Color validColor = UITheme.Alpha(UITheme.Good, 0.95f);
    private static readonly Color invalidColor = UITheme.Alpha(UITheme.Danger, 0.95f);

    // 칸 상태 표시: 적 공격 = 빨간 테 · "!" / 맞물림 = 금빛 · "맞물림" + 두 패를 잇는 선 / 내 일방 공격 = 파란 "일방"
    private static readonly Color enemyAttackRing = UITheme.Fx.EnemyAttackRing;
    private static readonly Color enemyAttackGlow = UITheme.Fx.EnemyAttackGlow;

    private class Cell
    {
        public Image bg, enemyDot, playerDot;
        public Image ring, glow, enemyRing, playerRing;   // 칸 테두리 / 빛무리 / 주사위 패의 편 가름 테
        public Image link;                                // 맞물림: 적 패와 내 패를 잇는 선
        public Text hourText, enemyTag, playerTag, badge; // badge = 칸 바깥의 상태 표시 (맞물림 / ! / 일방)
        public Vector2 dir;   // 시계 중심에서 이 칸으로 향하는 방향 (패를 바깥 = 적 / 안쪽 = 나로 나눠 놓는다)
        public Color idleBg, idleRing, ink;   // 아침 칸 / 밤 칸의 평소 색
    }

    /// <summary>시계판이 없으면 만든다 (전투 HUD가 있으면 그 안에 → 스토리 중엔 같이 숨겨짐).</summary>
    public static void Ensure()
    {
        if (instance != null) return;

        Transform parent;
        BattleHUD hud = FindAnyObjectByType<BattleHUD>();
        if (hud != null)
        {
            parent = hud.transform;
        }
        else
        {
            GameObject canvasGO = new GameObject("ClockDialCanvas");
            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasGO.AddComponent<GraphicRaycaster>();
            parent = canvasGO.transform;
        }

        RectTransform root = UIBuilder.Rect("ClockDial", parent);
        // 축 = 시계 면의 가운데 (커지고 움직여도 시계 중심 기준). 위치는 Animate가 매 프레임 잡는다
        UIBuilder.Place(root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 270f / 470f), new Vector2(0f, DockY), new Vector2(400f, 470f));
        root.localScale = Vector3.one * DockScale;

        // 손패 바로 뒤에 놓는다 (카드가 시계를 덮는다)
        Transform handPanel = parent.Find("HandPanel");
        if (handPanel != null) root.SetSiblingIndex(handPanel.GetSiblingIndex());

        instance = root.gameObject.AddComponent<ClockDial>();
        instance.Build(root);
        instance.BuildFocusOverlay();
    }

    private void Build(RectTransform root)
    {
        // 시계 면 (위쪽 400x400)
        RectTransform face = UIBuilder.Rect("Face", root);
        UIBuilder.Place(face, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(400f, 400f));

        // 문자판: 황동 테가 둘린 검은 법랑판 + 눈금 (그림자까지 한 장에 그려져 있다 — ClockArt)
        float discSize = (Radius * 2f + CellSize) * ClockArt.FacePad;
        Image disc = NewImage("Disc", face, ClockArt.Face, Color.white);
        disc.rectTransform.sizeDelta = new Vector2(discSize, discSize);
        disc.raycastTarget = true;   // 카드 뒤에 있을 때 누르는 곳
        disc.gameObject.AddComponent<ClockDialBody>().dial = this;

        // 바늘 (속이 뚫린 창 모양, Z 회전으로 시각을 가리킴) + 문자판에 지는 그림자 + 축 뚜껑
        float reach = Radius - CellSize * 0.5f - 4f;                 // 축에서 바늘 끝까지
        float handH = reach / (1f - ClockArt.HandPivot);
        Vector2 handSize = new Vector2(handH * ClockArt.HandW / ClockArt.HandH, handH);
        Image shadowImg = NewImage("HandShadow", face, ClockArt.Hand, UITheme.Alpha(Color.black, 0.45f));
        handShadow = shadowImg.rectTransform;
        handShadow.pivot = new Vector2(0.5f, ClockArt.HandPivot);
        handShadow.sizeDelta = handSize;
        handShadow.anchoredPosition = new Vector2(3f, -4f);
        Image handImg = NewImage("Hand", face, ClockArt.Hand, Color.white);
        hand = handImg.rectTransform;
        hand.pivot = new Vector2(0.5f, ClockArt.HandPivot);
        hand.sizeDelta = handSize;
        Image hub = NewImage("Hub", face, ClockArt.Hub, Color.white);
        hub.rectTransform.sizeDelta = new Vector2(24f, 24f);

        centerText = UIBuilder.Label("Center", face, "", 20, hourInk, TextAnchor.MiddleCenter);
        centerText.rectTransform.sizeDelta = new Vector2(170f, 90f);
        centerText.rectTransform.anchoredPosition = new Vector2(0f, -48f);
        centerText.raycastTarget = false;

        // 문자판 안쪽에 시간대 이름: 오른쪽 반(1~6시) = 아침, 왼쪽 반(7~12시) = 밤
        timeLabels[0] = FaceLabel(face, "아침", new Vector2(64f, 22f), hourInk);
        timeLabels[1] = FaceLabel(face, "밤", new Vector2(-64f, 22f), nightInk);

        for (int h = 1; h <= Hours; h++) cells[h] = BuildCell(face, h);

        // 지금 시각 화살표: 시계가 도는 동안 지금 칸을 바깥에서 가리키며 까딱인다
        nowArrow = UIBuilder.Label("NowArrow", face, "▼", 34, UITheme.BrassBright, TextAnchor.MiddleCenter);
        nowArrow.rectTransform.sizeDelta = new Vector2(44f, 44f);
        nowArrow.raycastTarget = false;
        nowArrow.gameObject.SetActive(false);

        // 아래쪽 설명 줄 — 흐린 손패 위에 그대로 얹히면 글자가 묻혀서, 어두운 판을 깔고 밝은 글자로
        infoBack = UIBuilder.Panel("InfoBack", root, UITheme.Alpha(UITheme.Window, 0.95f));
        infoBack.raycastTarget = false;
        UIBuilder.Place(infoBack.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -22f), new Vector2(-6f, 94f));
        infoText = UIBuilder.Label("Info", root, "", 18, UITheme.TextMain, TextAnchor.MiddleCenter);
        UIBuilder.Place(infoText.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -16f), new Vector2(-20f, 84f));
        infoText.raycastTarget = false;
        infoText.horizontalOverflow = HorizontalWrapMode.Wrap;
        infoText.resizeTextForBestFit = true;
        infoText.resizeTextMinSize = UITheme.MinTextSize;
        infoText.resizeTextMaxSize = 18;
        infoText.color = UITheme.TextMain;

        // 카드 뒤에 있을 때 시계 위에 뜨는 안내
        dockHint = UIBuilder.Label("DockHint", root, "눌러서 시계판 보기", 26, UITheme.Brass, TextAnchor.MiddleCenter);
        UIBuilder.Place(dockHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, -8f), new Vector2(400f, 40f));
        dockHint.raycastTarget = false;
    }

    private Cell BuildCell(RectTransform face, int hour)
    {
        float angle = (90f - hour * 30f) * Mathf.Deg2Rad;   // 12시가 위, 시계 방향
        Vector2 pos = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Radius;

        Cell c = new Cell();
        c.dir = pos.normalized;
        bool night = BattleManager.IsNightHour(hour);
        c.idleBg = night ? nightCell : cellColor;
        c.idleRing = night ? nightRing : ringIdle;
        c.ink = night ? nightInk : hourInk;
        // 칸 = 움푹 들어간 소켓 + 얇은 황동 테. 맞물림이 일어나는 칸 / 지금 시각은 테가 밝아지고 둘레에 빛무리가 돈다
        c.bg = NewImage("Hour" + hour, face, ClockArt.Socket, cellColor);
        c.bg.raycastTarget = true;
        c.bg.rectTransform.sizeDelta = new Vector2(SocketSize, SocketSize);
        c.bg.rectTransform.anchoredPosition = pos;
        c.glow = NewImage("Glow", c.bg.transform, ClockArt.Glow, Color.clear);
        c.glow.rectTransform.sizeDelta = Vector2.one * SocketSize * 1.45f;   // 옆 칸까지 번지지 않게
        c.glow.enabled = false;
        c.ring = NewImage("Ring", c.bg.transform, ClockArt.Ring, ringIdle);
        c.ring.rectTransform.sizeDelta = Vector2.one * (SocketSize + 3f);

        ClockDialCell hit = c.bg.gameObject.AddComponent<ClockDialCell>();
        hit.dial = this;
        hit.hour = hour;

        Transform t = c.bg.transform;
        c.hourText = UIBuilder.Label("Num", t, hour.ToString(), 24, hourInk, TextAnchor.MiddleCenter);
        c.hourText.fontStyle = FontStyle.Bold;
        UIBuilder.Stretch(c.hourText.rectTransform);
        c.hourText.raycastTarget = false;

        // 맞물림 선: 두 패 사이 (패보다 아래에 깔린다)
        c.link = NewImage("Link", t, null, clashColor);
        c.link.rectTransform.sizeDelta = new Vector2(30f, 4f);
        c.link.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(c.dir.y, c.dir.x) * Mathf.Rad2Deg);
        c.link.enabled = false;

        // 칸 바깥(문자판 테 쪽)의 상태 표시
        c.badge = UIBuilder.Label("Badge", face, "", BadgeFontSize, Color.white, TextAnchor.MiddleCenter);
        c.badge.fontStyle = FontStyle.Bold;
        c.badge.rectTransform.sizeDelta = new Vector2(64f, 24f);
        c.badge.horizontalOverflow = HorizontalWrapMode.Overflow;   // "맞물림"이 두 줄로 꺾이지 않게
        c.badge.rectTransform.anchoredPosition = pos + c.dir * (SocketSize * 0.5f + 13f + Mathf.Abs(c.dir.x) * 16f);
        c.badge.raycastTarget = false;

        // 주사위 패: 둘레 = 누구의 주사위인가 (적 = 빨간 마름모, 나 = 파란 동그라미: 색을 못 가려도 모양으로), 안쪽 색 = 주사위 종류
        c.enemyDot = BuildToken(t, "Enemy", 22f, enemyColor, true, out c.enemyRing, out c.enemyTag);
        c.playerDot = BuildToken(t, "Player", -22f, playerColor, false, out c.playerRing, out c.playerTag);
        return c;
    }

    private static Image BuildToken(Transform cell, string name, float y, Color side, bool diamond, out Image ring, out Text tag)
    {
        Sprite shape = diamond ? ProceduralSprites.Square() : ProceduralSprites.Circle();
        ring = NewImage(name + "Ring", cell, shape, side);
        ring.rectTransform.anchoredPosition = new Vector2(0f, y);
        if (diamond) ring.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);   // 네모를 45도 돌려 마름모
        Image dark = NewImage("Gap", ring.transform, shape, UITheme.Alpha(UITheme.Backdrop, 1f));   // 테와 패 사이의 가는 틈
        dark.rectTransform.anchorMin = Vector2.zero;
        dark.rectTransform.anchorMax = Vector2.one;
        dark.rectTransform.offsetMin = new Vector2(2f, 2f);
        dark.rectTransform.offsetMax = new Vector2(-2f, -2f);

        Image dot = NewImage(name, cell, ClockArt.Token, side);
        dot.rectTransform.sizeDelta = new Vector2(24f, 24f);
        dot.rectTransform.anchoredPosition = new Vector2(0f, y);
        tag = UIBuilder.Label("Tag", dot.transform, "", 15, UITheme.TextOnBrass, TextAnchor.MiddleCenter, false);
        tag.fontStyle = FontStyle.Bold;
        UIBuilder.Stretch(tag.rectTransform);
        tag.raycastTarget = false;
        return dot;
    }

    private static Text FaceLabel(RectTransform face, string text, Vector2 pos, Color color)
    {
        Text t = UIBuilder.Label("Time " + text, face, text, 17, UITheme.Alpha(color, 0.7f), TextAnchor.MiddleCenter, false);
        t.rectTransform.sizeDelta = new Vector2(60f, 26f);
        t.rectTransform.anchoredPosition = pos;
        t.raycastTarget = false;
        t.gameObject.SetActive(false);   // 시간대 태엽판을 고를 때만 켠다
        return t;
    }

    /// <summary>태엽판에 [아침] · [밤] 칸이 있는가 (있을 때만 시계판에 아침 · 밤을 보여 준다)</summary>
    public static bool UsesTime(CardData card)
    {
        if (card == null || card.diceList == null) return false;
        foreach (DiceData die in card.diceList)
        {
            if (die == null || die.effects == null) continue;
            foreach (DiceEffect fx in die.effects)
                if (fx != null && (fx.effect == DiceEffectType.Dawn || fx.effect == DiceEffectType.Dusk)) return true;
        }
        return false;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        RectTransform rt = UIBuilder.Rect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // ─────────────────────────── 예약 연출 ───────────────────────────
    // 놓은 태엽판의 작은 그림이 손패에서 제 시각으로 날아가고, 닿는 순간 그 칸들의 패가 튀어나오며 "3~4시 예약"이 뜬다.

    private class Booking
    {
        public TimedAction action;
        public Vector2 from;
        public float age;
        public RectTransform card, tag;
        public CanvasGroup cardGroup, tagGroup;
        public Image[] rings;
    }

    private const float BookFly = 0.28f, BookStay = 0.75f, BookGap = 0.09f;
    private readonly List<Booking> bookings = new List<Booking>();
    private float booked;   // 0 = 평소, 1 = 예약하느라 앞으로 나온 시계
    private Canvas bookCanvas;

    /// <summary>방금 놓은 태엽판을 from(화면 픽셀)에서 제 시각으로 보낸다. 잇달아 놓으면 조금씩 늦게 떠난다</summary>
    public static void PlayBooking(TimedAction action, Vector2 from)
    {
        if (instance != null && action != null && action.card != null) instance.AddBooking(action, from);
    }

    private void AddBooking(TimedAction action, Vector2 from)
    {
        if (bookCanvas == null)
        {
            GameObject go = new GameObject("ClockBookingCanvas");
            bookCanvas = go.AddComponent<Canvas>();
            bookCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            bookCanvas.sortingOrder = 125;   // 시계(120) 위
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        Booking b = new Booking { action = action, from = from };
        foreach (Booking o in bookings) if (o.age - BookGap < b.age) b.age = o.age - BookGap;

        CardData data = action.card.data;
        Image back = UIBuilder.Panel("Card", bookCanvas.transform, UITheme.InkSolid);
        back.raycastTarget = false;
        b.card = back.rectTransform;
        b.card.sizeDelta = new Vector2(208f, 120f);
        b.cardGroup = back.gameObject.AddComponent<CanvasGroup>();
        b.cardGroup.alpha = 0f;
        Image art = NewImage("Art", b.card, data.cardArt != null ? data.cardArt : Illustrator.CardArt(data), Color.white);
        UIBuilder.Place(art.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(-12f, -44f));
        Text name = UIBuilder.Label("Name", b.card, data.cardName, 22, UITheme.TextMain, TextAnchor.MiddleCenter);
        name.raycastTarget = false;
        UIBuilder.Place(name.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(-8f, 30f));

        Image tag = UIBuilder.Panel("Tag", bookCanvas.transform, UITheme.Window);
        tag.raycastTarget = false;
        b.tag = tag.rectTransform;
        b.tagGroup = tag.gameObject.AddComponent<CanvasGroup>();
        b.tagGroup.alpha = 0f;
        Text words = UIBuilder.Label("Text", b.tag, $"<b>{action.HourLabel()}</b> 예약", 24, UITheme.Player, TextAnchor.MiddleCenter);
        words.raycastTarget = false;
        words.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIBuilder.Stretch(words.rectTransform);
        b.tag.sizeDelta = new Vector2(words.preferredWidth + 32f, 44f);

        b.rings = new Image[action.length];
        for (int i = 0; i < b.rings.Length; i++)
        {
            b.rings[i] = NewImage("Ring", bookCanvas.transform, ClockArt.Ring, Color.clear);
            b.rings[i].rectTransform.sizeDelta = Vector2.one * SocketSize;
        }
        bookings.Add(b);
        ShowBooked(b, 0f);
    }

    private void UpdateBookings()
    {
        for (int i = bookings.Count - 1; i >= 0; i--)
        {
            Booking b = bookings[i];
            b.age += Time.unscaledDeltaTime;
            bool gone = running || b.age >= BookFly + BookStay || BattleManager.Instance == null || FindCovering(BattleManager.Instance.PlayerActions, b.action.hour) != b.action;
            if (gone) { EndBooking(b); bookings.RemoveAt(i); continue; }

            // 닿을 자리: 차지한 칸들의 가운데 (시계가 움직이는 중에도 따라간다)
            Vector2 to = Vector2.zero, center = transform.position;
            for (int n = 0; n < b.rings.Length; n++) to += (Vector2)cells[b.action.hour + n].bg.transform.position;
            to /= b.rings.Length;

            float fly = Mathf.Clamp01(b.age / BookFly), ease = 1f - (1f - fly) * (1f - fly);
            b.card.position = Vector2.Lerp(b.from, to, ease) + Vector2.up * Mathf.Sin(ease * Mathf.PI) * 60f * bookCanvas.scaleFactor;
            b.card.localScale = Vector3.one * Mathf.Lerp(1f, 0.3f, ease);
            b.cardGroup.alpha = b.age < 0f ? 0f : fly < 1f ? 1f : Mathf.Clamp01(1f - (b.age - BookFly) / 0.12f);

            float since = b.age - BookFly;
            ShowBooked(b, since < 0f ? 0f : Mathf.Lerp(1.6f, 1f, 1f - Mathf.Pow(1f - Mathf.Clamp01(since / 0.22f), 3f)));
            float spread = Mathf.Clamp01(since / 0.45f);
            for (int n = 0; n < b.rings.Length; n++)
            {
                b.rings[n].rectTransform.position = cells[b.action.hour + n].bg.transform.position;
                b.rings[n].rectTransform.localScale = Vector3.one * (transform.lossyScale.x / bookCanvas.scaleFactor) * Mathf.Lerp(1f, 1.9f, 1f - (1f - spread) * (1f - spread));
                b.rings[n].color = UITheme.Alpha(UITheme.Player, since < 0f ? 0f : 1f - spread);
            }

            // 글은 시계 바깥쪽으로 살짝 밀어서 칸을 가리지 않게
            Vector2 side = to - center;
            side = side.sqrMagnitude > 1f ? side.normalized : Vector2.up;
            Vector2 half = b.tag.sizeDelta * 0.5f;
            float push = SocketSize * 0.5f * transform.lossyScale.x + (12f + Mathf.Abs(side.x) * half.x + Mathf.Abs(side.y) * half.y) * bookCanvas.scaleFactor;
            b.tag.position = to + side * push;
            b.tagGroup.alpha = since < 0f ? 0f : Mathf.Min(Mathf.Clamp01(since / 0.1f), Mathf.Clamp01((BookStay - since) / 0.2f));
        }
    }

    /// <summary>차지한 칸들의 내 패 크기 (0 = 아직 날아오는 중이라 안 보인다)</summary>
    private void ShowBooked(Booking b, float scale)
    {
        for (int n = 0; n < b.rings.Length; n++)
        {
            Cell c = cells[b.action.hour + n];
            c.playerDot.rectTransform.localScale = c.playerRing.rectTransform.localScale = Vector3.one * scale;
        }
    }

    private void EndBooking(Booking b)
    {
        ShowBooked(b, 1f);
        Destroy(b.card.gameObject);
        Destroy(b.tag.gameObject);
        foreach (Image r in b.rings) Destroy(r.gameObject);
    }

    // ─────────────────────────── 입력 (ClockDialCell이 호출) ───────────────────────────

    public void OnCellEnter(int hour) { hoveredHour = hour; }

    public void OnCellExit(int hour) { if (hoveredHour == hour) hoveredHour = 0; }

    public void OnCellClick(int hour)
    {
        if (BattleManager.Instance != null) BattleManager.Instance.OnHourClicked(hour);
    }

    // ─────────────────────────── 그리기 ───────────────────────────

    void Update()
    {
        Animate();
        UpdateBookings();

        BattleManager bm = BattleManager.Instance;
        if (bm == null) return;

        // 바늘: 진행 중이면 그 시각, 계획 중이면 12시. 역행 연출 중이면 거꾸로(반시계) 빠르게 휘감긴다
        float targetAngle = -(bm.CurrentHour % Hours) * 30f;
        float z;
        float dt = GameTime.FxDelta;   // 배속이면 바늘도 같이 빨라진다
        if (rewindLeft > 0f)
        {
            rewindLeft -= dt;
            z = hand.localEulerAngles.z + dt * 720f / Mathf.Max(0.1f, rewindLength) * Mathf.Clamp01(rewindLeft / rewindLength + 0.3f);
        }
        else
            z = Mathf.MoveTowardsAngle(hand.localEulerAngles.z, targetAngle, dt * 110f);   // 바늘이 칸을 천천히 훑는다
        hand.localEulerAngles = new Vector3(0f, 0f, z);
        handShadow.localEulerAngles = hand.localEulerAngles;
        UpdateNowArrow(bm);

        // 바뀐 게 있을 때만 다시 칠한다
        if (bm.TimelineVersion == drawnVersion && hoveredHour == drawnHover &&
            bm.CurrentHour == drawnHour && bm.PendingCard == drawnPending) return;
        drawnVersion = bm.TimelineVersion;
        drawnHover = hoveredHour;
        drawnHour = bm.CurrentHour;
        drawnPending = bm.PendingCard;

        Redraw(bm);
    }

    /// <summary>지금 시각 칸을 바깥에서 가리키는 화살표 (시계가 도는 동안만). 칸 쪽으로 까딱인다</summary>
    private void UpdateNowArrow(BattleManager bm)
    {
        int h = bm.CurrentHour;
        bool show = h >= 1 && h <= Hours && bm.Phase == BattleManager.BattlePhase.EnemyTurn;
        if (nowArrow.gameObject.activeSelf != show) nowArrow.gameObject.SetActive(show);
        if (!show) return;
        Vector2 dir = cells[h].dir;
        float bob = Mathf.Sin(Time.unscaledTime * 7f) * 5f;
        nowArrow.rectTransform.anchoredPosition = dir * (Radius + SocketSize * 0.5f + 30f + bob);
        nowArrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, Vector2.SignedAngle(Vector2.down, -dir));   // ▼ 끝이 칸을 향하게
    }

    /// <summary>승률에 따른 색: 초록(유리) · 노랑(비등) · 빨강(불리)</summary>
    public static string OddsHex(float win) { return win >= 0.6f ? UITheme.HexGood : win >= 0.4f ? UITheme.HexGold : UITheme.HexBad; }
    private static Color OddsColor(float win) { return win >= 0.6f ? UITheme.Good : win >= 0.4f ? UITheme.Gold : UITheme.Bad; }

    private static string DieRange(DiceData die, int min, int max)
    {
        return $"<color={DiceInfo.ColorHex(die.diceDetail)}>{DiceInfo.Name(die.diceDetail)} {min}~{max}</color>";
    }

    /// <summary>맞물림 예측 한 줄: "3시 내 천공 4~8 (탄력 +2) vs 적 충격 3~5 → 승률 62%"</summary>
    public static string ForecastLine(int hour, BattleManager.HourForecast f)
    {
        if (f.mine == null) return "";
        string me = DieRange(f.mine, f.myMin, f.myMax) + (string.IsNullOrEmpty(f.myWhy) ? "" : $" <size=14>({f.myWhy})</size>");
        if (f.theirs == null)
            return f.mine.diceType == DiceType.Attack
                ? $"<b>{hour}시</b> 내 {me} → <color={UITheme.HexGood}>일방 공격 (맞서는 칸 없음)</color>"
                : $"<b>{hour}시</b> 내 {me} → <color={UITheme.HexMuted}>막을 공격이 없다</color>";
        string foe = DieRange(f.theirs, f.foeMin, f.foeMax) + (string.IsNullOrEmpty(f.foeWhy) ? "" : $" <size=14>({f.foeWhy})</size>");
        if (!f.Clash) return $"<b>{hour}시</b> 내 {me} vs 적 {foe} → <color={UITheme.HexMuted}>서로 막기만 한다</color>";
        string word = f.mine.diceType == DiceType.Defense ? (f.mine.diceDetail == DiceDetail.Evade ? "피할 확률" : "막을 확률") : "승률";
        string luck = f.luck ? " <size=14>(운 효과 제외)</size>" : "";
        string tie = f.tie >= 0.05f ? $" <size=14>· 동점 {Mathf.RoundToInt(f.tie * 100)}%</size>" : "";
        return $"<b>{hour}시</b> 내 {me} vs 적 {foe} → <color={OddsHex(f.win)}><b>{word} {Mathf.RoundToInt(f.win * 100)}%</b></color>{tie}{luck}";
    }

    private void Redraw(BattleManager bm)
    {
        // 배치 미리보기: 고른 태엽판이 마우스를 올린 칸부터 몇 칸을 차지하는가
        CardData pending = bm.PendingCard;

        // 아침(1~6시) · 밤(7~12시)은 [아침] · [밤] 칸이 있는 태엽판을 고른 동안에만 보여 준다 (평소엔 시계판을 깔끔하게)
        bool showTime = UsesTime(pending) && bm.PendingChoosesTime;
        // 적의 시간표는 언제나 보인다 — 어느 칸에 무엇이 오는지 알아야 막을 카드 · 맞설 카드를 고를 수 있다
        const bool showEnemy = true;
        foreach (Text label in timeLabels) if (label != null) label.gameObject.SetActive(showTime);
        int previewLength = pending != null ? TimedAction.LengthOf(pending) : 0;
        bool previewOk = pending != null && hoveredHour > 0 && bm.CanPlace(hoveredHour, previewLength);

        for (int h = 1; h <= Hours; h++)
        {
            Cell c = cells[h];
            TimedAction enemy = showEnemy ? FindCovering(bm.EnemyActions, h) : null;
            TimedAction mine = FindCovering(bm.PlayerActions, h);
            TimedAction ally = mine == null ? FindAlly(bm, h) : null;
            bool past = bm.CurrentHour > 0 && (bm.ClockReversed ? h > bm.CurrentHour : h < bm.CurrentHour);   // 이미 지나간 칸 (역행이면 큰 시각부터 지나간다)

            // 칸마다 그 칸에 배정된 주사위 하나: 색 = 주사위 종류, 글자 = 절/천/충/가/회
            DrawDie(c.enemyDot, c.enemyRing, enemyColor, c.enemyTag, enemy != null ? enemy.DieAt(h) : null, enemy != null && (past || !enemy.owner.IsAlive), enemy != null && enemy.hour == h);

            bool inPreview = pending != null && hoveredHour > 0 && h >= hoveredHour && h < hoveredHour + previewLength;
            if (inPreview && mine == null)
            {
                // 미리보기: 고른 태엽판의 주사위가 이 칸에 어떻게 놓이는지 반투명하게
                DiceData ghost = pending.diceList != null && h - hoveredHour < pending.diceList.Count ? pending.diceList[h - hoveredHour] : null;
                DrawDie(c.playerDot, c.playerRing, playerColor, c.playerTag, ghost, false, h == hoveredHour);
                if (ghost != null)
                {
                    c.playerDot.color = new Color(c.playerDot.color.r, c.playerDot.color.g, c.playerDot.color.b, 0.55f);
                    c.playerRing.color = UITheme.Alpha(playerColor, 0.55f);
                }
            }
            else if (mine == null && ally != null)
            {
                DrawDie(c.playerDot, c.playerRing, allyColor, c.playerTag, ally.DieAt(h), past || !ally.owner.IsAlive, ally.hour == h);
            }
            else
            {
                DrawDie(c.playerDot, c.playerRing, playerColor, c.playerTag, mine != null ? mine.DieAt(h) : null, mine != null && past, mine != null && mine.hour == h);
            }

            LayoutTokens(c);

            // 이 칸의 상태: 맞물림 / 적의 일방 공격 / 내 일방 공격 / 빈칸
            DiceData foeDie = enemy != null && enemy.owner.IsAlive ? enemy.DieAt(h) : null;
            DiceData myDie = inPreview && mine == null
                ? (pending.diceList != null && h - hoveredHour < pending.diceList.Count ? pending.diceList[h - hoveredHour] : null)
                : mine != null ? mine.DieAt(h) : ally != null && ally.owner.IsAlive ? ally.DieAt(h) : null;
            bool live = !past;
            bool clash = live && foeDie != null && myDie != null && !(foeDie.diceType == DiceType.Defense && myDie.diceType == DiceType.Defense);
            bool foeAttack = live && foeDie != null && foeDie.diceType == DiceType.Attack;
            bool myFree = live && myDie != null && myDie.diceType == DiceType.Attack && foeDie == null;
            bool now = h == bm.CurrentHour;

            // 미리보기 중인 맞물림 칸: 예상 승률 색 (초록 · 노랑 · 빨강)
            Color? odds = null;
            if (clash && inPreview && mine == null)
                odds = OddsColor(bm.ForecastHour(pending, hoveredHour, h, bm.FocusTarget).win);

            // 빛무리는 지금 시각 · 미리보기 승률에만 (맞물림 · 적의 공격은 테두리 색으로 이미 보인다 — 늘 켜 두면 화면이 번진다)
            c.glow.enabled = now || odds.HasValue;
            c.glow.color = now ? UITheme.Alpha(UITheme.BrassBright, 0.75f)
                         : odds.HasValue ? UITheme.Alpha(odds.Value, 0.6f)
                         : clash ? UITheme.Alpha(clashColor, 0.55f)
                         : enemyAttackGlow;
            // 적의 공격은 언제나 빨간 테 (맞물림이어도) — 어느 칸에 공격이 오는지 색만 보고 안다
            c.ring.color = now ? UITheme.BrassBright : foeAttack ? enemyAttackRing : clash ? clashColor : (showTime ? c.idleRing : ringIdle);
            c.ring.rectTransform.sizeDelta = Vector2.one * (SocketSize + (foeAttack ? 7f : 3f));

            // 맞물림이면 두 패를 선으로 잇는다
            c.link.enabled = clash && c.enemyDot.enabled && c.playerDot.enabled;
            if (c.link.enabled) c.link.color = odds ?? clashColor;

            // 칸 바깥 표시
            // 지금 시각 칸은 바깥의 ▼가 같은 자리에 와서 글자를 덮는다 ("맞▼림"). 시계가 도는 동안 그 칸의 표시는 ▼와 무대 연출이 대신한다
            bool underArrow = h == bm.CurrentHour && bm.Phase == BattleManager.BattlePhase.EnemyTurn;
            c.badge.text = underArrow ? "" : clash ? "맞물림" : foeAttack ? "!" : myFree ? "일방" : "";
            c.badge.color = clash ? (odds ?? clashColor) : foeAttack ? enemyAttackRing : playerColor;

            c.bg.color = inPreview ? (previewOk ? validColor : invalidColor)
                       : h == bm.CurrentHour ? UITheme.BrassDeep
                       : (showTime ? c.idleBg : cellColor);
            c.bg.rectTransform.localScale = Vector3.one * (h == bm.CurrentHour ? 1.18f : 1f);

            // 숫자: 패가 놓인 칸은 감춘다 (패 밑에 흐린 숫자가 비치면 지저분하다 — 몇 시인지는 자리와 설명 줄로 안다)
            bool occupied = c.enemyDot.enabled || c.playerDot.enabled;
            c.hourText.color = occupied ? Color.clear : inPreview ? UITheme.Alpha(UITheme.TextMain, 0.45f) : (showTime ? c.ink : hourInk);
        }

        centerText.text = bm.Phase == BattleManager.BattlePhase.EnemyTurn
            ? $"<b>{bm.CurrentHour}시</b>"
            : pending != null ? $"<color={UITheme.HexKi}>{pending.cardName}</color>\n{previewLength}칸" : "";
        if (bm.ClockReversed) centerText.text += "\n<color=#8fe6ff><size=17>↺ 역행 12→1시</size></color>";   // 시간 영감: 이번 라운드는 거꾸로

        if (pending != null && hoveredHour > 0)
        {
            // 맞물림 예측: 고른 태엽판이 이 시각에 놓이면 칸마다 어떻게 붙는가 (최대 3줄)
            System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
            for (int h = hoveredHour; h < hoveredHour + previewLength && h <= Hours && lines.Count < 3; h++)
            {
                string line = ForecastLine(h, bm.ForecastHour(pending, hoveredHour, h, bm.FocusTarget));
                if (line.Length > 0) lines.Add(line);
            }
            infoText.text = lines.Count > 0 ? string.Join("\n", lines) : DescribeHour(bm, hoveredHour, showTime, showEnemy);
        }
        else
        {
            infoText.text = hoveredHour > 0 ? DescribeHour(bm, hoveredHour, showTime, showEnemy) : "";   // 칸에 마우스를 올렸을 때만
        }
        bool say = open && !string.IsNullOrEmpty(infoText.text);   // 할 말이 없으면 뒤판도 감춘다
        if (infoBack.gameObject.activeSelf != say) infoBack.gameObject.SetActive(say);
    }

    /// <summary>
    /// 칸의 주사위 점. 색 = 주사위 종류(절단 빨강 · 천공 주황 · 충격 노랑 · 가드 파랑 · 회피 초록), 글자 = 종류 한 글자.
    /// 행동의 첫 칸은 조금 크게, 지나간 칸은 회색.
    /// </summary>
    private static void DrawDie(Image dot, Image ring, Color side, Text tag, DiceData die, bool spent, bool first)
    {
        dot.enabled = die != null;
        ring.gameObject.SetActive(die != null);
        tag.text = "";
        if (die == null) return;

        Color typeColor;
        ColorUtility.TryParseHtmlString(DiceInfo.ColorHex(die.diceDetail), out typeColor);
        dot.color = spent ? spentColor : typeColor;
        ring.color = spent ? spentColor : side;
        dot.rectTransform.sizeDelta = Vector2.one * (first ? 28f : 24f);
        ring.rectTransform.sizeDelta = dot.rectTransform.sizeDelta + Vector2.one * 8f;
        tag.text = DiceInfo.Glyph(die.diceDetail);
    }

    /// <summary>
    /// 칸 안의 패 자리 잡기 — 패가 칸 밖(옆 칸 · 테두리)으로 삐져나가지 않게 한다.
    ///   하나만 있으면 칸 가운데에 크게
    ///   둘 다 있으면 시계 중심 방향으로 나란히: 바깥쪽 = 나, 안쪽 = 적 (어느 시각에서도 같은 규칙)
    /// </summary>
    private static void LayoutTokens(Cell c)
    {
        bool hasE = c.enemyDot.enabled, hasP = c.playerDot.enabled;
        bool both = hasE && hasP;
        const float split = 13f;
        if (hasE) PlaceToken(c.enemyDot, c.enemyRing, c.enemyTag, both ? -c.dir * split : Vector2.zero, both ? 0.76f : 1.1f);
        if (hasP) PlaceToken(c.playerDot, c.playerRing, c.playerTag, both ? c.dir * split : Vector2.zero, both ? 0.76f : 1.1f);
    }

    private static void PlaceToken(Image dot, Image ring, Text tag, Vector2 pos, float scale)
    {
        Vector2 size = dot.rectTransform.sizeDelta * scale;   // DrawDie가 정한 크기 (행동의 첫 칸은 조금 크다)
        dot.rectTransform.sizeDelta = size;
        dot.rectTransform.anchoredPosition = pos;
        ring.rectTransform.sizeDelta = size + Vector2.one * 7f;   // 편 가름 테 2px + 틈 1.5px
        ring.rectTransform.anchoredPosition = pos;
        tag.fontSize = Mathf.RoundToInt(size.x * 0.58f);
    }

    /// <summary>멀티: 이 시각을 차지한 동료의 행동 (자리 순서로 첫 번째)</summary>
    private static TimedAction FindAlly(BattleManager bm, int hour)
    {
        foreach (BattleSeat seat in bm.Seats)
        {
            if (seat.local || !bm.IsAlly(seat)) continue;   // 대전의 상대는 동료가 아니다 (적 칸으로 그린다)
            TimedAction a = FindCovering(seat.actions, hour);
            if (a != null) return a;
        }
        return null;
    }

    private static TimedAction FindCovering(System.Collections.Generic.IReadOnlyList<TimedAction> list, int hour)
    {
        foreach (TimedAction a in list)
        {
            if (a.Covers(hour)) return a;
        }
        return null;
    }

    /// <summary>"골목 쥐 [물어뜯기] 타1~4" 처럼 그 칸의 주사위 하나를 설명</summary>
    private static string DescribeDie(TimedAction a, int hour, string hex)
    {
        DiceData die = a.DieAt(hour);
        string dieText = die != null
            ? $"<color={DiceInfo.ColorHex(die.diceDetail)}>{DiceInfo.Name(die.diceDetail)} {die.minRoll}~{die.maxRoll}</color>"
            : "-";
        string aim = a.owner.isPlayer && a.target != null ? $" <color={UITheme.HexGold}>→ [{a.target.slotNumber}] {a.target.unitName}</color>" : "";
        return $"<color={hex}>{a.owner.unitName} [{a.card.data.cardName} {hour - a.hour + 1}/{a.length}]</color> {dieText}{aim}";
    }

    private static string DescribeHour(BattleManager bm, int hour, bool showTime, bool showEnemy)
    {
        string s = !showTime ? $"<b>{hour}시</b>  " : BattleManager.IsNightHour(hour) ? $"<b>{hour}시</b> <color=#8fa8ff>밤</color>  " : $"<b>{hour}시</b> <color=#ffd98a>아침</color>  ";
        System.Collections.Generic.List<string> foes = new System.Collections.Generic.List<string>();
        foreach (TimedAction a in bm.EnemyActions)
        {
            if (showEnemy && a.Covers(hour) && a.owner.IsAlive) foes.Add(DescribeDie(a, hour, "#ff6b54"));
        }
        TimedAction mine = FindCovering(bm.PlayerActions, hour);
        System.Collections.Generic.List<string> allies = new System.Collections.Generic.List<string>();
        foreach (BattleSeat seat in bm.Seats)
        {
            if (seat.local || !bm.IsAlly(seat)) continue;   // 대전의 상대는 동료가 아니다 (적 칸으로 그린다)
            TimedAction a = FindCovering(seat.actions, hour);
            if (a != null) allies.Add(DescribeDie(a, hour, UITheme.HexGood));
        }
        if (allies.Count > 0 && mine == null)
            return s + (foes.Count > 0 ? string.Join("  /  ", foes) + $"\n<color={UITheme.HexGold}>↕ 동료</color>  " : "") + string.Join("  /  ", allies);

        if (foes.Count == 0 && mine == null) return s + $"<color={UITheme.HexMuted}>비어 있음</color>";
        // 이미 놓은 내 칸이 있으면: 예상 승률 한 줄로
        if (mine != null && mine.DieAt(hour) != null && bm.Phase == BattleManager.BattlePhase.PlayerTurn)
        {
            string line = ForecastLine(hour, bm.ForecastPlaced(mine, hour));
            if (line.Length > 0) return line.Replace($"<b>{hour}시</b>", s.TrimEnd());
        }
        s += string.Join("  /  ", foes);
        if (foes.Count > 0 && mine != null) s += $"\n<color={UITheme.HexGold}>↕ 맞물림</color>  ";
        if (mine != null) s += DescribeDie(mine, hour, "#66bfff");
        else if (foes.Count > 0) s += $"\n<color={UITheme.HexMuted}>내 칸 없음. 공격이면 그대로 맞는다</color>";
        return s;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (overlay != null) Destroy(overlay);
        if (bookCanvas != null) Destroy(bookCanvas.gameObject);
        foreach (RenderTexture rt in new[] { rtFull, rtHalf, rtSmall }) if (rt != null) rt.Release();
    }
}

/// <summary>시계판의 칸 하나 — 마우스 올림/클릭을 ClockDial에 전달한다.</summary>
public class ClockDialCell : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public ClockDial dial;
    public int hour;

    public void OnPointerEnter(PointerEventData eventData) { dial.OnCellEnter(hour); }
    public void OnPointerExit(PointerEventData eventData) { dial.OnCellExit(hour); }
    public void OnPointerClick(PointerEventData eventData) { dial.OnCellClick(hour); }
}

/// <summary>시계판 몸통 — 카드 뒤에 있을 때 누르면 화면 가운데로 꺼낸다.</summary>
public class ClockDialBody : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public ClockDial dial;

    public void OnPointerEnter(PointerEventData eventData) { dial.OnBodyEnter(); }
    public void OnPointerExit(PointerEventData eventData) { dial.OnBodyExit(); }
    public void OnPointerClick(PointerEventData eventData) { dial.OnBodyClick(); }
}

/// <summary>흐린 막 — 시계 바깥을 누르면 닫는다.</summary>
public class ClockDialOutside : MonoBehaviour, IPointerClickHandler
{
    public ClockDial dial;

    public void OnPointerClick(PointerEventData eventData) { dial.OnOutsideClick(); }
}
