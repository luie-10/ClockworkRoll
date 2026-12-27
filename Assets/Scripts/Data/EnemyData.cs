using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적 1종의 데이터
/// Project 창 우클릭 → Create → ClockworkRoll → Enemy Data 로 에셋 생성
/// </summary>
[CreateAssetMenu(fileName = "NewEnemy", menuName = "ClockworkRoll/Enemy Data", order = 3)]
public class EnemyData : ScriptableObject
{
    [Tooltip("종류 이름 (예: 골목 쥐) — 머리 위에 별명 옆에 작게 표시")]
    public string enemyName;
    [Tooltip("전투마다 이 중 하나를 무작위로 골라 개체 이름으로 쓴다 (같은 무대에서 겹치지 않게). 비워두면 Enemy Name 그대로")]
    public List<string> nicknames = new List<string>();
    public int maxHp = 40;

    [Header("내성 (절단/천공/충격에 맞을 때 피해 배율: 보통 x1.0 / 허점 x1.5 / 급소 x2.0)")]
    public ResistanceSet resistance = new ResistanceSet();

    [Header("2.5D 외형 (BattleManager의 Sprite Mode가 켜져 있을 때)")]
    [Tooltip("캐릭터 그림. 비워두면 Tint Color 색 실루엣으로 대체")]
    public Sprite sprite;
    [Tooltip("화면에서의 키 (월드 단위)")]
    public float spriteHeight = 2f;
    [Tooltip("맞물림 중에 바뀌는 그림 (절단/천공/충격/가드/회피/피격/쓰러짐). 비워둔 칸은 기본 그림을 기울이는 임시 동작")]
    public PoseSprites poses = new PoseSprites();

    [Header("3D 외형 (Model Prefab이 있으면 Sprite보다 우선)")]
    public GameObject modelPrefab;
    [Tooltip("큐브/실루엣 색")]
    public Color tintColor = new Color(0.8f, 0.25f, 0.25f);

    [Header("시계판")]
    [Tooltip("한 라운드(시계판 한 바퀴)에 하는 행동 수 — 보스는 2 이상")]
    [Range(1, 4)]
    public int actionsPerRound = 1;

    [Header("유형 (정보창에 표시된다)")]
    [Tooltip("행동 유형 — 시계판의 어느 시각에, 어떤 순서로 태엽판을 놓는가")]
    public EnemyBehavior behavior = EnemyBehavior.Random;
    [Tooltip("특성 — 전투 내내 걸려 있는 고유 능력")]
    public EnemyTrait trait = EnemyTrait.None;
    [Tooltip("특성의 수치 n (특성마다 뜻이 다르다 — 철갑 n, 회복 n, 피해 n ...)")]
    [Min(0)]
    public int traitAmount = 1;
    [Tooltip("추가 특성 — 위의 특성과 함께 걸린다 (보스 · 강적용)")]
    public List<EnemyTraitEntry> extraTraits = new List<EnemyTraitEntry>();

    [Header("이 적이 사용하는 태엽판(카드) 목록")]
    public List<CardData> deck = new List<CardData>();

    [Header("하이라이트 기술 (보스)")]
    [Tooltip("이 태엽판을 쓰면 보스 전용 연출: 탄력 모으기 → 보스 컷인 → 폭발, 적중하면 더 큰 타격감. 위 목록(deck)에 있는 태엽판 중에서 고른다")]
    public List<CardData> highlightCards = new List<CardData>();

    [Header("말풍선 대사 (머리 위에 무작위로 한 줄씩. 비워둔 칸은 종류에 맞는 기본 대사 — EnemyBarks)")]
    [Tooltip("평소 (계획 단계에 이따금 · 전투 시작 때)")]
    public List<string> barks = new List<string>();
    [Tooltip("공격할 때")]
    public List<string> attackBarks = new List<string>();
    [Tooltip("맞았을 때")]
    public List<string> hurtBarks = new List<string>();
    [Tooltip("쓰러질 때")]
    public List<string> deathBarks = new List<string>();
}

/// <summary>특성 하나와 그 수치 n</summary>
[System.Serializable]
public class EnemyTraitEntry
{
    public EnemyTrait trait;
    [Min(0)] public int amount = 1;
}

