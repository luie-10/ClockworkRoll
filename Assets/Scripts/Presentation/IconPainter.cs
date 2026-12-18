using System;
using System.Collections.Generic;

/// <summary>
/// 코드로 문양을 그리는 작은 붓 (에셋 없이). 도형을 거리 함수(SDF)로 정의해서 가장자리가 매끈하다.
///
/// 좌표: 가운데가 (0,0), 오른쪽 +x, 위쪽 +y, 그림 전체가 -1 ~ 1.
/// 결과는 불투명도(0~1) 배열 — 흰색 문양으로 만들어 두고 쓰는 쪽에서 색을 입힌다 (Image.color).
/// UnityEngine을 쓰지 않으므로 에디터 밖에서도 그대로 그려 볼 수 있다. 스프라이트로 바꾸는 건 RouteIcons가 한다.
///
/// 새 문양은 Draw()의 switch에 추가한다.
/// </summary>
public class IconPainter
{
    public delegate float Sdf(float x, float y);

    public readonly int Size;
    /// <summary>불투명도. [y * Size + x], y = 0이 맨 아래 줄</summary>
    public readonly float[] Alpha;

    private float tx, ty, cos = 1f, sin, scale = 1f;

    public IconPainter(int size)
    {
        Size = size;
        Alpha = new float[size * size];
    }

    // ─────────────────────────── 문양 목록 ───────────────────────────

    public const string Fight = "fight", Elite = "elite", Rest = "rest", Event = "event", Remove = "remove",
                        Treasure = "treasure", Boss = "boss", Start = "start", Gear = "gear", GearSmall = "gear-small", ClockFace = "clock";

    // 시작 화면 메뉴 그림
    public const string Book = "book", Wrench = "wrench", Trophy = "trophy";

    // 부품 (RunItems) 그림
    public const string ItemSpring = "item-spring", ItemBarrel = "item-barrel", ItemCog = "item-cog", ItemPlate = "item-plate",
                        ItemOilCan = "item-oilcan", ItemMedkit = "item-medkit", ItemWhetstone = "item-whetstone",
                        ItemCoil = "item-coil", ItemRustOil = "item-rustoil",
                        ItemSun = "item-sun", ItemMoon = "item-moon", ItemLens = "item-lens", ItemLamp = "item-lamp",
                        ItemDew = "item-dew", ItemRooster = "item-rooster", ItemOwl = "item-owl", ItemNecklace = "item-necklace",
                        ItemCrackedLens = "item-cracked-lens", ItemGlove = "item-glove", ItemBoiler = "item-boiler",
                        // 같은 그림을 나눠 쓰던 부품들의 전용 그림
                        ItemPocketWatch = "item-pocket-watch", ItemHeart = "item-heart", ItemShield = "item-shield",
                        ItemHourglass = "item-hourglass", ItemCards = "item-cards", ItemFang = "item-fang", ItemPouch = "item-pouch",
                        ItemKey = "item-key", ItemCapacitor = "item-capacitor", ItemHammer = "item-hammer", ItemWeight = "item-weight",
                        ItemSilverBell = "item-silver-bell",
                        // 새 부품
                        ItemAcid = "item-acid", ItemValve = "item-valve", ItemPendulum = "item-pendulum", ItemLightningRod = "item-lightning-rod",
                        ItemRivet = "item-rivet", ItemCrank = "item-crank", ItemSpider = "item-spider", ItemAlarm = "item-alarm";

    public static readonly string[] ItemIcons =
    {
        ItemSpring, ItemBarrel, ItemCog, ItemPlate, ItemOilCan, ItemMedkit, ItemWhetstone, ItemCoil, ItemRustOil,
        ItemSun, ItemMoon, ItemLens, ItemLamp, ItemDew, ItemRooster, ItemOwl, ItemNecklace, ItemCrackedLens, ItemGlove, ItemBoiler,
        ItemPocketWatch, ItemHeart, ItemShield, ItemHourglass, ItemCards, ItemFang, ItemPouch, ItemKey, ItemCapacitor, ItemHammer,
        ItemWeight, ItemSilverBell, ItemAcid, ItemValve, ItemPendulum, ItemLightningRod, ItemRivet, ItemCrank, ItemSpider, ItemAlarm,
    };

    public static float[] Draw(string kind, int size)
    {
        IconPainter p = new IconPainter(size);
        switch (kind)
        {
            case Fight:     p.CrossedSwords(); break;
            case Elite:     p.HornedSkull(); break;
            case Rest:      p.Lantern(); break;
            case Event:     p.KeyholeDoor(); break;
            case Remove:    p.BrokenGear(); break;
            case Treasure:  p.Chest(); break;
            case Boss:      p.Bell(); break;
            case Start:     p.Chevrons(); break;
            case Gear:      p.GearWheel(12, 0.74f, 0.2f, true); break;
            case GearSmall: p.GearWheel(8, 0.68f, 0.24f, false); break;
            case ClockFace: p.Clock(); break;
            case Book:      p.OpenBook(); break;
            case Wrench:    p.Spanner(); break;
            case Trophy:    p.Cup(); break;

            case ItemSpring:    p.Mainspring(); break;
            case ItemBarrel:    p.SpringBarrel(); break;
            case ItemCog:       p.BrassCog(); break;
            case ItemPlate:     p.PatchedPlate(); break;
            case ItemOilCan:    p.OilCan(); break;
            case ItemMedkit:    p.Medkit(); break;
            case ItemWhetstone: p.Whetstone(); break;
            case ItemCoil:      p.CoilSpring(); break;
            case ItemRustOil:   p.RustOilFlask(); break;
            case ItemSun:       p.Sun(); break;
            case ItemMoon:      p.Moon(); break;
            case ItemLens:      p.Lens(); break;
            case ItemLamp:      p.OilLamp(); break;
            case ItemDew:       p.DewBottle(); break;
            case ItemRooster:   p.Rooster(); break;
            case ItemOwl:       p.OwlGoggles(); break;
            case ItemNecklace:  p.CogNecklace(); break;
            case ItemCrackedLens: p.CrackedLens(); break;
            case ItemGlove:     p.OilGlove(); break;
            case ItemBoiler:    p.Boiler(); break;

            case ItemPocketWatch:  p.PocketWatch(); break;
            case ItemHeart:        p.ClockHeart(); break;
            case ItemShield:       p.RustyShield(); break;
            case ItemHourglass:    p.Hourglass(); break;
            case ItemCards:        p.CardFan(); break;
            case ItemFang:         p.Fang(); break;
            case ItemPouch:        p.Pouch(); break;
            case ItemKey:          p.WindingKey(); break;
            case ItemCapacitor:    p.Capacitor(); break;
            case ItemHammer:       p.BellHammer(); break;
            case ItemWeight:       p.Weight(); break;
            case ItemSilverBell:   p.SleighBell(); break;
            case ItemAcid:         p.AcidFlask(); break;
            case ItemValve:        p.SteamValve(); break;
            case ItemPendulum:     p.Pendulum(); break;
            case ItemLightningRod: p.LightningRod(); break;
            case ItemRivet:        p.PatchRivet(); break;
            case ItemCrank:        p.Crank(); break;
            case ItemSpider:       p.ClockSpider(); break;
            case ItemAlarm:        p.AlarmClock(); break;
        }
        return p.Alpha;
    }

