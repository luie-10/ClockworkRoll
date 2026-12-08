using System;
using System.Collections.Generic;

/// <summary>
/// 전투 규칙에 쓰는 난수 (주사위 · 적의 계획 · 덱 섞기 …).
/// 멀티에서는 모든 참가자가 서버가 준 같은 씨앗으로 같은 전투를 계산하므로(lockstep), 규칙에 닿는 난수는 전부 여기서 뽑는다.
/// 연출용 난수(불꽃 · 비 · 효과음 흔들림)는 UnityEngine.Random 그대로 — 화면마다 달라도 결과는 같다.
///
/// 흐름이 둘로 나뉜다:
///   Shared  = 모두가 같은 순서로 뽑는 공용 흐름 (적의 계획, 맞물림 주사위, 특성 …)
///   Seat(n) = 자리마다 따로 도는 흐름 (덱 섞기 · 뽑기) — 다른 사람이 언제 뽑았는지가 내 결과를 바꾸지 않게
/// 혼자 할 때는 전투마다 시간으로 씨앗을 넣어 지금처럼 매번 다르게 돈다.
/// </summary>
public static class BattleRng
{
    /// <summary>지금 전투의 씨앗 (멀티에서 상태가 어긋났는지 기록할 때 쓴다)</summary>
    public static int SeedValue { get; private set; }

    private static Random shared = new Random(Environment.TickCount);
    private static readonly Dictionary<int, Random> seats = new Dictionary<int, Random>();

    /// <summary>새 전투의 씨앗을 넣는다. 공용 흐름과 자리별 흐름이 모두 처음부터 다시 돈다</summary>
    public static void Seed(int seed)
    {
        SeedValue = seed;
        shared = new Random(seed);
        seats.Clear();
    }

    /// <summary>혼자 할 때: 시간으로 아무 씨앗이나</summary>
    public static void SeedRandom()
    {
        Seed(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
    }

    /// <summary>공용 흐름</summary>
    public static Random Shared { get { return shared; } }

    /// <summary>자리 n의 흐름 (같은 씨앗 · 같은 자리면 언제나 같은 순서)</summary>
    public static Random Seat(int seat)
    {
        if (!seats.TryGetValue(seat, out Random r))
        {
            r = new Random(unchecked(SeedValue * 7919 + (seat + 1) * 104729));
            seats[seat] = r;
        }
        return r;
    }

    /// <summary>UnityEngine.Random.Range(int, int)과 같은 뜻: [min, max) — max ≤ min이면 min</summary>
    public static int Range(int minInclusive, int maxExclusive) { return Range(shared, minInclusive, maxExclusive); }

    /// <summary>0 이상 1 미만</summary>
    public static float Value { get { return (float)shared.NextDouble(); } }

    public static int Range(Random r, int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) return minInclusive;
        return r.Next(minInclusive, maxExclusive);
    }
}
