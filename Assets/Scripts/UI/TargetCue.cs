using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// "노릴 적을 고르는 중" 표시. 시각을 고르지 않는 태엽판을 골랐을 때만 뜬다 (정밀 이상은 시계판이 앞으로 나온다).
///   · 살아 있는 적마다: 몸을 감싸는 모서리 네 개가 숨 쉬고, 이름표 위에 ▼와 지금 누르면 나올 승률
///   · 고른 태엽판에서 마우스까지 이어지는 점선 화살표. 적 위에 오면 밝아지고, 그 적의 모서리가 조여든다
/// 보여 주기만 한다: 누르는 것은 Unit과 숫자 키가 그대로 맡는다.
/// </summary>
public class TargetCue : MonoBehaviour
{
    private static TargetCue instance;

    private const int Dots = 14;
    private const float Arm = 28f, Thick = 4f;   // 모서리 한 변의 길이와 굵기

    private class Mark
    {
        public RectTransform root, pill, arrow;
        public Image[] arms;
        public Image pillBack;
        public Text odds, arrowText;
        public float near;   // 0 = 그냥 적, 1 = 마우스가 올라간 적
    }

    private Canvas canvas;
    private CanvasGroup group;
    private readonly List<Mark> marks = new List<Mark>();
    private readonly List<Image> dots = new List<Image>();
    private Text head;
    private float shown;

    // 승률은 고른 태엽판이나 시간표가 바뀔 때만 다시 센다
    private CardData oddsCard;
    private int oddsVersion = -1;
    private List<Unit> foes = new List<Unit>();

    public static void Ensure()
    {
        if (instance != null || !Application.isPlaying) return;
        GameObject go = new GameObject("TargetCueCanvas");
        instance = go.AddComponent<TargetCue>();
        instance.Build();
    }

    void OnDestroy() { if (instance == this) instance = null; }

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;   // 전투 UI(50) 위, 시계판 막(110) 아래
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;
        group.alpha = 0f;

        for (int i = 0; i < Dots; i++)
        {
            Image dot = NewImage("Dot", transform, ProceduralSprites.Circle());
            dot.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(8f, 14f, i / (Dots - 1f));
            dots.Add(dot);
        }
        head = NewArrow("Head", transform, 40);
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        RectTransform rt = UIBuilder.Rect(name, parent);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private static Text NewArrow(string name, Transform parent, int size)
    {
        Text t = UIBuilder.Label(name, parent, "▼", size, UITheme.BrassBright, TextAnchor.MiddleCenter);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = Vector2.zero;
        t.rectTransform.sizeDelta = new Vector2(size + 12f, size + 12f);
        t.raycastTarget = false;
        return t;
    }

    private Mark NewMark()
    {
        Mark m = new Mark { root = UIBuilder.Rect("Mark", transform), arms = new Image[8] };
        m.root.anchorMin = m.root.anchorMax = Vector2.zero;
        for (int i = 0; i < 8; i++)
        {
            Image arm = NewImage("Arm", m.root, null);
            Vector2 corner = new Vector2((i / 2) % 2, i / 4);   // 왼아래, 오른아래, 왼위, 오른위
            RectTransform rt = arm.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = i % 2 == 0 ? new Vector2(Arm, Thick) : new Vector2(Thick, Arm);
            m.arms[i] = arm;
        }

        m.arrowText = NewArrow("Arrow", transform, 34);
        m.arrow = m.arrowText.rectTransform;
        m.pillBack = UIBuilder.Panel("Odds", transform, UITheme.Window);
        m.pillBack.raycastTarget = false;
        m.pill = m.pillBack.rectTransform;
        m.pill.anchorMin = m.pill.anchorMax = Vector2.zero;
        m.odds = UIBuilder.Label("Text", m.pill, "", 22, UITheme.TextMain, TextAnchor.MiddleCenter);
        m.odds.raycastTarget = false;
        m.odds.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIPrefs.BindText(m.odds, 22);
        UIBuilder.Stretch(m.odds.rectTransform);
        return m;
    }

