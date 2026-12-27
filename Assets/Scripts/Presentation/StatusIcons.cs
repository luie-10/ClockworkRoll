using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 상태이상 아이콘 (에셋 없이 코드로 그린다). 주인공 그림(SpritePainter)과 같은 방식:
/// PixelCanvas에 도형으로 그리고 → 덩어리 명암(Volume) → 색 있는 테두리(SoftOutline) → 어두운 판 위에 얹는다.
///   녹 = 녹슨 톱니 · 과열 = 불꽃 · 탄력 = 검 · 견고 = 방패 · 풀림 = 부러진 검
///   균열 = 금 간 방패 · 정지 = 번개 · 철갑 = 리벳 박힌 쇠판 · 저주 = 못 박힌 짚인형
/// 판의 테두리 색으로 종류를 구분한다: 이로운 상태 = 금색, 해로운 상태 = 보라, 녹/과열 = 주황, 철갑 = 쇠색.
/// </summary>
public static class StatusIcons
{
    /// <summary>아이콘 종류 (StatusType 6가지 + 녹 · 과열 · 저주)</summary>
    public enum Kind { Rust, Burn, Strength, Endurance, Feeble, Fragile, Paralysis, Plating, Curse }

    public const int Size = 32;

    public static Kind FromStatus(StatusType t)
    {
        switch (t)
        {
            case StatusType.Strength:  return Kind.Strength;
            case StatusType.Endurance: return Kind.Endurance;
            case StatusType.Feeble:    return Kind.Feeble;
            case StatusType.Fragile:   return Kind.Fragile;
            case StatusType.Paralysis: return Kind.Paralysis;
            default:                   return Kind.Plating;
        }
    }

    /// <summary>녹 · 과열 · 저주는 StatusType이 아니라 null</summary>
    public static StatusType? ToStatus(Kind k)
    {
        switch (k)
        {
            case Kind.Strength:  return StatusType.Strength;
            case Kind.Endurance: return StatusType.Endurance;
            case Kind.Feeble:    return StatusType.Feeble;
            case Kind.Fragile:   return StatusType.Fragile;
            case Kind.Paralysis: return StatusType.Paralysis;
            case Kind.Plating:   return StatusType.Plating;
            default:             return null;
        }
    }

    public static string Name(Kind k)
    {
        if (k == Kind.Rust) return "녹";
        if (k == Kind.Burn) return "과열";
        if (k == Kind.Curse) return "저주";
        return DiceInfo.StatusName(ToStatus(k).Value);
    }

    private static readonly Dictionary<Kind, Sprite> cache = new Dictionary<Kind, Sprite>();

