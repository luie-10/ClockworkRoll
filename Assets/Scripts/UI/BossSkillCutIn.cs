using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보스 하이라이트 기술 컷인 (BattleManager.BossHighlightRoutine이 부른다).
///   1) 화면이 어두워지고 위아래 레터박스가 두껍게 내려오며 하얗게 번쩍인다
///   2) 비스듬한 띠가 오른쪽에서 쳐들어오고, 보스 그림이 크게 (잔상 두 겹과 함께) 밀려 들어온다
///   3) "보스 기술" 꼬리표 → 기술 이름이 한 글자씩 쾅쾅 찍히고 → 보스 이름
///   4) 속도선이 띠를 계속 훑고, 띠가 떨린다. 끝나면 띠가 왼쪽으로 빠져나가며 사라진다
/// Play는 전투가 기다릴 시간(초)을 돌려준다.
/// </summary>
public class BossSkillCutIn : MonoBehaviour
{
    private static BossSkillCutIn instance;

    private const float Total = 1.75f;

    private CanvasGroup group;
    private Image dim, flash, bandImg, edgeTop, edgeBottom, portrait, ghostA, ghostB, tagBack;
    private RectTransform band, topBar, bottomBar, portraitRt, nameRt;
    private Text tagText, nameText, bossText;
    private RectTransform[] streaks;
    private Coroutine running;

    public static float Play(Unit owner, CardData card, Color color)
    {
        if (owner == null || card == null) return 0f;
        if (instance == null) instance = Build();
        if (instance.running != null) instance.StopCoroutine(instance.running);
        instance.gameObject.SetActive(true);   // 꺼진 오브젝트에선 코루틴이 안 돌아 컷인이 한 번도 안 나왔다
        instance.running = instance.StartCoroutine(instance.Run(owner, card, color));
        return Total - 0.2f;
    }

    /// <summary>보스의 지금 모습 (2D면 지금 보이는 그림 — 포식 · 낮밤의 모습 그대로, 3D면 초상화)</summary>
    private static Sprite PortraitOf(Unit owner)
    {
        SpriteCharacter sc = owner.GetComponent<SpriteCharacter>();
        if (sc != null && sc.BodyRenderer != null && sc.BodyRenderer.sprite != null) return sc.BodyRenderer.sprite;
        if (owner.enemyData != null)
        {
            if (owner.enemyData.sprite != null) return owner.enemyData.sprite;
            return Illustrator.Character(owner.enemyData.enemyName, owner.enemyData.tintColor).idle;
        }
        return null;
    }

    private IEnumerator Run(Unit owner, CardData card, Color color)
    {
        Sprite art = PortraitOf(owner);
        portrait.sprite = ghostA.sprite = ghostB.sprite = art;
        portrait.enabled = ghostA.enabled = ghostB.enabled = art != null;
        if (art != null)
        {
            float aspect = art.rect.width / Mathf.Max(1f, art.rect.height);
            Vector2 size = new Vector2(560f * aspect, 560f);
            portraitRt.sizeDelta = ghostA.rectTransform.sizeDelta = ghostB.rectTransform.sizeDelta = size;
        }
        ghostA.color = UITheme.Alpha(color, 0.45f);
        ghostB.color = UITheme.Alpha(color, 0.22f);
        edgeTop.color = edgeBottom.color = color;
        tagBack.color = color;
        nameText.color = Color.Lerp(color, Color.white, 0.55f);
        bossText.text = owner.unitName;
        string full = card.cardName;
        nameText.text = "";

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        Sfx.Play(SfxId.Overwind, 0.9f, 0f);

        int shown = 0;
        float t = 0f;
        while (t < Total)
        {
            t += GameTime.FxDelta;
            float close = Mathf.Clamp01((Total - t) / 0.25f);
            group.alpha = 1f;

            // 1) 어둠 · 레터박스 · 번쩍임
            dim.color = UITheme.Alpha(UITheme.Fx.Ink, 0.62f * Ease(Mathf.Clamp01(t / 0.18f)) * close);
            float bars = Ease(Mathf.Clamp01(t / 0.16f)) * close;
            topBar.sizeDelta = bottomBar.sizeDelta = new Vector2(0f, 120f * bars);
            flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - t / 0.12f) * 0.85f * GraphicsOptions.FlashScale);

