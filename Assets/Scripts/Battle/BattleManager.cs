using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 한 무대(전투)의 진행을 담당.
///
/// [시계판] 한 라운드 = 시곗바늘 한 바퀴(1~12시). 시계판 한 칸 = 주사위 하나.
///          태엽판을 시각에 놓으면 주사위가 한 칸씩 이어서 배정되고, 같은 칸의 적 주사위와만 맞물림을 한다.
/// [자원] 기력 — 라운드마다 최대치까지 다시 찬다. 최대치는 부품(이번 판)과 스킬(이번 전투)로 늘어난다.
/// [맞물림]   양쪽 주사위를 앞에서부터 한 칸씩 비교.
///        - 공격 종류(절단 · 천공 · 충격)는 굴림에 보정이 없다. 맞는 쪽의 내성(허점 x1.5 · 급소 x2.0)으로 피해만 달라진다
///        - 회피는 상대 공격 주사위 상대로 굴림 +2
///        - 동점은 양쪽 모두 무효
///        - 회피 성공 보상은 태엽판마다 회피 칸의 [맞물림 승리시] 효과로 정한다
/// [장력] 서로의 칸이 맞부딪힐 때마다 차오른다 (0~3단계, 전투 동안 유지).
///        장력 단계가 필요한 태엽판을 낼 수 있게 된다. (승리 보상은 장력과 상관없이 언제나 1장)
/// [뒤틀림] 흡수 카드(◈) 사용 시 확률적으로 발동해 사용자가 피해를 입는다.
/// [연출] 공격자가 응답자 곁으로 이동, 카메라 포커스.
/// </summary>
public class BattleManager : MonoBehaviour
{
    public static BattleManager Instance { get; private set; }

    public enum BattlePhase { Ready, PlayerTurn, EnemyTurn, End }

    [Header("씬 배치 참조")]
    public HandManager handManager;

    [Header("HUD (비워도 동작은 함)")]
    public Text stageNameText;
    public Text kiText;          // 기력 표시
    [Tooltip("'내 턴' / '적의 턴' 표시")]
    public Text phaseText;
    [Tooltip("내 턴이 아닐 때는 자동으로 비활성화")]
    public Button endTurnButton;
    [Tooltip("화면 전투 기록 (비워두면 콘솔에만 기록). Show Battle Log를 끄면 연결돼 있어도 숨긴다")]
    public Text battleLogText;
    [Tooltip("체크: 화면에 전투 기록 패널을 보여줌 / 해제: 숨김 (기록은 콘솔에 계속 남음)")]
    public bool showBattleLog = false;
    [Tooltip("전투 로그에 남겨둘 최대 줄 수 (스크롤해서 볼 수 있음)")]
    public int maxLogLines = 80;

    [Header("기력 (자원)")]

    [Header("장력 (맞물림 게이지)")]
    [Tooltip("장력 한 단계를 채우는 데 필요한 맞물림(맞부딪힘) 횟수")]
    public int tensionPerStage = 3;

    [Header("시계판")]
    [Tooltip("시곗바늘이 한 시각을 넘어갈 때의 대기 시간(초)")]
    public float hourTickTime = 0.35f;
    [Tooltip("행동이 있는 시각에 바늘이 머무는 시간(초) — 시계판 진행을 천천히 보여준다")]
    public float busyHourTime = 0.8f;
    [Tooltip("아무 행동도 없는 시각을 지나는 시간(초)")]
    public float emptyHourTime = 0.4f;

    [Header("맞물림 규칙")]
    [Tooltip("회피가 공격 주사위를 상대로 할 때 굴림 보정치")]
    public int typeAdvantageBonus = 2;

    [Header("뒤틀림 (흡수 카드 부작용)")]
    [Tooltip("뒤틀림 발동 시 기본 피해 (뒤틀림 1당 +1)")]
    public int corruptionBaseDamage = 2;

    [Header("2.5D (2D 캐릭터 + 3D 배경)")]
    [Tooltip("체크: 적을 2D 스프라이트로 생성 / 해제: 3D 큐브")]
    public bool spriteMode = true;
    [Tooltip("스프라이트 적이 서는 바닥 높이 (Spawn Position의 Y 대신 사용)")]
    public float spriteGroundY = 0f;

    [Header("맞물림 연출 (끄면 기존처럼 로그만)")]
    public bool clashFx = true;
    [Tooltip("유닛 머리 위에 HP/상태이상 표시")]
    public bool showStatusLabels = true;
    [Tooltip("시계가 도는 동안 화면 위쪽에 맞물림 무대(태엽판 + 굴러가는 주사위) 표시")]
    public bool showDiceDisplay = true;
    [Tooltip("칸이 부딪힐 때 앞으로 튀어나가는 거리")]
    public float lungeDistance = 0.6f;
    [Tooltip("돌진 1회에 걸리는 시간(초)")]
    public float lungeDuration = 0.3f;
    [Tooltip("맞물림에서 졌을 때 밀려나는 거리")]
    public float knockbackDistance = 0.8f;
    [Tooltip("큰 피해의 기준. 타격감은 맞은 쪽 최대 체력에 견준 크기로 정하지만, 이 값의 두 배를 넘으면 체력과 상관없이 크게 친다")]
    public int bigHitThreshold = 8;
    [Tooltip("히트스톱 길이(초, 실제 시간)")]
    public float hitStopTime = 0.08f;

    [Header("시각 고르기")]
    [Tooltip("이 등급 이상의 태엽판만 시계판에서 시각을 고를 수 있다 (적의 시각이 보이고, 맞춰서 맞물림을 이룬다).\n" +
             "그보다 낮은 태엽판은 고른 뒤 적을 누르면 빈 시각 아무 데나 놓인다")]
    public CardRarity timeChoiceRarity = CardRarity.Precision;

    /// <summary>이 태엽판은 시계판에서 시각을 직접 고를 수 있는가 (높은 등급만)</summary>
    public bool CanChooseTime(CardData card)
    {
        return card != null && card.rarity >= timeChoiceRarity;
    }

    /// <summary>고른 태엽판의 손패 모습 (없으면 null)</summary>
    public CardView PendingView { get { return pendingCard != null ? pendingCard.view : null; } }
    /// <summary>내가 노릴 수 있는 살아 있는 적들</summary>
    public List<Unit> LivingFoes() { return FoesOf(playerUnit).FindAll(e => e != null && e.IsAlive); }

    /// <summary>지금 고른 태엽판이 시각을 고를 수 있는 것인가 (시계판이 적의 시각을 보여 줄지 정한다)</summary>
    public bool PendingChoosesTime { get { return pendingCard != null && CanChooseTime(pendingCard.data); } }

    public BattlePhase Phase { get; private set; } = BattlePhase.Ready;
    /// <summary>내 자리의 지금 기력</summary>
    public int CurrentKi { get { return me != null ? me.ki : 0; } private set { if (me != null) me.ki = value; } }

    /// <summary>라운드마다 차오르는 기력 = 부품으로 늘어난 최대치 + 이번 전투에 스킬로 늘린 양</summary>
    public int MaxKi { get { return me != null ? me.MaxKi : (GameManager.Instance != null ? GameManager.Instance.MaxKi : 3); } }

    // 이번 전투 동안만 늘어난 최대 기력 · 다음 라운드에 최대치 위로 더 받는 기력 — 자리마다 (BattleSeat)
    private int pendingKi { get { return me != null ? me.pendingKi : 0; } set { if (me != null) me.pendingKi = value; } }

    // ── 물 (수유의 고유 규칙 — CharacterData.usesWater) ──

    /// <summary>지금 캐릭터가 물을 쓰는가</summary>
    public bool UsesWater { get { return me != null && me.UsesWater; } }
    /// <summary>고인 물 (전투 안에서 라운드를 넘어 남는다)</summary>
    public int Water { get { return me != null ? me.water : 0; } private set { if (me != null) me.water = value; } }
    /// <summary>고일 수 있는 물의 최대치</summary>
    public int MaxWater { get { return me != null ? me.MaxWater : 0; } }

    /// <summary>이 비용을 낼 수 있는가 (물을 쓰는 캐릭터는 모자란 기력을 물로 낸다)</summary>
    public bool CanAfford(int cost) { return CanAfford(me, cost); }
    private static bool CanAfford(BattleSeat seat, int cost) { return seat != null && cost <= seat.ki + (seat.UsesWater ? seat.water : 0); }

    /// <summary>비용을 낸다 — 기력부터, 모자라면 물로. 물로 낸 양을 돌려준다</summary>
    private int Pay(BattleSeat seat, int cost)
    {
        int fromKi = Mathf.Min(Mathf.Max(0, cost), seat.ki);
        int fromWater = seat.UsesWater ? Mathf.Min(seat.water, cost - fromKi) : 0;
        seat.ki -= fromKi;
        seat.water -= fromWater;
        if (seat.local && !replaying && fromKi > 0) paidRound = round;
        if (fromWater > 0) Log($"  <color=#7fc8f0>{seat.unit.unitName}: 물 {fromWater}(으)로 대신 냈다</color> (남은 물 {seat.water})");
        return fromWater;
    }

    /// <summary>물 +n (최대치를 넘지 않는다). 실제로 고인 양</summary>
    public int AddWater(int amount) { return AddWater(itemSeat ?? me, amount); }

    private int AddWater(BattleSeat seat, int amount)
    {
        if (seat == null || !seat.UsesWater || amount <= 0) return 0;
        int before = seat.water;
        seat.water = Mathf.Min(seat.MaxWater, seat.water + amount);
        if (seat.water > before) Sfx.Play(SfxId.Water, 0.8f);
        UpdateHUD();
        return seat.water - before;
    }

    private static readonly Color waterColor = UITheme.Fx.Water;

    // ── 탄 (초연의 고유 규칙 — CharacterData.usesBullets) ──

    public bool UsesBullets { get { return me != null && me.UsesBullets; } }
    public int Bullets { get { return me != null ? me.bullets : 0; } }
    public int MaxBullets { get { return me != null ? me.MaxBullets : 0; } }

    private static readonly Color bulletColor = UITheme.Fx.Bullet;
    private static readonly Color curseColor = UITheme.Fx.Curse;

    /// <summary>탄 +n (탄창을 넘지 않는다). 실제로 들어간 양</summary>
    private int LoadBullets(BattleSeat seat, int amount)
    {
        if (seat == null || !seat.UsesBullets || amount <= 0) return 0;
        int before = seat.bullets;
        seat.bullets = Mathf.Min(seat.MaxBullets, before + amount);
        if (seat.bullets > before) Sfx.Play(SfxId.Reload, 0.8f);
        UpdateHUD();
        return seat.bullets - before;
    }

    /// <summary>이번 라운드에 놓은 내 태엽판과 시각. 고르는 중인 태엽판은 start시에 얹는다 (아직 안 놓았으면 placed = false)</summary>
    private List<KeyValuePair<int, CardData>> PlannedActs(CardData card, int start, out bool placed)
    {
        List<KeyValuePair<int, CardData>> acts = new List<KeyValuePair<int, CardData>>();
        placed = card == null;
        foreach (TimedAction a in me.actions)
        {
            if (a.card == null || a.card.data == null) continue;
            acts.Add(new KeyValuePair<int, CardData>(a.hour, a.card.data));
            if (a.hour == start && a.card.data == card) placed = true;
        }
        if (!placed) acts.Add(new KeyValuePair<int, CardData>(start, card));
        return acts;
    }

    /// <summary>
    /// 지금 놓인 행동(과 고르는 중인 태엽판)대로 시계가 돌 때, hour시의 칸을 굴리기 직전에 남아 있을 탄.
    /// 맞물림 결과에 달린 장전(적중시 · 승리시)은 알 수 없으므로 세지 않는다.
    /// </summary>
    public int BulletsAt(CardData card, int start, int hour)
    {
        if (!UsesBullets) return 0;
        List<KeyValuePair<int, CardData>> acts = PlannedActs(card, start, out _);

        int left = me.bullets, max = me.MaxBullets;
        for (int step = 0; step < ClockHours; step++)
        {
            int h = ClockReversed ? ClockHours - step : step + 1;
            foreach (KeyValuePair<int, CardData> a in acts)
            {
                List<DiceData> dice = a.Value.diceList;
                if (dice == null || dice.Count == 0) continue;
                if (h != (ClockReversed ? a.Key + dice.Count - 1 : a.Key)) continue;   // 이 시각에 시작하는 태엽판의 [사용시]
                foreach (DiceData d in dice)
                    if (d != null && d.effects != null)
                        foreach (DiceEffect fx in d.effects)
                        {
                            if (fx == null || fx.trigger != DiceTrigger.OnUse) continue;
                            if (fx.effect == DiceEffectType.Reload) left = Mathf.Min(max, left + fx.amount);
                            else if (fx.effect == DiceEffectType.Barrage) left = 0;
                        }
            }
            if (h == hour) return left;
            foreach (KeyValuePair<int, CardData> a in acts)
            {
                int i = h - a.Key;
                if (a.Value.diceList == null || i < 0 || i >= a.Value.diceList.Count) continue;
                if (left > 0 && HasEffect(a.Value.diceList[i], DiceEffectType.Shot)) left--;
            }
        }
        return left;
    }

    /// <summary>이 태엽판을 쓰면 나갈 탄 수 (have발을 들고 있을 때)</summary>
    public int ShotsIn(CardData card, int have)
    {
        if (card == null || have <= 0) return 0;
        if (card.instant) return card.instantEffects != null && card.instantEffects.Exists(fx => fx != null && fx.effect == DiceEffectType.Barrage) ? have : 0;
        int n = 0;
        if (card.diceList != null) foreach (DiceData d in card.diceList) if (HasEffect(d, DiceEffectType.Shot)) n++;
        return Mathf.Min(have, n);
    }

    private static bool HasEffect(DiceData die, DiceEffectType type)
    {
        return die != null && die.effects != null && die.effects.Exists(fx => fx != null && fx.effect == type && fx.amount > 0);
    }

    /// <summary>[발사]의 위력: 마지막 한 발이면 두 배</summary>
    private static int ShotPower(int amount, int bulletsLeft) { return bulletsLeft <= 0 ? 0 : bulletsLeft == 1 ? amount * 2 : amount; }

    // ── 저주 (무령) ──

    // 이번 굴림에서 실제로 방아쇠를 당긴 쪽 (맞부딪히는 순간에 총성과 불꽃을 낸다)
    private readonly HashSet<Unit> fired = new HashSet<Unit>();

    /// <summary>이 칸이 탄을 쏘는가 (탄이 남아 있을 때만). 쏘는 쪽은 달려들지 않고 거리를 둔다</summary>
    private bool WillShoot(Unit u, DiceData die)
    {
        BattleSeat s = SeatOf(u);
        return HasEffect(die, DiceEffectType.Shot) && (s == null || s.bullets > 0);
    }

    private void FireFx(Unit shooter, Unit target)
    {
        if (!fired.Remove(shooter)) return;
        BattleSeat s = SeatOf(shooter);
        bool last = s != null && s.UsesBullets && s.bullets == 0;
        Sfx.Play(SfxId.Gunshot, last ? 1f : 0.75f);
        ImpactFX.Gunshot(shooter.transform.position + Vector3.up * 1.15f, target.transform.position + Vector3.up * 1f, bulletColor, last);
    }

    // ── 일곱 방울 (무령의 고유 규칙 — CharacterData.usesBells) ──

    public bool UsesBells { get { return me != null && me.UsesBells; } }
    public int Bells { get { return me != null ? me.bells : 0; } }
    public int MaxBells { get { return me != null ? me.MaxBells : 0; } }
    public bool InTrance { get { return me != null && me.trance; } }
    public bool TrancePending { get { return me != null && me.trancePending; } }

    private const int TranceCurse = 2;   // 신내림 중에 거는 저주 +2 (모든 칸 위력 +1은 굴릴 때)

    /// <summary>방울 n개. 일곱이 다 울리면 신내림 (계획 중이면 이번 라운드, 시계가 도는 중이면 다음 라운드)</summary>
    private void Ring(BattleSeat seat, int n)
    {
        if (seat == null || !seat.UsesBells || !seat.Alive || n <= 0 || seat.trance || seat.trancePending) return;
        seat.bells = Mathf.Min(seat.MaxBells, seat.bells + n);
        if (seat.bells >= seat.MaxBells)
        {
            seat.bells = 0;
            if (Phase == BattlePhase.PlayerTurn) BeginTrance(seat);
            else
            {
                seat.trancePending = true;
                Log($"<color=#f08fb0>{seat.unit.unitName}: 일곱 방울이 다 울렸다</color> (다음 라운드에 신내림)");
                Sfx.Play(SfxId.Bells, 1f);
                if (clashFx) StatusPopup(seat.unit, "일곱 방울!", curseColor);
            }
        }
        UpdateHUD();
    }

    private void BeginTrance(BattleSeat seat)
    {
        seat.trance = true;
        seat.trancePending = false;
        Log($"<color=#f08fb0>{seat.unit.unitName}: 신내림!</color> 이번 라운드 동안 모든 칸 위력 +1, 거는 저주 +{TranceCurse}");
        Sfx.Play(SfxId.Bells, 1f);
        if (!clashFx) return;
        StatusPopup(seat.unit, "신내림!", curseColor);
        ClashSpark.Burst(seat.unit.transform.position + Vector3.up * 1f, curseColor, 30, 4f);
        ImpactFX.Clash(seat.unit.transform.position + Vector3.up * 1f, curseColor);
    }

    /// <summary>by = 저주를 거는 플레이어 자리 (무령이면 방울이 울리고, 신내림 중이면 저주가 더 걸린다)</summary>
    private void AddCurse(Unit u, int amount, string from = null, BattleSeat by = null)
    {
        if (u == null || !u.IsAlive || amount <= 0) return;
        if (by != null && by.UsesBells && by.trance) amount += TranceCurse;
        int before = u.CursePenalty;
        u.AddCurse(amount);
        Log($"  <color=#f08fb0>저주 +{amount}</color> → {u.unitName} (저주 {u.Curse}{(u.CursePenalty > 0 ? $", 모든 칸 위력 -{u.CursePenalty}" : "")}){(from != null ? $" [{from}]" : "")}");
        Sfx.Play(SfxId.Bells, u.CursePenalty > before ? 0.9f : 0.55f);
        Ring(by, 1);   // 연출을 끈 빠른 전투에서도 방울은 울린다
        if (!clashFx) return;
        StatusPopup(u, u.CursePenalty > before ? $"저주 {u.Curse}! 위력 -{u.CursePenalty}" : $"저주 +{amount}", curseColor);
        ClashSpark.Burst(u.transform.position + Vector3.up * 0.9f, curseColor, u.CursePenalty > before ? 20 : 9, 2.4f);
    }

    /// <summary>저주를 안고 쓰러졌다: 살아 있는 같은 편 하나(체력이 가장 많은 쪽)에게 옮겨 간다</summary>
    private void PassCurse(Unit dead)
    {
        int curse = dead.TakeCurse();
        if (curse <= 0) return;
        Unit heir = null;
        foreach (Unit u in enemies.Contains(dead) ? enemies : SeatUnits())
        {
            if (u == null || u == dead || !u.IsAlive) continue;
            if (IsDuel && !enemies.Contains(dead)) continue;   // 대전: 같은 편이 없다
            if (heir == null || u.Hp > heir.Hp) heir = u;
        }
        if (heir != null) AddCurse(heir, curse, "옮겨 간 저주");
    }

    /// <summary>다음 라운드에 최대치 위로 더 받을 기력 (기력 게이지의 흐린 구슬)</summary>
    public int PendingKi { get { return pendingKi; } }
    private int round;         // 이번 전투의 라운드 번호 (1부터) — 시계추형 / 감김 특성이 쓴다

    /// <summary>장력 최대 단계</summary>
    public const int MaxTensionStage = 3;

    /// <summary>쌓인 장력 (맞물림 1번 = 1). 0 ~ tensionPerStage x 3</summary>
    public int TensionPoints { get { return teamTension[TeamIndex(me)]; } }
    private readonly int[] teamTension = new int[2];   // 편마다 (혼자 · 모험은 0편 하나, 대전은 둘이 따로)
    private int TeamIndex(BattleSeat s) { return s != null && IsDuel ? Mathf.Clamp(s.team, 0, 1) : 0; }

    /// <summary>현재 장력 단계 (0~3)</summary>
    public int TensionStage { get { return TensionStageOf(me); } }
    private int TensionStageOf(BattleSeat s) { return Mathf.Min(MaxTensionStage, teamTension[TeamIndex(s)] / Mathf.Max(1, tensionPerStage)); }

    /// <summary>시계판 칸 수 (1시~12시)</summary>
    public const int ClockHours = 12;

    /// <summary>진행 중인 시각 (1~12). 계획 단계에서는 0.</summary>
    public int CurrentHour { get; private set; }

    /// <summary>일방 공격 대상 (적을 클릭해서 지정)</summary>
    public Unit FocusTarget
    {
        get { BattleSeat s = itemSeat ?? me; return s != null ? s.focus : null; }
        private set { if (me != null) me.focus = value; }
    }

    /// <summary>맞물림 연출이 진행 중이면 true — 이 동안에는 카드/턴 종료 입력을 받지 않는다.</summary>
    public bool IsBusy { get; private set; }

    /// <summary>현재 무대의 적들 (디버그 창 등 읽기용)</summary>
    public IReadOnlyList<Unit> Enemies { get { return enemies; } }
    public Unit PlayerUnit { get { BattleSeat s = itemSeat ?? me; return s != null ? s.unit : null; } }

    // ── 자리 (플레이어 편: 혼자면 하나, 멀티 모험이면 최대 셋) ──
    private readonly List<BattleSeat> seats = new List<BattleSeat>();
    private BattleSeat me;         // 이 컴퓨터가 조종하는 자리
    private BattleSeat itemSeat;   // 부품 효과가 도는 동안 그 부품의 주인 자리 (PlayerUnit · DrawCards … 가 그 자리를 가리킨다)
    private static readonly List<TimedAction> noActions = new List<TimedAction>();

    public IReadOnlyList<BattleSeat> Seats { get { return seats; } }
    public BattleSeat LocalSeat { get { return me; } }
    public bool IsMulti { get { return seats.Count > 1; } }

    // ── 멀티 라운드 맞추기 (lockstep) ──
    // 계획은 각자 화면에서 하고, [시계 진행]을 누르면 놓은 순서(commit)만 보낸다. 모두의 commit이 모이면
    // 내 계획을 라운드 시작 상태로 되돌린 뒤, 모든 컴퓨터가 자리 순서대로 같은 입력을 넣고 똑같이 시계를 돌린다.
    private class PlanStep { public CardInstance card; public TimedAction action; public int waterPaid; public int kiGained; }
    private readonly List<PlanStep> plan = new List<PlanStep>();   // 이번 계획 단계에 내가 놓은 순서 (회수하면 빠진다)
    private Unit planFocus;      // 계획을 시작할 때의 내 지정 대상 (맞추기 전에 되돌린다)
    private bool replaying;      // commit을 다시 넣는 중 (소리 · 기록 생략)

    /// <summary>다른 플레이어의 commit을 기다리는 중</summary>
    public bool WaitingForOthers { get; private set; }
    private bool Lockstep { get { return IsMulti && MultiBattle.Running; } }

    /// <summary>이 유닛이 앉은 자리 (적이면 null)</summary>
    public BattleSeat SeatOf(Unit u)
    {
        if (u == null) return null;
        foreach (BattleSeat s in seats) if (s.unit == u) return s;
        return null;
    }

    private bool AnySeatAlive()
    {
        foreach (BattleSeat s in seats) if (s.Alive) return true;
        return false;
    }

    /// <summary>살아 있는 자리의 유닛들 (자리 순서)</summary>
    private List<Unit> SeatUnits()
    {
        List<Unit> list = new List<Unit>();
        foreach (BattleSeat s in seats) if (s.unit != null) list.Add(s.unit);
        return list;
    }

    /// <summary>적이 노릴 플레이어 (살아 있는 자리 중 하나 — 여럿이면 공용 난수로)</summary>
    private Unit PickSeatTarget()
    {
        List<Unit> alive = new List<Unit>();
        foreach (BattleSeat s in seats) if (s.Alive) alive.Add(s.unit);
        if (alive.Count == 0) return playerUnit;
        return alive.Count == 1 ? alive[0] : alive[BattleRng.Range(0, alive.Count)];
    }

    /// <summary>적의 행동이 이 시각에 실제로 때릴 플레이어 (노린 사람이 쓰러졌으면 다른 사람)</summary>
    private Unit FoeTargetOf(TimedAction foe)
    {
        if (foe.target != null && foe.target.IsAlive) return foe.target;
        if (IsDuel && SeatOf(foe.owner) != null) return AliveTargetFor(foe);   // 대전: 상대 자리의 행동
        foreach (BattleSeat s in seats) if (s.Alive) return s.unit;
        return null;
    }

    // ── 대전 (1:1) ──
    // 두 사람이 모두 자리(BattleSeat)에 앉고 편(team)이 갈린다: 자리 0 = 0편, 자리 1 = 1편. enemies는 비어 있다.
    // 모든 컴퓨터가 같은 계산을 하도록 규칙은 편 번호로만 본다 (0편 칸 = 맞물림의 '내 칸', 1편 칸 = '적 칸').
    // 화면은 컴퓨터마다: 내 자리는 왼쪽(플레이어 자리), 상대는 오른쪽(적 자리)에 선다.

    /// <summary>다음 전투를 대전으로 (GameManager.StartDuel이 켠다 — 한 번 쓰면 끈다)</summary>
    public static bool NextDuel;
    /// <summary>이 전투가 대전인가</summary>
    public bool IsDuel { get; private set; }
    private int duelCoin;   // 같은 시각에 시작한 맞물림의 선공: 씨앗으로 던진 동전 (라운드마다 번갈아)

    /// <summary>u와 싸우는 쪽의 유닛들 (대전: 다른 편 자리 · 그 밖: 자리 ↔ 적)</summary>
    private List<Unit> FoesOf(Unit u)
    {
        BattleSeat s = SeatOf(u);
        if (IsDuel && s != null)
        {
            List<Unit> list = new List<Unit>();
            foreach (BattleSeat o in seats) if (o.team != s.team && o.unit != null) list.Add(o.unit);
            return list;
        }
        return s != null ? new List<Unit>(enemies) : SeatUnits();
    }

    /// <summary>이 자리가 노릴 첫 번째 살아 있는 상대 (자리가 없으면 첫 번째 적)</summary>
    private Unit FirstAliveFoe(BattleSeat seat)
    {
        if (!IsDuel || seat == null) return FirstAliveEnemy();
        foreach (BattleSeat o in seats) if (o.team != seat.team && o.Alive) return o.unit;
        return null;
    }

    /// <summary>commit의 대상 번호 → 유닛 (대전은 상대가 하나뿐)</summary>
    private Unit FoeBySlot(BattleSeat seat, int slot)
    {
        if (slot <= 0) return null;
        return IsDuel ? FirstAliveFoe(seat) : EnemyBySlot(slot);
    }

    private bool TeamAlive(int team)
    {
        foreach (BattleSeat s in seats) if (s.team == team && s.Alive) return true;
        return false;
    }

    /// <summary>내 편 자리인가 (시계판이 동료 칸으로 그릴지)</summary>
    public bool IsAlly(BattleSeat s) { return s != null && (!IsDuel || me == null || s.team == me.team); }

    /// <summary>
    /// 대전의 맞물림 선공: 시각을 고르지 못하는 낮은 등급 태엽판은 언제나 뒤에 친다 (한쪽만 그렇다면).
    /// 그 밖에는 먼저 시작한 쪽, 같은 시각에 시작했으면 동전 (라운드마다 번갈아 — 공평하게)
    /// </summary>
    private bool DuelFoeFirst(TimedAction foe, TimedAction mine)
    {
        bool mineLow = !CanChooseTime(mine.card.data), foeLow = !CanChooseTime(foe.card.data);
        if (mineLow != foeLow) return mineLow;
        int fs = ClockReversed ? foe.EndHour : foe.hour, ms = ClockReversed ? mine.EndHour : mine.hour;
        if (fs != ms) return ClockReversed ? fs > ms : fs < ms;
        return (duelCoin + round) % 2 == 1;
    }

    /// <summary>다음 전투에 함께 설 다른 자리 (멀티 모험 · 시험용 동료). 한 번 쓰면 비운다</summary>
    public static List<BattleSeat> NextAllies;
    /// <summary>다음 전투에서 내 자리 번호 (멀티)</summary>
    public static int NextLocalSeat;

    private BattleStageData stage;

    /// <summary>다음 전투 한 번만 쓸 배경 (지도 전투에서 챕터가 고른 것). 쓰고 나면 비운다</summary>
    public static BackdropType? NextBackdrop;

    /// <summary>다음 전투 한 번만 적에게 걸 강화 (무한 모드: 회차마다 체력 배율 · 위력 +n · 보스 정체 숨김). 쓰고 나면 되돌린다</summary>
    public static float NextEnemyHpScale = 1f;
    public static int NextEnemyPower;
    public static bool NextHideIdentity;
    /// <summary>다음 전투의 적마다 무작위로 덧붙일 특성 수와 그 수치 (무한 모드 — 한 번 쓰고 0으로)</summary>
    public static int NextExtraTraits, NextExtraTraitAmount = 1;

    /// <summary>이름을 숨긴 적에게 보여 줄 이름</summary>
    public const string HiddenName = "???";
    private Unit playerUnit { get { return me != null ? me.unit : null; } }   // 내 자리의 유닛
    private readonly List<Unit> enemies = new List<Unit>();
    private readonly List<string> logLines = new List<string>();
    private CardInstance pendingCard;   // 클릭해서 대상을 기다리는 중인 카드
    private readonly List<TimedAction> enemyActions = new List<TimedAction>();    // 적이 이번 라운드 시계판에 올린 행동
    private List<TimedAction> playerActions { get { return me != null ? me.actions : noActions; } }   // 내가 시계판에 올린 행동
    private int lastDamage;                  // 마지막 공격의 실제 피해 (내성 적용 후, 연출용)
    private Resistance lastResistance;