    // ── 등잔: 납작한 기름 접시 + 심지의 불꽃 + 손잡이 ──
    private void OilLamp()
    {
        Fill(Box(-0.05f, -0.42f, 0.62f, 0.2f, 0.18f));                            // 접시 몸통
        Fill(Poly(0.4f, -0.34f, 0.8f, -0.14f, 0.74f, -0.06f, 0.36f, -0.2f));      // 심지 주둥이
        Fill(Ring(-0.72f, -0.38f, 0.17f, 0.055f));                                 // 손잡이
        Fill(Box(-0.05f, -0.7f, 0.36f, 0.08f, 0.03f));                             // 받침
        Cut(Seg(-0.5f, -0.38f, 0.38f, -0.38f, 0.026f));                            // 띠
        // 불꽃 (심지 끝에 붙어 위로 타오른다)
        Fill(Circle(0.74f, 0.04f, 0.16f));
        Fill(Poly(0.6f, 0.1f, 0.88f, 0.1f, 0.72f, 0.66f));
        Cut(Circle(0.74f, 0.03f, 0.065f));
        Cut(Poly(0.68f, 0.06f, 0.8f, 0.06f, 0.74f, 0.28f));
    }

    // ── 새벽 이슬병: 길쭉한 유리 약병 (반쯤 찬 물 + 물 위의 해) + 병에 맺힌 이슬 ──
    private void DewBottle()
    {
        Fill(Box(-0.2f, -0.24f, 0.32f, 0.6f, 0.26f));      // 길쭉한 몸통
        Fill(Box(-0.2f, 0.48f, 0.14f, 0.14f, 0.02f));      // 목
        Fill(Box(-0.2f, 0.7f, 0.21f, 0.09f, 0.03f));       // 마개
        Cut(Box(-0.2f, -0.24f, 0.21f, 0.49f, 0.18f));      // 유리 속
        Fill(Box(-0.2f, -0.52f, 0.21f, 0.21f, 0.18f));     // 반쯤 찬 이슬물
        Fill(Seg(-0.41f, -0.31f, 0.01f, -0.31f, 0.02f));
        Fill(Circle(-0.2f, -0.06f, 0.11f));                // 물 위로 떠오르는 해
        for (int i = 0; i < 5; i++)
        {
            float a = (float)Math.PI * (0.1f + 0.2f * i);
            Fill(Seg(-0.2f + (float)Math.Cos(a) * 0.15f, -0.06f + (float)Math.Sin(a) * 0.15f,
                     -0.2f + (float)Math.Cos(a) * 0.22f, -0.06f + (float)Math.Sin(a) * 0.22f, 0.022f));
        }
        Drop(0.42f, 0.2f, 0.13f);                          // 바깥에 맺힌 이슬
        Drop(0.62f, -0.46f, 0.1f);
    }

    // ── 수탉 태엽 인형: 볏 · 부리 · 턱살이 달린 머리와 몸통 + 등의 태엽 열쇠 ──
    private void Rooster()
    {
        Fill(Circle(-0.05f, -0.32f, 0.46f));                                       // 몸통
        Fill(Circle(0.26f, 0.22f, 0.26f));                                         // 머리
        Fill(Seg(0.12f, -0.02f, 0.2f, 0.12f, 0.17f));                              // 목
        Fill(Circle(0.14f, 0.52f, 0.1f));                                          // 볏
        Fill(Circle(0.3f, 0.56f, 0.11f));
        Fill(Circle(0.45f, 0.5f, 0.09f));
        Fill(Poly(0.48f, 0.28f, 0.76f, 0.2f, 0.48f, 0.12f));                       // 부리
        Fill(Circle(0.42f, 0.0f, 0.075f));                                         // 턱살
        Cut(Circle(0.3f, 0.26f, 0.055f));                                          // 눈
        Fill(Poly(-0.44f, -0.12f, -0.86f, 0.32f, -0.7f, -0.02f, -0.92f, 0.06f, -0.5f, -0.36f));   // 꽁지
        Cut(Seg(-0.32f, -0.42f, 0.14f, -0.42f, 0.03f));                            // 날개 선
        Fill(Seg(-0.18f, -0.78f, -0.18f, -0.92f, 0.045f));                         // 다리 + 받침
        Fill(Seg(0.08f, -0.78f, 0.08f, -0.92f, 0.045f));
        Fill(Box(-0.05f, -0.94f, 0.36f, 0.05f, 0.02f));
        // 등의 태엽 열쇠
        Cut(Seg(-0.3f, -0.12f, -0.52f, 0.12f, 0.1f));
        Fill(Seg(-0.3f, -0.12f, -0.52f, 0.12f, 0.04f));
        Fill(Ring(-0.6f, 0.2f, 0.1f, 0.04f));
    }

    // ── 올빼미 렌즈: 두 눈 고글 + 귀깃 + 부리 (밤을 보는 눈) ──
    private void OwlGoggles()
    {
        Fill(Poly(-0.72f, 0.3f, -0.52f, 0.78f, -0.34f, 0.4f));                    // 귀깃
        Fill(Poly(0.72f, 0.3f, 0.52f, 0.78f, 0.34f, 0.4f));
        Fill(Circle(-0.4f, 0.02f, 0.4f));                                          // 렌즈 테
        Fill(Circle(0.4f, 0.02f, 0.4f));
        Cut(Circle(-0.4f, 0.02f, 0.28f));                                          // 유리
        Cut(Circle(0.4f, 0.02f, 0.28f));
        Fill(Circle(-0.4f, 0.02f, 0.12f));                                         // 눈동자
        Fill(Circle(0.4f, 0.02f, 0.12f));
        Cut(Circle(-0.36f, 0.07f, 0.04f));                                         // 눈빛
        Cut(Circle(0.44f, 0.07f, 0.04f));
        Fill(Poly(-0.1f, -0.3f, 0.1f, -0.3f, 0f, -0.56f));                         // 부리
        Fill(Seg(-0.86f, 0.02f, -0.96f, 0.02f, 0.05f));                            // 끈
        Fill(Seg(0.86f, 0.02f, 0.96f, 0.02f, 0.05f));
    }

    // ── 톱니 목걸이: 늘어진 사슬 + 아래에 매달린 작은 톱니 ──
    private void CogNecklace()
    {
        for (int i = 0; i <= 10; i++)                       // 사슬: 위로 벌어진 호를 따라 고리
        {
            float a = (float)Math.PI * (1.08f + 0.84f * i / 10f);
            float x = (float)Math.Cos(a) * 0.78f, y = 0.42f + (float)Math.Sin(a) * 0.62f;
            Fill(Ring(x, y + 0.1f, 0.065f, 0.026f));
        }
        Fill(Seg(0f, -0.14f, 0f, -0.3f, 0.035f));           // 고리 → 톱니
        // 톱니 (가운데 아래)
        for (int i = 0; i < 8; i++)
        {
            Transform(0f, -0.58f, i * 45f);
            Fill(Box(0f, 0.3f, 0.07f, 0.09f, 0.02f));
        }
        Reset();
        Fill(Circle(0f, -0.58f, 0.3f));
        Cut(Circle(0f, -0.58f, 0.1f));
        Cut(Ring(0f, -0.58f, 0.2f, 0.022f));
    }

    // ── 금 간 돋보기: 유리가 찬 렌즈 + 번개처럼 갈라진 금 + 손잡이 ──
    private void CrackedLens()
    {
        Fill(Circle(-0.14f, 0.14f, 0.58f));                                        // 렌즈 (테 + 유리)
        Cut(Ring(-0.14f, 0.14f, 0.46f, 0.025f));                                   // 테와 유리 사이
        Cut(Seg(-0.52f, 0.5f, -0.24f, 0.22f, 0.032f));                            // 금
        Cut(Seg(-0.24f, 0.22f, -0.3f, 0.02f, 0.032f));
        Cut(Seg(-0.3f, 0.02f, 0.04f, -0.2f, 0.032f));
        Cut(Seg(-0.24f, 0.22f, 0.1f, 0.34f, 0.026f));
        Fill(Seg(0.3f, -0.3f, 0.82f, -0.82f, 0.1f));                               // 손잡이
        Fill(Box(0.3f, -0.3f, 0.12f, 0.06f, 0.02f), 0f);
    }

