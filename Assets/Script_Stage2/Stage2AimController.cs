using UnityEngine;

/// <summary>
/// Stage2 전용: 플레이어는 제자리에 고정된 채, 마우스로 화면(시점)만 회전시켜 좀비를 조준한다.
/// CharacterController 이동 로직은 전혀 사용하지 않음.
/// </summary>
public class Stage2AimController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraTransform;

    [Header("Look Settings")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float minPitch = -60f;
    [SerializeField] private float maxPitch = 60f;
    [SerializeField] private bool limitPitch = true;

    [Header("Yaw 제한 (오른쪽만)")]
    [Tooltip("시작 정면을 기준으로 왼쪽으로 얼마나 돌아갈 수 있는지 (0 = 왼쪽 완전 차단)")]
    [SerializeField] private float yawLeft = 0f;   // 왼쪽 제한: 0이면 정면에서 왼쪽 못 돌아감
    [Tooltip("시작 정면을 기준으로 오른쪽으로 얼마나 돌아갈 수 있는지 (180 = 180도까지)")]
    [SerializeField] private float yawRight = 180f; // 오른쪽 제한: 180이면 완전히 뒤까지 가능

    // 내부 상태: 씬에서 설정된 카메라 초기 회전을 기준점으로 사용
    private float pitch;
    private float yawOffset; // 초기 localEulerAngles.y 에서 얼마나 더 돌았는지
    private float initialYaw; // 씬에서 카메라가 시작하는 로컬 Y 회전값

    void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // 씬에서 카메라가 배치된 각도를 초기값으로 읽어옴 → 첫 프레임 튐 방지
        if (cameraTransform != null)
        {
            Vector3 angles = cameraTransform.localEulerAngles;

            // Unity EulerAngles는 0~360이므로 -180~180으로 정규화
            initialYaw = NormalizeAngle(angles.y);
            pitch = NormalizeAngle(angles.x);
        }

        yawOffset = 0f; // 시작 시 오프셋 0 (정면 = 씬에서 배치된 방향)
    }

    void Update()
    {
        HandleAim();
    }

    void HandleAim()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        yawOffset += mouseX;
        pitch -= mouseY;

        // 상하(Pitch) 제한
        if (limitPitch)
        {
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        // 좌우(Yaw) 제한: 초기 정면 기준으로 왼쪽(-yawLeft) ~ 오른쪽(+yawRight)
        yawOffset = Mathf.Clamp(yawOffset, -yawLeft, yawRight);

        float finalYaw = initialYaw + yawOffset;

        if (cameraTransform != null)
        {
            cameraTransform.localRotation = Quaternion.Euler(pitch, finalYaw, 0f);
        }
    }

    /// <summary>Unity의 0~360 오일러 각도를 -180~180 범위로 정규화</summary>
    float NormalizeAngle(float angle)
    {
        if (angle > 180f) angle -= 360f;
        return angle;
    }
}