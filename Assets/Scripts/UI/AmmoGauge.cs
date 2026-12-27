using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 탄창 — 기력 패널 오른쪽에 탄을 한 발씩 세워 둔다 (탄창을 쓰는 캐릭터만).
///   찬 탄 = 지금 든 탄 · 빈 자리 = 쏜 탄 · 깜빡이는 탄 = 시계판에 놓았거나 고른 태엽판이 쏠 탄
///   한 발만 남으면 그 탄이 붉게 달아오른다 (마지막 탄은 [발사] 위력이 두 배).
/// KiGauge가 만들고, 쓰는 폭(Width)만큼 기력 구슬 자리를 비운다.
/// </summary>
public class AmmoGauge : MonoBehaviour
{
    private const float RoundW = 11f, RoundH = 32f, Gap = 3f;
    private const float BellW = 13f, BellH = 20f, BellGap = 2f;
    private static Sprite full, empty, bellOn, bellOff;
    private bool bellMode;

    private Image[] rounds = new Image[0];
    private float[] pop = new float[0];
    private int shown = -1;

    /// <summary>탄창(초연) · 일곱 방울(무령)이 차지하는 폭 (둘 다 없으면 0)</summary>
    public static float Width(BattleManager bm)
    {
        if (bm != null && bm.UsesBells) return bm.MaxBells * (BellW + BellGap) + UITheme.S2;
        return bm != null && bm.UsesBullets ? bm.MaxBullets * (RoundW + Gap) + UITheme.S2 : 0f;
    }

