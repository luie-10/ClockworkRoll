using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Blender로 만든 3D 적 가져오기 설정 (신의 손 · 용사의 검 …).
/// 원본: Blender/&lt;이름&gt;/build_*.py → Assets/Art/Models/&lt;이름&gt;/&lt;이름&gt;.fbx (+ _Portrait.png)
///
/// 1) FBX를 가져올 때마다: Generic 리그, 클립 이름 정리 (GodHand|Idle → Idle), Idle만 반복
/// 2) 초상화 PNG: 스프라이트(아래 가운데 피벗) — 도감 · 정보창 그림
/// 3) 메뉴 ClockworkRoll → 3D 적 프리팹 다시 만들기 (프리팹이 없으면 컴파일 뒤 자동으로 한 번):
///    재질(Standard) · Animator Controller(Unit.PlayAnim 트리거) · 프리팹(Assets/Prefabs/Enemies/&lt;이름&gt;.prefab)
///    → EnemyData의 Model Prefab(전투) · Sprite(도감) 칸에 연결
/// 새 3D 적은 Models 목록에 한 줄 추가하면 된다.
/// </summary>
public class Model3DEnemySetup : AssetPostprocessor
{
    public class Model
    {
        public string name;          // 파일 이름 (GodHand)
        public string enemyData;     // EnemyData 에셋 경로
        public string frontFrom, frontTo;   // 이 두 본을 잇는 방향이 모델의 정면 → 플레이어 쪽(-X)으로 돌린다
        public float scale;          // 프리팹에서의 크기
        public float colliderWidth;
        public Mat[] mats;
        public Glow glow;            // 있으면 이 뼈에 점광원을 단다 (빛나는 부위가 주변을 실제로 비추게)

        public string Dir => "Assets/Art/Models/" + name;
        public string Fbx => $"{Dir}/{name}.fbx";
        public string Controller => $"{Dir}/{name}.controller";
        public string Portrait => $"{Dir}/{name}_Portrait.png";
        public string Prefab => $"Assets/Prefabs/Enemies/{name}.prefab";
    }

    public struct Mat
    {
        public string name; public Color color; public float metal, gloss; public Color emit;
        public Mat(string n, Color c, float m, float g, Color e) { name = n; color = c; metal = m; gloss = g; emit = e; }
    }

    public class Glow
    {
        public string bone;          // 따라 움직일 뼈
        public Vector3 offset;       // 프리팹 루트 기준 위치 (정면 = -X)
        public Color color;
        public float intensity, range;
    }

    static readonly Color None = Color.black;

