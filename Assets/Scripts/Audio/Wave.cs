using System;
using UnityEngine;

/// <summary>
/// 소리를 코드로 그리는 도화지 (에셋 없이 효과음 · 환경음 · 음악을 만든다 — 그림이 PixelCanvas라면 소리는 Wave).
///   Tone  : 한 음 (사인/삼각/톱니/사각, 음높이가 미끄러질 수 있고 서서히 사라진다)
///   Noise : 걸러낸 잡음 한 줄기 (휙 · 쉭 · 탁 — 걸러내는 높이가 미끄러질 수 있다)
///   Bell  : 종/쇠 울림 (배음이 어긋난 여러 음)
///   Bed   : 끝없이 이어지는 잡음 바닥 (비 · 바람 · 물 — 반복 재생해도 이음매가 없다)
/// loop = true 면 끝을 넘어간 소리가 앞으로 이어 붙는다 → 반복 재생용.
/// UnityEngine을 쓰지 않는 순수 계산이라 다른 스레드에서 만들어도 된다 (ToClip만 메인 스레드에서).
/// </summary>
public sealed class Wave
{
    public readonly int rate;
    public readonly float[] data;
    public readonly bool loop;
    private readonly System.Random rng;

    public const int Sine = 0, Triangle = 1, Saw = 2, Square = 3;
    public const int BandPass = 0, LowPass = 1, HighPass = 2;

    public float Seconds { get { return data.Length / (float)rate; } }

    public Wave(float seconds, int seed, bool loop = false, int rate = 44100)
    {
        this.rate = rate;
        this.loop = loop;
        data = new float[Math.Max(1, (int)(seconds * rate))];
        rng = new System.Random(seed);
    }

    public float Rand() { return (float)rng.NextDouble(); }
    public float Rand(float min, float max) { return min + (max - min) * (float)rng.NextDouble(); }

    private void Add(int i, float v)
    {
        int n = data.Length;
        if (loop)
        {
            i %= n;
            if (i < 0) i += n;
            data[i] += v;
        }
        else if (i >= 0 && i < n) data[i] += v;
    }

    /// <summary>attack 동안 올라오고, decay(시간 상수, 0 이하면 유지)로 사라지고, 끝의 release 동안 0으로</summary>
    private static float Envelope(float t, float dur, float attack, float decay, float release)
    {
        float e = attack > 0f && t < attack ? t / attack : 1f;
        if (decay > 0f) e *= (float)Math.Exp(-t / decay);
        float left = dur - t;
        if (release > 0f && left < release) e *= Math.Max(0f, left / release);
        return e;
    }

    /// <summary>한 음. f0 → f1 로 음높이가 (배율로 고르게) 미끄러진다.</summary>
    public void Tone(float start, float dur, float f0, float f1, float amp, float decay,
                     float attack = 0.002f, int shape = Sine, float release = 0.005f)
    {
        int n = (int)(dur * rate), i0 = (int)(start * rate);
        if (!loop) n = Math.Min(n, data.Length - i0);   // 끝을 넘어가는 부분은 그리지 않는다
        if (n <= 0) return;
        double phase = 0.0;
        double ratio = f1 > 0f && f0 > 0f ? Math.Pow(f1 / f0, 1.0 / n) : 1.0;
        double f = f0;
        for (int i = 0; i < n; i++)
        {
            phase += f / rate;
            f *= ratio;
            double p = phase - Math.Floor(phase);
            double s;
            switch (shape)
            {
                case Triangle: s = 4.0 * Math.Abs(p - 0.5) - 1.0; break;
                case Saw:      s = 2.0 * p - 1.0; break;
                case Square:   s = Math.Tanh(4.0 * Math.Sin(2.0 * Math.PI * p)); break;   // 모서리를 둥글린 사각파
                default:       s = Math.Sin(2.0 * Math.PI * p); break;
            }
            Add(i0 + i, (float)s * amp * Envelope(i / (float)rate, dur, attack, decay, release));
        }
    }

