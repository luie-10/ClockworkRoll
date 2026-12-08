using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 캐릭터 선택 — 시작 화면의 [무한 모드]를 누르면, 고를 캐릭터가 둘 이상일 때 뜬다.
///   캐릭터마다 한 판: 서 있는 그림 · 이름 · 한 줄 · 소개 · 고유 규칙 · 체력과 시작 덱.
///   판을 누르면 고르고, [이 캐릭터로 시작] (또는 Enter)으로 들어간다. Esc · [뒤로] = 시작 화면.
///   ← → (A D) 로도 고른다. 지난번에 고른 캐릭터를 기억한다.
/// </summary>
public class CharacterSelect : MonoBehaviour
{
    private static CharacterSelect instance;
    public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }

    private const string LastKey = "endless.character";

    private readonly List<CharacterData> roster = new List<CharacterData>();
    private readonly List<Image> frames = new List<Image>();
    private readonly List<Image> plates = new List<Image>();
    private Action<CharacterData> onPick;
    private Text startLabel;
    private int selected;
    private float openedAt;

    /// <summary>parent(시작 화면 바탕) 위에 띄운다. 고르면 onPick(캐릭터)</summary>
    public static void Open(Transform parent, Action<CharacterData> onPick)
    {
        if (instance == null) instance = Build(parent);
        instance.onPick = onPick;
        instance.openedAt = Time.unscaledTime;
        string last = PlayerPrefs.GetString(LastKey, "");
        int found = instance.roster.FindIndex(c => c.characterName == last);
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
        if (Time.unscaledTime - openedAt < 0.2f) return;   // 무한 모드를 누른 Enter가 바로 넘기지 않게
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Select((selected + roster.Count - 1) % roster.Count);
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Select((selected + 1) % roster.Count);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) Confirm();
    }

    private void Select(int index)
    {
        if (roster.Count == 0) return;
        if (index != selected && gameObject.activeSelf) Sfx.Play(SfxId.CardHover);
        selected = Mathf.Clamp(index, 0, roster.Count - 1);
        for (int i = 0; i < roster.Count; i++)
        {
            bool on = i == selected;
            Color theme = roster[i].themeColor;
            frames[i].color = on ? theme : UITheme.Alpha(theme, 0.25f);
            plates[i].color = on ? Color.Lerp(UITheme.InkSolid, theme, 0.1f) : UITheme.InkSolid;
            frames[i].transform.localScale = Vector3.one * (on ? 1f : 0.96f);
        }
        if (startLabel != null) startLabel.text = $"{roster[selected].characterName}{Euro(roster[selected].characterName)} 시작";
    }

    private void Confirm()
    {
        if (roster.Count == 0) return;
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

        Vector2 top = new Vector2(0.5f, 1f);
        Text head = UIBuilder.Label("Heading", scrim.transform, "무한 모드 · 캐릭터 선택", 46, UITheme.Brass, TextAnchor.MiddleCenter);
        head.fontStyle = FontStyle.Bold;
        UIBuilder.Place(head.rectTransform, top, top, top, new Vector2(0f, -56f), new Vector2(1200f, 64f));
        Text sub = UIBuilder.Label("Sub", scrim.transform, "고른 캐릭터의 시작 덱과 고유 규칙으로 끝없는 탑을 오른다", 22, UITheme.TextMuted, TextAnchor.MiddleCenter);
        UIBuilder.Place(sub.rectTransform, top, top, top, new Vector2(0f, -112f), new Vector2(1200f, 32f));

        const float cardW = 560f, cardH = 720f, gap = 48f;
        int n = cs.roster.Count;
        float x0 = -(n * cardW + (n - 1) * gap) * 0.5f + cardW * 0.5f;
        Vector2 mid = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < n; i++)
        {
            int index = i;
            CharacterData ch = cs.roster[i];

            // 판 바깥의 색 테 (고르면 진해진다) + 판
            Image frame = UIBuilder.Panel("Frame" + i, scrim.transform, ch.themeColor, false);
            UIBuilder.Place(frame.rectTransform, mid, mid, mid, new Vector2(x0 + i * (cardW + gap), 10f), new Vector2(cardW + 8f, cardH + 8f));
            Image plate = UIBuilder.Panel("Plate" + i, frame.transform, UITheme.InkSolid, false);
            UIBuilder.Stretch(plate.rectTransform, 4f);
            plate.raycastTarget = true;
            Button pickButton = plate.gameObject.AddComponent<Button>();
            pickButton.transition = Selectable.Transition.None;
            pickButton.onClick.AddListener(() => { if (cs.selected == index) cs.Confirm(); else cs.Select(index); });
            cs.frames.Add(frame);
            cs.plates.Add(plate);
            Transform p = plate.transform;

            // 서 있는 그림 (왼쪽) — 바닥에 옅은 그림자
            Image well = UIBuilder.Panel("Well", p, UITheme.Inset, false);
            UIBuilder.Place(well.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(236f, 316f));
            Sprite body = Illustrator.Character(ch.characterName, Color.white).idle;
            RectTransform art = UIBuilder.Rect("Art", well.transform);
            UIBuilder.Place(art, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(224f, 296f));
            Image artImg = art.gameObject.AddComponent<Image>();
            artImg.sprite = body;
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            // 이름 · 한 줄 · 숫자 (오른쪽)
            Vector2 tl = new Vector2(0f, 1f);
            Text name = UIBuilder.Label("Name", p, ch.characterName, 48, ch.themeColor, TextAnchor.UpperLeft);
            name.fontStyle = FontStyle.Bold;
            UIBuilder.Place(name.rectTransform, tl, tl, tl, new Vector2(280f, -28f), new Vector2(260f, 60f));
            Text epithet = UIBuilder.Label("Epithet", p, ch.epithet, 22, UITheme.TextMuted, TextAnchor.UpperLeft);
            epithet.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIBuilder.Place(epithet.rectTransform, tl, tl, tl, new Vector2(280f, -92f), new Vector2(260f, 60f));

            int deckCount = ch.startingDeck != null && ch.startingDeck.Count > 0 ? ch.startingDeck.Count
                          : GameManager.Instance != null && GameManager.Instance.story != null ? GameManager.Instance.story.startingDeck.Count : 0;
            Text stats = UIBuilder.Label("Stats", p,
                $"<color={UITheme.HexMuted}>체력</color>  {ch.maxHp}\n<color={UITheme.HexMuted}>시작 태엽판</color>  {deckCount}장\n<color={UITheme.HexMuted}>내성</color>  {Resist(ch.resistance)}",
                22, UITheme.TextMain, TextAnchor.UpperLeft);
            stats.lineSpacing = 1.25f;
            UIBuilder.Place(stats.rectTransform, tl, tl, tl, new Vector2(280f, -172f), new Vector2(260f, 132f));

            // 소개 + 고유 규칙 (아래)
            Text desc = UIBuilder.Label("Desc", p, ch.description, 21, UITheme.TextMain, TextAnchor.UpperLeft);
            desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            desc.lineSpacing = 1.15f;
            UIBuilder.Place(desc.rectTransform, tl, tl, tl, new Vector2(24f, -356f), new Vector2(cardW - 48f, 120f));

            Image rule = UIBuilder.Panel("Rule", p, UITheme.Raised, false);
            UIBuilder.Place(rule.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(-40f, 220f));
            Image bar = UIBuilder.Panel("Bar", rule.transform, ch.themeColor, false);
            UIBuilder.Place(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 0f));
            Text ruleText = UIBuilder.Label("RuleText", rule.transform,
                $"<b><color={UITheme.Hex(ch.themeColor)}>고유 규칙</color></b>\n{ch.mechanic}", 20, UITheme.TextMain, TextAnchor.UpperLeft);
            ruleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            ruleText.lineSpacing = 1.15f;
            UIBuilder.Stretch(ruleText.rectTransform, 16f);
            ruleText.rectTransform.offsetMin = new Vector2(20f, 12f);
        }

        // 아래: [뒤로]  [○○(으)로 시작]
        Vector2 bottom = new Vector2(0.5f, 0f);
        Button back = UIBuilder.Button("Back", scrim.transform, "뒤로", UITheme.InkSolid, 24);
        UITheme.StyleButton(back, false, 24);
        UIBuilder.Place((RectTransform)back.transform, bottom, bottom, bottom, new Vector2(-232f, 48f), new Vector2(220f, 60f));
        back.onClick.AddListener(Close);

        Button go = UIBuilder.Button("Start", scrim.transform, "시작", UITheme.BrassFill, 28);
        UITheme.StyleButton(go, true, 28);
        UIBuilder.Place((RectTransform)go.transform, bottom, bottom, bottom, new Vector2(112f, 48f), new Vector2(400f, 60f));
        go.onClick.AddListener(() => cs.Confirm());
        cs.startLabel = go.GetComponentInChildren<Text>();

        Text keys = UIBuilder.Label("Keys", scrim.transform, "← →  고르기    Enter  시작    Esc  뒤로", 18, UITheme.TextDim, TextAnchor.MiddleCenter);
        UIBuilder.Place(keys.rectTransform, bottom, bottom, bottom, new Vector2(0f, 16f), new Vector2(800f, 28f));

        scrim.gameObject.SetActive(false);
        return cs;
    }

    private static string Resist(ResistanceSet r)
    {
        if (r == null) return "보통";
        List<string> parts = new List<string>();
        void Add(string label, Resistance v) { if (v != Resistance.Normal) parts.Add($"{label} {ResistName(v)}"); }
        Add("참격", r.slash);
        Add("관통", r.thrust);
        Add("타격", r.blunt);
        return parts.Count > 0 ? string.Join(" · ", parts) : "모두 보통";
    }

    /// <summary>'으로' / '로' — 받침이 없거나 ㄹ 받침이면 '로'</summary>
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
