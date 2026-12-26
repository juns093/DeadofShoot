using UnityEngine;

/// <summary>
/// 버튼의 OnClick()에 연결해서 사용.
/// - PlayButton_Click(): 메뉴 UI를 숨기고, 자동차 인트로(CarIntro) 이동을 시작시킴.
///   실제 다음 씬 전환은 자동차가 waypoint에 도착했을 때 CarIntro가 처리한다.
/// - QuitButton_Click(): 게임 종료 (에디터에서는 플레이 모드 정지)
/// </summary>
public class ChangeScene_Button : MonoBehaviour
{
    [Header("Play Button")]
    [Tooltip("Play 버튼을 눌렀을 때 이동을 시작시킬 CarIntro")]
    [SerializeField] private CarIntro carIntro;
    [Tooltip("Play 버튼을 눌렀을 때 숨길 UI 루트 오브젝트 (메뉴 전체를 담고 있는 Panel/Canvas여야 함, 버튼 자기 자신 X)")]
    [SerializeField] private GameObject uiRoot;

    [Header("Sound Settings")]
    [Tooltip("버튼 클릭 시 재생할 사운드")]
    [SerializeField] private AudioClip clickSound;
    [Tooltip("사운드를 재생할 AudioSource 컴포넌트 (비워두면 PlayClipAtPoint로 임시 재생함)")]
    [SerializeField] private AudioSource audioSource;

    void Awake()
    {
        // 실수로 uiRoot에 버튼 자기 자신(혹은 이 스크립트가 붙은 오브젝트)을 연결한 경우 경고
        if (uiRoot == this.gameObject)
        {
            Debug.LogWarning("[ChangeScene_Button] uiRoot가 버튼 자기 자신으로 연결되어 있습니다! " +
                              "버튼이 속한 상위 Panel(모든 UI를 감싸는 부모 오브젝트)을 연결해야 UI 전체가 사라집니다.");
        }
    }

    /// <summary>
    /// Play 버튼 OnClick()에 연결
    /// </summary>
    public void PlayButton_Click()
    {
        PlayClickSound();

        if (uiRoot != null)
        {
            uiRoot.SetActive(false);
        }
        else
        {
            Debug.LogWarning("[ChangeScene_Button] uiRoot가 할당되지 않아 UI를 숨길 수 없습니다. 인스펙터에서 연결해주세요.");
        }

        if (carIntro != null)
        {
            carIntro.StartDriving();
        }
        else
        {
            Debug.LogWarning("[ChangeScene_Button] carIntro가 할당되지 않아 자동차가 움직이지 않습니다. 인스펙터에서 연결해주세요.");
        }
    }

    /// <summary>
    /// Quit 버튼 OnClick()에 연결
    /// </summary>
    public void QuitButton_Click()
    {
        PlayClickSound();

        Debug.Log("[ChangeScene_Button] 게임을 종료합니다.");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void PlayClickSound()
    {
        if (clickSound != null)
        {
            if (audioSource != null && audioSource.gameObject.activeInHierarchy)
            {
                audioSource.PlayOneShot(clickSound);
            }
            else
            {
                // UI가 꺼지면서 AudioSource가 비활성화되어 소리가 끊기는 것을 방지
                AudioSource.PlayClipAtPoint(clickSound, Camera.main != null ? Camera.main.transform.position : transform.position);
            }
        }
    }
}