            // 2) 띠: 오른쪽에서 쳐들어와 떨리다가, 끝에 왼쪽으로 빠져나간다
            float enter = Ease(Mathf.Clamp01((t - 0.06f) / 0.2f));
            float leave = Mathf.Clamp01((t - (Total - 0.28f)) / 0.28f);
            float shake = t < 0.6f ? Mathf.Sin(t * 90f) * 6f * (1f - t / 0.6f) * GraphicsOptions.FlashScale : 0f;
            band.anchoredPosition = new Vector2((1f - enter) * 2200f - leave * leave * 2400f, shake);
            bandImg.color = UITheme.Alpha(UITheme.Fx.Ink, 0.9f);

            // 보스 그림: 크게 밀려 들어와 천천히 앞으로 (잔상 두 겹이 뒤따른다)
            float push = Ease(Mathf.Clamp01((t - 0.1f) / 0.3f));
            float drift = t * 22f;
            portraitRt.anchoredPosition = new Vector2(420f + (1f - push) * 500f - drift, -10f);
            portraitRt.localScale = Vector3.one * (1.15f - 0.15f * push);
            ghostA.rectTransform.anchoredPosition = portraitRt.anchoredPosition + new Vector2(70f * (1.2f - push), 0f);
            ghostB.rectTransform.anchoredPosition = portraitRt.anchoredPosition + new Vector2(150f * (1.2f - push), 0f);

            // 3) 꼬리표 → 기술 이름 (한 글자씩 쾅) → 보스 이름
            tagBack.rectTransform.localScale = new Vector3(Ease(Mathf.Clamp01((t - 0.18f) / 0.12f)), 1f, 1f);
            int want = Mathf.Clamp(Mathf.FloorToInt((t - 0.3f) / 0.055f) + 1, 0, full.Length);
            if (want > shown)
            {
                shown = want;
                nameText.text = full.Substring(0, shown);
                nameRt.localScale = Vector3.one * 1.18f;
                if (full[shown - 1] != ' ') Sfx.Play(SfxId.Tock, 0.55f, 0.05f);
            }
            nameRt.localScale = Vector3.Lerp(nameRt.localScale, Vector3.one, GameTime.FxDelta * 18f);
            bossText.color = new Color(1f, 1f, 1f, Mathf.Clamp01((t - 0.3f - full.Length * 0.055f) / 0.15f) * 0.85f);

