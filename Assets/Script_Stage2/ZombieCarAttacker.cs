using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Stage2 전용: 스폰된 좀비가 자동차(target)를 향해 달려와서
/// 도착하면 자동차를 공격(체력 감소)한다.
/// 자동차를 부수는(뚫고 나오는) 연출이 아니라, 좀비가 자동차 쪽으로 뛰어와 때리는 방식.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class ZombieCarAttacker : MonoBehaviour
{
    [Header("Target (자동차)")]
    [Tooltip("비워두면 'Car' 태그로 자동 검색")]
    [SerializeField] private Transform carTarget;
    [SerializeField] private string carTag = "Car";

    [Header("Move / Attack")]
    [SerializeField] private float moveSpeed = 4.5f;
    [Tooltip("이 거리 이하로 접근하면 멈추고 공격 시작")]
    [SerializeField] private float attackRange = 2f;
    [SerializeField] private float damagePerHit = 10f;
    [SerializeField] private float attackInterval = 1f;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int IsAttackingHash = Animator.StringToHash("IsAttacking");

    private NavMeshAgent agent;
    private CarHealth carHealth;
    private float attackTimer = 0f;
    private bool isAttackingCar = false;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
    }

    void Start()
    {
        agent.speed = moveSpeed;
        agent.stoppingDistance = attackRange * 0.9f;

        if (carTarget == null)
        {
            GameObject found = GameObject.FindWithTag(carTag);
            if (found != null)
            {
                carTarget = found.transform;
                carHealth = found.GetComponent<CarHealth>();
            }
            else
            {
                Debug.LogWarning($"[ZombieCarAttacker] '{carTag}' 태그를 가진 자동차를 찾지 못했습니다.");
            }
        }
        else
        {
            carHealth = carTarget.GetComponent<CarHealth>();
        }
    }

    void Update()
    {
        if (carTarget == null || !agent.isOnNavMesh) return;
        if (carHealth != null && carHealth.IsDestroyed) return;

        Vector3 flatSelf = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 flatTarget = new Vector3(carTarget.position.x, 0f, carTarget.position.z);
        float distance = Vector3.Distance(flatSelf, flatTarget);

        if (distance <= attackRange)
        {
            agent.isStopped = true;
            SetMoving(false);
            AttackCar();
        }
        else
        {
            isAttackingCar = false;
            SetAttacking(false);
            agent.isStopped = false;
            agent.SetDestination(carTarget.position);
            SetMoving(true);
        }
    }

    void AttackCar()
    {
        isAttackingCar = true;
        SetAttacking(true);

        attackTimer += Time.deltaTime;

        if (attackTimer >= attackInterval)
        {
            attackTimer = 0f;

            if (carHealth != null)
            {
                carHealth.TakeDamage(damagePerHit);
            }
        }
    }

    private bool lastIsMoving = false;
    void SetMoving(bool moving)
    {
        if (animator == null || lastIsMoving == moving) return;
        lastIsMoving = moving;
        animator.SetBool(IsMovingHash, moving);
    }

    private bool lastIsAttacking = false;
    void SetAttacking(bool attacking)
    {
        if (animator == null || lastIsAttacking == attacking) return;
        lastIsAttacking = attacking;
        animator.SetBool(IsAttackingHash, attacking);
    }
}