using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 맞물림 무대 — 시계가 도는 동안 화면 위쪽 가운데에 서는 자리.
///
///   [내 태엽판]  ⬛ 내 주사위   상대 주사위 ⬛  [상대 태엽판]
///    ● ● ●                                  ● ●        ← 그 태엽판의 칸들
///
/// - 스킬(태엽판)을 쓸 때마다: 앞의 판이 떨어지고 새 판이 뒤집혀 나온다 (SkillPlate)
/// - 칸을 굴릴 때: 그 칸이 3D 주사위가 되어 판에서 튀어나와 던져지고, 두 번 튀고, 굴러서 멈춘다 (RollingDie)
///   보정은 원래 눈이 나온 다음에 날아와 더해진다. 최댓값이 나오면 금빛으로 터진다
/// - 맞물림: 두 주사위가 가운데에서 부딪쳐 진 쪽이 깨진다 (동점은 둘 다 튕겨난다)
/// - 일방 공격: 주사위가 상대에게 날아가 박힌다
///
/// 3D 주사위를 쓰려고 Canvas가 아니라 카메라 앞 Depth 거리에 붙는다. 자식들의 단위는 1920x1080 화면의 px.
/// BattleManager가 부르고, 직접 붙일 필요는 없다.
/// </summary>
[DefaultExecutionOrder(500)]   // 카메라가 움직인 다음에 따라붙는다
public class ClashStage : MonoBehaviour
{
    public enum Outcome { Win, Lose, Tie }

    private const float Depth = 6f, TopY = 182f;               // 카메라에서의 거리, 화면 위에서 무대 가운데까지
    private const float PlateX = 372f, DieX = 112f, DieSize = 128f, GearSize = 204f, MaxAside = 170f;
    /// <summary>그리는 순서의 바닥: 이름표(20~25)보다 위 (가까이 선 적의 이름표가 태엽판 이름을 덮지 않게)</summary>
    public const int Order = 18;
    public const float FlipTime = 0.38f, RollTime = 0.68f;     // 판이 뒤집혀 나오는 시간, 주사위가 구르는 시간
    public const float HitTime = 0.2f;                         // 부딪치기 시작해서 맞닿기까지

    private static ClashStage instance;

    private class Side
    {
        public float dir;            // -1 왼쪽, 1 오른쪽
        public Unit unit;
        public object key;           // 지금 서 있는 판의 행동 (같은 태엽판을 또 써도 판은 바뀐다)
        public CardData card;
        public SkillPlate plate;
        public Transform dieRoot;    // 주사위의 자리와 크기
        public RollingDie die;
        public Color type, metal;
        public SpriteRenderer gear;
        public TextMesh range;
        public float gearSpeed;
        public Quaternion rest;
        public Vector3 Home { get { return new Vector3(dir * DieX, 0f, 0f); } }
    }

    private Side left, right;
    private float aside = -1f;   // 큰 시계판을 피해 오른쪽으로 비킨 거리

    // ─────────────────────────── 바깥에서 부르는 것 ───────────────────────────

    public static ClashStage Ensure()
    {
        if (instance == null)
        {
            instance = new GameObject("ClashStage").AddComponent<ClashStage>();
            instance.left = instance.NewSide(-1f);
            instance.right = instance.NewSide(1f);
            instance.Follow();
        }
        return instance;
    }

    /// <summary>이 유닛의 태엽판이 지금 무대에 서 있는가 (그동안 말풍선은 숨는다)</summary>
    public static bool Shows(Unit unit)
    {
        return instance != null && unit != null && (instance.left.unit == unit || instance.right.unit == unit);
    }