    /// <summary>걸러낸 잡음. 가운데 주파수가 fc0 → fc1 로 미끄러진다. q가 클수록 좁고 '음'에 가깝다.</summary>
    public void Noise(float start, float dur, float fc0, float fc1, float q, float amp, float decay,
                      float attack = 0.002f, int mode = BandPass, float release = 0.005f)
    {
        int n = (int)(dur * rate), i0 = (int)(start * rate);
        if (n <= 0) return;
        double low = 0.0, band = 0.0;
        double damp = 1.0 / Math.Max(0.5f, q);
        double ratio = fc1 > 0f && fc0 > 0f ? Math.Pow(fc1 / fc0, 1.0 / n) : 1.0;
        double fc = fc0;
        double maxFc = rate / 6.5;   // 이 필터가 안정한 한계
        for (int i = 0; i < n; i++)
        {
            double k = 2.0 * Math.Sin(Math.PI * Math.Min(fc, maxFc) / rate);
            fc *= ratio;
            double x = rng.NextDouble() * 2.0 - 1.0;
            low += k * band;
            double high = x - low - damp * band;
            band += k * high;
            double s = mode == LowPass ? low : mode == HighPass ? high : band;
            Add(i0 + i, (float)s * amp * Envelope(i / (float)rate, dur, attack, decay, release));
        }
    }

    /// <summary>짧은 '딱' (잡음 한 점 + 높은 음 한 점)</summary>
    public void Click(float start, float freq, float amp)
    {
        Noise(start, 0.012f, freq, freq * 0.8f, 2.5f, amp * 0.9f, 0.004f, 0.0005f);
        Tone(start, 0.03f, freq, freq * 0.92f, amp * 0.5f, 0.008f, 0.0005f);
    }

    /// <summary>쇠 울림 — 배음이 어긋나 있어 종/칼/톱니처럼 들린다. decay = 가장 낮은 음이 사라지는 시간 상수</summary>
    public void Bell(float start, float freq, float amp, float decay)
    {
        float[] ratios = { 1f, 2.0f, 2.76f, 4.07f, 5.4f };
        float[] gains = { 1f, 0.55f, 0.4f, 0.22f, 0.12f };
        for (int i = 0; i < ratios.Length; i++)
        {
            float d = decay / (1f + i * 0.9f);   // 높은 배음일수록 빨리 사라진다
            Tone(start, Math.Min(d * 6f, decay * 6f), freq * ratios[i], freq * ratios[i], amp * gains[i], d, 0.001f);
        }
    }

    /// <summary>오르골 한 음 (맑고 짧은 울림)</summary>
    public void MusicBox(float start, float freq, float amp)
    {
        float d = Math.Max(0.25f, 0.9f * (float)Math.Pow(440.0 / Math.Max(110f, freq), 0.5));
        Tone(start, d * 4f, freq, freq, amp, d, 0.002f, Sine, 0.05f);
        Tone(start, d * 2.5f, freq * 2f, freq * 2f, amp * 0.32f, d * 0.55f, 0.002f, Sine, 0.05f);
        Tone(start, d * 1.5f, freq * 3.01f, freq * 3.01f, amp * 0.1f, d * 0.3f, 0.002f, Sine, 0.03f);
        Tone(start, 0.02f, freq * 5.2f, freq * 5.2f, amp * 0.12f, 0.006f, 0.0005f);   // 빗살을 튕기는 순간
    }

