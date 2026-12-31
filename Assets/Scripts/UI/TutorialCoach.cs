using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 튜토리얼 — 처음 하는 사람에게 규칙을 "그 일이 처음 일어나는 순간"에 하나씩 알려 준다.
///
/// 첫 전투는 "해 보기"로 배운다: 태엽판 누르기 → 적 누르기 → (시계판과 맞물림 설명) → 시계 진행 누르기.
///   해 보기 단계는 게임을 멈추지 않는다. 누를 곳에 황동 테두리가 깜빡이고, 위쪽 상자에 한 줄로 할 일만 알려 준다.
///   그 행동을 하면 저절로 다음 단계로 넘어간다 (이미 해 버렸으면 조용히 건너뛴다). [건너뛰기]로 넘길 수도 있다.
/// 그 뒤 장력 · 아침 · 밤 · 기억 삼키기 · 지도 같은 개념은 그 장면이 처음 나왔을 때 짧은 설명 상자로 알려 준다.
///   설명 상자가 떠 있는 동안은 게임이 멈추고(timeScale 0) 화면이 회색으로 덮인다 — [알겠어](또는 Enter · Space · F1)를 눌러야 이어진다.
/// 한 번 본 설명은 다시 뜨지 않는다 (PlayerPrefs). 상자의 [튜토리얼 끄기] 또는 멈춤 메뉴에서 끄고 켠다.
/// 앞 단계를 보기 전에는 뒤 단계가 뜨지 않는다 — 정말로 한 번에 하나씩.
///
/// GameManager가 Ensure로 만든다 (씬에 둘 필요 없음).
/// </summary>
public class TutorialCoach : MonoBehaviour
{
    private static TutorialCoach instance;

    private const string OffKey = "tut.off", SeenPrefix = "tut.seen.";

    /// <summary>튜토리얼을 켜 두었는가 (기본 켬)</summary>
    public static bool Enabled
    {
        get
        {
            if (Suppressed) return false;
            try { return PlayerPrefs.GetInt(OffKey, 0) == 0; } catch { return true; }
        }
        set
        {
            try { PlayerPrefs.SetInt(OffKey, value ? 0 : 1); PlayerPrefs.Save(); } catch { }
            if (!value && instance != null) instance.Hide();
        }
    }

    /// <summary>켜 두면 튜토리얼이 뜨지 않는다 (저장된 설정은 건드리지 않는다)</summary>
    public static bool Suppressed;

    /// <summary>본 설명을 모두 잊는다 (멈춤 메뉴의 "처음부터 다시 보기")</summary>
    public static void ResetProgress()
    {
        try
        {
            foreach (Step s in Steps) PlayerPrefs.DeleteKey(SeenPrefix + s.id);
            PlayerPrefs.SetInt(OffKey, 0);
            PlayerPrefs.Save();
        }
        catch { }
    }

    private class Step
    {
        public string id, title, body;
        public Func<bool> when;     // 이 장면이 지금 일어나고 있는가
        public bool ordered = true; // 앞 단계를 다 본 뒤에만 (false = 순서와 상관없이 그 장면에서)
        public Func<bool> done;     // 해 보기 단계: 이 행동을 했는가 (null = 읽고 넘기는 설명 상자)
        public Func<Rect?> target;  // 해 보기 단계: 눌러야 할 곳 (화면 좌표). null이면 테두리 없음
        public bool Guided { get { return done != null; } }
    }

    // ─────────────────────────── 단계 ───────────────────────────

    private static BattleManager Bm { get { return BattleManager.Instance; } }
    private static bool InBattle
    {
        get { return GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Battle && Bm != null && !VictoryScreen.IsOpen; }
    }
    private static bool PlayerTurn { get { return InBattle && Bm.Phase == BattleManager.BattlePhase.PlayerTurn && !Bm.IsBusy; } }

