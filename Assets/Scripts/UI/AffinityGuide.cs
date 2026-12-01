using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상성 안내 — 전투 화면 오른쪽 아래([턴 종료] 위)에 늘 떠 있는 작은 삼각형 그림.
///   절단 → 천공 → 충격 → 절단 (화살표 = 이긴다, 이기면 굴림 +2) · 회피는 공격에 +2
/// 전투 HUD 안에 만들어지므로 대사 중에는 HUD와 함께 숨는다. BattleManager가 전투 시작 때 Ensure()로 만든다.
/// </summary>
public class AffinityGuide : MonoBehaviour
{
    private static AffinityGuide instance;

    public static void Ensure()
    {
        if (instance != null) return;
        BattleHUD hud = FindAnyObjectByType<BattleHUD>();
        if (hud == null) return;

        Image panel = UIBuilder.Panel("AffinityGuide", hud.transform, UITheme.Alpha(UITheme.Window, 0.82f));
        panel.raycastTarget = false;
        RectTransform rt = panel.rectTransform;
        UIBuilder.Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 402f), new Vector2(260f, 178f));
        instance = panel.gameObject.AddComponent<AffinityGuide>();

        Text title = UIBuilder.Label("Title", rt, "상성  <size=15><color=#bfb6a3>(이기면 굴림 +2)</color></size>", 20, UITheme.Brass, TextAnchor.MiddleLeft);
        title.supportRichText = true;
        title.raycastTarget = false;
        UIBuilder.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(-24f, 28f));

        // 삼각형: 절단(위) → 천공(오른쪽 아래) → 충격(왼쪽 아래) → 절단
        Vector2 center = new Vector2(-24f, -12f);
        Vector2[] at = { center + new Vector2(0f, 38f), center + new Vector2(48f, -36f), center + new Vector2(-48f, -36f) };
        DiceDetail[] kinds = { DiceDetail.Slash, DiceDetail.Thrust, DiceDetail.Blunt };
        for (int i = 0; i < 3; i++)
        {
            Vector2 a = at[i], b = at[(i + 1) % 3];
            Vector2 mid = Vector2.Lerp(a, b, 0.5f);
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            Image line = Plain("Edge" + i, rt, UITheme.Alpha(UITheme.Brass, 0.55f));
            line.rectTransform.anchoredPosition = mid;
            line.rectTransform.sizeDelta = new Vector2(Vector2.Distance(a, b) - 44f, 3f);
            line.rectTransform.localEulerAngles = new Vector3(0f, 0f, ang);
            Text arrow = UIBuilder.Label("Arrow" + i, rt, "▶", 18, UITheme.BrassBright, TextAnchor.MiddleCenter, false);
            arrow.raycastTarget = false;
            arrow.rectTransform.sizeDelta = new Vector2(24f, 24f);
            arrow.rectTransform.anchoredPosition = Vector2.Lerp(a, b, 0.62f);
            arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, ang);
        }
        for (int i = 0; i < 3; i++)
        {
            ColorUtility.TryParseHtmlString(DiceInfo.ColorHex(kinds[i]), out Color col);
            Image dot = Plain("Kind" + i, rt, col);
            dot.sprite = ProceduralSprites.Circle();
            dot.rectTransform.sizeDelta = new Vector2(40f, 40f);
            dot.rectTransform.anchoredPosition = at[i];
            Text glyph = UIBuilder.Label("Glyph", dot.transform, DiceInfo.Glyph(kinds[i]), 20, UITheme.TextOnBrass, TextAnchor.MiddleCenter, false);
            glyph.fontStyle = FontStyle.Bold;
            glyph.raycastTarget = false;
            UIBuilder.Stretch(glyph.rectTransform);
            Text name = UIBuilder.Label("Name", rt, DiceInfo.Name(kinds[i]), 14, col, TextAnchor.MiddleCenter);
            name.raycastTarget = false;
            name.rectTransform.sizeDelta = new Vector2(60f, 18f);
            name.rectTransform.anchoredPosition = at[i] + new Vector2(i == 0 ? 42f : 0f, i == 0 ? 0f : -30f);
        }

        // 회피 · 수비 한 줄 (삼각형 오른쪽)
        ColorUtility.TryParseHtmlString(DiceInfo.ColorHex(DiceDetail.Evade), out Color evade);
        Text note = UIBuilder.Label("Note", rt, $"<color=#{ColorUtility.ToHtmlStringRGB(evade)}>회피</color>\n공격에\n+2", 15, UITheme.TextMuted, TextAnchor.MiddleCenter);
        note.supportRichText = true;
        note.raycastTarget = false;
        note.rectTransform.sizeDelta = new Vector2(60f, 66f);
        note.rectTransform.anchoredPosition = new Vector2(90f, -14f);
    }

    private static Image Plain(string name, Transform parent, Color color)
    {
        RectTransform rt = UIBuilder.Rect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