            // 4) 속도선
            for (int i = 0; i < streaks.Length; i++)
            {
                float speed = 2600f + i * 420f;
                float x = 1100f - ((t * speed + i * 677f) % 2600f);
                streaks[i].anchoredPosition = new Vector2(x, streaks[i].anchoredPosition.y);
            }
            yield return null;
        }
        gameObject.SetActive(false);
        running = null;
    }

    private static float Ease(float x) { return 1f - (1f - x) * (1f - x) * (1f - x); }

    // ─────────────────────────── 생성 ───────────────────────────

    private static BossSkillCutIn Build()
    {
        GameObject go = new GameObject("BossSkillCutInCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 310;   // 일반 컷인(300) 위, 정보창(490~) 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform root = UIBuilder.Rect("Root", go.transform);
        UIBuilder.Stretch(root);
        BossSkillCutIn c = root.gameObject.AddComponent<BossSkillCutIn>();
        c.group = root.gameObject.AddComponent<CanvasGroup>();
        c.group.blocksRaycasts = false;
        c.group.interactable = false;

        c.dim = Plain("Dim", root, Color.clear);
        UIBuilder.Stretch(c.dim.rectTransform);

        Vector2 mid = new Vector2(0.5f, 0.5f);

        // 비스듬한 띠 (보스 쪽으로 기운다)
        c.bandImg = Plain("Band", root, Color.black);
        c.band = c.bandImg.rectTransform;
        UIBuilder.Place(c.band, mid, mid, mid, Vector2.zero, new Vector2(2600f, 330f));
        c.band.localRotation = Quaternion.Euler(0f, 0f, 7f);
        c.bandImg.gameObject.AddComponent<RectMask2D>();
        c.edgeTop = Plain("EdgeTop", c.band, Color.white);
        UIBuilder.Place(c.edgeTop.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f));
        c.edgeBottom = Plain("EdgeBottom", c.band, Color.white);
        UIBuilder.Place(c.edgeBottom.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 8f));

        // 속도선
        c.streaks = new RectTransform[9];
        for (int i = 0; i < c.streaks.Length; i++)
        {
            Image s = Plain("Streak" + i, c.band, new Color(1f, 1f, 1f, 0.08f + 0.05f * (i % 3)));
            c.streaks[i] = s.rectTransform;
            float y = -140f + i * 35f;
            UIBuilder.Place(c.streaks[i], mid, mid, mid, new Vector2(0f, y), new Vector2(260f + (i % 4) * 120f, 3f + (i % 2) * 2f));
        }

        // 보스 그림 + 잔상 (띠 안, 오른쪽)
        c.ghostB = Plain("GhostB", c.band, Color.white);
        c.ghostA = Plain("GhostA", c.band, Color.white);
        c.portrait = Plain("Portrait", c.band, Color.white);
        foreach (Image img in new[] { c.ghostB, c.ghostA, c.portrait })
        {
            img.preserveAspect = true;
            UIBuilder.Place(img.rectTransform, mid, mid, new Vector2(0.5f, 0.5f), new Vector2(420f, -10f), new Vector2(420f, 560f));
            img.rectTransform.localRotation = Quaternion.Euler(0f, 180f, 7f);    // 뒤집어 왼쪽(플레이어 쪽)을 보게 — 뒤집힌 축에서 +7°라야 띠의 기울기(+7°)가 상쇄돼 똑바로 선다
        }
        c.portraitRt = c.portrait.rectTransform;

        // 꼬리표 · 기술 이름 · 보스 이름 (띠 왼쪽)
        c.tagBack = Plain("TagBack", c.band, Color.white);
        UIBuilder.Place(c.tagBack.rectTransform, mid, mid, new Vector2(0f, 0.5f), new Vector2(-760f, 92f), new Vector2(230f, 40f));
        c.tagText = UIBuilder.Label("Tag", c.tagBack.transform, "보스 기술", 26, UITheme.Fx.Ink, TextAnchor.MiddleCenter, false);
        c.tagText.fontStyle = FontStyle.Bold;
        UIBuilder.Stretch(c.tagText.rectTransform);

        c.nameText = UIBuilder.Label("Name", c.band, "", 104, Color.white, TextAnchor.MiddleLeft);
        c.nameText.fontStyle = FontStyle.Bold;
        c.nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
        c.nameRt = c.nameText.rectTransform;
        UIBuilder.Place(c.nameRt, mid, mid, new Vector2(0f, 0.5f), new Vector2(-760f, 0f), new Vector2(1100f, 140f));
        Shadow sh = c.nameText.gameObject.AddComponent<Shadow>();
        sh.effectColor = UITheme.Alpha(UITheme.Fx.Ink, 0.8f);
        sh.effectDistance = new Vector2(6f, -6f);

        c.bossText = UIBuilder.Label("Boss", c.band, "", 30, Color.white, TextAnchor.MiddleLeft);
        c.bossText.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIBuilder.Place(c.bossText.rectTransform, mid, mid, new Vector2(0f, 0.5f), new Vector2(-756f, -92f), new Vector2(900f, 44f));

        // 레터박스 · 번쩍임 (맨 위)
        c.topBar = Bar(root, true);
        c.bottomBar = Bar(root, false);
        c.flash = Plain("Flash", root, Color.clear);
        UIBuilder.Stretch(c.flash.rectTransform);

        root.gameObject.SetActive(false);
        return c;
    }

    private static Image Plain(string name, Transform parent, Color color)
    {
        RectTransform rt = UIBuilder.Rect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static RectTransform Bar(Transform parent, bool top)
    {
        Image img = Plain(top ? "TopBar" : "BottomBar", parent, UITheme.Alpha(UITheme.Fx.Ink, 0.95f));
        RectTransform rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
        rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
        rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