    private static readonly List<Step> Steps = new List<Step>
    {
        new Step
        {
            id = "hover", title = "태엽판 읽기",
            body = "손패의 태엽판에 <b>마우스를 올리면</b> 주사위와 효과, 용어 풀이가 옆에 뜬다.",
            when = () => PlayerTurn,
        },
        new Step
        {
            id = "pick", title = "태엽판 고르기",
            body = "손패에서 <b>테두리가 깜빡이는 태엽판</b>을 누른다.\n태엽판 한 장이 이번 라운드에 할 행동 하나다.",
            when = () => PlayerTurn,
            done = () => InBattle && (Bm.PendingCard != null || Bm.PlayerActions.Count > 0),
            target = () => HandCardRect(),
        },
        new Step
        {
            id = "target", title = "노릴 적 누르기",
            body = "이제 <b>노릴 적</b>을 누른다. 숫자 키도 된다.\n태엽판이 그 적이 움직이는 시각에 맞부딪히게 놓인다. 적에 마우스를 올리면 예상 승률이 보인다.",
            when = () => PlayerTurn && Bm.PendingCard != null && !Bm.PendingChoosesTime,
            done = () => InBattle && Bm.PlayerActions.Count > 0,
            target = () => EnemyRect(),
        },
        new Step
        {
            id = "dial", title = "시계판과 맞물림",
            body = "방금 놓은 태엽판이 <b>시계판</b>에 올라갔다. 적이 움직일 시각도 여기에 늘 보인다.\n" +
                   "같은 시각에 적의 칸이 있으면 <b>맞물림</b>: 서로 주사위를 굴려 높은 쪽만 효과를 낸다. 빨간 테두리는 적의 공격이다.",
            when = () => PlayerTurn && Bm.PlayerActions.Count > 0,
        },
        new Step
        {
            id = "advance", title = "시계 진행",
            body = "남은 기력 구슬로 태엽판을 더 놓거나, 다 놓았으면 <b>시계 진행 ▶</b>(Enter)을 누른다.\n" +
                   "기력은 라운드마다 다시 차고, 남긴 몫은 넘어가지 않는다.",
            when = () => PlayerTurn && Bm.PlayerActions.Count > 0,
            done = () => InBattle && Bm.Phase != BattleManager.BattlePhase.PlayerTurn,
            target = () => Bm.endTurnButton != null ? ScreenRect(Bm.endTurnButton.transform as RectTransform) : null,
        },
        new Step
        {
            id = "undo", title = "놓은 태엽판 거두기", ordered = false,
            body = "시계판의 내 칸을 누르면 그 태엽판이 손패로 돌아오고 기력도 돌려받는다.\n<b>자동 배치</b>(A)는 남은 태엽판을 알아서 놓는다.",
            when = () => PlayerTurn && Bm.PlayerActions.Count > 0,
        },
        new Step
        {
            id = "clash", title = "시각 고르기", ordered = false,
            body = "<b>정밀</b>(태엽판 등급의 하나) 이상은 시각을 직접 고른다. 적의 칸과 같은 시각을 누르면 맞물림,\n" +
                   "빈 시각을 누르면 막히지 않는 <b>일방 공격</b>이다. 적을 누르면 그 적의 칸에 맞춰 놓인다.",
            when = () => PlayerTurn && Bm.PendingChoosesTime,
            done = () => !PlayerTurn || Bm.PendingCard == null,
            target = () => DialRect(),
        },
        new Step
        {
            id = "tension", title = "장력",
            body = "적이 태엽판을 쓸 때마다 기력 위의 <b>장력 게이지</b>가 차오른다.\n" +
                   "한 칸을 채울 때마다 단계가 오르고, 장력이 필요한 태엽판을 낼 수 있다.",
            when = () => InBattle && Bm.TensionPoints > 0,
        },
        new Step
        {
            id = "victory", title = "기억 삼키기와 뒤틀림",
            body = "이긴 뒤엔 쓰러진 적의 태엽판(기억) <b>한 장</b>을 골라 덱에 삼킬 수 있다. 강하지만 <b>뒤틀림</b>이 붙는다. 싫으면 <b>건너뛰기</b>.\n" +
                   "같은 기억을 또 삼키면 뒤틀림이 깊어지고, 뒤틀린 태엽판은 가끔 뜻대로 움직이지 않는다.",
            when = () => VictoryScreen.IsOpen,
        },
        new Step
        {
            id = "route", title = "갈래길 지도",
            body = "큰 싸움 사이엔 지도를 걷는다. 꼭대기의 보스까지 길을 골라 오르자.\n" +
                   "<b>지면 거기서 끝이다.</b> 이어 할 저장도 사라진다.",
            when = () => RouteScreen.IsOpen && !LoadingScreen.IsOpen,
        },
        new Step
        {
            id = "nodes", title = "지도의 칸", ordered = false,
            body = "<b>전투</b>와 <b>강적</b>은 싸움(강적이 더 세고 보상이 좋다), <b>휴식</b>은 회복이나 덱 손질,\n" +
                   "<b>보물</b>은 챙길 것, <b>이벤트</b>는 고르는 대로 달라지는 일이다.",
            when = () => RouteScreen.IsOpen && !LoadingScreen.IsOpen,
        },
        new Step
        {
            id = "time", title = "아침과 밤", ordered = false,
            body = "<b>[아침]</b>이나 <b>[밤]</b>이 붙은 태엽판을 골랐다. 이제 시계판이 1~6시는 <b>아침</b>, 7~12시는 <b>밤</b>으로 나뉘어 보인다.\n" +
                   "맞는 시간대에 놓으면 위력이 오른다. 관련 부품도 있다.",
            when = () => PlayerTurn && ClockDial.UsesTime(Bm.PendingCard),
        },
        new Step
        {
            id = "endless", title = "무한 모드", ordered = false,
            body = "스토리 없이 지도와 보스를 끝없이 되풀이한다. <b>회차가 오를수록 적의 체력과 위력이 오른다.</b>\n" +
                   "꼭대기의 보스는 <b>???</b>. 싸워 보기 전엔 정체를 알 수 없다. 보스를 넘길 때마다 체력을 조금 회복한다.",
            when = () => GameManager.Instance != null && GameManager.Instance.IsEndless && RouteScreen.IsOpen && !LoadingScreen.IsOpen,
        },
    };

