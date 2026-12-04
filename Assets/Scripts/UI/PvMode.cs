using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PV 모드 — 게임의 장점과 최근 변경점을 장면마다 직접 띄워서 보여 주는 설명 모드.
///
///   시작 화면의 [PV 모드]로 연다. 장면마다 설명 상자가 뜨고, 그 장면을 진짜로 띄운 뒤 짧게 시연한다
///   (전투라면 태엽판을 놓고 시계를 돌리고, 사전이라면 목록을 넘긴다). 시연 뒤에도 왼쪽 클릭으로 그대로 해 볼 수 있다.
///
///   우클릭 = 다음 장면 · Shift + 우클릭 = 이전 장면 · H = 설명 상자 접기 · 상자의 버튼으로도 넘긴다.
///   우클릭으로 끌기(카메라 돌리기)는 넘기기로 치지 않는다 — 짧게 눌렀다 뗀 것만.
///
///   앞부분은 [장점](이 게임만의 재미), 뒷부분은 [변경점](최근 업데이트, 새것부터).
///   전투 장면은 시험 전투(GameManager.PlayCustomStage)로 씬을 다시 불러 들어간다 — 이 오브젝트는 씬을 넘어 남는다.
///   PV 동안 튜토리얼은 꺼 두고(튜토리얼 장면만 미리 보기로), 저장 · 튜토리얼 진행 · 랭킹은 건드리지 않는다.
/// </summary>
public class PvMode : MonoBehaviour
{
    private static PvMode instance;

    /// <summary>PV 모드가 켜져 있는가</summary>
    public static bool Active { get { return instance != null; } }

    /// <summary>시작 화면의 [PV 모드]</summary>
    public static void Begin()
    {
        if (instance != null) return;
        if (ContentEditor.IsOpen) ContentEditor.Close();
        GameObject go = new GameObject("PvMode");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PvMode>();
    }

    // ─────────────────────────── 장면 목록 ───────────────────────────

    private enum Dock { Left, Right, Bottom }

    private const string SceneTitle = "title", SceneRoute = "route";

    private class Slide
    {
        public string tag;            // 장점 · 변경점 · PV
        public string date;           // 변경점이면 날짜
        public string title;
        public Func<string> body;
        public string demo;           // 시연에서 보여 주는 것 (한 줄)
        public string tryIt;          // 직접 해 보기 (한 줄)
        public string scene;          // title · route · 전투 무대 이름 (Battles)
        public bool fresh;            // 전투를 새로 시작해야 하는가 (같은 무대가 떠 있어도)
        public Dock dock = Dock.Left;
        public Func<IEnumerator> play;  // 장면이 준비된 뒤의 시연
        public Action leave;            // 다음 장면으로 갈 때 정리
    }

    private class BattleSetup
    {
        public string stageName;
        public BackdropType backdrop;
        public (string enemy, Vector3 pos)[] foes;
        public string[] deck;          // 비우면 시작 덱
        public float enemyHp = 3f;
        public bool boost = true;      // 체력 · 기력 · 손패를 넉넉하게 (시연이 끊기지 않게)
    }

    private static readonly string[] ShowDeck =
        { "열두 번의 타종", "톱니 폭풍", "러시안 태엽", "증기 폭발", "자정의 일격", "그믐달 베기", "마지막 판돈", "행운의 태엽", "절단", "천공", "가드", "회피" };

    private static readonly Dictionary<string, BattleSetup> Battles = new Dictionary<string, BattleSetup>
    {
        { "basic", new BattleSetup { stageName = "딜러의 탁자", backdrop = BackdropType.Alley, deck = ShowDeck, enemyHp = 4f,
            foes = new[] { ("태엽 딜러", new Vector3(3f, 0f, 1.2f)), ("룰렛 인형", new Vector3(4.5f, 0f, -1f)) } } },
        { "tutorial", new BattleSetup { stageName = "뒷골목", backdrop = BackdropType.Alley, deck = null, enemyHp = 2.5f, boost = false,
            foes = new[] { ("골목 쥐", new Vector3(3.6f, 0f, 0.2f)) } } },
        { "elder", new BattleSetup { stageName = "거꾸로 가는 시계탑", backdrop = BackdropType.ClockTower, deck = ShowDeck, enemyHp = 3f,
            foes = new[] { ("시간 영감", new Vector3(3.8f, 0f, 0.2f)) } } },
        { "boss", new BattleSetup { stageName = "용사의 무덤", backdrop = BackdropType.Rooftops, deck = ShowDeck, enemyHp = 3f,
            foes = new[] { ("용사의 검", new Vector3(3.8f, 0f, 0.2f)) } } },
    };

    private List<Slide> slides;

