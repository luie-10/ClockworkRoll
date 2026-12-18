using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 무대 뒤 '태엽 장치' 배경 — 톱니 · 시계 · 기둥 · 배관은 sculta 소품(StageBackdrop.Model), 나머지는 코드로 만든다.
///
///   - 맞물려 도는 톱니바퀴 사슬 (좌/우), 시계 뒤 큰 톱니, 멀리 있는 흐릿한 톱니들
///   - 큰 시계(문자판 + 바늘), 흔들리는 추, 기둥, 파이프, 바닥, 뒷벽, 호박색 조명
///
/// 모든 톱니는 하나의 '주 회전각'에 톱니 수 비율로 묶여 있어서 실제로 맞물린 것처럼 돈다.
///   - StageBackdrop.Impact(세기) : 맞물림에서 충격이 들어갈 때 → 태엽이 확 감기듯 빨라졌다가 서서히 원래대로
///   - StageBackdrop.SetTempo(감정 단계) : 감정이 오를수록 기본 회전이 빨라진다
///
/// 빈 오브젝트에 붙이면 Play 시작 때 생성된다 (편집 화면에서는 보이지 않음).
/// 기준 위치는 이 오브젝트의 위치 — 무대 중앙(바닥 높이)에 두면 된다.
/// Battle Stage의 Backdrop이 ClockTower인 무대에서 켜진다.
///
/// 변형: 0 황동 태엽탑 (인스펙터 값) / 1 녹슨 태엽탑 (붉은 녹 + 연기) / 2 물에 잠긴 태엽탑 (푸른 쇠 + 바닥에 찬 물 + 물방울)
/// </summary>
public class ClockworkBackdrop : StageBackdrop
{
    public override BackdropType Type { get { return BackdropType.ClockTower; } }
    public override int VariantCount { get { return 3; } }
    public override string VariantName { get { return Variant == 1 ? "녹슨 태엽탑" : Variant == 2 ? "물에 잠긴 태엽탑" : "황동 태엽탑"; } }

    private Color[] inspectorColors;   // 변형 0 = 처음 지을 때의 인스펙터 색 (황동, 구리, 쇠, 조명)

    [Header("회전")]
    [Tooltip("평상시 주 회전 속도 (도/초)")]
    public float baseSpeed = 14f;
    [Tooltip("감정 단계 1당 빨라지는 비율")]
    public float tempoPerEmotion = 0.35f;
    [Tooltip("Impact(1) 한 번에 더해지는 회전 속도 (도/초)")]
    public float impactSpin = 520f;
    [Tooltip("임팩트로 빨라진 속도가 원래대로 돌아오는 빠르기")]
    public float impulseDecay = 2.8f;

    [Header("색")]
    public Color brass = new Color(0.72f, 0.55f, 0.24f);
    public Color copper = new Color(0.66f, 0.36f, 0.22f);
    public Color iron = new Color(0.28f, 0.28f, 0.31f);
    public Color lampColor = new Color(1f, 0.72f, 0.4f);

    private class Gear
    {
        public Transform transform;
        public float phase;   // 시작 각도 (도)
        public float ratio;   // 주 회전각 대비 회전 비율 (부호 = 방향)
    }

    private readonly List<Gear> gears = new List<Gear>();
    private Transform minuteHand, hourHand, pendulum;
    private Light lamp;
    private float lampBaseIntensity;

    private float masterAngle;   // 모든 톱니가 따라가는 주 회전각
    private float impulse;       // 임팩트로 더해진 속도 (점점 줄어듦)
    private float tempo = 1f;
    private float pendulumTime;

    private Material brassMat, copperMat, ironMat;

    private const float Module = 0.25f;   // 톱니 크기 단위 (같은 값이어야 맞물림)

    // ─────────────────────────── 배경 이벤트 ───────────────────────────

