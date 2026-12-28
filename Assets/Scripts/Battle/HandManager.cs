using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어의 덱/손패를 관리.
/// 덱은 DeckEntry(카드 + 흡수/뒤틀림 정보) 단위로 다룬다.
/// 턴 시작마다 손패를 채우고, 카드 사용 시 버림패로 보낸 뒤
/// 뽑을 더미가 비면 버림패를 다시 셔플해 순환시킨다.
/// </summary>
public class HandManager : MonoBehaviour
{
    [Header("참조")]
    public CardView cardViewPrefab;   // 카드 UI 프리팹
    public Transform handPanel;       // 손패가 놓일 패널 (Horizontal Layout Group 권장)

    [Header("설정")]
    public int handLimit = 7;         // 라운드가 시작될 때 채우는 장수

    /// <summary>효과로 더 뽑아도 손패는 이 장수를 넘지 않는다</summary>
    public const int MaxHand = 10;

    /// <summary>이 손패의 자리 번호 — 덱 섞기는 이 자리의 난수 흐름(BattleRng.Seat)으로 한다</summary>
    [System.NonSerialized] public int seat;

    /// <summary>화면에 그리지 않는 손패 (멀티에서 다른 사람 자리 — 데이터로만 돈다)</summary>
    [System.NonSerialized] public bool headless;

    private int nextUid;   // 뽑은 카드에 붙이는 번호 (전투마다 1부터)
    private int carried;   // 시계가 도는 동안 뽑은 장수: 다음 라운드에는 그만큼 더 채운다

    private readonly List<DeckEntry> drawPile = new List<DeckEntry>();     // 뽑을 더미
    private readonly List<DeckEntry> discardPile = new List<DeckEntry>();  // 버린 더미
    private readonly List<CardInstance> hand = new List<CardInstance>();   // 현재 손패

    public int HandCount { get { return hand.Count; } }

    // 덱 보기 창(DeckViewer)용 — 읽기 전용
    public IReadOnlyList<DeckEntry> DrawPile { get { return drawPile; } }
    public IReadOnlyList<DeckEntry> DiscardPile { get { return discardPile; } }
    public IReadOnlyList<CardInstance> Hand { get { return hand; } }

    /// <summary>이번 전투에서 소멸한 태엽판 수 (소멸 키워드 — 버림패로 가지 않고 사라진다)</summary>
    public int ExhaustedCount { get; private set; }

    /// <summary>전투 시작 시 덱 구성 (기존 손패/더미 전부 초기화)</summary>
    public void BuildDeck(List<DeckEntry> deck)
    {
        drawPile.Clear();
        discardPile.Clear();
        hand.Clear();
        nextUid = 0;
        carried = 0;

        // 이전 전투의 손패 UI 정리
        if (!headless)
        {
        Transform panel = handPanel != null ? handPanel : transform;
        for (int i = panel.childCount - 1; i >= 0; i--)
            Destroy(panel.GetChild(i).gameObject);

        if (panel.GetComponent<HandFan>() == null) panel.gameObject.AddComponent<HandFan>();   // 손패는 부채꼴로
        }

        if (deck != null) drawPile.AddRange(deck);
        Shuffle(drawPile);
        ExhaustedCount = 0;

        // 선천: 섞은 뒤 맨 위로 올려서 첫 손패에 반드시 들어오게 한다 (선천끼리는 섞인 순서 그대로)
        List<DeckEntry> innate = drawPile.FindAll(e => e != null && e.data != null && e.data.innate);
        if (innate.Count > 0)
        {
            drawPile.RemoveAll(e => e != null && e.data != null && e.data.innate);
            drawPile.InsertRange(0, innate);
        }
    }

    /// <summary>쓴 태엽판을 버림패로 (소멸 키워드가 있으면 이번 전투에서 사라진다). 소멸했으면 true</summary>
    private bool Discard(DeckEntry entry)
    {
        if (entry == null) return false;
        if (entry.data != null && entry.data.exhaust)
        {
            ExhaustedCount++;
            return true;
        }
        discardPile.Add(entry);
        return false;
    }

    // 라운드 시작에 채우는 장수보다 많이 쥘 수 있는 한도 (홍보영상처럼 handLimit을 더 크게 잡은 곳은 그 값을 따른다)
    private int Cap { get { return Mathf.Max(MaxHand, handLimit); } }

