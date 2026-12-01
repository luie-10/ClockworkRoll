using System.Collections.Generic;
using UnityEngine;

/// <summary>효과음 종류 — 새 소리는 여기에 추가하고 Sfx.Build에 그리는 법을 넣는다.</summary>
public enum SfxId
{
    // 화면
    Click, Hover, CardHover, CardPick, CardPlace, CardReturn, Type, MapStep, Treasure,
    // 시계
    ClockStart, Tick, Tock, Chime,
    // 맞물림
    DiceRoll, Clash, Slash, Thrust, Blunt, Guard, Evade, Tie,
    HitSlash, HitThrust, HitBlunt, HitBig,
    // 효과
    Heal, Buff, Debuff, Rust, Overwind, Break, Corrupt, Death,
    // 결과
    Victory, Defeat
}

/// <summary>
/// 효과음. 에셋 없이 전부 코드로 그린다 (Wave) — 태엽 · 쇠 · 나무 · 돌 골목의 소리.
///   Sfx.Play(SfxId.Tick);            어디서든 한 줄로
///   Sfx.Volume = 0.8f;               효과음 크기 (저장됨)
///
/// 기계처럼 들리지 않게:
///   - 소리마다 변형을 여러 개 만들어 두고, 칠 때마다 (바로 전 것은 빼고) 하나를 고른다
///   - 사인파 '삑' 멜로디 대신 두드린 공명체(Knock) · 어긋난 배음의 쇠(Metal) · 톱니(Ratchet)로
///   - 약한 포화(Saturate)로 거칠게, 작은 방 울림(Room)으로 공간 안에 놓는다
/// 소리는 처음 쓸 때 만들어 두고 다시 쓴다. 재생기는 AudioDirector(자동 생성)가 갖고 있다.
/// </summary>
public static class Sfx
{
    private const string VolumeKey = "audio.sfx";
    private const int Variants = 4;
    private static readonly Dictionary<SfxId, AudioClip[]> clips = new Dictionary<SfxId, AudioClip[]>();
    private static readonly Dictionary<SfxId, float> lastPlayed = new Dictionary<SfxId, float>();
    private static readonly Dictionary<SfxId, int> lastVariant = new Dictionary<SfxId, int>();
    private static float volume = -1f;

