using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// 화면 전체를 검은색으로 Fade In/Out 시키는 재사용 가능한 컴포넌트.
/// Canvas 하위의 풀스크린 검은 Image를 연결해서 사용.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    [SerializeField] private Image fadeImage;

    /// <summary>
    /// 알파값을 0 -> 1로 fadeDuration에 걸쳐 서서히 어둡게 만든다.
    /// </summary>
    public IEnumerator FadeOut(float fadeDuration)
    {
        if (fadeImage == null)
        {
            Debug.LogWarning("[ScreenFader] fadeImage가 할당되지 않아 페이드 없이 진행합니다.");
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