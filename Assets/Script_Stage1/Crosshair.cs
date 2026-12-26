using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 중앙에 표시되는 조준선(크로스헤어) UI 이미지를 관리.
/// crosshairImages 배열에 여러 스프라이트를 등록해두면 SetCrosshair(index)나
/// SetCrosshair(Sprite)로 원하는 조준선 모양으로 교체할 수 있습니다.
/// </summary>
public class Crosshair : MonoBehaviour
{
    [Header("References")]
    [Tooltip("화면 중앙에 표시할 UI Image (Canvas 하위, 앵커 중앙 고정 권장)")]
    [SerializeField] private Image crosshairImage;

    [Header("Crosshair Presets")]
    [Tooltip("교체 가능한 조준선 스프라이트 목록")]
    [SerializeField] private Sprite[] crosshairPresets;

    [SerializeField] private int defaultPresetIndex = 0;

    void Start()
    {
        if (crosshairImage == null)
        {
            crosshairImage = GetComponent<Image>();
        }

        if (crosshairPresets != null && crosshairPresets.Length > defaultPresetIndex)
        {
            SetCrosshair(defaultPresetIndex);
        }
    }

    /// <summary>
    /// 등록된 프리셋 인덱스로 조준선 이미지 교체
    /// </summary>
    public void SetCrosshair(int presetIndex)
    {
        if (crosshairPresets == null || presetIndex < 0 || presetIndex >= crosshairPresets.Length)
        {
            Debug.LogWarning("Crosshair: 잘못된 프리셋 인덱스입니다.");
            return;
        }

        SetCrosshair(crosshairPresets[presetIndex]);
    }

    /// <summary>
    /// 임의의 스프라이트로 조준선 이미지 직접 교체
    /// </summary>
    public void SetCrosshair(Sprite sprite)
    {
        if (crosshairImage == null) return;

        crosshairImage.sprite = sprite;
        crosshairImage.enabled = sprite != null;
    }

    /// <summary>
    /// 조준선 표시/숨김
    /// </summary>
    public void SetVisible(bool visible)
    {
        if (crosshairImage != null)
        {
            crosshairImage.enabled = visible;
        }
    }
}