using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2.5D 캐릭터 외형 — 3D 공간에 2D 스프라이트(종이 인형)로 서 있는 캐릭터.
///
/// 유닛 루트 오브젝트에 Unit과 같이 붙인다. 시작할 때 자식 두 개를 코드로 만든다.
///   Body   : SpriteRenderer — 항상 카메라 쪽을 바라봄 (빌보드, 위아래로는 기울지 않음)
///   Shadow : 발밑의 둥근 그림자 (바닥에 눕혀진 스프라이트)
/// 스프라이트를 비워두면 단색 실루엣(임시 그림)을 자동으로 그린다.
/// 맞물림 중에는 주사위 종류에 따라 포즈 그림(Poses)으로 바뀐다 — 그림이 없으면 몸을 기울이는 임시 동작.
///
/// 스프라이트 그림은 '오른쪽을 보는' 그림이 기본 (왼쪽을 보는 그림이면 Faces Right By Default 해제).
/// </summary>
[DefaultExecutionOrder(-50)]   // Unit.Awake보다 먼저 몸(Body)을 만들어야 Unit이 Renderer를 찾을 수 있다
[RequireComponent(typeof(BoxCollider))]
public class SpriteCharacter : MonoBehaviour
{
    [Header("외형")]
    [Tooltip("캐릭터 그림 (비워두면 단색 실루엣). Import Settings에서 Pivot을 Bottom으로 하면 발이 바닥에 붙는다")]
    public Sprite sprite;
    [Tooltip("화면에서의 키 (월드 단위, 그림 크기와 상관없이 이 높이로 맞춤)")]
    public float height = 2f;
    [Tooltip("스프라이트 색 (실루엣이면 몸 색, 그림이면 흰색 = 원본 색)")]
    public Color tint = Color.white;
    [Tooltip("그림이 원래 오른쪽을 보고 있는가")]
    public bool facesRightByDefault = true;

    [Header("맞물림 포즈 (비워두면 기본 그림을 기울이고 늘이는 임시 동작)")]
    public PoseSprites poses = new PoseSprites();
    [Tooltip("포즈를 유지하는 시간(초) — 지나면 기본 자세로 돌아온다")]
    public float poseHoldTime = 0.55f;
    [Tooltip("포즈가 바뀔 때 몸이 따라가는 속도")]
    public float poseSpeed = 14f;

    [Header("입체감")]
    [Tooltip("무대 조명(가로등 · 불 · 네온)을 받고 그림 모양대로 그림자를 드리운다. 끄면 예전처럼 조명과 무관한 스프라이트")]
    public bool stageLighting = true;

    [Header("생동감")]
    [Tooltip("가만히 서 있을 때 숨 쉬듯 늘었다 줄어드는 정도 (0 = 끔)")]
    [Range(0f, 0.04f)] public float breathAmount = 0.012f;
    [Tooltip("숨 쉬는 빠르기 (초당 횟수)")]
    public float breathRate = 0.38f;
    [Tooltip("맞는 순간 하얗게 번쩍이는 시간(초)")]
    public float hitFlashTime = 0.16f;

    [Header("그림자")]
    public bool showShadow = true;
    public float shadowSize = 1.1f;

    public SpriteRenderer BodyRenderer { get; private set; }

    private Transform body;
    private Transform shadow;
    private bool facingRight = true;

    // 포즈
    private float bodyScale = 1f;          // 기본 그림 기준 배율 (포즈 그림도 같은 배율 → 크기가 맞음)
    private float footOffset;              // 발이 바닥에 오도록 올리는 높이 (지금 보이는 그림 기준)
    private string currentPose = "Idle";
    private float poseTimer;
    private Vector4 poseTarget = PoseIdle;   // (기울기°, 가로 배율, 세로 배율, 앞으로 이동)
    private Vector4 poseNow = PoseIdle;

    private static readonly Vector4 PoseIdle = new Vector4(0f, 1f, 1f, 0f);
    private static readonly int FlashId = Shader.PropertyToID("_Flash");