    /// <summary>
    /// 이 행동의 태엽판을 무대에 세운다. 다른 판이 서 있으면 그 판은 떨어지고 새 판이 뒤집혀 나온다.
    /// 이미 그 판이면 아무 일도 없고 false. index = 지금 굴릴 칸 (그 앞의 칸은 이미 쓴 것으로 그린다. 역행이면 뒤의 칸)
    /// </summary>
    public bool Use(bool onLeft, Unit unit, object key, CardData card, int index = 0, bool reversed = false)
    {
        Side s = onLeft ? left : right;
        if (card == null || s.key == key) return false;

        bool swap = s.plate != null;
        if (swap) s.plate.Drop(s.dir);
        ClearDie(s);
        s.unit = unit;
        s.key = key;
        s.card = card;
        s.metal = MetalColor(card.rarity);
        s.plate = SkillPlate.Create(transform, new Vector3(s.dir * PlateX, 0f, 0f), card);
        s.plate.MarkUsed(index, reversed);
        StartCoroutine(FlipRoutine(s, s.plate, swap));
        return true;
    }

    private IEnumerator FlipRoutine(Side s, SkillPlate plate, bool swap)
    {
        if (swap) Sfx.Play(SfxId.CardPick, 0.8f);
        yield return plate.FlipIn(FlipTime * SkillPlate.LandAt);
        if (plate == null || s.plate != plate) yield break;
        StartCoroutine(plate.Settle(FlipTime * (1f - SkillPlate.LandAt)));
        Sfx.Play(SfxId.Tock, 0.9f, 0.05f);   // 딸깍
        Color c = DiceInfo.RarityColor(s.card.rarity);
        Glow(ImpactFX.GlowTexture(), new Vector3(s.dir * PlateX, 0f, 0f), UITheme.Alpha(c, 0.5f), 0.3f, 420f, 560f);
        Spark(new Vector3(s.dir * PlateX, SkillPlate.Height * 0.5f, 0f), c, 8, 1.4f);   // 경첩에서 튀는 불티
    }

    /// <summary>그쪽을 비운다 (맞물리지 않는 유닛의 판 · 할 일이 끝난 판)</summary>
    public void Empty(bool onLeft)
    {
        Side s = onLeft ? left : right;
        if (s.plate != null) s.plate.FoldAway();
        s.plate = null;
        s.key = null;
        s.unit = null;
        s.card = null;
        ClearDie(s);
    }

    /// <summary>그쪽에 keep의 판이 서 있으면 두고, 다른 유닛의 판이면 비운다 (일방 공격을 맞는 쪽)</summary>
    public void EmptyUnless(bool onLeft, Unit keep)
    {
        if ((onLeft ? left : right).unit != keep) Empty(onLeft);
    }

    /// <summary>맞붙음이 끝났다: 남은 주사위를 거둔다</summary>
    public void PutAway()
    {
        StartCoroutine(PutAwayRoutine(left));
        StartCoroutine(PutAwayRoutine(right));
    }

    private IEnumerator PutAwayRoutine(Side s)
    {
        RollingDie die = s.die;
        if (die == null) yield break;
        s.range.text = "";
        yield return Tween(0.14f, k =>
        {
            if (die == null || s.die != die) return;
            float left = Mathf.Max(0.01f, 1f - k * k);
            s.dieRoot.localScale = Vector3.one * DieSize * left;
            FitWidth(s.gear, GearSize * left);
        });
        if (s.die == die) ClearDie(s);
    }

    /// <summary>이 행동이 끝났다. 바로 이어서 쓸 태엽판이 있으면 판을 남겨 두고(다음 Use가 갈아 끼운다), 없으면 잠시 뒤 접는다</summary>
    public static void Release(object key, bool more)
    {
        if (instance == null || key == null || more) return;
        if (instance.left.key == key) instance.StartCoroutine(instance.ReleaseRoutine(true, key));
        if (instance.right.key == key) instance.StartCoroutine(instance.ReleaseRoutine(false, key));
    }

    private IEnumerator ReleaseRoutine(bool onLeft, object key)
    {
        yield return new WaitForSeconds(0.35f);
        if ((onLeft ? left : right).key == key) Empty(onLeft);
    }

    /// <summary>라운드가 끝났다: 모두 접고 사라진다</summary>
    public static void Close()
    {
        if (instance == null) return;
        ClashStage s = instance;
        instance = null;
        s.StopAllCoroutines();
        s.Empty(true);
        s.Empty(false);
        Destroy(s.gameObject, 0.6f);
    }

    void OnDestroy() { if (instance == this) instance = null; }