    // ── 기름 먹인 장갑: 손가락 넷 + 엄지 + 손목 띠 + 떨어지는 기름 ──
    private void OilGlove()
    {
        Fill(Box(-0.1f, -0.16f, 0.4f, 0.36f, 0.14f));                             // 손바닥
        Fill(Seg(-0.4f, 0.08f, -0.42f, 0.52f, 0.1f));                              // 손가락
        Fill(Seg(-0.18f, 0.12f, -0.18f, 0.72f, 0.1f));
        Fill(Seg(0.04f, 0.12f, 0.06f, 0.66f, 0.1f));
        Fill(Seg(0.24f, 0.08f, 0.28f, 0.46f, 0.09f));
        Fill(Seg(0.24f, -0.22f, 0.56f, 0.04f, 0.1f));                              // 엄지
        Fill(Box(-0.1f, -0.66f, 0.44f, 0.14f, 0.04f));                             // 손목 띠
        Cut(Seg(-0.5f, -0.66f, 0.3f, -0.66f, 0.026f));
        Cut(Seg(-0.29f, 0.2f, -0.29f, 0.0f, 0.02f));                               // 손가락 사이 주름
        Cut(Seg(-0.07f, 0.2f, -0.07f, 0.0f, 0.02f));
        Cut(Seg(0.15f, 0.2f, 0.15f, 0.0f, 0.02f));
        Drop(0.74f, -0.72f, 0.1f);                                                 // 기름 방울
    }

    // ── 달군 보일러: 리벳 박힌 통 + 압력계 + 아래의 불꽃 + 증기 ──
    private void Boiler()
    {
        Fill(Box(-0.08f, -0.08f, 0.52f, 0.5f, 0.2f));                             // 통
        Cut(Seg(-0.52f, 0.18f, 0.36f, 0.18f, 0.026f));                             // 이음매
        Cut(Seg(-0.52f, -0.34f, 0.36f, -0.34f, 0.026f));
        for (int i = 0; i < 4; i++) Cut(Circle(-0.4f + i * 0.21f, 0.3f, 0.035f)); // 리벳
        Fill(Circle(0.5f, 0.52f, 0.22f));                                          // 압력계
        Cut(Circle(0.5f, 0.52f, 0.14f));
        Fill(Seg(0.5f, 0.52f, 0.58f, 0.62f, 0.025f));
        Fill(Seg(0.3f, 0.38f, 0.4f, 0.44f, 0.05f));
        // 아래의 불꽃 셋
        Fill(Poly(-0.52f, -0.96f, -0.28f, -0.96f, -0.4f, -0.64f));
        Fill(Poly(-0.21f, -0.96f, 0.05f, -0.96f, -0.08f, -0.6f));
        Fill(Poly(0.12f, -0.96f, 0.36f, -0.96f, 0.24f, -0.64f));
        // 증기
        Fill(Seg(-0.3f, 0.5f, -0.34f, 0.68f, 0.045f));
        Fill(Seg(-0.34f, 0.68f, -0.26f, 0.84f, 0.045f));
    }

    // ── 해: 둥근 해 + 여덟 갈래 빛살 (아침 부품) ──
    private void Sun()
    {
        Fill(Circle(0f, 0f, 0.4f));
        for (int i = 0; i < 8; i++)
        {
            float a = i * (float)Math.PI / 4f;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            Fill(Seg(c * 0.56f, s * 0.56f, c * 0.86f, s * 0.86f, 0.06f));
        }
    }

    // ── 달: 초승달 + 작은 별 (밤 부품) ──
    private void Moon()
    {
        Fill(Circle(-0.08f, 0f, 0.72f));
        Cut(Circle(0.26f, 0.16f, 0.6f));
        Fill(Circle(0.56f, -0.42f, 0.09f));
        Fill(Circle(0.7f, 0.5f, 0.06f));
    }

    // ── 렌즈: 둥근 렌즈테 + 손잡이 + 반짝임 ──
    private void Lens()
    {
        Fill(Ring(-0.14f, 0.14f, 0.5f, 0.08f));
        Fill(Seg(0.24f, -0.24f, 0.78f, -0.78f, 0.1f));
        Fill(Seg(-0.4f, 0.3f, -0.26f, 0.46f, 0.045f));
    }

    // ─────────────────────────── 부품 그림 (2) ───────────────────────────

    // ── 녹슨 회중시계: 용두 · 고리 달린 시계 + 눈금 · 바늘 + 녹으로 이 빠진 테 ──
    private void PocketWatch()
    {
        Fill(Ring(0f, 0.86f, 0.12f, 0.045f));
        Fill(Box(0f, 0.66f, 0.1f, 0.1f, 0.02f));
        Fill(Circle(0f, -0.1f, 0.66f));
        Cut(Circle(0f, -0.1f, 0.53f));
        for (int i = 0; i < 4; i++)
        {
            Transform(0f, -0.1f, i * 90f);
            Fill(Box(0f, 0.42f, 0.03f, 0.07f, 0f));
        }
        Reset();
        Fill(Seg(0f, -0.1f, 0f, 0.28f, 0.045f));
        Fill(Seg(0f, -0.1f, 0.24f, -0.26f, 0.045f));
        Fill(Circle(0f, -0.1f, 0.07f));
        Cut(Circle(0.5f, -0.52f, 0.09f));
        Cut(Circle(-0.6f, 0.16f, 0.06f));
    }

    // ── 태엽 심장: 하트 + 가운데 톱니 + 옆에 꽂힌 태엽 열쇠 ──
    private void ClockHeart()
    {
        Fill(Seg(0.46f, 0.2f, 0.78f, 0.5f, 0.05f));
        Fill(Ring(0.84f, 0.58f, 0.11f, 0.045f));
        Fill(Circle(-0.3f, 0.2f, 0.36f));
        Fill(Circle(0.3f, 0.2f, 0.36f));
        Fill(Poly(-0.64f, 0.08f, 0.64f, 0.08f, 0f, -0.78f));
        for (int i = 0; i < 6; i++)
        {
            Transform(0f, 0.02f, i * 60f);
            Cut(Box(0f, 0.24f, 0.045f, 0.06f, 0f));
        }
        Reset();
        Cut(Ring(0f, 0.02f, 0.17f, 0.035f));
        Cut(Circle(0f, 0.02f, 0.05f));
    }

    // ── 녹슨 방패: 둥근 방패 + 가운데 징 + 녹으로 뚫린 구멍 ──
    private void RustyShield()
    {
        Fill(Circle(0f, 0f, 0.8f));
        Cut(Ring(0f, 0f, 0.62f, 0.03f));
        Cut(Circle(0f, 0f, 0.27f));
        Fill(Circle(0f, 0f, 0.19f));
        Cut(Circle(0.44f, 0.46f, 0.1f));
        Cut(Circle(-0.5f, -0.38f, 0.08f));
        Cut(Circle(0.2f, -0.62f, 0.06f));
        Cut(Circle(-0.34f, 0.3f, 0.05f));
    }

    // ── 깨진 모래시계: 위아래 받침 + 기둥 + 모래 + 유리의 금 ──
    private void Hourglass()
    {
        Fill(Box(0f, 0.84f, 0.62f, 0.08f, 0.03f));
        Fill(Box(0f, -0.84f, 0.62f, 0.08f, 0.03f));
        Fill(Seg(-0.56f, -0.8f, -0.56f, 0.8f, 0.04f));
        Fill(Seg(0.56f, -0.8f, 0.56f, 0.8f, 0.04f));
        Fill(Poly(-0.44f, 0.74f, 0.44f, 0.74f, 0.08f, 0f, 0.44f, -0.74f, -0.44f, -0.74f, -0.08f, 0f));
        Cut(Poly(-0.35f, 0.66f, 0.35f, 0.66f, 0.03f, 0.03f, 0.35f, -0.66f, -0.35f, -0.66f, -0.03f, 0.03f));
        Fill(Poly(-0.35f, -0.66f, 0.35f, -0.66f, 0f, -0.3f));               // 아래에 쌓인 모래
        Fill(Poly(-0.2f, 0.3f, 0.2f, 0.3f, 0.02f, 0.05f, -0.02f, 0.05f));    // 위에 남은 모래
        Fill(Seg(0f, 0.04f, 0f, -0.3f, 0.015f));
        Cut(Seg(0.22f, 0.74f, 0.32f, 0.5f, 0.03f));                         // 금
        Cut(Seg(0.32f, 0.5f, 0.24f, 0.4f, 0.03f));
    }

