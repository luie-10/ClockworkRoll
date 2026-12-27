using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어 편의 자리 하나 (혼자 할 때는 하나, 멀티 모험에서는 최대 셋).
/// 자리마다 따로 갖는 것: 유닛 · 덱/손패 · 기력 · 물 · 부품 · 이번 라운드에 놓은 행동 · 노리는 적.
/// 장력은 편 전체가 함께 쓴다 (BattleManager.TensionPoints — 대전은 편마다 따로).
/// </summary>
public class BattleSeat
{
    public int index;              // 자리 번호 (멀티 seat — 혼자면 0)
    public int team;               // 편 (대전: 자리 번호 = 편 · 그 밖에는 모두 0편)
    public string name;            // 플레이어 이름 (멀티)
    public Unit unit;
    public HandManager hand;       // 내 자리는 화면의 손패, 다른 자리는 화면에 안 보이는 손패
    public CharacterData character;
    public bool local;             // 이 컴퓨터가 조종하는 자리
    public bool ai;                // 자동 배치로 움직인다 (연결이 끊긴 사람 · 시험용 동료)

    public int ki;                 // 지금 기력
    public int pendingKi;          // 다음 라운드에 최대치 위로 더 받는 기력
    public int battleMaxKi;        // 이번 전투 동안만 늘어난 최대 기력
    public int baseMaxKi = 3;      // 부품으로 늘어난 최대 기력 (내 자리는 GameManager 값을 쓴다)
    public int water;              // 고인 물 (수유)
    public int bullets;            // 탄창에 남은 탄 (초연)
    public int bells;              // 울린 방울 (무령)
    public bool trance;            // 신내림 중 (이번 라운드)
    public bool trancePending;     // 방울이 다 울렸다: 다음 라운드에 신내림

    // 동료 자리를 세울 때 넘기는 것 (내 자리는 GameManager의 것을 쓴다)
    public List<DeckEntry> deck = new List<DeckEntry>();
    public int maxHp, hp;          // 0이면 캐릭터의 최대 체력

    public List<RunItem> items = new List<RunItem>();
    public readonly List<TimedAction> actions = new List<TimedAction>();
    /// <summary>멀티: 계획 중에 낸 즉발 태엽판 — 시계가 돌기 직전에 자리 순서대로 발동한다</summary>
    public readonly List<CardInstance> queuedInstants = new List<CardInstance>();
    public Unit focus;             // 지정한 적 (태엽판이 노릴 대상)

    public bool Alive { get { return unit != null && unit.IsAlive; } }
    public bool UsesWater { get { return character != null && character.usesWater; } }
    public int MaxWater { get { return UsesWater ? Mathf.Max(1, character.maxWater) : 0; } }

    public bool UsesBullets { get { return character != null && character.usesBullets; } }
    public int MaxBullets { get { return UsesBullets ? Mathf.Max(1, character.maxBullets) : 0; } }
    public bool UsesBells { get { return character != null && character.usesBells; } }
    public int MaxBells { get { return UsesBells ? Mathf.Max(1, character.maxBells) : 0; } }
    /// <summary>나를 때린 상대에게 거는 저주 (무령)</summary>
    public int CurseOnHit { get { return character != null ? Mathf.Max(0, character.curseOnHit) : 0; } }

    public int MaxKi
    {
        get
        {
            int baseKi = local && GameManager.Instance != null ? GameManager.Instance.MaxKi : baseMaxKi;
            return baseKi + battleMaxKi;
        }
    }

    public IEnumerable<RunItem> Items
    {
        get
        {
            if (local && GameManager.Instance != null) return GameManager.Instance.OwnedItems;
            return items;
        }
    }
}