    /// <summary>머리 위에서 떠오르는 글자(half = 그 반너비)가 무대의 태엽판을 덮을 자리면, 판의 안쪽 옆으로 비켜 준다</summary>
    public static Vector3 Beside(Vector3 world, float half = 0f)
    {
        Camera cam = Camera.main;
        if (instance == null || cam == null) return world;
        Vector3 view = cam.WorldToViewportPoint(world);
        if (view.z <= 0f) return world;
        Vector3 at = instance.transform.InverseTransformPoint(cam.ViewportToWorldPoint(new Vector3(view.x, view.y, Depth)));
        foreach (Side s in new[] { instance.left, instance.right })
        {
            if (Mathf.Abs(at.x - s.dir * PlateX) > PlateX - DieX || at.y < -460f || at.y > 100f) continue;
            float unit = instance.transform.lossyScale.x * view.z / Depth;   // 무대의 1px이 그 글자가 뜨는 거리에서 갖는 길이
            float x = Mathf.Min(DieX, PlateX - SkillPlate.Width * 0.5f - 12f - half / unit);   // 긴 글은 끝이 판에 닿지 않을 만큼 더 안으로
            float move = (s.dir * x - at.x) * unit;
            return world + cam.transform.right * move;
        }
        return world;
    }

    // ─────────────────────────── 굴리기 ───────────────────────────