    // ── 선발 장갑: 부채꼴로 펼친 태엽판 세 장 ──
    private void CardFan()
    {
        float[] angles = { 24f, 0f, -24f };
        foreach (float a in angles)
        {
            Transform(0f, -0.72f, a);
            Cut(Box(0f, 0.92f, 0.3f, 0.46f, 0.06f), 0.06f);
            Fill(Box(0f, 0.92f, 0.3f, 0.46f, 0.06f));
            Cut(Box(0f, 0.92f, 0.22f, 0.38f, 0.04f));
            Fill(Circle(0f, 0.98f, 0.11f));
        }
        Reset();
    }

    // ── 사냥꾼의 이빨: 끈에 꿴 휘어진 송곳니 ──
    private void Fang()
    {
        Fill(Seg(-0.8f, 0.9f, -0.14f, 0.7f, 0.035f));                 // 끈
        Fill(Seg(0.8f, 0.9f, 0.14f, 0.7f, 0.035f));
        Fill(Ring(0f, 0.66f, 0.13f, 0.045f));                          // 꿰는 고리
        Fill(Poly(-0.36f, 0.48f, 0.36f, 0.48f, 0.4f, 0.02f, 0.24f, -0.44f, -0.04f, -0.9f, -0.14f, -0.38f, -0.34f, 0.0f));
        Cut(Seg(-0.18f, 0.32f, -0.1f, -0.3f, 0.035f));                // 반짝임
    }

    // ── 전리품 주머니: 끈으로 묶은 자루 + 동전 무늬 ──
    private void Pouch()
    {
        Fill(Circle(0f, -0.3f, 0.62f));
        Fill(Poly(-0.28f, 0.16f, 0.28f, 0.16f, 0.5f, 0.56f, 0.2f, 0.44f, 0f, 0.6f, -0.2f, 0.44f, -0.5f, 0.56f));
        Cut(Seg(-0.32f, 0.2f, 0.32f, 0.2f, 0.04f));
        Fill(Seg(0.18f, 0.2f, 0.42f, -0.04f, 0.03f));
        Cut(Circle(0f, -0.38f, 0.22f));
        Fill(Circle(0f, -0.38f, 0.14f));
        Cut(Seg(0f, -0.48f, 0f, -0.28f, 0.025f));
    }

    // ── 휴대용 태엽 열쇠: 나비 날개 손잡이의 감개 (비스듬히) ──
    private void WindingKey()
    {
        Transform(0f, 0f, -30f);
        Fill(Ring(-0.3f, 0.48f, 0.24f, 0.07f));
        Fill(Ring(0.3f, 0.48f, 0.24f, 0.07f));
        Fill(Box(0f, 0.16f, 0.16f, 0.07f, 0.02f));
        Fill(Box(0f, -0.26f, 0.07f, 0.44f, 0.02f));
        Fill(Box(0f, -0.76f, 0.15f, 0.08f, 0.02f));
        Reset();
    }

    // ── 번개 축전기: 금속박을 두른 유리병 + 꼭대기 쇠구슬 + 튀는 불꽃 ──
    private void Capacitor()
    {
        Fill(Box(0f, -0.32f, 0.46f, 0.56f, 0.12f));
        Cut(Box(0f, -0.32f, 0.35f, 0.45f, 0.08f));
        Fill(Box(0f, -0.56f, 0.35f, 0.21f, 0.04f));
        Fill(Box(0f, 0.28f, 0.52f, 0.07f, 0.03f));
        Fill(Seg(0f, 0.3f, 0f, 0.66f, 0.04f));
        Fill(Circle(0f, 0.74f, 0.13f));
        Fill(Seg(0.2f, 0.84f, 0.4f, 0.7f, 0.03f));
        Fill(Seg(0.4f, 0.7f, 0.32f, 0.58f, 0.03f));
        Fill(Seg(0.32f, 0.58f, 0.56f, 0.44f, 0.03f));
    }

    // ── 종지기의 망치: 비스듬한 망치 + 울리는 소리 ──
    private void BellHammer()
    {
        Transform(-0.12f, 0.04f, 35f);
        Fill(Box(0f, 0.5f, 0.44f, 0.19f, 0.05f));
        Fill(Box(0f, -0.24f, 0.075f, 0.6f, 0.03f));
        Cut(Seg(-0.44f, 0.36f, 0.44f, 0.36f, 0.022f));
        Reset();
        Fill(Seg(0.56f, -0.28f, 0.74f, -0.12f, 0.035f));
        Fill(Seg(0.6f, -0.52f, 0.86f, -0.46f, 0.035f));
        Fill(Seg(0.42f, -0.62f, 0.52f, -0.86f, 0.035f));
    }

    // ── 묵직한 추: 사다리꼴 쇳덩이 + 고리 ──
    private void Weight()
    {
        Fill(Ring(0f, 0.5f, 0.22f, 0.07f));
        Fill(Poly(-0.64f, -0.82f, 0.64f, -0.82f, 0.42f, 0.3f, -0.42f, 0.3f));
        Cut(Seg(-0.46f, -0.3f, 0.46f, -0.3f, 0.03f));
        Cut(Seg(-0.54f, -0.62f, 0.54f, -0.62f, 0.025f));
        Cut(Circle(0f, -0.04f, 0.1f));
    }

    // ── 은 방울: 둥근 방울 + 이음매 + 소리 구멍 + 고리 ──
    private void SleighBell()
    {
        Fill(Ring(0f, 0.62f, 0.14f, 0.05f));
        Fill(Circle(0f, -0.1f, 0.62f));
        Cut(Seg(-0.62f, -0.06f, 0.62f, -0.06f, 0.035f));
        Cut(Circle(0f, -0.4f, 0.1f));
        Cut(Seg(0f, -0.46f, 0f, -0.74f, 0.035f));
        Cut(Circle(-0.26f, 0.2f, 0.08f));
        Fill(Seg(0.7f, 0.3f, 0.84f, 0.42f, 0.03f));
        Fill(Seg(-0.7f, 0.3f, -0.84f, 0.42f, 0.03f));
    }

    // ── 산성 녹물: 끓어오르는 삼각 플라스크 + 흘러내린 방울 ──
    private void AcidFlask()
    {
        Fill(Box(0f, 0.66f, 0.25f, 0.08f, 0.03f));
        Fill(Poly(-0.18f, 0.6f, 0.18f, 0.6f, 0.18f, 0.36f, 0.62f, -0.78f, -0.62f, -0.78f, -0.18f, 0.36f));
        Cut(Poly(-0.1f, 0.56f, 0.1f, 0.56f, 0.1f, 0.34f, 0.5f, -0.68f, -0.5f, -0.68f, -0.1f, 0.34f));
        Fill(Poly(-0.32f, -0.2f, 0.32f, -0.2f, 0.5f, -0.68f, -0.5f, -0.68f));
        Cut(Circle(0.12f, -0.44f, 0.07f));
        Cut(Circle(-0.16f, -0.36f, 0.05f));
        Fill(Circle(-0.02f, 0.02f, 0.06f));
        Fill(Circle(0.06f, 0.2f, 0.045f));
        Drop(0.76f, -0.5f, 0.09f);
    }

