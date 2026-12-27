using UnityEngine;
using static SpritePainter;
using Pose = SpritePainter.Pose;

/// <summary>
/// 초연 — 화약 연기를 두르고 다니는 태엽총잡이. 여섯 발을 하나씩 센다.
///   챙 넓은 검은 모자(황동 띠 · 탄피 하나) · 벽돌빛 긴 먼지 외투 · 가슴을 가로지른 탄띠 · 톱니 박차가 달린 장화,
///   뒤로 흩날리는 푸른 잿빛 목도리와 땋은 은회색 머리. 오른손에는 톱니 탄창이 도는 긴 태엽총(끝에 짧은 총검).
///   천공 = 겨누어 쏘기 · 절단 = 총검으로 긋기 · 충격 = 개머리판으로 내리찍기.
/// 그리는 방식(부위별 → Finish → 테두리 뒤에 얹는 불꽃과 연기)은 SpritePainter.Hero와 같다.
/// </summary>
public static class ChoyeonPainter
{
    private static readonly Color Coat = new Color(0.52f, 0.23f, 0.17f);
    private static readonly Color CoatLit = new Color(0.69f, 0.35f, 0.23f);
    private static readonly Color CoatDark = new Color(0.29f, 0.12f, 0.13f);
    private static readonly Color Lining = new Color(0.83f, 0.72f, 0.54f);        // 외투 안감 (바랜 삼베)
    private static readonly Color Vest = new Color(0.2f, 0.19f, 0.25f);
    private static readonly Color Shirt = new Color(0.86f, 0.83f, 0.76f);
    private static readonly Color Pants = new Color(0.27f, 0.24f, 0.27f);
    private static readonly Color Boot = new Color(0.24f, 0.16f, 0.14f);
    private static readonly Color BootDark = new Color(0.12f, 0.08f, 0.09f);
    private static readonly Color Glove = new Color(0.16f, 0.13f, 0.15f);
    private static readonly Color Skin = new Color(0.86f, 0.64f, 0.5f);           // 볕에 그을린 살
    private static readonly Color SkinDark = new Color(0.67f, 0.44f, 0.37f);
    private static readonly Color Hair = new Color(0.66f, 0.66f, 0.71f);          // 재가 앉은 은회색
    private static readonly Color HairLit = new Color(0.88f, 0.88f, 0.9f);
    private static readonly Color HairDark = new Color(0.4f, 0.4f, 0.49f);
    private static readonly Color Hat = new Color(0.17f, 0.14f, 0.17f);
    private static readonly Color HatLit = new Color(0.33f, 0.28f, 0.31f);
    private static readonly Color Scarf = new Color(0.3f, 0.38f, 0.48f);
    private static readonly Color ScarfDark = new Color(0.17f, 0.21f, 0.31f);
    private static readonly Color Gun = new Color(0.31f, 0.34f, 0.42f);           // 푸르게 담금질한 쇠
    private static readonly Color GunLit = new Color(0.74f, 0.79f, 0.87f);
    private static readonly Color GunDark = new Color(0.15f, 0.16f, 0.22f);
    private static readonly Color Wood = new Color(0.48f, 0.28f, 0.16f);
    private static readonly Color Smoke = new Color(0.8f, 0.79f, 0.8f, 0.55f);

    /// <summary>자세: 몸 가운데(cx)는 쏠 때 뒤로 물러나 총구 앞에 불꽃이 들어갈 자리를 낸다</summary>
    private struct Form
    {
        public float cx, lean, crouch, spread, arm, fore, gun, back, headX, headY;
        public bool brace;    // 뒷손이 총열을 받친다
        public bool flipped;  // 총을 거꾸로 쥐었다 (개머리판이 앞)
    }