    private List<Slide> BuildSlides()
    {
        string good = UITheme.HexGood, gold = UITheme.HexGold;
        return new List<Slide>
        {
            new Slide
            {
                tag = "PV", title = "CLOCKWORK ROLL 둘러보기", scene = SceneTitle, dock = Dock.Right,
                body = () => "물에 잠긴 시계 마을, 멈춘 종탑으로 오르는 덱 빌딩 로그라이트.\n\n" +
                             "장면마다 실제 게임을 띄워 짧게 시연합니다. 시연이 끝나면 <b>왼쪽 클릭으로 그대로 해 볼 수 있어요</b>.\n\n" +
                             $"앞부분은 <color={gold}>장점</color> (이 게임만의 재미), 뒷부분은 <color={good}>변경점</color> (최근 업데이트).",
                tryIt = "우클릭으로 다음 장면",
            },

            // ── 장점 ──
            new Slide
            {
                tag = "장점", title = "시계판 위의 맞물림 전투", scene = "basic",
                body = () => "태엽판(카드)을 <b>시계판의 시각</b>에 놓는다. 같은 시각에 적의 칸이 있으면 <b>맞물림</b>: 서로 주사위를 굴려 높은 쪽만 효과를 낸다.\n\n" +
                             "무엇을 내느냐만큼 <b>언제</b> 내느냐가 중요하다. 적의 시간표는 시계판과 머리 위에 늘 보인다.",
                demo = "태엽판 두 장을 적의 칸에 맞춰 놓고 시계판을 연다",
                tryIt = "태엽판 → 적 또는 시계판의 시각을 눌러 보세요. Space = 시계 진행",
                play = DemoClockBattle,
            },
            new Slide
            {
                tag = "장점", title = "태엽판마다 다른 연출", scene = "basic",
                body = () => "걸작 태엽판은 저마다 전용 연출이 있다.\n" +
                             "[열두 번의 타종]은 종이 울리고, [그믐달 베기]는 달이 뜨고, [마지막 판돈]은 동전이 쏟아진다.\n\n" +
                             "맞물림마다 주사위가 굴러가고, 큰 한 방에는 히트스톱 · 화면 흔들림 · 빛이 따라온다.",
                demo = "걸작 태엽판 세 장을 놓고 시계를 돌린다",
                tryIt = "시계가 도는 동안 주사위와 결과 배너를 지켜보세요",
                play = DemoSignatures,
            },
            new Slide
            {
                tag = "장점", title = "기억을 삼키는 덱 빌딩", scene = "basic",
                body = () => "이기면 쓰러진 적의 태엽판(기억)을 골라 덱에 삼킨다. 강하지만 <b>뒤틀림</b>이 붙고, 같은 기억을 또 삼키면 더 깊어진다.\n\n" +
                             "덱이 강해질수록 가끔 뜻대로 움직이지 않는다. 힘과 위험 사이의 줄다리기.",
                demo = "남은 적을 쓰러뜨리고 승리 화면을 띄운다",
                tryIt = "카드에 마우스를 올려 자세히 보고 골라 보세요",
                play = DemoVictory,
            },
            new Slide
            {
                tag = "장점", title = "갈래길 지도 로그라이트", scene = SceneRoute,
                body = () => "큰 싸움 사이엔 지도를 걷는다. 칸마다 <b>전투 · 강적 · 이벤트 · 휴식 · 고철상 · 궤짝</b>.\n\n" +
                             "무한 모드는 회차마다 적이 강해지고, 꼭대기의 보스는 싸우기 전까지 정체를 알 수 없다. " +
                             "보스를 넘길 때마다 제약 3개 중 하나를 골라 스스로 난도를 올린다.",
                tryIt = "칸에 마우스를 올리면 무엇이 있는지 보여요",
            },
            new Slide
            {
                tag = "장점", title = "두툼한 내용과 자동 일러스트", scene = SceneTitle, dock = Dock.Bottom,
                body = () => $"태엽판 <b>{CardCount()}장</b> · 적 <b>{EnemyCount()}종</b> · 캐릭터 <b>{CharacterData.All.Count}명</b>. 사전에서 모두 볼 수 있다.\n" +
                             "그림이 없는 적도 이름만 보고 <b>자동 일러스트</b>로 그려지고, 태엽판 메달 그림도 저절로 만들어진다.",
                demo = "사전을 열어 태엽판과 적 목록을 넘긴다",
                tryIt = "목록을 눌러 자세히 보세요",
                play = DemoCompendium,
                leave = CompendiumPanel.Close,
            },

            // ── 변경점 (새것부터) ──
            new Slide
            {
                tag = "변경점", date = "12/04", title = "게임 안 편집기", scene = SceneTitle, dock = Dock.Bottom,
                body = () => "태엽판 · 적 · 무대를 게임 안에서 직접 만든다. 고칠 때마다 자동 저장되고, 버튼 하나로 시험 전투.\n" +
                             "· 태엽판: 희귀도 · 기력 · 칸(주사위)과 효과    · 무대: 배경과 적 배치 (최대 5마리)\n" +
                             "· 적: 체력 · 행동 · 특성 · 덱 · 대사. 생김새는 <b>2D</b>(자동 그림 · PNG) 또는 <b>3D</b>(기존 모델 · 부품 조립)",
                demo = "편집기를 연다",
                tryIt = "적 탭 → 새 적 → 생김새를 3D 부품 조립으로 바꿔 보세요",
                play = DemoEditor,
                leave = () => { if (ContentEditor.IsOpen) ContentEditor.Close(); },
            },
            new Slide
            {
                tag = "변경점", date = "12/04", title = "시간 영감 다듬기 (3D 보스)", scene = "elder",
                body = () => "무한 모드 보스 [시간 영감]에 새 재질을 입혔다.\n" +
                             "· 마호가니 나무 몸통과 금장식\n· 은은하게 빛나는 문자판 얼굴\n· 진자 창에서 새어 나오는 푸른 조명\n\n쓰러지면 조명도 함께 꺼진다.",
                demo = "카메라를 시간 영감에게 가까이 붙인다",
                tryIt = "우클릭으로 끌면(드래그) 카메라를 돌려 볼 수 있어요",
                play = DemoElderLook,
            },
            new Slide
            {
                tag = "변경점", date = "12/02", title = "특성 [역행]: 거꾸로 가는 시계", scene = "elder",
                body = () => "[시간 영감]이 살아 있는 동안 시계가 <b>12시 → 1시</b>로 거꾸로 돈다. 여러 칸 태엽판은 마지막 칸부터 굴러간다.\n\n" +
                             "역행이 시작되면 바늘이 거꾸로 휘감기고 초침 소리가 거꾸로 빨라진다. 계획 중에도 시계판 가운데에 역행이 표시된다.",
                demo = "역행 시작 연출 → 태엽판을 놓고 거꾸로 도는 시계를 보여 준다",
                tryIt = "시계판을 열어 가운데의 역행 표시를 보세요",
                play = DemoRewind,
            },
            new Slide
            {
                tag = "변경점", date = "12/02", title = "해 보며 배우는 첫 전투 튜토리얼", scene = "tutorial", fresh = true,
                body = () => "읽고 넘기는 설명 대신 <b>직접 해 보기</b>.\n" +
                             "· 누를 곳에 황동 테두리가 깜빡인다\n· 게임은 멈추지 않는다\n· 그 행동을 하면 저절로 다음 단계로\n\n" +
                             "(PV에서 본 단계는 실제 튜토리얼 진행에 남지 않는다)",
                tryIt = "깜빡이는 테두리를 따라 눌러 보세요",
                play = DemoTutorial,
                leave = TutorialCoach.EndPreview,
            },
            new Slide
            {
                tag = "변경점", date = "12/02", title = "읽기 쉬운 전투 화면", scene = "tutorial",
                body = () => "· <b>맞물림 예측</b>: 태엽판을 고르고 칸이나 적에 마우스를 올리면 '내 4~8 vs 적 3~5 → 승률 62%'\n" +
                             "· 시계판: 적의 공격 칸은 빨간 테, 맞물림 칸은 두 패를 잇는 선\n" +
                             "· 시계가 도는 동안 지금 칸을 가리키는 화살표\n" +
                             "· 맞물림마다 결과 배너와 굴림 보정 까닭\n" +
                             "· 적의 시간표를 머리 위 이름표에 늘 표시",
                demo = "자동 배치 → 시계판 → 시계 진행",
                tryIt = "태엽판을 고른 뒤 적에 마우스를 올려 승률을 보세요",
                play = DemoReadable,
            },
            new Slide
            {
                tag = "변경점", date = "12/02", title = "새 보스와 하이라이트 기술", scene = "boss",
                body = () => "3D 보스 [신의 손] · [용사의 검], 3D 강적 [녹슨 검], 2D 보스 [태엽 삼킴이], 강적 [만들어진 신] · [해와 달의 파수꾼]이 새로 왔다.\n\n" +
                             "보스의 하이라이트 기술은 <b>힘 모으기 → 보스 컷인 → 폭발</b>. 적중하면 한층 강한 타격감.",
                demo = "[용사의 검]의 하이라이트 기술 연출",
                tryIt = "[시연 다시]로 한 번 더 볼 수 있어요",
                play = DemoHighlight,
            },
            new Slide
            {
                tag = "변경점", date = "11/30", title = "새 캐릭터 수유와 캐릭터 선택", scene = SceneTitle, dock = Dock.Bottom,
                body = () => "무한 모드를 시작하기 전에 캐릭터를 고른다. 새 캐릭터 <b>수유</b>는 고유 자원 <b>물</b>을 쓴다: " +
                             "남은 기력이 물로 고이고, 모자란 기력을 물로 낸다.\n" +
                             "보상은 정령(물 · 불 · 바람 · 얼음 · 번개 · 땅) 태엽판 66장. 전용 태엽판 15장과 자세 그림 7종.",
                demo = "캐릭터 선택 화면을 연다",
                tryIt = "← → 로 캐릭터를 바꿔 보세요 (Enter를 누르면 무한 모드가 시작돼요)",
                play = DemoCharacters,
                leave = CharacterSelect.Close,
            },
            new Slide
            {
                tag = "변경점", date = "11/29", title = "새 효과음과 설정 탭", scene = SceneTitle, dock = Dock.Bottom,
                body = () => "효과음을 새로 만들었다. 소리마다 변형 4개라 칠 때마다 조금씩 다르고, 래칫 · 스프링 · 경첩 · 종탑 종 같은 태엽 소리로 바뀌었다.\n" +
                             "설정은 <b>그래픽 · 화면 · 소리</b> 탭으로 나뉘고 전체 음량이 생겼다.",
                demo = "설정 창을 연다",
                tryIt = "소리 탭에서 효과음을 들어 보세요",
                play = DemoSettings,
                leave = SettingsPanel.Close,
            },

            new Slide
            {
                tag = "PV", title = "끝까지 봐 주셔서 고맙습니다", scene = SceneTitle, dock = Dock.Right,
                body = () => $"<color={gold}>장점</color>  시계판 맞물림 전투 · 태엽판마다 다른 연출 · 기억을 삼키는 덱 빌딩 · 갈래길 로그라이트 · 자동 일러스트\n\n" +
                             $"<color={good}>변경점</color>  게임 안 편집기 · 시간 영감 · 역행 · 해 보기 튜토리얼 · 읽기 쉬운 전투 화면 · 새 보스 · 수유 · 효과음과 설정",
                tryIt = "우클릭 = PV 끝내기 (시작 화면으로)",
            },
        };
    }

