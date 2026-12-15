using UnityEngine;

/// <summary>
/// 전투 UI 묶음 (전투 기록 · 무대 배너 · 기력 · 손패 · 턴 종료 버튼)의 표시를 관리한다.
///
/// - 스토리(대사) 중에는 서서히 사라지고 클릭도 막힌다 → 대사에 집중
/// - 전투가 시작되면 다시 나타난다
/// - 패널 자체가 반투명(UITheme)이므로 묶음 전체는 불투명하게 둔다 (전체를 흐리면 글자까지 탁해진다)
/// - 시작할 때 씬 UI를 UITheme 규칙으로 다시 칠한다
/// - 머리 위 이름표/체력바(월드 UI)도 같이 켜고 끈다
///
/// 전투 UI들의 부모 오브젝트에 붙인다 (CanvasGroup이 자동으로 붙음).
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class BattleHUD : MonoBehaviour
{
    [Tooltip("나타나고 사라지는 시간(초)")]
    public float fadeTime = 0.2f;

    private CanvasGroup group;
    private bool lastShown = true;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;   // 게임은 스토리부터 시작하므로 숨긴 채로 시작
        UITheme.ApplyToScene(transform.parent != null ? transform.parent : transform);
        Apply(false);
        PhaseBanner.Ensure();   // 계획 ↔ 시계 진행 전환 띠
    }

    void Update()
    {
        // 승리 화면(태엽판 고르기)이 떠 있는 동안에도 물러난다 — 손패와 버튼이 고르기 화면 밑에 비쳐 겹쳐 보이지 않게
        bool show = GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Battle && !VictoryScreen.IsOpen;
        if (show != lastShown) Apply(show);

        float target = show ? 1f : 0f;
        float speed = fadeTime > 0f ? Time.unscaledDeltaTime / fadeTime : 1f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, speed);

        if (canvasRect == null) canvasRect = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
        HudLayout.Refresh(canvasRect.rect.size);
        FitBanner();
    }

    private RectTransform canvasRect, banner, phase;
    private UnityEngine.UI.Text bannerText;
    private string fitted;
    private bool fittedRight;

    /// <summary>무대 이름판의 폭을 이름 길이에 맞추고, 단계 글자를 바로 옆에 붙인다 (빈 판이 길게 남지 않게)</summary>
    private void FitBanner()
    {
        if (banner == null)
        {
            foreach (RectTransform rt in GetComponentsInChildren<RectTransform>(true))
            {
                if (rt.name == "StageBanner") banner = rt;
                else if (rt.name == "PhaseText") phase = rt;
            }
            if (banner == null) return;
            bannerText = banner.GetComponentInChildren<UnityEngine.UI.Text>(true);
        }
        // 자리를 화면 오른쪽으로 옮겼으면 오른쪽 끝에서부터 채운다 (가장자리에서 떨어져 보이지 않게)
        HudLayout.Item spot = HudLayout.Get(HudLayout.Part.Stage);
        bool right = HudLayout.RectOf(spot, canvasRect.rect.size).center.x > canvasRect.rect.width * 0.55f;
        if (bannerText == null || (bannerText.text == fitted && right == fittedRight)) return;
        fitted = bannerText.text;
        fittedRight = right;
        float width = Mathf.Clamp(bannerText.preferredWidth + UITheme.S6 * 2f, 120f, 480f);
        banner.sizeDelta = new Vector2(width, banner.sizeDelta.y);
        banner.anchoredPosition = new Vector2(right ? spot.size.x - width : 0f, 0f);
        if (phase == null) return;
        UnityEngine.UI.Text phaseText = phase.GetComponent<UnityEngine.UI.Text>();
        if (phaseText != null) phaseText.alignment = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        phase.anchoredPosition = new Vector2(right ? spot.size.x - width - UITheme.S4 - phase.sizeDelta.x : width + UITheme.S4, 0f);
    }

    private void Apply(bool show)
    {
        lastShown = show;
        group.interactable = show;
        group.blocksRaycasts = show;   // 숨겨진 UI가 대사 클릭을 가로채지 않게
        UnitStatusLabel.SetAllVisible(show);
    }
}
