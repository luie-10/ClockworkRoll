using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 편집기 — 시작 화면의 [편집기]로 연다. 태엽판 · 적 · 무대를 직접 만들고 바로 시험 전투로 해 본다.
///   [태엽판] 이름 · 등급 · 기력 · 키워드 · 칸(주사위: 종류 · 눈 · 효과) / 즉발 효과
///   [적]     체력 · 행동 수 · 행동 유형 · 특성 · 내성 · 덱 · 대사 · 외형
///            외형: 2D(자동 그림 — 생김새 · 색 / 내 PNG 그림) 또는 3D(기존 모델 / 부품 조립)
///   [무대]   배경 · 적 배치(위치) · 플레이어 덱(기본 또는 직접 고르기) → [시험 전투]
/// 왼쪽 = 만든 것 목록, 가운데 = 고치는 칸, 오른쪽 = 미리보기(3D는 끌어서 돌려 보기 · 동작 버튼).
/// 고친 내용은 바로 저장된다 (CustomContent → persistentDataPath/custom_content.json).
/// 전용 Canvas를 알아서 만든다 (시작 화면 위).
/// </summary>
public class ContentEditor : MonoBehaviour
{
    private static ContentEditor instance;
    public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }

    /// <summary>편집기에서 시험 전투를 시작했으면 true — 시작 화면으로 돌아오면 편집기를 다시 연다 (GameManager)</summary>
    public static bool ReopenOnTitle;

    private enum Tab { Cards, Enemies, Stages, Decks }
    private const int TabCount = 4;
    private Tab tab;
    private string selCard, selEnemy, selStage, selDeck;   // 고른 것의 id
    private int selPart;
    private string deleteArmed;                    // 삭제를 한 번 누른 항목 (한 번 더 누르면 지운다)
    private float deleteArmedAt;

    private readonly Button[] tabButtons = new Button[TabCount];
    private RectTransform listContent, formContent, previewRoot, overlay;
    private ScrollRect formScroll;
    private Text statusText;
    private RectTransform cur;   // 지금 칸을 채우는 곳 (formContent 또는 그 안의 묶음)
    private float saveAt = -1f;

    private static CustomLibrary Lib { get { return CustomContent.Library; } }

    // ─────────────────────────── 열기 · 닫기 ───────────────────────────

    public static void Open()
    {
        ReopenOnTitle = false;
        if (instance == null) instance = Create();
        CustomContent.Load();
        instance.gameObject.SetActive(true);
        instance.ShowTab(instance.tab);
    }

    public static void Close()
    {
        if (instance == null) return;
        CustomContent.Save();
        instance.saveAt = -1f;
        instance.ClosePicker();
        instance.preview.Clear();
        instance.gameObject.SetActive(false);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && !IsTyping())
        {
            if (overlay != null) { if (pickerSearch == null || !pickerSearch.Typing) ClosePicker(); }
            else Close();
            return;
        }
        if (saveAt > 0f && Time.unscaledTime >= saveAt)
        {
            saveAt = -1f;
            CustomContent.Save();
            Status("저장됨");
        }
        if (deleteArmed != null && Time.unscaledTime - deleteArmedAt > 3f) { deleteArmed = null; BuildList(); }
        preview.Tick();
    }

    void OnDestroy()
    {
        if (saveAt > 0f) CustomContent.Save();
        preview.Clear();
        if (instance == this) instance = null;
    }

    private static bool IsTyping()
    {
        GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        InputField f = sel != null ? sel.GetComponent<InputField>() : null;
        return f != null && f.isFocused;
    }

    /// <summary>값이 바뀌었다: 잠시 뒤 저장 + 미리보기 갱신</summary>
    private void Changed()
    {
        saveAt = Time.unscaledTime + 0.6f;
        RefreshPreview();
    }

    private void Status(string s) { if (statusText != null) statusText.text = s; }

    // ─────────────────────────── 화면 뼈대 ───────────────────────────

    private static ContentEditor Create()
    {
        GameObject go = new GameObject("ContentEditorCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 930;   // 시작 화면(900) 위, 로딩 화면(950) 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        UIScale.Limit(scaler, UIScale.FullScreenMax);   // 화면을 꽉 채우는 배치라 더 키우면 잘린다
        go.AddComponent<GraphicRaycaster>();

        ContentEditor ed = go.AddComponent<ContentEditor>();
        RectTransform root = (RectTransform)go.transform;

        Image bg = UIBuilder.Panel("Background", root, UITheme.Backdrop, false);
        bg.sprite = null;
        UIBuilder.Stretch(bg.rectTransform);
        bg.raycastTarget = true;

        Text title = UIBuilder.Label("Title", root, "편집기", 40, UITheme.Brass, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -16f), new Vector2(300f, 60f));

        string[] tabNames = { "태엽판", "적", "무대", "덱" };
        for (int i = 0; i < TabCount; i++)
        {
            int k = i;
            Button b = UIBuilder.Button("Tab" + i, root, tabNames[i], UITheme.InkSolid, 24);
            UIBuilder.Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(240f + i * 176f, -20f), new Vector2(164f, 52f));
            b.onClick.AddListener(() => ed.ShowTab((Tab)k));
            ed.tabButtons[i] = b;
        }

        ed.statusText = UIBuilder.Label("Status", root, "", 18, UITheme.TextDim, TextAnchor.MiddleRight);
        UIBuilder.Place(ed.statusText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-200f, -20f), new Vector2(620f, 52f));

        Button close = UIBuilder.Button("Close", root, "닫기 (Esc)", UITheme.InkSolid, 22);
        UITheme.StyleButton(close, false, 22);
        UIBuilder.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(164f, 52f));
        close.onClick.AddListener(Close);

        // 왼쪽: 만든 것 목록
        Image listPanel = UIBuilder.Panel("ListPanel", root, UITheme.Window);
        RectTransform lp = listPanel.rectTransform;
        lp.anchorMin = new Vector2(0f, 0f); lp.anchorMax = new Vector2(0f, 1f); lp.pivot = new Vector2(0f, 0.5f);
        lp.offsetMin = new Vector2(24f, 24f); lp.offsetMax = new Vector2(384f, -92f);
        ed.listContent = MakeScroll(lp, new Vector2(12f, 12f), new Vector2(-12f, -12f), 6f, out _);

        // 가운데: 고치는 칸
        Image formPanel = UIBuilder.Panel("FormPanel", root, UITheme.Window);
        RectTransform fp = formPanel.rectTransform;
        fp.anchorMin = Vector2.zero; fp.anchorMax = Vector2.one;
        fp.offsetMin = new Vector2(400f, 24f); fp.offsetMax = new Vector2(-664f, -92f);
        ed.formContent = MakeScroll(fp, new Vector2(16f, 12f), new Vector2(-24f, -12f), 6f, out ed.formScroll);

        // 오른쪽: 미리보기
        Image previewPanel = UIBuilder.Panel("PreviewPanel", root, UITheme.Window);
        RectTransform pp = previewPanel.rectTransform;
        pp.anchorMin = new Vector2(1f, 0f); pp.anchorMax = new Vector2(1f, 1f); pp.pivot = new Vector2(1f, 0.5f);
        pp.offsetMin = new Vector2(-648f, 24f); pp.offsetMax = new Vector2(-24f, -92f);
        ed.previewRoot = UIBuilder.Rect("Content", pp);   // 패널의 테두리(자식)는 남기고 이 안만 비우고 다시 채운다
        UIBuilder.Stretch(ed.previewRoot);
        return ed;
    }

    /// <summary>세로로 쌓이는 스크롤 목록. 반환값은 내용(VerticalLayoutGroup)</summary>
    private static RectTransform MakeScroll(RectTransform parent, Vector2 offMin, Vector2 offMax, float spacing, out ScrollRect scroll)
    {
        RectTransform view = UIBuilder.Rect("Viewport", parent);
        view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one;
        view.offsetMin = offMin; view.offsetMax = offMax;
        Image hit = view.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);   // 휠 · 끌기를 받는 투명한 바탕
        view.gameObject.AddComponent<RectMask2D>();

        RectTransform content = UIBuilder.Rect("Content", view);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = Vector2.one; content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
        VerticalLayoutGroup v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childControlWidth = true; v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        v.padding = new RectOffset(2, 8, 2, 12);
        ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view; scroll.content = content;
        scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;
        scroll.inertia = false;
        return content;
    }

    private static void Clear(RectTransform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            GameObject c = t.GetChild(i).gameObject;
            c.SetActive(false);   // 지우기는 프레임 끝에 일어나므로, 그 전에 레이아웃에서 빠지게
            Destroy(c);
        }
    }

    // ─────────────────────────── 탭 · 목록 ───────────────────────────

    private void ShowTab(Tab t)
    {
        tab = t;
        for (int i = 0; i < TabCount; i++) UITheme.StyleToggle(tabButtons[i], i == (int)t, 24);
        ClosePicker();
        EnsureSelection();
        BuildList();
        BuildForm();
        BuildPreview();
    }

    private void EnsureSelection()
    {
        switch (tab)
        {
            case Tab.Cards:   if (Lib.cards.Find(c => c.id == selCard) == null) selCard = Lib.cards.Count > 0 ? Lib.cards[0].id : null; break;
            case Tab.Enemies: if (Lib.enemies.Find(c => c.id == selEnemy) == null) selEnemy = Lib.enemies.Count > 0 ? Lib.enemies[0].id : null; break;
            case Tab.Stages:  if (Lib.stages.Find(c => c.id == selStage) == null) selStage = Lib.stages.Count > 0 ? Lib.stages[0].id : null; break;
            case Tab.Decks:   if (Lib.decks.Find(c => c.id == selDeck) == null) selDeck = Lib.decks.Count > 0 ? Lib.decks[0].id : null; break;
        }
    }

    private CustomCard Card { get { return Lib.cards.Find(c => c.id == selCard); } }
    private CustomEnemy Enemy { get { return Lib.enemies.Find(c => c.id == selEnemy); } }
    private CustomStage StageSel { get { return Lib.stages.Find(c => c.id == selStage); } }
    private CustomDeck DeckSel { get { return Lib.decks.Find(c => c.id == selDeck); } }

    private void Select(string id)
    {
        switch (tab)
        {
            case Tab.Cards: selCard = id; break;
            case Tab.Enemies: selEnemy = id; selPart = 0; break;
            case Tab.Stages: selStage = id; break;
            case Tab.Decks: selDeck = id; break;
        }
        deleteArmed = null;
        BuildList();
        BuildForm();
        BuildPreview();
    }

    private string SelectedId { get { return tab == Tab.Cards ? selCard : tab == Tab.Enemies ? selEnemy : tab == Tab.Stages ? selStage : selDeck; } }

    private void BuildList()
    {
        Clear(listContent);
        string what = tab == Tab.Cards ? "태엽판" : tab == Tab.Enemies ? "적" : tab == Tab.Stages ? "무대" : "덱";
        Btn(listContent, "+ 새 " + what + " 만들기", -1f, CreateNew, false, 22).gameObject.name = "NewButton";
        LE(listContent.GetChild(listContent.childCount - 1).gameObject, -1f, 52f);

        int count = 0;
        void Entry(string id, string name, string sub)
        {
            count++;
            bool selected = id == SelectedId;
            Button b = Btn(listContent, "", -1f, () => Select(id));
            LE(b.gameObject, -1f, 62f);
            Image img = (Image)b.targetGraphic;
            UITheme.StylePanel(img, selected ? UITheme.BrassDeep : UITheme.Raised, selected ? (Color?)UITheme.Brass : UITheme.Line);
            Text t = b.GetComponentInChildren<Text>();
            t.alignment = TextAnchor.MiddleLeft;
            t.supportRichText = true;
            t.rectTransform.offsetMin = new Vector2(16f, 4f); t.rectTransform.offsetMax = new Vector2(-12f, -4f);
            t.fontSize = 21;
            t.fontStyle = FontStyle.Normal;
            t.color = selected ? UITheme.Gold : UITheme.TextMain;
            t.text = $"{name}\n<size=18><color={UITheme.HexDim}>{sub}</color></size>";
        }

        switch (tab)
        {
            case Tab.Cards:
                foreach (CustomCard c in Lib.cards)
                    Entry(c.id, Safe(c.name), $"{DiceInfo.RarityName(c.rarity)}   기력 {c.cost}   {(c.instant ? "즉발" : $"칸 {c.dice.Count}개")}");
                break;
            case Tab.Enemies:
                foreach (CustomEnemy e in Lib.enemies)
                    Entry(e.id, Safe(e.name), $"체력 {e.maxHp}   {LookLabel(e.look)}   덱 {e.deck.Count}장");
                break;
            case Tab.Stages:
                foreach (CustomStage s in Lib.stages)
                    Entry(s.id, Safe(s.name), $"{BackdropLabels[(int)s.backdrop]} · 적 {s.enemies.Count}");
                break;
            case Tab.Decks:
                foreach (CustomDeck d in Lib.decks)
                    Entry(d.id, Safe(d.name), $"{DeckCharacter(d).characterName} · {d.cards.Count}장");
                break;
        }

        if (count == 0)
        {
            Text empty = UIBuilder.Label("Empty", listContent, "", 18, UITheme.TextDim, TextAnchor.UpperCenter, false);
            LE(empty.gameObject, -1f, 70f);
            return;
        }

        // 아래: 복제 · 삭제
        RectTransform row = HRow(listContent, 50f);
        Btn(row, "복제", -1f, Duplicate);
        bool armed = deleteArmed != null && deleteArmed == SelectedId;
        Button del = Btn(row, armed ? "한 번 더 누르면 지움" : "삭제", -1f, DeleteSelected);
        if (armed) UITheme.StylePanel((Image)del.targetGraphic, UITheme.Danger, UITheme.Bad);
    }

    private static string Safe(string s) { return string.IsNullOrWhiteSpace(s) ? "(이름 없음)" : s; }

    private void CreateNew()
    {
        switch (tab)
        {
            case Tab.Cards:
            {
                CustomCard c = new CustomCard { id = CustomContent.NewId() };
                c.dice.Add(new CustomDie { type = DiceType.Attack, detail = DiceDetail.Slash, min = 3, max = 6 });
                Lib.cards.Add(c);
                selCard = c.id;
                break;
            }
            case Tab.Enemies:
            {
                CustomEnemy e = new CustomEnemy { id = CustomContent.NewId() };
                // 처음 덱: 게임의 첫 적이 쓰는 태엽판 (빈 덱이면 아무것도 하지 않으니)
                EnemyData first = CustomContent.BuiltinEnemies.Find(x => x.deck != null && x.deck.Count > 0);
                if (first != null) foreach (CardData c in first.deck) if (c != null) e.deck.Add(CustomContent.Ref(c));
                Lib.enemies.Add(e);
                selEnemy = e.id;
                selPart = 0;
                break;
            }
            case Tab.Stages:
            {
                CustomStage s = new CustomStage { id = CustomContent.NewId() };
                if (Lib.enemies.Count > 0) s.enemies.Add(new CustomSpawn { enemy = CustomContent.Ref(Lib.enemies[Lib.enemies.Count - 1]) });
                else if (CustomContent.BuiltinEnemies.Count > 0) s.enemies.Add(new CustomSpawn { enemy = CustomContent.Ref(CustomContent.BuiltinEnemies[0]) });
                Lib.stages.Add(s);
                selStage = s.id;
                break;
            }
            case Tab.Decks:
            {
                // 처음 덱: 첫 캐릭터의 시작 덱 (빈 덱으로는 싸울 수 없으니)
                CharacterData ch = CharacterData.Default;
                CustomDeck d = new CustomDeck { id = CustomContent.NewId(), character = ch != null ? ch.characterName : "" };
                FillStarter(d);
                Lib.decks.Add(d);
                selDeck = d.id;
                break;
            }
        }
        Changed();
        BuildList(); BuildForm(); BuildPreview();
        Status("새로 만들었습니다");
    }

    private void Duplicate()
    {
        switch (tab)
        {
            case Tab.Cards:
            {
                CustomCard src = Card; if (src == null) return;
                CustomCard c = JsonUtility.FromJson<CustomCard>(JsonUtility.ToJson(src));
                c.id = CustomContent.NewId(); c.name = src.name + " (복제)";
                Lib.cards.Insert(Lib.cards.IndexOf(src) + 1, c); selCard = c.id;
                break;
            }
            case Tab.Enemies:
            {
                CustomEnemy src = Enemy; if (src == null) return;
                CustomEnemy e = JsonUtility.FromJson<CustomEnemy>(JsonUtility.ToJson(src));
                e.id = CustomContent.NewId(); e.name = src.name + " (복제)";
                Lib.enemies.Insert(Lib.enemies.IndexOf(src) + 1, e); selEnemy = e.id;
                break;
            }
            case Tab.Stages:
            {
                CustomStage src = StageSel; if (src == null) return;
                CustomStage s = JsonUtility.FromJson<CustomStage>(JsonUtility.ToJson(src));
                s.id = CustomContent.NewId(); s.name = src.name + " (복제)";
                Lib.stages.Insert(Lib.stages.IndexOf(src) + 1, s); selStage = s.id;
                break;
            }
            case Tab.Decks:
            {
                CustomDeck src = DeckSel; if (src == null) return;
                CustomDeck d = JsonUtility.FromJson<CustomDeck>(JsonUtility.ToJson(src));
                d.id = CustomContent.NewId(); d.name = src.name + " (복제)";
                Lib.decks.Insert(Lib.decks.IndexOf(src) + 1, d); selDeck = d.id;
                break;
            }
        }
        Changed();
        BuildList(); BuildForm(); BuildPreview();
    }

    private void DeleteSelected()
    {
        string id = SelectedId;
        if (id == null) return;
        if (deleteArmed != id) { deleteArmed = id; deleteArmedAt = Time.unscaledTime; BuildList(); return; }
        deleteArmed = null;
        switch (tab)
        {
            case Tab.Cards: Lib.cards.RemoveAll(c => c.id == id); break;
            case Tab.Enemies: Lib.enemies.RemoveAll(c => c.id == id); break;
            case Tab.Stages: Lib.stages.RemoveAll(c => c.id == id); break;
            case Tab.Decks: Lib.decks.RemoveAll(c => c.id == id); break;
        }
        EnsureSelection();
        Changed();
        BuildList(); BuildForm(); BuildPreview();
        Status("지웠습니다");
    }

    // ─────────────────────────── 고치는 칸 ───────────────────────────

    /// <summary>구조가 바뀌었을 때 (칸 추가 · 종류 바꾸기 …): 스크롤 위치를 지키며 다시 짓는다</summary>
    private void Rebuild()
    {
        float y = formContent.anchoredPosition.y;
        BuildForm();
        LayoutRebuilder.ForceRebuildLayoutImmediate(formContent);
        formContent.anchoredPosition = new Vector2(0f, y);
        Changed();
        BuildList();
    }

    private void BuildForm()
    {
        Clear(formContent);
        cur = formContent;
        blockParents.Clear();
        switch (tab)
        {
            case Tab.Cards: if (Card != null) CardForm(Card); else Note("왼쪽 위의 [+ 새 태엽판 만들기]로 시작하세요."); break;
            case Tab.Enemies: if (Enemy != null) EnemyForm(Enemy); else Note("왼쪽 위의 [+ 새 적 만들기]로 시작하세요."); break;
            case Tab.Stages: if (StageSel != null) StageForm(StageSel); else Note("왼쪽 위의 [+ 새 무대 만들기]로 시작하세요. 무대에는 직접 만든 적과 게임의 적을 함께 세울 수 있습니다."); break;
            case Tab.Decks: if (DeckSel != null) DeckForm(DeckSel); else Note("왼쪽 위의 [+ 새 덱 만들기]로 시작하세요. 만든 덱은 [멀티 모드] → 대전 대기실에서 골라 들고 갑니다."); break;
        }
    }

    // ── 대전 덱 ──

    private static CharacterData DeckCharacter(CustomDeck d)
    {
        CharacterData ch = string.IsNullOrEmpty(d.character) ? null : CharacterData.All.Find(c => c != null && c.characterName == d.character);
        return ch != null ? ch : CharacterData.Default;
    }

    /// <summary>덱을 그 캐릭터의 시작 덱으로 채운다</summary>
    private static void FillStarter(CustomDeck d)
    {
        d.cards.Clear();
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        foreach (DeckEntry e in gm.StartingDeckOf(DeckCharacter(d)))
            if (e != null && e.data != null && CustomContent.FindBuiltinCard(CustomContent.Ref(e.data)) != null) d.cards.Add(CustomContent.Ref(e.data));
    }

    private void DeckForm(CustomDeck d)
    {
        Section("기본");
        Field(Row("이름"), d.name, -1f, v => { d.name = v; Changed(); BuildList(); }, "덱 이름");
        List<CharacterData> chars = CharacterData.All.FindAll(c => c != null);
        string[] names = chars.ConvertAll(c => c.characterName).ToArray();
        int at = Mathf.Max(0, chars.IndexOf(DeckCharacter(d)));
        Cycle(Row("캐릭터"), names, at, i => { d.character = names[i]; BuildList(); });
        Note("캐릭터의 체력, 내성, 고유 규칙(물, 탄창, 저주)을 씁니다. 대전에서는 두 사람의 체력이 같습니다.");

        Section($"태엽판 ({d.cards.Count}/{DuelDeck.MaxCards}장)");
        if (d.cards.Count > 1)
        {
            RectTransform sortRow = Row("정렬");
            string[] sorts = ContentSearch.Sorts(SearchKind.Cards);
            for (int i = 0; i < sorts.Length; i++)
            {
                int k = i;
                Btn(sortRow, sorts[i], 120f, () => { ContentSearch.SortCardRefs(d.cards, k); Rebuild(); });
            }
        }
        CardRefList(d.cards, DuelDeck.MaxCards);
        if (d.cards.Count == 0) Note("<color=" + UITheme.HexBad + ">덱이 비어 있으면 캐릭터의 시작 덱으로 싸웁니다.</color>");
        else if (d.cards.Count > DuelDeck.MaxCards) Note("<color=" + UITheme.HexBad + $">{DuelDeck.MaxCards}장까지만 들고 갑니다 (넘는 것은 뺍니다).</color>");
        else if (d.cards.Count < 8) Note("<color=" + UITheme.HexTension + ">8장보다 적으면 금방 손패가 마릅니다.</color>");
        Btn(Row(null), "캐릭터의 시작 덱으로 다시 채우기", 340f, () => { FillStarter(d); Rebuild(); });
    }

    // ── 태엽판 ──

    private void CardForm(CustomCard c)
    {
        Section("기본");
        Field(Row("이름"), c.name, -1f, v => { c.name = v; Changed(); BuildList(); }, "태엽판 이름");
        Cycle(Row("등급"), RarityLabels, (int)c.rarity, i => c.rarity = (CardRarity)i);
        IntField(Row("기력"), c.cost, 0, 9, v => c.cost = v);
        IntField(Row("필요 장력"), c.requireTension, 0, 3, v => c.requireTension = v);
        Note("장력이 이 단계 이상 쌓여야 낼 수 있습니다 (0 = 언제나).");
        RectTransform kw = Row("키워드");
        Toggle(kw, c.exhaust, "소멸", v => c.exhaust = v);
        Toggle(kw, c.innate, "선천", v => c.innate = v);
        Toggle(kw, c.instant, "즉발", v => { c.instant = v; Rebuild(); });
        Note("소멸: 한 번 쓰면 이번 전투에서 사라짐, 선천: 첫 손패에 반드시, 즉발: 시계판에 놓지 않고 누르는 즉시 효과");
        Field(Row("설명", 84f), c.description, -1f, v => { c.description = v; Changed(); }, "태엽판에 적을 설명 (생략 가능)", true);

        if (c.instant)
        {
            Section("즉발 효과");
            Note("손패에서 누르는 순간 모두 발동합니다 (대상 = 고른 적).");
            EffectList(c.instantEffects, false);
            return;
        }

        Section("칸 (주사위)");
        Note("칸마다 시계판의 한 시각에 놓여 굴립니다. 공격 칸(절단, 천공, 충격)과 수비 칸(방어, 회피)이 맞물려 눈이 큰 쪽이 이깁니다.");
        for (int i = 0; i < c.dice.Count; i++)
        {
            int k = i;
            CustomDie d = c.dice[i];
            RectTransform block = Block();
            RectTransform head = Row($"칸 {i + 1}");
            Cycle(head, new[] { "공격", "수비" }, (int)d.type, v =>
            {
                d.type = (DiceType)v;
                d.detail = d.type == DiceType.Attack ? DiceDetail.Slash : DiceDetail.Guard;
                Rebuild();
            }, 110f, true);
            DiceDetail[] details = d.type == DiceType.Attack ? new[] { DiceDetail.Slash, DiceDetail.Thrust, DiceDetail.Blunt } : new[] { DiceDetail.Guard, DiceDetail.Evade };
            string[] detailNames = Array.ConvertAll(details, x => DiceInfo.Name(x));
            Cycle(head, detailNames, Mathf.Max(0, Array.IndexOf(details, d.detail)), v => d.detail = details[v], 110f);
            Spacer(head);
            Btn(head, "▲", 40f, () => { Move(c.dice, k, -1); Rebuild(); });
            Btn(head, "▼", 40f, () => { Move(c.dice, k, 1); Rebuild(); });
            Btn(head, "×", 40f, () => { c.dice.RemoveAt(k); Rebuild(); });

            RectTransform eyes = Row("눈");
            IntField(eyes, d.min, 0, 99, v => d.min = v);
            Label(eyes, "~", 30f);
            IntField(eyes, d.max, 0, 99, v => d.max = v);
            EffectList(d.effects, true);
            EndBlock(block);
        }
        if (c.dice.Count < 6)
            Btn(Row(null), "+ 칸 추가", 220f, () =>
            {
                CustomDie last = c.dice.Count > 0 ? c.dice[c.dice.Count - 1] : null;
                c.dice.Add(new CustomDie { type = last != null ? last.type : DiceType.Attack, detail = last != null ? last.detail : DiceDetail.Slash, min = 2, max = 5 });
                Rebuild();
            });
        if (c.dice.Count == 0) Note("<color=" + UITheme.HexBad + ">칸이 하나도 없으면 시계판에 놓아도 아무 일도 일어나지 않습니다.</color>");
    }

    private static readonly string[] TriggerLabels = { "적중시", "맞물림 승리시", "맞물림 패배시", "사용시" };

    /// <summary>효과 목록: 발동 시점 · 효과(목록에서 고르기) · 수치 · 다음 턴</summary>
    private void EffectList(List<DiceEffect> effects, bool showTrigger)
    {
        for (int i = 0; i < effects.Count; i++)
        {
            int k = i;
            DiceEffect fx = effects[i];
            RectTransform r = Row(showTrigger ? "효과" : $"효과 {i + 1}");
            if (showTrigger && AlwaysOnUse(fx.effect)) fx.trigger = DiceTrigger.OnUse;   // 올인 · 물살은 발동 시점을 고를 수 없다
            if (showTrigger && !DiceEffect.IsRollTime(fx.effect) && !AlwaysOnUse(fx.effect))
                Cycle(r, TriggerLabels, (int)fx.trigger, v => fx.trigger = (DiceTrigger)v, 120f);
            Btn(r, EffectLabel(fx.effect), 190f, () => PickEffect(!showTrigger, t => { fx.effect = t; Rebuild(); }));
            IntField(r, fx.amount, 0, 30, v => fx.amount = v, 1, 50f);
            if (DiceEffect.IsStatus(fx.effect)) Toggle(r, fx.nextTurn, "다음 라운드", v => fx.nextTurn = v);
            Spacer(r);
            Btn(r, "×", 40f, () => { effects.RemoveAt(k); Rebuild(); });
        }
        Btn(Row(null), "+ 효과", 160f, () => PickEffect(!showTrigger, t =>
        {
            effects.Add(new DiceEffect { trigger = showTrigger ? DiceTrigger.OnHit : DiceTrigger.OnUse, effect = t, amount = 1 });
            Rebuild();
        }));
    }

    private static string EffectLabel(DiceEffectType t)
    {
        string s = new DiceEffect { trigger = DiceTrigger.OnUse, effect = t, amount = 1 }.Describe();
        if (s.StartsWith("[사용시] ")) s = s.Substring(6);
        return s.Replace(" 1", " n").Replace("+1", "+n").Replace("x1", "xn");
    }

    private static bool AlwaysOnUse(DiceEffectType t) { return t == DiceEffectType.AllIn || t == DiceEffectType.Torrent; }

    /// <summary>즉발 태엽판에서는 아무 일도 안 하는 효과: 주사위를 굴릴 때 · 칸이 있어야 되는 것, 시계가 시작하면 지워지는 것</summary>
    private static bool DeadOnInstant(DiceEffectType t)
    {
        return DiceEffect.IsRollTime(t) || AlwaysOnUse(t) || t == DiceEffectType.Overwind
            || t == DiceEffectType.PowerNextDie || t == DiceEffectType.DestroyNextDie;
    }

    private void PickEffect(bool instant, Action<DiceEffectType> onPick)
    {
        List<PickItem> items = new List<PickItem>();
        foreach (DiceEffectType t in Enum.GetValues(typeof(DiceEffectType)))
        {
            DiceEffectType tt = t;
            if (instant && DeadOnInstant(t)) continue;
            string when = DiceEffect.IsRollTime(t) ? "굴릴 때의 상황으로 위력이 바뀐다" : DiceEffect.IsStatus(t) ? "상태 (다음 라운드에 걸 수 있음)" : "";
            items.Add(new PickItem { label = EffectLabel(t), sub = when, pick = () => onPick(tt) });
        }
        OpenPicker("효과 고르기", items);
    }

    // ── 적 ──

    private static readonly string[] ResistLabels = { "보통 ×1", "허점 ×1.5", "급소 ×2" };

    private void EnemyForm(CustomEnemy e)
    {
        Section("기본");
        Field(Row("이름"), e.name, -1f, v => { e.name = v; Changed(); BuildList(); }, "적 이름");
        Field(Row("별명"), e.nicknames, -1f, v => { e.nicknames = v; Changed(); }, "쉼표로 나눠 여러 개 (생략 가능)");
        IntField(Row("체력"), e.maxHp, 1, 999, v => e.maxHp = v, 5);
        IntField(Row("라운드당 행동"), e.actions, 1, 4, v => e.actions = v);
        Note("한 라운드(시계판 한 바퀴)에 놓는 태엽판 수. 보스는 2 이상.");

        Section("유형 · 특성");
        Cycle(Row("행동 유형"), BehaviorLabels, (int)e.behavior, v => { e.behavior = (EnemyBehavior)v; Rebuild(); }, 200f, true);
        Note(EnemyTypeInfo.Describe(e.behavior).Length > 0 ? EnemyTypeInfo.Describe(e.behavior) : "아무 시각에나 태엽판을 놓는다");
        RectTransform tr = Row("특성");
        Cycle(tr, TraitLabels, (int)e.trait, v => { e.trait = (EnemyTrait)v; Rebuild(); }, 160f, true);
        if (e.trait != EnemyTrait.None) IntField(tr, e.traitAmount, 0, 30, v => { e.traitAmount = v; Rebuild(); });
        if (e.trait != EnemyTrait.None) Note(EnemyTypeInfo.Describe(e.trait, e.traitAmount));
        for (int i = 0; i < e.extraTraits.Count; i++)
        {
            int k = i;
            EnemyTraitEntry x = e.extraTraits[i];
            RectTransform r = Row("추가 특성");
            Cycle(r, TraitLabels, (int)x.trait, v => { x.trait = (EnemyTrait)v; Rebuild(); }, 160f, true);
            IntField(r, x.amount, 0, 30, v => { x.amount = v; Rebuild(); });
            Spacer(r);
            Btn(r, "×", 40f, () => { e.extraTraits.RemoveAt(k); Rebuild(); });
            if (x.trait != EnemyTrait.None) Note(EnemyTypeInfo.Describe(x.trait, x.amount));
        }
        Btn(Row(null), "+ 추가 특성", 200f, () => { e.extraTraits.Add(new EnemyTraitEntry { trait = EnemyTrait.Shell, amount = 1 }); Rebuild(); });

        Section("내성 (맞을 때 피해 배율)");
        RectTransform res = Row("절단, 천공, 충격");
        Cycle(res, ResistLabels, (int)e.resistance.slash, v => e.resistance.slash = (Resistance)v, 108f);
        Cycle(res, ResistLabels, (int)e.resistance.thrust, v => e.resistance.thrust = (Resistance)v, 108f);
        Cycle(res, ResistLabels, (int)e.resistance.blunt, v => e.resistance.blunt = (Resistance)v, 108f);

        Section("덱 (이 적이 쓰는 태엽판)");
        CardRefList(e.deck);
        if (e.deck.Count == 0) Note("<color=" + UITheme.HexBad + ">덱이 비어 있으면 적이 아무것도 하지 않습니다.</color>");

        Section("외형");
        bool is3D = e.look == CustomLook.Model3D || e.look == CustomLook.Parts3D;
        RectTransform lr = Row("2D / 3D");
        Cycle(lr, new[] { "2D", "3D" }, is3D ? 1 : 0, v =>
        {
            e.look = v == 1 ? (CustomContent.BuiltinModels.Count > 0 && e.parts.Count == 0 ? CustomLook.Model3D : CustomLook.Parts3D) : CustomLook.Auto2D;
            if (e.look == CustomLook.Model3D && string.IsNullOrEmpty(e.model) && CustomContent.BuiltinModels.Count > 0) e.model = CustomContent.BuiltinModels[0].key;
            Rebuild();
        }, 80f, true);
        string[] methods = is3D ? new[] { "기존 모델", "부품 조립" } : new[] { "자동 그림", "내 그림 (PNG)" };
        int method = e.look == CustomLook.Png2D || e.look == CustomLook.Parts3D ? 1 : 0;
        Cycle(lr, methods, method, v =>
        {
            e.look = is3D ? (v == 1 ? CustomLook.Parts3D : CustomLook.Model3D) : (v == 1 ? CustomLook.Png2D : CustomLook.Auto2D);
            if (e.look == CustomLook.Model3D && string.IsNullOrEmpty(e.model) && CustomContent.BuiltinModels.Count > 0) e.model = CustomContent.BuiltinModels[0].key;
            Rebuild();
        }, 170f, true);

        switch (e.look)
        {
            case CustomLook.Auto2D:
                Cycle(Row("생김새"), Array.ConvertAll(CustomContent.Archetypes, CustomContent.ArchetypeLabel),
                      Mathf.Max(0, Array.IndexOf(CustomContent.Archetypes, e.archetype ?? "")), v => e.archetype = CustomContent.Archetypes[v], 220f);
                Swatches(Row("색", 50f), e.tint, col => e.tint = col);
                FloatField(Row("키"), e.spriteHeight, 1f, 4f, 0.1f, v => e.spriteHeight = v);
                Note("게임의 그림 솜씨로 자동으로 그립니다. 동작마다 자세 그림도 함께 그립니다.");
                break;
            case CustomLook.Png2D:
            {
                List<string> files = CustomContent.PngFiles();
                RectTransform fr = Row("그림 파일");
                if (files.Count > 0)
                {
                    int idx = Mathf.Max(0, files.IndexOf(e.png));
                    if (files.IndexOf(e.png) < 0) e.png = files[0];
                    Cycle(fr, files.ToArray(), idx, v => e.png = files[v], 260f);
                }
                else Label(fr, "그림 폴더가 비어 있습니다", 260f);
                RectTransform fo = Row(null);
                Btn(fo, "그림 폴더 열기", 200f, () => Application.OpenURL("file:///" + CustomContent.ImageFolder.Replace('\\', '/')));
                Btn(fo, "새로 고침", 140f, Rebuild);
                FloatField(Row("키"), e.spriteHeight, 1f, 4f, 0.1f, v => e.spriteHeight = v);
                Note("왼쪽(플레이어 쪽)을 보는 그림을 PNG로 그림 폴더에 넣고 [새로 고침]. 투명 배경, 발이 그림 아래 끝에 닿게. 그림이 없으면 자동 그림으로 나옵니다.");
                break;
            }
            case CustomLook.Model3D:
            {
                List<CustomContent.BuiltinModel> models = CustomContent.BuiltinModels;
                if (models.Count == 0) { Note("게임에 3D 모델이 없습니다."); break; }
                int idx = Mathf.Max(0, models.FindIndex(m => m.key == e.model));
                Cycle(Row("모델"), models.ConvertAll(m => m.label).ToArray(), idx, v => e.model = models[v].key, 220f);
                FloatField(Row("크기"), e.modelScale, 0.5f, 2f, 0.05f, v => e.modelScale = v);
                Note("모델의 생김새와 동작(베기, 찌르기, 쓰러짐 …)은 그대로, 체력, 덱, 특성은 여기서 정한 대로.");
                break;
            }
            case CustomLook.Parts3D:
                PartsForm(e);
                break;
        }

        Section("대사 (머리 위 말풍선, '/'로 여러 줄)");
        Field(Row("평소"), e.barks, -1f, v => { e.barks = v; Changed(); }, "예: 째깍… / 늦었어");
        Field(Row("공격할 때"), e.attackBarks, -1f, v => { e.attackBarks = v; Changed(); }, "비우면 기본 대사");
        Field(Row("맞았을 때"), e.hurtBarks, -1f, v => { e.hurtBarks = v; Changed(); }, "");
        Field(Row("쓰러질 때"), e.deathBarks, -1f, v => { e.deathBarks = v; Changed(); }, "");
    }

    private static readonly string[] ShapeLabels = { "상자", "공", "원기둥", "캡슐" };
    private static readonly string[] GroupLabels = { "몸통", "머리", "앞팔 (무기 팔)", "뒷팔", "무기 (앞팔에 쥠)" };
    private static readonly string[] FinishLabels = { "무광", "광택", "금속", "빛남" };

    private void PartsForm(CustomEnemy e)
    {
        FloatField(Row("전체 크기"), e.partsScale, 0.5f, 2f, 0.05f, v => e.partsScale = v);
        Note("좌표: X = 앞(-, 플레이어 쪽) / 뒤(+), Y = 높이 (바닥 0), Z = 카메라 쪽(-) / 안쪽(+). 크기는 실제 크기.\n" +
             "동작: 몸통이 숙이고, 앞팔이 휘두르고(무기도 함께), 머리가 끄덕입니다. 미리보기 아래 버튼으로 확인하세요.");

        if (e.parts.Count == 0)
        {
            Swatches(Row("기본 색", 50f), e.tint, col => e.tint = col);
            RectTransform tr = Row("템플릿으로 시작");
            for (int i = 0; i < PartsModel.TemplateNames.Length; i++)
            {
                int k = i;
                Btn(tr, PartsModel.TemplateNames[i], 170f, () => { e.parts = PartsModel.Template(k, e.tint); selPart = 0; Rebuild(); });
            }
        }

        for (int i = 0; i < e.parts.Count; i++)
        {
            int k = i;
            CustomPart p = e.parts[i];
            if (i != selPart)
            {
                RectTransform r = Row(null, 40f);
                Button b = Btn(r, $"부품 {i + 1}   {ShapeLabels[(int)p.shape]}   {GroupLabels[(int)p.group]}   {FinishLabels[(int)p.finish]}", -1f, () => { selPart = k; Rebuild(); });
                Text t = b.GetComponentInChildren<Text>();
                t.alignment = TextAnchor.MiddleLeft; t.fontSize = 18; t.fontStyle = FontStyle.Normal;
                t.rectTransform.offsetMin = new Vector2(52f, 0f);
                Image chip = UIBuilder.Panel("Chip", b.transform, p.color, false);
                chip.raycastTarget = false;
                UIBuilder.Place(chip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(28f, 24f));
                continue;
            }

            RectTransform block = Block();
            RectTransform head = Row($"부품 {i + 1} (고르는 중)");
            Btn(head, "▲", 40f, () => { Move(e.parts, k, -1); selPart = Mathf.Max(0, k - 1); Rebuild(); });
            Btn(head, "▼", 40f, () => { Move(e.parts, k, 1); selPart = Mathf.Min(e.parts.Count - 1, k + 1); Rebuild(); });
            Btn(head, "복제", 70f, () => { CustomPart c = p.Clone(); c.pos += new Vector3(0f, 0f, 0.1f); e.parts.Insert(k + 1, c); selPart = k + 1; Rebuild(); });
            Btn(head, "×", 40f, () => { e.parts.RemoveAt(k); selPart = Mathf.Clamp(k - 1, 0, Mathf.Max(0, e.parts.Count - 1)); Rebuild(); });

            RectTransform kind = Row("모양 · 붙는 곳");
            Cycle(kind, ShapeLabels, (int)p.shape, v => { p.shape = (PartShape)v; Rebuild(); }, 90f, true);
            Cycle(kind, GroupLabels, (int)p.group, v => { p.group = (PartGroup)v; Rebuild(); }, 190f, true);
            Cycle(Row("재질"), FinishLabels, (int)p.finish, v => p.finish = (PartFinish)v, 100f);
            Swatches(Row("색", 50f), p.color, col => { p.color = col; Rebuild(); });
            Vec3(Row("위치 X Y Z"), p.pos, -3f, 4f, 0.05f, v => p.pos = v);
            Vec3(Row("회전 X Y Z"), p.rot, -180f, 180f, 15f, v => p.rot = v);
            Vec3(Row("크기 X Y Z"), p.scale, 0.02f, 3f, 0.05f, v => p.scale = v);
            EndBlock(block);
        }

        if (e.parts.Count > 0)
        {
            RectTransform add = Row("부품 추가");
            for (int s = 0; s < ShapeLabels.Length; s++)
            {
                PartShape shape = (PartShape)s;
                Btn(add, "+ " + ShapeLabels[s], 100f, () =>
                {
                    e.parts.Add(new CustomPart { shape = shape, color = e.tint, pos = new Vector3(0f, 1f, -0.3f), scale = new Vector3(0.3f, 0.3f, 0.3f) });
                    selPart = e.parts.Count - 1;
                    Rebuild();
                });
            }
            RectTransform clear = Row(null);
            bool armed = deleteArmed == "parts:" + e.id;
            Button b = Btn(clear, armed ? "한 번 더 누르면 모두 지움" : "부품 모두 지우기", 280f, () =>
            {
                if (deleteArmed != "parts:" + e.id) { deleteArmed = "parts:" + e.id; deleteArmedAt = Time.unscaledTime; Rebuild(); return; }
                deleteArmed = null; e.parts.Clear(); selPart = 0; Rebuild();
            });
            if (armed) UITheme.StylePanel((Image)b.targetGraphic, UITheme.Danger, UITheme.Bad);
        }
    }

    // ── 무대 ──

    private static readonly string[] BackdropLabels = { "뒷골목", "태엽 장치 (큰 시계)", "물에 잠긴 거리", "하수도", "시계공의 공방", "지붕 위", "주조소", "멈춘 기차역", "태엽 정원", "밤 장터" };

    private void StageForm(CustomStage s)
    {
        Section("기본");
        Field(Row("이름"), s.name, -1f, v => { s.name = v; Changed(); BuildList(); }, "무대 이름");
        Cycle(Row("배경"), BackdropLabels, (int)s.backdrop, v => s.backdrop = (BackdropType)v, 240f);
        Cycle(Row("배경 변형"), new[] { "무작위", "1", "2", "3" }, s.variant + 1, v => s.variant = v - 1, 120f);

        Section("적 배치 (최대 5)");
        Note("X = 좌우 (플레이어는 -3.5에 섭니다, 적은 1.5 ~ 6.5) · Z = 깊이 (-1.5 앞 ~ 2.5 뒤). 오른쪽 미리보기에서 자리를 확인하세요.");
        for (int i = 0; i < s.enemies.Count; i++)
        {
            int k = i;
            CustomSpawn sp = s.enemies[i];
            RectTransform r = Row($"{i + 1}번");
            Btn(r, CustomContent.EnemyName(sp.enemy), 230f, () => PickEnemy(refStr => { sp.enemy = refStr; Rebuild(); }));
            Label(r, "X", 22f);
            FloatField(r, sp.x, 1f, 7f, 0.1f, v => sp.x = v, 56f);
            Label(r, "Z", 22f);
            FloatField(r, sp.z, -1.5f, 2.5f, 0.1f, v => sp.z = v, 56f);
            Spacer(r);
            Btn(r, "×", 40f, () => { s.enemies.RemoveAt(k); Rebuild(); });
        }
        if (s.enemies.Count < 5)
            Btn(Row(null), "+ 적 세우기", 200f, () => PickEnemy(refStr =>
            {
                float[] xs = { 3.6f, 2.2f, 5.0f, 2.9f, 4.4f };
                float[] zs = { 0.2f, -0.9f, 1.2f, 1.6f, -1.2f };
                int n = s.enemies.Count;
                s.enemies.Add(new CustomSpawn { enemy = refStr, x = xs[n % xs.Length], z = zs[n % zs.Length] });
                Rebuild();
            }));

        Section("플레이어 덱");
        Toggle(Row("덱"), s.customDeck, "직접 고르기", v => { s.customDeck = v; Rebuild(); });
        if (!s.customDeck) Note("끄면 시작 덱으로 싸웁니다.");
        else
        {
            CardRefList(s.deck);
            if (s.deck.Count == 0) Note("<color=" + UITheme.HexBad + ">덱이 비어 있으면 시작 덱으로 싸웁니다.</color>");
        }
    }

    /// <summary>태엽판 참조 목록 (덱): 이름 · 요약 · 빼기, [+ 태엽판 넣기]. max = 들고 갈 수 있는 장수 (0 = 없음)</summary>
    private void CardRefList(List<string> refs, int max = 0)
    {
        for (int i = 0; i < refs.Count; i++)
        {
            int k = i;
            RectTransform r = Row(null, 38f);
            CardData built = CustomContent.FindBuiltinCard(refs[i]);
            CustomCard custom = CustomContent.FindCard(refs[i]);
            string sub = built != null ? $"기력 {built.cost} · {DiceInfo.Summary(built)}" : custom != null ? $"기력 {custom.cost} · 직접 만든 것" : "";
            Text t = Label(r, $"{CustomContent.CardName(refs[i])}  <size=18><color={UITheme.HexDim}>{sub}</color></size>", -1f);
            t.supportRichText = true;
            Btn(r, "×", 40f, () => { refs.RemoveAt(k); Rebuild(); });
        }
        Btn(Row(null), "+ 태엽판 넣기", 200f, () => PickCards(refs, max));
    }

    // ─────────────────────────── 고르기 창 ───────────────────────────

    private class PickItem
    {
        public string label, sub;
        public Action pick;
        public SearchEntry search;    // 있으면 키워드로 거르고 정렬할 수 있다
        public Func<int> count;       // 있으면 누를 때마다 하나씩 들어가고 창은 열린 채로 둔다 (넣은 장수)
    }

    // 고르기 창을 닫았다 열어도 찾던 조건은 그대로 (덱을 짜는 동안 되풀이해 쓰니까)
    private readonly SearchQuery cardQuery = new SearchQuery(), enemyQuery = new SearchQuery();

    /// <summary>덱에 태엽판 넣기: 누를 때마다 한 장씩, 창은 [닫기]까지 열려 있다</summary>
    private void PickCards(List<string> refs, int max)
    {
        List<PickItem> items = new List<PickItem>();
        void Add(string r, string label, string sub, SearchEntry s)
        {
            string effects = s.Labels(ContentSearch.Effect);
            items.Add(new PickItem
            {
                label = label,
                sub = effects.Length > 0 ? $"{sub}   {effects}" : sub,
                search = s,
                count = () => refs.FindAll(x => x == r).Count,
                pick = () => { refs.Add(r); Rebuild(); },
            });
        }
        foreach (CustomCard c in Lib.cards) Add(CustomContent.Ref(c), "★ " + Safe(c.name), $"직접 만든 것   기력 {c.cost}", ContentSearch.Of(c));
        foreach (CardData c in CustomContent.BuiltinCards)
            Add(CustomContent.Ref(c), c.cardName, $"{DiceInfo.RarityName(c.rarity)}   기력 {c.cost}   {DiceInfo.Summary(c)}", ContentSearch.Of(c));
        OpenPicker("태엽판 넣기", items, SearchKind.Cards, () => max > 0 ? $"덱 {refs.Count}/{max}장" : $"덱 {refs.Count}장");
    }

    private void PickEnemy(Action<string> onPick)
    {
        List<PickItem> items = new List<PickItem>();
        foreach (CustomEnemy e in Lib.enemies)
        {
            string r = CustomContent.Ref(e);
            items.Add(new PickItem { label = "★ " + Safe(e.name), sub = $"직접 만든 것   체력 {e.maxHp}   {LookLabel(e.look)}", pick = () => onPick(r), search = ContentSearch.Of(e) });
        }
        foreach (EnemyData e in CustomContent.BuiltinEnemies)
        {
            string r = CustomContent.Ref(e);
            SearchEntry s = ContentSearch.Of(e);
            string sub = $"체력 {e.maxHp}   {s.Labels(ContentSearch.Rank)}   {s.Labels(ContentSearch.Behavior)}   <color={UITheme.HexGold}>{s.Labels(ContentSearch.Trait)}</color>";
            items.Add(new PickItem { label = e.enemyName, sub = sub + (e.modelPrefab != null ? "   3D" : ""), pick = () => onPick(r), search = s });
        }
        OpenPicker("적 고르기", items, SearchKind.Enemies);
    }

    /// <summary>고르는 창. kind를 주면 오른쪽에 키워드와 정렬이 붙는다. status = 제목 오른쪽의 글 (덱 장수)</summary>
    private void OpenPicker(string title, List<PickItem> items, SearchKind? kind = null, Func<string> status = null)
    {
        ClosePicker();
        const float ListW = 860f, KeywordW = 720f;
        SearchQuery query = kind == SearchKind.Cards ? cardQuery : kind == SearchKind.Enemies ? enemyQuery : new SearchQuery();
        overlay = UIBuilder.Rect("Picker", transform);
        UIBuilder.Stretch(overlay);
        Image scrim = overlay.gameObject.AddComponent<Image>();
        scrim.color = UITheme.Scrim;
        Button scrimBtn = overlay.gameObject.AddComponent<Button>();
        scrimBtn.transition = Selectable.Transition.None;
        scrimBtn.onClick.AddListener(ClosePicker);

        Image win = UIBuilder.Panel("Window", overlay, UITheme.Window);
        UIBuilder.Place(win.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(kind.HasValue ? ListW + KeywordW : ListW, 900f));
        win.raycastTarget = true;   // 창 안의 빈 곳을 눌러도 닫히지 않게
        win.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        Vector2 topLeft = new Vector2(0f, 1f);
        Text t = UIBuilder.Label("Title", win.transform, title, 28, UITheme.Brass, TextAnchor.MiddleLeft);
        t.fontStyle = FontStyle.Bold;
        UIBuilder.Place(t.rectTransform, topLeft, topLeft, topLeft, new Vector2(24f, -16f), new Vector2(400f, 44f));
        Text state = UIBuilder.Label("Status", win.transform, "", 20, UITheme.TextMuted, TextAnchor.MiddleRight);
        UIBuilder.Place(state.rectTransform, topLeft, topLeft, topLeft, new Vector2(424f, -16f), new Vector2(ListW - 448f, 44f));

        RectTransform listArea = UIBuilder.Rect("ListArea", win.transform);
        UIBuilder.Place(listArea, Vector2.zero, topLeft, topLeft, new Vector2(20f, -128f), new Vector2(ListW - 40f, -212f));
        RectTransform list = MakeScroll(listArea, Vector2.zero, Vector2.zero, 4f, out _);

        // 키워드가 있는 것은 조건에 맞춰 거르고 정렬한다. 없는 것(효과 목록)은 글자로만 거른다
        List<SearchEntry> entries = new List<SearchEntry>();
        foreach (PickItem it in items) if (it.search != null) { it.search.item = it; entries.Add(it.search); }
        List<SearchHit> Hits()
        {
            if (kind.HasValue) return ContentSearch.Find(kind.Value, entries, query);
            string[] words = ContentSearch.Words(query.text);
            return items.FindAll(it => ContentSearch.Contains(it.label + " " + it.sub, words)).ConvertAll(it => new SearchHit { entry = new SearchEntry { item = it } });
        }

        void Fill()
        {
            if (pickerFill != null) StopCoroutine(pickerFill);
            Clear(list);
            list.anchoredPosition = Vector2.zero;
            state.text = status != null ? status() : "";
            pickerFill = StartCoroutine(Rows());
        }

        // 첫 화면은 바로, 긴 목록의 나머지는 몇 줄씩 나눠서 (한 번에 다 만들면 누를 때마다 멈칫한다)
        IEnumerator Rows()
        {
            int shown = 0;
            foreach (SearchHit hit in Hits())
            {
                if (hit.header != null)
                {
                    Text head = UIBuilder.Label("GroupTitle", list, hit.header, 20, UITheme.Brass, TextAnchor.LowerLeft);
                    head.fontStyle = FontStyle.Bold;
                    LE(head.gameObject, -1f, 36f);
                }
                PickItem item = (PickItem)hit.entry.item;
                Text bt = null;
                void Write()
                {
                    int have = item.count != null ? item.count() : 0;
                    bt.text = $"{item.label}{(have > 0 ? $"   <color={UITheme.HexGold}>{have}장 넣음</color>" : "")}\n<size=18><color={UITheme.HexDim}>{item.sub}</color></size>";
                }
                Button b = Btn(list, "", -1f, () =>
                {
                    if (item.count == null) { ClosePicker(); item.pick(); return; }
                    item.pick();
                    Write();
                    state.text = status != null ? status() : "";
                });
                LE(b.gameObject, -1f, 58f);
                UITheme.StylePanel((Image)b.targetGraphic, UITheme.Raised, UITheme.Line);
                bt = b.GetComponentInChildren<Text>();
                bt.alignment = TextAnchor.MiddleLeft; bt.fontSize = 21; bt.fontStyle = FontStyle.Normal; bt.supportRichText = true;
                bt.color = UITheme.TextMain;
                bt.rectTransform.offsetMin = new Vector2(16f, 2f); bt.rectTransform.offsetMax = new Vector2(-12f, -2f);
                Write();
                if (++shown >= 20 && shown % 10 == 0) yield return null;
            }
            if (shown == 0) LE(UIBuilder.Label("None", list, "찾는 것이 없습니다", 20, UITheme.TextDim, TextAnchor.MiddleCenter, false).gameObject, -1f, 60f);
        }

        pickerSearch = SearchBox.Create(win.transform, s => { query.text = s; Fill(); });
        pickerSearch.Set(query.text);
        UIBuilder.Place((RectTransform)pickerSearch.transform, topLeft, topLeft, topLeft, new Vector2(24f, -68f), new Vector2(ListW - 48f, 48f));

        if (kind.HasValue)
        {
            RectTransform side = UIBuilder.Rect("KeywordArea", win.transform);
            UIBuilder.Place(side, Vector2.zero, topLeft, topLeft, new Vector2(ListW + 12f, -68f), new Vector2(KeywordW - 36f, -88f));
            KeywordPanel.Create(side, Fill).Show(kind.Value, query, entries, KeywordW - 36f);
        }

        Button cancel = UIBuilder.Button("Cancel", win.transform, "닫기", UITheme.InkSolid, 22);
        UITheme.StyleButton(cancel, false, 22);
        Vector2 bottomRight = new Vector2(1f, 0f);
        UIBuilder.Place((RectTransform)cancel.transform, bottomRight, bottomRight, bottomRight, new Vector2(-24f, 20f), new Vector2(200f, 48f));
        cancel.onClick.AddListener(ClosePicker);

        Fill();
    }

    private SearchBox pickerSearch;
    private Coroutine pickerFill;

    private void ClosePicker()
    {
        if (overlay == null) return;
        if (pickerFill != null) StopCoroutine(pickerFill);
        Destroy(overlay.gameObject);
        overlay = null;
    }

    // ─────────────────────────── 미리보기 ───────────────────────────

    private readonly EditorPreview preview = new EditorPreview();
    private Image cardArt, spriteView;
    private RawImage modelView;
    private Text previewText;
    private RectTransform mapArea;

    private void BuildPreview()
    {
        Clear(previewRoot);
        preview.Clear();
        cardArt = spriteView = null; modelView = null; previewText = null; mapArea = null;

        Text head = UIBuilder.Label("Head", previewRoot, "미리보기", 24, UITheme.Brass, TextAnchor.MiddleLeft);
        UIBuilder.Place(head.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-40f, 40f));

        switch (tab)
        {
            case Tab.Cards:
                if (Card == null) return;
                cardArt = UIBuilder.Panel("Art", previewRoot, Color.white, false);
                cardArt.preserveAspect = true;
                UIBuilder.Place(cardArt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(560f, 216f));
                previewText = PreviewText(-290f, 110f);
                TestButton("이 태엽판으로 시험 전투 ▶", TestCard, "시작 덱 + 이 태엽판 2장으로 싸웁니다");
                break;

            case Tab.Enemies:
            {
                if (Enemy == null) return;
                Image frame = UIBuilder.Panel("Stage", previewRoot, UITheme.Inset);
                UIBuilder.Place(frame.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(580f, 472f));
                modelView = UIBuilder.Rect("Model", frame.transform).gameObject.AddComponent<RawImage>();
                UIBuilder.Stretch(modelView.rectTransform, 4f);
                modelView.texture = preview.Texture;
                modelView.gameObject.AddComponent<PreviewDrag>().onDrag = dx => preview.yaw -= dx * 0.4f;
                spriteView = UIBuilder.Rect("Sprite", frame.transform).gameObject.AddComponent<Image>();
                UIBuilder.Stretch(spriteView.rectTransform, 24f);
                spriteView.preserveAspect = true;
                spriteView.raycastTarget = false;

                RectTransform anims = UIBuilder.Rect("Anims", previewRoot);
                UIBuilder.Place(anims, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -536f), new Vector2(-40f, 44f));
                HorizontalLayoutGroup h = anims.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = true; h.spacing = 4f;
                string[] names = { "Idle", "Slash", "Thrust", "Blunt", "Guard", "Evade", "Hit", "Down" };
                string[] labels = { "대기", "베기", "찌르기", "내려치기", "막기", "피하기", "맞음", "쓰러짐" };
                for (int i = 0; i < names.Length; i++)
                {
                    string n = names[i];
                    Btn(anims, labels[i], -1f, () => PlayPreview(n), false, 18);
                }
                previewText = PreviewText(-592f, 110f);
                TestButton("이 적과 시험 전투 ▶", TestEnemy, "뒷골목에서 이 적 하나와 싸웁니다");
                break;
            }

            case Tab.Decks:
                if (DeckSel == null) return;
                previewText = PreviewText(-60f, 24f);
                break;

            case Tab.Stages:
            {
                if (StageSel == null) return;
                Image map = UIBuilder.Panel("Map", previewRoot, UITheme.Inset);
                UIBuilder.Place(map.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(580f, 300f));
                mapArea = UIBuilder.Rect("Dots", map.transform);
                UIBuilder.Stretch(mapArea);
                previewText = PreviewText(-372f, 110f);
                TestButton("시험 전투 ▶", TestStage, "끝나면 이 편집기로 돌아옵니다");
                break;
            }
        }
        RefreshPreview();
    }

    private Text PreviewText(float top, float bottom)
    {
        Text t = UIBuilder.Label("Info", previewRoot, "", 19, UITheme.TextMain, TextAnchor.UpperLeft, false);
        t.supportRichText = true;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.lineSpacing = 1.1f;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(24f, bottom); rt.offsetMax = new Vector2(-24f, top);
        return t;
    }

    private void TestButton(string label, Action onClick, string note)
    {
        Button b = UIBuilder.Button("Test", previewRoot, label, UITheme.BrassFill, 26);
        UITheme.StyleButton(b, true, 26);
        UIBuilder.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(560f, 60f));
        b.onClick.AddListener(() => onClick());
    }

    private Texture2D cardTex;
    private Sprite cardSprite;
    private CardData cardTemp;

    private void RefreshPreview()
    {
        if (previewText == null) return;
        switch (tab)
        {
            case Tab.Cards:
            {
                CustomCard c = Card;
                if (c == null) return;
                if (cardTemp != null) Destroy(cardTemp);
                cardTemp = CustomContent.BuildCard(c);
                previewText.text = CardTooltip.BuildText(cardTemp, null);
                if (cardTex != null) Destroy(cardTex);
                if (cardSprite != null) Destroy(cardSprite);
                cardTex = CardPainter.Draw(cardTemp);
                cardSprite = Sprite.Create(cardTex, new Rect(0, 0, cardTex.width, cardTex.height), new Vector2(0.5f, 0.5f));
                cardArt.sprite = cardSprite;
                break;
            }
            case Tab.Enemies:
            {
                CustomEnemy e = Enemy;
                if (e == null) return;
                bool is3D = e.look == CustomLook.Model3D || e.look == CustomLook.Parts3D;
                modelView.enabled = is3D;
                spriteView.enabled = !is3D;
                if (is3D)
                {
                    preview.ShowEnemy(e);
                    preview.SetHighlight(e.look == CustomLook.Parts3D ? selPart : -1);
                }
                else
                {
                    preview.Clear();
                    pose2D = null;
                    spriteView.sprite = EnemySprite(e, null);
                }
                previewText.text = DescribeEnemy(e);
                break;
            }
            case Tab.Stages:
            {
                CustomStage s = StageSel;
                if (s == null) return;
                DrawMap(s);
                previewText.text = DescribeStage(s);
                break;
            }
            case Tab.Decks:
            {
                CustomDeck d = DeckSel;
                if (d == null) return;
                previewText.text = DescribeDeck(d);
                break;
            }
        }
    }

    private string pose2D;

    private Sprite EnemySprite(CustomEnemy e, string pose)
    {
        if (e.look == CustomLook.Png2D)
        {
            Sprite png = CustomContent.LoadPng(e.png);
            if (png != null) return png;
        }
        Illustrator.CharacterArt art = Illustrator.Character(CustomContent.DrawName(e), e.tint);
        Sprite p = pose != null && art.poses != null ? art.poses.Get(pose) : null;
        return p != null ? p : art.idle;
    }

    private void PlayPreview(string anim)
    {
        CustomEnemy e = Enemy;
        if (e == null) return;
        if (e.look == CustomLook.Model3D || e.look == CustomLook.Parts3D) preview.Play(anim);
        else
        {
            pose2D = anim == "Idle" || anim == "Down" ? null : anim;
            spriteView.sprite = EnemySprite(e, pose2D);
            spriteView.rectTransform.localRotation = Quaternion.Euler(0f, 0f, anim == "Down" ? 80f : 0f);
        }
    }

    private static string LookLabel(CustomLook l)
    {
        switch (l)
        {
            case CustomLook.Png2D: return "2D 그림";
            case CustomLook.Model3D: return "3D 모델";
            case CustomLook.Parts3D: return "3D 부품";
            default: return "2D 자동";
        }
    }

    private string DescribeEnemy(CustomEnemy e)
    {
        string s = $"<size=24><b>{Safe(e.name)}</b></size>   <color={UITheme.HexGood}>체력 {e.maxHp}</color>, 라운드당 행동 {e.actions}";
        string b = EnemyTypeInfo.Name(e.behavior);
        s += $"\n<color={UITheme.HexBrass}>행동</color> {(b.Length > 0 ? b : "무작위")} <color={UITheme.HexDim}>  {(EnemyTypeInfo.Describe(e.behavior).Length > 0 ? EnemyTypeInfo.Describe(e.behavior) : "아무 시각에나")}</color>";
        if (e.trait != EnemyTrait.None) s += $"\n<color={UITheme.HexBrass}>특성</color> {EnemyTypeInfo.Name(e.trait)} <color={UITheme.HexDim}>  {EnemyTypeInfo.Describe(e.trait, e.traitAmount)}</color>";
        foreach (EnemyTraitEntry x in e.extraTraits)
            if (x.trait != EnemyTrait.None) s += $"\n<color={UITheme.HexBrass}>특성</color> {EnemyTypeInfo.Name(x.trait)} <color={UITheme.HexDim}>  {EnemyTypeInfo.Describe(x.trait, x.amount)}</color>";
        s += $"\n<color={UITheme.HexBrass}>내성</color> 절단 <color={ResistanceSet.ColorHex(e.resistance.slash)}>{ResistanceSet.Label(e.resistance.slash)}</color>, " +
             $"천공 <color={ResistanceSet.ColorHex(e.resistance.thrust)}>{ResistanceSet.Label(e.resistance.thrust)}</color>, " +
             $"충격 <color={ResistanceSet.ColorHex(e.resistance.blunt)}>{ResistanceSet.Label(e.resistance.blunt)}</color>";
        List<string> deck = e.deck.ConvertAll(CustomContent.CardName);
        s += $"\n<color={UITheme.HexBrass}>덱</color> {(deck.Count > 0 ? string.Join(", ", deck) : $"<color={UITheme.HexBad}>비어 있음</color>")}";
        s += $"\n<color={UITheme.HexBrass}>외형</color> {LookLabel(e.look)}" + (e.look == CustomLook.Parts3D ? $", 부품 {e.parts.Count}개" : "");
        return s;
    }

    private string DescribeDeck(CustomDeck d)
    {
        CharacterData ch = DeckCharacter(d);
        string t = $"<size=24><b>{Safe(d.name)}</b></size>\n<color={UITheme.HexBrass}>캐릭터</color> {(ch != null ? ch.characterName : "?")}   <color={UITheme.HexBrass}>태엽판</color> {d.cards.Count}장";
        int[] curve = new int[5];
        int custom = 0;
        foreach (string r in d.cards)
        {
            CardData b = CustomContent.FindBuiltinCard(r);
            CustomCard c = CustomContent.FindCard(r);
            int cost = b != null ? b.cost : c != null ? c.cost : 0;
            curve[Mathf.Clamp(cost, 0, 4)]++;
            if (c != null) custom++;
        }
        t += $"\n<color={UITheme.HexBrass}>기력</color> 0: {curve[0]}   1: {curve[1]}   2: {curve[2]}   3: {curve[3]}   4+: {curve[4]}";
        if (custom > 0) t += $"\n<color={UITheme.HexBrass}>직접 만든 태엽판</color> {custom}장";
        return t;
    }

    private string DescribeStage(CustomStage s)
    {
        string t = $"<size=24><b>{Safe(s.name)}</b></size>\n<color={UITheme.HexBrass}>배경</color> {BackdropLabels[(int)s.backdrop]}";
        for (int i = 0; i < s.enemies.Count; i++) t += $"\n<color={UITheme.HexEnemy}>[{i + 1}]</color> {CustomContent.EnemyName(s.enemies[i].enemy)}";
        if (s.enemies.Count == 0) t += $"\n<color={UITheme.HexBad}>적이 없습니다. 적을 세워야 싸울 수 있습니다.</color>";
        t += $"\n<color={UITheme.HexBrass}>플레이어 덱</color> {(s.customDeck && s.deck.Count > 0 ? $"직접 고른 {s.deck.Count}장" : "시작 덱")}";
        return t;
    }

    /// <summary>무대 위에서 내려다본 자리표: 플레이어(파랑)와 적(빨강 번호)</summary>
    private void DrawMap(CustomStage s)
    {
        Clear(mapArea);
        const float minX = -5.5f, maxX = 7.5f, minZ = -2f, maxZ = 3f;
        Vector2 size = new Vector2(580f, 300f);
        Vector2 ToMap(float x, float z) { return new Vector2((x - minX) / (maxX - minX) * size.x, (z - minZ) / (maxZ - minZ) * size.y); }

        Text label = UIBuilder.Label("Label", mapArea, "", 18, UITheme.TextDim, TextAnchor.UpperLeft, false);
        UIBuilder.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(400f, 24f));

        void Dot(Vector2 p, Color c, string txt)
        {
            Image d = UIBuilder.Rect("Dot", mapArea).gameObject.AddComponent<Image>();
            d.sprite = ProceduralSprites.Circle();
            d.color = c;
            d.raycastTarget = false;
            UIBuilder.Place(d.rectTransform, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), p, new Vector2(36f, 36f));
            Text t = UIBuilder.Label("T", d.transform, txt, 18, UITheme.TextOnBrass, TextAnchor.MiddleCenter, false);
            t.fontStyle = FontStyle.Bold;
            UIBuilder.Stretch(t.rectTransform);
        }
        Dot(ToMap(-3.5f, 0f), UITheme.Player, "나");
        for (int i = 0; i < s.enemies.Count; i++) Dot(ToMap(s.enemies[i].x, s.enemies[i].z), UITheme.Enemy, (i + 1).ToString());
    }

    // ─────────────────────────── 시험 전투 ───────────────────────────

    private void TestStage()
    {
        CustomStage s = StageSel;
        if (s == null) return;
        Launch(() => CustomContent.BuildStage(s));
    }

    private void TestEnemy()
    {
        CustomEnemy e = Enemy;
        if (e == null) return;
        CustomStage s = new CustomStage { name = "시험 전투: " + Safe(e.name), backdrop = BackdropType.Alley };
        s.enemies.Add(new CustomSpawn { enemy = CustomContent.Ref(e) });
        Launch(() => CustomContent.BuildStage(s));
    }

    private void TestCard()
    {
        CustomCard c = Card;
        if (c == null) return;
        Launch(() =>
        {
            BattleStageData st = ScriptableObject.CreateInstance<BattleStageData>();
            st.hideFlags = HideFlags.DontUnloadUnusedAsset;
            st.name = st.stageName = "태엽판 시험: " + Safe(c.name);
            st.backdrop = BackdropType.Alley;
            EnemyData foe = CustomContent.BuiltinEnemies.Find(x => x.maxHp >= 30 && x.deck != null && x.deck.Count > 0);
            if (foe == null && CustomContent.BuiltinEnemies.Count > 0) foe = CustomContent.BuiltinEnemies[0];
            if (foe != null) st.enemies.Add(new EnemySpawnInfo { enemy = foe, spawnPosition = new Vector3(3.6f, 0f, 0.2f) });
            StoryData story = GameManager.Instance != null ? GameManager.Instance.story : null;
            if (story != null) foreach (CardData d in story.startingDeck) if (d != null) st.deckOverride.Add(d);
            CardData mine = CustomContent.ResolveCard(CustomContent.Ref(c));
            st.deckOverride.Add(mine);
            st.deckOverride.Add(mine);
            return st;
        });
    }

    private void Launch(Func<BattleStageData> build)
    {
        if (GameManager.Instance == null) return;
        CustomContent.Save();
        saveAt = -1f;
        CustomContent.ResetBuilt();
        BattleStageData st = build();
        if (st == null || st.enemies.Count == 0) { Status("<color=" + UITheme.HexBad + ">싸울 적이 없습니다</color>"); return; }
        preview.Clear();
        ReopenOnTitle = true;
        GameManager.Instance.PlayCustomStage(st);
    }

    // ─────────────────────────── 칸 만들기 도우미 ───────────────────────────

    private static readonly string[] RarityLabels = Array.ConvertAll((CardRarity[])Enum.GetValues(typeof(CardRarity)), r => DiceInfo.RarityName(r));
    private static readonly string[] BehaviorLabels = Array.ConvertAll((EnemyBehavior[])Enum.GetValues(typeof(EnemyBehavior)), b => EnemyTypeInfo.Name(b).Length > 0 ? EnemyTypeInfo.Name(b) : "무작위");
    private static readonly string[] TraitLabels = Array.ConvertAll((EnemyTrait[])Enum.GetValues(typeof(EnemyTrait)), t => EnemyTypeInfo.Name(t).Length > 0 ? EnemyTypeInfo.Name(t) : "없음");

    private static readonly Color[] Palette =
    {
        new Color(0.85f, 0.25f, 0.22f), new Color(0.95f, 0.55f, 0.2f), new Color(0.95f, 0.82f, 0.3f), new Color(0.55f, 0.8f, 0.3f),
        new Color(0.2f, 0.62f, 0.4f), new Color(0.3f, 0.75f, 0.85f), new Color(0.3f, 0.45f, 0.9f), new Color(0.58f, 0.38f, 0.85f),
        new Color(0.9f, 0.45f, 0.7f), new Color(0.95f, 0.93f, 0.88f), new Color(0.62f, 0.62f, 0.66f), new Color(0.22f, 0.22f, 0.26f),
        new Color(0.5f, 0.24f, 0.1f), new Color(0.86f, 0.66f, 0.33f), new Color(0.93f, 0.8f, 0.66f), new Color(0.8f, 0.82f, 0.86f),
    };

    private void Section(string title)
    {
        Text t = UIBuilder.Label("Section", cur, title, 24, UITheme.Brass, TextAnchor.LowerLeft);
        t.fontStyle = FontStyle.Bold;
        LE(t.gameObject, -1f, 46f);
    }

    private void Note(string text)
    {
        if (string.IsNullOrEmpty(text) || !text.StartsWith("<color=")) return;   // 회색 도움말은 두지 않는다 — 색 있는 경고만
        Text t = UIBuilder.Label("Note", cur, text, 18, UITheme.TextDim, TextAnchor.UpperLeft, false);
        t.supportRichText = true;
        LayoutElement le = t.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 22f;
    }

    /// <summary>한 줄: 왼쪽 이름표 + 오른쪽 칸들 (가로로)</summary>
    private RectTransform Row(string label, float h = 44f)
    {
        RectTransform row = HRow(cur, h);
        if (label != null)
        {
            Text t = UIBuilder.Label("Label", row, label, 19, UITheme.TextMuted, TextAnchor.MiddleLeft, false);
            LE(t.gameObject, 180f, -1f);
        }
        return row;
    }

    private static RectTransform HRow(RectTransform parent, float h)
    {
        RectTransform row = UIBuilder.Rect("Row", parent);
        LE(row.gameObject, -1f, h);
        HorizontalLayoutGroup hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 8f;
        hl.childControlWidth = true; hl.childControlHeight = true;
        hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
        hl.childAlignment = TextAnchor.MiddleLeft;
        return row;
    }

    /// <summary>한 단 올라온 묶음 (칸 하나 · 부품 하나). EndBlock까지의 줄이 이 안에 들어간다</summary>
    private RectTransform Block()
    {
        Image img = UIBuilder.Panel("Block", cur, UITheme.Raised);
        VerticalLayoutGroup v = img.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(12, 12, 8, 10);
        v.spacing = 4f;
        v.childControlWidth = true; v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        RectTransform prev = cur;
        cur = img.rectTransform;
        blockParents.Push(prev);
        return cur;
    }

    private readonly Stack<RectTransform> blockParents = new Stack<RectTransform>();
    private void EndBlock(RectTransform block) { cur = blockParents.Count > 0 ? blockParents.Pop() : formContent; }

    private static void Spacer(RectTransform row)
    {
        RectTransform s = UIBuilder.Rect("Spacer", row);
        LE(s.gameObject, 0f, -1f, 1f);
    }

    private static Text Label(RectTransform row, string text, float width)
    {
        Text t = UIBuilder.Label("Text", row, text, 19, UITheme.TextMain, width > 0f && width < 40f ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, false);
        LE(t.gameObject, width > 0f ? width : 100f, -1f, width > 0f ? 0f : 1f);
        return t;
    }

    private static LayoutElement LE(GameObject g, float w, float h, float flex = 0f)
    {
        LayoutElement le = g.GetComponent<LayoutElement>();
        if (le == null) le = g.AddComponent<LayoutElement>();
        if (w >= 0f) { le.preferredWidth = w; le.minWidth = w; }
        if (h >= 0f) { le.preferredHeight = h; le.minHeight = h; }
        le.flexibleWidth = flex;
        return le;
    }

    private Button Btn(RectTransform parent, string label, float width, Action onClick, bool primary = false, int size = 19)
    {
        Button b = UIBuilder.Button("Button", parent, label, primary ? UITheme.BrassFill : UITheme.InkSolid, size);
        UITheme.StyleButton(b, primary, size);
        LE(b.gameObject, width > 0f ? width : 40f, -1f, width > 0f ? 0f : 1f);
        b.onClick.AddListener(() => onClick());
        return b;
    }

    private InputField Field(RectTransform row, string value, float width, Action<string> commit, string placeholder = "", bool multiline = false)
    {
        Image bg = UIBuilder.Panel("Field", row, UITheme.Inset);
        LE(bg.gameObject, width > 0f ? width : 120f, -1f, width > 0f ? 0f : 1f);
        Text txt = UIBuilder.Label("Text", bg.transform, "", 19, UITheme.TextMain, multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft, false);
        txt.supportRichText = false;
        txt.raycastTarget = false;
        txt.horizontalOverflow = multiline ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        txt.rectTransform.anchorMin = Vector2.zero; txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = new Vector2(12f, 4f); txt.rectTransform.offsetMax = new Vector2(-12f, -4f);
        Text ph = UIBuilder.Label("Placeholder", bg.transform, placeholder, 18, UITheme.TextDim, txt.alignment, false);
        ph.fontStyle = FontStyle.Italic;
        ph.rectTransform.anchorMin = Vector2.zero; ph.rectTransform.anchorMax = Vector2.one;
        ph.rectTransform.offsetMin = new Vector2(12f, 4f); ph.rectTransform.offsetMax = new Vector2(-12f, -4f);

        InputField f = bg.gameObject.AddComponent<InputField>();
        f.targetGraphic = bg;
        f.textComponent = txt;
        f.placeholder = ph;
        f.lineType = multiline ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
        f.caretColor = UITheme.BrassBright;
        f.selectionColor = UITheme.Alpha(UITheme.Brass, 0.35f);
        f.text = value ?? "";
        f.onEndEdit.AddListener(v => commit(v));
        return f;
    }

    private void IntField(RectTransform row, int value, int min, int max, Action<int> set, int step = 1, float width = 64f)
    {
        InputField f = null;
        int current = value;
        void Apply(int v)
        {
            v = Mathf.Clamp(v, min, max);
            current = v;
            f.SetTextWithoutNotify(v.ToString());
            set(v);
            Changed();
        }
        Btn(row, "−", 36f, () => Apply(current - step));
        f = Field(row, value.ToString(), width, s => Apply(int.TryParse(s, out int v) ? v : current));
        f.contentType = InputField.ContentType.IntegerNumber;
        NumberStyle(f);
        Btn(row, "+", 36f, () => Apply(current + step));
    }

    private void FloatField(RectTransform row, float value, float min, float max, float step, Action<float> set, float width = 64f)
    {
        InputField f = null;
        float current = value;
        void Apply(float v)
        {
            v = Mathf.Clamp(Mathf.Round(v * 1000f) / 1000f, min, max);
            current = v;
            f.SetTextWithoutNotify(v.ToString("0.##", CultureInfo.InvariantCulture));
            set(v);
            Changed();
        }
        Btn(row, "−", 32f, () => Apply(current - step));
        f = Field(row, value.ToString("0.##", CultureInfo.InvariantCulture), width,
                  s => Apply(float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : current));
        f.contentType = InputField.ContentType.DecimalNumber;
        NumberStyle(f);
        Btn(row, "+", 32f, () => Apply(current + step));
    }

    /// <summary>숫자 칸: 가운데 정렬 · 안쪽 여백을 줄여 좁은 칸에도 '-0.13'이 다 보이게</summary>
    private static void NumberStyle(InputField f)
    {
        f.textComponent.alignment = TextAnchor.MiddleCenter;
        f.textComponent.rectTransform.offsetMin = new Vector2(4f, 2f);
        f.textComponent.rectTransform.offsetMax = new Vector2(-4f, -2f);
        f.textComponent.fontSize = 18;
        f.placeholder.rectTransform.offsetMin = new Vector2(4f, 2f);
    }

    private void Vec3(RectTransform row, Vector3 value, float min, float max, float step, Action<Vector3> set)
    {
        Vector3 v = value;
        FloatField(row, v.x, min, max, step, x => { v.x = x; set(v); }, 66f);
        FloatField(row, v.y, min, max, step, y => { v.y = y; set(v); }, 66f);
        FloatField(row, v.z, min, max, step, z => { v.z = z; set(v); }, 66f);
    }

    /// <summary>[◀ 값 ▶] — 가운데를 눌러도 다음 값. rebuild면 바꾼 뒤 칸을 다시 짓는다(set이 Rebuild를 부른다)</summary>
    private void Cycle(RectTransform row, string[] labels, int index, Action<int> set, float width = 200f, bool rebuild = false)
    {
        int n = labels.Length;
        if (n == 0) return;
        int current = Mathf.Clamp(index, 0, n - 1);
        Text label = null;
        void Go(int d)
        {
            current = (current + d + n) % n;
            label.text = labels[current];
            set(current);
            if (!rebuild) Changed();
        }
        Btn(row, "◀", 34f, () => Go(-1));
        Button mid = Btn(row, labels[current], width, () => Go(1));
        label = mid.GetComponentInChildren<Text>();
        label.fontStyle = FontStyle.Normal;
        Btn(row, "▶", 34f, () => Go(1));
    }

    private void Toggle(RectTransform row, bool value, string text, Action<bool> set)
    {
        bool on = value;
        Button b = null;
        void Paint()
        {
            UITheme.StyleToggle(b, on, 18);
            b.GetComponentInChildren<Text>().text = (on ? "✓ " : "") + text;
        }
        b = Btn(row, text, 130f, () => { on = !on; Paint(); set(on); Changed(); });
        Paint();
    }

    private void Swatches(RectTransform row, Color current, Action<Color> set)
    {
        foreach (Color c in Palette)
        {
            Color col = c;
            bool picked = Mathf.Abs(c.r - current.r) + Mathf.Abs(c.g - current.g) + Mathf.Abs(c.b - current.b) < 0.03f;
            Button b = Btn(row, "", 30f, () => { set(col); Changed(); BuildFormKeepScroll(); });
            UITheme.StylePanel((Image)b.targetGraphic, col, picked ? (Color?)Color.white : UITheme.Alpha(Color.black, 0.5f));
        }
    }

    private void BuildFormKeepScroll()
    {
        float y = formContent.anchoredPosition.y;
        BuildForm();
        LayoutRebuilder.ForceRebuildLayoutImmediate(formContent);
        formContent.anchoredPosition = new Vector2(0f, y);
    }

    private static void Move<T>(List<T> list, int i, int d)
    {
        int j = i + d;
        if (j < 0 || j >= list.Count) return;
        T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
    }
}