    /// <summary>
    /// 끝없이 이어지는 잡음 바닥 (loop 전용). 같은 잡음을 두 바퀴 돌려 두 번째 바퀴만 쓰므로 이음매가 없다.
    /// fc / gain 은 한 바퀴를 0~1로 본 위치(u)를 받아 값을 돌려준다 — u=0과 u=1에서 같은 값이어야 한다.
    /// </summary>
    public void Bed(Func<float, float> fc, float q, Func<float, float> gain, int mode = BandPass)
    {
        int n = data.Length;
        float[] src = new float[n];
        for (int i = 0; i < n; i++) src[i] = (float)(rng.NextDouble() * 2.0 - 1.0);

        double low = 0.0, band = 0.0;
        double damp = 1.0 / Math.Max(0.5f, q);
        double maxFc = rate / 6.5;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                double k = 2.0 * Math.Sin(Math.PI * Math.Min(Math.Max(20f, fc(u)), maxFc) / rate);
                low += k * band;
                double high = src[i] - low - damp * band;
                band += k * high;
                if (pass == 1)
                {
                    double s = mode == LowPass ? low : mode == HighPass ? high : band;
                    data[i] += (float)s * gain(u);
                }
            }
        }
    }

    // ─────────────────────────── 물리적인 소리 재료 ───────────────────────────
    // 사인파 '삑'과 미끄러지는 '뿅' 대신: 잡음으로 두드린 공명체 · 어긋난 배음의 쇠 · 톱니 · 공간 울림

    /// <summary>값을 ±pct만큼 흔든다 (변형마다 조금씩 다른 소리)</summary>
    public float Jit(float x, float pct) { return x * (1f + Rand(-pct, pct)); }

    /// <summary>
    /// 두드린 공명체: 아주 짧은 잡음 한 번으로 좁은 필터를 '울린다' — 나무 · 상자 · 몸통 · 북처럼 음이 있되 전자음이 아닌 소리.
    /// freq = 울리는 높이, ring = 울림 시간 상수, q = 클수록 음이 또렷하고 오래 운다
    /// </summary>
    public void Knock(float start, float freq, float amp, float ring, float q = 18f, float drop = 0.94f)
    {
        float dur = Math.Min(Seconds - start, ring * 6f + 0.02f);
        int n = (int)(dur * rate), i0 = (int)(start * rate);
        if (n <= 0) return;
        double low = 0.0, band = 0.0, damp = 1.0 / q;
        double f = freq, ratio = Math.Pow(drop, 1.0 / Math.Max(1, n / 4));   // 맞는 순간 살짝 높았다가 제 음으로 (가죽 · 나무)
        int burst = Math.Max(8, (int)(0.0025f * rate));
        for (int i = 0; i < n; i++)
        {
            double k = 2.0 * Math.Sin(Math.PI * Math.Min(f, rate / 6.5) / rate);
            if (i < n / 4) f *= ratio;
            double x = i < burst ? (rng.NextDouble() * 2.0 - 1.0) * (1.0 - i / (double)burst) : 0.0;
            low += k * band;
            double high = x - low - damp * band;
            band += k * high;
            float t = i / (float)rate;
            Add(i0 + i, (float)band * amp * 6f * (float)Math.Exp(-t / ring));
        }
    }

    /// <summary>
    /// 쇠붙이 울림: 변형마다 조금씩 다른 어긋난 배음(Bell보다 거칠고 짧다) + 맞는 순간의 쇳소리 잡음.
    /// 칼끼리 · 방패 · 톱니 · 태엽 쇠판
    /// </summary>
    public void Metal(float start, float freq, float amp, float decay, float bright = 1f)
    {
        float[] ratios = { 1f, 1.59f, 2.14f, 2.83f, 3.5f, 4.6f, 5.9f };
        for (int i = 0; i < ratios.Length; i++)
        {
            float r = ratios[i] * Rand(0.97f, 1.03f);
            float g = (float)Math.Pow(0.62, i) * (i > 2 ? bright : 1f) * Rand(0.7f, 1.1f);
            float d = decay / (1f + i * 0.55f) * Rand(0.8f, 1.2f);
            Tone(start + Rand(0f, 0.0015f), Math.Min(Seconds - start, d * 6f), freq * r, freq * r * Rand(0.995f, 1.002f), amp * g, d, 0.0004f);
        }
        Noise(start, 0.018f, freq * 3.2f, freq * 2f, 1.2f, amp * 0.55f * bright, 0.005f, 0.0003f, HighPass);
    }

    /// <summary>톱니 래칫: count번의 '딱'이 interval0 → interval1 간격으로 (감을수록 빨라지고, 풀릴수록 느려진다)</summary>
    public float Ratchet(float start, int count, float interval0, float interval1, float freq, float amp, float pitchStep = 0f)
    {
        float t = start;
        for (int i = 0; i < count; i++)
        {
            float k = count > 1 ? i / (float)(count - 1) : 0f;
            float f = Jit(freq * (1f + pitchStep * k), 0.06f);
            Noise(t, 0.008f, f * 1.6f, f, 3f, amp * Rand(0.75f, 1f), 0.0025f, 0.0002f);
            Knock(t, f * 0.5f, amp * 0.35f * Rand(0.7f, 1f), 0.012f, 12f, 1f);
            t += Jit(interval0 + (interval1 - interval0) * k, 0.12f);
        }
        return t;
    }

    /// <summary>
    /// 맞는 순간의 몸통 무게: 사인이 f0에서 f1로 빠르게 떨어지며 사라진다 (북 · 몸 · 바닥이 '쿵').
    /// glide = 음이 떨어지는 빠르기(시간 상수), decay = 소리가 사라지는 시간 상수
    /// </summary>
    public void Thump(float start, float f0, float f1, float amp, float decay, float glide = 0.03f)
    {
        float dur = Math.Min(Seconds - start, decay * 6f + 0.01f);
        int n = (int)(dur * rate), i0 = (int)(start * rate);
        if (n <= 0) return;
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            double f = f1 + (f0 - f1) * Math.Exp(-t / Math.Max(0.001f, glide));
            phase += f / rate;
            float e = (t < 0.0015f ? t / 0.0015f : 1f) * (float)Math.Exp(-t / decay);
            Add(i0 + i, (float)Math.Sin(2.0 * Math.PI * phase) * amp * e);
        }
    }

    /// <summary>
    /// 넓은 울림 (종탑 · 돌 골목 전체): 빗살 넷 + 통과 필터 둘 (Schroeder). Room보다 꼬리가 길고 부드럽다.
    /// wet = 울림의 양, size = 공간 크기, damp = 클수록 꼬리가 어둡다
    /// </summary>
    public Wave Hall(float wet, float size = 1f, float feedback = 0.8f, float damp = 0.35f)
    {
        if (wet <= 0f) return this;
        int n = data.Length;
        float[] dry = (float[])data.Clone();
        float[] acc = new float[n];
        int[] combs = { 1557, 1617, 1491, 1422 };
        foreach (int c in combs)
        {
            int len = Math.Max(1, (int)(c * size * rate / 44100f));
            float[] buf = new float[len];
            float lp = 0f;
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                float y = buf[idx];
                lp = y * (1f - damp) + lp * damp;
                buf[idx] = dry[i] + lp * feedback;
                acc[i] += y;
                if (++idx >= len) idx = 0;
            }
        }
        foreach (int a in new[] { 556, 225 })
        {
            int len = Math.Max(1, (int)(a * size * rate / 44100f));
            float[] buf = new float[len];
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                float b = buf[idx];
                float y = -acc[i] + b;
                buf[idx] = acc[i] + b * 0.5f;
                acc[i] = y;
                if (++idx >= len) idx = 0;
            }
        }
        for (int i = 0; i < n; i++) data[i] += acc[i] * wet * 0.22f;
        return this;
    }

    /// <summary>
    /// 압축: 큰 순간은 누르고 작은 꼬리는 살린다 → 같은 최댓값에서도 더 단단하고 크게 들린다.
    /// 먼저 최댓값을 1로 맞춘 뒤 threshold 위를 ratio만큼 누른다 (그다음 Normalize로 크기를 정한다)
    /// </summary>
    public Wave Compress(float threshold = 0.3f, float ratio = 3f, float attack = 0.001f, float release = 0.08f)
    {
        Normalize(1f);
        float env = 0f;
        float aC = (float)Math.Exp(-1.0 / (attack * rate)), rC = (float)Math.Exp(-1.0 / (release * rate));
        for (int i = 0; i < data.Length; i++)
        {
            float x = Math.Abs(data[i]);
            env = x > env ? aC * env + (1f - aC) * x : rC * env + (1f - rC) * x;
            if (env > threshold)
            {
                float over = env / threshold;
                float gain = (float)Math.Pow(over, 1.0 / ratio - 1.0);
                data[i] *= gain;
            }
        }
        return this;
    }

    /// <summary>약한 포화: 큰 소리 끝을 둥글게 눌러 거친 질감을 준다 (깨끗한 디지털 소리 → 녹음한 소리 쪽으로)</summary>
    public Wave Saturate(float drive)
    {
        if (drive <= 0f) return this;
        float norm = (float)Math.Tanh(drive);
        for (int i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] * drive) / norm;
        return this;
    }

    /// <summary>
    /// 작은 방의 울림: 초기 반사 몇 개 + 짧게 사라지는 꼬리 (돌 골목 · 공방). wet = 울림의 양.
    /// 건조하게 붙어 있던 소리가 공간 안에 놓인다
    /// </summary>
    public Wave Room(float wet, float size = 1f)
    {
        if (wet <= 0f) return this;
        int n = data.Length;
        float[] dry = (float[])data.Clone();
        float[] taps = { 0.011f, 0.017f, 0.023f, 0.031f, 0.041f, 0.053f };
        float[] gains = { 0.5f, 0.42f, 0.36f, 0.3f, 0.24f, 0.18f };
        for (int k = 0; k < taps.Length; k++)
        {
            int d = (int)(taps[k] * size * rate);
            float g = gains[k] * wet * (k % 2 == 0 ? 1f : -1f);
            for (int i = d; i < n; i++) data[i] += dry[i - d] * g;
        }
        // 꼬리: 짧은 되먹임 빗살 둘 (어긋난 길이로 금속성 울림을 피한다)
        int c1 = (int)(0.0297f * size * rate), c2 = (int)(0.0371f * size * rate);
        float fb = 0.55f, lp1 = 0f, lp2 = 0f;
        float[] b1 = new float[n], b2 = new float[n];
        for (int i = 0; i < n; i++)
        {
            float in1 = dry[i] + (i >= c1 ? b1[i - c1] * fb : 0f);
            lp1 += (in1 - lp1) * 0.45f; b1[i] = lp1;
            float in2 = dry[i] + (i >= c2 ? b2[i - c2] * fb : 0f);
            lp2 += (in2 - lp2) * 0.45f; b2[i] = lp2;
            data[i] += (b1[i] - dry[i] + b2[i] - dry[i]) * 0.22f * wet;
        }
        return this;
    }

    /// <summary>가장 큰 값이 peak가 되도록 전체 크기를 맞춘다 (소리가 깨지지 않게)</summary>
    public Wave Normalize(float peak)
    {
        float max = 0f;
        for (int i = 0; i < data.Length; i++) max = Math.Max(max, Math.Abs(data[i]));
        if (max > 0.00001f)
        {
            float g = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= g;
        }
        return this;
    }

    /// <summary>앞뒤를 아주 짧게 다듬어 '틱' 하는 잡음이 나지 않게 (반복용이 아닐 때)</summary>
    public Wave Trim(float fadeOut = 0.01f)
    {
        int n = data.Length, f = Math.Min(n, (int)(fadeOut * rate));
        for (int i = 0; i < f; i++) data[n - 1 - i] *= i / (float)f;
        int a = Math.Min(n, (int)(0.001f * rate));
        for (int i = 0; i < a; i++) data[i] *= i / (float)a;
        return this;
    }

    /// <summary>AudioClip으로 (메인 스레드에서만)</summary>
    public AudioClip ToClip(string name)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>미디 음 번호 → 주파수 (69 = 라 440Hz)</summary>
    public static float Note(int midi)
    {
        return 440f * (float)Math.Pow(2.0, (midi - 69) / 12.0);
    }
}
