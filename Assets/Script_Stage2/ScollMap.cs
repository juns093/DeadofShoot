using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 무한 스크롤(엔드리스) 맵 시스템
/// - 여러 개의 맵 조각(Segment)을 미리 배치해두고
/// - 자동차가 앞으로 달리는 것처럼, 맵 조각들이 플레이어 쪽으로 스스로 이동함
/// - 플레이어를 지나쳐서(카메라 뒤로) 사라진 조각은 가장 앞으로 재배치하여 무한히 이어지는 것처럼 보이게 함
///
/// [수정] Instance를 Awake()에서 채워서 다른 스크립트(Zombie 등)의 실행 순서와 상관없이
/// 안전하게 참조할 수 있도록 하고, ScrollSegments()에서 LastFrameScrollDelta를 실제로 갱신하도록 함.
///
/// [추가 수정] 자동차가 파괴됐을 때(CarHealth.Crash()) 스크롤을 완전히 멈출 수 있도록
/// StopScrolling() 공개 메서드를 추가함. 이걸 호출하지 않으면 크래시 연출 도중에도
/// 맵이 계속 흘러가서 차가 뒤로 미끄러지는 것처럼 보이거나 바닥이 리사이클되며 위치가
/// 바뀌어 뚫고 들어가는 것처럼 보이는 문제가 생긴다.
/// </summary>
public class ScollMap : MonoBehaviour
{
    public static ScollMap Instance { get; private set; }

    // 이번 프레임에 맵이 이동한 벡터 (죽은 좀비 등 외부에서 같이 따라 움직이고 싶을 때 참조)
    public Vector3 LastFrameScrollDelta { get; private set; } = Vector3.zero;

    [Header("맵 조각 프리팹 (여러 종류를 넣으면 랜덤으로 섞여서 생성됨)")]
    [SerializeField] private GameObject[] segmentPrefabs;

    [Header("맵 조각 설정")]
    [Tooltip("조각 하나의 길이 (이동 축 기준). 예: 조각 프리팹의 Z축 길이가 50이면 50")]
    [SerializeField] private float segmentLength = 50f;

    [Tooltip("동시에 유지할 조각 개수 (앞쪽에 최소 이 정도는 항상 깔려있음)")]
    [SerializeField] private int visibleSegmentCount = 5;

    [Header("스크롤 설정")]
    [Tooltip("맵이 플레이어 쪽으로 흘러오는 속도. 자동차 이동 속도감과 맞춰서 조절")]
    [SerializeField] private float scrollSpeed = 10f;
    [SerializeField] private MoveAxis moveAxis = MoveAxis.Z;
    [Tooltip("true면 조각이 -축 방향으로 흘러옴 (자동차가 +축으로 전진하는 느낌)")]
    [SerializeField] private bool scrollNegativeDirection = true;

    [Header("재배치 기준점")]
    [Tooltip("이 위치(보통 플레이어/카메라)를 기준으로, 조각이 이 지점보다 recycleBuffer 이상 뒤로 지나가면 맨 앞으로 재배치")]
    [SerializeField] private Transform recyclePivot;
    [SerializeField] private float recycleBuffer = 10f;

    public enum MoveAxis { X, Z }

    /// <summary>
    /// 스크롤이 완전히 정지된 상태인지 (StopScrolling 호출 여부)
    /// </summary>
    public bool IsStopped { get; private set; } = false;

    // 현재 배치된 조각들을 순서대로 관리 (0번이 가장 뒤, 마지막이 가장 앞)
    private readonly Queue<GameObject> activeSegments = new Queue<GameObject>();
    private float frontmostPosition = 0f; // 가장 앞에 있는 조각의 위치 (다음 조각을 이 앞에 배치)

    void Awake()
    {
        // 다른 스크립트(Zombie 등)가 Start()에서 Instance를 참조할 수 있으므로
        // 실행 순서와 상관없이 항상 먼저 채워지도록 Awake에서 설정
        Instance = this;
    }

    void Start()
    {
        if (recyclePivot == null && Camera.main != null)
        {
            recyclePivot = Camera.main.transform;
        }

        if (segmentPrefabs == null || segmentPrefabs.Length == 0)
        {
            Debug.LogError("ScollMap: segmentPrefabs가 비어있습니다! 맵 조각 프리팹을 등록해주세요.");
            return;
        }

        for (int i = 0; i < visibleSegmentCount; i++)
        {
            SpawnNextSegment();
        }
    }

