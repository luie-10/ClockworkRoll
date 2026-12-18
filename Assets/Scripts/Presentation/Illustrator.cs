using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 그림이 비어 있는 곳을 채우는 '자동 일러스트' — 전부 코드로 그린다 (캐릭터 = 픽셀 아트, 태엽판 = 칠한 그림).
///
///   Character(이름, 색) : 캐릭터 스프라이트 + 맞물림 포즈 7종 (오른쪽을 보는 그림, 발이 아래 가운데, 96x128)
///                        실제 그림은 SpritePainter(주인공 · 쥐)와 EnemyPainter(나머지 적)가 그린다
///                        이름으로 생김새를 고른다: 쥐 / 인형 / 경비·병정 / 거머리 / 시계공 / 종지기 / 종 / 이안 / 틱 / 그 밖의 사람
///   Portrait(화자)      : 대사창 초상화 (캐릭터 상반신을 크게)
///   CardArt(카드)       : 태엽판 그림 — 붓으로 칠한 일러스트 (CardPainter: 절단 = 휜 칼, 천공 = 시곗바늘 창, 충격 = 쇠망치,
///                        가드 = 방패, 회피 = 휘도는 바람), 등급 색 바탕, 효과의 빛
///
/// 같은 대상이면 같은 그림 (이름으로 시드를 정함) · 한 번 그린 것은 캐시.
/// 직접 그린 그림을 에셋에 넣으면 그쪽이 우선이다 (CardData.cardArt / EnemyData.sprite / 대사 초상화).
/// 에디터 메뉴 'ClockworkRoll/일러스트 굽기'로 PNG로 저장해 에셋에 연결할 수도 있다.
/// </summary>
public static class Illustrator
{
    public const int SpriteW = SpritePainter.W, SpriteH = SpritePainter.H;   // 캐릭터 스프라이트 크기 (모든 캐릭터 공통)

    public enum Pose { Idle, Slash, Thrust, Blunt, Guard, Evade, Hit }

    public class CharacterArt
    {
        public Sprite idle;
        public PoseSprites poses;
        public readonly Dictionary<Pose, Texture2D> textures = new Dictionary<Pose, Texture2D>();
    }

    private static readonly Dictionary<string, CharacterArt> characters = new Dictionary<string, CharacterArt>();
    private static readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();
    private static readonly Dictionary<CardData, Sprite> cards = new Dictionary<CardData, Sprite>();

    private static readonly Color Skin = new Color(0.93f, 0.78f, 0.64f);

    // ─────────────────────────── 캐릭터 ───────────────────────────

