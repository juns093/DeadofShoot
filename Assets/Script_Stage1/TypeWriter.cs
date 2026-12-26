using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TypeWriter : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Text dialogueText;
    [SerializeField] private Text promptText; // F키 안내 텍스트

    [Header("대사 목록")]
    [TextArea(2, 5)]
    [SerializeField] private string[] dialogues;

    [Header("설정")]
    [SerializeField] private float typingSpeed = 0.05f;       // 한 글자당 대기 시간(초)
    [SerializeField] private float delayBetweenDialogues = 2f; // 대사 간 자동 넘김 딜레이(초)

    [Header("타이핑 효과음")]
    [SerializeField] private AudioClip typingSound;           // 타이핑 효과음
    [SerializeField] private float soundVolume = 0.5f;        // 효과음 볼륨 (0~1)

    [Header("스킵 허용 여부")]
    [Tooltip("체크 해제하면 좌클릭으로 스킵/다음 대사 넘기기가 되지 않음 (엔딩 컷씬 등에서 사용)")]
    [SerializeField] private bool allowSkip = true;

    [Header("시작 시 자동 재생 여부")]
    [Tooltip("체크하면 씬 시작(Start)과 동시에 dialogues[0]이 자동으로 재생됨. " +
             "엔딩 컷씬처럼 외부에서 원하는 타이밍에 직접 호출해야 하면 반드시 체크 해제할 것")]
    [SerializeField] private bool playOnStart = false;

    private int currentIndex = 0;
    private bool isTyping = false;
    private bool isWaitingDelay = false;
    private bool skipRequested = false;
    private Coroutine typingCoroutine;
    public static bool allFinished = false;
    private AudioSource audioSource;  // 효과음 재생용

    /// <summary>
    /// 타이핑이 진행 중인지 확인합니다.
    /// </summary>
    public bool IsTyping => isTyping;

    /// <summary>
    /// [수정] 초기화(리셋)는 반드시 Awake()에서 처리한다.
    /// Unity는 씬의 모든 오브젝트의 Awake()가 전부 끝난 뒤에야 Start()들을 호출하는 것을
    /// 보장하지만, 여러 오브젝트의 Start() 사이의 실행 순서는 보장하지 않는다.
    ///
    /// 예) CarEndingCutscene.Start()가 TypeWriter.Start()보다 먼저(같은 프레임에) 실행되면,
    /// CarEndingCutscene.Start() 내부에서 StartCoroutine(PlaySequence())가 첫 yield를 만나기
    /// 전까지 동기적으로 실행되면서 typeWriter.SetDialogues(...) -> ShowDialogue(0)까지
    /// 그 자리에서 즉시 실행되어 dialogueText에 첫 글자가 찍힐 수 있다.
    /// 그런데 그 직후에 TypeWriter.Start()가 실행되면서 "dialogueText.text = \"\";"로
    /// 방금 찍힌 글자를 그대로 지워버리는 문제가 있었다(그래서 "시작하자마자"인 경우에만
    /// 텍스트가 사라지거나 깨져 보였음). 리셋 로직을 Awake()로 옮기면 다른 스크립트의
    /// Start()가 실행되는 시점엔 이미 리셋이 끝나 있는 것이 보장되어 이 문제가 사라진다.
    /// </summary>
    void Awake()
    {
        // AudioSource 캐시 (없으면 생성)
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        if (dialogueText != null)
            dialogueText.text = "";

        if (promptText != null)
            promptText.gameObject.SetActive(false);
    }

    void Start()
    {
        // playOnStart가 체크되어 있을 때만 씬 시작과 동시에 자동 재생.
        // 체크 안 되어 있으면 아무것도 하지 않고 외부(ShowDialogue/PlaySingleLine/SetDialogues 호출)를 기다린다.
        if (playOnStart && dialogues != null && dialogues.Length > 0)
        {
            ShowDialogue(currentIndex);
        }
        else if (dialogues == null || dialogues.Length == 0)
        {
            allFinished = true;
        }
    }

    void Update()
    {
        if (!allowSkip) return; // 스킵이 꺼져있으면 아래 로직 전부 무시

        // 좌클릭으로 스킵
        if (Input.GetMouseButtonDown(0))
        {
            if (isTyping)
            {
                // 타이핑 중이면 즉시 전체 표시
                skipRequested = true;
            }
            else if (isWaitingDelay)
            {
                // 딜레이 대기 중이면 즉시 다음 대사로
                skipRequested = true;
            }
        }
    }

    /// <summary>
    /// 외부(컷씬 스크립트 등)에서 좌클릭 스킵 기능을 켜고 끌 수 있게 해줌
    /// </summary>
    public void SetSkipEnabled(bool enabled)
    {
        allowSkip = enabled;
    }

    /// <summary>
    /// 지정 인덱스의 대사를 한 글자씩 출력합니다. (dialogues 배열 기준, 끝나면 자동으로 다음 대사로 넘어감)
    /// </summary>
    public void ShowDialogue(int index)
    {
        if (dialogues == null || index < 0 || index >= dialogues.Length)
            return;

        currentIndex = index;

        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);

        typingCoroutine = StartCoroutine(TypeAndAdvance(dialogues[index]));
    }

    /// <summary>
    /// 대사 한 줄만 타이핑하고, 끝나면 다음 대사로 자동으로 넘어가지 않고 바로 완료 처리함.
    /// 엔딩 컷씬처럼 "이 한 줄만 보여주고 끝"인 경우에 사용.
    /// </summary>
    public void PlaySingleLine(string line)
    {
        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);

        allFinished = false;
        typingCoroutine = StartCoroutine(TypeSingleLineRoutine(line));
    }

    /// <summary>
    /// 외부에서 대사 배열을 세팅하고 처음부터 재생합니다.
    /// </summary>
    public void SetDialogues(string[] newDialogues)
    {
        dialogues = newDialogues;
        currentIndex = 0;
        allFinished = false;

        if (dialogueText != null)
            dialogueText.text = "";

        if (promptText != null)
            promptText.gameObject.SetActive(false);

        if (dialogues != null && dialogues.Length > 0)
            ShowDialogue(0);
        else
            allFinished = true;
    }

    /// <summary>
    /// 현재 대사가 마지막인지 확인합니다.
    /// </summary>
    public bool IsLastDialogue => dialogues == null || currentIndex >= dialogues.Length - 1;

    // ── 코루틴: 한 글자씩 출력 → 딜레이 → 자동 다음 대사 (배열 기반 재생용) ──
    private IEnumerator TypeAndAdvance(string fullText)
    {
        isTyping = true;
        isWaitingDelay = false;
        skipRequested = false;
        dialogueText.text = "";

        // 한 글자씩 출력
        foreach (char c in fullText)
        {
            if (skipRequested)
            {
                // 좌클릭 스킵: 전체 텍스트 즉시 표시
                dialogueText.text = fullText;
                break;
            }

            dialogueText.text += c;

            // 타이핑 효과음 재생 (공백 제외)
            if (!char.IsWhiteSpace(c))
            {
                PlayTypingSound();
            }

            yield return new WaitForSeconds(typingSpeed);
        }

        dialogueText.text = fullText;
        isTyping = false;

        // 딜레이 대기 (좌클릭으로 스킵 가능)
        isWaitingDelay = true;
        skipRequested = false;

        float elapsed = 0f;
        while (elapsed < delayBetweenDialogues)
        {
            if (skipRequested)
                break;

            elapsed += Time.deltaTime;
            yield return null;
        }

        isWaitingDelay = false;

        // 다음 대사로
        currentIndex++;
        if (currentIndex < dialogues.Length)
        {
            ShowDialogue(currentIndex);
        }
        else
        {
            OnAllDialoguesFinished();
        }
    }

    // ── 코루틴: 한 글자씩 출력만 하고, 끝나면 바로 완료 처리 (자동 다음 넘김 없음) ──
    private IEnumerator TypeSingleLineRoutine(string fullText)
    {
        isTyping = true;
        isWaitingDelay = false;
        skipRequested = false;
        dialogueText.text = "";

        foreach (char c in fullText)
        {
            if (skipRequested)
            {
                dialogueText.text = fullText;
                break;
            }

            dialogueText.text += c;

            if (!char.IsWhiteSpace(c))
            {
                PlayTypingSound();
            }

            yield return new WaitForSeconds(typingSpeed);
        }

        dialogueText.text = fullText;
        isTyping = false;

        // 다음 대사로 넘어가지 않고 여기서 바로 완료 처리
        allFinished = true;

        if (promptText != null)
            promptText.gameObject.SetActive(true);
    }

    // ── 타이핑 효과음 재생 ──
    private void PlayTypingSound()
    {
        if (audioSource != null && typingSound != null)
        {
            audioSource.PlayOneShot(typingSound, soundVolume);
        }
    }

    // ── 모든 대사 완료 시 호출 (배열 기반 재생 전용) ──
    private void OnAllDialoguesFinished()
    {
        allFinished = true;

        // [디버그] 원인 특정용 로그. 원인 확인 후 지워도 됨.
        Debug.Log($"[TypeWriter] OnAllDialoguesFinished 호출됨. promptText null 여부: {promptText == null}");

        // 안내 텍스트 켜기
        if (promptText != null)
        {
            promptText.gameObject.SetActive(true);

            // [디버그] activeSelf는 true인데 activeInHierarchy가 false면
            // promptText의 부모(Panel/Canvas 등)가 비활성화되어 있다는 뜻.
            Debug.Log($"[TypeWriter] promptText.activeSelf={promptText.gameObject.activeSelf}, " +
                      $"activeInHierarchy={promptText.gameObject.activeInHierarchy}");
        }

        Debug.Log("모든 대사가 끝났습니다. 이제 다음 씬으로 넘어갈 수 있습니다.");
    }
}