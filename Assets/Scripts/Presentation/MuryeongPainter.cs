using UnityEngine;
using static SpritePainter;
using Pose = SpritePainter.Pose;

/// <summary>
/// 무령(巫鈴) — 물에 잠긴 마을의 굿판을 지키던 무당. 방울 소리로 저주를 부른다.
///   세모로 접은 흰 고깔(종이꽃) · 상아빛 치마저고리에 진홍 쾌자 · 다섯 빛깔 색동 소매 · 붉은 댕기를 맨 긴 머리,
///   오른손에는 일곱 방울(오색 천이 늘어진다), 왼손에는 펼친 부채.
///   절단 = 부채로 가르기 · 천공 = 부적 날리기 · 충격 = 방울을 내리쳐 울리기.
/// 저주의 빛은 장밋빛 도깨비불. 그리는 방식은 SpritePainter.Hero와 같다.
/// </summary>
public static class MuryeongPainter
{
    private static readonly Color Robe = new Color(0.87f, 0.82f, 0.72f);          // 상아빛 무명
    private static readonly Color RobeLit = new Color(0.97f, 0.94f, 0.86f);
    private static readonly Color RobeDark = new Color(0.6f, 0.54f, 0.53f);
    private static readonly Color Vest = new Color(0.62f, 0.12f, 0.19f);          // 진홍 쾌자
    private static readonly Color VestLit = new Color(0.8f, 0.23f, 0.25f);
    private static readonly Color VestDark = new Color(0.34f, 0.06f, 0.15f);
    private static readonly Color Sash = new Color(0.16f, 0.2f, 0.36f);           // 남색 허리띠
    private static readonly Color Skin = new Color(0.97f, 0.86f, 0.78f);
    private static readonly Color SkinDark = new Color(0.82f, 0.64f, 0.6f);
    private static readonly Color Hair = new Color(0.12f, 0.1f, 0.14f);
    private static readonly Color HairLit = new Color(0.34f, 0.27f, 0.36f);
    private static readonly Color Rouge = new Color(0.86f, 0.2f, 0.24f);
    private static readonly Color Paper = new Color(0.95f, 0.8f, 0.38f);          // 부적의 누런 종이
    private static readonly Color Seal = new Color(0.72f, 0.12f, 0.14f);
    private static readonly Color[] Stripes =
    {
        new Color(0.8f, 0.2f, 0.22f), new Color(0.93f, 0.74f, 0.28f), new Color(0.22f, 0.52f, 0.5f), new Color(0.95f, 0.92f, 0.85f), new Color(0.24f, 0.32f, 0.58f),
    };

    internal static readonly Color FlameDeep = new Color(0.72f, 0.16f, 0.4f, 0.92f);
    internal static readonly Color Flame = new Color(0.96f, 0.45f, 0.62f, 0.95f);
    internal static readonly Color FlameCore = new Color(1f, 0.92f, 0.9f, 1f);

    private struct Form
    {
        public float cx, lean, crouch, arm, fore, bell, back, backFore, fan, headX, headY, swing;
        public bool fanFront;   // 부채 든 팔이 몸 앞으로 나온다
    }

    private const float NoFan = 999f;   // 빈손으로 부적을 던진다

    private static Form FormOf(Pose pose)
    {
        switch (pose)
        {
            case Pose.Slash:  return new Form { cx = 40, lean = 5, crouch = 2, arm = -120, fore = -150, bell = -120, back = 8, backFore = -8, fan = -14, headX = 1, swing = -9, fanFront = true };
            case Pose.Thrust: return new Form { cx = 38, lean = 6, crouch = 2, arm = -135, fore = -100, bell = -70, back = 6, backFore = 4, fan = NoFan, headX = 2, headY = -1, swing = -10, fanFront = true };
            case Pose.Blunt:  return new Form { cx = 40, lean = 2, crouch = 0, arm = 58, fore = 74, bell = 72, back = -150, backFore = -170, fan = 190, headY = 1, swing = -3 };
            case Pose.Guard:  return new Form { cx = 42, lean = -3, crouch = 5, arm = -125, fore = -80, bell = -80, back = -26, backFore = 12, fan = 40, headX = -1, headY = -1, swing = 3, fanFront = true };
            case Pose.Evade:  return new Form { cx = 46, lean = -8, crouch = 4, arm = 38, fore = 62, bell = 40, back = 160, backFore = 140, fan = 120, headX = -2, swing = 12 };
            case Pose.Hit:    return new Form { cx = 44, lean = -8, crouch = 2, arm = 30, fore = -20, bell = -60, back = 165, backFore = 200, fan = 210, headX = -3, headY = 1, swing = 9 };
            default:          return new Form { cx = 42, lean = 0, crouch = 0, arm = -52, fore = 12, bell = 66, back = -118, backFore = -80, fan = -116, swing = 0 };
        }
    }

