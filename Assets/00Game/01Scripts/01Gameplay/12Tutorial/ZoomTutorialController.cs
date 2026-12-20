using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ZoomTutorialController : MonoBehaviour
{
    private const string ShownKey = "GameplayZoomTutorialShown";

    [Header("Trigger")]
    [SerializeField, Min(1)] private int tutorialLevel = 4;

    [Header("UI")]
    [SerializeField] private GameObject root;
    [SerializeField] private TextMeshProUGUI instructionText;
    [SerializeField] private RectTransform firstHand;
    [SerializeField] private RectTransform firstArrow;
    [SerializeField] private RectTransform secondArrow;
    [SerializeField] private string instruction = "Use two fingers to zoom";

    [Header("Frame animation")]
    [SerializeField] private Sprite[] handFrames = new Sprite[3];
    [SerializeField, Min(0.05f)] private float frameDuration = 0.22f;

    [Header("Arrow animation")]
    [SerializeField, Min(0f)] private float arrowTravelDistance = 28f;
    [SerializeField, Min(0.05f)] private float arrowMoveDuration = 0.88f;

    [Header("Required reference")]
    [SerializeField] private BoardPinchZoom boardZoom;

    private Image handImage;
    private Vector2 firstArrowStart;
    private Vector2 secondArrowStart;
    private bool zoomPerformed;
    private Coroutine routine;

    private void Awake()
    {
        if (root != null) root.SetActive(false);
        TutorialUiSpace.DisableRaycasts(firstHand);
        TutorialUiSpace.DisableRaycasts(firstArrow);
        TutorialUiSpace.DisableRaycasts(secondArrow);
        SetArrowsActive(false);
        if (firstHand != null) handImage = firstHand.GetComponent<Image>();
        if (firstArrow != null) firstArrowStart = firstArrow.anchoredPosition;
        if (secondArrow != null) secondArrowStart = secondArrow.anchoredPosition;
    }

    private void OnEnable()
    {
        GameEvents.OnLevelStarted += HandleLevelStarted;
        GameEvents.OnWin += Abort;
        GameEvents.OnLose += Abort;
        GameEvents.OnFailed += Abort;
    }

    private void OnDisable()
    {
        GameEvents.OnLevelStarted -= HandleLevelStarted;
        GameEvents.OnWin -= Abort;
        GameEvents.OnLose -= Abort;
        GameEvents.OnFailed -= Abort;
        DetachZoomListener();
    }

    private void HandleLevelStarted(string _)
    {
        if (GamePrefs.Level != tutorialLevel || IsShown || routine != null) return;
        routine = StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        while (InteractionLock.IsLocked) yield return null;
        yield return null;

        if (boardZoom == null)
        {
            Debug.LogError("ZoomTutorialController: BoardPinchZoom reference is required.", this);
            routine = null;
            yield break;
        }

        if (firstHand == null || handImage == null || !HasUsableFrames())
        {
            Debug.LogError("ZoomTutorialController: A hand and three frame sprites are required.", this);
            routine = null;
            yield break;
        }

        zoomPerformed = false;
        boardZoom.ZoomPerformed += HandleZoomPerformed;

        if (instructionText != null) instructionText.text = instruction;
        if (root != null) root.SetActive(true);
        firstHand.gameObject.SetActive(true);
        SetArrowsActive(true);
        ApplyArrowProgress(0f);

        var frameElapsed = 0f;
        var arrowElapsed = 0f;
        var frameIndex = 0;
        ApplyFrame(frameIndex);

        while (!zoomPerformed)
        {
            frameElapsed += Time.unscaledDeltaTime;
            if (frameElapsed >= Mathf.Max(0.05f, frameDuration))
            {
                frameElapsed = 0f;
                frameIndex = (frameIndex + 1) % 4;
                ApplyFrame(frameIndex == 3 ? 1 : frameIndex);
            }

            arrowElapsed += Time.unscaledDeltaTime;
            var arrowProgress = Mathf.Repeat(arrowElapsed / Mathf.Max(0.05f, arrowMoveDuration), 1f);
            ApplyArrowProgress(Mathf.SmoothStep(0f, 1f, arrowProgress));
            yield return null;
        }

        MarkShown();
        DetachZoomListener();
        Hide();
        routine = null;
    }

    private bool HasUsableFrames()
    {
        return handFrames != null && handFrames.Length >= 3
            && handFrames[0] != null && handFrames[1] != null && handFrames[2] != null;
    }

    private void ApplyFrame(int frameIndex)
    {
        if (handImage == null || !HasUsableFrames()) return;
        handImage.sprite = handFrames[Mathf.Clamp(frameIndex, 0, 2)];
    }

    private void HandleZoomPerformed() => zoomPerformed = true;

    private void ApplyArrowProgress(float progress)
    {
        MoveArrow(firstArrow, firstArrowStart, progress);
        MoveArrow(secondArrow, secondArrowStart, progress);
    }

    private void MoveArrow(RectTransform arrow, Vector2 start, float progress)
    {
        if (arrow == null) return;
        var direction = arrow.localRotation * Vector3.up;
        arrow.anchoredPosition = start + (Vector2)direction * (arrowTravelDistance * progress);
    }

    private void SetArrowsActive(bool active)
    {
        if (firstArrow != null) firstArrow.gameObject.SetActive(active);
        if (secondArrow != null) secondArrow.gameObject.SetActive(active);
    }

    private void DetachZoomListener()
    {
        if (boardZoom != null) boardZoom.ZoomPerformed -= HandleZoomPerformed;
    }

    private void Abort()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        DetachZoomListener();
        Hide();
    }

    private void Hide()
    {
        if (firstHand != null) firstHand.gameObject.SetActive(false);
        SetArrowsActive(false);
        if (root != null) root.SetActive(false);
    }

    public static bool IsShown => PlayerPrefs.GetInt(ShownKey, 0) == 1;

    private static void MarkShown()
    {
        PlayerPrefs.SetInt(ShownKey, 1);
        PlayerPrefs.Save();
    }

#if UNITY_EDITOR
    [ContextMenu("DEBUG: Reset zoom tutorial")]
    private void DebugResetTutorial()
    {
        PlayerPrefs.DeleteKey(ShownKey);
        PlayerPrefs.Save();
    }
#endif
}
