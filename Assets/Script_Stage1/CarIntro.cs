using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Play 버튼을 눌러 StartDriving()이 호출되기 전까지는 정지 상태.
/// 호출되면 자동차가 지정된 targetWaypoint까지 이동 후 Fade Out을 시작하며,
/// targetWaypoint2까지 계속 이동하여 도착하면 다음 씬으로 전환한다. (인트로 연출용)
/// </summary>
public class CarIntro : MonoBehaviour
{
    [Header("Move Settings")]
    [Tooltip("자동차가 도착해야 하는 첫 번째 목표 지점 (도달 시 Fade Out 시작)")]
    [SerializeField] private Transform targetWaypoint;
    [Tooltip("자동차가 최종적으로 도착해야 하는 두 번째 목표 지점 (도달 시 씬 전환)")]
    [SerializeField] private Transform targetWaypoint2;
    [SerializeField] private float moveSpeed = 5f;
    [Tooltip("이동 방향으로 자동차가 자연스럽게 회전하도록 할지 여부")]
    [SerializeField] private bool rotateTowardsMoveDirection = true;
    [SerializeField] private float rotateSpeed = 5f;
    [Tooltip("이 거리 이하로 가까워지면 도착한 것으로 판단")]
    [SerializeField] private float arrivalThreshold = 0.2f;

    [Header("Fade Settings")]
    [Tooltip("Fade 효과를 제어할 ScreenFader 컴포넌트")]
    [SerializeField] private ScreenFader sceneFader;
    [Tooltip("Fade Out 효과 지속 시간")]
    [SerializeField] private float fadeDuration = 1.5f;

    [Header("Scene Transition")]
    [Tooltip("도착 후 다음 씬으로 넘어가기까지 대기 시간(연출 여유)")]
    [SerializeField] private float delayBeforeSceneChange = 0.5f;
    [Tooltip("전환할 씬 이름. 비워두면 빌드 인덱스 기준 다음 씬으로 이동")]
    [SerializeField] private string nextSceneName;

    [Header("Sound Settings")]
    [Tooltip("자동차 사운드를 재생할 AudioSource")]
    [SerializeField] private AudioSource audioSource;
    [Tooltip("출발할 때 한 번 재생할 사운드 (엔진 시동, 타이어 마찰음 등)")]
    [SerializeField] private AudioClip engineStartSound;
    [Tooltip("이동 중 계속 반복 재생할 주행 사운드 (엔진 구동음 등)")]
    [SerializeField] private AudioClip engineDriveSound;
    [Tooltip("사운드 볼륨 증폭 (기본 1.0, 더 크게 하려면 1.0 이상 입력)")]
    [SerializeField] private float soundVolumeMultiplier = 1f;

    // Play 버튼을 눌러 StartDriving()이 호출되기 전까지는 false로 유지되어 움직이지 않음
    private bool isDriving = false;
    private bool isEngineStarting = false; // 엔진 시동 대기 중인지 여부
    private bool hasReachedWaypoint1 = false;
    private bool hasReachedWaypoint2 = false;
    private bool isTransitioning = false;

    /// <summary>
    /// Play 버튼의 OnClick() 등에서 호출. 이 호출 이전에는 자동차가 움직이지 않는다.
    /// </summary>
    public void StartDriving()
    {
        if (isDriving || isEngineStarting || hasReachedWaypoint2) return;

        isEngineStarting = true;
        Debug.Log("[CarIntro] 엔진 시동 사운드를 재생하고 대기합니다.");

        float waitTime = 0f;

        if (audioSource != null)
        {
            // 루프 사운드의 경우 AudioSource의 기본 볼륨을 조절 (최대 1.0까지만 적용됨)
            audioSource.volume = Mathf.Clamp01(soundVolumeMultiplier);

            if (engineStartSound != null)
            {
                // PlayOneShot의 두 번째 파라미터로 증폭된 볼륨을 적용
                audioSource.PlayOneShot(engineStartSound, soundVolumeMultiplier);
                waitTime = engineStartSound.length; // 시동 사운드 길이만큼 대기 시간 설정
            }
        }

        // 코루틴으로 사운드 길이만큼 대기한 후 출발
        StartCoroutine(WaitEngineAndDrive(waitTime));
    }

    private System.Collections.IEnumerator WaitEngineAndDrive(float waitTime)
    {
        yield return new WaitForSeconds(waitTime);

        isEngineStarting = false;
        isDriving = true;
        Debug.Log("[CarIntro] 자동차 이동을 시작합니다.");

        if (audioSource != null && engineDriveSound != null)
        {
            audioSource.clip = engineDriveSound;
            audioSource.loop = true;
            audioSource.Play();
        }
    }

    void Update()
    {
        if (!isDriving || hasReachedWaypoint2 || targetWaypoint == null) return;

        MoveTowardsWaypoint();
    }

    void MoveTowardsWaypoint()
    {
        // 현재 목표 웨이포인트 설정
        Transform activeTarget = !hasReachedWaypoint1 ? targetWaypoint : targetWaypoint2;
        if (activeTarget == null) return;

        Vector3 toTarget = activeTarget.position - transform.position;
        // 수평 이동만 고려 (지형 높이 차이 등으로 인한 오차 방지)
        Vector3 flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
        float distance = flatToTarget.magnitude;

        if (distance <= arrivalThreshold)
        {
            if (!hasReachedWaypoint1)
            {
                hasReachedWaypoint1 = true;
                OnReachedWaypoint1();
            }
            else
            {
                hasReachedWaypoint2 = true;
                OnReachedWaypoint2();
            }
            return;
        }

        Vector3 moveDir = flatToTarget.normalized;
        transform.position += moveDir * moveSpeed * Time.deltaTime;

        if (rotateTowardsMoveDirection && moveDir.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotateSpeed * Time.deltaTime);
        }
    }

    void OnReachedWaypoint1()
    {
        Debug.Log("[CarIntro] 첫 번째 Waypoint 도착. Fade Out을 시작하며 두 번째 Waypoint로 계속 이동합니다.");
        if (sceneFader != null)
        {
            StartCoroutine(sceneFader.FadeOut(fadeDuration));
        }
        else
        {
            Debug.LogWarning("[CarIntro] sceneFader가 할당되지 않아 페이드 없이 계속 이동합니다.");
        }
    }

    void OnReachedWaypoint2()
    {
        if (isTransitioning) return;
        isTransitioning = true;

        Debug.Log("[CarIntro] 두 번째 Waypoint 도착. 씬 전환을 시작합니다.");
        Invoke(nameof(ChangeScene), delayBeforeSceneChange);
    }

    void ChangeScene()
    {
        if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
            return;
        }

        int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;

        if (nextIndex < SceneManager.sceneCountInBuildSettings)
        {
            SceneManager.LoadScene(nextIndex);
        }
        else
        {
            Debug.LogWarning("[CarIntro] 다음 씬이 Build Settings에 등록되어 있지 않습니다. " +
                              "File > Build Settings에서 씬을 추가하거나 nextSceneName을 지정해주세요.");
        }
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (targetWaypoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(targetWaypoint.position, arrivalThreshold);
            Gizmos.DrawLine(transform.position, targetWaypoint.position);
        }

        if (targetWaypoint2 != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(targetWaypoint2.position, arrivalThreshold);
            if (targetWaypoint != null)
            {
                Gizmos.DrawLine(targetWaypoint.position, targetWaypoint2.position);
            }
        }
    }
#endif
}