    /// <summary>라운드 시작: handLimit장(+ 지난 라운드에 시계가 도는 동안 뽑은 장수)까지, 또는 더미가 빌 때까지 뽑는다.</summary>
    public void RefillHand()
    {
        int target = Mathf.Min(Cap, handLimit + carried);
        carried = 0;
        while (hand.Count < target && DrawOne()) { }
    }

    /// <summary>
    /// 효과로 태엽판 n장 뽑기. handLimit은 넘을 수 있고 MaxHand는 넘지 않는다. 실제로 뽑은 장수를 돌려준다.
    /// carry = 이번 라운드에는 더 놓을 수 없을 때 뽑았다: 라운드 시작의 채우기에 묻히지 않게 다음 손패에 얹는다.
    /// </summary>
    public int DrawCards(int count, bool carry)
    {
        int drawn = 0;
        while (drawn < count && hand.Count < Cap && DrawOne()) drawn++;
        if (carry) carried += drawn;
        return drawn;
    }

    private bool DrawOne()
    {
        // 뽑을 더미가 비었으면 버림패를 셔플해서 재사용
        if (drawPile.Count == 0)
        {
            if (discardPile.Count == 0) return false;

            drawPile.AddRange(discardPile);
            discardPile.Clear();
            Shuffle(drawPile);
        }

        DeckEntry entry = drawPile[0];
        drawPile.RemoveAt(0);

        CardInstance instance = new CardInstance(entry) { uid = ++nextUid };
        hand.Add(instance);
        CreateView(instance);
        if (!headless) Sfx.Play(SfxId.Draw, 0.7f);   // 한꺼번에 여러 장을 뽑으면 Sfx가 한 번으로 줄인다
        return true;
    }

    private void CreateView(CardInstance instance)
    {
        if (headless) return;
        if (cardViewPrefab == null)
        {
            Debug.LogError("HandManager에 CardView 프리팹이 지정되지 않았습니다.");
            return;
        }

        Transform panel = handPanel != null ? handPanel : transform;
        CardView view = Instantiate(cardViewPrefab, panel);
        view.gameObject.SetActive(true);   // 비활성 템플릿에서 복제된 경우를 대비
        view.Bind(instance, OnCardViewClicked);
    }

    private void OnCardViewClicked(CardView view)
    {
        if (BattleManager.Instance != null)
            BattleManager.Instance.OnCardClicked(view);
    }

    /// <summary>카드 사용 → 손패에서 제거하고 버림패로 보낸다.</summary>
    public void UseCard(CardInstance card)
    {
        if (card == null) return;

        hand.Remove(card);

        Discard(card.entry);

        if (card.view != null) Destroy(card.view.gameObject);
    }

    /// <summary>응수 장착: 손패에서 빼서 따로 보관 (아직 버림패로 가지 않음).</summary>
    public void ReserveCard(CardInstance card)
    {
        if (card == null) return;
        hand.Remove(card);
        if (card.view != null) Destroy(card.view.gameObject);
        card.view = null;
    }

    /// <summary>응수 해제: 보관하던 카드를 손패로 되돌린다.</summary>
    public void ReturnToHand(CardInstance card)
    {
        if (card == null) return;
        // 뽑은 순서 자리로 (멀티에서 손패 순서가 모두에게 같도록 — 회수한 카드가 맨 끝으로 가지 않게)
        int at = hand.FindIndex(c => c.uid > card.uid);
        if (at < 0) hand.Add(card); else hand.Insert(at, card);
        CreateView(card);
        if (card.view != null && at >= 0) card.view.transform.SetSiblingIndex(at);
    }

    /// <summary>번호로 손패의 카드를 찾는다 (멀티: 다른 사람이 낸 카드)</summary>
    public CardInstance FindInHand(int uid)
    {
        return hand.Find(c => c.uid == uid);
    }

    /// <summary>응수로 쓴 카드를 버림패로 보낸다. 소멸 키워드가 있어 사라졌으면 true</summary>
    public bool DiscardReserved(CardInstance card)
    {
        return card != null && Discard(card.entry);
    }

    /// <summary>손패에서 무작위 한 장 (자동 진행 테스트용 — 카드를 쓰지는 않음).</summary>
    public CardInstance GetRandomHandCard()
    {
        if (hand.Count == 0) return null;
        return hand[Random.Range(0, hand.Count)];
    }

    private void Shuffle(List<DeckEntry> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = BattleRng.Range(BattleRng.Seat(seat), 0, i + 1);   // 자리마다 따로 도는 흐름 (멀티에서 모두가 같은 순서로 섞는다)
            DeckEntry temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }
}