    public static PixelCanvas Draw(Pose pose)
    {
        PixelCanvas c = new PixelCanvas(W, H);
        Form s = FormOf(pose);

        const float ground = 2f;
        float cx = s.cx;
        float hipY = ground + 26f - s.crouch, hipX = cx + s.lean * 0.35f;
        float shY = hipY + 25f, shX = cx + s.lean;
        Vector2 head = new Vector2(shX + 2f + s.headX, shY + 13f + s.headY);

        // 등 뒤로 늘어진 땋은 머리 + 붉은 댕기
        Braid(c, new Vector2(shX - 8f, shY + 6f), s.swing);

        // 뒷팔 (왼손의 부채) — 앞으로 나오는 자세면 맨 나중에
        if (!s.fanFront) FanArm(c, new Vector2(shX - 6f, shY - 4f), s, true);

        // 치마: 허리에서 발끝까지 종 모양으로 퍼진다. 흔들리는 쪽으로 자락이 쏠린다
        float w = s.swing;
        Vector2[] skirt =
        {
            new Vector2(hipX - 7f, hipY + 8f), new Vector2(hipX + 7f, hipY + 8f), new Vector2(hipX + 13f, hipY - 6f),
            new Vector2(cx + 18f + w * 0.4f, ground + 4f), new Vector2(cx + 11f + w * 0.5f, ground + 2f), new Vector2(cx + 3f + w * 0.6f, ground + 4f),
            new Vector2(cx - 5f + w * 0.7f, ground + 2f), new Vector2(cx - 12f + w * 0.8f, ground + 4f), new Vector2(cx - 19f + w, ground + 3f), new Vector2(hipX - 13f, hipY - 6f),
        };
        // 버선코 (치마 밑으로 살짝)
        c.Ellipse(cx + 12f, ground + 1.5f, 6f, 2.8f, RobeLit);
        c.Ellipse(cx - 7f, ground + 1.5f, 5.5f, 2.6f, RobeDark);
        c.Polygon(skirt, Robe);
        c.Clip = true;
        c.Polygon(new[] { new Vector2(hipX - 8f, hipY + 8f), new Vector2(hipX - 3f, hipY + 8f), new Vector2(cx - 9f + w, ground), new Vector2(cx - 22f + w, ground), new Vector2(hipX - 14f, hipY - 6f) }, RobeDark);
        for (int i = 0; i < 4; i++)                                                           // 치마 주름
        {
            float t = i / 3f;
            c.Line(Mathf.Lerp(hipX - 2f, hipX + 6f, t), hipY + 6f, Mathf.Lerp(cx - 4f, cx + 14f, t) + w * 0.6f, ground + 2f, 1.4f, i % 2 == 0 ? RobeDark : RobeLit);
        }
        c.Clip = false;

        // 쾌자: 소매 없는 진홍 겉옷. 앞이 갈라져 두 자락이 치마 위로 늘어진다
        c.Polygon(new[]
        {
            new Vector2(shX - 10f, shY), new Vector2(shX + 9f, shY), new Vector2(hipX + 8f, hipY + 8f), new Vector2(hipX + 12f, hipY - 7f),
            new Vector2(cx + 13f + w * 0.6f, ground + 9f), new Vector2(cx + 6f + w * 0.6f, ground + 11f), new Vector2(hipX + 3f, hipY + 6f),
            new Vector2(cx - 3f + w * 0.7f, ground + 10f), new Vector2(cx - 15f + w * 0.9f, ground + 8f), new Vector2(hipX - 12f, hipY - 7f), new Vector2(hipX - 8f, hipY + 8f),
        }, Vest);
        c.Clip = true;
        c.Polygon(new[] { new Vector2(shX - 11f, shY + 1f), new Vector2(shX - 5f, shY + 1f), new Vector2(hipX - 4f, hipY + 6f), new Vector2(cx - 9f + w * 0.8f, ground + 6f), new Vector2(cx - 18f + w, ground + 6f), new Vector2(hipX - 13f, hipY - 7f) }, VestDark);
        c.Line(shX + 8f, shY - 1f, hipX + 7f, hipY + 8f, 2f, VestLit);
        c.Line(hipX + 9f, hipY + 2f, cx + 11f + w * 0.6f, ground + 10f, 2.2f, VestLit);
        // 동정 (흰 깃이 V로 모인다)
        c.Line(shX - 3f, shY + 1f, shX + 4f, shY - 9f, 2.4f, RobeLit);
        c.Line(shX + 8f, shY + 1f, shX + 4f, shY - 9f, 2.4f, RobeLit);
        c.Clip = false;

        // 남색 허리띠 + 앞으로 늘어진 오색 천
        c.Rect(R(hipX - 9f), R(hipY + 5f), R(hipX + 9f), R(hipY + 9f), Sash);
        c.Rect(R(hipX - 9f), R(hipY + 8f), R(hipX + 9f), R(hipY + 8f), new Color(0.32f, 0.4f, 0.6f));
        for (int i = 0; i < 3; i++)
        {
            float x = hipX + 1f + i * 3f;
            c.Line(x, hipY + 5f, x + 1f + w * 0.35f + i, hipY - 9f - i * 2f, 2.4f, Stripes[i]);
        }
        c.Ellipse(hipX + 4f, hipY + 7f, 2.4f, 2.4f, Brass);                                 // 작은 놋거울

        Head(c, head, pose, s.swing);

        // 앞팔 (오른손의 방울)
        Vector2 shoulder = new Vector2(shX + 5f, shY - 4f);
        Vector2 hand = Sleeve(c, shoulder, s.arm, s.fore, 1f);
        Bells(c, hand, s.bell, s.swing);
        c.Ellipse(hand.x, hand.y, 2.8f, 2.8f, Skin);

        Vector2 fanHand = hand;
        if (s.fanFront) fanHand = FanArm(c, new Vector2(shX + 1f, shY - 4f), s, false);

        Finish(c);
        Curse(c, pose, hand, Dir(s.bell), fanHand);
        return c;
    }