    // ─────────────────────────── 누를 곳 찾기 (화면 좌표) ───────────────────────────

    private static CardView[] cardCache;
    private static float cardCacheAt = -1f;

    /// <summary>지금 낼 수 있는 손패 카드 중 가장 왼쪽 것</summary>
    private static Rect? HandCardRect()
    {
        if (cardCache == null || Time.unscaledTime - cardCacheAt > 0.25f)
        {
            cardCache = UnityEngine.Object.FindObjectsByType<CardView>(FindObjectsSortMode.None);
            cardCacheAt = Time.unscaledTime;
        }
        Rect? best = null;
        foreach (CardView v in cardCache)
        {
            if (v == null || !v.isActiveAndEnabled || v.BoundCard == null || v.BoundCard.data == null) continue;
            CardData d = v.BoundCard.data;
            if (!Bm.CanAfford(d.cost) || !Bm.HasTensionFor(d) || d.instant) continue;
            Rect? r = ScreenRect(v.transform as RectTransform);
            if (r.HasValue && (!best.HasValue || r.Value.xMin < best.Value.xMin)) best = r;
        }
        return best;
    }

    /// <summary>지정한 적 (없으면 살아 있는 첫 적)</summary>
    private static Rect? EnemyRect()
    {
        Unit u = Bm.FocusTarget;
        if (u == null || !u.IsAlive)
            foreach (Unit e in Bm.Enemies) if (e != null && e.IsAlive) { u = e; break; }
        if (u == null) return null;
        Camera cam = Camera.main;
        if (cam == null) return null;

        Bounds b;
        Collider col = u.GetComponent<Collider>();
        Renderer ren = u.GetComponentInChildren<Renderer>();
        if (col != null && col.enabled) b = col.bounds;
        else if (ren != null) b = ren.bounds;
        else return null;

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i < 4 ? b.min.z : b.max.z);
            Vector3 p = cam.WorldToScreenPoint(c);
            if (p.z < 0f) return null;
            min = Vector2.Min(min, p); max = Vector2.Max(max, p);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static Rect? DialRect()
    {
        ClockDial dial = UnityEngine.Object.FindFirstObjectByType<ClockDial>();
        return dial != null ? ScreenRect(dial.transform as RectTransform) : null;
    }

    private static readonly Vector3[] corners = new Vector3[4];

