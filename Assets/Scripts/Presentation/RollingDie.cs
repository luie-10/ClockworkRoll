using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 맞물림 무대의 3D 주사위 한 개: 모서리를 깎은 정육면체 + 여섯 면의 숫자.
/// 굴리고 부딪치는 움직임은 ClashStage가 하고, 여기서는 생김새와 면의 숫자만 맡는다.
///
/// 숫자는 셰이더가 깊이를 보지 않는 TextMesh라 뒷면 숫자가 비쳐 보인다 → 카메라를 보는 면만 켠다.
/// 한 변 = 1. 크기는 부모(ClashStage)가 정한다.
/// </summary>
public class RollingDie : MonoBehaviour
{
    private static Mesh mesh;
    private static readonly int FaceId = Shader.PropertyToID("_FaceColor"), LineId = Shader.PropertyToID("_LineColor"),
        MetalId = Shader.PropertyToID("_MetalColor"), FlashId = Shader.PropertyToID("_Flash"),
        DimId = Shader.PropertyToID("_Dim"), AlphaId = Shader.PropertyToID("_Alpha");

    // 0번 면이 앞(카메라 쪽, -Z) = 결과가 나오는 면
    private static readonly Vector3[] Normals = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.up, Vector3.down };

    private Transform body;
    private MeshRenderer bodyRenderer;
    private Material material;
    private readonly TextMesh[] numbers = new TextMesh[6];
    private readonly Color[] numberColors = new Color[6];
    private float dim;

    public static RollingDie Create(Transform parent, Color type, Color metal, int order)
    {
        GameObject go = new GameObject("Die");
        go.transform.SetParent(parent, false);
        RollingDie d = go.AddComponent<RollingDie>();

        d.body = new GameObject("Body").transform;
        d.body.SetParent(go.transform, false);
        d.body.gameObject.AddComponent<MeshFilter>().sharedMesh = Cube();
        d.bodyRenderer = d.body.gameObject.AddComponent<MeshRenderer>();
        d.bodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        d.bodyRenderer.receiveShadows = false;
        d.bodyRenderer.sortingOrder = ClashStage.Order + order;
        d.material = NewMaterial(type, metal);
        d.bodyRenderer.sharedMaterial = d.material;

        for (int i = 0; i < 6; i++)
        {
            Vector3 n = Normals[i], up = Mathf.Abs(n.y) > 0.5f ? Vector3.forward * n.y : Vector3.up;
            TextMesh t = ClashStage.NewText(d.body, "", n * 0.5f, 0.62f, TextAnchor.MiddleCenter, Color.white, order + 1);
            t.transform.localRotation = Quaternion.LookRotation(-n, up);   // 글자는 뒤(+Z)에서 앞으로 읽힌다 → 면 밖에서 똑바로
            d.numbers[i] = t;
            d.numberColors[i] = Color.white;
        }
        return d;
    }

    /// <summary>주사위 재질 (깨진 조각도 같은 색으로)</summary>
    public static Material NewMaterial(Color type, Color metal)
    {
        Material m = new Material(Resources.Load<Shader>("StageDie")) { name = "StageDie" };
        m.SetColor(FaceId, Color.Lerp(UITheme.Fx.DieFace, type, 0.16f));
        m.SetColor(LineId, type);
        m.SetColor(MetalId, metal);
        return m;
    }

    void OnDestroy() { if (material != null) Destroy(material); }

    public Quaternion Spin { set { body.localRotation = value; } }

    /// <summary>앞면은 결과, 나머지 면은 이 주사위에서 나올 수 있는 다른 수들</summary>
    public void SetFaces(int front, int min, int max)
    {
        List<int> pool = new List<int>();
        for (int v = min; v <= max; v++) if (v != front) pool.Add(v);
        SetFront(front.ToString(), Color.white);
        for (int i = 1; i < 6; i++)
        {
            int v = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : front;
            if (pool.Count > 5 - i + 1) pool.Remove(v);   // 넉넉하면 겹치지 않게
            numbers[i].text = v.ToString();
        }
    }

    public void SetFront(string text, Color color)
    {
        numbers[0].text = text;
        numberColors[0] = color;
    }

    public void SetBlank()
    {
        foreach (TextMesh t in numbers) t.text = "";
    }

    /// <summary>앞면 숫자만 잠깐 커진다 (결과가 정해질 때)</summary>
    public float FrontScale { set { numbers[0].transform.localScale = Vector3.one * value; } }

    public float Flash { set { material.SetFloat(FlashId, value); } }
    public float Dim { set { dim = value; material.SetFloat(DimId, value); } }
    public static void SetAlpha(Material m, float a) { m.SetFloat(AlphaId, a); }

    void LateUpdate() { UpdateNumbers(); }

    /// <summary>카메라를 보는 면의 숫자만 보인다. 비스듬할수록 옅게</summary>
    private void UpdateNumbers()
    {
        for (int i = 0; i < 6; i++)
        {
            float facing = -(body.localRotation * Normals[i]).z;
            Color c = numberColors[i];
            c.a = Mathf.InverseLerp(0.08f, 0.45f, facing) * (i == 0 ? 1f : 0.8f) * (1f - dim * 0.5f);
            numbers[i].color = c;
            numbers[i].gameObject.SetActive(c.a > 0.01f);
        }
    }

    // ─────────────────────────── 입체 (모서리를 깎은 정육면체) ───────────────────────────

    public static Mesh Cube()
    {
        if (mesh != null) return mesh;

        const float h = 0.5f, a = 0.4f;   // 반 변, 평평한 면의 반 폭 (나머지는 깎인 모서리)
        List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Color> col = new List<Color>();
        List<int> tri = new List<int>();

        void Poly(Vector3[] p, Vector3[] pn, Vector2[] puv, Color c)
        {
            Vector3 mid = Vector3.zero;
            foreach (Vector3 x in p) mid += x;
            bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), mid) < 0f;   // 바깥을 보게
            int b = v.Count;
            for (int i = 0; i < p.Length; i++) { v.Add(p[i]); n.Add(pn[i]); uv.Add(puv != null ? puv[i] : Vector2.zero); col.Add(c); }
            for (int i = 1; i < p.Length - 1; i++)
            {
                tri.Add(b);
                tri.Add(b + (flip ? i + 1 : i));
                tri.Add(b + (flip ? i : i + 1));
            }
        }

        Vector2[] corners = { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) };
        foreach (Vector3 face in Normals)
        {
            Vector3 s = Mathf.Abs(face.y) > 0.5f ? Vector3.right : Vector3.up, t = Vector3.Cross(face, s);
            Vector3[] p = new Vector3[4];
            for (int i = 0; i < 4; i++) p[i] = face * h + s * corners[i].x * a + t * corners[i].y * a;
            Poly(p, new[] { face, face, face, face }, corners, Color.black);
        }
        Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
        float[] signs = { -1f, 1f };
        for (int i = 0; i < 3; i++)   // 모서리 12개 (법선을 두 면에서 이어받아 둥글게 보인다)
        {
            Vector3 along = axes[i] * a;
            foreach (float s1 in signs)
                foreach (float s2 in signs)
                {
                    Vector3 n1 = axes[(i + 1) % 3] * s1, n2 = axes[(i + 2) % 3] * s2;
                    Poly(new[] { n1 * h + n2 * a - along, n1 * h + n2 * a + along, n2 * h + n1 * a + along, n2 * h + n1 * a - along },
                         new[] { n1, n1, n2, n2 }, null, Color.white);
                }
        }
        foreach (float x in signs)    // 꼭짓점 8개
            foreach (float y in signs)
                foreach (float z in signs)
                {
                    Vector3 nx = Vector3.right * x, ny = Vector3.up * y, nz = Vector3.forward * z;
                    Poly(new[] { nx * h + (ny + nz) * a, ny * h + (nx + nz) * a, nz * h + (nx + ny) * a }, new[] { nx, ny, nz }, null, Color.white);
                }

        mesh = new Mesh { name = "StageDie", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetColors(col);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}

