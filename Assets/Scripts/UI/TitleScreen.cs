using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 시작 화면 — 게임을 켜면 가장 먼저 뜬다.
///
///   살아 있는 무대(비 오는 골목과 주인공) 위에 제목과 메뉴.
///   맨 위 버튼: 저장이 있으면 [이어하기] · [무한 모드 이어하기], 그 아래 모드 버튼 [스토리 모드] [무한 모드] [멀티 모드].
///   이어서 붙은 한 묶음: [사전] [편집기] [랭킹] [설정 | 끝내기] (설정과 끝내기는 한 줄을 반씩).
///   Enter · Space = 맨 위 버튼 (저장이 없으면 스토리 모드).
///   저장이 있는데 새로 시작하면 먼저 묻는다 (버튼이든 키든 같은 길을 지난다).
///
/// 직접 붙일 필요 없음 — GameManager가 TitleScreen.Show()로 띄운다 (전용 Canvas를 알아서 만든다).
/// GameManager의 Show Title Screen을 끄면 건너뛴다. 패배 뒤 '다시 시작'도 건너뛴다.
/// </summary>
public class TitleScreen : MonoBehaviour
{
    private static TitleScreen instance;

    /// <summary>떠 있는 동안 true</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>뒤의 무대를 시작 화면 시점으로 보여 주는 중 (고르고 나면 false: 카메라가 전투 시점으로 돌아간다)</summary>
    public static bool ShowsStage { get { return IsOpen && instance != null && !instance.closing; } }

    /// <summary>씬을 다시 불렀을 때 (시작 화면으로 나갔다 올 때) 지난 씬의 '열려 있음'을 잊는다</summary>
    public static void ForgetScene() { IsOpen = false; }

    private CanvasGroup group;
    private Text hintText;
    private Action onStart, onContinue, onEndless, onEndlessContinue, go;   // go = 고른 길 (시작 화면이 걷히며 부른다)
    private string endlessRecord, continueInfo, endlessContinueInfo;
    private bool storyBroken, endlessBroken;   // 저장 파일이 있는데 읽지 못했다
    private bool closing;
    private float shownAt;

    // ─────────────────────────── 진입 ───────────────────────────

    /// <summary>title = 큰 제목, subtitle = 그 아래 이야기 이름, tagline = 한 줄 소개</summary>
    /// continueInfo / onContinue = 저장이 있을 때: '이어하기' 버튼과 그 아래 한 줄 (어디까지 왔는가)
    /// onEndless / endlessInfo = 무한 모드와 그 최고 기록 한 줄. onEndless를 비우면 무한 모드와 랭킹이 없다
    public static void Show(string title, string subtitle, string tagline, Action onStart, string continueInfo = null, Action onContinue = null,
                            Action onEndless = null, string endlessInfo = null, string endlessContinueInfo = null, Action onEndlessContinue = null,
                            bool storyBroken = false, bool endlessBroken = false)
    {
        if (instance == null)
            instance = Create(title, subtitle, tagline, onContinue != null ? continueInfo ?? "" : null, onEndless != null, endlessInfo,
                              onEndlessContinue != null ? endlessContinueInfo ?? "" : null, storyBroken, endlessBroken);
        instance.onEndlessContinue = onEndlessContinue;
        instance.continueInfo = continueInfo;
        instance.endlessContinueInfo = endlessContinueInfo;
        instance.storyBroken = storyBroken;
        instance.endlessBroken = endlessBroken;
        instance.onStart = onStart;
        instance.onContinue = onContinue;
        instance.onEndless = onEndless;
        instance.endlessRecord = endlessInfo;
        instance.closing = false;
        instance.shownAt = Time.unscaledTime;
        instance.group.alpha = 1f;   // 서서히 나타나면 뒤의 빈 무대가 비친다 (부드러운 전환은 ScreenCover가 맡는다)
        instance.group.interactable = true;
        instance.gameObject.SetActive(true);
        IsOpen = true;
    }

    private static bool Ready { get { return instance != null && IsOpen && !instance.closing && !ConfirmBox.IsOpen; } }

    /// <summary>시작 화면을 걷으며 start를 부른다 (묻지 않는다)</summary>
    private static void Go(Action start)
    {
        if (instance == null || !IsOpen || instance.closing || start == null) return;
        instance.go = start;
        instance.closing = true;
        instance.group.interactable = false;
        instance.StartCoroutine(instance.Close());
    }

