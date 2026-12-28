using UnityEngine;

/// <summary>
/// 머리 위에 떠오르는 숫자/글자 (주사위 굴림 값, 피해량 등).
/// 3D TextMesh로 만들어서 Canvas 없이 월드 공간에 뜬다. 항상 카메라를 바라보고, 위로 떠오르며 사라진다.
/// 직접 붙일 필요 없음 — DamagePopup.Spawn()을 호출하면 코드로 생성된다.
/// </summary>
public class DamagePopup : MonoBehaviour
{
    public float lifetime = 0.9f;     // 화면에 남아 있는 시간(초)
    public float riseSpeed = 1.2f;    // 떠오르는 속도

    private TextMesh textMesh;
    private TextMesh shadowMesh;
    private Color baseColor;
    private float age;
    private float drift;   // 옆으로 살짝 흘러가는 속도 (같은 자리에 겹쳐도 덜 뭉치게)

    private static Font builtinFont;

    /// <summary>띄울 글자의 반너비 어림값 (한글은 한 칸, 숫자와 기호는 반 칸쯤)</summary>
    public static float HalfWidth(string text, float size)
    {
        float em = 0f;
        foreach (char c in text) em += c > 0x1100 ? 0.95f : c == ' ' ? 0.3f : 0.55f;
        return em * 0.5f * 6.4f * 0.06f * size;   // 글자 한 칸 = fontSize 64 x characterSize / 10
    }

