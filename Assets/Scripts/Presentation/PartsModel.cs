using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 편집기에서 부품(상자 · 공 · 원기둥 · 캡슐)으로 조립한 3D 적을 짓는다.
///   루트(Unit · 클릭용 BoxCollider) → Model(크기) → Body(발밑 축) → Head(목) · FrontArm/BackArm(어깨) → 무기는 앞팔에
/// 뼈대가 없으므로 동작은 PartsRig가 마디를 코드로 돌려서 흉내 낸다 (Unit.PlayAnim → PartsRig.Play).
/// 부품의 크기는 실제 크기 (원기둥 · 캡슐도 높이 = 크기 Y).
/// </summary>
public static class PartsModel
{
    private static Shader standard;

    /// <summary>앞(-X)을 카메라 쪽(-Z)으로 이만큼 돌려 세운다 — 전투 카메라(+Z를 봄)에서 얼굴과 앞모습이 보이게</summary>
    public const float Yaw = -32f;

    public static GameObject Build(List<CustomPart> parts, float scale, string name)
    {
        GameObject root = new GameObject(string.IsNullOrEmpty(name) ? "PartsEnemy" : name);
        Transform model = new GameObject("Model").transform;
        model.SetParent(root.transform, false);
        model.localScale = Vector3.one * Mathf.Clamp(scale, 0.3f, 3f);
        model.localRotation = Quaternion.Euler(0f, Yaw, 0f);   // 옆모습 그대로가 아니라 카메라 쪽으로 살짝 돌린 3/4 모습

        Transform body = Pivot("Body", model, Vector3.zero);
        Vector3 headAt = PivotPoint(parts, PartGroup.Head, false, new Vector3(0f, 1.6f, 0f));
        Vector3 frontAt = PivotPoint(parts, PartGroup.FrontArm, true, Vector3.zero, PartGroup.Weapon);
        Vector3 backAt = PivotPoint(parts, PartGroup.BackArm, true, new Vector3(0f, 1.3f, 0.35f));
        Transform head = Pivot("Head", body, headAt);
        Transform front = Pivot("FrontArm", body, frontAt);
        Transform back = Pivot("BackArm", body, backAt);

        Renderer[] renderers = new Renderer[parts.Count];
        for (int i = 0; i < parts.Count; i++)
        {
            CustomPart p = parts[i];
            Transform parent = body;
            switch (p.group)
            {
                case PartGroup.Head: parent = head; break;
                case PartGroup.FrontArm:
                case PartGroup.Weapon: parent = front; break;
                case PartGroup.BackArm: parent = back; break;
            }
            renderers[i] = MakePart(p, parent, i);
        }

        // 클릭(대상 지정)용 콜라이더: 부품 전체를 감싸는 상자 (루트 기준)
        Bounds b = new Bounds(root.transform.position + Vector3.up, Vector3.one * 0.5f);
        bool first = true;
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = b.center - root.transform.position;
        col.size = new Vector3(Mathf.Max(0.8f, b.size.x), Mathf.Max(0.8f, b.size.y), Mathf.Max(0.8f, b.size.z));

        PartsRig rig = model.gameObject.AddComponent<PartsRig>();
        rig.Setup(body, head, front, back, renderers);
        return root;
    }

