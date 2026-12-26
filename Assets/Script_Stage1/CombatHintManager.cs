using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 좀비 최초 감지 시 TimeScale을 낮추고 "좌클릭으로 적 공격하기" 안내를 띄운다.
/// 좌클릭(발사)하면 다시 TimeScale을 1로 복구.
/// 이후 탄약이 0이 되면 다시 TimeScale을 낮추고 "R로 재장전하기" 안내를 띄운다.
/// 재장전이 끝나면 다시 TimeScale을 1로 복구.
/// </summary>
public class CombatHintManager : MonoBehaviour
{
    [Header("Slow Motion Settings")]
    [Range(0.01f, 1f)]
    [SerializeField] private float slowTimeScale = 0.2f;
    [SerializeField] private float normalTimeScale = 1f;

    [Header("UI")]
    [SerializeField] private GameObject hintRoot;
    [SerializeField] private Text hintText; // TextMeshProUGUI를 쓰면 아래 타입만 교체
    [SerializeField] private string attackHintMessage = "좌클릭으로 적 공격하기";
    [SerializeField] private string reloadHintMessage = "R을 눌러 재장전하기";

    [Header("Auto-Find by Tag (Inspector에 직접 연결 안 했을 때 사용)")]
    [Tooltip("hintRoot가 비어있을 때 이 태그를 가진 오브젝트를 자동으로 찾아 할당함")]
    [SerializeField] private string hintRootTag = "HintRoot";
    [Tooltip("hintText가 비어있을 때 이 태그를 가진 오브젝트에서 Text 컴포넌트를 찾아 할당함")]
    [SerializeField] private string hintTextTag = "HintText";

    private bool isAttackHintActive = false;
    private bool isReloadHintActive = false;
    private bool hasShownAttackHint = false; // 공격 힌트를 이미 한 번 보여줬는지 여부
    private bool hasShownReloadHint = false; // 재장전 힌트를 이미 한 번 보여줬는지 여부

    void Awake()
    {
        AutoAssignReferencesByTag();
    }

    /// <summary>
    /// hintRoot / hintText가 인스펙터에서 비어있으면 태그로 찾아서 자동 연결한다.
    /// GameObject.FindGameObjectWithTag()는 비활성화(Inactive)된 오브젝트를 찾지 못하므로,
    /// 힌트 UI가 에디터 상에서 꺼져있는 경우까지 대응하기 위해 직접 씬을 순회하는 방식을 사용한다.
    /// </summary>
    void AutoAssignReferencesByTag()
    {
        if (hintRoot == null && !string.IsNullOrEmpty(hintRootTag))
        {
            GameObject found = FindObjectWithTagIncludingInactive(hintRootTag);
            if (found != null)
            {
                hintRoot = found;
                Debug.Log($"[CombatHintManager] hintRoot를 태그 '{hintRootTag}'로 자동 할당했습니다: {found.name}");
            }
            else
            {
                Debug.LogWarning($"[CombatHintManager] 태그 '{hintRootTag}'를 가진 오브젝트를 찾지 못했습니다. " +
                                  "태그가 Tag Manager에 등록되어 있는지, 오브젝트에 실제로 태그가 지정되어 있는지 확인해주세요.");
            }
        }

        if (hintText == null && !string.IsNullOrEmpty(hintTextTag))
        {
            GameObject found = FindObjectWithTagIncludingInactive(hintTextTag);
            if (found != null)
            {
                hintText = found.GetComponent<Text>();
                if (hintText != null)
                    Debug.Log($"[CombatHintManager] hintText를 태그 '{hintTextTag}'로 자동 할당했습니다: {found.name}");
                else
                    Debug.LogWarning($"[CombatHintManager] 태그 '{hintTextTag}' 오브젝트에 Text 컴포넌트가 없습니다.");
            }
            else
            {
                Debug.LogWarning($"[CombatHintManager] 태그 '{hintTextTag}'를 가진 오브젝트를 찾지 못했습니다.");
            }
        }
    }