    private static Form FormOf(Pose pose)
    {
        switch (pose)
        {
            case Pose.Slash:  return new Form { cx = 32, lean = 6, crouch = 3, spread = 8, arm = -8, fore = -2, gun = -22, back = -155, headX = 1 };
            case Pose.Thrust: return new Form { cx = 34, lean = -3, crouch = 3, spread = 9, arm = -34, fore = 20, gun = 3, headX = 2, headY = -1, brace = true };
            case Pose.Blunt:  return new Form { cx = 36, lean = 5, crouch = 1, spread = 8, arm = 14, fore = 46, gun = 58, back = -20, headX = 1, flipped = true };
            case Pose.Guard:  return new Form { cx = 39, lean = -3, crouch = 7, spread = 7, arm = -24, fore = 14, gun = 78, headX = 0, headY = -2, brace = true };
            case Pose.Evade:  return new Form { cx = 46, lean = -10, crouch = 7, spread = 9, arm = -35, fore = 12, gun = 24, back = 158, headX = -2 };
            case Pose.Hit:    return new Form { cx = 44, lean = -8, crouch = 3, spread = 4, arm = 28, fore = 62, gun = 112, back = 165, headX = -3, headY = 1 };
            default:          return new Form { cx = 42, lean = 0, crouch = 0, spread = 3, arm = -50, fore = 4, gun = 68, back = -100 };
        }
    }