    /// <summary>스토리 모드를 처음부터 (버튼 · 키 · 모드 고르기). 저장이 있으면 먼저 묻는다</summary>
    public static void Begin()
    {
        if (!Ready) return;
        Action start = instance.onStart;
        if (instance.onContinue != null)
            ConfirmBox.Open("이야기를 처음부터 시작한다", $"지금 저장은 더 이어할 수 없게 된다.\n{instance.continueInfo}", "처음부터 시작", () => Go(start));
        else if (instance.storyBroken)
            ConfirmBox.Open("이야기를 처음부터 시작한다", "읽지 못한 저장 파일이 있다. 시작하면 그 파일은 이름을 바꿔 치워 둔다.", "처음부터 시작", () => Go(start));
        else Go(start);
    }

    /// <summary>이어하기 (버튼 · 저장이 있을 때의 Enter · Space)</summary>
    public static void Continue()
    {
        if (Ready) Go(instance.onContinue);
    }

    /// <summary>무한 모드 이어하기</summary>
    public static void ContinueEndless()
    {
        if (Ready) Go(instance.onEndlessContinue);
    }

    /// <summary>[게임하기]: 모드를 고르는 창</summary>
    public static void Play()
    {
        if (instance == null || !IsOpen || instance.closing) return;
        ModeSelect.Open(instance.group.transform.GetChild(0), instance.onContinue != null, instance.onEndless != null, instance.endlessRecord);
    }

    /// <summary>무한 모드를 1회차부터 (버튼 · 모드 고르기). 저장해 둔 도전이 있으면 먼저 묻는다</summary>
    public static void Endless()
    {
        if (!Ready || instance.onEndless == null) return;
        if (instance.onEndlessContinue != null)
            ConfirmBox.Open("무한 모드를 1회차부터 시작한다", $"저장된 도전은 더 이어할 수 없게 된다.\n{instance.endlessContinueInfo}", "1회차부터 시작", PickAndStartEndless);
        else if (instance.endlessBroken)
            ConfirmBox.Open("무한 모드를 1회차부터 시작한다", "읽지 못한 저장 파일이 있다. 시작하면 그 파일은 이름을 바꿔 치워 둔다.", "1회차부터 시작", PickAndStartEndless);
        else PickAndStartEndless();
    }

    private static void PickAndStartEndless()
    {
        if (instance == null || instance.closing) return;
        // 고를 캐릭터가 둘 이상이면 먼저 고른다
        if (CharacterData.All.Count > 1)
        {
            CharacterSelect.Open(instance.group.transform.GetChild(0), pick =>
            {
                GameManager.ChosenCharacter = pick;
                if (instance != null) Go(instance.onEndless);
            });
            return;
        }
        GameManager.ChosenCharacter = CharacterData.Default;
        Go(instance.onEndless);
    }

    /// <summary>시작 화면을 걷으며 이것을 연다 (멀티 대전). 시작 화면이 열려 있지 않으면 false</summary>
    public static bool BeginWith(Action start)
    {
        if (instance == null || !IsOpen || instance.closing || start == null) return false;
        CharacterSelect.Close();
        Go(start);
        return true;
    }

    /// <summary>캐릭터 선택 없이 정한 캐릭터로 무한 모드를 시작한다 (협동)</summary>
    public static bool EndlessAs(CharacterData character)
    {
        if (instance == null || !IsOpen || instance.closing || instance.onEndless == null) return false;
        CharacterSelect.Close();
        GameManager.ChosenCharacter = character != null ? character : CharacterData.Default;
        Go(instance.onEndless);
        return true;
    }

