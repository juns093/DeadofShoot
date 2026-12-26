using UnityEngine;
using UnityEngine.UI;  // Legacy Text 사용

public class AmmoUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Text ammoText;  // Legacy Text
    [SerializeField] private Text reloadText;  // Legacy Text

    [Header("Color Settings")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color lowAmmoColor = Color.yellow;
    [SerializeField] private Color emptyAmmoColor = Color.red;
    [SerializeField] private Color reloadColor = new Color(1f, 0.6f, 0f);  // Orange

    [Header("Low Ammo Threshold")]
    [SerializeField] private int lowAmmoThreshold = 2;

    private void Start()
    {
        // 재장전 텍스트 초기화
        if (reloadText != null)
        {
            reloadText.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 탄약 UI 업데이트
    /// </summary>
    public void UpdateAmmoDisplay(int currentAmmo, int maxAmmo)
    {
        if (ammoText == null)
        {
            Debug.LogWarning("Ammo Text가 할당되지 않았습니다!");
            return;
        }

        // 탄약 텍스트 업데이트
        ammoText.text = $"{currentAmmo} / {maxAmmo}";

        // 탄약 상태에 따라 색상 변경
        if (currentAmmo == 0)
        {
            ammoText.color = emptyAmmoColor;
        }
        else if (currentAmmo <= lowAmmoThreshold)
        {
            ammoText.color = lowAmmoColor;
        }
        else
        {
            ammoText.color = normalColor;
        }
    }

    /// <summary>
    /// 재장전 텍스트 표시
    /// </summary>
    public void ShowReloadText()
    {
        if (reloadText != null)
        {
            reloadText.gameObject.SetActive(true);
            reloadText.color = reloadColor;
        }
    }

    /// <summary>
    /// 재장전 텍스트 숨김
    /// </summary>
    public void HideReloadText()
    {
        if (reloadText != null)
        {
            reloadText.gameObject.SetActive(false);
        }
    }
}