    public static PixelCanvas Draw(Pose pose)
    {
        PixelCanvas c = new PixelCanvas(W, H);
        Form s = FormOf(pose);

        const float ground = 2f;
        float cx = s.cx;
        float hipY = ground + 28f - s.crouch, hipX = cx + s.lean * 0.35f;   // 이안보다 다리가 조금 길다
        float shY = hipY + 28f, shX = cx + s.lean;
        Vector2 head = new Vector2(shX + 2f + s.headX, shY + 14f + s.headY);
        float flow = Mathf.Clamp01((s.lean + 2f) / 8f);                      // 앞으로 나갈수록 뒤로 눕는다
        if (pose == Pose.Thrust) flow = 0.8f;

        // 목도리 꼬리 두 갈래 (끝이 해졌다)
        Vector2 knot = new Vector2(shX - 7f, shY + 1f);
        Tail(c, knot, knot + new Vector2(-17f - 6f * flow, -13f + 14f * flow), ScarfDark);
        Tail(c, knot + new Vector2(1f, 1f), knot + new Vector2(-20f - 5f * flow, -4f + 12f * flow), Scarf);

        // 외투 뒷자락 (무릎 아래까지, 갈라져 벌어진다)
        float sway = 6f + 7f * flow;
        c.Polygon(new[]
        {
            new Vector2(hipX - 9f, hipY + 8f), new Vector2(hipX + 5f, hipY + 8f), new Vector2(hipX + 3f, hipY - 8f),
            new Vector2(hipX - 5f - sway * 0.4f, hipY - 19f), new Vector2(hipX - 9f - sway * 0.6f, hipY - 15f), new Vector2(hipX - 13f - sway, hipY - 18f + 5f * flow),
        }, CoatDark);
        c.Clip = true;
        c.Line(hipX - 6f, hipY + 2f, hipX - 9f - sway * 0.7f, hipY - 17f, 1.6f, Mul(Coat, 0.85f));
        c.Clip = false;

        // 뒷팔 (받치는 자세면 총을 그린 뒤에)
        Vector2 backShoulder = new Vector2(shX - 6f, shY - 5f);
        if (!s.brace)
        {
            Vector2 backHand = c.Ray(backShoulder, s.back, 17f, 6f, CoatDark);
            c.Ellipse(backHand.x, backHand.y, 3f, 3f, Glove);
        }

        // 다리 + 톱니 박차
        Vector2 footBack = new Vector2(cx - 7f - s.spread, ground + 5f), footFront = new Vector2(cx + 5f + s.spread * 0.7f, ground + 5f);
        Leg(c, new Vector2(hipX - 4f, hipY), footBack, Mul(Pants, 0.78f), BootDark, Mul(Boot, 0.8f));
        Leg(c, new Vector2(hipX + 4f, hipY), footFront, Pants, BootDark, Boot);
        Spur(c, footBack + new Vector2(-6f, 1f), BrassDark);
        Spur(c, footFront + new Vector2(-6f, 1f), Brass);

        // 몸통: 셔츠 · 조끼 위에 앞이 열린 외투
        c.Polygon(new[] { new Vector2(shX - 9f, shY), new Vector2(shX + 9f, shY), new Vector2(hipX + 8f, hipY - 1f), new Vector2(hipX - 8f, hipY - 1f) }, Vest);
        c.Clip = true;
        c.Polygon(new[] { new Vector2(shX + 0f, shY + 1f), new Vector2(shX + 9f, shY + 1f), new Vector2(shX + 5f, shY - 9f) }, Shirt);
        c.Rect(R(hipX - 9f), R(hipY + 2f), R(hipX + 9f), R(hipY + 5f), BootDark);                          // 허리띠
        c.Rect(R(hipX + 3f), R(hipY + 1f), R(hipX + 7f), R(hipY + 6f), Brass);
        c.Rect(R(hipX + 4f), R(hipY + 3f), R(hipX + 6f), R(hipY + 4f), BrassDark);
        c.Clip = false;

        // 외투 앞판: 등 쪽은 어둡고, 앞섶은 접혀 안감이 보인다
        c.Polygon(new[]
        {
            new Vector2(shX - 11f, shY), new Vector2(shX - 1f, shY + 1f), new Vector2(hipX - 1f, hipY + 6f),
            new Vector2(hipX - 1f, hipY - 12f), new Vector2(hipX - 13f, hipY - 14f), new Vector2(hipX - 10f, hipY + 8f),
        }, Coat);
        c.Polygon(new[]
        {
            new Vector2(shX + 6f, shY), new Vector2(shX + 11f, shY - 1f), new Vector2(hipX + 11f, hipY + 6f),
            new Vector2(hipX + 15f, hipY - 12f), new Vector2(hipX + 8f, hipY - 14f), new Vector2(hipX + 8f, hipY + 8f),
        }, CoatLit);
        c.Clip = true;
        c.Polygon(new[] { new Vector2(shX - 12f, shY), new Vector2(shX - 6f, shY), new Vector2(hipX - 7f, hipY - 15f), new Vector2(hipX - 14f, hipY - 15f) }, CoatDark);
        c.Line(shX - 1f, shY - 1f, hipX - 1f, hipY - 11f, 2f, Lining);
        c.Line(hipX + 8f, hipY + 7f, hipX + 8f, hipY - 13f, 1.6f, Lining);
        c.Rect(R(hipX - 12f), R(hipY - 13f), R(hipX - 2f), R(hipY - 12f), Mul(Lining, 0.7f));
        // 탄띠: 왼 어깨에서 오른 허리로, 황동 탄이 줄지어 꽂혔다
        Vector2 b0 = new Vector2(shX - 7f, shY), b1 = new Vector2(hipX + 8f, hipY + 8f);
        c.Line(b0.x, b0.y, b1.x, b1.y, 4.4f, BootDark);
        c.Clip = false;
        for (int i = 0; i < 6; i++)
        {
            Vector2 at = Vector2.Lerp(b0, b1, 0.12f + i * 0.155f);
            c.Rect(R(at.x) - 1, R(at.y) - 2, R(at.x), R(at.y) + 1, Brass);
            c.Rect(R(at.x) - 1, R(at.y) + 2, R(at.x), R(at.y) + 2, new Color(1f, 0.93f, 0.7f));
        }

        // 어깨 덮개 (먼지 외투의 짧은 망토)
        c.Polygon(new[] { new Vector2(shX - 13f, shY - 9f), new Vector2(shX - 10f, shY + 2f), new Vector2(shX + 1f, shY + 3f), new Vector2(shX - 2f, shY - 7f) }, Coat);
        c.Clip = true;
        c.Rect(R(shX - 14f), R(shY - 9f), R(shX - 1f), R(shY - 8f), CoatDark);
        c.Clip = false;

        // 목도리 (목을 감싼 덩어리, 턱 아래까지 올라온다)
        c.Ellipse(shX + 1f, shY + 3f, 11f, 5f, Scarf);
        c.Clip = true;
        c.Ellipse(shX - 1f, shY + 0.5f, 11f, 2.6f, ScarfDark);
        c.Line(shX + 2f, shY + 6f, shX + 9f, shY + 2f, 1f, ScarfDark);
        c.Clip = false;

        Head(c, head, pose, flow);

        // 앞팔 → 총 → 손
        Vector2 shoulder = new Vector2(shX + 6f, shY - 5f);
        Vector2 elbow = c.Ray(shoulder, s.arm, 10f, 7f, Coat);
        Vector2 hand = c.Ray(elbow, s.fore, 10f, 6f, CoatLit);
        c.Ellipse(shoulder.x, shoulder.y, 4.4f, 4.4f, CoatLit);
        Vector2 muzzle = Rifle(c, hand, s.gun, s.flipped);
        c.Ellipse(hand.x, hand.y, 3.5f, 3.5f, Glove);
        c.Rect(R(hand.x) - 1, R(hand.y) + 1, R(hand.x), R(hand.y) + 1, new Color(0.36f, 0.31f, 0.33f));
        if (s.brace)
        {
            Vector2 d = Dir(s.gun), n = new Vector2(-d.y, d.x);
            Vector2 hold = hand + d * 15f + n * 1.5f;
            Vector2 mid = Vector2.Lerp(backShoulder + new Vector2(6f, 0f), hold, 0.55f) + new Vector2(0f, -5f);
            c.Line(backShoulder.x + 6f, backShoulder.y, mid.x, mid.y, 6f, CoatDark);
            c.Line(mid.x, mid.y, hold.x, hold.y, 5f, Coat);
            c.Ellipse(hold.x, hold.y, 3.2f, 3.2f, Glove);
        }

        Finish(c);
        Fire(c, pose, muzzle, Dir(s.gun), hand);
        return c;
    }

