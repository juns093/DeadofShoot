using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>
/// 자동차(Car 태그) 체력 관리. Zombie.cs의 AttackCar()에서 TakeDamage()를 호출한다.
/// 체력이 0이 되면 구르면서 전복되는 연출을 재생한 뒤, 화면을 Fade Out 시키고 MainScene으로 전환한다.
/// Zombie.cs는 carHealth.IsDestroyed가 true가 되는 순간 자동으로 공격/추격을 멈춘다.
///
/// [수정 내역]
/// 1) (탑다운 카메라 대응) 차 모델이 눕혀져 있어 transform.forward가 실제로는 수직을
///    가리키는 경우, 그걸 그대로 이동/회전축으로 쓰면 차가 수직으로(바닥 아래로) 미끄러지는
///    버그가 있었음 -> 이동은 항상 수평(XZ)으로만 계산하고 Y는 시작 높이로 고정,
///    회전은 항상 world Y축(수직) 기준 스핀으로 처리하도록 변경
/// 2) Car에 non-kinematic Rigidbody가 붙어있으면 물리(중력)와 스크립트 이동이 충돌해서
///    바닥을 뚫고 내려가던 문제 수정 -> 크래시 시작 시 Rigidbody를 강제로 kinematic 전환
/// 3) 맵 스크롤(ScollMap)이 크래시 도중에도 계속 돌아가서 바닥이 차 밑에서 계속 흘러가며
///    생기던 문제 수정 -> 크래시 시작 시 ScollMap.StopScrolling() 호출
/// 4) 플레이어를 Stage2 시작 시 실제로 차의 자식(child)으로 붙임(SetParent). 이전에는
///    플레이어가 원래 자리에 그대로 있는 채 차 몸체만 회전/이동해서, 크래시 때 차가 플레이어
///    위치를 그대로 훑고 지나가며 카메라가 차 안으로 파고드는 것처럼 보이는 클리핑이 있었다.
///    자식으로 붙여두면 상대 위치가 절대 변하지 않으므로 이 문제가 원천적으로 사라진다.
/// </summary>
public class CarHealth : MonoBehaviour
{
    [Header("Health Settings")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDestroyed => isDestroyed;

    private bool isDestroyed = false;

    [Header("References (선택, 비워두면 자동으로 찾음)")]
    [Tooltip("전복 시 레일 이동을 멈추기 위한 참조")]
    [SerializeField] private RailMovement railMovement;
    [Tooltip("Stage2 동안 플레이어 이동/시점 조작을 막기 위한 참조. 플레이어는 차의 자식으로 두고 " +
             "이 컴포넌트만 꺼서 같이 회전/이동하게 한다 (총 쏘는 것은 PlayerShot이 별도로 처리하므로 영향 없음)")]
    [SerializeField] private PlayerController playerController;
    [Tooltip("차에 매달려 총을 쏘는 플레이어 Transform. Stage2 시작 시 자동으로 차의 자식으로 " +
             "붙여서, 차가 크래시로 아무리 회전/이동해도 플레이어와의 상대 위치가 절대 변하지 않게 한다. " +
             "(이걸 안 해두면 차 몸체가 회전하면서 제자리에 서있는 플레이어 위치를 그대로 훑고 지나가 " +
             "카메라가 차 안으로 파고드는 것처럼 보이는 버그가 생김)")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private ScreenFader screenFader;

    [Header("Crash - Roll & Flip")]
    [Tooltip("구르는 연출 전체 시간(초)")]
    [SerializeField] private float rollDuration = 1.5f;
    [Tooltip("구르는 동안 총 몇 바퀴처럼 보이게 할지 (2~4 권장)")]
    [SerializeField] private float rollSpins = 3f;
    [Tooltip("구르며(스핀아웃하며) 미끄러지는 거리 (수평으로만 적용, Y는 변하지 않음)")]
    [SerializeField] private float forwardSkidDistance = 3f;
    [Tooltip("최종적으로 멈출 때 world Y축 기준 추가 회전 각도")]
    [SerializeField] private float finalTiltAngle = 170f;

    [Header("Timing")]
    [Tooltip("전복 연출이 끝난 뒤 씬 전환까지 대기 시간(초)")]
    [SerializeField] private float delayBeforeSceneChange = 1f;
    [SerializeField] private float fadeDuration = 1.5f;

    [Header("Scene Transition")]
    [Tooltip("전환할 씬 이름. 비워두면 빌드 인덱스 기준 다음 씬으로 이동")]
    [SerializeField] private string mainSceneName = "MainScene";

    [Header("Sound Settings")]
    [Tooltip("사운드를 재생할 AudioSource")]
    [SerializeField] private AudioSource audioSource;
    [Tooltip("체력이 0이 되어 전복/날아갈 때 1회 재생할 사운드")]
    [SerializeField] private AudioClip crashSound;

    void Awake()
    {
        if (railMovement == null)
        {
            railMovement = GetComponent<RailMovement>();
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        // screenFader가 인스펙터에 연결이 안 되어있으면 씬에서 자동으로 찾아본다
        // (페이드 아웃이 안 되던 원인이 대부분 이 필드 미할당이었음)
        if (screenFader == null)
        {
            screenFader = FindObjectOfType<ScreenFader>();
            if (screenFader == null)
            {
                Debug.LogWarning("[CarHealth] 씬에서 ScreenFader를 찾지 못했습니다. " +
                                  "페이드 아웃 연출을 쓰려면 Canvas 하위에 ScreenFader 컴포넌트를 두고 인스펙터에서 연결해주세요.");
            }
        }
    }

    void Start()
    {
        currentHealth = maxHealth;

        // Stage2(자동차 추격)에서는 플레이어가 걸어다닐 필요가 없다.
        // PlayerController(+ CharacterController)를 계속 켜두면, 플레이어가 차의 자식으로
        // 붙어있을 때 CharacterController의 자체 이동/충돌 계산이 차의 스크립트 이동과 충돌해서
        // 바닥을 뚫거나 튀는 현상이 생길 수 있으므로 이 씬(Stage2)이 시작되자마자 꺼둔다.
        // (조준/사격은 PlayerShot이 카메라 중앙 기준 레이캐스트로 별도 처리하므로 영향 없음)
        if (playerController != null)
        {
            playerController.SetControlEnabled(false);
        }

        // 플레이어를 차의 자식으로 실제로 붙인다. 이렇게 안 해두면 플레이어(카메라)는 원래
        // 자리에 그대로 있는데 차 몸체만 크래시 때 크게 회전/이동하면서 플레이어 위치를
        // 그대로 훑고 지나가버려 "차 안으로 파고드는" 것처럼 보이는 클리핑이 생긴다.
        // 자식으로 붙여두면 차가 아무리 돌고 미끄러져도 플레이어와의 상대 위치가 절대 변하지 않는다.
        if (playerTransform != null)
        {
            CharacterController cc = playerTransform.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.enabled = false; // 부모(차)가 움직일 때 CharacterController가 충돌 계산을 하며 튕겨나가지 않도록 꺼둠
            }

            playerTransform.SetParent(transform, true); // worldPositionStays=true로 현재 위치/회전 그대로 유지하며 자식으로 편입
        }
        else
        {
            Debug.LogWarning("[CarHealth] playerTransform이 할당되지 않았습니다. " +
                              "플레이어가 차의 자식으로 붙지 않으면 크래시 연출 중 차 몸체가 " +
                              "플레이어 위치를 훑고 지나가며 클리핑이 생길 수 있습니다. 인스펙터에서 연결해주세요.");
        }
    }

    /// <summary>
    /// Zombie.cs의 AttackCar()에서 매 공격 인터벌마다 호출됨
    /// </summary>
    public void TakeDamage(float damage)
    {
        if (isDestroyed) return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0f);

        Debug.Log($"[CarHealth] 자동차 체력: {currentHealth}/{maxHealth}");

        if (currentHealth <= 0f)
        {
            Crash();
        }
    }

    void Crash()
    {
        if (isDestroyed) return;
        isDestroyed = true;

        Debug.Log("[CarHealth] 자동차 파괴! 전복 연출을 시작합니다.");

        if (audioSource != null && crashSound != null)
        {
            audioSource.PlayOneShot(crashSound);
        }

        // 혹시 CombatHintManager 등이 Time.timeScale을 낮춰놓은 상태로 멈춰있으면
        // 크래시 연출 전체가 느려지거나 멈춘 것처럼 보이므로 안전하게 정상 속도로 복구
        if (Time.timeScale != 1f)
        {
            Debug.LogWarning("[CarHealth] Time.timeScale이 1이 아니어서 강제로 복구합니다: " + Time.timeScale);
            Time.timeScale = 1f;
        }

        // 레일 이동 즉시 정지 (좀비들도 IsDestroyed를 보고 다음 프레임부터 알아서 멈춤)
        if (railMovement != null)
        {
            railMovement.StopMovement();
        }

        // 맵 스크롤 즉시 정지. 이걸 안 꺼두면 크래시 연출 도중에도 바닥(맵 조각)이 계속 흘러가서
        // 차가 뒤로 미끄러지는 것처럼 보이거나(스크롤 방향과 크래시 이동 방향이 반대), 바닥 조각이
        // 리사이클되며 위치가 바뀌어 뚫고 들어가는 것처럼 보이는 문제의 핵심 원인이었다.
        if (ScollMap.Instance != null)
        {
            ScollMap.Instance.StopScrolling();
        }

        // playerController는 이미 Start()에서 꺼둔 상태지만, 혹시 몰라 한 번 더 확실히 꺼준다
        if (playerController != null)
        {
            playerController.SetControlEnabled(false);
        }

        // 물리(Rigidbody)와 스크립트 이동이 충돌해서 바닥을 뚫고 내려가는 것을 방지
        FreezePhysicsForScriptedCrash();

        StartCoroutine(CrashSequence());
    }

    /// <summary>
    /// Car 오브젝트에 Rigidbody가 있으면(특히 non-kinematic) 크래시 연출용 스크립트 이동과
    /// 물리 시뮬레이션(중력 등)이 서로 충돌해서 바닥을 뚫고 내려가는 현상이 생긴다.
    /// 연출은 순수 스크립트로 처리하므로 Rigidbody를 kinematic으로 바꿔 물리 개입을 막는다.
    /// 플레이어가 차의 자식이라면 플레이어의 Rigidbody(있다면)도 함께 고정한다.
    /// </summary>
    void FreezePhysicsForScriptedCrash()
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // 플레이어가 차의 자식 계층 어딘가에 있고 Rigidbody를 갖고 있다면 (CharacterController와는 별개)
        // 마찬가지로 물리 개입을 막아 같이 자연스럽게 붙어서 구르도록 한다.
        Rigidbody[] childRbs = GetComponentsInChildren<Rigidbody>(true);
        foreach (Rigidbody childRb in childRbs)
        {
            childRb.linearVelocity = Vector3.zero;
            childRb.angularVelocity = Vector3.zero;
            childRb.isKinematic = true;
        }
    }

