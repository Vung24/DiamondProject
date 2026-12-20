using System.Collections;
using System.Collections.Generic;
using GameBase;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ComboTextController : MonoBehaviour
{
    private const int MilestoneCount = 10;

    [Header("Sprites (milestones 1-10)")]
    [SerializeField] private Sprite[] milestoneSprites = new Sprite[MilestoneCount];

    [Header("Voice (optional, milestones 1-10)")]
    [SerializeField] private SoundSO soundLibrary;
    [SerializeField, Range(0f, 1f)] private float voiceVolume = 1f;

    [Header("View")]
    [SerializeField] private RectTransform badgeRect;
    [SerializeField] private Image badgeImage;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private AudioSource voiceSource;

    [Header("Presentation")]
    [SerializeField, Min(0f)] private float enterDuration = 0.18f;
    [SerializeField, Min(0f)] private float visibleDuration = 0.7f;
    [SerializeField, Min(0f)] private float exitDuration = 0.22f;

    private Board board;
    private Vector2 displaySize;
    private Coroutine presentation;
    private readonly Queue<int> pendingMilestones = new Queue<int>();
    private int nextMilestone;

    private void Awake()
    {
        if (badgeRect == null || badgeImage == null || canvasGroup == null || voiceSource == null)
        {
            Debug.LogError("ComboTextController is missing view references.", this);
            enabled = false;
            return;
        }

        displaySize = badgeRect.sizeDelta;
    }

    private IEnumerator Start()
    {
        yield return null; 
        BindBoard();
    }

    private void OnEnable()
    {
        GameEvents.OnLevelStarted += ResetCombo;
        GameEvents.OnWin += HideAndUnbind;
        GameEvents.OnLose += HideAndUnbind;
        ResetCombo();
    }

    private void OnDisable()
    {
        GameEvents.OnLevelStarted -= ResetCombo;
        GameEvents.OnWin -= HideAndUnbind;
        GameEvents.OnLose -= HideAndUnbind;
        UnbindBoard();
        StopPresentation();
    }

    private void BindBoard()
    {
        var builder = LevelBoardBuilder.Current;
        var foundBoard = builder != null ? builder.Board : null;
        if (foundBoard == board) return;
        UnbindBoard();
        board = foundBoard;
        if (board != null) board.OnColorCompleted += HandleColorCompleted;
    }

    private void UnbindBoard()
    {
        if (board != null) board.OnColorCompleted -= HandleColorCompleted;
        board = null;
    }

    private void ResetCombo()
    {
        nextMilestone = 0;
        StopPresentation();
        if (isActiveAndEnabled) StartCoroutine(RebindNextFrame());
    }

    private void ResetCombo(string _) => ResetCombo();

    private IEnumerator RebindNextFrame()
    {
        yield return null;
        BindBoard();
    }

    private void HideAndUnbind()
    {
        StopPresentation();
        UnbindBoard();
    }

    private void HandleColorCompleted(ColorState _)
    {
        var index = nextMilestone;
        nextMilestone = (nextMilestone + 1) % MilestoneCount;
        pendingMilestones.Enqueue(index);
        if (presentation == null) presentation = StartCoroutine(PlayPendingMilestones());
    }

    private IEnumerator PlayPendingMilestones()
    {
        while (pendingMilestones.Count > 0)
        {
            while (InteractionLock.IsLocked) yield return null;
            yield return null;
            yield return PlayMilestone(pendingMilestones.Dequeue());
        }
        presentation = null;
    }

    private IEnumerator PlayMilestone(int index)
    {
        if (index < 0 || index >= milestoneSprites.Length || milestoneSprites[index] == null)
        {
            yield break;
        }

        badgeImage.sprite = milestoneSprites[index];
        badgeImage.SetNativeSize();
        FitInsideDisplayArea();
        canvasGroup.alpha = 0f;
        badgeRect.localScale = Vector3.one * 0.55f;
        badgeImage.gameObject.SetActive(true);

        var voice = soundLibrary != null ? soundLibrary.GetComboVoice(index) : null;
        if (voice != null && GamePrefs.SoundEnable)
            voiceSource.PlayOneShot(voice, voiceVolume);

        yield return Animate(0f, 1f, 0.55f, 1.08f, enterDuration);
        badgeRect.localScale = Vector3.one;
        canvasGroup.alpha = 1f;
        if (visibleDuration > 0f) yield return new WaitForSeconds(visibleDuration);
        yield return Animate(1f, 0f, 1f, 1.12f, exitDuration);

        badgeImage.gameObject.SetActive(false);
    }

    private IEnumerator Animate(float alphaFrom, float alphaTo, float scaleFrom, float scaleTo, float duration)
    {
        if (duration <= 0f)
        {
            canvasGroup.alpha = alphaTo;
            badgeRect.localScale = Vector3.one * scaleTo;
            yield break;
        }

        var elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            var t = Mathf.Clamp01(elapsed / duration);
            t = 1f - Mathf.Pow(1f - t, 3f);
            canvasGroup.alpha = Mathf.LerpUnclamped(alphaFrom, alphaTo, t);
            badgeRect.localScale = Vector3.one * Mathf.LerpUnclamped(scaleFrom, scaleTo, t);
            yield return null;
        }
    }

    private void FitInsideDisplayArea()
    {
        var spriteSize = badgeImage.sprite.rect.size;
        if (spriteSize.x <= 0f || spriteSize.y <= 0f) return;
        var scale = Mathf.Min(displaySize.x / spriteSize.x, displaySize.y / spriteSize.y, 1f);
        badgeRect.sizeDelta = spriteSize * scale;
    }

    private void StopPresentation()
    {
        if (presentation != null) StopCoroutine(presentation);
        presentation = null;
        pendingMilestones.Clear();
        if (voiceSource != null) voiceSource.Stop();
        if (badgeImage != null) badgeImage.gameObject.SetActive(false);
    }
}
