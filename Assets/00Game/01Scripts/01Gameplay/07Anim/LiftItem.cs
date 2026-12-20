using System;
using UnityEngine;
using DG.Tweening;

public class LiftItem : MonoBehaviour
{
    [Header("Lift Settings")]
    [SerializeField] private float liftHeight = .3f;
    [SerializeField] private float liftDuration = .12f;
    [SerializeField] private Ease liftEase = Ease.OutQuad;

    [Header("Press Settings")]
    [SerializeField] private float pressScale = 0.8f;
    [SerializeField] private float pressDuration = 0.06f;

    [Header("Idle Float (khi đang được giữ)")]
    [SerializeField] private float idleBobAmplitude = 0.05f;
    [SerializeField] private float idleBobDuration = 0.9f;

    private Tween liftTween;
    private Tween idleTween;
    private Action transitionCompleted;
    private Vector3 liftedPosition;
    private Vector3 restLocalPosition;
    private bool isLifted;

    private void Awake() => UpdateRestPosition();

    private void OnDestroy() => KillTween();

    public void UpdateRestPosition()
    {
        restLocalPosition = transform.localPosition;
    }

    public void CancelLift()
    {
        KillTween();
        transform.localScale = Vector3.one;
        isLifted = false;
    }

    public void KillTween()
    {
        liftTween?.Kill();
        liftTween = null;
        idleTween?.Kill();
        idleTween = null;
    }

    public void ToggleLift(bool lift, Action onComplete = null)
    {
        if (lift == isLifted)
        {
            onComplete?.Invoke();
            return;
        }

        isLifted = lift;
        KillTween();
        transitionCompleted = onComplete;

        if (lift)
        {
            liftedPosition = restLocalPosition + Vector3.up * liftHeight;
            var seq = DOTween.Sequence();
            seq.Append(transform.DOScale(pressScale, pressDuration).SetEase(Ease.OutQuad));
            seq.Append(transform.DOLocalMove(liftedPosition, liftDuration).SetEase(liftEase));
            seq.Join(transform.DOScale(1f, liftDuration).SetEase(Ease.OutBack));
            seq.OnComplete(HandleLiftCompleted);
            liftTween = seq;
        }
        else
        {
            transform.DOScale(1f, liftDuration * 0.5f);
            liftTween = transform.DOLocalMove(restLocalPosition, liftDuration)
                .SetEase(liftEase)
                .OnComplete(HandleLowerCompleted);
        }
    }

    private void HandleLiftCompleted()
    {
        liftTween = null;
        StartIdleBob(liftedPosition);
        InvokeTransitionCompleted();
    }

    private void HandleLowerCompleted()
    {
        liftTween = null;
        InvokeTransitionCompleted();
    }

    private void InvokeTransitionCompleted()
    {
        var callback = transitionCompleted;
        transitionCompleted = null;
        callback?.Invoke();
    }

    private void StartIdleBob(Vector3 liftedPos)
    {
        if (idleBobAmplitude <= 0f) return;
        idleTween = transform.DOLocalMoveY(liftedPos.y + idleBobAmplitude, idleBobDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);
    }

}
