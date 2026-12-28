using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// ─────────────────────────── 저장 형식 (JSON) ───────────────────────────
// 편집기(ContentEditor)에서 만든 태엽판 · 적 · 무대 · 대전 덱. persistentDataPath/custom_content.json 하나에 모두 담는다.
// 다른 것을 가리킬 때는 문자열 참조를 쓴다: "b:<에셋 이름>" = 게임에 들어 있는 것, "c:<id>" = 직접 만든 것.

[Serializable]
public class CustomDie
{
    public DiceType type = DiceType.Attack;
    public DiceDetail detail = DiceDetail.Slash;
    public int min = 2, max = 5;
    public List<DiceEffect> effects = new List<DiceEffect>();
}

[Serializable]
public class CustomCard
{
    public string id;
    public string name = "새 태엽판";
    public CardRarity rarity = CardRarity.Scrap;
    public int cost = 1;
    public int requireTension;
    public bool exhaust, innate, instant;
    public string description = "";
    public List<CustomDie> dice = new List<CustomDie>();
    public List<DiceEffect> instantEffects = new List<DiceEffect>();
}

/// <summary>부품 조립 3D 적의 부품 하나 (좌표는 적 기준: 앞 = -X = 플레이어 쪽, 위 = +Y, 카메라 쪽 = -Z)</summary>
[Serializable]
public class CustomPart
{
    public PartShape shape = PartShape.Box;
    public PartGroup group = PartGroup.Body;
    public PartFinish finish = PartFinish.Matte;
    public Vector3 pos = new Vector3(0f, 1f, 0f);
    public Vector3 rot = Vector3.zero;
    public Vector3 scale = new Vector3(0.5f, 0.5f, 0.5f);
    public Color color = new Color(0.7f, 0.55f, 0.35f);

    public CustomPart Clone() { return (CustomPart)MemberwiseClone(); }
}

public enum PartShape { Box, Sphere, Cylinder, Capsule }
/// <summary>부품이 어느 마디에 붙어 움직이는가 (무기는 앞팔을 따라간다)</summary>
public enum PartGroup { Body, Head, FrontArm, BackArm, Weapon }
public enum PartFinish { Matte, Glossy, Metal, Glow }

/// <summary>적의 외형: 2D(자동 그림 · PNG) 또는 3D(기존 모델 · 부품 조립)</summary>
public enum CustomLook { Auto2D, Png2D, Model3D, Parts3D }

[Serializable]
public class CustomEnemy
{
    public string id;
    public string name = "새 적";
    public string nicknames = "";          // 쉼표로 나눈 별명
    public int maxHp = 40;
    public int actions = 1;
    public EnemyBehavior behavior = EnemyBehavior.Random;
    public EnemyTrait trait = EnemyTrait.None;
    public int traitAmount = 1;
    public List<EnemyTraitEntry> extraTraits = new List<EnemyTraitEntry>();
    public ResistanceSet resistance = new ResistanceSet();
    public List<string> deck = new List<string>();
    public string barks = "", attackBarks = "", hurtBarks = "", deathBarks = "";   // '/'로 나눈 대사

    public CustomLook look = CustomLook.Auto2D;
    public string archetype = "";          // 2D 자동 그림의 생김새 (빈칸 = 이름으로)
    public Color tint = new Color(0.8f, 0.3f, 0.25f);
    public string png = "";                // 그림 폴더의 PNG 파일 이름
    public float spriteHeight = 2f;
    public string model = "";              // 기존 3D 모델 (프리팹 이름)
    public float modelScale = 1f;
    public List<CustomPart> parts = new List<CustomPart>();
    public float partsScale = 1f;
}

[Serializable]
public class CustomSpawn
{
    public string enemy = "";
    public float x = 3.6f, z = 0.2f;
}

[Serializable]
public class CustomStage
{
    public string id;
    public string name = "새 무대";
    public BackdropType backdrop = BackdropType.Alley;
    public int variant = -1;
    public List<CustomSpawn> enemies = new List<CustomSpawn>();
    public bool customDeck;
    public List<string> deck = new List<string>();
}

/// <summary>대전에 들고 가는 덱: 캐릭터 + 태엽판 목록 (멀티 → 대전 대기실에서 고른다)</summary>
[Serializable]
public class CustomDeck
{
    public string id;
    public string name = "새 덱";
    public string character = "";          // CharacterData.characterName (빈칸 = 첫 캐릭터)
    public List<string> cards = new List<string>();
}

