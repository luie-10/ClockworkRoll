using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 맞물림 무대에 서는 태엽판 한 장: 그림, 이름, 이 태엽판의 칸(주사위)들.
///
/// 스킬을 쓸 때마다 앞의 판은 떨어져 나가고(Drop) 새 판이 위쪽 경첩에서 딸깍 뒤집혀 내려온다(FlipIn).
/// 숫자판이 넘어가는 시계처럼. ClashStage가 만들고 바꾼다. 단위는 1920 화면의 px.
/// </summary>
public class SkillPlate : MonoBehaviour
{
    public const float Width = 340f, Height = 172f;
    private const float ArtW = 330f, NameH = 42f, TokenSize = 44f, TokenY = -Height - 32f;

    private Transform hinge;     // 판의 윗변. 여기를 축으로 뒤집힌다
    private readonly List<Transform> tokens = new List<Transform>();
    private readonly List<SpriteRenderer> tokenArts = new List<SpriteRenderer>(), tokenRings = new List<SpriteRenderer>();
    private SpriteRenderer edge;
    private Color edgeColor;

    /// <summary>center = 판 가운데의 자리 (무대 기준)</summary>
    public static SkillPlate Create(Transform stage, Vector3 center, CardData card)
    {
        GameObject go = new GameObject("SkillPlate " + card.cardName);
        go.transform.SetParent(stage, false);
        go.transform.localPosition = center + Vector3.up * Height * 0.5f;
        SkillPlate p = go.AddComponent<SkillPlate>();
        p.Build(card);
        return p;
    }

    private void Build(CardData card)
    {
        hinge = new GameObject("Hinge").transform;
        hinge.SetParent(transform, false);

        Color rarity = DiceInfo.RarityColor(card.rarity);
        edgeColor = Color.Lerp(rarity, UITheme.Brass, 0.35f);
        float artH = Height - NameH - 5f;

        edge = ClashStage.Box(hinge, "Edge", new Vector2(Width + 6f, Height + 6f), new Vector3(0f, -Height * 0.5f, 0f), edgeColor, 13);
        ClashStage.Box(hinge, "Back", new Vector2(Width, Height), new Vector3(0f, -Height * 0.5f, 0f), UITheme.Fx.Ink, 14);

        Sprite art = card.cardArt != null ? card.cardArt : Illustrator.CardArt(card);
        if (art != null)
        {
            SpriteRenderer sr = ClashStage.NewSprite(hinge, "Art", art, Color.white, 15);
            Vector2 size = art.bounds.size;
            sr.transform.localScale = new Vector3(ArtW / size.x, artH / size.y, 1f);
            sr.transform.localPosition = new Vector3(0f, -5f - artH * 0.5f, 0f);
        }

        // 이름: 판의 아래 띠
        TextMesh name = ClashStage.NewText(hinge, card.cardName, new Vector3(0f, -Height + NameH * 0.5f, 0f), 27f, TextAnchor.MiddleCenter, Color.Lerp(rarity, Color.white, 0.25f), 16);
        float w = ClashStage.TextWidth(card.cardName, 27f);
        if (w > Width - 24f) name.transform.localScale = new Vector3((Width - 24f) / w, 1f, 1f);

        // 이 태엽판의 칸들: 판 아래 한 줄
        int n = card.instant || card.diceList == null ? 0 : card.diceList.Count;
        float step = Mathf.Min(TokenSize + 8f, Width / Mathf.Max(1, n));
        for (int i = 0; i < n; i++)
        {
            DiceData die = card.diceList[i];
            Transform t = new GameObject("Token" + i).transform;
            t.SetParent(hinge, false);
            t.localPosition = new Vector3((i - (n - 1) * 0.5f) * step, TokenY, 0f);
            Color c = die != null ? ClashStage.TypeColor(die.diceDetail) : Color.gray;
            SpriteRenderer ring = ClashStage.NewSprite(t, "Ring", ProceduralSprites.Circle(), c, 15);
            ClashStage.FitWidth(ring, TokenSize);
            SpriteRenderer face = ClashStage.NewSprite(t, "Face", die != null ? Illustrator.DieArt(die.diceDetail) : ProceduralSprites.Circle(), Color.white, 16);
            ClashStage.FitWidth(face, TokenSize - 5f);
            tokens.Add(t);
            tokenRings.Add(ring);
            tokenArts.Add(face);
        }
    }

    /// <summary>index번째 칸의 자리 (무대 기준). 주사위가 여기서 튀어나온다</summary>
    public Vector3 TokenPosition(int index)
    {
        Vector3 at = tokens.Count > 0 ? tokens[Mathf.Clamp(index, 0, tokens.Count - 1)].localPosition : new Vector3(0f, -Height * 0.5f, 0f);
        return transform.localPosition + at;
    }

