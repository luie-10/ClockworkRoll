using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 캐릭터(플레이어/적)에 마우스를 올리면 마우스 옆에 뜨는 정보창.
///
///   골목 쥐                  HP 24/30
///   ─ 내성 (받는 피해) ─
///   절단  x1.0 보통
///   천공  x1.5 허점
///   충격  x2.0 균열
///   ─ 시계판 위의 행동 ─
///   3~4시  물어뜯기  (기력 1)
///     절단 1~4  [적중시] 다음 턴 녹 1
///     충격 1~4
///
/// 직접 붙일 필요 없음 — Unit의 OnMouseEnter/Exit가 Show/Hide를 부르면 전용 Canvas를 알아서 만든다.
/// 전투 중에만 뜬다 (스토리 중에는 숨김).
/// </summary>
public class UnitTooltip : MonoBehaviour
{
    private static UnitTooltip instance;

    private RectTransform canvasRect, panel;
    private Text text;
    private Unit current;
    private string lastText;

    public static void Show(Unit unit)
    {
        if (unit == null) return;
        if (instance == null) instance = Create();
        instance.current = unit;
        instance.lastText = null;
    }

    public static void Hide(Unit unit)
    {
        if (instance != null && instance.current == unit) instance.current = null;
    }

    private static UnitTooltip Create()
    {
        GameObject go = new GameObject("UnitTooltipCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;   // 다른 UI보다 위
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        UnitTooltip tip = go.AddComponent<UnitTooltip>();
        tip.canvasRect = (RectTransform)go.transform;

        // 내용 크기에 맞춰 늘어나는 패널
        Image bg = UIBuilder.Panel("Tooltip", go.transform, UITheme.Window);
        bg.raycastTarget = false;
        tip.panel = bg.rectTransform;
        tip.panel.pivot = new Vector2(0f, 1f);
        tip.panel.anchorMin = tip.panel.anchorMax = Vector2.zero;

        VerticalLayoutGroup layout = bg.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 12, 12);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        ContentSizeFitter fitter = bg.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        tip.text = UIBuilder.Label("Text", bg.transform, "", 22, UITheme.TextMain, TextAnchor.UpperLeft);
        tip.text.horizontalOverflow = HorizontalWrapMode.Overflow;   // 줄바꿈 없이 가장 긴 줄에 맞춰 폭 결정
        tip.text.lineSpacing = 1.1f;

        UITheme.Elevate(bg, 0.7f);
        UIPop.Ensure(bg.gameObject, 0.96f, 0.1f);
        bg.gameObject.SetActive(false);
        return tip;
    }

    void LateUpdate()
    {
        bool inBattle = GameManager.Instance == null || GameManager.Instance.State == GameManager.GameState.Battle;
        // 시계가 도는 동안(전투 진행 중)에는 띄우지 않는다 — 맞물림 연출을 가려 화면이 어지러워진다
        bool clockRunning = BattleManager.Instance != null && BattleManager.Instance.Phase == BattleManager.BattlePhase.EnemyTurn;
        bool show = current != null && current.gameObject.activeInHierarchy && inBattle && !clockRunning;
        if (panel.gameObject.activeSelf != show) panel.gameObject.SetActive(show);
        if (!show) return;

        string content = BuildText(current);
        if (content != lastText)
        {
            text.text = content;
            lastText = content;
        }

        // 마우스 오른쪽 아래에 띄우되, 화면 밖으로 나가면 반대쪽으로
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Input.mousePosition, null, out Vector2 local);
        Vector2 canvasSize = canvasRect.rect.size;
        Vector2 pos = local + canvasSize * 0.5f + new Vector2(22f, -22f);   // 왼쪽 아래(0,0) 기준 좌표로
        Vector2 size = panel.rect.size;

        if (pos.x + size.x > canvasSize.x - 8f) pos.x = local.x + canvasSize.x * 0.5f - size.x - 22f;
        if (pos.y - size.y < 8f) pos.y = size.y + 8f;
        pos.x = Mathf.Max(8f, pos.x);
        pos.y = Mathf.Min(canvasSize.y - 8f, pos.y);

