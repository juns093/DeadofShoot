using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 엔딩 컷씬: 카메라 샷 리스트를 순서대로 재생 (자유롭게 추가/순서 조정 가능) →
/// 원하는 샷 지점에서는 카메라 회전과 대사가 "동시에" 진행됨 (회전하는 도중에 대사가 나옴) →
/// 원하는 샷 지점에서 카메라 추적 정지(뒷모습) →
/// 즉시 검은 화면 전환 + THE END + 브금 동시 재생 (동시에 차/엔진음 정지) → 스타워즈 크레딧 스크롤
/// 
/// 컷씬 재생 중 언제든 ESC를 누르면 즉시 메인 화면(MainScene)으로 돌아감.
/// </summary>
public class CarEndingCutscene : MonoBehaviour
{
    [System.Serializable]
    public class CameraShot
    {
        [Tooltip("구분용 이름 (기능에는 영향 없음, Inspector에서 알아보기 쉬우라고 있는 것)")]
        public string shotName = "Shot";

        [Tooltip("카메라가 회전해서 바라볼 지점 (씬에 배치한 빈 오브젝트)")]
        public Transform lookPoint;

        [Tooltip("이전 샷이 끝난 뒤, 이 샷을 시작하기 전에 대기할 시간(초)")]
        public float delayBeforeShot = 0f;

        [Tooltip("카메라가 이 각도로 회전하는 데 걸리는 시간(초)")]
        public float rotateDuration = 0.4f;

        [Tooltip("체크하면: 이 샷으로 회전하기 전에 카메라를 자동차에서 분리(부모 해제)함 -> 카메라는 멈추고 차만 계속 앞으로 나아가는 뒷모습 연출이 만들어짐")]
        public bool unparentCameraBeforeShot = false;

        [Tooltip("체크하면: 카메라가 이 샷으로 회전을 시작하는 것과 동시에 대사 리스트(Ending Dialogue Lines)가 순서대로 재생됨. " +
                 "회전과 대사 둘 다 끝날 때까지 다음 샷으로 넘어가지 않음 (이때는 좌클릭으로 스킵 불가)")]
        public bool startDialogueAndWait = false;
    }

    [Header("Camera")]
    [Tooltip("실제로 회전시킬 카메라 (혹은 카메라 리그)")]
    [SerializeField] private Transform cameraTransform;

    [Header("Camera Shots (순서대로 재생됨, + 버튼으로 자유롭게 추가/삭제/순서 변경 가능)")]
    [SerializeField] private List<CameraShot> cameraShots = new List<CameraShot>();

    [Header("Dialogue")]
    [SerializeField] private TypeWriter typeWriter;
    [Tooltip("엔딩 컷씬에서 순서대로 보여줄 대사 목록. + 버튼으로 자유롭게 추가/삭제/순서 변경 가능. " +
             "startDialogueAndWait가 체크된 샷에 도달하면 이 리스트 전체가 카메라 회전과 동시에 순서대로 재생됨")]
    [TextArea(1, 3)]
    [SerializeField] private List<string> endingDialogueLines = new List<string>();

    [Header("Car")]
    [Tooltip("실제로 움직여야 하는 자동차 오브젝트")]
    [SerializeField] private Transform carTransform;
    [SerializeField] private float carMoveSpeed = 5f;
    [Tooltip("체크 해제하면 차가 움직이지 않음 (디버그용)")]
    [SerializeField] private bool moveCarDuringCutscene = true;

    [Header("Car Engine Sound")]
    [Tooltip("자동차 엔진음을 재생 중인 AudioSource. 엔딩 컷 시점에 자동으로 정지시킴")]
    [SerializeField] private AudioSource engineSource;

    [Header("모든 샷이 끝난 뒤 컷 전환까지 대기 시간")]
    [SerializeField] private float delayBeforeCut = 1f;

    [Header("Black Screen & THE END (즉시 전환, 페이드 없음)")]
    [SerializeField] private Image fadeImage; // 알파 1로 즉시 세팅해서 검은 화면으로 사용
    [SerializeField] private GameObject theEndText;

    [Header("Credits (스타워즈 크롤)")]
    [Tooltip("스크롤될 크레딧 텍스트가 담긴 RectTransform. 화면 아래쪽 밖에 미리 배치해둘 것")]
    [SerializeField] private RectTransform creditsRoot;
    [SerializeField] private float creditsScrollSpeed = 60f; // px/sec
    [SerializeField] private float delayBeforeCredits = 1f;