    /// <summary>position 위치에 text를 띄운다. size는 글자 크기 배율.</summary>
    public static DamagePopup Spawn(Vector3 position, string text, Color color, float size = 1f)
    {
        // 겹침 방지: 방금 같은 자리에 뜬 팝업이 있으면 그 위로 한 줄씩 쌓는다 (예: 피해 + 출혈이 동시에)
        float lineHeight = 0.42f * Mathf.Max(0.8f, size);
        for (int guard = 0; guard < 8; guard++)
        {
            bool blocked = false;
            foreach (DamagePopup p in active)
            {
                if (p == null || p.age > 0.45f) continue;
                Vector3 d = p.transform.position - position;
                if (Mathf.Abs(d.y) < lineHeight && new Vector2(d.x, d.z).magnitude < 1.2f)
                {
                    position.y = p.transform.position.y + lineHeight;
                    blocked = true;
                }
            }
            if (!blocked) break;
        }

        GameObject go = new GameObject("Popup " + text);
        go.transform.position = position;

        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.color = color;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontSize = 64;                    // 해상도용 (크게 잡고 characterSize로 줄인다)
        tm.characterSize = 0.06f * size;
        tm.fontStyle = FontStyle.Bold;

        Font font = GetBuiltinFont();
        if (font != null)
        {
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        // 검은 그림자 글자를 살짝 아래·뒤에 깔아 어두운/밝은 배경 모두에서 읽히게
        GameObject shadowGO = new GameObject("Shadow");
        shadowGO.transform.SetParent(go.transform, false);
        shadowGO.transform.localPosition = new Vector3(0.035f * size, -0.035f * size, 0.01f);
        TextMesh shadow = shadowGO.AddComponent<TextMesh>();
        shadow.text = text;
        shadow.anchor = tm.anchor;
        shadow.alignment = tm.alignment;
        shadow.fontSize = tm.fontSize;
        shadow.characterSize = tm.characterSize;
        shadow.fontStyle = tm.fontStyle;
        shadow.color = new Color(0f, 0f, 0f, 0.85f);
        if (font != null)
        {
            shadow.font = font;
            shadowGO.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
        go.GetComponent<MeshRenderer>().sortingOrder = 39;   // 맞물림 무대(31~38)보다 위
        shadowGO.GetComponent<MeshRenderer>().sortingOrder = 38;

        DamagePopup popup = go.AddComponent<DamagePopup>();
        popup.textMesh = tm;
        popup.shadowMesh = shadow;
        popup.baseColor = color;
        popup.drift = Random.Range(-0.25f, 0.25f);
        go.transform.localScale = Vector3.one * PopScale(0f);
        active.Add(popup);
        return popup;
    }

    private static readonly System.Collections.Generic.List<DamagePopup> active = new System.Collections.Generic.List<DamagePopup>();

    void OnDestroy()
    {
        active.Remove(this);
    }

    /// <summary>크게 찍혔다가 제 크기로 줄어든다 (쾅 하고 박히는 느낌)</summary>
    private static float PopScale(float age)
    {
        float k = Mathf.Clamp01(age / 0.14f);
        return Mathf.Lerp(1.75f, 1f, 1f - (1f - k) * (1f - k));
    }

    void LateUpdate()
    {
        age += Time.deltaTime;

        // 처음엔 빠르게 솟고 갈수록 느려진다
        float rise = riseSpeed * Mathf.Lerp(1.8f, 0.5f, Mathf.Clamp01(age / lifetime));
        transform.position += Vector3.up * rise * Time.deltaTime;

        // 카메라를 정면으로 바라보게 (빌보드)
        Camera cam = Camera.main;
        if (cam != null)
        {
            transform.rotation = cam.transform.rotation;
            transform.position += cam.transform.right * drift * Time.deltaTime;
        }
        transform.localScale = Vector3.one * PopScale(age);
        if (cam != null) KeepOnScreen(cam);

        // 후반부에 서서히 투명해진다
        float k = Mathf.Clamp01(age / lifetime);
        Color c = baseColor;
        c.a = 1f - Mathf.SmoothStep(0.5f, 1f, k);
        if (textMesh != null) textMesh.color = c;
        if (shadowMesh != null) shadowMesh.color = new Color(0f, 0f, 0f, 0.85f * c.a);

        if (age >= lifetime) Destroy(gameObject);
    }

    /// <summary>
    /// 글자 전체가 화면 가장자리 여백(UITheme.S6) 안에 있게 붙잡는다.
    /// 클로즈업 카메라가 적 머리를 화면 위쪽에 두면 큰 상태 글자("순교 탄력 +1")가 위 끝에서 잘렸다.
    /// </summary>
    private void KeepOnScreen(Camera cam)
    {
        MeshRenderer mr = textMesh != null ? textMesh.GetComponent<MeshRenderer>() : null;
        if (mr == null) return;
        Vector3 center = transform.position;
        Vector3 vp = cam.WorldToViewportPoint(center);
        if (vp.z <= 0f) return;
        Vector3 ext = Vector3.Scale(mr.localBounds.extents, transform.lossyScale);
        float halfH = cam.WorldToViewportPoint(center + cam.transform.up * ext.y).y - vp.y;
        float halfW = cam.WorldToViewportPoint(center + cam.transform.right * ext.x).x - vp.x;
        float mx = UITheme.S6 / Screen.width, my = UITheme.S6 / Screen.height;
        float x = Mathf.Clamp(vp.x, Mathf.Min(0.5f, mx + halfW), Mathf.Max(0.5f, 1f - mx - halfW));
        float y = Mathf.Clamp(vp.y, Mathf.Min(0.5f, my + halfH), Mathf.Max(0.5f, 1f - my - halfH));
        if (!Mathf.Approximately(x, vp.x) || !Mathf.Approximately(y, vp.y))
            transform.position = cam.ViewportToWorldPoint(new Vector3(x, y, vp.z));
    }

    public static Font GetBuiltinFont()
    {
        if (builtinFont != null) return builtinFont;

        // UI와 같은 게임 글꼴 (머리 위 숫자 · 이름표 · 말풍선도 같은 글꼴로)
        builtinFont = UIBuilder.DefaultFont;
        if (builtinFont != null) return builtinFont;

        // 유니티 버전에 따라 내장 폰트 이름이 다르다 (2022+ : LegacyRuntime.ttf)
        try { builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (builtinFont == null)
        {
            try { builtinFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
        }
        return builtinFont;
    }
}
