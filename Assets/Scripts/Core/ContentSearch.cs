using System;
using System.Collections.Generic;
using System.Text;

/// <summary>무엇을 찾는가</summary>
public enum SearchKind { Cards, Enemies }

/// <summary>키워드 하나 (묶음 / 이름). 고르는 단추 하나가 된다</summary>
public class SearchTag
{
    public string group, label;
    public int rank;   // 묶음 안에서의 순서
    public string Key { get { return group + "/" + label; } }
}

/// <summary>찾을 수 있는 것 하나 (태엽판 또는 적)</summary>
public class SearchEntry
{
    public object item;        // 부른 쪽이 돌려받을 것
    public string name;
    public bool custom;        // 직접 만든 것
    public int grade;          // 태엽판 = 등급, 적 = 일반 · 강적 · 보스
    public int number;         // 태엽판 = 기력, 적 = 체력
    public int order;          // 적: 나오는 차례
    public string place = "";  // 적: 처음 나오는 장
    public readonly List<SearchTag> tags = new List<SearchTag>();
    internal string text = "", initials = "";

    internal void Tag(string group, string label, int rank)
    {
        if (string.IsNullOrEmpty(label) || tags.Exists(t => t.group == group && t.label == label)) return;
        tags.Add(new SearchTag { group = group, label = label, rank = rank });
    }

    /// <summary>이 묶음의 키워드를 쉼표로 (목록 줄에 붙인다)</summary>
    public string Labels(string group, int max = 4)
    {
        List<SearchTag> list = tags.FindAll(t => t.group == group);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < list.Count && i < max; i++) sb.Append(i > 0 ? ", " : "").Append(list[i].label);
        if (list.Count > max) sb.Append(" …");
        return sb.ToString();
    }
}

/// <summary>찾는 조건: 글자 · 고른 키워드 · 정렬</summary>
public class SearchQuery
{
    public string text = "";
    public int sort;
    public readonly HashSet<string> picked = new HashSet<string>();
}

/// <summary>찾은 것 하나. header = 정렬 묶음이 여기서 바뀐다 (목록의 소제목), 아니면 null</summary>
public struct SearchHit
{
    public SearchEntry entry;
    public string header;
}

/// <summary>
/// 태엽판 · 적 찾기 — 사전(CompendiumPanel)과 편집기(ContentEditor)가 같이 쓴다.
///   키워드: 같은 묶음에서 여럿 고르면 그중 하나라도, 다른 묶음끼리는 모두 맞아야 한다 → (정밀 또는 걸작)이면서 (녹)
///   글자:   띄어 쓴 낱말이 모두 들어 있어야 한다. 태엽판은 이름 · 설명 · 키워드, 적은 이름 · 별명 · 키워드에서 찾는다 (설명까지 보면 거의 다 걸린다). 이름은 첫소리로도 찾는다 (ㄴㅅ → 녹슨)
///   정렬:   묶음이 바뀌는 자리마다 소제목을 준다
/// </summary>
public static class ContentSearch
{
    public const string Rarity = "등급", Cost = "기력", Cell = "칸", Nature = "성질", Owner = "쓰는 이", Effect = "효과";
    public const string Rank = "종류", Place = "나오는 곳", Behavior = "행동", Trait = "특성", Weak = "약점", Uses = "쓰는 효과";
    public const string Mine = "직접 만든 것";
    private const string EnemyOwner = "적", NoKeyword = "키워드 없음";

    private static readonly string[] CardGroups = { Rarity, Cost, Cell, Nature, Owner, Effect };
    private static readonly string[] EnemyGroups = { Rank, Place, Behavior, Trait, Weak, Uses };
    private static readonly string[] CardSorts = { "등급순", "기력순", "키워드순", "이름순" };
    private static readonly string[] EnemySorts = { "나오는 순", "체력순", "키워드순", "이름순" };
    private const int SortMain = 0, SortNumber = 1, SortKeyword = 2, SortName = 3;

    public static string[] Groups(SearchKind k) { return k == SearchKind.Cards ? CardGroups : EnemyGroups; }
    public static string[] Sorts(SearchKind k) { return k == SearchKind.Cards ? CardSorts : EnemySorts; }