[Serializable]
public class CustomLibrary
{
    public int version = 1;
    public List<CustomCard> cards = new List<CustomCard>();
    public List<CustomEnemy> enemies = new List<CustomEnemy>();
    public List<CustomStage> stages = new List<CustomStage>();
    public List<CustomDeck> decks = new List<CustomDeck>();
}

/// <summary>
/// 직접 만든 태엽판 · 적 · 무대 — 저장 · 불러오기, 게임에 들어 있는 것의 목록(참조용),
/// 그리고 시험 전투를 위해 실제 게임 데이터(CardData · EnemyData · BattleStageData)로 바꾸기.
/// </summary>
public static class CustomContent
{
    public const string BuiltinPrefix = "b:", CustomPrefix = "c:";

    public static string FilePath { get { return Path.Combine(SafeFile.Root, "custom_content.json"); } }
    /// <summary>2D 적 그림(PNG)을 넣는 폴더</summary>
    public static string ImageFolder { get { return Path.Combine(SafeFile.Root, "CustomImages"); } }

    private static CustomLibrary library;
    public static CustomLibrary Library
    {
        get
        {
            if (library == null) Load();
            return library;
        }
    }

    private static bool blocked;   // 못 읽은 파일을 치우지도 못했다: 그 위에 저장하지 않는다

    public static void Load()
    {
        blocked = false;
        library = Read(FilePath);
        if (library == null && File.Exists(FilePath))
        {
            // 못 읽은 파일을 빈 목록으로 덮어쓰지 않게 먼저 옆으로 치운다
            blocked = !SafeFile.SetAside(FilePath, ".broken");
            PauseMenu.Toast(blocked ? "직접 만든 자료를 읽지 못했다. 이번에는 저장하지 않는다."
                                    : "직접 만든 자료를 읽지 못했다. 원래 파일은 custom_content.json.broken으로 남겨 두었다.", 6f);
        }
        if (library == null) library = Read(FilePath + SafeFile.Backup);
        if (library == null) library = new CustomLibrary();
    }

    private static CustomLibrary Read(string path)
    {
        try { return File.Exists(path) ? JsonUtility.FromJson<CustomLibrary>(File.ReadAllText(path)) : null; }
        catch (Exception e) { Debug.LogWarning($"편집기: {path} 를 읽지 못했습니다 — {e.Message}"); return null; }
    }

    /// <summary>디스크에 닿았으면 true</summary>
    public static bool Save()
    {
        CustomLibrary lib = Library;
        return !blocked && SafeFile.Write(FilePath, JsonUtility.ToJson(lib, true));
    }

    public static string NewId() { return Guid.NewGuid().ToString("N").Substring(0, 12); }

    // ─────────────────────────── 게임에 들어 있는 것 (참조용 목록) ───────────────────────────

    public class BuiltinModel { public string key, label; public GameObject prefab; public Sprite portrait; }

    private static List<CardData> builtinCards;
    private static List<EnemyData> builtinEnemies;
    private static List<BuiltinModel> builtinModels;

    public static List<CardData> BuiltinCards { get { Catalog(); return builtinCards; } }
    public static List<EnemyData> BuiltinEnemies { get { Catalog(); return builtinEnemies; } }
    public static List<BuiltinModel> BuiltinModels { get { Catalog(); return builtinModels; } }

    private static void Catalog()
    {
        if (builtinCards != null && builtinCards.Count > 0) return;
        GameManager gm = GameManager.Instance;
        builtinCards = gm != null ? gm.CatalogCards() : new List<CardData>();
        builtinEnemies = gm != null ? gm.CatalogEnemies() : new List<EnemyData>();
        builtinCards.Sort((a, b) =>
        {
            int r = a.rarity.CompareTo(b.rarity);
            if (r != 0) return r;
            r = a.cost.CompareTo(b.cost);
            return r != 0 ? r : string.CompareOrdinal(a.cardName, b.cardName);
        });
        builtinModels = new List<BuiltinModel>();
        foreach (EnemyData e in builtinEnemies)
        {
            if (e.modelPrefab == null || builtinModels.Exists(m => m.key == e.modelPrefab.name)) continue;
            builtinModels.Add(new BuiltinModel { key = e.modelPrefab.name, label = e.enemyName, prefab = e.modelPrefab, portrait = e.sprite });
        }
    }

