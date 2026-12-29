#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 스토리를 처음부터 엔딩까지 혼자 깨 보는 점검 (개발 빌드에서 명령줄로만 켠다). 화면의 진짜 버튼을 누른다.
///   -storyrun 폴더   결과를 남길 곳: story.txt(있었던 일), battles.csv(전투마다 한 줄)
///   -saveroot 폴더   꼭 함께 쓴다 (없으면 진짜 저장을 건드리게 되므로 돌지 않는다)
///   -seed N          고르기의 씨앗 (0부터)
///   -runs N          몇 판을 이어서 하나 (1)
///   -minutes N       이만큼 지나면 새 판을 시작하지 않고, 두 배가 지나면 그만둔다 (10)
///   -tries N         한 전투에서 이만큼 지면 이길 때까지 체력을 채워 준다 (3). 0이면 처음부터 늘 채워 준다
///   -quit N          지도나 전투에서 N% 확률로 시작 화면에 나갔다가 이어하기 (0)
///   -rate N          시간을 N배 빨리 (1)
///   -fx              맞물림 연출을 켠 채로 (없으면 끄고 빨리)
///   -shots           처음 보는 장면마다 화면을 남긴다
/// </summary>
public class AutoStoryRun : MonoBehaviour
{
    private const float Tick = 0.1f, StuckAfter = 45f;
    private const int EndlessRounds = 40;

