using UnityEngine;

/// <summary>
/// 플레이어 체력. 좀비의 공격을 받으면 즉시 사망 처리.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("Health Settings")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    private bool isDead = false;

    private PlayerDeathHandler deathHandler;

    void Awake()
    {
        deathHandler = GetComponent<PlayerDeathHandler>();
    }

    void Start()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float damage)
    {
        if (isDead) return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0f);

        Debug.Log($"플레이어 체력: {currentHealth}/{maxHealth}");

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    public void Heal(float amount)
    {
        if (isDead) return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
    }

    public void Die()
    {
        if (isDead) return;

        isDead = true;
        Debug.Log("플레이어 사망!");

        // 오브젝트를 비활성화하지 않고, 쓰러짐/페이드/씬 전환 연출을 그대로 진행시켜야 하므로
        // gameObject.SetActive(false)는 호출하지 않는다.
        if (deathHandler != null)
        {
            deathHandler.StartDeathSequence();
        }
        else
        {
            Debug.LogWarning("[PlayerHealth] PlayerDeathHandler 컴포넌트를 찾지 못해 사망 연출 없이 처리됩니다. " +
                              "플레이어 오브젝트에 PlayerDeathHandler를 추가해주세요.");
        }
    }
}