    private static Transform Pivot(string name, Transform parent, Vector3 at)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = at;   // Body가 원점에 있으므로 Body 기준 위치 = 적 기준 위치
        return t;
    }

    /// <summary>
    /// 마디의 축: 머리는 부품들의 아래 가운데(목), 팔은 위 가운데(어깨).
    /// 그 마디에 부품이 없으면 fallbackGroup(앞팔이 없을 때의 무기 — 손잡이)의 가운데, 그것도 없으면 기본값
    /// </summary>
    private static Vector3 PivotPoint(List<CustomPart> parts, PartGroup group, bool top, Vector3 fallback, PartGroup? fallbackGroup = null)
    {
        if (GroupBounds(parts, group, out Bounds b))
            return new Vector3(b.center.x, top ? b.max.y : b.min.y, b.center.z);
        if (fallbackGroup.HasValue && GroupBounds(parts, fallbackGroup.Value, out Bounds w))
            return w.center;
        return fallback;
    }

    private static bool GroupBounds(List<CustomPart> parts, PartGroup group, out Bounds b)
    {
        b = new Bounds();
        bool any = false;
        foreach (CustomPart p in parts)
        {
            if (p.group != group) continue;
            Bounds pb = new Bounds(p.pos, Abs(p.scale));
            if (!any) { b = pb; any = true; }
            else b.Encapsulate(pb);
        }
        return any;
    }

    private static Vector3 Abs(Vector3 v) { return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }

    private static Renderer MakePart(CustomPart p, Transform pivot, int index)
    {
        PrimitiveType type;
        switch (p.shape)
        {
            case PartShape.Sphere:   type = PrimitiveType.Sphere; break;
            case PartShape.Cylinder: type = PrimitiveType.Cylinder; break;
            case PartShape.Capsule:  type = PrimitiveType.Capsule; break;
            default:                 type = PrimitiveType.Cube; break;
        }
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = "Part" + index;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);   // 클릭은 루트의 상자 하나로
        go.transform.SetParent(pivot, false);
        // pivot의 부모(Body)는 원점에 있으므로 pivot.localPosition이 곧 마디의 위치
        Vector3 pivotPos = pivot.name == "Body" ? Vector3.zero : pivot.localPosition;
        go.transform.localPosition = p.pos - pivotPos;
        go.transform.localRotation = Quaternion.Euler(p.rot);
        Vector3 s = p.scale;
        if (type == PrimitiveType.Cylinder || type == PrimitiveType.Capsule) s.y *= 0.5f;   // 기본 높이가 2라서
        go.transform.localScale = s;

        Renderer r = go.GetComponent<Renderer>();
        r.material = MakeMaterial(p.color, p.finish);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return r;
    }

    public static Material MakeMaterial(Color color, PartFinish finish)
    {
        if (standard == null) standard = Shader.Find("Standard");
        Material m = new Material(standard);
        color.a = 1f;
        m.color = color;
        float metal = 0f, gloss = 0.2f;
        switch (finish)
        {
            case PartFinish.Glossy: gloss = 0.65f; break;
            case PartFinish.Metal:  metal = 0.85f; gloss = 0.62f; break;
            case PartFinish.Glow:   gloss = 0.5f; break;
        }
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Glossiness", gloss);
        if (finish == PartFinish.Glow)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 1.3f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        return m;
    }

    // ─────────────────────────── 템플릿 (처음 시작할 모양) ───────────────────────────

    public static readonly string[] TemplateNames = { "태엽 병정", "괘종 기둥", "네 발 짐승" };

    public static List<CustomPart> Template(int index, Color tint)
    {
        Color dark = new Color(0.16f, 0.13f, 0.12f), brass = new Color(0.86f, 0.66f, 0.33f), steel = new Color(0.8f, 0.82f, 0.86f);
        Color skin = new Color(0.93f, 0.8f, 0.66f), wood = new Color(0.5f, 0.24f, 0.1f), ivory = new Color(0.95f, 0.9f, 0.8f);
        List<CustomPart> l = new List<CustomPart>();
        void Add(PartShape s, PartGroup g, PartFinish f, Vector3 pos, Vector3 size, Color c, Vector3 rot = default(Vector3))
        {
            l.Add(new CustomPart { shape = s, group = g, finish = f, pos = pos, scale = size, color = c, rot = rot });
        }

        switch (index)
        {
            case 1:   // 괘종 기둥: 나무 몸통 + 문자판 얼굴 + 빛나는 진자 창 + 지팡이
                Add(PartShape.Box, PartGroup.Body, PartFinish.Glossy, new Vector3(0f, 0.95f, 0f), new Vector3(0.7f, 1.6f, 0.6f), wood);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Glossy, new Vector3(0f, 0.08f, 0f), new Vector3(0.86f, 0.16f, 0.76f), dark);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Glow, new Vector3(-0.33f, 0.75f, 0f), new Vector3(0.04f, 0.6f, 0.34f), new Color(0.35f, 0.8f, 1f));
                Add(PartShape.Box, PartGroup.Head, PartFinish.Glossy, new Vector3(0f, 1.95f, 0f), new Vector3(0.76f, 0.6f, 0.64f), wood);
                Add(PartShape.Cylinder, PartGroup.Head, PartFinish.Glossy, new Vector3(-0.36f, 1.95f, 0f), new Vector3(0.48f, 0.06f, 0.48f), ivory, new Vector3(0f, 0f, 90f));
                Add(PartShape.Box, PartGroup.Head, PartFinish.Matte, new Vector3(-0.4f, 2.0f, 0f), new Vector3(0.03f, 0.18f, 0.03f), dark);
                Add(PartShape.Sphere, PartGroup.Head, PartFinish.Metal, new Vector3(0f, 2.32f, 0f), new Vector3(0.16f, 0.16f, 0.16f), brass);
                Add(PartShape.Capsule, PartGroup.FrontArm, PartFinish.Glossy, new Vector3(0f, 1.25f, -0.4f), new Vector3(0.13f, 0.6f, 0.13f), wood);
                Add(PartShape.Capsule, PartGroup.BackArm, PartFinish.Glossy, new Vector3(0f, 1.25f, 0.4f), new Vector3(0.13f, 0.6f, 0.13f), wood);
                Add(PartShape.Cylinder, PartGroup.Weapon, PartFinish.Metal, new Vector3(-0.08f, 0.6f, -0.44f), new Vector3(0.05f, 1.0f, 0.05f), brass);
                break;
            case 2:   // 네 발 짐승: 누운 캡슐 몸통 + 네 다리 + 머리 · 빛나는 눈 + 꼬리
                Add(PartShape.Capsule, PartGroup.Body, PartFinish.Matte, new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 1.2f, 0.5f), tint, new Vector3(0f, 0f, 90f));
                Add(PartShape.Box, PartGroup.Body, PartFinish.Matte, new Vector3(-0.35f, 0.3f, -0.17f), new Vector3(0.14f, 0.6f, 0.14f), dark);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Matte, new Vector3(-0.35f, 0.3f, 0.17f), new Vector3(0.14f, 0.6f, 0.14f), dark);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Matte, new Vector3(0.35f, 0.3f, -0.17f), new Vector3(0.14f, 0.6f, 0.14f), dark);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Matte, new Vector3(0.35f, 0.3f, 0.17f), new Vector3(0.14f, 0.6f, 0.14f), dark);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Metal, new Vector3(0.72f, 0.98f, 0f), new Vector3(0.5f, 0.08f, 0.08f), brass, new Vector3(0f, 0f, -35f));
                Add(PartShape.Sphere, PartGroup.Head, PartFinish.Matte, new Vector3(-0.62f, 1.05f, 0f), new Vector3(0.46f, 0.42f, 0.42f), tint);
                Add(PartShape.Box, PartGroup.Head, PartFinish.Matte, new Vector3(-0.88f, 0.98f, 0f), new Vector3(0.26f, 0.16f, 0.2f), dark);
                Add(PartShape.Sphere, PartGroup.Head, PartFinish.Glow, new Vector3(-0.78f, 1.13f, -0.13f), new Vector3(0.07f, 0.07f, 0.07f), new Color(1f, 0.35f, 0.25f));
                Add(PartShape.Sphere, PartGroup.Head, PartFinish.Glow, new Vector3(-0.78f, 1.13f, 0.13f), new Vector3(0.07f, 0.07f, 0.07f), new Color(1f, 0.35f, 0.25f));
                break;
            default:  // 태엽 병정: 다리 둘 · 몸통 · 허리띠 · 머리 · 모자 · 팔 둘 · 칼
                Add(PartShape.Box, PartGroup.Body, PartFinish.Matte, new Vector3(0f, 0.42f, -0.13f), new Vector3(0.2f, 0.84f, 0.18f), dark);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Matte, new Vector3(0f, 0.42f, 0.13f), new Vector3(0.2f, 0.84f, 0.18f), dark);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Glossy, new Vector3(0f, 1.12f, 0f), new Vector3(0.42f, 0.62f, 0.56f), tint);
                Add(PartShape.Box, PartGroup.Body, PartFinish.Metal, new Vector3(0f, 0.84f, 0f), new Vector3(0.44f, 0.08f, 0.58f), brass);
                Add(PartShape.Sphere, PartGroup.Head, PartFinish.Matte, new Vector3(0f, 1.62f, 0f), new Vector3(0.42f, 0.42f, 0.42f), skin);
                Add(PartShape.Cylinder, PartGroup.Head, PartFinish.Glossy, new Vector3(0f, 1.92f, 0f), new Vector3(0.34f, 0.3f, 0.34f), dark);
                Add(PartShape.Box, PartGroup.Head, PartFinish.Metal, new Vector3(-0.17f, 1.8f, 0f), new Vector3(0.1f, 0.04f, 0.3f), brass);
                Add(PartShape.Capsule, PartGroup.FrontArm, PartFinish.Glossy, new Vector3(0f, 1.08f, -0.36f), new Vector3(0.16f, 0.6f, 0.16f), tint);
                Add(PartShape.Capsule, PartGroup.BackArm, PartFinish.Glossy, new Vector3(0f, 1.08f, 0.36f), new Vector3(0.16f, 0.6f, 0.16f), tint);
                Add(PartShape.Box, PartGroup.Weapon, PartFinish.Metal, new Vector3(-0.34f, 0.8f, -0.38f), new Vector3(0.75f, 0.06f, 0.05f), steel);
                Add(PartShape.Box, PartGroup.Weapon, PartFinish.Metal, new Vector3(-0.02f, 0.8f, -0.38f), new Vector3(0.05f, 0.2f, 0.09f), brass);
                break;
        }
        return l;
    }
}