    /// <summary>목도리 한 갈래: 물결치며 가늘어지고 끝이 갈라진다</summary>
    private static void Tail(PixelCanvas c, Vector2 from, Vector2 to, Color col)
    {
        Vector2 dir = (to - from).normalized, n = new Vector2(-dir.y, dir.x);
        Vector2 m1 = Vector2.Lerp(from, to, 0.35f) + n * -3f, m2 = Vector2.Lerp(from, to, 0.7f) + n * 2f;
        c.Polygon(new[] { from + n * 3f, m1 + n * 3f, m2 + n * 2.6f, to + n * 2.4f, to - dir * 4f, to - n * 2.4f, m2 - n * 2.4f, m1 - n * 3f, from - n * 3f }, col);
    }

    private static void Spur(PixelCanvas c, Vector2 at, Color col)
    {
        c.Ellipse(at.x, at.y, 2f, 2f, col);
        for (int i = 0; i < 6; i++) { Vector2 t = at + Dir(i * 60f + 15f) * 3f; c.Set(R(t.x), R(t.y), col); }
        c.Set(R(at.x), R(at.y), BootDark);
    }

    private static void Head(PixelCanvas c, Vector2 h, Pose pose, float flow)
    {
        // 땋은 머리: 목덜미에서 뒤로 늘어진 마디 여섯, 끝은 붉은 끈
        Vector2 at = new Vector2(h.x - 10f, h.y - 8f);
        float ang = Mathf.Lerp(-112f, -168f, flow);
        for (int i = 0; i < 6; i++)
        {
            float r = 3.8f - i * 0.35f;
            c.Ellipse(at.x, at.y, r, r, i % 2 == 0 ? Hair : HairDark);
            at += Dir(ang + i * 4f) * (r * 1.35f);
        }
        c.Ellipse(at.x, at.y, 2f, 2f, new Color(0.76f, 0.24f, 0.2f));
        Vector2 tip = at + Dir(ang + 24f) * 5f;
        c.Line(at.x, at.y, tip.x, tip.y, 2.6f, HairLit);

        c.Ellipse(h.x - 5f, h.y - 2f, 11.5f, 12f, HairDark);

        // 얼굴 + 귀
        c.Ellipse(h.x + 1f, h.y - 1f, 13f, 13f, Skin);
        c.Clip = true;
        c.Ellipse(h.x - 4f, h.y - 13f, 7f, 2f, SkinDark);
        c.Rect(R(h.x - 12f), R(h.y + 5f), R(h.x + 14f), R(h.y + 9f), SkinDark);               // 모자 챙이 드리운 그늘
        c.Clip = false;
        c.Ellipse(h.x - 6f, h.y - 3f, 2.8f, 3.8f, Skin);
        c.Ellipse(h.x - 6f, h.y - 3f, 1.3f, 2f, SkinDark);
        c.Rect(R(h.x - 6f), R(h.y - 8f), R(h.x - 5f), R(h.y - 7f), Brass);                      // 귀걸이 (탄피)

        int ex = R(h.x + 7f), ey = R(h.y - 4f);
        if (pose == Pose.Hit)
        {
            c.Line(ex - 2f, ey + 3f, ex + 2f, ey + 0.5f, 1f, Ink);
            c.Line(ex - 2f, ey - 2f, ex + 2f, ey + 0.5f, 1f, Ink);
            c.Ellipse(h.x + 10f, h.y - 10f, 2f, 2f, new Color(0.42f, 0.14f, 0.15f));
        }
        else
        {
            // 가늘게 뜬 호박색 눈
            c.Rect(ex - 2, ey - 1, ex + 2, ey + 3, new Color(0.95f, 0.93f, 0.88f));
            c.Rect(ex - 1, ey - 1, ex + 2, ey + 3, new Color(0.22f, 0.12f, 0.1f));
            c.Rect(ex - 1, ey - 1, ex + 1, ey, new Color(0.93f, 0.6f, 0.2f));
            c.Rect(ex + 1, ey + 2, ex + 1, ey + 2, Color.white);
            c.Rect(ex - 3, ey + 4, ex + 3, ey + 4, HairDark);
            if (pose == Pose.Thrust) c.Rect(ex - 2, ey + 3, ex + 2, ey + 3, Skin);              // 겨눌 때는 한 번 더 가늘게
            bool hard = pose != Pose.Idle && pose != Pose.Evade;
            c.Line(ex - 4f, ey + (hard ? 7.5f : 6.5f), ex + 3f, ey + (hard ? 5.8f : 6.5f), 1.2f, HairLit);
            c.Rect(R(h.x + 9f), R(h.y - 11f), R(h.x + 12f), R(h.y - 11f), new Color(0.5f, 0.25f, 0.22f));
        }
        // 볼의 그을음 (가로로 문지른 자국)
        Color soot = new Color(0.42f, 0.28f, 0.26f);
        c.Rect(R(h.x + 1f), R(h.y - 8f), R(h.x + 4f), R(h.y - 8f), soot);
        c.Rect(R(h.x + 2f), R(h.y - 9f), R(h.x + 6f), R(h.y - 9f), soot);

        // 얼굴 옆으로 빠져나온 머리
        c.Polygon(new[] { new Vector2(h.x - 9f, h.y + 7f), new Vector2(h.x - 8f, h.y - 7f), new Vector2(h.x - 2f, h.y + 6f) }, Hair);
        c.Polygon(new[] { new Vector2(h.x + 8f, h.y + 8f), new Vector2(h.x + 14f, h.y + 7f), new Vector2(h.x + 14f, h.y - 1f), new Vector2(h.x + 11f, h.y + 4f) }, HairLit);

        // 모자: 납작한 챙 (앞이 살짝 내려온다) + 눌린 정수리 + 황동 띠에 꽂은 탄 하나
        float tilt = pose == Pose.Hit ? 5f : pose == Pose.Evade ? 2f : 0f;
        c.Polygon(new[]
        {
            new Vector2(h.x - 23f, h.y + 11f), new Vector2(h.x - 11f, h.y + 13f + tilt * 0.3f), new Vector2(h.x + 12f, h.y + 12f + tilt),
            new Vector2(h.x + 23f, h.y + 7f + tilt * 1.4f), new Vector2(h.x + 12f, h.y + 7f + tilt), new Vector2(h.x - 12f, h.y + 7f),
        }, Hat);
        c.Polygon(new[]
        {
            new Vector2(h.x - 12f, h.y + 11f), new Vector2(h.x - 11f, h.y + 21f + tilt * 0.4f), new Vector2(h.x - 6f, h.y + 24f + tilt * 0.5f), new Vector2(h.x, h.y + 21.5f + tilt * 0.7f),
            new Vector2(h.x + 6f, h.y + 23.5f + tilt), new Vector2(h.x + 10f, h.y + 20f + tilt), new Vector2(h.x + 12f, h.y + 11f + tilt),
        }, Hat);
        c.Clip = true;
        c.Polygon(new[] { new Vector2(h.x - 11f, h.y + 16f), new Vector2(h.x - 11f, h.y + 22f), new Vector2(h.x - 6f, h.y + 24f), new Vector2(h.x - 5f, h.y + 17f) }, HatLit);
        c.Line(h.x - 21f, h.y + 11f, h.x - 10f, h.y + 12.5f, 1f, HatLit);
        for (int i = -12; i <= 12; i++)                                                         // 띠
        {
            float y = h.y + 13f + (i + 12) / 24f * tilt;
            c.Rect(R(h.x + i), R(y), R(h.x + i), R(y) + 2, i > 4 ? BrassDark : Brass);
        }
        c.Clip = false;
        c.Rect(R(h.x + 4f), R(h.y + 13f + tilt * 0.7f), R(h.x + 6f), R(h.y + 19f + tilt * 0.7f), new Color(0.98f, 0.84f, 0.5f));
        c.Rect(R(h.x + 4f), R(h.y + 20f + tilt * 0.7f), R(h.x + 6f), R(h.y + 21f + tilt * 0.7f), new Color(0.72f, 0.36f, 0.22f));
    }

