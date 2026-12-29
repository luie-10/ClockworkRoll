using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임 전체 진행을 관리하는 최상위 매니저.
/// 한 씬 안에서 상태만 전환하며 [스토리 → 전투 → 승리/보상 → 다음 스토리]를 반복한다.
///
/// 덱 성장 시스템:
/// - 전투에서 이기면 쓰러뜨린 적의 태엽판 한 장을 골라 내 덱으로 '흡수'한다 (◈ 표시, 전투마다 확정).
/// - 흡수 카드는 강력하지만, 사용할 때 확률적으로 '뒤틀림'이 발동해 사용자가 피해를 입는다.
/// - 같은 태엽판을 중복 흡수하면 뒤틀림 수치가 누적되어 발동 확률과 피해가 커진다.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState
    {
        Story,      // 대사 진행 중
        Battle,     // 전투 진행 중
        Route,      // 전투 뒤 갈림길 (휴식 · 이벤트 · 태엽판 삭제 ...)
        Clear,      // 모든 챕터 클리어
        GameOver    // 패배
    }

    [Header("스토리 (넣으면 아래 Chapters / Starting Deck 대신 이 에셋의 것을 사용)")]
    public StoryData story;

    [Header("챕터 목록 (진행 순서대로 등록)")]
    public List<ChapterData> chapters = new List<ChapterData>();

    [Header("씬 배치 참조")]
    public Unit playerUnit;
    public DialogueManager dialogueManager;
    public BattleManager battleManager;

    [Header("플레이어가 처음부터 가지는 덱(태엽판)")]
    public List<CardData> startingDeck = new List<CardData>();

    [Header("기력")]
    [Tooltip("시작할 때의 최대 기력 (라운드마다 이만큼 찬다. 부품으로 늘어난다)")]
    public int startingMaxKi = 3;

    [Header("갈림길 지도 (전투에서 이긴 뒤, 다음 챕터 전투까지)")]
    [Tooltip("지도의 층 수 = 다음 챕터 전투까지 거치는 칸 수 (0 = 지도 없음)")]
    public int routeRows = 6;
    [Tooltip("챕터 전투(보스)를 이기면 최대 체력의 이만큼 회복 (0 = 회복 없음). 갈래길 위의 전투에는 적용되지 않는다")]
    [Range(0f, 1f)]
    public float chapterClearHealRatio = 0.5f;
    [Tooltip("스토리의 갈래길 전투에서 쓰러지면 저장된 체력을 적어도 최대 체력의 이만큼으로 (다시 도전할 때 이길 틈이 있게). 챕터의 큰 싸움에서 쓰러지면 가득 채운다")]
    [Range(0f, 1f)]
    public float defeatHealRatio = 0.5f;
    [Tooltip("스토리: 같은 챕터의 큰 싸움에서 질 때마다 그 적들의 체력을 이만큼 줄인다 (0 = 줄이지 않음)")]
    [Range(0f, 0.5f)]
    public float bossEasePerLoss = 0.1f;
    [Tooltip("그렇게 줄어드는 한도")]
    [Range(0f, 0.9f)]
    public float bossEaseMax = 0.3f;
    [Tooltip("큰 싸움(챕터 보스, 무한 모드 회차 보스)을 넘길 때마다 최대 체력 +. 뒤로 갈수록 적만 강해지지 않게")]
    public int bossMaxHpGain = 8;

    [Header("시작 화면 · 로딩 화면")]
    [Tooltip("체크: 게임을 켜면 시작 화면부터 (패배 뒤 '다시 시작'은 건너뛴다)")]
    public bool showTitleScreen = true;
    [Tooltip("체크: 게임 시작과 전투 진입 때 로딩 화면으로 장면 전환을 덮는다")]
    public bool showLoadingScreen = true;
    [Tooltip("시작 화면의 큰 제목")]
    public string gameTitle = "CLOCKWORK ROLL";
    [Tooltip("시작 화면 제목 아래 한 줄 소개")]
    public string titleTagline = "종탑이 멈추자 마을이 물에 잠겼다. 떠다니는 기억을 삼키며 종탑으로 올라가자";

    [Header("뒤틀림(흡수 카드 부작용) 설정")]
    [Tooltip("뒤틀림 1인 흡수 카드를 사용할 때 발동 확률")]
    public float corruptionBaseChance = 0.20f;
    [Tooltip("뒤틀림 1pt당 추가되는 발동 확률")]
    public float corruptionChancePerPoint = 0.05f;

    /// <summary>현재 보유 덱 (적 태엽판 흡수 + 챕터 보상으로 계속 불어난다)</summary>
    public List<DeckEntry> OwnedDeck { get; private set; }

    /// <summary>이번 판의 최대 기력 (부품으로 늘어난다)</summary>
    public int MaxKi { get; private set; }

    /// <summary>이번 판에 얻은 부품</summary>
    public List<RunItem> OwnedItems { get; } = new List<RunItem>();

    public GameState State { get; private set; }
    public int ChapterIndex { get; private set; } = -1;

    /// <summary>상태가 바뀔 때마다 호출 (UI 갱신용으로 구독)</summary>
    public event Action<GameState> OnStateChanged;

    // ─────────────────────────── 모드 (스토리 / 무한) ───────────────────────────

    public enum RunMode { Story, Endless }

    /// <summary>지금 판의 모드. 씬을 다시 불러도(다시 시작) 남는다 — 시작 화면에서 고른다</summary>
    public static RunMode Mode { get; private set; } = RunMode.Story;
    public bool IsEndless { get { return Mode == RunMode.Endless; } }

    [Header("무한 모드 (스토리 없이 지도 → ??? 보스를 끝없이 되풀이)")]
    [Tooltip("1회차 적 체력 배율")]
    public float endlessBaseHp = 0.7f;
    [Tooltip("회차가 하나 오를 때마다 적 체력 배율 +")]
    public float endlessHpPerLoop = 0.2f;
    [Tooltip("회차가 이만큼 오를 때마다 적의 모든 칸 위력 +1")]
    [Min(1)] public int endlessPowerEvery = 2;
    [Tooltip("보스는 같은 회차의 잡몹보다 체력 배율을 이만큼 더")]
    public float endlessBossHpBonus = 0.1f;
    [Tooltip("보스를 쓰러뜨린 뒤 회복하는 체력 비율")]
    public float endlessLoopHealRatio = 0.5f;

    [Tooltip("무한 모드 랭킹 서버 주소 (Server/ranking-server.js). 비우면 랭킹을 쓰지 않는다")]
    public string rankingServerUrl = "https://clockworkroll-ranking.clockworkroll-ranking-worker.workers.dev";

    /// <summary>무한 모드 회차 (1부터)</summary>
    public int EndlessLoop { get; private set; }

    // ─────────────────────────── 캐릭터 ───────────────────────────

    /// <summary>무한 모드에서 고른 캐릭터 (씬을 다시 불러도 남는다). 스토리 모드는 언제나 첫 번째 캐릭터</summary>
    public static CharacterData ChosenCharacter;

    /// <summary>이번 판의 캐릭터 (Resources/Characters가 비어 있으면 null — 씬에 둔 그대로)</summary>
    public CharacterData Character { get; private set; }

    /// <summary>판을 시작할 때: 캐릭터의 이름 · 체력 · 내성 · 시작 덱 · 그림을 입힌다</summary>
    private void ApplyCharacter()
    {
        CharacterData pick = IsEndless && ChosenCharacter != null ? ChosenCharacter : CharacterData.Default;
        Character = pick;
        if (pick == null || playerUnit == null) return;

        List<CardData> deck = pick.startingDeck != null && pick.startingDeck.Count > 0
            ? pick.startingDeck
            : story != null ? story.startingDeck : startingDeck;
        OwnedDeck = new List<DeckEntry>();
        foreach (CardData card in deck) if (card != null) OwnedDeck.Add(new DeckEntry(card, false, 0));

        bool renamed = playerUnit.unitName != pick.characterName;
        playerUnit.unitName = pick.characterName;
        playerUnit.RestoreVitals(pick.maxHp, pick.maxHp);
        if (pick.resistance != null) playerUnit.resistance = pick.resistance.Clone();
        if (renamed) BattleManager.DressUnit(playerUnit, true);
        Debug.Log($"캐릭터: {pick.characterName} (체력 {pick.maxHp}, 태엽판 {OwnedDeck.Count}장)");
    }

    private const string EndlessBestKey = "endless.best";
    /// <summary>무한 모드 최고 기록 (보스까지 쓰러뜨린 회차)</summary>
    public static int EndlessBest { get { try { return PlayerPrefs.GetInt(EndlessBestKey, 0); } catch { return 0; } } }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // 시작 화면으로 나갔다 돌아오면(씬을 다시 부르면) 화면들이 '열려 있다'고 기억한 값이 남는다 — 새 씬에 맞게 지운다
        RouteScreen.ForgetScene();
        VictoryScreen.ForgetScene();
        TitleScreen.ForgetScene();
        LoadingScreen.ForgetScene();
    }

    void Start()
    {
        // 스토리 에셋 하나로 챕터 순서 + 시작 덱을 한 번에 지정
        if (story != null)
        {
            chapters = new List<ChapterData>(story.chapters);
            startingDeck = new List<CardData>(story.startingDeck);
            Debug.Log($"―― 스토리: {story.storyTitle} ――");
        }

        SaveSystem.Prefix = Harness ? "test." : "";   // 시험용 씬은 플레이어의 저장을 건드리지 않는다

        MaxKi = startingMaxKi;
        OwnedDeck = new List<DeckEntry>();
        if (startingDeck != null)
        {
            foreach (CardData card in startingDeck)
            {
                if (card != null) OwnedDeck.Add(new DeckEntry(card, false, 0));
            }
        }

        BattleManager.DressUnit(playerUnit);   // 그림이 비어 있으면 자동 일러스트 (스토리 장면부터 보이게)
        PauseMenu.Ensure();                    // 오른쪽 위 [메뉴] — 저장하고 나가기
        if (SafeFile.Root != Application.persistentDataPath) rankingServerUrl = "";   // 에디터 시험 (save.root): 진짜 랭킹에 기록을 올리지 않는다
        Ranking.ServerUrl = rankingServerUrl;
        GameStatePanel.ExtraLine = null;      // 지난 판(무한 모드)의 랭킹 줄이 남지 않게
        UIScale.Ensure();                      // 화면 배율 (멈춤 메뉴 · Ctrl + '+' / '-')
        TutorialCoach.Ensure();                // 처음 하는 사람에게 규칙을 장면마다 하나씩

        // 시작 화면 → 로딩 → 첫 챕터. '다시 시작'으로 씬을 다시 불렀으면 시작 화면 없이 바로 덮고 들어간다
        bool restarted = skipTitleOnce;
        skipTitleOnce = false;
        if (retryOnce)
        {
            // 결과 화면의 [다시 도전]: 저장해 둔 곳에서 바로. 그사이 못 쓰게 됐으면 시작 화면이 알린다
            retryOnce = false;
            resume = StorySave(out _);
            if (resume == null) restarted = false;
        }
        if (DuelRun.ConsumeRematch()) StartDuel();   // 대전 [다시 하기]: 시작 화면 없이 바로 다음 판
        else if (showTitleScreen && !restarted)
        {
            // 저장이 있으면 시작 화면에 '이어하기'가 생긴다. 읽히기는 해도 이 게임에서 이어갈 수 없는 저장은 못 읽은 것으로 친다
            SaveData save = StorySave(out SaveState storyState);
            EndlessSave run = SaveSystem.LoadEndless(StoryKey, out SaveState endlessState);
            if (run != null && (!Usable(run) || CharacterNamed(run.character) == null)) { run = null; endlessState = SaveState.Unreadable; }

            int best = EndlessBest;
            TitleScreen.Show(gameTitle, story != null ? story.storyTitle : "", titleTagline, () => { Mode = RunMode.Story; BeginGame(false); },
                             save != null ? DescribeSave(save) : null,
                             save != null ? (Action)(() => { Mode = RunMode.Story; resume = save; BeginGame(false); }) : null,
                             () => { Mode = RunMode.Endless; BeginGame(false); },
                             best > 0 ? $"최고 기록 {best}회차" : null,
                             run != null ? DescribeEndless(run) : null,
                             run != null ? (Action)(() => { Mode = RunMode.Endless; resumeEndless = run; BeginGame(false); }) : null,
                             storyState == SaveState.Unreadable, endlessState == SaveState.Unreadable);
            if (titleNotice != null) { PauseMenu.Toast(titleNotice, 6f); titleNotice = null; }
            if (ContentEditor.ReopenOnTitle) ContentEditor.Open();   // 편집기에서 시험 전투를 하고 나왔으면 편집기로
        }
        else
            BeginGame(restarted);
    }

    // ─────────────────────────── 시작 화면 · 로딩 ───────────────────────────

    private static bool skipTitleOnce;   // RestartScene이 켠다 (씬을 다시 불러도 남는다)
    private static bool retryOnce;       // RetryStory가 켠다: 다시 부른 씬이 스토리 저장에서 이어 간다
    private static string titleNotice;   // 시작 화면으로 돌아가서 알릴 말 (씬을 다시 불러도 남는다)

    /// <summary>에셋 없이 코드로 돌리는 시험용 씬인가 (TestBoot)</summary>
    private bool Harness { get { return story == null; } }

    private void BeginGame(bool coverInstantly)
    {
        Action start = StartRun;
        if (!showLoadingScreen) { start(); return; }
        LoadingScreen.Play(IsEndless ? "무한 모드" : story != null ? story.storyTitle : gameTitle, resume != null || resumeEndless != null ? "멈춰 둔 태엽을 다시 감는 중…" : IsEndless ? "끝나지 않는 태엽을 감는 중…" : "태엽을 감는 중…",
                           Prewarm(), start, 1.6f, coverInstantly);
    }

    /// <summary>새 판이면 첫 챕터부터, 이어하기면 저장해 둔 지점부터</summary>
    private void StartRun()
    {
        SaveData save = resume;
        EndlessSave run = resumeEndless;
        resume = null;
        resumeEndless = null;
        if (run != null) ChosenCharacter = CharacterNamed(run.character);   // 이어하는 판의 캐릭터가 먼저다 (이름 · 내성 · 그림)
        RunStats.Reset();
        seenEvents.Clear();
        ApplyCharacter();
        if (TestStage != null) { EnterBattle(TestStage, testCaption ?? "시험 전투 (디버그)"); return; }

        if (save != null || run != null)
        {
            bool ok = false;
            try { ok = run != null ? RestoreEndless(run) : Restore(save); }
            catch (Exception e) { Debug.LogException(e); }
            if (ok) return;
            // 이어갈 수 없는 저장 위에 새 판을 시작하지 않는다: 파일은 그대로 두고 돌아가서 알린다
            titleNotice = "저장을 이어갈 수 없다. 저장 파일은 그대로 남겨 두었다.";
            QuitToTitle();
            return;
        }

        if (IsEndless) { StartEndless(); return; }
        SaveSystem.Retire();   // 덮어쓰기 전에 지난 저장을 치워 둔다
        NextChapter();
    }

    void Update()
    {
        // 결과 화면에 적을 플레이 시간 (시작 · 로딩 · 멈춤 · 결과 화면은 빼고)
        if (State == GameState.Clear || State == GameState.GameOver || TitleScreen.IsOpen || LoadingScreen.IsOpen || GameTime.Paused) return;
        RunStats.Tick(Mathf.Min(Time.unscaledDeltaTime, 1f));
    }

    // ─────────────────────────── 화면 전환 ───────────────────────────

    /// <summary>시작 화면으로 나가거나 다시 시작하는 중. 이때부터 끝난 전투가 저장을 고치거나 지우지 못한다</summary>
    public bool Leaving { get; private set; }

    /// <summary>검은 막 뒤에서 화면을 바꾼다 (나가는 중이면 하지 않는다)</summary>
    private void Cover(Action atDark)
    {
        if (!Leaving) ScreenCover.Through(atDark);
    }

    /// <summary>코루틴용 Cover. 나가는 중이면 씬이 사라질 때까지 기다리기만 한다 (나가는 막을 가로채지 않게)</summary>
    public static IEnumerator SwapScreen(Action atDark)
    {
        while (Instance != null && Instance.Leaving) yield return null;
        yield return ScreenCover.Swap(atDark);
    }

    /// <summary>막으로 덮고 씬을 다시 부른다. skipTitle = 시작 화면 없이 바로 새 판</summary>
    private void Reload(bool skipTitle, Action atDark = null)
    {
        if (Leaving) return;
        Leaving = true;
        GameTime.Pause(this, true);   // 덮이는 동안 전투가 더 흘러가지 않게
        ScreenCover.Through(() =>
        {
            if (atDark != null) atDark();
            GameTime.Reset();
            skipTitleOnce = skipTitle;
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        });
    }

    /// <summary>
    /// 로딩 화면 뒤에서 미리 해 둘 일: 지도 문양과, 그림이 없는 적의 자동 일러스트를 그려 둔다
    /// (전투가 시작되는 순간 그리면 화면이 잠깐 멈춘다). 한 걸음(yield)마다 하나씩.
    /// </summary>
    private IEnumerator Prewarm()
    {
        RouteIcons.Warm();
        yield return null;
        foreach (DiceDetail die in Enum.GetValues(typeof(DiceDetail)))
        {
            Illustrator.DieArt(die);   // 첫 손패를 받는 순간 그리면 멈칫한다
            yield return null;
        }

        HashSet<EnemyData> seen = new HashSet<EnemyData>();
        foreach (ChapterData chapter in chapters)
        {
            if (chapter == null) continue;
            List<BattleStageData> stages = new List<BattleStageData> { chapter.battle };
            if (chapter.routeFights != null) stages.AddRange(chapter.routeFights);
            if (chapter.routeElites != null) stages.AddRange(chapter.routeElites);

            foreach (BattleStageData stage in stages)
            {
                if (stage == null || stage.enemies == null) continue;
                foreach (EnemySpawnInfo info in stage.enemies)
                {
                    EnemyData enemy = info != null ? info.enemy : null;
                    if (enemy == null || !seen.Add(enemy)) continue;
                    if (enemy.sprite != null || enemy.modelPrefab != null) continue;   // 그림이 이미 있다
                    Illustrator.Character(enemy.enemyName, enemy.tintColor);
                    yield return null;
                }
            }
        }
    }

    /// <summary>전투로 들어간다 — 로딩 화면이 다 덮은 뒤에 배경과 적을 바꾼다 (끄면 바로)</summary>
    private void EnterBattle(BattleStageData stage, string caption)
    {
        if (IsEndless) ApplyEndlessBoost(endlessBossBattle);
        // 스토리: 챕터마다 적 체력 배율 (초반을 쉽게) — 대전 · 시험 전투에는 걸지 않는다
        else if (!BattleManager.NextDuel && TestStage == null
                 && ChapterIndex >= 0 && ChapterIndex < chapters.Count && chapters[ChapterIndex] != null)
        {
            BattleManager.NextEnemyHpScale *= Mathf.Max(0.1f, chapters[ChapterIndex].enemyHpScale);
            if (routeBattleWon == null) BattleManager.NextEnemyHpScale *= 1f - BossEase(BossLosses);
        }
        if (CoopRun.Active)
        {
            // 협동: 다른 사람의 자리를 세우고, 모두 같은 씨앗으로 같은 전투를 계산한다
            BattleManager.NextAllies = CoopRun.BuildAllies();
            BattleManager.NextLocalSeat = MultiSession.MySeat;
            BattleManager.NextSeed = CoopRun.NextBattleSeed();
        }
        Action begin = () =>
        {
            SetState(GameState.Battle);
            battleManager.StartBattle(stage, playerUnit);
            if (showLoadingScreen) Resources.UnloadUnusedAssets();   // 지난 전투의 그림을 놓아준다 (긴 무한 모드에서 쌓이지 않게)
        };
        string title = IsEndless && endlessBossBattle && !DemoReveal ? BattleManager.HiddenName : stage.stageName;   // 무한 모드 보스는 정체를 숨긴다
        if (showLoadingScreen) LoadingScreen.Play(title, caption, null, begin, 0.9f);
        else begin();
    }

    // ─────────────────────────── 챕터 진행 ───────────────────────────

    /// <summary>다음 챕터로 진행. 마지막 챕터면 클리어 상태로 전환.</summary>
    public void NextChapter()
    {
        ChapterIndex++;

        if (ChapterIndex >= chapters.Count)
        {
            SetState(GameState.Clear);
            SaveSystem.Delete();   // 끝까지 갔다 — 이어할 것이 없다
            Debug.Log("―― 모든 챕터 클리어! 게임 클리어 ――");
            return;
        }

        Debug.Log($"―― [{ChapterIndex + 1}] {chapters[ChapterIndex].chapterTitle} ――");
        SaveCheckpoint(false, 0, null);   // 챕터의 첫 장면 = 이어하기 지점
        PlayChapterIntro();
    }

    /// <summary>대사 뒤의 무대: 지난 전투의 적을 치우고 이 챕터(없으면 다음 싸움)의 배경을 편다</summary>
    private void SetStoryStage(ChapterData chapter)
    {
        if (battleManager != null)
            foreach (Unit e in battleManager.Enemies) if (e != null) Destroy(e.gameObject);

        ChapterData next = chapter.battle != null ? chapter : NextBattleChapter();
        if (next != null) StageBackdrop.Show(next.battle.backdrop, next.battle.backdropVariant);
    }

    private void PlayChapterIntro()
    {
        SetState(GameState.Story);
        ChapterData chapter = chapters[ChapterIndex];
        SetStoryStage(chapter);

        if (dialogueManager == null)
        {
            Debug.LogError("GameManager에 DialogueManager가 연결되지 않았습니다.");
            return;
        }

        // 인트로 대사가 없으면 바로 전투로
        if (chapter.introLines == null || chapter.introLines.Count == 0)
        {
            StartChapterBattle();
            return;
        }

        dialogueManager.PlayLines(chapter.introLines, StartChapterBattle);
    }

    /// <summary>인트로 대사가 끝나면 호출됨.</summary>
    private void StartChapterBattle()
    {
        ChapterData chapter = chapters[ChapterIndex];

        // 전투가 없는 순수 스토리 챕터 → 승리 처리로 아웃트로/다음 챕터 진행
        if (chapter.battle == null)
        {
            OnBattleWon();
            return;
        }

        if (battleManager == null)
        {
            Debug.LogError("GameManager에 BattleManager가 연결되지 않았습니다.");
            return;
        }

        if (playerUnit == null)
        {
            Debug.LogError("GameManager에 Player Unit이 연결되지 않았습니다.");
            return;
        }

        EnterBattle(chapter.battle, chapter.chapterTitle);
    }

    // ─────────────────────────── 전투 결과 수신 ───────────────────────────

    /// <summary>
    /// BattleManager가 승리 시 호출 (전투 없는 챕터는 바로 호출).
    /// absorbed = 승리 화면에서 고른 적의 태엽판. 없으면 null.
    /// </summary>
    public void OnBattleWon(List<CardData> absorbed = null)
    {
        if (Leaving) return;
        if (IsTestBattle) { Debug.Log("시험 전투 승리 — 시작 화면으로"); QuitToTitle(); return; }
        if (IsEndless) { OnEndlessWon(absorbed); return; }
        ChapterData chapter = chapters[ChapterIndex];

        // 1) 고른 적의 태엽판을 흡수한다 (덱 오염 = 이 게임의 핵심 트레이드오프)
        if (absorbed != null && absorbed.Count > 0) AbsorbCards(absorbed);

        // 1-1) 부품: 전투에서 이길 때마다 발동하는 효과 (전투 없는 챕터는 건너뛴다)
        if (chapter.battle != null || routeBattleWon != null)
        {
            RunStats.FightWon();
            foreach (RunItem item in OwnedItems)
            {
                if (item != null && item.onBattleWon != null) item.onBattleWon(this);
            }
        }

        // 지도 위 전투였으면 챕터 보상/대사 없이 지도로 돌아간다
        if (routeBattleWon != null)
        {
            Action back = routeBattleWon;
            routeBattleWon = null;
            Cover(() => { SetState(GameState.Route); back(); });
            return;
        }
        BossLosses = 0;   // 큰 싸움을 넘었다: 다음 챕터의 보스는 제 체력으로

        // 1-2) 챕터의 큰 싸움을 넘겼으면 한숨 돌린다 — 다섯 장을 이어 가려면 장마다 숨 쉴 틈이 있어야 한다
        int healed = 0, grown = 0;
        if (chapter.battle != null) grown = GrowFromBoss();
        if (chapter.battle != null && playerUnit != null && chapterClearHealRatio > 0f)
        {
            healed = playerUnit.Heal(Mathf.CeilToInt(playerUnit.MaxHp * chapterClearHealRatio));
            if (healed > 0) Debug.Log($"챕터 클리어! 체력 +{healed}");
        }

        // 2) 기존 보상 카드 지급 (뒤틀림 없는 순수 획득)
        List<CardData> gained = new List<CardData>();
        if (chapter.rewardCards != null)
        {
            foreach (CardData reward in chapter.rewardCards)
            {
                if (reward == null) continue;
                OwnedDeck.Add(new DeckEntry(reward, false, 0));
                gained.Add(reward);
                Debug.Log($"보상 태엽판 획득: [{reward.cardName}]");
            }
        }

        // 3) 이긴 것과 받은 것을 바로 저장한다 (다음 지도가 열리기 전에 꺼도 큰 싸움을 다시 하지 않게)
        SaveCheckpoint(false, 0, null, true);

        // 4) 무엇을 얻었는지 보여 준 뒤 마무리 대사로
        if ((healed > 0 || grown > 0 || gained.Count > 0) && !Harness)
            Cover(() => { SetState(GameState.Route); RouteScreen.ShowRewards(chapter.chapterTitle, grown, healed, gained, PlayOutro); });
        else PlayOutro();
    }

    /// <summary>큰 싸움을 넘긴 몫: 최대 체력이 오른다 (오른 만큼 체력도 찬다). 실제로 오른 양</summary>
    private int GrowFromBoss()
    {
        if (playerUnit == null || bossMaxHpGain <= 0) return 0;
        playerUnit.ChangeMaxHp(bossMaxHpGain);
        return bossMaxHpGain;
    }

    /// <summary>아웃트로 대사 → (전투를 이겼고 앞에 전투가 남았으면 갈림길) → 다음 챕터</summary>
    private void PlayOutro()
    {
        ChapterData chapter = chapters[ChapterIndex];
        if (chapter.outroLines != null && chapter.outroLines.Count > 0)
        {
            SetState(GameState.Story);
            dialogueManager.PlayLines(chapter.outroLines, AfterChapter);
        }
        else
        {
            AfterChapter();
        }
    }

    /// <summary>챕터가 끝난 뒤: 전투를 이긴 챕터이고 앞에 전투가 남아 있으면 갈림길을 거쳐 다음 챕터로</summary>
    private void AfterChapter()
    {
        bool foughtHere = chapters[ChapterIndex].battle != null;
        ChapterData next = NextBattleChapter();
        if (foughtHere && routeRows > 0 && next != null)
        {
            Cover(() =>
            {
                SetState(GameState.Route);
                ChapterData here = chapters[ChapterIndex];
                RouteScreen.Play(routeRows, here.battle, here.routeFights, here.routeElites, next.battle.stageName, NextChapter, backdrops: here.routeBackdrops, resumeSeen: seenEvents);
            });
        }
        else
        {
            Cover(NextChapter);
        }
    }

    /// <summary>스토리: 지금 챕터의 큰 싸움에서 진 횟수. 이기면 0으로 돌아간다</summary>
    public int BossLosses { get; private set; }

    /// <summary>큰 싸움에서 losses번 졌을 때 그 적들의 체력이 줄어드는 비율 (0.1 = 10%)</summary>
    private float BossEase(int losses) { return Mathf.Clamp(bossEasePerLoss * losses, 0f, bossEaseMax); }

    /// <summary>지금이 이 장의 큰 싸움이고, 그 앞 대사에서 이 이름이 말을 했다</summary>
    public bool SpokeInStory(string speaker)
    {
        if (IsEndless || IsTestBattle || MultiSession.Active || routeBattleWon != null || ChapterIndex < 0 || ChapterIndex >= chapters.Count) return false;
        ChapterData chapter = chapters[ChapterIndex];
        return chapter != null && chapter.introLines != null && chapter.introLines.Exists(l => l != null && l.speaker == speaker);
    }

    /// <summary>앞으로 남은 첫 전투 챕터 (없으면 null) — 지도 꼭대기의 목적지</summary>
    private ChapterData NextBattleChapter()
    {
        for (int i = ChapterIndex + 1; i < chapters.Count; i++)
        {
            if (chapters[i] != null && chapters[i].battle != null) return chapters[i];
        }
        return null;
    }

    // ─────────────────────────── 갈림길용 (RouteScreen이 호출) ───────────────────────────

    private Action routeBattleWon;   // 지도 위 전투 중이면 이긴 뒤 지도로 돌아갈 콜백

    /// <summary>지도의 전투 칸: 챕터 진행과 별개로 전투를 하고, 이기면 onWon (지도로 복귀). 지면 평소처럼 패배.</summary>
    /// <summary>다음 지도 전투를 이 무대로 바꿔 친다 (홍보영상 촬영 — 한 번 쓰고 비운다)</summary>
    public static BattleStageData StageOverride;

    public void StartRouteBattle(BattleStageData stage, Action onWon)
    {
        if (StageOverride != null) { stage = StageOverride; StageOverride = null; }
        routeBattleWon = onWon;
        EnterBattle(stage, "갈래길");
    }

    /// <summary>뒤틀림 없는 태엽판 1장을 덱에 넣는다</summary>
    public void AddCard(CardData card)
    {
        if (card == null) return;
        OwnedDeck.Add(new DeckEntry(card, false, 0));
        Debug.Log($"태엽판 획득: [{card.cardName}]");
    }

    public void AddMaxKi(int amount)
    {
        MaxKi = Mathf.Max(1, MaxKi + amount);
    }

    /// <summary>부품을 얻는다 (효과는 바로 적용되고 이번 판 내내 유지)</summary>
    public void GainItem(RunItem item)
    {
        if (item == null || OwnedItems.Contains(item)) return;
        OwnedItems.Add(item);
        if (item.onGain != null) item.onGain(this);   // 얻는 순간 효과가 없는 부품도 많다 (숫돌 · 용수철 등)
        Debug.Log($"부품 획득: [{item.name}]");
    }

    /// <summary>
    /// 갈래길 보상으로 나올 수 있는 태엽판 = 스토리의 보상 전용 태엽판 + 챕터 보상에 등장하는 태엽판 (중복 제외).
    /// 보상 전용 목록이 비어 있으면 시작 덱의 태엽판도 넣는다.
    /// </summary>
    public List<CardData> RouteCardPool()
    {
        List<CardData> pool = new List<CardData>();
        // 제 태엽판만 쓰는 캐릭터 (수유): 이안의 태엽판 대신, 희귀도 · 장수를 맞춰 둔 제 짝 태엽판만
        if (Character != null && Character.exclusivePool && Character.rewardCards != null && Character.rewardCards.Count > 0)
        {
            foreach (CardData c in Character.rewardCards) if (c != null && !pool.Contains(c)) pool.Add(c);
            return pool;
        }
        if (story != null && story.rewardPool != null)
        {
            foreach (CardData c in story.rewardPool)
            {
                if (c != null && !pool.Contains(c)) pool.Add(c);
            }
        }
        if (pool.Count == 0)
        {
            foreach (CardData c in startingDeck)
            {
                if (c != null && !pool.Contains(c)) pool.Add(c);
            }
        }
        foreach (ChapterData ch in chapters)
        {
            if (ch == null || ch.rewardCards == null) continue;
            foreach (CardData c in ch.rewardCards)
            {
                if (c != null && !pool.Contains(c)) pool.Add(c);
            }
        }
        // 이 캐릭터만의 태엽판 (물을 쓰는 태엽판은 물이 없는 캐릭터에게 나오지 않는다)
        if (Character != null)
        {
            foreach (CardData c in Character.rewardCards) if (c != null && !pool.Contains(c)) pool.Add(c);
        }
        return pool;
    }

    /// <summary>BattleManager가 패배 시 호출.</summary>
    public void OnBattleLost()
    {
        if (Leaving) return;   // 나가는 막이 덮이는 사이에 쓰러진 것은 세지 않는다 (저장이 지워지지 않게)
        SetState(GameState.GameOver);
        if (IsTestBattle)
        {
            Debug.Log("시험 전투 패배 — '다시 시작'은 같은 적과 다시, [메뉴] → 나가기는 시작 화면으로 (저장은 그대로)");
            return;
        }
        if (IsEndless)
        {
            Debug.Log($"무한 모드 {EndlessLoop}회차에서 쓰러졌다 (최고 기록 {EndlessBest}회차)");
            if (soloEndless) SaveSystem.Delete(SaveSlot.Endless);   // 스토리 저장은 다른 파일이라 그대로다
            EndEndlessRun();
            return;
        }
        // 스토리의 저장은 남긴다: 결과 화면에서 [다시 도전]과 [처음부터]를 고른다 (GameStatePanel).
        // 다 죽어 가는 채로 저장됐으면 다시 해도 또 진다 (자동 점검: 체력 25% 아래로 들어간 전투 31번 중 28번 짐, 60% 위로 들어간 39번은 모두 이김)
        // 큰 싸움은 체력이 가득해도 덱이 약하면 넘지 못하니, 진 횟수도 적어 두고 그만큼 적의 체력을 줄인다 (BossEase)
        bool boss = routeBattleWon == null;
        if (boss) BossLosses++;
        SaveData save = MultiSession.Active ? null : StorySave(out _);
        if (save != null)
        {
            save.hp = Mathf.Max(save.hp, Mathf.CeilToInt(save.maxHp * (boss ? 1f : defeatHealRatio)));
            if (boss && !save.onRoute && !save.cleared && save.chapterIndex == ChapterIndex) save.bossLosses = BossLosses;
            SaveSystem.Write(save);
        }
        Debug.Log("패배했습니다. RetryStory()는 저장해 둔 곳부터, RestartScene()은 처음부터");
    }

    // ─────────────────────────── 흡수 시스템 ───────────────────────────

    /// <summary>
    /// 적의 태엽판을 내 덱으로 흡수한다.
    /// 원본 에셋은 절대 건드리지 않고 런타임 클론에 ◈ 표식을 남긴다.
    /// 중복 흡수 시 뒤틀림 수치만 +1 (같은 태엽판을 또 삼키면 원한이 깊어진다).
    /// </summary>
    public void AbsorbCards(List<CardData> cards)
    {
        if (cards == null) return;

        foreach (CardData card in cards)
        {
            if (card == null) continue;

            DeckEntry existing = OwnedDeck.Find(
                e => e.absorbed && e.sourceName == card.cardName);

            if (existing != null)
            {
                existing.corruption++;
                Debug.Log($"태엽판 [{card.cardName}] 재흡수. 뒤틀림이 깊어진다 ({existing.corruption})");
            }
            else
            {
                CardData clone = Instantiate(card);
                clone.name = card.cardName + " ❖";
                // ◈ 표식은 CardView가 붙이므로 cardName은 원본 그대로 둔다 (◈◈ 중복 방지)

                OwnedDeck.Add(new DeckEntry(clone, true, 1, card.cardName));
                Debug.Log($"적의 태엽판 흡수: [{card.cardName}] ❖ (뒤틀림 1)");
            }
        }
    }

    /// <summary>이미 흡수한 태엽판의 원본 이름들 (승리 화면에서 "뒤틀림 +1" 경고용)</summary>
    public HashSet<string> AbsorbedSourceNames()
    {
        HashSet<string> names = new HashSet<string>();
        foreach (DeckEntry e in OwnedDeck)
        {
            if (e.absorbed && e.sourceName != null) names.Add(e.sourceName);
        }
        return names;
    }

    /// <summary>뒤틀림 수치에 대응하는 '뒤틀림 발동' 확률 (0~0.8로 제한).</summary>
    public float CorruptionChance(int corruption)
    {
        return Mathf.Min(0.8f, corruptionBaseChance + corruptionChancePerPoint * Mathf.Max(0, corruption - 1));
    }

    // ─────────────────────────── 저장 · 이어하기 ───────────────────────────

    private SaveData resume;   // 시작 화면에서 '이어하기'를 고르면 채워진다
    private EndlessSave resumeEndless;

    /// <summary>어느 이야기의 저장인지 가리는 이름</summary>
    private string StoryKey { get { return story != null ? story.storyTitle : gameTitle; } }

    /// <summary>지금 이어갈 수 있는 스토리 저장. 읽히기는 해도 이 게임과 맞지 않으면 못 읽은 것으로 친다</summary>
    private SaveData StorySave(out SaveState state)
    {
        SaveData save = SaveSystem.Load(StoryKey, out state);
        if (save != null && !Usable(save)) { save = null; state = SaveState.Unreadable; }
        return save;
    }

    /// <summary>스토리에서 쓰러졌을 때 [다시 도전]하면 돌아갈 곳 (한 줄). 다시 도전할 수 없으면 null</summary>
    public string RetryInfo
    {
        get
        {
            if (IsEndless || IsTestBattle || MultiSession.Active || State != GameState.GameOver) return null;
            SaveData save = StorySave(out _);
            return save != null ? DescribeSave(save) : null;
        }
    }

    /// <summary>시작 화면의 '이어하기' 아래에 보여 줄 한 줄</summary>
    private string DescribeSave(SaveData s)
    {
        string where = string.IsNullOrEmpty(s.chapterTitle) ? $"{s.chapterIndex + 1}번째 장" : s.chapterTitle;
        if (s.onRoute) where += " 뒤 갈래길";
        else if (s.cleared) where += " 돌파";
        string ease = s.bossLosses > 0 ? $"   보스 체력 -{Mathf.RoundToInt(BossEase(s.bossLosses) * 100f)}%" : "";
        return $"{where}   체력 {s.hp}/{s.maxHp}   태엽판 {s.deck.Count}장{ease}";
    }

    private static string DescribeEndless(EndlessSave s)
    {
        return $"{s.character}   {s.loop}회차   체력 {s.hp}/{s.maxHp}   태엽판 {s.deck.Count}장";
    }

    private static CharacterData CharacterNamed(string name) { return CharacterData.All.Find(c => c.characterName == name); }

    /// <summary>지금 게임에서 이어갈 수 있는 저장인가 (챕터가 있고, 태엽판이 한 장이라도 남아 있다)</summary>
    private bool Usable(SaveData s)
    {
        return s.chapterIndex >= 0 && s.chapterIndex < chapters.Count && DeckFromSaved(s.deck).Count > 0;
    }

    private readonly List<string> seenEvents = new List<string>();   // 이번 판에서 본 이벤트: 다음 지도에서도 되도록 다시 나오지 않게

    /// <summary>갈래길 지도에서 칸 하나를 마칠 때마다 RouteScreen이 부른다 (seed = 지도의 씨앗, path = 지나온 칸, seen = 이번 판에서 본 이벤트)</summary>
    public void SaveRouteCheckpoint(int seed, List<int> path, IEnumerable<string> seen)
    {
        List<string> latest = new List<string>(seen);
        seenEvents.Clear();
        seenEvents.AddRange(latest);
        if (IsEndless) SaveEndless(seed, path, null);
        else SaveCheckpoint(true, seed, path);
    }

    private void SaveCheckpoint(bool onRoute, int routeSeed, List<int> routePath, bool cleared = false)
    {
        if (Leaving || IsEndless || playerUnit == null || OwnedDeck == null || ChapterIndex < 0 || ChapterIndex >= chapters.Count) return;
        SaveData s = new SaveData { onRoute = onRoute, cleared = cleared, bossLosses = onRoute || cleared ? 0 : BossLosses };
        FillSave(s, routeSeed, routePath);
        SaveSystem.Write(s);
    }

    /// <summary>무한 모드의 저장 지점. offer = 회차를 넘기고 고르는 중인 제약들 (지도 위면 null)</summary>
    private void SaveEndless(int routeSeed, List<int> routePath, List<EndlessConstraint> offer)
    {
        if (Leaving || !soloEndless || playerUnit == null || OwnedDeck == null) return;   // 협동 모험은 혼자 이어할 수 없다
        EndlessSave s = new EndlessSave
        {
            onRoute = offer == null,
            choosing = offer != null,
            runKey = endlessKey,
            character = Character != null ? Character.characterName : "",
            loop = EndlessLoop,
            pendingBoss = pendingEndlessBoss != null ? pendingEndlessBoss.name : "",
            lastBoss = lastEndlessBoss != null ? lastEndlessBoss.name : "",
        };
        FillSave(s, routeSeed, routePath);
        foreach (KeyValuePair<EndlessConstraint, int> kv in Constraints) s.constraints.Add(new SavedConstraint { id = kv.Key.id, stacks = kv.Value });
        if (offer != null) foreach (EndlessConstraint c in offer) s.offer.Add(c.id);
        if (Ranking.Ticket(endlessKey, out string runId, out string nonce)) { rankRunId = runId; rankNonce = nonce; }
        s.rankRunId = rankRunId;
        s.rankNonce = rankNonce;
        SaveSystem.Write(s);
    }

    /// <summary>두 모드가 같이 쓰는 내용: 몸 · 덱 · 부품 · 지도 · 기록</summary>
    private void FillSave(SaveData s, int routeSeed, List<int> routePath)
    {
        s.story = StoryKey;
        s.chapterIndex = ChapterIndex;
        s.chapterTitle = chapters[ChapterIndex] != null ? chapters[ChapterIndex].chapterTitle : "";
        s.routeSeed = routeSeed;
        s.hp = playerUnit.Hp;
        s.maxHp = playerUnit.MaxHp;
        s.maxKi = MaxKi;
        s.stats = RunStats.Copy();
        s.seenEvents.AddRange(seenEvents);
        if (routePath != null) s.routePath.AddRange(routePath);
        foreach (RunItem item in OwnedItems) if (item != null) s.items.Add(item.name);
        s.deck.AddRange(SavedDeck());   // 흡수한 태엽판은 실행 중에 만든 복제본이라 원본의 카드 이름으로 적어 둔다
    }

    /// <summary>몸 · 덱 · 부품 · 기록을 저장대로 되돌린다. 덱을 하나도 못 찾으면 아무것도 건드리지 않고 false</summary>
    private bool RestoreBelongings(SaveData s)
    {
        if (playerUnit == null) return false;
        List<DeckEntry> deck = DeckFromSaved(s.deck);
        if (deck.Count == 0) return false;

        OwnedDeck = deck;
        MaxKi = Mathf.Max(1, s.maxKi);
        playerUnit.RestoreVitals(s.maxHp, s.hp);
        RunStats.Restore(s.stats);
        seenEvents.Clear();
        if (s.seenEvents != null) seenEvents.AddRange(s.seenEvents);   // 옛 저장에는 없다

        // 부품: 얻을 때의 효과(최대 체력 · 기력)는 위의 숫자에 이미 들어 있으니 목록에만 되돌린다
        OwnedItems.Clear();
        foreach (string itemName in s.items)
        {
            RunItem item = RunItems.All.Find(i => i.name == itemName);
            if (item != null && !OwnedItems.Contains(item)) OwnedItems.Add(item);
        }
        return true;
    }

    /// <summary>저장해 둔 지점으로 돌아간다. 저장 내용이 지금 게임과 맞지 않으면 false (시작 화면으로 돌아가 알린다)</summary>
    private bool Restore(SaveData s)
    {
        if (s.chapterIndex < 0 || s.chapterIndex >= chapters.Count || !RestoreBelongings(s)) return false;

        Debug.Log($"―― 이어하기: {DescribeSave(s)} ――");

        if (s.onRoute)
        {
            ChapterIndex = s.chapterIndex;
            ChapterData here = chapters[ChapterIndex], next = NextBattleChapter();
            if (here != null && here.battle != null && next != null && routeRows > 0)
            {
                SetState(GameState.Route);
                RouteScreen.Play(routeRows, here.battle, here.routeFights, here.routeElites, next.battle.stageName, NextChapter, s.routeSeed, s.routePath, here.routeBackdrops, seenEvents);
                return true;
            }
        }

        if (s.cleared)
        {
            // 싸움은 이겼고 보상도 받았다: 마무리 대사부터
            ChapterIndex = s.chapterIndex;
            SetStoryStage(chapters[ChapterIndex]);
            PlayOutro();
            return true;
        }

        BossLosses = Mathf.Max(0, s.bossLosses);
        ChapterIndex = s.chapterIndex - 1;   // NextChapter가 하나 올린다
        NextChapter();
        return true;
    }

    /// <summary>저장해 둔 무한 모드로 돌아간다. 제약의 '고르는 순간' 효과는 저장된 체력에 이미 들어 있으니 다시 부르지 않는다</summary>
    private bool RestoreEndless(EndlessSave s)
    {
        if (Character == null || Character.characterName != s.character || !RestoreBelongings(s)) return false;

        soloEndless = true;
        endlessKey = s.runKey;
        rankRunId = s.rankRunId;
        rankNonce = s.rankNonce;
        EndlessLoop = Mathf.Max(1, s.loop);
        ChapterIndex = Mathf.Max(0, chapters.FindIndex(c => c != null && c.battle != null));
        constraintStacks.Clear();
        constraintOrder.Clear();
        foreach (SavedConstraint saved in s.constraints)
        {
            EndlessConstraint c = EndlessConstraints.Find(saved.id);
            if (c == null || saved.stacks <= 0 || constraintStacks.ContainsKey(c)) continue;
            constraintOrder.Add(c);
            constraintStacks[c] = Mathf.Min(saved.stacks, c.maxStacks);
        }
        lastEndlessBoss = EndlessBosses().Find(b => b.name == s.lastBoss);
        if (!string.IsNullOrEmpty(rankingServerUrl)) Ranking.ResumeRun(endlessKey, rankRunId, rankNonce);
        Debug.Log($"―― 무한 모드 이어하기: {DescribeEndless(s)} ――");

        if (s.choosing)
        {
            List<EndlessConstraint> offer = s.offer.ConvertAll(id => EndlessConstraints.Find(id)).FindAll(c => c != null && ConstraintStacks(c) < c.maxStacks);
            ChooseNextConstraint(offer.Count > 0 ? offer : OfferConstraints(3));
            return true;
        }
        BattleStageData fallback = PickEndlessBoss(false);
        pendingEndlessBoss = EndlessBosses().Find(b => b.name == s.pendingBoss);
        if (pendingEndlessBoss == null) pendingEndlessBoss = PickEndlessBoss(true);
        OpenEndlessMap(fallback, s.routeSeed, s.routePath);
        return true;
    }

    /// <summary>덱을 이름 목록으로 (저장 · 멀티 모험에서 다른 사람에게 알릴 때). 흡수한 태엽판은 원본의 카드 이름으로</summary>
    public List<SavedCard> SavedDeck()
    {
        List<SavedCard> list = new List<SavedCard>();
        if (OwnedDeck == null) return list;
        foreach (DeckEntry e in OwnedDeck)
        {
            if (e == null || e.data == null) continue;
            list.Add(new SavedCard { card = e.absorbed ? e.sourceName : e.data.name, absorbed = e.absorbed, corruption = e.corruption, sourceName = e.sourceName });
        }
        return list;
    }

    /// <summary>이름 목록 → 덱 (태엽판 에셋을 이름으로 다시 찾는다. 못 찾은 장은 뺀다)</summary>
    public List<DeckEntry> DeckFromSaved(List<SavedCard> saved)
    {
        Dictionary<string, CardData> byAsset = new Dictionary<string, CardData>(), byName = new Dictionary<string, CardData>();
        foreach (CardData card in AllCards())
        {
            if (!byAsset.ContainsKey(card.name)) byAsset[card.name] = card;
            if (!string.IsNullOrEmpty(card.cardName) && !byName.ContainsKey(card.cardName)) byName[card.cardName] = card;
        }
        // 흡수한 태엽판은 적의 것이다: 이름이 같은 내 태엽판이 있어도([물기둥]) 적의 것을 먼저 찾는다
        Dictionary<string, CardData> byFoe = new Dictionary<string, CardData>();
        foreach (EnemyData enemy in CatalogEnemies())
        {
            if (enemy.deck == null) continue;
            foreach (CardData card in enemy.deck)
                if (card != null && !string.IsNullOrEmpty(card.cardName) && !byFoe.ContainsKey(card.cardName)) byFoe[card.cardName] = card;
        }
        List<DeckEntry> deck = new List<DeckEntry>();
        if (saved == null) return deck;
        foreach (SavedCard sc in saved)
        {
            if (sc == null || string.IsNullOrEmpty(sc.card)) continue;
            CardData card;
            bool found = sc.absorbed
                ? byFoe.TryGetValue(sc.card, out card) || byName.TryGetValue(sc.card, out card) || byAsset.TryGetValue(sc.card, out card)
                : byAsset.TryGetValue(sc.card, out card) || byName.TryGetValue(sc.card, out card);
            // 정화한 태엽판은 흡수할 때 만든 복제본의 이름("○○ ❖")으로 적혀 있다: 원본 이름으로 다시 찾는다
            if (!found && !string.IsNullOrEmpty(sc.sourceName))
                found = byFoe.TryGetValue(sc.sourceName, out card) || byName.TryGetValue(sc.sourceName, out card);
            if (!found)
            {
                Debug.LogWarning($"태엽판 [{sc.card}]을(를) 찾지 못해 덱에서 뺐습니다.");
                continue;
            }
            if (sc.absorbed)
            {
                CardData clone = Instantiate(card);
                clone.name = card.cardName + " ❖";
                deck.Add(new DeckEntry(clone, true, Mathf.Max(1, sc.corruption), sc.sourceName));
            }
            else deck.Add(new DeckEntry(card, false, 0));
        }
        return deck;
    }

    /// <summary>캐릭터의 시작 덱 (캐릭터에 덱이 없으면 이야기의 시작 덱)</summary>
    public List<DeckEntry> StartingDeckOf(CharacterData ch)
    {
        List<CardData> cards = ch != null && ch.startingDeck != null && ch.startingDeck.Count > 0
            ? ch.startingDeck
            : story != null ? story.startingDeck : startingDeck;
        List<DeckEntry> deck = new List<DeckEntry>();
        if (cards != null) foreach (CardData c in cards) if (c != null) deck.Add(new DeckEntry(c, false, 0));
        return deck;
    }

    /// <summary>이 이야기에 나오는 모든 태엽판 (시작 덱 · 보상 · 적의 덱)</summary>
    private List<CardData> AllCards()
    {
        List<CardData> all = new List<CardData>();
        Action<IEnumerable<CardData>> add = cards =>
        {
            if (cards == null) return;
            foreach (CardData c in cards) if (c != null && !all.Contains(c)) all.Add(c);
        };

        add(startingDeck);
        add(RouteCardPool());
        foreach (CharacterData ch in CharacterData.All) { add(ch.startingDeck); add(ch.rewardCards); }
        foreach (ChapterData chapter in chapters)
        {
            if (chapter == null) continue;
            add(chapter.rewardCards);
            List<BattleStageData> stages = new List<BattleStageData> { chapter.battle };
            if (chapter.routeFights != null) stages.AddRange(chapter.routeFights);
            if (chapter.routeElites != null) stages.AddRange(chapter.routeElites);
            if (chapter.endlessBosses != null) stages.AddRange(chapter.endlessBosses);
            foreach (BattleStageData stage in stages)
            {
                if (stage == null) continue;
                add(stage.deckOverride);
                if (stage.enemies == null) continue;
                foreach (EnemySpawnInfo info in stage.enemies) if (info != null && info.enemy != null) add(info.enemy.deck);
            }
        }
        return all;
    }

    // ─────────────────────────── 멀티 대전 ───────────────────────────

    [Header("멀티 대전")]
    [Tooltip("대전에서 두 사람이 똑같이 갖는 체력")]
    public int duelHp = 80;

    /// <summary>
    /// 멀티 대전 한 판: 내 자리 = 씬의 플레이어, 상대 = 맞은편에 세울 자리. 덱은 둘 다 대기실의 pick JSON에서 만든다
    /// (모든 컴퓨터가 같은 덱). 체력 · 최대 기력은 같게, 부품 없이, 판마다 새 씨앗.
    /// </summary>
    public void StartDuel()
    {
        if (!DuelRun.Active || playerUnit == null || battleManager == null) { QuitToTitle(); return; }
        Mode = RunMode.Story;
        TestStage = null;
        int seed = DuelRun.NextMatchSeed();
        int mySeat = MultiSession.MySeat, foeSeat = DuelRun.OpponentSeat;
        int hp = Mathf.Max(1, duelHp);

        DuelDeck mine = DuelRun.DeckOf(mySeat);
        CharacterData ch = mine.Character;
        Character = ch;
        OwnedDeck = mine.Build();
        OwnedItems.Clear();
        MaxKi = startingMaxKi;
        if (ch != null)
        {
            bool redraw = playerUnit.unitName != ch.characterName;
            playerUnit.unitName = ch.characterName;   // 그림은 캐릭터 이름으로 그린다 — 그린 뒤 이름표만 플레이어 이름으로
            if (ch.resistance != null) playerUnit.resistance = ch.resistance.Clone();
            if (redraw) BattleManager.DressUnit(playerUnit, true);
        }
        playerUnit.unitName = DuelRun.NameOf(mySeat);
        playerUnit.RestoreVitals(hp, hp);

        List<BattleSeat> foes = new List<BattleSeat>();
        if (foeSeat >= 0)
        {
            DuelDeck theirs = DuelRun.DeckOf(foeSeat);
            foes.Add(new BattleSeat
            {
                index = foeSeat, name = DuelRun.NameOf(foeSeat), character = theirs.Character, ai = false,
                baseMaxKi = startingMaxKi, maxHp = hp, hp = hp, deck = theirs.Build(),
            });
        }
        BattleManager.NextAllies = foes;
        BattleManager.NextLocalSeat = mySeat;
        BattleManager.NextSeed = seed;
        BattleManager.NextDuel = true;

        BattleStageData st = ScriptableObject.CreateInstance<BattleStageData>();
        st.hideFlags = HideFlags.DontUnloadUnusedAsset;
        st.name = st.stageName = $"대전 {DuelRun.Match}판";
        Array kinds = Enum.GetValues(typeof(BackdropType));
        st.backdrop = (BackdropType)kinds.GetValue(new System.Random(seed).Next(kinds.Length));   // 둘이 같은 배경
        st.backdropVariant = -1;
        Debug.Log($"[대전] {DuelRun.Match}판 — 나: {mine.name} ({OwnedDeck.Count}장) · 씨앗 {seed}");
        EnterBattle(st, $"{DuelRun.NameOf(mySeat)}  vs  {(foeSeat >= 0 ? DuelRun.NameOf(foeSeat) : "?")}");
    }

    /// <summary>대전 [다시 하기]: 씬을 다시 불러 깨끗한 무대에서 다음 판 (방은 그대로)</summary>
    public void RestartDuel() { Reload(true); }

    /// <summary>멀티 판에서 나간다 (방을 떠나고 판 정보를 비운다)</summary>
    private static void LeaveMulti()
    {
        if (!MultiSession.Active) return;
        if (NetClient.Instance != null) NetClient.Instance.Leave();
        MultiSession.End();
    }

    /// <summary>시작 화면으로 돌아간다. 진행은 이미 저장돼 있다 (챕터 시작 · 큰 싸움을 이긴 뒤 · 갈래길 칸마다)</summary>
    public void QuitToTitle() { Reload(false, () => { LeaveMulti(); TestStage = null; }); }

    /// <summary>게임을 끈다</summary>
    public static void QuitToDesktop()
    {
        LeaveMulti();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ─────────────────────────── 무한 모드 ───────────────────────────
    // 스토리 대사 없이: 지도(모든 챕터의 적 무리 · 모든 배경) → 꼭대기의 ??? 보스 → 다음 회차 … 를 끝없이.
    // 회차마다 적의 체력 배율 · 칸 위력이 오른다. 보스는 챕터 보스 중 하나가 무작위로 나오고, 이름은 ???로 감춘다.

    /// <summary>지금 판의 진행이 디스크에 남는가 (시험 전투 · 대전 · 협동은 남지 않는다)</summary>
    public bool SavesRun { get { return !IsTestBattle && !MultiSession.Active && (!IsEndless || soloEndless); } }

    private bool soloEndless;                // 혼자 하는 도전 = 저장한다 (판을 열 때 정한다: 협동하다 연결이 끊겨도 혼자 하던 저장을 덮지 않게)
    private string endlessKey, rankRunId, rankNonce;   // 이 도전의 이름과, 저장에 적어 둘 랭킹 표
    private bool endlessBossBattle;          // 지금 들어가는 전투가 회차의 보스인가
    private BattleStageData lastEndlessBoss;
    private BattleStageData pendingEndlessBoss;   // 이번 회차 꼭대기의 보스 (회차를 열 때 미리 정한다)

    /// <summary>시연 모드 (디버그 창): 무한 모드 보스의 정체를 감추지 않는다</summary>
    public static bool DemoReveal;

    // ── 제약: 회차 보스를 넘길 때마다 3개 중 1개를 고른다 (EndlessConstraints) ──

    private readonly Dictionary<EndlessConstraint, int> constraintStacks = new Dictionary<EndlessConstraint, int>();
    private readonly List<EndlessConstraint> constraintOrder = new List<EndlessConstraint>();   // 고른 순서

    /// <summary>이번 판에 고른 제약과 단계 (고른 순서)</summary>
    public IEnumerable<KeyValuePair<EndlessConstraint, int>> Constraints
    {
        get { foreach (EndlessConstraint c in constraintOrder) yield return new KeyValuePair<EndlessConstraint, int>(c, constraintStacks[c]); }
    }

    public int ConstraintStacks(EndlessConstraint c) { return c != null && constraintStacks.TryGetValue(c, out int n) ? n : 0; }

    /// <summary>제약 하나를 한 단계 쌓는다 (고르는 순간의 효과도 여기서)</summary>
    public void AddConstraint(EndlessConstraint c)
    {
        if (c == null) return;
        int n = ConstraintStacks(c);
        if (n >= c.maxStacks) return;
        if (n == 0) constraintOrder.Add(c);
        constraintStacks[c] = n + 1;
        if (c.onPick != null) c.onPick(this);
        Debug.Log($"무한 모드 제약: {c.name} {n + 1}단계 — {c.Describe(n + 1).Replace("\n", " ")}");
    }

    /// <summary>지금 고를 수 있는 제약 중 무작위 count개</summary>
    private List<EndlessConstraint> OfferConstraints(int count)
    {
        List<EndlessConstraint> pool = EndlessConstraints.All.FindAll(c => ConstraintStacks(c) < c.maxStacks);
        List<EndlessConstraint> offer = new List<EndlessConstraint>();
        while (offer.Count < count && pool.Count > 0)
        {
            int i = UnityEngine.Random.Range(0, pool.Count);
            offer.Add(pool[i]);
            pool.RemoveAt(i);
        }
        return offer;
    }

    /// <summary>고른 제약 한 줄 요약 (멈춤 메뉴 · 디버그 창)</summary>
    public string ConstraintSummary()
    {
        List<string> parts = new List<string>();
        foreach (KeyValuePair<EndlessConstraint, int> kv in Constraints) parts.Add(kv.Value > 1 ? $"{kv.Key.name} {kv.Value}" : kv.Key.name);
        return parts.Count > 0 ? string.Join(", ", parts) : "없음";
    }

    /// <summary>이번 회차 보스 무대 (디버그 창이 보여 준다)</summary>
    public BattleStageData PendingEndlessBoss { get { return pendingEndlessBoss; } }

    private void StartEndless()
    {
        EndlessLoop = 0;
        lastEndlessBoss = null;
        constraintStacks.Clear();
        constraintOrder.Clear();
        soloEndless = !CoopRun.Active;
        endlessKey = Guid.NewGuid().ToString("N");
        rankRunId = rankNonce = null;
        if (soloEndless) SaveSystem.Retire(SaveSlot.Endless);
        if (!string.IsNullOrEmpty(rankingServerUrl) && !CoopRun.Active) Ranking.BeginRun(endlessKey);   // 협동 모험은 랭킹에 올리지 않는다   // 서버에 판을 연다 (기록은 이 판의 회차 통과로만 오른다)
        ChapterIndex = Mathf.Max(0, chapters.FindIndex(c => c != null && c.battle != null));
        NextEndlessLoop();
    }

    private void NextEndlessLoop()
    {
        EndlessLoop++;
        Debug.Log($"―― 무한 모드 {EndlessLoop}회차 ――");
        BattleStageData fallback = PickEndlessBoss(false);   // 적 무리 목록이 비었을 때 지도 전투가 데려올 적
        pendingEndlessBoss = PickEndlessBoss(true);
        OpenEndlessMap(fallback, CoopRun.Active ? CoopRun.MapSeed(EndlessLoop) : 0, null);   // 협동: 모두 같은 지도
    }

    /// <summary>이번 회차의 지도를 편다 (seed · path = 이어하기: 저장해 둔 지도와 걸어온 길)</summary>
    private void OpenEndlessMap(BattleStageData fallback, int seed, List<int> path)
    {
        List<BattleStageData> fights = new List<BattleStageData>(), elites = new List<BattleStageData>();
        foreach (ChapterData ch in EndlessChapters())
        {
            if (ch.routeFights != null) foreach (BattleStageData st in ch.routeFights) if (st != null && !fights.Contains(st)) fights.Add(st);
            if (ch.routeElites != null) foreach (BattleStageData st in ch.routeElites) if (st != null && !elites.Contains(st)) elites.Add(st);
        }
        List<BackdropType> backdrops = new List<BackdropType>((BackdropType[])Enum.GetValues(typeof(BackdropType)));

        string bossLabel = DemoReveal && pendingEndlessBoss != null ? pendingEndlessBoss.stageName : BattleManager.HiddenName;
        SetState(GameState.Route);
        string label = $"{EndlessLoop}회차 보스 {bossLabel}";
        RouteScreen.Play(routeRows, fallback, fights, elites, label, EndlessBoss, seed, path, backdrops, seenEvents);
    }

    /// <summary>모두가 같아야 하는 무작위 (협동 모험이면 판의 공용 난수, 아니면 보통 난수)</summary>
    public static int SharedRange(int min, int max)
    {
        return CoopRun.Active ? CoopRun.Range(min, max) : UnityEngine.Random.Range(min, max);
    }

    /// <summary>
    /// 이번 회차에 적과 보스를 내주는 챕터들. 1 · 2회차는 싸움이 있는 앞의 두 장, 그 뒤로 회차마다 한 장씩 늘어 끝에는 모두.
    /// 처음부터 다 섞으면 1회차에 마지막 보스가 나온다
    /// </summary>
    private List<ChapterData> EndlessChapters()
    {
        List<ChapterData> open = new List<ChapterData>();
        int battles = 0, limit = Mathf.Max(2, EndlessLoop);
        foreach (ChapterData ch in chapters)
        {
            if (ch == null) continue;
            if (ch.battle != null && ++battles > limit) break;
            open.Add(ch);
        }
        return open;
    }

    private List<BattleStageData> EndlessBosses()
    {
        List<BattleStageData> bosses = new List<BattleStageData>();
        foreach (ChapterData ch in EndlessChapters())
        {
            if (ch.battle != null && !bosses.Contains(ch.battle)) bosses.Add(ch.battle);
            if (ch.endlessBosses != null) foreach (BattleStageData st in ch.endlessBosses) if (st != null && !bosses.Contains(st)) bosses.Add(st);
        }
        return bosses;
    }

    /// <summary>챕터 보스 무대 중 하나 (방금 나온 보스는 되도록 피한다)</summary>
    private BattleStageData PickEndlessBoss(bool remember)
    {
        List<BattleStageData> bosses = EndlessBosses();
        if (bosses.Count == 0) return null;
        if (bosses.Count > 1 && lastEndlessBoss != null) bosses.Remove(lastEndlessBoss);
        BattleStageData pick = bosses[SharedRange(0, bosses.Count)];
        if (remember) lastEndlessBoss = pick;
        return pick;
    }

    /// <summary>지도 꼭대기: 정체를 숨긴 보스와 싸운다 (배경도 무작위)</summary>
    private void EndlessBoss()
    {
        BattleStageData boss = pendingEndlessBoss != null ? pendingEndlessBoss : PickEndlessBoss(true);
        pendingEndlessBoss = null;
        if (boss == null) { NextEndlessLoop(); return; }
        endlessBossBattle = true;
        BattleManager.NextBackdrop = (BackdropType)SharedRange(0, Enum.GetValues(typeof(BackdropType)).Length);
        EnterBattle(boss, DemoReveal ? $"{EndlessLoop}회차 보스: {boss.stageName}" : $"{EndlessLoop}회차 보스: 정체 불명");
    }

    /// <summary>쓰러졌을 때: 서버의 판을 닫고 순위를 패배 화면에 덧붙인다</summary>
    private void EndEndlessRun()
    {
        if (!soloEndless) return;   // 협동은 랭킹에 올리지 않는다
        if (string.IsNullOrEmpty(rankingServerUrl)) return;
        GameStatePanel.ExtraLine = $"<color={UITheme.HexMuted}>랭킹 서버에 기록을 올리는 중…</color>";
        Ranking.EndRun(r =>
        {
            GameStatePanel.ExtraLine = r == null
                ? $"<color={UITheme.HexMuted}>랭킹 서버에 닿지 못했다 (기록은 이 기기에만 남는다)</color>"
                : r.rank > 0
                    ? $"<color={UITheme.HexGold}>{Ranking.PlayerName}</color>  랭킹 <color={UITheme.HexGold}>{r.rank}위</color> / {r.total}명  (내 최고 {r.best}회차)"
                    : "";
        });
    }

    /// <summary>회차에 맞춰 다음 전투의 적을 강화한다 (EnterBattle이 부른다)</summary>
    private void ApplyEndlessBoost(bool boss)
    {
        int tier = Mathf.Max(0, EndlessLoop - 1);
        float hp = endlessBaseHp + endlessHpPerLoop * tier + (boss ? endlessBossHpBonus : 0f);
        int power = tier / Mathf.Max(1, endlessPowerEvery) + (boss && tier > 0 ? 1 : 0);

        // 고른 제약: 체력 · 위력 · 모든 적에게 거는 특성
        List<EnemyTraitEntry> traits = new List<EnemyTraitEntry>();
        foreach (KeyValuePair<EndlessConstraint, int> kv in Constraints)
        {
            hp += kv.Key.hpPerStack * kv.Value;
            power += kv.Key.powerPerStack * kv.Value;
            if (kv.Key.trait != EnemyTrait.None) traits.Add(new EnemyTraitEntry { trait = kv.Key.trait, amount = kv.Value });
        }
        BattleManager.NextEnemyHpScale = hp;
        BattleManager.NextEnemyPower = power;
        BattleManager.NextForcedTraits = traits;
        BattleManager.NextHideIdentity = boss && !DemoReveal;
        BattleManager.NextExtraTraits = 0;   // 무작위 특성은 제약(직접 고르는 특성)으로 바뀌었다
    }

    /// <summary>무한 모드에서 이겼을 때: 지도 전투면 지도로, 보스면 기록 · 회복하고 다음 회차</summary>
    private void OnEndlessWon(List<CardData> absorbed)
    {
        RunStats.FightWon();
        // 협동: 싸우다 쓰러진 사람은 편이 이기면 체력 30%로 일어난다
        if (CoopRun.Active && playerUnit != null && !playerUnit.IsAlive)
        {
            playerUnit.RestoreVitals(playerUnit.MaxHp, Mathf.Max(1, Mathf.CeilToInt(playerUnit.MaxHp * 0.3f)));
            playerUnit.Revive();   // 체력만 돌려주면 누운 채로 다음 전투를 한다
            Debug.Log($"[모험] 쓰러졌던 {playerUnit.unitName}이(가) 일어났다 (체력 {playerUnit.Hp})");
        }
        if (absorbed != null && absorbed.Count > 0) AbsorbCards(absorbed);
        foreach (RunItem item in OwnedItems)
            if (item != null && item.onBattleWon != null) item.onBattleWon(this);

        if (routeBattleWon != null)
        {
            Action back = routeBattleWon;
            routeBattleWon = null;
            Cover(() => { SetState(GameState.Route); back(); });
            return;
        }

        endlessBossBattle = false;
        if (lastEndlessBoss != null) Debug.Log($"{EndlessLoop}회차 보스의 정체: {lastEndlessBoss.stageName}");
        if (CoopRun.Active)
        {
            // 협동: 기록 · 제약 없이 회복하고 다음 회차 (쓰러진 사람은 위에서 이미 일어났다)
            GrowFromBoss();
            if (playerUnit != null && endlessLoopHealRatio > 0f) playerUnit.Heal(Mathf.CeilToInt(playerUnit.MaxHp * endlessLoopHealRatio));
            Cover(NextEndlessLoop);
            return;
        }
        if (EndlessLoop > EndlessBest) { try { PlayerPrefs.SetInt(EndlessBestKey, EndlessLoop); PlayerPrefs.Save(); } catch { } }
        if (!string.IsNullOrEmpty(rankingServerUrl)) Ranking.Checkpoint(EndlessLoop);   // 보스를 넘길 때마다 서명해서 올린다 (도중에 꺼도 기록이 남게)
        int grown = GrowFromBoss();
        float healRatio = endlessLoopHealRatio;
        foreach (KeyValuePair<EndlessConstraint, int> kv in Constraints) healRatio *= Mathf.Max(0f, 1f - kv.Key.healCutPerStack * kv.Value);
        if (playerUnit != null && healRatio > 0f) playerUnit.Heal(Mathf.CeilToInt(playerUnit.MaxHp * healRatio));

        // 제약 3개 중 1개를 고른 뒤 다음 회차 (고를 것이 없으면 바로)
        List<EndlessConstraint> offer = OfferConstraints(3);
        SaveEndless(0, null, offer);   // 고르는 중에 나가도 보스를 넘긴 것과 나온 제약이 그대로다
        Cover(() => ChooseNextConstraint(offer, grown));
    }

    private void ChooseNextConstraint(List<EndlessConstraint> offer, int grown = 0)
    {
        if (offer.Count == 0) { if (grown > 0) PauseMenu.Toast($"최대 체력 +{grown}"); NextEndlessLoop(); return; }
        SetState(GameState.Route);
        RouteScreen.ChooseConstraint(EndlessLoop, offer, c => { AddConstraint(c); NextEndlessLoop(); }, grown);
    }

    // ─────────────────────────── 시험 전투 (디버그) ───────────────────────────
    // 사전에서 고른 적 하나와 바로 싸운다. 씬을 다시 불러 깨끗한 상태(시작 덱 · 기본 캐릭터)로 들어가고,
    // 이기면 시작 화면으로, 지면 '다시 시작'으로 같은 적과 다시. 스토리 저장은 건드리지 않는다.

    /// <summary>지금 판이 시험 전투면 그 무대 (씬을 다시 불러도 남는다)</summary>
    public static BattleStageData TestStage { get; private set; }
    public static bool IsTestBattle { get { return TestStage != null; } }

    /// <summary>시험 전투 화면 위쪽에 띄울 문구 (편집기에서 만든 무대면 그 이름)</summary>
    private static string testCaption;

    /// <summary>편집기(ContentEditor)에서 만든 무대로 시험 전투. 끝나면 시작 화면 → 편집기로 돌아온다</summary>
    public void PlayCustomStage(BattleStageData stage, string caption = null)
    {
        if (stage == null) return;
        stage.hideFlags = HideFlags.DontUnloadUnusedAsset;
        TestStage = stage;
        testCaption = caption ?? "직접 만든 무대 (시험 전투)";
        Mode = RunMode.Story;
        Debug.Log($"시험 전투 (편집기): {stage.stageName}");
        RestartScene();
    }

    /// <summary>편집기의 참조 목록: 이 이야기에 나오는 모든 태엽판</summary>
    public List<CardData> CatalogCards() { return AllCards(); }

    /// <summary>편집기의 참조 목록: 이 이야기에 나오는 모든 적 (챕터 순서)</summary>
    public List<EnemyData> CatalogEnemies()
    {
        List<EnemyData> all = new List<EnemyData>();
        void AddStage(BattleStageData s)
        {
            if (s == null || s.enemies == null) return;
            foreach (EnemySpawnInfo info in s.enemies)
                if (info != null && info.enemy != null && !all.Contains(info.enemy)) all.Add(info.enemy);
        }
        foreach (ChapterData ch in chapters)
        {
            if (ch == null) continue;
            AddStage(ch.battle);
            if (ch.routeFights != null) foreach (BattleStageData s in ch.routeFights) AddStage(s);
            if (ch.routeElites != null) foreach (BattleStageData s in ch.routeElites) AddStage(s);
            if (ch.endlessBosses != null) foreach (BattleStageData s in ch.endlessBosses) AddStage(s);
        }
        return all;
    }

    public void DebugTestFight(EnemyData enemy, BattleStageData source)
    {
        testCaption = null;
        if (enemy == null) return;
        BattleStageData st = ScriptableObject.CreateInstance<BattleStageData>();
        st.hideFlags = HideFlags.DontUnloadUnusedAsset;   // 씬을 다시 불러도 사라지지 않게
        st.name = st.stageName = $"시험 전투: {enemy.enemyName}";
        st.backdrop = source != null ? source.backdrop : BackdropType.ClockTower;
        st.backdropVariant = source != null ? source.backdropVariant : -1;
        st.enemies.Add(new EnemySpawnInfo { enemy = enemy, spawnPosition = new Vector3(3.6f, 0f, 0.2f) });
        TestStage = st;
        Mode = RunMode.Story;   // 무한 모드 배율 없이 원래 수치로
        Debug.Log($"시험 전투: {enemy.enemyName}");
        RestartScene();
    }

    // ─────────────────────────── 기타 ───────────────────────────

    /// <summary>쓰러진 전투에 들어가기 전, 저장해 둔 곳에서 다시 한다 (스토리)</summary>
    public void RetryStory() { Reload(true, () => retryOnce = true); }

    /// <summary>패배 UI의 버튼에 연결해서 사용. 씬을 다시 불러 덱·챕터까지 처음부터 시작한다.</summary>
    public void RestartScene()
    {
        if (MultiSession.Active) { QuitToTitle(); return; }   // 멀티 판은 혼자 다시 시작할 수 없다 — 시작 화면으로
        Reload(true);   // 다시 시작은 시작 화면 없이 바로
    }

    private void SetState(GameState state)
    {
        State = state;
        if (OnStateChanged != null) OnStateChanged(state);
    }
}
