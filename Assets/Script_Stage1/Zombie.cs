using UnityEngine;
using UnityEngine.AI;
using System.Collections;
/// <summary>
/// 좀비: 감지 범위 안에 플레이어가 들어오면 NavMeshAgent로 추적해서 공격 범위까지 다가가고,
/// 공격 범위에 들어오면 즉시 공격하여 플레이어를 죽인다.
/// 이동/벽 회피/좀비끼리 겹치지 않는 처리는 전부 NavMeshAgent가 대신 해준다.
/// (씬에 NavMesh가 Bake 되어 있어야 하고, 이 오브젝트에 NavMeshAgent 컴포넌트가 있어야 함)
///
/// [수정 내역]
/// 1) Car 태그를 추격할 때는 NavMesh가 없는 구간(도로 위 등)에서도
///    NavMeshAgent 없이 Transform을 직접 이동시켜서 계속 따라가도록 처리함.
/// 2) 사망 후에는 ScollMap의 스크롤량을 그대로 따라가도록 하여,
///    맵은 흘러가는데 시체만 제자리에 떠있는 것처럼 보이는 문제를 해결함.
/// 3) 추격(이동) 중일 때만 애니메이션을 배속 재생하도록 함 (공격/사망 시엔 정상 속도로 복귀).
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class Zombie : MonoBehaviour
{
    public static event System.Action<Zombie> OnAnyZombieDetectedPlayer; // 추가된 코드

    [Header("Target")]
    [SerializeField] private Transform target; // 플레이어 Transform
    [Tooltip("target을 자동으로 찾을 때 시도할 태그들. 씬에 있는 실제 태그와 다르면 못 찾으니 순서대로 확인함")]
    [SerializeField] private string[] targetTagsToTry = { "Player", "Hitted", "Car" };

    [Header("Car Attack (target 태그가 Car일 때)")]
    [Tooltip("Car 태그 대상일 때 한 번 공격마다 입히는 데미지")]
    [SerializeField] private float carDamagePerHit = 10f;
    [Tooltip("Car 태그 대상일 때 공격 간격(초)")]
    [SerializeField] private float carAttackInterval = 1f;
    [Tooltip("NavMesh가 없는 구간에서 Car를 향해 직접 회전할 때 속도")]
    [SerializeField] private float directChaseRotateSpeed = 10f;

    [Header("Detection / Attack")]
    [SerializeField] private float detectionRange = 8f; // 이 범위 안에 들어오면 감지
    [SerializeField] private float attackRange = 1.5f;   // 이 범위 안에 들어오면 공격
    [SerializeField] private float moveSpeed = 2f;
    [Tooltip("감지 판정 시 이 레이어에 벽/장애물이 부딪히면 시야가 가려진 것으로 판단해 감지하지 않음")]
    [SerializeField] private LayerMask obstacleLayerMask = ~0;
    [Tooltip("시야 확인용 레이캐스트 시작 높이 오프셋 (좀비 눈 높이 정도)")]
    [SerializeField] private float eyeHeight = 1.5f;
    [Tooltip("공격 애니메이션이 시작된 후 실제로 플레이어가 죽기까지 대기하는 시간(초). 애니메이션의 타격 타이밍에 맞춰 조정")]
    [SerializeField] private float attackHitDelay = 0.5f;

    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [Tooltip("Animator Controller에서 Die 상태(State)의 이름. 정확히 일치해야 애니메이션 길이를 읽어올 수 있음")]
    [SerializeField] private string dieStateName = "Die";
    [Tooltip("Animator가 없거나 Die 상태를 못 찾았을 때 사용할 기본 대기 시간(초)")]
    [SerializeField] private float fallbackDieDelay = 1.5f;
    [Tooltip("추격(이동) 중일 때 애니메이션 재생 배속. 1 = 원래 속도, 1.5 = 1.5배속")]
    [SerializeField] private float chaseAnimSpeedMultiplier = 1.5f;

    [Header("Sound Settings")]
    [SerializeField] private AudioSource audioSource;
    [Tooltip("플레이어를 처음 감지했을 때 1회 재생할 사운드")]
    [SerializeField] private AudioClip idleSound;
    [Tooltip("감지 사운드가 여러 좀비에게서 동시에 나는 것을 방지하기 위한 쿨다운(초)")]
    [SerializeField] private float detectSoundCooldown = 2f;
    [SerializeField] private AudioClip attackSound;
    [SerializeField] private AudioClip dieSound;

    // 여러 좀비가 동시에 소리를 내지 않게 하기 위한 전역(static) 타이머 기록
    private static float lastGlobalDetectSoundTime = -999f;

    private NavMeshAgent agent;
    private bool isDetected = false;
    private bool hasAttacked = false; // 중복 공격 방지 (Player 전용)
    private bool hasNotifiedDetection = false; // 추가된 코드
    private bool isDeadState = false; // 사망 후 맵 스크롤을 따라갈지 여부 판단용

    // Car 전용 상태
    private CarHealth carHealth;       // Car 태그 대상의 체력 컴포넌트
    private bool isCarTarget = false;  // target이 Car 태그인지 여부
    private float carAttackTimer = 0f; // Car 공격 인터벌 타이머

    // Animator 파라미터 이름을 매번 문자열로 비교하지 않도록 미리 해시로 변환 (성능 최적화)
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int IsAttackingHash = Animator.StringToHash("IsAttacking");
    private static readonly int IsDeadHash = Animator.StringToHash("IsDead");

    private bool lastIsAttacking = false;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    void Start()
    {
        currentHealth = maxHealth;

        // 이동 속도, 정지 거리를 NavMeshAgent에 반영
        agent.speed = moveSpeed;
        agent.stoppingDistance = attackRange * 0.9f; // 공격 사거리보다 살짝 안쪽에서 멈추게 여유를 둠
        agent.updateRotation = true; // 이동 방향으로 자동 회전 (NavMeshAgent가 알아서 부드럽게 처리)

        // 애니메이터의 Root Motion이 켜져있으면 NavMeshAgent 이동을 덮어써서
        // "애니메이션은 재생되는데 실제로는 움직이지 않는" 버그가 생기므로 강제로 꺼줌
        if (animator != null && animator.applyRootMotion)
        {
            Debug.LogWarning("[Zombie] Animator의 Apply Root Motion이 켜져 있어 강제로 껐습니다. " +
                              "NavMeshAgent 이동과 충돌해서 제자리 걸음처럼 보이는 원인이었을 수 있습니다.");
            animator.applyRootMotion = false;
        }

        // 스폰 위치가 NavMesh 위가 아니면 이동 계산 자체가 무시되므로,
        // 가장 가까운 NavMesh 위치로 강제 이동시켜서 최소한 동작은 하게 만듦
        if (!agent.isOnNavMesh)
        {
            if (UnityEngine.AI.NavMesh.SamplePosition(transform.position, out var hit, 5f, UnityEngine.AI.NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
                Debug.LogWarning($"[Zombie] 스폰 위치가 NavMesh 밖이라 가장 가까운 NavMesh 위치로 보정했습니다: {hit.position}");
            }
            else
            {
                Debug.LogWarning("[Zombie] 주변에서 NavMesh를 찾지 못했습니다. Car 태그를 추격하는 경우 " +
                                  "NavMesh 없이 직접 이동 모드로 계속 동작합니다.");
            }
        }

        if (target == null)
        {
            FindTargetAutomatically();
        }

        // target이 Car 태그인지 판별하고, Car이면 CarHealth 캐시 + 정지 거리 0 (절대 멈추지 않음)
        if (target != null && target.CompareTag("Car"))
        {
            isCarTarget = true;
            carHealth = target.GetComponentInParent<CarHealth>();
            if (carHealth == null) carHealth = target.GetComponentInChildren<CarHealth>();
            agent.stoppingDistance = 0f; // 추격전: 차와의 거리를 유지하지 않고 계속 달림
            Debug.Log($"[Zombie] Car 태그 대상을 감지했습니다: {target.name}. 추격전 모드 활성화.");
        }
    }

    /// <summary>
    /// target이 인스펙터에 할당되지 않았을 때, 여러 태그를 순서대로 시도해서 찾고
    /// 그래도 못 찾으면 씬에 있는 PlayerHealth 컴포넌트로 최후 fallback 검색.
    /// </summary>
    void FindTargetAutomatically()
    {
        foreach (string tag in targetTagsToTry)
        {
            if (string.IsNullOrEmpty(tag)) continue;

            GameObject found = GameObject.FindWithTag(tag);
            if (found != null)
            {
                target = found.transform;
                Debug.Log($"[Zombie] '{tag}' 태그로 target을 찾았습니다: {found.name}");
                return;
            }
        }

        // 태그로 못 찾았으면 PlayerHealth 컴포넌트를 씬에서 직접 검색 (최후 수단)
        PlayerHealth playerHealth = FindObjectOfType<PlayerHealth>();
        if (playerHealth != null)
        {
            target = playerHealth.transform;
            Debug.Log($"[Zombie] PlayerHealth 컴포넌트로 target을 찾았습니다: {playerHealth.name}");
            return;
        }

        Debug.LogWarning("[Zombie] target을 찾지 못했습니다! 태그(targetTagsToTry)를 확인하거나 인스펙터에서 target을 직접 할당해주세요. " +
                          "target이 null이면 좀비가 추적/공격을 하지 않습니다.");
    }

    void Update()
    {
        // 사망 후에는 맵 스크롤을 따라 뒤로 흘러가게 함 (다른 로직은 전부 무시)
        if (isDeadState)
        {
            FollowMapScrollWhileDead();
            return;
        }

        if (currentHealth <= 0f) return;

        if (target == null)
        {
            // 시작 시점에 플레이어가 아직 생성되지 않았을 수도 있으니 계속 재시도
            FindTargetAutomatically();
            return;
        }

        // ─── Car 태그 대상 전용 로직 ───────────────────────────────────────────
        // Car 추격은 NavMesh 유무와 상관없이 항상 동작해야 하므로,
        // 아래 "!agent.isOnNavMesh return" 체크보다 먼저 처리한다.
        if (isCarTarget)
        {
            UpdateCarTarget();
            return;
        }
        // ─────────────────────────────────────────────────────────────────────

        // Player 추격은 NavMesh가 필요 (여기서부터는 Car가 아닌 경우만 도달)
        if (!agent.isOnNavMesh) return;

        // 높이(Y) 차이(예: target이 눈높이 카메라인 경우)를 무시하고 수평 거리만으로 판별
        // -> 그렇지 않으면 좀비가 바로 옆에 붙어도 Y축 차이 때문에 거리가 항상 attackRange보다 커져
        //    영원히 공격 조건을 만족하지 못하는 버그가 생김
        Vector3 flatSelfPos = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 flatTargetPos = new Vector3(target.position.x, 0f, target.position.z);
        float distance = Vector3.Distance(flatSelfPos, flatTargetPos);

        // 1. 감지 범위 진입 여부 확인
        isDetected = distance <= detectionRange && HasLineOfSightToTarget();

        if (isDetected && !hasNotifiedDetection)
        {
            hasNotifiedDetection = true;
            OnAnyZombieDetectedPlayer?.Invoke(this);

            // 감지 시 1회 사운드 재생 (전역 쿨다운 적용으로 여러 마리가 동시에 소리내는 것 방지)
            if (audioSource != null && idleSound != null)
            {
                if (Time.time - lastGlobalDetectSoundTime >= detectSoundCooldown)
                {
                    audioSource.PlayOneShot(idleSound);
                    lastGlobalDetectSoundTime = Time.time;
                }
            }
        }
        else if (!isDetected)
        {
            hasNotifiedDetection = false;
        }

        // 감지되지 않았으면 추적/공격 둘 다 하지 않고 제자리에 멈춘다
        if (!isDetected)
        {
            agent.isStopped = true;
            SetMoving(false);
            return;
        }

        // 2. 공격 범위 안이면 멈추고 즉시 공격
        if (distance <= attackRange)
        {
            agent.isStopped = true;
            SetMoving(false);

            if (!hasAttacked)
            {
                Attack();
            }
        }
        else
        {
            // 공격 범위 밖이면 계속 추적 - 벽 회피/경로탐색은 NavMeshAgent가 알아서 처리
            agent.isStopped = false;
            agent.SetDestination(target.position);
            SetMoving(true);
        }
    }

    /// <summary>
    /// target이 Car 태그일 때의 Update 처리.
    /// 자동차가 파괴되지 않은 한 무조건 따라가고, 공격 범위 안에 들어오면 반복 공격한다.
    /// NavMesh 위에 있으면 NavMeshAgent로, NavMesh가 없는 구간에서는
    /// Transform을 직접 이동시켜서 계속 추격한다.
    /// </summary>
    void UpdateCarTarget()
    {
        // 자동차가 이미 파괴됐으면 멈추고 아무것도 하지 않음
        if (carHealth != null && carHealth.IsDestroyed)
        {
            if (agent.isOnNavMesh) agent.isStopped = true;
            SetMoving(false);
            SetAttacking(false);
            return;
        }

        Vector3 flatSelf = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 flatTarget = new Vector3(target.position.x, 0f, target.position.z);
        float distance = Vector3.Distance(flatSelf, flatTarget);

        if (agent.isOnNavMesh)
        {
            // NavMesh 위에 있을 때는 기존 방식대로 NavMeshAgent로 추격
            agent.isStopped = false;
            agent.SetDestination(target.position);
        }
        else
        {
            // NavMesh가 없는 구간(도로 위 등) - NavMeshAgent 없이 직접 이동
            MoveDirectlyTowardsCar(flatSelf, flatTarget);
        }

        // 추격전: 항상 달리는 중이므로 NavMesh 유무와 상관없이 IsMoving true
        SetMoving(true);

        if (distance <= attackRange)
        {
            // 공격 범위 안: 달리는 도중에 공격 애니메이션도 동시 재생
            AttackCar();
        }
        else
        {
            // 공격 범위 밖: 공격 해제, 계속 추격
            carAttackTimer = 0f;
            SetAttacking(false);
        }
    }

    /// <summary>
    /// NavMesh가 없을 때 NavMeshAgent 없이 Transform을 직접 이동시켜 자동차를 추격한다.
    /// Y축(높이)은 건드리지 않아 현재 지면 높이를 그대로 유지한다.
    /// </summary>
    void MoveDirectlyTowardsCar(Vector3 flatSelf, Vector3 flatTarget)
    {
        Vector3 direction = flatTarget - flatSelf;
        if (direction.sqrMagnitude < 0.0001f) return;

        direction.Normalize();

        // 이동
        transform.position += direction * moveSpeed * Time.deltaTime;

        // 자동차 방향으로 부드럽게 회전 (NavMeshAgent의 updateRotation을 대체)
        Quaternion targetRot = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, directChaseRotateSpeed * Time.deltaTime);
    }

    /// <summary>
    /// 사망한 좀비(시체)를 ScollMap의 스크롤 속도에 맞춰 같이 이동시킨다.
    /// 맵은 계속 흘러가는데 시체만 제자리에 떠있는 것처럼 보이는 문제를 방지한다.
    /// </summary>
    void FollowMapScrollWhileDead()
    {
        if (ScollMap.Instance != null)
        {
            transform.position += ScollMap.Instance.LastFrameScrollDelta;
        }
    }

    /// <summary>
    /// Car 대상 반복 공격 처리. attackInterval마다 carDamagePerHit 데미지를 입힌다.
    /// </summary>
    void AttackCar()
    {
        if (animator != null) animator.speed = 1f; // 공격 시엔 정상 속도로 재생
        SetAttacking(true);
        carAttackTimer += Time.deltaTime;

        if (carAttackTimer >= carAttackInterval)
        {
            carAttackTimer = 0f;

            if (audioSource != null && attackSound != null)
            {
                audioSource.PlayOneShot(attackSound);
            }

            if (carHealth != null)
            {
                carHealth.TakeDamage(carDamagePerHit);
                Debug.Log($"[Zombie] 자동차 공격! 데미지: {carDamagePerHit}");
            }
            else
            {
                Debug.LogWarning("[Zombie] CarHealth 컴포넌트를 찾지 못해 공격이 적용되지 않았습니다.");
            }
        }
    }

    /// <summary>
    /// 매 프레임 같은 값으로 SetBool을 반복 호출하지 않도록 이전 값과 비교 후 변경될 때만 적용.
    /// 이동 중일 때는 애니메이션을 배속 재생하고, 멈추면 원래 속도로 되돌린다.
    /// </summary>
    private bool lastIsMoving = false;
    void SetMoving(bool moving)
    {
        if (animator != null)
        {
            // 이동(추격) 중일 때만 배속, 멈추면 원래 속도로 복귀
            animator.speed = moving ? chaseAnimSpeedMultiplier : 1f;
        }

        if (animator == null || lastIsMoving == moving) return;

        lastIsMoving = moving;
        animator.SetBool(IsMovingHash, moving);
    }

    void SetAttacking(bool attacking)
    {
        if (animator == null || lastIsAttacking == attacking) return;

        lastIsAttacking = attacking;
        animator.SetBool(IsAttackingHash, attacking);
    }

    void Attack()
    {
        hasAttacked = true;

        if (animator != null)
        {
            animator.speed = 1f; // 공격 시엔 정상 속도로 재생
            animator.SetBool(IsAttackingHash, true);
        }

        if (audioSource != null && attackSound != null)
        {
            audioSource.PlayOneShot(attackSound);
        }

        // 애니메이션이 재생될 시간을 준 뒤 실제 데미지/사망 처리를 적용
        StartCoroutine(AttackHitAfterDelay());
    }

    /// <summary>
    /// 공격 애니메이션이 시작되고 attackHitDelay초가 지난 뒤에 실제로 플레이어를 사망 처리한다.
    /// 애니메이션이 시작되기도 전에 플레이어가 죽어버리는 문제를 방지한다.
    /// </summary>
    IEnumerator AttackHitAfterDelay()
    {
        yield return new WaitForSeconds(attackHitDelay);

        // 대기하는 동안 좀비가 죽었거나 target이 사라졌을 수 있으니 재확인
        if (currentHealth <= 0f || target == null) yield break;

        // target 자신(또는 그 부모)에 PlayerHealth가 있을 수 있으므로 GetComponentInParent로 안전하게 탐색
        PlayerHealth playerHealth = target.GetComponentInParent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.Die();
        }
        else
        {
            Debug.LogWarning("[Zombie] target에서 PlayerHealth 컴포넌트를 찾지 못해 공격이 적용되지 않았습니다.");
        }
    }

    /// <summary>
    /// PlayerShot에서 총에 맞았을 때 호출되는 데미지 처리
    /// </summary>
    public void TakeDamage(float damage)
    {
        if (currentHealth <= 0f) return;

        currentHealth -= damage;

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    void Die()
    {
        isDeadState = true; // 이후 Update()에서 맵 스크롤을 따라가도록 전환

        if (agent != null && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.enabled = false; // 사망 후 어떤 이동/회전 계산도 하지 않도록 완전히 비활성화
        }
        else if (agent != null)
        {
            // NavMesh 밖에서 직접 이동 중이었을 경우에도 더 이상 움직이지 않도록 비활성화
            agent.enabled = false;
        }

        if (animator != null)
        {
            animator.speed = 1f; // 사망 애니메이션은 정상 속도로 재생
            SetMoving(false);
            animator.SetBool(IsAttackingHash, false);
            animator.SetBool(IsDeadHash, true);
        }

        if (audioSource != null && dieSound != null)
        {
            audioSource.PlayOneShot(dieSound);
        }

        StartCoroutine(DestroyAfterDieAnimation());
    }

    /// <summary>
    /// Die 애니메이션이 실제로 끝까지 재생될 때까지 기다렸다가 오브젝트를 제거.
    /// 애니메이션이 완전히 끝나는 순간(normalizedTime == 1)까지 기다리면 Animator Controller에
    /// "Has Exit Time"으로 자동 전환되는 트랜지션이 있을 경우 Destroy 되기 전에 한 프레임
    /// Idle/Move 상태로 돌아가 "다시 일어나는" 것처럼 보일 수 있으므로,
    /// 애니메이션이 끝나기 살짝 전에 Animator를 완전히 멈춰(freeze) 자동 전환 자체가 발생하지 못하게 함.
    /// </summary>
    IEnumerator DestroyAfterDieAnimation()
    {
        if (animator == null)
        {
            yield return new WaitForSeconds(fallbackDieDelay);
            Destroy(gameObject);
            yield break;
        }

        // SetBool 직후에는 아직 트랜지션이 시작되지 않았을 수 있으므로 한 프레임 대기
        yield return null;

        // Die 상태로 전환될 때까지 대기 (트랜지션에 Exit Time/Blend가 있는 경우 대비)
        float safetyTimer = 0f;
        const float maxWaitForTransition = 1f;

        while (!IsInDieState() && safetyTimer < maxWaitForTransition)
        {
            safetyTimer += Time.deltaTime;
            yield return null;
        }

        if (IsInDieState())
        {
            // normalizedTime이 완전히 1에 도달하기 전에(약 98%) 정지시켜서
            // "Has Exit Time" 자동 전환이 트리거될 기회 자체를 없앰.
            // 매 프레임 다시 Die 상태인지 재확인해서, Exit Time으로 인해
            // Idle/Move로 먼저 넘어가 버리는 경우에도 즉시 감지해서 대응한다.
            const float freezeThreshold = 0.98f;

            while (IsInDieState() && GetDieNormalizedTime() < freezeThreshold)
            {
                yield return null;
            }

            if (IsInDieState())
            {
                // 아직 Die 상태에 머무르는 중 -> 여기서 멈춰서 더 이상 진행되지 않게 함
                animator.speed = 0f;
            }
            else
            {
                // 이미 Exit Time으로 인해 다른 상태(Idle 등)로 넘어가 버린 경우
                // 되돌릴 수 없으므로, 더 이상 애니메이션이 재생되지 않도록 즉시 멈춘다.
                animator.speed = 0f;
                animator.SetBool(IsDeadHash, true);
            }
        }
        else
        {
            // Die 상태를 찾지 못했다면(이름 불일치 등) 안전하게 fallback 시간만큼 대기
            yield return new WaitForSeconds(fallbackDieDelay);
        }

        Destroy(gameObject);
    }

    /// <summary>
    /// 현재 Animator의 base layer가 Die 상태인지 확인.
    /// 전환(Transition) 중일 수도 있으므로 IsName뿐 아니라 대기 중인 다음 상태도 함께 확인한다.
    /// </summary>
    bool IsInDieState()
    {
        if (animator.GetCurrentAnimatorStateInfo(0).IsName(dieStateName)) return true;
        if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(dieStateName)) return true;
        return false;
    }

    float GetDieNormalizedTime()
    {
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        return info.IsName(dieStateName) ? info.normalizedTime : 0f;
    }

    /// <summary>
    /// 좀비 눈 높이에서 플레이어(target) 방향으로 레이캐스트를 쏴서
    /// 중간에 벽 등 장애물이 있으면 시야가 가려진 것으로 판단(false 반환).
    /// </summary>
    bool HasLineOfSightToTarget()
    {
        if (target == null) return false;

        Vector3 eyePos = transform.position + Vector3.up * eyeHeight;
        Vector3 targetPos = target.position;
        Vector3 direction = targetPos - eyePos;
        float distance = direction.magnitude;

        if (distance <= 0.001f) return true;

        if (Physics.Raycast(eyePos, direction.normalized, out RaycastHit hit, distance, obstacleLayerMask, QueryTriggerInteraction.Ignore))
        {
            // 레이가 target 자신(또는 그 자식)에게 맞았다면 가려진 게 아니라 플레이어를 본 것
            if (hit.transform == target || hit.transform.IsChildOf(target))
                return true;

            // 그 외의 것에 맞았다면 벽 등 장애물에 가려진 것
            return false;
        }

        // 아무것도 맞지 않았다면 시야가 뚫려 있는 것
        return true;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
#endif
}