    void LateUpdate()
    {
        BattleManager bm = BattleManager.Instance;
        CardData card = bm != null ? bm.PendingCard : null;
        bool want = card != null && !bm.PendingChoosesTime && bm.Phase == BattleManager.BattlePhase.PlayerTurn && !bm.IsBusy
            && !ClockDial.IsOpen && !PauseMenu.IsOpen && !DeckViewer.IsOpen && !ConfirmBox.IsOpen;
        shown = Mathf.MoveTowards(shown, want ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);
        group.alpha = shown;
        if (canvas.enabled != shown > 0f) canvas.enabled = shown > 0f;
        if (!want) { oddsCard = null; return; }

        if (oddsCard != card || oddsVersion != bm.TimelineVersion) Recount(bm, card);

        Camera cam = Camera.main;
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        Unit hovered = overUI ? null : UnitTooltip.Current;
        bool aimed = false;
        for (int i = 0; i < marks.Count; i++)
        {
            Unit foe = i < foes.Count ? foes[i] : null;
            Rect body = default;
            bool on = foe != null && foe.IsAlive && cam != null && TryGetBodyRect(cam, foe, out body);
            if (on) aimed |= foe == hovered;
            Place(marks[i], on, foe, body, foe == hovered, cam);
        }
        DrawArrow(bm.PendingView, aimed, Input.mousePosition);
    }

    private void Recount(BattleManager bm, CardData card)
    {
        oddsCard = card;
        oddsVersion = bm.TimelineVersion;
        foes = bm.LivingFoes();
        while (marks.Count < foes.Count) marks.Add(NewMark());
        for (int i = 0; i < foes.Count; i++) marks[i].odds.text = OddsText(bm, card, foes[i]);
    }

    /// <summary>이 적을 누르면 어떻게 되는가: "승률 62%", 여러 칸이면 "승률 62%, 40%", 맞서는 칸이 없으면 "일방 공격"</summary>
    private static string OddsText(BattleManager bm, CardData card, Unit foe)
    {
        int start = bm.PreviewHourAgainst(foe);
        if (start < 0) return $"<color={UITheme.HexMuted}>놓을 자리 없음</color>";
        string list = "", word = null;
        bool free = false;
        int length = TimedAction.LengthOf(card);
        for (int h = start; h < start + length && h <= BattleManager.ClockHours; h++)
        {
            BattleManager.HourForecast f = bm.ForecastHour(card, start, h, foe);
            if (f.mine == null) continue;
            if (!f.Clash) { free |= f.theirs == null && f.mine.diceType == DiceType.Attack; continue; }
            string mine = f.mine.diceType != DiceType.Defense ? "승률" : f.mine.diceDetail == DiceDetail.Evade ? "피할 확률" : "막을 확률";
            word = word == null || word == mine ? mine : "승률";
            list += (list.Length > 0 ? ", " : "") + $"<color={ClockDial.OddsHex(f.win)}>{Mathf.RoundToInt(f.win * 100f)}%</color>";
        }
        if (list.Length > 0) return $"{word} <b>{list}</b>";
        return free ? $"<color={UITheme.HexGood}>일방 공격</color>" : $"<color={UITheme.HexMuted}>맞물림 없음</color>";
    }