    IEnumerator CrashSequence()
    {
        yield return StartCoroutine(RollAndFlip());

        if (delayBeforeSceneChange > 0f)
        {
            yield return new WaitForSeconds(delayBeforeSceneChange);
        }

        if (screenFader != null)
        {
            yield return StartCoroutine(screenFader.FadeOut(fadeDuration));
        }
        else
        {
            Debug.LogWarning("[CarHealth] screenFader가 할당되지 않아 페이드 없이 바로 씬을 전환합니다. " +
                              "인스펙터에서 ScreenFader 컴포넌트를 연결해주세요.");
        }

        if (!string.IsNullOrEmpty(mainSceneName))
        {
            SceneManager.LoadScene(mainSceneName);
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
                Debug.LogWarning("[CarHealth] 다음 씬이 Build Settings에 등록되어 있지 않습니다.");
            }
        }
    }

    /// <summary>
    /// 차가 스핀아웃하며 미끄러지다가 멈추는 연출 (탑다운 카메라 기준).
    ///
    /// [중요] 탑다운 게임에서는 차 모델이 눕혀져 배치되는 경우가 많아 transform.forward가
    /// 실제로는 수평이 아니라 위/아래(수직)를 가리킬 수 있다. 이전 버전은 transform.forward를
    /// 그대로 이동/회전축으로 써서 차가 그 방향(수직 아래)으로 미끄러지며 바닥을 뚫고
    /// 내려가는 버그가 있었다. 이번 버전은:
    /// 1) 이동은 항상 수평(XZ) 평면으로만 계산하고, Y는 시작 높이로 고정해서 절대 바꾸지 않는다.
    /// 2) 회전은 항상 월드 Y축(수직) 기준 스핀으로 처리해서, 탑다운 시점에서 보이는
    ///    "제자리 스핀아웃" 느낌을 안정적으로 만든다. (로컬 축에 의존하지 않음)
    /// </summary>
    IEnumerator RollAndFlip()
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;

        // transform.forward를 수평(XZ) 평면에 투영. 만약 forward가 거의 수직이라
        // (탑다운용으로 눕혀진 모델) 투영 결과가 0에 가까우면 안전한 기본 방향(world +Z)으로 대체한다.
        Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        if (flatForward.sqrMagnitude < 0.0001f)
        {
            flatForward = Vector3.forward;
        }
        flatForward.Normalize();

        Vector3 skidTargetPos = startPos + flatForward * forwardSkidDistance;
        skidTargetPos.y = startPos.y; // Y는 항상 시작 높이로 고정 (바닥 뚫림 방지 핵심)

        // 여러 바퀴 스핀하다가 최종적으로 finalTiltAngle만큼 틀어진 채 정지
        float totalSpinAngle = rollSpins * 360f + finalTiltAngle;

        float elapsed = 0f;

        while (elapsed < rollDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / rollDuration);
            float easedT = 1f - Mathf.Pow(1f - t, 2f); // ease-out: 처음엔 빠르게, 끝에서 느려짐

            // 위치: 수평으로만 미끄러짐. Y는 항상 startPos.y로 고정.
            Vector3 flatPos = Vector3.Lerp(startPos, skidTargetPos, easedT);
            flatPos.y = startPos.y;
            transform.position = flatPos;

            // 회전: 월드 Y축(수직) 기준으로만 스핀. 탑다운 시점에서 보기에도 자연스럽고
            // 로컬 축 방향에 좌우되지 않아 항상 예측 가능하게 동작한다.
            float currentSpinAngle = Mathf.Lerp(0f, totalSpinAngle, easedT);
            transform.rotation = startRot * Quaternion.AngleAxis(currentSpinAngle, Vector3.up);

            yield return null;
        }

        transform.position = skidTargetPos;
        transform.rotation = startRot * Quaternion.AngleAxis(totalSpinAngle, Vector3.up);
    }
}