    // ─────────────────────────── 태엽판 ───────────────────────────

    public static SearchEntry Of(CardData c, object item = null)
    {
        SearchEntry e = Card(c.cardName, c.rarity, c.cost, c.requireTension, c.exhaust, c.innate, c.instant, c.cardDescription, c.instantEffects);
        e.item = item ?? c;
        if (!c.instant && c.diceList != null)
            foreach (DiceData d in c.diceList)
                if (d != null) AddDie(e, d.diceDetail, d.effects);
        ReadStory();
        if (cardOwners.TryGetValue(c, out List<string> who))
            foreach (string w in who)
                e.Tag(Owner, w, w == EnemyOwner ? 100 : CharacterData.All.FindIndex(x => x.characterName == w));
        return Finish(e);
    }

    public static SearchEntry Of(CustomCard c, object item = null)
    {
        SearchEntry e = Card(c.name, c.rarity, c.cost, c.requireTension, c.exhaust, c.innate, c.instant, c.description, c.instantEffects);
        e.item = item ?? c;
        e.custom = true;
        if (!c.instant) foreach (CustomDie d in c.dice) AddDie(e, d.detail, d.effects);
        e.Tag(Owner, Mine, 200);
        return Finish(e);
    }

    private static SearchEntry Card(string name, CardRarity rarity, int cost, int tension, bool exhaust, bool innate, bool instant, string description, List<DiceEffect> instantEffects)
    {
        SearchEntry e = new SearchEntry { name = name ?? "", grade = (int)rarity, number = cost, text = description ?? "" };
        e.Tag(Rarity, DiceInfo.RarityName(rarity), (int)rarity);
        e.Tag(Cost, cost >= 4 ? "4 이상" : cost.ToString(), Math.Min(cost, 4));
        if (instant) { e.Tag(Nature, "즉발", 0); AddEffects(e, instantEffects, Effect); }
        if (exhaust) e.Tag(Nature, "소멸", 1);
        if (innate) e.Tag(Nature, "선천", 2);
        if (tension > 0) e.Tag(Nature, "장력 필요", 3);
        return e;
    }

    private static void AddDie(SearchEntry e, DiceDetail detail, List<DiceEffect> effects)
    {
        e.Tag(Cell, DiceInfo.Name(detail), (int)detail);
        AddEffects(e, effects, Effect);
    }

    private static void AddEffects(SearchEntry e, List<DiceEffect> effects, string group)
    {
        if (effects == null) return;
        foreach (DiceEffect fx in effects)
        {
            if (fx == null) continue;
            e.Tag(group, DiceInfo.EffectName(fx.effect), (int)fx.effect);
            if (group == Effect) e.text += " " + fx.Describe();
        }
    }

    // ─────────────────────────── 적 ───────────────────────────

    public static SearchEntry Of(EnemyData d, object item = null)
    {
        SearchEntry e = Enemy(d.enemyName, d.maxHp, d.behavior, d.trait, d.traitAmount, d.extraTraits, d.resistance);
        e.item = item ?? d;
        if (d.nicknames != null) e.text += " " + string.Join(" ", d.nicknames);
        if (d.deck != null)
            foreach (CardData c in d.deck)
                if (c != null) AddDeckCard(e, c);

        ReadStory();
        if (enemyPlaces.TryGetValue(d, out EnemyPlace p))
        {
            e.order = p.order;
            e.grade = p.boss ? 2 : p.elite ? 1 : 0;
            e.place = p.labels[0];
            for (int i = 0; i < p.labels.Count; i++) e.Tag(Place, p.labels[i], p.ranks[i]);
            e.Tag(Rank, p.boss ? "보스" : p.elite ? "강적" : "일반", e.grade);
        }
        else e.order = int.MaxValue;
        return Finish(e);
    }

