using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor.AssetImporters;
using UnityEngine;

/// <summary>
/// sculta로 만든 모델(.glb)을 프리팹처럼 가져온다: 부위 이름 · 회전축 · 묶음 · 법선 · 재질(Standard)까지.
/// 원본은 Blender/&lt;이름&gt;/&lt;이름&gt;.sculta → Assets/Art/Models/&lt;이름&gt;/&lt;이름&gt;.glb (Docs/모델링_규칙.md)
///
/// glTF는 오른손 좌표, Unity는 왼손 좌표라서 X를 뒤집는다. sculta의 정면(-Y)은 Unity의 +Z(transform.forward)가 된다.
/// sculta가 내보내는 만큼만 읽는다. 텍스처 · 뼈대 · 동작 · 반투명은 없다 (뼈대가 필요하면 Blender에서 FBX로).
/// </summary>
[ScriptedImporter(3, "glb")]
public class GlbImporter : ScriptedImporter
{
    private const uint Magic = 0x46546C67, JsonChunk = 0x4E4F534A, BinChunk = 0x004E4942;

    private JObject gltf;
    private byte[] bin;

    public override void OnImportAsset(AssetImportContext ctx)
    {
        Read(File.ReadAllBytes(ctx.assetPath));

        List<Material> materials = new List<Material>();
        foreach (JToken m in List(gltf, "materials"))
        {
            Material mat = MakeMaterial(ctx, m);
            materials.Add(mat);
            ctx.AddObjectToAsset("mat" + materials.Count, mat);
        }
        List<Mesh> meshes = new List<Mesh>();
        List<Material[]> meshMaterials = new List<Material[]>();
        foreach (JToken m in List(gltf, "meshes"))
        {
            Mesh mesh = MakeMesh(m, materials, out Material[] used);
            meshes.Add(mesh);
            meshMaterials.Add(used);
            ctx.AddObjectToAsset("mesh" + meshes.Count, mesh);
        }

        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
        JArray nodes = List(gltf, "nodes");
        foreach (JToken n in List(List(gltf, "scenes")[(int?)gltf["scene"] ?? 0], "nodes"))
            MakeNode(nodes, (int)n, root.transform, meshes, meshMaterials);
        ctx.AddObjectToAsset("root", root);
        ctx.SetMainObject(root);
    }

    private void Read(byte[] file)
    {
        if (file.Length < 20 || BitConverter.ToUInt32(file, 0) != Magic) throw new InvalidDataException("GLB 파일이 아니다");
        for (int at = 12; at + 8 <= file.Length;)
        {
            int length = BitConverter.ToInt32(file, at);
            uint type = BitConverter.ToUInt32(file, at + 4);
            if (type == JsonChunk) gltf = JObject.Parse(Encoding.UTF8.GetString(file, at + 8, length));
            else if (type == BinChunk) { bin = new byte[length]; Buffer.BlockCopy(file, at + 8, bin, 0, length); }
            at += 8 + length;
        }
    }

    private static void MakeNode(JArray nodes, int index, Transform parent, List<Mesh> meshes, List<Material[]> meshMaterials)
    {
        JToken n = nodes[index];
        GameObject go = new GameObject((string)n["name"] ?? "node" + index);
        Transform t = go.transform;
        t.SetParent(parent, false);
        if (n["matrix"] != null)
        {
            float[] m = n["matrix"].ToObject<float[]>();
            Matrix4x4 x = new Matrix4x4();
            for (int i = 0; i < 16; i++) x[i] = m[i];   // 둘 다 세로줄 먼저
            Matrix4x4 flip = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
            x = flip * x * flip;
            t.localPosition = x.GetColumn(3);
            t.localRotation = x.rotation;
            t.localScale = x.lossyScale;
        }
        else
        {
            float[] p = n["translation"]?.ToObject<float[]>(), r = n["rotation"]?.ToObject<float[]>(), s = n["scale"]?.ToObject<float[]>();
            if (p != null) t.localPosition = new Vector3(-p[0], p[1], p[2]);
            if (r != null) t.localRotation = new Quaternion(r[0], -r[1], -r[2], r[3]);
            if (s != null) t.localScale = new Vector3(s[0], s[1], s[2]);
        }
        if (n["mesh"] != null)
        {
            int mesh = (int)n["mesh"];
            go.AddComponent<MeshFilter>().sharedMesh = meshes[mesh];
            go.AddComponent<MeshRenderer>().sharedMaterials = meshMaterials[mesh];
        }
        foreach (JToken c in List(n, "children")) MakeNode(nodes, (int)c, t, meshes, meshMaterials);
    }

