using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>
/// 정해진 시간(기본 2분) 동안 생존하면 화면을 Fade Out 시킨 뒤 엔딩 씬으로 전환한다.
/// 씬에 배치하고 Screen Fader만 연결하면 동작한다.
/// (선택) timerText를 연결하면 남은 시간을 화면에 표시할 수 있다.
/// </summary>
public class SurvivalTimer : MonoBehaviour
{
    [Header("Survival Settings")]
    [Tooltip("이 시간(초)만큼 생존하면 엔딩으로 전환됨. 기본 120초 = 2분")]
    [SerializeField] private float survivalDuration = 120f;
    [Tooltip("체크 시 GameState가 GameOver일 때 타이머를 멈춤 (플레이어가 죽으면 카운트 중단)")]
    [SerializeField] private bool stopOnGameOver = true;

    [Header("UI (선택)")]
    [Tooltip("남은 시간을 표시할 텍스트. 비워두면 표시 안 함")]
    [SerializeField] private Text timerText;
    [Tooltip("타이머 텍스트 포맷. {0} = 분, {1} = 초")]
    [SerializeField] private string timerFormat = "{0:00}:{1:00}";

    [Header("Fade")]
    [SerializeField] private ScreenFader screenFader;
    [SerializeField] private float fadeDuration = 1.5f;

    [Header("Scene Transition")]
    [Tooltip("전환할 엔딩 씬 이름. 비워두면 빌드 인덱스 기준 다음 씬으로 이동")]
    [SerializeField] private string endingSceneName = "EndingScene";

    private float elapsed = 0f;
    private bool isFinished = false;

    void Update()
    {
        if (isFinished) return;

        // 게임오버 상태면 타이머를 멈춤 (죽었는데 엔딩으로 넘어가는 것을 방지)
        if (stopOnGameOver && GameStateManager.Instance != null &&
            GameStateManager.Instance.CurrentState == GameState.GameOver)
        {
            return;
        }

        elapsed += Time.deltaTime;
        UpdateTimerUI();

        if (elapsed >= survivalDuration)
        {
            isFinished = true;
            StartCoroutine(EndingSequence());
        }
    }

    void UpdateTimerUI()
    {
        if (timerText == null) return;

        float remaining = Mathf.Max(0f, survivalDuration - elapsed);
        int minutes = Mathf.FloorToInt(remaining / 60f);
        int seconds = Mathf.FloorToInt(remaining % 60f);

        timerText.text = string.Format(timerFormat, minutes, seconds);
    }

    IEnumerator EndingSequence()
    {
        Debug.Log("[SurvivalTimer] 생존 시간 달성! 엔딩으로 전환합니다.");

        if (screenFader != null)
        {
            yield return StartCoroutine(screenFader.FadeOut(fadeDuration));
        }
        else
        {
            Debug.LogWarning("[SurvivalTimer] screenFader가 할당되지 않아 페이드 없이 바로 씬을 전환합니다.");
        }

        if (!string.IsNullOrEmpty(endingSceneName))
        {
            SceneManager.LoadScene(endingSceneName);
        }
        else
        {
            int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;

            if (nextIndex < SceneManager.sceneCountInBuildSettings)
            {
                SceneManager.LoadScene(nextIndex);
            }
            else
            {
                Debug.LogWarning("[SurvivalTimer] 다음 씬이 Build Settings에 등록되어 있지 않습니다.");
            }
        }
    }

    /// <summary>
    /// 필요 시 외부에서 타이머를 리셋할 수 있음 (예: 재시작 시)
    /// </summary>
    public void ResetTimer()
    {
        elapsed = 0f;
        isFinished = false;
    }
}