    private Material bodyMaterial;         // 무대 조명 셰이더 (없으면 null — 번쩍임 없이 색 깜빡임만)
    private float flash;                   // 1 = 온통 하양 → 0
    private float breathPhase;

    public string CurrentPose { get { return currentPose; } }

    void Awake()
    {
        Build();
    }

    /// <summary>코드로 생성할 때 사용 (BattleManager가 적을 만들 때). Unit을 붙이기 전에 호출할 것.</summary>
    public void Setup(Sprite newSprite, float newHeight, Color newTint)
    {
        sprite = newSprite;
        height = newHeight;
        tint = newTint;
        Build();
    }

    /// <summary>worldPoint 쪽을 보도록 좌우를 뒤집는다 (화면 기준 왼쪽/오른쪽).</summary>
    public void Face(Vector3 worldPoint)
    {
        Camera cam = Camera.main;
        Vector3 right = cam != null ? cam.transform.right : Vector3.right;

        float side = Vector3.Dot(worldPoint - transform.position, right);
        if (Mathf.Abs(side) < 0.01f) return;

        facingRight = side > 0f;
        if (BodyRenderer != null) BodyRenderer.flipX = facingRight != facesRightByDefault;
    }

    // ─────────────────────────── 맞물림 포즈 ───────────────────────────

    /// <summary>
    /// 포즈 바꾸기 (Unit.PlayAnim이 부름): Slash/Thrust/Blunt/Guard/Evade/Hit/Down, "Idle"이면 기본 자세.
    /// Poses에 그림이 있으면 그 그림으로 바꾸고, 없으면 기본 그림을 기울이고 늘여서 자세를 흉내 낸다.
    /// Down(쓰러짐)은 돌아오지 않는다 — ResetPose로 풀 것.
    /// </summary>
    public void SetPose(string pose)
    {
        if (body == null) return;
        if (pose == "Idle") { ResetPose(); return; }
        if (currentPose == "Down") return;   // 쓰러진 뒤에는 맞는 연출 등으로 다시 일어서지 않게

        Sprite art = poses != null ? poses.Get(pose) : null;
        ShowSprite(art != null ? art : IdleSprite());

        // 그림이 있으면 그림이 자세를 보여주므로 살짝만, 없으면 크게 움직인다
        Vector4 motion = PlaceholderMotion(pose);
        poseTarget = art != null ? Vector4.Lerp(PoseIdle, motion, pose == "Down" ? 0f : 0.25f) : motion;

        currentPose = pose;
        poseTimer = pose == "Down" ? float.PositiveInfinity : poseHoldTime;
    }

    /// <summary>
    /// 그림 묶음을 통째로 바꾼다 (포식 보스의 배가 꺼질 때 등). 크기 배율은 처음 그림 기준 그대로 —
    /// 같은 크기 도화지에 그린 그림이면 몸집 차이가 그대로 보인다. 지금 자세는 유지.
    /// </summary>
    public void SwapArt(Sprite idle, PoseSprites newPoses)
    {
        sprite = idle;
        poses = newPoses;
        if (body == null) return;
        Sprite art = currentPose != "Idle" && poses != null ? poses.Get(currentPose) : null;
        ShowSprite(art != null ? art : IdleSprite());
        HitFlash();
    }

    /// <summary>기본 그림 · 기본 자세로 되돌린다.</summary>
    public void ResetPose()
    {
        currentPose = "Idle";
        poseTimer = 0f;
        poseTarget = PoseIdle;
        if (body != null) ShowSprite(IdleSprite());
    }

    /// <summary>그림이 없을 때의 임시 동작: (앞으로 기울기°, 가로 배율, 세로 배율, 앞으로 이동)</summary>
    private static Vector4 PlaceholderMotion(string pose)
    {
        switch (pose)
        {
            case "Slash":  return new Vector4(18f, 1.06f, 0.97f, 0.15f);    // 앞으로 숙이며 벤다
            case "Thrust": return new Vector4(6f, 1.18f, 0.94f, 0.3f);      // 길게 뻗어 찌른다
            case "Blunt":  return new Vector4(24f, 1f, 0.88f, 0.1f);        // 짓누르듯 내려친다
            case "Guard":  return new Vector4(-4f, 1.08f, 0.86f, -0.05f);   // 웅크려 막는다
            case "Evade":  return new Vector4(-20f, 0.95f, 1.02f, -0.35f);  // 뒤로 젖히며 빠진다
            case "Hit":    return new Vector4(-14f, 0.95f, 1f, -0.1f);      // 맞고 젖혀진다
            case "Down":   return new Vector4(-80f, 1f, 1f, -0.2f);         // 뒤로 쓰러진다
            default:       return PoseIdle;
        }
    }

