using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 멀티 모드 대기실 (시작 화면 [멀티 모드]).
///   첫 화면: 내 이름 · [대전] / [모험] 중 골라 방 만들기 · 방 코드로 들어가기
///   방 화면: 방 코드 · 참가자(방장 · 준비 · 끊김) · 내 캐릭터 · [준비] 또는 (방장) [시작] · [나가기]
/// 고른 캐릭터는 방 안에 msg(kind "pick")로 알리고, 방장이 시작하면 모두의 것을 start에 모아 보낸다.
/// </summary>
public class MultiLobby : MonoBehaviour
{
    private const int MaxRows = 3;

    private static MultiLobby instance;

    public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }

    /// <summary>방을 만드는 중인가</summary>
    public static bool Busy { get { return instance != null && instance.busy; } }

    private GameObject choosePage, roomPage;
    private InputField nameInput, codeInput;
    private Text codeCaption;
    private Button viaLan, viaNet;

    /// <summary>이 빌드가 인터넷 방을 열 수 있는가 (Unity 클라우드 프로젝트에 연결돼 있을 때만). 아니면 고르는 버튼을 두지 않는다</summary>
    private static bool HasInternet { get { return !string.IsNullOrEmpty(Application.cloudProjectId); } }

    /// <summary>방을 만들 때 쓸 연결: true = 같은 와이파이, false = 인터넷 서버 (마지막 고른 것을 기억)</summary>
    private static bool ViaLan
    {
        get { return !HasInternet || PlayerPrefs.GetInt("mp.room.lan", 0) == 1; }   // 인터넷 방은 같은 와이파이에서도 된다
        set { PlayerPrefs.SetInt("mp.room.lan", value ? 1 : 0); PlayerPrefs.Save(); }
    }
    private Text chooseStatus;
    private Button[] createButtons = new Button[2];

    private Text codeText, modeText, roomStatus, startHint;
    private readonly Text[] rowName = new Text[MaxRows], rowState = new Text[MaxRows];
    private readonly Image[] rowBg = new Image[MaxRows];
    private Transform characterRow;
    private readonly List<Button> characterButtons = new List<Button>();
    private Text charCaption;

    // 대전: 들고 갈 덱 (캐릭터마다 시작 덱 + 편집기 [덱] 탭에서 만든 덱)
    private GameObject deckRow;
    private Text deckLabel;
    private Button deckPrev, deckNext;
    private readonly List<DuelDeck> deckOptions = new List<DuelDeck>();
    private int deckIndex;
    private string myDeckJson;
    private static string lastDeckName;   // 다시 열어도 고른 덱을 기억
    private Button readyButton, startButton, leaveButton;

    private bool busy;              // 방을 만드는 중 · 찾는 중
    private bool myReady;
    private string myCharacter;
    private int lastMemberCount;
    private readonly Dictionary<int, NetPick> picks = new Dictionary<int, NetPick>();

    // ─────────────────────────── 열기 · 닫기 ───────────────────────────

    public static void Open()
    {
        if (instance == null) instance = Create();
        instance.gameObject.SetActive(true);
        instance.Hook(true);
        instance.nameInput.text = Ranking.PlayerName;
        if (HasInternet) NetClient.WarmUp();
        if (NetClient.InRoom) instance.ShowRoom(); else instance.ShowChoose("");
    }

    public static void Close()
    {
        if (instance == null) return;
        // 방을 만드는 중(인터넷은 몇 초 걸린다)에 닫아도 물린다. 두면 화면 없이 방이 열린다
        if ((NetClient.InRoom || instance.busy) && !MultiSession.Active) NetClient.Ensure().Leave();
        instance.Hook(false);
        instance.gameObject.SetActive(false);
    }

    private bool hooked;
    private void Hook(bool on)
    {
        NetClient net = NetClient.Ensure();
        if (on == hooked) return;
        hooked = on;
        if (on)
        {
            net.RosterChanged += OnRoster;
            net.StatusChanged += OnStatus;
            net.Failed += OnFailed;
            net.Received += OnReceived;
        }
        else
        {
            net.RosterChanged -= OnRoster;
            net.StatusChanged -= OnStatus;
            net.Failed -= OnFailed;
            net.Received -= OnReceived;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && choosePage.activeSelf && !nameInput.isFocused && !codeInput.isFocused) Close();
    }

    void OnDestroy()
    {
        if (hooked && NetClient.Instance != null) Hook(false);
        if (instance == this) instance = null;
    }

    // ─────────────────────────── 첫 화면 ───────────────────────────

    private void ShowChoose(string status)
    {
        choosePage.SetActive(true);
        roomPage.SetActive(false);
        chooseStatus.text = status;
        SetBusy(false);
    }

    /// <summary>방을 열 연결 고르기 (고른 쪽이 황동 버튼)</summary>
    private void SetVia(bool lan)
    {
        ViaLan = lan;
        UITheme.StyleToggle(viaLan, lan, 22);
        UITheme.StyleToggle(viaNet, !lan, 22);
    }

    private void SetBusy(bool b)
    {
        busy = b;
        foreach (Button c in createButtons) c.interactable = !b;
    }

    private void SaveName()
    {
        if (!string.IsNullOrEmpty(nameInput.text)) Ranking.PlayerName = nameInput.text;
        nameInput.text = Ranking.PlayerName;
    }

    private void CreateRoom(string mode)
    {
        if (busy) return;
        SaveName();
        SetBusy(true);
        chooseStatus.text = NetModes.Label(mode) + (ViaLan ? " 방을 여는 중…" : " 방을 인터넷 서버에 만드는 중…");
        NetClient.Ensure().CreateRoom(mode, ViaLan, (code, error) =>
        {
            if (this == null) return;
            if (code == null) { ShowChoose(Bad(error)); return; }
            EnterRoom(code);
        });
    }

    /// <summary>시험용 (MultiTestBot): 대기실을 열고 이 코드의 방으로 들어간다</summary>
    public static void JoinCode(string code)
    {
        Open();
        instance.codeInput.text = code;
        instance.JoinByCode();
    }

    /// <summary>시험용 (MultiTestBot): 대기실을 열고 이 모드의 방을 만든다</summary>
    public static void HostCode(string mode)
    {
        Open();
        instance.CreateRoom(mode);
    }

    /// <summary>시험용: 방장이고 minPlayers명 이상 모두 준비됐으면 시작</summary>
    public static void StartIfReady(int minPlayers)
    {
        if (instance == null || NetClient.Instance == null || NetClient.Instance.Members.Length < minPlayers) return;
        string why;
        if (instance.CanStart(out why)) instance.StartGame();
    }

    /// <summary>시험용: 아직 준비하지 않았으면 준비</summary>
    public static void ReadyUp()
    {
        if (instance != null && !instance.myReady && NetClient.InRoom && !MultiSession.Active) instance.ToggleReady();
    }

    private void JoinByCode()
    {
        if (busy) return;
        // 들어갈 때는 넣은 글로 알아서 고른다: 주소(점이 있음) = 같은 와이파이, 여섯 글자 = 인터넷 서버
        string code = (codeInput.text ?? "").Trim().ToUpperInvariant();
        if (NetClient.Direct && code.Length == 0) code = NetClient.DirectCode;
        bool ok = code == NetClient.DirectCode || NetClient.IsAddress(code) || (code.Length == 6 && code.IndexOf('.') < 0);
        if (!ok) { chooseStatus.text = Bad("방장 화면의 주소(192.168.0.12 같은)나 코드(여섯 글자)를 넣자"); return; }
        SaveName();
        EnterRoom(code);   // 가득 찼거나 시작한 방이면 방장이 거절한다 (OnFailed)
    }

    private void EnterRoom(string code)
    {
        picks.Clear();
        myReady = false;
        lastMemberCount = 0;
        if (string.IsNullOrEmpty(myCharacter) && CharacterData.Default != null) myCharacter = CharacterData.Default.characterName;
        NetClient.Ensure();
        ShowRoom();   // 접속이 바로 실패해도 그 안내가 빈 방 화면에 덮이지 않게 방을 먼저 연다
        NetClient.Instance.Join(code);
    }

    // ─────────────────────────── 방 화면 ───────────────────────────

    private void ShowRoom()
    {
        SetBusy(false);
        choosePage.SetActive(false);
        roomPage.SetActive(true);
        BuildCharacterButtons();
        BuildDeckOptions();
        Refresh();
    }

    private void OnStatus()
    {
        if (roomPage.activeSelf) Refresh();
    }

    private void OnRoster()
    {
        NetClient net = NetClient.Instance;
        // 새로 들어온 사람도 내 고름을 알도록, 사람 수가 늘면 다시 알린다
        int count = net.Members.Length;
        if (net.Status == NetClient.Link.Online && count != lastMemberCount) SendPick();
        lastMemberCount = count;
        // 끊겼다 다시 붙으면 서버의 준비 표시를 따른다
        foreach (NetMember m in net.Members) if (m.seat == net.Seat) myReady = m.ready;
        if (roomPage.activeSelf) Refresh();
    }

    private void OnFailed(string code)
    {
        string why;
        switch (code)
        {
            case "full": why = "방이 가득 찼다"; break;
            case "started": why = "이미 시작한 방이다"; break;
            case "version":
                string host = NetClient.Instance != null ? NetClient.Instance.HostVersion : null;
                why = "게임 버전이 달라 함께할 수 없다" + (string.IsNullOrEmpty(host) ? "" : $" (방장 {host}, 나 {NetClient.GameVersion})");
                break;
            case "relay_lost": why = "인터넷이 끊겨 방이 닫혔다. 방을 다시 만들자"; break;
            case "gone":
            case "no_room": why = "그런 방이 없다. 코드를 다시 확인하자"; break;
            case "host_left": why = "방장이 나갔다"; break;
            case "no_service": why = "온라인 연결 서버에 닿지 못했다. 인터넷 연결을 확인하고 잠시 뒤 다시 해 보자"; break;
            default: why = "방장에게 닿지 못했다. 인터넷 연결을 확인하자"; break;
        }
        ShowChoose(Bad(why));
    }

    private void OnReceived(NetMessage m)
    {
        if (m.t == "msg" && m.payload != null && m.payload.kind == "pick")
        {
            picks[m.from] = new NetPick { seat = m.from, character = m.payload.character, deck = m.payload.deck };
            if (roomPage.activeSelf) Refresh();
        }
        else if (m.t == "start")
        {
            MultiSession.Begin(m, NetClient.Instance.Seat);
            if (MultiSession.IsAdventure) { CoopRun.StartRun(); return; }   // 모험: 무한 모드식 지도를 함께
            if (MultiSession.IsDuel) { DuelRun.Start(); return; }          // 대전: 고른 덱끼리
            if (roomPage.activeSelf) Refresh();
        }
    }

    private bool IsDuelRoom { get { return NetClient.Instance != null && NetClient.Instance.Mode == NetModes.Duel; } }

    private void SendPick()
    {
        if (IsDuelRoom && deckOptions.Count > 0)
        {
            DuelDeck d = deckOptions[deckIndex];
            myCharacter = d.Character != null ? d.Character.characterName : myCharacter;
            myDeckJson = JsonUtility.ToJson(d);
            NetClient.Instance.Send(new NetPayload { kind = "pick", character = myCharacter, deck = myDeckJson });
            return;
        }
        myDeckJson = null;
        NetClient.Instance.Send(new NetPayload { kind = "pick", character = myCharacter });
    }

    /// <summary>대전 덱 목록: 캐릭터마다 시작 덱, 그다음 편집기에서 만든 덱</summary>
    private void BuildDeckOptions()
    {
        deckOptions.Clear();
        foreach (CharacterData ch in CharacterData.All) if (ch != null) deckOptions.Add(DuelDeck.Starter(ch));
        foreach (CustomDeck d in CustomContent.Library.decks) if (d != null) deckOptions.Add(DuelDeck.From(d));
        deckIndex = Mathf.Max(0, deckOptions.FindIndex(d => d.name == lastDeckName));
    }

    private void CycleDeck(int step)
    {
        if (MultiSession.Active || deckOptions.Count == 0) return;
        deckIndex = (deckIndex + step + deckOptions.Count) % deckOptions.Count;
        lastDeckName = deckOptions[deckIndex].name;
        SendPick();
        Refresh();
    }

    private static string DeckLine(DuelDeck d)
    {
        if (d == null) return "";
        string ch = d.Character != null ? d.Character.characterName : "?";
        return d.starter ? $"{ch} 시작 덱" : $"★ {d.name}  <size={UIPrefs.Size(18)}><color={UITheme.HexMuted}>{ch} · {d.cards.Count}장</color></size>";
    }

    private void Pick(string character)
    {
        if (MultiSession.Active) return;
        myCharacter = character;
        SendPick();
        Refresh();
    }

    private void ToggleReady()
    {
        myReady = !myReady;
        NetClient.Instance.SetReady(myReady);
        Refresh();
    }

    private void StartGame()
    {
        NetClient net = NetClient.Instance;
        if (!CanStart(out _)) return;
        List<NetPick> all = new List<NetPick>();
        foreach (NetMember m in net.Members)
        {
            NetPick p;
            picks.TryGetValue(m.seat, out p);
            string character = m.seat == net.Seat ? myCharacter : p != null ? p.character : null;
            if (string.IsNullOrEmpty(character) && CharacterData.Default != null) character = CharacterData.Default.characterName;
            string deck = m.seat == net.Seat ? myDeckJson : p != null ? p.deck : null;
            all.Add(new NetPick { seat = m.seat, name = m.name, character = character, deck = net.Mode == NetModes.Duel ? deck : null });
        }
        net.StartGame(new NetPayload { kind = "start", mode = net.Mode, picks = all.ToArray() });
        startButton.interactable = false;
    }

    /// <summary>시작할 수 있는가: 방장 · 모두 연결 · (방장 말고) 모두 준비 · 대전은 꼭 두 명</summary>
    private bool CanStart(out string why)
    {
        NetClient net = NetClient.Instance;
        why = "";
        if (net == null || net.Status != NetClient.Link.Online || MultiSession.Active) return false;
        if (!net.IsHost) { why = "방장이 시작하기를 기다린다"; return false; }
        int n = net.Members.Length;
        if (net.Mode == NetModes.Duel && n < 2) { why = "상대가 들어오기를 기다린다"; return false; }
        foreach (NetMember m in net.Members)
        {
            if (!m.connected) { why = m.name + "의 연결이 끊겼다"; return false; }
            if (m.seat != net.Seat && !m.ready) { why = Josa.I(m.name) + " 아직 준비하지 않았다"; return false; }
        }
        why = net.Mode == NetModes.Adventure && n == 1 ? "친구에게 코드를 알려 주자. 혼자서도 떠날 수 있다" : "모두 준비됐다";
        return true;
    }

    private void Refresh()
    {
        NetClient net = NetClient.Instance;
        if (net == null) return;

        codeText.text = net.RoomCode ?? "";
        bool lan = net.LanRoom;
        codeText.fontSize = lan ? 44 : 64;   // 주소는 길어서 작게
        if (codeCaption != null) codeCaption.text = lan ? "방 주소 (같은 와이파이에서만)" : "방 코드 (인터넷 서버)";
        string mode = string.IsNullOrEmpty(net.Mode) ? "" : NetModes.Label(net.Mode);
        int max = string.IsNullOrEmpty(net.Mode) ? MaxRows : NetModes.Max(net.Mode);
        modeText.text = mode;

        switch (net.Status)
        {
            case NetClient.Link.Connecting: roomStatus.text = "방에 들어가는 중…"; break;
            case NetClient.Link.Reconnecting: roomStatus.text = $"<color={UITheme.HexTension}>연결이 끊겨 다시 붙는 중…</color>"; break;
            case NetClient.Link.Online:
                roomStatus.text = MultiSession.Active ? $"<color={UITheme.HexGood}>판이 시작됐다</color>"
                    : $"{net.Members.Length}/{max}";
                break;
            default: roomStatus.text = ""; break;
        }

        // 참가자 줄 (자리 순서)
        for (int i = 0; i < MaxRows; i++)
        {
            bool shown = i < max;
            rowBg[i].gameObject.SetActive(shown);
            if (!shown) continue;
            NetMember m = null;
            foreach (NetMember x in net.Members) if (x.seat == i) m = x;
            if (m == null)
            {
                rowName[i].text = $"<color={UITheme.HexDim}>빈 자리</color>";
                rowState[i].text = "";
                UITheme.StylePanel(rowBg[i], UITheme.Inset, null);
                continue;
            }
            bool mine = m.seat == net.Seat, host = m.id == net.HostId;
            string character = mine ? myCharacter : picks.TryGetValue(m.seat, out NetPick p) ? p.character : null;
            if (net.Mode == NetModes.Duel)   // 대전: 캐릭터 대신 들고 온 덱
                character = mine ? (deckOptions.Count > 0 ? DeckLine(deckOptions[deckIndex]) : character)
                                 : picks.TryGetValue(m.seat, out NetPick dp) && DuelDeck.Parse(dp.deck) != null ? DeckLine(DuelDeck.Parse(dp.deck)) : character;
            rowName[i].text = $"<color={(mine ? UITheme.HexPlayer : UITheme.HexText)}>{m.name}</color>"
                + (host ? $"  <color={UITheme.HexBrass}><size={UIPrefs.Size(18)}>방장</size></color>" : "")
                + (mine ? $"  <color={UITheme.HexDim}><size={UIPrefs.Size(18)}>나</size></color>" : "")
                + (string.IsNullOrEmpty(character) ? "" : $"\n<size={UIPrefs.Size(18)}><color={UITheme.HexMuted}>{character}</color></size>");
            rowState[i].text = !m.connected ? $"<color={UITheme.HexBad}>연결 끊김</color>"
                : host ? $"<color={UITheme.HexBrass}>방장</color>"
                : m.ready ? $"<color={UITheme.HexGood}>준비 완료</color>"
                : $"<color={UITheme.HexDim}>고르는 중</color>";
            UITheme.StylePanel(rowBg[i], mine ? UITheme.BrassDeep : UITheme.Raised, mine ? (Color?)UITheme.Alpha(UITheme.Brass, 0.5f) : null);
        }

        // 캐릭터 버튼: 고른 것만 황동
        foreach (Button b in characterButtons)
        {
            bool on = b.name == "Char " + myCharacter;
            UITheme.StyleToggle(b, on, 21);
            b.interactable = !MultiSession.Active && !(myReady && !net.IsHost);
        }
        bool duel = net.Mode == NetModes.Duel;
        characterRow.gameObject.SetActive(!duel);
        deckRow.SetActive(duel);
        charCaption.text = duel ? "들고 갈 덱  <size=18>(편집기 [덱] 탭에서 만든다)</size>" : "내 캐릭터";
        if (duel && deckOptions.Count > 0)
        {
            deckLabel.text = DeckLine(deckOptions[deckIndex]);
            bool pickable = !MultiSession.Active && !(myReady && !net.IsHost);
            deckPrev.interactable = deckNext.interactable = pickable;
        }

        bool online = net.Status == NetClient.Link.Online && !MultiSession.Active;
        readyButton.gameObject.SetActive(!net.IsHost);
        startButton.gameObject.SetActive(net.IsHost);
        readyButton.interactable = online;
        SetLabel(readyButton, myReady ? "준비 풀기" : "준비");
        UITheme.StyleButton(readyButton, !myReady, 24);
        bool can = CanStart(out string why);
        startButton.interactable = can;
        startHint.text = MultiSession.Active ? "" : net.IsHost ? why : myReady ? "방장이 시작하기를 기다린다" : "";
    }

    private static void SetLabel(Button b, string text)
    {
        Text t = b.GetComponentInChildren<Text>(true);
        if (t != null) t.text = text;
    }

    private static string Bad(string s) { return $"<color={UITheme.HexBad}>{s}</color>"; }

    private void BuildCharacterButtons()
    {
        if (characterButtons.Count > 0) return;
        List<CharacterData> all = CharacterData.All;
        float gap = UITheme.S2;
        int n = Mathf.Max(1, all.Count);
        float w = Mathf.Floor((LeftW - gap * (n - 1)) / n / 4f) * 4f;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterData ch = all[i];
            if (ch == null) continue;
            string label = string.IsNullOrEmpty(ch.epithet) || w < 190f ? ch.characterName : ch.characterName + $"\n<size=18>{ch.epithet}</size>";
            Button b = UIBuilder.Button("Char " + ch.characterName, characterRow, label, UITheme.InkSolid, 21);
            Text t = b.GetComponentInChildren<Text>(true);
            if (t != null)
            {
                t.supportRichText = true;
                t.lineSpacing = 0.95f;
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.offsetMin = new Vector2(UITheme.S4, 0f);
                t.rectTransform.offsetMax = new Vector2(-UITheme.S2, 0f);
            }
            TL((RectTransform)b.transform, i * (w + gap), 0f, w, 56f);
            string name = ch.characterName;
            b.onClick.AddListener(() => Pick(name));
            characterButtons.Add(b);
        }
    }

    private void Leave()
    {
        if (NetClient.Instance != null) NetClient.Instance.Leave();
        MultiSession.End();
        ShowChoose("");
    }

    // ─────────────────────────── 생성 ───────────────────────────

    // 창 안 배치: 왼쪽 위 기준 (x, y는 창의 왼쪽 위에서 오른쪽 · 아래로). 4의 배수만 쓴다.
    // 왼쪽 넓은 칸 = 하는 일 (모드 고르기 · 참가자 · 캐릭터) / 오른쪽 좁은 칸 = 들고 있을 정보 (이름 · 코드)
    private const float WinW = 1120f, WinH = 640f, Pad = 48f, LeftW = 608f, RightX = 704f, RightW = 368f;

    private static void TL(RectTransform rt, float x, float y, float w, float h)
    {
        Vector2 tl = new Vector2(0f, 1f);
        UIBuilder.Place(rt, tl, tl, tl, new Vector2(x, -y), new Vector2(w, h));
    }

    private static Text Caption(Transform parent, string name, string text, float x, float y, float w)
    {
        Text t = UIBuilder.Label(name, parent, text, 20, UITheme.TextMuted, TextAnchor.MiddleLeft);
        t.supportRichText = true;
        TL(t.rectTransform, x, y, w, 28f);
        return t;
    }

    private static MultiLobby Create()
    {
        GameObject go = new GameObject("MultiLobbyCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 920;   // 시작 화면(900) 위, 편집기(930) · 로딩 화면(950) 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        MultiLobby lobby = go.AddComponent<MultiLobby>();

        Vector2 center = new Vector2(0.5f, 0.5f);

        // 뒤의 시작 화면 글자가 비치지 않게 짙게 가린다
        Image dim = UIBuilder.Panel("Dim", go.transform, UITheme.Alpha(UITheme.Backdrop, 0.9f), false);
        dim.sprite = null;
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        RectTransform fit = UIFit.Wrap(dim.transform, new Vector2(WinW, WinH));   // UI를 키운 좁은 화면에서도 잘리지 않게
        Image window = UIBuilder.Panel("Window", fit, UITheme.Window);
        UIBuilder.Place(window.rectTransform, center, center, center, Vector2.zero, new Vector2(WinW, WinH));
        UITheme.Elevate(window, 0.7f);
        UIPop.Ensure(window.gameObject, 0.95f, 0.16f);

        Text title = UIBuilder.Label("Title", window.transform, "멀티 모드", 40, UITheme.TextMain, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        TL(title.rectTransform, Pad, 40f, 600f, 56f);

        // ── 첫 화면: 왼쪽 = 모드 두 줄 / 오른쪽 = 이름 · 코드로 들어가기 ──
        RectTransform choose = UIBuilder.Rect("Choose", window.transform);
        UIBuilder.Stretch(choose);
        lobby.choosePage = choose.gameObject;


        ModeRow(lobby, choose, 0, NetModes.Duel, "대전", "친구와 1:1 · 편집기로 만든 덱을 들고 싸운다.\n둘이 몰래 계획하고 함께 시계를 돌린다.", 152f);
        ModeRow(lobby, choose, 1, NetModes.Adventure, "모험", "최대 3명이 함께 무한 모드처럼 갈래길을 오른다.\n인원이 많을수록 적이 강해진다.", 264f);

        // ── 방을 만들 때 쓸 연결: 같은 와이파이 / 인터넷 서버 ──
        Caption(choose, "ViaLabel", HasInternet ? "방을 열 연결" : "같은 와이파이에 있는 사람과 할 수 있다", Pad, 384f, LeftW);
        if (HasInternet)
        {
            float half = (LeftW - UITheme.S4) * 0.5f;
            lobby.viaLan = UIBuilder.Button("ViaLan", choose, "같은 와이파이", UITheme.InkSolid, 22);
            TL((RectTransform)lobby.viaLan.transform, Pad, 416f, half, 52f);
            lobby.viaLan.onClick.AddListener(() => lobby.SetVia(true));
            lobby.viaNet = UIBuilder.Button("ViaNet", choose, "인터넷 서버", UITheme.InkSolid, 22);
            TL((RectTransform)lobby.viaNet.transform, Pad + half + UITheme.S4, 416f, half, 52f);
            lobby.viaNet.onClick.AddListener(() => lobby.SetVia(false));
            lobby.SetVia(ViaLan);
        }

        Caption(choose, "NameLabel", "내 이름", RightX, 152f, RightW);
        lobby.nameInput = Field(choose, RightX, 184f, RightW, 52f, "이름 (16자까지)", 16);
        lobby.nameInput.onEndEdit.AddListener(_ => lobby.SaveName());

        Caption(choose, "CodeLabel", HasInternet ? "받은 주소나 코드로 들어가기" : "받은 주소로 들어가기", RightX, 268f, RightW);
        lobby.codeInput = Field(choose, RightX, 300f, 208f, 52f, HasInternet ? "주소나 코드" : "주소", 15);   // 주소는 255.255.255.255 까지 15자
        lobby.codeInput.textComponent.fontSize = 22;
        lobby.codeInput.onValidateInput = (text, index, ch) =>
        {
            ch = char.ToUpperInvariant(ch);
            return (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '.' ? ch : '\0';
        };
        lobby.codeInput.onEndEdit.AddListener(_ =>
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) lobby.JoinByCode();
        });
        Button join = UIBuilder.Button("Join", choose, "들어가기", UITheme.InkSolid, 22);
        UITheme.StyleButton(join, false, 22);
        TL((RectTransform)join.transform, RightX + 208f + UITheme.S4, 300f, RightW - 208f - UITheme.S4, 52f);
        join.onClick.AddListener(lobby.JoinByCode);

        lobby.chooseStatus = UIBuilder.Label("Status", choose, "", 20, UITheme.TextMain, TextAnchor.UpperLeft);
        lobby.chooseStatus.supportRichText = true;
        TL(lobby.chooseStatus.rectTransform, RightX, 376f, RightW, 96f);

        Button close = UIBuilder.Button("Close", choose, "닫기 (Esc)", UITheme.InkSolid, 20);
        UITheme.StyleButton(close, false, 20);
        TL((RectTransform)close.transform, WinW - Pad - 200f, WinH - 40f - 52f, 200f, 52f);
        close.onClick.AddListener(Close);

        // ── 방 화면: 왼쪽 = 참가자 · 캐릭터(덱) / 오른쪽 = 방 코드 · 안내 ──
        RectTransform room = UIBuilder.Rect("Room", window.transform);
        UIBuilder.Stretch(room);
        lobby.roomPage = room.gameObject;

        lobby.modeText = UIBuilder.Label("Mode", room, "", 20, UITheme.TextMain, TextAnchor.MiddleLeft);
        lobby.modeText.supportRichText = true;
        TL(lobby.modeText.rectTransform, Pad, 96f, LeftW, 28f);

        Caption(room, "SeatsCaption", "참가자", Pad, 152f, 160f);
        lobby.roomStatus = UIBuilder.Label("RoomStatus", room, "", 18, UITheme.TextMain, TextAnchor.MiddleRight);
        lobby.roomStatus.supportRichText = true;
        TL(lobby.roomStatus.rectTransform, Pad + 160f, 152f, LeftW - 160f, 28f);

        Vector2 midLeft = new Vector2(0f, 0.5f), midRight = new Vector2(1f, 0.5f);
        for (int i = 0; i < MaxRows; i++)
        {
            Image row = UIBuilder.Panel("Seat " + i, room, UITheme.Raised);
            TL(row.rectTransform, Pad, 192f + i * 72f, LeftW, 64f);
            Text no = UIBuilder.Label("No", row.transform, (i + 1).ToString(), 24, UITheme.TextDim, TextAnchor.MiddleCenter);
            UIBuilder.Place(no.rectTransform, midLeft, midLeft, midLeft, new Vector2(UITheme.S2, 0f), new Vector2(40f, 64f));
            Text name = UIBuilder.Label("Name", row.transform, "", 22, UITheme.TextMain, TextAnchor.MiddleLeft);
            name.supportRichText = true;
            UIBuilder.Place(name.rectTransform, midLeft, midLeft, midLeft, new Vector2(56f, 0f), new Vector2(380f, 64f));
            Text state = UIBuilder.Label("State", row.transform, "", 20, UITheme.TextMain, TextAnchor.MiddleRight);
            state.supportRichText = true;
            UIBuilder.Place(state.rectTransform, midRight, midRight, midRight, new Vector2(-UITheme.S6, 0f), new Vector2(160f, 64f));
            lobby.rowBg[i] = row;
            lobby.rowName[i] = name;
            lobby.rowState[i] = state;
        }

        lobby.charCaption = Caption(room, "CharCaption", "내 캐릭터", Pad, 432f, LeftW);
        RectTransform chars = UIBuilder.Rect("Characters", room);
        TL(chars, Pad, 464f, LeftW, 56f);
        lobby.characterRow = chars;

        // 대전: ◀ 덱 이름 ▶ (왼쪽 칸 폭에 맞춘다)
        RectTransform decks = UIBuilder.Rect("Decks", room);
        TL(decks, Pad, 464f, LeftW, 56f);
        lobby.deckRow = decks.gameObject;
        lobby.deckPrev = UIBuilder.Button("Prev", decks, "◀", UITheme.InkSolid, 24);
        UITheme.StyleButton(lobby.deckPrev, false, 24);
        TL((RectTransform)lobby.deckPrev.transform, 0f, 0f, 56f, 56f);
        lobby.deckPrev.onClick.AddListener(() => lobby.CycleDeck(-1));
        Image deckBg = UIBuilder.Panel("Box", decks, UITheme.BrassDeep);
        TL(deckBg.rectTransform, 56f + UITheme.S2, 0f, LeftW - 2f * (56f + UITheme.S2), 56f);
        UITheme.Border(deckBg, UITheme.Alpha(UITheme.Brass, 0.5f));
        lobby.deckLabel = UIBuilder.Label("Name", deckBg.transform, "", 22, UITheme.Brass, TextAnchor.MiddleLeft);
        lobby.deckLabel.supportRichText = true;
        UIBuilder.Stretch(lobby.deckLabel.rectTransform, UITheme.S4);
        lobby.deckNext = UIBuilder.Button("Next", decks, "▶", UITheme.InkSolid, 24);
        UITheme.StyleButton(lobby.deckNext, false, 24);
        TL((RectTransform)lobby.deckNext.transform, LeftW - 56f, 0f, 56f, 56f);
        lobby.deckNext.onClick.AddListener(() => lobby.CycleDeck(1));
        decks.gameObject.SetActive(false);

        lobby.codeCaption = Caption(room, "CodeCaption", "방 코드", RightX, 152f, RightW);
        lobby.codeText = UIBuilder.Label("Code", room, "", 64, UITheme.TextMain, TextAnchor.MiddleLeft);
        lobby.codeText.fontStyle = FontStyle.Bold;
        TL(lobby.codeText.rectTransform, RightX, 184f, RightW, 80f);
        Button copy = UIBuilder.Button("Copy", room, "복사", UITheme.InkSolid, 20);
        UITheme.StyleButton(copy, false, 20);
        TL((RectTransform)copy.transform, RightX, 272f, 160f, 48f);
        copy.onClick.AddListener(() =>
        {
            if (NetClient.Instance == null) return;
            GUIUtility.systemCopyBuffer = NetClient.Instance.RoomCode;
            lobby.startHint.text = NetClient.Instance.LanRoom ? "방 주소를 복사했다" : "방 코드를 복사했다";
        });

        lobby.startHint = UIBuilder.Label("Hint", room, "", 20, UITheme.TextMuted, TextAnchor.UpperLeft);
        lobby.startHint.supportRichText = true;
        TL(lobby.startHint.rectTransform, RightX, 352f, RightW, 112f);

        // 아래: 나가기는 왼쪽, 할 일(준비 · 시작)은 오른쪽 — 주 버튼은 하나
        float by = WinH - 40f - 56f;
        lobby.leaveButton = UIBuilder.Button("Leave", room, "나가기", UITheme.InkSolid, 22);
        UITheme.StyleButton(lobby.leaveButton, false, 22);
        TL((RectTransform)lobby.leaveButton.transform, Pad, by, 200f, 56f);
        lobby.leaveButton.onClick.AddListener(lobby.Leave);

        lobby.readyButton = UIBuilder.Button("Ready", room, "준비", UITheme.BrassFill, 24);
        UITheme.StyleButton(lobby.readyButton, true, 24);
        TL((RectTransform)lobby.readyButton.transform, WinW - Pad - RightW, by, RightW, 56f);
        lobby.readyButton.onClick.AddListener(lobby.ToggleReady);

        lobby.startButton = UIBuilder.Button("Start", room, "시작", UITheme.BrassFill, 24);
        UITheme.StyleButton(lobby.startButton, true, 24);
        TL((RectTransform)lobby.startButton.transform, WinW - Pad - RightW, by, RightW, 56f);
        lobby.startButton.onClick.AddListener(lobby.StartGame);

        room.gameObject.SetActive(false);
        // 읽는 글은 글자 크기 설정을 따른다 (버튼 · 입력칸 · 길이에 따라 크기를 바꾸는 방 코드는 그대로)
        foreach (Text t in window.GetComponentsInChildren<Text>(true))
            if (t != lobby.codeText && t.GetComponentInParent<Button>(true) == null && t.GetComponentInParent<InputField>(true) == null)
                UIPrefs.BindText(t, t.fontSize);
        go.SetActive(false);
        return lobby;
    }

    /// <summary>모드 한 줄: 이름 · 인원 + [방 만들기](오른쪽 위) / 설명 (아래 한 폭)</summary>
    private static void ModeRow(MultiLobby lobby, Transform parent, int index, string mode, string name, string desc, float y)
    {
        const float h = 96f;   // 이름 · 인원 · [방 만들기] 한 줄 (설명 글은 두지 않는다)
        Image tile = UIBuilder.Panel("Tile " + mode, parent, UITheme.Raised);
        TL(tile.rectTransform, Pad, y, LeftW, h);

        Text n = UIBuilder.Label("Name", tile.transform, name, 36, UITheme.TextMain, TextAnchor.MiddleLeft);
        n.fontStyle = FontStyle.Bold;
        TL(n.rectTransform, UITheme.S6, UITheme.S6, 120f, 48f);
        Text cap = UIBuilder.Label("Max", tile.transform, mode == NetModes.Duel ? "2명" : "1~3명", 20, UITheme.TextDim, TextAnchor.MiddleLeft);
        TL(cap.rectTransform, UITheme.S6 + 120f, UITheme.S6, 120f, 48f);

        Button b = UIBuilder.Button("Create " + mode, tile.transform, "방 만들기", UITheme.InkSolid, 22);
        UITheme.StyleButton(b, false, 22);
        TL((RectTransform)b.transform, LeftW - UITheme.S6 - 200f, UITheme.S6, 200f, 48f);
        b.onClick.AddListener(() => lobby.CreateRoom(mode));
        lobby.createButtons[index] = b;

    }

    /// <summary>한 줄 입력칸 (UIBuilder에 입력칸이 없어 직접 만든다)</summary>
    private static InputField Field(Transform parent, float x, float y, float w, float h, string hint, int limit)
    {
        Image bg = UIBuilder.Panel("Field", parent, UITheme.Inset);
        TL(bg.rectTransform, x, y, w, h);
        bg.raycastTarget = true;

        Text text = UIBuilder.Label("Text", bg.transform, "", 21, UITheme.TextMain, TextAnchor.MiddleLeft);
        text.supportRichText = false;
        UIBuilder.Stretch(text.rectTransform, UITheme.S3);
        Text placeholder = UIBuilder.Label("Placeholder", bg.transform, hint, 21, UITheme.TextDim, TextAnchor.MiddleLeft);
        UIBuilder.Stretch(placeholder.rectTransform, UITheme.S3);

        InputField field = bg.gameObject.AddComponent<InputField>();
        field.textComponent = text;
        field.placeholder = placeholder;
        field.characterLimit = limit;
        field.lineType = InputField.LineType.SingleLine;
        field.targetGraphic = bg;
        return field;
    }
}
