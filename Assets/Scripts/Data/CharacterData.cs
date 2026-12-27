using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 고를 수 있는 주인공 한 명 (무한 모드의 캐릭터 선택 화면에 나온다).
/// Resources/Characters 폴더에 두면 저절로 목록에 들어간다 (order 순서).
/// 스토리 모드는 언제나 첫 번째 캐릭터(이안)로 한다 — 이야기가 그 아이의 것이라서.
/// </summary>
[CreateAssetMenu(fileName = "NewCharacter", menuName = "ClockworkRoll/Character Data", order = 0)]
public class CharacterData : ScriptableObject
{
    [Header("기본 정보")]
    [Tooltip("이름 — 그림도 이 이름으로 고른다 (EnemyPainter)")]
    public string characterName;
    [Tooltip("이름 아래 작은 한 줄 (예: 수문지기의 딸)")]
    public string epithet;
    [TextArea(2, 5)]
    [Tooltip("선택 화면의 소개")]
    public string description;
    [TextArea(2, 5)]
    [Tooltip("선택 화면의 '이 캐릭터만의 규칙' 설명")]
    public string mechanic;
    [Tooltip("선택 화면에서 이 캐릭터를 두를 색")]
    public Color themeColor = new Color(0.9f, 0.69f, 0.3f);
    [Tooltip("목록 순서 (작을수록 앞)")]
    public int order;

    [Header("능력치")]
    public int maxHp = 60;
    public ResistanceSet resistance = new ResistanceSet();

    [Header("태엽판")]
    [Tooltip("시작 덱. 비우면 스토리 에셋의 시작 덱을 쓴다")]
    public List<CardData> startingDeck = new List<CardData>();
    [Tooltip("이 캐릭터로 할 때만 갈림길 보상에 섞이는 태엽판")]
    public List<CardData> rewardCards = new List<CardData>();
    [Tooltip("체크: 갈림길 보상에 스토리 보상 풀(이안의 태엽판)이 나오지 않고, 위 Reward Cards만 나온다")]
    public bool exclusivePool;

    [Header("고유 규칙")]
    [Tooltip("물: 라운드가 끝날 때 쓰지 않은 기력이 물로 고이고, 기력이 모자라면 물로 대신 낸다")]
    public bool usesWater;
    [Tooltip("고일 수 있는 물의 최대치")]
    [Min(0)] public int maxWater = 6;
    [Tooltip("탄창: 가득 찬 채로 싸움을 시작한다. [발사] 칸을 굴릴 때 한 발씩 쓰고, 빈 채로 라운드가 시작되면 다시 가득 찬다")]
    public bool usesBullets;
    [Tooltip("탄창에 들어가는 탄 수")]
    [Min(1)] public int maxBullets = 6;
    [Tooltip("일곱 방울: 저주를 걸 때마다 방울이 하나 울리고, 모두 울리면 한 라운드 동안 신내림")]
    public bool usesBells;
    [Tooltip("방울 수")]
    [Min(1)] public int maxBells = 7;
    [Tooltip("저주받은 몸: 이 캐릭터를 때린 상대에게 저주 n (0 = 없음)")]
    [Min(0)] public int curseOnHit;

    // ─────────────────────────── 목록 ───────────────────────────

    private static List<CharacterData> all;

    /// <summary>고를 수 있는 모든 캐릭터 (order 순)</summary>
    public static List<CharacterData> All
    {
        get
        {
            if (all == null)
            {
                all = new List<CharacterData>(Resources.LoadAll<CharacterData>("Characters"));
                all.RemoveAll(c => c == null);
                all.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.characterName, b.characterName));
            }
            return all;
        }
    }

    /// <summary>스토리의 주인공 (목록의 첫 번째). 없으면 null</summary>
    public static CharacterData Default { get { return All.Count > 0 ? All[0] : null; } }
}