    private IEnumerator Close()
    {
        yield return null;   // 누른 Enter · Space가 같은 프레임에 첫 대사까지 넘기지 않게
        if (go != null) go();

        // 로딩 화면이 위에서 덮는 동안은 그대로 있다가 걷힌다 (둘이 같이 흐려지면 뒤의 장면이 비친다)
        for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime) yield return null;
        while (group.alpha > 0f)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime / 0.2f);
            yield return null;
        }

        IsOpen = false;
        Destroy(gameObject);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (!closing)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 1f, dt / 0.35f);
            bool free = !RankingPanel.IsOpen && !CompendiumPanel.IsOpen && !CharacterSelect.IsOpen && !SettingsPanel.IsOpen && !ContentEditor.IsOpen &&
                        !ModeSelect.IsOpen && !MultiLobby.IsOpen && !UpdateLogPanel.IsOpen && !LoadingScreen.IsOpen && !ConfirmBox.IsOpen;

            // 업데이트한 뒤 처음 켰으면 바뀐 점을 한 번 보여 준다 (시험 봇이 조종하는 게임은 빼고)
            if (free && group.alpha >= 1f && UpdateLogPanel.Unseen && !MultiTestBot.Running)
            {
                UpdateLogPanel.Open(group.transform.GetChild(0));
                return;
            }

            // 뜨자마자 눌린 키로 넘어가지 않게 잠깐 기다린 뒤부터 받는다
            if (Time.unscaledTime - shownAt > 0.25f && free &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)))
            {
                if (onContinue != null) Continue();
                else if (onEndlessContinue != null) ContinueEndless();
                else Begin();
            }
        }

        float now = Time.unscaledTime;
        if (hintText != null)
        {
            Color c = hintText.color;
            c.a = 0.45f + 0.4f * (0.5f + 0.5f * Mathf.Sin(now * 2.4f));
            hintText.color = c;
        }
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private static TitleScreen Create(string title, string subtitle, string tagline, string continueInfo, bool hasEndless, string endlessInfo,
                                      string endlessContinueInfo, bool storyBroken, bool endlessBroken)
    {
        GameObject go = new GameObject("TitleScreenCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;   // 게임 화면 전부의 위, 로딩 화면(950) 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        UIScale.Limit(scaler, UIScale.FullScreenMax);   // 세로를 꽉 채우는 배치라 더 키우면 잘린다
        go.AddComponent<GraphicRaycaster>();

        TitleScreen screen = go.AddComponent<TitleScreen>();
        screen.group = go.AddComponent<CanvasGroup>();
        Vector2 center = new Vector2(0.5f, 0.5f);

        // 바탕은 비워 둔다: 뒤의 무대(비 오는 골목과 주인공)가 그대로 보인다. 시점은 BattleCamera가 잡는다.
        // 글자가 놓이는 왼쪽만 밤으로 덮고, 아래쪽은 버튼이 읽히게 살짝 누른다
        Image bg = UIBuilder.Panel("Background", go.transform, UITheme.Alpha(Color.black, 0f), false);
        bg.sprite = null;
        UIBuilder.Stretch(bg.rectTransform);
        bg.raycastTarget = true;   // 뒤의 게임 화면을 누르지 못하게

        Image night = UIBuilder.Panel("Night", bg.transform, new Color(0.02f, 0.025f, 0.04f, 0.94f), false);
        night.sprite = ProceduralSprites.LeftFade();
        night.type = Image.Type.Simple;
        night.raycastTarget = false;
        UIBuilder.Place(night.rectTransform, Vector2.zero, new Vector2(0.72f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        Image shade = UIBuilder.Panel("Shade", bg.transform, UITheme.Alpha(Color.black, 0.45f), false);
        shade.sprite = ProceduralSprites.VerticalFade();
        shade.type = Image.Type.Simple;
        shade.raycastTarget = false;
        UIBuilder.Place(shade.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 260f));

        // 왼쪽 단: 제목 → 이야기 이름 → 한 줄 소개 → 메뉴 목록 (모두 왼쪽 정렬, 같은 왼쪽 선)
        Vector2 left = new Vector2(0f, 0.5f);
        const float colLeft = 152f;

        Text big = UIBuilder.Label("Title", bg.transform, title, 112, UITheme.Brass, TextAnchor.MiddleLeft);
        big.fontStyle = FontStyle.Bold;
        big.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIBuilder.Place(big.rectTransform, left, left, left, new Vector2(colLeft - 8f, 304f), new Vector2(1300f, 152f));

        Text sub = UIBuilder.Label("Subtitle", bg.transform, subtitle, 40, UITheme.TextMain, TextAnchor.MiddleLeft);
        UIBuilder.Place(sub.rectTransform, left, left, left, new Vector2(colLeft, 200f), new Vector2(1000f, 56f));

        Text line = UIBuilder.Label("Tagline", bg.transform, "", 24, UITheme.TextMuted, TextAnchor.UpperLeft);   // 회색 소개 글은 두지 않는다
        line.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIBuilder.Place(line.rectTransform, left, left, left, new Vector2(colLeft, 136f), new Vector2(960f, 72f));

        // 메뉴: 같은 너비의 버튼을 위에서 아래로, 하는 일끼리 묶어 사이를 띄운다 (놀기 · 둘러보기 · 설정).
        // 주 버튼(이어하기, 없으면 게임하기) 하나만 황동으로 채우고 나머지는 중립색. 글자는 모두 같은 왼쪽 선에.
        // 이어하기 옆에는 어디까지 왔는지를 적는다
        bool hasSave = continueInfo != null, hasRun = endlessContinueInfo != null;
        const float btnW = 384f, btnH = 48f, playH = 64f, gap = UITheme.S2, groupGap = UITheme.S6;
        float y = hasSave && hasRun ? 152f : 96f;   // 첫 버튼의 윗변 (이어하기가 둘이면 한 칸 위에서 시작해야 아래가 잘리지 않는다)

        // play = 놀기 버튼 (더 크다)
        // icon = 글자 앞의 문양 (IconPainter), turn = 문양을 돌리는 각도
        // x · w = 한 줄을 나눠 쓸 때의 왼쪽 띄움과 너비, advance = 다음 버튼을 아래 줄로
        void MenuButton(string id, string label, string icon, float turn, bool play, bool primary, Action onClick, string note,
                        float x = 0f, float w = btnW, bool advance = true)
        {
            int size = play ? 30 : 24;
            float h = play ? playH : btnH;
            Button b = UIBuilder.Button(id, bg.transform, label, primary ? UITheme.BrassFill : UITheme.InkSolid, size);
            UITheme.StyleButton(b, primary, size);
            Text t = b.GetComponentInChildren<Text>(true);
            // 문양은 모든 버튼에서 같은 너비의 칸 가운데에 둔다 (글자가 같은 왼쪽 선에서 시작하게)
            const float iconCol = 40f;
            float iconSize = play ? 40f : 32f;
            if (t != null)
            {
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.offsetMin = new Vector2(UITheme.S4 + iconCol + UITheme.S3, 0f);
                t.rectTransform.offsetMax = new Vector2(-UITheme.S4, 0f);
            }
            RectTransform ir = UIBuilder.Rect("Icon", b.transform);
            ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f);
            ir.pivot = new Vector2(0.5f, 0.5f);
            ir.anchoredPosition = new Vector2(UITheme.S4 + iconCol * 0.5f, 0f);
            ir.sizeDelta = new Vector2(iconSize, iconSize);
            ir.localRotation = Quaternion.Euler(0f, 0f, turn);
            Image ii = ir.gameObject.AddComponent<Image>();
            ii.sprite = RouteIcons.Get(icon);
            ii.color = primary ? UITheme.TextOnBrass : UITheme.Brass;
            ii.raycastTarget = false;
            Vector2 pos = new Vector2(colLeft + x, y - h * 0.5f);
            UIBuilder.Place((RectTransform)b.transform, left, left, left, pos, new Vector2(w, h));
            b.onClick.AddListener(() => onClick());
            if (!string.IsNullOrEmpty(note))
            {
                Text n = UIBuilder.Label(id + "Note", bg.transform, note, 20, UITheme.TextMuted, TextAnchor.MiddleLeft);
                UIBuilder.Place(n.rectTransform, left, left, left, pos + new Vector2(w + UITheme.S6, 0f), new Vector2(560f, h));
            }
            if (advance) y -= h + gap;
        }

        // 놀기: 이어하기 + 모드 버튼 (모드 창을 거치지 않고 바로 고른다)
        if (hasSave) MenuButton("ContinueButton", "이어하기", IconPainter.ItemKey, 0f, true, true, Continue, continueInfo);
        if (hasRun) MenuButton("ContinueEndlessButton", "무한 모드 이어하기", IconPainter.ItemKey, 0f, true, !hasSave, ContinueEndless, endlessContinueInfo);
        const string unread = "저장 파일을 읽지 못했다";
        MenuButton("StoryButton", "스토리 모드", IconPainter.Start, -90f, true, !hasSave && !hasRun, Begin, hasSave ? "처음부터 새로 시작" : storyBroken ? unread : null);
        if (hasEndless) MenuButton("EndlessButton", "무한 모드", IconPainter.ItemHourglass, 0f, true, false, Endless, endlessBroken ? unread : endlessInfo);
        MenuButton("MultiButton", "멀티 모드", IconPainter.Fight, 0f, true, false, MultiLobby.Open, null);
        y -= groupGap;
        // 둘러보기 · 만들기 · 설정: 한 묶음. 설정과 끝내기는 한 줄을 반씩 나눠 쓴다
        MenuButton("CompendiumButton", "사전", IconPainter.Book, 0f, false, false, () => CompendiumPanel.Open(bg.transform), null);
        MenuButton("EditorButton", "편집기", IconPainter.Wrench, 0f, false, false, ContentEditor.Open, null);
        if (hasEndless) MenuButton("RankingButton", "랭킹", IconPainter.Trophy, 0f, false, false, () => RankingPanel.Open(bg.transform), null);
        float half = (btnW - gap) * 0.5f;
        MenuButton("SettingsButton", "설정", IconPainter.GearSmall, 0f, false, false, SettingsPanel.Open, null, 0f, half, false);
        MenuButton("QuitButton", "끝내기", IconPainter.Event, 0f, false, false, Quit, null, half + gap, half);

        // 오른쪽 아래: 지금 버전 = 업데이트 로그 열기
        Vector2 corner = new Vector2(1f, 0f);
        Button log = UIBuilder.Button("UpdateLogButton", bg.transform, "업데이트 로그  v" + UpdateHistory.Current, UITheme.InkSolid, 20);
        UITheme.StyleButton(log, false, 20);
        UIBuilder.Place((RectTransform)log.transform, corner, corner, corner, new Vector2(-UITheme.S6, UITheme.S6), new Vector2(272f, 48f));
        log.onClick.AddListener(() => UpdateLogPanel.Open(bg.transform));

        go.SetActive(false);
        return screen;
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; IsOpen = false; }
    }
}