    protected override void OnShown()
    {
        // 다른 배경이 바꿔 둔 하늘색/주변광을 태엽탑에 맞게 되돌린다
        if (Variant == 1)
            ApplyAtmosphere(new Color(0.12f, 0.06f, 0.04f), 0.018f, new Color(0.2f, 0.13f, 0.1f), new Color(0.08f, 0.04f, 0.03f), 0.7f);
        else if (Variant == 2)
            ApplyAtmosphere(new Color(0.04f, 0.07f, 0.1f), 0.02f, new Color(0.12f, 0.16f, 0.22f), new Color(0.03f, 0.05f, 0.08f), 0.6f);
        else
            ApplyAtmosphere(Color.black, 0f, new Color(0.2f, 0.18f, 0.15f), new Color(0.05f, 0.045f, 0.04f), 0.8f);   // 안개 없이 또렷하게
    }

    /// <summary>변형에 맞춰 금속 색을 바꾼다 (Build 직전)</summary>
    private void ApplyPalette()
    {
        if (inspectorColors == null) inspectorColors = new[] { brass, copper, iron, lampColor };

        brass = inspectorColors[0]; copper = inspectorColors[1]; iron = inspectorColors[2]; lampColor = inspectorColors[3];
        if (Variant == 1)   // 녹슨: 붉은 녹, 탁한 주황 조명
        {
            brass = new Color(0.5f, 0.3f, 0.17f); copper = new Color(0.45f, 0.2f, 0.11f);
            iron = new Color(0.22f, 0.18f, 0.16f); lampColor = new Color(1f, 0.45f, 0.25f);
        }
        else if (Variant == 2)   // 물에 잠긴: 푸르게 바랜 쇠, 차가운 조명
        {
            brass = new Color(0.45f, 0.55f, 0.55f); copper = new Color(0.3f, 0.48f, 0.45f);
            iron = new Color(0.18f, 0.22f, 0.27f); lampColor = new Color(0.55f, 0.78f, 1f);
        }
    }

    /// <summary>변형 전용 소품: 녹슨 탑엔 연기, 잠긴 탑엔 바닥의 물과 떨어지는 물방울</summary>
    private void BuildVariantExtras()
    {
        if (Variant == 1)
        {
            MakeMotes(root, "Smoke", new Vector3(0f, 2f, 9f), new Vector3(26f, 3f, 8f), 14f, new Color(0.35f, 0.3f, 0.28f, 0.25f), 2.2f, -0.02f, 7f);
            MakeMotes(root, "Embers", new Vector3(0f, 0.5f, 4f), new Vector3(18f, 1f, 6f), 10f, new Color(1f, 0.5f, 0.2f, 0.9f), 0.06f, -0.08f, 3f);
        }
        else if (Variant == 2)
        {
            Transform water = Block("Water", new Vector3(0f, 0.03f, 8f), new Vector3(60f, 0.04f, 40f), MakeMaterial(new Color(0.04f, 0.08f, 0.1f), 0.85f, 0.97f), root);
            water.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MakeMotes(root, "Drips", new Vector3(0f, 11f, 8f), new Vector3(24f, 0.5f, 10f), 18f, new Color(0.6f, 0.8f, 1f, 0.8f), 0.05f, 0.6f, 2.5f);
        }
    }

    /// <summary>충격 임팩트 — 태엽이 확 감긴다. strength 1 = 큰 충격, 0.3 = 가벼운 충돌.</summary>
    protected override void OnImpact(float strength)
    {
        impulse += impactSpin * strength;

        // 조명이 순간 밝아진다
        if (lamp != null) lamp.intensity = lampBaseIntensity * (1f + 1.2f * strength);
    }

    /// <summary>감정 단계(0~5)에 맞춰 기본 회전 속도를 바꾼다.</summary>
    protected override void OnTempo(int emotionLevel)
    {
        tempo = 1f + tempoPerEmotion * emotionLevel;
    }

    // ─────────────────────────── 매 프레임 ───────────────────────────