    private static Rect? ScreenRect(RectTransform rt)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return null;
        Canvas canvas = rt.GetComponentInParent<Canvas>();
        if (canvas == null) return null;
        canvas = canvas.rootCanvas;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        rt.GetWorldCorners(corners);
        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 c = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
    }

    // ─────────────────────────── 화면 ───────────────────────────

    private GameObject root, box, shadeGo;
    private RectTransform rootRect, ring, arrow;
    private CanvasGroup ringGroup;
    private Text okLabel;
    private bool holding;          // 이 상자가 시간을 멈춰 두고 있는가
    private int closedFrame = -1;

    /// <summary>설명 상자가 떠 있는가 (닫은 그 프레임도 포함 — 알겠어를 누른 클릭이 뒤 화면까지 넘기지 않게)</summary>
    public static bool IsOpen
    {
        get { return instance != null && ((instance.showing != null && !instance.showing.Guided && instance.root.activeSelf) || Time.frameCount == instance.closedFrame); }
    }
    /// <summary>설명이든 해 보기든 무언가 가르치는 중인가 (그동안 기력을 다 써도 저절로 넘기지 않는다)</summary>
    public static bool IsTeaching { get { return instance != null && instance.showing != null; } }
    private Text titleText, bodyText, stepText;
    private Step showing;
    private float shownAt, cooldown;

    public static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("TutorialCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 640;   // 승리 화면(600) 위, 시작 화면(900) 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        instance = go.AddComponent<TutorialCoach>();
        instance.Build(go.transform);
    }

    private void Build(Transform canvas)
    {
        Vector2 top = new Vector2(0.5f, 1f);
        rootRect = UIBuilder.Rect("Coach", canvas);
        UIBuilder.Stretch(rootRect);
        root = rootRect.gameObject;

        // 회색 막: 설명 상자일 때만 — 게임 화면을 흐리게 덮고, 뒤를 누르지 못하게 막는다
        Image shade = UIBuilder.Panel("Shade", root.transform, new Color(0.16f, 0.16f, 0.18f, 0.62f), false);
        shade.sprite = null;
        UIBuilder.Stretch(shade.rectTransform);
        shade.raycastTarget = true;
        UIPop.Ensure(shade.gameObject, 1f, 0.16f);
        shadeGo = shade.gameObject;

        // 해 보기: 누를 곳을 감싸는 깜빡이는 황동 테두리 + 화살표 (클릭은 그대로 통과)
        ring = UIBuilder.Rect("Ring", root.transform);
        ring.anchorMin = ring.anchorMax = new Vector2(0.5f, 0.5f);
        ringGroup = ring.gameObject.AddComponent<CanvasGroup>();
        ringGroup.blocksRaycasts = false;
        ringGroup.interactable = false;
        RingSide(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 4f));
        RingSide(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f));
        RingSide(new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f));
        RingSide(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(4f, 0f));
        Text arrowText = UIBuilder.Label("Arrow", ring, "▼", 44, UITheme.Gold, TextAnchor.LowerCenter);
        arrowText.raycastTarget = false;
        arrow = arrowText.rectTransform;
        UIBuilder.Place(arrow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(80f, 56f));

        Image bg = UIBuilder.Panel("Box", root.transform, UITheme.Window);
        UIBuilder.Place(bg.rectTransform, top, top, top, new Vector2(0f, -88f), new Vector2(760f, 196f));
        UITheme.Elevate(bg, 0.7f);
        UIPop.Ensure(bg.gameObject, 0.95f, 0.14f);
        box = bg.gameObject;

        Image edge = UIBuilder.Panel("Edge", bg.transform, UITheme.Gold, false);
        edge.sprite = null;
        edge.raycastTarget = false;
        UIBuilder.Place(edge.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(4f, 0f));

        stepText = UIBuilder.Label("Step", bg.transform, "", 18, UITheme.TextMuted, TextAnchor.UpperRight);
        UIPrefs.BindText(stepText, 18);
        UIBuilder.Place(stepText.rectTransform, Vector2.one, Vector2.one, Vector2.one, new Vector2(-20f, -16f), new Vector2(200f, 24f));

        titleText = UIBuilder.Label("Title", bg.transform, "", 26, UITheme.Brass, TextAnchor.UpperLeft);
        titleText.fontStyle = FontStyle.Bold;
        UIBuilder.Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(28f, -16f), new Vector2(-252f, 36f));
        UIPrefs.BindText(titleText, 26);

        bodyText = UIBuilder.Label("Body", bg.transform, "", 20, UITheme.TextMain, TextAnchor.UpperLeft);
        bodyText.supportRichText = true;
        bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyText.verticalOverflow = VerticalWrapMode.Overflow;
        bodyText.lineSpacing = 1.1f;
        UIBuilder.Place(bodyText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(28f, -56f), new Vector2(-52f, 92f));
        UIPrefs.BindText(bodyText, 20);

        Button ok = UIBuilder.Button("Ok", bg.transform, "알겠어", UITheme.BrassFill, 20);
        UITheme.StyleButton(ok, true, 20);
        okLabel = ok.GetComponentInChildren<Text>();
        UIPrefs.BindText(okLabel, 20);
        UIBuilder.Place((RectTransform)ok.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 16f), new Vector2(152f, 40f));
        // 뜨자마자 누른 클릭 · Enter는 읽지도 않고 넘기므로 받지 않는다
        ok.onClick.AddListener(() => { if (Time.unscaledTime - shownAt > 0.6f) Dismiss(); });

        Button off = UIBuilder.Button("Off", bg.transform, "튜토리얼 끄기", UITheme.InkSolid, 18);
        UITheme.StyleButton(off, false, 18);
        UIBuilder.Place((RectTransform)off.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-180f, 16f), new Vector2(168f, 40f));
        off.onClick.AddListener(() => Enabled = false);

        root.SetActive(false);
    }

    private void RingSide(Vector2 min, Vector2 max, Vector2 pivot, Vector2 size)
    {
        Image side = UIBuilder.Panel("Side", ring, UITheme.Gold, false);
        side.sprite = null;
        side.raycastTarget = false;
        UIBuilder.Place(side.rectTransform, min, max, pivot, Vector2.zero, size);
    }

    /// <summary>해 보기 테두리를 누를 곳에 맞춘다 (못 찾으면 숨김)</summary>
    private void PlaceRing(Rect? screen)
    {
        if (!screen.HasValue) { ring.gameObject.SetActive(false); return; }
        Vector2 a, b;
        Rect r = screen.Value;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, r.min, null, out a);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, r.max, null, out b);
        const float pad = 10f, edge = 6f;
        // 화면 밖으로 나간 부분은 잘라 낸다 (부채꼴 손패의 아래쪽 등) — 테두리 네 변이 늘 보이게
        Rect area = rootRect.rect;
        float inset = edge + pad;
        Vector2 lo = new Vector2(Mathf.Max(Mathf.Min(a.x, b.x), area.xMin + inset), Mathf.Max(Mathf.Min(a.y, b.y), area.yMin + inset));
        Vector2 hi = new Vector2(Mathf.Min(Mathf.Max(a.x, b.x), area.xMax - inset), Mathf.Min(Mathf.Max(a.y, b.y), area.yMax - inset));
        a = lo; b = Vector2.Max(lo, hi);
        ring.gameObject.SetActive(true);
        ring.anchoredPosition = (a + b) * 0.5f;
        ring.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x) + pad * 2f, Mathf.Abs(b.y - a.y) + pad * 2f);
        float t = Time.unscaledTime;
        ringGroup.alpha = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(t * 6f));
        arrow.anchoredPosition = new Vector2(0f, 8f + 8f * Mathf.Abs(Mathf.Sin(t * 4f)));
    }

    private void Hide()
    {
        showing = null;
        if (root != null) root.SetActive(false);
        Release();
    }

    /// <summary>멈춰 둔 시간을 돌려준다 (멈춤 메뉴가 열려 있으면 그쪽이 계속 멈춰 둔다)</summary>
    private void Release()
    {
        if (!holding) return;
        holding = false;
        GameTime.Pause(this, false);
    }

    private void Hold()
    {
        if (MultiSession.Active) return;   // 멀티: 혼자 시간을 멈출 수 없다 (설명 상자만 띄운다)
        holding = true;
        GameTime.Pause(this, true);
    }

    private void Dismiss()
    {
        if (showing != null) MarkSeen(showing);
        closedFrame = Time.frameCount;
        Hide();
        cooldown = 0.6f;   // 다음 설명이 곧바로 겹쳐 뜨지 않게 숨 돌릴 틈
        Sfx.Play(SfxId.Tock);
    }

    private static bool Seen(Step s)
    {
        try { return PlayerPrefs.GetInt(SeenPrefix + s.id, 0) == 1; } catch { return true; }
    }
    private static void MarkSeen(Step s)
    {
        try { PlayerPrefs.SetInt(SeenPrefix + s.id, 1); PlayerPrefs.Save(); } catch { }
    }

    /// <summary>다른 창이 덮고 있을 때는 설명을 띄우지 않는다</summary>
    private static bool Blocked
    {
        get
        {
            return TitleScreen.IsOpen || LoadingScreen.IsOpen || PauseMenu.IsOpen || DeckViewer.IsOpen ||
                   (GameManager.Instance != null && GameManager.Instance.dialogueManager != null && GameManager.Instance.dialogueManager.IsPlaying);
        }
    }

    void Update()
    {
        if (!Enabled || Blocked)
        {
            if (root.activeSelf) root.SetActive(false);   // 잠깐 가린다 (본 것으로 치지 않는다)
            Release();
            return;
        }

        if (showing != null && showing.Guided)
        {
            if (SafeDone(showing)) { Complete(); return; }
            if (!SafeWhen(showing)) { Hide(); return; }   // 장면이 지나갔다 (취소 등) — 다음에 다시
            if (!root.activeSelf) root.SetActive(true);
            Rect? target = null;
            try { target = showing.target != null ? showing.target() : null; } catch { }
            PlaceRing(target);
            if (Time.unscaledTime - shownAt > 0.6f && Input.GetKeyDown(KeyCode.F1)) Dismiss();
            return;
        }

        if (showing != null)
        {
            if (!root.activeSelf) root.SetActive(true);
            Hold();
            // 키보드로도 넘긴다 (게임이 멈춰 있으니 Enter · Space가 뒤로 새지 않는다)
            if (Time.unscaledTime - shownAt > 0.6f &&
                (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)))
                Dismiss();
            // 선택된 버튼이 있으면 Space · Enter가 그 버튼을 눌러 버린다 (위의 0.6초 보호를 건너뛴다)
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null) es.SetSelectedGameObject(null);
            return;
        }

        if (cooldown > 0f) { cooldown -= Time.unscaledDeltaTime; return; }

        bool earlierUnseen = false;
        for (int i = 0; i < Steps.Count; i++)
        {
            Step s = Steps[i];
            bool seen = Seen(s);
            bool turn = !s.ordered || !earlierUnseen;
            // 해 보기 단계를 알려 주기 전에 이미 해 버렸다 → 조용히 넘긴다
            if (!seen && turn && s.ordered && s.Guided && SafeDone(s)) { MarkSeen(s); continue; }
            if (!seen && turn && SafeWhen(s)) { Show(s, i); return; }
            if (!seen && s.ordered) earlierUnseen = true;
        }
    }

    private static bool SafeWhen(Step s)
    {
        try { return s.when(); } catch { return false; }
    }

    private static bool SafeDone(Step s)
    {
        try { return s.done(); } catch { return false; }
    }

    /// <summary>해 보기 단계를 해냈다</summary>
    private void Complete()
    {
        MarkSeen(showing);
        Hide();
        cooldown = 0.35f;
        Sfx.Play(SfxId.Tock);
    }

    private void Show(Step s, int index)
    {
        showing = s;
        shownAt = Time.unscaledTime;
        titleText.text = s.title;
        bodyText.text = s.body;
        int total = Steps.FindAll(x => x.ordered).Count;
        string kind = s.Guided ? "해 보기" : (s.ordered ? "배우기" : "알아 두기");
        stepText.text = s.ordered ? $"{kind} {Steps.FindAll(x => x.ordered).IndexOf(s) + 1} / {total}   F1 넘기기" : $"{kind}   F1 넘기기";
        shadeGo.SetActive(!s.Guided);
        // 글자를 키워도 본문이 버튼을 덮지 않게 높이는 글에 맞춘다
        float bodyH = Mathf.Max(64f, bodyText.preferredHeight);
        bodyText.rectTransform.sizeDelta = new Vector2(-52f, bodyH);
        ((RectTransform)box.transform).sizeDelta = new Vector2(760f, 56f + bodyH + 68f);
        if (okLabel != null) okLabel.text = s.Guided ? "건너뛰기" : "알겠어";
        ring.gameObject.SetActive(false);
        root.SetActive(true);
        if (!s.Guided) Hold();
        Sfx.Play(SfxId.Tock);
    }

    void OnDestroy()
    {
        if (instance == this) { Release(); instance = null; }
    }
}
