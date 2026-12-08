using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>대사 한 줄 (화자 + 내용 + 초상화)</summary>
[Serializable]
public class DialogueLine
{
    public string speaker;                 // 화자 이름
    [TextArea(2, 5)] public string text;   // 대사 내용
    public Sprite portrait;                // 초상화 (없으면 숨김)
}

/// <summary>
/// 챕터 1개 = 인트로 대사 + 전투 무대(선택) + 아웃트로 대사 + 보상 카드
/// Project 창 우클릭 → Create → ClockworkRoll → Chapter 로 에셋 생성
/// </summary>
[CreateAssetMenu(fileName = "NewChapter", menuName = "ClockworkRoll/Chapter", order = 2)]
public class ChapterData : ScriptableObject
{
    public string chapterTitle;   // 챕터 제목 (예: "1막 2층. 환영의 꿈")

    [Header("전투 전 스토리 (인트로)")]
    public List<DialogueLine> introLines = new List<DialogueLine>();

    [Header("전투 무대 (비워두면 전투 없는 스토리 챕터)")]
    public BattleStageData battle;

    [Header("난이도")]
    [Tooltip("이 챕터의 보스 전투와 지도 전투에서 적 체력 배율 (1 = 그대로, 0.5 = 절반). 스토리에만 — 무한 · 대전 · 시험 전투는 그대로")]
    [Range(0.1f, 2f)]
    public float enemyHpScale = 1f;

    [Header("전투 승리 후 스토리 (아웃트로)")]
    public List<DialogueLine> outroLines = new List<DialogueLine>();

    [Header("클리어 보상 (보유 덱에 추가되는 카드)")]
    public List<CardData> rewardCards = new List<CardData>();

    [Header("이 챕터 뒤 갈래길 지도에 나오는 적 무리 (비워두면 이 챕터 무대의 적을 다시 쓴다)")]
    [Tooltip("'전' 칸 — 무작위로 하나")]
    public List<BattleStageData> routeFights = new List<BattleStageData>();
    [Tooltip("'강' 칸 — 무작위로 하나 (이기면 태엽판 3장 중 1장)")]
    public List<BattleStageData> routeElites = new List<BattleStageData>();

    [Tooltip("이 챕터 지도의 전투에서 쓸 3D 배경들 (전 · 강 칸마다 하나씩, 되도록 겹치지 않게). 비워 두면 적 무리 무대의 배경을 그대로 쓴다")]
    public List<BackdropType> routeBackdrops = new List<BackdropType>();

    [Header("무한 모드에서만 나오는 추가 보스 무대 (스토리에는 나오지 않는다)")]
    [Tooltip("무한 모드 회차 꼭대기의 ??? 보스 후보에 챕터 본 전투와 함께 들어간다")]
    public List<BattleStageData> endlessBosses = new List<BattleStageData>();
}
