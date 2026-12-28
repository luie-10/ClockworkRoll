using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>라운드 단위 상태이상 (녹은 따로 — 누적되고 주사위를 굴릴 때마다 벗겨지는 방식이라)</summary>
public enum StatusType
{
    Strength,   // 탄력: 공격 주사위 위력 +n
    Endurance,  // 견고: 수비 주사위 위력 +n
    Feeble,     // 풀림: 공격 주사위 위력 -n
    Fragile,    // 균열: 공격 주사위에 맞을 때 피해 +n
    Paralysis,  // 정지: 주사위 n개가 최솟값으로 굴러감 (굴릴 때마다 1씩 줄어듦)
    Plating     // 철갑: 공격에 맞을 때 받는 피해 -n
}

/// <summary>
/// 씬에 배치되는 3D 전투 유닛 (플레이어 / 적 공용).
/// 클릭 판정을 위해 Collider 가 반드시 필요하다.
/// </summary>
public class Unit : MonoBehaviour
{
    public string unitName = "이름 없는 유닛";
    [Tooltip("종류 이름 (적: EnemyData의 Enemy Name). 별명과 다르면 이름 옆에 작게 표시")]
    public string kindName;

    /// <summary>모든 칸 위력 +n (무한 모드에서 회차가 오를수록 적이 세진다). Init이 0으로 되돌린다</summary>
    [System.NonSerialized] public int powerBonus;
    [Tooltip("적: 무대 안에서의 번호 (1부터) — 머리 위 [번호], 숫자 키로 대상 지정")]
    public int slotNumber;
    public bool isPlayer = false;

    [SerializeField] private int maxHp = 50;

    [Header("피격 연출")]
    public Renderer bodyRenderer;   // 비워두면 자식의 Renderer를 자동으로 찾음
    public Color hitColor = new Color(0.9f, 0.2f, 0.2f);
    public Color deadColor = new Color(0.3f, 0.3f, 0.3f);

    [Header("애니메이션 (선택 — 캐릭터 모델용, 비워두면 자식에서 자동 탐색)")]
    public Animator animator;

    [Header("내성 (절단/천공/충격 공격을 맞을 때 피해 배율: 보통 x1.0 / 허점 x1.5 / 급소 x2.0)")]
    public ResistanceSet resistance = new ResistanceSet();

    public int MaxHp { get { return maxHp; } }
    public int Hp { get; private set; }
    public bool IsAlive { get { return Hp > 0; } }

    /// <summary>적 AI가 사용하는 태엽판(카드) 목록 — SpawnEnemies에서 EnemyData로부터 복사됨</summary>
    public List<CardData> personalDeck = new List<CardData>();

    [Tooltip("적: 한 라운드(시계판 한 바퀴)에 하는 행동 수")]
    public int actionsPerRound = 1;

    [Header("적 유형 (SpawnEnemies에서 EnemyData로부터 복사됨)")]
    public EnemyBehavior behavior = EnemyBehavior.Random;
    public EnemyTrait trait = EnemyTrait.None;
    public int traitAmount = 1;
    /// <summary>추가 특성 (에셋의 extraTraits + 무한 모드에서 덧붙는 특성)</summary>
    [NonSerialized] public List<EnemyTraitEntry> extraTraits = new List<EnemyTraitEntry>();

    /// <summary>[포식] 전투를 시작할 때 삼키고 있던 태엽판 수 (뱃속이 얼마나 비었는지 재는 기준)</summary>
    [NonSerialized] public int deckStart;
    /// <summary>[포식] 배 모양 단계: 0 = 빵빵 · 1 = 덜 빵빵 · 2 = 홀쭉 (그림이 바뀐다)</summary>
    [NonSerialized] public int bellyStage;
    /// <summary>[낮밤형] 지금 밤의 모습인가 (7시에 밤, 라운드가 시작되면 아침)</summary>
    [NonSerialized] public bool nightForm;

