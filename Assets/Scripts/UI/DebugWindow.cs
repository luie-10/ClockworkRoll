#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// 왼쪽 위 디버그 창 (에디터 / 개발 빌드 전용, F1로 열고 닫기).
///   - 유닛: 체력 확인 + 즉사 버튼 (플레이어 사망 → 패배, 적 전부 처치 → 승리 테스트)
///   - 상태이상 걸기: 대상 · 수치 · 다음 턴을 고르고 아이콘 버튼으로 녹 · 과열 · 탄력 · 견고 · 풀림 · 균열 · 정지 · 철갑을 바로 건다
///   - 카드: 보유 덱 / 손패 / 뽑을 더미 / 버린 더미를 전부 나열
///   - 시연: 무한 모드 보스 정체 보기 · 모든 챕터의 전투를 지도에서 바로 불러오기 · 배경 고르기 · 보스로 건너뛰기 · 체력 채우기
/// 직접 붙일 필요 없음 — 게임 시작 시 알아서 생긴다.
/// </summary>
public class DebugWindow : MonoBehaviour
{
    private const int WindowId = 0x0DEB;

    private static DebugWindow instance;

    private bool visible = true;

    /// <summary>디버그 창이 켜져 있는가 (F1) — 사전의 [이 적과 싸우기] 같은 디버그 전용 버튼이 이걸 본다</summary>
    public static bool Visible { get { return instance != null && instance.visible; } }
    private bool showDetail;   // 카드마다 주사위 요약까지 보기
    private Rect windowRect = new Rect(10f, 10f, 400f, 640f);
    private const float ExpandedHeight = 640f, CollapsedHeight = 22f;
    private bool collapsed;          // 접으면 제목줄만 남아 게임 버튼을 가리지 않는다
    private bool? wasInBattle;       // 전투에 들어가면 펼치고, 나오면 접는다 (그 사이엔 손으로 바꿀 수 있음)
    private bool demoFold = true;
    private int backdropPick = -1;   // -1 = 무대 기본 배경
    private Vector2 scroll;
    private readonly bool[] foldout = { true, true, false, false };   // 보유 덱 / 손패 / 뽑을 더미 / 버린 더미

