using UnityEngine;
using static SpritePainter;
using Pose = SpritePainter.Pose;

/// <summary>
/// 수유 — 물에 잠긴 마을의 수문지기 딸. 물을 무기로 쓴다.
///   청록 기름먹인 우비(후드는 어깨에 내려 둠) · 걷어 올린 바지 · 고무 장화,
///   등에는 황동 물통과 손목까지 이어진 호스, 오른손에는 황동 분사구 장갑.
///   칼 대신 물줄기: 자세마다 물의 모양이 바뀐다 (채찍 · 물대포 · 내리치는 물덩이 · 물의 막 · 물보라).
/// 그리는 방식(부위별 → Finish → 테두리 뒤에 얹는 물)은 SpritePainter.Hero와 같다.
/// </summary>
public static class SuyuPainter
{
    private static readonly Color Coat = new Color(0.13f, 0.42f, 0.47f);
    private static readonly Color CoatLit = new Color(0.22f, 0.58f, 0.6f);
    private static readonly Color CoatDark = new Color(0.07f, 0.25f, 0.3f);
    private static readonly Color Lining = new Color(0.93f, 0.76f, 0.36f);         // 우비 안감 · 후드 안쪽 (겨자색)
    private static readonly Color Pants = new Color(0.22f, 0.2f, 0.26f);
    private static readonly Color Boot = new Color(0.16f, 0.17f, 0.2f);
    private static readonly Color BootDark = new Color(0.08f, 0.09f, 0.11f);
    private static readonly Color Skin = new Color(0.97f, 0.83f, 0.71f);
    private static readonly Color SkinDark = new Color(0.84f, 0.63f, 0.54f);
    private static readonly Color Hair = new Color(0.11f, 0.16f, 0.26f);            // 젖은 듯한 검푸른 머리
    private static readonly Color HairLit = new Color(0.27f, 0.42f, 0.58f);
    private static readonly Color HairDark = new Color(0.05f, 0.07f, 0.13f);

    internal static readonly Color WaterDeep = new Color(0.2f, 0.52f, 0.82f, 0.95f);
    internal static readonly Color Water = new Color(0.45f, 0.78f, 0.98f, 0.92f);
    internal static readonly Color Foam = new Color(0.9f, 0.97f, 1f, 1f);