    [Header("BGM")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioClip endingBgm;
    [SerializeField] private float bgmVolume = 0.7f;

    [Header("ESC로 메인 화면 나가기")]
    [Tooltip("컷씬 재생 중 ESC를 누르면 돌아갈 메인 화면 씬 이름")]
    [SerializeField] private string mainSceneName = "MainScene";
    [Tooltip("체크 해제하면 ESC로 나가는 기능이 비활성화됨")]
    [SerializeField] private bool allowEscToMainMenu = true;

    private bool carShouldMove = true;
    private bool isExiting = false; // ESC로 나가는 중 중복 실행 방지

    void Start()
    {
        if (theEndText != null) theEndText.SetActive(false);
        if (fadeImage != null) fadeImage.gameObject.SetActive(false);

        StartCoroutine(PlaySequence());
    }

    void Update()
    {
        // 자동차를 매 프레임 앞으로 이동시킴 (엔딩 컷 전까지 계속 달림)
        if (moveCarDuringCutscene && carShouldMove && carTransform != null)
        {
            carTransform.position += carTransform.forward * carMoveSpeed * Time.deltaTime;
        }

        // ESC를 누르면 컷씬 진행 상황과 상관없이 즉시 메인 화면으로 이동
        if (allowEscToMainMenu && !isExiting && Input.GetKeyDown(KeyCode.Escape))
        {
            GoToMainMenu();
        }
    }

    void GoToMainMenu()
    {
        isExiting = true;
        StopAllCoroutines(); // 진행 중이던 카메라 회전/대사/크레딧 스크롤 등을 전부 중단
        SceneManager.LoadScene(mainSceneName);
    }

    IEnumerator PlaySequence()
    {
        // 리스트에 등록된 카메라 샷을 순서대로 재생
        foreach (CameraShot shot in cameraShots)
        {
            if (shot.delayBeforeShot > 0f)
            {
                yield return new WaitForSeconds(shot.delayBeforeShot);
            }

            if (shot.unparentCameraBeforeShot)
            {
                UnparentCamera();
            }

            // 회전을 먼저 "시작만" 시켜놓음 (yield로 기다리지 않고 바로 다음 줄로 진행)
            Coroutine rotateRoutine = StartCoroutine(RotateCameraTo(shot.lookPoint, shot.rotateDuration));

            if (shot.startDialogueAndWait)
            {
                // 회전이 진행되는 동안 동시에 대사도 시작
                Coroutine dialogueRoutine = StartCoroutine(PlayDialogueList());

                // 회전과 대사 둘 다 끝날 때까지 대기 (더 오래 걸리는 쪽 기준으로 자동으로 맞춰짐)
                yield return rotateRoutine;
                yield return dialogueRoutine;
            }
            else
            {
                // 대사가 없는 샷은 기존처럼 회전이 끝날 때까지만 대기
                yield return rotateRoutine;
            }
        }

        // 모든 샷이 끝난 뒤 잠깐 대기 (뒷모습 등 마지막 화면을 잠깐 보여줌)
        yield return new WaitForSeconds(delayBeforeCut);

        // 페이드 없이 즉시 검은 화면 + THE END + 브금 동시 재생 (+ 차/엔진음 정지)
        CutToBlackWithEnding();

        // 크레딧 스크롤 시작
        yield return new WaitForSeconds(delayBeforeCredits);
        StartCoroutine(ScrollCredits());
    }

    /// <summary>
    /// endingDialogueLines 리스트에 담긴 대사를 순서대로 전부 재생하고,
    /// 마지막 대사까지 다 끝날 때까지 대기한다. 재생 중에는 좌클릭 스킵을 막는다.
    /// </summary>
    IEnumerator PlayDialogueList()
    {
        if (typeWriter == null || endingDialogueLines == null || endingDialogueLines.Count == 0)
            yield break;

        typeWriter.SetSkipEnabled(false);              // 엔딩 대사는 좌클릭 스킵 불가
        typeWriter.SetDialogues(endingDialogueLines.ToArray()); // 리스트 전체를 순서대로 재생 (자동으로 다음 대사로 넘어감)
        yield return new WaitUntil(() => TypeWriter.allFinished); // 리스트의 마지막 대사까지 다 끝날 때까지 대기
        typeWriter.SetSkipEnabled(true);                // 원래대로 복구
    }

    IEnumerator RotateCameraTo(Transform lookPoint, float duration)
    {
        if (cameraTransform == null || lookPoint == null) yield break;

        Quaternion startRot = cameraTransform.rotation;
        Quaternion endRot = lookPoint.rotation;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, elapsed / duration);
            cameraTransform.rotation = Quaternion.Slerp(startRot, endRot, t);
            yield return null;
        }

        cameraTransform.rotation = endRot;
    }

    void UnparentCamera()
    {
        if (cameraTransform != null && cameraTransform.parent != null)
        {
            cameraTransform.SetParent(null, true); // worldPositionStays: true -> 순간 튀지 않음
        }
    }

    /// <summary>
    /// 페이드 없이 검은 화면 + THE END 텍스트 + 브금을 동시에 즉시 켜고,
    /// 동시에 자동차를 멈추고 엔진음을 끈다.
    /// </summary>
    void CutToBlackWithEnding()
    {
        // 차 정지 + 엔진음 정지
        carShouldMove = false;
        if (engineSource != null)
        {
            engineSource.Stop();
        }

        if (fadeImage != null)
        {
            fadeImage.gameObject.SetActive(true);
            Color c = fadeImage.color;
            c.a = 1f;
            fadeImage.color = c;
        }

        if (theEndText != null) theEndText.SetActive(true);

        PlayEndingBgm();
    }

    void PlayEndingBgm()
    {
        if (bgmSource == null || endingBgm == null) return;

        bgmSource.clip = endingBgm;
        bgmSource.loop = true;
        bgmSource.volume = bgmVolume;
        bgmSource.Play();
    }

    IEnumerator ScrollCredits()
    {
        if (creditsRoot == null) yield break;

        while (true)
        {
            creditsRoot.anchoredPosition += Vector2.up * creditsScrollSpeed * Time.deltaTime;
            yield return null;
        }
    }
}