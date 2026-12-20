using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using DongA.UI;



public class LosePopup : PopupBase
{
    [SerializeField] private Button retryButton;
    [SerializeField] private Button homeButton;
    [SerializeField] private UnityEvent onRetry;
    [SerializeField] private UnityEvent onHome;

    [Header("Reveal sequence")]
    [Tooltip("The cat illustration shown before the rest of the lose UI.")]
    [SerializeField] private GameObject firstRevealCat;
    [SerializeField, Min(0f)] private float remainingContentDelay = 2.5f;
    [SerializeField, Min(0f)] private float contentRevealStagger = 0.18f;

    private bool isChallengeFailure;
    private Tween revealTween;
    private readonly List<GameObject> delayedContent = new List<GameObject>();
    private readonly List<bool> delayedContentActiveStates = new List<bool>();

    protected override void Awake()
    {
        base.Awake();
        if (retryButton != null) retryButton.onClick.AddListener(HandleRetry);
        if (homeButton != null) homeButton.onClick.AddListener(HandleHome);
    }

    protected override void OnDestroy()
    {
        revealTween?.Kill();
        base.OnDestroy();
        if (retryButton != null) retryButton.onClick.RemoveListener(HandleRetry);
        if (homeButton != null) homeButton.onClick.RemoveListener(HandleHome);
    }


    protected override void OnShown()
    {
        base.OnShown();
        GameBase.SoundManager.Instance?.PlayLoseSound();
        isChallengeFailure = ChallengeManager.IsChallengeSessionActive || HeartSystem.InChallengeLevel;
        HeartSystem.FailLevel();
        if (homeButton != null)
            homeButton.interactable = isChallengeFailure ||
                                      GameManager.Instance == null ||
                                      GameManager.Instance.CanGoHome;
        BeginRevealSequence();
    }

    private void BeginRevealSequence()
    {
        revealTween?.Kill();
        RestoreDelayedContent();

        delayedContent.Clear();
        delayedContentActiveStates.Clear();
        if (panel != null && firstRevealCat != null)
        {
            firstRevealCat.SetActive(true);
            for (var i = 0; i < panel.childCount; i++)
            {
                var child = panel.GetChild(i).gameObject;
                if (child == firstRevealCat) continue;
                delayedContent.Add(child);
            }

            delayedContent.Sort(CompareContentVerticalPosition);
            foreach (var child in delayedContent)
            {
                delayedContentActiveStates.Add(child.activeSelf);
                child.SetActive(false);
            }
        }

        if (remainingContentDelay <= 0f || delayedContent.Count == 0)
        {
            RevealRemainingContent();
            return;
        }

        revealTween = DOVirtual.DelayedCall(
                remainingContentDelay,
                RevealRemainingContent,
                ignoreTimeScale: true)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }

    private void RevealRemainingContent()
    {
        revealTween?.Kill();

        if (delayedContent.Count == 0)
        {
            FinishContentReveal();
            return;
        }

        var sequence = DOTween.Sequence().SetUpdate(true);
        for (var i = 0; i < delayedContent.Count; i++)
        {
            sequence.AppendCallback(new ContentRevealHandler(this, i).Invoke);
            if (contentRevealStagger > 0f)
                sequence.AppendInterval(contentRevealStagger);
        }
        sequence.OnComplete(FinishContentReveal);
        revealTween = sequence.SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }

    private static int CompareContentVerticalPosition(GameObject left, GameObject right)
    {
        return GetAnchoredY(right).CompareTo(GetAnchoredY(left));
    }

    private void RevealContentAt(int index)
    {
        if (index < 0 || index >= delayedContent.Count) return;
        var content = delayedContent[index];
        if (content != null)
            content.SetActive(index < delayedContentActiveStates.Count
                && delayedContentActiveStates[index]);
    }

    private void FinishContentReveal()
    {
        revealTween = null;
        delayedContent.Clear();
        delayedContentActiveStates.Clear();
    }

    private static float GetAnchoredY(GameObject content)
    {
        return content != null && content.transform is RectTransform rect
            ? rect.anchoredPosition.y
            : 0f;
    }

    private void RestoreDelayedContent()
    {
        for (var i = 0; i < delayedContent.Count; i++)
        {
            var content = delayedContent[i];
            if (content != null)
                content.SetActive(i < delayedContentActiveStates.Count && delayedContentActiveStates[i]);
        }
        delayedContent.Clear();
        delayedContentActiveStates.Clear();
        revealTween = null;
    }

    protected override void OnHidden()
    {
        revealTween?.Kill();
        revealTween = null;
        RestoreDelayedContent();
    }

    protected override void OnCloseClicked()
    {
        HandleHome();
    }

    private sealed class ContentRevealHandler
    {
        private readonly LosePopup popup;
        private readonly int contentIndex;

        public ContentRevealHandler(LosePopup popup, int contentIndex)
        {
            this.popup = popup;
            this.contentIndex = contentIndex;
        }

        public void Invoke()
        {
            popup.RevealContentAt(contentIndex);
        }
    }


    private void HandleRetry()
    {
        if (isChallengeFailure)
        {
            ReturnToChallengeTab();
            return;
        }

        Hide();
        onRetry?.Invoke();
        GameManager.GetOrCreate().Replay();
    }
    private void HandleHome()
    {
        if (isChallengeFailure)
        {
            ReturnToChallengeTab();
            return;
        }

        Hide();
        onHome?.Invoke();
        GameManager.GetOrCreate()?.GoHome();
    }

    private void ReturnToChallengeTab()
    {
        TabManager.LastActiveTab = TabType.Challenge;
        Hide();
        GameManager.GetOrCreate()?.GoHome();
    }
}