/// <summary>깨진 주사위 조각: 사방으로 튀었다가 떨어지며 사라진다 (맞물림에서 진 주사위)</summary>
public class DieShards : MonoBehaviour
{
    private const float Life = 0.75f, Gravity = 1900f;   // 무대 단위(1920 화면의 px)

    private class Shard { public Transform t; public Vector3 v, spin; }
    private readonly List<Shard> shards = new List<Shard>();
    private Material material;
    private float age;

    /// <summary>away = 튀는 쪽 (-1 왼쪽, 1 오른쪽)</summary>
    public static void Burst(Transform parent, Vector3 pos, float size, float away, Color type, Color metal, int order)
    {
        GameObject go = new GameObject("DieShards");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        DieShards d = go.AddComponent<DieShards>();
        d.material = RollingDie.NewMaterial(type, metal);
        for (int i = 0; i < 11; i++)
        {
            Transform t = new GameObject("Shard").transform;
            t.SetParent(go.transform, false);
            Vector3 dir = Random.onUnitSphere;
            t.localPosition = dir * size * 0.3f;
            t.localRotation = Random.rotation;
            t.localScale = new Vector3(Random.Range(0.14f, 0.38f), Random.Range(0.12f, 0.3f), Random.Range(0.1f, 0.2f)) * size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = RollingDie.Cube();
            MeshRenderer r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = d.material;
            r.sortingOrder = ClashStage.Order + order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            d.shards.Add(new Shard
            {
                t = t,
                v = new Vector3(dir.x * 260f + away * Random.Range(120f, 420f), dir.y * 260f + Random.Range(120f, 420f), 0f),
                spin = Random.insideUnitSphere * 900f,
            });
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= Life) { Destroy(gameObject); return; }
        foreach (Shard s in shards)
        {
            s.v += Vector3.down * Gravity * dt;
            s.t.localPosition += s.v * dt;
            s.t.localRotation = Quaternion.Euler(s.spin * dt) * s.t.localRotation;
        }
        RollingDie.SetAlpha(material, Mathf.Clamp01((Life - age) / 0.35f));
    }

    void OnDestroy() { if (material != null) Destroy(material); }
}