    /// <summary>
    /// index번째 칸을 굴린다. value = 보정까지 더한 최종 값, bonus = 그중 보정.
    /// die가 null이면 굴리기 전에 파괴된 칸이다 (빈 주사위가 나오자마자 깨진다).
    /// </summary>
    public IEnumerator Roll(bool onLeft, int index, DiceData die, int value, int bonus)
    {
        Side s = onLeft ? left : right;
        if (s.plate == null) yield break;
        ClearDie(s);

        s.type = die != null ? TypeColor(die.diceDetail) : UITheme.Fx.DieLost;
        s.die = RollingDie.Create(s.dieRoot, s.type, s.metal, 17);
        s.gear.gameObject.SetActive(true);
        FitWidth(s.gear, GearSize);
        s.gear.color = UITheme.Alpha(Color.Lerp(s.type, UITheme.Brass, 0.6f) * 0.55f, 0.75f);
        Vector3 from = s.plate.TokenPosition(index);
        s.plate.UseToken(index);

        // 처음 나온 눈: 보정을 뺀 값. 칸의 범위를 벗어나면(값이 통째로 바뀌는 효과) 최종 값을 바로 보인다
        int raw = value - bonus;
        bool split = die != null && bonus != 0 && raw >= die.minRoll && raw <= die.maxRoll;
        if (!split) raw = value;
        if (die != null) s.die.SetFaces(raw, die.minRoll, die.maxRoll);
        else s.die.SetBlank();

        // 구르는 축은 매번 조금씩 다르게. 남은 각도가 줄어들며 결과 면이 앞으로 온다
        Vector3 axis = new Vector3(UnityEngine.Random.Range(0.5f, 1f), UnityEngine.Random.Range(-0.45f, 0.45f), -s.dir * UnityEngine.Random.Range(0.35f, 0.8f)).normalized;
        float turns = UnityEngine.Random.Range(860f, 1080f);
        bool hit1 = false, hit2 = false;
        s.gearSpeed = -s.dir * 420f;

        yield return Tween(RollTime, t =>
        {
            // 던져 올린다 → 떨어져 튄다 → 한 번 더 작게 튀고 멈춘다
            const float A = 0.5f, B = 0.8f;
            Vector3 over = s.Home + new Vector3(-s.dir * 34f, 0f, 0f);   // 조금 지나쳤다가 되굴러온다
            Vector3 p;
            if (t < A) { float k = t / A; p = Vector3.Lerp(from, over, k); p.y += Hop(k) * 118f; }
            else if (t < B) { float k = (t - A) / (B - A); p = Vector3.Lerp(over, s.Home, k); p.y += Hop(k) * 44f; }
            else { p = s.Home; p.y += Hop((t - B) / (1f - B)) * 12f; }
            s.dieRoot.localPosition = p;
            s.dieRoot.localScale = Vector3.one * DieSize * Mathf.Lerp(0.36f, 1f, Mathf.Clamp01(t / (A * 0.8f)));
            s.die.Spin = Quaternion.AngleAxis(turns * Mathf.Pow(1f - t, 1.7f), axis) * s.rest;

            if (!hit1 && t >= A) { hit1 = true; Land(s, 1f); }
            if (!hit2 && t >= B) { hit2 = true; Land(s, 0.45f); }
        });
        s.gearSpeed = -s.dir * 18f;

        if (die == null)
        {
            Shatter(s, s.dir);
            yield break;
        }

        s.range.text = $"{die.minRoll}~{die.maxRoll}";
        s.range.color = UITheme.Alpha(Color.Lerp(s.type, Color.white, 0.35f), 0.95f);

        // 눈이 정해졌다
        bool best = raw >= die.maxRoll && die.maxRoll > die.minRoll;
        if (best)
        {
            s.die.SetFront(raw.ToString(), UITheme.Fx.Boosted);
            Glow(ImpactFX.StarTexture(), s.Home, UITheme.Fx.Boosted, 0.35f, 330f, 90f, 140f);
            Glow(ImpactFX.RingTexture(), s.Home, UITheme.Fx.Boosted, 0.4f, 110f, 330f);
            Spark(s.Home, UITheme.Fx.Boosted, 20, 2.4f);
            Sfx.Play(SfxId.Chime, 0.7f, 0f);
        }
        else Glow(ImpactFX.RingTexture(), s.Home, UITheme.Alpha(s.type, 0.8f), 0.28f, 110f, 220f);
        yield return Pop(s, best ? 1.6f : 1.35f, 0.14f);

        if (split)
        {
            // 보정이 옆에서 날아와 눈에 더해진다
            Color c = bonus > 0 ? UITheme.Fx.BonusUp : UITheme.Fx.BonusDown;
            TextMesh plus = NewText(transform, bonus > 0 ? $"+{bonus}" : bonus.ToString(), Vector3.zero, 44f, TextAnchor.MiddleCenter, c, 19);
            Vector3 start = s.Home + new Vector3(s.dir * 24f, 112f, 0f);
            yield return Tween(0.24f, k =>
            {
                float fly = Mathf.Clamp01((k - 0.45f) / 0.55f);
                plus.transform.localPosition = Vector3.Lerp(start, s.Home, fly * fly);
                plus.transform.localScale = Vector3.one * (k < 0.45f ? Mathf.Lerp(0.6f, 1.1f, k / 0.45f) : Mathf.Lerp(1.1f, 0.6f, fly));
            });
            Destroy(plus.gameObject);
            if (s.die == null) yield break;
            s.die.SetFront(value.ToString(), c);
            Glow(ImpactFX.GlowTexture(), s.Home, c, 0.22f, 150f, 240f);
            Sfx.Play(bonus > 0 ? SfxId.Buff : SfxId.Debuff, 0.45f);
            yield return Pop(s, 1.5f, 0.14f);
        }
        yield return new WaitForSeconds(0.1f);   // 숫자를 읽을 틈
    }

    /// <summary>바닥에 닿았다: 나무 딸깍 소리와 흰 먼지</summary>
    private void Land(Side s, float power)
    {
        Sfx.Play(SfxId.Tock, 0.75f * power, 0.12f);
        Vector3 foot = s.dieRoot.localPosition + Vector3.down * DieSize * 0.5f;
        Glow(ImpactFX.GlowTexture(), foot, UITheme.Alpha(Color.Lerp(s.type, Color.white, 0.4f), 0.55f * power), 0.18f, 90f, 190f);
        Spark(foot, s.type, Mathf.RoundToInt(8 * power), 1.6f * power);
    }

    /// <summary>결과 숫자가 한 번 커졌다 돌아온다. 주사위도 살짝 번쩍인다</summary>
    private static IEnumerator Pop(Side s, float peak, float time)
    {
        RollingDie die = s.die;
        return Tween(time, k =>
        {
            if (die == null || s.die != die) return;
            float e = (1f - k) * (1f - k);
            die.FrontScale = Mathf.Lerp(1f, peak, e);
            die.Flash = 0.3f * e;
        });
    }