    public static SearchEntry Of(CustomEnemy d, object item = null)
    {
        SearchEntry e = Enemy(d.name, d.maxHp, d.behavior, d.trait, d.traitAmount, d.extraTraits, d.resistance);
        e.item = item ?? d;
        e.custom = true;
        e.order = -1;
        e.place = Mine;
        e.text += " " + d.nicknames;
        foreach (string r in d.deck)
        {
            CardData b = CustomContent.FindBuiltinCard(r);
            if (b != null) { AddDeckCard(e, b); continue; }
            CustomCard c = CustomContent.FindCard(r);
            if (c == null) continue;
            if (c.instant) AddEffects(e, c.instantEffects, Uses);
            else foreach (CustomDie die in c.dice) AddEffects(e, die.effects, Uses);
        }
        e.Tag(Rank, Mine, 10);
        return Finish(e);
    }

    private static SearchEntry Enemy(string name, int hp, EnemyBehavior behavior, EnemyTrait trait, int amount, List<EnemyTraitEntry> extra, ResistanceSet r)
    {
        SearchEntry e = new SearchEntry { name = name ?? "", number = hp };
        string b = EnemyTypeInfo.Name(behavior);
        e.Tag(Behavior, b.Length > 0 ? b : "무작위", (int)behavior);
        void AddTrait(EnemyTrait t, int n)
        {
            if (t == EnemyTrait.None || n <= 0) return;
            e.Tag(Trait, EnemyTypeInfo.Name(t), (int)t);
        }
        AddTrait(trait, amount);
        if (extra != null) foreach (EnemyTraitEntry x in extra) if (x != null) AddTrait(x.trait, x.amount);
        if (r != null)
        {
            if (r.slash != Resistance.Normal) e.Tag(Weak, DiceInfo.Name(DiceDetail.Slash), 0);
            if (r.thrust != Resistance.Normal) e.Tag(Weak, DiceInfo.Name(DiceDetail.Thrust), 1);
            if (r.blunt != Resistance.Normal) e.Tag(Weak, DiceInfo.Name(DiceDetail.Blunt), 2);
        }
        return e;
    }

    private static void AddDeckCard(SearchEntry e, CardData c)
    {
        if (c.instant) AddEffects(e, c.instantEffects, Uses);
        else if (c.diceList != null) foreach (DiceData die in c.diceList) if (die != null) AddEffects(e, die.effects, Uses);
    }

    // ─────────────────────────── 이야기에서 모은 것: 누가 쓰는가 · 어디에 나오는가 ───────────────────────────

    private class EnemyPlace
    {
        public int order;
        public bool elite, boss;
        public readonly List<string> labels = new List<string>();
        public readonly List<int> ranks = new List<int>();
    }

    private static StoryData storyRead;
    private static Dictionary<CardData, List<string>> cardOwners = new Dictionary<CardData, List<string>>();
    private static Dictionary<EnemyData, EnemyPlace> enemyPlaces = new Dictionary<EnemyData, EnemyPlace>();

    private static void ReadStory()
    {
        StoryData story = GameManager.Instance != null ? GameManager.Instance.story : null;
        if (story == null || story == storyRead) return;
        storyRead = story;
        cardOwners = new Dictionary<CardData, List<string>>();
        enemyPlaces = new Dictionary<EnemyData, EnemyPlace>();

        void Own(IEnumerable<CardData> cards, string who)
        {
            if (cards == null) return;
            foreach (CardData c in cards)
            {
                if (c == null) continue;
                if (!cardOwners.TryGetValue(c, out List<string> list)) cardOwners[c] = list = new List<string>();
                if (!list.Contains(who)) list.Add(who);
            }
        }
        foreach (CharacterData ch in CharacterData.All)
        {
            Own(ch.startingDeck != null && ch.startingDeck.Count > 0 ? ch.startingDeck : story.startingDeck, ch.characterName);
            Own(ch.rewardCards, ch.characterName);
            if (ch.exclusivePool) continue;
            Own(story.rewardPool, ch.characterName);
            foreach (ChapterData c in story.chapters) if (c != null) Own(c.rewardCards, ch.characterName);
        }

        void Stage(BattleStageData s, int rank, string label, bool elite, bool boss)
        {
            if (s == null || s.enemies == null) return;
            foreach (EnemySpawnInfo spawn in s.enemies)
            {
                EnemyData e = spawn != null ? spawn.enemy : null;
                if (e == null) continue;
                Own(e.deck, EnemyOwner);
                if (!enemyPlaces.TryGetValue(e, out EnemyPlace p)) enemyPlaces[e] = p = new EnemyPlace { order = rank };
                p.elite |= elite;
                p.boss |= boss;
                if (p.labels.Contains(label)) continue;
                p.labels.Add(label);
                p.ranks.Add(rank);
            }
        }
        for (int i = 0; i < story.chapters.Count; i++)
        {
            ChapterData ch = story.chapters[i];
            if (ch == null) continue;
            string title = string.IsNullOrEmpty(ch.chapterTitle) ? $"{i + 1}장" : ch.chapterTitle;
            int dot = title.IndexOf('.');
            string label = dot > 0 ? title.Substring(0, dot) : title;   // "1장. 뒷골목의 이빨" → "1장"
            Stage(ch.battle, i, label, false, true);
            if (ch.routeFights != null) foreach (BattleStageData s in ch.routeFights) Stage(s, i, label, false, false);
            if (ch.routeElites != null) foreach (BattleStageData s in ch.routeElites) Stage(s, i, label, true, false);
            if (ch.endlessBosses != null) foreach (BattleStageData s in ch.endlessBosses) Stage(s, 100, "무한 모드", false, true);
        }
    }