    static readonly Model[] HandMade =
    {
        new Model
        {
            name = "GodHand", enemyData = "Assets/Data/GodHand/신의 손.asset",
            frontFrom = "halo", frontTo = "eye", scale = 0.8f, colliderWidth = 1.2f,
            mats = new[]
            {
                new Mat("GH_Marble",   new Color(0.93f, 0.89f, 0.81f), 0f,   0.55f, None),
                new Mat("GH_Gold",     new Color(1.00f, 0.74f, 0.30f), 0.9f, 0.72f, new Color(0.12f, 0.07f, 0f)),
                new Mat("GH_Brass",    new Color(0.55f, 0.35f, 0.16f), 0.85f, 0.5f, None),
                new Mat("GH_Glow",     new Color(1.00f, 0.85f, 0.45f), 0f,   0.6f,  new Color(1f, 0.78f, 0.35f) * 2.2f),
                new Mat("GH_EyeWhite", new Color(0.97f, 0.95f, 0.90f), 0f,   0.85f, None),
                new Mat("GH_Pupil",    new Color(0.02f, 0.01f, 0.01f), 0f,   0.9f,  None),
            }
        },
        new Model
        {
            name = "HeroSword", enemyData = "Assets/Data/HeroSword/용사의 검.asset",
            frontFrom = "root", frontTo = "facing", scale = 0.85f, colliderWidth = 1.0f,
            mats = new[]
            {
                new Mat("HS_Steel",   new Color(0.86f, 0.88f, 0.93f), 0.85f, 0.78f, None),
                new Mat("HS_Gold",    new Color(1.00f, 0.74f, 0.30f), 0.9f,  0.72f, new Color(0.12f, 0.07f, 0f)),
                new Mat("HS_Leather", new Color(0.24f, 0.12f, 0.07f), 0f,    0.3f,  None),
                new Mat("HS_Glow",    new Color(0.50f, 0.85f, 1.00f), 0f,    0.6f,  new Color(0.35f, 0.75f, 1f) * 2.6f),
                new Mat("HS_Ribbon",  new Color(0.72f, 0.07f, 0.08f), 0f,    0.35f, None),
                new Mat("HS_Dial",    new Color(0.93f, 0.90f, 0.82f), 0f,    0.6f,  None),
                new Mat("HS_Dark",    new Color(0.05f, 0.04f, 0.04f), 0.3f,  0.6f,  None),
            }
        },
        new Model
        {
            name = "RustedSword", enemyData = "Assets/Data/RustedSword/녹슨 검.asset",
            frontFrom = "root", frontTo = "facing", scale = 0.8f, colliderWidth = 1.0f,
            mats = new[]
            {
                new Mat("RS_Rust",    new Color(0.50f, 0.29f, 0.17f), 0.4f,  0.18f, None),
                new Mat("RS_Brass",   new Color(0.55f, 0.41f, 0.22f), 0.75f, 0.4f,  None),
                new Mat("RS_Leather", new Color(0.15f, 0.09f, 0.06f), 0f,    0.15f, None),
                new Mat("RS_Ember",   new Color(1.00f, 0.45f, 0.15f), 0f,    0.5f,  new Color(1f, 0.38f, 0.1f) * 2.2f),
                new Mat("RS_Ribbon",  new Color(0.35f, 0.13f, 0.09f), 0f,    0.1f,  None),
                new Mat("RS_Dial",    new Color(0.62f, 0.55f, 0.40f), 0f,    0.3f,  None),
                new Mat("RS_Dark",    new Color(0.06f, 0.05f, 0.04f), 0.4f,  0.4f,  None),
            }
        },
        new Model
        {
            // 시간 영감 — 거꾸로 가는 괘종시계 (Rewind 클립 = 역행 연출)
            name = "TimeElder", enemyData = "Assets/Data/TimeElder/시간 영감.asset",
            frontFrom = "root", frontTo = "facing", scale = 1.0f, colliderWidth = 1.2f,
            mats = new[]
            {
                // 푸른빛 조명 · 어두운 골목 배경에서도 마호가니로 보이게: 채도 높은 붉은 갈색 + 옻칠 광택
                new Mat("EL_Wood",     new Color(0.56f, 0.24f, 0.08f), 0f,    0.5f,  None),
                new Mat("EL_Gold",     new Color(1.00f, 0.74f, 0.30f), 0.9f,  0.72f, new Color(0.20f, 0.12f, 0.02f)),
                new Mat("EL_Dial",     new Color(0.94f, 0.90f, 0.80f), 0f,    0.55f, new Color(0.20f, 0.17f, 0.11f)),   // 얼굴(문자판)이 어둠에 묻히지 않게 살짝 빛
                new Mat("EL_Dark",     new Color(0.05f, 0.04f, 0.04f), 0.2f,  0.5f,  None),
                new Mat("EL_White",    new Color(0.98f, 0.94f, 0.86f), 0f,    0.15f, None),
                // 진자 창: 블룸에 몸통 · 수염 · 진자가 묻히지 않을 만큼만 (빛 번짐은 아래 glow 조명이 맡는다)
                new Mat("EL_Glow",     new Color(0.30f, 0.70f, 0.85f), 0f,    0.6f,  new Color(0.4f, 0.85f, 1f) * 0.85f),
                new Mat("EL_WoodDark", new Color(0.15f, 0.065f, 0.03f), 0f,   0.58f, None),
            },
            // 진자 창 앞의 푸른 점광원: 몸통 아래쪽과 바닥을 비춰 '시간의 빛' 오라
            glow = new Glow { bone = "body", offset = new Vector3(-0.42f, 0.72f, 0f), color = new Color(0.45f, 0.85f, 1f), intensity = 1.6f, range = 2.8f },
        },
    };