    /// <summary>긴 태엽총. hand = 방아쇠 손, angle = 총구가 보는 쪽. 총구 자리를 돌려준다</summary>
    private static Vector2 Rifle(PixelCanvas c, Vector2 hand, float angle, bool flipped)
    {
        Vector2 d = Dir(angle);
        if (flipped) { hand += d * 11f; d = -d; }             // 총열을 쥐고 개머리판을 휘두른다 (개머리판이 위로)
        Vector2 n = new Vector2(-d.y, d.x);
        if (n.y < 0f) n = -n;                                  // 가늠쇠는 늘 위쪽
        Vector2 body = hand + n * 3f;

        // 개머리판 (나무, 끝에 황동 판)
        Vector2 butt = body - d * 14f - n * 4.5f;
        c.Polygon(new[] { body - d * 1f + n * 2f, body - d * 1f - n * 2.5f, butt - n * 3.5f, butt + n * 3.5f }, Wood);
        c.Line(butt.x + n.x * 3f, butt.y + n.y * 3f, butt.x - n.x * 3f, butt.y - n.y * 3f, 2f, Brass);

        // 총열 (위아래 두 관) + 총검
        Vector2 b0 = body + d * 8f + n * 1.6f, tip = body + d * 32f + n * 1.6f;
        Vector2 blade0 = body + d * 27f - n * 1.6f, blade1 = body + d * 39f - n * 0.8f;
        c.Polygon(new[] { blade0 + n * 1.2f, blade0 - n * 1.8f, blade1 }, Steel);
        c.Line(b0.x - n.x * 3f, b0.y - n.y * 3f, tip.x - n.x * 3f - d.x * 5f, tip.y - n.y * 3f - d.y * 5f, 2.2f, GunDark);
        c.Line(b0.x, b0.y, tip.x, tip.y, 3.6f, Gun);
        c.Line(b0.x + n.x * 1.2f, b0.y + n.y * 1.2f, tip.x + n.x * 1.2f, tip.y + n.y * 1.2f, 1f, GunLit);
        foreach (float k in new[] { 14f, 25f })              // 총열을 묶는 황동 띠
        {
            Vector2 q = body + d * k;
            c.Line(q.x + n.x * 3f, q.y + n.y * 3f, q.x - n.x * 2.6f, q.y - n.y * 2.6f, 1.8f, Brass);
        }
        c.Line(tip.x, tip.y, tip.x + n.x * 3.4f, tip.y + n.y * 3.4f, 1.4f, Brass);   // 가늠쇠

        // 몸통 + 톱니 탄창 (여섯 이)
        c.Line(body.x - d.x * 2f, body.y - d.y * 2f, body.x + d.x * 9f, body.y + d.y * 9f, 6f, Gun);
        Vector2 cyl = body + d * 5f + n * 0.5f;
        for (int i = 0; i < 6; i++) { Vector2 t = cyl + Dir(angle + i * 60f + 30f) * 5f; c.Ellipse(t.x, t.y, 1.8f, 1.8f, BrassDark); }
        c.Ellipse(cyl.x, cyl.y, 5f, 5f, Brass);
        c.Ellipse(cyl.x, cyl.y, 2f, 2f, GunDark);
        for (int i = 0; i < 6; i++) { Vector2 t = cyl + Dir(angle + i * 60f) * 3.4f; c.Set(R(t.x), R(t.y), BootDark); }
        Vector2 cock = body - d * 2f + n * 4.5f;                                       // 공이
        c.Line(body.x - d.x * 1f, body.y - d.y * 1f, cock.x, cock.y, 2f, GunDark);
        return tip;
    }

