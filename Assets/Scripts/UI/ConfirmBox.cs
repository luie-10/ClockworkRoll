using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 되돌릴 수 없는 일을 하기 전에 한 번 묻는 창. 화면 어디에서나 ConfirmBox.Open(...) 한 줄로 띄운다.
/// Esc와 [취소]는 닫기만 한다. Enter로는 아무 일도 일어나지 않는다 (연타로 넘어가지 않게).
/// </summary>
public class ConfirmBox : MonoBehaviour
{
    private static ConfirmBox instance;
    private static int closedFrame = -1;
    private Action onEsc;

    /// <summary>떠 있는 동안, 그리고 닫힌 그 프레임까지 true (같은 Esc를 뒤의 창이 또 쓰지 않게)</summary>
    public static bool IsOpen { get { return instance != null || closedFrame == Time.frameCount; } }

    /// <param name="no">취소 버튼의 글. null이면 버튼이 하나뿐인 알림이 되고, Esc도 그 버튼과 같다</param>
    /// <param name="danger">잃는 것이 있는 선택이면 true (확인 버튼이 붉다)</param>
    public static void Open(string title, string body, string yes, Action onYes, bool danger = true, string no = "취소")
    {
        if (instance != null) Destroy(instance.gameObject);

        GameObject go = new GameObject("ConfirmBoxCanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 945;   // 시작 화면(900) · 멈춤 메뉴(850)의 위, 로딩 화면(950) 아래
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        instance = go.AddComponent<ConfirmBox>();

        Image dim = UIBuilder.Panel("Dim", go.transform, UITheme.Scrim, false);
        dim.sprite = null;
        UIBuilder.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        const float w = 640f, pad = 40f;
        Vector2 center = new Vector2(0.5f, 0.5f), topLeft = new Vector2(0f, 1f);
        RectTransform fit = UIFit.Wrap(dim.transform, new Vector2(w, 360f));
        Image window = UIBuilder.Panel("Window", fit, UITheme.Window);
        UITheme.Elevate(window, 0.7f);

        Text head = UIBuilder.Label("Title", window.transform, title, 32, UITheme.TextMain, TextAnchor.UpperLeft);
        head.fontStyle = FontStyle.Bold;
        UIBuilder.Place(head.rectTransform, topLeft, topLeft, topLeft, new Vector2(pad, -36f), new Vector2(w - pad * 2f, 44f));

        Text text = UIBuilder.Label("Body", window.transform, body, 22, UITheme.TextMuted, TextAnchor.UpperLeft);
        text.lineSpacing = 1.2f;
        UIBuilder.Place(text.rectTransform, topLeft, topLeft, topLeft, new Vector2(pad, -96f), new Vector2(w - pad * 2f, 40f));
        UIPrefs.BindText(text, 22);
        float bodyH = Mathf.Max(32f, text.preferredHeight);
        text.rectTransform.sizeDelta = new Vector2(w - pad * 2f, bodyH);

        float h = 96f + bodyH + 40f + 60f + pad;
        UIBuilder.Place(window.rectTransform, center, center, center, Vector2.zero, new Vector2(w, h));
        fit.sizeDelta = new Vector2(w, h);
        fit.GetComponent<UIFit>().size = fit.sizeDelta;

        Vector2 bottomRight = new Vector2(1f, 0f);
        Button ok = UIBuilder.Button("Yes", window.transform, yes, danger ? UITheme.Danger : UITheme.BrassFill, 24);
        UITheme.StyleButton(ok, !danger, 24);
        if (danger) ok.targetGraphic.color = UITheme.Danger;
        UIBuilder.Place((RectTransform)ok.transform, bottomRight, bottomRight, bottomRight, new Vector2(-pad, pad), new Vector2(240f, 60f));
        ok.navigation = new Navigation { mode = Navigation.Mode.None };
        ok.onClick.AddListener(() => { Close(); if (onYes != null) onYes(); });

        instance.onEsc = no == null ? (Action)(() => { Close(); if (onYes != null) onYes(); }) : Close;
        if (no == null) { UIPop.Ensure(window.gameObject, 0.95f, 0.18f); return; }

        Button cancel = UIBuilder.Button("No", window.transform, no, UITheme.InkSolid, 24);
        UITheme.StyleButton(cancel, false, 24);
        UIBuilder.Place((RectTransform)cancel.transform, bottomRight, bottomRight, bottomRight, new Vector2(-pad - 256f, pad), new Vector2(200f, 60f));
        cancel.navigation = new Navigation { mode = Navigation.Mode.None };
        cancel.onClick.AddListener(Close);

        UIPop.Ensure(window.gameObject, 0.95f, 0.18f);
    }

    public static void Close()
    {
        if (instance == null) return;
        closedFrame = Time.frameCount;
        Destroy(instance.gameObject);
        instance = null;
    }

    void Update() { if (Input.GetKeyDown(KeyCode.Escape) && onEsc != null) onEsc(); }

    void OnDestroy() { if (instance == this) instance = null; }
}