    public static PixelCanvas Draw(Pose pose)
    {
        PixelCanvas c = new PixelCanvas(W, H);
        Stance s = HeroStance(pose);

        const float cx = 42f, ground = 2f;
        float hipY = ground + 25f - s.crouch, hipX = cx + s.lean * 0.35f;   // 이안보다 조금 작다
        float shY = hipY + 27f, shX = cx + s.lean;
        Vector2 head = new Vector2(shX + 2f + s.headX, shY + 14f + s.headY);

        // 등의 물통 (몸 뒤) — 황동 통 · 띠 · 압력계
        Vector2 tank = new Vector2(shX - 12f, shY - 9f);
        c.Ellipse(tank.x, tank.y, 6.5f, 11f, BrassDark);
        c.Clip = true;
        c.Ellipse(tank.x + 1.5f, tank.y + 1f, 4.5f, 9.5f, Brass);
        c.Clip = false;
        c.Rect(R(tank.x - 6f), R(tank.y + 4f), R(tank.x + 6f), R(tank.y + 5f), BrassDark);
        c.Rect(R(tank.x - 6f), R(tank.y - 6f), R(tank.x + 6f), R(tank.y - 5f), BrassDark);
        c.Ellipse(tank.x - 1f, tank.y + 11f, 3f, 2f, BrassDark);   // 뚜껑
        c.Ellipse(tank.x + 4f, tank.y + 8f, 2.4f, 2.4f, new Color(0.92f, 0.92f, 0.86f));   // 압력계
        c.Rect(R(tank.x + 4f), R(tank.y + 8f), R(tank.x + 5f), R(tank.y + 9f), Ink);

        // 뒷팔
        Vector2 backShoulder = new Vector2(shX - 6f, shY - 4f);
        Vector2 backHand = c.Ray(backShoulder, s.backArm, 15f, 6f, CoatDark);
        c.Ellipse(backHand.x, backHand.y, 2.8f, 2.8f, Skin);

        // 다리: 걷어 올린 바지 + 고무 장화 (이안의 다리 그리기를 같이 쓴다)
        Vector2 footBack = new Vector2(cx - 6f - s.spread, ground + 5f), footFront = new Vector2(cx + 5f + s.spread * 0.7f, ground + 5f);
        Leg(c, new Vector2(hipX - 3.5f, hipY), footBack, Mul(Pants, 0.8f), BootDark, Mul(Boot, 0.85f));
        Leg(c, new Vector2(hipX + 3.5f, hipY), footFront, Pants, BootDark, Boot);
        c.Rect(R(footFront.x - 4f), R(footFront.y + 10f), R(footFront.x + 4f), R(footFront.y + 11f), Lining);   // 장화 목의 노란 띠
        c.Rect(R(footBack.x - 4f), R(footBack.y + 10f), R(footBack.x + 4f), R(footBack.y + 11f), Mul(Lining, 0.8f));

        // 우비: 어깨에서 무릎 위까지 A자로 퍼진다 (앞이 단추로 여며지고 자락 끝은 안감이 보인다)
        c.Polygon(new[]
        {
            new Vector2(shX - 10f, shY), new Vector2(shX + 9f, shY),
            new Vector2(hipX + 13f, hipY - 9f), new Vector2(hipX - 13f, hipY - 9f),
        }, Coat);
        c.Clip = true;
        c.Polygon(new[] { new Vector2(shX - 11f, shY), new Vector2(shX - 4f, shY), new Vector2(hipX - 6f, hipY - 10f), new Vector2(hipX - 14f, hipY - 10f) }, CoatDark);
        c.Polygon(new[] { new Vector2(shX + 3f, shY), new Vector2(shX + 9f, shY), new Vector2(hipX + 13f, hipY - 10f), new Vector2(hipX + 8f, hipY - 10f) }, CoatLit);
        c.Rect(R(hipX - 14f), R(hipY - 10f), R(hipX + 14f), R(hipY - 8f), Lining);                                   // 자락 끝 안감
        c.Line(shX + 4f, shY - 2f, hipX + 6f, hipY - 8f, 1f, CoatDark);                                           // 여밈 선
        for (int i = 0; i < 4; i++) c.Rect(R(shX + 5f + i * 0.4f), R(shY - 6f - i * 7f), R(shX + 6f + i * 0.4f), R(shY - 5f - i * 7f), Brass);   // 단추
        c.Rect(R(hipX - 12f), R(hipY + 4f), R(hipX + 12f), R(hipY + 6f), CoatDark);                               // 허리 끈
        c.Clip = false;

        // 어깨에 내려 둔 후드 (안감이 보인다)
        c.Ellipse(shX - 4f, shY + 1f, 10f, 5f, Coat);
        c.Clip = true;
        c.Ellipse(shX - 3f, shY + 2.5f, 7f, 2.5f, Lining);
        c.Clip = false;

        SuyuHead(c, head, pose);

        // 앞팔: 우비 소매 → 황동 분사구 장갑. 등의 물통에서 호스가 손목으로
        Vector2 shoulder = new Vector2(shX + 5f, shY - 4f);
        Vector2 elbow = c.Ray(shoulder, s.arm, 9f, 6.5f, Coat);
        Vector2 hand = c.Ray(elbow, s.fore, 9f, 5.5f, CoatLit);
        c.Ellipse(shoulder.x, shoulder.y, 4f, 4f, CoatLit);
        Hose(c, tank + new Vector2(3f, -9f), hand);
        Vector2 aim = Dir(s.sword);
        c.Ellipse(hand.x, hand.y, 3.6f, 3.6f, BrassDark);
        c.Ellipse(hand.x, hand.y, 2.6f, 2.6f, Brass);
        Vector2 nozzle = hand + aim * 4f;
        c.Line(hand.x, hand.y, nozzle.x, nozzle.y, 2.6f, BrassDark);

        Finish(c);

        // 물은 테두리 뒤에 얹는다 (물에 검은 테가 둘러지지 않게)
        WaterFor(c, pose, nozzle, aim, s);
        return c;
    }

