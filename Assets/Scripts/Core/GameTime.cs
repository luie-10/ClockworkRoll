using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 시간의 빠르기를 정하는 단 한 곳. 다른 코드는 Time.timeScale을 직접 바꾸지 않는다.
///   멈춤(메뉴 · 튜토리얼 · 확인 창)  >  느려짐(히트스톱 · 막타 · 카드 연출)  >  전투 배속
/// 예전에는 저마다 1로 되돌려서, 히트스톱이 끝나면 열려 있는 메뉴 뒤에서 전투가 흘러갔다.
/// </summary>
public static class GameTime
{
    private const string SpeedKey = "battle.speed";
    public static readonly float[] Speeds = { 1f, 1.5f, 2f };

    private static readonly HashSet<object> pausers = new HashSet<object>();
    private static float slow = 1f;
    private static bool clockRunning;
    private static bool hurry;
    private static float speed = -1f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>자동 점검용 빨리 감기 (AutoStoryRun). 출시 빌드에서는 늘 1배</summary>
    public static float TestRate = 1f;
#else
    private const float TestRate = 1f;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Boot() { speed = -1f; Reset(); }

    /// <summary>고른 전투 배속 (1 · 1.5 · 2, 저장됨)</summary>
    public static float Speed
    {
        get
        {
            if (speed < 0f) speed = Nearest(PlayerPrefs.GetFloat(SpeedKey, 1f));
            return speed;
        }
        set
        {
            speed = Nearest(value);
            PlayerPrefs.SetFloat(SpeedKey, speed);
            Apply();
        }
    }

    /// <summary>다음 배속으로 (1 → 1.5 → 2 → 1). 바뀐 값을 돌려준다</summary>
    public static float NextSpeed()
    {
        int i = System.Array.IndexOf(Speeds, Speed);
        Speed = Speeds[(i + 1) % Speeds.Length];
        return Speed;
    }

    /// <summary>시계가 도는 동안만 배속이 걸린다 (계획 단계 · 대사 · 지도는 늘 1배)</summary>
    public static bool ClockRunning { get { return clockRunning; } set { clockRunning = value; Apply(); } }

    /// <summary>빨리 감기 키를 누르고 있는 동안: 배속 위에 두 배를 더 곱한다</summary>
    public static bool Hurry { get { return hurry; } set { if (hurry == value) return; hurry = value; Apply(); } }

    /// <summary>지금 실제로 걸린 배속 (멈춤 · 느려짐 제외)</summary>
    public static float Rate { get { return TestRate * (clockRunning ? Speed * (hurry ? 2f : 1f) : 1f); } }

    public static bool Paused { get { return pausers.Count > 0; } }

    /// <summary>who가 게임을 멈추거나 푼다. 멈춘 쪽이 모두 풀어야 다시 흐른다</summary>
    public static void Pause(object who, bool on)
    {
        if (who == null) return;
        if (on) pausers.Add(who); else pausers.Remove(who);
        Apply();
    }

    /// <summary>잠깐 느리게 (히트스톱 0.05, 막타 0.3 …). 1 = 원래대로</summary>
    public static float Slow { get { return slow; } set { slow = Mathf.Clamp01(value); Apply(); } }

    /// <summary>실제 시간으로 도는 연출용 dt: 히트스톱에는 안 느려지지만 멈춤과 배속은 따른다</summary>
    public static float FxDelta { get { return Paused ? 0f : Time.unscaledDeltaTime * Rate; } }

    /// <summary>전투가 끝나거나 장면을 다시 불러올 때: 느려짐과 배속을 걷는다 (고른 배속 값은 남는다)</summary>
    public static void Reset()
    {
        pausers.Clear();
        slow = 1f;
        clockRunning = false;
        hurry = false;
        Apply();
    }

    private static void Apply() { Time.timeScale = Paused ? 0f : slow * Rate; }

    private static float Nearest(float v)
    {
        float best = Speeds[0];
        foreach (float s in Speeds) if (Mathf.Abs(s - v) < Mathf.Abs(best - v)) best = s;
        return best;
    }
}