    // ─────────────────────────── 불꽃 · 연기 ───────────────────────────

    private static void Fire(PixelCanvas c, Pose pose, Vector2 muzzle, Vector2 aim, Vector2 hand)
    {
        switch (pose)
        {
            case Pose.Thrust:   // 총구 불꽃 + 뒤로 말리는 연기 + 튀어나온 탄피
                Flash(c, muzzle + aim * 3f, aim, 9f);
                Puff(c, muzzle + new Vector2(-6f, 7f), 4f);
                Puff(c, muzzle + new Vector2(-13f, 10f), 3f);
                Casing(c, hand + new Vector2(2f, 14f), 40f);
                Casing(c, hand + new Vector2(-5f, 18f), 100f);
                break;
            case Pose.Slash:    // 총검이 그은 자국
                Trail(c, hand + new Vector2(-8f, 4f), 36f, -46f, 52f);
                break;
            case Pose.Blunt:    // 개머리판이 떨어지는 자국
                Trail(c, hand + new Vector2(-12f, -6f), 37f, 44f, 116f);
                break;
            case Pose.Evade:    // 미끄러지는 발밑의 먼지
                Puff(c, new Vector2(70f, 6f), 4f);
                Puff(c, new Vector2(78f, 9f), 3f);
                Puff(c, new Vector2(63f, 4f), 3f);
                break;
            case Pose.Hit:
                Casing(c, hand + new Vector2(6f, -6f), 20f);
                Casing(c, hand + new Vector2(10f, 3f), 70f);
                break;
            case Pose.Guard:
                Puff(c, muzzle + new Vector2(2f, 4f), 2.6f);
                break;
            default:            // 서 있을 때: 총구에서 가늘게 오르는 연기
                Puff(c, muzzle + new Vector2(1f, 5f), 2.4f);
                Puff(c, muzzle + new Vector2(4f, 10f), 2f);
                Puff(c, muzzle + new Vector2(1f, 15f), 1.5f);
                break;
        }
    }