    // ── 증기 밸브: 손잡이 바퀴 + 관 + 새는 증기 ──
    private void SteamValve()
    {
        Fill(Ring(0f, 0.22f, 0.5f, 0.08f));
        for (int i = 0; i < 4; i++)
        {
            Transform(0f, 0.22f, 45f + i * 90f);
            Fill(Box(0f, 0.25f, 0.05f, 0.25f, 0f));
        }
        Reset();
        Fill(Circle(0f, 0.22f, 0.14f));
        Fill(Box(0f, -0.4f, 0.08f, 0.2f, 0f));
        Fill(Box(0f, -0.66f, 0.8f, 0.14f, 0.04f));
        Cut(Seg(-0.46f, -0.82f, -0.46f, -0.5f, 0.025f));
        Cut(Seg(0.46f, -0.82f, 0.46f, -0.5f, 0.025f));
        Fill(Circle(0.72f, -0.24f, 0.12f));
        Fill(Circle(0.84f, 0.0f, 0.09f));
    }

    // ── 진자 시계추: 매달린 추 + 흔들린 자리의 잔상 ──
    private void Pendulum()
    {
        Fill(Box(0f, 0.84f, 0.32f, 0.06f, 0.02f));
        Fill(Seg(0f, 0.8f, -0.38f, -0.3f, 0.015f));
        Fill(Ring(-0.44f, -0.48f, 0.2f, 0.025f));
        Fill(Seg(0f, 0.8f, 0.36f, -0.3f, 0.04f));
        Fill(Circle(0.42f, -0.5f, 0.27f));
        Cut(Ring(0.42f, -0.5f, 0.16f, 0.025f));
        Fill(Circle(-0.14f, -0.76f, 0.035f));
        Fill(Circle(0.06f, -0.84f, 0.035f));
    }

    // ── 피뢰침: 뾰족한 쇠막대 + 받침 + 내리꽂히는 번개 ──
    private void LightningRod()
    {
        Fill(Poly(-0.07f, 0.72f, 0.07f, 0.72f, 0f, 0.96f));
        Fill(Seg(0f, 0.74f, 0f, -0.56f, 0.045f));
        Fill(Seg(-0.2f, 0.3f, 0.2f, 0.3f, 0.03f));
        Fill(Box(0f, -0.62f, 0.36f, 0.1f, 0.03f));
        Fill(Box(0f, -0.82f, 0.58f, 0.08f, 0.03f));
        Fill(Poly(-0.86f, 0.9f, -0.56f, 0.9f, -0.62f, 0.62f, -0.3f, 0.66f, -0.66f, 0.12f, -0.62f, 0.42f, -0.9f, 0.4f));
    }

    // ── 응급 리벳: 겹쳐 댄 철판 두 장을 박은 큰 리벳 + 구급 십자 ──
    private void PatchRivet()
    {
        Fill(Box(-0.14f, 0.04f, 0.58f, 0.4f, 0.06f));
        Cut(Box(0.22f, -0.28f, 0.58f, 0.4f, 0.06f), 0.06f);
        Fill(Box(0.22f, -0.28f, 0.58f, 0.4f, 0.06f));
        Cut(Circle(0.18f, -0.24f, 0.21f));
        Fill(Circle(0.18f, -0.24f, 0.14f));
        Cut(Circle(-0.58f, 0.3f, 0.05f));
        Cut(Circle(0.66f, -0.54f, 0.05f));
        Fill(Box(-0.56f, 0.72f, 0.22f, 0.07f, 0f));
        Fill(Box(-0.56f, 0.72f, 0.07f, 0.22f, 0f));
    }

    // ── 태엽 손잡이: 톱니 축에 달린 굽은 감개 손잡이 + 도는 방향 화살 ──
    private void Crank()
    {
        Teeth(8, 0.32f, 0.14f, 0.07f);
        Fill(Circle(0f, 0f, 0.34f));
        Cut(Circle(0f, 0f, 0.14f));
        Fill(Seg(0f, 0f, 0.56f, 0.5f, 0.08f));
        Fill(Seg(0.56f, 0.5f, 0.56f, 0.9f, 0.12f));
        Fill(Circle(0f, 0f, 0.09f));
        Fill(Seg(-0.7f, -0.2f, -0.54f, -0.62f, 0.035f));
        Fill(Poly(-0.62f, -0.76f, -0.38f, -0.6f, -0.62f, -0.5f));
    }

    // ── 태엽 거미: 몸통 + 머리 + 여덟 다리 + 등의 톱니 무늬 ──
    private void ClockSpider()
    {
        for (int i = 0; i < 4; i++)
        {
            float y = 0.16f - i * 0.18f, s = i < 2 ? 1f : -1f;
            for (int side = -1; side <= 1; side += 2)
            {
                Fill(Seg(side * 0.28f, y, side * 0.62f, y + 0.24f * s + 0.06f, 0.035f));
                Fill(Seg(side * 0.62f, y + 0.24f * s + 0.06f, side * 0.88f, y - 0.26f, 0.035f));
            }
        }
        Fill(Circle(0f, -0.12f, 0.38f));
        Fill(Circle(0f, 0.36f, 0.2f));
        Cut(Circle(-0.07f, 0.4f, 0.045f));
        Cut(Circle(0.07f, 0.4f, 0.045f));
        Cut(Ring(0f, -0.14f, 0.2f, 0.025f));
        Cut(Circle(0f, -0.14f, 0.06f));
    }

    // ── 고장 난 자명종: 종 둘 달린 시계 (비뚤게) + 금 간 유리 ──
    private void AlarmClock()
    {
        Transform(0f, 0f, -12f);
        Fill(Circle(-0.46f, 0.58f, 0.2f));
        Fill(Circle(0.46f, 0.58f, 0.2f));
        Fill(Seg(0f, 0.5f, 0f, 0.74f, 0.04f));
        Fill(Box(0f, 0.78f, 0.14f, 0.05f, 0.02f));
        Fill(Seg(-0.34f, -0.5f, -0.52f, -0.86f, 0.05f));
        Fill(Seg(0.34f, -0.5f, 0.52f, -0.86f, 0.05f));
        Fill(Circle(0f, -0.06f, 0.58f));
        Cut(Circle(0f, -0.06f, 0.46f));
        Fill(Seg(0f, -0.06f, 0f, 0.26f, 0.04f));
        Fill(Seg(0f, -0.06f, 0.22f, -0.2f, 0.04f));
        Fill(Circle(0f, -0.06f, 0.06f));
        Reset();
        Fill(Seg(-0.2f, 0.2f, -0.3f, 0.04f, 0.02f));   // 유리의 금
        Fill(Seg(-0.3f, 0.04f, -0.18f, -0.08f, 0.02f));
    }

    // ─────────────────────────── 부품 그림 ───────────────────────────

    // ── 여분의 태엽: 통 안에 감긴 태엽 (소용돌이) ──
    private void Mainspring()
    {
        Fill(Ring(0f, 0f, 0.86f, 0.065f));
        const int steps = 96;
        float px = 0f, py = 0f;
        for (int i = 0; i <= steps; i++)
        {
            double a = i / (double)steps * Math.PI * 2.0 * 2.6 + Math.PI * 0.5;   // 2.6바퀴
            float r = 0.14f + 0.66f * i / steps;
            float x = (float)(r * Math.Cos(a)), y = (float)(r * Math.Sin(a));
            if (i > 0) Fill(Seg(px, py, x, y, 0.05f));
            px = x; py = y;
        }
        Fill(Circle(0f, 0f, 0.17f));
        Cut(Box(0f, 0f, 0.06f, 0.06f, 0f));   // 감개가 들어가는 네모 구멍
    }

