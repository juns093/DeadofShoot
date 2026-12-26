using UnityEngine;
using System.Collections;

public class CameraEffects : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraTransform;

    [Header("Recoil Settings")]
    [SerializeField] private float recoilAmount = 0.1f;
    [SerializeField] private float recoilSpeed = 10f;

    [Header("Shake Settings")]
    [SerializeField] private float shakeDuration = 0.3f;
    [SerializeField] private float shakeIntensity = 0.5f;

    private Vector3 originalPosition;
    private Quaternion originalRotation;
    private bool isShaking = false;

    void Start()
    {
        if (cameraTransform == null)
            cameraTransform = transform;

        originalPosition = cameraTransform.localPosition;
        originalRotation = cameraTransform.localRotation;
    }

    public void ApplyRecoil()
    {
        StartCoroutine(RecoilCoroutine());
    }

    IEnumerator RecoilCoroutine()
    {
        Vector3 recoilPos = originalPosition + new Vector3(0, recoilAmount * 0.3f, -recoilAmount);
        Quaternion recoilRot = originalRotation * Quaternion.Euler(-recoilAmount * 20f, 0, 0);

        float elapsed = 0f;
        float duration = 0.05f;

        // 반동
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            cameraTransform.localPosition = Vector3.Lerp(originalPosition, recoilPos, t);
            cameraTransform.localRotation = Quaternion.Lerp(originalRotation, recoilRot, t);

            yield return null;
        }

        elapsed = 0f;
        duration = 0.1f;

        // 복귀
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            cameraTransform.localPosition = Vector3.Lerp(recoilPos, originalPosition, t);
            cameraTransform.localRotation = Quaternion.Lerp(recoilRot, originalRotation, t);

            yield return null;
        }

        cameraTransform.localPosition = originalPosition;
        cameraTransform.localRotation = originalRotation;
    }

    public void Shake(float intensity = -1f, float duration = -1f)
    {
        if (isShaking) return;

        if (intensity < 0) intensity = shakeIntensity;
        if (duration < 0) duration = shakeDuration;

        StartCoroutine(ShakeCoroutine(intensity, duration));
    }

    IEnumerator ShakeCoroutine(float intensity, float duration)
    {
        isShaking = true;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = 1f - (elapsed / duration);

            float x = Random.Range(-1f, 1f) * intensity * t;
            float y = Random.Range(-1f, 1f) * intensity * t;

            cameraTransform.localPosition = originalPosition + new Vector3(x, y, 0);

            yield return null;
        }

        cameraTransform.localPosition = originalPosition;
        isShaking = false;
    }
}