    // ─────────────────────────── 부딪치기 ───────────────────────────

    /// <summary>
    /// 두 주사위가 가운데에서 부딪친다. leftResult = 왼쪽 주사위의 결과.
    /// 캐릭터의 돌진과 같은 순간에 부딪친다 (HitTime 뒤).
    /// </summary>
    public IEnumerator Collide(Outcome leftResult)
    {
        RollingDie a = left.die, b = right.die;
        if (a == null || b == null) yield break;
        Vector3 mid = Vector3.zero;
        const float touch = DieSize * 0.5f;

        // 살짝 물러섰다가 달려든다
        yield return Tween(HitTime, k =>
        {
            float x = k < 0.35f ? Mathf.Lerp(DieX, DieX + 34f, k / 0.35f) : Mathf.Lerp(DieX + 34f, touch, Mathf.Pow((k - 0.35f) / 0.65f, 2f));
            left.dieRoot.localPosition = new Vector3(-x, 0f, 0f);
            right.dieRoot.localPosition = new Vector3(x, 0f, 0f);
        });
        if (a != left.die || b != right.die) yield break;

        if (leftResult == Outcome.Tie)
        {
            Glow(ImpactFX.RingTexture(), mid, Color.white, 0.3f, 60f, 300f);
            Spark(mid, Color.white, 16, 2.6f);
            yield return Tween(0.26f, k =>
            {
                float x = Mathf.Lerp(touch, DieX, 1f - (1f - k) * (1f - k)) + 40f * Mathf.Sin(k * Mathf.PI);
                left.dieRoot.localPosition = new Vector3(-x, 0f, 0f);
                right.dieRoot.localPosition = new Vector3(x, 0f, 0f);
                a.Dim = b.Dim = 0.75f * k;
            });
            yield break;
        }

        Side win = leftResult == Outcome.Win ? left : right, lose = win == left ? right : left;
        Glow(ImpactFX.StarTexture(), mid, Color.white, 0.22f, 300f, 60f, 160f);
        Glow(ImpactFX.RingTexture(), mid, win.type, 0.4f, 70f, 420f);
        Spark(mid, win.type, 26, 3f);
        Shatter(lose, lose.dir);

        // 이긴 주사위는 부순 자리를 지나쳤다가 제자리로
        RollingDie w = win.die;
        yield return Tween(0.34f, k =>
        {
            if (w == null || win.die != w) return;
            float x = Mathf.Lerp(win.dir * touch, win.dir * DieX, k * k) - win.dir * 70f * Mathf.Sin(k * Mathf.PI);
            win.dieRoot.localPosition = new Vector3(x, 0f, 0f);
            win.dieRoot.localScale = Vector3.one * DieSize * (1f + 0.22f * Mathf.Sin(k * Mathf.PI));
            w.Flash = 0.7f * (1f - k) * (1f - k);
        });
    }

    /// <summary>일방 공격: 주사위가 상대에게 날아가 박힌다. HitTime 뒤에 닿는다</summary>
    public IEnumerator Strike(bool onLeft, Unit victim)
    {
        Side s = onLeft ? left : right;
        RollingDie die = s.die;
        Camera cam = Camera.main;
        if (die == null || victim == null || cam == null) yield break;

        Vector3 at = victim.bodyRenderer != null ? victim.bodyRenderer.bounds.center : victim.transform.position + Vector3.up * 0.9f;
        Vector3 view = cam.WorldToViewportPoint(at);
        Vector3 to = transform.InverseTransformPoint(cam.ViewportToWorldPoint(new Vector3(view.x, view.y, Depth)));
        to.z = 0f;
        Vector3 from = s.Home;
        Quaternion rest = s.rest;
        float nextTrail = 0f;
        s.gear.gameObject.SetActive(false);   // 빈 톱니만 남지 않게
        s.range.text = "";
        yield return Tween(HitTime, k =>
        {
            if (die == null || s.die != die) return;
            float e = k * k;
            s.dieRoot.localPosition = Vector3.Lerp(from, to, e);
            s.dieRoot.localScale = Vector3.one * DieSize * Mathf.Lerp(1f, 0.5f, e);
            die.Spin = Quaternion.AngleAxis(-s.dir * 300f * e, Vector3.forward) * rest;
            if (k < nextTrail) return;
            nextTrail = k + 0.12f;
            Glow(ImpactFX.GlowTexture(), s.dieRoot.localPosition, UITheme.Alpha(s.type, 0.7f), 0.2f, 120f, 30f);
        });
        if (die == null || s.die != die) yield break;
        Spark(to, s.type, 12, 2f);
        ClearDie(s);
    }

