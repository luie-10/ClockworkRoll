using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// 전투 화면 배치 — 무대 이름 · 메뉴 · 기력 · 덱 보기 · 시계 진행 · 손패 · 시계판을 어디에, 얼마나 크게 둘지.
/// 설정 창의 [전투 화면 배치]에서 HudEditor로 고치고, PlayerPrefs에 남는다.
///
/// 자리마다 붙잡은 곳(hold: 화면의 모서리 · 변 가운데 · 한가운데)과 거기서 떨어진 거리(at), 배율을 기억한다.
/// 옮기면 가장 가까운 곳을 새로 붙잡으므로, 해상도나 UI 크기가 바뀌어도 옮겨 둔 쪽 모서리에 그대로 붙어 있다.
/// 그래도 화면 밖으로 나가면 안쪽으로 당긴다.
///
/// 버튼과 판은 자리(Slot)라는 빈 칸에 넣어 자리째로 옮기고 키운다 (버튼과 게이지는 스스로 크기를 움직이므로 직접 건드리지 않는다).
/// 손패와 시계판은 자리를 스스로 잡으므로 여기 값을 읽어 간다.
/// </summary>
public static class HudLayout
{
    public enum Part { Stage, Menu, Status, Deck, Actions, Hand, Dial, DialRun }

    public const float MinScale = 0.7f, MaxScale = 1.5f;

    public class Item
    {
        public Part part;
        public string name;
        public Vector2 anchor, pivot, pos, size;   // 기본 자리 (기준 화면 단위)
        public Vector2 hold, at;                   // 붙잡은 곳 (0 · 0.5 · 1)과 거기서의 거리
        public float scale = 1f;                   // 배율
        public RectTransform slot;

        private Vector2 HomeAt { get { return pos + Vector2.Scale(anchor - pivot, size); } }

        public void Reset() { hold = anchor; at = HomeAt; scale = 1f; }

        public bool IsDefault { get { return hold == anchor && (at - HomeAt).sqrMagnitude < 0.25f && Mathf.Approximately(scale, 1f); } }
    }

    private const float Edge = UITheme.S6;

