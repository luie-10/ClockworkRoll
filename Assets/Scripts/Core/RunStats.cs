using System;
using UnityEngine;

/// <summary>
/// 한 판의 기록: 이긴 전투, 쓰러뜨린 적, 가장 큰 한 방, 플레이 시간. 결과 화면이 보여 주고, 판과 함께 저장된다.
/// 전투 코드는 RunStats.Hit(피해) · RunStats.Kill()만 부르면 된다.
/// </summary>
public static class RunStats
{
    [Serializable]
    public class Data
    {
        public int fights, kills, biggestHit;
        public float seconds;
    }

    private static Data now = new Data();

    public static int Fights { get { return now.fights; } }
    public static int Kills { get { return now.kills; } }
    public static int BiggestHit { get { return now.biggestHit; } }
    public static float Seconds { get { return now.seconds; } }

    /// <summary>새 판</summary>
    public static void Reset() { now = new Data(); }

    /// <summary>내 편이 한 번에 준 피해</summary>
    public static void Hit(int damage) { if (damage > now.biggestHit) now.biggestHit = damage; }

    public static void Kill() { now.kills++; }

    public static void FightWon() { now.fights++; }

    public static void Tick(float seconds) { now.seconds += Mathf.Max(0f, seconds); }

    /// <summary>저장에 넣을 사본</summary>
    public static Data Copy()
    {
        return new Data { fights = now.fights, kills = now.kills, biggestHit = now.biggestHit, seconds = now.seconds };
    }

    /// <summary>이어하기: 저장해 둔 기록부터 이어서 센다 (기록이 없던 저장이면 0부터)</summary>
    public static void Restore(Data saved)
    {
        now = saved != null
            ? new Data { fights = saved.fights, kills = saved.kills, biggestHit = saved.biggestHit, seconds = saved.seconds }
            : new Data();
    }

    /// <summary>"1시간 12분" · "8분" · "40초"</summary>
    public static string PlayTime
    {
        get
        {
            int s = Mathf.FloorToInt(now.seconds), m = s / 60, h = m / 60;
            return h > 0 ? $"{h}시간 {m % 60}분" : m > 0 ? $"{m}분" : $"{s}초";
        }
    }
}
