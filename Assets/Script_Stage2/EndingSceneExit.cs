using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>
/// 엔딩 텍스트 씬(TypeWriter가 붙어있는 씬)에 배치.
/// TypeWriter의 모든 대사가 끝나면(allFinished) 잠시 대기 후
/// 화면을 Fade Out 시키고 메인 화면(메인 메뉴) 씬으로 전환한다.
/// </summary>
public class EndingSceneExit : MonoBehaviour
{
    [Header("References")]
    [Tooltip("이 씬의 TypeWriter. 비워두면 자동으로 씬에서 찾음")]
    [SerializeField] private TypeWriter typeWriter;
    [SerializeField] private ScreenFader screenFader;

    [Header("Input")]
    [Tooltip("대사가 끝난 뒤 메인 화면으로 돌아가기 위해 누를 키")]
    [SerializeField] private KeyCode exitKey = KeyCode.F;

    [Header("UI (선택)")]
    [Tooltip("대사가 끝난 후 'F를 눌러 메인 화면으로' 같은 안내를 표시할 텍스트. TypeWriter의 promptText와 같은 오브젝트를 써도 됨")]
    [SerializeField] private GameObject exitPrompt;

    [Header("Fade")]
    [SerializeField] private float fadeDuration = 1.5f;

    [Header("Scene Transition")]
    [Tooltip("전환할 메인 화면(메인 메뉴) 씬 이름")]
    [SerializeField] private string mainMenuSceneName = "MainScene";

    private bool isTransitioning = false;

    void Awake()
    {
        if (typeWriter == null)
        {
            typeWriter = FindObjectOfType<TypeWriter>();
        }
    }

    void Start()
    {
        // 씬이 재사용될 경우를 대비해 이전 완료 플래그를 초기화
        TypeWriter.allFinished = false;

        if (exitPrompt != null)
        {
            exitPrompt.SetActive(false);
        }
    }

    void Update()
    {
        if (isTransitioning) return;

        // 대사가 아직 안 끝났으면 F키를 받지 않음
        if (!TypeWriter.allFinished) return;

        // 대사가 끝난 시점에 안내 UI를 켜줌 (한 번만)
        if (exitPrompt != null && !exitPrompt.activeSelf)
        {
            exitPrompt.SetActive(true);
        }

        if (Input.GetKeyDown(exitKey))
        {
            isTransitioning = true;

            if (exitPrompt != null)
            {
                exitPrompt.SetActive(false);
            }

            StartCoroutine(ReturnToMainMenu());
        }
    }

    IEnumerator ReturnToMainMenu()
    {
        if (screenFader != null)
        {
            yield return StartCoroutine(screenFader.FadeOut(fadeDuration));
        }
        else
        {
            Debug.LogWarning("[EndingSceneExit] screenFader가 할당되지 않아 페이드 없이 바로 씬을 전환합니다.");
        }

        if (!string.IsNullOrEmpty(mainMenuSceneName))
        {
            SceneManager.LoadScene(mainMenuSceneName);
        }
        else
        {
            Debug.LogWarning("[EndingSceneExit] mainMenuSceneName이 비어있어 씬을 전환할 수 없습니다.");
        }
    }
}