/// <summary>
/// 적의 행동 유형 — 라운드마다 태엽판을 시계판의 어디에 놓는가.
/// 에셋에는 숫자로 저장되므로 순서를 바꾸지 말고 맨 뒤에만 추가할 것.
/// </summary>
public enum EnemyBehavior
{
    Random,     // 무작위: 아무 시각
    Rusher,     // 선공형: 이른 시각(1~4시)에 몰아친다
    Lurker,     // 후공형: 늦은 시각(끝이 9~12시)까지 기다린다
    Chimer,     // 정각형: 3·6·9·12시에 맞춰 시작한다
    Pendulum,   // 시계추형: 홀수 라운드는 이른 시각, 짝수 라운드는 늦은 시각
    Pattern,    // 순서형: 덱의 태엽판을 위에서부터 차례대로 쓴다 (읽을 수 있는 패턴)
    Berserker,  // 광폭형: 체력이 절반 이하가 되면 라운드당 행동 +1
    DayNight    // 낮밤형: 아침(1~6시)엔 공격 태엽판, 밤(7~12시)엔 수비 태엽판 — 7시에 밤의 모습으로 바뀐다
}

/// <summary>
/// 적의 특성 (패시브). n = EnemyData.traitAmount.
/// 에셋에는 숫자로 저장되므로 순서를 바꾸지 말고 맨 뒤에만 추가할 것.
/// </summary>
public enum EnemyTrait
{
    None,
    Shell,      // 껍질: 라운드 시작 시 철갑 n
    Regen,      // 자가 수리: 라운드 시작 시 체력 n 회복
    RustAura,   // 녹 기운: 라운드 시작 시 상대에게 녹 n
    Pack,       // 무리: 살아 있는 동료가 있으면 라운드 시작 시 탄력 n
    Winding,    // 감김: 2라운드가 지날 때마다 탄력 +n (최대 3)
    Punctual,   // 정시: 3·6·9·12시 칸에서 굴리면 위력 +n
    Counter,    // 반격: 수비 칸으로 맞물림을 이기면 상대에게 피해 n
    Leech,      // 흡혈: 공격이 적중하면 체력 n 회복
    Volatile,   // 폭발: 쓰러질 때 상대에게 피해 n
    Thorns,     // 가시: 공격에 맞을 때마다 공격한 쪽에게 피해 n
    Enrage,     // 분노: 체력이 절반 이하면 모든 칸 위력 +n
    Guardian,   // 수호: 라운드 시작 시 가장 다친 동료(없으면 자신)에게 철갑 n
    Nocturnal,  // 야행: 7~12시(밤) 칸에서 굴리면 위력 +n
    Martyr,     // 순교: 쓰러질 때 살아 있는 동료 모두 탄력 n
    Ambush,     // 매복: 맞서는 칸이 없으면(일방 공격) 위력 +n
    Hex,        // 액운: 라운드 시작 시 상대에게 풀림 n
    Glutton,    // 포식: 태엽판을 쓸 때마다 삼킨 태엽을 가시로 뱉어 피해 n. 쓴 태엽판은 사라지고, 다 뱉으면 홀쭉해져 굶는다
    Rewind      // 역행: 살아 있는 동안 시계가 거꾸로 돈다 (12시 → 1시). 여러 칸 태엽판은 마지막 칸부터
}

/// <summary>행동 유형 / 특성의 표시용 이름과 설명 (정보창)</summary>
public static class EnemyTypeInfo
{
    public const int WindingCap = 3;       // 감김으로 쌓이는 힘의 최대치
    public const int WindingInterval = 2;  // 감김: 몇 라운드마다 한 번 오르는가

    public static string Name(EnemyBehavior b)
    {
        switch (b)
        {
            case EnemyBehavior.Rusher:    return "선공형";
            case EnemyBehavior.Lurker:    return "후공형";
            case EnemyBehavior.Chimer:    return "정각형";
            case EnemyBehavior.Pendulum:  return "시계추형";
            case EnemyBehavior.Pattern:   return "순서형";
            case EnemyBehavior.Berserker: return "광폭형";
            case EnemyBehavior.DayNight:  return "낮밤형";
            default:                      return "";
        }
    }