    public static readonly Item[] Items =
    {
        New(Part.Stage, "무대 이름", new Vector2(0f, 1f), new Vector2(Edge, -Edge), new Vector2(560f, 56f)),
        New(Part.Menu, "메뉴", Vector2.one, new Vector2(-Edge, -Edge), new Vector2(152f, 44f)),
        New(Part.Status, "기력과 장력", Vector2.zero, new Vector2(Edge, Edge), new Vector2(252f, 104f)),
        New(Part.Deck, "덱 보기", Vector2.zero, new Vector2(Edge, Edge + 104f + UITheme.S3), new Vector2(252f, 52f)),
        New(Part.Actions, "시계 진행", new Vector2(1f, 0f), new Vector2(-Edge, Edge), new Vector2(260f, 148f)),
        New(Part.Dial, "시계판", new Vector2(0.5f, 0f), new Vector2(0f, 335f), new Vector2(252f, 252f), new Vector2(0.5f, 0.5f)),
        New(Part.Hand, "손패", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1180f, 312f)),
        New(Part.DialRun, "도는 시계판", new Vector2(0f, 1f), new Vector2(224f, -280f), new Vector2(400f, 360f), new Vector2(0.5f, 0.5f)),
    };

    private static Item New(Part part, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        Item i = new Item { part = part, name = name, anchor = anchor, pivot = pivot ?? anchor, pos = pos, size = size };
        i.Reset();
        return i;
    }

    public static Item Get(Part part)
    {
        Load();
        foreach (Item i in Items) if (i.part == part) return i;
        return null;
    }

    // ─────────────────────────── 자리 계산 ───────────────────────────

    /// <summary>붙잡은 점의 위치 (크기를 바꿔도 움직이지 않는 점) — 화면 왼쪽 아래가 (0,0)</summary>
    public static Vector2 HoldPoint(Item i, Vector2 screen)
    {
        return FullRect(i, screen).position + Vector2.Scale(i.hold, i.size * i.scale);
    }

    /// <summary>차지하는 네모 — 화면 왼쪽 아래가 (0,0). 화면 밖으로 나가지 않게 당긴 값</summary>
    public static Rect RectOf(Item i, Vector2 screen)
    {
        Rect r = FullRect(i, screen);
        if (i.part != Part.Hand) return r;
        float half = HandHalf(screen);
        return new Rect(r.center.x - half, r.yMin, half * 2f, r.height);
    }

    /// <summary>
    /// 손패가 펼쳐질 수 있는 폭의 절반: 양옆의 판(기력 · 시계 진행 등)에 닿기 전까지.
    /// UI 크기를 키우거나 판을 손패 쪽으로 옮기면 카드를 더 겹쳐서 판을 가리지 않는다 (HandFan)
    /// </summary>
    public static float HandHalf(Vector2 screen)
    {
        Rect hand = FullRect(Get(Part.Hand), screen);
        float full = hand.width * 0.5f, half = full, x = hand.center.x;
        foreach (Item i in Items)
        {
            if (i.part == Part.Hand || i.part == Part.Dial || i.part == Part.DialRun) continue;
            Rect r = FullRect(i, screen);
            if (r.yMax <= hand.yMin || r.yMin >= hand.yMax) continue;
            half = Mathf.Min(half, (r.center.x < x ? x - r.xMax : r.xMin - x) - UITheme.S2);
        }
        return Mathf.Max(half, full * 0.4f);
    }

    private static Rect FullRect(Item i, Vector2 screen)
    {
        Vector2 size = i.size * i.scale;
        return new Rect(Inside(Origin(i, screen) + i.at - Vector2.Scale(i.hold, size), size, screen), size);
    }

    /// <summary>기준점(pivot)의 위치 — 화면 왼쪽 아래가 (0,0)</summary>
    public static Vector2 PivotPoint(Item i, Vector2 screen)
    {
        Rect r = FullRect(i, screen);
        return r.position + Vector2.Scale(i.pivot, r.size);
    }

    /// <summary>거리(at)를 재기 시작하는 점. 쉬는 시계판은 손패 뒤에 걸쳐 있어서 손패를 옮기거나 키우면 같이 따라간다</summary>
    private static Vector2 Origin(Item i, Vector2 screen)
    {
        if (i.part != Part.Dial) return Vector2.Scale(i.hold, screen);
        Item hand = Get(Part.Hand);
        return PivotPoint(hand, screen) + i.pos * (hand.scale - 1f);
    }

    private static Vector2 Inside(Vector2 corner, Vector2 size, Vector2 screen)
    {
        for (int a = 0; a < 2; a++)
            corner[a] = size[a] > screen[a] ? (screen[a] - size[a]) * 0.5f : Mathf.Clamp(corner[a], 0f, screen[a] - size[a]);
        return corner;
    }

    /// <summary>네모의 가운데를 이 위치로 옮긴다 (화면 안으로 당겨서). 가장 가까운 모서리 · 변을 새로 붙잡는다</summary>
    public static void MoveTo(Item i, Vector2 center, Vector2 screen)
    {
        Vector2 size = i.size * i.scale;
        Vector2 corner = Inside(center - size * 0.5f, size, screen);
        if (i.part != Part.Dial)
        {
            Vector2 mid = corner + size * 0.5f;
            i.hold = new Vector2(Third(mid.x / screen.x), Third(mid.y / screen.y));
        }
        i.at = corner + Vector2.Scale(i.hold, size) - Origin(i, screen);
    }

    private static float Third(float t) { return t < 0.36f ? 0f : t > 0.64f ? 1f : 0.5f; }

    // ─────────────────────────── 자리에 넣기 ───────────────────────────

    /// <summary>member를 자리 안에 넣는다. at = 자리의 기준 모서리에서의 위치. 자리가 없으면 member의 부모 아래에 만든다</summary>
    public static void Put(Part part, RectTransform member, Vector2 at, Vector2 size)
    {
        if (member == null) return;
        Item i = Get(part);
        if (i.slot == null)
        {
            RectTransform slot = UIBuilder.Rect("HudSlot " + part, member.parent);
            slot.SetSiblingIndex(member.GetSiblingIndex());
            i.slot = slot;
        }
        if (member.parent != i.slot) member.SetParent(i.slot, false);
        member.anchorMin = member.anchorMax = member.pivot = i.anchor;
        member.anchoredPosition = at;
        member.sizeDelta = size;
        Apply(i);
    }

    private static RectTransform handPanel;
    private static Vector2 handHome;

    /// <summary>손패 패널 (카드 자리는 HandFan이 패널 안에서 잡으므로 패널만 옮기고 키운다)</summary>
    public static void SetHand(RectTransform panel)
    {
        handPanel = panel;
        if (panel == null) return;
        handHome = panel.anchoredPosition;
        Apply(Get(Part.Hand));
    }

    private static bool menuInBattle;

    /// <summary>메뉴 버튼은 지도 · 보상 화면에도 나온다: 옮긴 자리는 전투에서만 쓰고, 다른 화면에서는 그 화면 글을 가리지 않게 기본 자리로</summary>
    public static void SetMenuInBattle(bool inBattle)
    {
        if (menuInBattle == inBattle) return;
        menuInBattle = inBattle;
        Apply(Get(Part.Menu));
    }

    private static readonly Item menuHome = New(Part.Menu, "", Vector2.one, new Vector2(-Edge, -Edge), new Vector2(152f, 44f));

    private static Vector2 lastScreen;

    /// <summary>화면 크기 · UI 크기가 바뀌었으면 다시 놓는다 (BattleHUD가 매 프레임 부른다)</summary>
    public static void Refresh(Vector2 screen)
    {
        if (screen == lastScreen) return;
        lastScreen = screen;
        ApplyAll();
    }

    public static void ApplyAll()
    {
        Load();
        foreach (Item i in Items) Apply(i);
    }

    private static void Apply(Item i)
    {
        RectTransform target = i.part == Part.Hand ? handPanel : i.slot;
        if (target == null) return;
        Canvas canvas = target.GetComponentInParent<Canvas>(true);
        if (canvas == null) return;
        Vector2 screen = ((RectTransform)canvas.rootCanvas.transform).rect.size;
        if (screen.x < 1f) return;

        if (i.part == Part.Menu && !menuInBattle) i = menuHome;
        Vector2 at = PivotPoint(i, screen) - Vector2.Scale(i.anchor, screen);
        float scale = i.scale;
        if (i == menuHome)
        {
            float k = Mathf.Min(1f, UIScale.FullScreenMax / UIScale.Value);   // 지도 · 보상 화면이 멈추는 배율에서 같이 멈춘다
            at *= k;
            scale *= k;
        }
        if (i.part == Part.Hand) at += handHome;
        else
        {
            target.anchorMin = target.anchorMax = target.pivot = i.anchor;
            target.sizeDelta = i.size;
        }
        target.anchoredPosition = at;
        target.localScale = new Vector3(scale, scale, 1f);
    }

    // ─────────────────────────── 저장 ───────────────────────────

    private const string Key = "ui.hud.layout.v2";
    private static bool loaded;

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        Read(PlayerPrefs.GetString(Key, ""));
    }

    public static void Save()
    {
        PlayerPrefs.SetString(Key, Write());
        PlayerPrefs.Save();
    }

    public static bool IsDefault
    {
        get
        {
            Load();
            foreach (Item i in Items) if (!i.IsDefault) return false;
            return true;
        }
    }

    public static void ResetAll()
    {
        Load();
        foreach (Item i in Items) i.Reset();
        Save();
        ApplyAll();
    }

    /// <summary>지금 배치를 글로 (저장 · 되돌리기용): "Deck:0,0,24,140,1.1;..." (붙잡은 곳 x,y · 거리 x,y · 배율)</summary>
    public static string Write()
    {
        StringBuilder s = new StringBuilder();
        foreach (Item i in Items)
            s.Append(i.part).Append(':').Append(Num(i.hold.x)).Append(',').Append(Num(i.hold.y))
             .Append(',').Append(Num(i.at.x)).Append(',').Append(Num(i.at.y)).Append(',').Append(Num(i.scale)).Append(';');
        return s.ToString();
    }

    public static void Read(string saved)
    {
        loaded = true;
        foreach (Item i in Items) i.Reset();
        if (string.IsNullOrEmpty(saved)) return;
        foreach (string row in saved.Split(';'))
        {
            string[] kv = row.Split(':');
            if (kv.Length != 2) continue;
            string[] v = kv[1].Split(',');
            if (v.Length != 5) continue;
            foreach (Item i in Items)
            {
                if (i.part.ToString() != kv[0]) continue;
                float hx, hy, x, y, s;
                if (!Num(v[0], out hx) || !Num(v[1], out hy) || !Num(v[2], out x) || !Num(v[3], out y) || !Num(v[4], out s)) continue;
                i.hold = new Vector2(Mathf.Clamp01(hx), Mathf.Clamp01(hy));
                i.at = new Vector2(x, y);
                i.scale = Mathf.Clamp(s, MinScale, MaxScale);
            }
        }
    }

    private static string Num(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

    private static bool Num(string t, out float v)
    {
        return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