    public static CharacterArt Character(string name, Color tint)
    {
        string key = name + "|" + ColorUtility.ToHtmlStringRGB(tint);
        if (characters.TryGetValue(key, out CharacterArt cached)) return cached;

        CharacterArt art = new CharacterArt { poses = new PoseSprites() };
        foreach (Pose p in System.Enum.GetValues(typeof(Pose)))
        {
            Texture2D tex = DrawCharacter(name, tint, p).ToTexture(name + " " + p);
            art.textures[p] = tex;
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 64f);
            s.name = name + " " + p;
            switch (p)
            {
                case Pose.Idle:   art.idle = s; break;
                case Pose.Slash:  art.poses.slash = s; break;
                case Pose.Thrust: art.poses.thrust = s; break;
                case Pose.Blunt:  art.poses.blunt = s; break;
                case Pose.Guard:  art.poses.guard = s; break;
                case Pose.Evade:  art.poses.evade = s; break;
                case Pose.Hit:    art.poses.hit = s; break;
            }
        }
        characters[key] = art;
        return art;
    }

    /// <summary>캐릭터 한 장 (96x128). 이름으로 생김새를 고르는 일과 그리기는 EnemyPainter / SpritePainter가 한다</summary>
    public static PixelCanvas DrawCharacter(string name, Color tint, Pose pose)
    {
        return EnemyPainter.Draw(name, tint, (SpritePainter.Pose)(int)pose);   // 같은 순서의 포즈
    }

    // ─────────────────────────── 초상화 ───────────────────────────

    /// <summary>화자 초상화 (캐릭터 상반신을 3배로). '―' '???' 같은 화자는 null</summary>
    public static Sprite Portrait(string speaker, Color tint)
    {
        if (string.IsNullOrEmpty(speaker) || speaker == "―" || speaker.Contains("?")) return null;
        if (portraits.TryGetValue(speaker, out Sprite cached)) return cached;

        PixelCanvas body = DrawCharacter(speaker, tint, Pose.Idle);
        const int size = 160;
        PixelCanvas p = new PixelCanvas(size, size);

        // 바탕: 어두운 원 + 황동 테두리
        p.Ellipse(size / 2f, size / 2f, size / 2f - 2, size / 2f - 2, new Color(0.86f, 0.69f, 0.42f));
        p.Ellipse(size / 2f, size / 2f, size / 2f - 5, size / 2f - 5, new Color(0.62f, 0.45f, 0.22f));
        p.Ellipse(size / 2f, size / 2f, size / 2f - 7, size / 2f - 7, new Color(0.09f, 0.08f, 0.1f));

        // 그림에서 머리 위쪽 영역을 찾아 상반신을 확대
        int top = 0;
        for (int y = body.height - 1; y >= 0 && top == 0; y--)
            for (int x = 0; x < body.width; x++) if (body.Get(x, y).a > 0.5f) { top = y; break; }
        int cropH = 48, cropW = 52;
        int srcY = Mathf.Max(0, top - cropH + 4);
        // 머리가 그림 가운데에 있다는 보장이 없다 (인형 · 앞으로 숙인 자세) — 맨 위 24줄의 칠해진 칸 평균을 머리 가운데로 본다
        float sumX = 0f; int count = 0;
        for (int y = top; y >= Mathf.Max(0, top - 24); y--)
            for (int x = 0; x < body.width; x++) if (body.Get(x, y).a > 0.5f) { sumX += x; count++; }
        int headX = count > 0 ? Mathf.RoundToInt(sumX / count) : body.width / 2;
        int srcX = Mathf.Clamp(headX - cropW / 2, 0, body.width - cropW);
        const int scale = 3;
        PixelCanvas bust = new PixelCanvas(size, size);
        bust.Blit(body, srcX, srcY, cropW, cropH, size / 2 - cropW * scale / 2, 0, scale);

        // 둥근 틀 안쪽만 남긴다
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color c = bust.Get(x, y);
                float dx = x + 0.5f - size / 2f, dy = y + 0.5f - size / 2f;
                if (c.a > 0.5f && dx * dx + dy * dy < (size / 2f - 7) * (size / 2f - 7)) p.Set(x, y, c);
            }

        Texture2D tex = p.ToTexture("Portrait " + speaker);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        s.name = tex.name;
        portraits[speaker] = s;
        return s;
    }

    // ─────────────────────────── 태엽판 그림 ───────────────────────────
    // 그리기는 CardPainter가 한다 (붓으로 칠한 일러스트, 416x160 + 밉맵).

    private static readonly Dictionary<DiceDetail, Sprite> dice = new Dictionary<DiceDetail, Sprite>();

    /// <summary>주사위 하나의 둥근 그림 (카드 그림과 같은 붓 · 카드 면의 주사위 칸과 정보창)</summary>
    public static Sprite DieArt(DiceDetail kind)
    {
        if (dice.TryGetValue(kind, out Sprite cached) && cached != null) return cached;
        Texture2D tex = CardPainter.DrawDie(kind);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, CardPainter.DieSize, CardPainter.DieSize), new Vector2(0.5f, 0.5f), 64f);
        s.name = tex.name;
        dice[kind] = s;
        return s;
    }

    public static Sprite CardArt(CardData card)
    {
        if (card == null) return null;
        if (cards.TryGetValue(card, out Sprite cached) && cached != null) return cached;
        Texture2D tex = CardPainter.Draw(card);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, CardPainter.W, CardPainter.H), new Vector2(0.5f, 0.5f), 64f);
        s.name = tex.name;
        cards[card] = s;
        return s;
    }
}