    private void Shatter(Side s, float away)
    {
        if (s.die == null) return;
        DieShards.Burst(transform, s.dieRoot.localPosition, DieSize, away, s.type, s.metal, 17);
        Sfx.Play(SfxId.Break, 0.55f);
        ClearDie(s);
    }

    private void ClearDie(Side s)
    {
        if (s.die != null) Destroy(s.die.gameObject);
        s.die = null;
        s.range.text = "";
        s.gear.gameObject.SetActive(false);
    }

    // ─────────────────────────── 자리 잡기 ───────────────────────────

    private Side NewSide(float dir)
    {
        Side s = new Side { dir = dir };
        // 상대 쪽으로 살짝 튼 채 멈춘다 (옆면과 윗면이 보여야 입체로 읽힌다)
        s.rest = Quaternion.Euler(-17f, dir * 20f, 0f);
        s.dieRoot = new GameObject("DieRoot").transform;
        s.dieRoot.SetParent(transform, false);
        s.dieRoot.localPosition = s.Home;
        s.gear = NewSprite(transform, "Gear", SigArt.SpriteOf(SigArt.Gear(), new Vector2(0.5f, 0.5f)), Color.white, 13);
        FitWidth(s.gear, GearSize);
        s.gear.transform.localPosition = s.Home;
        s.gear.gameObject.SetActive(false);
        s.range = NewText(transform, "", s.Home + Vector3.down * 120f, 25f, TextAnchor.MiddleCenter, Color.white, 18);
        return s;
    }

    void LateUpdate()
    {
        Follow();
        foreach (Side s in new[] { left, right })
            if (s != null && s.gear.gameObject.activeSelf) s.gear.transform.Rotate(0f, 0f, s.gearSpeed * Time.deltaTime);
    }

