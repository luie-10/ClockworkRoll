using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 태엽판 그림 — 붓으로 칠한 일러스트처럼 그린다 (픽셀 아트가 아니다).
///
///   바탕   : 등급 색이 스미는 어둠, 가운데 빛 웅덩이, 가로 붓결, 흐릿한 시계와 톱니, 떠다니는 빛 알갱이
///   주인공 : 주사위마다 물건 하나 — 절단 = 휜 칼, 천공 = 시곗바늘 창, 충격 = 쇠망치, 가드 = 방패, 회피 = 휘도는 바람
///            검은 윤곽선 없이 왼쪽 위의 빛, 가장자리의 주사위 색 빛, 그림자로 덩어리를 세운다
///   효과   : 효과마다 그 색의 작은 빛 (녹 = 주황 얼룩, 회복 = 초록 반짝임, 정지 = 노란 번개 …)
///
/// 모든 도형은 거리 함수로 그려 가장자리가 매끈하다. 크게(416x160) 그리고 밉맵을 둬서 손패처럼 작게 보여도 깨끗하다.
/// 같은 카드는 늘 같은 그림 (이름으로 시드).
/// </summary>
public static class CardPainter
{
    public const int W = 416, H = 160;

    private delegate float Sdf(Vector2 p);

    private static readonly Color Ink = new Color(0.045f, 0.04f, 0.055f);
    private static readonly Color Brass = new Color(0.86f, 0.66f, 0.32f);
    private static readonly Color Steel = new Color(0.74f, 0.77f, 0.82f);
    private static readonly Color BlueSteel = new Color(0.3f, 0.35f, 0.46f);
    private static readonly Color Iron = new Color(0.5f, 0.52f, 0.57f);
    private static readonly Color Wood = new Color(0.46f, 0.29f, 0.16f);
    private static readonly Color Leather = new Color(0.3f, 0.17f, 0.11f);
    private static readonly Vector3 Light = new Vector3(-0.5f, 0.62f, 0.6f).normalized;
    private static readonly Vector3 Half = (Light + new Vector3(0f, 0f, 1f)).normalized;
    private static readonly Vector2 Light2 = new Vector2(-0.5f, 0.62f).normalized;

    /// <summary>카드 한 장의 그림 (밉맵 포함, Bilinear)</summary>
    public static Texture2D Draw(CardData card)
    {
        Painter p = new Painter(Seed(card != null ? card.cardName : ""));
        p.Paint(card);
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, true)
        {
            name = "Card " + (card != null ? card.cardName : ""),
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        tex.SetPixels(p.px);
        tex.Apply(true);
        return tex;
    }

    public const int DieSize = H;   // 주사위 하나 그림 = 카드 그림 높이의 정사각형

    /// <summary>
    /// 주사위 하나의 그림: 카드 그림과 같은 붓으로 그린 물건(휜 칼 · 창 · 망치 · 방패 · 바람)을
    /// 어두운 동그란 판 위에 올리고 둘레에 주사위 색 테를 두른다. 판 바깥은 투명.
    /// 카드 면의 주사위 칸과 카드 정보창에서 쓴다 (Illustrator.DieArt)
    /// </summary>
    public static Texture2D DrawDie(DiceDetail kind)
    {
        Painter p = new Painter(Seed("die " + kind));
        p.PaintDie(kind);
        Texture2D tex = new Texture2D(DieSize, DieSize, TextureFormat.RGBA32, true)
        {
            name = "Die " + kind,
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        int x0 = (W - DieSize) / 2;
        Color[] crop = new Color[DieSize * DieSize];
        float r = DieSize * 0.5f;
        for (int y = 0; y < DieSize; y++)
            for (int x = 0; x < DieSize; x++)
            {
                Color c = p.px[y * W + x0 + x];
                float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude;
                c.a = Mathf.Clamp01(r - 1f - d);   // 둥근 판 가장자리를 매끈하게
                crop[y * DieSize + x] = c;
            }
        tex.SetPixels(crop);
        tex.Apply(true);
        return tex;
    }

    private static int Seed(string s)
    {
        unchecked
        {
            int h = (int)2166136261;
            foreach (char c in s ?? "") h = (h ^ c) * 16777619;
            return h;
        }
    }

    private static Color DieColor(DiceDetail d)
    {
        ColorUtility.TryParseHtmlString(DiceInfo.ColorHex(d), out Color c);
        c.a = 1f;
        return c;
    }

    // ─────────────────────────── 도화지 ───────────────────────────

    private sealed class Painter
    {
        public readonly Color[] px = new Color[W * H];
        private readonly System.Random rng;
        private readonly int seed;

        public Painter(int seed)
        {
            this.seed = seed;
            rng = new System.Random(seed);
        }

        private float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        public void Paint(CardData card)
        {
            List<DiceData> dice = new List<DiceData>();
            if (card != null && card.diceList != null) foreach (DiceData d in card.diceList) if (d != null) dice.Add(d);
            Color rarity = card != null ? DiceInfo.RarityColor(card.rarity) : Brass;
            rarity.a = 1f;

            Background(rarity, dice);

            int n = Mathf.Clamp(dice.Count, 1, 4);
            float s = H * (n == 1 ? 0.37f : n == 2 ? 0.33f : n == 3 ? 0.3f : 0.27f);
            float spacing = Mathf.Min(W * 0.84f / n, s * 2.7f);
            for (int i = 0; i < n; i++)
            {
                Vector2 o = new Vector2(W * 0.5f + (i - (n - 1) * 0.5f) * spacing, H * 0.5f + (i % 2 == 0 ? 1f : -1f) * s * (n > 1 ? 0.07f : 0f));
                float rot = R(-7f, 7f);
                DiceDetail kind = i < dice.Count ? dice[i].diceDetail : DiceDetail.Guard;
                Color col = DieColor(kind);
                Glow(o, s * 1.55f, col, 0.2f);
                if (Own(i < dice.Count ? dice[i] : null, card, o, s, rot, col)) continue;   // 총 · 방울 · 부적
                switch (kind)
                {
                    case DiceDetail.Slash:  Saber(o, s, rot, col); break;
                    case DiceDetail.Thrust: Spear(o, s, rot, col); break;
                    case DiceDetail.Blunt:  Hammer(o, s, rot, col); break;
                    case DiceDetail.Guard:  Shield(o, s, rot, col); break;
                    default:                Wind(o, s, rot, col); break;
                }
            }

            EffectMotes(dice);
            Finish(rarity);
        }

        /// <summary>효과가 고르는 물건: 탄을 쓰는 칸은 태엽총, 저주를 거는 칸은 방울이나 부적. 그렸으면 true</summary>
        private bool Own(DiceData die, CardData card, Vector2 o, float s, float rot, Color col)
        {
            if (die == null)
            {
                if (card == null || !card.instant || card.instantEffects == null) return false;
                bool gun = card.instantEffects.Exists(f => f != null && (f.effect == DiceEffectType.Reload || f.effect == DiceEffectType.Barrage));
                bool rite = card.instantEffects.Exists(f => f != null && (f.effect == DiceEffectType.Curse || f.effect == DiceEffectType.CurseAll || f.effect == DiceEffectType.Ring));
                if (gun) { Glow(o, s * 1.8f, GunGlow, 0.25f); Cylinder(o, s, rot, GunGlow); }
                else if (rite) { Glow(o, s * 1.8f, CurseGlow, 0.25f); Talisman(o + Vector2.left * s * 1.15f, s * 0.72f, 14f + rot, CurseGlow); Talisman(o + Vector2.right * s * 1.15f, s * 0.72f, -14f + rot, CurseGlow); Bells(o, s, rot, CurseGlow); }
                return gun || rite;
            }
            if (die.effects == null || die.diceType != DiceType.Attack) return false;
            bool shot = false, butt = false, curse = false;
            foreach (DiceEffect fx in die.effects)
            {
                if (fx == null) continue;
                if (fx.effect == DiceEffectType.Shot) shot = true;
                if (fx.effect == DiceEffectType.Empty) butt = true;
                if (fx.effect == DiceEffectType.Curse || fx.effect == DiceEffectType.Grudge || fx.effect == DiceEffectType.Exorcise
                    || fx.effect == DiceEffectType.Ring || fx.effect == DiceEffectType.Trance) curse = true;
            }
            if (shot || butt) { Rifle(o, s, rot, col, shot); return true; }
            if (!curse || die.diceDetail == DiceDetail.Slash) return false;
            if (die.diceDetail == DiceDetail.Blunt) Bells(o, s, rot, col);
            else { Talisman(o + new Vector2(-s * 0.62f, -s * 0.12f), s * 0.8f, 20f + rot, col); Talisman(o + new Vector2(s * 0.3f, s * 0.05f), s, -12f + rot, col); }
            return true;
        }

        private static readonly Color GunGlow = new Color(1f, 0.62f, 0.3f), CurseGlow = new Color(0.96f, 0.45f, 0.62f);

        /// <summary>주사위 하나 (DrawDie가 가운데 정사각형을 잘라 간다)</summary>
        public void PaintDie(DiceDetail kind)
        {
            Color col = DieColor(kind);
            Vector2 o = new Vector2(W * 0.5f, H * 0.5f);
            float r = H * 0.5f;
            Color dark = Color.Lerp(Ink, col, 0.16f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Vector2 q = new Vector2(x + 0.5f, y + 0.5f) - o;
                    float d = q.magnitude / r;
                    float lit = Mathf.Clamp01(1f - new Vector2(q.x + r * 0.25f, q.y - r * 0.3f).magnitude / (r * 1.3f));   // 왼쪽 위가 밝다
                    Color c = dark * (0.8f + 0.5f * lit) + col * (Mathf.Clamp01(1f - d) * 0.1f);
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            Glow(o, r * 0.95f, col, 0.22f);
            float s = H * 0.3f;
            switch (kind)
            {
                case DiceDetail.Slash:  Saber(o, s, 0f, col); break;
                case DiceDetail.Thrust: Spear(o, s, 0f, col); break;
                case DiceDetail.Blunt:  Hammer(o, s, 0f, col); break;
                case DiceDetail.Guard:  Shield(o, s, 0f, col); break;
                default:                Wind(o, s, 0f, col); break;
            }
            // 둘레: 주사위 색 테 + 바깥 어둠
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float d = (new Vector2(x + 0.5f, y + 0.5f) - o).magnitude;
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - (r - 9f)) / 4.5f);
                    if (ring > 0f) Blend(y * W + x, Color.Lerp(col, Color.white, 0.15f), ring * 0.9f);
                    if (d > r - 4.5f) Blend(y * W + x, Ink, Mathf.Clamp01((d - (r - 4.5f)) / 2f));
                }
        }