    /// <summary>
    /// 현재 활성 씬의 모든 루트 오브젝트를 순회하며, 비활성화된 자식까지 포함해서
    /// 지정한 태그를 가진 첫 번째 오브젝트를 찾는다. (FindGameObjectWithTag는 비활성 오브젝트를 못 찾음)
    /// 태그가 Tag Manager에 등록되어 있지 않으면 CompareTag가 예외를 던지므로 try-catch로 감싼다.
    /// </summary>
    GameObject FindObjectWithTagIncludingInactive(string tag)
    {
        GameObject[] rootObjects = SceneManager.GetActiveScene().GetRootGameObjects();

        foreach (GameObject root in rootObjects)
        {
            Transform[] allChildren = root.GetComponentsInChildren<Transform>(true); // true = 비활성 포함

            foreach (Transform t in allChildren)
            {
                bool isMatch;
                try
                {
                    isMatch = t.CompareTag(tag);
                }
                catch (UnityException)
                {
                    Debug.LogWarning($"[CombatHintManager] '{tag}' 태그가 Tag Manager에 등록되어 있지 않습니다.");
                    return null;
                }

                if (isMatch)
                {
                    return t.gameObject;
                }
            }
        }

        return null;
    }

    void OnEnable()
    {
        Zombie.OnAnyZombieDetectedPlayer += HandleZombieDetected;
        PlayerShot.OnPlayerFired += HandlePlayerFired;
        PlayerShot.OnAmmoEmpty += HandleAmmoEmpty;
    }

    void OnDisable()
    {
        Zombie.OnAnyZombieDetectedPlayer -= HandleZombieDetected;
        PlayerShot.OnPlayerFired -= HandlePlayerFired;
        PlayerShot.OnAmmoEmpty -= HandleAmmoEmpty;
    }

    void Start()
    {
        HideHint();
    }

    /// <summary>
    /// 좀비가 처음 플레이어를 감지했을 때 호출 (Zombie.cs에서 static 이벤트로 전달)
    /// 공격 힌트는 게임 중 딱 한 번만 표시된다.
    /// </summary>
    void HandleZombieDetected(Zombie zombie)
    {
        if (isAttackHintActive || isReloadHintActive || hasShownAttackHint) return;

        isAttackHintActive = true;
        hasShownAttackHint = true;
        Time.timeScale = slowTimeScale;
        ShowHint(attackHintMessage);
    }

    /// <summary>
    /// 플레이어가 좌클릭으로 발사했을 때 호출
    /// </summary>
    void HandlePlayerFired()
    {
        if (isAttackHintActive)
        {
            isAttackHintActive = false;
            Time.timeScale = normalTimeScale;
            HideHint();
        }
    }

    /// <summary>
    /// 탄약이 0이 되어 발사가 불가능할 때 호출
    /// 재장전 힌트는 게임 중 딱 한 번만 표시된다.
    /// </summary>
    void HandleAmmoEmpty()
    {
        if (isReloadHintActive || hasShownReloadHint) return;

        isReloadHintActive = true;
        hasShownReloadHint = true;
        Time.timeScale = slowTimeScale;
        ShowHint(reloadHintMessage);
    }

    void Update()
    {
        AutoAssignReferencesByTag();
        // 재장전 힌트가 떠 있는 동안 R키를 누르면 정상 속도로 복구
        // (실제 재장전 로직은 PlayerShot이 그대로 처리함)
        if (isReloadHintActive && Input.GetKeyDown(KeyCode.R))
        {
            isReloadHintActive = false;
            Time.timeScale = normalTimeScale;
            HideHint();
        }
    }

    void ShowHint(string message)
    {
        if (hintRoot != null) hintRoot.SetActive(true);
        if (hintText != null) hintText.text = message;
    }

    void HideHint()
    {
        if (hintRoot != null) hintRoot.SetActive(false);
    }
}