    /// <summary>이 칸을 굴린다: 지나간 칸은 어둡게, 지금 칸은 주사위가 되어 빠져나간 빈자리로</summary>
    public void UseToken(int index)
    {
        if (index < 0 || index >= tokens.Count) return;
        Darken(index);
        StartCoroutine(ClashStage.Tween(0.22f, k => tokens[index].localScale = Vector3.one * Mathf.Lerp(1.45f, 1f, k)));
    }

    /// <summary>도중에 다시 선 판: 이미 굴린 칸을 어둡게 (역행이면 뒤 칸부터 굴린다)</summary>
    public void MarkUsed(int index, bool reversed)
    {
        for (int i = 0; i < tokens.Count; i++)
            if (reversed ? i > index : i < index) Darken(i);
    }

    private void Darken(int index)
    {
        tokenArts[index].color = new Color(0.32f, 0.32f, 0.36f, 0.55f);
        tokenRings[index].color = UITheme.Alpha(tokenRings[index].color, 0.35f);
    }

    // ─────────────────────────── 판이 바뀌는 움직임 ───────────────────────────

    /// <summary>FlipTime 가운데 판이 내려와 닿는 때. 나머지는 튕겼다 멈추는 시간</summary>
    public const float LandAt = 0.6f;

    /// <summary>위쪽 경첩에서 뒤집혀 떨어진다. 갈수록 빨라져 세게 닿는다</summary>
    public IEnumerator FlipIn(float time)
    {
        hinge.localRotation = Quaternion.Euler(-94f, 0f, 0f);
        edge.color = Color.white;
        return ClashStage.Tween(time, k => hinge.localRotation = Quaternion.Euler(-94f * (1f - k * k), 0f, 0f));
    }

    /// <summary>딸깍 닿은 다음: 한 번 튕기고 멈춘다. 닿는 순간 테두리가 하얗게 달아올랐다 식는다</summary>
    public IEnumerator Settle(float time)
    {
        yield return ClashStage.Tween(time, k =>
        {
            hinge.localRotation = Quaternion.Euler(-24f * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f), 0f, 0f);
            transform.localScale = Vector3.one * (1f + 0.07f * (1f - k) * (1f - k));
            edge.color = Color.Lerp(Color.white, edgeColor, k);
        });
        hinge.localRotation = Quaternion.identity;
    }

    /// <summary>다음 판에 밀려 떨어진다 (side = 떨어지며 기우는 쪽)</summary>
    public void Drop(float side)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.sortingOrder -= 5;   // 새 판 뒤로
        StartCoroutine(DropRoutine(side));
    }

    private IEnumerator DropRoutine(float side)
    {
        Vector3 from = transform.localPosition;
        Fader fade = new Fader(gameObject);
        yield return ClashStage.Tween(0.34f, k =>
        {
            transform.localPosition = from + new Vector3(side * 70f * k, -230f * k * k + 24f * k, 0f);
            transform.localRotation = Quaternion.Euler(0f, 0f, -side * 16f * k);
            fade.Set(1f - k * k);
        });
        Destroy(gameObject);
    }

    /// <summary>쓸 차례가 끝나 접혀 올라간다</summary>
    public void FoldAway()
    {
        StartCoroutine(FoldRoutine());
    }

    private IEnumerator FoldRoutine()
    {
        Fader fade = new Fader(gameObject);
        yield return ClashStage.Tween(0.16f, k =>
        {
            hinge.localRotation = Quaternion.Euler(-90f * k * k, 0f, 0f);
            fade.Set(1f - k * 0.6f);
        });
        Destroy(gameObject);
    }

    /// <summary>판에 든 그림과 글자를 한꺼번에 옅게</summary>
    private class Fader
    {
        private readonly SpriteRenderer[] sprites;
        private readonly TextMesh[] texts;
        private readonly float[] spriteA, textA;

        public Fader(GameObject root)
        {
            sprites = root.GetComponentsInChildren<SpriteRenderer>();
            texts = root.GetComponentsInChildren<TextMesh>();
            spriteA = System.Array.ConvertAll(sprites, s => s.color.a);
            textA = System.Array.ConvertAll(texts, t => t.color.a);
        }

        public void Set(float a)
        {
            for (int i = 0; i < sprites.Length; i++) sprites[i].color = UITheme.Alpha(sprites[i].color, spriteA[i] * a);
            for (int i = 0; i < texts.Length; i++) texts[i].color = UITheme.Alpha(texts[i].color, textA[i] * a);
        }
    }
}
