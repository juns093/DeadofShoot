using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 게임 전체에서 하나만 존재하는 싱글톤 매니저.
/// 씬 전환(F키로 다음 씬 / R키로 재시작)을 담당한다.
/// F키는 지정된 씬(예: 텍스트/스토리 씬)에서만 동작하도록 제한한다.
/// 씬이 바뀔 때 마우스 커서 표시/잠금 상태도 함께 관리한다.
/// </summary>
public class GameMgr : MonoBehaviour
{
    private static GameMgr instance = null;

    [Header("F키로 씬 스킵을 허용할 씬 이름 목록")]
    [Tooltip("여기에 등록된 씬에서만 F키로 다음 씬으로 넘어갈 수 있음. 다른 씬에서는 F키가 무시됨")]
    [SerializeField] private string[] fKeySkippableScenes = { "TextScene1" };

    [Header("Cursor Settings")]
    [Tooltip("이 씬들에서는 마우스 커서를 보이고 잠금 해제함 (메인 메뉴 등)")]
    [SerializeField] private string[] cursorVisibleScenes = { "MainScene" };

    public int currentSceneNum => SceneManager.GetActiveScene().buildIndex;

    void Awake()
    {
        if (null == instance)
        {
            instance = this;
            DontDestroyOnLoad(this.gameObject);
        }
        else
        {
            Destroy(this.gameObject);
            return;
        }
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    void Start()
    {
        ApplyCursorStateForCurrentScene();
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyCursorStateForCurrentScene();
    }

    /// <summary>
    /// 현재 씬 이름이 cursorVisibleScenes에 포함되어 있으면 커서를 보이고 잠금 해제,
    /// 그렇지 않으면(게임플레이 씬) 커서를 숨기고 잠금
    /// </summary>
    void ApplyCursorStateForCurrentScene()
    {
        string currentSceneName = SceneManager.GetActiveScene().name;
        bool shouldShowCursor = false;

        if (cursorVisibleScenes != null)
        {
            foreach (string sceneName in cursorVisibleScenes)
            {
                if (currentSceneName == sceneName)
                {
                    shouldShowCursor = true;
                    break;
                }
            }
        }

        Cursor.visible = shouldShowCursor;
        Cursor.lockState = shouldShowCursor ? CursorLockMode.None : CursorLockMode.Locked;
    }

    public static GameMgr Instance
    {
        get
        {
            if (null == instance)
            {
                return null;
            }
            return instance;
        }
    }

    void Update()
    {

        if (Input.GetKeyDown(KeyCode.F) && IsCurrentSceneFKeySkippable())
        {
            NextScene();
        }
    }

    /// <summary>
    /// 현재 씬이 F키 스킵이 허용된 씬 목록에 포함되어 있는지 확인
    /// </summary>
    bool IsCurrentSceneFKeySkippable()
    {
        if (fKeySkippableScenes == null || fKeySkippableScenes.Length == 0) return false;

        string currentSceneName = SceneManager.GetActiveScene().name;

        foreach (string sceneName in fKeySkippableScenes)
        {
            if (currentSceneName == sceneName) return true;
        }

        return false;
    }

    /// <summary>
    /// 지정한 인덱스의 씬으로 전환
    /// </summary>
    public void NextScene(int sceneIndex)
    {
        SceneManager.LoadScene(sceneIndex);
    }

    /// <summary>
    /// 다음 씬(빌드 인덱스 +1)으로 전환
    /// </summary>
    public void NextScene()
    {
        int nextIndex = currentSceneNum + 1;

        if (nextIndex < SceneManager.sceneCountInBuildSettings)
        {
            SceneManager.LoadScene(nextIndex);
        }
        else
        {
            Debug.LogWarning("[GameMgr] 다음 씬이 Build Settings에 등록되어 있지 않습니다.");
        }
    }

    public void RestartScene(int sceneIndex)
    {
        SceneManager.LoadScene(sceneIndex);
    }
}