    // ─────────────────────────── 타격감 ───────────────────────────

    /// <summary>맞는 순간: 그림 전체가 하얗게 번쩍였다가 금방 돌아온다 (Unit.TakeDamage가 부름)</summary>
    public void HitFlash()
    {
        // 셰이더에는 flash²이 들어가므로 제곱근을 넣으면 번쩍임 줄이기의 배율 그대로 옅어진다
        if (bodyMaterial != null) flash = Mathf.Sqrt(GraphicsOptions.FlashScale);
    }

    /// <summary>지금 모습 그대로 옅은 잔상을 남긴다 (돌진할 때 Unit이 부름)</summary>
    public void SpawnAfterimage(float life = 0.22f, float alpha = 0.38f)
    {
        if (body == null || BodyRenderer == null || BodyRenderer.sprite == null) return;

        GameObject go = new GameObject("Afterimage");
        go.transform.SetPositionAndRotation(body.position, body.rotation);
        go.transform.localScale = body.lossyScale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = BodyRenderer.sprite;
        sr.flipX = BodyRenderer.flipX;
        sr.sortingOrder = BodyRenderer.sortingOrder - 1;
        Color c = BodyRenderer.color;
        c.a *= alpha;
        sr.color = c;

        go.AddComponent<Afterimage>().life = life;
    }

    void Update()
    {
        if (flash > 0f)
        {
            // 히트스톱 중에도 번쩍임은 흘러간다 (일시정지 · 배속은 따른다)
            flash = Mathf.Max(0f, flash - GameTime.FxDelta / Mathf.Max(0.01f, hitFlashTime));
            if (bodyMaterial != null) bodyMaterial.SetFloat(FlashId, flash * flash);
        }

        if (currentPose == "Idle") return;
        poseTimer -= Time.deltaTime;
        if (poseTimer <= 0f) ResetPose();
    }

    void LateUpdate()
    {
        if (body == null) return;

        // 포즈: 목표 자세로 부드럽게 (히트스톱 중에도 자세가 잡히도록 FxDelta)
        poseNow = Vector4.Lerp(poseNow, poseTarget, 1f - Mathf.Exp(-poseSpeed * GameTime.FxDelta));

        // 빌보드: 카메라의 좌우 회전만 따라간다 (위에서 내려다봐도 캐릭터가 눕지 않게)
        // + 포즈 기울기: 바라보는 쪽으로 숙인다 (오른쪽을 보면 시계 방향)
        Camera cam = Camera.main;
        float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        float forward = facingRight ? 1f : -1f;
        body.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -poseNow.x * forward);

        // 숨쉬기: 기본 자세일 때만 아주 조금 늘었다 줄어든다 (발은 바닥에 붙은 채)
        float breath = 0f;
        if (currentPose == "Idle" && breathAmount > 0f)
            breath = Mathf.Sin((Time.time * breathRate + breathPhase) * Mathf.PI * 2f) * breathAmount;
        float stretchX = poseNow.y * (1f - breath * 0.5f), stretchY = poseNow.z * (1f + breath);

        body.localScale = new Vector3(bodyScale * stretchX, bodyScale * stretchY, bodyScale);