    private static void Flash(PixelCanvas c, Vector2 at, Vector2 d, float size)
    {
        Vector2 n = new Vector2(-d.y, d.x);
        Color outer = new Color(1f, 0.5f, 0.16f), mid = new Color(1f, 0.8f, 0.3f), core = new Color(1f, 0.98f, 0.86f);
        c.Polygon(new[] { at - d * 3f, at + n * size * 0.9f + d * 1f, at + d * 3f + n * 2.4f, at + d * size, at + d * 3f - n * 2.4f, at - n * size * 0.9f + d * 1f }, outer);
        c.Polygon(new[] { at - d * 2f, at + n * size * 0.5f + d * 1.5f, at + d * size * 0.75f, at - n * size * 0.5f + d * 1.5f }, mid);
        c.Ellipse(at.x + d.x, at.y + d.y, 2.4f, 2.4f, core);
    }

    private static void Puff(PixelCanvas c, Vector2 at, float r)
    {
        c.Ellipse(at.x, at.y, r, r * 0.85f, Smoke);
        c.Ellipse(at.x - r * 0.3f, at.y + r * 0.3f, r * 0.5f, r * 0.45f, new Color(1f, 1f, 1f, 0.5f));
    }

    private static void Casing(PixelCanvas c, Vector2 at, float angle)
    {
        Vector2 t = at + Dir(angle) * 3f;
        c.Line(at.x, at.y, t.x, t.y, 2f, Brass);
        c.Set(R(t.x), R(t.y), new Color(1f, 0.95f, 0.75f));
    }
}
