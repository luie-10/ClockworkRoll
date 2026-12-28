using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 모드 고르기 — 시작 화면의 [게임하기]를 누르면 뜨는 창.
///   왼쪽에 모드 목록(스토리 · 무한 · 멀티), 창의 배경은 지금 가리키는 모드의 실제 게임 화면.
///   마우스를 올리면(또는 ↑ ↓) 배경이 그 모드로 바뀌고, 누르면(또는 Enter) 들어간다. Esc · [뒤로] = 시작 화면.
///   무한 모드의 캐릭터 선택과 멀티 대기실은 이 창 위에 뜨고, 닫으면 여기로 돌아온다.
///
/// 배경 그림: Resources/ModeArt/story · endless · multi (게임을 1920x1080으로 찍은 것).
/// </summary>
public class ModeSelect : MonoBehaviour
{
    private static ModeSelect instance;
    public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }

    private const string LastKey = "title.mode";
    private const float Width = 1440f, Height = 810f;   // 게임 화면과 같은 16:9
    private const float ArtShift = 168f;                // 그림을 오른쪽으로 밀어 손패와 인물이 목록에 가리지 않게
    private const float ListX = 48f, ListW = 384f, RowH = 92f;
    private const float FadeTime = 0.2f;

    private class Mode
    {
        public string id;
        public Action enter;
        public Button button;
        public Texture2D art;
    }

    private readonly List<Mode> modes = new List<Mode>();
    private RawImage artBack, artFront;
    private int selected = -1;
    private float openedAt;
    private bool wasCovered;

    /// <summary>parent(시작 화면 바탕) 위에 띄운다. hasSave = 이어할 판이 있다, endlessRecord = 무한 모드 최고 기록 (없으면 null)</summary>
    public static void Open(Transform parent, bool hasSave, bool hasEndless, string endlessRecord)
    {
        if (instance == null) instance = Build(parent, hasSave, hasEndless, endlessRecord);
        string last = PlayerPrefs.GetString(LastKey, "");
        instance.openedAt = Time.unscaledTime;
        instance.wasCovered = false;
        instance.gameObject.SetActive(true);
        instance.transform.SetAsLastSibling();
        instance.Select(Mathf.Max(0, instance.modes.FindIndex(m => m.id == last)), true);
    }

    public static void Close()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    void Update()
    {
        if (artFront.color.a < 1f)
            artFront.color = new Color(1f, 1f, 1f, Mathf.MoveTowards(artFront.color.a, 1f, Time.unscaledDeltaTime / FadeTime));

        // 캐릭터 선택 · 대기실 · 확인 창이 위에 떠 있으면 키를 받지 않는다 (그쪽을 닫은 Esc가 이 창까지 닫지 않게 한 프레임 더 쉰다)
        bool covered = CharacterSelect.IsOpen || MultiLobby.IsOpen || ConfirmBox.IsOpen;
        bool skip = covered || wasCovered;
        wasCovered = covered;
        if (skip || Time.unscaledTime - openedAt < 0.2f) return;

        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Select((selected + modes.Count - 1) % modes.Count);
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Select((selected + 1) % modes.Count);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) Enter(selected);
    }

    /// <summary>가리키는 모드를 바꾼다: 목록의 표시와 배경 그림</summary>
    private void Select(int index, bool instant = false)
    {
        if (index == selected && !instant) return;
        selected = index;
        for (int i = 0; i < modes.Count; i++)
        {
            UITheme.StyleToggle(modes[i].button, i == selected, 32);
            if (i != selected) modes[i].button.GetComponentInChildren<Text>(true).color = UITheme.TextMain;   // 안 고른 모드도 누를 수 있는 것: 흐리게 하지 않는다
        }

        artBack.texture = artFront.texture;
        artBack.enabled = !instant && artBack.texture != null;
        artFront.texture = modes[selected].art;
        artFront.enabled = artFront.texture != null;
        artFront.color = new Color(1f, 1f, 1f, instant ? 1f : 0f);
    }

    private void Enter(int index)
    {
        Select(index);
        PlayerPrefs.SetString(LastKey, modes[index].id);
        modes[index].enter();
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private static ModeSelect Build(Transform parent, bool hasSave, bool hasEndless, string endlessRecord)
    {
        Vector2 topLeft = new Vector2(0f, 1f), left = new Vector2(0f, 0.5f);

        Image dim = UIBuilder.Panel("ModeSelect", parent, UITheme.Scrim, false);
        dim.sprite = null;
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        ModeSelect panel = dim.gameObject.AddComponent<ModeSelect>();

        Image window = UIBuilder.Panel("Window", UIFit.Wrap(dim.transform, new Vector2(Width, Height)), UITheme.Window);
        UIBuilder.Stretch(window.rectTransform);
        UITheme.Elevate(window, 0.7f);
        UIPop.Ensure(window.gameObject, 0.95f, 0.16f);

        // 배경: 게임 화면. 왼쪽은 목록 자리라 창 색으로 덮고, 그 경계는 서서히 걷힌다
        RectTransform clip = UIBuilder.Rect("Art", window.transform);
        UIBuilder.Stretch(clip, 3f);   // 테두리 안쪽
        clip.gameObject.AddComponent<RectMask2D>();
        panel.artBack = Art("Back", clip);
        panel.artFront = Art("Front", clip);

        Color cover = UITheme.Alpha(UITheme.Window, 1f);
        Image solid = UIBuilder.Panel("Cover", clip, cover, false);
        solid.sprite = null;
        solid.raycastTarget = false;
        UIBuilder.Place(solid.rectTransform, Vector2.zero, topLeft, left, Vector2.zero, new Vector2(264f, 0f));
        Image fade = UIBuilder.Panel("Fade", clip, cover, false);
        fade.sprite = ProceduralSprites.VerticalFade();   // 아래가 진한 그림을 눕혀 왼쪽이 진하게
        fade.type = Image.Type.Simple;
        fade.raycastTarget = false;
        UIBuilder.Place(fade.rectTransform, left, left, new Vector2(0.5f, 0f), new Vector2(263f, 0f), new Vector2(Height, 400f));
        fade.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);

        Text title = UIBuilder.Label("Title", window.transform, "게임하기", 44, UITheme.Brass, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(title.rectTransform, topLeft, topLeft, topLeft, new Vector2(ListX, -40f), new Vector2(ListW, 60f));

        float y = -140f;
        void Row(string id, string label, string note, Action enter)
        {
            int index = panel.modes.Count;
            Button b = UIBuilder.Button("Mode " + id, window.transform, label, UITheme.InkSolid, 32);
            RectTransform rt = (RectTransform)b.transform;
            UIBuilder.Place(rt, topLeft, topLeft, left, new Vector2(ListX, y - RowH * 0.5f), new Vector2(ListW, RowH));
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => panel.Enter(index));

            bool hasNote = !string.IsNullOrEmpty(note);
            Text t = b.GetComponentInChildren<Text>(true);
            t.alignment = TextAnchor.MiddleLeft;
            t.rectTransform.offsetMin = new Vector2(UITheme.S6, hasNote ? 28f : 0f);
            t.rectTransform.offsetMax = new Vector2(-UITheme.S4, 0f);
            if (hasNote)
            {
                Text n = UIBuilder.Label("Note", b.transform, note, 18, UITheme.TextMuted, TextAnchor.MiddleLeft);
                UIBuilder.Place(n.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(UITheme.S6, 10f), new Vector2(-40f, 26f));
            }

            ModeRowHover hover = b.gameObject.AddComponent<ModeRowHover>();
            hover.onEnter = () => panel.Select(index);
            panel.modes.Add(new Mode { id = id, enter = enter, button = b, art = Resources.Load<Texture2D>("ModeArt/" + id) });
            y -= RowH + UITheme.S3;
        }

        Row("story", "스토리 모드", hasSave ? "처음부터 새로 시작" : null, TitleScreen.Begin);
        if (hasEndless) Row("endless", "무한 모드", endlessRecord, TitleScreen.Endless);
        Row("multi", "멀티 모드", null, MultiLobby.Open);

        Button back = UIBuilder.Button("Back", window.transform, "뒤로 (Esc)", UITheme.InkSolid, 22);
        UITheme.StyleButton(back, false, 22);
        UIBuilder.Place((RectTransform)back.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(ListX, 40f), new Vector2(184f, 52f));
        back.onClick.AddListener(Close);

        dim.gameObject.SetActive(false);
        return panel;
    }

    private static RawImage Art(string name, RectTransform clip)
    {
        RectTransform rt = UIBuilder.Rect(name, clip);
        UIBuilder.Stretch(rt);
        rt.offsetMin = new Vector2(ArtShift, 0f);
        rt.offsetMax = new Vector2(ArtShift, 0f);
        RawImage img = rt.gameObject.AddComponent<RawImage>();
        img.raycastTarget = false;
        return img;
    }
}

/// <summary>모드 줄에 마우스를 올리면 그 모드를 가리킨다</summary>
public class ModeRowHover : MonoBehaviour, IPointerEnterHandler
{
    public Action onEnter;
    public void OnPointerEnter(PointerEventData e) { if (onEnter != null) onEnter(); }
}