        Vector3 right = cam != null ? cam.transform.right : Vector3.right;
        Vector3 shift = transform.InverseTransformDirection(right) * (poseNow.w * forward);
        body.localPosition = new Vector3(0f, footOffset * stretchY, 0f) + shift;
    }

    private Sprite IdleSprite()
    {
        return sprite != null ? sprite : PlaceholderSilhouette();
    }

    /// <summary>그림 교체. 배율은 기본 그림 기준으로 고정하고, 발만 바닥에 맞춘다.</summary>
    private void ShowSprite(Sprite shown)
    {
        if (BodyRenderer.sprite == shown) return;
        BodyRenderer.sprite = shown;
        footOffset = -shown.bounds.min.y * bodyScale;
    }


    // ─────────────────────────── 생성 ───────────────────────────

    private void Build()
    {
        // 1) 몸 (반드시 첫 번째 자식 — Unit이 GetComponentInChildren으로 찾는다)
        if (body == null)
        {
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            body.SetAsFirstSibling();
            BodyRenderer = body.gameObject.AddComponent<SpriteRenderer>();

            // 무대 조명을 받고 진짜 그림자를 드리우는 셰이더 (없거나 지원 안 되면 기본 스프라이트 그대로)
            Shader lit = stageLighting ? Resources.Load<Shader>("StageSprite") : null;
            breathPhase = Random.value;   // 여럿이 서 있어도 숨이 똑같이 맞지 않게
            if (lit != null && lit.isSupported)
            {
                bodyMaterial = new Material(lit);
                BodyRenderer.sharedMaterial = bodyMaterial;
                BodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        Sprite shown = IdleSprite();
        BodyRenderer.sprite = shown;
        currentPose = "Idle";
        poseTarget = poseNow = PoseIdle;
        BodyRenderer.color = tint;
        BodyRenderer.flipX = facingRight != facesRightByDefault;

        // 키를 height에 맞추고, 피벗과 상관없이 발이 루트 위치(바닥)에 오게 한다
        float spriteHeight = Mathf.Max(0.01f, shown.bounds.size.y);
        float scale = height / spriteHeight;
        bodyScale = scale;
        footOffset = -shown.bounds.min.y * scale;
        body.localScale = Vector3.one * scale;
        body.localPosition = new Vector3(0f, footOffset, 0f);

        // 2) 클릭 판정용 콜라이더를 몸 크기에 맞춤
        float width = shown.bounds.size.x * scale;
        BoxCollider col = GetComponent<BoxCollider>();
        col.size = new Vector3(width, height, Mathf.Max(0.4f, width * 0.5f));
        col.center = new Vector3(0f, height * 0.5f, 0f);

        // 3) 그림자
        if (showShadow && shadow == null)
        {
            shadow = new GameObject("Shadow").transform;
            shadow.SetParent(transform, false);
            shadow.localPosition = new Vector3(0f, 0.02f, 0f);   // 바닥과 겹쳐 깜빡이지 않게 살짝 위
            shadow.localRotation = Quaternion.Euler(90f, 0f, 0f);

            SpriteRenderer sr = shadow.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = ShadowSprite();
            sr.color = new Color(0f, 0f, 0f, 0.45f);
        }
        if (shadow != null) shadow.localScale = new Vector3(shadowSize * width, shadowSize * width * 0.5f, 1f);
    }

    // ─────────────────────────── 임시 그림 (에셋 없이) ───────────────────────────

    private static Sprite silhouette;
    private static Sprite shadowSprite;

    /// <summary>머리 + 몸통 모양의 흰색 실루엣 (tint로 색을 입힌다). 피벗은 발밑.</summary>
    private static Sprite PlaceholderSilhouette()
    {
        if (silhouette != null) return silhouette;

        const int w = 48, h = 96;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color clear = new Color(1f, 1f, 1f, 0f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float cx = x - w * 0.5f + 0.5f;
                bool head = new Vector2(cx, y - 80f).sqrMagnitude <= 11f * 11f;                    // 머리 (원)
                bool torso = y >= 8 && y <= 66 && Mathf.Abs(cx) <= Mathf.Lerp(16f, 11f, (y - 8) / 58f); // 몸통 (사다리꼴)
                bool feet = y < 8 && Mathf.Abs(cx) <= 13f && Mathf.Abs(cx) >= 3f;                   // 다리 두 개
                bool neck = y > 66 && y < 72 && Mathf.Abs(cx) <= 5f;
                tex.SetPixel(x, y, head || torso || feet || neck ? Color.white : clear);
            }
        }
        tex.Apply();

        silhouette = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 48f);
        silhouette.name = "PlaceholderSilhouette";
        return silhouette;
    }

    /// <summary>가장자리가 부드러운 원 (그림자용).</summary>
    private static Sprite ShadowSprite()
    {
        if (shadowSprite != null) return shadowSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x - size * 0.5f + 0.5f, y - size * 0.5f + 0.5f).magnitude / (size * 0.5f);
                float a = 1f - Mathf.SmoothStep(0.6f, 1f, d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();

        shadowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        shadowSprite.name = "BlobShadow";
        return shadowSprite;
    }
}

