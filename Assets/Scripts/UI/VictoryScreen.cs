using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 전투 승리 연출 + 흡수할 태엽판 고르기.
///
///   1) 화면 가운데 "승리!"가 크게 떴다가
///   2) 쓰러뜨린 적들의 태엽판이 카드로 펼쳐진다 → 전투마다 확정으로 한 장을 골라 흡수
///   3) [흡수] 버튼 → 고른 태엽판이 덱에 ◈로 들어간다 (이미 가진 것이면 뒤틀림 +1)
///
/// 직접 붙일 필요 없음 — BattleManager가 승리 시 VictoryScreen.Play()로 띄운다 (전용 Canvas를 알아서 만든다).
/// </summary>
public class VictoryScreen : MonoBehaviour
{
    private static VictoryScreen instance;

    /// <summary>열려 있는 동안 true (테스트 자동 진행이 확인용으로 사용)</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>씬을 다시 불렀을 때 (시작 화면으로 나갔다 올 때) 지난 씬의 '열려 있음'을 잊는다</summary>
    public static void ForgetScene() { IsOpen = false; }

    private RectTransform root;
    private Text bannerText, subText;
    private RectTransform cardRow, cardScroll;   // cardRow = 격자 (스크롤되는 내용), cardScroll = 보이는 창
    private ScrollRect scroll;
    private Button confirmButton, skipButton;
    private Text confirmLabel;

    private readonly List<CardData> pool = new List<CardData>();
    private readonly List<CardData> picked = new List<CardData>();
    private readonly List<Image> cardFrames = new List<Image>();
    private int pickCount;
    private bool confirmed;

    private static readonly Color frameNormal = UITheme.InkSolid;
    private static readonly Color framePicked = UITheme.BrassDeep;

    /// <summary>
    /// 승리 연출 → 고르기. 끝나면 onDone(고른 태엽판 목록)을 부른다.
    /// count = 고를 수 있는 장수. ownedSources = 이미 흡수한 태엽판 이름 (뒤틀림 경고용)
    /// </summary>
    public static Coroutine Play(MonoBehaviour host, int count, List<CardData> spoils, ICollection<string> ownedSources,
                                 Action<List<CardData>> onDone)
    {
        if (instance == null) instance = Create();
        return host.StartCoroutine(instance.PlayRoutine(count, spoils, ownedSources, onDone));
    }

    /// <summary>테스트 자동 진행용: 앞에서부터 고를 수 있는 만큼 골라 바로 흡수</summary>
    public static void AutoPick()
    {
        if (instance == null || !IsOpen || instance.cardFrames.Count != instance.pool.Count) return;   // 아직 카드를 늘어놓기 전
        for (int i = 0; i < instance.pool.Count && instance.picked.Count < instance.pickCount; i++)
            instance.Toggle(i);
        instance.confirmed = true;
    }

    private IEnumerator PlayRoutine(int count, List<CardData> spoils, ICollection<string> ownedSources,
                                    Action<List<CardData>> onDone)
    {
        IsOpen = true;
        confirmed = false;
        picked.Clear();
        pool.Clear();
        foreach (CardData c in spoils)
        {
            if (c != null && !pool.Contains(c)) pool.Add(c);   // 같은 태엽판은 한 번만 보여준다
        }
        pickCount = Mathf.Min(Mathf.Max(0, count), pool.Count);

        root.gameObject.SetActive(true);   // 어두운 바탕은 UIPop이 서서히 덮는다
        cardScroll.gameObject.SetActive(false);
        confirmButton.gameObject.SetActive(false);
        skipButton.gameObject.SetActive(false);
        subText.text = "";

        // 1) 승리! — 크게 튀어나왔다가 자리 잡는다
        bannerText.text = "승리!";
        RectTransform banner = bannerText.rectTransform;
        banner.anchoredPosition = new Vector2(0f, 0f);
        // 클릭 · Enter · Space를 누르면 연출을 건너뛴다
        bool skip = false;
        for (float t = 0f; t < 0.35f && !skip; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.35f;
            banner.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, 1f - Mathf.Pow(1f - k, 3f));
            bannerText.color = UITheme.Alpha(UITheme.BrassBright, k);
            yield return null;
            skip = SkipPressed();
        }
        banner.localScale = Vector3.one;
        bannerText.color = UITheme.BrassBright;
        for (float t = 0f; t < 0.45f && !skip; t += Time.unscaledDeltaTime)
        {
            yield return null;
            skip = SkipPressed();
        }