    // ─────────────────────────── 찾기 ───────────────────────────

    /// <summary>이 목록에서 고를 수 있는 키워드 (묶음 차례대로). 고를 것이 하나뿐인 묶음은 뺀다</summary>
    public static List<KeyValuePair<string, List<SearchTag>>> Options(SearchKind kind, List<SearchEntry> entries)
    {
        List<KeyValuePair<string, List<SearchTag>>> all = new List<KeyValuePair<string, List<SearchTag>>>();
        foreach (string g in Groups(kind))
        {
            List<SearchTag> list = new List<SearchTag>();
            foreach (SearchEntry e in entries)
                foreach (SearchTag t in e.tags)
                    if (t.group == g && !list.Exists(x => x.label == t.label)) list.Add(t);
            if (list.Count < 2) continue;
            list.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : string.CompareOrdinal(a.label, b.label));
            all.Add(new KeyValuePair<string, List<SearchTag>>(g, list));
        }
        return all;
    }

    public static List<SearchHit> Find(SearchKind kind, List<SearchEntry> entries, SearchQuery q)
    {
        string[] words = Words(q.text);
        Dictionary<string, List<string>> need = new Dictionary<string, List<string>>();
        foreach (string key in q.picked)
        {
            string g = key.Substring(0, key.IndexOf('/'));
            if (!need.TryGetValue(g, out List<string> keys)) need[g] = keys = new List<string>();
            keys.Add(key);
        }

        List<SearchEntry> found = new List<SearchEntry>();
        foreach (SearchEntry e in entries)
        {
            bool ok = Matches(e, words);
            foreach (KeyValuePair<string, List<string>> n in need)
                ok = ok && e.tags.Exists(t => t.group == n.Key && n.Value.Contains(t.Key));
            if (ok) found.Add(e);
        }
        Sort(kind, found, q.sort, q.picked);

        List<SearchHit> hits = new List<SearchHit>();
        string last = null;
        foreach (SearchEntry e in found)
        {
            string h = Header(kind, e, q.sort, q.picked);
            hits.Add(new SearchHit { entry = e, header = h != last ? h : null });
            last = h;
        }
        return hits;
    }

    private static void Sort(SearchKind kind, List<SearchEntry> list, int sort, HashSet<string> picked)
    {
        Dictionary<SearchEntry, int> at = new Dictionary<SearchEntry, int>();   // 같은 것끼리는 원래 차례대로
        for (int i = 0; i < list.Count; i++) at[list[i]] = i;
        list.Sort((a, b) =>
        {
            int r = 0;
            if (sort == SortKeyword)
            {
                SearchTag x = Main(kind, a, picked), y = Main(kind, b, picked);
                r = KeywordRank(x).CompareTo(KeywordRank(y));
                if (r == 0 && x != null && y != null) r = string.CompareOrdinal(x.label, y.label);
            }
            else if (sort == SortNumber) r = a.number.CompareTo(b.number);
            if (sort != SortName)
            {
                if (r == 0) r = a.order.CompareTo(b.order);      // 태엽판은 늘 0
                if (r == 0) r = a.grade.CompareTo(b.grade);
                if (r == 0 && kind == SearchKind.Cards) r = a.number.CompareTo(b.number);
            }
            if (r == 0) r = string.CompareOrdinal(a.name, b.name);
            return r != 0 ? r : at[a].CompareTo(at[b]);
        });
    }

    /// <summary>덱(참조 목록)을 정렬한다. 찾을 수 없는 태엽판은 맨 뒤로</summary>
    public static void SortCardRefs(List<string> refs, int sort)
    {
        List<SearchEntry> list = new List<SearchEntry>();
        List<string> lost = new List<string>();
        foreach (string r in refs)
        {
            CardData b = CustomContent.FindBuiltinCard(r);
            CustomCard c = b == null ? CustomContent.FindCard(r) : null;
            if (b != null) list.Add(Of(b, r));
            else if (c != null) list.Add(Of(c, r));
            else lost.Add(r);
        }
        Sort(SearchKind.Cards, list, sort, null);
        refs.Clear();
        foreach (SearchEntry e in list) refs.Add((string)e.item);
        refs.AddRange(lost);
    }

    /// <summary>키워드순에서 대표 키워드: 고른 키워드가 있으면 그것, 아니면 첫 번째. 적은 특성이 먼저, 없으면 행동</summary>
    private static SearchTag Main(SearchKind kind, SearchEntry e, HashSet<string> picked)
    {
        string g = kind == SearchKind.Cards ? Effect : Trait;
        SearchTag tag = picked != null ? e.tags.Find(t => t.group == g && picked.Contains(t.Key)) : null;
        if (tag == null) tag = e.tags.Find(t => t.group == g);
        return tag != null || kind == SearchKind.Cards ? tag : e.tags.Find(t => t.group == Behavior);
    }

    private static int KeywordRank(SearchTag t)
    {
        return t == null ? int.MaxValue : t.group == Behavior ? 1000 + t.rank : t.rank;
    }

    private static string Header(SearchKind kind, SearchEntry e, int sort, HashSet<string> picked)
    {
        if (sort == SortKeyword) { SearchTag t = Main(kind, e, picked); return t != null ? t.label : NoKeyword; }
        if (kind == SearchKind.Cards)
            return sort == SortMain ? DiceInfo.RarityName((CardRarity)e.grade) : sort == SortNumber ? $"기력 {e.number}" : null;
        return sort == SortMain ? e.place : null;
    }

    // ─────────────────────────── 글자 ───────────────────────────

    /// <summary>찾는 글을 낱말로 나눈다</summary>
    public static string[] Words(string text)
    {
        return string.IsNullOrWhiteSpace(text) ? new string[0] : text.ToLowerInvariant().Split(new[] { ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>글 한 덩어리에 낱말이 모두 들어 있는가 (부품 · 기믹처럼 키워드가 없는 것)</summary>
    public static bool Contains(string haystack, string[] words)
    {
        foreach (string w in words) if (haystack.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0) return false;
        return true;
    }

    private static SearchEntry Finish(SearchEntry e)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(e.name).Append(' ').Append(e.name.Replace(" ", "")).Append(' ').Append(e.text);
        foreach (SearchTag t in e.tags) sb.Append(' ').Append(t.label);
        e.text = sb.ToString().ToLowerInvariant();
        e.initials = Initials(e.name.Replace(" ", ""));
        return e;
    }

    private static bool Matches(SearchEntry e, string[] words)
    {
        foreach (string w in words)
            if (e.text.IndexOf(w, StringComparison.Ordinal) < 0 && !(AllInitials(w) && e.initials.IndexOf(w, StringComparison.Ordinal) >= 0)) return false;
        return true;
    }

    private const string FirstSounds = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";

    private static string Initials(string s)
    {
        StringBuilder sb = new StringBuilder(s.Length);
        foreach (char c in s) sb.Append(c >= '가' && c <= '힣' ? FirstSounds[(c - '가') / 588] : char.ToLowerInvariant(c));
        return sb.ToString();
    }

    private static bool AllInitials(string w)
    {
        foreach (char c in w) if (FirstSounds.IndexOf(c) < 0) return false;
        return true;
    }
}