/// <summary>미리보기 RawImage를 끌면 모델을 돌린다</summary>
public class PreviewDrag : MonoBehaviour, IDragHandler
{
    public Action<float> onDrag;
    public void OnDrag(PointerEventData e) { if (onDrag != null) onDrag(e.delta.x); }
}

/// <summary>
/// 편집기의 3D 미리보기: 화면 밖 먼 곳(아래 400)에 작은 무대를 두고 전용 카메라로 RenderTexture에 찍는다.
/// 전투 카메라처럼 +Z를 바라본다 (적의 앞 = 화면 왼쪽).
/// </summary>
public class EditorPreview
{
    private const int Layer = 30;
    private static readonly Vector3 Origin = new Vector3(0f, -400f, 0f);

    private GameObject root, holder, model;
    private Camera cam;
    private RenderTexture rt;
    public float yaw;
    private float shownYaw;

    public RenderTexture Texture { get { Ensure(); return rt; } }

    private void Ensure()
    {
        if (root != null) return;
        root = new GameObject("EditorPreviewStage");
        root.transform.position = Origin;
        if (rt == null) { rt = new RenderTexture(640, 520, 16, RenderTextureFormat.ARGB32); rt.antiAliasing = 4; }

        GameObject camGo = new GameObject("PreviewCamera");
        camGo.transform.SetParent(root.transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.075f, 0.1f, 1f);
        cam.cullingMask = 1 << Layer;
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;
        cam.targetTexture = rt;
        cam.allowHDR = false;

        GameObject key = new GameObject("Key");
        key.transform.SetParent(root.transform, false);
        key.transform.rotation = Quaternion.Euler(40f, 30f, 0f);
        Light k = key.AddComponent<Light>();
        k.type = LightType.Directional; k.intensity = 0.9f; k.color = new Color(1f, 0.95f, 0.86f);
        k.cullingMask = 1 << Layer; k.shadows = LightShadows.Soft;

        GameObject rim = new GameObject("Rim");
        rim.transform.SetParent(root.transform, false);
        rim.transform.localPosition = new Vector3(1.5f, 2.5f, 2.5f);
        Light r = rim.AddComponent<Light>();
        r.type = LightType.Point; r.intensity = 1.2f; r.range = 8f; r.color = new Color(0.55f, 0.7f, 1f);
        r.cullingMask = 1 << Layer;

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        floor.name = "Floor";
        UnityEngine.Object.Destroy(floor.GetComponent<Collider>());
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        floor.transform.localScale = new Vector3(2.6f, 0.02f, 2.6f);
        floor.GetComponent<Renderer>().material = PartsModel.MakeMaterial(new Color(0.16f, 0.15f, 0.17f), PartFinish.Matte);
        floor.layer = Layer;

        holder = new GameObject("Holder");
        holder.transform.SetParent(root.transform, false);
    }