    // ─────────────────────────── 진행 ───────────────────────────

    private int shown = -1, target;
    private bool preparing;
    private Coroutine demoJob;
    private string battleKey;      // 지금 떠 있는 PV 전투의 무대 이름
    private bool collapsed;
    private Vector2 rightDownPos;
    private float rightDownAt = -1f;

    void Start()
    {
        TutorialCoach.Suppressed = true;
        slides = BuildSlides();
        BuildUi();
        StartCoroutine(Driver());
    }

    private IEnumerator Driver()
    {
        while (true)
        {
            if (shown != target) yield return Enter(target);
            yield return null;
        }
    }

    private void Next(string by)
    {
        if (preparing) { target = Mathf.Min(target + 1, slides.Count - 1); return; }
        if (shown == slides.Count - 1) { Debug.Log($"PV: 끝내기 ({by})"); End(); return; }
        target = Mathf.Min(shown + 1, slides.Count - 1);
        Debug.Log($"PV: 다음 장면 {target + 1}/{slides.Count} ({by})");
        Sfx.Play(SfxId.Tock);
    }

    private void Prev(string by)
    {
        target = Mathf.Max((preparing ? target : shown) - 1, 0);
        Debug.Log($"PV: 이전 장면 {target + 1}/{slides.Count} ({by})");
        Sfx.Play(SfxId.Tock);
    }