    /// <summary>등의 물통에서 손목까지 늘어진 호스 (가운데가 처진다)</summary>
    private static void Hose(PixelCanvas c, Vector2 from, Vector2 to)
    {
        Vector2 sag = Vector2.Lerp(from, to, 0.5f) + new Vector2(0f, -7f);
        Vector2 prev = from;
        for (int i = 1; i <= 8; i++)
        {
            float t = i / 8f;
            Vector2 p = (1 - t) * (1 - t) * from + 2 * (1 - t) * t * sag + t * t * to;
            c.Line(prev.x, prev.y, p.x, p.y, 2f, new Color(0.24f, 0.2f, 0.18f));
            prev = p;
        }
    }

    private static void SuyuHead(PixelCanvas c, Vector2 h, Pose pose)
    {
        // 뒷머리: 턱선까지 오는 단발 (끝이 살짝 안으로 말린다)
        c.Ellipse(h.x - 4f, h.y - 1f, 13f, 14f, HairDark);
        c.Polygon(new[] { new Vector2(h.x - 16f, h.y + 2f), new Vector2(h.x - 15f, h.y - 13f), new Vector2(h.x - 6f, h.y - 12f) }, HairDark);

        // 얼굴 + 귀
        c.Ellipse(h.x + 1f, h.y - 1f, 13f, 13.5f, Skin);
        c.Clip = true;
        c.Ellipse(h.x - 6f, h.y - 14f, 7f, 2.5f, SkinDark);
        c.Ellipse(h.x + 9f, h.y - 8f, 3f, 1.6f, new Color(1f, 0.64f, 0.6f));
        c.Clip = false;

        // 눈: 이안보다 크고 둥글다 (푸른 눈)
        int ex = R(h.x + 7f), ey = R(h.y - 4f);
        if (pose == Pose.Hit)
        {
            c.Line(ex - 2f, ey + 3f, ex + 2f, ey + 0.5f, 1f, Ink);
            c.Line(ex - 2f, ey - 2f, ex + 2f, ey + 0.5f, 1f, Ink);
            c.Ellipse(h.x + 9.5f, h.y - 10.5f, 1.8f, 2f, new Color(0.45f, 0.16f, 0.16f));
        }
        else
        {
            c.Rect(ex - 2, ey - 3, ex + 2, ey + 4, Color.white);
            c.Rect(ex - 1, ey - 3, ex + 2, ey + 4, new Color(0.1f, 0.2f, 0.34f));
            c.Rect(ex - 1, ey - 3, ex + 2, ey - 1, new Color(0.3f, 0.66f, 0.9f));   // 아래쪽 물빛
            c.Rect(ex + 1, ey + 2, ex + 2, ey + 3, Color.white);
            c.Rect(ex - 3, ey + 5, ex + 3, ey + 5, HairDark);                        // 속눈썹
            c.Rect(ex + 3, ey + 4, ex + 4, ey + 5, HairDark);
            bool fierce = pose != Pose.Idle && pose != Pose.Evade;
            c.Line(ex - 3f, ey + (fierce ? 8.5f : 8f), ex + 3f, ey + (fierce ? 7f : 8.5f), 1.2f, HairDark);
            if (fierce) c.Rect(R(h.x + 9f), R(h.y - 11f), R(h.x + 11f), R(h.y - 10f), new Color(0.5f, 0.22f, 0.24f));
            else c.Rect(R(h.x + 9f), R(h.y - 10f), R(h.x + 11f), R(h.y - 10f), new Color(0.66f, 0.38f, 0.36f));
        }

        // 앞머리: 이마를 가지런히 덮는 뱅 + 얼굴 옆으로 내려온 가닥
        c.Ellipse(h.x - 1f, h.y + 6f, 14.5f, 9.5f, Hair);
        c.Polygon(new[] { new Vector2(h.x - 2f, h.y + 10f), new Vector2(h.x + 14f, h.y + 7f), new Vector2(h.x + 13f, h.y + 2f), new Vector2(h.x + 10f, h.y + 4f), new Vector2(h.x + 7f, h.y + 1f), new Vector2(h.x + 4f, h.y + 4f), new Vector2(h.x + 1f, h.y + 1f) }, Hair);
        c.Polygon(new[] { new Vector2(h.x - 12f, h.y + 6f), new Vector2(h.x - 10f, h.y - 12f), new Vector2(h.x - 5f, h.y + 2f) }, Hair);   // 귀를 덮는 옆머리
        c.Clip = true;
        c.Ellipse(h.x + 1f, h.y + 11f, 8f, 2.6f, HairLit);   // 젖은 윤기
        c.Line(h.x + 7f, h.y + 8f, h.x + 10f, h.y + 5f, 1f, HairLit);
        c.Line(h.x - 8f, h.y + 2f, h.x - 8f, h.y - 6f, 1f, HairLit);
        c.Clip = false;

        // 물방울 모양 황동 머리핀
        Vector2 pin = new Vector2(h.x + 4f, h.y + 11f);
        c.Ellipse(pin.x, pin.y, 2.6f, 2.6f, Brass);
        c.Polygon(new[] { pin + new Vector2(-2f, 1.5f), pin + new Vector2(2f, 1.5f), pin + new Vector2(0f, 5f) }, Brass);
        c.Rect(R(pin.x - 1f), R(pin.y), R(pin.x), R(pin.y + 1f), new Color(0.6f, 0.9f, 1f));
    }

