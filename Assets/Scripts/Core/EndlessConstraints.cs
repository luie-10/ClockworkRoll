using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 무한 모드 제약 1종 — 회차 보스를 쓰러뜨릴 때마다 3개 중 1개를 골라(건너뛸 수 없다) 남은 판 내내 적을 강화한다.
/// 같은 제약을 다시 고르면 단계가 쌓인다 (maxStacks까지).
/// </summary>
public class EndlessConstraint
{
    /// <summary>저장에 적는 이름. 화면에 보이는 name을 고쳐도 저장이 깨지지 않게 따로 둔다 (한 번 정하면 바꾸지 않는다)</summary>
    public string id;
    public string name;
    /// <summary>그림 — IconPainter의 문양 이름</summary>
    public string icon;
    public Color color = Color.white;
    public int maxStacks = 3;

    /// <summary>None이 아니면: 모든 적이 이 특성을 (단계)만큼 가진다</summary>
    public EnemyTrait trait = EnemyTrait.None;
    /// <summary>단계마다 적 체력 배율 +</summary>
    public float hpPerStack;
    /// <summary>단계마다 적의 모든 칸 위력 +</summary>
    public int powerPerStack;
    /// <summary>단계마다 보스를 넘긴 뒤 회복량 비율 - (0.5 = 절반씩 준다)</summary>
    public float healCutPerStack;
    /// <summary>고르는 순간 한 번 (플레이어에게 거는 제약)</summary>
    public Action<GameManager> onPick;

    /// <summary>stacks단계일 때의 효과 설명</summary>
    public Func<int, string> describe;

    public string Describe(int stacks) { return describe != null ? describe(Mathf.Max(1, stacks)) : ""; }
}

/// <summary>
/// 무한 모드 제약 목록. 새 제약은 All에 추가하면 된다 (사전 [기믹] 탭과 디버그 창이 이 목록을 그대로 보여 준다).
/// 적 특성 제약은 BattleManager.EndlessTraitPool에서 하나씩 만든다.
/// </summary>
public static class EndlessConstraints
{
    public static readonly List<EndlessConstraint> All = Build();

    public static EndlessConstraint Find(string id) { return All.Find(c => c.id == id); }

    private static List<EndlessConstraint> Build()
    {
        List<EndlessConstraint> list = new List<EndlessConstraint>
        {
            new EndlessConstraint
            {
                id = "thick_hide", name = "두꺼운 외피", icon = IconPainter.ItemPlate, color = new Color(0.4f, 0.86f, 0.5f), maxStacks = 3,
                hpPerStack = 0.15f,
                describe = n => $"모든 적 체력 +{15 * n}%",
            },
            new EndlessConstraint
            {
                id = "sharp_teeth", name = "날 선 톱니", icon = IconPainter.ItemWhetstone, color = new Color(1f, 0.45f, 0.36f), maxStacks = 2,
                powerPerStack = 1,
                describe = n => $"모든 적의 모든 칸 위력 +{n}",
            },
            new EndlessConstraint
            {
                id = "cracked_body", name = "금 간 몸", icon = IconPainter.ItemCrackedLens, color = new Color(1f, 0.38f, 0.32f), maxStacks = 3,
                onPick = gm => { if (gm.playerUnit != null) gm.playerUnit.ChangeMaxHp(-8); },
                describe = n => $"내 최대 체력 -{8 * n} (고르는 즉시)",
            },
            new EndlessConstraint
            {
                id = "dry_oil", name = "마른 기름", icon = IconPainter.ItemOilCan, color = new Color(0.52f, 0.84f, 1f), maxStacks = 2,
                healCutPerStack = 0.5f,
                describe = n => n >= 2 ? "보스를 넘겨도 회복하지 않는다" : "보스를 넘긴 뒤 회복량 절반",
            },
        };

        foreach (EnemyTrait t in BattleManager.EndlessTraitPool)
        {
            EnemyTrait trait = t;
            list.Add(new EndlessConstraint
            {
                id = "trait_" + trait, name = $"특성: {EnemyTypeInfo.Name(trait)}", icon = IconPainter.Gear, color = new Color(1f, 0.82f, 0.35f), maxStacks = 3,
                trait = trait,
                describe = n => $"모든 적이 {Josa.Eul($"[{EnemyTypeInfo.Name(trait)} {n}]")} 가진다\n{EnemyTypeInfo.Describe(trait, n)}",
            });
        }
        return list;
    }
}