    /// <summary>색동 소매: 어깨에서 손목으로 갈수록 넓어지고, 다섯 빛깔 띠가 가로지른다. 손 자리를 돌려준다</summary>
    private static Vector2 Sleeve(PixelCanvas c, Vector2 shoulder, float arm, float fore, float light)
    {
        Vector2 elbow = c.Ray(shoulder, arm, 9f, 6.5f, Mul(Robe, light));
        Vector2 d = Dir(fore), n = new Vector2(-d.y, d.x);
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = elbow + d * (i * 2f - 0.5f), b = elbow + d * (i * 2f + 2f);
            float wa = 3.2f + i * 0.7f, wb = 3.9f + i * 0.7f;
            float up = n.y >= 0f ? 1f : 1.7f, down = n.y >= 0f ? 1.7f : 1f;   // 배래는 아래로 처진다
            c.Polygon(new[] { a + n * wa * up, b + n * wb * up, b - n * wb * down, a - n * wa * down }, Mul(Stripes[i], light));
        }
        c.Ellipse(shoulder.x, shoulder.y, 3.8f, 3.8f, Mul(RobeLit, light));
        return elbow + d * 11f;
    }

    /// <summary>부채 든 왼팔. fan = 부채가 펼쳐진 방향</summary>
    private static Vector2 FanArm(PixelCanvas c, Vector2 shoulder, Form s, bool behind)
    {
        float k = behind ? 0.76f : 1f;
        Vector2 hand = shoulder + Dir(s.back) * 9f + Dir(s.backFore) * 11f;
        if (s.fan < NoFan) Fan(c, hand, s.fan, k);
        Sleeve(c, shoulder, s.back, s.backFore, k);
        c.Ellipse(hand.x, hand.y, 2.7f, 2.7f, Mul(Skin, k));
        return hand;
    }

    private static void Fan(PixelCanvas c, Vector2 pivot, float angle, float k)
    {
        const float r = 19f, half = 58f;
        Vector2[] leaf = new Vector2[12];
        leaf[0] = pivot;
        for (int i = 0; i < 11; i++) leaf[i + 1] = pivot + Dir(angle - half + i * half * 0.2f) * (i % 2 == 0 ? r : r - 1.2f);
        c.Polygon(leaf, Mul(RobeLit, k));
        for (int i = 1; i < 11; i += 2)                                                       // 살
        {
            Vector2 t = pivot + Dir(angle - half + i * half * 0.2f) * (r - 2f);
            c.Line(pivot.x, pivot.y, t.x, t.y, 1f, Mul(RobeDark, k));
        }
        // 부채에 그린 붉은 해와 먹빛 띠
        Vector2 sun = pivot + Dir(angle) * 11.5f;
        c.Ellipse(sun.x, sun.y, 4f, 4f, Mul(Rouge, k));
        c.Arc(pivot.x, pivot.y, r - 2f, 1.6f, angle - half + 3f, angle + half - 3f, Mul(Sash, k));
        for (int i = -1; i <= 1; i += 2) { Vector2 e = pivot + Dir(angle + half * i) * r; c.Line(pivot.x, pivot.y, e.x, e.y, 1.6f, Mul(Vest, k)); }
    }

    /// <summary>일곱 방울: 놋 자루 끝에 방울 일곱이 송이처럼 달리고, 자루 밑에서 오색 천이 흩날린다</summary>
    private static void Bells(PixelCanvas c, Vector2 hand, float angle, float swing)
    {
        Vector2 d = Dir(angle);
        Vector2 foot = hand - d * 5f, neck = hand + d * 9f;
        for (int i = 0; i < 4; i++)                                                           // 오색 천
        {
            Vector2 e = foot + new Vector2(-3f + i * 2.6f + swing * 0.6f, -13f - (i % 2) * 4f);
            Vector2 m = Vector2.Lerp(foot, e, 0.5f) + new Vector2(i % 2 == 0 ? -2f : 2f, 0f);
            c.Line(foot.x, foot.y, m.x, m.y, 2f, Stripes[i == 3 ? 4 : i]);
            c.Line(m.x, m.y, e.x, e.y, 2f, Stripes[i == 3 ? 4 : i]);
        }
        c.Line(foot.x, foot.y, neck.x, neck.y, 2.6f, BrassDark);
        c.Ellipse(foot.x, foot.y, 2f, 2f, Brass);
        Vector2 hub = neck + d * 3f;
        c.Line(neck.x, neck.y, hub.x, hub.y, 2f, Brass);
        for (int i = 0; i < 7; i++)
        {
            Vector2 at = i == 6 ? hub + d * 1f : hub + Dir(angle + i * 60f) * 5.6f;
            c.Ellipse(at.x, at.y, 3.1f, 3.1f, BrassDark);
            c.Ellipse(at.x - 0.3f, at.y + 0.4f, 2.4f, 2.4f, Brass);
            c.Set(R(at.x - 1f), R(at.y + 1f), new Color(1f, 0.96f, 0.78f));
            c.Rect(R(at.x - 1f), R(at.y - 2f), R(at.x), R(at.y - 2f), Ink);               // 방울 입
        }
    }

    private static void Braid(PixelCanvas c, Vector2 at, float swing)
    {
        // 몸이 앞으로 나가면(swing < 0) 뒤로 눕고, 물러서면 앞으로 감긴다
        float ang = -98f + swing * (swing < 0f ? 4.6f : 1.6f);
        for (int i = 0; i < 9; i++)
        {
            float r = 4f - i * 0.22f;
            c.Ellipse(at.x, at.y, r, r, i % 2 == 0 ? Hair : HairLit);
            at += Dir(ang + i * 1.5f) * (r * 1.12f);
        }
        // 댕기: 나비처럼 묶고 두 가닥이 늘어진다
        Vector2 d = Dir(ang + 10f), n = new Vector2(-d.y, d.x);
        c.Polygon(new[] { at, at + n * 5f + d * 1f, at + n * 4f - d * 3f }, VestLit);
        c.Polygon(new[] { at, at - n * 5f + d * 1f, at - n * 4f - d * 3f }, Vest);
        c.Line(at.x, at.y, at.x + d.x * 10f + n.x * 2f, at.y + d.y * 10f + n.y * 2f, 2.4f, VestLit);
        c.Line(at.x, at.y, at.x + d.x * 8f - n.x * 3f, at.y + d.y * 8f - n.y * 3f, 2.4f, Vest);
    }

    private static void Head(PixelCanvas c, Vector2 h, Pose pose, float swing)
    {
        c.Ellipse(h.x - 4f, h.y - 1f, 11f, 12f, Hair);

        // 얼굴
        c.Ellipse(h.x + 1f, h.y - 1f, 12.5f, 13f, Skin);
        c.Clip = true;
        c.Ellipse(h.x - 4f, h.y - 12f, 7f, 2.2f, SkinDark);
        c.Clip = false;
        c.Ellipse(h.x + 2.5f, h.y - 7.5f, 2.2f, 1.8f, new Color(0.95f, 0.55f, 0.52f));       // 연지
        c.Ellipse(h.x + 5f, h.y + 5f, 1.3f, 1.3f, Rouge);                                    // 곤지

        int ex = R(h.x + 6f), ey = R(h.y - 4f);
        if (pose == Pose.Hit)
        {
            c.Line(ex - 2f, ey + 3f, ex + 2f, ey + 0.5f, 1f, Ink);
            c.Line(ex - 2f, ey - 2f, ex + 2f, ey + 0.5f, 1f, Ink);
            c.Ellipse(h.x + 9f, h.y - 11f, 1.7f, 1.8f, new Color(0.45f, 0.12f, 0.16f));
        }
        else if (pose == Pose.Idle || pose == Pose.Blunt)
        {
            // 눈을 내리감고 소리를 듣는다 (아래로 휘는 눈꺼풀 + 붉은 눈꼬리)
            c.Rect(ex - 3, ey + 1, ex - 2, ey + 1, Ink);
            c.Rect(ex - 2, ey, ex + 2, ey, Ink);
            c.Rect(ex + 3, ey + 1, ex + 4, ey + 1, Ink);
            c.Set(ex - 1, ey - 1, Ink);
            c.Set(ex + 1, ey - 1, Ink);
            c.Rect(ex + 4, ey + 2, ex + 5, ey + 3, Rouge);
            c.Line(ex - 3f, ey + 6f, ex + 3f, ey + 6.6f, 1f, Hair);
            c.Rect(R(h.x + 9f), R(h.y - 10f), R(h.x + 11f), R(h.y - 10f), Rouge);
        }
        else
        {
            // 뜬 눈: 장밋빛으로 타는 눈동자
            c.Rect(ex - 2, ey - 2, ex + 2, ey + 3, Color.white);
            c.Rect(ex - 1, ey - 2, ex + 2, ey + 3, new Color(0.3f, 0.05f, 0.14f));
            c.Rect(ex - 1, ey - 2, ex + 1, ey, new Color(0.96f, 0.42f, 0.58f));
            c.Set(ex + 1, ey + 2, Color.white);
            c.Rect(ex - 3, ey + 4, ex + 4, ey + 4, Ink);
            c.Rect(ex + 4, ey + 4, ex + 5, ey + 5, Rouge);
            c.Line(ex - 3f, ey + 7.5f, ex + 3f, ey + 6.2f, 1f, Hair);
            c.Rect(R(h.x + 9f), R(h.y - 10f), R(h.x + 11f), R(h.y - 10f), Rouge);
        }

        // 가르마 진 앞머리
        c.Polygon(new[] { new Vector2(h.x - 11f, h.y + 7f), new Vector2(h.x - 9f, h.y - 9f), new Vector2(h.x - 4f, h.y + 1f), new Vector2(h.x + 1f, h.y + 7f) }, Hair);
        c.Polygon(new[] { new Vector2(h.x + 4f, h.y + 9f), new Vector2(h.x + 14f, h.y + 6f), new Vector2(h.x + 13f, h.y - 3f), new Vector2(h.x + 10f, h.y + 4f) }, Hair);
        c.Clip = true;
        c.Line(h.x - 8f, h.y + 3f, h.x - 7f, h.y - 5f, 1f, HairLit);
        c.Clip = false;

        // 고깔: 세모로 접은 흰 천. 앞은 이마에 걸리고 뒤는 목덜미까지 내려와 얼굴을 감싼다 (챙이 없다)
        float lag = pose == Pose.Slash || pose == Pose.Thrust ? -5f : Mathf.Clamp(swing * 0.4f, -4f, 5f);
        Vector2 peak = new Vector2(h.x - 3f + lag * 0.7f, h.y + 26f);
        Vector2 nape = new Vector2(h.x - 18f + Mathf.Min(0f, swing) * 0.35f, h.y - 14f);
        c.Polygon(new[]
        {
            peak, new Vector2(h.x + 9f, h.y + 17f), new Vector2(h.x + 14f, h.y + 7f), new Vector2(h.x + 3f, h.y + 9f), new Vector2(h.x - 6f, h.y + 4f),
            new Vector2(h.x - 9f, h.y - 8f), nape + new Vector2(6f, -1f), nape, new Vector2(h.x - 16f, h.y + 4f), new Vector2(h.x - 13f, h.y + 16f),
        }, Robe);
        c.Clip = true;
        c.Polygon(new[] { nape + new Vector2(-1f, -1f), new Vector2(h.x - 17f, h.y + 4f), new Vector2(h.x - 14f, h.y + 16f), new Vector2(peak.x - 1f, peak.y + 1f), new Vector2(h.x - 5f, h.y + 14f), new Vector2(h.x - 11f, h.y + 2f), nape + new Vector2(3f, -1f) }, RobeDark);
        c.Polygon(new[] { new Vector2(h.x + 1f, h.y + 12f), new Vector2(peak.x + 1f, peak.y - 2f), new Vector2(h.x + 9f, h.y + 18f), new Vector2(h.x + 14f, h.y + 9f) }, RobeLit);
        c.Line(peak.x, peak.y - 3f, h.x - 1f, h.y + 11f, 1f, RobeDark);                        // 접힌 금
        c.Line(h.x + 13f, h.y + 7.5f, h.x + 3f, h.y + 9.5f, 1.6f, Vest);                     // 붉은 단
        c.Line(h.x + 3f, h.y + 9.5f, h.x - 6f, h.y + 4.5f, 1.6f, Vest);
        c.Line(h.x - 6f, h.y + 4.5f, h.x - 9f, h.y - 7f, 1.6f, Vest);
        c.Clip = false;

        // 종이꽃: 풍물 고깔처럼 꼭대기와 옆에 큼직하게 얹는다
        Flower(c, new Vector2(h.x - 10f, h.y + 12f), 5f, new Color(0.95f, 0.75f, 0.3f));
        Flower(c, peak + new Vector2(-1f, 1f), 6.4f, VestLit);
        Flower(c, new Vector2(h.x + 7f, h.y + 17f), 4.6f, new Color(0.3f, 0.6f, 0.68f));
        Flower(c, new Vector2(h.x - 9f, h.y + 1f), 3.6f, VestLit);
    }

    private static void Flower(PixelCanvas c, Vector2 at, float r, Color col)
    {
        for (int i = 0; i < 5; i++) { Vector2 p = at + Dir(i * 72f + 18f) * r * 0.62f; c.Ellipse(p.x, p.y, r * 0.52f, r * 0.52f, col); }
        c.Ellipse(at.x, at.y, r * 0.34f, r * 0.34f, new Color(1f, 0.93f, 0.62f));
    }

    // ─────────────────────────── 저주 ───────────────────────────

    private static void Curse(PixelCanvas c, Pose pose, Vector2 hand, Vector2 bell, Vector2 fan)
    {
        Vector2 ring = hand + bell * 12f;
        switch (pose)
        {
            case Pose.Slash:    // 부채가 가른 자리를 따라 도깨비불이 번진다
                c.Arc(fan.x - 14f, fan.y + 2f, 33f, 5f, -52f, 44f, new Color(0.96f, 0.45f, 0.62f, 0.4f));
                c.Arc(fan.x - 14f, fan.y + 2f, 34f, 2f, -44f, 40f, FlameCore);
                Wisp(c, fan + new Vector2(12f, 25f), 4f, 25f);
                break;
            case Pose.Thrust:   // 부적 석 장이 줄지어 날아간다
                Talisman(c, fan + new Vector2(15f, 1f), -82f, 1.1f);
                Talisman(c, fan + new Vector2(7f, 14f), -66f, 0.85f);
                Talisman(c, fan + new Vector2(6f, -13f), -104f, 0.85f);
                break;
            case Pose.Blunt:    // 방울 소리가 고리로 퍼진다
                c.Arc(ring.x, ring.y, 13f, 1.6f, -70f, 70f, Flame);
                c.Arc(ring.x, ring.y, 13f, 1.6f, 120f, 230f, Flame);
                c.Arc(ring.x, ring.y, 18f, 1.2f, -50f, 50f, new Color(1f, 0.75f, 0.8f, 0.6f));
                Wisp(c, ring + new Vector2(14f, -24f), 4f, 0f);
                break;
            case Pose.Guard:    // 부적이 몸 앞에 벽처럼 선다
                Talisman(c, fan + new Vector2(13f, 14f), -90f, 1f);
                Talisman(c, fan + new Vector2(16f, -3f), -90f, 1f);
                Talisman(c, fan + new Vector2(13f, -20f), -90f, 1f);
                break;
            case Pose.Evade:    // 비켜난 자리에 불씨만 남는다
                Wisp(c, new Vector2(74f, 16f), 5f, 10f);
                Wisp(c, new Vector2(82f, 30f), 3.4f, -12f);
                Wisp(c, new Vector2(68f, 36f), 2.6f, 14f);
                break;
            case Pose.Hit:      // 맞는 순간 저주가 튄다
                Wisp(c, new Vector2(74f, 60f), 4.4f, -30f);
                Wisp(c, new Vector2(82f, 44f), 3f, -50f);
                Talisman(c, new Vector2(80f, 82f), -60f, 0.8f);
                break;
            default:            // 서 있을 때: 도깨비불 둘이 곁을 떠돈다
                Wisp(c, new Vector2(82f, 88f), 4f, 8f);
                Wisp(c, new Vector2(86f, 38f), 2.8f, -10f);
                break;
        }
    }

    /// <summary>도깨비불: 위로 가늘어지는 불꽃 세 겹</summary>
    private static void Wisp(PixelCanvas c, Vector2 at, float r, float tilt)
    {
        Vector2 up = Dir(90f + tilt), n = new Vector2(-up.y, up.x);
        c.Polygon(new[] { at + n * r, at + up * r * 1.5f + n * r * 0.5f, at + up * r * 3f, at + up * r * 1.2f - n * r * 0.7f, at - n * r }, FlameDeep);
        c.Ellipse(at.x, at.y, r, r, FlameDeep);
        c.Polygon(new[] { at + n * r * 0.6f, at + up * r * 2f, at - n * r * 0.6f }, Flame);
        c.Ellipse(at.x, at.y - 0.2f, r * 0.68f, r * 0.68f, Flame);
        c.Ellipse(at.x, at.y - 0.4f, r * 0.34f, r * 0.38f, FlameCore);
    }

    /// <summary>부적: 누런 종이에 붉은 글씨. 어두운 테를 스스로 두른다 (Finish 뒤에 얹으므로)</summary>
    private static void Talisman(PixelCanvas c, Vector2 at, float angle, float k)
    {
        Vector2 d = Dir(angle), n = new Vector2(-d.y, d.x);
        float hl = 7f * k, hw = 3.4f * k;
        c.Polygon(Quad(at, d, n, hl + 1.1f, hw + 1.1f), new Color(0.36f, 0.1f, 0.16f));
        c.Polygon(Quad(at, d, n, hl, hw), Paper);
        Vector2 a = at - d * hl * 0.7f, b = at + d * hl * 0.7f;
        c.Line(a.x, a.y, b.x, b.y, 1f, Seal);
        foreach (float t in new[] { -0.45f, 0f, 0.45f })
        {
            Vector2 q = at + d * hl * t;
            c.Line(q.x - n.x * hw * 0.65f, q.y - n.y * hw * 0.65f, q.x + n.x * hw * 0.65f, q.y + n.y * hw * 0.65f, 1f, Seal);
        }
    }

    private static Vector2[] Quad(Vector2 at, Vector2 d, Vector2 n, float hl, float hw)
    {
        return new[] { at + d * hl + n * hw, at + d * hl - n * hw, at - d * hl - n * hw, at - d * hl + n * hw };
    }
}