/// <summary>
/// 부품 조립 적의 동작: 숨쉬기(늘) + 맞물림 동작(Slash · Thrust · Blunt · Guard · Evade · Hit) + 쓰러짐(Down).
/// 각도는 화면 평면(Z축) 기준 — 플레이어가 왼쪽(-X)에 있으므로 '+'가 앞으로 숙이기, 팔은 '-'가 앞으로 들기.
/// </summary>
public class PartsRig : MonoBehaviour
{
    private Transform body, head, front, back;
    private Vector3 bodyPos0;
    private Quaternion head0, front0, back0;
    private Renderer[] renderers;
    private Color[] baseColors;
    private Color[] baseEmission;

    private string action;
    private float t, phase;
    private bool down;
    private float downT;
    private float hitT = -1f;
    private bool colorsDirty;

    /// <summary>편집기 미리보기: 이 번호의 부품을 깜빡여 표시 (-1 = 없음)</summary>
    [System.NonSerialized] public int highlight = -1;
    private int shownHighlight = -1;

    private const float Duration = 0.62f;

    public void Setup(Transform body, Transform head, Transform front, Transform back, Renderer[] renderers)
    {
        this.body = body; this.head = head; this.front = front; this.back = back;
        this.renderers = renderers;
        bodyPos0 = body.localPosition;
        head0 = head.localRotation;
        front0 = front.localRotation;
        back0 = back.localRotation;
        baseColors = new Color[renderers.Length];
        baseEmission = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            baseColors[i] = renderers[i].material.color;
            baseEmission[i] = renderers[i].material.IsKeywordEnabled("_EMISSION") ? renderers[i].material.GetColor("_EmissionColor") : Color.black;
        }
        phase = Random.value * 10f;
    }

    public void Play(string trigger)
    {
        if (trigger == "Down") { down = true; downT = 0f; action = null; colorsDirty = true; return; }
        if (down) return;
        if (trigger == "Idle") { action = null; return; }
        if (trigger == "Hit") { hitT = 0f; colorsDirty = true; }
        action = trigger;
        t = 0f;
    }

    /// <summary>쓰러진 자세를 풀고 처음 모습으로 (편집기 미리보기)</summary>
    public void ResetPose()
    {
        down = false; action = null; hitT = -1f; colorsDirty = true;
    }

    private static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    // 동작 곡선: 들어올리기(Wind) → 내려치기(Strike) / 유지(Hold)
    private static float Wind(float x) { return x < 0.35f ? Ease(x / 0.35f) : x < 0.5f ? 1f - Ease((x - 0.35f) / 0.15f) : 0f; }
    private static float Strike(float x) { return x < 0.35f ? 0f : x < 0.5f ? Ease((x - 0.35f) / 0.15f) : 1f - Ease((x - 0.5f) / 0.5f); }
    private static float Hold(float x) { return x < 0.15f ? Ease(x / 0.15f) : x < 0.7f ? 1f : 1f - Ease((x - 0.7f) / 0.3f); }

    void Update()
    {
        if (body == null) return;
        float dt = Time.deltaTime;
        phase += dt;
        float idle = down ? 0f : 1f;

        // 숨쉬기: 몸이 오르내리고 팔 · 머리가 살짝 흔들린다
        Vector3 off = new Vector3(0f, Mathf.Sin(phase * 2.4f) * 0.025f * idle, 0f);
        float lean = Mathf.Sin(phase * 1.2f) * 1.5f * idle;
        float frontA = Mathf.Sin(phase * 2.4f + 0.6f) * 4f * idle;
        float backA = -frontA * 0.7f;
        float headA = Mathf.Sin(phase * 1.7f) * 3f * idle;
        float squash = 1f;

        if (action != null)
        {
            t += dt / Duration;
            if (t >= 1f) action = null;
            else
            {
                float w = Wind(t), h = Strike(t), g = Hold(t);
                switch (action)
                {
                    case "Slash":
                        frontA += -150f * w - 60f * h; backA += 20f * w - 10f * h;
                        lean += -4f * w + 12f * h; headA += 12f * h;
                        break;
                    case "Thrust":
                        frontA += 30f * w - 95f * h; off.x += 0.1f * w - 0.3f * h;
                        lean += -3f * w + 10f * h; headA += 10f * h;
                        break;
                    case "Blunt":
                        frontA += -175f * w - 30f * h; backA += -105f * w - 18f * h;
                        lean += -10f * w + 16f * h; headA += 14f * h;
                        squash = 1f - 0.08f * h; off.y -= 0.05f * h;
                        break;
                    case "Guard":
                        frontA += -85f * g; backA += -70f * g; lean += -5f * g; squash = 1f - 0.06f * g;
                        break;
                    case "Evade":
                        lean += -18f * g; off.x += 0.35f * g; off.y += 0.12f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.4f));
                        break;
                    case "Hit":
                    {
                        float k = 1f - Ease(t);
                        lean += -14f * k; off.x += 0.12f * k;
                        headA += Mathf.Sin(t * 60f) * 6f * k;
                        break;
                    }
                }
            }
        }

        float fall = 0f;
        if (down)
        {
            downT += dt;
            fall = Ease(downT / 0.55f);
            lean = Mathf.Lerp(lean, -86f, fall);   // 뒤(플레이어 반대쪽)로 넘어간다
            off.y -= 0.05f * fall;
            frontA = Mathf.Lerp(frontA, 20f, fall);
            backA = Mathf.Lerp(backA, 30f, fall);
        }

        body.localPosition = bodyPos0 + off;
        body.localRotation = Quaternion.Euler(0f, 0f, lean);
        body.localScale = new Vector3(1f, squash, 1f);
        front.localRotation = front0 * Quaternion.Euler(0f, 0f, frontA);
        back.localRotation = back0 * Quaternion.Euler(0f, 0f, backA);
        head.localRotation = head0 * Quaternion.Euler(0f, 0f, headA);

        UpdateColors(dt, fall);
    }

    private void UpdateColors(float dt, float fall)
    {
        bool hitting = hitT >= 0f;
        if (hitting)
        {
            hitT += dt;
            if (hitT > 0.14f) { hitT = -1f; hitting = false; colorsDirty = true; }
        }
        bool fading = down && fall < 1f;
        bool pulsing = highlight >= 0 && highlight < renderers.Length;
        if (!hitting && !fading && !pulsing && !colorsDirty && shownHighlight < 0) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            Color c = baseColors[i];
            if (down) c = Color.Lerp(c, c * 0.32f, fall);
            if (hitting) c = Color.Lerp(c, new Color(1f, 0.25f, 0.2f), 0.6f);
            c.a = 1f;
            r.material.color = c;

            Color e = down ? Color.Lerp(baseEmission[i], Color.black, fall) : baseEmission[i];
            if (i == highlight) e += new Color(1f, 0.8f, 0.3f) * (0.35f + 0.35f * Mathf.Sin(Time.unscaledTime * 8f));
            if (e.maxColorComponent > 0f) r.material.EnableKeyword("_EMISSION");
            r.material.SetColor("_EmissionColor", e);
        }
        shownHighlight = pulsing ? highlight : -1;
        colorsDirty = false;
    }
}