    /// <summary>효과음 크기 0~1 (PlayerPrefs에 저장)</summary>
    public static float Volume
    {
        get
        {
            if (volume < 0f) volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            return volume;
        }
        set
        {
            volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKey, volume);
        }
    }

    /// <summary>효과음 한 번. gain = 이 소리만의 크기, jitter = 매번 조금씩 다른 음높이</summary>
    public static void Play(SfxId id, float gain = 1f, float jitter = 0.03f)
    {
        if (!Application.isPlaying || Volume <= 0.001f || gain <= 0f) return;

        // 같은 소리가 한순간에 겹치면 (효과 여러 개가 동시에 발동) 시끄럽기만 하다 → 아주 짧은 간격은 한 번만
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(id, out float last) && now - last < 0.035f) return;
        lastPlayed[id] = now;

        AudioSource source = AudioDirector.NextSfxSource();
        if (source == null) return;

        AudioClip[] set = Get(id);
        int pick = Random.Range(0, set.Length);
        if (set.Length > 1 && lastVariant.TryGetValue(id, out int prev) && pick == prev) pick = (pick + 1 + Random.Range(0, set.Length - 1)) % set.Length;
        lastVariant[id] = pick;

        source.pitch = 1f + Random.Range(-jitter, jitter);
        source.PlayOneShot(set[pick], Mathf.Clamp01(gain * Random.Range(0.9f, 1f)) * Volume);
    }

    /// <summary>주사위가 부딪히는 순간: 둘 다 있으면 쇠가 맞부딪히고, 한쪽뿐이면 그 종류를 휘두르는 소리</summary>
    public static void PlayClash(DiceData a, DiceData b)
    {
        if (a != null && b != null) { Play(SfxId.Clash); return; }
        DiceData d = a != null ? a : b;
        if (d == null) return;
        switch (d.diceDetail)
        {
            case DiceDetail.Slash:  Play(SfxId.Slash); break;
            case DiceDetail.Thrust: Play(SfxId.Thrust); break;
            case DiceDetail.Blunt:  Play(SfxId.Blunt); break;
            case DiceDetail.Evade:  Play(SfxId.Evade, 0.6f); break;
            default:                Play(SfxId.Guard, 0.5f); break;
        }
    }

    /// <summary>공격이 들어간 순간: 종류에 따라 베임/찔림/둔탁함, 큰 피해면 묵직한 한 방이 겹친다</summary>
    public static void PlayHit(DiceDetail detail, bool big)
    {
        Play(detail == DiceDetail.Slash ? SfxId.HitSlash : detail == DiceDetail.Thrust ? SfxId.HitThrust : SfxId.HitBlunt);
        if (big) Play(SfxId.HitBig);
    }

    /// <summary>한 소리의 변형들 (처음 부를 때 만든다)</summary>
    public static AudioClip[] Get(SfxId id)
    {
        if (!clips.TryGetValue(id, out AudioClip[] set) || set == null || set.Length == 0 || set[0] == null)
        {
            set = new AudioClip[Variants];
            for (int v = 0; v < Variants; v++) set[v] = Build(id, v).ToClip($"Sfx {id} {v}");
            clips[id] = set;
        }
        return set;
    }

    /// <summary>모든 효과음의 파형을 만든다 (순수 계산 — 다른 스레드에서 불러도 된다)</summary>
    public static Dictionary<SfxId, Wave[]> BuildAll()
    {
        Dictionary<SfxId, Wave[]> all = new Dictionary<SfxId, Wave[]>();
        foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
        {
            Wave[] set = new Wave[Variants];
            for (int v = 0; v < Variants; v++) set[v] = Build(id, v);
            all[id] = set;
        }
        return all;
    }

    /// <summary>뒤에서 만들어 둔 파형을 받아 재생할 수 있게 올린다 (메인 스레드에서)</summary>
    public static void Adopt(Dictionary<SfxId, Wave[]> waves)
    {
        foreach (KeyValuePair<SfxId, Wave[]> pair in waves)
        {
            if (clips.ContainsKey(pair.Key)) continue;
            AudioClip[] set = new AudioClip[pair.Value.Length];
            for (int v = 0; v < set.Length; v++) set[v] = pair.Value[v].ToClip($"Sfx {pair.Key} {v}");
            clips[pair.Key] = set;
        }
    }

    // ─────────────────────────── 소리 그리기 ───────────────────────────

    /// <summary>variant마다 씨앗이 달라 같은 소리의 다른 '한 번'이 된다</summary>
    public static Wave Build(SfxId id, int variant = 0)
    {
        int seed = 1000 + (int)id * 37 + variant * 7919;
        Wave w;
        float t;
        switch (id)
        {
            // ── 화면: 작고 건조하게, 음이 아니라 손에 닿는 물건 소리 ──
            case SfxId.Click:   // 황동 단추를 누른다: 작은 나무 상자에 쇠가 '똑'
                w = new Wave(0.09f, seed);
                w.Knock(0f, w.Jit(1150f, 0.05f), 0.8f, 0.012f, 14f);
                w.Noise(0f, 0.006f, w.Jit(4200f, 0.1f), 3000f, 2f, 0.5f, 0.002f, 0.0002f);
                return w.Saturate(1.2f).Normalize(0.45f).Trim();

            case SfxId.Hover:   // 손끝이 쇠판을 살짝 스친다 (음이 없다)
                w = new Wave(0.05f, seed);
                w.Noise(0f, 0.04f, w.Jit(5200f, 0.12f), w.Jit(6800f, 0.1f), 2.2f, 0.6f, 0.01f, 0.004f);
                return w.Normalize(0.1f).Trim();

            case SfxId.CardHover:   // 얇은 태엽판 모서리를 스친다
                w = new Wave(0.08f, seed);
                w.Noise(0f, 0.065f, w.Jit(2800f, 0.1f), w.Jit(4600f, 0.1f), 1.4f, 0.6f, 0.022f, 0.01f);
                return w.Normalize(0.11f).Trim();

            case SfxId.CardPick:   // 집어 든다: 판이 미끄러지며 들리고 끝에 가볍게 '틱'
                w = new Wave(0.17f, seed);
                w.Noise(0f, 0.11f, w.Jit(1300f, 0.1f), w.Jit(3800f, 0.1f), 1.1f, 0.7f, 0.05f, 0.012f);
                w.Knock(w.Jit(0.085f, 0.08f), w.Jit(2100f, 0.06f), 0.45f, 0.01f, 16f);
                return w.Saturate(1f).Normalize(0.38f).Trim();

            case SfxId.CardPlace:   // 시계판에 끼운다: 톱니 두 개가 물리고 판이 울린다
                w = new Wave(0.3f, seed);
                w.Ratchet(0f, 2, w.Jit(0.04f, 0.15f), 0.04f, w.Jit(1800f, 0.05f), 0.8f);
                w.Knock(0.04f, w.Jit(210f, 0.06f), 1f, 0.05f, 9f);
                w.Metal(0.045f, w.Jit(980f, 0.05f), 0.12f, 0.05f, 0.6f);
                return w.Saturate(1.6f).Room(0.25f, 0.6f).Normalize(0.6f).Trim();

            case SfxId.CardReturn:   // 빼낸다: 걸쇠가 풀리고 판이 빠져나간다
                w = new Wave(0.18f, seed);
                w.Knock(0f, w.Jit(1500f, 0.06f), 0.5f, 0.012f, 14f);
                w.Noise(0.01f, 0.13f, w.Jit(3800f, 0.1f), w.Jit(1200f, 0.1f), 1.1f, 0.65f, 0.05f, 0.01f);
                return w.Normalize(0.32f).Trim();

            case SfxId.Type:   // 대사 한 글자: 낡은 타자기의 아주 작은 '톡' (매번 조금 다르게)
                w = new Wave(0.04f, seed);
                w.Knock(0f, w.Jit(1700f, 0.12f), 0.7f, 0.006f, 10f);
                w.Noise(0f, 0.004f, w.Jit(3600f, 0.15f), 3000f, 2f, 0.25f, 0.0015f, 0.0002f);
                return w.Normalize(0.16f).Trim(0.004f);

            case SfxId.MapStep:   // 젖은 돌길을 딛는 발소리 + 물 튀김 (종 없이)
                w = new Wave(0.32f, seed);
                w.Knock(0f, w.Jit(95f, 0.1f), 1f, 0.04f, 4f, 0.9f);                                  // 발뒤꿈치
                w.Noise(0f, 0.06f, w.Jit(700f, 0.1f), 400f, 0.8f, 0.5f, 0.02f, 0.001f, Wave.LowPass);
                for (int i = 0; i < 5; i++)                                                            // 고인 물이 튄다
                    w.Noise(w.Rand(0.01f, 0.07f), 0.02f, w.Rand(2500f, 5500f), w.Rand(1500f, 3000f), 3f, w.Rand(0.1f, 0.3f), 0.006f, 0.0005f);
                return w.Saturate(1.3f).Room(0.35f).Normalize(0.42f).Trim();

            case SfxId.Treasure:   // 궤짝을 연다: 녹슨 경첩 → 뚜껑 → 안의 오르골이 몇 음 굴러간다 (박자 · 세기가 사람 손처럼 들쭉날쭉)
                w = new Wave(1.4f, seed);
                for (int i = 0; i < 10; i++) w.Noise(i * w.Jit(0.012f, 0.3f), 0.02f, w.Jit(900f, 0.2f), 700f, 6f, w.Rand(0.15f, 0.35f), 0.01f, 0.002f);   // 삐걱
                w.Knock(0.14f, w.Jit(160f, 0.08f), 0.8f, 0.05f, 6f);
                int[] box = { 74, 81, 78, 86 };
                t = 0.24f;
                for (int i = 0; i < box.Length; i++) { w.MusicBox(t, Wave.Note(box[i]) * w.Rand(0.997f, 1.004f), w.Rand(0.32f, 0.45f)); t += w.Jit(0.11f, 0.25f); }
                return w.Room(0.3f).Normalize(0.48f).Trim(0.08f);

            // ── 시계: 진짜 태엽 시계처럼, 똑딱이 일정하지 않게 ──
            case SfxId.ClockStart:   // 태엽을 감았다 놓는다: 래칫이 빨라지고, 풀리는 순간 태엽판이 운다
                w = new Wave(0.7f, seed);
                t = w.Ratchet(0f, 10, 0.065f, 0.026f, w.Jit(1500f, 0.05f), 0.55f, 0.35f);
                w.Knock(t, w.Jit(140f, 0.06f), 0.9f, 0.07f, 6f);
                w.Metal(t, w.Jit(620f, 0.05f), 0.28f, 0.13f, 0.7f);
                return w.Saturate(1.5f).Room(0.3f).Normalize(0.52f).Trim();

            case SfxId.Tick:   // 빈 시각을 지나는 초침
                w = new Wave(0.07f, seed);
                w.Knock(0f, w.Jit(2600f, 0.04f), 0.8f, 0.008f, 18f);
                w.Knock(0.0015f, w.Jit(5200f, 0.05f), 0.25f, 0.004f, 10f);
                return w.Room(0.15f, 0.5f).Normalize(0.3f).Trim();

            case SfxId.Tock:   // 행동이 있는 시각: 더 낮고 나무 상자가 울린다
                w = new Wave(0.14f, seed);
                w.Knock(0f, w.Jit(1300f, 0.04f), 0.7f, 0.01f, 16f);
                w.Knock(0f, w.Jit(320f, 0.05f), 0.9f, 0.035f, 10f);
                return w.Saturate(1.2f).Room(0.2f, 0.6f).Normalize(0.46f).Trim();

            case SfxId.Chime:   // 정각(3 · 6 · 9 · 12시): 시계 안의 작은 종을 망치가 한 번
                w = new Wave(1.6f, seed);
                w.Knock(0f, w.Jit(2400f, 0.05f), 0.3f, 0.005f, 8f);
                w.Bell(0.002f, Wave.Note(81) * w.Rand(0.995f, 1.005f), 0.6f, 0.4f);
                w.Bell(0.002f, Wave.Note(81) * 1.007f, 0.18f, 0.32f);   // 살짝 어긋난 두 번째 진동 — 맥놀이로 종이 '산다'
                return w.Room(0.35f, 1.2f).Normalize(0.4f).Trim(0.1f);

            // ── 맞물림: 쇠 · 바람 · 몸 ──
            case SfxId.DiceRoll:   // 칸이 굴러간다: 톱니가 드르륵 돌다가 느려진다
                w = new Wave(0.52f, seed);
                w.Ratchet(0f, w.Rand(0f, 1f) > 0.5f ? 15 : 13, 0.017f, 0.05f, w.Jit(2200f, 0.08f), 0.45f, -0.25f);
                w.Noise(0f, 0.42f, 900f, 600f, 1.2f, 0.1f, 0.2f, 0.01f);
                return w.Room(0.2f, 0.7f).Normalize(0.34f).Trim();

            case SfxId.Clash:   // 칼과 칼: 쇳소리 + 맞닿은 순간 서로 긁히는 짧은 '츠윽'
                w = new Wave(0.6f, seed);
                w.Metal(0f, w.Jit(1150f, 0.08f), 0.7f, 0.12f, 1f);
                w.Metal(0.003f, w.Jit(1730f, 0.08f), 0.45f, 0.09f, 0.9f);
                w.Noise(0.004f, 0.06f, w.Jit(5200f, 0.1f), w.Jit(2600f, 0.1f), 4f, 0.35f, 0.025f, 0.001f);
                w.Knock(0f, w.Jit(180f, 0.08f), 0.6f, 0.03f, 5f);
                return w.Saturate(2f).Room(0.4f).Normalize(0.7f).Trim();

            case SfxId.Slash:   // 넓게 가르는 바람
                w = new Wave(0.3f, seed);
                w.Noise(0f, 0.22f, w.Jit(4800f, 0.1f), w.Jit(800f, 0.12f), 1.5f, 0.9f, 0.07f, w.Jit(0.03f, 0.3f));
                w.Noise(0.02f, 0.12f, w.Jit(2200f, 0.1f), 700f, 4f, 0.25f, 0.05f, 0.01f);   // 칼날이 바람을 가르는 휘파람
                return w.Room(0.2f).Normalize(0.46f).Trim();

            case SfxId.Thrust:   // 짧고 날카로운 바람
                w = new Wave(0.18f, seed);
                w.Noise(0f, 0.1f, w.Jit(2400f, 0.1f), w.Jit(6200f, 0.1f), 2.2f, 0.9f, 0.032f, 0.004f);
                return w.Room(0.15f).Normalize(0.42f).Trim();

            case SfxId.Blunt:   // 묵직하게 휘두르는 바람
                w = new Wave(0.32f, seed);
                w.Noise(0f, 0.24f, w.Jit(1100f, 0.1f), w.Jit(300f, 0.1f), 0.9f, 1f, 0.08f, 0.03f, Wave.LowPass);
                return w.Room(0.2f).Normalize(0.48f).Trim();

            case SfxId.Guard:   // 방패에 막혔다: 둔탁한 판 + 쇠 테두리가 운다
                w = new Wave(0.6f, seed);
                w.Knock(0f, w.Jit(260f, 0.08f), 1f, 0.05f, 6f);
                w.Metal(0.001f, w.Jit(720f, 0.06f), 0.45f, 0.15f, 0.8f);
                return w.Saturate(1.8f).Room(0.35f).Normalize(0.58f).Trim();

            case SfxId.Evade:   // 스쳐 지나가는 바람 + 옷자락
                w = new Wave(0.34f, seed);
                w.Noise(0f, 0.28f, w.Jit(700f, 0.12f), w.Jit(3400f, 0.12f), 1.8f, 0.9f, 0.12f, 0.06f);
                w.Noise(0.03f, 0.1f, 900f, 600f, 1f, 0.25f, 0.04f, 0.01f, Wave.LowPass);
                return w.Room(0.2f).Normalize(0.38f).Trim();

            case SfxId.Tie:   // 동점: 두 쇠가 서로 튕겨 나간다 (어긋난 두 울림이 맥놀이)
                w = new Wave(0.75f, seed);
                w.Metal(0f, w.Jit(1080f, 0.05f), 0.6f, 0.17f, 1f);
                w.Metal(0.025f, w.Jit(1140f, 0.05f), 0.55f, 0.17f, 0.9f);
                return w.Saturate(1.6f).Room(0.4f).Normalize(0.62f).Trim();

            case SfxId.HitSlash:   // 베였다: 천이 찢기고 몸이 둔하게
                w = new Wave(0.28f, seed);
                w.Noise(0f, 0.08f, w.Jit(5500f, 0.1f), w.Jit(1800f, 0.1f), 1.6f, 1f, 0.03f, 0.001f);
                for (int i = 0; i < 4; i++) w.Noise(w.Rand(0f, 0.05f), 0.015f, w.Rand(1800f, 3500f), 1200f, 3f, w.Rand(0.2f, 0.4f), 0.006f, 0.0005f);   // 천
                w.Knock(0.004f, w.Jit(140f, 0.08f), 0.9f, 0.04f, 3.5f, 0.85f);
                return w.Saturate(2.2f).Room(0.25f).Normalize(0.68f).Trim();

            case SfxId.HitThrust:   // 찔렸다: 뾰족한 '퍽'
                w = new Wave(0.22f, seed);
                w.Noise(0f, 0.012f, w.Jit(4200f, 0.1f), 3000f, 2f, 0.9f, 0.004f, 0.0003f);
                w.Knock(0.002f, w.Jit(230f, 0.08f), 1f, 0.03f, 4f, 0.85f);
                w.Noise(0.005f, 0.05f, 1500f, 700f, 1.2f, 0.4f, 0.02f, 0.001f);
                return w.Saturate(2.2f).Room(0.2f).Normalize(0.66f).Trim();

            case SfxId.HitBlunt:   // 맞았다 (둔기): 무거운 '쿵' — 사인 스윕이 아니라 몸통이 울린다
                w = new Wave(0.32f, seed);
                w.Knock(0f, w.Jit(110f, 0.08f), 1f, 0.06f, 3f, 0.8f);
                w.Noise(0f, 0.09f, w.Jit(900f, 0.1f), 300f, 0.8f, 0.7f, 0.03f, 0.001f, Wave.LowPass);
                w.Knock(0.001f, w.Jit(420f, 0.1f), 0.35f, 0.02f, 5f);
                return w.Saturate(2.6f).Room(0.25f).Normalize(0.74f).Trim();

            case SfxId.HitBig:   // 큰 피해: 깊은 한 방 + 금 가는 쇳소리 + 돌 골목이 울린다
                w = new Wave(0.75f, seed);
                w.Knock(0f, w.Jit(70f, 0.08f), 1f, 0.12f, 2.5f, 0.75f);
                w.Noise(0f, 0.18f, w.Jit(800f, 0.1f), 160f, 0.7f, 0.8f, 0.06f, 0.001f, Wave.LowPass);
                w.Noise(0f, 0.04f, 5000f, 3000f, 0.9f, 0.45f, 0.012f, 0.0005f, Wave.HighPass);
                for (int i = 0; i < 5; i++) w.Knock(w.Rand(0.01f, 0.09f), w.Rand(1800f, 3800f), w.Rand(0.08f, 0.18f), 0.01f, 20f);   // 금 · 파편
                return w.Saturate(3f).Room(0.55f, 1.3f).Normalize(0.84f).Trim(0.05f);

            // ── 효과: 멜로디 대신 기계가 하는 일 ──
            case SfxId.Heal:   // 회복: 기름 칠하는 '치익' + 태엽이 다시 고르게 돈다 (작은 래칫 셋) + 따뜻한 울림 하나
                w = new Wave(0.8f, seed);
                w.Noise(0f, 0.3f, w.Jit(2600f, 0.1f), w.Jit(1800f, 0.1f), 1.3f, 0.35f, 0.15f, 0.04f);
                w.Ratchet(0.12f, 3, 0.07f, 0.07f, w.Jit(1700f, 0.05f), 0.35f);
                w.Bell(0.3f, Wave.Note(76) * w.Rand(0.997f, 1.004f), 0.35f, 0.25f);
                return w.Room(0.35f).Normalize(0.38f).Trim(0.05f);

            case SfxId.Buff:   // 탄력 · 견고 · 철갑: 태엽을 바짝 조인다 — 빨라지며 올라가는 래칫 끝에 '팽'
                w = new Wave(0.4f, seed);
                t = w.Ratchet(0f, 5, 0.055f, 0.03f, w.Jit(1500f, 0.05f), 0.55f, 0.4f);
                w.Metal(t, w.Jit(880f, 0.05f), 0.3f, 0.07f, 0.8f);
                return w.Saturate(1.4f).Room(0.25f).Normalize(0.36f).Trim();

            case SfxId.Debuff:   // 풀림 · 균열 · 정지: 태엽이 풀린다 — 느려지며 내려가는 래칫 + 느슨해진 스프링의 '부웅'
                w = new Wave(0.48f, seed);
                t = w.Ratchet(0f, 5, 0.03f, 0.075f, w.Jit(1700f, 0.05f), 0.5f, -0.35f);
                w.Knock(t - 0.02f, w.Jit(140f, 0.06f), 0.7f, 0.08f, 25f, 1.06f);   // 늘어진 스프링이 낮게 떤다
                return w.Room(0.3f).Normalize(0.36f).Trim();

            case SfxId.Rust:   // 녹: 쇠가 긁히며 삭는 소리
                w = new Wave(0.36f, seed);
                for (int i = 0; i < 16; i++)
                    w.Noise(w.Rand(0f, 0.28f), w.Rand(0.012f, 0.035f), w.Rand(1400f, 3800f), w.Rand(900f, 2500f), 3f, w.Rand(0.3f, 0.8f), 0.012f, 0.001f);
                w.Noise(0f, 0.3f, 2200f, 1100f, 1f, 0.2f, 0.12f, 0.02f);
                return w.Saturate(1.5f).Room(0.2f).Normalize(0.34f).Trim();

            case SfxId.Overwind:   // 과감기: 태엽을 한계까지 감는다 — 빨라지는 래칫 + 쇠가 휘며 끼익
                w = new Wave(0.55f, seed);
                t = w.Ratchet(0f, 12, 0.05f, 0.02f, w.Jit(1300f, 0.05f), 0.5f, 0.6f);
                w.Noise(0.05f, t, w.Jit(900f, 0.08f), w.Jit(1600f, 0.08f), 14f, 0.25f, 0f, 0.05f, Wave.BandPass, 0.05f);   // 끼익 (좁은 잡음 = 쇠의 비명)
                return w.Saturate(1.8f).Room(0.25f).Normalize(0.48f).Trim();

            case SfxId.Break:   // 칸 파괴: 톱니가 깨져 흩어진다
                w = new Wave(0.55f, seed);
                w.Knock(0f, w.Jit(240f, 0.08f), 0.8f, 0.03f, 4f);
                w.Noise(0f, 0.05f, 5000f, 2500f, 0.8f, 0.8f, 0.015f, 0.0005f, Wave.HighPass);
                for (int i = 0; i < 7; i++) w.Metal(0.015f + i * w.Rand(0.025f, 0.06f), w.Rand(1800f, 3600f), w.Rand(0.12f, 0.25f), 0.04f, 0.8f);
                return w.Saturate(1.8f).Room(0.35f).Normalize(0.58f).Trim();

            case SfxId.Corrupt:   // 뒤틀림: 삼킨 기억이 샌다 — 낮게 어긋나 맥놀이하는 울음 + 잡음
                w = new Wave(0.8f, seed);
                w.Tone(0f, 0.75f, w.Jit(98f, 0.04f), 82f, 0.5f, 0.3f, 0.04f, Wave.Saw, 0.12f);
                w.Tone(0f, 0.75f, w.Jit(103f, 0.04f), 85f, 0.45f, 0.3f, 0.04f, Wave.Saw, 0.12f);
                w.Noise(0f, 0.55f, 500f, 240f, 1.5f, 0.35f, 0.2f, 0.03f);
                return w.Saturate(2f).Room(0.45f, 1.3f).Normalize(0.46f).Trim(0.06f);

            case SfxId.Death:   // 쓰러졌다: 무너지는 몸 + 느려지다 멈추는 태엽
                w = new Wave(0.9f, seed);
                w.Knock(0f, w.Jit(90f, 0.08f), 1f, 0.09f, 3f, 0.8f);
                w.Noise(0f, 0.16f, 700f, 200f, 0.8f, 0.6f, 0.06f, 0.001f, Wave.LowPass);
                w.Ratchet(0.12f, 6, 0.05f, 0.17f, w.Jit(1500f, 0.05f), 0.35f, -0.4f);
                return w.Saturate(1.8f).Room(0.4f, 1.2f).Normalize(0.6f).Trim(0.04f);

            // ── 결과: 종탑의 종 — 장화음 아르페지오가 아니라 사람이 줄을 당기는 박자 ──
            case SfxId.Victory:   // 승리: 큰 종 두 개가 엇갈려 울린다 (높-낮-높)
                w = new Wave(3f, seed);
                float hi = Wave.Note(74) * w.Rand(0.996f, 1.004f), lo = Wave.Note(67) * w.Rand(0.996f, 1.004f);
                w.Bell(0f, hi, 0.55f, 0.6f);
                w.Bell(w.Jit(0.34f, 0.06f), lo, 0.6f, 0.8f);
                w.Bell(w.Jit(0.7f, 0.05f), hi, 0.5f, 0.9f);
                w.Knock(0f, 2200f, 0.2f, 0.005f, 8f);
                return w.Room(0.55f, 1.6f).Normalize(0.58f).Trim(0.25f);

            default:   // Defeat — 패배: 낮은 종 하나가 멀리서 두 번, 그 사이 시계가 느려지다 멈춘다
                w = new Wave(3.4f, seed);
                w.Bell(0f, Wave.Note(55) * w.Rand(0.996f, 1.004f), 0.6f, 1f);
                w.Ratchet(0.35f, 6, 0.22f, 0.5f, 2000f, 0.25f, -0.3f);
                w.Bell(w.Jit(1.9f, 0.04f), Wave.Note(54), 0.5f, 1.1f);
                return w.Room(0.6f, 1.7f).Normalize(0.52f).Trim(0.35f);
        }
    }
}