/// <summary>
/// 3D 적(신의 손 · 검 · 시간 영감)의 피격 번쩍임. 스프라이트 셰이더가 없어서 재질의 발광을 잠깐 올렸다가 되돌린다.
/// ImpactFX.Hit이 부른다 — 맞은 자리에 가장 가까운 적이 3D일 때만 걸린다.
/// </summary>
public class ModelHitFlash : MonoBehaviour
{
    private const float Life = 0.16f;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private readonly List<Material> materials = new List<Material>();
    private readonly List<Color> emission = new List<Color>();
    private readonly List<bool> glowing = new List<bool>();   // 원래 발광이 켜져 있던 재질인가
    private float flash;

    public static void At(Vector3 pos)
    {
        BattleManager bm = BattleManager.Instance;
        if (bm == null) return;

        Unit target = null;
        float best = 1.5f * 1.5f;   // 이보다 멀면 적이 맞은 게 아니다
        foreach (Unit u in bm.Enemies)
        {
            if (u == null) continue;
            Vector3 d = u.transform.position - pos;
            d.y = 0f;
            if (d.sqrMagnitude >= best) continue;
            best = d.sqrMagnitude;
            target = u;
        }
        if (target == null || target.GetComponent<SpriteCharacter>() != null) return;

        ModelHitFlash fx = target.GetComponent<ModelHitFlash>();
        if (fx == null)
        {
            fx = target.gameObject.AddComponent<ModelHitFlash>();
            fx.Collect();
        }
        fx.flash = 1f;
        fx.enabled = true;
        fx.Apply();
    }

    private void Collect()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is SpriteRenderer || r is ParticleSystemRenderer) continue;
            foreach (Material m in r.materials)
            {
                if (m == null || !m.HasProperty(EmissionId)) continue;
                materials.Add(m);
                emission.Add(m.GetColor(EmissionId));
                glowing.Add(m.IsKeywordEnabled("_EMISSION"));
            }
        }
    }

    void Update()
    {
        flash = Mathf.Max(0f, flash - GameTime.FxDelta / Life);
        Apply();
        if (flash <= 0f) enabled = false;
    }

    private void Apply()
    {
        Color add = Color.white * (flash * flash * 0.8f * GraphicsOptions.FlashScale);
        for (int i = 0; i < materials.Count; i++)
        {
            Material m = materials[i];
            if (m == null) continue;
            if (flash > 0f) m.EnableKeyword("_EMISSION");
            else if (!glowing[i]) m.DisableKeyword("_EMISSION");
            m.SetColor(EmissionId, flash > 0f ? (glowing[i] ? emission[i] : Color.black) + add : emission[i]);
        }
    }

    void OnDestroy()
    {
        foreach (Material m in materials) if (m != null) Destroy(m);   // renderer.materials가 만든 사본
    }
}

/// <summary>잔상 한 장 — 제자리에서 옅어지다 사라진다 (SpriteCharacter.SpawnAfterimage가 만든다)</summary>
public class Afterimage : MonoBehaviour
{
    public float life = 0.22f;

    private SpriteRenderer sr;
    private float startAlpha, age;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        startAlpha = sr != null ? sr.color.a : 0f;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (sr == null || age >= life) { Destroy(gameObject); return; }

        Color c = sr.color;
        c.a = startAlpha * (1f - age / life);
        sr.color = c;
    }
}
