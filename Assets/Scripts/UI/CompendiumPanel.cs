using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 사전 — 시작 화면의 [태엽판 · 적 사전]으로 연다. 게임에 들어 있는 모든 태엽판 · 적 · 부품 · 기믹을 본다.
///   [태엽판] 탭: 전체 / 내 태엽판(시작 덱 · 보상 · 챕터 보상) / 적의 태엽판 — 등급 · 기력 순
///   [적] 탭:     스토리 챕터 순서대로, 강적 · 보스 표시
///   [부품] 탭:   RunItems.All 전부 (궤짝 · 이벤트에서 얻는 유물)
///   [기믹] 탭:   무한 모드 규칙(회차별 강화 표) · 보스를 넘길 때 고르는 제약 전부 · 지도 칸 종류 · 적 특성 전부
/// 찾기: 검색 칸(모든 탭)과 [키워드와 정렬](태엽판 · 적). 누르면 오른쪽 자리에 키워드 판이 뜨고, 고르는 대로 왼쪽 목록이 바뀐다 (ContentSearch).
/// 왼쪽 목록에서 하나를 누르면 오른쪽에 그림과 자세한 설명 (주사위 · 효과 용어 · 얻는 곳 / 체력 · 특성 · 내성 · 덱 · 나오는 곳).
/// 목록은 GameManager의 스토리 에셋에서 따라가며 모은다 (빌드에서도 그대로 동작).
/// </summary>
public class CompendiumPanel : MonoBehaviour
{
    private static CompendiumPanel instance;
    public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }

    private enum Tab { Cards, Enemies, Items, Gimmicks }
    private const int TabCount = 4;
    private enum CardFilter { All, Player, Enemy }

    // ─────────────────────────── 모은 자료 ───────────────────────────

    private class CardInfo
    {
        public CardData card;
        public bool player, enemyOwned;
        public readonly List<string> sources = new List<string>();     // 얻는 곳
        public readonly List<string> users = new List<string>();       // 쓰는 적
        public SearchEntry search;
    }

    private class EnemyInfo
    {
        public EnemyData enemy;
        public bool elite, boss;
        public BattleStageData stage;   // 처음 나오는 무대 (시험 전투의 배경)
        public readonly List<string> places = new List<string>();
        public SearchEntry search;
    }

    /// <summary>부품 · 기믹 한 줄 (목록 머리 · 아랫줄 · 오른쪽 설명 · 그림)</summary>
    private class EntryInfo
    {
        public string head, sub, title, body;
        public Color color;
        public string icon;   // IconPainter 문양 이름 (없으면 색 상자)
    }

    private readonly List<CardInfo> cards = new List<CardInfo>();
    private readonly List<EnemyInfo> enemies = new List<EnemyInfo>();
    private readonly List<EntryInfo> items = new List<EntryInfo>();
    private readonly List<EntryInfo> gimmicks = new List<EntryInfo>();

    private void Collect()
    {
        cards.Clear();
        enemies.Clear();
        items.Clear();
        gimmicks.Clear();
        CollectItems();
        StoryData story = GameManager.Instance != null ? GameManager.Instance.story : null;
        if (story == null) return;

        Dictionary<CardData, CardInfo> cardMap = new Dictionary<CardData, CardInfo>();
        Dictionary<EnemyData, EnemyInfo> enemyMap = new Dictionary<EnemyData, EnemyInfo>();

        CardInfo CardOf(CardData c)
        {
            if (!cardMap.TryGetValue(c, out CardInfo info)) { info = new CardInfo { card = c }; cardMap[c] = info; cards.Add(info); }
            return info;
        }
        void AddSource(CardData c, string where)
        {
            if (c == null) return;
            CardInfo info = CardOf(c);
            info.player = true;
            if (!info.sources.Contains(where)) info.sources.Add(where);
        }
        void AddStage(BattleStageData stage, string place, bool elite, bool boss)
        {
            if (stage == null || stage.enemies == null) return;
            foreach (EnemySpawnInfo spawn in stage.enemies)
            {
                EnemyData e = spawn != null ? spawn.enemy : null;
                if (e == null) continue;
                if (!enemyMap.TryGetValue(e, out EnemyInfo info))
                {
                    info = new EnemyInfo { enemy = e, stage = stage };
                    enemyMap[e] = info;
                    enemies.Add(info);
                }
                info.elite |= elite;
                info.boss |= boss;
                if (!info.places.Contains(place)) info.places.Add(place);
                if (e.deck == null) continue;
                foreach (CardData c in e.deck)
                {
                    if (c == null) continue;
                    CardInfo ci = CardOf(c);
                    ci.enemyOwned = true;
                    if (!ci.users.Contains(e.enemyName)) ci.users.Add(e.enemyName);
                }
            }
        }

        foreach (CardData c in story.startingDeck) AddSource(c, "시작 덱");
        foreach (CardData c in story.rewardPool) AddSource(c, "갈래길 보상 (궤짝, 강적, 이벤트)");
        foreach (CharacterData who in CharacterData.All)
        {
            foreach (CardData c in who.startingDeck) AddSource(c, $"{who.characterName}의 시작 덱");
            foreach (CardData c in who.rewardCards) AddSource(c, $"{who.characterName}의 갈래길 보상");
        }
        for (int i = 0; i < story.chapters.Count; i++)
        {
            ChapterData ch = story.chapters[i];
            if (ch == null) continue;
            string title = string.IsNullOrEmpty(ch.chapterTitle) ? $"{i + 1}장" : ch.chapterTitle;
            foreach (CardData c in ch.rewardCards) AddSource(c, $"{title} 클리어 보상");
            AddStage(ch.battle, $"{title} (본 전투)", false, true);
            foreach (BattleStageData s in ch.routeFights) AddStage(s, $"{title} (갈래길 전투)", false, false);
            foreach (BattleStageData s in ch.routeElites) AddStage(s, $"{title} (강적)", true, false);
            if (ch.endlessBosses != null) foreach (BattleStageData s in ch.endlessBosses) AddStage(s, "무한 모드 보스", false, true);
        }

        // 차례는 찾을 때 정한다 (ContentSearch)
        foreach (CardInfo info in cards) info.search = ContentSearch.Of(info.card, info);
        foreach (EnemyInfo info in enemies) info.search = ContentSearch.Of(info.enemy, info);
        CollectGimmicks();
    }

    // ─────────────────────────── 부품 · 기믹 ───────────────────────────

    private void CollectItems()
    {
        foreach (RunItem it in RunItems.All)
        {
            if (it == null) continue;
            string oneLine = (it.description ?? "").Replace("\n", "  ");
            items.Add(new EntryInfo
            {
                head = $"<b>{it.name}</b>",
                sub = oneLine,
                title = it.name,
                body = $"{it.description}"
                     + $"\n\n<color={UITheme.HexBrass}><b>얻는 곳</b></color>\n  지도의 궤짝 (3개 중 1개)\n  일부 이벤트"
                     + $"\n\n<color={UITheme.HexDim}>한 판에 같은 부품은 한 번만 나온다 (스토리와 무한 모드 공통)</color>",
                color = UITheme.Brass,
                icon = it.icon,
            });
        }
    }

    private void CollectGimmicks()
    {
        GameManager gm = GameManager.Instance;
        string endlessTag = $"<color={UITheme.HexAbsorb}>무한 모드</color>";

        // ── 무한 모드 규칙 (GameManager의 수치를 그대로 읽는다) ──
        float hpBase = gm != null ? gm.endlessBaseHp : 0.7f;
        float hpPer = gm != null ? gm.endlessHpPerLoop : 0.2f;
        int powerEvery = gm != null ? Mathf.Max(1, gm.endlessPowerEvery) : 2;
        float bossHp = gm != null ? gm.endlessBossHpBonus : 0.1f;
        float heal = gm != null ? gm.endlessLoopHealRatio : 0.5f;
        int rows = gm != null ? gm.routeRows : 6;

        AddGimmick(endlessTag, "회차", IconPainter.Start, UITheme.Absorb,
            $"지도 {rows}층 → 꼭대기 보스 → 다음 회차",
            $"스토리 대사 없이 지도와 보스를 끝없이 되풀이한다.\n\n  · 1, 2회차에는 <color={UITheme.HexGold}>2장까지의 적</color>이 나오고, 회차마다 한 장씩 늘어 5회차부터 모두 섞인다\n  · 꼭대기의 보스를 쓰러뜨리면 <color={UITheme.HexGold}>제약 3개 중 1개</color>를 고르고 다음 회차로 넘어간다\n  · 쓰러지면 그 판은 끝");

        // 회차별 표 — GameManager.ApplyEndlessBoost와 같은 식
        StringBuilder table = new StringBuilder();
        table.Append($"<color={UITheme.HexBrass}><b>회차별 기본 강화 (잡몹 / 보스, 제약 제외)</b></color>");
        for (int loop = 1; loop <= 12; loop++)
        {
            int tier = loop - 1;
            float hpN = hpBase + hpPer * tier, hpB = hpN + bossHp;
            int pwN = tier / powerEvery, pwB = pwN + (tier > 0 ? 1 : 0);
            table.Append($"\n  <color={UITheme.HexGold}>{loop}회차</color>  체력 x{hpN:0.##} / x{hpB:0.##}  ·  위력 +{pwN} / +{pwB}");
        }
        AddGimmick(endlessTag, "회차마다 강해지는 적", IconPainter.Elite, UITheme.Enemy,
            $"체력 +{hpPer:0.##}배씩, {powerEvery}회차마다 위력 +1, 여기에 고른 제약이 더해진다",
            $"회차가 오를수록 모든 적이 강해진다.\n\n  · 체력 배율: 회차마다 +{hpPer:0.##}  (보스는 +{bossHp:0.##} 더)\n  · 모든 칸 위력: {powerEvery}회차마다 +1  (2회차부터 보스는 +1 더)\n  · 그 위에 지금까지 고른 <color={UITheme.HexGold}>제약</color>이 모두 더해진다\n\n{table}");

        StringBuilder pool = new StringBuilder();
        foreach (EndlessConstraint c in EndlessConstraints.All)
            pool.Append($"\n  <color={UITheme.HexGold}>{c.name}</color>  <color={UITheme.HexDim}>최대 {c.maxStacks}단계</color>  <color={UITheme.HexMuted}>{c.Describe(1).Replace("\n", "  ")}</color>");
        AddGimmick(endlessTag, "제약 고르기", IconPainter.Gear, UITheme.Gold,
            $"보스를 넘길 때마다 {EndlessConstraints.All.Count}가지 중 3개가 나오고, 1개를 고른다",
            $"회차 보스를 쓰러뜨리면 제약 3개 중 <color={UITheme.HexGold}>하나를 반드시 고른다</color> (건너뛸 수 없다).\n\n  · 고른 제약은 이번 판이 끝날 때까지 남고, 다음 전투부터 모든 적에게 걸린다\n  · 같은 제약을 다시 고르면 단계가 오른다 (제약마다 최대 단계가 있다)\n  · 최대 단계에 이른 제약은 더 나오지 않는다\n  · 지금 걸린 제약은 멈춤 메뉴에서 볼 수 있다\n\n<color={UITheme.HexBrass}><b>제약 목록 (1단계 기준)</b></color>{pool}");

        AddGimmick(endlessTag, "정체 불명의 보스 ???", IconPainter.Boss, UITheme.Brass,
            "챕터 보스 중 하나, 이름을 감춘다",
            $"지도 꼭대기의 보스는 그 회차에 열린 챕터의 보스 중 하나가 무작위로 나온다 (방금 나온 보스는 되도록 피한다).\n\n  · 이름이 <color={UITheme.HexGold}>???</color>로 감춰져, 싸워 보기 전에는 누군지 모른다\n  · 배경도 무작위\n  · 같은 회차의 잡몹보다 체력과 위력이 높다");

        AddGimmick(endlessTag, "회복, 기록, 랭킹", IconPainter.Rest, UITheme.Good,
            $"보스를 넘기면 최대 체력이 오르고 {Mathf.RoundToInt(heal * 100)}% 회복",
            $"  · 보스를 쓰러뜨릴 때마다 최대 체력의 {Mathf.RoundToInt(heal * 100)}%를 회복한다\n  · 보스를 넘긴 회차가 최고 기록으로 남는다 (시작 화면의 무한 모드 버튼 옆)\n  · 온라인 랭킹: 보스를 넘길 때마다 기록이 올라간다 (시작 화면 [랭킹 보기])");

        // ── 제약 하나하나 ──
        string pactTag = $"<color={UITheme.HexGold}>제약</color>";
        foreach (EndlessConstraint c in EndlessConstraints.All)
        {
            StringBuilder b = new StringBuilder();
            b.Append($"무한 모드에서 보스를 넘길 때 고를 수 있는 제약. 최대 {c.maxStacks}단계.\n\n<color={UITheme.HexBrass}><b>단계별</b></color>");
            for (int n = 1; n <= c.maxStacks; n++) b.Append($"\n  <color={UITheme.HexGold}>{n}단계</color>  {c.Describe(n).Replace("\n", "\n         ")}");
            if (c.trait != EnemyTrait.None) b.Append($"\n\n<color={UITheme.HexDim}>원래 이 특성을 가진 적에게는 수치가 더해진다</color>");
            AddGimmick(pactTag, c.name, c.icon, c.color, c.Describe(1).Replace("\n", "  ") + $"  <color={UITheme.HexDim}>(최대 {c.maxStacks})</color>", b.ToString());
        }

        // ── 지도 칸 ──
        string mapTag = $"<color={UITheme.HexBrass}>지도 칸</color>";
        int rest = Mathf.RoundToInt(RouteScreen.RestHealRatio * 100);
        AddGimmick(mapTag, "전투", IconPainter.Fight, UITheme.Enemy, "갈래길 적 무리 하나와 싸운다", "갈래길 적 무리 하나와 싸운다.\n이기면 쓰러뜨린 적의 태엽판을 흡수할 수 있다.");
        AddGimmick(mapTag, "강적", IconPainter.Elite, new Color(1f, 0.32f, 0.6f), "더 센 적, 이기면 태엽판 3장 중 1장", "더 센 강적 무리와 싸운다.\n이기면 흡수에 더해, 태엽판 3장 중 1장을 덱에 넣는다.");
        AddGimmick(mapTag, "휴식", IconPainter.Rest, UITheme.Good, $"최대 체력 {rest}% 회복 / 태엽판 버리기", $"둘 중 하나를 고른다.\n  · 최대 체력의 {rest}% 회복\n  · 덱에서 태엽판 1장 버리기\n\n꼭대기 바로 아래층은 언제나 휴식이다.");
        AddGimmick(mapTag, "이벤트", IconPainter.Event, UITheme.Absorb, "무작위 사건, 선택지마다 결과가 다르다", "무작위 사건이 일어난다. 선택지마다 결과가 다르다 (체력, 태엽판, 부품, 전투 …).\n같은 지도에서는 본 사건이 되도록 다시 나오지 않는다.");
        AddGimmick(mapTag, "고철 수거상", IconPainter.Remove, UITheme.Ki, "덱에서 태엽판 1장을 버린다", "덱에서 쓸모없는 태엽판 1장을 버린다 (덱이 너무 작으면 버릴 수 없다).");
        AddGimmick(mapTag, "궤짝", IconPainter.Treasure, UITheme.Brass, "부품 3개 중 1개", "부품 3개 중 1개를 고른다. 부품 목록은 [부품] 탭.");

        // ── 적 특성 (전부) ──
        Dictionary<EnemyTrait, List<string>> owners = new Dictionary<EnemyTrait, List<string>>();
        foreach (EnemyInfo info in enemies)
            foreach (EnemyTraitEntry t in Traits(info.enemy))
            {
                if (!owners.TryGetValue(t.trait, out List<string> list)) owners[t.trait] = list = new List<string>();
                if (!list.Contains(info.enemy.enemyName)) list.Add(info.enemy.enemyName);
            }
        HashSet<EnemyTrait> endlessPool = new HashSet<EnemyTrait>(BattleManager.EndlessTraitPool);
        string traitTag = $"<color={UITheme.HexGold}>적 특성</color>";
        foreach (EnemyTrait t in (EnemyTrait[])System.Enum.GetValues(typeof(EnemyTrait)))
        {
            if (t == EnemyTrait.None) continue;
            bool random = endlessPool.Contains(t);
            owners.TryGetValue(t, out List<string> who);
            StringBuilder b = new StringBuilder();
            b.Append($"{EnemyTypeInfo.Describe(t, 1)}  <color={UITheme.HexDim}>(수치 1일 때)</color>");
            b.Append($"\n  <color={UITheme.HexMuted}>수치 2: {EnemyTypeInfo.Describe(t, 2)}</color>");
            b.Append($"\n\n<color={UITheme.HexBrass}><b>가진 적</b></color>\n  ");
            b.Append(who != null && who.Count > 0 ? $"<color={UITheme.HexEnemy}>{string.Join(", ", who)}</color>" : $"<color={UITheme.HexDim}>처음부터 가진 적은 없다</color>");
            if (random) b.Append($"\n\n{endlessTag}에서 제약 {Josa.Eul("[특성: " + EnemyTypeInfo.Name(t) + "]")} 고르면 모든 적이 이 특성을 가진다.");
            AddGimmick(traitTag, EnemyTypeInfo.Name(t), IconPainter.Gear, UITheme.Gold,
                EnemyTypeInfo.Describe(t, 1) + (random ? $"  <color={UITheme.HexAbsorb}>제약으로 나옴</color>" : ""), b.ToString());
        }
    }

    private void AddGimmick(string tag, string name, string icon, Color color, string sub, string body)
    {
        gimmicks.Add(new EntryInfo { head = $"{tag}  <b>{name}</b>", sub = sub, title = name, body = body, color = color, icon = icon });
    }

    // ─────────────────────────── 열기 ───────────────────────────

    public static void Open(Transform parent)
    {
        if (instance == null) instance = Build(parent);
        instance.gameObject.SetActive(true);
        instance.transform.SetAsLastSibling();
        instance.Collect();
        instance.ResetSearch();
        instance.ShowTab(instance.tab);
    }

    /// <summary>탭 바꾸기 (홍보영상 촬영)</summary>
    public static void ShowEnemies(bool enemies)
    {
        if (instance != null) instance.ShowTab(enemies ? Tab.Enemies : Tab.Cards);
    }

    /// <summary>목록 스크롤 (1 = 맨 위, 0 = 맨 아래)</summary>
    public static void ScrollList(float normalized)
    {
        if (instance != null && instance.listScroll != null) instance.listScroll.verticalNormalizedPosition = Mathf.Clamp01(normalized);
    }

    public static void Close()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (searchBox.Typing) return;   // 검색 칸에서 나오기만
            if (keywordRoot.activeSelf) ShowKeywords(false);
            else Close();
        }
        else if (Input.GetKeyDown(KeyCode.Tab)) ShowTab((Tab)(((int)tab + 1) % TabCount));
    }

    // ─────────────────────────── 목록 ───────────────────────────

    private Tab tab = Tab.Cards;
    private CardFilter filter = CardFilter.All;
    private RectTransform listContent;
    private ScrollRect listScroll;
    private Text countText, detailTitle, detailBody;
    private Image detailArt, detailFrame;
    private Button tabCards, tabEnemies, tabItems, tabGimmicks;
    private readonly List<Button> filterButtons = new List<Button>();
    private GameObject filterRow;
    private Image selectedRow;
    private Coroutine artJob;

    // ── 찾기 ──
    private SearchBox searchBox;
    private KeywordPanel keywords;
    private GameObject keywordRoot;     // 자세히 자리 위에 뜨는 판
    private Button keywordButton;
    private readonly SearchQuery cardQuery = new SearchQuery(), enemyQuery = new SearchQuery();
    private string searchText = "";     // 탭을 옮겨도 그대로

    private bool Searchable { get { return tab == Tab.Cards || tab == Tab.Enemies; } }

    private void ResetSearch()
    {
        searchText = "";
        searchBox.Set("");
        filter = CardFilter.All;
        foreach (SearchQuery q in new[] { cardQuery, enemyQuery }) { q.picked.Clear(); q.sort = 0; }
        keywordRoot.SetActive(false);
    }

    private void ShowKeywords(bool on)
    {
        keywordRoot.SetActive(on && Searchable);
        if (keywordRoot.activeSelf)
        {
            float width = DetailW - KeywordPad * 2f;
            if (tab == Tab.Cards) keywords.Show(SearchKind.Cards, cardQuery, cards.ConvertAll(c => c.search), width);
            else keywords.Show(SearchKind.Enemies, enemyQuery, enemies.ConvertAll(e => e.search), width);
        }
        StyleKeywordButton();
    }

    private void StyleKeywordButton()
    {
        keywordButton.gameObject.SetActive(Searchable);
        int n = tab == Tab.Enemies ? enemyQuery.picked.Count : cardQuery.picked.Count;
        keywordButton.GetComponentInChildren<Text>().text = n > 0 ? $"키워드와 정렬 ({n})" : "키워드와 정렬";
        StyleToggle(keywordButton, keywordRoot.activeSelf || n > 0);
    }

    private void ShowTab(Tab t)
    {
        tab = t;
        StyleToggle(tabCards, t == Tab.Cards);
        StyleToggle(tabEnemies, t == Tab.Enemies);
        StyleToggle(tabItems, t == Tab.Items);
        StyleToggle(tabGimmicks, t == Tab.Gimmicks);
        filterRow.SetActive(t == Tab.Cards);
        float left = t == Tab.Cards ? FiltersW : 0f;   // 태엽판 탭은 거르기 단추 오른쪽에
        Vector2 topLeft = new Vector2(0f, 1f);
        UIBuilder.Place((RectTransform)searchBox.transform, topLeft, topLeft, topLeft, new Vector2(36f + left, -148f), new Vector2(792f - left, 48f));
        ShowKeywords(keywordRoot.activeSelf);
        for (int i = 0; i < filterButtons.Count; i++) StyleToggle(filterButtons[i], (int)filter == i);
        Rebuild();
    }

    private static void StyleToggle(Button b, bool on)
    {
        if (b == null) return;
        Text label = b.GetComponentInChildren<Text>();
        UITheme.StyleToggle(b, on, label != null ? label.fontSize : 20);   // 꽉 찬 황동은 [닫기] 하나만
    }

    private void Rebuild()
    {
        if (artJob != null) StopCoroutine(artJob);
        for (int i = listContent.childCount - 1; i >= 0; i--) Destroy(listContent.GetChild(i).gameObject);
        selectedRow = null;
        listContent.anchoredPosition = Vector2.zero;   // 맨 위로
        StyleKeywordButton();
        artJob = StartCoroutine(FillList());
    }

    /// <summary>목록을 채운다. 첫 화면은 바로, 긴 목록의 나머지는 몇 줄씩 나눠서 (한 번에 다 만들면 누를 때마다 멈칫한다)</summary>
    private IEnumerator FillList()
    {
        List<(Image icon, System.Func<Sprite> art, Color tint)> pending = new List<(Image, System.Func<Sprite>, Color)>();
        int shown = 0;
        bool first = true;
        if (tab == Tab.Cards)
        {
            List<CardInfo> from = cards.FindAll(i => filter == CardFilter.All || (filter == CardFilter.Player ? i.player : i.enemyOwned));
            cardQuery.text = searchText;
            List<SearchHit> hits = ContentSearch.Find(SearchKind.Cards, from.ConvertAll(i => i.search), cardQuery);
            countText.text = $"태엽판 {hits.Count}장";
            foreach (SearchHit hit in hits)
            {
                if (hit.header != null) GroupTitle(hit.header);
                CardInfo info = (CardInfo)hit.entry.item;
                CardData c = info.card;
                string rarityHex = "#" + ColorUtility.ToHtmlStringRGB(DiceInfo.RarityColor(c.rarity));
                string owner = info.player ? "" : $"  <color={UITheme.HexEnemy}>적</color>";
                string head = $"<color={rarityHex}><b>{c.cardName}</b></color>{owner}";
                string sub = $"<color={UITheme.HexKi}>기력 {c.cost}</color>  {DiceInfo.Summary(c)}   {hit.entry.Labels(ContentSearch.Effect)}";
                CardInfo captured = info;
                Image icon = Row(head, sub, DiceInfo.RarityColor(c.rarity), row => SelectCard(captured, row), first);
                if (c.cardArt != null) PutIcon(icon, c.cardArt, Color.white);
                else pending.Add((icon, () => Illustrator.CardArt(c), Color.white));
                if (first) SelectCard(info, null);
                first = false;
                if (++shown >= 20 && shown % 10 == 0) yield return null;
            }
        }
        else if (tab == Tab.Enemies)
        {
            enemyQuery.text = searchText;
            foreach (SearchHit hit in ContentSearch.Find(SearchKind.Enemies, enemies.ConvertAll(i => i.search), enemyQuery))
            {
                if (hit.header != null) GroupTitle(hit.header);
                EnemyInfo info = (EnemyInfo)hit.entry.item;
                EnemyData e = info.enemy;
                string tag = info.boss ? $"  <color={UITheme.HexEnemy}>보스</color>" : info.elite ? $"  <color={UITheme.HexTension}>강적</color>" : "";
                string head = $"<b>{e.enemyName}</b>{tag}";
                StringBuilder traits = new StringBuilder();
                foreach (EnemyTraitEntry t in Traits(e)) traits.Append($" <color={UITheme.HexGold}>{EnemyTypeInfo.Name(t.trait)}</color>");
                string sub = $"<color={UITheme.HexGood}>HP {e.maxHp}</color>{(e.actionsPerRound > 1 ? $"  행동 {e.actionsPerRound}" : "")}  {hit.entry.Labels(ContentSearch.Behavior)}{traits}";
                EnemyInfo captured = info;
                Image icon = Row(head, sub, e.tintColor, row => SelectEnemy(captured, row), first);
                if (e.sprite != null) PutIcon(icon, e.sprite, Color.white);
                else pending.Add((icon, () => Illustrator.Character(e.enemyName, e.tintColor).idle, Color.white));
                if (first) SelectEnemy(info, null);
                first = false;
                shown++;
            }
            countText.text = $"적 {shown}종";
        }
        else
        {
            List<EntryInfo> list = tab == Tab.Items ? items : gimmicks;
            string[] words = ContentSearch.Words(searchText);
            foreach (EntryInfo info in list)
            {
                if (!ContentSearch.Contains(Plain($"{info.head} {info.sub} {info.body}"), words)) continue;
                EntryInfo captured = info;
                Image icon = Row(info.head, info.sub, info.color, row => SelectEntry(captured, row), first);
                if (!string.IsNullOrEmpty(info.icon)) pending.Add((icon, () => RouteIcons.Get(captured.icon), captured.color));
                if (first) SelectEntry(info, null);
                first = false;
                shown++;
            }
            countText.text = tab == Tab.Items ? $"부품 {shown}개" : $"기믹 {shown}가지";
        }
        if (shown == 0)
        {
            SetFightTarget(null);
            SetArt(null, Color.clear);
            detailTitle.text = "";
            SetBody("");
            Text none = UIBuilder.Label("None", listContent, "찾는 것이 없다", 20, UITheme.TextMuted, TextAnchor.MiddleCenter, false);
            none.gameObject.AddComponent<LayoutElement>().preferredHeight = 120f;
        }

        // 새로 그려야 하는 그림도 몇 개씩
        int n = 0;
        foreach (var p in pending)
        {
            if (p.icon == null) continue;
            Sprite s = null;
            try { s = p.art(); } catch { }
            if (s != null) PutIcon(p.icon, s, p.tint);
            if (++n % 6 == 0) yield return null;
        }
        artJob = null;
    }

    private static void PutIcon(Image icon, Sprite s, Color tint)
    {
        icon.sprite = s;
        icon.color = tint;
        icon.rectTransform.sizeDelta = Fit(s, IconMaxW, IconH);   // 그림 비율 그대로
    }

    private static string Plain(string rich) { return System.Text.RegularExpressions.Regex.Replace(rich, "<[^>]*>", ""); }

    /// <summary>목록의 소제목 (정렬 묶음이 바뀌는 자리)</summary>
    private void GroupTitle(string text)
    {
        Text t = UIBuilder.Label("GroupTitle", listContent, text, 20, UITheme.Brass, TextAnchor.LowerLeft);
        t.fontStyle = FontStyle.Bold;
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
    }

    private const float IconH = 60f, IconMaxW = 80f, TextX = 108f, FiltersW = 432f, DetailW = 760f, KeywordPad = 20f;

    /// <summary>그림 비율을 지키면서 maxW × maxH 안에 들어가는 크기</summary>
    private static Vector2 Fit(Sprite s, float maxW, float maxH)
    {
        if (s == null || s.rect.height <= 0f) return new Vector2(maxH, maxH);
        float aspect = s.rect.width / s.rect.height;
        float w = maxH * aspect, h = maxH;
        if (w > maxW) { w = maxW; h = maxW / aspect; }
        return new Vector2(w, h);
    }

    private Image Row(string head, string sub, Color stripe, System.Action<Image> onClick, bool selected)
    {
        Image bg = UIBuilder.Panel("Row", listContent, UITheme.InkSolid, false);
        LayoutElement le = bg.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 72f;
        bg.raycastTarget = true;

        Image bar = UIBuilder.Panel("Stripe", bg.transform, stripe, false);
        bar.sprite = null;
        bar.raycastTarget = false;
        UIBuilder.Place(bar.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 0f));

        Image icon = UIBuilder.Panel("Icon", bg.transform, UITheme.Alpha(stripe, 0.25f), false);
        icon.type = Image.Type.Simple;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        UIBuilder.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(60f, 60f));

        Text h = UIBuilder.Label("Head", bg.transform, head, 22, UITheme.TextMain, TextAnchor.LowerLeft);
        h.supportRichText = true;
        h.raycastTarget = false;
        UIBuilder.Place(h.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(TextX, 0f), new Vector2(-TextX - 12f, 0f));
        Text s = UIBuilder.Label("Sub", bg.transform, sub, 18, UITheme.TextMuted, TextAnchor.UpperLeft);
        s.supportRichText = true;
        s.raycastTarget = false;
        s.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIBuilder.Place(s.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0f, 1f), new Vector2(TextX, 0f), new Vector2(-TextX - 12f, 0f));

        Button b = bg.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        b.onClick.AddListener(() => { ShowKeywords(false); onClick(bg); });
        if (selected) Highlight(bg);
        return icon;
    }

    private void Highlight(Image row)
    {
        if (selectedRow != null) selectedRow.color = UITheme.InkSolid;
        selectedRow = row;
        if (row != null) row.color = UITheme.Alpha(UITheme.Brass, 0.28f);
    }

    // ─────────────────────────── 자세히 ───────────────────────────

    private void SelectCard(CardInfo info, Image row)
    {
        if (row != null) Highlight(row);
        SetFightTarget(null);
        CardData c = info.card;
        Color rarity = DiceInfo.RarityColor(c.rarity);
        string rarityHex = "#" + ColorUtility.ToHtmlStringRGB(rarity);
        SetArt(c.cardArt != null ? c.cardArt : Illustrator.CardArt(c), rarity);
        detailTitle.text = $"<color={rarityHex}>{c.cardName}</color>";

        StringBuilder sb = new StringBuilder();
        string keywords = DiceInfo.CardKeywords(c);
        sb.Append($"<color={rarityHex}>{DiceInfo.RarityName(c.rarity)}</color>   <color={UITheme.HexKi}>기력 {c.cost}</color>   <color={UITheme.HexGold}>{DiceInfo.LengthLabel(c)}</color>");
        if (c.requireTension > 0) sb.Append($"   <color={UITheme.HexTension}>장력 {c.requireTension}단계</color>");
        if (keywords.Length > 0) sb.Append($"   {keywords}");
        if (!string.IsNullOrEmpty(c.cardDescription)) sb.Append($"\n\n<i><color={UITheme.HexMuted}>{c.cardDescription}</color></i>");
        sb.Append($"\n\n<color={UITheme.HexBrass}><b>칸</b></color>\n{DiceInfo.Detail(c)}");
        string glossary = DiceInfo.Keywords(c);
        if (glossary.Length > 0) sb.Append($"\n\n<color={UITheme.HexBrass}><b>용어</b></color>\n<size=18>{glossary}</size>");
        if (info.sources.Count > 0) sb.Append($"\n\n<color={UITheme.HexBrass}><b>얻는 곳</b></color>\n  {string.Join("\n  ", info.sources)}");
        if (info.users.Count > 0) sb.Append($"\n\n<color={UITheme.HexBrass}><b>쓰는 적</b></color>\n  <color={UITheme.HexEnemy}>{string.Join(", ", info.users)}</color>\n  <color={UITheme.HexDim}>(이기면 기억으로 삼킬 수 있다)</color>");
        SetBody(sb.ToString());
    }

    // ── 디버그: 보고 있는 적과 바로 싸우기 (에디터 / 개발 빌드에서 디버그 창(F1)이 켜져 있을 때만) ──
    private Button fightButton;
    private EnemyInfo fightTarget;

    private void SetFightTarget(EnemyInfo info)
    {
        fightTarget = info;
        if (fightButton == null) return;
        bool on = info != null && GameManager.Instance != null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        on &= DebugWindow.Visible;
#else
        on = false;
#endif
        fightButton.gameObject.SetActive(on);
    }

    private void FightSelected()
    {
        if (fightTarget == null || GameManager.Instance == null) return;
        GameManager.Instance.DebugTestFight(fightTarget.enemy, fightTarget.stage);
    }

    private void SelectEnemy(EnemyInfo info, Image row)
    {
        if (row != null) Highlight(row);
        SetFightTarget(info);
        EnemyData e = info.enemy;
        SetArt(e.sprite != null ? e.sprite : Illustrator.Character(e.enemyName, e.tintColor).idle, e.tintColor);
        string tag = info.boss ? $"  <size=22><color={UITheme.HexEnemy}>보스</color></size>" : info.elite ? $"  <size=22><color={UITheme.HexTension}>강적</color></size>" : "";
        detailTitle.text = $"<color=#ff9e73>{e.enemyName}</color>{tag}";

        StringBuilder sb = new StringBuilder();
        sb.Append($"<color={UITheme.HexGood}>체력 {e.maxHp}</color>  ·  라운드마다 행동 {e.actionsPerRound}번");
        if (e.nicknames != null && e.nicknames.Count > 0) sb.Append($"\n<color={UITheme.HexDim}>별명: {string.Join(", ", e.nicknames)}</color>");

        sb.Append($"\n\n<color={UITheme.HexBrass}><b>행동 · 특성</b></color>");
        sb.Append(e.behavior != EnemyBehavior.Random
            ? $"\n  <color={UITheme.HexTension}>{EnemyTypeInfo.Name(e.behavior)}</color>  <color={UITheme.HexMuted}>{EnemyTypeInfo.Describe(e.behavior)}</color>"
            : $"\n  <color={UITheme.HexTension}>무작위</color>  <color={UITheme.HexMuted}>아무 시각에나 놓는다</color>");
        bool anyTrait = false;
        foreach (EnemyTraitEntry t in Traits(e))
        {
            sb.Append($"\n  <color={UITheme.HexGold}>{EnemyTypeInfo.Name(t.trait)}</color>  <color={UITheme.HexMuted}>{EnemyTypeInfo.Describe(t.trait, t.amount)}</color>");
            anyTrait = true;
        }
        if (!anyTrait) sb.Append($"\n  <color={UITheme.HexDim}>특성 없음</color>");

        sb.Append($"\n\n<color={UITheme.HexBrass}><b>내성 (받는 피해)</b></color>");
        ResistanceSet r = e.resistance ?? new ResistanceSet();
        sb.Append($"\n  {ResistText(DiceDetail.Slash, r.slash)}   {ResistText(DiceDetail.Thrust, r.thrust)}   {ResistText(DiceDetail.Blunt, r.blunt)}");

        if (e.deck != null && e.deck.Count > 0)
        {
            sb.Append($"\n\n<color={UITheme.HexBrass}><b>쓰는 태엽판</b></color>");
            HashSet<CardData> seen = new HashSet<CardData>();
            foreach (CardData c in e.deck)
            {
                if (c == null || !seen.Add(c)) continue;
                sb.Append($"\n  <b>{c.cardName}</b>  {DiceInfo.Summary(c)}");
                foreach (DiceData die in c.diceList)
                    if (die != null && die.effects != null)
                        foreach (DiceEffect fx in die.effects)
                            if (fx != null) sb.Append($"  <size=18><color=#ff8fa6>{fx.Describe()}</color></size>");
            }
        }
        if (info.places.Count > 0) sb.Append($"\n\n<color={UITheme.HexBrass}><b>나오는 곳</b></color>\n  {string.Join("\n  ", info.places)}\n  <color={UITheme.HexDim}>무한 모드에서도 나온다</color>");
        string bark = e.barks != null && e.barks.Count > 0 ? e.barks[0] : null;
        if (!string.IsNullOrEmpty(bark)) sb.Append($"\n\n<i><color={UITheme.HexMuted}>“{bark}”</color></i>");
        SetBody(sb.ToString());
    }

    private void SelectEntry(EntryInfo info, Image row)
    {
        if (row != null) Highlight(row);
        SetFightTarget(null);
        SetArt(!string.IsNullOrEmpty(info.icon) ? RouteIcons.Get(info.icon, 256) : null, info.color, info.color);
        detailTitle.text = $"<color=#{ColorUtility.ToHtmlStringRGB(info.color)}>{info.title}</color>";
        SetBody(info.body);
    }

    private static IEnumerable<EnemyTraitEntry> Traits(EnemyData e)
    {
        if (e.trait != EnemyTrait.None && e.traitAmount > 0) yield return new EnemyTraitEntry { trait = e.trait, amount = e.traitAmount };
        if (e.extraTraits == null) yield break;
        foreach (EnemyTraitEntry x in e.extraTraits)
            if (x != null && x.trait != EnemyTrait.None && x.amount > 0) yield return x;
    }

    private static string ResistText(DiceDetail d, Resistance r)
    {
        string name = $"<color={DiceInfo.ColorHex(d)}>{DiceInfo.Name(d)}</color>";
        switch (r)
        {
            case Resistance.Weak:  return $"{name} <color={UITheme.HexTension}>허점 x1.5</color>";
            case Resistance.Fatal: return $"{name} <color={UITheme.HexEnemy}>급소 x2.0</color>";
            default:               return $"{name} <color={UITheme.HexMuted}>보통</color>";
        }
    }

    private const float ArtH = 220f, ArtMaxW = 300f, ArtPad = 10f;

    private void SetArt(Sprite s, Color frame) { SetArt(s, frame, Color.white); }

    private void SetArt(Sprite s, Color frame, Color tint)
    {
        detailArt.enabled = s != null;
        detailArt.sprite = s;
        detailArt.color = tint;
        detailFrame.color = UITheme.Alpha(frame, 0.18f);
        Vector2 art = Fit(s, ArtMaxW - ArtPad * 2f, ArtH - ArtPad * 2f);
        Vector2 box = art + Vector2.one * ArtPad * 2f;
        detailFrame.rectTransform.sizeDelta = box;
        // 이름: 그림 틀 오른쪽 남은 폭 (틀 높이 가운데에)
        RectTransform t = detailTitle.rectTransform;
        t.anchoredPosition = new Vector2(20f + box.x + 24f, -20f);
        t.sizeDelta = new Vector2(758f - (20f + box.x + 24f) - 20f, box.y);
    }

    private ScrollRect detailScroll;
    private void SetBody(string text)
    {
        detailBody.text = text;
        if (detailScroll != null) detailScroll.verticalNormalizedPosition = 1f;
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private static CompendiumPanel Build(Transform parent)
    {
        Vector2 center = new Vector2(0.5f, 0.5f), top = new Vector2(0.5f, 1f), topLeft = new Vector2(0f, 1f);

        Image dim = UIBuilder.Panel("CompendiumDim", parent, UITheme.Scrim, false);
        dim.sprite = null;
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        CompendiumPanel panel = dim.gameObject.AddComponent<CompendiumPanel>();

        Image window = UIBuilder.Panel("Window", dim.transform, UITheme.Window);
        UIBuilder.Place(window.rectTransform, center, center, center, Vector2.zero, new Vector2(1640f, 940f));
        UITheme.Elevate(window, 0.7f);
        UIPop.Ensure(window.gameObject, 0.95f, 0.16f);

        Text title = UIBuilder.Label("Title", window.transform, "사전", 38, UITheme.Brass, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, topLeft, topLeft, topLeft, new Vector2(36f, -24f), new Vector2(600f, 56f));

        // 탭
        Button TabButton(string name, string label, int index, Tab t)
        {
            Button b = UIBuilder.Button(name, window.transform, label, UITheme.InkSolid, 22);
            UIBuilder.Place((RectTransform)b.transform, topLeft, topLeft, topLeft, new Vector2(36f + index * 196f, -92f), new Vector2(188f, 48f));
            b.onClick.AddListener(() => panel.ShowTab(t));
            return b;
        }
        panel.tabCards = TabButton("TabCards", "태엽판", 0, Tab.Cards);
        panel.tabEnemies = TabButton("TabEnemies", "적", 1, Tab.Enemies);
        panel.tabItems = TabButton("TabItems", "부품", 2, Tab.Items);
        panel.tabGimmicks = TabButton("TabGimmicks", "기믹", 3, Tab.Gimmicks);

        // 태엽판 거르기
        RectTransform filters = UIBuilder.Rect("Filters", window.transform);
        UIBuilder.Place(filters, topLeft, topLeft, topLeft, new Vector2(36f, -152f), new Vector2(420f, 40f));
        panel.filterRow = filters.gameObject;
        string[] names = { "전체", "내 태엽판", "적의 태엽판" };
        for (int i = 0; i < names.Length; i++)
        {
            int idx = i;
            Button f = UIBuilder.Button("Filter" + i, filters, names[i], UITheme.InkSolid, 18);
            UIBuilder.Place((RectTransform)f.transform, topLeft, topLeft, topLeft, new Vector2(i * 140f, 4f), new Vector2(132f, 48f));
            f.onClick.AddListener(() => { panel.filter = (CardFilter)idx; panel.ShowTab(Tab.Cards); });
            panel.filterButtons.Add(f);
        }

        panel.countText = UIBuilder.Label("Count", window.transform, "", 18, UITheme.TextMuted, TextAnchor.MiddleRight);
        UIBuilder.Place(panel.countText.rectTransform, topLeft, topLeft, topLeft, new Vector2(520f, -32f), new Vector2(308f, 40f));

        // 왼쪽 목록
        Image listFrame = UIBuilder.Panel("List", window.transform, UITheme.Alpha(Color.black, 0.25f));
        UIBuilder.Place(listFrame.rectTransform, topLeft, topLeft, topLeft, new Vector2(36f, -200f), new Vector2(792f, 652f));
        listFrame.raycastTarget = true;
        RectTransform viewport = UIBuilder.Rect("Viewport", listFrame.transform);
        UIBuilder.Stretch(viewport, 8f);
        viewport.gameObject.AddComponent<RectMask2D>();
        panel.listContent = UIBuilder.Rect("Content", viewport);
        panel.listContent.anchorMin = new Vector2(0f, 1f);
        panel.listContent.anchorMax = Vector2.one;
        panel.listContent.pivot = new Vector2(0.5f, 1f);
        panel.listContent.anchoredPosition = Vector2.zero;
        panel.listContent.sizeDelta = Vector2.zero;
        VerticalLayoutGroup v = panel.listContent.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8f;
        v.padding = new RectOffset(0, 10, 0, 0);
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        ContentSizeFitter fit = panel.listContent.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        panel.listScroll = listFrame.gameObject.AddComponent<ScrollRect>();
        panel.listScroll.viewport = viewport;
        panel.listScroll.content = panel.listContent;
        panel.listScroll.horizontal = false;
        panel.listScroll.movementType = ScrollRect.MovementType.Clamped;
        panel.listScroll.scrollSensitivity = 40f;

        // 오른쪽 자세히: 그림 + 이름 + 설명(스크롤)
        Image detail = UIBuilder.Panel("Detail", window.transform, UITheme.Alpha(Color.black, 0.25f));
        UIBuilder.Place(detail.rectTransform, topLeft, topLeft, topLeft, new Vector2(848f, -152f), new Vector2(760f, 700f));

        panel.detailFrame = UIBuilder.Panel("ArtFrame", detail.transform, UITheme.Alpha(Color.white, 0.1f));
        UIBuilder.Place(panel.detailFrame.rectTransform, topLeft, topLeft, topLeft, new Vector2(20f, -20f), new Vector2(220f, 220f));
        panel.detailArt = UIBuilder.Panel("Art", panel.detailFrame.transform, Color.white, false);
        panel.detailArt.type = Image.Type.Simple;
        panel.detailArt.preserveAspect = true;
        panel.detailArt.raycastTarget = false;
        UIBuilder.Stretch(panel.detailArt.rectTransform, 12f);

        panel.detailTitle = UIBuilder.Label("Name", detail.transform, "", 34, UITheme.TextMain, TextAnchor.MiddleLeft);
        panel.detailTitle.supportRichText = true;
        panel.detailTitle.fontStyle = FontStyle.Bold;
        panel.detailTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIBuilder.Place(panel.detailTitle.rectTransform, topLeft, topLeft, topLeft, new Vector2(260f, -20f), new Vector2(480f, 220f));

        RectTransform dView = UIBuilder.Rect("BodyView", detail.transform);
        dView.anchorMin = Vector2.zero;
        dView.anchorMax = Vector2.one;
        dView.offsetMin = new Vector2(24f, 16f);
        dView.offsetMax = new Vector2(-20f, -256f);
        dView.gameObject.AddComponent<RectMask2D>();
        Image dHit = dView.gameObject.AddComponent<Image>();
        dHit.color = Color.clear;   // 빈 곳에서도 휠이 먹게
        RectTransform dContent = UIBuilder.Rect("Body", dView);
        dContent.anchorMin = new Vector2(0f, 1f);
        dContent.anchorMax = Vector2.one;
        dContent.pivot = new Vector2(0.5f, 1f);
        dContent.anchoredPosition = Vector2.zero;
        dContent.sizeDelta = Vector2.zero;
        panel.detailBody = dContent.gameObject.AddComponent<Text>();
        panel.detailBody.font = UITheme.BodyFont;
        panel.detailBody.fontSize = 20;
        panel.detailBody.lineSpacing = 1.15f;
        panel.detailBody.color = UITheme.TextMain;
        panel.detailBody.supportRichText = true;
        panel.detailBody.alignment = TextAnchor.UpperLeft;
        panel.detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        panel.detailBody.verticalOverflow = VerticalWrapMode.Overflow;
        panel.detailBody.raycastTarget = false;
        dContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        panel.detailScroll = dView.gameObject.AddComponent<ScrollRect>();
        panel.detailScroll.viewport = dView;
        panel.detailScroll.content = dContent;
        panel.detailScroll.horizontal = false;
        panel.detailScroll.movementType = ScrollRect.MovementType.Clamped;
        panel.detailScroll.scrollSensitivity = 40f;

        // 찾기: 왼쪽에 검색 칸, 오른쪽 자리에 키워드 판
        panel.searchBox = SearchBox.Create(window.transform, s => { panel.searchText = s; panel.Rebuild(); });
        panel.keywordButton = UIBuilder.Button("KeywordButton", window.transform, "키워드와 정렬", UITheme.InkSolid, 22);
        UIBuilder.Place((RectTransform)panel.keywordButton.transform, topLeft, topLeft, topLeft, new Vector2(848f, -92f), new Vector2(232f, 48f));
        panel.keywordButton.onClick.AddListener(() => { panel.ShowKeywords(!panel.keywordRoot.activeSelf); });
        Image keywordBg = UIBuilder.Panel("KeywordPanel", window.transform, UITheme.Alpha(UITheme.Window, 1f));   // 뒤의 설명이 비치지 않게
        UIBuilder.Place(keywordBg.rectTransform, topLeft, topLeft, topLeft, new Vector2(848f, -152f), new Vector2(DetailW, 700f));
        keywordBg.raycastTarget = true;
        panel.keywordRoot = keywordBg.gameObject;
        RectTransform keywordIn = UIBuilder.Rect("Inner", keywordBg.transform);
        UIBuilder.Stretch(keywordIn, KeywordPad);
        panel.keywords = KeywordPanel.Create(keywordIn, panel.Rebuild);
        panel.keywordRoot.SetActive(false);

        // 아래: 안내 + 닫기
        Vector2 bottom = new Vector2(0.5f, 0f);
        Text hint = UIBuilder.Label("Hint", window.transform, "", 18, UITheme.TextDim, TextAnchor.MiddleLeft);
        UIBuilder.Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 28f), new Vector2(800f, 32f));
        Button close = UIBuilder.Button("Close", window.transform, "닫기 (Esc)", UITheme.BrassFill, 20);
        UITheme.StyleButton(close, true, 20);
        UIBuilder.Place((RectTransform)close.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 24f), new Vector2(200f, 48f));
        close.onClick.AddListener(Close);

        // 디버그 전용: 보고 있는 적과 시험 전투 (SetFightTarget이 보이고 숨긴다)
        Button fight = UIBuilder.Button("DebugFight", window.transform, "이 적과 싸우기 (디버그)", UITheme.InkSolid, 20);
        UIBuilder.Place((RectTransform)fight.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-256f, 24f), new Vector2(300f, 48f));
        fight.onClick.AddListener(panel.FightSelected);
        fight.gameObject.SetActive(false);
        panel.fightButton = fight;

        return panel;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