    void Update()
    {
        if (IsStopped) return;
        if (activeSegments.Count == 0) return;

        ScrollSegments();
        CheckRecycle();
    }

    /// <summary>
    /// 맵 스크롤을 완전히 멈춘다. 자동차 파괴 등 게임 진행이 끝나는 시점에 호출.
    /// enabled = false로 컴포넌트를 끄는 대신 IsStopped 플래그를 쓰는 이유는,
    /// 혹시 다른 스크립트가 이 컴포넌트의 다른 기능(코루틴 등)을 계속 쓰고 있을 가능성을
    /// 열어두기 위함. LastFrameScrollDelta도 0으로 리셋해서, 이후 이 값을 참조하는
    /// 다른 오브젝트(죽은 좀비 등)가 멈춘 뒤에도 계속 밀려나지 않도록 한다.
    /// </summary>
    public void StopScrolling()
    {
        IsStopped = true;
        LastFrameScrollDelta = Vector3.zero;
    }

    /// <summary>
    /// 모든 활성 조각을 매 프레임 이동시켜 "맵이 플레이어 쪽으로 흘러오는" 스크롤 효과를 만든다.
    /// </summary>
    void ScrollSegments()
    {
        float direction = scrollNegativeDirection ? -1f : 1f;
        float moveAmount = scrollSpeed * direction * Time.deltaTime;

        // 이번 프레임에 맵이 이동한 델타 벡터를 저장 (죽은 좀비 등 외부 오브젝트가 따라 움직일 때 참조)
        LastFrameScrollDelta = SetAxisValue(Vector3.zero, moveAmount);

        foreach (GameObject segment in activeSegments)
        {
            Vector3 pos = segment.transform.position;
            float newAxisValue = GetAxisValue(pos) + moveAmount;
            segment.transform.position = SetAxisValue(pos, newAxisValue);
        }

        frontmostPosition += moveAmount;
    }

    /// <summary>
    /// 가장 뒤(재생성 대상) 조각이 recyclePivot 기준으로 충분히 지나갔으면 맨 앞으로 재배치
    /// </summary>
    void CheckRecycle()
    {
        if (recyclePivot == null) return;

        GameObject rearSegment = activeSegments.Peek();
        float pivotPos = GetAxisValue(recyclePivot.position);
        float rearPos = GetAxisValue(rearSegment.transform.position);

        bool passedPivot = scrollNegativeDirection
            ? (rearPos < pivotPos - recycleBuffer)
            : (rearPos > pivotPos + recycleBuffer);

        if (passedPivot)
        {
            RecycleRearSegment();
        }
    }

    /// <summary>
    /// 새 조각을 맨 앞(frontmostPosition + segmentLength)에 생성
    /// </summary>
    void SpawnNextSegment()
    {
        GameObject prefab = segmentPrefabs[Random.Range(0, segmentPrefabs.Length)];

        // 조각은 scrollNegativeDirection 방향으로 흘러가므로(스크롤 방향),
        // 새로 생성되는 위치는 그 반대 방향(플레이어 진행 방향, 즉 "앞쪽")이어야 함.
        float spawnDirection = scrollNegativeDirection ? 1f : -1f;
        float spawnAxisValue = frontmostPosition + segmentLength * spawnDirection;

        Vector3 spawnPos = SetAxisValue(transform.position, spawnAxisValue);

        GameObject segment = Instantiate(prefab, spawnPos, Quaternion.identity, transform);
        activeSegments.Enqueue(segment);

        frontmostPosition = spawnAxisValue;
    }

    /// <summary>
    /// 가장 뒤 조각을 제거하지 않고 맨 앞으로 옮겨서 재사용
    /// </summary>
    void RecycleRearSegment()
    {
        GameObject segment = activeSegments.Dequeue();

        float spawnDirection = scrollNegativeDirection ? 1f : -1f;
        float newAxisValue = frontmostPosition + segmentLength * spawnDirection;

        Vector3 newPos = SetAxisValue(segment.transform.position, newAxisValue);
        segment.transform.position = newPos;

        activeSegments.Enqueue(segment);
        frontmostPosition = newAxisValue;
    }

    float GetAxisValue(Vector3 v)
    {
        return moveAxis == MoveAxis.Z ? v.z : v.x;
    }

    Vector3 SetAxisValue(Vector3 baseVector, float value)
    {
        Vector3 result = baseVector;
        if (moveAxis == MoveAxis.Z) result.z = value;
        else result.x = value;
        return result;
    }
}