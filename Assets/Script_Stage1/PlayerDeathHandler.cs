using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>
/// 플레이어 사망 연출 담당:
/// 1) 조작(이동/시점) + CharacterController 즉시 완전 차단
/// 2) 카메라가 바닥 쪽으로 낮아지며 옆으로 기울어져 "쓰러지는" 연출
/// 3) 화면을 검은색으로 Fade Out
/// 4) 메인 메뉴 씬으로 전환
/// PlayerHealth.Die()에서 호출한다.
/// </summary>
public class PlayerDeathHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Image fadeImage;

    [Header("Fall Down Settings")]
    [SerializeField] private float fallDuration = 1f;
    [Tooltip("카메라가 쓰러지며 기울어지는 각도 (Z축)")]
    [SerializeField] private float fallCameraTiltAngle = 80f;
    [Tooltip("쓰러지면서 카메라 높이가 낮아지는 정도 (로컬 Y 기준 하강량)")]
    [SerializeField] private float fallHeightDrop = 1.2f;

    [Header("Fade Settings")]
    [SerializeField] private float fadeDelay = 0.3f;
    [SerializeField] private float fadeDuration = 1.5f;

    [Header("Scene Transition")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private bool isDeathSequenceStarted = false;

    void Awake()
    {
        if (playerController == null)
        {
            playerController = GetComponent<PlayerController>();
        }

        if (playerController == null)
        {
            Debug.LogWarning("[PlayerDeathHandler] PlayerController를 찾지 못했습니다. " +
                              "이 컴포넌트는 반드시 플레이어(PlayerController가 붙은) 오브젝트에 있어야 합니다.");
        }

        if (cameraTransform == null)
        {
            cameraTransform = playerController != null ? playerController.CameraTransform : null;
        }

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    public void StartDeathSequence()
    {
        if (isDeathSequenceStarted) return;
        isDeathSequenceStarted = true;

        StartCoroutine(DeathSequence());
    }

    IEnumerator DeathSequence()
    {
        // 1) 조작 + CharacterController 즉시 완전 차단 (이동이 계속되는 버그의 핵심 원인)
        if (playerController != null)
        {
            playerController.SetControlEnabled(false);
        }

        // 2) 쓰러지는 연출
        yield return StartCoroutine(FallDown());

        // 3) 페이드 아웃
        yield return new WaitForSeconds(fadeDelay);
        yield return StartCoroutine(FadeToBlack());

        // 4) 메인 메뉴 씬 전환
        SceneManager.LoadScene(mainMenuSceneName);
    }

    IEnumerator FallDown()
    {
        if (cameraTransform == null) yield break;

        Quaternion startRot = cameraTransform.localRotation;
        Quaternion endRot = startRot * Quaternion.Euler(0f, 0f, fallCameraTiltAngle);

        Vector3 startLocalPos = cameraTransform.localPosition;
        Vector3 endLocalPos = startLocalPos + new Vector3(0f, -fallHeightDrop, 0f);

        float elapsed = 0f;
        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallDuration);
            t = 1f - Mathf.Pow(1f - t, 2f); // ease-out

            cameraTransform.localRotation = Quaternion.Slerp(startRot, endRot, t);
            cameraTransform.localPosition = Vector3.Lerp(startLocalPos, endLocalPos, t);
            yield return null;
        }

        cameraTransform.localRotation = endRot;
        cameraTransform.localPosition = endLocalPos;
    }

    IEnumerator FadeToBlack()
    {
        if (fadeImage == null)
        {
            Debug.LogWarning("[PlayerDeathHandler] fadeImage가 할당되지 않아 페이드 연출 없이 바로 씬을 전환합니다.");
            yield break;
        }

        fadeImage.gameObject.SetActive(true);

        Color color = fadeImage.color;
        float startAlpha = color.a;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            color.a = Mathf.Lerp(startAlpha, 1f, Mathf.Clamp01(elapsed / fadeDuration));
            fadeImage.color = color;
            yield return null;
        }

        color.a = 1f;
        fadeImage.color = color;
    }
}