    // ─────────────────────────── 떠도는 유물 (일반 적 12종) ───────────────────────────
    // Blender/Relics/build_relic.py — 왕관 · 도장 · 낫 · 총 · 도끼 · 단검, 저마다 낡은 것(Old) · 새것(New).
    // 재질 이름은 모두 같고(RL_*), 색은 개념 · 나이에 따라 여기서 칠한다.

    static readonly string[] RelicConcepts = { "Crown", "Seal", "Scythe", "Gun", "Axe", "Dagger" };
    static readonly string[,] RelicNames =
    {
        { "낡은 왕관", "빛나는 왕관" }, { "금 간 도장", "번쩍이는 관인" }, { "녹슨 낫", "벼린 낫" },
        { "구식 화승총", "새 장총" }, { "이 빠진 도끼", "벼린 도끼" }, { "녹슨 단검", "새 단검" },
    };


    // 위의 유물 이름표(RelicConcepts, RelicNames)가 먼저 만들어져야 한다: 정적 필드는 적힌 순서대로 채워진다
    public static readonly Model[] Models = HandMade.Concat(RelicModels()).ToArray();
    static IEnumerable<Model> RelicModels()
    {
        for (int i = 0; i < RelicConcepts.Length; i++)
            for (int age = 0; age < 2; age++)
            {
                bool old = age == 0;
                yield return new Model
                {
                    name = $"Relic{RelicConcepts[i]}{(old ? "Old" : "New")}",
                    enemyData = $"Assets/Data/Relics/{RelicNames[i, age]}.asset",
                    frontFrom = "root", frontTo = "facing", scale = 0.85f, colliderWidth = 0.9f,
                    mats = RelicMats(RelicConcepts[i], old),
                };
            }
    }

    static Mat[] RelicMats(string concept, bool old)
    {
        // 몸 (첫 재질 = 피격 번쩍임 · 사망 회색): 날붙이는 녹 / 강철, 왕관은 빛바랜 금 / 금, 도장은 돌 / 놋쇠, 총은 놋쇠 / 검은 강철
        Color main; float metal, gloss;
        switch (concept + (old ? "Old" : "New"))
        {
            case "CrownOld": main = new Color(0.55f, 0.42f, 0.2f); metal = 0.8f; gloss = 0.4f; break;
            case "CrownNew": main = new Color(1f, 0.78f, 0.3f); metal = 0.95f; gloss = 0.8f; break;
            case "SealOld":  main = new Color(0.45f, 0.42f, 0.38f); metal = 0f; gloss = 0.1f; break;
            case "SealNew":  main = new Color(0.9f, 0.7f, 0.35f); metal = 0.9f; gloss = 0.75f; break;
            case "GunOld":   main = new Color(0.6f, 0.45f, 0.22f); metal = 0.8f; gloss = 0.5f; break;
            case "GunNew":   main = new Color(0.2f, 0.21f, 0.24f); metal = 0.85f; gloss = 0.7f; break;
            default:         main = old ? new Color(0.48f, 0.28f, 0.16f) : new Color(0.86f, 0.88f, 0.93f); metal = old ? 0.4f : 0.9f; gloss = old ? 0.18f : 0.8f; break;
        }
        return old
            ? new[]
            {
                new Mat("RL_Main",   main, metal, gloss, None),
                new Mat("RL_Accent", new Color(0.47f, 0.37f, 0.2f), 0.7f, 0.4f, None),
                new Mat("RL_Dark",   new Color(0.07f, 0.06f, 0.05f), 0.3f, 0.3f, None),
                new Mat("RL_Glow",   new Color(1f, 0.45f, 0.15f), 0f, 0.5f, new Color(1f, 0.38f, 0.1f) * 1.8f),
                new Mat("RL_Wood",   new Color(0.28f, 0.18f, 0.11f), 0f, 0.1f, None),
                new Mat("RL_Ink",    new Color(0.45f, 0.12f, 0.1f), 0f, 0.2f, None),
            }
            : new[]
            {
                new Mat("RL_Main",   main, metal, gloss, None),
                new Mat("RL_Accent", new Color(1f, 0.76f, 0.3f), 0.9f, 0.75f, new Color(0.1f, 0.06f, 0f)),
                new Mat("RL_Dark",   new Color(0.04f, 0.04f, 0.05f), 0.4f, 0.6f, None),
                new Mat("RL_Glow",   new Color(0.5f, 0.9f, 1f), 0f, 0.6f, new Color(0.4f, 0.85f, 1f) * 2.4f),
                new Mat("RL_Wood",   new Color(0.35f, 0.17f, 0.08f), 0f, 0.55f, None),
                new Mat("RL_Ink",    new Color(0.85f, 0.08f, 0.1f), 0f, 0.5f, new Color(0.3f, 0f, 0f)),
            };
    }

