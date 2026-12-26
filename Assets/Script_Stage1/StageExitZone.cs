using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>
/// 플레이어가 이 트리거 범위 안에 있을 때 E키를 누르면
/// 화면을 Fade Out 시킨 뒤 다음 씬으로 전환한다.
/// 콜라이더에 Is Trigger 체크 필요.
/// 트리거 범위 안에 들어오면 "Press E" 안내 텍스트를 표시한다.
/// </summary>
[RequireComponent(typeof(Collider))]
public class StageExitZone : MonoBehaviour
{
    [Header("Trigger Settings")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private KeyCode exitKey = KeyCode.E;

    [Header("Prompt UI")]
    [Tooltip("플레이어가 트리거 범위 안에 있을 때 표시할 안내 텍스트 오브젝트")]
    [SerializeField] private Text promptText;
    [SerializeField] private string promptMessage = "Press E";

    [Header("Fade")]
    [SerializeField] private ScreenFader screenFader;
    [SerializeField] private float fadeDuration = 1f;

    [Header("Scene Transition")]
    [Tooltip("비워두면 빌드 인덱스 기준 다음 씬으로 이동")]
    [SerializeField] private string nextSceneName;

    private bool playerInZone = false;
    private bool isTransitioning = false;

    void Start()
    {
        if (promptText != null)
        {
            promptText.text = promptMessage;
            promptText.gameObject.SetActive(false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            playerInZone = true;

            if (promptText != null && !isTransitioning)
                promptText.gameObject.SetActive(true);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            playerInZone = false;

            if (promptText != null)
                promptText.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (!playerInZone || isTransitioning) return;

        if (Input.GetKeyDown(exitKey))
        {
            isTransitioning = true;

            if (promptText != null)
                promptText.gameObject.SetActive(false);

            StartCoroutine(ExitSequence());
        }
    }

    IEnumerator ExitSequence()
    {
        if (screenFader != null)
        {
            yield return StartCoroutine(screenFader.FadeOut(fadeDuration));
        }

        if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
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
                Debug.LogWarning("[StageExitZone] 다음 씬이 Build Settings에 등록되어 있지 않습니다.");
            }
        }
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);
        Collider col = GetComponent<Collider>();
        if (col != null) Gizmos.DrawCube(col.bounds.center, col.bounds.size);
    }
#endif
}