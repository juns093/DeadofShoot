using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// Stage2: 2분 동안 버티는 생존 스테이지.
/// - 경과 시간 구간(DifficultyPhase)마다 스폰 간격이 단계적으로 짧아짐.
/// - 2분(stageDuration)이 지나면 스폰을 멈추고 OnStageClear 이벤트를 발생시킴.
/// </summary>
public class ZombieSpawner : MonoBehaviour
{
    // ─── 난이도 구간 정의 ────────────────────────────────────────────────────
    [System.Serializable]
    public struct DifficultyPhase
    {
        [Tooltip("경과 시간(초)이 이 값 이상이 되면 아래 스폰 간격으로 전환")]
        public float triggerTime;
        [Tooltip("이 구간에서의 좀비 스폰 간격 (초)")]
        public float spawnInterval;
    }

    [Header("스폰 설정")]
    [SerializeField] private GameObject zombiePrefab;
    [SerializeField] private Transform[] spawnPoints;
    [Tooltip("동시에 존재할 수 있는 최대 좀비 수 (0이면 제한 없음)")]
    [SerializeField] private int maxAliveCount = 0;
    [SerializeField] private int currentAliveCount = 0;

    [Header("난이도 구간 (경과 시간 순서로 작성)")]
    [Tooltip("경과 시간에 따라 스폰 간격이 변하는 구간 목록.\n" +
             "triggerTime 오름차순으로 작성. 첫 번째 구간(0초)이 시작 간격.\n" +
             "예) 0초→3초 / 30초→2.5초 / 60초→2초 / 90초→1.5초 / 105초→1초")]
    [SerializeField]
    private DifficultyPhase[] phases = new DifficultyPhase[]
    {
        new DifficultyPhase { triggerTime =   0f, spawnInterval = 3.0f },
        new DifficultyPhase { triggerTime =  30f, spawnInterval = 2.5f },
        new DifficultyPhase { triggerTime =  60f, spawnInterval = 2.0f },
        new DifficultyPhase { triggerTime =  90f, spawnInterval = 1.5f },
        new DifficultyPhase { triggerTime = 105f, spawnInterval = 1.0f },
    };

    [Header("생존 타이머")]
    [Tooltip("버텨야 하는 시간 (초). 기본 120초 = 2분")]
    [SerializeField] private float stageDuration = 120f;
    [Tooltip("남은 시간을 표시할 레거시 Text UI. 인스펙터에서 드래그앤드롭으로 연결")]
    [SerializeField] private Text timerText;
    [Tooltip("스테이지 클리어 시 호출될 이벤트 (UI 표시, 씬 전환 등 연결)")]
    [SerializeField] private UnityEvent onStageClear;

    // 내부 상태
    private float currentSpawnInterval;
    private float elapsedTime = 0f;
    private bool stageCleared = false;
    private int currentPhaseIndex = 0;

    public float RemainingTime => Mathf.Max(0f, stageDuration - elapsedTime);
    public bool StageCleared => stageCleared;

    void Start()
    {
        if (zombiePrefab == null || spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("[ZombieSpawner] zombiePrefab 또는 spawnPoints가 비어있습니다.");
            return;
        }

        if (phases == null || phases.Length == 0)
        {
            Debug.LogError("[ZombieSpawner] phases 배열이 비어있습니다. 인스펙터에서 구간을 설정해주세요.");
            return;
        }

        // 첫 번째 구간의 스폰 간격으로 시작
        currentSpawnInterval = phases[0].spawnInterval;
        currentPhaseIndex = 0;

        StartCoroutine(StageTimer());
        StartCoroutine(SpawnLoop());
    }

    /// <summary>
    /// 2분 생존 타이머. 매 프레임 경과 시간을 누적하고,
    /// 구간 전환 조건을 체크해서 스폰 간격을 업데이트한다.
    /// </summary>
    IEnumerator StageTimer()
    {
        while (elapsedTime < stageDuration)
        {
            elapsedTime += Time.deltaTime;

            // 다음 구간 진입 여부 확인 (경과 시간이 다음 단계 triggerTime을 넘으면 전환)
            CheckPhaseTransition();

            // 남은 시간을 MM:SS 포맷으로 UI에 표시
            UpdateTimerUI(RemainingTime);

            yield return null;
        }

        // 2분 경과 → 클리어
        stageCleared = true;
        UpdateTimerUI(0f);
        Debug.Log("[ZombieSpawner] 2분 생존 성공! 스테이지 클리어.");
        onStageClear?.Invoke();
    }

    /// <summary>
    /// 경과 시간에 맞는 난이도 구간으로 전환. 이미 마지막 구간이면 아무것도 안 함.
    /// </summary>
    void CheckPhaseTransition()
    {
        int next = currentPhaseIndex + 1;
        if (next >= phases.Length) return; // 이미 마지막 구간

        if (elapsedTime >= phases[next].triggerTime)
        {
            currentPhaseIndex = next;
            currentSpawnInterval = phases[next].spawnInterval;
            Debug.Log($"[ZombieSpawner] 난이도 구간 {next}단계 전환! " +
                      $"경과 {elapsedTime:F1}초 / 스폰 간격 → {currentSpawnInterval:F1}초");
        }
    }

    /// <summary>남은 시간(초)을 MM:SS 형식으로 timerText에 표시.</summary>
    void UpdateTimerUI(float seconds)
    {
        if (timerText == null) return;

        int m = Mathf.FloorToInt(seconds / 60f);
        int s = Mathf.FloorToInt(seconds % 60f);
        timerText.text = $"{m:D2}:{s:D2}";
    }

    /// <summary>클리어 전까지 currentSpawnInterval 간격으로 좀비를 반복 스폰.</summary>
    IEnumerator SpawnLoop()
    {
        while (!stageCleared)
        {
            if (maxAliveCount <= 0 || currentAliveCount < maxAliveCount)
            {
                SpawnZombie();
            }

            // 대기 중에도 구간이 바뀌면 다음 루프부터 반영됨
            yield return new WaitForSeconds(currentSpawnInterval);
        }
    }

    void SpawnZombie()
    {
        Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];
        Instantiate(zombiePrefab, point.position, point.rotation);
        currentAliveCount++;
    }
}