    public static string Ref(CardData c) { return BuiltinPrefix + c.name; }
    public static string Ref(EnemyData e) { return BuiltinPrefix + e.name; }
    public static string Ref(CustomCard c) { return CustomPrefix + c.id; }
    public static string Ref(CustomEnemy e) { return CustomPrefix + e.id; }

    public static CardData FindBuiltinCard(string r)
    {
        if (string.IsNullOrEmpty(r) || !r.StartsWith(BuiltinPrefix)) return null;
        string n = r.Substring(BuiltinPrefix.Length);
        return BuiltinCards.Find(c => c.name == n);
    }

    public static EnemyData FindBuiltinEnemy(string r)
    {
        if (string.IsNullOrEmpty(r) || !r.StartsWith(BuiltinPrefix)) return null;
        string n = r.Substring(BuiltinPrefix.Length);
        return BuiltinEnemies.Find(e => e.name == n);
    }

    public static CustomCard FindCard(string r)
    {
        if (string.IsNullOrEmpty(r) || !r.StartsWith(CustomPrefix)) return null;
        string id = r.Substring(CustomPrefix.Length);
        return Library.cards.Find(c => c.id == id);
    }

    public static CustomEnemy FindEnemy(string r)
    {
        if (string.IsNullOrEmpty(r) || !r.StartsWith(CustomPrefix)) return null;
        string id = r.Substring(CustomPrefix.Length);
        return Library.enemies.Find(e => e.id == id);
    }

    public static BuiltinModel FindModel(string key) { return BuiltinModels.Find(m => m.key == key); }

    /// <summary>목록 표시용 이름 (직접 만든 것은 ★)</summary>
    public static string CardName(string r)
    {
        CustomCard cc = FindCard(r);
        if (cc != null) return "★ " + cc.name;
        CardData cd = FindBuiltinCard(r);
        return cd != null ? cd.cardName : "(지워진 태엽판)";
    }

    public static string EnemyName(string r)
    {
        CustomEnemy ce = FindEnemy(r);
        if (ce != null) return "★ " + ce.name;
        EnemyData ed = FindBuiltinEnemy(r);
        return ed != null ? ed.enemyName : "(지워진 적)";
    }

    // ─────────────────────────── 2D 자동 그림의 생김새 ───────────────────────────
    // EnemyPainter는 이름에 든 낱말로 생김새를 고른다 — 그 낱말을 그대로 그림 이름으로 넘긴다

    public static readonly string[] Archetypes =
    {
        "", "병정", "인형", "시계공", "수도사", "종지기", "수문장", "신도", "딜러", "도박꾼", "거인", "그림자",
        "쥐", "박쥐", "사냥개", "벌레", "게", "망령", "뻐꾸기", "거머리", "종",
    };

    public static string ArchetypeLabel(string a) { return string.IsNullOrEmpty(a) ? "이름으로 (낯선 이)" : a; }

    public static string DrawName(CustomEnemy e)
    {
        return string.IsNullOrEmpty(e.archetype) ? (string.IsNullOrEmpty(e.name) ? "낯선 이" : e.name) : e.archetype;
    }

    // ─────────────────────────── PNG 그림 ───────────────────────────

    private static readonly Dictionary<string, Sprite> pngCache = new Dictionary<string, Sprite>();

    public static List<string> PngFiles()
    {
        List<string> list = new List<string>();
        try
        {
            if (!Directory.Exists(ImageFolder)) Directory.CreateDirectory(ImageFolder);
            foreach (string f in Directory.GetFiles(ImageFolder, "*.png")) list.Add(Path.GetFileName(f));
        }
        catch (Exception e) { Debug.LogWarning("편집기: 그림 폴더를 읽지 못했습니다 — " + e.Message); }
        list.Sort(string.CompareOrdinal);
        return list;
    }