    public static Sprite Get(Kind kind)
    {
        if (cache.TryGetValue(kind, out Sprite s) && s != null) return s;
        Texture2D tex = Paint(kind).ToTexture("StatusIcon_" + kind);
        s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);   // 1유닛 = 아이콘 한 장
        s.name = tex.name;
        cache[kind] = s;
        return s;
    }

    /// <summary>판 + 그림을 합친 완성 아이콘</summary>
    public static PixelCanvas Paint(Kind kind)
    {
        PixelCanvas glyph = new PixelCanvas(Size, Size);
        switch (kind)
        {
            case Kind.Strength:  Sword(glyph, false); break;
            case Kind.Feeble:    Sword(glyph, true); break;
            case Kind.Endurance: Shield(glyph, false); break;
            case Kind.Fragile:   Shield(glyph, true); break;
            case Kind.Paralysis: Bolt(glyph); break;
            case Kind.Burn:      Flame(glyph); break;
            case Kind.Plating:   Plate(glyph); break;
            case Kind.Curse:     StrawDoll(glyph); break;
            default:             RustGear(glyph); break;
        }

        PixelCanvas icon = Badge(BorderColor(kind));
        icon.Layer(glyph);
        if (kind == Kind.Paralysis) Sparks(icon);
        return icon;
    }

    /// <summary>판 테두리 색 (종류 구분)</summary>
    public static Color BorderColor(Kind kind)
    {
        switch (kind)
        {
            case Kind.Strength:
            case Kind.Endurance: return new Color(1f, 0.8f, 0.35f);
            case Kind.Rust:      return new Color(0.85f, 0.5f, 0.25f);
            case Kind.Burn:      return new Color(1f, 0.5f, 0.2f);
            case Kind.Plating:   return new Color(0.62f, 0.77f, 0.88f);
            case Kind.Curse:     return new Color(0.94f, 0.45f, 0.62f);
            default:             return new Color(0.75f, 0.55f, 1f);
        }
    }

    // ─────────────────────────── 판 ───────────────────────────

    /// <summary>모서리를 둥글게 따낸 어두운 판 + 색 테두리 두 줄 (바깥 진하게 · 안쪽 옅게)</summary>
    private static PixelCanvas Badge(Color rim)
    {
        PixelCanvas c = new PixelCanvas(Size, Size);
        Color plate = new Color(0.1f, 0.075f, 0.07f, 0.94f), plateLow = new Color(0.06f, 0.045f, 0.05f, 0.94f);
        Color rimDark = Color.Lerp(rim, Color.black, 0.45f);
        RoundRect(c, 0, 0, Size - 1, Size - 1, 3, rimDark);
        RoundRect(c, 1, 1, Size - 2, Size - 2, 2, rim);
        RoundRect(c, 2, 2, Size - 3, Size - 3, 2, plate);
        for (int y = 3; y <= 12; y++)   // 아래로 갈수록 조금씩 어두워진다 (빛이 위에서)
            c.Rect(3, y, Size - 4, y, new Color(plateLow.r, plateLow.g, plateLow.b, (12 - y) / 10f * 0.6f));
        return c;
    }

    private static void RoundRect(PixelCanvas c, int x0, int y0, int x1, int y1, int r, Color col)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int dx = Mathf.Max(0, Mathf.Max(x0 + r - x, x - (x1 - r)));
                int dy = Mathf.Max(0, Mathf.Max(y0 + r - y, y - (y1 - r)));
                if (dx * dx + dy * dy <= r * r) c.Set(x, y, col);
            }
    }

    private static void Finish(PixelCanvas c)
    {
        c.Volume();
        c.SoftOutline(SpritePainter.Ink);
    }

    // ─────────────────────────── 그림 ───────────────────────────

    /// <summary>탄력 = 비스듬히 선 검 / 풀림 = 가운데가 부러진 빛바랜 검</summary>
    private static void Sword(PixelCanvas c, bool broken)
    {
        Color blade = broken ? new Color(0.6f, 0.58f, 0.68f) : SpritePainter.Steel;
        Color bladeLit = broken ? new Color(0.78f, 0.76f, 0.86f) : new Color(0.97f, 0.98f, 1f);
        Color bladeDark = broken ? new Color(0.4f, 0.37f, 0.5f) : SpritePainter.SteelDark;
        Color guard = broken ? new Color(0.55f, 0.45f, 0.62f) : SpritePainter.Brass;
        Color grip = broken ? new Color(0.33f, 0.24f, 0.32f) : new Color(0.45f, 0.27f, 0.15f);

        Vector2 hilt = new Vector2(10.5f, 10.5f);
        Vector2 dir = new Vector2(1f, 1f).normalized, side = new Vector2(-dir.y, dir.x);
        float len = broken ? 11.5f : 17f;
        Vector2 end = hilt + dir * len;

        // 칼날 (아래 반쪽은 그늘, 위 반쪽 · 가운데 줄은 빛)
        c.Polygon(new[] { hilt + side * 2.6f, end + side * 2.6f, end + dir * (broken ? 0f : 4f), end - side * 2.6f, hilt - side * 2.6f }, blade);
        c.Clip = true;
        c.Polygon(new[] { hilt - side * 0.2f, end - side * 0.2f + dir * (broken ? 0f : 3f), end - side * 2.8f, hilt - side * 2.8f }, bladeDark);
        c.Line(hilt.x + side.x * 1.1f, hilt.y + side.y * 1.1f, end.x + side.x * 1.1f, end.y + side.y * 1.1f, 1f, bladeLit);
        c.Clip = false;

        if (broken)
        {
            // 부러진 끝을 톱니처럼 따내고, 떨어져 나간 조각이 비껴 떠 있다
            c.EraseEllipse(end.x + 1f, end.y - 1f, 1.6f, 1.6f);
            Vector2 a = end + dir * 2.5f + side * 2.2f, d2 = new Vector2(0.7f, 1f).normalized, s2 = new Vector2(-d2.y, d2.x);
            c.Polygon(new[] { a + s2 * 2.4f, a + d2 * 3.5f + s2 * 2.4f, a + d2 * 6.5f, a + d2 * 3.5f - s2 * 2.4f, a - s2 * 2.4f }, blade);
            c.Clip = true;
            c.Polygon(new[] { a, a + d2 * 6.5f, a + d2 * 3.5f - s2 * 2.6f, a - s2 * 2.6f }, bladeDark);
            c.Clip = false;
        }

        // 날밑 · 손잡이 · 끝 장식
        c.Line(hilt.x - 5f, hilt.y + 5f, hilt.x + 5f, hilt.y - 5f, 3.4f, guard);
        c.Line(hilt.x - 1f, hilt.y - 1f, hilt.x - 5.5f, hilt.y - 5.5f, 3f, grip);
        c.Ellipse(hilt.x - 6.5f, hilt.y - 6.5f, 2.3f, 2.3f, guard);
        Finish(c);
    }

    /// <summary>견고 = 황동 테 방패 / 균열 = 금 가고 이가 빠진 빛바랜 방패</summary>
    private static void Shield(PixelCanvas c, bool cracked)
    {
        Color rim = cracked ? new Color(0.55f, 0.47f, 0.62f) : SpritePainter.Brass;
        Color face = cracked ? new Color(0.42f, 0.36f, 0.56f) : new Color(0.22f, 0.36f, 0.62f);
        Color faceLit = cracked ? new Color(0.55f, 0.48f, 0.7f) : new Color(0.33f, 0.5f, 0.78f);
        Color boss = cracked ? new Color(0.68f, 0.6f, 0.75f) : new Color(1f, 0.85f, 0.45f);

        Vector2[] outer = { new Vector2(5f, 27f), new Vector2(27f, 27f), new Vector2(27f, 16f), new Vector2(16f, 4f), new Vector2(5f, 16f) };
        Vector2[] inner = { new Vector2(8f, 24.5f), new Vector2(24f, 24.5f), new Vector2(24f, 16f), new Vector2(16f, 7.5f), new Vector2(8f, 16f) };
        c.Polygon(outer, rim);
        c.Polygon(inner, face);
        c.Clip = true;
        c.Polygon(new[] { new Vector2(8f, 24.5f), new Vector2(15.5f, 24.5f), new Vector2(15.5f, 7f), new Vector2(8f, 16f) }, faceLit);   // 왼쪽 면이 밝다
        c.Rect(15, 8, 16, 24, rim);    // 가운데 띠
        c.Rect(8, 17, 24, 18, rim);
        c.Clip = false;
        c.Ellipse(16f, 17.5f, 3f, 3f, boss);   // 가운데 징

        if (cracked)
        {
            c.EraseEllipse(26.5f, 26.5f, 3.2f, 3.2f);   // 이 빠진 모서리
            Color crack = new Color(0.12f, 0.07f, 0.16f);
            c.Clip = true;
            c.Line(19f, 26f, 17f, 21f, 1.2f, crack);
            c.Line(17f, 21f, 20f, 16f, 1.2f, crack);
            c.Line(20f, 16f, 16.5f, 11f, 1.2f, crack);
            c.Line(20f, 16f, 23.5f, 14f, 1f, crack);
            c.Clip = false;
        }
        Finish(c);
    }

    /// <summary>정지 = 번개</summary>
    private static void Bolt(PixelCanvas c)
    {
        Color yellow = new Color(1f, 0.86f, 0.25f), core = new Color(1f, 0.98f, 0.82f);
        c.Polygon(new[]
        {
            new Vector2(19f, 29f), new Vector2(8f, 15f), new Vector2(15f, 15f), new Vector2(11f, 3f),
            new Vector2(25f, 19f), new Vector2(17.5f, 19f), new Vector2(23f, 29f),
        }, yellow);
        c.Clip = true;
        c.Line(19.5f, 27f, 12f, 16.5f, 1.4f, core);
        c.Line(16f, 16.5f, 13f, 7f, 1.2f, core);
        c.Clip = false;
        Finish(c);
    }

    /// <summary>번개 주위로 튀는 불티 (테두리 없이 판 위에 바로)</summary>
    private static void Sparks(PixelCanvas c)
    {
        Color spark = new Color(1f, 0.95f, 0.6f, 0.9f);
        c.Line(5f, 24f, 7f, 22f, 1f, spark);
        c.Line(26f, 9f, 28f, 7f, 1f, spark);
        c.Set(6, 9, spark);
        c.Set(27, 23, spark);
    }

    /// <summary>과열 = 세 겹 불꽃 (빨강 → 주황 → 노랑 → 흰 심)</summary>
    private static void Flame(PixelCanvas c)
    {
        Color red = new Color(0.85f, 0.2f, 0.15f), orange = new Color(1f, 0.52f, 0.16f), yellow = new Color(1f, 0.85f, 0.3f), white = new Color(1f, 0.98f, 0.85f);
        c.Ellipse(16f, 11f, 10f, 8f, red);
        c.Polygon(new[] { new Vector2(6.5f, 12f), new Vector2(8f, 21f), new Vector2(12f, 17f), new Vector2(15f, 29f), new Vector2(19.5f, 19f), new Vector2(23.5f, 24f), new Vector2(25.5f, 12f) }, red);
        c.Clip = true;
        c.Ellipse(16f, 10.5f, 7.5f, 6.5f, orange);
        c.Polygon(new[] { new Vector2(9f, 11f), new Vector2(11f, 17f), new Vector2(13.5f, 14f), new Vector2(15.5f, 24f), new Vector2(19f, 15f), new Vector2(22f, 18f), new Vector2(23f, 11f) }, orange);
        c.Ellipse(16f, 9.5f, 4.5f, 4.5f, yellow);
        c.Polygon(new[] { new Vector2(12f, 10f), new Vector2(16f, 19f), new Vector2(20f, 10f) }, yellow);
        c.Ellipse(16f, 8.5f, 2.2f, 2.8f, white);
        c.Clip = false;
        Finish(c);
    }

    /// <summary>철갑 = 이음매와 리벳이 있는 쇠판</summary>
    private static void Plate(PixelCanvas c)
    {
        Color steel = new Color(0.6f, 0.68f, 0.76f), lit = new Color(0.82f, 0.88f, 0.94f), dark = new Color(0.36f, 0.42f, 0.5f);
        c.Polygon(new[] { new Vector2(6f, 27f), new Vector2(26f, 27f), new Vector2(27f, 23f), new Vector2(26f, 6f), new Vector2(6f, 6f), new Vector2(5f, 23f) }, steel);
        c.Clip = true;
        c.Polygon(new[] { new Vector2(5f, 27f), new Vector2(12f, 27f), new Vector2(5f, 20f) }, lit);   // 왼쪽 위 반사
        c.Rect(5, 15, 27, 16, dark);   // 이음매
        c.Rect(5, 17, 27, 17, lit);
        c.Clip = false;
        foreach (Vector2 p in new[] { new Vector2(9f, 23f), new Vector2(23f, 23f), new Vector2(9f, 10f), new Vector2(23f, 10f) })
        {
            c.Ellipse(p.x, p.y, 1.9f, 1.9f, dark);
            c.Ellipse(p.x - 0.4f, p.y + 0.4f, 1.1f, 1.1f, lit);
        }
        Finish(c);
    }

    /// <summary>저주 = 가슴에 못이 박힌 짚인형 (붉은 실로 묶었다)</summary>
    private static void StrawDoll(PixelCanvas c)
    {
        Color straw = new Color(0.88f, 0.7f, 0.4f), lit = new Color(1f, 0.88f, 0.6f), dark = new Color(0.58f, 0.38f, 0.2f), red = new Color(0.85f, 0.16f, 0.3f);
        c.Line(5f, 18f, 27f, 18f, 5f, straw);                     // 두 팔
        c.Line(13f, 12f, 10f, 4f, 5f, straw);                     // 두 다리
        c.Line(19f, 12f, 22f, 4f, 5f, straw);
        c.Line(16f, 21f, 16f, 11f, 8f, straw);
        c.Ellipse(16f, 25f, 5.2f, 4.8f, straw);
        c.Clip = true;
        c.Ellipse(14f, 26.5f, 2.4f, 2f, lit);
        c.Line(5f, 16.4f, 12f, 16.4f, 1f, dark);                 // 짚 결
        c.Line(20f, 16.4f, 27f, 16.4f, 1f, dark);
        c.Line(14f, 20f, 13.5f, 11f, 1f, dark);
        c.Line(12f, 11f, 9.5f, 4f, 1f, lit);
        c.Line(20.5f, 11f, 22.5f, 4f, 1f, dark);
        c.Rect(7, 15, 8, 21, red);                                   // 묶은 실
        c.Rect(24, 15, 25, 21, red);
        c.Rect(11, 20, 21, 21, red);
        c.Rect(13, 25, 14, 26, SpritePainter.Ink);                   // 눈
        c.Rect(18, 25, 19, 26, SpritePainter.Ink);
        c.Clip = false;
        Finish(c);
        c.Line(16.5f, 15f, 22f, 20.5f, 1.8f, SpritePainter.SteelDark);   // 못
        c.Ellipse(22.5f, 21f, 2.2f, 2.2f, SpritePainter.Steel);
        c.Ellipse(16f, 14.5f, 1.8f, 1.8f, red);
    }

    /// <summary>녹 = 녹이 번진 톱니</summary>
    private static void RustGear(PixelCanvas c)
    {
        Color iron = new Color(0.55f, 0.5f, 0.46f), rust = new Color(0.78f, 0.39f, 0.17f), rustDark = new Color(0.5f, 0.22f, 0.1f);
        Vector2 o = new Vector2(16f, 16f);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f + 10f;
            Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            c.Line(o.x + d.x * 7f, o.y + d.y * 7f, o.x + d.x * 10.5f, o.y + d.y * 10.5f, 4f, iron);
        }
        c.Ellipse(o.x, o.y, 8.5f, 8.5f, iron);
        c.Clip = true;
        // 녹 얼룩 (번지듯 겹친 덩어리)
        c.Ellipse(20f, 20f, 4.5f, 3.5f, rust);
        c.Ellipse(22.5f, 15f, 3f, 3.5f, rust);
        c.Ellipse(11f, 11.5f, 3.5f, 2.6f, rust);
        c.Ellipse(21f, 18f, 1.8f, 1.8f, rustDark);
        c.Ellipse(10.5f, 11f, 1.6f, 1.2f, rustDark);
        c.Clip = false;
        c.EraseEllipse(o.x, o.y, 3.2f, 3.2f);   // 축 구멍
        c.Line(19.5f, 10f, 20f, 5.5f, 1.4f, rust);   // 흘러내린 녹물
        Finish(c);
    }
}