    // 한 라운드(시계 한 바퀴) 안에서만 유효한 효과 (라운드가 끝나면 비운다)
    private readonly Dictionary<Unit, int> nextDieBonus = new Dictionary<Unit, int>();   // [다음 주사위 위력 +n]
    private readonly HashSet<Unit> destroyNextDie = new HashSet<Unit>();                 // 이 유닛의 다음 주사위는 파괴됨
    // [과감기] · [올인] · [물살]로 오른 태엽판 위력과 그 까닭 — (주인, 주사위) 단위 (같은 태엽판을 쓰는 적이 여럿이어도 섞이지 않게)
    private readonly Dictionary<(Unit, DiceData), List<(string why, int power)>> cardPower = new Dictionary<(Unit, DiceData), List<(string why, int power)>>();

    private void AddCardPower(Unit self, CardData card, string why, int power)
    {
        foreach (DiceData d in card.diceList)
        {
            if (d == null) continue;
            if (!cardPower.TryGetValue((self, d), out List<(string why, int power)> list)) cardPower[(self, d)] = list = new List<(string why, int power)>();
            list.Add((why, power));
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // 전투 기록 패널은 기본으로 숨긴다 — 이미 만들어진 씬에도 적용 (ScrollRect가 붙은 패널째로 끔)
        if (!showBattleLog && battleLogText != null)
        {
            ScrollRect scroll = battleLogText.GetComponentInParent<ScrollRect>();
            GameObject panel = scroll != null ? scroll.gameObject : battleLogText.gameObject;   // ScrollLog: 패널에 ScrollRect가 붙어 있음
            panel.SetActive(false);
            battleLogText = null;
        }
    }

    /// <summary>지금 전투 화면인가. RouteScreen.IsOpen은 갈래길 전투를 하는 동안에도 참이라 이것으로 가린다</summary>
    private static bool OnStage { get { return GameManager.Instance == null || GameManager.Instance.State == GameManager.GameState.Battle; } }

    void Update()
    {
        // 턴 종료 버튼은 내 턴 + 맞물림 연출이 끝난 상태에서만 누를 수 있다
        if (endTurnButton != null)
            endTurnButton.interactable = Phase == BattlePhase.PlayerTurn && !IsBusy;
        if (autoButton != null)
            autoButton.interactable = Phase == BattlePhase.PlayerTurn && !IsBusy;
        if (endTurnLabel != null)
        {
            string want = WaitingForOthers ? MultiBattle.WaitText : "시계 진행 ▶";
            if (endTurnLabel.text != want) endTurnLabel.text = want;
        }

        // Enter: 시계 진행 (버튼을 누른 것과 같다 — 대사 · 창이 떠 있을 때는 그쪽이 Enter를 쓴다)
        if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            && endTurnButton != null && endTurnButton.interactable && endTurnButton.gameObject.activeInHierarchy && !WaitingForOthers
            && !TutorialCoach.IsOpen && !PauseMenu.IsOpen && !DeckViewer.IsOpen && !VictoryScreen.IsOpen && OnStage
            && (DialogueManager.Instance == null || !DialogueManager.Instance.IsPlaying))
            endTurnButton.onClick.Invoke();

        // A: 자동 배치
        if (Input.GetKeyDown(KeyCode.A) && !TutorialCoach.IsOpen && !PauseMenu.IsOpen && !DeckViewer.IsOpen) AutoPlace();

        bool covered = TutorialCoach.IsOpen || PauseMenu.IsOpen || DeckViewer.IsOpen || ConfirmBox.IsOpen;   // 위에 창이 떠 있다

        // V: 배속 · Space나 왼쪽 Ctrl을 누르고 있는 동안은 더 빨리 (시계가 도는 동안만)
        GameTime.Hurry = GameTime.ClockRunning && !covered && (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftControl));
        if (Input.GetKeyDown(KeyCode.V) && !covered && (Phase == BattlePhase.PlayerTurn || Phase == BattlePhase.EnemyTurn)) GameTime.NextSpeed();
        if (speedLabel != null && shownSpeed != GameTime.Speed)
        {
            shownSpeed = GameTime.Speed;
            speedLabel.text = shownSpeed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "배";
        }

        WatchClock();
        WatchSpentKi(covered);