        // 2) 위로 올라가며 흡수 고르기 화면으로
        for (float t = 0f; t < 0.2f && !skip; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.2f;
            banner.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 300f, 1f - (1f - k) * (1f - k)));
            yield return null;
        }
        banner.anchoredPosition = new Vector2(0f, 300f);

        if (pickCount <= 0)
        {
            subText.text = "삼킬 기억이 없다.";
            yield return null;
            for (float t = 0f; t < 1.2f && !SkipPressed(); t += Time.unscaledDeltaTime) yield return null;
        }
        else
        {
            subText.text = pickCount > 1
                ? $"쓰러뜨린 적의 기억을 삼킨다: <color={UITheme.HexGold}>최대 {pickCount}장</color> 고르기"
                : $"쓰러뜨린 적의 기억 <color={UITheme.HexGold}>한 장</color>을 삼킬 수 있다";
            BuildCards(ownedSources);
            cardScroll.gameObject.SetActive(true);
            scroll.verticalNormalizedPosition = 1f;   // 맨 위부터
            confirmButton.gameObject.SetActive(true);
            skipButton.gameObject.SetActive(true);
            RefreshPicks();
            while (!confirmed)
            {
                yield return null;
                if (PauseMenu.IsOpen || PauseMenu.EscConsumed || DeckViewer.IsOpen || ConfirmBox.IsOpen) continue;
                // Enter = 확정 (버튼이 켜져 있을 때만)
                if (!TutorialCoach.IsOpen && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && confirmButton.interactable)
                {
                    Sfx.Play(SfxId.Click);
                    Confirm();
                }
            }
        }

        root.gameObject.SetActive(false);
        IsOpen = false;
        if (onDone != null) onDone(new List<CardData>(picked));
    }

    // ─────────────────────────── 카드 고르기 ───────────────────────────

    private static bool SkipPressed()
    {
        if (TutorialCoach.IsOpen) return false;   // 설명 상자의 [알겠어] 클릭이 연출까지 넘기지 않게
        if (PauseMenu.IsOpen || PauseMenu.EscConsumed || DeckViewer.IsOpen || ConfirmBox.IsOpen) return false;
        return Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
            || Input.GetKeyDown(KeyCode.Space);
    }

    private void BuildCards(ICollection<string> ownedSources)
    {
        for (int i = cardRow.childCount - 1; i >= 0; i--) Destroy(cardRow.GetChild(i).gameObject);
        cardFrames.Clear();

        for (int i = 0; i < pool.Count; i++)
        {
            CardData card = pool[i];
            int index = i;

            Image frame = UIBuilder.Panel("Card " + card.cardName, cardRow, frameNormal);
            frame.rectTransform.sizeDelta = new Vector2(252f, 332f);
            frame.raycastTarget = true;
            Button button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.navigation = new Navigation { mode = Navigation.Mode.None };   // Enter가 고른 카드를 도로 풀지 않게
            button.onClick.AddListener(() => Toggle(index));
            cardFrames.Add(frame);

            string rarityHex = "#" + ColorUtility.ToHtmlStringRGB(DiceInfo.RarityColor(card.rarity));
            bool again = ownedSources != null && ownedSources.Contains(card.cardName);
            string text =
                $"<size=26><b>{card.cardName}</b></size>\n" +
                $"<color={rarityHex}>{DiceInfo.RarityName(card.rarity)}</color>   <color={UITheme.HexKi}>기력 {card.cost}</color>   <color={UITheme.HexGold}>{DiceInfo.LengthLabel(card)}</color>\n\n" +
                DiceInfo.Detail(card, "") +
                (again ? $"\n\n<color={UITheme.HexAbsorb}>이미 삼킨 기억 (뒤틀림 +1)</color>" : $"\n\n<color={UITheme.HexAbsorb}>삼키면 뒤틀림 1</color>");

            Text label = UIBuilder.Label("Text", frame.transform, text, 19, UITheme.TextMain, TextAnchor.UpperLeft);
            UIBuilder.Stretch(label.rectTransform, 16f);
            label.rectTransform.offsetMax = new Vector2(-16f, -104f);   // 위쪽은 그림 칸
            AddCardArt(frame.rectTransform, card);
            CardHover hover = frame.gameObject.AddComponent<CardHover>();
            hover.card = card;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = 19;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextMinSize = 18;
            UIPrefs.BindText(label, 19);
        }
    }

    /// <summary>카드 타일 위쪽에 그림 칸 (카드 그림이 없으면 자동 일러스트) — 갈림길 보상 화면도 같이 쓴다</summary>
    public static void AddCardArt(RectTransform frame, CardData card)
    {
        RectTransform art = UIBuilder.Rect("Art", frame);
        art.anchorMin = new Vector2(0f, 1f); art.anchorMax = Vector2.one; art.pivot = new Vector2(0.5f, 1f);
        art.anchoredPosition = new Vector2(0f, -12f);
        art.sizeDelta = new Vector2(-24f, 88f);
        Image img = art.gameObject.AddComponent<Image>();
        img.sprite = card.cardArt != null ? card.cardArt : Illustrator.CardArt(card);
        img.raycastTarget = false;
        Outline o = art.gameObject.AddComponent<Outline>();
        o.effectColor = UITheme.Alpha(Color.black, 0.8f);
        o.effectDistance = new Vector2(1f, -1f);
    }

    /// <summary>[삼키기]: 고른 기억을 삼킨다</summary>
    private void Confirm()
    {
        if (confirmed) return;
        if (picked.Count > 0) Sfx.Play(SfxId.Absorb);
        confirmed = true;
    }

    /// <summary>[건너뛰기]: 고른 것을 비우고 아무것도 삼키지 않은 채 넘어간다</summary>
    private void SkipPick()
    {
        picked.Clear();
        confirmed = true;
    }

    private void Toggle(int index)
    {
        CardData card = pool[index];
        Sfx.Play(SfxId.CardPick);
        if (picked.Contains(card)) picked.Remove(card);
        else if (picked.Count < pickCount) picked.Add(card);
        else if (pickCount == 1) { picked.Clear(); picked.Add(card); }   // 1장만 고를 땐 바로 바꿔 고르기
        RefreshPicks();
    }

    private void RefreshPicks()
    {
        for (int i = 0; i < cardFrames.Count; i++)
        {
            bool on = picked.Contains(pool[i]);
            cardFrames[i].color = on ? framePicked : frameNormal;
            cardFrames[i].GetComponent<CardHover>().baseScale = on ? 1.06f : 1f;
        }

        // 고르면 [삼키기]가 켜진다. 안 삼키고 싶으면 옆의 [건너뛰기]
        bool ready = picked.Count >= 1 && picked.Count <= pickCount;
        confirmButton.interactable = ready;
        confirmLabel.text = !ready ? (pickCount > 1 ? $"0 / {pickCount}장 고름" : "1장 고르기")
                          : pickCount > 1 ? $"삼키기 ({picked.Count}/{pickCount}장)" : "삼키기";
    }

    // ─────────────────────────── 생성 ───────────────────────────

    private static VictoryScreen Create()
    {
        GameObject go = new GameObject("VictoryScreenCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;   // 모든 전투 UI 위
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        UIScale.Limit(scaler, UIScale.FullScreenMax);   // 화면을 꽉 채우는 배치라 더 키우면 잘린다
        go.AddComponent<GraphicRaycaster>();

        VictoryScreen screen = go.AddComponent<VictoryScreen>();

        Image dim = UIBuilder.Panel("Dim", go.transform, UITheme.Alpha(UITheme.InkDeep, 0.8f), false);
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;   // 뒤의 전투 화면 클릭 막기
        screen.root = dim.rectTransform;
        UIPop.Ensure(dim.gameObject, 1f, 0.2f);

        screen.bannerText = UIBuilder.Label("Banner", dim.transform, "승리!", 140, UITheme.BrassBright, TextAnchor.MiddleCenter);
        UIBuilder.Place(screen.bannerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 200f));
        screen.bannerText.fontStyle = FontStyle.Bold;

        screen.subText = UIBuilder.Label("Sub", dim.transform, "", 30, UITheme.TextMain, TextAnchor.MiddleCenter);
        UIBuilder.Place(screen.subText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 192f), new Vector2(1400f, 112f));
        UIPrefs.BindText(screen.subText, 30);

        // 카드 격자: 한 줄에 6장, 넘치면 마우스 휠 / 드래그 / 오른쪽 막대로 위아래 스크롤
        screen.cardScroll = UIBuilder.Rect("CardScroll", dim.transform);
        UIBuilder.Place(screen.cardScroll, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(1640f, 392f));
        Image hit = screen.cardScroll.gameObject.AddComponent<Image>();
        hit.color = Color.clear;   // 카드 사이 빈 곳에서도 휠이 먹도록

        RectTransform viewport = UIBuilder.Rect("Viewport", screen.cardScroll);
        UIBuilder.Stretch(viewport);
        viewport.offsetMax = new Vector2(-24f, 0f);   // 오른쪽은 스크롤 막대 자리
        viewport.gameObject.AddComponent<RectMask2D>();

        screen.cardRow = UIBuilder.Rect("Cards", viewport);
        screen.cardRow.anchorMin = new Vector2(0f, 1f);
        screen.cardRow.anchorMax = Vector2.one;
        screen.cardRow.pivot = new Vector2(0.5f, 1f);
        screen.cardRow.sizeDelta = Vector2.zero;
        GridLayoutGroup grid = screen.cardRow.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(252f, 332f);
        grid.spacing = new Vector2(16f, 20f);
        grid.padding = new RectOffset(0, 0, 18, 18);   // 골랐을 때 살짝 커지는 카드가 잘리지 않게
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 6;
        grid.childAlignment = TextAnchor.UpperCenter;
        ContentSizeFitter fit = screen.cardRow.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Image barBg = UIBuilder.Panel("Scrollbar", screen.cardScroll, UITheme.Hairline, false);
        UIBuilder.Place(barBg.rectTransform, new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(12f, -20f));
        RectTransform slide = UIBuilder.Rect("Sliding Area", barBg.transform);
        UIBuilder.Stretch(slide);
        Image handle = UIBuilder.Panel("Handle", slide, UITheme.Alpha(UITheme.Brass, 0.85f), false);
        UIBuilder.Stretch(handle.rectTransform);
        Scrollbar bar = barBg.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;

        screen.scroll = screen.cardScroll.gameObject.AddComponent<ScrollRect>();
        screen.scroll.viewport = viewport;
        screen.scroll.content = screen.cardRow;
        screen.scroll.horizontal = false;
        screen.scroll.movementType = ScrollRect.MovementType.Clamped;
        screen.scroll.scrollSensitivity = 45f;
        screen.scroll.verticalScrollbar = bar;
        screen.scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        // [삼키기] (고른 기억을 삼킨다) · [건너뛰기] (아무것도 안 삼키고 넘어간다 — 뒤틀림이 싫거나 덱을 가볍게 두고 싶을 때)
        screen.confirmButton = UIBuilder.Button("Confirm", dim.transform, "삼키기", UITheme.BrassFill, 32);
        UITheme.StyleButton(screen.confirmButton, true, 28);
        UIBuilder.Place((RectTransform)screen.confirmButton.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-160f, -300f), new Vector2(300f, 72f));
        screen.confirmLabel = screen.confirmButton.GetComponentInChildren<Text>();
        screen.confirmButton.onClick.AddListener(screen.Confirm);

        screen.skipButton = UIBuilder.Button("Skip", dim.transform, "건너뛰기", UITheme.InkSolid, 28);
        UITheme.StyleButton(screen.skipButton, false, 26);
        UIBuilder.Place((RectTransform)screen.skipButton.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(160f, -300f), new Vector2(300f, 72f));
        screen.skipButton.onClick.AddListener(screen.SkipPick);

        dim.gameObject.SetActive(false);
        return screen;
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; IsOpen = false; }
    }
}