    /// <summary>그 특성의 수치 맞물림 (없으면 0)</summary>
    public int TraitN(EnemyTrait t)
    {
        if (t == EnemyTrait.None) return 0;
        int n = trait == t ? traitAmount : 0;
        if (extraTraits != null)
            foreach (EnemyTraitEntry x in extraTraits) if (x != null && x.trait == t) n += x.amount;
        return Mathf.Max(0, n);
    }

    /// <summary>걸려 있는 모든 특성 (수치 0 · None 제외)</summary>
    public IEnumerable<EnemyTraitEntry> AllTraits()
    {
        if (trait != EnemyTrait.None && traitAmount > 0) yield return new EnemyTraitEntry { trait = trait, amount = traitAmount };
        if (extraTraits == null) yield break;
        foreach (EnemyTraitEntry x in extraTraits)
            if (x != null && x.trait != EnemyTrait.None && x.amount > 0) yield return x;
    }

    /// <summary>적: 이 유닛을 만든 데이터 (말풍선 대사 등). 플레이어는 null</summary>
    [System.NonSerialized] public EnemyData enemyData;

    /// <summary>순서형: 다음에 쓸 덱 위치</summary>
    [System.NonSerialized] public int patternStep;

    public event Action<Unit, int> OnDamaged;   // (피격 유닛, 피해량)
    public event Action<Unit> OnDead;

    private Color originalColor = Color.white;

    void Awake()
    {
        Hp = maxHp;

        if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null) originalColor = GetBodyColor();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    /// <summary>유닛 초기화 (전투 시작 시 BattleManager가 호출)</summary>
    public void Init(string newName, int newMaxHp, List<CardData> deck = null, ResistanceSet newResistance = null)
    {
        unitName = newName;
        maxHp = newMaxHp;
        Hp = newMaxHp;
        personalDeck = deck != null ? new List<CardData>(deck) : new List<CardData>();
        deckStart = personalDeck.Count;
        bellyStage = 0;
        nightForm = false;
        if (newResistance != null) resistance = newResistance.Clone();
        patternStep = 0;
        powerBonus = 0;
        if (extraTraits == null) extraTraits = new List<EnemyTraitEntry>();
        extraTraits.Clear();
        ClearStatus();

        if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null) SetBodyColor(originalColor);