        panel.anchoredPosition = pos;
    }

    private static string BuildText(Unit u)
    {
        string nameColor = u.isPlayer ? "#8cd9ff" : "#ff9e73";
        string kind = !string.IsNullOrEmpty(u.kindName) && u.kindName != u.unitName ? $" <color={UITheme.HexMuted}>{u.kindName}</color>" : "";
        string s = $"<size=26><b><color={nameColor}>{u.unitName}</color></b></size>{kind}    HP {u.Hp}/{u.MaxHp}";
        string status = DiceInfo.StatusLine(u);
        if (status.Length > 0)
        {
            s += "\n" + status + $"  <color={UITheme.HexDim}>(괄호 = 다음 턴)</color>";
            // 걸린 상태이상마다 무슨 뜻인지 한 줄 (녹 → 최댓값이 깎이고 굴릴 때마다 벗겨진다 …)
            foreach (DiceInfo.StatusEntry e in DiceInfo.StatusEntries(u))
            {
                string why = DiceInfo.StatusExplain(e);
                if (why.Length > 0) s += $"\n  <color={e.hex}>{e.name}</color> <size=18><color={UITheme.HexMuted}>{why}</color></size>";
            }
        }

        // 적 유형: 행동 유형 + 특성
        if (!u.isPlayer)
        {
            if (u.behavior != EnemyBehavior.Random)
                s += $"\n<color={UITheme.HexTension}>{EnemyTypeInfo.Name(u.behavior)}</color>  <color={UITheme.HexMuted}>{EnemyTypeInfo.Describe(u.behavior)}</color>";
            foreach (EnemyTraitEntry t in u.AllTraits())
                s += $"\n<color={UITheme.HexGold}>{EnemyTypeInfo.Name(t.trait)}</color>  <color={UITheme.HexMuted}>{EnemyTypeInfo.Describe(t.trait, t.amount)}</color>";

            // 맞물림 예측: 태엽판을 고른 채 적에 마우스를 올리면, 누를 때 놓일 시각과 칸마다의 예상 승률
            BattleManager bm = BattleManager.Instance;
            if (bm != null && bm.PendingCard != null && bm.Phase == BattleManager.BattlePhase.PlayerTurn)
            {
                int h0 = bm.PreviewHourAgainst(u);
                if (h0 > 0)
                {
                    s += $"\n\n<color={UITheme.HexKi}><b>누르면 [{bm.PendingCard.cardName}]을(를) {h0}시부터 놓는다</b></color>";
                    int len = TimedAction.LengthOf(bm.PendingCard);
                    for (int h = h0; h < h0 + len && h <= BattleManager.ClockHours; h++)
                    {
                        string line = ClockDial.ForecastLine(h, bm.ForecastHour(bm.PendingCard, h0, h, u));
                        if (line.Length > 0) s += "\n" + line;
                    }
                }
            }
        }

        s += ResistSummary(u);

        List<TimedAction> actions = BattleManager.Instance != null ? BattleManager.Instance.GetActionsOf(u) : new List<TimedAction>();
        if (actions.Count > 0)
        {
            s += $"\n<color={UITheme.HexBrass}><b>이번 라운드 행동</b></color>";
            BattleManager bm = BattleManager.Instance;
            // 적의 시각은 정밀 이상 태엽판을 골랐을 때 · 시계가 도는 동안에만 (평소엔 무엇을 쓸지만)
            const bool showHour = true;   // 적의 시간표는 언제나 보인다
            HashSet<CardData> shown = new HashSet<CardData>();
            foreach (TimedAction a in actions)
            {
                string done = a.resolved ? $"  <color={UITheme.HexDim}>(끝남)</color>" : "";
                s += $"\n<color={UITheme.HexGold}>{(showHour ? a.HourLabel() : "▶")}</color>  {a.card.data.cardName}  <color={UITheme.HexKi}>(기력 {a.card.data.cost})</color>{done}";
                if (a.resolved || !shown.Add(a.card.data)) continue;
                string detail = DiceInfo.Detail(a.card.data);
                if (detail.Length > 0) s += "\n" + detail;
            }
            string keywords = "";
            foreach (CardData c in shown)
            {
                string k = DiceInfo.Keywords(c);
                if (k.Length > 0 && !keywords.Contains(k)) keywords += (keywords.Length > 0 ? "\n" : "") + k;
            }
            if (keywords.Length > 0) s += "\n<size=18>" + keywords + "</size>";
        }
        else if (u.isPlayer)
        {
            s += $"\n<color={UITheme.HexDim}>시계판에 올린 행동 없음 — 태엽판을 고르고 시계판의 시각을 클릭</color>";
        }
        return s;
    }

    /// <summary>
    /// 받는 피해 한 줄 — 보통(x1.0)은 빼고 허점 · 내성만 ("받는 피해  충격 x1.5 허점 · 천공 x0.5 내성").
    /// 셋 다 보통이면 그렇다고 한 줄. 정말 눈여겨볼 것만 남겨 허점이 묻히지 않게
    /// </summary>
    private static string ResistSummary(Unit u)
    {
        List<string> parts = new List<string>();
        foreach (DiceDetail type in new[] { DiceDetail.Slash, DiceDetail.Thrust, DiceDetail.Blunt })
        {
            Resistance r = u.resistance != null ? u.resistance.Get(type) : Resistance.Normal;
            if (r == Resistance.Normal) continue;
            parts.Add($"<color={DiceInfo.ColorHex(type)}>{DiceInfo.Name(type)}</color> " +
                      $"<color={ResistanceSet.ColorHex(r)}>x{ResistanceSet.Multiplier(r):0.0} {ResistanceSet.Label(r)}</color>");
        }
        string body = parts.Count > 0 ? string.Join($"<color={UITheme.HexDim}> · </color>", parts) : $"<color={UITheme.HexMuted}>절단 · 천공 · 충격 모두 보통</color>";
        return $"\n<color={UITheme.HexBrass}><b>받는 피해</b></color>  {body}";
    }
}