    // ── 무거운 태엽통: 쇠띠 두른 통 + 위에 꽂힌 감개 ──
    private void SpringBarrel()
    {
        Fill(Box(0f, 0.38f, 0.055f, 0.22f, 0f));           // 감개 축
        Fill(Ring(-0.21f, 0.74f, 0.16f, 0.055f));          // 감개 날개 (고리 둘)
        Fill(Ring(0.21f, 0.74f, 0.16f, 0.055f));
        Fill(Box(0f, -0.3f, 0.64f, 0.56f, 0.14f));         // 통
        Cut(Seg(-0.7f, 0.0f, 0.7f, 0.0f, 0.026f));         // 쇠띠
        Cut(Seg(-0.7f, -0.6f, 0.7f, -0.6f, 0.026f));
        Cut(Circle(0f, -0.3f, 0.17f));                     // 가운데 축 구멍
        Fill(Circle(0f, -0.3f, 0.08f));
        Cut(Circle(-0.46f, -0.3f, 0.045f));                // 대갈못
        Cut(Circle(0.46f, -0.3f, 0.045f));
    }

    // ── 황동 톱니: 속을 한 겹 파낸 굵은 톱니바퀴 ──
    private void BrassCog()
    {
        Teeth(8, 0.56f, 0.24f, 0.15f);
        Fill(Circle(0f, 0f, 0.64f));
        Cut(Ring(0f, 0f, 0.43f, 0.035f));
        Cut(Circle(0f, 0f, 0.17f));
        for (int i = 0; i < 4; i++)                        // 십자 살 사이의 작은 구멍
        {
            Transform(0f, 0f, 45f + i * 90f);
            Cut(Circle(0f, 0.3f, 0.055f));
        }
        Reset();
    }

    // ── 덧댄 철판: 방패꼴 철판 위에 비뚤게 덧댄 조각과 대갈못 ──
    private void PatchedPlate()
    {
        Fill(Poly(-0.72f, 0.82f, 0.72f, 0.82f, 0.72f, -0.08f, 0.36f, -0.62f, 0f, -0.9f, -0.36f, -0.62f, -0.72f, -0.08f));
        Cut(Circle(-0.52f, 0.63f, 0.06f));                 // 모서리 대갈못
        Cut(Circle(0.52f, 0.63f, 0.06f));
        Cut(Circle(0f, -0.66f, 0.06f));

        Transform(0.04f, 0.12f, 14f);                      // 덧댄 조각
        Cut(Box(0f, 0f, 0.4f, 0.31f, 0.04f));
        Fill(Box(0f, 0f, 0.34f, 0.25f, 0.03f));
        Cut(Circle(-0.24f, 0.15f, 0.045f));
        Cut(Circle(0.24f, 0.15f, 0.045f));
        Cut(Circle(-0.24f, -0.15f, 0.045f));
        Cut(Circle(0.24f, -0.15f, 0.045f));
        Reset();
    }

    // ── 기름 깡통: 긴 주둥이 달린 기름통 + 떨어지는 기름 한 방울 ──
    private void OilCan()
    {
        Fill(Ring(-0.58f, -0.3f, 0.26f, 0.06f));                                   // 손잡이
        Fill(Seg(0.16f, -0.1f, 0.74f, 0.66f, 0.06f));                              // 주둥이
        Fill(Poly(-0.62f, -0.84f, 0.4f, -0.84f, 0.28f, 0.04f, -0.5f, 0.04f));      // 몸통
        Fill(Box(-0.11f, 0.13f, 0.2f, 0.1f, 0.04f));                               // 마개
        Cut(Seg(-0.7f, -0.56f, 0.5f, -0.56f, 0.026f));                             // 띠
        Cut(Seg(-0.7f, -0.2f, 0.5f, -0.2f, 0.026f));
        Drop(0.82f, 0.22f, 0.1f);
    }

    /// <summary>물방울 (cx, cy = 둥근 아랫부분의 가운데, r = 반지름)</summary>
    private void Drop(float cx, float cy, float r)
    {
        Fill(Circle(cx, cy, r));
        Fill(Poly(cx - r * 0.86f, cy + r * 0.5f, cx + r * 0.86f, cy + r * 0.5f, cx, cy + r * 2.3f));
    }

    // ── 시계공의 구급함: 손잡이 달린 상자 + 십자 ──
    private void Medkit()
    {
        Fill(Ring(0f, 0.42f, 0.27f, 0.06f));               // 손잡이 (아래 절반은 상자에 가린다)
        Fill(Box(0f, -0.2f, 0.8f, 0.58f, 0.1f));
        Cut(Seg(-0.86f, 0.2f, 0.86f, 0.2f, 0.024f));       // 뚜껑 선
        Cut(Box(0f, -0.26f, 0.11f, 0.33f, 0f));            // 십자
        Cut(Box(0f, -0.26f, 0.33f, 0.11f, 0f));
    }

    // ── 숫돌: 비스듬한 돌 위에 올린 칼날 + 튀는 불티 ──
    private void Whetstone()
    {
        Transform(0f, -0.42f, -8f);                        // 숫돌
        Fill(Box(0f, 0f, 0.82f, 0.24f, 0.06f));
        Cut(Seg(-0.62f, 0.07f, 0.4f, 0.07f, 0.022f));
        Cut(Seg(-0.3f, -0.08f, 0.62f, -0.08f, 0.022f));

        Transform(-0.14f, 0.04f, 22f);                     // 칼
        Sdf[] knife =
        {
            Poly(-0.1f, -0.1f, 0.72f, -0.1f, 0.98f, 0.1f, -0.1f, 0.1f),   // 날
            Box(-0.16f, 0f, 0.045f, 0.2f, 0.02f),                         // 코등이
            Box(-0.48f, 0f, 0.3f, 0.075f, 0.06f),                         // 손잡이
        };
        foreach (Sdf s in knife) Cut(s, 0.06f);            // 숫돌과 겹치는 자리를 살짝 파낸다
        foreach (Sdf s in knife) Fill(s);
        Reset();

        Fill(Seg(0.6f, 0.54f, 0.72f, 0.72f, 0.03f));       // 불티
        Fill(Seg(0.8f, 0.44f, 0.94f, 0.5f, 0.03f));
        Fill(Seg(0.44f, 0.6f, 0.44f, 0.76f, 0.03f));
    }

    // ── 팽팽한 용수철: 두 받침 사이에서 눌린 코일 ──
    private void CoilSpring()
    {
        Fill(Box(0f, 0.84f, 0.62f, 0.075f, 0.03f));
        Fill(Box(0f, -0.84f, 0.62f, 0.075f, 0.03f));
        const int turns = 6;
        float step = 1.52f / turns;
        for (int i = 0; i < turns; i++)
        {
            float y0 = 0.76f - i * step, y1 = y0 - step;
            float x0 = i % 2 == 0 ? -0.46f : 0.46f;
            Fill(Seg(x0, y0, -x0, y1, 0.065f));
        }
    }

    // ── 방청유: 목이 긴 둥근 병, 안에 기름 한 방울 ──
    private void RustOilFlask()
    {
        Fill(Box(0f, 0.38f, 0.17f, 0.32f, 0.02f));         // 목
        Fill(Box(0f, 0.74f, 0.27f, 0.07f, 0.03f));         // 주둥이 테
        Fill(Box(0f, 0.9f, 0.12f, 0.07f, 0.03f));          // 마개
        Fill(Circle(0f, -0.32f, 0.6f));                    // 몸통
        Cut(Seg(-0.3f, 0.5f, 0.3f, 0.5f, 0.022f));         // 목의 띠
        Cut(Circle(0f, -0.42f, 0.2f));                     // 기름 방울 (파낸 모양)
        Cut(Poly(-0.172f, -0.32f, 0.172f, -0.32f, 0f, 0.04f));
    }

