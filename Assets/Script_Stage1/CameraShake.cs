using UnityEngine;
using System.Collections;

/// <summary>
/// 메인 카메라(또는 지정된 카메라)에 부착하여 화면 흔들림 효과를 제공합니다.
/// 좀비 공격 등 임팩트가 필요한 상황에서 CameraShake.Instance.Shake(duration, magnitude) 형태로 호출합니다.
/// </summary>
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    [SerializeField] private float defaultDuration = 0.3f;
    [SerializeField] private float defaultMagnitude = 0.2f;

    private Coroutine shakeCoroutine;
    private Vector3 originalLocalPosition;

    void Awake()
    {
        // 여러 카메라가 있어도 마지막에 활성화된 것을 기준으로 동작 (필요 시 정책 변경 가능)
        Instance = this;
        originalLocalPosition = transform.localPosition;
    }

    public void Shake()
    {
        Shake(defaultDuration, defaultMagnitude);
    }

    public void Shake(float duration, float magnitude)
    {
        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            transform.localPosition = originalLocalPosition;
        }
        shakeCoroutine = StartCoroutine(ShakeRoutine(duration, magnitude));
    }

    IEnumerator ShakeRoutine(float duration, float magnitude)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;

            transform.localPosition = originalLocalPosition + new Vector3(x, y, 0f);

            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localPosition = originalLocalPosition;
        shakeCoroutine = null;
    }
}