    private void Replay()
    {
        if (preparing || shown < 0) return;
        StopDemo();
        Leave(slides[shown]);
        shown = -1;   // Driver가 같은 장면에 다시 들어간다 (전투가 끝났으면 새로)
    }

    private IEnumerator Enter(int index)
    {
        preparing = true;
        StopDemo();
        if (shown >= 0 && shown < slides.Count) Leave(slides[shown]);
        shown = index;
        Slide s = slides[index];
        Render(s, true);

        yield return Prepare(s);
        if (shown != index) { preparing = false; yield break; }

        preparing = false;
        Render(s, false);
        if (s.play != null) demoJob = StartCoroutine(s.play());
    }

    private void StopDemo()
    {
        if (demoJob != null) StopCoroutine(demoJob);
        demoJob = null;
    }

    private static void Leave(Slide s)
    {
        try { if (s.leave != null) s.leave(); } catch (Exception e) { Debug.LogWarning("PV 정리: " + e.Message); }
        if (ClockDial.IsOpen) ClockDial.Close();
        BattleManager bm = BattleManager.Instance;
        if (bm != null && bm.PendingCard != null) bm.CancelSelection();
        if (BattleCamera.Instance != null) BattleCamera.Instance.Release();
    }

    /// <summary>끝내기: 정리하고 시작 화면으로</summary>
    private void End()
    {
        StopAllCoroutines();
        if (shown >= 0 && shown < slides.Count) Leave(slides[shown]);
        TutorialCoach.EndPreview();
        TutorialCoach.Suppressed = false;
        bool onTitle = TitleScreen.IsOpen && !LoadingScreen.IsOpen && !GameManager.IsTestBattle;
        if (!onTitle && GameManager.Instance != null) GameManager.Instance.QuitToTitle();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        TutorialCoach.Suppressed = false;
        TutorialCoach.EndPreview();
    }

    // ─────────────────────────── 장면 준비 ───────────────────────────

    private static bool OnTitle { get { return TitleScreen.IsOpen && !LoadingScreen.IsOpen && !GameManager.IsTestBattle; } }

    private IEnumerator Prepare(Slide s)
    {
        if (s.scene == SceneTitle) { yield return ToTitle(); yield break; }

        if (s.scene == SceneRoute)
        {
            GameManager gm = GameManager.Instance;
            if (RouteScreen.IsOpen && gm != null && gm.IsEndless && !LoadingScreen.IsOpen) yield break;
            yield return ToTitle();
            gm = GameManager.Instance;
            if (gm == null) yield break;
            gm.rankingServerUrl = "";   // PV의 무한 모드는 랭킹 서버에 판을 열지 않는다 (씬을 다시 부르면 원래대로)
            battleKey = null;
            if (!TitleScreen.EndlessAs(CharacterData.Default)) yield break;
            yield return Until(() => RouteScreen.IsOpen && !LoadingScreen.IsOpen, 25f);
            yield break;
        }

        BattleSetup setup;
        if (!Battles.TryGetValue(s.scene, out setup)) yield break;
        BattleManager bm = BattleManager.Instance;
        bool alive = bm != null && GameManager.IsTestBattle && battleKey == s.scene && bm.Phase != BattleManager.BattlePhase.End &&
                     !VictoryScreen.IsOpen && !LoadingScreen.IsOpen;
        if (alive && !s.fresh) { yield return WaitIdle(); yield break; }

        GameManager g = GameManager.Instance;
        BattleStageData stage = MakeStage(setup);
        if (g == null || stage == null) yield break;
        battleKey = s.scene;
        BattleManager.NextEnemyHpScale = setup.enemyHp;
        g.PlayCustomStage(stage, "PV 모드");
        yield return null;   // 씬이 다시 불린다
        yield return Until(() => (bm = BattleManager.Instance) != null && bm.Phase == BattleManager.BattlePhase.PlayerTurn && !bm.IsBusy && !LoadingScreen.IsOpen, 30f);
        if (bm == null) yield break;

        if (setup.boost && GameManager.Instance != null)
        {
            Unit p = GameManager.Instance.playerUnit;
            if (p != null) { p.ChangeMaxHp(250); p.Heal(999); }
            GameManager.Instance.AddMaxKi(6);
            bm.GainKiNow(6);
            bm.GrantTension(9);
            if (bm.handManager != null) { bm.handManager.handLimit = 10; bm.handManager.RefillHand(); }
        }
        yield return Wait(0.4f);
    }

