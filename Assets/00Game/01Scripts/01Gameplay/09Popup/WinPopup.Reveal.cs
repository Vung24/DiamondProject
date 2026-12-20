using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public partial class WinPopup
{
    [Header("Reveal sequence")]
    [SerializeField] private GameObject wellDoneContent;
    [SerializeField] private GameObject rewardContent;
    [SerializeField] private GameObject rewardCoinContent;
    [Tooltip("How long the completed image stays on screen before Well Done appears.")]
    [SerializeField, Min(0f)] private float remainingContentDelay = 0.7f;
    [SerializeField, Min(0f)] private float contentRevealStagger = 0.18f;
    [SerializeField, Min(0.01f)] private float contentRevealDuration = 0.38f;
    [SerializeField, Range(0.1f, 1f)] private float contentRevealFromScale = 0.82f;
    [SerializeField] private Ease contentRevealEase = Ease.OutBack;
    [Tooltip("Optional fireworks played while only the completed image is visible.")]
    [SerializeField] private GameObject imageRevealFireworksPrefab;
    [SerializeField] private Transform imageRevealFireworksParent;
    [SerializeField, Min(0f)] private float imageRevealFireworksLifetime = 3f;

    [Header("VFX")]
    [SerializeField] private GameObject confettiVfxPrefab;
    [SerializeField] private Transform confettiParent;
    [SerializeField] private float confettiLifetime = 3f;

    private Tween revealTween;
    private GameObject firstRevealContent;
    private readonly List<GameObject> delayedContent = new List<GameObject>();
    private readonly List<bool> delayedContentActiveStates = new List<bool>();
    private readonly Dictionary<Transform, Vector3> revealOriginalScales = new();
    private readonly Dictionary<CanvasGroup, float> revealOriginalAlphas = new();

    private void BeginRevealSequence(GameObject boardObject)
    {
        revealTween?.Kill();
        RestoreDelayedContent();
        firstRevealContent = boardObject;
        delayedContent.Clear();
        delayedContentActiveStates.Clear();

        if (panel != null)
        {
            for (var i = 0; i < panel.childCount; i++)
            {
                var child = panel.GetChild(i).gameObject;
                if (child == firstRevealContent) continue;
                delayedContent.Add(child);
            }

            foreach (var child in delayedContent)
            {
                delayedContentActiveStates.Add(child.activeSelf);
                PrepareForReveal(child);
            }
        }

        PrepareForReveal(firstRevealContent);
        SetRevealActive(firstRevealContent, true);
        PlayImageRevealFireworks();
        RevealRemainingContent();
    }

    private void StopRevealSequence()
    {
        revealTween?.Kill();
        revealTween = null;
        RestoreDelayedContent();
        firstRevealContent = null;
    }

    private void PlayImageRevealFireworks()
    {
        if (imageRevealFireworksPrefab == null) return;
        var parent = imageRevealFireworksParent != null ? imageRevealFireworksParent : transform;
        ItemVfxPool.PlayAtWorldPosition(
            imageRevealFireworksPrefab, parent, parent.position, 1f, imageRevealFireworksLifetime);
    }

    private void RevealRemainingContent()
    {
        revealTween?.Kill();
        var sequence = DOTween.Sequence().SetUpdate(true);
        AppendReveal(sequence, firstRevealContent);
        if (remainingContentDelay > 0f) sequence.AppendInterval(remainingContentDelay);

        AppendReveal(sequence, wellDoneContent);
        AppendStagger(sequence);
        AppendStagger(sequence);
        sequence.AppendCallback(PlayConfetti);
        AppendRevealTogether(sequence, rewardContent, rewardCoinContent);
        sequence.AppendCallback(ScheduleRewardAnimation);
        AppendStagger(sequence);

        foreach (var content in delayedContent)
        {
            if (!IsOrderedRevealContent(content)) AppendReveal(sequence, content);
        }

        AppendReveal(sequence, nextButton != null ? nextButton.gameObject : null);
        sequence.AppendCallback(EnableNextButton);
        sequence.OnComplete(FinishContentReveal);
        revealTween = sequence.SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }

    private void EnableNextButton()
    {
        if (nextButton != null) nextButton.interactable = true;
    }

    private void AppendReveal(Sequence sequence, GameObject content)
    {
        if (sequence == null || content == null || !WasOriginallyActive(content)) return;
        var group = content.GetComponent<CanvasGroup>();
        sequence.AppendCallback(new RevealActivation(this, content).Invoke);
        sequence.Append(content.transform.DOScale(
                revealOriginalScales[content.transform], contentRevealDuration)
            .SetEase(contentRevealEase));
        if (group != null)
            sequence.Join(group.DOFade(revealOriginalAlphas[group], contentRevealDuration)
                .SetEase(Ease.OutQuad));
    }

    private void AppendRevealTogether(Sequence sequence, params GameObject[] contents)
    {
        var startTime = sequence.Duration();
        var hasContent = false;
        foreach (var content in contents)
        {
            if (content == null || !WasOriginallyActive(content)) continue;
            hasContent = true;
            var group = content.GetComponent<CanvasGroup>();
            sequence.InsertCallback(startTime, new RevealActivation(this, content).Invoke);
            sequence.Insert(startTime, content.transform.DOScale(
                    revealOriginalScales[content.transform], contentRevealDuration)
                .SetEase(contentRevealEase));
            if (group != null)
                sequence.Insert(startTime, group.DOFade(
                        revealOriginalAlphas[group], contentRevealDuration)
                    .SetEase(Ease.OutQuad));
        }
        if (hasContent) sequence.AppendInterval(contentRevealDuration);
    }

    private sealed class RevealActivation
    {
        private readonly WinPopup popup;
        private readonly GameObject content;

        public RevealActivation(WinPopup popup, GameObject content)
        {
            this.popup = popup;
            this.content = content;
        }

        public void Invoke() => popup.SetRevealActive(content, true);
    }

    private void AppendStagger(Sequence sequence)
    {
        if (contentRevealStagger > 0f) sequence.AppendInterval(contentRevealStagger);
    }

    private void FinishContentReveal()
    {
        revealTween = null;
        delayedContent.Clear();
        delayedContentActiveStates.Clear();
    }

    private void RestoreDelayedContent()
    {
        for (var i = 0; i < delayedContent.Count; i++)
        {
            var content = delayedContent[i];
            if (content == null) continue;
            RestoreRevealVisual(content);
            content.SetActive(i < delayedContentActiveStates.Count && delayedContentActiveStates[i]);
        }
        RestoreRevealVisual(firstRevealContent);
        delayedContent.Clear();
        delayedContentActiveStates.Clear();
        revealOriginalScales.Clear();
        revealOriginalAlphas.Clear();
    }

    private void PrepareForReveal(GameObject content)
    {
        if (content == null) return;
        if (!revealOriginalScales.ContainsKey(content.transform))
            revealOriginalScales.Add(content.transform, content.transform.localScale);

        var group = content.GetComponent<CanvasGroup>();
        if (group == null && content.transform is RectTransform)
            group = content.AddComponent<CanvasGroup>();
        if (group != null && !revealOriginalAlphas.ContainsKey(group))
            revealOriginalAlphas.Add(group, group.alpha);

        content.transform.localScale = revealOriginalScales[content.transform] * contentRevealFromScale;
        if (group != null) group.alpha = 0f;
        content.SetActive(false);
    }

    private void RestoreRevealVisual(GameObject content)
    {
        if (content == null) return;
        content.transform.DOKill();
        if (revealOriginalScales.TryGetValue(content.transform, out var scale))
            content.transform.localScale = scale;
        var group = content.GetComponent<CanvasGroup>();
        if (group == null) return;
        group.DOKill();
        if (revealOriginalAlphas.TryGetValue(group, out var alpha)) group.alpha = alpha;
    }

    private void SetRevealActive(GameObject content, bool active)
    {
        if (content != null) content.SetActive(active && WasOriginallyActive(content));
    }

    private bool WasOriginallyActive(GameObject content)
    {
        if (content == firstRevealContent) return true;
        var index = delayedContent.IndexOf(content);
        return index < 0 ||
               (index < delayedContentActiveStates.Count && delayedContentActiveStates[index]);
    }

    private bool IsOrderedRevealContent(GameObject content)
    {
        return content == wellDoneContent ||
               content == rewardContent || content == rewardCoinContent ||
               (nextButton != null && content == nextButton.gameObject);
    }

    private void PlayConfetti()
    {
        if (confettiVfxPrefab == null) return;
        var parent = confettiParent != null ? confettiParent : transform;
        ItemVfxPool.PlayAtWorldPosition(
            confettiVfxPrefab, parent, parent.position, 1f, confettiLifetime);
    }
}