    // ─────────────────────────── 물 ───────────────────────────

    private static void WaterFor(PixelCanvas c, Pose pose, Vector2 nozzle, Vector2 aim, Stance s)
    {
        switch (pose)
        {
            case Pose.Slash:   // 물채찍: 분사구에서 앞으로 크게 휘어지는 물줄기
                Stream(c, nozzle, nozzle + new Vector2(16f, 30f), nozzle + new Vector2(46f, -12f), 5.5f, 2f);
                c.Arc(nozzle.x + 20f, nozzle.y - 4f, 26f, 1.5f, -30f, 70f, new Color(0.75f, 0.9f, 1f, 0.45f));   // 휘두른 자국
                Drops(c, nozzle + new Vector2(44f, -10f), 7, 8f, 11);
                break;
            case Pose.Thrust:  // 물대포: 곧게 뻗는 굵은 물기둥 + 끝의 물보라
                Stream(c, nozzle, nozzle + aim * 22f, nozzle + aim * 46f, 5f, 3.5f);
                Splash(c, nozzle + aim * 46f, 7f);
                break;
            case Pose.Blunt:   // 내리치는 물덩이: 머리 위에서 뭉친 물을 앞으로 내리꽂는다
                Vector2 ball = nozzle + new Vector2(14f, 4f);
                Stream(c, nozzle, nozzle + new Vector2(6f, 6f), ball, 3f, 3f);
                Blob(c, ball, 10f);
                Drops(c, ball + new Vector2(4f, -12f), 5, 7f, 23);
                break;
            case Pose.Guard:   // 물의 막: 몸 앞에 세운 둥근 물벽
                Vector2 wall = new Vector2(nozzle.x + 9f, nozzle.y - 4f);
                c.Arc(wall.x - 12f, wall.y, 22f, 5f, -58f, 58f, WaterDeep);
                c.Arc(wall.x - 12f, wall.y, 22f, 2.5f, -50f, 50f, Water);
                c.Arc(wall.x - 11f, wall.y, 23f, 1f, -30f, 40f, Foam);
                Drops(c, wall + new Vector2(2f, -20f), 4, 5f, 31);
                break;
            case Pose.Evade:   // 물보라: 발밑에서 튀어 오르는 고리
                c.Ellipse(38f, 5f, 22f, 4f, new Color(0.45f, 0.78f, 0.98f, 0.45f));
                Splash(c, new Vector2(24f, 6f), 6f);
                Splash(c, new Vector2(54f, 6f), 5f);
                Stream(c, nozzle, nozzle + aim * 10f, nozzle + aim * 18f, 2.5f, 1f);
                break;
            case Pose.Hit:     // 맞는 순간: 물줄기가 끊겨 흩어진다
                Drops(c, nozzle + new Vector2(6f, 4f), 8, 10f, 41);
                break;
            default:           // 서 있을 때: 손목을 감고 도는 작은 물고리
                // 서 있을 때: 분사구 위에 작은 물덩이가 떠서 출렁인다 (가는 물줄기로 이어진다)
                Vector2 orb = nozzle + new Vector2(5f, 11f);
                Stream(c, nozzle, nozzle + new Vector2(4f, 3f), orb, 1.6f, 1.6f);
                Blob(c, orb, 5f);
                Drops(c, orb + new Vector2(5f, -4f), 2, 3f, 7);
                break;
        }
    }

