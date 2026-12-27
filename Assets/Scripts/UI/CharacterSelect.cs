using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 캐릭터 선택: 모드 고르기의 [무한 모드]를 누르면, 고를 캐릭터가 둘 이상일 때 뜬다.
///   오른쪽에 큰 삽화, 왼쪽에 이름 · 한 줄 · 숫자 · 소개 · 고유 규칙, 아래 가운데에 얼굴 버튼 줄.
///   얼굴을 누르면 고르고, 고른 얼굴을 다시 누르거나 [시작] (Enter)으로 들어간다. Esc · [뒤로] = 모드 고르기.
///   ← → (A D) 로도 고른다. 지난번에 고른 캐릭터를 기억한다.
///   삽화는 Resources/Illustrations/(이름).png. 없으면 전투 그림을 크게 띄운다.
/// </summary>
public class CharacterSelect : MonoBehaviour
{
    private static CharacterSelect instance;
    public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }

    private const string LastKey = "endless.character";
    private const float SwapTime = 0.24f;

    private readonly List<CharacterData> roster = new List<CharacterData>();
    private readonly List<Image> faceFrames = new List<Image>();
    private readonly List<Image> faces = new List<Image>();
    private readonly List<Sprite> arts = new List<Sprite>();         // 삽화 원본 (얼굴 버튼에 쓴다)
    private readonly List<Sprite> backdrops = new List<Sprite>();    // 흐리게 만든 오른쪽 배경
    private readonly List<Illustrator.CharacterArt> bodies = new List<Illustrator.CharacterArt>();
    private static readonly Illustrator.Pose[] ShowPoses = { Illustrator.Pose.Slash, Illustrator.Pose.Thrust, Illustrator.Pose.Blunt, Illustrator.Pose.Guard, Illustrator.Pose.Evade };
    private Image body;
    private RectTransform bodyRect;
    private Vector2 bodyHome;
    private float poseAt = -10f;
    private int poseIndex;
    private Illustrator.Pose pose = Illustrator.Pose.Idle;
    private const float BodyScale = 6f;
    private Action<CharacterData> onPick;
    private Image art, ruleBar, rule;
    private RectTransform artRect, infoRect;
    private CanvasGroup infoGroup;
    private Text nameText, epithetText, statsText, descText, ruleText, startLabel;
    private Vector2 artHome, infoHome;
    private int selected = -1;
    private float openedAt, swapAt = -10f;

    /// <summary>parent(시작 화면 바탕) 위에 띄운다. 고르면 onPick(캐릭터)</summary>
    public static void Open(Transform parent, Action<CharacterData> onPick)
    {
        if (instance == null) instance = Build(parent);
        instance.onPick = onPick;
        instance.openedAt = Time.unscaledTime;
        string last = PlayerPrefs.GetString(LastKey, "");
        int found = instance.roster.FindIndex(c => c.characterName == last);
        instance.selected = -1;
        instance.Select(found >= 0 ? found : 0);
        instance.gameObject.SetActive(true);
        instance.transform.SetAsLastSibling();
    }

    public static void Close()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    void Update()
    {
        // 바꿀 때: 삽화는 오른쪽에서 밀려 들어오고, 글은 살짝 아래에서 떠오른다
        float t = Mathf.Clamp01((Time.unscaledTime - swapAt) / SwapTime);
        float e = 1f - (1f - t) * (1f - t) * (1f - t);
        if (artRect != null)
        {
            artRect.anchoredPosition = artHome + new Vector2((1f - e) * 90f, 0f);
            art.color = new Color(1f, 1f, 1f, e);
            infoRect.anchoredPosition = infoHome + new Vector2(0f, -(1f - e) * 14f);
            infoGroup.alpha = Mathf.Clamp01(t * 1.6f);
            AnimateBody(e);
        }

        if (Time.unscaledTime - openedAt < 0.2f) return;   // 무한 모드를 누른 Enter가 바로 넘기지 않게
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Select((selected + roster.Count - 1) % roster.Count);
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Select((selected + 1) % roster.Count);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) Confirm();
    }

    private void Select(int index)
    {
        if (roster.Count == 0) return;
        index = Mathf.Clamp(index, 0, roster.Count - 1);
        if (index == selected) return;
        if (selected >= 0 && gameObject.activeSelf) Sfx.Play(SfxId.CardHover);
        selected = index;
        swapAt = Time.unscaledTime;

        CharacterData ch = roster[index];
        Color theme = ch.themeColor;
        for (int i = 0; i < roster.Count; i++)
        {
            bool on = i == index;
            faceFrames[i].color = on ? roster[i].themeColor : UITheme.Line;
            faces[i].color = on ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f);
            RectTransform fr = faceFrames[i].rectTransform;
            fr.localScale = Vector3.one * (on ? 1.08f : 1f);
            fr.anchoredPosition = new Vector2(fr.anchoredPosition.x, on ? 56f : 48f);
        }

        art.sprite = backdrops[index];
        poseIndex = 0;
        poseAt = Time.unscaledTime + 0.3f;   // 고르고 잠시 뒤 한 번 휘두른다
        nameText.text = ch.characterName;
        nameText.color = theme;
        epithetText.text = ch.epithet;
        int deckCount = ch.startingDeck != null && ch.startingDeck.Count > 0 ? ch.startingDeck.Count
                      : GameManager.Instance != null && GameManager.Instance.story != null ? GameManager.Instance.story.startingDeck.Count : 0;
        string m = UITheme.HexMuted;
        statsText.text = $"<color={m}>체력</color>  {ch.maxHp}      <color={m}>시작 태엽판</color>  {deckCount}장      <color={m}>내성</color>  {Resist(ch.resistance)}";
        descText.text = ch.description;
        ruleBar.color = theme;
        ruleText.text = $"<b><color={UITheme.Hex(theme)}>고유 규칙</color></b>\n{ch.mechanic}";
        // 소개 길이에 맞춰 규칙 판을 바로 아래에 붙이고, 판 높이는 글에 맞춘다
        float descH = Mathf.Min(descText.preferredHeight, 220f);
        Vector2 dp = descText.rectTransform.anchoredPosition;
        rule.rectTransform.anchoredPosition = new Vector2(0f, dp.y - descH - 32f);
        rule.rectTransform.sizeDelta = new Vector2(640f, ruleText.preferredHeight + 36f);
        if (startLabel != null) startLabel.text = $"{ch.characterName}{Euro(ch.characterName)} 시작";
    }

    private void Confirm()
    {
        if (roster.Count == 0 || selected < 0) return;
        CharacterData pick = roster[selected];
        try { PlayerPrefs.SetString(LastKey, pick.characterName); PlayerPrefs.Save(); } catch { }
        Sfx.Play(SfxId.Click);
        Close();
        if (onPick != null) onPick(pick);
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private static CharacterSelect Build(Transform parent)
    {
        Image scrim = UIBuilder.Panel("CharacterSelect", parent, UITheme.Backdrop, false);
        scrim.sprite = null;
        UIBuilder.Stretch(scrim.rectTransform);
        scrim.raycastTarget = true;

        CharacterSelect cs = scrim.gameObject.AddComponent<CharacterSelect>();
        cs.roster.AddRange(CharacterData.All);
        foreach (CharacterData ch in cs.roster)
        {
            Sprite full = LoadArt(ch);
            cs.arts.Add(full);
            cs.backdrops.Add(Backdrop(full, ch.themeColor));
            cs.bodies.Add(Illustrator.Character(ch.characterName, Color.white));
        }
        Transform root = scrim.transform;
        Vector2 br = new Vector2(1f, 0f);

        // 오른쪽: 삽화를 흐리게, 왼쪽 끝은 대각선으로 자른 배경
        cs.artRect = UIBuilder.Rect("Art", root);
        cs.artRect.anchorMin = new Vector2(0.3f, 0f);
        cs.artRect.anchorMax = new Vector2(1f, 1f);
        cs.artRect.pivot = new Vector2(1f, 0.5f);
        cs.artRect.sizeDelta = Vector2.zero;
        cs.artHome = Vector2.zero;
        cs.art = cs.artRect.gameObject.AddComponent<Image>();
        cs.art.raycastTarget = false;

        // 가운데: 실제 전투 모습 (발밑 그림자 + 크게 키운 캐릭터)
        Vector2 bc = new Vector2(0.5f, 0f);
        Image shadow = UIBuilder.Rect("FloorShadow", root).gameObject.AddComponent<Image>();
        shadow.sprite = Blob();
        shadow.color = new Color(0f, 0f, 0f, 0.55f);
        shadow.raycastTarget = false;
        UIBuilder.Place(shadow.rectTransform, bc, bc, new Vector2(0.5f, 0.5f), new Vector2(190f, 196f), new Vector2(340f, 48f));
        cs.bodyRect = UIBuilder.Rect("Body", root);
        cs.bodyHome = new Vector2(190f, 186f);
        UIBuilder.Place(cs.bodyRect, bc, bc, bc, cs.bodyHome, new Vector2(96f * BodyScale, 128f * BodyScale));
        cs.body = cs.bodyRect.gameObject.AddComponent<Image>();
        cs.body.raycastTarget = true;
        Button bodyButton = cs.body.gameObject.AddComponent<Button>();
        bodyButton.transition = Selectable.Transition.None;
        bodyButton.onClick.AddListener(() => { cs.poseIndex++; cs.poseAt = Time.unscaledTime; Sfx.Play(SfxId.CardHover); });

        // 아래 띠: 버튼과 얼굴 줄이 그림 위에서도 읽히게
        Image band = UIBuilder.Panel("Band", root, UITheme.Alpha(UITheme.Backdrop, 0.88f), false);
        band.sprite = null;
        UIBuilder.Place(band.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 176f));
        band.raycastTarget = false;
        Image bandLine = UIBuilder.Panel("BandLine", band.transform, UITheme.Line, false);
        bandLine.sprite = null;
        UIBuilder.Place(bandLine.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f));

        // 왼쪽 글 묶음
        Vector2 tl = new Vector2(0f, 1f);
        cs.infoRect = UIBuilder.Rect("Info", root);
        cs.infoHome = new Vector2(120f, -150f);
        UIBuilder.Place(cs.infoRect, tl, tl, tl, cs.infoHome, new Vector2(700f, 720f));
        cs.infoGroup = cs.infoRect.gameObject.AddComponent<CanvasGroup>();
        cs.infoGroup.blocksRaycasts = false;
        Transform info = cs.infoRect;

        cs.nameText = UIBuilder.Label("Name", info, "", 80, Color.white, TextAnchor.UpperLeft);
        cs.nameText.fontStyle = FontStyle.Bold;
        UIPrefs.BindText(cs.nameText, 80);
        UIBuilder.Place(cs.nameText.rectTransform, tl, tl, tl, Vector2.zero, new Vector2(700f, 96f));

        cs.epithetText = UIBuilder.Label("Epithet", info, "", 26, UITheme.TextMuted, TextAnchor.UpperLeft);
        UIPrefs.BindText(cs.epithetText, 26);
        UIBuilder.Place(cs.epithetText.rectTransform, tl, tl, tl, new Vector2(4f, -100f), new Vector2(700f, 40f));

        cs.statsText = UIBuilder.Label("Stats", info, "", 22, UITheme.TextMain, TextAnchor.UpperLeft);
        UIPrefs.BindText(cs.statsText, 22);
        UIBuilder.Place(cs.statsText.rectTransform, tl, tl, tl, new Vector2(4f, -156f), new Vector2(700f, 36f));

        cs.descText = UIBuilder.Label("Desc", info, "", 22, UITheme.TextMain, TextAnchor.UpperLeft);
        cs.descText.horizontalOverflow = HorizontalWrapMode.Wrap;
        cs.descText.lineSpacing = 1.2f;
        UIPrefs.BindText(cs.descText, 22);
        UIBuilder.Place(cs.descText.rectTransform, tl, tl, tl, new Vector2(4f, -216f), new Vector2(620f, 220f));

        Image rule = cs.rule = UIBuilder.Panel("Rule", info, UITheme.Alpha(UITheme.Raised, 0.9f), false);
        UIBuilder.Place(rule.rectTransform, tl, tl, tl, new Vector2(0f, -392f), new Vector2(640f, 230f));
        cs.ruleBar = UIBuilder.Panel("Bar", rule.transform, Color.white, false);
        cs.ruleBar.sprite = null;
        UIBuilder.Place(cs.ruleBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 0f));
        cs.ruleText = UIBuilder.Label("RuleText", rule.transform, "", 21, UITheme.TextMain, TextAnchor.UpperLeft);
        cs.ruleText.horizontalOverflow = HorizontalWrapMode.Wrap;
        cs.ruleText.lineSpacing = 1.2f;
        UIPrefs.BindText(cs.ruleText, 21);
        UIBuilder.Stretch(cs.ruleText.rectTransform, 16f);
        cs.ruleText.rectTransform.offsetMin = new Vector2(24f, 16f);
        cs.ruleText.rectTransform.offsetMax = new Vector2(-16f, -18f);

        // 아래 가운데: 얼굴 버튼 줄
        const float face = 112f, gap = 20f;
        int n = cs.roster.Count;
        float x0 = -(n * face + (n - 1) * gap) * 0.5f + face * 0.5f;
        Vector2 bottom = new Vector2(0.5f, 0f);
        for (int i = 0; i < n; i++)
        {
            int index = i;
            Image frame = UIBuilder.Panel("Face" + i, root, UITheme.Line, false);
            UIBuilder.Place(frame.rectTransform, bottom, bottom, bottom, new Vector2(x0 + i * (face + gap), 48f), new Vector2(face, face));
            frame.raycastTarget = true;
            Image well = UIBuilder.Panel("Well", frame.transform, UITheme.InkSolid, false);
            UIBuilder.Stretch(well.rectTransform, 3f);
            well.raycastTarget = false;
            Image img = UIBuilder.Rect("Portrait", well.transform).gameObject.AddComponent<Image>();
            UIBuilder.Stretch(img.rectTransform, 2f);
            img.sprite = Portrait(cs.arts[i]);
            img.preserveAspect = true;
            img.raycastTarget = false;
            Button b = frame.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { if (cs.selected == index) cs.Confirm(); else cs.Select(index); });
            cs.faceFrames.Add(frame);
            cs.faces.Add(img);
        }

        // 왼쪽 아래 [뒤로], 오른쪽 아래 [○○(으)로 시작]
        Vector2 bl = new Vector2(0f, 0f);
        Button back = UIBuilder.Button("Back", root, "뒤로", UITheme.InkSolid, 24);
        UITheme.StyleButton(back, false, 24);
        UIBuilder.Place((RectTransform)back.transform, bl, bl, bl, new Vector2(48f, 56f), new Vector2(220f, 64f));
        back.onClick.AddListener(Close);

        Button go = UIBuilder.Button("Start", root, "시작", UITheme.BrassFill, 28);
        UITheme.StyleButton(go, true, 28);
        UIBuilder.Place((RectTransform)go.transform, br, br, br, new Vector2(-48f, 56f), new Vector2(360f, 64f));
        go.onClick.AddListener(() => cs.Confirm());
        cs.startLabel = go.GetComponentInChildren<Text>();

        scrim.gameObject.SetActive(false);
        return cs;
    }

    /// <summary>삽화 그림. 없으면 전투 그림(96x128)을 대신 쓴다</summary>
    private static Sprite LoadArt(CharacterData ch)
    {
        Texture2D tex = Resources.Load<Texture2D>("Illustrations/" + ch.characterName);
        if (tex == null) return Illustrator.Character(ch.characterName, Color.white).idle;
        if (tex.width <= 512) tex.filterMode = FilterMode.Point;   // 작은 도트 그림은 또렷하게 키운다
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 100f);
    }

    // ─────────────────────────── 가운데 캐릭터 ───────────────────────────

    /// <summary>숨쉬기, 그리고 고른 직후 · 누를 때 자세 하나를 잠깐 보여 준다</summary>
    private void AnimateBody(float appear)
    {
        if (body == null || selected < 0) return;
        Illustrator.CharacterArt b = bodies[selected];
        float since = Time.unscaledTime - poseAt;
        bool acting = since >= 0f && since < 0.55f;
        Illustrator.Pose want = acting ? ShowPoses[poseIndex % ShowPoses.Length] : Illustrator.Pose.Idle;
        if (want != pose || body.sprite == null)
        {
            pose = want;
            body.sprite = PoseSprite(b, pose);
        }
        // 숨: 한 픽셀(키운 배율만큼)씩 오르내린다. 자세를 취하면 앞으로 반 걸음
        float breathe = Mathf.Round((Mathf.Sin(Time.unscaledTime * 2.2f) * 0.5f + 0.5f)) * BodyScale;
        float lunge = acting ? Mathf.Sin(Mathf.Clamp01(since / 0.55f) * Mathf.PI) * 6f * BodyScale : 0f;
        bodyRect.anchoredPosition = bodyHome + new Vector2(Mathf.Round(lunge / BodyScale) * BodyScale, breathe);
        float s = 0.94f + 0.06f * appear;
        bodyRect.localScale = new Vector3(s, s, 1f);
        body.color = new Color(1f, 1f, 1f, appear);
    }

    private static Sprite PoseSprite(Illustrator.CharacterArt b, Illustrator.Pose p)
    {
        if (b.poses == null) return b.idle;
        switch (p)
        {
            case Illustrator.Pose.Slash: return b.poses.slash ?? b.idle;
            case Illustrator.Pose.Thrust: return b.poses.thrust ?? b.idle;
            case Illustrator.Pose.Blunt: return b.poses.blunt ?? b.idle;
            case Illustrator.Pose.Guard: return b.poses.guard ?? b.idle;
            case Illustrator.Pose.Evade: return b.poses.evade ?? b.idle;
            default: return b.idle;
        }
    }

    // ─────────────────────────── 오른쪽 배경 ───────────────────────────

    private const int BgW = 168, BgH = 135;   // 화면 오른쪽 70% (1344x1080)를 8배로 덮는다. 부드럽게 늘어나며 흐려진다

    /// <summary>삽화를 캐릭터 색 바탕 위에 얹고, 흐리고 어둡게 해서, 왼쪽 끝을 대각선으로 자른 그림 한 장</summary>
    private static Sprite Backdrop(Sprite art, Color theme)
    {
        Color[] px = new Color[BgW * BgH];
        Color deep = Color.Lerp(UITheme.Backdrop, theme, 0.28f);
        Color far = Color.Lerp(UITheme.Backdrop, theme, 0.1f);
        for (int y = 0; y < BgH; y++)
            for (int x = 0; x < BgW; x++)
                px[y * BgW + x] = Color.Lerp(far, deep, (float)x / BgW * 0.7f + (float)y / BgH * 0.3f);

        // 삽화: 높이를 바탕의 1.1배로, 오른쪽에 치우쳐 얹는다 (읽을 수 있을 때만)
        Texture2D src = art != null ? art.texture : null;
        if (src != null && src.isReadable)
        {
            Rect r = art.rect;
            float h = BgH * 1.1f, w = h * r.width / r.height;
            float left = BgW * 0.66f - w * 0.5f, bottom = -BgH * 0.04f;
            for (int y = 0; y < BgH; y++)
                for (int x = 0; x < BgW; x++)
                {
                    float u = (x + 0.5f - left) / w, v = (y + 0.5f - bottom) / h;
                    if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                    Color c = src.GetPixelBilinear((r.x + u * r.width) / src.width, (r.y + v * r.height) / src.height);
                    int i = y * BgW + x;
                    px[i] = Color.Lerp(px[i], Color.Lerp(c, deep, 0.35f), c.a * 0.8f);
                }
            px = Blur(Blur(px));
        }

        // 왼쪽 끝: 아래에서 위로 오른쪽으로 기우는 대각선. 경계에 캐릭터 색 실선 하나
        for (int y = 0; y < BgH; y++)
        {
            float edge = Mathf.Lerp(BgW * 0.12f, BgW * 0.34f, (float)y / (BgH - 1));
            for (int x = 0; x < BgW; x++)
            {
                int i = y * BgW + x;
                float d = x + 0.5f - edge;
                float a = Mathf.Clamp01(d / 2.5f);
                Color c = px[i];
                if (d > 0f && d < 1.2f) c = Color.Lerp(c, theme, 0.55f);
                c.a = a;
                px[i] = c;
            }
        }

        Texture2D t = new Texture2D(BgW, BgH, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.SetPixels(px);
        t.Apply(false, true);
        return Sprite.Create(t, new Rect(0, 0, BgW, BgH), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>가로세로 3칸 상자 흐림 한 번</summary>
    private static Color[] Blur(Color[] a)
    {
        Color[] b = new Color[a.Length];
        for (int y = 0; y < BgH; y++)
            for (int x = 0; x < BgW; x++)
            {
                Color s = Color.clear; int n = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= BgW || yy >= BgH) continue;
                        s += a[yy * BgW + xx]; n++;
                    }
                b[y * BgW + x] = s / n;
            }
        return b;
    }

    private static Sprite blob;
    /// <summary>발밑 그림자: 가운데가 진하고 가장자리로 사라지는 타원</summary>
    private static Sprite Blob()
    {
        if (blob != null) return blob;
        const int w = 64, h = 16;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
            }
        t.Apply(false, true);
        blob = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return blob;
    }

    /// <summary>얼굴 버튼용: 그림 위쪽 가운데(얼굴 자리)를 정사각형으로 잘라 낸다</summary>
    private static Sprite Portrait(Sprite full)
    {
        if (full == null) return null;
        Rect r = full.rect;
        float side = r.width * 0.36f;
        float cx = r.x + r.width * 0.5f, cy = r.y + r.height * 0.76f;
        Rect crop = new Rect(Mathf.Round(cx - side * 0.5f), Mathf.Round(cy - side * 0.5f), Mathf.Round(side), Mathf.Round(side));
        crop.yMax = Mathf.Min(crop.yMax, r.yMax);
        return Sprite.Create(full.texture, crop, new Vector2(0.5f, 0.5f), 100f);
    }

    private static string Resist(ResistanceSet r)
    {
        if (r == null) return "보통";
        List<string> parts = new List<string>();
        void Add(string label, Resistance v) { if (v != Resistance.Normal) parts.Add($"{label} {ResistName(v)}"); }
        Add("절단", r.slash);
        Add("천공", r.thrust);
        Add("충격", r.blunt);
        return parts.Count > 0 ? string.Join(", ", parts) : "모두 보통";
    }

    /// <summary>'으로' / '로': 받침이 없거나 ㄹ 받침이면 '로'</summary>
    private static string Euro(string word)
    {
        if (string.IsNullOrEmpty(word)) return "로";
        char last = word[word.Length - 1];
        if (last < 0xAC00 || last > 0xD7A3) return "(으)로";
        int jong = (last - 0xAC00) % 28;
        return jong == 0 || jong == 8 ? "로" : "으로";
    }

    private static string ResistName(Resistance v) { return ResistanceSet.Label(v); }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
