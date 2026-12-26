using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.Splines;  // PathIndexUnit을 위해 필요
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

public class RailMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CinemachineSplineDolly splineDolly;
    public Transform cam;

    [Header("Checkpoints")]
    [SerializeField] private List<RailCheckpoint> checkpoints = new List<RailCheckpoint>();
    [SerializeField] private int currentCheckpointIndex = 0;

    [Header("Movement Settings")]
    [SerializeField] private float arrivalThreshold = 0.5f;

    [Header("Auto Play")]
    [SerializeField] private bool autoPlayOnStart = true;

    [Header("Scene Transition (모든 구간 완료 시)")]
    [Tooltip("체크 시 마지막 체크포인트 도달 후 씬을 전환함")]
    [SerializeField] private bool loadSceneOnComplete = true;
    [Tooltip("빌드 세팅에 등록된 다음 씬으로 넘어가려면 체크 (sceneToLoad 이름은 무시됨)")]
    [SerializeField] private bool loadNextSceneInBuildIndex = false;
    [Tooltip("불러올 씬 이름 (Build Settings에 등록되어 있어야 함)")]
    [SerializeField] private string sceneToLoad = "";
    [Tooltip("완료 후 씬 전환까지 대기 시간(초). 연출/페이드 여유용")]
    [SerializeField] private float sceneLoadDelay = 0f;

    private float targetKnot;
    private float startKnot;  // 이번 구간의 시작 위치 (진행률 계산용)
    private float currentSpeed = 0f;
    private bool isMoving = false;
    private RailCheckpoint currentCheckpoint;
    private Coroutine cameraRotationCoroutine;
    private bool cameraTriggeredForThisSegment = false;  // 이번 구간에서 카메라가 이미 트리거됐는지

    public bool IsMoving => isMoving;

    // 현재 구간의 이동 진행률 (0~1)
    public float SegmentProgress
    {
        get
        {
            if (splineDolly == null) return 0f;
            float total = targetKnot - startKnot;
            if (Mathf.Abs(total) < 0.0001f) return 1f;
            return Mathf.Clamp01((splineDolly.CameraPosition - startKnot) / total);
        }
    }

    void Awake()
    {
        if (splineDolly == null)
        {
            splineDolly = GetComponent<CinemachineSplineDolly>();
        }

        if (splineDolly == null)
        {
            Debug.LogError("CinemachineSplineDolly를 찾을 수 없습니다!");
            return;
        }

        splineDolly.PositionUnits = PathIndexUnit.Knot;
        splineDolly.AutomaticDolly.Enabled = false;

        // cam이 할당 안 되어 있으면 메인 카메라 자동 할당
        if (cam == null && Camera.main != null)
        {
            cam = Camera.main.transform;
        }

        if (cam == null)
        {
            Debug.LogWarning("cam(카메라 Transform)이 할당되지 않았습니다! 카메라 회전이 작동하지 않습니다.");
        }
    }

    void Start()
    {
        if (autoPlayOnStart && checkpoints.Count > 0)
        {
            splineDolly.CameraPosition = checkpoints[0].knotIndex;
            StartMovingToNextCheckpoint();
        }
    }

    void Update()
    {
        if (!isMoving || splineDolly == null || currentCheckpoint == null) return;

        float currentPos = splineDolly.CameraPosition;
        float distance = Mathf.Abs(targetKnot - currentPos);

        // 진행률 기반 카메라 회전 트리거 확인 (이동과 동시 진행 가능)
        CheckCameraTrigger();

        // 도착 확인
        if (distance < arrivalThreshold)
        {
            OnCheckpointReached();
            return;
        }

        float direction = Mathf.Sign(targetKnot - currentPos);
        float moveAmount = currentSpeed * Time.deltaTime * direction;

        if (Mathf.Abs(moveAmount) > distance)
        {
            splineDolly.CameraPosition = targetKnot;
        }
        else
        {
            splineDolly.CameraPosition += moveAmount;
        }
    }

    /// <summary>
    /// 이동 진행률이 설정된 시점에 도달했는지 확인하고, 도달했으면 카메라 회전을 트리거
    /// (이동을 멈추지 않고 동시에 진행됨)
    /// </summary>
    void CheckCameraTrigger()
    {
        if (cameraTriggeredForThisSegment) return;
        if (!currentCheckpoint.useCameraPosition) return;

        if (SegmentProgress >= currentCheckpoint.cameraStartProgress)
        {
            cameraTriggeredForThisSegment = true;
            ApplyCheckpointCamera(currentCheckpoint);
        }
    }

    public void StartMovingToNextCheckpoint()
    {
        if (currentCheckpointIndex >= checkpoints.Count)
        {
            Debug.Log("모든 구간 완료!");
            StopMovement();

            if (loadSceneOnComplete)
            {
                StartCoroutine(LoadSceneAfterDelay());
            }

            return;
        }

        currentCheckpoint = checkpoints[currentCheckpointIndex];
        startKnot = splineDolly.CameraPosition;  // 이번 구간 시작 위치 기록
        targetKnot = currentCheckpoint.knotIndex;
        currentSpeed = currentCheckpoint.moveSpeed;
        isMoving = true;
        cameraTriggeredForThisSegment = false;  // 새 구간이므로 초기화

        Debug.Log($"Knot {targetKnot}로 이동 시작: {currentCheckpoint.checkpointName}");

        // cameraStartProgress가 0이면 이동 시작과 동시에 즉시 트리거
        CheckCameraTrigger();
    }

    void OnCheckpointReached()
    {
        Debug.Log($"도착: {currentCheckpoint.checkpointName}");

        splineDolly.CameraPosition = targetKnot;
        isMoving = false;
        currentCheckpointIndex++;

        if (currentCheckpoint.isCombatZone)
        {
            StartCoroutine(SpawnEnemies(currentCheckpoint));
        }
        else
        {
            StartMovingToNextCheckpoint();
        }
    }

    /// <summary>
    /// 체크포인트의 카메라 설정(오프셋/회전)을 실제로 적용 (이동을 멈추지 않음)
    /// </summary>
    void ApplyCheckpointCamera(RailCheckpoint checkpoint)
    {
        if (cam == null)
        {
            Debug.LogWarning("cam이 없어서 카메라 회전을 적용할 수 없습니다!");
            return;
        }

        if (cameraRotationCoroutine != null)
        {
            StopCoroutine(cameraRotationCoroutine);
        }

        Debug.Log($"카메라 회전 시작 (진행률 {SegmentProgress:P0} 시점)");
        cameraRotationCoroutine = StartCoroutine(SmoothCameraTransition(checkpoint));
    }

    IEnumerator SmoothCameraTransition(RailCheckpoint checkpoint)
    {
        Vector3 targetOffset = checkpoint.cameraOffset;
        Quaternion targetRotation = Quaternion.Euler(checkpoint.cameraRotation);

        Vector3 startOffset = cam.localPosition;
        Quaternion startRotation = cam.localRotation;

        float elapsed = 0f;
        float duration = checkpoint.cameraTransitionDuration;

        // 이 while 루프는 RailMovement의 Update()와 별개로 동시에 실행됨 (코루틴이므로 이동을 막지 않음)
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, elapsed / duration);

            cam.localPosition = Vector3.Lerp(startOffset, targetOffset, t);
            cam.localRotation = Quaternion.Lerp(startRotation, targetRotation, t);

            yield return null;
        }

        cam.localPosition = targetOffset;
        cam.localRotation = targetRotation;

        cameraRotationCoroutine = null;
    }

    IEnumerator SpawnEnemies(RailCheckpoint checkpoint)
    {
        if (checkpoint.enemiesToSpawn.Count == 0)
        {
            Debug.LogWarning("스폰할 적이 없습니다!");
            StartMovingToNextCheckpoint();
            yield break;
        }

        Debug.Log($"적 {checkpoint.enemiesToSpawn.Count}명 스폰");

        List<GameObject> spawnedEnemies = new List<GameObject>();

        foreach (EnemySpawnInfo spawnInfo in checkpoint.enemiesToSpawn)
        {
            if (spawnInfo.spawnDelay > 0)
            {
                yield return new WaitForSeconds(spawnInfo.spawnDelay);
            }

            if (spawnInfo.enemyPrefab != null)
            {
                Quaternion rotation = Quaternion.Euler(spawnInfo.spawnRotation);
                GameObject enemy = Instantiate(spawnInfo.enemyPrefab, spawnInfo.spawnPosition, rotation);
                spawnedEnemies.Add(enemy);
                Debug.Log($"적 스폰: {enemy.name}");
            }
        }

        yield return StartCoroutine(WaitForAllEnemiesDead(spawnedEnemies));

        Debug.Log("모든 적 처치! 다음 구간으로");
        StartMovingToNextCheckpoint();
    }

    IEnumerator WaitForAllEnemiesDead(List<GameObject> enemies)
    {
        while (true)
        {
            enemies.RemoveAll(e => e == null);

            if (enemies.Count == 0)
            {
                break;
            }

            yield return new WaitForSeconds(0.5f);
        }
    }

    public void StopMovement()
    {
        isMoving = false;
        currentSpeed = 0f;
    }

    /// <summary>
    /// 레일의 모든 체크포인트를 완료했을 때 씬을 전환.
    /// sceneLoadDelay만큼 대기 후 로드하므로 그 사이에 페이드 아웃 연출 등을 넣을 수 있음.
    /// </summary>
    IEnumerator LoadSceneAfterDelay()
    {
        if (sceneLoadDelay > 0f)
        {
            yield return new WaitForSeconds(sceneLoadDelay);
        }

        if (loadNextSceneInBuildIndex)
        {
            int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;

            if (nextIndex < SceneManager.sceneCountInBuildSettings)
            {
                SceneManager.LoadScene(nextIndex);
            }
            else
            {
                Debug.LogWarning("다음 씬이 Build Settings에 없습니다! (마지막 씬임)");
            }
        }
        else
        {
            if (string.IsNullOrEmpty(sceneToLoad))
            {
                Debug.LogWarning("전환할 씬 이름(sceneToLoad)이 비어있습니다!");
                yield break;
            }

            SceneManager.LoadScene(sceneToLoad);
        }
    }

    public void RestartFromBeginning()
    {
        currentCheckpointIndex = 0;
        if (checkpoints.Count > 0)
        {
            splineDolly.CameraPosition = checkpoints[0].knotIndex;
            StartMovingToNextCheckpoint();
        }
    }

    [ContextMenu("Test: Start Moving")]
    void TestStart() => StartMovingToNextCheckpoint();

    [ContextMenu("Test: Stop")]
    void TestStop() => StopMovement();

    [ContextMenu("Test: Restart")]
    void TestRestart() => RestartFromBeginning();

    [ContextMenu("Show Current Position")]
    void ShowPosition()
    {
        if (splineDolly != null)
        {
            Debug.Log($"현재 위치: Knot {splineDolly.CameraPosition:F2}, 구간 진행률: {SegmentProgress:P0}");
        }
    }
}