    private void Place(Mark m, bool on, Unit foe, Rect body, bool hovered, Camera cam)
    {
        if (m.root.gameObject.activeSelf != on)
        {
            m.root.gameObject.SetActive(on);
            m.arrow.gameObject.SetActive(on);
            m.pill.gameObject.SetActive(on);
        }
        if (!on) return;

        float k = 1f / canvas.scaleFactor;
        m.near = Mathf.MoveTowards(m.near, hovered ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
        float breathe = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);

        // 모서리: 평소엔 바깥에서 숨 쉬고, 마우스가 올라오면 몸에 붙어 멈춘다
        float gap = Mathf.Lerp(8f + 8f * breathe, 0f, m.near);
        m.root.sizeDelta = body.size * k + Vector2.one * gap * 2f;
        m.root.anchoredPosition = body.center * k;
        Color line = Color.Lerp(UITheme.Alpha(UITheme.Gold, 0.65f + 0.35f * breathe), UITheme.BrassBright, m.near);
        for (int i = 0; i < 8; i++)
        {
            m.arms[i].color = line;
            float thick = Mathf.Lerp(Thick, Thick + 2f, m.near);
            m.arms[i].rectTransform.sizeDelta = i % 2 == 0 ? new Vector2(Arm, thick) : new Vector2(thick, Arm);
        }

        // 이름표 바로 위: ▼, 그 위에 승률
        Vector2 top = new Vector2(body.center.x, body.yMax);
        if (UnitStatusLabel.TryGetTop(foe, out Vector3 world))
        {
            Vector3 p = cam.WorldToScreenPoint(world);
            if (p.z > 0f) top = p;
        }
        top *= k;
        Vector2 pill = new Vector2(m.odds.preferredWidth + 32f, m.odds.preferredHeight + 12f);
        float ceiling = canvas.pixelRect.height * k - pill.y - 8f;
        float bob = Mathf.Lerp(6f * breathe, 0f, m.near);
        float y = Mathf.Min(top.y + 20f + bob, ceiling - 16f);
        m.arrow.anchoredPosition = new Vector2(top.x, y);
        m.arrowText.color = line;
        m.pill.sizeDelta = pill;
        m.pill.anchoredPosition = new Vector2(top.x, y + 20f + pill.y * 0.5f);
    }

    /// <summary>누를 수 있는 몸이 화면에서 차지하는 자리 (픽셀)</summary>
    private static bool TryGetBodyRect(Camera cam, Unit u, out Rect rect)
    {
        rect = default;
        Bounds b;
        Collider col = u.GetComponent<Collider>();
        if (col != null && col.enabled) b = col.bounds;
        else if (u.bodyRenderer != null) b = u.bodyRenderer.bounds;
        else return false;

        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = cam.WorldToScreenPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
            if (p.z <= 0f) return false;
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    private static readonly Vector3[] corners = new Vector3[4];

    /// <summary>고른 태엽판 위쪽에서 마우스까지 위로 휘는 점선</summary>
    private void DrawArrow(CardView view, bool aimed, Vector2 pointer)
    {
        float k = 1f / canvas.scaleFactor;
        Vector2 to = pointer * k, from = to;
        if (view != null)
        {
            ((RectTransform)view.transform).GetWorldCorners(corners);
            from = (Vector2)(corners[1] + corners[2]) * 0.5f * k;
        }
        float far = Mathf.Clamp01((to.y - from.y - 40f) / 80f);   // 마우스가 아직 손패에 있으면 감춘다
        Color c = aimed ? UITheme.BrassBright : UITheme.TextMuted;
        c.a = far;
        Vector2 bend = new Vector2(Mathf.Lerp(from.x, to.x, 0.15f), Mathf.Lerp(from.y, to.y, 0.85f));
        for (int i = 0; i < Dots; i++)
        {
            float t = i / (float)Dots;
            dots[i].rectTransform.anchoredPosition = Bezier(from, bend, to, t);
            dots[i].color = UITheme.Alpha(c, c.a * Mathf.Lerp(0.35f, 1f, t));
        }
        Vector2 dir = to - Bezier(from, bend, to, 0.9f);
        head.rectTransform.anchoredPosition = to;
        head.rectTransform.localEulerAngles = new Vector3(0f, 0f, Vector2.SignedAngle(Vector2.down, dir));
        head.color = c;
    }

    private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        return (1f - t) * (1f - t) * a + 2f * (1f - t) * t * b + t * t * c;
    }
}
