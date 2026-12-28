using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 맞물림 결과 배너 — 맞물림마다 화면 위쪽에 "맞물림 승리! 7 : 5 (탄력 +2)"처럼 결과와 까닭을 잠깐 띄운다.
/// 왼쪽 글 기록을 읽지 않아도 왜 이겼는지 / 졌는지 알 수 있게 (BattleManager.ShowClashBanner가 부른다).
/// </summary>
public class ClashBanner : MonoBehaviour
{
    private static ClashBanner instance;

    private const float Hold = 0.95f, PopTime = 0.12f, FadeTime = 0.25f;

    private CanvasGroup group;
    private RectTransform panel;
    private Image back, edge;
    private Text title, detail;
    private Coroutine running;

    public static void Show(string head, string body, Color color)
    {
        if (instance == null) instance = Build();
        if (instance.running != null) instance.StopCoroutine(instance.running);
        instance.running = instance.StartCoroutine(instance.Run(head, body, color));
    }

    private IEnumerator Run(string head, string body, Color color)
    {
        title.text = head;
        title.color = Color.Lerp(color, Color.white, 0.15f);
        detail.text = body;
        edge.color = color;
        back.color = new Color(color.r * 0.12f, color.g * 0.12f, color.b * 0.12f, 0.88f);
        group.gameObject.SetActive(true);
        group.transform.SetAsLastSibling();

        float t = 0f, total = PopTime + Hold + FadeTime;
        while (t < total)
        {
            t += GameTime.FxDelta;
            float pop = Mathf.Clamp01(t / PopTime);
            panel.localScale = new Vector3(1f, Mathf.Lerp(0.2f, 1f, 1f - (1f - pop) * (1f - pop)), 1f) * (1f + 0.08f * (1f - pop));
            group.alpha = Mathf.Clamp01((total - t) / FadeTime);
            yield return null;
        }
        group.gameObject.SetActive(false);
        running = null;
    }

    private static ClashBanner Build()
    {
        GameObject go = new GameObject("ClashBannerCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 290;   // 시계판(120) 위, 컷인(300) 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        UIScale.Limit(scaler, 1f);   // 더 크면 바로 아래 맞물림 무대의 주사위를 덮는다

        RectTransform root = UIBuilder.Rect("Root", go.transform);
        UIBuilder.Stretch(root);
        // 배너 자체(root)는 평소에 꺼 둔다 — 연출 코루틴은 늘 켜져 있는 캔버스 쪽에서 돌린다
        // (꺼진 오브젝트에서는 코루틴이 시작되지 않아 배너가 한 번도 뜨지 않았다)
        ClashBanner b = go.AddComponent<ClashBanner>();
        b.group = root.gameObject.AddComponent<CanvasGroup>();
        b.group.blocksRaycasts = false;
        b.group.interactable = false;

        // 화면 맨 위 가운데: 바로 아래에 맞물림 무대(ClashStage)가 서므로 그 주사위와 판을 덮지 않게
        b.back = UIBuilder.Panel("Banner", root, Color.black, false);
        b.back.raycastTarget = false;
        b.panel = b.back.rectTransform;
        UIBuilder.Place(b.panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(720f, 88f));

        b.edge = UIBuilder.Panel("Edge", b.panel, Color.white, false);
        b.edge.raycastTarget = false;
        UIBuilder.Place(b.edge.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 4f));

        b.title = UIBuilder.Label("Title", b.panel, "", 38, Color.white, TextAnchor.MiddleCenter);
        b.title.fontStyle = FontStyle.Bold;
        UIBuilder.Place(b.title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(0f, 48f));
        b.detail = UIBuilder.Label("Detail", b.panel, "", 22, UITheme.TextMain, TextAnchor.MiddleCenter);
        b.detail.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIBuilder.Place(b.detail.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(0f, 32f));

        root.gameObject.SetActive(false);
        return b;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