    private IEnumerator ToTitle()
    {
        if (OnTitle) yield break;
        battleKey = null;
        if (GameManager.Instance != null) GameManager.Instance.QuitToTitle();
        yield return null;
        yield return Until(() => OnTitle, 20f);
        yield return Wait(0.3f);
    }

    private static BattleStageData MakeStage(BattleSetup setup)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return null;
        BattleStageData st = ScriptableObject.CreateInstance<BattleStageData>();
        st.hideFlags = HideFlags.DontUnloadUnusedAsset;
        st.name = st.stageName = setup.stageName;
        st.backdrop = setup.backdrop;
        st.backdropVariant = -1;

        List<EnemyData> enemies = gm.CatalogEnemies();
        foreach (var f in setup.foes)
        {
            EnemyData e = enemies.Find(x => x != null && x.enemyName == f.enemy);
            if (e == null) { Debug.LogWarning("PV: 적을 찾지 못했다 — " + f.enemy); continue; }
            st.enemies.Add(new EnemySpawnInfo { enemy = e, spawnPosition = f.pos });
        }
        if (st.enemies.Count == 0 && enemies.Count > 0)
            st.enemies.Add(new EnemySpawnInfo { enemy = enemies[0], spawnPosition = new Vector3(3.6f, 0f, 0.2f) });