    void Update()
    {
        if (!IsActive) return;
        float dt = Time.deltaTime;

        impulse *= Mathf.Exp(-impulseDecay * dt);
        float speed = baseSpeed * tempo + impulse;
        masterAngle += speed * dt;

        foreach (Gear g in gears)
            g.transform.localRotation = Quaternion.Euler(0f, 0f, g.phase + masterAngle * g.ratio);

        // 시계 바늘: 시계 방향(화면 기준) = -Z 회전
        if (minuteHand != null) minuteHand.localRotation = Quaternion.Euler(0f, 0f, -masterAngle * 0.5f);
        if (hourHand != null) hourHand.localRotation = Quaternion.Euler(0f, 0f, -masterAngle * 0.5f / 12f);

        // 추: 회전 속도가 빠를수록 빨리 흔들린다
        pendulumTime += dt * (speed / baseSpeed);
        if (pendulum != null) pendulum.localRotation = Quaternion.Euler(0f, 0f, 18f * Mathf.Sin(pendulumTime * 2.2f));

        if (lamp != null) lamp.intensity = Mathf.Lerp(lamp.intensity, lampBaseIntensity, dt * 4f);
    }

    // ─────────────────────────── 무대 구성 ───────────────────────────

    private Transform root;   // 생성물이 들어갈 부모 (StageBackdrop.content)

    protected override void Build(Transform contentRoot)
    {
        root = contentRoot;
        gears.Clear();
        ApplyPalette();
        brassMat = MakeMaterial(brass, 0.85f, 0.55f);
        copperMat = MakeMaterial(copper, 0.8f, 0.5f);
        ironMat = MakeMaterial(iron, 0.6f, 0.35f);

        // 바닥 / 뒷벽
        Block("Floor", new Vector3(0f, -0.11f, 10f), new Vector3(60f, 0.2f, 44f), MakeMaterial(new Color(0.11f, 0.1f, 0.09f), 0.2f, 0.3f));
        Block("BackWall", new Vector3(0f, 8f, 17f), new Vector3(60f, 30f, 0.5f), MakeMaterial(new Color(0.07f, 0.065f, 0.06f), 0f, 0.1f));

        // 큰 시계 + 그 뒤의 큰 톱니
        Vector3 clockCenter = new Vector3(0f, 6.5f, 11.5f);
        BuildClock(clockCenter, 3.6f);
        Gear behindClock = AddGear("ClockGear", new Vector2(0f, 6.5f), 12.6f, 40, 0.5f, 0.35f, brassMat);
        Chain(behindClock, 12.6f, new[] { (35f, 16), (-30f, 10) }, ironMat);
        Chain(behindClock, 12.6f, new[] { (145f, 16), (210f, 10) }, ironMat);

        // 좌우 톱니 사슬 (아래쪽 톱니는 바닥에 반쯤 묻힌다)
        Gear left = AddGear("LeftGear", new Vector2(-9.5f, 6f), 9.5f, 30, 1f, 0.4f, copperMat);
        Chain(left, 9.5f, new[] { (-40f, 14), (-100f, 24), (60f, 12) }, brassMat);

        Gear right = AddGear("RightGear", new Vector2(9.5f, 6f), 9.5f, 30, -1f, 0.4f, copperMat);
        Chain(right, 9.5f, new[] { (220f, 14), (280f, 24), (120f, 12) }, brassMat);

        // 멀리 있는 흐릿한 톱니들 (따로 천천히 돈다)
        Material farMat = MakeMaterial(iron * 0.6f, 0.4f, 0.2f);
        AddGear("FarGear", new Vector2(-15f, 9f), 15.5f, 48, 0.25f, 0.5f, farMat, 0.3f);
        AddGear("FarGear", new Vector2(15.5f, 2.5f), 15.5f, 44, -0.3f, 0.5f, farMat, 0.3f);
        AddGear("FarGear", new Vector2(-16f, -1f), 15.5f, 36, 0.4f, 0.5f, farMat, 0.3f);

        // 기둥 + 파이프
        for (int s = -1; s <= 1; s += 2)
            Model("TowerPillar", new Vector3(13f * s, 0f, 8f), Vector3.zero, Vector3.one, root, ("Iron", ironMat), ("Brass", brassMat));
        for (int i = 0; i < 3; i++)
        {
            Vector3 c = new Vector3(0f, 10.2f + i * 0.7f, 13.5f + i * 0.4f);
            PipeRun(c + Vector3.left * 24f, c + Vector3.right * 24f, 0.35f, 4f + i, copperMat, root);
        }

        // 호박색 조명 (임팩트 때 번쩍)
        GameObject lampGO = new GameObject("ClockLamp");
        lampGO.transform.SetParent(root, false);
        lampGO.transform.localPosition = new Vector3(0f, 6f, 7f);
        lamp = lampGO.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = lampColor;
        lamp.range = 18f;
        lamp.intensity = lampBaseIntensity = 1.6f;

        BuildVariantExtras();
    }