    // ── 전투: 엇갈린 두 자루의 검 ──
    private void CrossedSwords()
    {
        Sword(38f, false);
        Sword(-38f, true);   // 위에 놓이는 검: 아래 검과 닿는 자리를 살짝 파내 겹침이 보이게
        Reset();
    }

    private void Sword(float angle, bool onTop)
    {
        Transform(0f, -0.1f, angle);
        Sdf[] parts =
        {
            Poly(-0.115f, -0.2f, 0.115f, -0.2f, 0.115f, 0.66f, 0f, 1.0f, -0.115f, 0.66f),   // 날
            Box(0f, -0.25f, 0.32f, 0.07f, 0.03f),                                           // 코등이
            Box(0f, -0.47f, 0.065f, 0.18f, 0.02f),                                          // 손잡이
            Circle(0f, -0.72f, 0.11f),                                                      // 자루 끝
        };
        if (onTop) foreach (Sdf s in parts) Cut(s, 0.06f);
        foreach (Sdf s in parts) Fill(s);
    }

    // ── 강적: 뿔 달린 해골 ──
    private void HornedSkull()
    {
        Fill(Poly(-0.34f, 0.44f, -0.6f, 0.62f, -0.92f, 0.95f, -0.8f, 0.42f, -0.5f, 0.14f));
        Fill(Poly(0.34f, 0.44f, 0.6f, 0.62f, 0.92f, 0.95f, 0.8f, 0.42f, 0.5f, 0.14f));
        Fill(Circle(0f, 0.1f, 0.52f));
        Fill(Box(0f, -0.4f, 0.3f, 0.22f, 0.08f));
        Cut(Circle(-0.22f, 0.06f, 0.15f));
        Cut(Circle(0.22f, 0.06f, 0.15f));
        Cut(Poly(0f, -0.1f, -0.075f, -0.27f, 0.075f, -0.27f));
        Cut(Seg(-0.12f, -0.42f, -0.12f, -0.7f, 0.022f));
        Cut(Seg(0f, -0.42f, 0f, -0.7f, 0.022f));
        Cut(Seg(0.12f, -0.42f, 0.12f, -0.7f, 0.022f));
    }

    // ── 휴식: 꺼지지 않은 가로등 (등불) ──
    private void Lantern()
    {
        Fill(Ring(0f, 0.84f, 0.1f, 0.055f));
        Fill(Poly(-0.38f, 0.48f, 0.38f, 0.48f, 0.17f, 0.74f, -0.17f, 0.74f));
        Fill(Box(0f, -0.04f, 0.37f, 0.5f, 0.07f));
        Cut(Box(0f, -0.04f, 0.27f, 0.4f, 0.04f));
        Fill(Box(0f, -0.62f, 0.46f, 0.075f, 0.03f));
        // 불꽃
        Fill(Circle(0f, -0.2f, 0.16f));
        Fill(Poly(-0.145f, -0.14f, 0.145f, -0.14f, 0.03f, 0.27f));
        Cut(Circle(0.01f, -0.22f, 0.06f));
    }

    // ── 이벤트: 열쇠 구멍이 난 낯선 문 ──
    private void KeyholeDoor()
    {
        Fill(Box(0f, -0.28f, 0.54f, 0.6f, 0f));
        Fill(Circle(0f, 0.32f, 0.54f));
        Cut(Box(0f, -0.3f, 0.42f, 0.62f, 0f));
        Cut(Circle(0f, 0.32f, 0.42f));
        Fill(Box(0f, -0.86f, 0.7f, 0.055f, 0.03f));
        Fill(Circle(0f, 0.1f, 0.17f));
        Fill(Poly(-0.06f, 0.02f, 0.06f, 0.02f, 0.15f, -0.46f, -0.15f, -0.46f));
    }

    // ── 고철 수거상: 금이 가 쪼개진 톱니 ──
    private void BrokenGear()
    {
        Teeth(8, 0.5f, 0.2f, 0.14f);
        Fill(Circle(0f, 0f, 0.56f));
        Cut(Circle(0f, 0f, 0.2f));
        float[] crack = { -0.5f, 0.95f, -0.2f, 0.42f, 0.12f, 0.3f, -0.08f, -0.16f, 0.26f, -0.42f, 0.42f, -0.95f };
        for (int i = 0; i + 3 < crack.Length; i += 2)
            Cut(Seg(crack[i], crack[i + 1], crack[i + 2], crack[i + 3], 0.045f));
    }

    // ── 궤짝 ──
    private void Chest()
    {
        // 뚜껑: 위가 둥근 반타원
        List<float> lid = new List<float>();
        for (int i = 0; i <= 16; i++)
        {
            double a = Math.PI * i / 16.0;
            lid.Add((float)(0.74 * Math.Cos(a)));
            lid.Add(0.1f + (float)(0.52 * Math.Sin(a)));
        }
        Fill(Poly(lid.ToArray()));
        Fill(Box(0f, -0.34f, 0.74f, 0.36f, 0.05f));
        Cut(Box(0f, 0.045f, 0.9f, 0.028f, 0f));               // 뚜껑과 몸통 사이
        Cut(Seg(-0.44f, 0.7f, -0.44f, -0.75f, 0.024f));      // 쇠띠
        Cut(Seg(0.44f, 0.7f, 0.44f, -0.75f, 0.024f));
        Cut(Box(0f, -0.08f, 0.2f, 0.22f, 0.06f));            // 자물쇠 자리
        Fill(Box(0f, -0.08f, 0.14f, 0.16f, 0.04f));
        Cut(Circle(0f, -0.05f, 0.045f));
        Cut(Seg(0f, -0.06f, 0f, -0.15f, 0.02f));
    }

    // ── 목적지: 종탑의 종 ──
    private void Bell()
    {
        Fill(Ring(0f, 0.8f, 0.11f, 0.06f));
        Fill(Poly(-0.15f, 0.68f, 0.15f, 0.68f, 0.31f, 0.52f, 0.41f, 0.2f, 0.47f, -0.14f, 0.6f, -0.38f, 0.78f, -0.5f,
                  -0.78f, -0.5f, -0.6f, -0.38f, -0.47f, -0.14f, -0.41f, 0.2f, -0.31f, 0.52f));
        Fill(Box(0f, -0.52f, 0.82f, 0.06f, 0.05f));
        Cut(Seg(-0.56f, -0.3f, 0.56f, -0.3f, 0.022f));        // 아랫단 띠
        Fill(Circle(0f, -0.76f, 0.13f));
    }

    // ── 출발점: 위를 가리키는 두 겹의 화살 ──
    private void Chevrons()
    {
        for (int i = 0; i < 2; i++)
        {
            float y = 0.1f - i * 0.5f;
            Fill(Seg(-0.5f, y - 0.2f, 0f, y + 0.32f, 0.11f));
            Fill(Seg(0.5f, y - 0.2f, 0f, y + 0.32f, 0.11f));
        }
    }

    // ── 사전: 가운데가 내려앉은 펼친 책 + 글줄 + 아래로 보이는 표지 ──
    private void OpenBook()
    {
        Fill(Poly(-0.9f, 0.5f, -0.06f, 0.34f, -0.06f, -0.6f, -0.9f, -0.46f));
        Fill(Poly(0.9f, 0.5f, 0.06f, 0.34f, 0.06f, -0.6f, 0.9f, -0.46f));
        for (int i = 0; i < 3; i++)
        {
            float y = 0.2f - i * 0.24f;
            Cut(Seg(-0.72f, y + 0.02f, -0.24f, y - 0.06f, 0.04f));
            Cut(Seg(0.72f, y + 0.02f, 0.24f, y - 0.06f, 0.04f));
        }
        Fill(Seg(-0.94f, -0.6f, 0f, -0.78f, 0.06f));
        Fill(Seg(0.94f, -0.6f, 0f, -0.78f, 0.06f));
    }