    private Mesh MakeMesh(JToken source, List<Material> materials, out Material[] used)
    {
        List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        List<int[]> triangles = new List<int[]>();
        List<Material> mats = new List<Material>();
        foreach (JToken p in List(source, "primitives"))
        {
            if (((int?)p["mode"] ?? 4) != 4) throw new InvalidDataException("삼각형이 아닌 모양은 읽지 않는다");
            int first = vertices.Count;
            vertices.AddRange(Vectors((int)p["attributes"]["POSITION"]));
            if (p["attributes"]["NORMAL"] != null) normals.AddRange(Vectors((int)p["attributes"]["NORMAL"]));
            int[] tri = Indices((int)p["indices"]);
            for (int i = 0; i < tri.Length; i += 3)   // X를 뒤집었으니 도는 방향도 뒤집는다
            {
                int b = tri[i + 1];
                tri[i] += first;
                tri[i + 1] = tri[i + 2] + first;
                tri[i + 2] = b + first;
            }
            triangles.Add(tri);
            mats.Add(p["material"] != null ? materials[(int)p["material"]] : null);
        }

        Mesh mesh = new Mesh { name = (string)source["name"] ?? "mesh" };
        if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.subMeshCount = triangles.Count;
        for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i);
        if (normals.Count == vertices.Count) mesh.SetNormals(normals);
        else mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.uv = BoxUV(vertices, mesh.normals);
        used = mats.ToArray();
        return mesh;
    }

    /// <summary>무늬 좌표: 면이 향한 쪽에서 곧게 비춘다 (1 유닛 = 무늬 한 장). sculta는 무늬 좌표를 내보내지 않는다.</summary>
    private static Vector2[] BoxUV(List<Vector3> vertices, Vector3[] normals)
    {
        Vector2[] uv = new Vector2[vertices.Count];
        for (int i = 0; i < uv.Length; i++)
        {
            Vector3 v = vertices[i];
            float x = Mathf.Abs(normals[i].x), y = Mathf.Abs(normals[i].y), z = Mathf.Abs(normals[i].z);
            uv[i] = y > x && y > z ? new Vector2(v.x, v.z) : x > z ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y);
        }
        return uv;
    }

    private static Material MakeMaterial(AssetImportContext ctx, JToken m)
    {
        Material mat = new Material(Shader.Find("Standard")) { name = (string)m["name"] ?? "material", enableInstancing = true };
        JToken pbr = m["pbrMetallicRoughness"];
        float[] c = pbr?["baseColorFactor"]?.ToObject<float[]>() ?? new[] { 1f, 1f, 1f, 1f };
        mat.color = new Color(c[0], c[1], c[2], 1f).gamma;   // glTF의 색은 linear
        mat.SetFloat("_Metallic", (float?)pbr?["metallicFactor"] ?? 1f);
        mat.SetFloat("_Glossiness", 1f - ((float?)pbr?["roughnessFactor"] ?? 1f));

        float[] e = m["emissiveFactor"]?.ToObject<float[]>();
        if (e != null && e[0] + e[1] + e[2] > 0f)
        {
            float power = (float?)m["extensions"]?["KHR_materials_emissive_strength"]?["emissiveStrength"] ?? 1f;
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.SetColor("_EmissionColor", (new Color(e[0], e[1], e[2]) * power).gamma);
        }
        if ((string)m["alphaMode"] == "BLEND") ctx.LogImportWarning($"재질 [{mat.name}]: 반투명은 가져오지 않는다 (불투명으로 들어온다)");
        return mat;
    }

    // ─────────────────────────── 숫자 읽기 ───────────────────────────

    private Vector3[] Vectors(int accessor)
    {
        int at = Locate(accessor, 5126, 12, out int count, out int stride, out _);
        Vector3[] v = new Vector3[count];
        for (int i = 0; i < count; i++, at += stride)
            v[i] = new Vector3(-BitConverter.ToSingle(bin, at), BitConverter.ToSingle(bin, at + 4), BitConverter.ToSingle(bin, at + 8));
        return v;
    }

    private int[] Indices(int accessor)
    {
        int at = Locate(accessor, 0, 0, out int count, out _, out int type);
        int[] v = new int[count];
        for (int i = 0; i < count; i++)
            v[i] = type == 5125 ? (int)BitConverter.ToUInt32(bin, at + i * 4) : type == 5123 ? BitConverter.ToUInt16(bin, at + i * 2) : bin[at + i];
        return v;
    }

    private int Locate(int accessor, int needType, int size, out int count, out int stride, out int type)
    {
        JToken a = gltf["accessors"][accessor], view = gltf["bufferViews"][(int)a["bufferView"]];
        type = (int)a["componentType"];
        if (needType != 0 && type != needType) throw new InvalidDataException($"읽지 못하는 숫자 형식이다 ({type})");
        count = (int)a["count"];
        stride = (int?)view["byteStride"] ?? size;
        return ((int?)view["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0);
    }

    private static JArray List(JToken t, string key) { return t[key] as JArray ?? new JArray(); }
}