    /// <summary>카메라 앞 위쪽 가운데에 붙는다. 화면 크기나 시야각이 달라도 1920x1080 기준으로 같은 크기</summary>
    private void Follow()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Transform c = cam.transform;
        float height = 2f * Depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), width = height * cam.aspect;
        float px = Mathf.Min(height / 1080f, width / 1920f);
        transform.rotation = c.rotation;
        transform.localScale = Vector3.one * px;

        // 시계판을 키웠거나 옮겨 놓았으면 왼쪽 판이 가려지지 않을 만큼 오른쪽으로
        float want = Mathf.Max(aside, 0f);
        if (ClockDial.TryGetRunRect(out Rect dial))
        {
            float overlap = (dial.xMax - 0.5f) * width / px + PlateX + SkillPlate.Width * 0.5f + 14f;
            bool under = dial.center.x < 0.4f && dial.yMax * height > height - (TopY + SkillPlate.Height) * px;
            want = under ? Mathf.Clamp(overlap, 0f, MaxAside) : 0f;
        }
        aside = aside < 0f ? want : Mathf.MoveTowards(aside, want, 900f * Time.deltaTime);
        transform.position = c.position + c.forward * Depth + c.up * (height * 0.5f - TopY * px) + c.right * aside * px;

        // 화면 위쪽에 있어서 그대로 두면 아래에서 올려다본 모양이 된다 → 주사위만 카메라를 똑바로 보게
        foreach (Side s in new[] { left, right })
            if (s != null) s.dieRoot.rotation = Quaternion.LookRotation(s.dieRoot.position - c.position, c.up);
    }

    // ─────────────────────────── 도구 ───────────────────────────

    /// <summary>한 번 튀어 오르는 높이 (0 → 1 → 0)</summary>
    private static float Hop(float k) { return 4f * k * (1f - k); }

    public static IEnumerator Tween(float time, Action<float> step)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            step(Mathf.Clamp01(t / time));
            yield return null;
        }
    }

    private void Glow(Texture2D tex, Vector3 at, Color color, float life, float fromPx, float toPx, float spin = 0f)
    {
        float px = transform.lossyScale.x;
        FxQuad.Spawn(tex, transform.TransformPoint(at), color, life, Vector2.one * fromPx * px, Vector2.one * toPx * px, 0f, spin).Order = Order + 20;
    }

    private void Spark(Vector3 at, Color color, int count, float speed)
    {
        ClashSpark.Burst(transform.TransformPoint(at), color, count, speed, Order + 20);
    }

    /// <summary>쇠테의 색: 고철은 탁한 쇠, 수제는 황동, 그 위는 등급의 빛</summary>
    private static Color MetalColor(CardRarity r)
    {
        Color c = DiceInfo.RarityColor(r);
        return r <= CardRarity.Scrap ? new Color(0.55f, 0.5f, 0.47f) : Color.Lerp(UITheme.Brass, c, 0.55f);
    }

    public static Color TypeColor(DiceDetail detail)
    {
        switch (detail)
        {
            case DiceDetail.Slash:  return UITheme.Fx.DieSlash;
            case DiceDetail.Thrust: return UITheme.Fx.DieThrust;
            case DiceDetail.Blunt:  return UITheme.Fx.DieBlunt;
            case DiceDetail.Guard:  return UITheme.Fx.DieGuard;
            case DiceDetail.Evade:  return UITheme.Fx.DieEvade;
            default:                return Color.white;
        }
    }

    private static Material overlay;

    public static SpriteRenderer NewSprite(Transform parent, string name, Sprite sprite, Color color, int order)
    {
        if (overlay == null) overlay = new Material(Resources.Load<Shader>("StageOverlay")) { name = "StageOverlay" };
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = Order + order;
        sr.sharedMaterial = overlay;
        return sr;
    }

    /// <summary>둥근 모서리 상자 (모서리가 px 단위에서도 보이게 100배로 키워 그린다)</summary>
    public static SpriteRenderer Box(Transform parent, string name, Vector2 size, Vector3 at, Color color, int order)
    {
        SpriteRenderer sr = NewSprite(parent, name, ProceduralSprites.RoundedBox(), color, order);
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = size / 100f;
        sr.transform.localScale = Vector3.one * 100f;
        sr.transform.localPosition = at;
        return sr;
    }

    public static void FitWidth(SpriteRenderer sr, float px)
    {
        sr.transform.localScale = Vector3.one * px / Mathf.Max(0.001f, sr.sprite.bounds.size.x);
    }

    private const int FontPx = 96;

    /// <summary>em = 글자 높이 (부모의 단위). TextMesh는 글꼴 1픽셀 = characterSize × 0.1</summary>
    public static TextMesh NewText(Transform parent, string text, Vector3 at, float em, TextAnchor anchor, Color color, int order)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.anchor = anchor;
        tm.alignment = TextAlignment.Center;
        tm.fontSize = FontPx;
        tm.characterSize = em * 10f / FontPx;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        Font font = DamagePopup.GetBuiltinFont();
        if (font != null)
        {
            tm.font = font;
            mr.sharedMaterial = font.material;
        }
        mr.sortingOrder = Order + order;
        return tm;
    }

    public static float TextWidth(string text, float em)
    {
        Font font = DamagePopup.GetBuiltinFont();
        if (font == null || string.IsNullOrEmpty(text)) return 0f;
        font.RequestCharactersInTexture(text, FontPx, FontStyle.Bold);
        int px = 0;
        foreach (char ch in text)
            if (font.GetCharacterInfo(ch, out CharacterInfo info, FontPx, FontStyle.Bold)) px += info.advance;
        return px * em / FontPx;
    }
}