        if (setup.deck != null)
            foreach (string n in setup.deck)
            {
                CardData c = FindCard(n);
                if (c != null) st.deckOverride.Add(c);
            }
        return st;
    }

    private static CardData FindCard(string name)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return null;
        return gm.CatalogCards().Find(c => c != null && c.cardName == name);
    }

    private static int CardCount()
    {
        GameManager gm = GameManager.Instance;
        return gm != null ? gm.CatalogCards().Count : 0;
    }

    private static int EnemyCount()
    {
        GameManager gm = GameManager.Instance;
        return gm != null ? gm.CatalogEnemies().Count : 0;
    }

    // ─────────────────────────── 시연 ───────────────────────────

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    private static IEnumerator Until(Func<bool> cond, float timeout)
    {
        float t = 0f;
        while (t < timeout)
        {
            bool ok = false;
            try { ok = cond(); } catch { }
            if (ok) yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    /// <summary>내 차례이고 진행 중인 연출이 없을 때까지</summary>
    private static IEnumerator WaitIdle(float timeout = 60f)
    {
        yield return Until(() =>
        {
            BattleManager b = BattleManager.Instance;
            return b == null || b.Phase == BattleManager.BattlePhase.End || (b.Phase == BattleManager.BattlePhase.PlayerTurn && !b.IsBusy);
        }, timeout);
    }

    private static bool CanAct
    {
        get
        {
            BattleManager b = BattleManager.Instance;
            return b != null && b.Phase == BattleManager.BattlePhase.PlayerTurn && !b.IsBusy && !VictoryScreen.IsOpen;
        }
    }

    private static Unit FirstFoe()
    {
        BattleManager b = BattleManager.Instance;
        if (b == null) return null;
        foreach (Unit e in b.Enemies) if (e != null && e.IsAlive) return e;
        return null;
    }

    /// <summary>손패에서 이름으로 태엽판을 골라 hour시에 놓는다 (손패에 없으면 넣어서). 시각을 못 고르는 태엽판은 적을 누른다</summary>
    private static IEnumerator Place(string cardName, int hour)
    {
        if (!CanAct) yield break;
        BattleManager bm = BattleManager.Instance;
        CardInstance card = null;
        if (bm.handManager != null)
            foreach (CardInstance c in bm.handManager.Hand)
                if (c != null && c.data != null && c.data.cardName == cardName) { card = c; break; }
        if (card == null && bm.handManager != null)
        {
            CardData data = FindCard(cardName);
            if (data == null) yield break;
            card = bm.handManager.ShowcaseAdd(data);
            yield return Wait(0.35f);   // 손패에 들어오는 모습
        }
        if (card == null || card.view == null || card.data.instant) yield break;
        if (!bm.CanAfford(card.data.cost)) bm.GainKiNow(card.data.cost);
        if (!bm.HasTensionFor(card.data)) bm.GrantTension(9);

        bm.OnCardClicked(card.view);
        yield return Wait(0.9f);
        if (!CanAct || bm.PendingCard == null) yield break;   // 적이 하나라 바로 놓였다

        int length = TimedAction.LengthOf(card.data);
        if (bm.PendingChoosesTime && bm.CanPlace(hour, length)) bm.OnHourClicked(hour);
        else { Unit foe = FirstFoe(); if (foe != null) bm.OnUnitClicked(foe); }
        yield return Wait(0.6f);
        if (bm.PendingCard != null) bm.CancelSelection();
    }

    private static IEnumerator ShowDial(float seconds)
    {
        ClockDial.Open();
        yield return Wait(seconds);
        ClockDial.Close();
        yield return Wait(0.25f);
    }

    /// <summary>시계 진행 → 다시 내 차례(또는 끝)까지</summary>
    private static IEnumerator RunClock()
    {
        if (!CanAct) yield break;
        BattleManager.Instance.EndPlayerTurn();
        yield return null;
        yield return WaitIdle(90f);
    }

    private static IEnumerator DemoClockBattle()
    {
        yield return WaitIdle();
        yield return Wait(0.6f);
        yield return Place("톱니 폭풍", 5);
        yield return Place("절단", 9);
        yield return ShowDial(3.2f);
    }

    private static IEnumerator DemoSignatures()
    {
        yield return WaitIdle();
        yield return Wait(0.4f);
        yield return Place("열두 번의 타종", 1);
        yield return Place("그믐달 베기", 7);
        yield return Place("마지막 판돈", 10);
        yield return ShowDial(1.6f);
        yield return RunClock();
    }

    private static IEnumerator DemoVictory()
    {
        yield return WaitIdle();
        BattleManager bm = BattleManager.Instance;
        if (bm == null) yield break;
        yield return Wait(0.5f);
        foreach (Unit e in new List<Unit>(bm.Enemies)) if (e != null && e.IsAlive) bm.DebugKill(e);
    }

    private IEnumerator DemoCompendium()
    {
        CompendiumPanel.Open(panelLayer);
        CompendiumPanel.ShowEnemies(false);
        yield return Wait(0.6f);
        for (float t = 0f; t < 2.4f; t += Time.unscaledDeltaTime) { CompendiumPanel.ScrollList(1f - t / 2.4f * 0.6f); yield return null; }
        yield return Wait(0.6f);
        CompendiumPanel.ShowEnemies(true);
        yield return Wait(0.4f);
        for (float t = 0f; t < 2.4f; t += Time.unscaledDeltaTime) { CompendiumPanel.ScrollList(1f - t / 2.4f * 0.5f); yield return null; }
    }

    private static IEnumerator DemoEditor()
    {
        yield return Wait(0.2f);
        ContentEditor.Open();
    }

    private static IEnumerator DemoElderLook()
    {
        yield return WaitIdle();
        Unit elder = FirstFoe();
        BattleCamera cam = BattleCamera.Instance;
        if (elder == null || cam == null) yield break;
        yield return Wait(0.4f);
        cam.Focus(elder);
        elder.PlayAnim("Guard");
        yield return Wait(4.5f);
        cam.Release();
    }

    private static IEnumerator DemoRewind()
    {
        yield return WaitIdle();
        BattleManager bm = BattleManager.Instance;
        if (bm == null) yield break;
        yield return Wait(0.4f);
        ClockDial.Open();   // 바늘이 거꾸로 휘감기는 모습이 보이게
        if (bm.ShowcaseRewind()) { yield return null; yield return WaitIdle(10f); }
        yield return Wait(0.5f);
        ClockDial.Close();
        yield return Place("톱니 폭풍", 2);
        yield return Place("절단", 8);
        yield return ShowDial(2.4f);
        yield return RunClock();
    }

    private static IEnumerator DemoTutorial()
    {
        TutorialCoach.BeginPreview();
        yield break;
    }

    private static IEnumerator DemoReadable()
    {
        yield return WaitIdle();
        BattleManager bm = BattleManager.Instance;
        if (bm == null || !CanAct) yield break;
        yield return Wait(0.5f);
        bm.AutoPlace();
        yield return Wait(0.6f);
        yield return ShowDial(3f);
        yield return RunClock();
    }

    private static IEnumerator DemoHighlight()
    {
        yield return WaitIdle();
        yield return Wait(0.8f);
        BattleManager bm = BattleManager.Instance;
        Unit boss = FirstFoe();
        if (bm != null && boss != null && bm.ShowcaseHighlight(boss)) yield return WaitIdle(15f);
    }

    private static IEnumerator DemoCharacters()
    {
        yield return Wait(0.2f);
        if (CharacterData.All.Count > 1) TitleScreen.Endless();
    }

    private static IEnumerator DemoSettings()
    {
        yield return Wait(0.2f);
        SettingsPanel.Open();
    }

    // ─────────────────────────── 입력 ───────────────────────────

    void Update()
    {
        if (Input.GetMouseButtonDown(1)) { rightDownPos = Input.mousePosition; rightDownAt = Time.unscaledTime; }
        if (Input.GetMouseButtonUp(1) && rightDownAt >= 0f)
        {
            bool click = ((Vector2)Input.mousePosition - rightDownPos).magnitude < 12f && Time.unscaledTime - rightDownAt < 0.45f;
            rightDownAt = -1f;
            if (click)
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) Prev("우클릭");
                else Next("우클릭");
            }
        }
        if (Input.GetKeyDown(KeyCode.H) && !Typing()) SetCollapsed(!collapsed);

        // 시계가 도는 동안 시계판이 왼쪽 위 구석으로 온다 → 왼쪽 상자는 작게 줄여 그 아래로 비킨다
        bool aside = dock == Dock.Left && ClockDial.IsRunning;
        if (aside != tucked) Tuck(aside);

        if (preparing && statusText != null)
            statusText.text = "장면 준비 중" + new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3);
    }

    /// <summary>글자 칸에 입력 중인가 (편집기 · 설정 — H를 글자로 쳤을 때 상자를 접지 않게)</summary>
    private static bool Typing()
    {
        EventSystem es = EventSystem.current;
        GameObject sel = es != null ? es.currentSelectedGameObject : null;
        InputField f = sel != null ? sel.GetComponent<InputField>() : null;
        return f != null && f.isFocused;
    }

    // ─────────────────────────── 설명 상자 ───────────────────────────

    private Transform panelLayer;          // 사전처럼 PV가 띄우는 창 (설명 상자 아래)
    private RectTransform box, tab;
    private Image chip;
    private Text chipText, dateText, countText, titleText, bodyText, demoText, tryText, statusText, tabText;
    private Button prevButton, nextButton, replayButton;
    private GameObject buttonRow, hintLine, ruleLine;
    private Image progressFill;
    private Dock dock = Dock.Right;
    private bool tucked;

    private static readonly Vector2 LeftPos = new Vector2(24f, -96f), TuckedPos = new Vector2(24f, -390f);

    /// <summary>왼쪽 상자를 시계판 아래로 비킨다 (제목 · 시연 줄만) / 되돌린다</summary>
    private void Tuck(bool value)
    {
        tucked = value;
        bodyText.gameObject.SetActive(!value);
        buttonRow.SetActive(!value);
        hintLine.SetActive(!value);
        ruleLine.SetActive(!value);
        tryText.gameObject.SetActive(!value && !string.IsNullOrEmpty(tryText.text));
        box.anchoredPosition = value ? TuckedPos : LeftPos;
        LayoutRebuilder.ForceRebuildLayoutImmediate(box);
    }

    private void BuildUi()
    {
        // 아래층: 사전 같은 창 (시작 화면 900 · 편집기 930 위, 로딩 화면 950 아래)
        GameObject under = new GameObject("PvPanels");
        under.transform.SetParent(transform, false);
        Canvas uc = under.AddComponent<Canvas>();
        uc.renderMode = RenderMode.ScreenSpaceOverlay;
        uc.sortingOrder = 940;
        Scaler(under);
        under.AddComponent<GraphicRaycaster>();
        RectTransform underRoot = UIBuilder.Rect("Root", under.transform);
        UIBuilder.Stretch(underRoot);
        panelLayer = underRoot;

        // 설명 상자 (로딩 화면보다도 위 — 장면을 준비하는 동안에도 보인다)
        GameObject go = new GameObject("PvCanvas");
        go.transform.SetParent(transform, false);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 985;
        Scaler(go);
        go.AddComponent<GraphicRaycaster>();
        RectTransform root = UIBuilder.Rect("Root", go.transform);
        UIBuilder.Stretch(root);

        Image bg = UIBuilder.Panel("PvBox", root, UITheme.Window);
        box = bg.rectTransform;
        UITheme.Elevate(bg, 0.7f);
        VerticalLayoutGroup v = bg.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(28, 24, 16, 16);
        v.spacing = 7f;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        ContentSizeFitter fit = bg.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Image edge = UIBuilder.Panel("Edge", bg.transform, UITheme.Gold, false);
        edge.sprite = null;
        edge.raycastTarget = false;
        edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        UIBuilder.Place(edge.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(5f, 0f));

        // 머리줄: [장점] 12/04 ............ 3 / 15
        RectTransform head = UIBuilder.Rect("Head", bg.transform);
        HorizontalLayoutGroup h = head.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        h.childAlignment = TextAnchor.MiddleLeft;
        head.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;

        chip = UIBuilder.Panel("Chip", head, UITheme.BrassFill, false);
        chip.sprite = null;   // 둥근 판 그림의 크기가 레이아웃 너비로 잡혀 길게 늘어나지 않게 (글자 너비만큼)
        chip.type = Image.Type.Simple;
        HorizontalLayoutGroup ch = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
        ch.padding = new RectOffset(14, 14, 3, 3);
        ch.childControlWidth = ch.childControlHeight = true;
        ch.childForceExpandWidth = false;   // 켜 두면 머리줄이 이 칩을 남는 너비만큼 늘린다
        chipText = UIBuilder.Label("ChipText", chip.transform, "", 20, UITheme.TextOnBrass, TextAnchor.MiddleCenter, false);
        chipText.fontStyle = FontStyle.Bold;
        dateText = UIBuilder.Label("Date", head, "", 19, UITheme.TextMuted, TextAnchor.MiddleLeft);
        RectTransform gap = UIBuilder.Rect("Gap", head);
        gap.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        countText = UIBuilder.Label("Count", head, "", 19, UITheme.TextMuted, TextAnchor.MiddleRight);

        // 진행 막대: 전체 중 어디쯤인지 (머리줄 바로 아래 가는 줄)
        Image track = UIBuilder.Panel("Progress", bg.transform, UITheme.Hairline, false);
        track.sprite = null;
        track.raycastTarget = false;
        track.gameObject.AddComponent<LayoutElement>().preferredHeight = 3f;
        progressFill = UIBuilder.Panel("Fill", track.transform, UITheme.Brass, false);
        progressFill.sprite = null;
        progressFill.raycastTarget = false;
        UIBuilder.Place(progressFill.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        titleText = UIBuilder.Label("Title", bg.transform, "", 30, UITheme.Brass, TextAnchor.UpperLeft);
        titleText.fontStyle = FontStyle.Bold;

        bodyText = UIBuilder.Label("Body", bg.transform, "", 19, UITheme.TextMain, TextAnchor.UpperLeft);
        bodyText.supportRichText = true;
        bodyText.lineSpacing = 1.12f;

        demoText = UIBuilder.Label("Demo", bg.transform, "", 18, UITheme.TextMuted, TextAnchor.UpperLeft);
        demoText.supportRichText = true;
        tryText = UIBuilder.Label("Try", bg.transform, "", 19, UITheme.Gold, TextAnchor.UpperLeft);
        tryText.supportRichText = true;
        statusText = UIBuilder.Label("Status", bg.transform, "", 19, UITheme.Ki, TextAnchor.UpperLeft);

        // 설명과 버튼 사이 가는 구분선
        Image rule = UIBuilder.Panel("Rule", bg.transform, UITheme.BrassLine, false);
        rule.sprite = null;
        rule.raycastTarget = false;
        rule.gameObject.AddComponent<LayoutElement>().preferredHeight = 1f;
        ruleLine = rule.gameObject;

        // 버튼줄: [◀ 이전] [시연 다시] [다음 ▶] ...... [끝내기]
        RectTransform buttons = UIBuilder.Rect("Buttons", bg.transform);
        buttonRow = buttons.gameObject;
        HorizontalLayoutGroup bh = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        bh.spacing = 10f;
        bh.childControlWidth = bh.childControlHeight = true;
        bh.childForceExpandWidth = false;
        bh.childForceExpandHeight = true;
        buttons.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
        prevButton = SmallButton(buttons, "◀ 이전", false, () => Prev("버튼"), 112f);
        replayButton = SmallButton(buttons, "시연 다시", false, Replay, 124f);
        nextButton = SmallButton(buttons, "다음 ▶", true, () => Next("버튼"), 112f);
        RectTransform gap2 = UIBuilder.Rect("Gap", buttons);
        gap2.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        SmallButton(buttons, "끝내기", false, End, 100f);

        Text hint = UIBuilder.Label("Hint", bg.transform, "우클릭 다음  ·  Shift + 우클릭 이전  ·  H 접기", 16, UITheme.TextDim, TextAnchor.UpperLeft);
        hint.horizontalOverflow = HorizontalWrapMode.Overflow;
        hintLine = hint.gameObject;

        // 접었을 때의 작은 탭
        Image t = UIBuilder.Panel("PvTab", root, UITheme.Window);
        tab = t.rectTransform;
        Button tb = t.gameObject.AddComponent<Button>();
        tb.targetGraphic = t;
        tb.onClick.AddListener(() => SetCollapsed(false));
        tabText = UIBuilder.Label("TabText", t.transform, "", 18, UITheme.Brass, TextAnchor.MiddleCenter);
        UIBuilder.Stretch(tabText.rectTransform);
        UIBuilder.Place(tab, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(260f, 44f));
        tab.gameObject.SetActive(false);
    }

    private static void Scaler(GameObject go)
    {
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    private static Button SmallButton(Transform parent, string label, bool primary, Action onClick, float width)
    {
        Button b = UIBuilder.Button(label, parent, label, primary ? UITheme.BrassFill : UITheme.InkSolid, 18);
        UITheme.StyleButton(b, primary, 18);
        LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = 40f;
        b.onClick.AddListener(() => onClick());
        return b;
    }

    private void SetCollapsed(bool value)
    {
        collapsed = value;
        box.gameObject.SetActive(!collapsed);
        tab.gameObject.SetActive(collapsed);
        UpdateTab();
    }

    private void UpdateTab()
    {
        if (tabText != null) tabText.text = $"PV {Mathf.Max(0, shown) + 1} / {slides.Count}  ·  H 펼치기";
    }

    private void Render(Slide s, bool loading)
    {
        bool change = s.tag == "변경점", plus = s.tag == "장점";
        chip.color = change ? UITheme.Good : plus ? UITheme.BrassButton : UITheme.Ki;
        chipText.text = s.tag;
        dateText.text = string.IsNullOrEmpty(s.date) ? "" : s.date + " 업데이트";
        countText.text = $"{shown + 1} / {slides.Count}";
        titleText.text = s.title;
        string body = "";
        try { body = s.body != null ? s.body() : ""; } catch { }
        // 문단 사이 빈 줄은 반 줄 높이로 (상자가 화면을 덜 가리게)
        bodyText.text = body.Replace("\n\n", "\n<size=9> </size>\n");
        progressFill.rectTransform.anchorMax = new Vector2((shown + 1f) / slides.Count, 1f);
        demoText.text = string.IsNullOrEmpty(s.demo) ? "" : "▶ 시연: " + s.demo;
        demoText.gameObject.SetActive(!string.IsNullOrEmpty(s.demo));
        tryText.text = string.IsNullOrEmpty(s.tryIt) ? "" : "직접 해 보기: " + s.tryIt;
        tryText.gameObject.SetActive(!string.IsNullOrEmpty(s.tryIt));
        statusText.gameObject.SetActive(loading);
        prevButton.interactable = shown > 0;
        replayButton.interactable = s.play != null;
        nextButton.GetComponentInChildren<Text>().text = shown == slides.Count - 1 ? "끝내기" : "다음 ▶";

        // 자리: 전투 · 지도는 왼쪽, 시작 화면은 오른쪽(왼쪽에 메뉴), 화면을 덮는 창(사전 · 편집기 · 설정)은 아래
        Vector2 tl = new Vector2(0f, 1f), tr = Vector2.one, bc = new Vector2(0.5f, 0f);
        dock = s.dock;
        tucked = false;
        bodyText.gameObject.SetActive(true);
        buttonRow.SetActive(true);
        hintLine.SetActive(true);
        ruleLine.SetActive(true);
        switch (s.dock)
        {
            case Dock.Left: UIBuilder.Place(box, tl, tl, tl, LeftPos, new Vector2(520f, 0f)); break;
            case Dock.Right: UIBuilder.Place(box, tr, tr, tr, new Vector2(-40f, -150f), new Vector2(640f, 0f)); break;
            default: UIBuilder.Place(box, bc, bc, bc, new Vector2(0f, 18f), new Vector2(1500f, 0f)); break;
        }
        UpdateTab();
        LayoutRebuilder.ForceRebuildLayoutImmediate(box);
    }
}