    private GUIStyle labelStyle, headerStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        GameObject go = new GameObject("DebugWindow");
        DontDestroyOnLoad(go);   // 재시작(씬 다시 불러오기) 후에도 유지
        instance = go.AddComponent<DebugWindow>();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) visible = !visible;
    }

    void OnGUI()
    {
        if (!visible || ClockDial.IsRunning) return;   // 시계가 도는 동안엔 시계판이 이 자리에 온다

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 13, wordWrap = true };
            headerStyle = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 14, fontStyle = FontStyle.Bold };
        }

        bool inBattle = GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Battle;
        if (wasInBattle != inBattle)
        {
            wasInBattle = inBattle;
            collapsed = !inBattle;
        }

        windowRect.height = collapsed ? CollapsedHeight : ExpandedHeight;
        windowRect = GUI.Window(WindowId, windowRect, DrawWindow, collapsed ? "" : "디버그 (F1)");   // 접힌 창은 제목을 안에서 직접 그린다 (낮은 창에선 기본 제목이 잘림)
    }

    private void DrawWindow(int id)
    {
        if (GUI.Button(new Rect(windowRect.width - 24f, 2f, 20f, 16f), collapsed ? "+" : "–"))
            collapsed = !collapsed;

        if (collapsed)
        {
            GUI.Label(new Rect(8f, 1f, windowRect.width - 40f, 20f), "디버그 (F1) · 펼치기 →");
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
            return;
        }

        scroll = GUILayout.BeginScrollView(scroll);

        DrawDemo();
        GUILayout.Space(8f);
        DrawUnits();
        GUILayout.Space(8f);
        DrawItems();
        GUILayout.Space(8f);
        DrawCards();

        GUILayout.EndScrollView();
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));   // 제목줄을 잡고 옮기기
    }

    // ─────────────────────────── 부품 받기 ───────────────────────────

    private bool itemFold;

    /// <summary>부품을 골라 바로 받는다 (얻는 순간 효과 적용). 전투 중에 받으면 "전투 시작 때" 효과는 다음 전투부터</summary>
    private void DrawItems()
    {
        GameManager gm = GameManager.Instance;
        int owned = gm != null ? gm.OwnedItems.Count : 0;
        itemFold = GUILayout.Toggle(itemFold, $"{(itemFold ? "▼" : "▶")} <b>부품 받기</b> (보유 {owned} / {RunItems.All.Count})", headerStyle);
        if (!itemFold || gm == null) return;

        GUILayout.Label("<color=#aaaaaa>전투 중에 받으면 '전투 시작 때' 효과는 다음 전투부터</color>", labelStyle);
        for (int i = 0; i < RunItems.All.Count; i++)
        {
            RunItem item = RunItems.All[i];
            if (i % 2 == 0) GUILayout.BeginHorizontal();
            bool has = gm.OwnedItems.Contains(item);
            GUI.enabled = !has;
            GUIContent content = new GUIContent((has ? "✔ " : "") + item.name, item.description.Replace("\n", " "));
            if (GUILayout.Button(content, GUILayout.Width(180f))) gm.GainItem(item);
            GUI.enabled = true;
            if (i % 2 == 1 || i == RunItems.All.Count - 1) GUILayout.EndHorizontal();
        }
    }

    // ─────────────────────────── 시연 ───────────────────────────

    private void DrawDemo()
    {
        demoFold = GUILayout.Toggle(demoFold, $"{(demoFold ? "▼" : "▶")} <b>시연</b>", headerStyle);
        if (!demoFold) return;

        GameManager gm = GameManager.Instance;
        if (gm == null) { GUILayout.Label("게임 매니저 없음", labelStyle); return; }

        GameManager.DemoReveal = GUILayout.Toggle(GameManager.DemoReveal, " 무한 모드 보스 정체 보기 (다음 회차 지도부터 이름 표시)");
        if (gm.IsEndless)
        {
            BattleStageData boss = gm.PendingEndlessBoss;
            GUILayout.Label($"   {gm.EndlessLoop}회차 보스: <color=#ffd27a>{(boss != null ? boss.stageName : "-")}</color>", labelStyle);
            GUILayout.Label($"   제약: <color=#ff9e73>{gm.ConstraintSummary()}</color>", labelStyle);
        }

        Unit player = gm.playerUnit;
        if (player != null && player.IsAlive && GUILayout.Button($"플레이어 체력 가득 ({player.Hp}/{player.MaxHp})"))
            player.Heal(player.MaxHp);

        bool canJump = RouteScreen.CanDebugJump;
        if (!canJump)
        {
            GUILayout.Label("<color=#aaaaaa>전투 바로 가기는 지도에서 칸을 고를 때 쓸 수 있다 (무한 모드는 시작하자마자)</color>", labelStyle);
            return;
        }

        if (GUILayout.Button(gm.IsEndless ? "회차 보스로 바로 가기" : "챕터 전투로 바로 가기")) RouteScreen.DebugGoBoss();

        // 배경 고르기 (◀ ▶)
        Array kinds = Enum.GetValues(typeof(BackdropType));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("◀", GUILayout.Width(30f))) backdropPick = backdropPick <= -1 ? kinds.Length - 1 : backdropPick - 1;
        GUILayout.Label($"배경: {(backdropPick < 0 ? "무대 기본" : kinds.GetValue(backdropPick).ToString())}", labelStyle);
        if (GUILayout.Button("▶", GUILayout.Width(30f))) backdropPick = backdropPick >= kinds.Length - 1 ? -1 : backdropPick + 1;
        GUILayout.EndHorizontal();
        BackdropType? backdrop = backdropPick < 0 ? (BackdropType?)null : (BackdropType)kinds.GetValue(backdropPick);

        // 모든 챕터의 무대 (보스 · 강적 · 잡몹) — 누르면 지금 자리에서 바로 싸우고 지도로 돌아온다
        HashSet<BattleStageData> listed = new HashSet<BattleStageData>();
        for (int i = 0; i < gm.chapters.Count; i++)
        {
            ChapterData ch = gm.chapters[i];
            if (ch == null) continue;
            List<KeyValuePair<string, BattleStageData>> rows = new List<KeyValuePair<string, BattleStageData>>();
            if (ch.battle != null) rows.Add(new KeyValuePair<string, BattleStageData>("<color=#ffd27a>보스</color>", ch.battle));
            if (ch.routeElites != null) foreach (BattleStageData st in ch.routeElites) rows.Add(new KeyValuePair<string, BattleStageData>("<color=#ff7ab0>강적</color>", st));
            if (ch.routeFights != null) foreach (BattleStageData st in ch.routeFights) rows.Add(new KeyValuePair<string, BattleStageData>("전투", st));
            if (ch.endlessBosses != null) foreach (BattleStageData st in ch.endlessBosses) rows.Add(new KeyValuePair<string, BattleStageData>("<color=#ffd27a>무한 보스</color>", st));
            rows.RemoveAll(r => r.Value == null || r.Value.enemies == null || r.Value.enemies.Count == 0 || !listed.Add(r.Value));
            if (rows.Count == 0) continue;

            GUILayout.Label($"<b>{i + 1}. {ch.chapterTitle}</b>", labelStyle);
            foreach (KeyValuePair<string, BattleStageData> r in rows)
            {
                if (GUILayout.Button($"{r.Key}  {r.Value.stageName}  ({r.Value.enemies.Count}명)"))
                    RouteScreen.DebugFight(r.Value, backdrop);
            }
        }
    }

    // ─────────────────────────── 유닛 ───────────────────────────

    private void DrawUnits()
    {
        BattleManager bm = BattleManager.Instance;
        GUILayout.Label("<b>유닛</b>", headerStyle);

        if (bm == null || bm.PlayerUnit == null)
        {
            GUILayout.Label("전투 중이 아님", labelStyle);
            return;
        }

        bool ended = bm.Phase == BattleManager.BattlePhase.End;
        GUI.enabled = !ended;

        UnitRow(bm, bm.PlayerUnit, "플레이어 죽기");
        foreach (Unit e in bm.Enemies) UnitRow(bm, e, "처치");

        if (GUILayout.Button("적 전부 처치 (승리 테스트)"))
        {
            // 목록 복사: 처치 도중 승리 처리로 적 목록이 바뀌어도 안전하게
            foreach (Unit e in new List<Unit>(bm.Enemies)) bm.DebugKill(e);
        }

        GUI.enabled = true;
        if (ended) { GUILayout.Label("<color=#aaaaaa>전투 종료됨</color>", labelStyle); return; }

        GUILayout.Space(6f);
        DrawStatusTools(bm);
    }

    // ─────────────────────────── 상태이상 걸기 ───────────────────────────

    private bool statusFold = true;
    private int statusTarget;        // 0 = 플레이어, 1.. = 적 n번, 마지막 = 적 전부
    private int statusAmount = 2;
    private bool statusNextTurn;

    /// <summary>대상 · 수치 · 다음 턴을 고르고 아이콘 버튼을 누르면 바로 걸린다 (이름표 아이콘 확인용)</summary>
    private void DrawStatusTools(BattleManager bm)
    {
        statusFold = GUILayout.Toggle(statusFold, $"{(statusFold ? "▼" : "▶")} <b>상태이상 걸기</b>", headerStyle);
        if (!statusFold) return;

        // 대상
        List<Unit> units = new List<Unit> { bm.PlayerUnit };
        units.AddRange(bm.Enemies);
        List<string> names = new List<string>();
        foreach (Unit u in units) names.Add(u == bm.PlayerUnit ? "플레이어" : u.unitName);
        names.Add("적 전부");
        statusTarget = Mathf.Clamp(statusTarget, 0, names.Count - 1);
        statusTarget = GUILayout.SelectionGrid(statusTarget, names.ToArray(), 3);

        // 수치 · 다음 턴
        GUILayout.BeginHorizontal();
        GUILayout.Label($"수치 <b>{statusAmount}</b>", labelStyle, GUILayout.Width(60f));
        if (GUILayout.Button("-", GUILayout.Width(28f))) statusAmount = Mathf.Max(1, statusAmount - 1);
        if (GUILayout.Button("+", GUILayout.Width(28f))) statusAmount = Mathf.Min(99, statusAmount + 1);
        if (GUILayout.Button("+5", GUILayout.Width(34f))) statusAmount = Mathf.Min(99, statusAmount + 5);
        statusNextTurn = GUILayout.Toggle(statusNextTurn, " 다음 턴");
        GUILayout.EndHorizontal();

        // 아이콘 버튼 (4개씩 두 줄)
        StatusIcons.Kind[] kinds = (StatusIcons.Kind[])Enum.GetValues(typeof(StatusIcons.Kind));
        for (int i = 0; i < kinds.Length; i++)
        {
            if (i % 4 == 0) GUILayout.BeginHorizontal();
            GUIContent content = new GUIContent(" " + StatusIcons.Name(kinds[i]), StatusIcons.Get(kinds[i]).texture);
            if (GUILayout.Button(content, GUILayout.Height(36f)))
            {
                foreach (Unit u in StatusTargets(bm, units)) ApplyStatus(u, kinds[i]);
            }
            if (i % 4 == 3 || i == kinds.Length - 1) GUILayout.EndHorizontal();
        }

        if (GUILayout.Button("상태이상 모두 지우기"))
            foreach (Unit u in StatusTargets(bm, units)) u.ClearStatus();
    }

    private List<Unit> StatusTargets(BattleManager bm, List<Unit> units)
    {
        if (statusTarget < units.Count) return new List<Unit> { units[statusTarget] };
        return new List<Unit>(bm.Enemies);   // 적 전부
    }

    private void ApplyStatus(Unit u, StatusIcons.Kind kind)
    {
        if (u == null || !u.IsAlive) return;
        StatusType? type = StatusIcons.ToStatus(kind);
        if (type.HasValue) u.AddStatus(type.Value, statusAmount, statusNextTurn);
        else if (kind == StatusIcons.Kind.Rust) u.AddRust(statusAmount, statusNextTurn);
        else if (kind == StatusIcons.Kind.Curse) u.AddCurse(statusAmount);
        else u.AddBurn(statusAmount);   // 과열은 다음 턴 개념이 없다 (라운드마다 타고 식는다)
    }

    private void UnitRow(BattleManager bm, Unit u, string killLabel)
    {
        if (u == null) return;

        GUILayout.BeginHorizontal();
        string hp = u.IsAlive ? $"{u.Hp}/{u.MaxHp}" : "<color=#ff6666>사망</color>";
        GUILayout.Label($"{u.unitName}  {hp}", labelStyle);
        GUI.enabled = u.IsAlive && bm.Phase != BattleManager.BattlePhase.End;
        if (GUILayout.Button(killLabel, GUILayout.Width(110f))) bm.DebugKill(u);
        GUI.enabled = bm.Phase != BattleManager.BattlePhase.End;
        GUILayout.EndHorizontal();
    }

    // ─────────────────────────── 카드 ───────────────────────────

    private void DrawCards()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("<b>카드</b>", headerStyle);
        showDetail = GUILayout.Toggle(showDetail, "칸 보기");
        GUILayout.EndHorizontal();

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.OwnedDeck != null) Section(0, "보유 덱", gm.OwnedDeck);

        HandManager hand = BattleManager.Instance != null ? BattleManager.Instance.handManager : null;
        if (hand == null) return;

        List<DeckEntry> handEntries = new List<DeckEntry>();
        foreach (CardInstance c in hand.Hand) handEntries.Add(c.entry != null ? c.entry : new DeckEntry(c.data, false, 0));

        Section(1, "손패", handEntries);
        Section(2, "뽑을 더미", hand.DrawPile);
        Section(3, "버린 더미", hand.DiscardPile);
    }

    private void Section(int index, string title, IReadOnlyList<DeckEntry> cards)
    {
        foldout[index] = GUILayout.Toggle(foldout[index], $"{(foldout[index] ? "▼" : "▶")} {title} ({cards.Count}장)", headerStyle);
        if (!foldout[index]) return;

        if (cards.Count == 0)
        {
            GUILayout.Label("   (없음)", labelStyle);
            return;
        }

        // 같은 카드는 한 줄로 묶어서 ×N
        List<string> order = new List<string>();
        Dictionary<string, int> counts = new Dictionary<string, int>();
        Dictionary<string, DeckEntry> sample = new Dictionary<string, DeckEntry>();
        foreach (DeckEntry e in cards)
        {
            if (e == null || e.data == null) continue;
            string key = e.data.cardName + (e.absorbed ? "❖" + e.corruption : "");
            if (!counts.ContainsKey(key)) { order.Add(key); counts[key] = 0; sample[key] = e; }
            counts[key]++;
        }

        StringBuilder sb = new StringBuilder();
        foreach (string key in order)
        {
            DeckEntry e = sample[key];
            sb.Length = 0;
            sb.Append("   ").Append(e.data.cardName);
            if (e.absorbed) sb.Append($" <color=#d9a6ff>❖ 뒤틀림{e.corruption}</color>");
            if (counts[key] > 1) sb.Append($" ×{counts[key]}");
            sb.Append($"  <color=#8cd9ff>기력{e.data.cost}</color>");
            if (showDetail) sb.Append("  ").Append(DiceInfo.Summary(e.data));
            GUILayout.Label(sb.ToString(), labelStyle);
        }
    }
}
#endif