        // ── 바탕 ──

        private void Background(Color rarity, List<DiceData> dice)
        {
            Color top = Color.Lerp(Ink, rarity, 0.26f);
            Color bottom = Ink * 0.75f;
            Color pool = Color.Lerp(new Color(1f, 0.82f, 0.55f), rarity, 0.35f);
            Vector2 c = new Vector2(W * 0.5f, H * 0.55f);
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1);
                Color row = Color.Lerp(bottom, top, v * v * (3f - 2f * v));
                for (int x = 0; x < W; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    // 가로로 길게 끌린 붓결
                    float stroke = Fbm(p.x * 0.012f, p.y * 0.06f) - 0.5f;
                    Color col = row * (1f + stroke * 0.32f);
                    // 가운데 빛 웅덩이
                    float d = new Vector2((p.x - c.x) / (W * 0.5f), (p.y - c.y) / (H * 0.8f)).magnitude;
                    float k = Mathf.Clamp01(1f - d);
                    col += pool * (k * k * 0.16f);
                    col.a = 1f;
                    px[y * W + x] = col;
                }
            }

            // 비스듬한 빛줄기 (왼쪽 위에서)
            for (int i = 0; i < 3; i++)
            {
                float x0 = R(-0.1f, 0.6f) * W;
                Vector2 a = new Vector2(x0, H + 10f), b = a + new Vector2(H * 0.9f, -H * 1.3f);
                Soft(Capsule(a, b, R(8f, 20f)), Mid(a, b), H * 1.2f, new Color(1f, 0.9f, 0.7f), R(0.025f, 0.05f), 14f, true);
            }

            // 흐릿한 큰 시계: 둥근 테 · 눈금 · 바늘
            Vector2 dial = new Vector2(W * 0.5f, H * 0.5f);
            float dr = H * 0.68f;
            Color faint = Color.Lerp(Brass, rarity, 0.3f);
            Soft(Ring(dial, dr, 1.6f), dial, dr + 6f, faint, 0.12f, 1.4f, false);
            Soft(Ring(dial, dr - 9f, 0.8f), dial, dr, faint, 0.07f, 1.2f, false);
            for (int i = 0; i < 12; i++)
            {
                Vector2 dir = Dir(i * 30f);
                float len = i % 3 == 0 ? 11f : 5f;
                Vector2 a = dial + dir * (dr - 13f - len), b = dial + dir * (dr - 13f);
                Soft(Capsule(a, b, i % 3 == 0 ? 1.8f : 1.1f), Mid(a, b), len + 4f, faint, 0.12f, 1f, false);
            }
            Vector2 h1 = dial + Dir(R(0f, 360f)) * dr * 0.5f, h2 = dial + Dir(R(0f, 360f)) * dr * 0.78f;
            Soft(Capsule(dial, h1, 3f), Mid(dial, h1), dr, faint, 0.07f, 1.5f, false);
            Soft(Capsule(dial, h2, 1.6f), Mid(dial, h2), dr, faint, 0.07f, 1.5f, false);

            // 구석의 큰 톱니 그림자 (태엽 속)
            Vector2 gc = new Vector2(rng.Next(2) == 0 ? W * 0.07f : W * 0.93f, rng.Next(2) == 0 ? H * 0.95f : H * 0.05f);
            Soft(Gear(gc, H * 0.42f, 12, R(0f, 30f)), gc, H * 0.55f, Ink * 0.6f, 0.35f, 2.5f, false);
            Soft(Gear(gc, H * 0.42f, 12, R(0f, 30f)), gc, H * 0.55f, faint, 0.05f, 2f, false);

            // 떠다니는 빛 알갱이 (초점이 나간 빛)
            int motes = rng.Next(10, 16);
            for (int i = 0; i < motes; i++)
            {
                Vector2 m = new Vector2(R(0f, W), R(0f, H));
                float r = R(1.5f, 6.5f);
                Glow(m, r * 2.2f, Color.Lerp(pool, rarity, R(0f, 0.6f)), R(0.08f, 0.22f));
            }
        }

        // ── 주사위 물건 ──

        /// <summary>절단: 휜 칼 + 베고 지나간 빛 자국</summary>
        private void Saber(Vector2 o, float s, float rot, Color col)
        {
            Vector2 P0 = L(o, s, rot, -0.45f, -0.55f), P1 = L(o, s, rot, 0.38f, -0.28f), P2 = L(o, s, rot, 0.8f, 0.72f);

            // 베고 지나간 자국 (칼날 바깥쪽, 날 끝으로 갈수록 진하게)
            for (int k = 0; k < 2; k++)
            {
                List<Vector2> trail = new List<Vector2>();
                float off = (0.3f + k * 0.2f) * s;
                for (int i = 0; i <= 18; i++)
                {
                    float t = 0.15f + i / 18f * 0.95f;
                    Vector2 q = Bez(P0, P1, P2, t), nrm = Normal(P0, P1, P2, t);
                    trail.Add(q - nrm * off);
                }
                Stroke(trail, s * (k == 0 ? 0.015f : 0.01f), s * (k == 0 ? 0.075f : 0.045f), col, 0.05f, k == 0 ? 0.55f : 0.32f, 2.5f, true);
            }

            // 칼날: 가운데 선을 따라 폭이 줄어드는 다각형
            const int N = 18;
            Vector2[] blade = new Vector2[N * 2];
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1);
                float w = s * (0.17f * (1f - Mathf.Pow(t, 1.4f)) + 0.008f);
                Vector2 q = Bez(P0, P1, P2, t), nrm = Normal(P0, P1, P2, t);
                blade[i] = q + nrm * w * 0.85f;              // 등 (위)
                blade[N * 2 - 1 - i] = q - nrm * w * 1.15f;  // 날 (아래 바깥)
            }
            Sdf bladeF = Poly(blade);
            Shadow(bladeF, o, s * 1.4f, s);
            Solid(bladeF, o, s * 1.4f, Steel, col, s * 0.09f, 0.9f);
            // 홈 (등을 따라 짙게) · 날 끝 반짝임
            List<Vector2> fuller = new List<Vector2>(), edge = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float t = 0.06f + i / 12f * 0.6f;
                Vector2 q = Bez(P0, P1, P2, t), nrm = Normal(P0, P1, P2, t);
                fuller.Add(q + nrm * s * 0.05f * (1f - t));
                float te = 0.08f + i / 12f * 0.88f;
                Vector2 qe = Bez(P0, P1, P2, te), ne = Normal(P0, P1, P2, te);
                edge.Add(qe - ne * s * (0.17f * (1f - Mathf.Pow(te, 1.4f)) + 0.008f) * 1.05f);
            }
            Stroke(fuller, s * 0.018f, s * 0.008f, Ink, 0.35f, 0.1f, 1f, false);
            Stroke(edge, s * 0.012f, s * 0.006f, Color.Lerp(Color.white, col, 0.25f), 0.25f, 0.85f, 1f, true);

            // 코등이 · 손잡이 · 끝 장식
            Vector2 tan = Tangent(P0, P1, P2, 0f), side = new Vector2(-tan.y, tan.x);
            float guardAng = Mathf.Atan2(side.y, side.x) * Mathf.Rad2Deg;
            Vector2 grip = P0 - tan * s * 0.38f;
            Sdf handle = Capsule(P0, grip, s * 0.065f);
            Shadow(handle, Mid(P0, grip), s * 0.5f, s);
            Solid(handle, Mid(P0, grip), s * 0.5f, Leather, col * 0.5f, s * 0.05f, 0.25f);
            for (int i = 1; i <= 3; i++)
            {
                Vector2 w = Vector2.Lerp(P0, grip, i / 4f);
                Soft(Capsule(w - side * s * 0.05f, w + side * s * 0.05f, s * 0.008f), w, s * 0.1f, Ink, 0.55f, 0.8f, false);
            }
            Sdf guard = Box(P0, new Vector2(s * 0.27f, s * 0.055f), guardAng, s * 0.035f);
            Shadow(guard, P0, s * 0.35f, s);
            Solid(guard, P0, s * 0.35f, Brass, col, s * 0.04f, 0.8f);
            Sdf pommel = Circle(grip - tan * s * 0.03f, s * 0.075f);
            Solid(pommel, grip, s * 0.15f, Brass, col, s * 0.06f, 0.9f);
            Sparkle(P2 + tan * s * 0.02f, s * 0.22f, Color.Lerp(Color.white, col, 0.3f), 0.8f);
        }

        /// <summary>천공: 푸른 쇠 시곗바늘 창 + 내지른 빛줄</summary>
        private void Spear(Vector2 o, float s, float rot, Color col)
        {
            Vector2 d = Dir(35f + rot), side = new Vector2(-d.y, d.x);
            Vector2 tip = o + d * s * 1.15f, tail = o - d * s * 0.9f, bulge = o + d * s * 0.36f;

            // 내지른 빛줄 (꼬리 뒤로)
            for (int i = -1; i <= 1; i++)
            {
                Vector2 a = tail - d * s * R(0.1f, 0.25f) + side * s * i * 0.22f;
                Vector2 b = a - d * s * R(0.5f, 0.85f);
                Stroke(new List<Vector2> { a, b }, s * 0.03f, s * 0.004f, col, 0.45f, 0.02f, 2f, true);
            }

            Vector2[] head =
            {
                tip, bulge + side * s * 0.38f, o - d * s * 0.02f + side * s * 0.1f,
                o - d * s * 0.02f - side * s * 0.1f, bulge - side * s * 0.38f,
            };
            Sdf headF = Poly(head);
            Sdf shaft = Capsule(o + d * s * 0.1f, tail + d * s * 0.12f, s * 0.075f);
            Sdf ring = Sub(Circle(tail, s * 0.2f), Circle(tail, s * 0.1f));
            Sdf whole = Union(Union(headF, shaft), ring);
            Shadow(whole, o, s * 1.4f, s);
            Solid(whole, o, s * 1.4f, BlueSteel, col, s * 0.07f, 1f);
            // 날 가운데 등줄 (빛을 받는 쪽만 밝게)
            Solid(Poly(new[] { tip, bulge + side * s * 0.38f, bulge + side * s * 0.03f, o + d * s * 0.62f }), bulge, s * 0.9f,
                  Color.Lerp(BlueSteel, Steel, 0.45f), col, s * 0.04f, 0.9f, 0.55f);

            Vector2 hub = o - d * s * 0.15f;
            Sdf hubF = Circle(hub, s * 0.22f);
            Shadow(hubF, hub, s * 0.3f, s);
            Solid(hubF, hub, s * 0.3f, Brass, col, s * 0.12f, 1f);
            Solid(Circle(hub, s * 0.075f), hub, s * 0.1f, Brass * 0.55f, col * 0.3f, s * 0.05f, 0.6f);
            Sparkle(tip, s * 0.26f, Color.Lerp(Color.white, col, 0.3f), 0.85f);
        }

        /// <summary>충격: 리벳 박힌 쇠망치 + 내리친 자리의 불꽃</summary>
        private void Hammer(Vector2 o, float s, float rot, Color col)
        {
            Vector2 d = Dir(62f + rot), side = new Vector2(-d.y, d.x);
            Vector2 grip = o - d * s * 0.95f, neck = o + d * s * 0.42f;
            Vector2 head = o + d * s * 0.5f;
            Vector2 face = head - side * s * 0.62f;   // 내리치는 면 (오른쪽 아래를 본다)

            // 내리친 자리: 둥근 빛 + 튀는 불꽃
            Glow(face - side * s * 0.12f, s * 0.6f, col, 0.35f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 r = Rot(-side, R(-70f, 70f));
                Vector2 a = face - side * s * 0.08f + r * s * R(0.12f, 0.22f);
                Stroke(new List<Vector2> { a, a + r * s * R(0.2f, 0.42f) }, s * 0.03f, s * 0.004f, Color.Lerp(col, Color.white, 0.4f), 0.85f, 0.1f, 1.2f, true);
            }

            Sdf handle = Capsule(grip, neck, s * 0.085f);
            Shadow(handle, Mid(grip, neck), s * 0.8f, s);
            Solid(handle, Mid(grip, neck), s * 0.8f, Wood, col * 0.4f, s * 0.07f, 0.35f);
            // 나뭇결
            Soft(Capsule(grip + side * s * 0.03f, neck + side * s * 0.03f, s * 0.006f), Mid(grip, neck), s, Ink, 0.3f, 0.8f, false);
            // 손잡이 감개 (황동 띠 셋)
            for (int i = 0; i < 3; i++)
            {
                Vector2 w = grip + d * s * (0.08f + i * 0.1f);
                Sdf band = Box(w, new Vector2(s * 0.035f, s * 0.1f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, s * 0.02f);
                Solid(band, w, s * 0.15f, Brass, col, s * 0.03f, 0.7f);
            }

            float headAng = Mathf.Atan2(side.y, side.x) * Mathf.Rad2Deg;
            Sdf headF = Box(head, new Vector2(s * 0.6f, s * 0.27f), headAng, s * 0.07f);
            Shadow(headF, head, s * 0.8f, s);
            Solid(headF, head, s * 0.8f, Iron, col, s * 0.1f, 0.75f);
            // 양쪽 면 (조금 넓은 띠) · 리벳
            foreach (float k in new[] { -1f, 1f })
            {
                Vector2 c = head + side * s * 0.54f * k;
                Solid(Box(c, new Vector2(s * 0.07f, s * 0.3f), headAng, s * 0.04f), c, s * 0.4f, Iron * 0.8f, col, s * 0.05f, 0.9f);
            }
            for (int i = -1; i <= 1; i++)
            {
                Vector2 r = head + side * s * i * 0.25f;
                Solid(Circle(r, s * 0.05f), r, s * 0.07f, Brass, col, s * 0.05f, 1f);
            }
        }

        /// <summary>가드: 법랑 방패 (황동 십자 띠 · 가운데 둥근 쇠) + 둘레의 보호막</summary>
        private void Shield(Vector2 o, float s, float rot, Color col)
        {
            Soft(Ring(o, s * 1.22f, s * 0.05f), o, s * 1.35f, col, 0.18f, s * 0.08f, true);
            Soft(Ring(o, s * 1.4f, s * 0.02f), o, s * 1.5f, col, 0.1f, s * 0.05f, true);

            Vector2[] shape =
            {
                new Vector2(-0.78f, 0.82f), new Vector2(0f, 0.97f), new Vector2(0.78f, 0.82f),
                new Vector2(0.74f, 0.08f), new Vector2(0.4f, -0.58f), new Vector2(0f, -0.97f),
                new Vector2(-0.4f, -0.58f), new Vector2(-0.74f, 0.08f),
            };
            Vector2[] outer = new Vector2[shape.Length], inner = new Vector2[shape.Length];
            for (int i = 0; i < shape.Length; i++)
            {
                outer[i] = L(o, s, rot, shape[i].x, shape[i].y);
                inner[i] = L(o, s * 0.8f, rot, shape[i].x, shape[i].y);
            }
            Sdf outerF = Poly(outer);
            Shadow(outerF, o, s * 1.1f, s);
            Solid(outerF, o, s * 1.1f, Color.Lerp(Steel, col, 0.25f), col, s * 0.08f, 0.9f);
            Solid(Poly(inner), o, s * 0.95f, col * 0.55f, col, s * 0.18f, 0.35f);

            // 십자 띠
            Vector2 up = Rot(Vector2.up, rot), right = Rot(Vector2.right, rot);
            Vector2 vc = o + up * s * 0.02f, hc = o + up * s * 0.22f;
            Solid(Box(vc, new Vector2(s * 0.09f, s * 0.76f), rot, s * 0.03f), vc, s * 0.85f, Brass, col, s * 0.05f, 0.85f);
            Solid(Box(hc, new Vector2(s * 0.62f, s * 0.08f), rot, s * 0.03f), hc, s * 0.7f, Brass, col, s * 0.05f, 0.85f);
            Vector2 boss = hc;
            Solid(Circle(boss, s * 0.18f), boss, s * 0.22f, Color.Lerp(Brass, Color.white, 0.15f), col, s * 0.15f, 1f);
            // 모서리 리벳
            foreach (Vector2 k in new[] { new Vector2(-0.62f, 0.7f), new Vector2(0.62f, 0.7f), new Vector2(0f, -0.78f) })
            {
                Vector2 r = o + right * k.x * s + up * k.y * s;
                Solid(Circle(r, s * 0.04f), r, s * 0.06f, Brass, col, s * 0.04f, 1f);
            }
        }

        /// <summary>회피: 휘도는 바람 세 줄기 + 흩어지는 잔상</summary>
        private void Wind(Vector2 o, float s, float rot, Color col)
        {
            for (int k = 0; k < 3; k++)
            {
                List<Vector2> spiral = new List<Vector2>();
                float phase = rot + k * 120f + R(-15f, 15f);
                for (int i = 0; i <= 28; i++)
                {
                    float t = i / 28f;
                    float ang = phase + t * 300f;
                    float r = s * (1.02f - t * 0.72f);
                    spiral.Add(o + new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad) * r * 1.15f, Mathf.Sin(ang * Mathf.Deg2Rad) * r * 0.85f));
                }
                // 넓고 옅은 몸 → 가운데 밝은 심
                Stroke(spiral, s * 0.02f, s * 0.13f, col, 0.05f, 0.42f, s * 0.06f, true);
                Stroke(spiral, s * 0.006f, s * 0.035f, Color.Lerp(col, Color.white, 0.55f), 0.1f, 0.8f, 1.2f, true);
            }
            Glow(o, s * 0.5f, Color.Lerp(col, Color.white, 0.4f), 0.35f);
            for (int i = 0; i < 9; i++)
            {
                Vector2 m = o + Rot(Vector2.right, R(0f, 360f)) * s * R(0.6f, 1.3f);
                Glow(m, s * R(0.05f, 0.12f), Color.Lerp(col, Color.white, 0.3f), R(0.3f, 0.7f));
            }
        }

        /// <summary>태엽총: 나무 개머리판 · 두 줄 총열 · 톱니 탄창. fire면 총구 불꽃, 아니면 거꾸로 쥐고 내리친다</summary>
        private void Rifle(Vector2 o, float s, float rot, Color col, bool fire)
        {
            Vector2 d = Dir(fire ? 16f + rot : 232f + rot), up = new Vector2(-d.y, d.x);
            if (up.y < 0f) up = -up;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Vector2 hub = o - d * s * 0.22f, muzzle = o + d * s * 1.18f;

            // 개머리판
            Vector2 heel = hub - d * s * 0.95f - up * s * 0.2f;
            Sdf stock = Poly(new[] { hub + up * s * 0.12f, hub - up * s * 0.14f, heel - up * s * 0.22f, heel + up * s * 0.2f });
            Shadow(stock, Mid(hub, heel), s * 0.8f, s);
            Solid(stock, Mid(hub, heel), s * 0.8f, Wood, col * 0.5f, s * 0.08f, 0.35f);
            Solid(Capsule(heel + up * s * 0.19f, heel - up * s * 0.21f, s * 0.045f), heel, s * 0.35f, Brass, col, s * 0.04f, 0.8f);

            // 총열
            Sdf lower = Capsule(hub - up * s * 0.06f, muzzle - d * s * 0.2f - up * s * 0.06f, s * 0.055f);
            Sdf upper = Capsule(hub + up * s * 0.08f, muzzle + up * s * 0.08f, s * 0.075f);
            Shadow(Union(lower, upper), Mid(hub, muzzle), s * 0.9f, s);
            Solid(lower, Mid(hub, muzzle), s * 0.9f, BlueSteel * 0.75f, col, s * 0.05f, 0.7f);
            Solid(upper, Mid(hub, muzzle), s * 0.9f, BlueSteel, col, s * 0.06f, 1f);
            foreach (float k in new[] { 0.55f, 1f })
            {
                Vector2 b = Vector2.Lerp(hub, muzzle, k * 0.92f);
                Solid(Box(b, new Vector2(s * 0.04f, s * 0.15f), ang, s * 0.02f), b, s * 0.22f, Brass, col, s * 0.03f, 0.8f);
            }
            Cylinder(hub + d * s * 0.08f, s * 0.42f, rot, col);

            if (fire)
            {
                Vector2 f = muzzle + d * s * 0.2f + up * s * 0.08f;
                Glow(f, s * 0.95f, new Color(1f, 0.6f, 0.25f), 0.55f);
                for (int i = 0; i < 7; i++)
                {
                    Vector2 r = Rot(d, R(-52f, 52f));
                    Stroke(new List<Vector2> { f, f + r * s * R(0.3f, 0.7f) }, s * 0.05f, s * 0.004f, new Color(1f, 0.82f, 0.45f), 0.9f, 0.05f, 1.4f, true);
                }
                Sparkle(f, s * 0.4f, new Color(1f, 0.95f, 0.8f), 0.95f);
            }
            else
            {
                Glow(heel - d * s * 0.12f, s * 0.6f, col, 0.35f);
                for (int i = 0; i < 6; i++)
                {
                    Vector2 r = Rot(-d, R(-70f, 70f)), a = heel + r * s * R(0.12f, 0.22f);
                    Stroke(new List<Vector2> { a, a + r * s * R(0.2f, 0.42f) }, s * 0.03f, s * 0.004f, Color.Lerp(col, Color.white, 0.4f), 0.85f, 0.1f, 1.2f, true);
                }
            }
        }

        /// <summary>여섯 발 톱니 탄창 (앞에서 본 모습)</summary>
        private void Cylinder(Vector2 o, float s, float rot, Color col)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 t = o + Dir(rot + 30f + i * 60f) * s * 0.88f;
                Solid(Box(t, new Vector2(s * 0.14f, s * 0.13f), rot + 30f + i * 60f, s * 0.04f), t, s * 0.25f, Brass * 0.8f, col, s * 0.05f, 0.8f);
            }
            Sdf body = Circle(o, s * 0.82f);
            Shadow(body, o, s, s);
            Solid(body, o, s * 0.9f, Brass, col, s * 0.16f, 0.9f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 c = o + Dir(rot + i * 60f + 90f) * s * 0.5f;
                Solid(Circle(c, s * 0.19f), c, s * 0.24f, Ink * 1.6f, col * 0.4f, s * 0.04f, 0.2f);
                Solid(Circle(c, s * 0.145f), c, s * 0.2f, new Color(0.95f, 0.78f, 0.45f), col, s * 0.05f, 1f);
                Solid(Circle(c, s * 0.055f), c, s * 0.08f, new Color(0.62f, 0.32f, 0.2f), col, s * 0.03f, 0.6f);
            }
            Solid(Circle(o, s * 0.15f), o, s * 0.2f, BlueSteel, col, s * 0.08f, 1f);
        }

        /// <summary>일곱 방울: 놋방울 송이 · 자루 · 늘어진 오색 천 · 퍼지는 소리</summary>
        private void Bells(Vector2 o, float s, float rot, Color col)
        {
            Vector2 d = Dir(62f + rot), side = new Vector2(-d.y, d.x), hub = o + d * s * 0.3f, foot = o - d * s * 0.78f;
            for (int i = 0; i < 3; i++) Soft(Ring(hub, s * (0.92f + i * 0.24f), s * 0.018f), hub, s * 1.6f, col, 0.32f - i * 0.09f, s * 0.04f, true);

            Color[] silk = { new Color(0.8f, 0.2f, 0.22f), new Color(0.93f, 0.74f, 0.28f), new Color(0.2f, 0.52f, 0.5f), new Color(0.95f, 0.92f, 0.85f), new Color(0.24f, 0.32f, 0.6f) };
            for (int i = 0; i < silk.Length; i++)
            {
                List<Vector2> r = new List<Vector2>();
                float lean = (i - 2) * 0.2f;
                for (int k = 0; k <= 10; k++)
                {
                    float t = k / 10f;
                    r.Add(foot + new Vector2((lean * t + Mathf.Sin(t * 5f + i) * 0.07f * t) * s - t * s * 0.15f, -t * s * (0.62f + (i % 2) * 0.12f)));
                }
                Stroke(r, s * 0.055f, s * 0.035f, silk[i], 0.95f, 0.85f, 1f, false);
            }
            Sdf stick = Capsule(foot, hub, s * 0.065f);
            Shadow(stick, o, s, s);
            Solid(stick, o, s, Brass * 0.75f, col, s * 0.05f, 0.7f);
            Solid(Circle(foot, s * 0.1f), foot, s * 0.15f, Brass, col, s * 0.07f, 0.9f);
            for (int i = 0; i < 7; i++)
            {
                Vector2 c = i == 6 ? hub : hub + Rot(d, i * 60f + 30f) * s * 0.4f;
                Sdf bell = Circle(c, s * 0.225f);
                Shadow(bell, c, s * 0.3f, s);
                Solid(bell, c, s * 0.3f, Brass, col, s * 0.2f, 1f);
                Soft(Capsule(c - side * s * 0.09f - Vector2.up * s * 0.09f, c + side * s * 0.02f - Vector2.up * s * 0.11f, s * 0.02f), c, s * 0.2f, Ink, 0.85f, 0.8f, false);
            }
            Sparkle(hub + d * s * 0.42f, s * 0.24f, Color.Lerp(Color.white, col, 0.3f), 0.8f);
        }

        /// <summary>부적: 누런 종이에 붉은 글씨, 아래 끝이 타들어 간다</summary>
        private void Talisman(Vector2 o, float s, float tilt, Color col)
        {
            Color paper = new Color(0.93f, 0.78f, 0.4f), seal = new Color(0.72f, 0.1f, 0.13f);
            Sdf sheet = Box(o, new Vector2(s * 0.42f, s * 0.88f), tilt, s * 0.03f);
            Glow(L(o, s, tilt, 0f, -0.9f), s * 0.75f, col, 0.5f);
            Shadow(sheet, o, s * 1.1f, s);
            Solid(sheet, o, s * 1.1f, paper, col, s * 0.05f, 0.2f);
            void Ink1(float x0, float y0, float x1, float y1, float w)
            {
                Vector2 a = L(o, s, tilt, x0, y0), b = L(o, s, tilt, x1, y1);
                Soft(Capsule(a, b, s * w), Mid(a, b), (a - b).magnitude * 0.5f + s * 0.1f, seal, 0.9f, 1f, false);
            }
            Ink1(-0.26f, 0.68f, 0.26f, 0.68f, 0.03f);
            Ink1(0f, 0.68f, 0f, -0.52f, 0.032f);
            Ink1(-0.24f, 0.42f, 0.24f, 0.42f, 0.026f);
            Ink1(-0.24f, 0.42f, -0.24f, 0.12f, 0.022f);
            Ink1(0.24f, 0.42f, 0.24f, 0.12f, 0.022f);
            Ink1(-0.24f, 0.12f, 0.24f, 0.12f, 0.026f);
            Ink1(-0.27f, -0.12f, 0.27f, -0.12f, 0.028f);
            Ink1(0f, -0.14f, -0.26f, -0.5f, 0.024f);
            Ink1(0f, -0.14f, 0.26f, -0.5f, 0.024f);
            // 타들어 가는 아래 끝
            Vector2 e0 = L(o, s, tilt, -0.42f, -0.86f), e1 = L(o, s, tilt, 0.42f, -0.86f);
            Soft(Capsule(e0, e1, s * 0.05f), Mid(e0, e1), s * 0.6f, Ink, 0.75f, s * 0.05f, false);
            for (int i = 0; i < 5; i++)
            {
                Vector2 p = Vector2.Lerp(e0, e1, (i + 0.5f) / 5f);
                Stroke(new List<Vector2> { p, p + new Vector2(R(-0.08f, 0.08f), R(0.2f, 0.42f)) * s }, s * 0.06f, s * 0.006f, Color.Lerp(col, Color.white, 0.35f), 0.8f, 0.05f, 1.4f, true);
            }
        }

        // ── 효과의 빛 ──

        private enum MoteKind { Fleck, Spark, Ring, Bolt, Ember }

        private void EffectMotes(List<DiceData> dice)
        {
            HashSet<DiceEffectType> seen = new HashSet<DiceEffectType>();
            foreach (DiceData d in dice)
                if (d.effects != null)
                    foreach (DiceEffect fx in d.effects) if (fx != null) seen.Add(fx.effect);

            foreach (DiceEffectType t in seen)
            {
                Color c; MoteKind kind;
                Look(t, out c, out kind);
                int count = kind == MoteKind.Ring || kind == MoteKind.Bolt ? 2 : 6;
                for (int i = 0; i < count; i++)
                {
                    Vector2 p = new Vector2(R(W * 0.06f, W * 0.94f), R(H * 0.12f, H * 0.88f));
                    float sz = R(H * 0.03f, H * 0.06f);
                    switch (kind)
                    {
                        case MoteKind.Fleck:
                            Soft(Circle(p, sz * 0.45f), p, sz, c, R(0.5f, 0.8f), sz * 0.25f, false);
                            break;
                        case MoteKind.Spark:
                            Sparkle(p, sz * 1.6f, c, R(0.55f, 0.9f));
                            break;
                        case MoteKind.Ring:
                            Soft(Ring(p, sz * 1.8f, 1.2f), p, sz * 2.2f, c, 0.45f, 1.2f, true);
                            Soft(Ring(p, sz * 2.8f, 0.8f), p, sz * 3.2f, c, 0.25f, 1.2f, true);
                            break;
                        case MoteKind.Bolt:
                            List<Vector2> zig = new List<Vector2> { p };
                            Vector2 q = p;
                            for (int z = 0; z < 4; z++) { q += new Vector2(z % 2 == 0 ? sz * 0.7f : -sz * 0.45f, -sz * 0.7f); zig.Add(q); }
                            Stroke(zig, sz * 0.12f, sz * 0.05f, c, 0.9f, 0.6f, 1f, true);
                            Glow(p, sz * 1.5f, c, 0.25f);
                            break;
                        default:   // 불티: 위로 떠오르는 점과 짧은 꼬리
                            Stroke(new List<Vector2> { p, p - new Vector2(R(-2f, 2f), sz * 1.2f) }, sz * 0.18f, sz * 0.02f, c, 0.85f, 0f, 1f, true);
                            Glow(p, sz * 0.7f, c, 0.6f);
                            break;
                    }
                }
            }
        }

        private static void Look(DiceEffectType t, out Color c, out MoteKind kind)
        {
            switch (t)
            {
                case DiceEffectType.Rust:
                case DiceEffectType.Corrode:        c = new Color(0.85f, 0.42f, 0.15f); kind = MoteKind.Fleck; return;
                case DiceEffectType.Heal:           c = new Color(0.45f, 0.95f, 0.5f); kind = MoteKind.Spark; return;
                case DiceEffectType.Lifesteal:      c = new Color(1f, 0.3f, 0.32f); kind = MoteKind.Spark; return;
                case DiceEffectType.RecoverKi:
                case DiceEffectType.MaxKi:
                case DiceEffectType.Tension:        c = new Color(0.5f, 0.85f, 1f); kind = MoteKind.Spark; return;
                case DiceEffectType.DrawCard:       c = new Color(0.86f, 0.9f, 1f); kind = MoteKind.Spark; return;
                case DiceEffectType.Endurance:
                case DiceEffectType.Plating:        c = new Color(0.7f, 0.85f, 1f); kind = MoteKind.Spark; return;
                case DiceEffectType.Feeble:
                case DiceEffectType.Fragile:        c = new Color(0.8f, 0.55f, 1f); kind = MoteKind.Fleck; return;
                case DiceEffectType.Paralysis:      c = new Color(1f, 0.9f, 0.35f); kind = MoteKind.Bolt; return;
                case DiceEffectType.DestroyNextDie: c = new Color(1f, 0.38f, 0.38f); kind = MoteKind.Spark; return;
                case DiceEffectType.Overwind:
                case DiceEffectType.Burn:           c = new Color(1f, 0.45f, 0.2f); kind = MoteKind.Ember; return;
                case DiceEffectType.Shot:
                case DiceEffectType.Empty:
                case DiceEffectType.Reload:
                case DiceEffectType.Barrage:        c = new Color(1f, 0.66f, 0.34f); kind = MoteKind.Ember; return;
                case DiceEffectType.Curse:
                case DiceEffectType.CurseAll:
                case DiceEffectType.Grudge:
                case DiceEffectType.Ring:
                case DiceEffectType.Trance:
                case DiceEffectType.Exorcise:       c = new Color(0.97f, 0.45f, 0.64f); kind = MoteKind.Ember; return;
                case DiceEffectType.Resonance:      c = new Color(1f, 0.82f, 0.35f); kind = MoteKind.Ring; return;
                case DiceEffectType.Strength:
                case DiceEffectType.PowerNextDie:
                case DiceEffectType.OnTheHour:
                case DiceEffectType.Execute:
                case DiceEffectType.LastStand:
                case DiceEffectType.Combo:
                case DiceEffectType.Unopposed:      c = new Color(1f, 0.72f, 0.32f); kind = MoteKind.Spark; return;
                default:                            c = new Color(1f, 0.68f, 0.76f); kind = MoteKind.Spark; return;
            }
        }

        // ── 마무리: 가장자리 어둡게 · 등급 색 테 · 붓 질감 ──

        private void Finish(Color rarity)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    Color c = px[i];
                    float u = (x + 0.5f) / W - 0.5f, v = (y + 0.5f) / H - 0.5f;
                    float vig = 1f - 0.62f * Mathf.Clamp01(u * u * 1.4f + v * v * 2.2f);
                    float grain = 1f + (Noise(x * 0.9f, y * 0.9f) - 0.5f) * 0.07f + (Fbm(x * 0.05f, y * 0.05f) - 0.5f) * 0.08f;
                    c = c * vig * grain;
                    float edge = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y));
                    float rim = Mathf.Clamp01(1f - edge / 7f);
                    c = Color.Lerp(c, rarity * 0.75f, rim * rim * 0.45f);
                    if (edge < 1f) c = Color.Lerp(c, Ink, 0.5f);
                    c.a = 1f;
                    px[i] = c;
                }
        }

        // ─────────────────────────── 칠하기 ───────────────────────────

        private static void Bounds(Vector2 c, float reach, out int x0, out int x1, out int y0, out int y1)
        {
            x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - reach));
            x1 = Mathf.Min(W - 1, Mathf.CeilToInt(c.x + reach));
            y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - reach));
            y1 = Mathf.Min(H - 1, Mathf.CeilToInt(c.y + reach));
        }

        private void Blend(int i, Color c, float a)
        {
            if (a <= 0f) return;
            if (a > 1f) a = 1f;
            Color d = px[i];
            px[i] = new Color(d.r + (c.r - d.r) * a, d.g + (c.g - d.g) * a, d.b + (c.b - d.b) * a, 1f);
        }

        private void Add(int i, Color c, float a)
        {
            if (a <= 0f) return;
            Color d = px[i];
            px[i] = new Color(Mathf.Min(1f, d.r + c.r * a), Mathf.Min(1f, d.g + c.g * a), Mathf.Min(1f, d.b + c.b * a), 1f);
        }

        /// <summary>
        /// 덩어리 칠하기: 가장자리(bevel 폭)는 바깥을 향해 기울어진 면으로 보고 왼쪽 위 빛으로 밝히거나 어둡게,
        /// 빛 반대쪽 가장자리에는 rim 색(주사위 색)을 얹고, 반짝임(shine)을 더한다. 검은 윤곽선은 없다.
        /// </summary>
        private void Solid(Sdf f, Vector2 c, float reach, Color baseCol, Color rim, float bevel, float shine, float alpha = 1f)
        {
            Bounds(c, reach, out int x0, out int x1, out int y0, out int y1);
            bevel = Mathf.Max(bevel, 1f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = f(p);
                    if (d > 1f) continue;
                    float cov = Mathf.Clamp01(0.5f - d);
                    Vector2 n = new Vector2(f(p + new Vector2(0.75f, 0f)) - f(p - new Vector2(0.75f, 0f)), f(p + new Vector2(0f, 0.75f)) - f(p - new Vector2(0f, 0.75f)));
                    float nl = n.magnitude;
                    n = nl > 1e-5f ? n / nl : Vector2.zero;
                    float t = Mathf.Clamp01(-d / bevel);
                    float e = 1f - t * t * (3f - 2f * t);
                    Vector3 N = new Vector3(n.x * e, n.y * e, 0.3f + (1f - e)).normalized;
                    float diff = Mathf.Max(0f, Vector3.Dot(N, Light));
                    float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(N, Half)), 22f) * shine;
                    float back = Mathf.Max(0f, -Vector2.Dot(n, Light2)) * e * e;
                    float grain = 1f + (Noise(p.x * 0.4f + seed % 97, p.y * 0.4f) - 0.5f) * 0.1f;
                    Color col = baseCol * ((0.28f + 0.88f * diff) * grain) + rim * (back * 0.75f) + Color.white * spec;
                    Blend(y * W + x, col, cov * alpha);
                }
        }

        /// <summary>부드러운 칠: 안쪽 깊이 blur 넘으면 alpha, 바깥 blur까지 서서히 사라진다 (빛 · 그림자 · 반투명)</summary>
        private void Soft(Sdf f, Vector2 c, float reach, Color col, float alpha, float blur, bool additive)
        {
            Bounds(c, reach + blur, out int x0, out int x1, out int y0, out int y1);
            blur = Mathf.Max(blur, 0.5f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = f(new Vector2(x + 0.5f, y + 0.5f));
                    if (d >= blur) continue;
                    float t = Mathf.Clamp01((d + blur) / (2f * blur));
                    float a = alpha * (1f - t * t * (3f - 2f * t));
                    if (additive) Add(y * W + x, col, a); else Blend(y * W + x, col, a);
                }
        }

        /// <summary>둥근 빛 (가운데가 가장 밝고 바깥으로 제곱으로 사라진다, 더하기)</summary>
        private void Glow(Vector2 c, float radius, Color col, float strength)
        {
            Bounds(c, radius, out int x0, out int x1, out int y0, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = new Vector2(x + 0.5f - c.x, y + 0.5f - c.y).magnitude / radius;
                    if (d >= 1f) continue;
                    float k = 1f - d;
                    Add(y * W + x, col, strength * k * k);
                }
        }

        /// <summary>네 갈래 반짝임 (가는 십자 + 둥근 빛)</summary>
        private void Sparkle(Vector2 c, float size, Color col, float strength)
        {
            Glow(c, size * 0.45f, col, strength * 0.8f);
            Stroke(new List<Vector2> { c - new Vector2(size, 0f), c, c + new Vector2(size, 0f) }, size * 0.012f, size * 0.07f, col, 0f, strength, 1f, true, true);
            Stroke(new List<Vector2> { c - new Vector2(0f, size * 0.7f), c, c + new Vector2(0f, size * 0.7f) }, size * 0.012f, size * 0.06f, col, 0f, strength, 1f, true, true);
        }

        /// <summary>
        /// 붓 한 획: 점들을 잇는 선, 처음→끝으로 굵기(r0→r1)와 진하기(a0→a1)가 바뀐다.
        /// mirror면 가운데가 가장 굵고 진하고 양 끝으로 줄어든다 (반짝임의 빛살).
        /// </summary>
        private void Stroke(List<Vector2> pts, float r0, float r1, Color col, float a0, float a1, float blur, bool additive, bool mirror = false)
        {
            if (pts.Count < 2) return;
            float total = 0f;
            float[] acc = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) { total += (pts[i] - pts[i - 1]).magnitude; acc[i] = total; }
            if (total <= 0f) return;
            float maxR = Mathf.Max(r0, r1) + blur + 1f;
            Vector2 lo = pts[0], hi = pts[0];
            foreach (Vector2 p in pts) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
            int x0 = Mathf.Max(0, Mathf.FloorToInt(lo.x - maxR)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(hi.x + maxR));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(lo.y - maxR)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(hi.y + maxR));
            blur = Mathf.Max(blur, 0.5f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float best = float.MaxValue, bestU = 0f;
                    for (int i = 1; i < pts.Count; i++)
                    {
                        Vector2 a = pts[i - 1], ba = pts[i] - a;
                        float len2 = Vector2.Dot(ba, ba);
                        float h = len2 > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ba) / len2) : 0f;
                        float u = (acc[i - 1] + h * (acc[i] - acc[i - 1])) / total;
                        if (mirror) u = 1f - Mathf.Abs(u * 2f - 1f);
                        float d = (p - a - ba * h).magnitude - Mathf.Lerp(r0, r1, u);
                        if (d < best) { best = d; bestU = u; }
                    }
                    if (best >= blur) continue;
                    float t = Mathf.Clamp01((best + blur) / (2f * blur));
                    float al = Mathf.Lerp(a0, a1, bestU) * (1f - t * t * (3f - 2f * t));
                    if (additive) Add(y * W + x, col, al); else Blend(y * W + x, col, al);
                }
        }

        /// <summary>물건 아래 오른쪽으로 번지는 그림자</summary>
        private void Shadow(Sdf f, Vector2 c, float reach, float s)
        {
            Vector2 off = new Vector2(s * 0.07f, -s * 0.1f);
            Soft(p => f(p - off), c + off, reach, Ink * 0.4f, 0.55f, s * 0.08f, false);
        }

        // ── 잡음 (붓결 · 종이 질감) ──

        private float Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        private float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx);
            float b = Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private float Fbm(float x, float y)
        {
            return Noise(x, y) * 0.55f + Noise(x * 2.1f + 17f, y * 2.1f + 5f) * 0.3f + Noise(x * 4.3f + 41f, y * 4.3f + 29f) * 0.15f;
        }
    }

    // ─────────────────────────── 도형 (거리 함수) ───────────────────────────

    private static Vector2 Dir(float deg) { return new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)); }
    private static Vector2 Mid(Vector2 a, Vector2 b) { return (a + b) * 0.5f; }

    private static Vector2 Rot(Vector2 v, float deg)
    {
        float cs = Mathf.Cos(deg * Mathf.Deg2Rad), sn = Mathf.Sin(deg * Mathf.Deg2Rad);
        return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
    }

    /// <summary>물건 안의 좌표 (가운데 o, 크기 s, 기울기 rot)를 도화지 좌표로</summary>
    private static Vector2 L(Vector2 o, float s, float rot, float x, float y) { return o + Rot(new Vector2(x, y) * s, rot); }

    private static Vector2 Bez(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float u = 1f - t;
        return a * (u * u) + b * (2f * u * t) + c * (t * t);
    }

    private static Vector2 Tangent(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        return ((b - a) * (2f * (1f - t)) + (c - b) * (2f * t)).normalized;
    }

    /// <summary>곡선의 왼쪽 수직 방향</summary>
    private static Vector2 Normal(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        Vector2 d = Tangent(a, b, c, t);
        return new Vector2(-d.y, d.x);
    }

    private static Sdf Circle(Vector2 c, float r) { return p => (p - c).magnitude - r; }

    private static Sdf Ring(Vector2 c, float r, float halfThick) { return p => Mathf.Abs((p - c).magnitude - r) - halfThick; }

    private static Sdf Capsule(Vector2 a, Vector2 b, float r)
    {
        Vector2 ba = b - a;
        float len2 = Mathf.Max(Vector2.Dot(ba, ba), 1e-5f);
        return p =>
        {
            Vector2 pa = p - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / len2);
            return (pa - ba * h).magnitude - r;
        };
    }

    /// <summary>둥근 모서리 상자 (가운데 c, 반 크기 half, 기울기 deg, 모서리 round)</summary>
    private static Sdf Box(Vector2 c, Vector2 half, float deg, float round)
    {
        float cs = Mathf.Cos(-deg * Mathf.Deg2Rad), sn = Mathf.Sin(-deg * Mathf.Deg2Rad);
        return p =>
        {
            Vector2 q = p - c;
            q = new Vector2(q.x * cs - q.y * sn, q.x * sn + q.y * cs);
            float dx = Mathf.Abs(q.x) - half.x + round, dy = Mathf.Abs(q.y) - half.y + round;
            return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f) - round;
        };
    }

    /// <summary>다각형 (점들은 둘레를 따라 순서대로)</summary>
    private static Sdf Poly(Vector2[] v)
    {
        Vector2[] pts = (Vector2[])v.Clone();
        return p =>
        {
            float d = Vector2.Dot(p - pts[0], p - pts[0]);
            float sign = 1f;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i, i++)
            {
                Vector2 e = pts[j] - pts[i], w = p - pts[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(Vector2.Dot(e, e), 1e-6f));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= pts[i].y, c2 = p.y < pts[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) sign = -sign;
            }
            return sign * Mathf.Sqrt(d);
        };
    }

    /// <summary>톱니바퀴 (가운데 구멍 포함). 거리는 근사값이라 부드러운 칠에만 쓴다</summary>
    private static Sdf Gear(Vector2 c, float r, int teeth, float spin)
    {
        return p =>
        {
            Vector2 q = p - c;
            float ang = Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg + spin;
            float wave = Mathf.Clamp(Mathf.Cos(ang * teeth * Mathf.Deg2Rad) * 2.5f, -1f, 1f);
            float outer = q.magnitude - (r + wave * r * 0.07f);
            float hole = r * 0.45f - q.magnitude;
            return Mathf.Max(outer, hole);
        };
    }

    private static Sdf Union(Sdf a, Sdf b) { return p => Mathf.Min(a(p), b(p)); }
    private static Sdf Sub(Sdf a, Sdf b) { return p => Mathf.Max(a(p), -b(p)); }
}