    /// <summary>베지어로 휘는 물줄기 (굵기가 a에서 b로 바뀐다) — 겉은 깊은 물색, 속은 밝게, 등줄기에 거품 빛</summary>
    private static void Stream(PixelCanvas c, Vector2 p0, Vector2 p1, Vector2 p2, float thickA, float thickB)
    {
        const int steps = 14;
        Vector2 prev = p0;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector2 p = (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
            float w = Mathf.Lerp(thickA, thickB, t);
            c.Line(prev.x, prev.y, p.x, p.y, w + 1.5f, WaterDeep);
            prev = p;
        }
        prev = p0;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector2 p = (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
            float w = Mathf.Lerp(thickA, thickB, t);
            c.Line(prev.x, prev.y, p.x, p.y, Mathf.Max(1f, w - 0.5f), Water);
            if (i % 2 == 0) c.Line(prev.x, prev.y + w * 0.3f, p.x, p.y + w * 0.3f, 1f, Foam);
            prev = p;
        }
    }

    /// <summary>둥글게 뭉친 물덩이</summary>
    private static void Blob(PixelCanvas c, Vector2 at, float r)
    {
        c.Ellipse(at.x, at.y, r + 1.5f, r, WaterDeep);
        c.Ellipse(at.x + 0.5f, at.y + 0.5f, r - 0.5f, r - 1.5f, Water);
        c.Arc(at.x, at.y, r - 2.5f, 1.2f, 70f, 160f, Foam);
        c.Ellipse(at.x + r * 0.35f, at.y + r * 0.4f, 1.6f, 1.6f, Foam);
    }

    /// <summary>위로 튀는 물보라 (왕관 모양)</summary>
    private static void Splash(PixelCanvas c, Vector2 at, float size)
    {
        for (int i = 0; i < 5; i++)
        {
            float a = 35f + i * 27.5f;
            Vector2 tip = at + Dir(a) * size * (i % 2 == 0 ? 1.2f : 0.8f);
            c.Line(at.x, at.y, tip.x, tip.y, 2f, Water);
            c.Ellipse(tip.x, tip.y, 1.4f, 1.4f, Foam);
        }
        c.Ellipse(at.x, at.y, size * 0.7f, size * 0.3f, WaterDeep);
    }

    /// <summary>흩어진 물방울 (seed로 늘 같은 자리)</summary>
    private static void Drops(PixelCanvas c, Vector2 around, int count, float spread, int seed)
    {
        System.Random rng = new System.Random(seed);
        for (int i = 0; i < count; i++)
        {
            float x = around.x + (float)(rng.NextDouble() * 2 - 1) * spread;
            float y = around.y + (float)(rng.NextDouble() * 2 - 1) * spread;
            float r = 0.9f + (float)rng.NextDouble() * 1.3f;
            c.Ellipse(x, y, r, r * 1.2f, Water);
            c.Rect(R(x), R(y + r * 0.4f), R(x), R(y + r * 0.4f), Foam);
        }
    }
}