    private void BuildClock(Vector3 center, float radius)
    {
        Material ink = MakeMaterial(iron * 0.6f, 0.4f, 0.35f);
        Transform clock = ClockFace(center, radius, brassMat, MakeMaterial(new Color(0.82f, 0.77f, 0.62f), 0.1f, 0.4f), ink, root);
        hourHand = ClockHand(clock, "hour", radius * 0.5f, radius * 0.055f, ink);
        minuteHand = ClockHand(clock, "minute", radius * 0.78f, radius * 0.075f, ink);

        // 시계 아래 추
        pendulum = Model("Pendulum", new Vector3(0f, -radius, 0.3f), Vector3.zero, Vector3.one, clock, ("Brass", brassMat));
    }

    // ─────────────────────────── 톱니 ───────────────────────────

    /// <summary>톱니 하나 생성. ratio = 주 회전각 대비 회전 비율. 톱니 수는 Gears.sculta에 있는 것만 (10 12 14 16 24 30 36 40 44 48).</summary>
    private Gear AddGear(string name, Vector2 xy, float z, int teeth, float ratio, float thickness, Material mat, float phase = 0f)
    {
        GameObject go = new GameObject(name + " T" + teeth);
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(xy.x, xy.y, z);

        Model("Gears/g" + teeth, Vector3.zero, Vector3.zero, new Vector3(1f, 1f, thickness / 0.35f), go.transform, ("Body", mat), ("Hub", ironMat));

        Gear gear = new Gear { transform = go.transform, phase = phase, ratio = ratio };
        gears.Add(gear);
        return gear;
    }

    /// <summary>
    /// start 톱니에 맞물리는 톱니들을 차례로 붙인다. links = (이전 톱니에서 본 방향(도), 톱니 수).
    /// 중심 거리 = 두 피치 반지름의 맞물림, 회전 비율 = -이전비율 × 이전톱니/새톱니, 시작 각도는 톱니가 엇갈리게 맞춘다.
    /// </summary>
    private void Chain(Gear start, float z, (float angleDeg, int teeth)[] links, Material mat)
    {
        Gear prev = start;
        int prevTeeth = TeethOf(start);

        foreach ((float angleDeg, int teeth) in links)
        {
            float dist = PitchRadius(prevTeeth) + PitchRadius(teeth);
            float a = angleDeg * Mathf.Deg2Rad;
            Vector3 p = prev.transform.localPosition + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * dist;

            float ratio = -prev.ratio * prevTeeth / teeth;

            // 맞물림 위상: 이전 톱니의 '이'가 접점에 오면 새 톱니는 '골'이 오도록
            float sPrev = 360f / prevTeeth, sNew = 360f / teeth;
            float betaPrev = angleDeg - prev.phase - 0.3f * sPrev;
            float phase = angleDeg + 180f - 0.3f * sNew - betaPrev * prevTeeth / teeth - sNew * 0.5f;

            Gear g = AddGear("ChainGear", new Vector2(p.x, p.y), z, teeth, ratio, 0.3f, mat, phase);
            prev = g;
            prevTeeth = teeth;
        }
    }

    private static int TeethOf(Gear g)
    {
        // 이름 끝의 "T숫자"에서 톱니 수를 읽는다
        string n = g.transform.name;
        int idx = n.LastIndexOf('T');
        return int.Parse(n.Substring(idx + 1));
    }

    private static float PitchRadius(int teeth)
    {
        return Module * teeth * 0.5f;
    }

    // ─────────────────────────── 기본 도형 유틸 ───────────────────────────

    // 부모를 root(content)로 고정한 짧은 버전
    private void Block(string name, Vector3 pos, Vector3 scale, Material mat)
    {
        Block(name, pos, scale, mat, root);
    }
}
