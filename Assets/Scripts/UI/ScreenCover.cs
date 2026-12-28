using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면이 바뀌는 순간을 덮는 검은 막. 뚝 끊기는 전환 대신 어두워졌다가 밝아진다.
///   yield return ScreenCover.Swap(() => { 화면 갈아 끼우기 });   코루틴 안에서
///   ScreenCover.Through(() => SceneManager.LoadScene(0));        그냥 부를 때 (장면을 다시 불러와도 막은 남는다)
/// 덮여 있는 동안은 클릭도 막는다.
/// </summary>
public class ScreenCover : MonoBehaviour
{
    public const float FadeTime = 0.2f;
    private static ScreenCover instance;
    private Image image;
    private Coroutine running;

    public static bool Busy { get { return instance != null && instance.image.enabled; } }

    public static void Through(Action atDark, float fade = FadeTime)
    {
        Ensure();
        if (instance.running != null) instance.StopCoroutine(instance.running);
        instance.running = instance.StartCoroutine(instance.Run(atDark, fade));
    }

    public static IEnumerator Swap(Action atDark, float fade = FadeTime)
    {
        Through(atDark, fade);
        while (instance != null && instance.running != null) yield return null;
    }

    private IEnumerator Run(Action atDark, float fade)
    {
        image.enabled = true;
        yield return Fade(1f, fade);
        try { if (atDark != null) atDark(); }
        catch (Exception e) { Debug.LogException(e); }   // 갈아 끼우다 틀어져도 막이 걷히지 않은 채로 남지 않게
        yield return null;
        yield return null;   // 새 화면이 자리를 잡을 때까지 두 프레임
        yield return Fade(0f, fade);
        image.enabled = false;
        running = null;
    }

    private IEnumerator Fade(float to, float time)
    {
        float a = image.color.a;
        while (!Mathf.Approximately(a, to))
        {
            a = Mathf.MoveTowards(a, to, Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, time));
            image.color = new Color(0f, 0f, 0f, a);
            yield return null;
        }
    }

    private static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("ScreenCoverCanvas");
        DontDestroyOnLoad(go);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 948;   // 게임 화면 전부의 위, 로딩 화면(950) 아래
        go.AddComponent<GraphicRaycaster>();
        instance = go.AddComponent<ScreenCover>();
        RectTransform rt = UIBuilder.Rect("Cover", go.transform);
        UIBuilder.Stretch(rt);
        instance.image = rt.gameObject.AddComponent<Image>();
        instance.image.color = Color.clear;
        instance.image.raycastTarget = true;
        instance.image.enabled = false;
    }

    void OnDestroy() { if (instance == this) instance = null; }
}