    public static AmmoGauge Create(RectTransform parent)
    {
        RectTransform rt = UIBuilder.Rect("Ammo", parent);
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-UITheme.S2, 0f);
        rt.sizeDelta = new Vector2(100f, 0f);
        return rt.gameObject.AddComponent<AmmoGauge>();
    }

    void Update()
    {
        BattleManager bm = BattleManager.Instance;
        bool bells = bm != null && bm.UsesBells;
        int max = bells ? bm.MaxBells : bm != null && bm.UsesBullets ? bm.MaxBullets : 0;
        if (rounds.Length != max || bellMode != bells) { bellMode = bells; Rebuild(max); }
        if (max == 0) return;
        if (bells) { UpdateBells(bm, max); return; }

        int have = bm.Bullets;
        if (shown != have)
        {
            for (int i = 0; i < max; i++) if (shown >= 0 && i < have != i < shown) pop[i] = 1f;
            shown = have;
        }

        // 계획대로 돌면 쏠 탄 (오른쪽 끝부터 깜빡인다)
        int spend = 0;
        if (bm.Phase == BattleManager.BattlePhase.PlayerTurn)
        {
            spend = Mathf.Max(0, have - bm.BulletsAt(null, 0, 0));
            spend = Mathf.Min(have, spend + bm.ShotsIn(bm.PendingCard, have - spend));
        }
        float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
        for (int i = 0; i < max; i++)
        {
            pop[i] = Mathf.MoveTowards(pop[i], 0f, Time.unscaledDeltaTime * 4f);
            bool on = i < have;
            rounds[i].sprite = on ? Full() : EmptySprite();
            Color c = Color.white;
            if (on && have == 1) c = Color.Lerp(Color.white, new Color(1f, 0.42f, 0.25f), 0.35f + 0.4f * blink);
            if (on && i >= have - spend) c.a = 0.4f + 0.6f * blink;
            rounds[i].color = c;
            rounds[i].rectTransform.localScale = Vector3.one * (1f + 0.35f * pop[i]);
        }
    }

    /// <summary>
    /// 일곱 방울: 울린 방울은 놋빛, 아직은 어둡게. 다 울려 신내림을 기다리면 모두 흰빛으로 깜빡이고,
    /// 신내림 중에는 모두 붉게 달아올라 흔들린다.
    /// </summary>
    private void UpdateBells(BattleManager bm, int max)
    {
        bool trance = bm.InTrance, pending = bm.TrancePending;
        int have = trance || pending ? max : bm.Bells;
        if (shown != have)
        {
            for (int i = 0; i < max; i++) if (shown >= 0 && i < have != i < shown) pop[i] = 1f;
            shown = have;
        }
        float t = Time.unscaledTime, blink = 0.5f + 0.5f * Mathf.Sin(t * 7f);
        Color rose = new Color(1f, 0.5f, 0.68f);
        for (int i = 0; i < max; i++)
        {
            pop[i] = Mathf.MoveTowards(pop[i], 0f, Time.unscaledDeltaTime * 4f);
            bool on = i < have;
            rounds[i].sprite = on ? BellOn() : BellOff();
            Color c = Color.white;
            if (trance) c = Color.Lerp(Color.white, rose, 0.45f + 0.35f * blink);
            else if (pending) c = Color.Lerp(Color.white, rose, 0.25f * blink);
            rounds[i].color = c;
            RectTransform r = rounds[i].rectTransform;
            r.localScale = Vector3.one * (1f + 0.35f * pop[i]);
            r.localEulerAngles = new Vector3(0f, 0f, trance ? Mathf.Sin(t * 14f + i * 1.3f) * 12f : pop[i] * 18f * Mathf.Sin(t * 30f));
        }
    }

    private void Rebuild(int max)
    {
        foreach (Image img in rounds) if (img != null) Destroy(img.gameObject);
        rounds = new Image[max];
        pop = new float[max];
        shown = -1;
        for (int i = 0; i < max; i++)
        {
            RectTransform r = UIBuilder.Rect("Round" + i, transform);
            r.anchorMin = r.anchorMax = new Vector2(1f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            float w = bellMode ? BellW : RoundW, h = bellMode ? BellH : RoundH, g = bellMode ? BellGap : Gap;
            r.pivot = bellMode ? new Vector2(0.5f, 0.85f) : new Vector2(0.5f, 0.5f);   // 방울은 고리에 매달려 흔들린다
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(-(max - 1 - i) * (w + g) - w * 0.5f, bellMode ? h * 0.35f : 0f);
            rounds[i] = r.gameObject.AddComponent<Image>();
            rounds[i].raycastTarget = false;
        }
    }

    // ─────────────────────────── 그림 (11 x 32 점) ───────────────────────────

    private static Sprite Full() { if (full == null) full = Paint(true); return full; }
    private static Sprite EmptySprite() { if (empty == null) empty = Paint(false); return empty; }

    private static Sprite BellOn() { if (bellOn == null) bellOn = PaintBell(true); return bellOn; }
    private static Sprite BellOff() { if (bellOff == null) bellOff = PaintBell(false); return bellOff; }

    /// <summary>놋방울 (13 x 20 점): 고리 · 둥근 몸 · 벌어진 입 · 추</summary>
    private static Sprite PaintBell(bool rung)
    {
        PixelCanvas c = new PixelCanvas(13, 20);
        Color brass = rung ? SpritePainter.Brass : new Color(0.22f, 0.18f, 0.2f, 0.9f);
        Color dark = rung ? SpritePainter.BrassDark : new Color(0.15f, 0.12f, 0.14f, 0.9f);
        Color lit = rung ? new Color(1f, 0.93f, 0.68f) : new Color(0.3f, 0.25f, 0.27f, 0.9f);
        Color cord = rung ? new Color(0.85f, 0.2f, 0.25f) : new Color(0.3f, 0.16f, 0.18f, 0.9f);
        c.Rect(6, 16, 6, 19, cord);        // 끈
        c.Rect(5, 14, 7, 15, dark);        // 고리
        c.Rect(4, 13, 8, 13, brass);       // 어깨
        c.Rect(3, 12, 9, 12, brass);
        c.Rect(2, 6, 10, 11, brass);       // 몸
        c.Rect(1, 4, 11, 5, brass);        // 벌어진 입
        c.Rect(8, 4, 11, 11, dark);
        c.Rect(1, 4, 11, 4, dark);
        c.Rect(3, 7, 4, 11, lit);
        c.Rect(5, 12, 5, 12, lit);
        c.Rect(5, 1, 7, 3, rung ? SpritePainter.BrassDark : dark);   // 추
        c.SoftOutline(rung ? SpritePainter.Ink : new Color(0.42f, 0.33f, 0.36f, 0.9f));
        Texture2D t = c.ToTexture(rung ? "Bell" : "BellQuiet");
        return Sprite.Create(t, new Rect(0, 0, 13, 20), new Vector2(0.5f, 0.5f), 32f);
    }

    private static Sprite Paint(bool loaded)
    {
        PixelCanvas c = new PixelCanvas(11, 32);
        Color brass = loaded ? SpritePainter.Brass : new Color(0.2f, 0.17f, 0.17f, 0.9f);
        Color dark = loaded ? SpritePainter.BrassDark : new Color(0.14f, 0.12f, 0.13f, 0.9f);
        Color lit = loaded ? new Color(1f, 0.93f, 0.68f) : new Color(0.28f, 0.24f, 0.23f, 0.9f);
        Color tip = loaded ? new Color(0.78f, 0.4f, 0.26f) : new Color(0.24f, 0.2f, 0.2f, 0.9f);
        Color tipLit = loaded ? new Color(0.96f, 0.62f, 0.44f) : lit;
        c.Rect(1, 1, 9, 2, dark);        // 테두리 (뇌관 쪽)
        c.Rect(2, 3, 8, 19, brass);       // 탄피
        c.Rect(7, 3, 8, 19, dark);
        c.Rect(3, 4, 3, 18, lit);
        c.Rect(2, 5, 8, 5, dark);
        c.Rect(2, 20, 8, 25, tip);        // 탄두
        c.Rect(3, 26, 7, 28, tip);
        c.Rect(4, 29, 6, 30, tip);
        c.Rect(3, 20, 3, 26, tipLit);
        c.Rect(4, 27, 4, 29, tipLit);
        c.SoftOutline(loaded ? SpritePainter.Ink : new Color(0.42f, 0.36f, 0.33f, 0.9f));
        Texture2D t = c.ToTexture(loaded ? "Round" : "RoundEmpty");
        return Sprite.Create(t, new Rect(0, 0, 11, 32), new Vector2(0.5f, 0.5f), 32f);
    }
}