    public static string Describe(EnemyBehavior b)
    {
        switch (b)
        {
            case EnemyBehavior.Rusher:    return "이른 시각(1~4시)에 몰아친다";
            case EnemyBehavior.Lurker:    return "늦은 시각까지 기다렸다 움직인다";
            case EnemyBehavior.Chimer:    return "3·6·9·12시에 맞춰 움직인다";
            case EnemyBehavior.Pendulum:  return "한 라운드는 이르게, 다음 라운드는 늦게 움직인다";
            case EnemyBehavior.Pattern:   return "태엽판을 정해진 순서대로 쓴다";
            case EnemyBehavior.Berserker: return "체력이 절반 이하가 되면 행동 +1";
            case EnemyBehavior.DayNight:  return "아침(1~6시)엔 공격형, 밤(7~12시)엔 수비형으로 모습이 바뀐다";
            default:                      return "";
        }
    }

    public static string Name(EnemyTrait t)
    {
        switch (t)
        {
            case EnemyTrait.Shell:    return "껍질";
            case EnemyTrait.Regen:    return "자가 수리";
            case EnemyTrait.RustAura: return "녹 기운";
            case EnemyTrait.Pack:     return "무리";
            case EnemyTrait.Winding:  return "감김";
            case EnemyTrait.Punctual: return "정시";
            case EnemyTrait.Counter:  return "반격";
            case EnemyTrait.Leech:    return "흡혈";
            case EnemyTrait.Volatile: return "폭발";
            case EnemyTrait.Thorns:   return "가시";
            case EnemyTrait.Enrage:   return "분노";
            case EnemyTrait.Guardian: return "수호";
            case EnemyTrait.Nocturnal:return "야행";
            case EnemyTrait.Martyr:   return "순교";
            case EnemyTrait.Ambush:   return "매복";
            case EnemyTrait.Hex:      return "액운";   // 무령의 [저주]와 다른 것
            case EnemyTrait.Glutton:  return "포식";
            case EnemyTrait.Rewind:   return "역행";
            default:                  return "";
        }
    }

    public static string Describe(EnemyTrait t, int n)
    {
        switch (t)
        {
            case EnemyTrait.Shell:    return $"라운드마다 철갑 {n}";
            case EnemyTrait.Regen:    return $"라운드마다 체력 {n} 회복";
            case EnemyTrait.RustAura: return $"라운드마다 상대에게 녹 {n}";
            case EnemyTrait.Pack:     return $"살아 있는 동료가 있으면 라운드마다 탄력 {n}";
            case EnemyTrait.Winding:  return $"{WindingInterval}라운드가 지날 때마다 탄력 +{n} (최대 {WindingCap})";
            case EnemyTrait.Punctual: return $"3·6·9·12시 칸의 위력 +{n}";
            case EnemyTrait.Counter:  return $"수비 칸으로 맞물림을 이기면 상대에게 피해 {n}";
            case EnemyTrait.Leech:    return $"공격이 적중하면 체력 {n} 회복";
            case EnemyTrait.Volatile: return $"쓰러질 때 상대에게 피해 {n}";
            case EnemyTrait.Thorns:   return $"공격에 맞으면 공격한 쪽에게 피해 {n}";
            case EnemyTrait.Enrage:   return $"체력이 절반 이하면 모든 칸 위력 +{n}";
            case EnemyTrait.Guardian: return $"라운드마다 가장 다친 동료에게 철갑 {n}";
            case EnemyTrait.Nocturnal:return $"밤(7~12시) 칸의 위력 +{n}";
            case EnemyTrait.Martyr:   return $"쓰러질 때 동료 모두 탄력 {n}";
            case EnemyTrait.Ambush:   return $"맞서는 칸이 없으면 위력 +{n}";
            case EnemyTrait.Hex:      return $"라운드마다 상대에게 풀림 {n}";
            case EnemyTrait.Glutton:  return $"태엽판을 쓸 때마다 삼킨 태엽을 가시로 뱉어 피해 {n}. 쓴 태엽판은 사라지고, 다 뱉으면 홀쭉해져 행동하지 못하고 모든 공격에 허점";
            case EnemyTrait.Rewind:   return "살아 있는 동안 시계가 거꾸로 돈다 (12시 → 1시). 여러 칸 태엽판은 마지막 칸부터";
            default:                  return "";
        }
    }
}