        // 숫자 키 1~9: 대상 지정 (적 머리 위의 [번호]). 시계판의 내 행동 칸에 마우스를 올린 채 누르면 그 행동의 대상만 바꾼다
        if (Phase == BattlePhase.PlayerTurn && !IsBusy && !covered)
        {
            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    SelectTargetByNumber(i + 1);
                    break;
                }
            }
        }
    }

    void OnDestroy()
    {
        if (Instance == this) StopClockTime();   // 시계가 도는 중에 나가도 배속이 다음 화면에 남지 않게
    }

    private static void StopClockTime()
    {
        GameTime.ClockRunning = false;
        GameTime.Hurry = false;
        GameTime.Slow = 1f;
    }

    // ─────────────────────────── 기력을 다 쓰면 저절로 진행 ───────────────────────────

    private const float AutoAdvanceDelay = 1.5f;   // 예약 연출이 끝나고 한 번 훑어볼 틈
    private int paidRound;            // 내가 기력을 쓴 마지막 라운드 (아무것도 안 쓴 라운드는 저절로 넘기지 않는다)
    private float spentFor;           // 다 쓴 채로 지난 시간 (실제 초)
    private int spentVersion = -1;    // 세기 시작했을 때의 시간표. 놓거나 거두면 처음부터 다시 센다
    private bool spentHeld;           // 세는 중에 시계판을 열었다: 이 계획은 직접 넘기게 둔다

    /// <summary>저절로 진행하기까지 얼마나 찼는가 (0 = 세지 않는다, 1 = 넘어간다). [시계 진행] 버튼의 눈금이 쓴다</summary>
    public float AutoAdvanceProgress { get { return Mathf.Clamp01(spentFor / AutoAdvanceDelay); } }

    /// <summary>손패에 지금 낼 수 있는 태엽판이 하나도 없는가 (기력, 물, 장력)</summary>
    public bool NothingPlayable()
    {
        if (handManager == null || Phase != BattlePhase.PlayerTurn) return false;
        foreach (CardInstance c in handManager.Hand)
            if (c != null && c.data != null && CanAfford(c.data.cost) && HasTensionFor(c.data)) return false;
        return true;
    }

    private void WatchSpentKi(bool covered)
    {
        if (spentVersion != TimelineVersion) { spentVersion = TimelineVersion; spentFor = 0f; spentHeld = false; }
        bool spent = AutoAdvance.On && Phase == BattlePhase.PlayerTurn && !IsBusy && !WaitingForOthers && !covered && !GameTime.Paused
            && paidRound == round && CurrentKi <= 0 && pendingCard == null
            && endTurnButton != null && endTurnButton.gameObject.activeInHierarchy
            && !TutorialCoach.IsTeaching && !VictoryScreen.IsOpen && OnStage
            && (DialogueManager.Instance == null || !DialogueManager.Instance.IsPlaying)
            && NothingPlayable();
        if (!spent) { spentFor = 0f; return; }
        if (ClockDial.IsOpen) spentHeld = true;
        if (spentHeld) { spentFor = 0f; return; }

        spentFor += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (spentFor < AutoAdvanceDelay) return;
        spentFor = 0f;
        EndPlayerTurn();
    }

    private float stalled;                  // 시계가 도는데 아무 진전이 없는 시간 (실제 초)
    private const float StallLimit = 20f;   // 가장 긴 연출도 몇 초면 끝난다

    /// <summary>
    /// 연출 하나가 오류로 끊기면 그것을 기다리던 ClockRoutine이 영영 멈춰 [시계 진행]을 다시 누를 수 없다.
    /// 오래 진전이 없으면 이번 라운드를 접고 다음 계획으로 넘긴다. 멀티는 혼자 넘기면 어긋나므로 건드리지 않는다.
    /// </summary>
    private void WatchClock()
    {
        if (Phase != BattlePhase.EnemyTurn || IsMulti) { stalled = 0f; return; }
        if (GameTime.Paused) return;
        stalled += Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // 창 전환 등으로 한 프레임이 길어져도 오해하지 않게
        if (stalled < StallLimit) return;

        stalled = 0f;
        Debug.LogError($"[전투] {round}라운드 {CurrentHour}시에서 진행이 멈췄다. 이번 라운드를 접고 다음 계획으로 넘어간다");
        StopAllCoroutines();
        StopClockTime();
        try { EndRound(); }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            enemyActions.Clear();
            foreach (BattleSeat seat in seats) seat.actions.Clear();
            CurrentHour = 0;
            IsBusy = false;
        }
        StartPlayerTurn();
    }

    /// <summary>번호(1부터)로 적 지정. 시계판에서 내 행동 칸을 가리키고 있으면 그 행동의 대상을 바꾼다.</summary>
    public void SelectTargetByNumber(int number)
    {
        Unit enemy = IsDuel ? (number == 1 ? FirstAliveFoe(me) : null) : enemies.Find(e => e != null && e.slotNumber == number);
        if (enemy == null || !enemy.IsAlive) return;

        if (pendingCard != null) { OnUnitClicked(enemy); return; }   // 태엽판을 고른 채 번호 = 그 적에게 놓기

        int hovered = ClockDial.HoveredHour;
        TimedAction placed = hovered > 0 ? playerActions.Find(a => a.Covers(hovered)) : null;
        if (placed != null)
        {
            placed.target = enemy;
            Log($"[{placed.card.data.cardName}] {placed.HourLabel()}의 대상 → [{number}] {enemy.unitName}");
            TimelineChanged();
            return;
        }

        FocusTarget = enemy;
        Log($"대상 지정: [{number}] {enemy.unitName} (이후 놓는 태엽판이 이 적을 노린다)");
        TimelineChanged();
    }

    // ─────────────────────────── 전투 시작 ───────────────────────────

    /// <summary>GameManager가 전투를 걸 때 호출.</summary>
    /// <summary>다음 전투의 난수 씨앗 (멀티: 서버가 준 값을 넣는다 — 한 번 쓰면 비운다). 0이면 아무 씨앗</summary>
    public static int NextSeed;

    public void StartBattle(BattleStageData stageData, Unit player)
    {
        // 규칙 난수의 씨앗: 멀티에서는 모두가 같은 값으로 같은 전투를 계산한다
        if (NextSeed != 0) BattleRng.Seed(NextSeed); else BattleRng.SeedRandom();
        NextSeed = 0;
        IsDuel = NextDuel;
        NextDuel = false;
        duelCoin = IsDuel ? BattleRng.Range(0, 2) : 0;   // 대전: 같은 시각 선공 (라운드마다 번갈아)

        stage = stageData;
        SetupSeats(player);
        foreach (BattleSeat s in seats) { s.bullets = s.MaxBullets; s.bells = 0; s.trance = s.trancePending = false; }   // 탄창은 가득 찬 채로, 방울은 조용히 시작한다
        WaitingForOthers = false;
        plan.Clear();
        if (Lockstep) MultiBattle.BattleStarted();   // 기력 · 물 · 행동은 자리마다 0에서 (첫 라운드가 시작될 때 채워진다)
        round = 0;
        teamTension[0] = teamTension[1] = 0;
        pendingCard = null;
        enemyActions.Clear();
        CurrentHour = 0;
        IsBusy = false;
        Phase = BattlePhase.Ready;
        StopClockTime();
        lastBlowShown = false;
        targetHinted = false;
        paidRound = 0;

        logLines.Clear();
        if (stageNameText != null) stageNameText.text = NextHideIdentity ? HiddenName : stage.stageName;

        // 시계판 UI (씬에 없으면 전투 HUD 안에 자동 생성) + 턴 종료 버튼은 "시계 진행" 버튼으로
        ClockDial.Ensure();
        DeckViewer.Ensure();   // 왼쪽 아래 [덱 보기] 버튼 (Tab)
        TensionGauge.Ensure(kiText);   // 기력 위의 장력 게이지
        KiGauge.Ensure(kiText);        // 기력: 숫자 대신 구슬
        if (endTurnButton != null)
        {
            Text label = endTurnButton.GetComponentInChildren<Text>();
            if (label != null) label.text = "시계 진행 ▶";
            endTurnLabel = label;
            // 오른쪽 아래 구석 (손패 부채꼴의 오른쪽 빈자리) — 화면 가운데 높이에 떠 있으면 무대와 겹쳐 잘 안 보인다
            RectTransform endRt = (RectTransform)endTurnButton.transform;
            HudLayout.Put(HudLayout.Part.Actions, endRt, Vector2.zero, new Vector2(260f, 84f));
            EndTurnNudge.Ensure(endTurnButton);   // 낼 카드가 없으면 버튼 둘레가 빛나 재촉한다
            EnsureAutoButton();
        }
        TargetCue.Ensure();   // 노릴 적을 고르는 동안의 표시

        SpawnEnemies();
        ApplyEnemyBoost();

        foreach (BattleSeat seat in seats)
        {
            if (seat.unit == null) continue;
            seat.unit.CaptureHome();
            DressUnit(seat.unit);
            seat.unit.ClearStatus();   // 이전 무대의 녹·상태이상이 넘어오지 않게
        }

        // 부품: 전투가 시작될 때마다 발동하는 효과 (철갑 · 탄력 · 녹은 첫 라운드에 들어온다)
        RunItemHook(item => item.onBattleStart != null, item =>
        {
            item.onBattleStart(this);
            Log($"부품 [{item.name}]: {item.description.Replace("\n", " ")}");
        });
        AttachStatusLabels();
        FaceOpponents();
        handManager.BuildDeck(GetPlayerDeck());
        foreach (BattleSeat seat in seats)
            if (!seat.local && seat.hand != null) seat.hand.BuildDeck(seat.deck);

        if (StageLighting.Instance != null) StageLighting.Instance.SetEmotion(0);
        // 무대에 맞는 배경으로 전환 (변형은 보통 무작위). 지도 전투는 챕터가 고른 배경이 먼저
        if (NextBackdrop.HasValue) StageBackdrop.Show(NextBackdrop.Value);
        else StageBackdrop.Show(stage.backdrop, stage.backdropVariant);
        NextBackdrop = null;
        StageBackdrop.SetTempo(0);
        UpdateHUD();
        EnemyChatter.BattleStarted();   // 적들의 말풍선 (계획 단계에 이따금 한마디)

        StartCoroutine(BattleStartRoutine());
    }

    /// <summary>
    /// 이번 전투의 자리를 세운다: 내 자리(씬의 플레이어 · 손패) + NextAllies(동료). 동료는 내 옆에 유닛을 새로 세우고,
    /// 화면에 보이지 않는 손패를 준다. 지난 전투의 동료는 치운다.
    /// </summary>
    private void SetupSeats(Unit player)
    {
        foreach (BattleSeat old in seats)
        {
            if (old.local) continue;
            if (old.unit != null) Destroy(old.unit.gameObject);
            if (old.hand != null) Destroy(old.hand.gameObject);
        }
        seats.Clear();

        me = new BattleSeat
        {
            index = NextLocalSeat, local = true, unit = player, hand = handManager,
            character = GameManager.Instance != null ? GameManager.Instance.Character : null,
            name = player != null ? player.unitName : "",
        };
        me.team = IsDuel ? me.index : 0;
        if (player != null) player.isPlayer = true;
        handManager.seat = me.index;
        handManager.headless = false;
        seats.Add(me);

        List<BattleSeat> allies = NextAllies;
        NextAllies = null;
        NextLocalSeat = 0;
        if (allies != null)
        {
            int n = 0;
            foreach (BattleSeat a in allies)
            {
                if (a == null || a.index == me.index) continue;
                a.local = false;
                a.team = IsDuel ? a.index : 0;
                a.unit = SpawnAlly(a, player, n++);
                GameObject handGo = new GameObject("Hand " + a.name);
                handGo.transform.SetParent(transform, false);
                a.hand = handGo.AddComponent<HandManager>();
                a.hand.headless = true;
                a.hand.seat = a.index;
                a.hand.handLimit = handManager.handLimit;
                seats.Add(a);
            }
        }
        seats.Sort((x, y) => x.index.CompareTo(y.index));
    }

    /// <summary>동료 유닛: 내 캐릭터 옆(조금 뒤, 안쪽 · 바깥쪽 번갈아)에 2D 그림으로 세운다</summary>
    private Unit SpawnAlly(BattleSeat seat, Unit player, int order)
    {
        Vector3 basePos = player != null ? player.transform.position : Vector3.zero;
        // 첫 동료는 뒤쪽 깊이 · 왼쪽으로 크게 비켜서(내 캐릭터에 가리지 않게), 둘째는 앞쪽에
        Vector3 pos = basePos + (order % 2 == 0 ? new Vector3(-2.1f, 0f, 1.5f) : new Vector3(-1.3f, 0f, -1.7f));
        if (IsDuel) pos = new Vector3(Mathf.Abs(basePos.x) > 1f ? -basePos.x : 3.6f, 0f, basePos.z);   // 대전: 상대는 맞은편 (적 자리)
        pos.y = spriteGroundY;

        GameObject go = new GameObject("Ally " + seat.name);
        go.transform.position = pos;
        SpriteCharacter sc = go.AddComponent<SpriteCharacter>();
        SpriteCharacter mine = player != null ? player.GetComponent<SpriteCharacter>() : null;
        Color tint = seat.character != null ? seat.character.themeColor : Color.white;
        string look = seat.character != null ? seat.character.characterName : seat.name;
        Illustrator.CharacterArt art = Illustrator.Character(look, tint);
        sc.Setup(art.idle, mine != null ? mine.height : 2f, Color.white);
        sc.poses = art.poses;

        Unit unit = go.AddComponent<Unit>();
        int maxHp = seat.maxHp > 0 ? seat.maxHp : seat.character != null ? seat.character.maxHp : 60;
        unit.Init(seat.name, maxHp, null, seat.character != null ? seat.character.resistance : null);
        unit.RestoreVitals(maxHp, seat.hp > 0 ? seat.hp : maxHp);
        unit.isPlayer = !IsDuel;            // 대전의 상대는 화면에서 적처럼 (규칙은 isPlayer를 보지 않는다 — 편 번호로)
        if (IsDuel) unit.slotNumber = 1;    // 머리 위 [1] · 숫자 키 1
        unit.kindName = look;
        unit.RememberBodyColor();
        unit.CaptureHome();
        return unit;
    }

    /// <summary>유닛(플레이어) 그림이 비어 있으면 자동 일러스트를 입힌다 (한 번만 — 이미 그림이 있으면 그대로)</summary>
    public static void DressUnit(Unit unit, bool redraw = false)
    {
        if (unit == null) return;
        SpriteCharacter sc = unit.GetComponent<SpriteCharacter>();
        if (sc == null || (sc.sprite != null && !redraw)) return;
        if (redraw) sc.poses = null;   // 다른 캐릭터로 바꿔 입는다 — 예전 자세 그림을 버린다

        Illustrator.CharacterArt gen = Illustrator.Character(unit.unitName, sc.tint);
        PoseSprites poses = sc.poses != null && !sc.poses.IsEmpty ? sc.poses : gen.poses;
        sc.Setup(gen.idle, sc.height, Color.white);
        sc.poses = poses;
        unit.RememberBodyColor();   // 피격 깜빡임 뒤 예전 실루엣 색으로 돌아가지 않게
    }

    private List<DeckEntry> GetPlayerDeck()
    {
        // 무대가 덱 오버라이드를 갖고 있으면 그것을, 아니면 보유 덱을 사용
        if (stage.deckOverride != null && stage.deckOverride.Count > 0)
        {
            List<DeckEntry> list = new List<DeckEntry>();
            foreach (CardData card in stage.deckOverride)
            {
                if (card != null) list.Add(new DeckEntry(card, false, 0));
            }
            return list;
        }
        return GameManager.Instance.OwnedDeck;
    }

    private IEnumerator BattleStartRoutine()
    {
        LogTitle($"무대 [{stage.stageName}] 시작");
        if (IsDuel) Log($"<color={UITheme.HexBrass}>대전</color>: 둘 다 몰래 계획하고, 둘 다 내면 상대의 칸이 드러나며 시계가 돈다. 같은 시각에 시작한 맞물림의 선공은 라운드마다 번갈아.");
        yield return new WaitForSeconds(0.6f);
        StartPlayerTurn();
    }

    // ─────────────────────────── 라운드 흐름 (시계판) ───────────────────────────
    //
    // 한 라운드 = 시계판 한 바퀴 (1시 ~ 12시).
    //  1) 계획: 적의 행동이 시계판에 미리 보인다. 나는 태엽판을 원하는 시각에 놓는다.
    //  2) 진행: 시곗바늘이 1시부터 돈다. 시계판 한 칸 = 주사위 하나.
    //     - 같은 칸에 내 주사위와 적 주사위가 있으면 → 그 주사위끼리 맞물림 (먼저 시작한 행동이 공격자)
    //     - 상대 주사위가 없는 칸의 공격 주사위 → 일방 공격 / 수비 주사위 → 아무 일 없음
    //  3) 12시가 지나면 다음 라운드.

    /// <summary>새 라운드의 계획 단계 시작</summary>
    private void StartPlayerTurn()
    {
        if (CheckBattleEnd()) return;

        // 새 라운드: 지난 라운드의 탄력/풀림 등은 사라지고, "다음 턴 n"으로 대기 중이던 상태이상이 들어온다
        foreach (BattleSeat seat in seats) if (seat.Alive) seat.unit.ActivatePendingStatus();
        foreach (Unit e in enemies)
        {
            if (e.IsAlive) e.ActivatePendingStatus();
        }

        // 과열: 라운드가 시작될 때 타오르고 절반으로 식는다 (이걸로 쓰러질 수도 있다)
        ApplyBurn();
        if (CheckBattleEnd()) return;
        diceRolled.Clear();   // [연쇄]는 라운드마다 처음부터 센다

        round++;
        ApplyRoundStartTraits();

        Phase = BattlePhase.PlayerTurn;
        CurrentHour = 0;
        foreach (BattleSeat seat in seats)
        {
            // 물: 지난 라운드에 쓰지 않은 기력이 물로 고인다
            if (seat.Alive && seat.UsesWater && round > 1 && seat.ki > 0)
            {
                int pooled = AddWater(seat, seat.ki);
                if (pooled > 0)
                {
                    Log($"<color=#7fc8f0>{seat.unit.unitName}: 남은 기력 {seat.ki}이(가) 물로 고였다</color> (물 {seat.water}/{seat.MaxWater})");
                    if (clashFx) StatusPopup(seat.unit, $"물 +{pooled}", waterColor);
                }
            }
            // 탄창: 빈 채로 라운드를 맞으면 다시 가득 채운다 (한 발이라도 남았으면 그대로)
            if (seat.Alive && seat.UsesBullets && seat.bullets <= 0)
            {
                LoadBullets(seat, seat.MaxBullets);
                Log($"<color=#ffb066>{seat.unit.unitName}: 빈 탄창을 다시 채웠다</color> (탄 {seat.bullets}/{seat.MaxBullets})");
                if (clashFx) StatusPopup(seat.unit, "탄창 교체", bulletColor);
            }
            // 신내림은 한 라운드만. 지난 라운드에 방울이 다 울렸으면 이번 라운드가 신내림
            if (seat.UsesBells)
            {
                seat.trance = false;
                if (seat.Alive && seat.trancePending) BeginTrance(seat);
            }
            seat.ki = seat.MaxKi + seat.pendingKi;   // 라운드마다 최대치까지 다시 찬다 (남은 기력은 넘어가지 않는다)
            seat.pendingKi = 0;
            seat.actions.Clear();
            seat.queuedInstants.Clear();
            if (seat.Alive && seat.hand != null) seat.hand.RefillHand();
            if (seat.focus == null || !seat.focus.IsAlive) seat.focus = FirstAliveFoe(seat);
        }

        // 라운드 시작 부품 (태엽 거미 등): 적 행동을 정하기 전에 — 여기서 쓰러진 적이 행동을 남기지 않게, 마지막 적이면 바로 승리
        RunItemHook(item => item.onRoundStart != null, item => item.onRoundStart(this));
        if (CheckBattleEnd()) return;

        foreach (Unit e in enemies) SetDayNight(e, false);   // 낮밤형: 새 라운드 = 아침
        ClockReversed = RewindActive();                         // 역행: 계획 중에도 시계판이 거꾸로 돌 것을 알려 준다
        RollEnemyActions();
        foreach (BattleSeat seat in seats)
            if (seat.focus == null || !seat.focus.IsAlive) seat.focus = FirstAliveFoe(seat);
        plan.Clear();
        planFocus = me.focus;
        WaitingForOthers = false;
        TimelineChanged();
        UpdateHUD();
        Sfx.Play(SfxId.RoundStart);   // "N라운드" 띠는 PhaseBanner가 띄운다
        LogTitle("계획: 태엽판을 고르고 적을 클릭해 놓는다 (정밀 이상은 시계판에서 시각을 고른다)");

        if (Lockstep)
        {
            MultiBattle.RoundStarted(round, StateHash());
            if (!me.Alive) BeginWaiting();   // 쓰러진 사람은 놓을 것이 없다 — 바로 빈 commit
        }
    }

    /// <summary>
    /// 적마다 이번 라운드에 쓸 태엽판과 시각을 정해서 시계판과 머리 위 상태창에 보여준다.
    /// 같은 적의 행동끼리는 겹치지 않는다 (다른 적과는 겹칠 수 있음).
    /// </summary>
    private void RollEnemyActions()
    {
        enemyActions.Clear();
        foreach (Unit e in enemies)
        {
            if (!e.IsAlive) continue;

            int count = Mathf.Max(1, e.actionsPerRound);
            if (e.behavior == EnemyBehavior.Berserker && e.Hp * 2 <= e.MaxHp)
            {
                count++;   // 광폭형: 체력이 절반 이하면 한 번 더 움직인다
                Log($"{e.unitName}이(가) 날뛴다! 이번 라운드 행동 +1");
                if (clashFx) StatusPopup(e, "광폭! 행동 +1", overwindColor);
            }

            // [포식] 뱃속에 남은 태엽판만, 한 라운드에 같은 장을 두 번 고르지 않게
            bool glutton = e.TraitN(EnemyTrait.Glutton) > 0;
            List<CardData> belly = glutton ? new List<CardData>(e.personalDeck) : null;
            if (glutton && belly.Count == 0)
            {
                Log($"<color={UITheme.HexEnemy}>{e.unitName}</color>의 뱃속이 텅 비었다. 굶주려 아무것도 못 한다");
                continue;
            }

            for (int n = 0; n < count; n++)
            {
                CardInstance card;
                if (glutton)
                {
                    if (belly.Count == 0) break;
                    int pick = BattleRng.Range(0, belly.Count);
                    card = new CardInstance(belly[pick]);
                    belly.RemoveAt(pick);
                }
                else if (e.behavior == EnemyBehavior.DayNight) card = PickDayNightCard(e, n % 2 == 0);   // 낮밤형: 공격 하나 · 수비 하나 번갈아
                else card = PickEnemyCard(e);
                if (card == null) break;

                int length = TimedAction.LengthOf(card.data);
                Unit aim = IsMulti ? PickSeatTarget() : playerUnit;   // 여럿이면 노릴 사람을 공용 난수로
                TimedAction spot = null;
                for (int attempt = 0; attempt < 20 && spot == null; attempt++)
                {
                    int hour = e.behavior == EnemyBehavior.DayNight ? PickDayNightHour(card.data, length, attempt) : PickEnemyHour(e, length, attempt);
                    spot = EnemySpot(e, card, hour, length, aim);
                }
                // 번번이 겹쳤으면 처음부터 훑어 아무 빈 시각에 (행동이 조용히 사라지지 않게)
                for (int hour = 1; hour <= ClockHours - length + 1 && spot == null; hour++) spot = EnemySpot(e, card, hour, length, aim);
                if (spot != null) enemyActions.Add(spot);
            }
        }
        enemyActions.Sort((a, b) => a.hour.CompareTo(b.hour));
        RefreshIntentLabels();
    }

    /// <summary>이 시각에 놓은 적의 행동 (같은 적의 다른 행동과 겹치면 null)</summary>
    private TimedAction EnemySpot(Unit e, CardInstance card, int hour, int length, Unit aim)
    {
        TimedAction a = new TimedAction { owner = e, card = card, hour = hour, length = length, target = aim };
        return enemyActions.Exists(o => o.owner == e && o.Overlaps(a)) ? null : a;
    }

    // ─────────────────────────── 역행 (시간 영감) ───────────────────────────
    // [역행] 특성을 가진 적이 살아 있으면 그 라운드의 시계는 거꾸로 돈다: 12시 → 1시.
    // 여러 칸을 차지하는 태엽판은 마지막 칸이 먼저 굴러간다 (시간이 되감기므로).

    /// <summary>이번 라운드의 시계가 거꾸로 도는가 (계획 단계에서도 시계판이 미리 알려 준다)</summary>
    public bool ClockReversed { get; private set; }

    private bool RewindActive()
    {
        return enemies.Exists(e => e != null && e.IsAlive && e.TraitN(EnemyTrait.Rewind) > 0);
    }

    /// <summary>이 행동이 이번 진행에서 h시에 시작되는가 (역행이면 끝 칸이 시작)</summary>
    private bool StartsAt(TimedAction a, int h)
    {
        return (ClockReversed ? a.EndHour : a.hour) == h;
    }

    /// <summary>둘 중 이번 진행에서 먼저 시작한 행동이 a인가 (같으면 true)</summary>
    private bool StartedFirst(TimedAction a, TimedAction b)
    {
        return ClockReversed ? a.EndHour >= b.EndHour : a.hour <= b.hour;
    }

    private static readonly Color rewindColor = UITheme.Fx.Rewind;

    /// <summary>역행 시작 연출: 바늘이 거꾸로 두 바퀴 돌고, 시간 영감이 시간을 되감는다</summary>
    private IEnumerator RewindIntroRoutine()
    {
        Unit elder = enemies.Find(e => e != null && e.IsAlive && e.TraitN(EnemyTrait.Rewind) > 0);
        Log($"<color=#{ColorUtility.ToHtmlStringRGB(rewindColor)}><b>{(elder != null ? elder.unitName + ": " : "")}시간이 거꾸로 흐른다!</b> 이번 라운드는 12시부터 1시로</color>");
        ClockDial.PlayRewind(1.3f);
        ClashBanner.Show("역행", "시간이 거꾸로 흐른다  ·  12시 → 1시", rewindColor);
        Sfx.Play(SfxId.Overwind, 0.9f);
        StagePostFX.Punch(0.8f);

        BattleCamera cam = BattleCamera.Instance;
        if (elder != null)
        {
            if (cam != null) cam.Focus(elder);
            elder.PlayAnim("Rewind");   // 3D 모델에 Rewind 클립이 있으면 (없으면 조용히 무시)
            EnemyBarks.Say(elder, BarkKind.Attack);
        }
        Vector3 at = elder != null ? elder.transform.position : Vector3.zero;
        // 바깥으로 퍼지던 고리가 거꾸로 빨려 든다 + 초침 소리가 거꾸로 빨라진다
        for (int i = 0; i < 8; i++)
        {
            FxQuad.Spawn(ImpactFX.RingTexture(), at + Vector3.up * 0.05f, rewindColor, 0.3f, Vector2.one * (7f - i * 0.6f), Vector2.one * 0.4f, 0f, 0f, true);
            if (elder != null) ClashSpark.Burst(at + Vector3.up * 1.6f, rewindColor, 6, 2f);
            Sfx.Play(SfxId.Tick, 0.5f + i * 0.05f, 0.08f);
            StageBackdrop.Impact(0.15f + i * 0.05f);
            if (cam != null) cam.Shake(0.03f + i * 0.015f, 0.15f);
            yield return new WaitForSeconds(0.16f - i * 0.012f);
        }
        FxLight.Spawn(at + Vector3.up * 1.6f, rewindColor, 6f, 14f, 0.7f);
        Sfx.Play(SfxId.Chime, 0.9f, 0f);
        yield return new WaitForSeconds(0.25f);
        if (cam != null) cam.Release();
    }

    // ─────────────────────────── 낮밤형 ───────────────────────────
    // 아침(1~6시)에는 공격 태엽판을, 밤(7~12시)에는 수비 태엽판을 놓는다. 7시가 되면 밤의 모습으로 바뀌고
    // 다음 라운드 아침에 낮의 모습으로 돌아온다 (그림 · 말풍선). 위력 차이는 태엽판의 [아침] · [밤] 효과가 낸다.

    public const int NightStartHour = 7;

    /// <summary>공격 칸이 수비 칸보다 많은 태엽판인가</summary>
    private static bool IsAttackCard(CardData c)
    {
        int atk = 0, def = 0;
        if (c != null && c.diceList != null)
            foreach (DiceData d in c.diceList) { if (d == null) continue; if (d.diceType == DiceType.Attack) atk++; else def++; }
        return atk >= def;
    }

    private CardInstance PickDayNightCard(Unit e, bool attack)
    {
        if (e.personalDeck == null || e.personalDeck.Count == 0) return null;
        List<CardData> pool = e.personalDeck.FindAll(c => c != null && IsAttackCard(c) == attack);
        if (pool.Count == 0) pool = e.personalDeck;
        return new CardInstance(pool[BattleRng.Range(0, pool.Count)]);
    }

    /// <summary>공격 태엽판은 아침(1~6시) 안에, 수비 태엽판은 밤(7~12시) 안에서 시작 시각을 고른다</summary>
    private int PickDayNightHour(CardData card, int length, int attempt)
    {
        int maxStart = Mathf.Max(1, ClockHours - length + 1);
        if (attempt >= 12) return BattleRng.Range(1, maxStart + 1);
        bool attack = IsAttackCard(card);
        int lo = attack ? 1 : NightStartHour;
        int hi = attack ? Mathf.Max(1, NightStartHour - length) : maxStart;
        return BattleRng.Range(lo, Mathf.Max(lo, hi) + 1);
    }

    /// <summary>낮밤형 적의 모습을 바꾼다 (night = 밤). 이미 그 모습이면 아무 일 없음</summary>
    private void SetDayNight(Unit u, bool night)
    {
        if (u == null || !u.IsAlive || u.behavior != EnemyBehavior.DayNight || u.nightForm == night) return;
        u.nightForm = night;
        if (u.enemyData != null)
        {
            SpriteCharacter sc = u.GetComponent<SpriteCharacter>();
            if (sc != null)
            {
                Illustrator.CharacterArt art = Illustrator.Character(EnemyPainter.NightName(u.enemyData.enemyName, night), u.enemyData.tintColor);
                sc.SwapArt(art.idle, art.poses);
            }
        }
        Color col = night ? UITheme.Fx.Night : UITheme.Fx.Dawn;
        Log($"<color=#{ColorUtility.ToHtmlStringRGB(col)}>{u.unitName}: {(night ? "밤이 왔다: 수비형" : "아침이 밝았다: 공격형")}</color>");
        if (clashFx)
        {
            StatusPopup(u, night ? "밤: 수비형" : "아침: 공격형", col);
            ClashSpark.Burst(u.transform.position + Vector3.up * 1.4f, col, 22, 4f);
            Sfx.Play(night ? SfxId.Guard : SfxId.Buff, 0.7f);
        }
    }

    /// <summary>행동 유형에 따라 태엽판을 놓을 시작 시각을 고른다. 자리가 계속 겹치면(attempt가 커지면) 아무 시각.</summary>
    private int PickEnemyHour(Unit e, int length, int attempt)
    {
        int maxStart = Mathf.Max(1, ClockHours - length + 1);
        int anyHour = BattleRng.Range(1, maxStart + 1);
        if (attempt >= 12) return anyHour;

        EnemyBehavior b = e.behavior;
        if (b == EnemyBehavior.Pendulum) b = round % 2 == 1 ? EnemyBehavior.Rusher : EnemyBehavior.Lurker;

        switch (b)
        {
            case EnemyBehavior.Rusher:
                return BattleRng.Range(1, Mathf.Min(4, maxStart) + 1);

            case EnemyBehavior.Lurker:
                return BattleRng.Range(Mathf.Max(1, maxStart - 3), maxStart + 1);

            case EnemyBehavior.Chimer:
                List<int> chimes = new List<int>();
                for (int h = 3; h <= maxStart; h += 3) chimes.Add(h);
                return chimes.Count > 0 ? chimes[BattleRng.Range(0, chimes.Count)] : anyHour;

            default:
                return anyHour;
        }
    }

    /// <summary>이번에 쓸 태엽판 — 순서형은 덱을 위에서부터 차례대로, 나머지는 무작위.</summary>
    private CardInstance PickEnemyCard(Unit e)
    {
        if (e.behavior != EnemyBehavior.Pattern || e.personalDeck == null || e.personalDeck.Count == 0)
            return GetRandomEnemyCard(e);

        CardData data = e.personalDeck[e.patternStep % e.personalDeck.Count];
        e.patternStep++;
        return new CardInstance(data);
    }

    /// <summary>라운드가 시작될 때 걸리는 적 특성 (껍질 · 자가 수리 · 녹 기운 · 무리 · 감김)</summary>
    private void ApplyRoundStartTraits()
    {
        foreach (Unit e in enemies)
        {
            if (e == null || !e.IsAlive) continue;
            foreach (EnemyTraitEntry entry in new List<EnemyTraitEntry>(e.AllTraits()))
            {
            int n = entry.amount;
            string traitName = EnemyTypeInfo.Name(entry.trait);

            switch (entry.trait)
            {
                case EnemyTrait.Shell:
                    e.AddStatus(StatusType.Plating, n, false);
                    Log($"  [{traitName}] {e.unitName} 철갑 {n}");
                    if (clashFx) StatusPopup(e, $"철갑 +{n}", platingColor);
                    break;

                case EnemyTrait.Regen:
                    int healed = e.Heal(n);
                    if (healed <= 0) break;
                    Log($"  [{traitName}] {e.unitName} 체력 +{healed}");
                    if (clashFx) StatusPopup(e, $"+{healed}", healPopupColor);
                    break;

                case EnemyTrait.RustAura:
                {
                    Unit victim = PickSeatTarget();
                    if (victim == null || !victim.IsAlive) break;
                    victim.AddRust(n, false);
                    Log($"  [{traitName}] {e.unitName} → {victim.unitName} 녹 {n}");
                    if (clashFx) StatusPopup(victim, $"녹 +{n}", rustPopupColor);
                    break;
                }

                case EnemyTrait.Pack:
                    if (!enemies.Exists(o => o != null && o != e && o.IsAlive)) break;
                    e.AddStatus(StatusType.Strength, n, false);
                    Log($"  [{traitName}] {e.unitName} 탄력 {n}");
                    if (clashFx) StatusPopup(e, $"탄력 +{n}", statusBuffColor);
                    break;

                case EnemyTrait.Winding:
                    int wound = Mathf.Min(EnemyTypeInfo.WindingCap, (round - 1) / EnemyTypeInfo.WindingInterval * n);
                    if (wound <= 0) break;
                    e.AddStatus(StatusType.Strength, wound, false);
                    Log($"  [{traitName}] {e.unitName} 탄력 {wound}");
                    if (clashFx) StatusPopup(e, $"감김! 탄력 +{wound}", statusBuffColor);
                    break;

                case EnemyTrait.Guardian:
                    Unit ward = null;
                    foreach (Unit o in enemies)
                        if (o != null && o != e && o.IsAlive && o.Hp < o.MaxHp && (ward == null || (float)o.Hp / o.MaxHp < (float)ward.Hp / ward.MaxHp)) ward = o;
                    if (ward == null) ward = e;
                    ward.AddStatus(StatusType.Plating, n, false);
                    Log($"  [{traitName}] {e.unitName} → {ward.unitName} 철갑 {n}");
                    if (clashFx) StatusPopup(ward, $"수호 철갑 +{n}", platingColor);
                    break;

                case EnemyTrait.Hex:
                {
                    Unit victim = PickSeatTarget();
                    if (victim == null || !victim.IsAlive) break;
                    victim.AddStatus(StatusType.Feeble, n, false);
                    Log($"  [{traitName}] {e.unitName} → {victim.unitName} 풀림 {n}");
                    if (clashFx) StatusPopup(victim, $"저주 풀림 +{n}", statusDebuffColor);
                    break;
                }
            }
            }
        }
    }

    /// <summary>적 머리 위 상태창에 "다음에 발동할 행동"을 보여준다.</summary>
    private void RefreshIntentLabels()
    {
        foreach (Unit e in enemies)
        {
            UnitStatusLabel label = UnitStatusLabel.AttachTo(e);
            if (label == null) continue;

            TimedAction next = enemyActions.Find(a => a.owner == e && !a.resolved);
            if (next != null && e.IsAlive) label.SetIntent(next.HourLabel(), next.card.data);
            else label.ClearIntent();
        }
    }

    /// <summary>이 유닛이 이번 라운드에 시계판에 올린 행동 (시각 순). 정보창용.</summary>
    public List<TimedAction> GetActionsOf(Unit unit)
    {
        List<TimedAction> list = new List<TimedAction>();
        if (unit == null) return list;
        BattleSeat seat = SeatOf(unit);
        list.AddRange((seat != null ? seat.actions : enemyActions).FindAll(a => a.owner == unit));
        list.Sort((a, b) => a.hour.CompareTo(b.hour));
        return list;
    }

    /// <summary>'시계 진행' 버튼 (기존 턴 종료 버튼)에 연결해서 사용.</summary>
    public void EndPlayerTurn()
    {
        if (Phase != BattlePhase.PlayerTurn || IsBusy) return;
        CancelPendingCard();
        ClockDial.Close();
        if (Lockstep) { BeginWaiting(); return; }   // 멀티: 내 계획을 보내고 모두를 기다린다
        // 동료 자리 중 자동으로 움직이는 자리는 지금 놓는다 (자리 순서대로 — 모두에게 같은 결과)
        foreach (BattleSeat seat in seats)
            if (!seat.local && seat.ai && seat.Alive) AutoPlace(seat, false);
        StartCoroutine(ClockRoutine());
    }

    // ─────────────────────────── 멀티: 라운드 맞추기 ───────────────────────────

    /// <summary>내 계획(놓은 순서 그대로)을 commit으로 보내고 기다린다</summary>
    private void BeginWaiting()
    {
        if (WaitingForOthers) return;
        WaitingForOthers = true;
        IsBusy = true;

        List<NetCmd> cmds = new List<NetCmd>();
        foreach (PlanStep s in plan)
        {
            cmds.Add(new NetCmd
            {
                card = s.card.uid,
                hour = s.action != null ? s.action.hour : 0,
                target = s.action != null && s.action.target != null ? s.action.target.slotNumber : 0,
            });
        }
        MultiBattle.Commit(round, cmds.ToArray(), me.focus != null ? me.focus.slotNumber : 0);
        LogTitle("다른 플레이어를 기다린다");
        UpdateHUD();
    }

    /// <summary>이번 라운드에 commit을 내야 하는 자리 (살아 있고 사람이 조종하는 자리)</summary>
    public List<int> SeatsToCommit()
    {
        List<int> list = new List<int>();
        foreach (BattleSeat s in seats) if (s.Alive && !s.ai) list.Add(s.index);
        return list;
    }

    private Unit EnemyBySlot(int slot)
    {
        if (slot <= 0) return null;
        Unit u = enemies.Find(e => e != null && e.IsAlive && e.slotNumber == slot);
        return u != null ? u : enemies.Find(e => e != null && e.slotNumber == slot);
    }

    /// <summary>
    /// 모두의 commit이 모였다 (MultiBattle이 부른다 — 모든 컴퓨터가 같은 순서로 같은 값을 받는다).
    /// 내 계획을 거꾸로 되돌려 라운드 시작 상태로 만든 뒤, 자리 순서대로 입력을 다시 넣고, 줄 세운 즉발을 터뜨리고, 시계를 돌린다.
    /// auto(끊긴 사람 · 방장이 대신 낸 것)이거나 commit이 없는 자리는 자동 배치.
    /// </summary>
    public void ApplyCommits(Dictionary<int, NetPayload> commits)
    {
        if (!WaitingForOthers || Phase != BattlePhase.PlayerTurn) return;

        replaying = true;
        try
        {
            // 1) 내 계획을 되돌린다 (놓은 반대 순서로 — 기력 · 물 · 손패가 라운드 시작과 같아진다)
            List<PlanStep> undo = new List<PlanStep>(plan);
            for (int i = undo.Count - 1; i >= 0; i--) UndoStep(undo[i]);
            plan.Clear();
            me.focus = planFocus;

            // 2) 자리 순서대로 같은 입력
            foreach (BattleSeat seat in seats)
            {
                if (!seat.Alive) continue;
                NetPayload p;
                commits.TryGetValue(seat.index, out p);
                if (p != null && p.choice > 0)
                {
                    Unit f = FoeBySlot(seat, p.choice);
                    if (f != null && f.IsAlive) seat.focus = f;
                }
                if (p == null || p.text == "auto" || seat.ai)
                {
                    AutoPlace(seat, false);
                    continue;
                }
                if (p.cmds == null) continue;
                foreach (NetCmd c in p.cmds)
                {
                    CardInstance card = seat.hand.FindInHand(c.card);
                    if (card == null || card.data == null)
                    {
                        Debug.LogWarning($"[멀티] 자리 {seat.index}의 손패에 {c.card}번 카드가 없다 — 어긋남");
                        MultiBattle.ReportDesync($"{seat.name}의 {c.card}번 카드를 찾지 못했다");
                        continue;
                    }
                    if (c.hour <= 0) QueueInstant(seat, card);
                    else PlaceCard(seat, card, c.hour, FoeBySlot(seat, c.target), true);
                }
            }
        }
        finally { replaying = false; }

        // 3) 줄 세운 즉발: 자리 순서대로
        foreach (BattleSeat seat in seats)
        {
            foreach (CardInstance card in new List<CardInstance>(seat.queuedInstants))
            {
                if (Phase == BattlePhase.End || !seat.Alive) break;
                UseInstant(seat, card, false);
            }
            seat.queuedInstants.Clear();
        }

        WaitingForOthers = false;
        TimelineChanged();
        UpdateHUD();
        if (Phase == BattlePhase.End) return;   // 즉발로 전투가 끝났다
        StartCoroutine(ClockRoutine());
    }

    private void UndoStep(PlanStep s)
    {
        if (s.action != null) { Unplace(s.action); return; }
        me.ki += s.card.data.cost - s.waterPaid - s.kiGained;
        me.water += s.waterPaid;
        me.queuedInstants.Remove(s.card);
        me.hand.ReturnToHand(s.card);
    }

    /// <summary>멀티의 즉발: 비용과 기력 회복은 지금, 나머지 효과는 시계가 돌기 직전에 자리 순서대로</summary>
    private void QueueInstant(BattleSeat seat, CardInstance card)
    {
        int waterPaid = Pay(seat, card.data.cost);
        seat.hand.ReserveCard(card);
        int gained = 0;
        if (card.data.instantEffects != null)
            foreach (DiceEffect fx in card.data.instantEffects)
                if (fx != null && fx.effect == DiceEffectType.RecoverKi) gained += fx.amount;
        seat.ki += gained;
        seat.queuedInstants.Add(card);
        if (seat.local && !replaying)
        {
            plan.Add(new PlanStep { card = card, waterPaid = waterPaid, kiGained = gained });
            Sfx.Play(SfxId.CardPlace);
            Log($"<color=#ffe08a>◆ 즉발 [{card.data.cardName}]</color>: 시계가 돌기 직전에 발동한다" + (gained > 0 ? $" (기력 +{gained}은 지금)" : ""));
        }
        TimelineChanged();
        UpdateHUD();
    }

    /// <summary>라운드 시작 상태 요약 (모두가 같아야 한다): 체력 · 기력 · 물 · 손패 수 · 장력 · 적의 계획</summary>
    public string StateText()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append('r').Append(round).Append(" t").Append(teamTension[0]).Append('/').Append(teamTension[1]);
        foreach (BattleSeat s in seats)
            sb.Append(" | s").Append(s.index).Append(' ').Append(s.unit != null ? s.unit.Hp : -1)
              .Append(" k").Append(s.ki).Append(" w").Append(s.water).Append(" b").Append(s.bullets).Append(" r").Append(s.bells).Append(s.trance ? "T" : s.trancePending ? "P" : "").Append(" c").Append(s.unit != null ? s.unit.Curse : 0).Append(" h").Append(s.hand != null ? s.hand.Hand.Count : -1);
        foreach (Unit e in enemies)
            if (e != null) sb.Append(" | e").Append(e.slotNumber).Append(' ').Append(e.Hp).Append(" c").Append(e.Curse);
        foreach (TimedAction a in enemyActions)
            sb.Append(" | ").Append(a.owner != null ? a.owner.slotNumber : 0).Append('@').Append(a.hour).Append(a.card != null && a.card.data != null ? a.card.data.cardName : "?")
              .Append('>').Append(SeatOf(a.target) != null ? SeatOf(a.target).index : -1);
        return sb.ToString();
    }

    private string StateHash()
    {
        uint h = 2166136261;   // FNV-1a (string.GetHashCode는 실행마다 달라질 수 있다)
        foreach (char c in StateText()) { h ^= c; h *= 16777619; }
        return h.ToString("x8");
    }

    /// <summary>
    /// 시곗바늘이 1시부터 12시까지 돈다. 시계판 한 칸 = 주사위 하나.
    /// 각 시각마다: 그 시각에 시작하는 행동의 [사용시] 발동 → 그 칸의 주사위끼리 맞붙음 → 끝나는 행동 정리.
    /// </summary>
    private IEnumerator ClockRoutine()
    {
        Phase = BattlePhase.EnemyTurn;
        IsBusy = true;
        stalled = 0f;
        GameTime.ClockRunning = true;   // 배속은 시계가 도는 동안만 (멀티도 괜찮다: 결과는 빠르기와 상관없고, commit은 라운드 번호로 맞춘다)
        UpdateHUD();
        LogTitle("시계 진행");
        Sfx.Play(SfxId.ClockStart);
        nextDieBonus.Clear();
        destroyNextDie.Clear();
        cardPower.Clear();

        if (clashFx && showDiceDisplay) ClashStage.Ensure();   // 맞물림 무대 (이 라운드 동안)

        // [역행]: 시계가 거꾸로 돈다 (12시 → 1시). 여러 칸 태엽판은 마지막 칸부터 굴러간다
        ClockReversed = RewindActive();
        if (ClockReversed && clashFx) yield return StartCoroutine(RewindIntroRoutine());

        int idle = 0;   // 이어진 빈 시각 수
        for (int step = 0; step < ClockHours; step++)
        {
            int h = ClockReversed ? ClockHours - step : step + 1;
            CurrentHour = h;
            stalled = 0f;
            TimelineChanged();
            UpdateHUD();
            foreach (Unit e in enemies) SetDayNight(e, IsNightHour(h));   // 낮밤형: 밤 칸이면 밤의 모습 (역행이면 밤부터)
            bool busy = false;
            foreach (TimedAction a in AllActions()) if (a.Covers(h)) { busy = true; break; }
            Sfx.Play(busy ? SfxId.Tock : SfxId.Tick, busy ? 0.9f : 0.6f, 0.02f);   // 초침 소리 (행동이 있는 시각은 묵직하게)
            if (h % 3 == 0) Sfx.Play(SfxId.Chime, 0.45f, 0f);                       // 정각의 종
            // 빈 시각이 이어지면 점점 빨리 넘어간다 (아무 일도 없는 동안 기다리게 하지 않는다)
            idle = busy ? 0 : idle + 1;
            yield return new WaitForSeconds(busy ? Mathf.Max(hourTickTime, busyHourTime) : idle <= 1 ? emptyHourTime : emptyHourTime * 0.4f);

            // 1) 이 시각에 시작하는 행동: [사용시] 효과 + 맞물림 무대에 태엽판 세우기 (내 흡수 태엽판은 뒤틀림 판정)
            List<TimedAction> starting = enemyActions.FindAll(a => StartsAt(a, h));
            foreach (BattleSeat seat in seats) starting.AddRange(seat.actions.FindAll(a => StartsAt(a, h)));
            foreach (TimedAction a in starting)
            {
                if (!a.owner.IsAlive) continue;
                stalled = 0f;
                BattleSeat aSeat = SeatOf(a.owner);
                if (aSeat != null && CheckCorruption(aSeat, a.card)) { EndRound(); yield break; }

                Unit opponent = aSeat != null ? AliveTargetFor(a) : FoeTargetOf(a);
                if (clashFx && opponent != null && IsHighlight(a.owner, a.card.data))
                    yield return StartCoroutine(BossHighlightRoutine(a.owner, a.card.data));   // 보스 하이라이트 기술
                else if (clashFx && opponent != null && SkillCutIn.IsSpecial(a.card.data))
                    yield return StartCoroutine(SpecialCardRoutine(a.owner, a.card.data));
                // 태엽판 고유 연출 (시작)
                if (clashFx && opponent != null && CardSignatures.Has(a.card.data))
                    yield return StartCoroutine(CardSignatures.OnStart(this, a.owner, opponent, a.card.data));
                // [포식] 삼킨 태엽을 가시로 뱉는다 (그 태엽판은 뱃속에서 사라진다)
                if (opponent != null && !a.owner.isPlayer && a.owner.TraitN(EnemyTrait.Glutton) > 0)
                    yield return StartCoroutine(GluttonSpitRoutine(a.owner, opponent, a.card.data));
                if (CheckBattleEnd()) { EndRound(); yield break; }   // 가시에 쓰러졌으면 여기서 끝
                if (opponent != null) TriggerCardUse(a.owner, opponent, a.card.data);
                if (aSeat == null) AddTension(0, 1);                      // 장력: 적이 태엽판(스킬)을 쓸 때마다 한 눈금
                else if (IsDuel) AddTension(1 - TeamIndex(aSeat), 1);    // 대전: 상대가 쓸 때마다 내 편에
            }
            yield return StartCoroutine(StagePlatesRoutine(starting, h));

            // 2) 이 칸의 주사위끼리 맞붙는다
            yield return StartCoroutine(ResolveHourRoutine(h));
            if (CheckBattleEnd()) { EndRound(); yield break; }

            // 3) 이 시각에 끝나는 행동 정리 (쓴 태엽판은 버림패로)
            foreach (TimedAction a in AllActions())
            {
                if ((ClockReversed ? a.hour : a.EndHour) == h) FinishAction(a);
            }

            // 다음 칸에 할 일이 없는 유닛은 제자리로 돌아간다 (이어서 싸우는 유닛은 그 자리에 남음)
            yield return StartCoroutine(ReturnIdleUnitsRoutine(ClockReversed ? h - 1 : h + 1));
            RefreshIntentLabels();
            TimelineChanged();
        }

        EndRound();
        yield return new WaitForSeconds(0.4f);
        StartPlayerTurn();
    }

    /// <summary>
    /// 한 시각(칸)의 주사위 대결.
    /// - 내 주사위는 그 칸의 적 주사위 하나와 맞물림 (노리는 적의 것이 있으면 그것, 없으면 아무 적).
    /// - 맞물림 상대가 없는 공격 주사위는 일방 공격, 상대가 없는 수비 주사위는 아무 일도 없다.
    /// </summary>
    /// <summary>
    /// 이 시각에 내 칸과 맞물림을 겨룰 적의 칸: 노리는 적의 칸이 있으면 그것, 없으면 그 시각의 아무 적 칸 (등급과 상관없이 — 맞물림이 쉽게 나게).
    /// 시계판의 맞물림 표시 · 맞물림 예측도 같은 규칙을 쓴다.
    /// </summary>
    private TimedAction PartnerAt(TimedAction mine, List<TimedAction> foes)
    {
        if (mine == null || foes == null || foes.Count == 0) return null;
        Unit aim = AliveTargetFor(mine);
        TimedAction partner = foes.Find(f => f.owner == aim);
        return partner ?? foes[0];
    }

    /// <summary>
    /// 이 시각의 짝: 자리 순서대로, 아직 짝이 없는 적 칸 중 하나와 맞물린다 (노린 적의 칸이 있으면 그것).
    /// 혼자면 PartnerAt과 같다. 돌려주는 사전: 적 칸 → 그와 맞물리는 플레이어 칸
    /// </summary>
    private Dictionary<TimedAction, TimedAction> PairHour(int h, List<TimedAction> foes, List<TimedAction> mines)
    {
        Dictionary<TimedAction, TimedAction> pairs = new Dictionary<TimedAction, TimedAction>();
        List<TimedAction> free = new List<TimedAction>(foes);
        foreach (TimedAction mine in mines)
        {
            TimedAction partner = PartnerAt(mine, free);
            if (partner == null) continue;
            pairs[partner] = mine;
            free.Remove(partner);
        }
        return pairs;
    }

    private IEnumerator ResolveHourRoutine(int h)
    {
        List<TimedAction> mines = new List<TimedAction>();
        List<TimedAction> foes = enemyActions.FindAll(a => a.Covers(h) && a.owner.IsAlive);
        foreach (BattleSeat seat in seats)
        {
            if (!seat.Alive) continue;
            TimedAction a = seat.actions.Find(x => x.Covers(h));
            if (a == null) continue;
            if (IsDuel && seat.team != 0) foes.Add(a);   // 대전: 1편의 칸이 '적 칸' 자리에 선다 (모든 컴퓨터가 같게)
            else mines.Add(a);
        }
        Dictionary<TimedAction, TimedAction> pairs = PairHour(h, foes, mines);

        foreach (TimedAction foe in foes)
        {
            if (!foe.owner.IsAlive) continue;

            if (pairs.TryGetValue(foe, out TimedAction mine))
            {
                if (!mine.owner.IsAlive) continue;
                bool ordered = !CanChooseTime(mine.card.data);   // 낮은 등급 태엽판과의 맞물림은 언제나 적이 먼저 친다
                Log($"<color={UITheme.HexBrass}>{h}시, 맞물림!</color> {foe.owner.unitName} ↔ {mine.owner.unitName}");
                // 먼저 시작한 행동이 공격자 (같은 시각에 시작했으면 적). 낮은 등급 태엽판과의 맞물림은 언제나 적이 먼저
                bool foeFirst = IsDuel ? DuelFoeFirst(foe, mine) : ordered || StartedFirst(foe, mine);
                if (foeFirst) yield return StartCoroutine(ExchangeRoutine(foe, mine, h, null));
                else yield return StartCoroutine(ExchangeRoutine(mine, foe, h, null));
            }
            else if (foe.DieAt(h) != null && foe.DieAt(h).diceType == DiceType.Attack)
            {
                Unit victim = FoeTargetOf(foe);
                if (victim == null) continue;
                Log($"<color={UITheme.HexBrass}>{h}시</color> {foe.owner.unitName}의 일방 공격! → {victim.unitName}");
                yield return StartCoroutine(ExchangeRoutine(foe, null, h, victim));
            }
        }

        foreach (TimedAction mine in mines)
        {
            if (pairs.ContainsValue(mine) || !mine.owner.IsAlive || mine.DieAt(h) == null || mine.DieAt(h).diceType != DiceType.Attack) continue;
            Unit target = AliveTargetFor(mine);
            if (target == null) continue;
            Log($"<color={UITheme.HexBrass}>{h}시</color> {mine.owner.unitName}의 일방 공격!");
            yield return StartCoroutine(ExchangeRoutine(mine, null, h, target));
        }
    }

    /// <summary>
    /// 주사위 한 쌍의 대결 (defAct가 null이면 loneTarget에게 일방 공격).
    /// 굴림 → 맞물림 무대의 주사위 연출 → 부딪힘 → 승패 적용 → 효과 발동.
    /// </summary>
    private IEnumerator ExchangeRoutine(TimedAction atkAct, TimedAction defAct, int hour, Unit loneTarget)
    {
        Unit attacker = atkAct.owner;
        Unit defender = defAct != null ? defAct.owner : loneTarget;
        if (defender == null || !attacker.IsAlive || !defender.IsAlive) yield break;
        stalled = 0f;

        DiceData atkDie = atkAct.DieAt(hour);
        DiceData defDie = defAct != null ? defAct.DieAt(hour) : null;

        // 연출: 카메라가 맞는 쪽에 살짝 다가가고, 두 캐릭터가 서로를 바라본다
        if (BattleCamera.Instance != null) BattleCamera.Instance.Focus(defender, attacker);
        attacker.FaceTowards(defender.transform.position);
        defender.FaceTowards(attacker.transform.position);

        // 연출: 서로에게 다가간다 (맞물림 = 둘 다 가운데로, 일방 공격 = 공격자만 상대 앞으로)
        yield return StartCoroutine(ApproachRoutine(attacker, defender, defAct != null, WillShoot(attacker, atkDie) || WillShoot(defender, defDie)));

        // [상대의 다음 주사위 파괴]: 굴리기 전에 사라진다 (없는 주사위 = 자동 패배)
        atkDie = TryDestroyDie(attacker, atkDie);
        defDie = TryDestroyDie(defender, defDie);
        if (atkDie == null && defDie == null) yield break;

        if (atkDie != null && defDie != null && atkDie.diceType == DiceType.Defense && defDie.diceType == DiceType.Defense)
        {
            Log("  서로 막기만 하고 지나갔다.");
            yield break;
        }

        // 연출: 맞물림 무대에 두 태엽판이 선다 (이미 서 있는 판이면 그대로, 다른 판이면 갈아 끼운다)
        bool atkLeft = OnLeft(attacker, defender);
        ClashStage stage = clashFx && showDiceDisplay ? ClashStage.Ensure() : null;
        if (stage != null)
        {
            bool flipped = stage.Use(atkLeft, attacker, atkAct, atkAct.card.data, hour - atkAct.hour, ClockReversed);
            if (defAct != null) flipped |= stage.Use(!atkLeft, defender, defAct, defAct.card.data, hour - defAct.hour, ClockReversed);
            else stage.EmptyUnless(!atkLeft, defender);
            if (flipped) yield return new WaitForSeconds(ClashStage.FlipTime);
        }

        // 태엽판 고유 연출: 이 칸이 굴러가기 직전 (예: 열두 번의 타종 — 칸마다 종 3개)
        if (clashFx)
        {
            if (atkDie != null && CardSignatures.Has(atkAct.card.data))
                yield return StartCoroutine(CardSignatures.BeforeDie(this, attacker, defender, atkAct.card.data, hour - atkAct.hour, hour));
            if (defAct != null && defDie != null && CardSignatures.Has(defAct.card.data))
                yield return StartCoroutine(CardSignatures.BeforeDie(this, defender, attacker, defAct.card.data, hour - defAct.hour, hour));
        }

        int atkIndex = hour - atkAct.hour;
        int defIndex = defAct != null ? hour - defAct.hour : 0;

        // 주사위 굴림 (없는 쪽은 자동 패배). bonus = 회피·탄력·풀림 등으로 더해진 값 (무대의 주사위에 날아와 더해진다)
        fired.Clear();
        int atkBonus = 0, defBonus = 0;
        int atkRoll = atkDie != null ? ComputeRoll(attacker, defender, atkDie, defDie, hour, out atkBonus) : -1;
        int defRoll = defDie != null ? ComputeRoll(defender, attacker, defDie, atkDie, hour, out defBonus) : -1;

        string atkLabel = atkDie != null ? $"{DiceInfo.Name(atkDie.diceDetail)} {atkRoll}" : "-";
        string defLabel = defDie != null ? $"{DiceInfo.Name(defDie.diceDetail)} {defRoll}" : "-";
        Log($"{hour}시: {attacker.unitName}[{atkLabel}] vs {defender.unitName}[{defLabel}]");

        // 연출: 무대에서 두 주사위가 동시에 굴러 결과 눈에 멈춘다
        Sfx.Play(SfxId.DiceRoll);
        if (stage != null)
        {
            Coroutine atkSpin = StartCoroutine(stage.Roll(atkLeft, atkIndex, atkDie, atkRoll, atkBonus));
            Coroutine defSpin = defAct != null ? StartCoroutine(stage.Roll(!atkLeft, defIndex, defDie, defRoll, defBonus)) : null;
            yield return atkSpin;
            if (defSpin != null) yield return defSpin;

            // 주사위가 먼저 물러섰다가 달려들고, 캐릭터의 돌진이 뒤따라 같은 순간에 부딪힌다
            if (atkDie != null && defDie != null)
            {
                int l = atkLeft ? atkRoll : defRoll, r = atkLeft ? defRoll : atkRoll;
                StartCoroutine(stage.Collide(l == r ? ClashStage.Outcome.Tie : l > r ? ClashStage.Outcome.Win : ClashStage.Outcome.Lose));
                yield return new WaitForSeconds(Mathf.Max(0f, ClashStage.HitTime - lungeDuration * 0.4f));
            }
            else if (atkDie != null && atkDie.diceType == DiceType.Attack || defDie != null && defDie.diceType == DiceType.Attack)
            {
                StartCoroutine(stage.Strike(atkDie != null ? atkLeft : !atkLeft, atkDie != null ? defender : attacker));
                yield return new WaitForSeconds(Mathf.Max(0f, ClashStage.HitTime - lungeDuration * 0.4f));
            }
        }

        // 연출: 양쪽이 서로 부딪히고, 굴림 값이 머리 위에 뜬다
        if (clashFx)
            yield return StartCoroutine(ClashImpactRoutine(attacker, atkDie, atkRoll, atkBonus,
                                                          defender, defDie, defRoll, defBonus,
                                                          atkDie != null ? atkAct.card.data : null,
                                                          defDie != null && defAct != null ? defAct.card.data : null));

        ShowClashBanner(attacker, atkDie, atkRoll, defender, defDie, defRoll);

        if (atkRoll == defRoll)
        {
            // 동점은 양쪽 모두 무효
            Log("동점! 양쪽 칸 모두 무효.");
            if (clashFx) yield return StartCoroutine(TieFxRoutine(attacker, defender));
        }
        else if (atkRoll > defRoll)
        {
            bool hit = ApplyDie(attacker, defender, atkDie, atkRoll);
            ResolveDieEffects(attacker, atkDie, defender, defDie, hit);
            if (clashFx) yield return StartCoroutine(OutcomeFxRoutine(attacker, defender, atkDie, atkRoll, atkAct.card.data, atkIndex));
        }
        else
        {
            bool hit = ApplyDie(defender, attacker, defDie, defRoll);
            ResolveDieEffects(defender, defDie, attacker, atkDie, hit);
            if (clashFx) yield return StartCoroutine(OutcomeFxRoutine(defender, attacker, defDie, defRoll, defAct != null ? defAct.card.data : null, defIndex));
        }
        if (stage != null) stage.PutAway();
    }

    /// <summary>맞물림 무대에서 u가 왼쪽에 서는가 (화면에 서 있는 자리 그대로)</summary>
    private static bool OnLeft(Unit u, Unit foe)
    {
        Camera cam = Camera.main;
        if (cam == null) return u.HomePosition.x < foe.HomePosition.x;
        return cam.WorldToViewportPoint(u.HomePosition).x <= cam.WorldToViewportPoint(foe.HomePosition).x;
    }

    /// <summary>
    /// 이 시각에 시작하는 태엽판을 무대에 세운다. 한쪽에 여럿이면 첫 판만 (나머지는 제 차례의 맞물림에서 갈아 끼운다).
    /// 새 판이 섰으면 뒤집혀 나오는 동안 기다린다.
    /// </summary>
    private IEnumerator StagePlatesRoutine(List<TimedAction> starting, int hour)
    {
        if (!clashFx || !showDiceDisplay) yield break;
        bool flipped = false, leftDone = false, rightDone = false;
        foreach (TimedAction a in starting)
        {
            if (!a.owner.IsAlive) continue;
            Unit foe = SeatOf(a.owner) != null ? AliveTargetFor(a) : FoeTargetOf(a);
            if (foe == null) continue;
            bool onLeft = OnLeft(a.owner, foe);
            if (onLeft ? leftDone : rightDone) continue;
            if (onLeft) leftDone = true; else rightDone = true;
            flipped |= ClashStage.Ensure().Use(onLeft, a.owner, a, a.card.data, hour - a.hour, ClockReversed);
        }
        if (flipped) yield return new WaitForSeconds(ClashStage.FlipTime);
    }

    // ─────────────────────────── 장력 / 회피 보상 ───────────────────────────

    private static readonly Color tensionColor = UITheme.Fx.Tension;

    /// <summary>장력을 올린다. 단계가 오르면 알림.</summary>
    private void AddTension(int team, int amount)
    {
        int max = Mathf.Max(1, tensionPerStage) * MaxTensionStage;
        team = Mathf.Clamp(team, 0, 1);
        if (amount <= 0 || teamTension[team] >= max) return;

        int before = TensionStage;
        teamTension[team] = Mathf.Min(max, teamTension[team] + amount);
        if (team != TeamIndex(me)) return;   // 대전: 상대 편 장력은 조용히
        if (TensionStage > before)
        {
            Log($"<color={UITheme.HexTension}>장력 {TensionStage}단계!</color> 장력이 필요한 태엽판을 쓸 수 있다");
            TensionGauge.Pulse();
            Sfx.Play(SfxId.Tension);
            if (StageLighting.Instance != null) StageLighting.Instance.SetEmotion(TensionStage);   // 장력이 오를수록 무대 조명이 달아오른다
            if (clashFx && playerUnit != null) StatusPopup(playerUnit, $"장력 {TensionStage}단계!", tensionColor);
        }
        UpdateHUD();
    }

    /// <summary>부품 등 전투 밖의 효과가 장력을 올려 줄 때 쓴다</summary>
    public void GrantTension(int amount) { AddTension(TeamIndex(ItemOwner), amount); }

    /// <summary>
    /// 시계판의 아침 · 밤: 1~6시 = 아침, 7~12시 = 밤 (한 라운드 안에서 아침이 지나고 밤이 온다).
    /// 태엽판의 [아침] · [밤] 칸과 아침 · 밤 부품이 굴리는 칸의 시각으로 이 값을 본다.
    /// </summary>
    public static bool IsNightHour(int hour) { return hour >= 7; }

    public static string TimeOfHour(int hour) { return IsNightHour(hour) ? "밤" : "아침"; }

    /// <summary>이 태엽판에 필요한 장력이 지금 쌓여 있는가</summary>
    public bool HasTensionFor(CardData card) { return HasTensionFor(me, card); }

    private bool HasTensionFor(BattleSeat seat, CardData card)
    {
        return card == null || card.requireTension <= TensionStageOf(seat);
    }

    // ─────────────────────────── 맞물림 이동 연출 ───────────────────────────

    [Header("맞물림 이동 연출")]
    [Tooltip("맞물림을 할 때 두 캐릭터 사이에 남기는 거리")]
    public float clashGap = 1.6f;
    [Tooltip("일방 공격 때 공격자가 상대 앞에 서는 거리")]
    public float strikeGap = 1.3f;
    [Tooltip("총을 쏘는 칸이 있을 때 두 캐릭터 사이의 거리")]
    public float shotGap = 2.8f;
    [Tooltip("다가가는 / 돌아가는 시간(초)")]
    public float approachTime = 0.22f;

    /// <summary>
    /// 맞물림: 두 캐릭터가 각자의 자리 사이 가운데로 걸어 나와 clashGap만큼 떨어져 선다.
    /// 일방 공격: 공격자만 상대의 지금 위치 앞까지 다가간다.
    /// 이미 그 자리에 있으면 움직이지 않는다 (같은 상대와 연달아 싸울 때).
    /// </summary>
    private IEnumerator ApproachRoutine(Unit attacker, Unit defender, bool clash, bool apart = false)
    {
        float clashGap = apart ? shotGap : this.clashGap, strikeGap = apart ? shotGap : this.strikeGap;
        Vector3 aHome = attacker.HomePosition, dHome = defender.HomePosition;
        Vector3 dir = dHome - aHome;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) yield break;
        dir.Normalize();

        Coroutine aMove = null, dMove = null;
        if (clash)
        {
            Vector3 mid = (aHome + dHome) * 0.5f;
            Vector3 aSpot = mid - dir * clashGap * 0.5f;
            Vector3 dSpot = mid + dir * clashGap * 0.5f;
            aSpot.y = attacker.transform.position.y;
            dSpot.y = defender.transform.position.y;
            aMove = MoveIfFar(attacker, aSpot);
            dMove = MoveIfFar(defender, dSpot);
        }
        else
        {
            Vector3 toward = defender.transform.position - attacker.transform.position;
            toward.y = 0f;
            Vector3 spot = defender.transform.position - (toward.sqrMagnitude > 0.0001f ? toward.normalized : dir) * strikeGap;
            spot.y = attacker.transform.position.y;
            aMove = MoveIfFar(attacker, spot);
        }
        if (aMove != null) yield return aMove;
        if (dMove != null) yield return dMove;
    }

    private Coroutine MoveIfFar(Unit unit, Vector3 spot)
    {
        if ((unit.transform.position - spot).sqrMagnitude < 0.01f) return null;
        return StartCoroutine(unit.MoveToRoutine(spot, approachTime));
    }

    /// <summary>nextHour 칸에 주사위가 없는 유닛(살아 있는)은 제자리로 돌아간다. 모두 동시에.</summary>
    private IEnumerator ReturnIdleUnitsRoutine(int nextHour)
    {
        List<Coroutine> moves = new List<Coroutine>();
        List<Unit> units = new List<Unit>(enemies);
        units.AddRange(SeatUnits());

        foreach (Unit u in units)
        {
            if (u == null || !u.IsAlive) continue;
            BattleSeat uSeat = SeatOf(u);
            bool busyNext = nextHour <= ClockHours &&
                            (uSeat != null ? uSeat.actions : enemyActions).Exists(a => a.owner == u && a.Covers(nextHour));
            if (busyNext) continue;

            Vector3 home = u.HomePosition;
            home.y = u.transform.position.y;
            Coroutine c = MoveIfFar(u, home);
            if (c != null) moves.Add(c);
        }
        foreach (Coroutine c in moves) yield return c;

        // 제자리로 돌아오면 다시 상대 진영을 바라본다
        if (moves.Count > 0) FaceOpponents();
    }

    private IEnumerable<TimedAction> AllActions()
    {
        foreach (TimedAction a in enemyActions) yield return a;
        foreach (BattleSeat seat in seats)
            foreach (TimedAction a in seat.actions) yield return a;
    }

    /// <summary>행동이 끝남: 무대의 판을 거두고, 내 태엽판은 버림패로.</summary>
    private void FinishAction(TimedAction a)
    {
        if (a.resolved) return;
        a.resolved = true;

        // 이 태엽판에 걸린 위력은 여기까지 (같은 태엽판 두 장은 에셋 하나를 나눠 써서, 남기면 다음 장이 또 받는다)
        if (a.card != null && a.card.data != null && a.card.data.diceList != null)
            foreach (DiceData d in a.card.data.diceList) if (d != null) cardPower.Remove((a.owner, d));

        // 바로 다음 시각에 또 쓸 태엽판이 있으면 무대의 판을 남겨 둔다 (그 판이 떨어지고 새 판이 나온다)
        int next = ClockReversed ? CurrentHour - 1 : CurrentHour + 1;
        bool more = a.owner.IsAlive && new List<TimedAction>(AllActions()).Exists(x => x.owner == a.owner && !x.resolved && StartsAt(x, next));
        ClashStage.Release(a, more);
        BattleSeat seat = SeatOf(a.owner);
        if (seat != null && seat.hand != null && seat.hand.DiscardReserved(a.card))
            Log($"  [{a.card.data.cardName}] 소멸. 이번 전투에선 다시 안 나온다");
    }

    /// <summary>라운드 정리 (12시가 지났거나 전투가 끝남)</summary>
    private void EndRound()
    {
        if (Phase != BattlePhase.End) StopClockTime();   // 전투가 끝났으면 EndBattle이 이미 했다 (방금 시작한 막타의 느려짐을 지우지 않게)
        CardSignatures.ClearAll();   // 고유 연출 소품 정리
        // 싸우다 멈춘 자리에 남지 않게 살아 있는 유닛은 제자리로 (다음 무대에서 이 위치가 기준점이 되므로)
        List<Unit> units = new List<Unit>(enemies);
        units.AddRange(SeatUnits());
        foreach (Unit u in units)
        {
            if (u == null || !u.IsAlive) continue;
            Vector3 home = u.HomePosition;
            home.y = u.transform.position.y;
            u.transform.position = home;
        }

        foreach (TimedAction a in new List<TimedAction>(AllActions())) FinishAction(a);
        ClashStage.Close();
        enemyActions.Clear();
        foreach (BattleSeat seat in seats) seat.actions.Clear();
        nextDieBonus.Clear();
        destroyNextDie.Clear();
        cardPower.Clear();
        CurrentHour = 0;
        IsBusy = false;
        if (BattleCamera.Instance != null) BattleCamera.Instance.Release();
        TimelineChanged();
    }

    private Unit AliveTargetFor(TimedAction action)
    {
        if (action.target != null && action.target.IsAlive) return action.target;
        BattleSeat seat = SeatOf(action.owner);
        Unit focus = seat != null ? seat.focus : FocusTarget;
        if (focus != null && focus.IsAlive) return focus;
        return FirstAliveFoe(seat);
    }

    private Unit FirstAliveEnemy()
    {
        return enemies.Find(e => e != null && e.IsAlive);
    }

    // ─────────────────────────── 태엽판 배치 ───────────────────────────

    private bool targetHinted;

    /// <summary>손패 카드 클릭 (HandManager가 연결해줌). 선택 상태로 만들고 시각/적 클릭을 기다린다.</summary>
    public void OnCardClicked(CardView view)
    {
        if (Phase != BattlePhase.PlayerTurn || IsBusy) return;

        CardInstance card = view.BoundCard;
        if (card == null || card.data == null) return;

        if (!HasTensionFor(card.data)) { Warn($"장력 {card.data.requireTension}단계가 되어야 쓸 수 있다"); return; }
        if (!CanAfford(card.data.cost)) { Warn(UsesWater ? "기력과 물이 모자라다" : "기력이 모자라다"); return; }

        if (pendingCard == card) { CancelPendingCard(); return; }   // 다시 클릭 = 선택 취소

        if (card.data.instant)
        {
            CancelPendingCard();
            if (Lockstep) QueueInstant(me, card);   // 멀티: 시계가 돌기 직전에 자리 순서대로 (계획 중 서로의 화면이 어긋나지 않게)
            else UseInstant(card);
            return;
        }

        CancelPendingCard();
        pendingCard = card;
        view.SetSelected(true);

        if (!CanChooseTime(card.data))
        {
            // 낮은 등급: 시각은 고르지 않는다 — 적을 누르면 빈 시각 아무 데나 (적이 하나뿐이면 바로)
            List<Unit> alive = FoesOf(playerUnit).FindAll(e => e != null && e.IsAlive);
            if (alive.Count == 1) { OnUnitClicked(alive[0]); return; }
            TimelineChanged();
            Log($"[{card.data.cardName}] 노릴 적을 클릭한다. 숫자 키도 되고, 태엽판을 다시 누르면 취소.");
            if (!targetHinted) { targetHinted = true; PauseMenu.Toast("노릴 적을 고른다"); }   // 전투마다 한 번만 (매번 뜨면 거슬린다)
            return;
        }

        ClockDial.Open();   // 높은 등급: 적의 시각이 보이는 시계판을 화면 가운데로
        TimelineChanged();
        Log($"[{card.data.cardName}] ({TimedAction.LengthOf(card.data)}칸) 시계판의 시각을 클릭한다. 적을 클릭하면 그 적의 칸에 맞추고, 태엽판을 다시 누르면 취소.");
    }

    /// <summary>
    /// 유닛 클릭 (Unit이 호출).
    /// 적 클릭: 일방 공격 대상으로 지정. 태엽판을 고른 상태면 그 적의 다음 행동에 맞부딪히는 시각에 자동 배치.
    /// </summary>
    public void OnUnitClicked(Unit unit)
    {
        if (Phase != BattlePhase.PlayerTurn || IsBusy) return;
        if (unit == null || !unit.IsAlive || unit.isPlayer) return;

        FocusTarget = unit;
        TimelineChanged();

        if (pendingCard == null)
        {
            Log($"대상 지정: [{unit.slotNumber}] {unit.unitName} (이후 놓는 태엽판이 이 적을 노린다)");
            return;
        }

        // 적을 누르면 (등급과 상관없이) 그 적의 다음 행동과 겹치는 빈 시각에 놓는다 → 맞물림이 쉽게 난다.
        // 겹칠 자리가 없으면 가장 이른 빈 시각. 시각을 직접 골라 놓는 건 여전히 정밀 이상만.
        int length = TimedAction.LengthOf(pendingCard.data);
        int hour = FindHourAgainst(me, unit, length);
        if (hour < 0)
        {
            Warn("시계판에 놓을 자리가 없다");
            if (!CanChooseTime(pendingCard.data)) { CancelPendingCard(); TimelineChanged(); }   // 고른 채로 남으면 놓은 태엽판을 회수할 수도 없다
            return;
        }
        PlaceCard(me, pendingCard, hour, unit);
    }

    /// <summary>시계판의 시각 칸 클릭 (ClockDial이 호출). 태엽판을 골랐으면 배치, 아니면 그 칸의 내 행동을 회수.</summary>
    public void OnHourClicked(int hour)
    {
        if (Phase != BattlePhase.PlayerTurn || IsBusy) return;

        if (pendingCard != null)
        {
            if (!CanChooseTime(pendingCard.data))
            {
                Warn($"{DiceInfo.RarityName(timeChoiceRarity)} 이상만 시각을 고른다. 노릴 적을 클릭한다");
                return;
            }
            int length = TimedAction.LengthOf(pendingCard.data);
            if (!CanPlace(me, hour, length))
            {
                Warn(hour + length - 1 > ClockHours
                    ? $"{hour}시부터는 {length}칸이 들어가지 않는다"
                    : "이미 놓은 태엽판과 겹친다");
                return;
            }
            PlaceCard(me, pendingCard, hour, null);
            return;
        }

        TimedAction placed = playerActions.Find(a => a.Covers(hour));
        if (placed != null) Unplace(placed);
    }

    /// <summary>hour부터 length칸에 내 행동을 놓을 수 있는가 (12시를 넘지 않고, 내 다른 행동과 겹치지 않음)</summary>
    public bool CanPlace(int hour, int length) { return CanPlace(me, hour, length); }

    private static bool CanPlace(BattleSeat seat, int hour, int length)
    {
        if (seat == null || hour < 1 || hour + length - 1 > ClockHours) return false;
        TimedAction probe = new TimedAction { hour = hour, length = length };
        return !seat.actions.Exists(a => a.Overlaps(probe));
    }

    /// <summary>
    /// 그 적의 이번 라운드 행동 모두와 견주어, 아직 아무도 맞서지 않은 칸을 가장 많이 막는 빈 시각 (같으면 그 행동과 시작이 가까운 쪽).
    /// 그래서 첫 행동을 막고 나면 다음 태엽판은 두 번째 행동으로 간다.
    /// 막을 칸이 없으면 가장 먼저 도는 빈 시각 (역행이면 늦은 시각), 그것도 없으면 -1.
    /// </summary>
    private int FindHourAgainst(BattleSeat seat, Unit enemy, int length)
    {
        List<TimedAction> open = enemyActions.FindAll(a => a.owner == enemy && !a.resolved);
        int best = -1, bestOverlap = 0, bestDistance = int.MaxValue;
        int last = ClockHours - length + 1;
        for (int i = 1; i <= last; i++)
        {
            int h = ClockReversed ? last + 1 - i : i;   // 먼저 도는 시각부터
            if (!CanPlace(seat, h, length)) continue;
            if (best < 0) best = h;

            int overlap = 0, distance = int.MaxValue;
            foreach (TimedAction foe in open)
            {
                int hit = 0;
                for (int t = h; t < h + length; t++) if (foe.Covers(t) && !MetByOther(seat, enemy, t)) hit++;
                if (hit == 0) continue;
                overlap += hit;
                distance = Mathf.Min(distance, Mathf.Abs(h - foe.hour));
            }
            if (overlap > bestOverlap || (overlap == bestOverlap && overlap > 0 && distance < bestDistance))
            {
                best = h;
                bestOverlap = overlap;
                bestDistance = distance;
            }
        }
        return best;
    }

    /// <summary>다른 자리가 이미 이 시각에 그 적을 맞서고 있는가 (내 다른 태엽판의 칸은 CanPlace가 걸러 준다)</summary>
    private bool MetByOther(BattleSeat seat, Unit enemy, int hour)
    {
        foreach (BattleSeat o in seats)
            if (o != seat && o.actions.Exists(a => a.Covers(hour) && AliveTargetFor(a) == enemy)) return true;
        return false;
    }

    private void PlaceCard(BattleSeat seat, CardInstance card, int hour, Unit target, bool quiet = false)
    {
        if (seat.local)
        {
            CancelPendingCard();
            ClockDial.Close();   // 놓았으면 시계는 카드 뒤로 (다음 태엽판 고르기)
        }

        int waterPaid = Pay(seat, card.data.cost);
        Vector2? from = card.view != null ? (Vector2)card.view.transform.TransformPoint(((RectTransform)card.view.transform).rect.center) : (Vector2?)null;   // 손패에서 사라지기 전의 자리
        seat.hand.ReserveCard(card);
        if (seat.local && !replaying) Sfx.Play(SfxId.CardPlace);

        TimedAction action = new TimedAction
        {
            owner = seat.unit, card = card, hour = hour,
            length = TimedAction.LengthOf(card.data),
            target = target != null ? target : seat.focus,
            waterPaid = waterPaid,
        };
        seat.actions.Add(action);
        if (seat.local && !replaying) plan.Add(new PlanStep { card = card, action = action, waterPaid = waterPaid });
        if (seat.local && !replaying && from.HasValue) ClockDial.PlayBooking(action, from.Value);
        if (quiet || !seat.local) { TimelineChanged(); UpdateHUD(); return; }

        // 칸마다 적 주사위가 있으면 맞물림, 없으면 (공격 주사위라면) 일방 공격
        int clashes = 0;
        for (int t = action.hour; t <= action.EndHour; t++)
        {
            if (enemyActions.Exists(e => e.Covers(t) && e.owner.IsAlive)) clashes++;
        }
        if (!CanChooseTime(card.data))
            Log($"[{card.data.cardName}] → {(action.target != null ? action.target.unitName : "적")}에게. 놓은 순서대로 {action.HourLabel()}.");
        else
            Log(clashes > 0
                ? $"[{card.data.cardName}] → {action.HourLabel()} 배치. {action.length}칸 중 {clashes}칸에서 적 칸과 맞물림!"
                : $"[{card.data.cardName}] → {action.HourLabel()} 배치. 겹치는 적 칸이 없어 일방 공격.");

        TimelineChanged();
        UpdateHUD();
    }

    /// <summary>배치한 행동 회수: 기력 반환, 손패로 되돌림</summary>
    private void Unplace(TimedAction action)
    {
        BattleSeat seat = SeatOf(action.owner) ?? me;
        seat.actions.Remove(action);
        seat.ki += action.card.data.cost - action.waterPaid;
        seat.water = Mathf.Min(seat.MaxWater, seat.water + action.waterPaid);   // 그사이 즉발로 물을 채웠으면 넘칠 수 있다
        seat.hand.ReturnToHand(action.card);
        plan.RemoveAll(s => s.action == action);
        if (replaying) return;   // 맞추기 전에 되돌리는 중 — 조용히
        Sfx.Play(SfxId.CardReturn);
        Log($"회수:[{action.card.data.cardName}] (기력 {action.card.data.cost - action.waterPaid}" + (action.waterPaid > 0 ? $" · 물 {action.waterPaid}" : "") + " 반환)");
        TimelineChanged();
        UpdateHUD();
    }

    // ─────────────────────────── 즉발 태엽판 ───────────────────────────

    /// <summary>
    /// 즉발: 시계판에 놓지 않고 바로 쓴다 — 기력을 내고, 효과를 모두 발동하고, 버림패로 (소멸이면 사라진다).
    /// 대상은 지정해 둔 적 (없으면 첫 번째로 살아 있는 적). 기력 회복은 다음 라운드가 아니라 지금 바로 찬다.
    /// </summary>
    private void UseInstant(CardInstance card) { UseInstant(me, card, true); }

    /// <summary>즉발 태엽판 발동. pay = 비용을 지금 낸다 (멀티에서 미리 내고 줄 세워 둔 것은 false)</summary>
    private void UseInstant(BattleSeat seat, CardInstance card, bool pay)
    {
        CardData d = card.data;
        Unit self = seat.unit;
        Unit target = seat.focus != null && seat.focus.IsAlive ? seat.focus : FirstAliveFoe(seat);
        if (pay)
        {
            Pay(seat, d.cost);
            seat.hand.UseCard(card);
        }
        else seat.hand.DiscardReserved(card);
        Log($"<color=#ffe08a>◆ 즉발 [{d.cardName}]</color>" + (IsMulti ? $" ({self.unitName})" : ""));
        Sfx.Play(SfxId.CardPlace);
        if (clashFx && self != null)
        {
            Vector3 chest = self.transform.position + Vector3.up * 1f;
            Color flash = UITheme.Fx.Instant;
            ImpactFX.Guard(chest, flash);
            StatusPopup(self, $"즉발 · {d.cardName}", flash);
        }

        if (d.instantEffects != null)
        {
            foreach (DiceEffect fx in d.instantEffects)
            {
                if (fx == null) continue;
                if (fx.effect == DiceEffectType.RecoverKi)
                {
                    if (!pay) continue;     // 멀티: 줄 세울 때 이미 받았다
                    seat.ki += fx.amount;   // 즉발은 지금 바로 찬다
                    Log($"  기력 +{fx.amount}");
                    if (clashFx) StatusPopup(self, $"기력 +{fx.amount}", UITheme.Fx.Ki);
                    continue;
                }
                ApplyDiceEffect(self, target, fx);
            }
        }
        RunItemHook(item => item.onInstantUsed != null, item => item.onInstantUsed(this, d), seat);

        TimelineChanged();
        UpdateHUD();
        CheckBattleEnd();   // 즉발 피해로 마지막 적이 쓰러졌을 수도 있다
    }

    /// <summary>가진 부품 중 조건에 맞는 것의 효과를 차례로 (부품 하나가 틀려도 나머지는 돈다)</summary>
    /// <summary>
    /// 부품 효과를 자리마다 차례로 (부품 하나가 틀려도 나머지는 돈다). 도는 동안 PlayerUnit · DrawCards · 기력은 그 부품 주인의 것.
    /// only를 주면 그 자리의 부품만
    /// </summary>
    private void RunItemHook(System.Predicate<RunItem> has, System.Action<RunItem> run, BattleSeat only = null)
    {
        BattleSeat outer = itemSeat;   // 부품이 적을 쓰러뜨리면 이 함수가 겹쳐 불린다: 끝나면 바깥 부품의 주인으로 되돌린다
        foreach (BattleSeat seat in seats)
        {
            if (only != null && seat != only) continue;
            if (seat.unit == null || !seat.Alive && only == null) continue;
            itemSeat = seat;
            try
            {
                foreach (RunItem item in new List<RunItem>(seat.Items))
                {
                    if (item == null || !has(item)) continue;
                    try { run(item); }
                    catch (System.Exception e) { Debug.LogWarning($"부품 [{item.name}] 오류: {e.Message}"); }
                }
            }
            finally { itemSeat = outer; }
        }
    }

    private BattleSeat ItemOwner { get { return itemSeat ?? me; } }

    /// <summary>부품이 쓰는 기력 조작: 지금 기력 +n</summary>
    public void GainKiNow(int amount) { ItemOwner.ki += amount; UpdateHUD(); }
    /// <summary>부품이 쓰는 기력 조작: 다음 라운드 기력 +n</summary>
    public void GainKiNextRound(int amount) { ItemOwner.pendingKi += amount; UpdateHUD(); }
    /// <summary>부품이 쓰는 손패 조작</summary>
    public int DrawCards(int count) { return DrawFor(ItemOwner, count); }

    /// <summary>효과로 뽑기. 계획 중이면 바로 쓰고, 시계가 도는 동안(멀티는 모두의 계획이 모인 뒤)이면 다음 라운드 손패에 얹힌다</summary>
    private int DrawFor(BattleSeat seat, int count)
    {
        return seat.hand.DrawCards(count, Phase != BattlePhase.PlayerTurn || WaitingForOthers);
    }

    /// <summary>부품이 쓰는 추가 피해 (균열 · 철갑 적용). 실제 피해를 돌려준다</summary>
    public int ItemDamage(Unit target, int amount, string label)
    {
        int dealt = DealExtraDamage(target, amount, label, overwindColor);
        if (dealt > 0) CheckBattleEnd();
        return dealt;
    }
    /// <summary>이번 전투의 라운드 번호 (1부터)</summary>
    public int Round { get { return round; } }
    /// <summary>부품이 쓰는 표시: 머리 위 작은 글자 + 전투 기록</summary>
    public void ItemPopup(Unit unit, string text, string log)
    {
        if (!string.IsNullOrEmpty(log)) Log(log);
        if (clashFx && unit != null) StatusPopup(unit, text, statusBuffColor);
    }

    // ─────────────────────────── 자동 배치 ───────────────────────────

    private Button autoButton;
    private Text endTurnLabel, speedLabel;
    private float shownSpeed = -1f;

    /// <summary>[시계 진행] 버튼 바로 위에 [자동 배치 (A)] · 배속 버튼을 나란히 붙인다 (한 번만)</summary>
    private void EnsureAutoButton()
    {
        if (autoButton != null || endTurnButton == null) return;
        RectTransform end = (RectTransform)endTurnButton.transform;
        autoButton = UIBuilder.Button("AutoPlace", end.parent, "자동 배치 (A)", UITheme.InkSolid, 22);
        UITheme.StyleButton(autoButton, false, 22);
        Vector2 size = new Vector2(end.rect.width > 1f ? end.rect.width : end.sizeDelta.x, 52f);
        Vector2 at = end.anchoredPosition + new Vector2(0f, (end.rect.height > 1f ? end.rect.height : end.sizeDelta.y) * (1f - end.pivot.y) + size.y * end.pivot.y + 12f);
        // 두 버튼이 [시계 진행]의 폭을 나눠 쓴다 (자리 크기를 늘리지 않아 HUD 배치가 그대로다)
        const float speedWidth = 84f;
        float autoWidth = size.x - speedWidth - UITheme.S2;
        UIBuilder.Place((RectTransform)autoButton.transform, end.anchorMin, end.anchorMax, end.pivot,
            at - new Vector2((size.x - autoWidth) * end.pivot.x, 0f), new Vector2(autoWidth, size.y));
        autoButton.onClick.AddListener(AutoPlace);

        Button speedButton = UIBuilder.Button("Speed", end.parent, "1배", UITheme.InkSolid, 22);
        UITheme.StyleButton(speedButton, false, 22);
        UIBuilder.Place((RectTransform)speedButton.transform, end.anchorMin, end.anchorMax, end.pivot,
            at + new Vector2((size.x - speedWidth) * (1f - end.pivot.x), 0f), new Vector2(speedWidth, size.y));
        speedButton.onClick.AddListener(() => GameTime.NextSpeed());
        speedLabel = speedButton.GetComponentInChildren<Text>(true);
        shownSpeed = -1f;
        HoverHint.Attach(speedButton.gameObject, () => "시계가 도는 빠르기 (V)\nSpace를 누르고 있으면 더 빨리");

        // 누른 버튼이 선택된 채 남으면, 빨리 감기로 누른 Space가 라운드가 끝나자마자 [시계 진행]을 또 누른다
        endTurnButton.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    /// <summary>
    /// 손패를 남은 기력 안에서 알아서 시계판에 놓는다 (이미 놓은 것은 그대로 두고 빈 자리만 채운다).
    /// 기력에 견주어 값어치(PlacementValue)가 가장 큰 태엽판과 자리부터 하나씩. 남은 기력으로 놓을 것이 없을 때까지.
    /// 즉발은 쓰지 않는다 (되돌릴 수 없어서 직접 고르게)
    /// </summary>
    public void AutoPlace()
    {
        if (Phase != BattlePhase.PlayerTurn || IsBusy) return;
        CancelPendingCard();
        AutoPlace(me, true);
    }

    /// <summary>
    /// 태엽판을 hour시에 aim을 노리고 놓을 때의 값어치 (체력 1 = 100점. 정수로만 셈해서 어느 컴퓨터에서나 같다).
    /// 맞물리면 이긴 쪽만 제 효과를 낸다: 모든 눈을 견주어 (주는 피해 + 안 맞게 된 피해)의 평균을 낸다.
    /// 막을 것이 없는 수비 칸은 0이라, 공격이 오는 쪽으로 간다. 다친 적을 먼저 치면 앞으로 받을 피해가 준다
    /// </summary>
    private int PlacementValue(BattleSeat seat, CardData card, int hour, Unit aim)
    {
        if (card.diceList == null) return 0;
        int value = 0, bullets = seat.bullets;
        foreach (TimedAction a in seat.actions)
            if (a.hour < hour)
                foreach (DiceData d in a.card.data.diceList) if (d != null && HasEffect(d, DiceEffectType.Shot)) bullets--;

        for (int i = 0; i < card.diceList.Count; i++)
        {
            DiceData die = card.diceList[i];
            if (die == null) continue;
            int t = hour + i;
            TimedAction met = null;
            foreach (TimedAction a in enemyActions)
            {
                if (a.resolved || a.owner == null || !a.owner.IsAlive || !a.Covers(t) || a.DieAt(t) == null) continue;
                if (met == null || a.owner == aim && met.owner != aim) met = a;
            }
            if (met != null && MetByOther(seat, met.owner, t)) met = null;   // 동료가 이미 막는 칸

            DiceData other = met != null ? met.DieAt(t) : null;
            Unit foe = met != null ? met.owner : aim;
            bool attack = die.diceType == DiceType.Attack;
            int mine = RoughBonus(seat.unit, die, other, t, foe, seat.UsesBullets, bullets);
            if (seat.UsesBullets && HasEffect(die, DiceEffectType.Shot)) bullets--;
            RangeOf(seat.unit, die, 0, out int a0, out int a1);
            int won = 100;   // 이길 확률 (%)
            int dealt = 0;   // 주는 피해 (체력 1 = 100)

            if (other == null)
            {
                if (!attack) continue;
                dealt = Mathf.Max(0, (a0 + a1) * 50 + mine * 100);
            }
            else
            {
                bool threat = other.diceType == DiceType.Attack;
                if (!attack && !threat) continue;
                int theirs = RoughBonus(foe, other, die, t, seat.unit, false, 0);
                RangeOf(foe, other, 0, out int b0, out int b1);
                int count = 0, wins = 0, give = 0, spared = 0;
                for (int x = a0; x <= a1; x++)
                    for (int y = b0; y <= b1; y++)
                    {
                        int m = Mathf.Max(0, x + mine), f = Mathf.Max(0, y + theirs);
                        count++;
                        if (m > f) { wins++; give += m; }
                        if (m >= f) spared += f;   // 비겨도 맞지 않는다
                    }
                if (count == 0) continue;
                won = wins * 100 / count;
                if (attack) dealt = give * 100 / count;
                if (threat) value += spared * 100 / count * (seat.unit.Hp * 2 <= seat.unit.MaxHp ? 14 : 11) / 10;
            }
            if (attack && foe != null)
            {
                int hp = Mathf.Max(1, foe.Hp);
                dealt = Mathf.Min(dealt, hp * 100);
                value += dealt + dealt * 8 / hp;   // 쓰러뜨리는 데 가까워지는 값
            }

            if (die.effects == null) continue;
            foreach (DiceEffect fx in die.effects)
            {
                if (fx == null || fx.amount <= 0) continue;
                if (fx.trigger == DiceTrigger.OnUse) value += 80;
                else if (fx.trigger == DiceTrigger.OnHit || fx.trigger == DiceTrigger.OnClashWin) value += won * 8 / 10;
            }
        }
        return value;
    }

    /// <summary>자동 배치용 어림 보정: 굴려 보지 않아도 아는 것 가운데 자리와 상태에 달린 것만 (PreviewBonus의 간추린 꼴)</summary>
    private int RoughBonus(Unit self, DiceData mine, DiceData theirs, int hour, Unit foe, bool usesBullets, int bullets)
    {
        if (self == null) return 0;
        int bonus = self.powerBonus - self.CursePenalty;
        bonus += mine.diceType == DiceType.Attack ? self.GetStatus(StatusType.Strength) - self.GetStatus(StatusType.Feeble)
                                                  : self.GetStatus(StatusType.Endurance);
        if (mine.diceDetail == DiceDetail.Evade && theirs != null && theirs.diceType == DiceType.Attack) bonus += typeAdvantageBonus;
        if (hour % 3 == 0) bonus += self.TraitN(EnemyTrait.Punctual);
        if (IsNightHour(hour)) bonus += self.TraitN(EnemyTrait.Nocturnal);
        if (self.Hp * 2 <= self.MaxHp) bonus += self.TraitN(EnemyTrait.Enrage);
        if (theirs == null) bonus += self.TraitN(EnemyTrait.Ambush);
        if (mine.effects == null) return bonus;
        foreach (DiceEffect fx in mine.effects)
        {
            if (fx == null) continue;
            switch (fx.effect)
            {
                case DiceEffectType.OnTheHour: if (hour % 3 == 0) bonus += fx.amount; break;
                case DiceEffectType.Execute: if (foe != null && foe.Hp * 2 <= foe.MaxHp) bonus += fx.amount; break;
                case DiceEffectType.LastStand: if (self.Hp * 2 <= self.MaxHp) bonus += fx.amount; break;
                case DiceEffectType.Unopposed: if (theirs == null) bonus += fx.amount; break;
                case DiceEffectType.Dawn: if (!IsNightHour(hour)) bonus += fx.amount; break;
                case DiceEffectType.Dusk: if (IsNightHour(hour)) bonus += fx.amount; break;
                case DiceEffectType.Shot: if (SeatOf(self) == null) bonus += fx.amount; else if (usesBullets) bonus += ShotPower(fx.amount, bullets); break;
                case DiceEffectType.Empty: if (!usesBullets || bullets <= 0) bonus += fx.amount; break;
                case DiceEffectType.Grudge: if (foe != null) bonus += Mathf.Min(fx.amount, foe.Curse / 3); break;
            }
        }
        return bonus;
    }

    /// <summary>한 자리의 자동 배치 (동료 · 끊긴 사람 자리에도 쓴다 — 같은 상태면 어느 컴퓨터에서나 같은 결과)</summary>
    private void AutoPlace(BattleSeat seat, bool report)
    {
        Unit seatFocus = seat.focus != null && seat.focus.IsAlive ? seat.focus : FirstAliveFoe(seat);
        List<Unit> foes = FoesOf(seat.unit).FindAll(e => e != null && e.IsAlive);
        List<CardInstance> left = new List<CardInstance>(seat.hand.Hand);
        left.RemoveAll(c => c == null || c.data == null || c.data.instant);
        left.Sort((a, b) => a.uid.CompareTo(b.uid));   // 점수가 같으면 뽑은 순서 (모두에게 같은 순서로)

        int placed = 0;
        while (left.Count > 0)
        {
            CardInstance best = null;
            Unit bestTarget = null;
            int bestHour = -1, bestScore = int.MinValue;
            foreach (CardInstance card in left)
            {
                if (!CanAfford(seat, card.data.cost) || !HasTensionFor(seat, card.data)) continue;
                int length = TimedAction.LengthOf(card.data);
                bool free = CanChooseTime(card.data);
                foreach (Unit foe in foes)
                {
                    // 낮은 등급은 적을 직접 눌렀을 때와 같은 자리에만, 높은 등급은 모든 빈 시각을 견준다
                    int only = free ? -1 : FindHourAgainst(seat, foe, length);
                    if (!free && only < 0) continue;
                    for (int h = free ? 1 : only; h <= (free ? ClockHours - length + 1 : only); h++)
                    {
                        if (!CanPlace(seat, h, length)) continue;
                        // 100 = 묵은 태엽판을 비우고 새 태엽판을 받는 값
                        int score = (PlacementValue(seat, card.data, h, foe) + 100) * 20 / (card.data.cost * 20 + 7) * 2 + (foe == seatFocus ? 1 : 0);
                        if (score <= bestScore) continue;
                        bestScore = score;
                        best = card;
                        bestHour = h;
                        bestTarget = foe;
                    }
                }
            }
            if (best == null) break;
            PlaceCard(seat, best, bestHour, bestTarget, !report);
            left.Remove(best);
            placed++;
        }

        if (!report) { if (placed > 0) Log($"{seat.unit.unitName}: 태엽판 {placed}장을 놓았다"); return; }
        if (placed > 0) Log($"자동 배치: 태엽판 {placed}장을 놓았다. (칸을 누르면 회수)");
        else Warn("더 놓을 수 있는 태엽판이 없다");
    }

    /// <summary>지금 고른(배치 대기 중인) 태엽판. 없으면 null. 시계판 미리보기용.</summary>
    public CardData PendingCard { get { return pendingCard != null ? pendingCard.data : null; } }

    public IReadOnlyList<TimedAction> PlayerActions { get { return playerActions; } }
    public IReadOnlyList<TimedAction> EnemyActions
    {
        get
        {
            if (!IsDuel || me == null) return enemyActions;
            shownFoeActions.Clear();   // 대전: 상대 자리의 행동 (계획 중에는 비어 있다 — 둘 다 내면 드러난다)
            foreach (BattleSeat s in seats) if (s.team != me.team) shownFoeActions.AddRange(s.actions);
            return shownFoeActions;
        }
    }
    private readonly List<TimedAction> shownFoeActions = new List<TimedAction>();

    /// <summary>시계판 내용이 바뀔 때마다 1씩 오른다 (ClockDial이 다시 그릴지 판단)</summary>
    public int TimelineVersion { get; private set; }

    private void TimelineChanged() { TimelineVersion++; }

    /// <summary>흡수 카드(◈)의 뒤틀림 판정. 뒤틀림으로 전투가 끝났으면 true.</summary>
    private bool CheckCorruption(BattleSeat seat, CardInstance card)
    {
        Unit self = seat.unit;
        if (card.entry == null || !card.entry.absorbed || self == null || !self.IsAlive) return false;

        float chance = GameManager.Instance.CorruptionChance(card.entry.corruption);
        if (BattleRng.Value >= chance) return false;

        int damage = corruptionBaseDamage + Mathf.Max(0, card.entry.corruption - 1);
        Log($"뒤틀림! [{card.data.cardName}]에 남은 원한이 새어 나온다.");
        if (seat.local) PauseMenu.Toast($"뒤틀림! 삼킨 태엽판의 원한에 체력이 {damage} 줄었다", 2.2f);   // 까닭 없이 닳은 것처럼 보이지 않게
        self.TakeDamage(damage);
        if (clashFx) StatusPopup(self, $"뒤틀림 -{damage}", statusDebuffColor);
        Sfx.Play(SfxId.Corrupt);
        return CheckBattleEnd();
    }

    // ─────────────────────────── 맞물림(주사위 대결) ───────────────────────────

    private int RollBase(Unit self, DiceData die)
    {
        // 녹: 최댓값이 깎인다. int 오버로드는 상한 미포함이므로 +1 (최댓값도 나오도록)
        int max = self.RustedMax(die);
        if (max < die.maxRoll) Log($"  → {self.unitName}의 칸이 녹슬었다! 최댓값 {die.maxRoll} → {max}");
        self.WearRust();   // 굴릴 때마다 녹이 1 벗겨진다
        return BattleRng.Range(die.minRoll, max + 1);
    }

    private readonly Dictionary<Unit, int> diceRolled = new Dictionary<Unit, int>();   // 이번 라운드에 굴린 칸 수 ([연쇄]용)
    private static readonly Color burnColor = UITheme.Fx.Burn;

    /// <summary>과열이 붙은 유닛들이 타오른다 (철갑 · 균열과 무관한 고정 피해) → 과열은 절반으로</summary>
    private void ApplyBurn()
    {
        List<Unit> units = SeatUnits();
        units.AddRange(enemies);
        foreach (Unit u in units)
        {
            if (u == null || !u.IsAlive || u.Burn <= 0) continue;
            int heat = u.Burn;
            u.TakeDamage(heat);
            CountHit(u, heat);
            Sfx.Play(SfxId.Burn);
            u.CoolBurn();
            Log($"  과열! {u.unitName}이(가) 타오른다. 피해 {heat} (남은 과열 {u.Burn})");
            if (clashFx)
            {
                DamagePopup.Spawn(HeadPosition(u) + Vector3.up * 0.4f, $"과열 {heat}", burnColor, 1.1f);
                ClashSpark.Burst(u.transform.position + Vector3.up * 0.8f, burnColor, 16, 3.5f);
            }
        }
    }

    /// <summary>
    /// 주사위를 굴리고 보정을 적용한다. bonus = 기본 굴림에 더해진 총합 (음수 가능).
    /// 순서: 녹(최댓값 감소) → 정지(최솟값 고정) → 탄력/풀림/견고 → [다음 주사위 위력 +n] → 회피 보정
    /// </summary>
    // ─────────────────────────── 맞물림 결과 배너 · 맞물림 예측 ───────────────────────────

    /// <summary>맞물림마다 화면 위에 "맞물림 승리! 7 : 5 (탄력 +2)"처럼 결과와 까닭을 짧게 띄운다 (로그를 읽지 않아도 알게)</summary>
    private void ShowClashBanner(Unit attacker, DiceData atkDie, int atkRoll, Unit defender, DiceData defDie, int defRoll)
    {
        if (!clashFx || atkDie == null || defDie == null) return;
        Unit player = attacker == playerUnit ? attacker : defender == playerUnit ? defender : null;
        if (player == null) return;   // 동료의 맞물림은 배너 없이 (맞물림 무대로 보인다)
        bool pAtk = player == attacker;
        Unit foe = pAtk ? defender : attacker;
        int p = pAtk ? atkRoll : defRoll, e = pAtk ? defRoll : atkRoll;
        rollWhy.TryGetValue(player, out List<string> pWhy);
        rollWhy.TryGetValue(foe, out List<string> eWhy);

        if (p == e) ClashBanner.Show("동점", $"{p} : {e}  ·  양쪽 칸 모두 무효", UITheme.Gold);
        else if (p > e) ClashBanner.Show("맞물림 승리!", $"{p} : {e}{Reasons(pWhy, "")}", UITheme.Good);
        else ClashBanner.Show("맞물림 패배", $"{p} : {e}{Reasons(eWhy, "적 ")}", UITheme.Bad);
    }

    private static string Reasons(List<string> why, string prefix)
    {
        if (why == null || why.Count == 0) return "";
        return $"  ({prefix}{string.Join(", ", why.GetRange(0, Mathf.Min(3, why.Count)))})";
    }

    /// <summary>시계판의 한 칸에 놓일 내 칸(주사위)과 그 칸의 적 칸의 예상 대결</summary>
    public struct HourForecast
    {
        public DiceData mine, theirs;
        public Unit foe;
        public int myMin, myMax, foeMin, foeMax;   // 보정까지 더한 위력 범위
        public float win, tie;                     // 맞물림일 때 이길 / 비길 확률
        public string myWhy, foeWhy;               // 보정 까닭 ("회피 +2, 탄력 +1")
        public bool luck;                          // 운에 달린 효과가 있다 (도박 · 대박 · 모 아니면 도 …)
        public bool Clash { get { return mine != null && theirs != null && !(mine.diceType == DiceType.Defense && theirs.diceType == DiceType.Defense); } }
    }

    /// <summary>
    /// card를 start시에 놓았을 때 hour시의 예상 대결 (mine이 null이면 그 칸에 내 주사위가 없다).
    /// 실제 굴림(ComputeRoll)과 같은 보정을 쓰되, 굴려 봐야 아는 것(도박 · 대박 등)은 빼고 어느 쪽에 있든 luck으로 알린다.
    /// </summary>
    public HourForecast ForecastHour(CardData card, int start, int hour, Unit aim)
    {
        HourForecast f = new HourForecast();
        if (card == null || card.diceList == null || playerUnit == null) return f;
        int idx = hour - start;
        if (idx < 0 || idx >= card.diceList.Count) return f;
        f.mine = card.diceList[idx];
        if (f.mine == null) return f;

        if (aim == null || !aim.IsAlive) aim = FocusTarget;
        if (aim == null || !aim.IsAlive) aim = FirstAliveFoe(me);
        TimedAction partner = FoeActionAt(hour, aim);
        f.theirs = partner != null ? partner.DieAt(hour) : null;
        f.foe = partner != null ? partner.owner : null;

        List<string> myWhy = new List<string>(), foeWhy = new List<string>();
        previewBullets = BulletsAt(card, start, hour);
        List<KeyValuePair<int, CardData>> acts = PlannedActs(card, start, out bool placed);
        PlanState myPlan = PreviewPlan(card, start, hour, aim, acts, placed);
        // 맞서는 칸이 없으면 노린 적을 그대로 친다 ([마무리] · [원념]은 그 적을 본다)
        int myBonus = PreviewBonus(playerUnit, f.foe != null ? f.foe : aim, f.mine, f.theirs, hour, myPlan, myWhy, ref f.luck);
        RangeOf(playerUnit, f.mine, myPlan.rolled, out int a0, out int a1);
        f.myMin = Mathf.Max(0, a0 + myBonus); f.myMax = Mathf.Max(0, a1 + myBonus);
        f.myWhy = string.Join(", ", myWhy);

        if (f.theirs != null)
        {
            PlanState foePlan = PreviewFoe(partner, acts, hour, aim);
            int foeBonus = PreviewBonus(f.foe, playerUnit, f.theirs, f.mine, hour, foePlan, foeWhy, ref f.luck);
            RangeOf(f.foe, f.theirs, foePlan.rolled, out int b0, out int b1);
            f.foeMin = Mathf.Max(0, b0 + foeBonus); f.foeMax = Mathf.Max(0, b1 + foeBonus);
            f.foeWhy = string.Join(", ", foeWhy);

            int win = 0, tie = 0, total = 0;
            for (int x = a0; x <= a1; x++)
                for (int y = b0; y <= b1; y++)
                {
                    int m = Mathf.Max(0, x + myBonus), t = Mathf.Max(0, y + foeBonus);
                    total++;
                    if (m > t) win++; else if (m == t) tie++;
                }
            f.win = total > 0 ? win / (float)total : 0f;
            f.tie = total > 0 ? tie / (float)total : 0f;
        }
        return f;
    }

    /// <summary>녹 · 정지가 반영된 굴림 범위. rolled = 이 칸보다 먼저 굴릴 칸 수 (녹과 정지는 한 칸 굴릴 때마다 1씩 줄어든다)</summary>
    private static void RangeOf(Unit u, DiceData die, int rolled, out int min, out int max)
    {
        min = die.minRoll;
        max = die.maxRoll;
        if (u == null) return;
        max = Mathf.Max(min, max - Mathf.Max(0, u.Rust - rolled));
        if (u.GetStatus(StatusType.Paralysis) > rolled) max = min;
    }

    /// <summary>예측: 어떤 칸을 굴리기 직전의 모습</summary>
    private struct PlanState
    {
        public int rolled;                             // 이번 라운드에 먼저 굴린 칸 수 ([연쇄] · 녹 · 정지)
        public int water;                              // 고여 있을 물 ([밀물])
        public List<(string why, int power)> wide;     // 이 태엽판 전체에 걸린 위력 ([과감기] · [올인] · [물살])
    }

    /// <summary>
    /// 지금 계획대로 시계가 돌 때 hour시 내 칸을 굴리기 직전의 모습. BulletsAt처럼 시각 순서로 훑는다.
    /// 맞물림 결과에 달린 것(승리시 · 적중시)은 알 수 없으므로 세지 않는다.
    /// </summary>
    private PlanState PreviewPlan(CardData card, int start, int hour, Unit aim, List<KeyValuePair<int, CardData>> acts, bool placed)
    {
        PlanState p = new PlanState { water = me.water, wide = new List<(string why, int power)>() };
        int ki = me.ki;
        if (!placed)   // 아직 안 놓은 태엽판의 비용을 먼저 치른다 (기력부터, 모자라면 물)
        {
            int fromKi = Mathf.Min(card.cost, ki);
            ki -= fromKi;
            if (me.UsesWater) p.water = Mathf.Max(0, p.water - (card.cost - fromKi));
        }
        for (int step = 0; step < ClockHours; step++)
        {
            int h = ClockReversed ? ClockHours - step : step + 1;
            foreach (KeyValuePair<int, CardData> a in acts)
            {
                List<DiceData> dice = a.Value.diceList;
                if (dice == null || dice.Count == 0 || h != (ClockReversed ? a.Key + dice.Count - 1 : a.Key)) continue;
                bool mine = a.Key == start && a.Value == card;
                foreach (DiceData d in dice)
                {
                    if (d == null || d.effects == null) continue;
                    foreach (DiceEffect fx in d.effects)
                    {
                        if (fx == null || fx.amount <= 0) continue;
                        int gain = 0;
                        string why = null;
                        switch (fx.effect)
                        {
                            case DiceEffectType.Overwind: if (fx.trigger == DiceTrigger.OnUse) { gain = fx.amount; why = "과감기"; } break;
                            case DiceEffectType.AllIn: gain = ki * fx.amount; ki = 0; why = "올인"; break;
                            case DiceEffectType.Torrent: if (me.UsesWater) { gain = Mathf.Min(fx.amount, p.water); p.water -= gain; why = "물살"; } break;
                            case DiceEffectType.Water: if (me.UsesWater && fx.trigger == DiceTrigger.OnUse) p.water = Mathf.Min(me.MaxWater, p.water + fx.amount); break;
                        }
                        if (mine && gain > 0) p.wide.Add((why, gain));
                    }
                }
            }
            if (h == hour) break;
            DiceData die = PlannedDie(acts, h);
            TimedAction foe = FoeActionAt(h, aim);
            if (WillRoll(die, foe != null ? foe.DieAt(h) : null)) p.rolled++;
        }
        return p;
    }

    /// <summary>예측: hour시에 나와 맞서는 적 행동이 그 칸을 굴리기 직전의 모습</summary>
    private PlanState PreviewFoe(TimedAction action, List<KeyValuePair<int, CardData>> acts, int hour, Unit aim)
    {
        PlanState p = new PlanState { wide = new List<(string why, int power)>() };
        foreach (DiceData d in action.card.data.diceList)
            if (d != null && d.effects != null)
                foreach (DiceEffect fx in d.effects)
                    if (fx != null && fx.effect == DiceEffectType.Overwind && fx.trigger == DiceTrigger.OnUse && fx.amount > 0) p.wide.Add(("과감기", fx.amount));
        for (int step = 0; step < ClockHours; step++)
        {
            int h = ClockReversed ? ClockHours - step : step + 1;
            if (h == hour) break;
            TimedAction a = enemyActions.Find(x => x.owner == action.owner && x.Covers(h));
            if (a != null && WillRoll(a.DieAt(h), FoeActionAt(h, aim) == a ? PlannedDie(acts, h) : null)) p.rolled++;
        }
        return p;
    }

    /// <summary>hour시에 aim을 노린 내 칸과 맞설 적의 행동 (PartnerAt과 같은 규칙). 없으면 null</summary>
    private TimedAction FoeActionAt(int hour, Unit aim)
    {
        List<TimedAction> foes = enemyActions.FindAll(a => a.Covers(hour) && a.owner.IsAlive && a.DieAt(hour) != null);
        return foes.Count > 0 ? foes.Find(a => a.owner == aim) ?? foes[0] : null;
    }

    private static DiceData PlannedDie(List<KeyValuePair<int, CardData>> acts, int hour)
    {
        foreach (KeyValuePair<int, CardData> a in acts)
        {
            int i = hour - a.Key;
            if (a.Value.diceList != null && i >= 0 && i < a.Value.diceList.Count) return a.Value.diceList[i];
        }
        return null;
    }

    /// <summary>실제로 굴러가는 칸인가: 맞서는 칸이 없는 수비 칸과, 수비끼리 만난 칸은 굴리지 않고 지나간다</summary>
    private static bool WillRoll(DiceData die, DiceData against)
    {
        return die != null && (die.diceType == DiceType.Attack || against != null && against.diceType == DiceType.Attack);
    }

    private int previewBullets;   // 예측하는 칸을 굴릴 때 내 탄창에 남아 있을 탄 (ForecastHour가 채운다)

    /// <summary>굴려 보지 않아도 아는 보정의 맞물림 (ComputeRoll과 같은 규칙)</summary>
    private int PreviewBonus(Unit self, Unit foe, DiceData mine, DiceData theirs, int hour, PlanState state, List<string> why, ref bool luck)
    {
        if (self == null || mine == null) return 0;
        int bonus = self.powerBonus;
        if (self.powerBonus != 0) why.Add($"회차 {Signed(self.powerBonus)}");
        if (mine.diceType == DiceType.Attack)
        {
            int str = self.GetStatus(StatusType.Strength), feeble = self.GetStatus(StatusType.Feeble);
            bonus += str - feeble;
            if (str > 0) why.Add($"탄력 +{str}");
            if (feeble > 0) why.Add($"풀림 -{feeble}");
        }
        else
        {
            int end = self.GetStatus(StatusType.Endurance);
            bonus += end;
            if (end > 0) why.Add($"견고 +{end}");
        }
        int cursed = self.CursePenalty;
        if (cursed > 0) { bonus -= cursed; why.Add($"저주 -{cursed}"); }
        BattleSeat medium = SeatOf(self);
        if (medium != null && medium.trance) { bonus += 1; why.Add("신내림 +1"); }
        foreach ((string why, int power) w in state.wide) { bonus += w.power; why.Add($"{w.why} +{w.power}"); }
        BattleSeat selfSeat = SeatOf(self);
        if (selfSeat != null)
            foreach (RunItem item in selfSeat.Items)
            {
                if (item == null || item.rollBonus == null) continue;
                int add = item.rollBonus(hour, mine);
                if (add == 0) continue;
                bonus += add;
                why.Add($"{item.name} {Signed(add)}");
            }
        if (mine.effects != null)
            foreach (DiceEffect fx in mine.effects)
            {
                if (fx == null || fx.amount <= 0) continue;
                int gain = 0;
                string w = null;
                switch (fx.effect)
                {
                    case DiceEffectType.OnTheHour: if (hour % 3 == 0) { gain = fx.amount; w = "정각"; } break;
                    case DiceEffectType.Execute: if (foe != null && foe.IsAlive && foe.Hp * 2 <= foe.MaxHp) { gain = fx.amount; w = "마무리"; } break;
                    case DiceEffectType.LastStand: if (self.Hp * 2 <= self.MaxHp) { gain = fx.amount; w = "배수진"; } break;
                    case DiceEffectType.Unopposed: if (theirs == null) { gain = fx.amount; w = "빈틈"; } break;
                    case DiceEffectType.Dawn: if (!IsNightHour(hour)) { gain = fx.amount; w = "아침"; } break;
                    case DiceEffectType.Dusk: if (IsNightHour(hour)) { gain = fx.amount; w = "밤"; } break;
                    case DiceEffectType.Shot:
                        if (selfSeat == null) { gain = fx.amount; w = "발사"; }
                        else if (selfSeat == me && selfSeat.UsesBullets) { gain = ShotPower(fx.amount, previewBullets); w = previewBullets == 1 ? "마지막 탄" : "발사"; }
                        break;
                    case DiceEffectType.Empty: if (selfSeat == null || (selfSeat == me && selfSeat.UsesBullets && previewBullets <= 0)) { gain = fx.amount; w = "빈 총"; } break;
                    case DiceEffectType.Grudge: if (foe != null) { gain = Mathf.Min(fx.amount, foe.Curse / 3); w = "원념"; } break;
                    case DiceEffectType.Trance: if (medium != null && medium.trance) { gain = fx.amount; w = "신내림"; } break;
                    case DiceEffectType.Combo: gain = Mathf.Min(fx.amount, state.rolled); w = "연쇄"; break;
                    case DiceEffectType.Tide: if (selfSeat != null && selfSeat.UsesWater) { gain = Mathf.Min(fx.amount, state.water / 2); w = "밀물"; } break;
                    case DiceEffectType.Gamble:
                    case DiceEffectType.Jackpot:
                    case DiceEffectType.DoubleOrNothing:
                        luck = true; break;
                }
                if (gain <= 0) continue;
                bonus += gain;
                why.Add($"{w} +{gain}");
            }
        int punctual = self.TraitN(EnemyTrait.Punctual);
        if (hour % 3 == 0 && punctual > 0) { bonus += punctual; why.Add($"정시 +{punctual}"); }
        int nocturnal = self.TraitN(EnemyTrait.Nocturnal);
        if (nocturnal > 0 && IsNightHour(hour)) { bonus += nocturnal; why.Add($"야행 +{nocturnal}"); }
        int enrage = self.TraitN(EnemyTrait.Enrage);
        if (enrage > 0 && self.Hp * 2 <= self.MaxHp) { bonus += enrage; why.Add($"분노 +{enrage}"); }
        int ambush = self.TraitN(EnemyTrait.Ambush);
        if (ambush > 0 && theirs == null) { bonus += ambush; why.Add($"매복 +{ambush}"); }
        if (theirs != null)
        {
            if (mine.diceDetail == DiceDetail.Evade && theirs.diceType == DiceType.Attack)
            {
                bonus += typeAdvantageBonus;
                why.Add($"회피 +{typeAdvantageBonus}");
            }
        }
        return bonus;
    }

    /// <summary>고른 태엽판을 지금 이 적을 눌러 놓으면 몇 시부터 놓이는가 (없으면 -1) — 적 정보창의 맞물림 예측용</summary>
    public int PreviewHourAgainst(Unit enemy)
    {
        if (pendingCard == null || enemy == null || !enemy.IsAlive) return -1;
        return FindHourAgainst(me, enemy, TimedAction.LengthOf(pendingCard.data));
    }

    /// <summary>이미 놓인 내 행동의 hour시 예상 대결 (시계판에서 칸에 마우스를 올릴 때)</summary>
    public HourForecast ForecastPlaced(TimedAction mine, int hour)
    {
        if (mine == null || mine.card == null) return new HourForecast();
        return ForecastHour(mine.card.data, mine.hour, hour, mine.target);
    }

    // 맞물림 결과 배너가 "왜 이겼는지"를 보여 줄 수 있게, 굴림마다 위력이 바뀐 까닭을 모아 둔다
    private readonly Dictionary<Unit, List<string>> rollWhy = new Dictionary<Unit, List<string>>();

    private void Why(Unit self, string reason)
    {
        if (rollWhy.TryGetValue(self, out List<string> list)) list.Add(reason);
    }

    private static string Signed(int n) { return n >= 0 ? $"+{n}" : n.ToString(); }

    private int ComputeRoll(Unit self, Unit foe, DiceData mine, DiceData theirs, int hour, out int bonus)
    {
        rollWhy[self] = new List<string>();
        bonus = 0;
        bool zeroOut = false;   // [모 아니면 도]의 "도"
        if (self.RustedMax(mine) < mine.maxRoll) Why(self, $"녹 최댓값 -{mine.maxRoll - self.RustedMax(mine)}");
        int roll = RollBase(self, mine);

        if (self.ConsumeParalysis())
        {
            roll = mine.minRoll;
            Log($"  → {self.unitName}은(는) 정지되어 칸이 최솟값({roll})으로 굴러간다!");
            Why(self, "정지");
        }

        bonus += self.powerBonus;   // 무한 모드 회차 강화
        if (self.powerBonus != 0) Why(self, $"회차 {Signed(self.powerBonus)}");
        if (mine.diceType == DiceType.Attack)
        {
            int str = self.GetStatus(StatusType.Strength), feeble = self.GetStatus(StatusType.Feeble);
            bonus += str - feeble;
            if (str > 0) Why(self, $"탄력 +{str}");
            if (feeble > 0) Why(self, $"풀림 -{feeble}");
        }
        else
        {
            int end = self.GetStatus(StatusType.Endurance);
            bonus += end;
            if (end > 0) Why(self, $"견고 +{end}");
        }

        int cursed = self.CursePenalty;
        if (cursed > 0) { bonus -= cursed; Why(self, $"저주 -{cursed}"); }
        BattleSeat medium = SeatOf(self);
        if (medium != null && medium.trance) { bonus += 1; Why(self, "신내림 +1"); }

        if (nextDieBonus.TryGetValue(self, out int power) && power > 0)
        {
            bonus += power;
            nextDieBonus.Remove(self);
            Why(self, $"다음 칸 +{power}");
        }

        // [과감기] · [올인] · [물살]: 이 태엽판에 걸어 둔 위력
        if (cardPower.TryGetValue((self, mine), out List<(string why, int power)> wide))
            foreach ((string why, int power) w in wide) { bonus += w.power; Why(self, $"{w.why} +{w.power}"); }

        // 부품: 굴리는 시각(아침 1~6시 · 밤 7~12시) · 칸 종류에 따라 내 칸 위력이 오른다
        BattleSeat selfSeat = SeatOf(self);
        if (selfSeat != null)
        {
            foreach (RunItem item in selfSeat.Items)
            {
                if (item == null || item.rollBonus == null) continue;
                int add = item.rollBonus(hour, mine);
                if (add == 0) continue;   // 깎는 부품(묵직한 추)도 있다
                bonus += add;
                Why(self, $"{item.name} {Signed(add)}");
                Log($"  → 부품 [{item.name}]: {hour}시 위력 {(add > 0 ? "+" : "")}{add}");
                if (clashFx) StatusPopup(self, $"{item.name} {(add > 0 ? "+" : "")}{add}", onTheHourColor);
            }
        }

        // [정각]: 3·6·9·12시 칸에서 굴리면 위력이 오른다
        if (hour % 3 == 0 && mine.effects != null)
        {
            foreach (DiceEffect fx in mine.effects)
            {
                if (fx == null || fx.effect != DiceEffectType.OnTheHour) continue;
                bonus += fx.amount;
                Why(self, $"정각 +{fx.amount}");
                Log($"  → 정각! {hour}시 종이 울린다! 위력 +{fx.amount}");
                if (clashFx) StatusPopup(self, $"정각 +{fx.amount}", onTheHourColor);
            }
        }

        // 상황으로 위력이 정해지는 효과: [마무리] · [배수진] · [연쇄] · [빈틈]
        diceRolled.TryGetValue(self, out int rolledBefore);
        if (mine.effects != null)
        {
            foreach (DiceEffect fx in mine.effects)
            {
                if (fx == null || fx.amount <= 0) continue;
                int gain = 0;
                string why = null;
                switch (fx.effect)
                {
                    case DiceEffectType.Execute:
                        if (foe != null && foe.IsAlive && foe.Hp * 2 <= foe.MaxHp) { gain = fx.amount; why = "마무리"; }
                        break;
                    case DiceEffectType.LastStand:
                        if (self.Hp * 2 <= self.MaxHp) { gain = fx.amount; why = "배수진"; }
                        break;
                    case DiceEffectType.Combo:
                        gain = Mathf.Min(fx.amount, rolledBefore);
                        why = "연쇄";
                        break;
                    case DiceEffectType.Unopposed:
                        if (theirs == null) { gain = fx.amount; why = "빈틈"; }
                        break;
                    case DiceEffectType.Dawn:
                        if (!IsNightHour(hour)) { gain = fx.amount; why = "아침"; }
                        break;
                    case DiceEffectType.Dusk:
                        if (IsNightHour(hour)) { gain = fx.amount; why = "밤"; }
                        break;
                    case DiceEffectType.Jackpot:
                        if (roll >= mine.maxRoll) { gain = fx.amount; why = "대박"; }
                        break;
                    case DiceEffectType.Gamble:
                        if (BattleRng.Value < 0.5f) { gain = fx.amount; why = "도박 성공"; }
                        else
                        {
                            bonus -= fx.amount;
                            Why(self, $"도박 실패 -{fx.amount}");
                            Log($"  → 도박 실패! {self.unitName}의 위력 -{fx.amount}");
                            if (clashFx) StatusPopup(self, $"도박 실패 -{fx.amount}", statusDebuffColor);
                        }
                        break;
                    case DiceEffectType.Tide:
                        if (selfSeat != null && selfSeat.UsesWater) { gain = Mathf.Min(fx.amount, selfSeat.water / 2); why = "밀물"; }
                        break;
                    case DiceEffectType.Shot:
                        if (selfSeat == null) { gain = fx.amount; why = "발사"; fired.Add(self); break; }   // 적의 총에는 탄창이 없다
                        if (!selfSeat.UsesBullets) break;
                        if (selfSeat.bullets <= 0)
                        {
                            Log($"  → 탄이 없다. {self.unitName}의 총이 헛돈다");
                            if (clashFx) StatusPopup(self, "찰칵… 빈 총", statusDebuffColor);
                            break;
                        }
                        gain = ShotPower(fx.amount, selfSeat.bullets);
                        why = selfSeat.bullets == 1 ? "마지막 탄" : "발사";
                        selfSeat.bullets--;
                        fired.Add(self);
                        UpdateHUD();
                        break;
                    case DiceEffectType.Empty:
                        if (selfSeat == null || (selfSeat.UsesBullets && selfSeat.bullets <= 0)) { gain = fx.amount; why = "빈 총"; }
                        break;
                    case DiceEffectType.Grudge:
                        if (foe != null) { gain = Mathf.Min(fx.amount, foe.Curse / 3); why = "원념"; }
                        break;
                    case DiceEffectType.Trance:
                        if (medium != null && medium.trance) { gain = fx.amount; why = "신내림"; }
                        break;
                    case DiceEffectType.DoubleOrNothing:
                        if (BattleRng.Value < 0.5f) { gain = roll; why = "모! 두 배"; }
                        else
                        {
                            zeroOut = true;   // 최종 위력 0
                            Log($"  → 도! {self.unitName}의 칸이 0으로 굴러간다");
                            if (clashFx) StatusPopup(self, "도! 0", statusDebuffColor);
                        }
                        break;
                }
                if (gain <= 0) continue;
                bonus += gain;
                Why(self, $"{why} +{gain}");
                Log($"  → {why}! {self.unitName}의 위력 +{gain}");
                if (clashFx) StatusPopup(self, $"{why} +{gain}", onTheHourColor);
            }
        }
        diceRolled[self] = rolledBefore + 1;

        // 적 특성 [정시]: 3·6·9·12시 칸에서 굴리면 위력이 오른다
        int punctual = self.TraitN(EnemyTrait.Punctual);
        if (hour % 3 == 0 && punctual > 0)
        {
            bonus += punctual;
            Why(self, $"정시 +{punctual}");
            Log($"  → {self.unitName}의 정시! {hour}시, 위력 +{punctual}");
            if (clashFx) StatusPopup(self, $"정시 +{punctual}", onTheHourColor);
        }
        // [야행]: 밤 칸 / [분노]: 체력 절반 이하 / [매복]: 맞서는 칸이 없을 때
        int nocturnal = self.TraitN(EnemyTrait.Nocturnal);
        if (nocturnal > 0 && IsNightHour(hour))
        {
            bonus += nocturnal;
            Why(self, $"야행 +{nocturnal}");
            Log($"  → {self.unitName}의 야행! {hour}시, 위력 +{nocturnal}");
            if (clashFx) StatusPopup(self, $"야행 +{nocturnal}", onTheHourColor);
        }
        int enrage = self.TraitN(EnemyTrait.Enrage);
        if (enrage > 0 && self.Hp * 2 <= self.MaxHp)
        {
            bonus += enrage;
            Why(self, $"분노 +{enrage}");
            Log($"  → {self.unitName}의 분노! 위력 +{enrage}");
            if (clashFx) StatusPopup(self, $"분노 +{enrage}", overwindColor);
        }
        int ambush = self.TraitN(EnemyTrait.Ambush);
        if (ambush > 0 && theirs == null)
        {
            bonus += ambush;
            Why(self, $"매복 +{ambush}");
            Log($"  → {self.unitName}의 매복! 위력 +{ambush}");
            if (clashFx) StatusPopup(self, $"매복 +{ambush}", onTheHourColor);
        }

        if (theirs != null)
        {
            // 회피: 상대 공격 주사위를 상대로는 굴림 보정
            if (mine.diceDetail == DiceDetail.Evade && theirs.diceType == DiceType.Attack)
            {
                bonus += typeAdvantageBonus;
                Why(self, $"회피 +{typeAdvantageBonus}");
                Log($"  → 회피가 공격을 겨냥한다! 굴림 +{typeAdvantageBonus}");
            }
        }

        if (zeroOut) { bonus = -roll; return 0; }
        return Mathf.Max(roll + bonus, 0);
    }

    /// <summary>파괴 예약이 걸린 유닛이면 이번 주사위를 없앤다 (null 반환).</summary>
    private DiceData TryDestroyDie(Unit owner, DiceData die)
    {
        if (die == null || !destroyNextDie.Remove(owner)) return die;

        Log($"  → {owner.unitName}의 {DiceInfo.Name(die.diceDetail)} 칸이 부서졌다!");
        if (clashFx) DamagePopup.Spawn(HeadPosition(owner) + Vector3.up * 0.8f, "칸 파괴!", statusDebuffColor, 1f);
        Sfx.Play(SfxId.Break);
        return null;
    }

    /// <summary>맞물림에서 이긴 주사위의 효과 적용. 공격 주사위가 실제로 피해를 줬으면(적중) true.</summary>
    private bool ApplyDie(Unit source, Unit target, DiceData die, int roll)
    {
        switch (die.diceType)
        {
            case DiceType.Attack:
                if (roll <= 0) return false;

                // 내성: 맞는 쪽이 이 공격 종류(절단/천공/충격)에 약하면 피해가 x1.5 / x2.0
                int damage = target.ApplyResistance(roll, die.diceDetail, out Resistance res);
                damage += target.GetStatus(StatusType.Fragile);   // 균열: 내성 배율 뒤에 고정 피해 +n
                int plate = target.GetStatus(StatusType.Plating);
                if (plate > 0)
                {
                    damage = Mathf.Max(0, damage - plate);   // 철갑: 맞을 때마다 피해 -n
                    Log($"  → {target.unitName}의 철갑이 피해를 {plate} 막았다");
                }
                lastDamage = damage;
                lastResistance = res;

                target.TakeDamage(damage);
                CountHit(target, damage);
                string resNote = res == Resistance.Normal ? ""
                    : $" ({ResistanceSet.Label(res)} x{ResistanceSet.Multiplier(res):0.0})";
                Log($"{source.unitName}의 {DiceInfo.Name(die.diceDetail)} 칸 → {target.unitName}에게 피해 {damage}!{resNote}");
                return true;

            case DiceType.Defense:
                // 기본 규칙: 수비 주사위가 맞물림을 이기면 상대 주사위를 막는다(피해 없음).
                Log($"{source.unitName}의 {DiceInfo.Name(die.diceDetail)} 칸이 상대 칸을 막았다!");
                return false;
        }
        return false;
    }

    // ─────────────────────────── 주사위 효과 (스킬) ───────────────────────────

    /// <summary>
    /// 한 주사위 대결의 결과로 효과를 발동시킨다.
    /// 이긴 주사위: [맞물림 승리시] + (피해를 줬으면) [적중시] / 진 주사위: [맞물림 패배시]
    /// </summary>
    private void ResolveDieEffects(Unit winner, DiceData winDie, Unit loser, DiceData loseDie, bool hit)
    {
        if (winDie != null)
        {
            TriggerDiceEffects(winner, loser, winDie, DiceTrigger.OnClashWin);
            if (hit) TriggerDiceEffects(winner, loser, winDie, DiceTrigger.OnHit);

            // 적 특성 [흡혈]: 공격이 적중하면 회복 / [반격]: 수비 칸으로 맞물림을 이기면 되받아친다
            int leech = winner.TraitN(EnemyTrait.Leech), counter = winner.TraitN(EnemyTrait.Counter);
            if (winner.IsAlive)
            {
                if (hit && leech > 0)
                {
                    int healed = winner.Heal(leech);
                    if (healed > 0)
                    {
                        Log($"  [흡혈] {winner.unitName} 체력 +{healed}");
                        if (clashFx) StatusPopup(winner, $"+{healed}", healPopupColor);
                    }
                }
                else if (counter > 0 && winDie.diceType == DiceType.Defense && loseDie != null)
                {
                    int countered = DealExtraDamage(loser, counter, "반격", defensePopupColor);
                    Log($"  [반격] {winner.unitName} → {loser.unitName}에게 피해 {countered}");
                }
            }
        }
        if (loseDie != null)
            TriggerDiceEffects(loser, winner, loseDie, DiceTrigger.OnClashLose);

        // 저주받은 몸 (무령): 때린 쪽에 저주가 옮는다
        BattleSeat hurt = hit ? SeatOf(loser) : null;
        if (hurt != null && hurt.CurseOnHit > 0) AddCurse(winner, hurt.CurseOnHit, "되받은 저주", hurt);

        // 적 특성 [가시]: 공격에 맞으면 때린 쪽도 다친다
        int thorns = loser != null ? loser.TraitN(EnemyTrait.Thorns) : 0;
        if (hit && thorns > 0 && winner != null && winner.IsAlive)
        {
            int pricked = DealExtraDamage(winner, thorns, "가시", statusDebuffColor);
            Log($"  [가시] {loser.unitName} → {winner.unitName}에게 피해 {pricked}");
        }
    }

    /// <summary>태엽판의 모든 주사위에 붙은 [사용시] 효과를 발동한다.</summary>
    private void TriggerCardUse(Unit self, Unit opponent, CardData card)
    {
        if (card == null || card.diceList == null) return;
        foreach (DiceData die in card.diceList)
        {
            if (die == null) continue;
            // [사용시] 과감기는 태엽판 전체에 걸리므로 여기서 처리한다
            if (die.effects != null)
                foreach (DiceEffect fx in die.effects)
                {
                    if (fx != null && fx.trigger == DiceTrigger.OnUse && fx.effect == DiceEffectType.Overwind) Overwind(self, card, fx.amount);
                    if (fx != null && fx.effect == DiceEffectType.AllIn) AllIn(self, card, fx.amount);
                    if (fx != null && fx.effect == DiceEffectType.Torrent) Torrent(self, card, fx.amount);
                }
            TriggerDiceEffects(self, opponent, die, DiceTrigger.OnUse);
        }
    }

    /// <summary>물살: 고인 물을 최대 n까지 쏟아 물 1당 이 태엽판의 모든 칸 위력 +1 (플레이어만)</summary>
    private void Torrent(Unit self, CardData card, int most)
    {
        BattleSeat seat = SeatOf(self);
        if (seat == null || most <= 0 || !seat.UsesWater) return;
        int spent = Mathf.Min(most, seat.water);
        if (spent <= 0)
        {
            Log("  물살을 일으키려 했지만 고인 물이 없다");
            if (clashFx) StatusPopup(self, "물살… 마른 바닥", statusDebuffColor);
            return;
        }
        seat.water -= spent;
        AddCardPower(self, card, "물살", spent);
        UpdateHUD();
        Log($"  <color=#7fc8f0>물살!</color> 물 {spent}을(를) 쏟았다 → 이 태엽판 위력 +{spent} (남은 물 {seat.water})");
        if (clashFx) StatusPopup(self, $"물살 +{spent}", waterColor);
        Sfx.Play(SfxId.Water);
    }

    /// <summary>올인: 남은 기력을 모두 태워 기력 1당 이 태엽판의 모든 칸 위력 +n (플레이어만)</summary>
    private void AllIn(Unit self, CardData card, int perKi)
    {
        BattleSeat seat = SeatOf(self);
        if (seat == null || perKi <= 0) return;
        int spent = seat.ki;
        if (spent <= 0)
        {
            Log("  올인하려 했지만 걸 기력이 없다!");
            if (clashFx) StatusPopup(self, "올인… 빈손", statusDebuffColor);
            return;
        }
        seat.ki = 0;
        int gain = spent * perKi;
        AddCardPower(self, card, "올인", gain);
        UpdateHUD();
        Log($"  올인! 기력 {spent}을(를) 모두 걸었다! 이 태엽판 위력 +{gain}");
        if (clashFx) StatusPopup(self, $"올인! +{gain}", overwindColor);
        Sfx.Play(SfxId.Overwind);
    }

    /// <summary>룰렛: 여섯 칸 중 하나 (넷은 좋고 둘은 나쁘다)</summary>
    private void Roulette(Unit self, int n)
    {
        if (self == null || !self.IsAlive) return;
        n = Mathf.Max(1, n);
        BattleSeat seat = SeatOf(self);
        int slot = BattleRng.Range(0, 6);
        string result;
        bool good = slot < 4;
        switch (slot)
        {
            case 0:
                if (seat != null) { seat.pendingKi += 1; UpdateHUD(); result = "다음 라운드 기력 +1"; }
                else { self.AddStatus(StatusType.Strength, n, false); result = $"탄력 {n}"; }
                break;
            case 1:
                if (seat != null) { int got = DrawFor(seat, n); result = $"태엽판 {got}장 뽑기"; }
                else { self.AddStatus(StatusType.Endurance, n, false); result = $"견고 {n}"; }
                break;
            case 2:
                self.AddStatus(StatusType.Strength, n, false);
                result = $"탄력 {n}";
                break;
            case 3:
                int healed = self.Heal(n * 2);
                result = $"체력 +{healed}";
                break;
            case 4:
                self.AddRust(n, false);
                result = $"녹 {n}";
                break;
            default:
                self.AddStatus(StatusType.Paralysis, 1, false);
                result = "정지 1";
                break;
        }
        Log($"  룰렛이 돈다… {(good ? "당첨" : "꽝")}! {self.unitName}: {result}");
        if (clashFx) StatusPopup(self, $"룰렛 {(good ? "당첨" : "꽝")}: {result}", good ? statusBuffColor : statusDebuffColor);
        Sfx.Play(SfxId.Coin);
    }

    /// <summary>과감기: 체력 n을 태워(최소 1은 남는다) 이 태엽판의 모든 주사위 위력 +n</summary>
    private void Overwind(Unit self, CardData card, int amount)
    {
        if (!self.IsAlive || amount <= 0) return;
        int lost = Mathf.Min(amount, self.Hp - 1);
        if (lost > 0) self.TakeDamage(lost);
        AddCardPower(self, card, "과감기", amount);
        Log($"  {self.unitName}이(가) 태엽을 과하게 감는다. 체력 -{lost}, 이 태엽판 위력 +{amount}");
        if (clashFx) StatusPopup(self, $"과감기! 위력 +{amount}", overwindColor);
        StageBackdrop.Impact(0.4f);
        Sfx.Play(SfxId.Overwind);
    }

    /// <summary>범위/추가 피해 공통: 균열 더하고 철갑 빼고 준다. 실제 피해를 돌려준다</summary>
    // ─────────────────────────── [포식] 삼킨 태엽 뱉기 ───────────────────────────

    private static readonly Color gluttonColor = UITheme.Fx.Glutton;

    /// <summary>
    /// 포식: 태엽판을 쓰는 순간 그 태엽판(삼킨 태엽)을 가시로 뱉어 피해 n — 뱉은 태엽판은 뱃속(덱)에서 영영 사라진다.
    /// 뱃속이 절반 이하면 배가 꺼지고, 다 비면 홀쭉해져 행동하지 못하고 모든 공격에 허점.
    /// </summary>
    private IEnumerator GluttonSpitRoutine(Unit self, Unit target, CardData card)
    {
        int index = self.personalDeck.IndexOf(card);
        if (index < 0) yield break;   // 이미 뱉은 태엽판
        self.personalDeck.RemoveAt(index);
        int left = self.personalDeck.Count;
        int n = self.TraitN(EnemyTrait.Glutton);

        if (clashFx)
        {
            self.FaceTowards(target.transform.position);
            self.PlayAnim("Thrust");   // 입을 쩍 벌린다
            float h = self.enemyData != null ? self.enemyData.spriteHeight : 2f;
            Vector3 toward = target.transform.position - self.transform.position;
            toward.y = 0f;
            Vector3 mouth = self.transform.position + Vector3.up * h * 0.74f + toward.normalized * h * 0.22f;
            Sfx.Play(SfxId.Thrust, 0.8f);
            yield return StartCoroutine(GluttonFX.Spit(mouth, target.transform.position + Vector3.up * 1.0f, Mathf.Clamp(n + 1, 2, 5), gluttonColor));
        }

        int dealt = DealExtraDamage(target, n, "가시", gluttonColor);
        Log($"  [포식] {self.unitName}이(가) 삼킨 [{card.cardName}]을(를) 가시로 뱉었다 → {target.unitName}에게 피해 {dealt}  (뱃속 태엽 {left}/{self.deckStart})");
        UpdateBelly(self);
        if (clashFx) StatusPopup(self, left > 0 ? $"뱃속 태엽 {left}" : "텅 빈 배!", left > 0 ? gluttonColor : statusDebuffColor);

        if (left == 0)
        {
            self.resistance = new ResistanceSet(Resistance.Weak, Resistance.Weak, Resistance.Weak);
            Log($"<color={UITheme.HexEnemy}>{self.unitName}</color>이(가) 홀쭉해졌다! 이제 아무것도 못 하고, 모든 공격에 허점 (x1.5)");
            if (clashFx) Sfx.Play(SfxId.Debuff, 0.9f);
        }
    }

    /// <summary>[포식] 남은 태엽 수에 맞춰 배 모양(그림)을 바꾼다: 빵빵 → 덜 빵빵(절반 이하) → 홀쭉(0)</summary>
    private void UpdateBelly(Unit u)
    {
        int left = u.personalDeck.Count;
        int stage = left == 0 ? 2 : left * 2 <= u.deckStart ? 1 : 0;
        if (stage == u.bellyStage) return;
        u.bellyStage = stage;

        SpriteCharacter sc = u.GetComponent<SpriteCharacter>();
        if (sc == null || u.enemyData == null) return;
        Illustrator.CharacterArt art = Illustrator.Character(EnemyPainter.BellyName(u.enemyData.enemyName, stage), u.enemyData.tintColor);
        sc.SwapArt(art.idle, art.poses);
        if (clashFx)
        {
            ClashSpark.Burst(u.transform.position + Vector3.up * 1.2f, gluttonColor, 24, 5f);
            Sfx.Play(SfxId.Break, 0.7f);
        }
    }

    private int DealExtraDamage(Unit target, int amount, string label, Color color)
    {
        if (target == null || !target.IsAlive || amount <= 0) return 0;
        int damage = Mathf.Max(0, amount + target.GetStatus(StatusType.Fragile) - target.GetStatus(StatusType.Plating));
        if (damage <= 0) return 0;
        target.TakeDamage(damage);
        CountHit(target, damage);
        if (clashFx) DamagePopup.Spawn(HeadPosition(target) + Vector3.up * 0.4f, $"{label} {damage}", color, 1f);
        return damage;
    }

    /// <summary>판 기록: 내 편이 준 피해만 센다 (적이나 대전 상대가 받은 것)</summary>
    private void CountHit(Unit target, int damage)
    {
        if (damage <= 0) return;
        BattleSeat seat = SeatOf(target);
        if (seat == null || !IsAlly(seat)) RunStats.Hit(damage);
    }

    private void TriggerDiceEffects(Unit self, Unit opponent, DiceData die, DiceTrigger trigger)
    {
        if (die.effects == null) return;

        foreach (DiceEffect fx in die.effects)
        {
            if (fx != null && fx.trigger == trigger)
                ApplyDiceEffect(self, opponent, fx);
        }
    }

    /// <summary>효과 1개 처리 — 새 효과(DiceEffectType)를 추가하면 여기에 case를 추가한다.</summary>
    private void ApplyDiceEffect(Unit self, Unit opponent, DiceEffect fx)
    {
        switch (fx.effect)
        {
            case DiceEffectType.Rust:
                if (!opponent.IsAlive) return;
                opponent.AddRust(fx.amount, fx.nextTurn);
                Sfx.Play(SfxId.Rust, 0.8f);
                Log($"  {fx.Describe()} → {opponent.unitName}");
                if (clashFx)
                    StatusPopup(opponent, fx.nextTurn ? $"녹 +{fx.amount} (다음 턴)" : $"녹 +{fx.amount}", rustPopupColor);
                break;

            case DiceEffectType.RecoverKi:
                if (SeatOf(self) == null) return;   // 기력은 플레이어 자원
                SeatOf(self).pendingKi += fx.amount;
                UpdateHUD();
                Log($"  {fx.Describe()}");
                break;

            case DiceEffectType.DrawCard:
                if (SeatOf(self) == null) return;   // 손패는 플레이어만 있다
                int drawn = DrawFor(SeatOf(self), fx.amount);
                Log($"  {fx.Describe()} ({drawn}장)");
                break;

            case DiceEffectType.Heal:
                int healed = self.Heal(fx.amount);
                if (healed > 0) Sfx.Play(SfxId.Heal, 0.8f);
                Log($"  {fx.Describe()} → {self.unitName} (+{healed})");
                if (clashFx && healed > 0) StatusPopup(self, $"+{healed}", healPopupColor);
                break;

            case DiceEffectType.Strength:
                ApplyStatus(self, StatusType.Strength, fx, statusBuffColor);
                break;

            case DiceEffectType.Endurance:
                ApplyStatus(self, StatusType.Endurance, fx, statusBuffColor);
                break;

            case DiceEffectType.Feeble:
                ApplyStatus(opponent, StatusType.Feeble, fx, statusDebuffColor);
                break;

            case DiceEffectType.Fragile:
                ApplyStatus(opponent, StatusType.Fragile, fx, statusDebuffColor);
                break;

            case DiceEffectType.Paralysis:
                ApplyStatus(opponent, StatusType.Paralysis, fx, statusDebuffColor);
                break;

            case DiceEffectType.PowerNextDie:
                nextDieBonus.TryGetValue(self, out int current);
                nextDieBonus[self] = current + fx.amount;
                Log($"  {fx.Describe()}");
                if (clashFx) StatusPopup(self, $"다음 칸 +{fx.amount}", statusBuffColor);
                break;

            case DiceEffectType.DestroyNextDie:
                if (!opponent.IsAlive) return;
                destroyNextDie.Add(opponent);
                Log($"  {fx.Describe()} → {opponent.unitName}");
                break;

            case DiceEffectType.Overwind:
                // [사용시]는 TriggerCardUse가 태엽판 전체에 건다. 그 밖의 시점이면: 체력을 태워 다음 주사위 위력 +n
                if (fx.trigger == DiceTrigger.OnUse || !self.IsAlive) return;
                int burned = Mathf.Min(fx.amount, self.Hp - 1);
                if (burned > 0) self.TakeDamage(burned);
                nextDieBonus.TryGetValue(self, out int wound);
                nextDieBonus[self] = wound + fx.amount;
                Log($"  {fx.Describe()} → 체력 -{burned}, 다음 칸 위력 +{fx.amount}");
                if (clashFx) StatusPopup(self, $"과감기! 다음 +{fx.amount}", overwindColor);
                break;

            case DiceEffectType.Resonance:
                // 범위 공격: 맞은 대상 말고 다른 모든 적에게 (적이 쓰면 다른 대상이 없으니 아무 일 없음)
                if (SeatOf(self) == null) return;
                int total = 0;
                foreach (Unit e in FoesOf(self))
                {
                    if (e == null || e == opponent || !e.IsAlive) continue;
                    total += DealExtraDamage(e, fx.amount, "울림", resonanceColor);
                }
                Log($"  {fx.Describe()} → 다른 적 모두 (총 {total})");
                if (total > 0) StageBackdrop.Impact(0.6f);
                break;

            case DiceEffectType.Corrode:
                int rust = opponent.Rust + opponent.PendingRust;
                int corroded = DealExtraDamage(opponent, rust * fx.amount, "부식", rustPopupColor);
                Log($"  {fx.Describe()} → {opponent.unitName} (녹 {rust} → 피해 {corroded})");
                break;

            case DiceEffectType.Plating:
                ApplyStatus(self, StatusType.Plating, fx, platingColor);
                break;

            case DiceEffectType.MaxKi:
                if (SeatOf(self) == null) return;   // 기력은 플레이어 자원
                SeatOf(self).battleMaxKi += fx.amount;
                UpdateHUD();
                Log($"  {fx.Describe()}");
                if (clashFx) StatusPopup(self, $"최대 기력 +{fx.amount}", kiPopupColor);
                break;

            case DiceEffectType.Lifesteal:
                // 방금 준 피해만큼 되찾는다 (최대 n)
                int drained = self.Heal(Mathf.Min(fx.amount, lastDamage));
                Log($"  {fx.Describe()} → {self.unitName} (+{drained})");
                if (clashFx && drained > 0) StatusPopup(self, $"흡혈 +{drained}", healPopupColor);
                break;

            case DiceEffectType.Tension:
                if (SeatOf(self) == null) return;   // 장력은 플레이어 자원
                AddTension(TeamIndex(SeatOf(self)), fx.amount);
                Log($"  {fx.Describe()}");
                if (clashFx) StatusPopup(self, $"장력 +{fx.amount}", statusBuffColor);
                break;

            case DiceEffectType.Burn:
                if (!opponent.IsAlive) return;
                opponent.AddBurn(fx.amount);
                Log($"  {fx.Describe()} → {opponent.unitName} (과열 {opponent.Burn})");
                if (clashFx) StatusPopup(opponent, $"과열 +{fx.amount}", burnColor);
                break;

            case DiceEffectType.OnTheHour:
            case DiceEffectType.Execute:
            case DiceEffectType.LastStand:
            case DiceEffectType.Combo:
            case DiceEffectType.Unopposed:
            case DiceEffectType.Dawn:
            case DiceEffectType.Dusk:
            case DiceEffectType.Gamble:
            case DiceEffectType.Jackpot:
            case DiceEffectType.DoubleOrNothing:
                break;   // 굴릴 때 ComputeRoll에서 적용

            case DiceEffectType.AllIn:
            case DiceEffectType.Torrent:
            case DiceEffectType.Tide:
            case DiceEffectType.Shot:
            case DiceEffectType.Empty:
            case DiceEffectType.Grudge:
                break;   // 올인 · 물살은 [사용시]에 TriggerCardUse가, 밀물은 굴릴 때 ComputeRoll이

            case DiceEffectType.Water:
                BattleSeat waterSeat = SeatOf(self);
                if (waterSeat == null) return;   // 물은 플레이어 자원
                int got = AddWater(waterSeat, fx.amount);
                Log($"  {fx.Describe()} (물 {waterSeat.water}/{waterSeat.MaxWater})");
                if (clashFx && got > 0) StatusPopup(self, $"물 +{got}", waterColor);
                break;

            case DiceEffectType.Reload:
            {
                BattleSeat gun = SeatOf(self);
                if (gun == null || !gun.UsesBullets) return;   // 탄은 총을 든 플레이어만
                int loaded = LoadBullets(gun, fx.amount);
                Log($"  {fx.Describe()} (탄 {gun.bullets}/{gun.MaxBullets})");
                if (clashFx && loaded > 0) StatusPopup(self, $"장전 +{loaded}", bulletColor);
                break;
            }

            case DiceEffectType.Barrage:
            {
                BattleSeat gun = SeatOf(self);
                int shots = gun == null ? 3 : gun.UsesBullets ? gun.bullets : 0;   // 적이 쓰면 늘 세 발
                if (shots <= 0)
                {
                    Log("  난사하려 했지만 탄이 없다");
                    if (clashFx) StatusPopup(self, "찰칵… 빈 총", statusDebuffColor);
                    return;
                }
                if (gun != null) { gun.bullets = 0; UpdateHUD(); }
                if (opponent == null || !opponent.IsAlive) return;
                int riddled = DealExtraDamage(opponent, shots * fx.amount, $"{shots}발 난사", bulletColor);
                Log($"  <color=#ffb066>난사!</color> {shots}발 → {opponent.unitName}에게 피해 {riddled}");
                Sfx.Play(SfxId.Gunshot);
                if (clashFx)
                {
                    for (int i = 0; i < shots; i++)
                        ImpactFX.Hit(opponent.transform.position + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.4f, 1.3f), 0f), self.transform.position, DiceDetail.Thrust, bulletColor, false);
                    if (BattleCamera.Instance != null) BattleCamera.Instance.Shake(0.15f, 0.3f);
                }
                break;
            }

            case DiceEffectType.Curse:
                AddCurse(opponent, fx.amount, null, SeatOf(self));
                break;

            case DiceEffectType.CurseAll:
            {
                BattleSeat by = SeatOf(self);   // 여럿에게 걸어도 방울은 한 번
                foreach (Unit e in FoesOf(self)) { AddCurse(e, fx.amount, null, by); by = by != null && by.trance ? by : null; }
                break;
            }

            case DiceEffectType.Ring:
            {
                BattleSeat s = SeatOf(self);
                if (s == null || !s.UsesBells) return;
                Ring(s, fx.amount);
                Log($"  {fx.Describe()} (방울 {(s.trance ? "신내림 중" : s.trancePending ? "다음 라운드 신내림" : $"{s.bells}/{s.MaxBells}")})");
                if (clashFx && !s.trance) StatusPopup(self, $"방울 +{fx.amount}", curseColor);
                break;
            }

            case DiceEffectType.Exorcise:
            {
                if (opponent == null || !opponent.IsAlive) return;
                int lifted = opponent.TakeCurse();
                if (lifted <= 0)
                {
                    Log($"  살풀이: {opponent.unitName}에게 거둘 저주가 없다");
                    return;
                }
                int burst = DealExtraDamage(opponent, lifted * fx.amount, "살풀이", curseColor);
                Log($"  <color=#f08fb0>살풀이!</color> 저주 {lifted}을(를) 거두었다 → {opponent.unitName}에게 피해 {burst}");
                Sfx.Play(SfxId.Bells);
                if (clashFx)
                {
                    ClashSpark.Burst(opponent.transform.position + Vector3.up * 0.9f, curseColor, 12 + Mathf.Min(24, lifted), 5f);
                    if (burst >= bigHitThreshold && BattleCamera.Instance != null) BattleCamera.Instance.Shake(0.18f, 0.3f);
                }
                break;
            }

            case DiceEffectType.CoinFlip:
                if (BattleRng.Value < 0.5f)
                {
                    int heads = opponent != null && opponent.IsAlive ? DealExtraDamage(opponent, fx.amount, "앞면!", statusBuffColor) : 0;
                    Log($"  동전 던지기: 앞면! {(opponent != null ? opponent.unitName : "")}에게 피해 {heads}");
                }
                else
                {
                    int selfHit = Mathf.Min(Mathf.Max(1, fx.amount / 2), self.Hp - 1);
                    if (selfHit > 0) self.TakeDamage(selfHit);
                    Log($"  동전 던지기: 뒷면… {self.unitName} 체력 -{selfHit}");
                    if (clashFx) StatusPopup(self, $"뒷면… -{selfHit}", statusDebuffColor);
                }
                Sfx.Play(SfxId.Coin);
                break;

            case DiceEffectType.Roulette:
                Roulette(self, fx.amount);
                break;

            case DiceEffectType.Damage:
            {
                if (opponent == null || !opponent.IsAlive) return;
                int dealt = DealExtraDamage(opponent, fx.amount, "피해", damagePopupColor);
                Log($"  {fx.Describe()} → {opponent.unitName} (피해 {dealt})");
                if (clashFx)
                {
                    Vector3 p = opponent.transform.position + Vector3.up * 0.8f;
                    ImpactFX.Hit(p, self.transform.position, DiceDetail.Blunt, damagePopupColor, fx.amount >= bigHitThreshold);
                    Sfx.Play(SfxId.HitBlunt);
                }
                break;
            }

            case DiceEffectType.DamageAll:
            {
                int sum = 0;
                foreach (Unit e in FoesOf(self))
                {
                    if (e == null || !e.IsAlive) continue;
                    sum += DealExtraDamage(e, fx.amount, "광역", overwindColor);
                    if (clashFx) ImpactFX.Clash(e.transform.position + Vector3.up * 0.8f, overwindColor);
                }
                Log($"  {fx.Describe()} (합계 {sum})");
                if (clashFx) { StageBackdrop.Impact(0.7f); Sfx.Play(SfxId.HitBig, 0.8f); if (BattleCamera.Instance != null) BattleCamera.Instance.Shake(0.2f, 0.3f); }
                break;
            }
        }
    }

    private void ApplyStatus(Unit unit, StatusType type, DiceEffect fx, Color color)
    {
        if (!unit.IsAlive) return;
        unit.AddStatus(type, fx.amount, fx.nextTurn);
        bool good = type == StatusType.Strength || type == StatusType.Endurance || type == StatusType.Plating;
        Sfx.Play(good ? SfxId.Buff : SfxId.Debuff, 0.8f);
        Log($"  {fx.Describe()} → {unit.unitName}");
        if (clashFx)
            StatusPopup(unit, fx.nextTurn ? $"{DiceInfo.StatusName(type)} +{fx.amount} (다음 턴)"
                                          : $"{DiceInfo.StatusName(type)} +{fx.amount}", color);
    }

    private void StatusPopup(Unit unit, string text, Color color)
    {
        DamagePopup.Spawn(ClashStage.Beside(HeadPosition(unit) + Vector3.up * 0.8f, DamagePopup.HalfWidth(text, 0.8f)), text, color, 0.8f);
    }

    // ─────────────────────────── 맞물림 연출 (Clash FX) ───────────────────────────

    private static readonly Color attackPopupColor = UITheme.Fx.Attack;
    private static readonly Color defensePopupColor = UITheme.Fx.Defense;
    private static readonly Color boostedPopupColor = UITheme.Fx.Boosted;
    private static readonly Color damagePopupColor = UITheme.Fx.Damage;
    private static readonly Color rustPopupColor = UITheme.Fx.Rust;
    private static readonly Color healPopupColor = UITheme.Fx.Heal;
    private static readonly Color statusBuffColor = UITheme.Fx.Buff;
    private static readonly Color statusDebuffColor = UITheme.Fx.Debuff;
    private static readonly Color overwindColor = UITheme.Fx.Overwind;
    private static readonly Color resonanceColor = UITheme.Fx.Resonance;
    private static readonly Color platingColor = UITheme.Fx.Plating;
    private static readonly Color onTheHourColor = UITheme.Fx.OnTheHour;
    private static readonly Color kiPopupColor = UITheme.Fx.Ki;

    /// <summary>주사위 한 쌍이 부딪히는 순간: 굴림 값 표시 → 양쪽 돌진 → 중간 지점에 불꽃.</summary>
    private IEnumerator ClashImpactRoutine(Unit a, DiceData aDie, int aRoll, int aBonus,
                                           Unit b, DiceData bDie, int bRoll, int bBonus,
                                           CardData aCard = null, CardData bCard = null)
    {
        // 맞물림 무대를 쓰면 숫자는 거기서 보이므로 팝업은 생략
        if (!showDiceDisplay)
        {
            ShowRollPopup(a, aDie, aRoll, aBonus);
            ShowRollPopup(b, bDie, bRoll, bBonus);
        }

        // 주사위가 있는 쪽만 상대를 향해 튀어나간다 (캐릭터 모델이면 주사위 종류 애니메이션도 재생)
        Coroutine aLunge = null, bLunge = null;
        // 공격하는 적은 가끔 한마디 외친다
        if (aDie != null && aDie.diceType == DiceType.Attack) EnemyBarks.Say(a, BarkKind.Attack, 0.3f);
        if (bDie != null && bDie.diceType == DiceType.Attack) EnemyBarks.Say(b, BarkKind.Attack, 0.3f);

        if (aDie != null)
        {
            a.PlayAnim(aDie.diceDetail.ToString());
            aLunge = StartCoroutine(fired.Contains(a) ? a.KnockbackRoutine(b.transform.position, 0.2f, lungeDuration)   // 총은 반동으로 밀린다
                                                      : a.LungeRoutine(b.transform.position, lungeDistance, lungeDuration));
        }
        if (bDie != null)
        {
            b.PlayAnim(bDie.diceDetail.ToString());
            bLunge = StartCoroutine(fired.Contains(b) ? b.KnockbackRoutine(a.transform.position, 0.2f, lungeDuration)
                                                      : b.LungeRoutine(a.transform.position, lungeDistance, lungeDuration));
        }

        FireFx(a, b);
        FireFx(b, a);

        // 가장 앞으로 나간 순간(돌진의 40%)에 불꽃
        yield return new WaitForSeconds(lungeDuration * 0.4f);
        Vector3 mid = (a.transform.position + b.transform.position) * 0.5f + Vector3.up * 0.8f;
        ClashSpark.Burst(mid, UITheme.Fx.ClashSpark, 14, 3.5f);
        Sfx.PlayClash(aDie, bDie);
        if (aDie != null && bDie != null) ImpactFX.Clash(mid, UITheme.Fx.ClashRing);   // 맞부딪힐 때만 (일방 공격은 맞는 쪽에서 터진다)
        // 정밀 · 걸작 태엽판이 부딪히면 그 등급 빛으로 한 번 더 크게 터진다
        CardData showy = PickShowy(aCard, bCard);
        if (showy != null) SpecialClashFx(mid, showy);

        // 돌진이 완전히 끝나 제자리로 돌아올 때까지 기다린다 (다음 움직임과 겹치면 위치가 어긋남)
        if (aLunge != null) yield return aLunge;
        if (bLunge != null) yield return bLunge;
    }

    /// <summary>맞물림에서 이긴 주사위의 결과 연출 (공격 = 피해·넉백·흔들림, 수비 = 막음/회피 표시).</summary>
    private IEnumerator OutcomeFxRoutine(Unit winner, Unit loser, DiceData die, int roll, CardData winCard = null, int dieIndex = 0)
    {
        bool special = SkillCutIn.IsSpecial(winCard), art = SkillCutIn.IsMasterwork(winCard);
        if (die.diceType == DiceType.Attack)
        {
            loser.PlayAnim("Hit");
            if (loser.IsAlive) EnemyBarks.Say(loser, BarkKind.Hurt, 0.35f);
            int damage = lastDamage;   // ApplyDie에서 내성까지 적용된 실제 피해
            bool highlight = IsHighlight(winner, winCard);
            // 타격의 무게 0~1: 피해를 맞은 쪽의 최대 체력에 견준다 (35%면 가장 무겁다).
            // 체력이 많은 보스도 아주 큰 피해에는 크게 반응하게, 피해 자체가 크면 그것만으로 무겁다
            float weight = Mathf.Clamp01(damage / (Mathf.Max(1, loser.MaxHp) * 0.35f));
            if (damage >= bigHitThreshold * 2) weight = Mathf.Max(weight, 0.65f);
            if (highlight) weight = Mathf.Max(weight, 0.85f);
            bool bigHit = weight >= 0.6f;
            DamagePopup.Spawn(HeadPosition(loser) + Vector3.up * 0.4f, $"-{damage}", damagePopupColor, Mathf.Lerp(1.15f, 2.3f, weight));
            if (lastResistance != Resistance.Normal)
            {
                Color resColor;
                ColorUtility.TryParseHtmlString(ResistanceSet.ColorHex(lastResistance), out resColor);
                DamagePopup.Spawn(HeadPosition(loser) + Vector3.up * 0.4f,
                    $"{ResistanceSet.Label(lastResistance)}! x{ResistanceSet.Multiplier(lastResistance):0.0}", resColor, 1f);
            }
            Sfx.PlayHit(die.diceDetail, bigHit && !special && !highlight);   // 정밀 이상 · 보스 기술은 아래에서 HitHuge가 대신 울린다
            Vector3 hitPoint = loser.transform.position + Vector3.up * 0.8f;
            ClashSpark.Burst(hitPoint, damagePopupColor, Mathf.RoundToInt(Mathf.Lerp(18f, 42f, weight)), Mathf.Lerp(4.5f, 7f, weight));
            ImpactFX.Hit(hitPoint, winner.transform.position, die.diceDetail, HitMarkColor(die.diceDetail), bigHit);
            StagePostFX.Punch(Mathf.Lerp(0.25f, 1.2f, weight));
            if (BattleCamera.Instance != null) BattleCamera.Instance.Punch(Mathf.Lerp(0.3f, 1.2f, weight));
            Coroutine knockback = StartCoroutine(loser.KnockbackRoutine(winner.transform.position, knockbackDistance, 0.4f));

            StageBackdrop.Impact(Mathf.Lerp(0.35f, 1f, weight));   // 충격 임팩트로 배경이 반응 (태엽 감김 / 가로등 깜빡임)
            if (BattleCamera.Instance != null)
                BattleCamera.Instance.Shake(Mathf.Lerp(0.08f, 0.42f, weight), Mathf.Lerp(0.18f, 0.4f, weight));

            if (special) SpecialHitFx(hitPoint, winner, loser, die, winCard);
            CardSignatures.OnHit(winner, loser, winCard, dieIndex, hitPoint);
            if (highlight) HighlightHitFx(hitPoint, winner, winCard);
            if (bigHit || art) yield return StartCoroutine(HitStopRoutine(hitStopTime * (highlight ? 2.6f : art ? 1.6f : 1f) * Mathf.Lerp(0.6f, 1.4f, weight)));
            if (!loser.IsAlive && !FoesOf(winner).Exists(u => u != null && u.IsAlive)) yield return StartCoroutine(LastBlowRoutine());   // 싸움을 끝낸 일격
            yield return knockback;
        }
        else
        {
            StageBackdrop.Impact(0.2f);
            string label = die.diceDetail == DiceDetail.Evade ? "회피!" : "막음!";
            Sfx.Play(die.diceDetail == DiceDetail.Evade ? SfxId.Evade : SfxId.Guard);
            DamagePopup.Spawn(HeadPosition(winner) + Vector3.up * 0.4f, label, defensePopupColor, 1.2f);
            ClashSpark.Burst(winner.transform.position + Vector3.up * 0.8f, defensePopupColor, 10, 2.5f);
            ImpactFX.Guard(Vector3.Lerp(winner.transform.position, loser.transform.position, 0.25f) + Vector3.up * 0.9f, defensePopupColor);
            if (special)
            {
                Color rc = DiceInfo.RarityColor(winCard.rarity);
                Vector3 gp = Vector3.Lerp(winner.transform.position, loser.transform.position, 0.25f) + Vector3.up * 0.9f;
                ImpactFX.Guard(gp, rc);
                FxQuad.Spawn(ImpactFX.RingTexture(), gp, rc, 0.45f, Vector2.one * 0.6f, Vector2.one * (art ? 4.2f : 3f));
                DamagePopup.Spawn(HeadPosition(winner) + Vector3.up * 1.5f, $"{winCard.cardName}!", rc, art ? 1.3f : 1.05f);
                if (BattleCamera.Instance != null) BattleCamera.Instance.Shake(art ? 0.2f : 0.1f, 0.25f);
            }
            yield return StartCoroutine(loser.KnockbackRoutine(winner.transform.position, knockbackDistance * (special ? 0.7f : 0.4f), 0.3f));
        }
    }

    // ─────────────────────────── 정밀 · 걸작 태엽판 연출 ───────────────────────────

    /// <summary>정밀 · 걸작 태엽판을 쓰기 시작할 때: 카메라가 쓰는 쪽을 잡고, 발밑에 등급 빛 오라 + 컷인</summary>
    private IEnumerator SpecialCardRoutine(Unit owner, CardData card)
    {
        bool art = SkillCutIn.IsMasterwork(card);
        Color rc = DiceInfo.RarityColor(card.rarity);
        if (BattleCamera.Instance != null) { BattleCamera.Instance.Focus(owner); BattleCamera.Instance.Punch(art ? 0.8f : 0.45f); }

        Vector3 feet = owner.transform.position + Vector3.up * 0.05f;
        Vector3 chest = owner.transform.position + Vector3.up * 1.0f;
        FxQuad.Spawn(ImpactFX.RingTexture(), feet, rc, 0.7f, Vector2.one * 0.6f, Vector2.one * (art ? 5.5f : 3.8f), 0f, 0f, true);
        FxQuad.Spawn(ImpactFX.RingTexture(), feet, Color.white * 0.8f, 0.5f, Vector2.one * 0.4f, Vector2.one * (art ? 3.6f : 2.4f), 0f, 0f, true);
        FxQuad.Spawn(ImpactFX.GlowTexture(), chest, rc, 0.6f, Vector2.one * 1.2f, Vector2.one * (art ? 4f : 2.8f));
        FxLight.Spawn(chest, rc, art ? 4.5f : 3f, art ? 12f : 8f, art ? 0.7f : 0.45f);
        ClashSpark.Burst(chest, rc, art ? 40 : 22, art ? 5.5f : 4f);
        if (art)
        {
            FxQuad.Spawn(ImpactFX.StarTexture(), chest, Color.white, 0.4f, Vector2.one * 3.5f, Vector2.one * 0.8f, 0f, 180f);
            StagePostFX.Punch(0.7f);
            StageBackdrop.Impact(0.6f);
            Sfx.Play(SfxId.Chime, 0.9f, 0f);
        }
        Sfx.Play(SfxId.Overwind, art ? 1f : 0.75f);
        Log($"<color=#{ColorUtility.ToHtmlStringRGB(rc)}>{owner.unitName}의 {DiceInfo.RarityName(card.rarity)} 태엽판 [{card.cardName}]!</color>");

        float wait = SkillCutIn.Play(card, owner);
        yield return new WaitForSeconds(wait);
    }

    // ─────────────────────────── 보스 하이라이트 기술 ───────────────────────────
    // EnemyData.highlightCards에 든 태엽판: 탄력 모으기(안으로 조여드는 고리 · 웅웅거림) → 보스 컷인(BossSkillCutIn) → 폭발.
    // 적중하면 히트스톱 · 흔들림 · 충격파가 한층 크다 (OutcomeFxRoutine).

    /// <summary>이 적의 하이라이트 기술인가</summary>
    private static bool IsHighlight(Unit owner, CardData card)
    {
        return card != null && owner != null && !owner.isPlayer && owner.enemyData != null
            && owner.enemyData.highlightCards != null && owner.enemyData.highlightCards.Contains(card);
    }

    /// <summary>보스의 색 (외형 색에 태엽판 등급 빛을 섞는다)</summary>
    private static Color HighlightColor(Unit owner, CardData card)
    {
        Color tint = owner.enemyData != null ? owner.enemyData.tintColor : Color.white;
        Color c = Color.Lerp(Color.Lerp(tint, Color.white, 0.25f), DiceInfo.RarityColor(card.rarity), 0.45f);
        c.a = 1f;
        return c;
    }

    private IEnumerator BossHighlightRoutine(Unit owner, CardData card)
    {
        Color col = HighlightColor(owner, card);
        BattleCamera cam = BattleCamera.Instance;
        if (cam != null) cam.Focus(owner);
        float h = owner.enemyData != null ? Mathf.Max(2f, owner.enemyData.spriteHeight) : 2f;
        Vector3 feet = owner.transform.position + Vector3.up * 0.05f;
        Vector3 core = owner.transform.position + Vector3.up * h * 0.5f;
        Log($"<color=#{ColorUtility.ToHtmlStringRGB(col)}><b>{owner.unitName}의 하이라이트 기술 [{card.cardName}]!</b></color>");
        EnemyBarks.Say(owner, BarkKind.Attack);

        // 1) 탄력 모으기: 바깥에서 조여드는 고리 · 빨려 드는 불똥 · 점점 커지는 진동
        Sfx.Play(SfxId.Overwind, 1f);
        for (int i = 0; i < 4; i++)
        {
            FxQuad.Spawn(ImpactFX.RingTexture(), feet, col, 0.32f, Vector2.one * (8f - i * 1.2f), Vector2.one * 0.5f, 0f, 0f, true);
            FxQuad.Spawn(ImpactFX.RingTexture(), core, UITheme.Alpha(col, 0.6f), 0.32f, Vector2.one * (6f - i), Vector2.one * 0.4f);
            ClashSpark.Burst(core, col, 8 + i * 4, 1.5f + i * 0.5f);
            if (cam != null) cam.Shake(0.04f + 0.05f * i, 0.2f);
            StageBackdrop.Impact(0.2f + 0.15f * i);
            yield return new WaitForSeconds(0.13f);
        }
        FxLight.Spawn(core, col, 7f, 16f, 1.1f);
        FxQuad.Spawn(ImpactFX.GlowTexture(), core, col, 0.5f, Vector2.one * 0.5f, Vector2.one * h * 1.8f);

        // 2) 보스 컷인 (화면이 어두워지고 보스와 기술 이름이 크게)
        float wait = BossSkillCutIn.Play(owner, card, col);
        yield return StartCoroutine(FxWait(wait * 0.6f));

        // 3) 터뜨림
        FxQuad.Spawn(ImpactFX.RingTexture(), feet, col, 0.8f, Vector2.one * 0.6f, Vector2.one * 10f, 0f, 0f, true);
        FxQuad.Spawn(ImpactFX.RingTexture(), feet, Color.white, 0.55f, Vector2.one * 0.4f, Vector2.one * 6.5f, 0f, 0f, true);
        FxQuad.Spawn(ImpactFX.StarTexture(), core, Color.white, 0.5f, Vector2.one * h * 2f, Vector2.one * 0.6f, 0f, 240f);
        ClashSpark.Burst(core, col, 64, 7.5f);
        FxLight.Spawn(core, col, 9f, 20f, 0.8f);
        StagePostFX.Punch(1.2f);
        StageBackdrop.Impact(1f);
        if (cam != null) { cam.Punch(1.3f); cam.Shake(0.45f, 0.5f); }
        Sfx.Play(SfxId.HitBig, 0.9f, 0f);
        Sfx.Play(SfxId.Chime, 1f, 0f);
        yield return StartCoroutine(FxWait(wait * 0.4f));
    }

    /// <summary>히트스톱에는 안 느려지지만 멈춤 · 배속은 따르는 기다림 (컷인과 같은 시계)</summary>
    private static IEnumerator FxWait(float seconds)
    {
        while (seconds > 0f) { yield return null; seconds -= GameTime.FxDelta; }
    }

    /// <summary>하이라이트 기술이 적중했을 때: 더 큰 충격파 · 흔들림 · 기술 이름</summary>
    private void HighlightHitFx(Vector3 hitPoint, Unit winner, CardData card)
    {
        Color col = HighlightColor(winner, card);
        FxQuad.Spawn(ImpactFX.RingTexture(), hitPoint, col, 0.6f, Vector2.one * 0.5f, Vector2.one * 7f);
        FxQuad.Spawn(ImpactFX.StarTexture(), hitPoint, Color.white, 0.35f, Vector2.one * 4f, Vector2.one * 0.8f, 0f, 200f);
        ClashSpark.Burst(hitPoint, col, 48, 8f);
        FxLight.Spawn(hitPoint, col, 8f, 14f, 0.6f);
        StagePostFX.Punch(1.4f);
        StageBackdrop.Impact(1f);
        if (BattleCamera.Instance != null) { BattleCamera.Instance.Punch(1.4f); BattleCamera.Instance.Shake(0.55f, 0.5f); }
        DamagePopup.Spawn(hitPoint + Vector3.up * 1.6f, $"{card.cardName}!", col, 1.5f);
        Sfx.Play(SfxId.HitHuge, 1f, 0f);
    }

    /// <summary>둘 중 더 높은 등급의 정밀 이상 태엽판 (없으면 null)</summary>
    private static CardData PickShowy(CardData a, CardData b)
    {
        bool sa = SkillCutIn.IsSpecial(a), sb = SkillCutIn.IsSpecial(b);
        if (sa && sb) return a.rarity >= b.rarity ? a : b;
        return sa ? a : sb ? b : null;
    }

    private void SpecialClashFx(Vector3 mid, CardData card)
    {
        bool art = SkillCutIn.IsMasterwork(card);
        Color rc = DiceInfo.RarityColor(card.rarity);
        ImpactFX.Clash(mid, rc);
        ClashSpark.Burst(mid, rc, art ? 34 : 22, art ? 6f : 4.8f);
        FxQuad.Spawn(ImpactFX.RingTexture(), mid, rc, 0.4f, Vector2.one * 0.5f, Vector2.one * (art ? 4.4f : 3.2f));
        if (art) FxQuad.Spawn(ImpactFX.StarTexture(), mid, Color.white, 0.25f, Vector2.one * 3f, Vector2.one * 0.6f, Random.Range(0f, 90f), 240f);
        StagePostFX.Punch(art ? 0.6f : 0.35f);
        if (BattleCamera.Instance != null) BattleCamera.Instance.Shake(art ? 0.18f : 0.1f, 0.22f);
    }

    /// <summary>정밀 · 걸작 태엽판의 공격이 들어갔을 때: 등급 빛 자국을 한 겹 더, 태엽판 이름이 크게 뜬다</summary>
    private void SpecialHitFx(Vector3 hitPoint, Unit winner, Unit loser, DiceData die, CardData card)
    {
        bool art = SkillCutIn.IsMasterwork(card);
        Color rc = DiceInfo.RarityColor(card.rarity);
        ImpactFX.Hit(hitPoint + Vector3.up * 0.15f, winner.transform.position, die.diceDetail, rc, true);
        FxQuad.Spawn(ImpactFX.RingTexture(), hitPoint, rc, 0.5f, Vector2.one * 0.8f, Vector2.one * (art ? 6f : 4.2f));
        FxQuad.Spawn(ImpactFX.GlowTexture(), hitPoint, rc, 0.4f, Vector2.one * (art ? 4.5f : 3f), Vector2.one * 1f);
        ClashSpark.Burst(hitPoint, rc, art ? 50 : 30, art ? 8f : 6f);
        FxLight.Spawn(hitPoint, rc, art ? 5f : 3.5f, art ? 14f : 10f, art ? 0.45f : 0.3f);
        DamagePopup.Spawn(HeadPosition(loser) + Vector3.up * 1.7f, $"{card.cardName}!", rc, art ? 1.35f : 1.1f);
        if (BattleCamera.Instance != null)
        {
            BattleCamera.Instance.Shake(art ? 0.45f : 0.25f, art ? 0.45f : 0.3f);
            BattleCamera.Instance.Punch(1f);
        }
        StagePostFX.Punch(1f);
        StageBackdrop.Impact(1f);
        Sfx.Play(SfxId.HitHuge, art ? 1f : 0.7f);
    }

    /// <summary>동점: 양쪽이 함께 튕겨난다.</summary>
    private IEnumerator TieFxRoutine(Unit a, Unit b)
    {
        Vector3 mid = (a.transform.position + b.transform.position) * 0.5f + Vector3.up * 1.2f;
        ClashSpark.Burst(mid, Color.white, 20, 4f);
        Sfx.Play(SfxId.Tie);
        ImpactFX.Clash(mid, Color.white);
        StagePostFX.Punch(0.25f);

        Coroutine aBack = StartCoroutine(a.KnockbackRoutine(b.transform.position, knockbackDistance * 0.6f, 0.35f));
        Coroutine bBack = StartCoroutine(b.KnockbackRoutine(a.transform.position, knockbackDistance * 0.6f, 0.35f));
        if (BattleCamera.Instance != null) BattleCamera.Instance.Shake(0.1f, 0.15f);
        StageBackdrop.Impact(0.3f);

        yield return aBack;
        yield return bBack;
    }

    /// <summary>충격 자국의 색 — 절단은 붉게, 천공은 차갑게, 충격은 뜨겁게</summary>
    private static Color HitMarkColor(DiceDetail detail)
    {
        switch (detail)
        {
            case DiceDetail.Slash:  return UITheme.Fx.HitSlash;
            case DiceDetail.Thrust: return UITheme.Fx.HitThrust;
            default:                return UITheme.Fx.HitBlunt;
        }
    }

    /// <summary>큰 피해 순간 시간을 거의 멈춰서 타격감을 준다.</summary>
    private IEnumerator HitStopRoutine(float duration)
    {
        GameTime.Slow = 0.05f;
        yield return new WaitForSecondsRealtime(duration / GameTime.Rate);   // 배속이면 멈칫도 짧게
        GameTime.Slow = 1f;
    }

    private bool lastBlowShown;   // 전투마다 한 번

    /// <summary>승패를 가른 일격: 잠깐 느려진다</summary>
    private IEnumerator LastBlowRoutine()
    {
        if (lastBlowShown) yield break;
        lastBlowShown = true;
        GameTime.Slow = 0.3f;
        yield return new WaitForSecondsRealtime(0.25f);
        GameTime.Slow = 1f;
    }

    private void ShowRollPopup(Unit unit, DiceData die, int roll, int bonus)
    {
        if (die == null) return;

        string text = bonus != 0 ? $"{roll} ({bonus:+0;-0})" : roll.ToString();
        Color color = bonus > 0 ? boostedPopupColor : bonus < 0 ? statusDebuffColor
                    : die.diceType == DiceType.Attack ? attackPopupColor : defensePopupColor;
        DamagePopup.Spawn(HeadPosition(unit), text, color, 1f);
    }

    /// <summary>유닛 머리 위 위치 (Renderer 크기 기준, 없으면 대충 1.5m 위).</summary>
    private static Vector3 HeadPosition(Unit unit)
    {
        if (unit.bodyRenderer != null)
        {
            Bounds bounds = unit.bodyRenderer.bounds;
            return new Vector3(bounds.center.x, bounds.max.y + 0.3f, bounds.center.z);
        }
        return unit.transform.position + Vector3.up * 1.5f;
    }

    // ─────────────────────────── 승패 판정 ───────────────────────────

    /// <summary>디버그: 유닛을 즉사시킨다. 라운드 진행 중이면 진행 루프가 승패를 판정하고, 아니면 바로 판정한다.</summary>
    public void DebugKill(Unit unit)
    {
        if (unit == null || !unit.IsAlive || Phase == BattlePhase.End) return;

        Log($"[디버그] {unit.unitName} 즉사");
        unit.TakeDamage(unit.Hp);
        UpdateHUD();
        if (!IsBusy) CheckBattleEnd();
    }

    private bool CheckBattleEnd()
    {
        if (Phase == BattlePhase.End) return true;

        if (IsDuel)
        {
            bool a = TeamAlive(0), b = TeamAlive(1);
            if (a && b) return false;
            EndDuel(a == b ? 0 : TeamAlive(me.team) ? 1 : -1);   // 둘 다 쓰러지면 비김
            return true;
        }

        if (!AnySeatAlive()) { EndBattle(false); return true; }   // 플레이어 편이 모두 쓰러졌다

        bool allDead = true;   // 살아 있는 적이 하나도 없으면 클리어 (적을 안 배치한 무대도 자동 클리어)
        foreach (Unit e in enemies)
        {
            if (e != null && e.IsAlive) { allDead = false; break; }
        }

        if (allDead) { EndBattle(true); return true; }
        return false;
    }

    private void EndBattle(bool victory)
    {
        if (Phase == BattlePhase.End) return;
        Phase = BattlePhase.End;
        ClockDial.Close();
        StopClockTime();   // 히트스톱 도중에 끝나도 느려진 채로 남지 않게
        UpdateHUD();

        if (BattleCamera.Instance != null) BattleCamera.Instance.Release();

        if (victory)
        {
            LogTitle("무대 클리어!");
            Sfx.Play(SfxId.Victory, 1f, 0f);
            StartCoroutine(VictoryRoutine());
        }
        else
        {
            LogTitle("패배...");
            Sfx.Play(SfxId.Defeat, 1f, 0f);
            StartCoroutine(DefeatRoutine());
        }
    }

    /// <summary>패배: 쓰러지는 모습을 보여 준 뒤에 결과 화면으로</summary>
    private IEnumerator DefeatRoutine()
    {
        yield return StartCoroutine(LastBlowRoutine());
        yield return new WaitForSeconds(1f);
        GameManager.Instance.OnBattleLost();
    }

    /// <summary>대전 끝: 1 = 이김 · 0 = 비김 · -1 = 짐. 결과 화면(다시 하기 · 나가기)은 DuelRun이 띄운다</summary>
    private void EndDuel(int result)
    {
        if (Phase == BattlePhase.End) return;
        Phase = BattlePhase.End;
        ClockDial.Close();
        StopClockTime();
        UpdateHUD();
        if (BattleCamera.Instance != null) BattleCamera.Instance.Release();
        LogTitle(result > 0 ? "대전 승리!" : result < 0 ? "대전 패배..." : "비겼다");
        Sfx.Play(result >= 0 ? SfxId.Victory : SfxId.Defeat, 1f, 0f);
        BattleSeat foe = seats.Find(s => s.team != me.team);
        DuelRun.Finished(result, me.unit != null ? Mathf.Max(0, me.unit.Hp) : 0, foe != null && foe.unit != null ? Mathf.Max(0, foe.unit.Hp) : 0, round);
    }

    /// <summary>승리: "승리!" 연출 → 적의 태엽판 한 장을 골라 흡수 (전투마다 확정) → 다음 챕터로</summary>
    private IEnumerator VictoryRoutine()
    {
        yield return StartCoroutine(LastBlowRoutine());   // 즉발 · 과열로 끝났으면 여기서 (맞물림으로 끝났으면 이미 보여 줬다)
        yield return new WaitForSeconds(0.6f);   // 마지막 일격의 여운

        List<CardData> spoils = new List<CardData>();
        foreach (EnemySpawnInfo info in stage.enemies)
        {
            if (info != null && info.enemy != null && info.enemy.deck != null) spoils.AddRange(info.enemy.deck);
        }

        List<CardData> picked = null;
        const int pickCount = 1;   // 언제나 한 장 (장력으로 늘지 않는다) — 고르지 않고 넘어가도 된다
        Log("적의 기억 하나를 삼킬 수 있다 (안 삼키고 넘어가도 된다).");
        yield return VictoryScreen.Play(this, pickCount, spoils, GameManager.Instance.AbsorbedSourceNames(), p => picked = p);

        GameManager.Instance.OnBattleWon(picked);
    }

    // ─────────────────────────── 적 생성 ───────────────────────────

    /// <summary>무한 모드의 강화를 방금 불러낸 적들에게 건다 (한 번 쓰면 되돌린다)</summary>
    private void ApplyEnemyBoost()
    {
        float hpScale = Mathf.Max(0.1f, NextEnemyHpScale);
        int party = seats.Count;
        if (party > 1 && !IsDuel)
        {
            // 함께 싸우는 사람이 많을수록: 체력 x(1 + 0.6 x (인원-1)) · 적마다 행동 +(인원-1) (노릴 사람이 늘었으니)
            hpScale *= 1f + 0.6f * (party - 1);
            foreach (Unit e in enemies) if (e != null) e.actionsPerRound = Mathf.Max(1, e.actionsPerRound) + party - 1;
            Log($"<color={UITheme.HexEnemy}>{party}명이 함께 싸운다. 적 체력 x{1f + 0.6f * (party - 1):0.#} · 행동 +{party - 1}</color>");
        }
        int power = Mathf.Max(0, NextEnemyPower);
        bool hide = NextHideIdentity;
        NextEnemyHpScale = 1f;
        NextEnemyPower = 0;
        NextHideIdentity = false;
        int extra = Mathf.Max(0, NextExtraTraits), extraN = Mathf.Max(1, NextExtraTraitAmount);
        NextExtraTraits = 0;
        NextExtraTraitAmount = 1;
        if (extra > 0) GiveRandomTraits(extra, extraN);
        List<EnemyTraitEntry> forced = NextForcedTraits;
        NextForcedTraits = null;
        if (forced != null && forced.Count > 0)
        {
            foreach (Unit e in enemies)
            {
                if (e == null) continue;
                foreach (EnemyTraitEntry t in forced) e.extraTraits.Add(new EnemyTraitEntry { trait = t.trait, amount = t.amount });
            }
            List<string> names = forced.ConvertAll(t => $"{EnemyTypeInfo.Name(t.trait)} {t.amount}");
            Log($"<color={UITheme.HexEnemy}>제약: 모든 적에게 [{string.Join("] [", names)}]</color>");
        }
        if (hpScale == 1f && power == 0 && !hide) return;

        foreach (Unit e in enemies)
        {
            if (e == null) continue;
            if (hpScale != 1f) e.RestoreVitals(Mathf.Max(1, Mathf.RoundToInt(e.MaxHp * hpScale)), Mathf.Max(1, Mathf.RoundToInt(e.MaxHp * hpScale)));
            e.powerBonus = power;
            if (hide) { e.unitName = HiddenName; e.kindName = HiddenName; }
        }
        Log(hpScale < 1f && power == 0
            ? $"<color={UITheme.HexGood}>적 체력 x{hpScale:0.##}</color>"
            : $"<color={UITheme.HexEnemy}>적 강화: 체력 x{hpScale:0.##} · 모든 칸 위력 +{power}</color>");
    }

    /// <summary>무한 모드에서 적마다 아직 없는 특성을 count개 무작위로 덧붙인다</summary>
    /// <summary>다음 전투의 모든 적에게 덧붙일 특성 (무한 모드 제약 — 한 번 쓰고 비운다)</summary>
    public static List<EnemyTraitEntry> NextForcedTraits;

    /// <summary>무한 모드 제약으로 고를 수 있는 적 특성들 (EndlessConstraints가 하나씩 제약으로 만든다)</summary>
    public static readonly EnemyTrait[] EndlessTraitPool =
    {
        EnemyTrait.Shell, EnemyTrait.Regen, EnemyTrait.RustAura, EnemyTrait.Punctual, EnemyTrait.Counter, EnemyTrait.Leech,
        EnemyTrait.Thorns, EnemyTrait.Enrage, EnemyTrait.Guardian, EnemyTrait.Nocturnal, EnemyTrait.Martyr, EnemyTrait.Ambush, EnemyTrait.Hex,
    };

    private void GiveRandomTraits(int count, int amount)
    {
        EnemyTrait[] pool = EndlessTraitPool;
        foreach (Unit e in enemies)
        {
            if (e == null) continue;
            List<EnemyTrait> options = new List<EnemyTrait>(pool);
            options.RemoveAll(t => e.TraitN(t) > 0);
            List<string> added = new List<string>();
            for (int i = 0; i < count && options.Count > 0; i++)
            {
                EnemyTrait t = options[BattleRng.Range(0, options.Count)];
                options.Remove(t);
                e.extraTraits.Add(new EnemyTraitEntry { trait = t, amount = amount });
                added.Add(EnemyTypeInfo.Name(t));
            }
            if (added.Count > 0) Log($"<color={UITheme.HexEnemy}>{e.unitName}에게 특성 [{string.Join("] [", added)}] 덧붙음</color>");
        }
    }

    private void SpawnEnemies()
    {
        // 이전 무대의 유닛 정리
        foreach (Unit e in enemies)
        {
            if (e != null) Destroy(e.gameObject);
        }
        enemies.Clear();

        HashSet<string> usedNames = new HashSet<string>();   // 같은 무대에서 별명이 겹치지 않게
        foreach (EnemySpawnInfo info in stage.enemies)
        {
            if (info == null || info.enemy == null) continue;

            GameObject go;
            if ((go = CustomContent.SpawnLook(info.enemy, info.spawnPosition)) != null)
            {
                // 편집기에서 만든 3D 적 (부품 조립 · 크기를 바꾼 기존 모델)
            }
            else if (info.enemy.modelPrefab != null)
            {
                go = Instantiate(info.enemy.modelPrefab, info.spawnPosition, Quaternion.identity);
            }
            else if (spriteMode)
            {
                // 2.5D: 바닥 위에 선 2D 스프라이트 (그림이 없으면 Tint Color 실루엣)
                go = new GameObject(info.enemy.enemyName);
                Vector3 pos = info.spawnPosition;
                pos.y = spriteGroundY;   // 스프라이트는 발이 루트 위치 → 바닥 높이에 맞춘다
                go.transform.position = pos;

                // 그림이 없으면 자동 일러스트 (이름으로 생김새, Tint Color로 색) — 포즈 그림도 같이
                SpriteCharacter sc = go.AddComponent<SpriteCharacter>();
                Sprite art = info.enemy.sprite;
                PoseSprites poses = info.enemy.poses;
                if (art == null)
                {
                    Illustrator.CharacterArt gen = Illustrator.Character(info.enemy.enemyName, info.enemy.tintColor);
                    art = gen.idle;
                    if (poses == null || poses.IsEmpty) poses = gen.poses;
                }
                sc.Setup(art, info.enemy.spriteHeight, Color.white);   // Unit을 붙이기 전에 외형 완성
                sc.poses = poses;
            }
            else
            {
                // 외형 프리팹이 없으면 기본 큐브로 생성
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.position = info.spawnPosition;
                go.transform.localScale = Vector3.one * 2f;

                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.material.color = info.enemy.tintColor;
            }

            Unit unit = go.GetComponent<Unit>();
            if (unit == null) unit = go.AddComponent<Unit>();

            unit.Init(PickNickname(info.enemy, usedNames), info.enemy.maxHp, info.enemy.deck, info.enemy.resistance);
            unit.kindName = info.enemy.enemyName;
            unit.enemyData = info.enemy;
            unit.slotNumber = enemies.Count + 1;   // 머리 위 [번호] — 숫자 키로 대상 지정
            unit.actionsPerRound = info.enemy.actionsPerRound;
            unit.behavior = info.enemy.behavior;
            unit.trait = info.enemy.trait;
            unit.traitAmount = info.enemy.traitAmount;
            if (info.enemy.extraTraits != null)
                foreach (EnemyTraitEntry x in info.enemy.extraTraits)
                    if (x != null && x.trait != EnemyTrait.None) unit.extraTraits.Add(new EnemyTraitEntry { trait = x.trait, amount = x.amount });
            // [포식] 배가 꺼진 그림 · 홀쭉한 그림을 미리 그려 둔다 (뱉는 순간 멈칫하지 않게)
            if (unit.TraitN(EnemyTrait.Glutton) > 0 && go.GetComponent<SpriteCharacter>() != null)
                for (int stage = 1; stage <= 2; stage++)
                    Illustrator.Character(EnemyPainter.BellyName(info.enemy.enemyName, stage), info.enemy.tintColor);
            // [낮밤형] 밤의 모습도 미리 그려 둔다
            if (unit.behavior == EnemyBehavior.DayNight && go.GetComponent<SpriteCharacter>() != null)
                Illustrator.Character(EnemyPainter.NightName(info.enemy.enemyName, true), info.enemy.tintColor);
            unit.CaptureHome();
            unit.OnDead += HandleUnitDead;
            enemies.Add(unit);
        }

        if (enemies.Count == 0 && !IsDuel)
            Debug.LogWarning("무대에 배치된 적이 없습니다! Battle Stage 에셋에서 적을 추가하세요.");
    }

    /// <summary>EnemyData의 별명 중 이 무대에서 아직 안 쓴 것을 무작위로. 별명이 없거나 다 썼으면 종류 이름.</summary>
    private static string PickNickname(EnemyData data, HashSet<string> used)
    {
        List<string> free = new List<string>();
        if (data.nicknames != null)
        {
            foreach (string n in data.nicknames)
            {
                if (!string.IsNullOrWhiteSpace(n) && !used.Contains(n)) free.Add(n);
            }
        }
        bool known = GameManager.Instance != null && GameManager.Instance.SpokeInStory(data.enemyName);   // 방금 말을 나눈 상대는 제 이름으로
        string name = free.Count > 0 && !known ? free[BattleRng.Range(0, free.Count)] : data.enemyName;
        used.Add(name);
        return name;
    }

    /// <summary>전투 시작: 플레이어는 적들 쪽, 적들은 플레이어 쪽을 바라본다 (2.5D 스프라이트 좌우).</summary>
    private void FaceOpponents()
    {
        if (IsDuel)
        {
            foreach (BattleSeat s in seats)
            {
                List<Unit> foes = FoesOf(s.unit);
                if (s.unit != null && foes.Count > 0) s.unit.FaceTowards(foes[0].transform.position);
            }
            return;
        }
        if (playerUnit == null || enemies.Count == 0) return;

        Vector3 enemyCenter = Vector3.zero;
        foreach (Unit e in enemies) enemyCenter += e.transform.position;
        enemyCenter /= enemies.Count;

        foreach (BattleSeat seat in seats) if (seat.unit != null) seat.unit.FaceTowards(enemyCenter);
        foreach (Unit e in enemies) e.FaceTowards(playerUnit.transform.position);
    }

    /// <summary>플레이어와 적 머리 위에 HP/상태이상 표시를 붙인다 (이미 있으면 건너뜀).</summary>
    private void AttachStatusLabels()
    {
        if (!showStatusLabels) return;

        foreach (BattleSeat seat in seats) if (seat.unit != null) UnitStatusLabel.AttachTo(seat.unit);
        foreach (Unit e in enemies)
        {
            if (e != null) UnitStatusLabel.AttachTo(e);
        }
    }

    private void HandleUnitDead(Unit unit)
    {
        Log($"{unit.unitName} 이(가) 쓰러졌다!");
        if (!unit.isPlayer)
        {
            RunStats.Kill();
            RunItemHook(item => item.onEnemyKilled != null, item => item.onEnemyKilled(this, unit));
        }
        EnemyBarks.Say(unit, BarkKind.Death, 0.85f);   // 쓰러지며 남기는 한마디
        PassCurse(unit);

        // 적 특성 [폭발]: 쓰러지면서 상대를 휩쓴다
        // 적 특성 [순교]: 쓰러지며 동료들을 북돋운다
        int martyr = unit.isPlayer ? 0 : unit.TraitN(EnemyTrait.Martyr);
        if (martyr > 0)
        {
            foreach (Unit o in enemies)
            {
                if (o == null || o == unit || !o.IsAlive) continue;
                o.AddStatus(StatusType.Strength, martyr, false);
                if (clashFx) StatusPopup(o, $"순교 탄력 +{martyr}", statusBuffColor);
            }
            Log($"  [순교] {unit.unitName}이(가) 쓰러지며 동료들에게 탄력 {martyr}");
        }

        int volatileN = unit.isPlayer ? 0 : unit.TraitN(EnemyTrait.Volatile);
        Unit blasted = volatileN > 0 ? PickSeatTarget() : null;
        if (volatileN > 0 && blasted != null && blasted.IsAlive)
        {
            int blast = DealExtraDamage(blasted, volatileN, "폭발", overwindColor);
            Log($"  [폭발] {unit.unitName}이(가) 터졌다 → {blasted.unitName}에게 피해 {blast}");
            if (clashFx)
            {
                ClashSpark.Burst(unit.transform.position + Vector3.up * 0.8f, overwindColor, 30, 6f);
                ImpactFX.Clash(unit.transform.position + Vector3.up * 0.8f, overwindColor);
            }
            StageBackdrop.Impact(0.8f);
        }
    }

    // ─────────────────────────── 기타 유틸 ───────────────────────────

    private CardInstance GetRandomEnemyCard(Unit enemy)
    {
        if (enemy.personalDeck == null || enemy.personalDeck.Count == 0) return null;
        CardData data = enemy.personalDeck[BattleRng.Range(0, enemy.personalDeck.Count)];
        return new CardInstance(data);
    }

    /// <summary>고르던 태엽판 취소 (시계판 바깥을 눌렀을 때)</summary>
    public void CancelSelection()
    {
        CancelPendingCard();
        TimelineChanged();
    }

    private void CancelPendingCard()
    {
        if (pendingCard != null && pendingCard.view != null)
            pendingCard.view.SetSelected(false);
        pendingCard = null;
    }

    private void UpdateHUD()
    {
        if (kiText != null) kiText.text = $"기력 {CurrentKi}/{MaxKi}" + (pendingKi > 0 ? $" <size=24>(+{pendingKi})</size>" : "") + (UsesWater ? $" · 물 {Water}" : "");


        if (phaseText != null)
        {
            switch (Phase)
            {
                case BattlePhase.PlayerTurn: phaseText.text = ""; break;   // 계획 단계는 따로 적지 않는다 (시계판과 손패가 말해 준다)
                case BattlePhase.EnemyTurn:  phaseText.text = $"<color={UITheme.HexBrass}>시계 진행 {CurrentHour}시</color>"; break;
                case BattlePhase.End:        phaseText.text = "전투 종료"; break;
                default:                     phaseText.text = ""; break;
            }
        }
    }

    /// <summary>바깥(멀티 등)에서 전투 기록에 한 줄</summary>
    public void Notice(string message) { Log(message); }

    /// <summary>할 수 없는 조작을 했을 때: 전투 기록에 남기고 화면 위쪽에도 잠깐 띄운다 (기록 창을 안 봐도 알 수 있게)</summary>
    private void Warn(string message)
    {
        Log(message);
        PauseMenu.Toast(message);
        Sfx.Play(SfxId.Reject);
    }

    private const string TitleMark = "";

    /// <summary>무대 시작 · 시계 진행 · 승패처럼 로그를 나누는 제목 줄 (굵은 황동 글자)</summary>
    private void LogTitle(string title) { Log(TitleMark + title); }

    private void Log(string message)
    {
        bool title = message.StartsWith(TitleMark);
        if (title) message = message.Substring(TitleMark.Length);
        Debug.Log($"[전투] {message}");

        if (battleLogText == null) return;

        // 제목 줄은 황동색 굵은 글자로 (줄표 장식 없이)
        string line = title ? $"<b><color={UITheme.HexBrass}>{message}</color></b>" : message;
        logLines.Insert(0, line);                          // 최신 로그가 위로 (아래로 스크롤하면 이전 기록)
        while (logLines.Count > Mathf.Max(1, maxLogLines)) logLines.RemoveAt(logLines.Count - 1);
        battleLogText.text = string.Join("\n", logLines);
    }
}