        SpriteCharacter sc = GetComponent<SpriteCharacter>();
        if (sc != null) sc.ResetPose();   // 이전 무대에서 쓰러진 자세 등이 남지 않게
    }

    /// <summary>외형(그림/색)을 바꾼 뒤 호출 — 피격 깜빡임이 끝나면 돌아갈 '원래 색'을 다시 기억한다</summary>
    public void RememberBodyColor()
    {
        if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null) originalColor = GetBodyColor();
    }

    /// <summary>최대 체력을 늘리거나 줄인다 (부품). 늘어난 만큼 현재 체력도 오르고, 줄면 최대치에 맞춘다</summary>
    public void ChangeMaxHp(int delta)
    {
        maxHp = Mathf.Max(1, maxHp + delta);
        Hp = Mathf.Clamp(Hp + Mathf.Max(0, delta), 1, maxHp);
    }

    public void RestoreFullHp()
    {
        Hp = maxHp;
    }

    /// <summary>이어하기: 저장해 둔 최대 체력 · 체력으로 되돌린다</summary>
    public void RestoreVitals(int newMaxHp, int newHp)
    {
        maxHp = Mathf.Max(1, newMaxHp);
        Hp = Mathf.Clamp(newHp, 1, maxHp);
    }

    /// <summary>쓰러진 유닛을 다시 일으켜 세운다 — Die()가 바꾼 자세 · 색 · 클릭 · 빛을 되돌린다. 체력은 부르는 쪽이 먼저 정한다 (RestoreVitals)</summary>
    public void Revive()
    {
        if (Hp <= 0) Hp = 1;

        SpriteCharacter sc = GetComponent<SpriteCharacter>();
        if (sc != null) sc.ResetPose();
        if (animator != null && animator.runtimeAnimatorController != null) animator.Rebind();
        if (bodyRenderer != null) SetBodyColor(originalColor);

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = true;
        foreach (Light l in GetComponentsInChildren<Light>()) l.enabled = true;
    }

    /// <summary>공격 주사위 피해에 내성 배율을 적용한 최종 피해 (반올림).</summary>
    public int ApplyResistance(int rawDamage, DiceDetail attackType, out Resistance applied)
    {
        applied = resistance != null ? resistance.Get(attackType) : Resistance.Normal;
        return Mathf.RoundToInt(rawDamage * ResistanceSet.Multiplier(applied));
    }

    public void TakeDamage(int amount)
    {
        if (!IsAlive || amount <= 0) return;

        Hp = Mathf.Max(0, Hp - amount);
        if (OnDamaged != null) OnDamaged(this, amount);

        StartCoroutine(HitFlashRoutine());

        if (Hp <= 0)
        {
            Die();
            if (OnDead != null) OnDead(this);
        }
    }

    // ─────────────────────────── 상태이상 (녹) ───────────────────────────

    /// <summary>
    /// 현재 녹 수치 — 굴리는 주사위의 최댓값이 이만큼 깎인다 (최솟값 아래로는 안 내려감).
    /// 주사위를 하나 굴릴 때마다 녹이 1씩 벗겨진다 (녹 3 → 다음 주사위들 -3, -2, -1).
    /// </summary>
    public int Rust { get; private set; }

    /// <summary>다음 라운드에 들어올 녹 ([적중시] 다음 턴 녹 n)</summary>
    public int PendingRust { get; private set; }

    public void AddRust(int amount, bool nextTurn)
    {
        if (!IsAlive || amount <= 0) return;

        if (nextTurn) PendingRust += amount;
        else Rust += amount;
    }

    /// <summary>
    /// 과열 — 라운드가 시작될 때마다 이만큼 피해를 입고, 절반(내림)으로 식는다.
    /// 녹처럼 라운드를 넘어 남는다 (한 번 크게 붙이면 여러 라운드에 걸쳐 탄다).
    /// </summary>
    public int Burn { get; private set; }

    public void AddBurn(int amount)
    {
        if (IsAlive && amount > 0) Burn += amount;
    }

    /// <summary>라운드 시작: 과열이 절반으로 식는다</summary>
    public void CoolBurn()
    {
        Burn /= 2;
    }

    /// <summary>
    /// 저주 — 라운드가 지나도 사라지지 않는다. CurseStep마다 모든 칸 위력 -1 (최대 -MaxCursePenalty).
    /// 저주를 안고 쓰러지면 같은 편의 다른 하나에게 옮겨 간다 (BattleManager.PassCurse).
    /// </summary>
    public int Curse { get; private set; }
    public const int CurseStep = 5, MaxCursePenalty = 3;
    public int CursePenalty { get { return Mathf.Min(MaxCursePenalty, Curse / CurseStep); } }

    public void AddCurse(int amount)
    {
        if (IsAlive && amount > 0) Curse += amount;
    }

    /// <summary>저주를 모두 거둔다. 거둔 양을 돌려준다</summary>
    public int TakeCurse()
    {
        int had = Curse;
        Curse = 0;
        return had;
    }

    /// <summary>녹이 반영된 주사위 최댓값</summary>
    public int RustedMax(DiceData die)
    {
        return Mathf.Max(die.minRoll, die.maxRoll - Rust);
    }

    /// <summary>주사위를 굴린 뒤 호출 — 녹이 1 벗겨진다.</summary>
    public void WearRust()
    {
        if (Rust > 0) Rust--;
    }

    /// <summary>새 라운드 시작 — 지난 라운드의 탄력/풀림 등은 사라지고, 대기 중이던 녹·상태이상이 들어온다.</summary>
    public void ActivatePendingStatus()
    {
        Rust += PendingRust;
        PendingRust = 0;

        for (int i = 0; i < status.Length; i++)
        {
            status[i] = pendingStatus[i];
            pendingStatus[i] = 0;
        }
    }

    public void ClearStatus()
    {
        Rust = 0;
        PendingRust = 0;
        Burn = 0;
        Curse = 0;
        Array.Clear(status, 0, status.Length);
        Array.Clear(pendingStatus, 0, pendingStatus.Length);
    }

    // ─────────────────────────── 상태이상 (탄력 · 견고 · 풀림 · 균열 · 정지) ───────────────────────────
    // 이번 턴 동안만 유지된다 (다음 턴이 시작되면 사라짐). "다음 턴 n"은 pending에 쌓였다가 다음 턴에 들어온다.

    private readonly int[] status = new int[Enum.GetValues(typeof(StatusType)).Length];
    private readonly int[] pendingStatus = new int[Enum.GetValues(typeof(StatusType)).Length];

    public int GetStatus(StatusType type) { return status[(int)type]; }
    public int GetPendingStatus(StatusType type) { return pendingStatus[(int)type]; }

    public void AddStatus(StatusType type, int amount, bool nextTurn)
    {
        if (!IsAlive || amount <= 0) return;

        if (nextTurn) pendingStatus[(int)type] += amount;
        else status[(int)type] += amount;
    }

    /// <summary>주사위를 굴릴 때 호출. 정지가 있으면 1 소모하고 true (= 이 주사위는 최솟값).</summary>
    public bool ConsumeParalysis()
    {
        if (status[(int)StatusType.Paralysis] <= 0) return false;
        status[(int)StatusType.Paralysis]--;
        return true;
    }

    /// <summary>체력 회복 (최대 체력까지). 실제 회복량을 돌려준다.</summary>
    public int Heal(int amount)
    {
        if (!IsAlive || amount <= 0) return 0;
        int before = Hp;
        Hp = Mathf.Min(maxHp, Hp + amount);
        return Hp - before;
    }

    // ─────────────────────────── 이동 연출 ───────────────────────────

    /// <summary>전투 시작 시 기본 위치를 기록 (맞물림이 끝나면 이 자리로 복귀)</summary>
    public void CaptureHome()
    {
        HomePosition = transform.position;
    }

    public Vector3 HomePosition { get; private set; }

    /// <summary>target 위치로 duration초 만큼 부드럽게 이동 (코루틴으로 사용)</summary>
    public IEnumerator MoveToRoutine(Vector3 target, float duration)
    {
        if (duration <= 0f)
        {
            transform.position = target;
            yield break;
        }

        Vector3 start = transform.position;
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            transform.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }

        transform.position = target;
    }

    // ─────────────────────────── 맞물림 연출 ───────────────────────────

    /// <summary>toward 방향으로 짧게 돌진했다가 제자리로 돌아온다 (주사위가 부딪히는 순간).</summary>
    public IEnumerator LungeRoutine(Vector3 toward, float distance, float duration)
    {
        Vector3 dir = toward - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) yield break;

        Vector3 start = transform.position;
        Vector3 peak = start + dir.normalized * distance;

        // 튀어나가는 동안 잔상을 남기고, 박차는 발밑에 먼지가 인다
        SpriteCharacter sc = GetComponent<SpriteCharacter>();
        if (sc != null)
        {
            StartCoroutine(AfterimageRoutine(sc, duration * 0.4f, 3));
            ImpactFX.Dust(new Vector3(start.x, 0f, start.z), 0f, 4);
        }

        yield return MoveToRoutine(peak, duration * 0.4f);   // 빠르게 나가고
        yield return MoveToRoutine(start, duration * 0.6f);  // 조금 천천히 복귀
    }

    private IEnumerator AfterimageRoutine(SpriteCharacter sc, float duration, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (sc == null) yield break;
            sc.SpawnAfterimage();
            yield return new WaitForSeconds(duration / count);
        }
    }

    /// <summary>from 반대쪽으로 밀려났다가 제자리로 돌아온다 (맞물림에서 졌을 때).</summary>
    public IEnumerator KnockbackRoutine(Vector3 from, float distance, float duration)
    {
        Vector3 dir = transform.position - from;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) yield break;

        Vector3 start = transform.position;
        Vector3 pushed = start + dir.normalized * distance;

        yield return MoveToRoutine(pushed, duration * 0.25f);
        yield return MoveToRoutine(start, duration * 0.75f);
    }

    /// <summary>
    /// 캐릭터 모델용 애니메이션 트리거. Animator가 없거나 해당 트리거가 없으면 조용히 무시한다.
    /// (나중에 Mixamo 등 캐릭터를 넣으면 Animator에 Slash/Thrust/Blunt/Guard/Evade/Hit 트리거를 만들면 된다)
    /// </summary>
    public void PlayAnim(string trigger)
    {
        // 2.5D 스프라이트: 포즈 그림 교체 (그림이 없으면 기울이는 임시 동작)
        SpriteCharacter sc = GetComponent<SpriteCharacter>();
        if (sc != null) sc.SetPose(trigger);

        // 편집기에서 부품으로 조립한 3D 적: 마디를 코드로 움직인다
        PartsRig rig = GetComponentInChildren<PartsRig>();
        if (rig != null) rig.Play(trigger);

        if (animator == null || animator.runtimeAnimatorController == null) return;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Trigger && p.name == trigger)
            {
                animator.SetTrigger(trigger);
                return;
            }
        }
    }

    /// <summary>2.5D 스프라이트 캐릭터면 worldPoint 쪽으로 좌우를 돌린다 (3D 모델/큐브면 아무 일 없음).</summary>
    public void FaceTowards(Vector3 worldPoint)
    {
        SpriteCharacter sc = GetComponent<SpriteCharacter>();
        if (sc != null) sc.Face(worldPoint);
    }

    // ─────────────────────────── 내부 처리 ───────────────────────────

    // 스프라이트는 SpriteRenderer.color, 3D 모델은 material.color로 색을 바꾼다
    private Color GetBodyColor()
    {
        SpriteRenderer sr = bodyRenderer as SpriteRenderer;
        return sr != null ? sr.color : bodyRenderer.material.color;
    }

    private void SetBodyColor(Color color)
    {
        SpriteRenderer sr = bodyRenderer as SpriteRenderer;
        if (sr != null) sr.color = color;
        else bodyRenderer.material.color = color;
    }

    private IEnumerator HitFlashRoutine()
    {
        if (bodyRenderer == null) yield break;

        // 스프라이트: 먼저 하얗게 번쩍이고, 그 밑에서 붉은 기가 잠깐 남는다
        SpriteCharacter sc = GetComponent<SpriteCharacter>();
        if (sc != null) sc.HitFlash();

        SetBodyColor(hitColor);
        yield return new WaitForSeconds(0.12f);

        if (IsAlive && bodyRenderer != null)
            SetBodyColor(originalColor);
    }

    private void Die()
    {
        PlayAnim("Down");   // 쓰러지는 포즈 (스프라이트) / Down 트리거 (Animator)
        Sfx.Play(SfxId.Death);

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;   // 시체 클릭 방지

        if (bodyRenderer != null)
        {
            // 스프라이트는 원래 색을 어둡게 + 반투명 (그림이 그대로 보이게), 3D는 회색
            if (bodyRenderer is SpriteRenderer)
            {
                Color c = originalColor * deadColor;
                c.a = 0.6f;
                SetBodyColor(c);
            }
            else SetBodyColor(deadColor);
        }

        // 3D 적이 단 빛(시간 영감의 진자 창 등)도 꺼진다
        foreach (Light l in GetComponentsInChildren<Light>()) l.enabled = false;
    }

    // 유닛을 마우스로 클릭 → BattleManager에 전달 (카드 사용 대상 지정)
    void OnMouseDown()
    {
        // UI 위에서의 클릭은 무시 (손패 카드 클릭이 유닛 클릭으로 이어지는 것을 방지)
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            return;

        if (BattleManager.Instance != null)
            BattleManager.Instance.OnUnitClicked(this);
    }

    // 마우스를 올리면 이름 / 체력 / 내성 / 장착 태엽판 정보창
    void OnMouseEnter()
    {
        UnitTooltip.Show(this);
    }

    void OnMouseExit()
    {
        UnitTooltip.Hide(this);
    }

    void OnDisable()
    {
        UnitTooltip.Hide(this);
    }
}