    // Unit.PlayAnim에 들어오는 트리거 (DiceDetail 5종 + Hit + Down)
    static readonly string[] Actions = { "Slash", "Thrust", "Blunt", "Guard", "Evade", "Hit" };
    const string Down = "Down";

    static Model Find(string assetPath)
    {
        string p = assetPath.Replace('\\', '/');
        return Models.FirstOrDefault(m => p.StartsWith(m.Dir + "/"));
    }

    // ─────────────────────────── 가져오기 설정 ───────────────────────────

    void OnPreprocessModel()
    {
        Model m = Find(assetPath);
        if (m == null || assetPath.Replace('\\', '/') != m.Fbx) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;   // Generic 아바타 (없으면 뼈에 커브가 안 붙는 경우가 있다)
        // Blender FBX는 아머처 오브젝트 자신의 변환도 클립에 굽는다. 단일 루트를 프리팹 루트로 접어 버리면
        // 그 커브가 Animator가 붙은 오브젝트(Model)의 회전 · 크기를 덮어쓰므로, 한 단계 아래에 둔다
        mi.preserveHierarchy = true;
        mi.importAnimation = true;
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
    }

    void OnPreprocessAnimation()
    {
        Model m = Find(assetPath);
        if (m == null || assetPath.Replace('\\', '/') != m.Fbx) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            int i = c.takeName.LastIndexOf('|');
            c.name = i >= 0 ? c.takeName.Substring(i + 1) : c.takeName;
            c.loopTime = c.name == "Idle";
            c.loopPose = false;
        }
        mi.clipAnimations = clips;
    }

    void OnPreprocessTexture()
    {
        Model m = Find(assetPath);
        if (m == null || assetPath.Replace('\\', '/') != m.Portrait) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 64f;   // 192x256 → 다른 적 그림(96x128 @32)과 같은 크기
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.BottomCenter;
        ti.SetTextureSettings(s);
    }

    // ─────────────────────────── 만들기 ───────────────────────────

    /// <summary>프리팹이 아직 없거나 EnemyData 연결이 비었으면 컴파일 직후 알아서 채운다</summary>
    // 설정 방식이 바뀌면 올린다 → 다음 컴파일 때 모든 3D 적을 한 번 다시 만든다
    const int SetupVersion = 2;
    const string VersionFile = "Library/Model3DEnemySetup.version";

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int built = File.Exists(VersionFile) && int.TryParse(File.ReadAllText(VersionFile).Trim(), out int v) ? v : 0;
            if (built < SetupVersion)
            {
                foreach (Model m in Models)
                {
                    if (!File.Exists(m.Fbx)) continue;
                    AssetDatabase.ImportAsset(m.Fbx, ImportAssetOptions.ForceUpdate);   // 바뀐 가져오기 설정 적용
                    Build(m);
                }
                File.WriteAllText(VersionFile, SetupVersion.ToString());
                return;
            }
            foreach (Model m in Models)
            {
                if (!File.Exists(m.Fbx)) continue;
                if (!File.Exists(m.Prefab)) { Build(m); continue; }
                EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(m.enemyData);
                if (data != null && (data.modelPrefab == null || data.sprite == null)) Link(m);
            }
        };
    }

    [MenuItem("ClockworkRoll/3D 적 프리팹 다시 만들기")]
    public static void BuildAll()
    {
        foreach (Model m in Models)
            if (File.Exists(m.Fbx)) Build(m);
    }

    /// <summary>배치 모드용: Unity.exe -batchmode -executeMethod Model3DEnemySetup.RunBatch -quit</summary>
    public static void RunBatch()
    {
        AssetDatabase.Refresh();
        BuildAll();
    }

    public static void Build(Model m)
    {
        ModelImporter mi = AssetImporter.GetAtPath(m.Fbx) as ModelImporter;
        if (mi == null) { Debug.LogError($"[3D 적] {m.Fbx} 가 없습니다."); return; }

        foreach (KeyValuePair<string, Material> kv in BuildMaterials(m))
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        mi.SaveAndReimport();

        Dictionary<string, AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(m.Fbx)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToDictionary(c => c.name, c => c);
        string[] missing = Actions.Concat(new[] { "Idle", Down }).Where(n => !clips.ContainsKey(n)).ToArray();
        if (missing.Length > 0)
        {
            Debug.LogError($"[3D 적] {m.name} 클립 없음: {string.Join(", ", missing)} (있는 것: {string.Join(", ", clips.Keys)})");
            return;
        }

        AnimatorController ctrl = BuildController(m, clips);
        BuildPrefab(m, ctrl, clips["Idle"]);
        Link(m);
        Debug.Log($"[3D 적] {m.name} 완료 — 클립 {clips.Count}개, 프리팹 {m.Prefab}");
    }

    static Dictionary<string, Material> BuildMaterials(Model m)
    {
        string matDir = m.Dir + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(m.Dir, "Materials");

        Shader standard = Shader.Find("Standard");
        var result = new Dictionary<string, Material>();
        foreach (Mat d in m.mats)
        {
            string path = $"{matDir}/{d.name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(standard);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = standard;
            mat.color = d.color;
            mat.SetFloat("_Metallic", d.metal);
            mat.SetFloat("_Glossiness", d.gloss);
            if (d.emit.maxColorComponent > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", d.emit);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            result[d.name] = mat;
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    static AnimatorController BuildController(Model m, Dictionary<string, AnimationClip> clips)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(m.Controller) != null)
            AssetDatabase.DeleteAsset(m.Controller);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(m.Controller);

        string[] acts = clips.ContainsKey("Rewind") ? Actions.Concat(new[] { "Rewind" }).ToArray() : Actions;   // 시간 영감: 역행 연출 클립 (있으면)
        foreach (string t in acts) ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter(Down, AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idle = sm.AddState("Idle", new Vector3(300, 0, 0));
        idle.motion = clips["Idle"];
        sm.defaultState = idle;

        var actionStates = new Dictionary<string, AnimatorState>();
        for (int i = 0; i < acts.Length; i++)
        {
            AnimatorState s = sm.AddState(acts[i], new Vector3(600, -150 + i * 60, 0));
            s.motion = clips[acts[i]];
            actionStates[acts[i]] = s;

            AnimatorStateTransition back = s.AddTransition(idle);   // 동작이 끝나면 Idle로
            back.hasExitTime = true;
            back.exitTime = 0.92f;
            back.duration = 0.12f;
        }

        // Idle / 동작 중 어디서든 다른 동작으로 끊고 들어간다 (Down에서는 빠져나오지 않게 Any State를 쓰지 않음)
        var sources = new List<AnimatorState> { idle };
        sources.AddRange(actionStates.Values);
        foreach (AnimatorState from in sources)
        {
            foreach (string t in acts)
            {
                AnimatorStateTransition tr = from.AddTransition(actionStates[t]);
                tr.hasExitTime = false;
                tr.duration = 0.06f;
                tr.AddCondition(AnimatorConditionMode.If, 0, t);
            }
        }

        // 쓰러짐: 어디서든 → Down (나가는 전이 없음 = 마지막 자세 유지)
        AnimatorState down = sm.AddState(Down, new Vector3(300, 220, 0));
        down.motion = clips[Down];
        AnimatorStateTransition toDown = sm.AddAnyStateTransition(down);
        toDown.hasExitTime = false;
        toDown.duration = 0.08f;
        toDown.canTransitionToSelf = false;
        toDown.AddCondition(AnimatorConditionMode.If, 0, Down);

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    static void BuildPrefab(Model m, AnimatorController ctrl, AnimationClip idle)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Enemies")) AssetDatabase.CreateFolder("Assets/Prefabs", "Enemies");

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(m.Fbx);
        GameObject root = new GameObject(m.name);
        try
        {
            GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            body.name = "Model";
            body.transform.localScale = Vector3.one * m.scale;

            // 정면이 플레이어 쪽(-X)을 보게
            Transform from = FindDeep(body.transform, m.frontFrom);
            Transform to = FindDeep(body.transform, m.frontTo);
            if (from != null && to != null)
            {
                Vector3 front = to.position - from.position;
                front.y = 0f;
                if (front.sqrMagnitude > 1e-6f)
                    body.transform.rotation = Quaternion.FromToRotation(front.normalized, Vector3.left) * body.transform.rotation;
            }
            else Debug.LogWarning($"[3D 적] {m.name}: {m.frontFrom}/{m.frontTo} 본을 못 찾아 방향을 맞추지 못했습니다.");

            Animator anim = body.GetComponent<Animator>();
            if (anim == null) anim = body.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (anim.avatar == null)
                anim.avatar = AssetDatabase.LoadAllAssetsAtPath(m.Fbx).OfType<Avatar>().FirstOrDefault();

            // 확인: Idle 커브가 실제 뼈에 붙는가 (안 붙으면 애니메이션이 안 보인다)
            EditorCurveBinding[] binds = AnimationUtility.GetCurveBindings(idle);
            string[] lost = binds.Where(bd => AnimationUtility.GetAnimatedObject(body, bd) == null).Select(bd => bd.path).Distinct().ToArray();
            string rootCurves = binds.Any(bd => bd.path == "") ? " · 경고: Model 자신을 움직이는 커브가 있다" : "";
            Debug.Log($"[3D 적] {m.name} Idle 커브 {binds.Length - lost.Length}/{binds.Length}개가 뼈에 연결됨 · 아바타 {(anim.avatar != null ? anim.avatar.name : "없음")}{rootCurves}"
                      + (lost.Length > 0 ? $" · 못 찾은 경로: {string.Join(", ", lost.Take(6))}" : ""));

            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.updateWhenOffscreen = true;   // 크게 휘둘러 경계 밖으로 나가도 사라지지 않게
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                b.Encapsulate(smr.bounds);
            }

            if (m.glow != null)
            {
                Transform bone = FindDeep(body.transform, m.glow.bone);
                if (bone == null) Debug.LogWarning($"[3D 적] {m.name}: 조명을 달 뼈 {m.glow.bone} 를 못 찾았습니다.");
                else
                {
                    GameObject lg = new GameObject("GlowLight");
                    lg.transform.SetParent(bone, false);
                    lg.transform.position = root.transform.TransformPoint(m.glow.offset);
                    Light l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = m.glow.color;
                    l.intensity = m.glow.intensity;
                    l.range = m.glow.range;
                    l.shadows = LightShadows.None;
                    l.renderMode = LightRenderMode.ForcePixel;
                }
            }

            // 클릭(대상 지정)용 콜라이더
            BoxCollider col = root.AddComponent<BoxCollider>();
            float h = Mathf.Max(1f, b.max.y);
            col.center = new Vector3(0f, h * 0.55f, 0f);
            col.size = new Vector3(m.colliderWidth, h * 0.9f, m.colliderWidth);

            PrefabUtility.SaveAsPrefabAsset(root, m.Prefab);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    /// <summary>EnemyData에 프리팹(전투)과 초상화(도감 · 정보창)를 연결</summary>
    static void Link(Model m)
    {
        EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(m.enemyData);
        if (data == null) return;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(m.Prefab);
        if (prefab != null) data.modelPrefab = prefab;
        Sprite portrait = AssetDatabase.LoadAssetAtPath<Sprite>(m.Portrait);
        if (portrait != null) data.sprite = portrait;
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            Transform r = FindDeep(c, name);
            if (r != null) return r;
        }
        return null;
    }
}