    /// <summary>그림 폴더의 PNG를 발밑 가운데 기준 스프라이트로 (파일이 바뀌었으면 다시 읽는다)</summary>
    public static Sprite LoadPng(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        string path = Path.Combine(ImageFolder, file);
        if (!File.Exists(path)) return null;
        string key = file + "|" + File.GetLastWriteTimeUtc(path).Ticks;
        if (pngCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
        try
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(path))) return null;
            tex.filterMode = Mathf.Max(tex.width, tex.height) <= 256 ? FilterMode.Point : FilterMode.Bilinear;   // 작은 그림은 도트 그대로
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 64f);
            s.name = file;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            pngCache[key] = s;
            return s;
        }
        catch (Exception e) { Debug.LogWarning($"편집기: {file} 을(를) 읽지 못했습니다 — {e.Message}"); return null; }
    }

    // ─────────────────────────── 게임 데이터로 바꾸기 ───────────────────────────
    // 시험 전투를 시작할 때마다 새로 만든다 (편집한 내용이 바로 반영되게). 씬을 다시 불러도 남도록 DontUnloadUnusedAsset

    private static readonly Dictionary<string, CardData> builtCards = new Dictionary<string, CardData>();
    private static readonly Dictionary<string, EnemyData> builtEnemies = new Dictionary<string, EnemyData>();
    /// <summary>3D(기존 모델 크기 조절 · 부품 조립) 적의 외형 — 전투에서 적을 만들 때 SpawnLook이 본다</summary>
    private static readonly Dictionary<EnemyData, CustomEnemy> looks = new Dictionary<EnemyData, CustomEnemy>();

    /// <summary>새 시험 전투를 위해 지난번에 만든 것을 잊는다</summary>
    public static void ResetBuilt()
    {
        builtCards.Clear();
        builtEnemies.Clear();
        looks.Clear();
    }

    public static CardData ResolveCard(string r)
    {
        CardData b = FindBuiltinCard(r);
        if (b != null) return b;
        CustomCard c = FindCard(r);
        if (c == null) return null;
        if (builtCards.TryGetValue(c.id, out CardData done)) return done;
        CardData d = BuildCard(c);
        builtCards[c.id] = d;
        return d;
    }

    public static CardData BuildCard(CustomCard c)
    {
        CardData d = ScriptableObject.CreateInstance<CardData>();
        d.hideFlags = HideFlags.DontUnloadUnusedAsset;
        d.name = "custom_" + c.id;
        d.cardName = string.IsNullOrWhiteSpace(c.name) ? "이름 없는 태엽판" : c.name.Trim();
        d.rarity = c.rarity;
        d.cost = Mathf.Max(0, c.cost);
        d.requireTension = Mathf.Clamp(c.requireTension, 0, 3);
        d.exhaust = c.exhaust;
        d.innate = c.innate;
        d.instant = c.instant;
        d.cardDescription = c.description ?? "";
        d.instantEffects = new List<DiceEffect>();
        foreach (DiceEffect fx in c.instantEffects) d.instantEffects.Add(CopyEffect(fx));
        d.diceList = new List<DiceData>();
        if (!c.instant)
        {
            foreach (CustomDie die in c.dice)
            {
                DiceData dd = new DiceData
                {
                    diceType = die.type,
                    diceDetail = die.detail,
                    minRoll = Mathf.Max(0, Mathf.Min(die.min, die.max)),
                    maxRoll = Mathf.Max(die.min, die.max),
                    effects = new List<DiceEffect>(),
                };
                foreach (DiceEffect fx in die.effects) dd.effects.Add(CopyEffect(fx));
                List<string> lines = new List<string>();
                foreach (DiceEffect fx in dd.effects) lines.Add(fx.Describe());
                dd.diceEffectDescription = string.Join("\n", lines);
                d.diceList.Add(dd);
            }
        }
        return d;
    }

    private static DiceEffect CopyEffect(DiceEffect fx)
    {
        return new DiceEffect { trigger = fx.trigger, effect = fx.effect, amount = fx.amount, nextTurn = fx.nextTurn };
    }

    public static EnemyData ResolveEnemy(string r)
    {
        EnemyData b = FindBuiltinEnemy(r);
        if (b != null) return b;
        CustomEnemy c = FindEnemy(r);
        if (c == null) return null;
        if (builtEnemies.TryGetValue(c.id, out EnemyData done)) return done;
        EnemyData e = BuildEnemy(c);
        builtEnemies[c.id] = e;
        return e;
    }

    public static EnemyData BuildEnemy(CustomEnemy c)
    {
        EnemyData e = ScriptableObject.CreateInstance<EnemyData>();
        e.hideFlags = HideFlags.DontUnloadUnusedAsset;
        e.name = "custom_" + c.id;
        e.enemyName = string.IsNullOrWhiteSpace(c.name) ? "이름 없는 적" : c.name.Trim();
        e.nicknames = Split(c.nicknames, ',');
        e.maxHp = Mathf.Max(1, c.maxHp);
        e.resistance = c.resistance != null ? c.resistance.Clone() : new ResistanceSet();
        e.actionsPerRound = Mathf.Clamp(c.actions, 1, 4);
        e.behavior = c.behavior;
        e.trait = c.trait;
        e.traitAmount = Mathf.Max(0, c.traitAmount);
        e.extraTraits = new List<EnemyTraitEntry>();
        foreach (EnemyTraitEntry x in c.extraTraits)
            if (x != null && x.trait != EnemyTrait.None) e.extraTraits.Add(new EnemyTraitEntry { trait = x.trait, amount = x.amount });
        e.deck = new List<CardData>();
        foreach (string r in c.deck)
        {
            CardData card = ResolveCard(r);
            if (card != null) e.deck.Add(card);
        }
        e.barks = Split(c.barks, '/');
        e.attackBarks = Split(c.attackBarks, '/');
        e.hurtBarks = Split(c.hurtBarks, '/');
        e.deathBarks = Split(c.deathBarks, '/');
        e.tintColor = c.tint;
        e.spriteHeight = Mathf.Clamp(c.spriteHeight, 0.5f, 6f);

        switch (c.look)
        {
            case CustomLook.Auto2D:
            {
                Illustrator.CharacterArt art = Illustrator.Character(DrawName(c), c.tint);
                e.sprite = art.idle;
                e.poses = art.poses;
                break;
            }
            case CustomLook.Png2D:
                e.sprite = LoadPng(c.png);
                if (e.sprite == null)   // 그림이 없으면 자동 그림으로
                {
                    Illustrator.CharacterArt art = Illustrator.Character(DrawName(c), c.tint);
                    e.sprite = art.idle;
                    e.poses = art.poses;
                }
                break;
            case CustomLook.Model3D:
            {
                BuiltinModel m = FindModel(c.model);
                if (m != null)
                {
                    e.modelPrefab = m.prefab;
                    e.sprite = m.portrait;
                    looks[e] = c;
                }
                else e.sprite = Illustrator.Character(DrawName(c), c.tint).idle;
                break;
            }
            case CustomLook.Parts3D:
                looks[e] = c;
                break;
        }
        return e;
    }

    public static BattleStageData BuildStage(CustomStage s)
    {
        BattleStageData st = ScriptableObject.CreateInstance<BattleStageData>();
        st.hideFlags = HideFlags.DontUnloadUnusedAsset;
        st.name = st.stageName = string.IsNullOrWhiteSpace(s.name) ? "이름 없는 무대" : s.name.Trim();
        st.backdrop = s.backdrop;
        st.backdropVariant = s.variant;
        foreach (CustomSpawn sp in s.enemies)
        {
            EnemyData e = ResolveEnemy(sp.enemy);
            if (e != null) st.enemies.Add(new EnemySpawnInfo { enemy = e, spawnPosition = new Vector3(sp.x, 0f, sp.z) });
        }
        if (s.customDeck)
        {
            foreach (string r in s.deck)
            {
                CardData c = ResolveCard(r);
                if (c != null) st.deckOverride.Add(c);
            }
        }
        return st;
    }

    private static List<string> Split(string s, char sep)
    {
        List<string> list = new List<string>();
        if (string.IsNullOrEmpty(s)) return list;
        foreach (string part in s.Split(sep))
        {
            string t = part.Trim();
            if (t.Length > 0) list.Add(t);
        }
        return list;
    }

    // ─────────────────────────── 전투에서 3D 외형 만들기 ───────────────────────────

    /// <summary>
    /// 직접 만든 3D 적이면 외형을 만들어 돌려준다 (BattleManager.SpawnEnemies가 부른다). 아니면 null.
    /// 부품 조립은 부품으로 짓고, 기존 모델은 크기만 바꿔 세운다
    /// </summary>
    public static GameObject SpawnLook(EnemyData data, Vector3 position)
    {
        if (data == null || !looks.TryGetValue(data, out CustomEnemy c)) return null;
        if (c.look == CustomLook.Parts3D)
        {
            GameObject go = PartsModel.Build(c.parts, c.partsScale, c.name);
            go.transform.position = position;
            return go;
        }
        if (c.look == CustomLook.Model3D && data.modelPrefab != null)
        {
            GameObject go = UnityEngine.Object.Instantiate(data.modelPrefab, position, Quaternion.identity);
            go.transform.localScale *= Mathf.Clamp(c.modelScale, 0.3f, 3f);
            return go;
        }
        return null;
    }
}
