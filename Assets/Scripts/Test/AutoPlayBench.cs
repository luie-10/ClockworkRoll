#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 빌드가 멀쩡한지 스스로 한 판 돌아 보는 점검 (개발 빌드에서 명령줄로만 켠다):
///   -bench 폴더       제목 화면 → 무한 모드 첫 전투 세 라운드 → 승리 화면. 화면 네 장과 result.txt를 그 폴더에 남기고 꺼진다
///   -gfx 0~2          품질 단계 (0 낮음, 1 보통, 2 높음). 저장하지 않는다
///   -saveroot 폴더    저장을 이 폴더로 돌린다 (진짜 저장을 건드리지 않게 함께 쓴다)
/// 화면마다 평균 프레임과 가장 긴 프레임, 라운드 하나가 걸린 시간을 적는다.
/// </summary>
public class AutoPlayBench : MonoBehaviour
{
    private string folder;
    private readonly StringBuilder log = new StringBuilder();
    private int frames;
    private float since, worst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-bench");
        if (i < 0 || i + 1 >= args.Length) return;
        GameObject go = new GameObject("AutoPlayBench");
        DontDestroyOnLoad(go);
        go.AddComponent<AutoPlayBench>().folder = args[i + 1];
        MultiTestBot.Running = true;   // 업데이트 로그를 열지 않게 (연 것으로 적히면 플레이어가 못 본다)
    }

    void Update()
    {
        frames++;
        worst = Mathf.Max(worst, Time.unscaledDeltaTime);
    }

    private void Note(string line)
    {
        log.AppendLine(line);
        File.WriteAllText(Path.Combine(folder, "result.txt"), log.ToString());
    }

    private void Mark() { frames = 0; worst = 0f; since = Time.realtimeSinceStartup; }

    private void Report(string what)
    {
        float t = Time.realtimeSinceStartup - since;
        Note($"{what}: {t:0.0}초, 평균 {frames / Mathf.Max(0.01f, t):0}fps, 가장 긴 프레임 {worst * 1000f:0}ms");
    }

    private void Shot(string name) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png")); }

    private static bool Settled { get { return !LoadingScreen.IsOpen && !ScreenCover.Busy; } }

    private IEnumerator Start()
    {
        Directory.CreateDirectory(folder);
        Application.logMessageReceived += (message, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Note($"[{type}] {message}\n{stack}");
        };
        TutorialCoach.Suppressed = true;
        Note($"{SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, 화질 {GraphicsOptions.Quality}, 권하는 화질 {GraphicsOptions.Recommended}, 수직 동기 {GraphicsOptions.VSync}, 회사 {Application.companyName}, 그래픽 메모리 {SystemInfo.graphicsMemorySize}, 저장 {SafeFile.Root}");
        yield return new WaitUntil(() => TitleScreen.IsOpen && Settled);
        Note($"켜서 제목까지 {Time.realtimeSinceStartup:0.0}초");
        yield return new WaitForSecondsRealtime(1f);
        foreach (DebugWindow w in FindObjectsOfType<DebugWindow>()) w.enabled = false;   // 화면을 가린다
        Mark();
        yield return new WaitForSecondsRealtime(4f);
        Report("제목");
        Shot("1_title");
        yield return new WaitForSecondsRealtime(0.5f);

        Mark();
        TitleScreen.EndlessAs(CharacterData.Default);
        yield return new WaitUntil(() => GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Route && Settled);
        yield return new WaitForSecondsRealtime(1.5f);
        Report("지도 열기");
        foreach (DebugWindow w in FindObjectsOfType<DebugWindow>()) w.enabled = false;   // 화면을 가린다
        GameManager.Instance.playerUnit.RestoreVitals(500, 500);
        foreach (Button b in FindObjectsOfType<Button>())
            if (b.interactable && b.name.StartsWith("Node")) { b.onClick.Invoke(); break; }

        BattleManager bm = null;
        for (int round = 1; round <= 3; round++)
        {
            yield return new WaitUntil(() => (bm = BattleManager.Instance) != null && GameManager.Instance.State == GameManager.GameState.Battle &&
                                             bm.Phase == BattleManager.BattlePhase.PlayerTurn && !bm.IsBusy && Settled);
            foreach (Unit u in FindObjectsOfType<Unit>()) if (!u.isPlayer && u.IsAlive) u.RestoreVitals(200, round < 3 ? 200 : 1);
            Mark();
            yield return new WaitForSecondsRealtime(2f);
            Report($"{round}라운드 고르기");
            bm.AutoPlace();
            yield return null;
            if (round == 1) { Shot("2_plan"); yield return new WaitForSecondsRealtime(0.5f); }
            int busy = bm.PlayerActions.Count + bm.EnemyActions.Count;
            Mark();
            bm.EndPlayerTurn();
            if (round == 2) { yield return new WaitForSeconds(4f); Shot("3_clash"); }
            yield return new WaitUntil(() => VictoryScreen.IsOpen || bm.Phase == BattleManager.BattlePhase.PlayerTurn && !bm.IsBusy);
            Report($"{round}라운드 시계 (행동 {busy}, 배속 {GameTime.Speed})");
            if (VictoryScreen.IsOpen) break;
        }
        if (VictoryScreen.IsOpen) { yield return new WaitForSecondsRealtime(2.5f); Shot("4_victory"); yield return new WaitForSecondsRealtime(0.5f); }
        Note("끝");
        Application.Quit();
    }
}
#endif