    // ── 편집기: 비스듬한 스패너 (벌어진 턱 + 자루 끝 구멍) ──
    private void Spanner()
    {
        Transform(0f, 0f, -45f);
        Fill(Box(0f, -0.16f, 0.17f, 0.58f, 0.08f));
        Fill(Circle(0f, 0.5f, 0.38f));
        Cut(Box(0f, 0.74f, 0.15f, 0.26f, 0f));
        Fill(Circle(0f, -0.74f, 0.24f));
        Cut(Circle(0f, -0.74f, 0.09f));
        Reset();
    }

    // ── 랭킹: 손잡이 달린 우승컵 + 목 + 두 단 받침 ──
    private void Cup()
    {
        Fill(Poly(-0.5f, 0.74f, 0.5f, 0.74f, 0.34f, 0.08f, -0.34f, 0.08f));
        Fill(Circle(0f, 0.14f, 0.36f));
        Fill(Ring(-0.56f, 0.42f, 0.2f, 0.065f));
        Fill(Ring(0.56f, 0.42f, 0.2f, 0.065f));
        Fill(Box(0f, -0.36f, 0.09f, 0.16f, 0f));
        Fill(Box(0f, -0.6f, 0.34f, 0.1f, 0.03f));
        Fill(Box(0f, -0.8f, 0.48f, 0.09f, 0.03f));
        Cut(Circle(0f, 0.34f, 0.12f));
    }

    // ── 톱니바퀴 (시작 화면 · 로딩) ──
    private void GearWheel(int teeth, float body, float hole, bool spokes)
    {
        Teeth(teeth, body - 0.04f, 0.2f, spokes ? 0.085f : 0.13f);
        Fill(Circle(0f, 0f, body));
        if (spokes)
        {
            Cut(Circle(0f, 0f, body - 0.16f));
            Fill(Circle(0f, 0f, hole + 0.14f));
            for (int i = 0; i < 6; i++)
            {
                Transform(0f, 0f, i * 60f);
                Fill(Box(0f, body * 0.5f, 0.06f, body * 0.5f, 0f));
            }
            Reset();
        }
        Cut(Circle(0f, 0f, hole));
    }

    // ── 시계판: 테두리 + 눈금 (바늘은 UI에서 돌린다) ──
    private void Clock()
    {
        Fill(Ring(0f, 0f, 0.95f, 0.035f));
        Fill(Ring(0f, 0f, 0.86f, 0.012f));
        for (int i = 0; i < 60; i++)
        {
            Transform(0f, 0f, i * 6f);
            bool hour = i % 5 == 0, quarter = i % 15 == 0;
            float len = quarter ? 0.1f : hour ? 0.07f : 0.025f;
            Fill(Box(0f, 0.84f - len, quarter ? 0.022f : hour ? 0.014f : 0.006f, len, 0f));
        }
        Reset();
    }

    /// <summary>바퀴 둘레에 톱니 n개 (rim = 톱니가 박히는 반지름)</summary>
    private void Teeth(int n, float rim, float length, float halfWidth)
    {
        for (int i = 0; i < n; i++)
        {
            Transform(0f, 0f, i * 360f / n);
            Fill(Box(0f, rim + length * 0.5f, halfWidth, length * 0.5f + 0.04f, 0.03f));
        }
        Reset();
    }

    // ─────────────────────────── 붓질 ───────────────────────────

    /// <summary>이후의 도형을 (x, y)로 옮기고 deg만큼(반시계) 돌려서 그린다</summary>
    public void Transform(float x, float y, float deg, float s = 1f)
    {
        tx = x; ty = y; scale = s;
        double r = deg * Math.PI / 180.0;
        cos = (float)Math.Cos(r);
        sin = (float)Math.Sin(r);
    }

    public void Reset() { Transform(0f, 0f, 0f); }

    /// <summary>도형을 칠한다 (grow만큼 부풀려서)</summary>
    public void Fill(Sdf shape, float grow = 0f)
    {
        for (int i = 0; i < Alpha.Length; i++)
        {
            float c = Coverage(shape, i, grow);
            if (c > Alpha[i]) Alpha[i] = c;
        }
    }

    /// <summary>도형 모양으로 파낸다</summary>
    public void Cut(Sdf shape, float grow = 0f)
    {
        for (int i = 0; i < Alpha.Length; i++)
        {
            if (Alpha[i] <= 0f) continue;
            Alpha[i] *= 1f - Coverage(shape, i, grow);
        }
    }

    private float Coverage(Sdf shape, int index, float grow)
    {
        // 픽셀 가운데 → 그림 좌표 → 도형의 제자리 좌표 (옮김·돌림을 거꾸로)
        float px = ((index % Size) + 0.5f) / Size * 2f - 1f - tx;
        float py = ((index / Size) + 0.5f) / Size * 2f - 1f - ty;
        float lx = (px * cos + py * sin) / scale;
        float ly = (-px * sin + py * cos) / scale;
        float d = (shape(lx, ly) - grow) * scale * Size * 0.5f;   // 거리(픽셀)
        float c = 0.5f - d;
        return c < 0f ? 0f : c > 1f ? 1f : c;
    }

    // ─────────────────────────── 도형 (거리 함수) ───────────────────────────

    public static Sdf Circle(float cx, float cy, float r)
    {
        return (x, y) => Len(x - cx, y - cy) - r;
    }

    /// <summary>고리 (r = 가운데 반지름, half = 두께의 절반)</summary>
    public static Sdf Ring(float cx, float cy, float r, float half)
    {
        return (x, y) => Math.Abs(Len(x - cx, y - cy) - r) - half;
    }

    /// <summary>끝이 둥근 선분 (half = 두께의 절반)</summary>
    public static Sdf Seg(float ax, float ay, float bx, float by, float half)
    {
        return (x, y) =>
        {
            float ex = bx - ax, ey = by - ay, wx = x - ax, wy = y - ay;
            float t = Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
            return Len(wx - ex * t, wy - ey * t) - half;
        };
    }

    /// <summary>상자 (hw, hh = 절반 크기, round = 모서리 반지름)</summary>
    public static Sdf Box(float cx, float cy, float hw, float hh, float round)
    {
        return (x, y) =>
        {
            float dx = Math.Abs(x - cx) - (hw - round), dy = Math.Abs(y - cy) - (hh - round);
            float ox = Math.Max(dx, 0f), oy = Math.Max(dy, 0f);
            return Len(ox, oy) + Math.Min(Math.Max(dx, dy), 0f) - round;
        };
    }

    /// <summary>다각형 (x0, y0, x1, y1, ... 순서대로)</summary>
    public static Sdf Poly(params float[] v)
    {
        int n = v.Length / 2;
        return (x, y) =>
        {
            float d = (x - v[0]) * (x - v[0]) + (y - v[1]) * (y - v[1]);
            float sign = 1f;
            for (int i = 0, j = n - 1; i < n; j = i, i++)
            {
                float vix = v[i * 2], viy = v[i * 2 + 1], vjx = v[j * 2], vjy = v[j * 2 + 1];
                float ex = vjx - vix, ey = vjy - viy, wx = x - vix, wy = y - viy;
                float t = Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
                float bx = wx - ex * t, by = wy - ey * t;
                d = Math.Min(d, bx * bx + by * by);
                bool c1 = y >= viy, c2 = y < vjy, c3 = ex * wy > ey * wx;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) sign = -sign;
            }
            return sign * (float)Math.Sqrt(d);
        };
    }

    private static float Len(float x, float y) { return (float)Math.Sqrt(x * x + y * y); }

    private static float Clamp01(float t) { return t < 0f ? 0f : t > 1f ? 1f : t; }
}