    private string folder;
    private int runs, tries, quitChance;
    private float minutes;
    private bool fx, shots;
    private System.Random rng;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        string dir = Arg("-storyrun");
        if (dir == null) return;
        if (SafeFile.Root == Application.persistentDataPath) { Debug.LogError("-storyrun은 -saveroot와 함께 쓴다"); return; }
        GameObject go = new GameObject("AutoStoryRun");
        DontDestroyOnLoad(go);
        AutoStoryRun bot = go.AddComponent<AutoStoryRun>();
        bot.folder = dir;
        bot.rng = new System.Random(Number("-seed", 0));
        bot.runs = Number("-runs", 1);
        bot.minutes = Number("-minutes", 10);
        bot.tries = Number("-tries", 3);
        bot.quitChance = Number("-quit", 0);
        bot.fx = Has("-fx");
        bot.shots = Has("-shots");
        UnityEngine.Random.InitState(Number("-seed", 0) + 1000);
        MultiTestBot.Running = true;   // 업데이트 로그를 열지 않게
        TutorialCoach.Suppressed = true;
        GameTime.TestRate = Number("-rate", 1);
        GameTime.Reset();
    }

    private static string Arg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static bool Has(string name) { return Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0; }

    private static int Number(string name, int otherwise)
    {
        int n;
        return int.TryParse(Arg(name), out n) ? n : otherwise;
    }

    // ─────────────────────────── 적기 ───────────────────────────

    private int run, errors, stucks, defeats;
    private readonly HashSet<string> warned = new HashSet<string>();

    private void Note(string line)
    {
        GameManager gm = GameManager.Instance;
        string at = gm != null ? $"{gm.ChapterIndex + 1}장" : "-";
        File.AppendAllText(Path.Combine(folder, "story.txt"), $"{Time.realtimeSinceStartup,6:0}초 {run}판 {at}  {line}\n");
    }

    private void OnLog(string message, string stack, LogType type)
    {
        if (type == LogType.Log) return;
        if (type != LogType.Warning) errors++;
        if (!warned.Add(type + message)) return;   // 같은 말은 한 번만
        Note($"[{type}] {message}\n{stack}");
    }

    private readonly HashSet<string> taken = new HashSet<string>();

    private void Shot(string name)
    {
        if (!shots || !taken.Add(name)) return;
        foreach (DebugWindow w in FindObjectsOfType<DebugWindow>()) w.enabled = false;   // 화면을 가린다
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{taken.Count:00}_{name.Replace(' ', '_')}.png"));
        wait = 0.6f;
    }

    // ─────────────────────────── 판 ───────────────────────────

    private float wait;
    private bool cleared, goOn;

    private IEnumerator Start()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "battles.csv"), "run,chapter,kind,enemies,rounds,hp,after,max,deck,items,result\n");
        Application.logMessageReceived += OnLog;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        AudioListener.volume = 0f;
        Note($"시작 (씨앗 {Arg("-seed")}, {runs}판, 도움 전 패배 {tries}번, 나갔다 오기 {quitChance}%, {GameTime.TestRate}배, 연출 {fx})");

        for (run = 1; run <= runs && Time.realtimeSinceStartup < minutes * 60f && stucks < 3; run++)
        {
            yield return new WaitUntil(() => TitleScreen.IsOpen && Settled);
            yield return new WaitForSecondsRealtime(1f);
            ResetRun();
            float began = Time.realtimeSinceStartup;
            TitleScreen.Begin();
            yield return new WaitForSecondsRealtime(0.5f);
            if (ConfirmBox.IsOpen) Click(b => Label(b) == "처음부터 시작");
            while (!cleared && stucks < 3 && Time.realtimeSinceStartup < minutes * 120f)
            {
                yield return new WaitForSecondsRealtime(Mathf.Max(Tick, wait));
                wait = 0f;
                try { Step(); }
                catch (Exception e) { Debug.LogException(e); wait = 1f; }
                WatchStuck();
            }
            if (!cleared) { Note("끝까지 가지 못하고 그만둔다"); break; }

            float took = Time.realtimeSinceStartup - began;
            Note($"엔딩! {took / 60f:0.0}분, 전투 {RunStats.Fights}번 이김, 진 횟수 {runDefeats}, 체력 {Hp()}, 덱 {GameManager.Instance.OwnedDeck.Count}장, 부품 {GameManager.Instance.OwnedItems.Count}개");
            yield return new WaitForSecondsRealtime(1.5f);
            Shot("엔딩 결과 화면");
            yield return new WaitForSecondsRealtime(1f);
            SaveState state;
            SaveSystem.Load(GameManager.Instance.story.storyTitle, out state);
            if (state != SaveState.None) Note($"[문제] 다 깬 뒤에도 저장이 남았다 ({state})");
            if (!Click(b => Label(b) == "시작 화면으로")) Note("[문제] 결과 화면에 [시작 화면으로]가 없다");
            yield return new WaitForSecondsRealtime(1f);
        }
        long memory = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
        Note($"끝. 오류 {errors}, 멈춤 {stucks}, 패배 {defeats}, 메모리 {memory}MB");
        Application.Quit();
    }

    private void ResetRun()
    {
        cleared = goOn = inBattle = false;
        runDefeats = lostHere = 0;
        expected = null;
        story = "";
    }

    private static bool Settled { get { return !LoadingScreen.IsOpen && !ScreenCover.Busy; } }

    private void Step()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !Settled || gm.Leaving) return;
        if (TitleScreen.IsOpen)
        {
            if (!goOn) return;
            goOn = false;
            TitleScreen.Continue();
            wait = 0.5f;
            return;
        }
        if (inBattle && gm.State != GameManager.GameState.Battle && gm.State != GameManager.GameState.GameOver) EndFight("이김");
        if (VictoryScreen.IsOpen) { EndFight("이김"); Swallow(); return; }
        switch (gm.State)
        {
            case GameManager.GameState.Story: Talk(gm); break;
            case GameManager.GameState.Route: Walk(gm); break;
            case GameManager.GameState.Battle: Fight(gm); break;
            case GameManager.GameState.GameOver: Lost(gm); break;
            case GameManager.GameState.Clear: cleared = true; break;
        }
    }

    // ─────────────────────────── 멈춤 살피기 ───────────────────────────

    private string signature = "";
    private float changedAt;

    private void WatchStuck()
    {
        GameManager gm = GameManager.Instance;
        BattleManager bm = BattleManager.Instance;
        DialogueManager talk = DialogueManager.Instance;
        string now = $"{Settled} {TitleScreen.IsOpen} {VictoryScreen.IsOpen} {gm != null} {Hp()}";
        if (gm != null) now += $" {gm.State} {gm.ChapterIndex} {(gm.OwnedDeck != null ? gm.OwnedDeck.Count : 0)}";
        if (bm != null) now += $" {bm.Phase} {bm.Round} {bm.CurrentHour} {bm.IsBusy}";
        if (talk != null && talk.bodyText != null) now += talk.bodyText.text;
        now += clicks;
        if (now != signature) { signature = now; changedAt = Time.realtimeSinceStartup; return; }
        if (Time.realtimeSinceStartup - changedAt < StuckAfter) return;

        changedAt = Time.realtimeSinceStartup;
        stucks++;
        StringBuilder open = new StringBuilder();
        foreach (Button b in FindObjectsOfType<Button>()) open.Append($"[{b.name}:{Label(b)}{(b.interactable ? "" : " 꺼짐")}] ");
        Note($"[멈춤] {StuckAfter}초 동안 아무것도 바뀌지 않는다: {signature}\n  시간 {Time.timeScale}, 버튼 {open}");
        Shot("멈춤 " + stucks);
        if (gm != null && !TitleScreen.IsOpen) Leave(gm);
    }

    // ─────────────────────────── 버튼 ───────────────────────────

    private int clicks;

    private static string Label(Button b)
    {
        Text t = b != null ? b.GetComponentInChildren<Text>() : null;
        return t != null ? t.text : "";
    }

    private bool Click(Predicate<Button> which)
    {
        foreach (Button b in FindObjectsOfType<Button>())
            if (b.interactable && which(b)) { Press(b); return true; }
        return false;
    }

    private void Press(Button b)
    {
        clicks++;
        b.onClick.Invoke();
    }

    private T Any<T>(IList<T> list) { return list[rng.Next(list.Count)]; }

    private static string Hp()
    {
        Unit p = GameManager.Instance != null ? GameManager.Instance.playerUnit : null;
        return p != null ? $"{p.Hp}/{p.MaxHp}" : "-";
    }

    // ─────────────────────────── 대사 ───────────────────────────

    private string story;

    private void Talk(GameManager gm)
    {
        DialogueManager talk = DialogueManager.Instance;
        if (talk == null || !talk.IsPlaying) return;
        string chapter = gm.chapters[gm.ChapterIndex].chapterTitle;
        if (expected != null) Check(gm, "장의 첫 장면");
        if (story != chapter) { story = chapter; Note($"대사: {chapter}  체력 {Hp()}, 덱 {gm.OwnedDeck.Count}장"); }
        Shot($"대사 {gm.ChapterIndex} {talk.speakerNameText.text}");
        talk.Advance();
        clicks++;
    }

    // ─────────────────────────── 지도 ───────────────────────────

    private void Walk(GameManager gm)
    {
        RouteScreen screen = FindObjectOfType<RouteScreen>();
        if (screen == null) return;
        List<Button> open = screen.GetComponentsInChildren<Button>().Where(b => b.interactable && b.isActiveAndEnabled).ToList();
        List<Button> nodes = open.FindAll(b => b.name.StartsWith("Node"));
        if (nodes.Count > 0)
        {
            if (!RouteScreen.CanDebugJump) return;   // 아직 고를 차례가 아니다
            if (expected != null) Check(gm, "지도");
            else if (rng.Next(100) < quitChance) { Compare(gm, SaveSystem.Load(gm.story.storyTitle), "지도에서 저장"); Leave(gm); return; }
            Shot($"지도 {gm.ChapterIndex}");
            if (wait > 0f) return;
            Press(PickNode(gm, nodes));
            wait = 0.4f;
            return;
        }

        string title = screen.GetComponentsInChildren<Text>().Select(t => t.text).FirstOrDefault(t => !string.IsNullOrEmpty(t)) ?? "";
        List<Button> cards = open.FindAll(b => b.name.StartsWith("Card "));
        List<Button> tiles = open.FindAll(b => b.name.StartsWith("Tile "));
        List<Button> entries = open.FindAll(b => b.name.StartsWith("Entry "));
        List<Button> plain = open.FindAll(b => b.name == "Button");
        if (cards.Count + tiles.Count + entries.Count + plain.Count == 0) return;
        Shot("갈래길 " + title);
        if (wait > 0f) return;
        wait = 0.2f;
        if (cards.Count > 0) Press(cards.OrderByDescending(b => Worth(CardOf(b))).First());
        else if (tiles.Count > 0) Press(Any(tiles));
        else if (entries.Count > 0)
        {
            // 덱에서 고르기: 아무 장이나 고른 뒤 확정 (가끔 그만두기)
            Button yes = plain.LastOrDefault();
            if (plain.Count > 1 && rng.Next(100) < 85) Press(yes);
            else if (plain.Count > 0 && rng.Next(100) < 10) Press(plain[0]);
            else Press(entries.OrderBy(b => Worth(CardOf(b))).Take(3).ElementAt(rng.Next(Mathf.Min(3, entries.Count))));
        }
        else
        {
            Button rest = plain.Find(b => Label(b).StartsWith("태엽을 쉬게 한다"));
            Unit p = gm.playerUnit;
            Button go = rest != null ? (p.Hp < p.MaxHp * 0.75f || plain.Count < 2 ? rest : plain[1]) : Any(plain);
            if (plain.Count > 1) Note($"{title}: {Label(go)}");
            Press(go);
        }
    }

    /// <summary>다쳤으면 쉬는 칸, 튼튼하면 강적과 궤짝을 먼저. 나머지는 아무 데나</summary>
    private Button PickNode(GameManager gm, List<Button> nodes)
    {
        float hp = (float)gm.playerUnit.Hp / gm.playerUnit.MaxHp;
        Button pick = null;
        if (hp < 0.5f) pick = nodes.Find(b => b.name.EndsWith("Rest"));
        if (pick == null) pick = nodes.Find(b => b.name.EndsWith("Treasure"));
        if (pick == null && hp > 0.8f && rng.Next(100) < 50) pick = nodes.Find(b => b.name.EndsWith("Elite"));
        if (pick == null)
        {
            List<Button> calm = hp < 0.6f ? nodes.FindAll(b => !b.name.EndsWith("Elite")) : nodes;
            pick = Any(calm.Count > 0 ? calm : nodes);
        }
        fightKind = pick.name.EndsWith("Elite") ? "강적" : "일반";
        return pick;
    }

    private static CardData CardOf(Button b)
    {
        CardHover hover = b.GetComponent<CardHover>();
        return hover != null ? hover.card : null;
    }

    /// <summary>태엽판 하나의 어림 값어치: 눈의 평균 합을 기력으로 나눈 것. 효과는 하나에 1점</summary>
    private static float Worth(CardData c)
    {
        if (c == null) return 0f;
        if (c.instant) return 3f + c.instantEffects.Count;
        float sum = 0f;
        foreach (DiceData d in c.diceList)
            sum += (d.minRoll + d.maxRoll) * 0.5f * (d.diceType == DiceType.Attack ? 1f : 0.7f) + d.effects.Count;
        return sum / (c.cost + 0.7f);
    }

    /// <summary>쓰러뜨린 적의 태엽판: 제일 나은 것이 내 덱의 평균보다 나으면 삼킨다</summary>
    private void Swallow()
    {
        VictoryScreen screen = FindObjectOfType<VictoryScreen>();
        List<Button> open = screen.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled && b.interactable).ToList();
        Button yes = open.Find(b => b.name == "Confirm"), no = open.Find(b => b.name == "Skip");
        List<Button> cards = open.FindAll(b => b.name.StartsWith("Card "));
        if (yes == null && no == null) return;   // 아직 늘어놓는 중
        Shot("승리 화면");
        if (wait > 0f) return;
        wait = 0.3f;
        Button best = cards.OrderByDescending(b => Worth(CardOf(b))).FirstOrDefault();
        float mine = GameManager.Instance.OwnedDeck.Average(e => Worth(e.data));
        if (yes != null) Press(yes);
        else if (best != null && Worth(CardOf(best)) > mine) Press(best);
        else if (no != null) Press(no);
    }

    // ─────────────────────────── 전투 ───────────────────────────

    private bool inBattle;
    private string fightKind = "보스", foes;
    private int hpBefore, lastRound, lostHere, runDefeats;

    private bool Helped { get { return tries == 0 || lostHere >= tries; } }

    private void Fight(GameManager gm)
    {
        BattleManager bm = BattleManager.Instance;
        if (bm == null || bm.Phase != BattleManager.BattlePhase.PlayerTurn || bm.IsBusy) return;
        Unit me = gm.playerUnit;
        if (!inBattle)
        {
            inBattle = true;
            hpBefore = me.Hp;
            foes = string.Join(" + ", bm.Enemies.Where(e => e != null).Select(e => $"{e.unitName}({e.MaxHp})"));
            if (!RouteScreen.IsOpen) fightKind = "보스";
            if (!fx) { bm.clashFx = false; bm.hourTickTime = 0.05f; bm.busyHourTime = 0.1f; bm.emptyHourTime = 0.05f; }
            Shot($"전투 {gm.ChapterIndex} {foes}");
            if (wait > 0f) return;
        }
        lastRound = bm.Round;
        if (Helped && me.Hp < me.MaxHp * 0.6f) me.RestoreVitals(me.MaxHp, me.MaxHp);
        if (bm.Round >= EndlessRounds)
        {
            if (bm.Round == EndlessRounds) Note($"[문제] {EndlessRounds}라운드가 되도록 끝나지 않는다: {foes}");
            foreach (Unit e in bm.Enemies) if (e != null && e.IsAlive) e.RestoreVitals(e.MaxHp, 1);
        }
        if (bm.Round == 2 && rng.Next(100) < quitChance)
        {
            inBattle = false;
            Leave(gm);
            return;
        }
        UseInstants(bm, 0);      // 공짜 즉발 먼저 (뽑기)
        bm.AutoPlace();
        UseInstants(bm, bm.CurrentKi);
        bm.AutoPlace();
        Shot($"배치 {gm.ChapterIndex} {fightKind}");
        bm.EndPlayerTurn();
        clicks++;
        if (shots && fx && wait <= 0f) StartCoroutine(ClashShot($"맞물림 {gm.ChapterIndex} {fightKind}"));
    }

    private IEnumerator ClashShot(string name)
    {
        yield return new WaitForSecondsRealtime(3f / GameTime.TestRate);
        Shot(name);
    }

    private static void UseInstants(BattleManager bm, int ki)
    {
        foreach (CardView view in FindObjectsOfType<CardView>())
        {
            CardData card = view.BoundCard != null ? view.BoundCard.data : null;
            if (card == null || !card.instant || card.cost > Mathf.Min(ki, bm.CurrentKi)) continue;
            bm.OnCardClicked(view);
        }
    }

    private void EndFight(string result)
    {
        if (!inBattle) return;
        inBattle = false;
        GameManager gm = GameManager.Instance;
        int after = gm.playerUnit.Hp;
        string how = result + (Helped ? "(도움)" : "");
        if (result == "이김") lostHere = 0;
        File.AppendAllText(Path.Combine(folder, "battles.csv"),
            $"{run},{gm.ChapterIndex + 1},{fightKind},{foes},{lastRound},{hpBefore},{after},{gm.playerUnit.MaxHp},{gm.OwnedDeck.Count},{gm.OwnedItems.Count},{how}\n");
        Note($"{fightKind} {how}: {foes}, {lastRound}라운드, 체력 {hpBefore} → {after}/{gm.playerUnit.MaxHp}, 덱 {gm.OwnedDeck.Count}장");
    }

    private float lostAt;

    private void Lost(GameManager gm)
    {
        if (inBattle)
        {
            EndFight("짐");
            lostHere++;
            runDefeats++;
            defeats++;
            lostAt = Time.realtimeSinceStartup;
            wait = 1.2f;
            return;
        }
        Shot("패배 화면");
        if (wait > 0f) return;
        SaveData save = SaveSystem.Load(gm.story.storyTitle);
        if (Click(b => Label(b) == "다시 도전"))
        {
            expected = save;
            wait = 1f;
        }
        else if (Time.realtimeSinceStartup - lostAt > 8f)
        {
            Note("[문제] 졌는데 [다시 도전]이 없다");
            lostAt = Time.realtimeSinceStartup;
            stucks++;
        }
    }

    // ─────────────────────────── 나갔다가 이어하기 ───────────────────────────

    private SaveData expected;   // 이어한 뒤 이것과 같아야 한다

    private void Leave(GameManager gm)
    {
        expected = SaveSystem.Load(gm.story.storyTitle);
        Note($"나갔다가 이어하기 ({gm.State})");
        if (expected == null) Note("[문제] 나가려는데 저장이 없다");
        goOn = true;
        inBattle = false;
        gm.QuitToTitle();
        wait = 1f;
    }

    private void Check(GameManager gm, string where)
    {
        SaveData save = expected;
        expected = null;
        Compare(gm, save, where);
    }

    private void Compare(GameManager gm, SaveData save, string where)
    {
        if (save == null) { Note($"[문제] {where}: 저장이 없다"); return; }
        string want = $"{save.chapterIndex} 보스에게 {save.bossLosses}번 짐 {save.hp}/{save.maxHp} 기력 {save.maxKi} 부품 {string.Join("+", save.items.OrderBy(x => x))} 덱 " +
                      string.Join("+", save.deck.Select(c => (string.IsNullOrEmpty(c.sourceName) ? c.card : c.sourceName) + c.corruption).OrderBy(x => x));
        string have = $"{gm.ChapterIndex} 보스에게 {gm.BossLosses}번 짐 {Hp()} 기력 {gm.MaxKi} 부품 {string.Join("+", gm.OwnedItems.Select(i => i.name).OrderBy(x => x))} 덱 " +
                      string.Join("+", gm.OwnedDeck.Select(e => (string.IsNullOrEmpty(e.sourceName) ? e.data.name : e.sourceName) + e.corruption).OrderBy(x => x));
        if (want != have) Note($"[문제] {where}: 저장과 다르다\n  저장 {want}\n  지금 {have}");
    }
}
#endif