    public void ShowEnemy(CustomEnemy e)
    {
        Ensure();
        if (model != null) UnityEngine.Object.Destroy(model);
        model = null;
        if (e.look == CustomLook.Parts3D)
        {
            model = PartsModel.Build(e.parts, e.partsScale, "Preview");
            Collider c = model.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.Destroy(c);
        }
        else if (e.look == CustomLook.Model3D)
        {
            CustomContent.BuiltinModel m = CustomContent.FindModel(e.model);
            if (m != null)
            {
                model = UnityEngine.Object.Instantiate(m.prefab);
                model.transform.localScale *= Mathf.Clamp(e.modelScale, 0.3f, 3f);
                foreach (Collider c in model.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
                foreach (Light l in model.GetComponentsInChildren<Light>()) l.cullingMask = 1 << Layer;
            }
        }
        if (model == null) return;
        model.transform.SetParent(holder.transform, false);
        model.transform.localPosition = Vector3.zero;
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        Frame();
    }

    /// <summary>모델 전체가 들어오게 카메라를 놓는다 (전투 카메라처럼 조금 위에서)</summary>
    private void Frame()
    {
        Bounds b = new Bounds(holder.transform.position + Vector3.up, Vector3.one);
        bool first = true;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        float extent = Mathf.Max(b.extents.y, b.extents.x, b.extents.z, 0.6f) * 1.35f;
        float dist = extent / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector3 center = b.center;
        cam.transform.position = center + Quaternion.Euler(10f, 0f, 0f) * new Vector3(0f, 0f, -dist);
        cam.transform.LookAt(center);
    }

    public void SetHighlight(int index)
    {
        PartsRig rig = model != null ? model.GetComponentInChildren<PartsRig>() : null;
        if (rig != null) rig.highlight = index;
    }

    public void Play(string anim)
    {
        if (model == null) return;
        PartsRig rig = model.GetComponentInChildren<PartsRig>();
        if (rig != null)
        {
            if (anim == "Idle") rig.ResetPose();
            else rig.Play(anim);
            return;
        }
        Animator a = model.GetComponentInChildren<Animator>();
        if (a == null || a.runtimeAnimatorController == null) return;
        if (anim == "Idle") { a.Rebind(); a.Update(0f); return; }
        foreach (AnimatorControllerParameter p in a.parameters)
            if (p.type == AnimatorControllerParameterType.Trigger && p.name == anim) { a.SetTrigger(anim); return; }
    }

    public void Tick()
    {
        if (holder == null) return;
        shownYaw = Mathf.LerpAngle(shownYaw, yaw, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
        holder.transform.localRotation = Quaternion.Euler(0f, shownYaw, 0f);
    }

    public void Clear()
    {
        if (root != null) UnityEngine.Object.Destroy(root);
        root = holder = model = null;
        cam = null;
    }
}
