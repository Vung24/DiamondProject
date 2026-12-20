using System;
using DG.Tweening;
using UnityEngine;

public class ItemFlyAnim : MonoBehaviour
{
    private const float DescentMidpointProgress = 0.75f;

    [Header("Flight")]
    [Tooltip("Travel speed measured in gem heights per second.")]
    [SerializeField, Min(0.01f)] private float flySpeed = 20f;
    [SerializeField] private Ease flyEase = Ease.OutQuad;
    [Tooltip("Tray-to-board uses a clean handoff without pre-impact stretch/pop.")]
    [SerializeField] private bool useImpactResponseDuringFlight;
    [Tooltip("Arc height as a fraction of travel distance.")]
    [SerializeField, Range(0f, 0.5f)] private float flyArcDistanceFactor = 0.22f;
    [Tooltip("Maximum height reached above the direct path, in local units.")]
    [SerializeField, Min(0f)] private float flyArcHeight = 0.55f;
    [SerializeField, Min(1f)] private float departScale = 1.15f;
    [SerializeField, Range(0.5f, 1f)] private float preImpactStretchX = 0.94f;
    [SerializeField, Range(1f, 1.5f)] private float preImpactStretchY = 1.08f;

    [Header("Land pop")]
    [Tooltip("Uniform contact scale. Keeping both axes equal prevents the landed item looking flattened.")]
    [SerializeField, Range(1f, 1.2f)] private float landPopScale = 1.06f;
    [SerializeField, Min(0.01f)] private float landSettleDuration = 0.18f;
    [SerializeField] private Ease landSettleEase = Ease.OutBack;

    [Header("Completion bounce")]
    [Tooltip("How high a gem rises when the completion wave reaches it, in local units.")]
    [SerializeField, Min(0f)] private float completionBounceHeight = 0.22f;
    [SerializeField, Min(0.02f)] private float completionBounceDuration = 0.32f;

    private Tween flightTween;
    private Tween landTween;
    private Tween completionBounceTween;
    private Vector3 completionBounceOrigin;
    private int landStartFrame = -1;
    private SpriteRenderer referenceRenderer;

    public float FlySpeed => Mathf.Max(0.01f, flySpeed);
    public bool IsFlying => flightTween != null && flightTween.IsActive();

    private void Awake() => referenceRenderer = GetComponent<SpriteRenderer>();

    public void StopImmediate()
    {
        KillOwnedTweens();
        transform.localScale = Vector3.one;
    }

    public void PlayFlyTo(
        Vector3 targetLocalPos,
        float delay = 0f,
        Action onArrive = null,
        float durationScale = 1f,
        Action onDescentMidpoint = null)
    {
        KillOwnedTweens();
        transform.localScale = Vector3.one;

        var startLocalPos = transform.localPosition;
        var delta = targetLocalPos - startLocalPos;
        var planarDistance = new Vector2(delta.x, delta.y).magnitude;
        var duration = TravelDuration(planarDistance, durationScale);
        var arcHeight = Mathf.Min(
            Mathf.Max(0f, flyArcHeight),
            planarDistance * Mathf.Max(0f, flyArcDistanceFactor));
        var controlLocalPos = (startLocalPos + targetLocalPos) * 0.5f
            + Vector3.up * (arcHeight * 2f);

        var context = new FlightTweenContext(
            this,
            startLocalPos,
            controlLocalPos,
            targetLocalPos,
            onArrive,
            onDescentMidpoint);
        var ownedFlight = DOVirtual.Float(0f, 1f, duration, context.Update)
            .SetEase(Ease.Linear)
            .SetDelay(Mathf.Max(0f, delay))
            .SetTarget(this)
            .OnComplete(context.Complete);
        context.Tween = ownedFlight;
        flightTween = ownedFlight;
    }

    private void UpdateFlight(FlightTweenContext context, float rawProgress)
    {
        if (flightTween != context.Tween) return;

        var moveProgress = DOVirtual.EasedValue(0f, 1f, rawProgress, flyEase);
        transform.localPosition = ItemFlyMotion.EvaluateQuadraticBezier(
            context.StartLocalPosition,
            context.ControlLocalPosition,
            context.TargetLocalPosition,
            moveProgress);
        transform.localScale = EvaluateFlightScale(rawProgress);

        if (!context.DescentFeedbackPlayed && rawProgress >= DescentMidpointProgress)
        {
            context.DescentFeedbackPlayed = true;
            context.InvokeDescentMidpoint();
        }
    }

    private void CompleteFlight(FlightTweenContext context)
    {
        if (flightTween != context.Tween) return;

        flightTween = null;
        transform.localPosition = context.TargetLocalPosition;
        if (useImpactResponseDuringFlight)
        {
            transform.localScale = LandingPop();
            StartLandSettle();
        }
        else
        {
            transform.localScale = Vector3.one;
        }

        context.InvokeArrival();
    }

    private float TravelDuration(float localDistance, float durationScale)
    {
        var gemHeight = 1f;
        if (referenceRenderer != null && transform.parent != null)
        {
            var worldHeight = referenceRenderer.bounds.size.y;
            gemHeight = transform.parent
                .InverseTransformVector(Vector3.up * worldHeight)
                .magnitude;
        }

        var distanceInGemHeights = localDistance / Mathf.Max(0.0001f, gemHeight);
        return Mathf.Max(
            0.01f,
            distanceInGemHeights / FlySpeed * Mathf.Max(0.01f, durationScale));
    }

    public void PlayLandPunch()
    {
        if (IsFlying) return;

        KillLandTween();
        transform.localScale = LandingPop();
        StartLandSettle();
    }

    public void PlayCompletionBounce()
    {
        if (IsFlying || completionBounceHeight <= 0f) return;

        KillCompletionBounce(true);
        completionBounceOrigin = transform.localPosition;

        var halfDuration = Mathf.Max(0.01f, completionBounceDuration * 0.5f);
        var sequence = DOTween.Sequence()
            .SetTarget(this)
            .SetUpdate(true);
        sequence.Append(transform
            .DOLocalMoveY(completionBounceOrigin.y + completionBounceHeight, halfDuration)
            .SetEase(Ease.OutQuad));
        sequence.Append(transform
            .DOLocalMoveY(completionBounceOrigin.y, halfDuration)
            .SetEase(Ease.InQuad));
        sequence.OnComplete(HandleCompletionBounceCompleted);
        completionBounceTween = sequence;
    }

    private void HandleCompletionBounceCompleted()
    {
        completionBounceTween = null;
        transform.localPosition = completionBounceOrigin;
    }

    public void StopLandSettle()
    {
        KillLandTween();
        transform.localScale = Vector3.one;
    }

    private void LateUpdate()
    {
        if (landStartFrame != Time.frameCount) return;
        if (landTween == null || !landTween.IsActive()) return;
        landTween.Goto(0f, false);
        transform.localScale = LandingPop();
        landStartFrame = -1;
    }

    private Vector3 EvaluateFlightScale(float progress)
        => ItemFlyMotion.EvaluateScale(
            progress,
            departScale,
            useImpactResponseDuringFlight
                ? new Vector2(preImpactStretchX, preImpactStretchY)
                : Vector2.one,
            useImpactResponseDuringFlight ? landPopScale : 1f);

    private void StartLandSettle()
    {
        KillLandTween();

        landTween = transform
            .DOScale(Vector3.one, Mathf.Max(0.01f, landSettleDuration))
            .SetEase(landSettleEase)
            .SetTarget(this)
            .OnComplete(HandleLandSettleCompleted);
        landStartFrame = Time.frameCount;
    }

    private void HandleLandSettleCompleted()
    {
        landTween = null;
        landStartFrame = -1;
        transform.localScale = Vector3.one;
    }

    private Vector3 LandingPop()
    {
        var scale = Mathf.Clamp(landPopScale, 1f, 1.2f);
        return new Vector3(scale, scale, 1f);
    }

    private void KillOwnedTweens()
    {
        if (flightTween != null)
        {
            flightTween.Kill();
            flightTween = null;
        }

        KillLandTween();
        KillCompletionBounce(true);
    }

    private void KillLandTween()
    {
        landStartFrame = -1;
        if (landTween == null) return;
        landTween.Kill();
        landTween = null;
    }

    private void KillCompletionBounce(bool restorePosition)
    {
        if (completionBounceTween == null) return;
        completionBounceTween.Kill();
        completionBounceTween = null;
        if (restorePosition) transform.localPosition = completionBounceOrigin;
    }

    private void OnDestroy() => StopImmediate();

    private sealed class FlightTweenContext
    {
        private readonly ItemFlyAnim owner;
        private readonly Action onArrive;
        private readonly Action onDescentMidpoint;

        public readonly Vector3 StartLocalPosition;
        public readonly Vector3 ControlLocalPosition;
        public readonly Vector3 TargetLocalPosition;

        public Tween Tween { get; set; }
        public bool DescentFeedbackPlayed { get; set; }

        public FlightTweenContext(
            ItemFlyAnim owner,
            Vector3 startLocalPosition,
            Vector3 controlLocalPosition,
            Vector3 targetLocalPosition,
            Action onArrive,
            Action onDescentMidpoint)
        {
            this.owner = owner;
            StartLocalPosition = startLocalPosition;
            ControlLocalPosition = controlLocalPosition;
            TargetLocalPosition = targetLocalPosition;
            this.onArrive = onArrive;
            this.onDescentMidpoint = onDescentMidpoint;
        }

        public void Update(float progress)
        {
            owner.UpdateFlight(this, progress);
        }

        public void Complete()
        {
            owner.CompleteFlight(this);
        }

        public void InvokeArrival()
        {
            onArrive?.Invoke();
        }

        public void InvokeDescentMidpoint()
        {
            onDescentMidpoint?.Invoke();
        }
    }
}

internal static class ItemFlyMotion
{
    private const float TakeoffPeakProgress = 0.16f;
    private const float TakeoffEndProgress = 0.58f;
    private const float StretchStartProgress = 0.78f;
    private const float StretchPeakProgress = 0.89f;

    public static Vector3 EvaluateQuadraticBezier(
        Vector3 start,
        Vector3 control,
        Vector3 end,
        float progress)
    {
        var t = Mathf.Clamp01(progress);
        var inverse = 1f - t;
        return inverse * inverse * start
            + 2f * inverse * t * control
            + t * t * end;
    }

    public static Vector2 EvaluateQuadraticBezier(
        Vector2 start,
        Vector2 control,
        Vector2 end,
        float progress)
    {
        var t = Mathf.Clamp01(progress);
        var inverse = 1f - t;
        return inverse * inverse * start
            + 2f * inverse * t * control
            + t * t * end;
    }

    public static Vector3 EvaluateScale(
        float progress,
        float departScale,
        Vector2 preImpactStretch,
        float impactPopScale)
    {
        progress = Mathf.Clamp01(progress);
        var neutral = Vector3.one;
        var departAmount = Mathf.Max(1f, departScale);
        var depart = new Vector3(departAmount, departAmount, 1f);
        var stretch = new Vector3(
            Mathf.Clamp(preImpactStretch.x, 0.5f, 1f),
            Mathf.Max(1f, preImpactStretch.y),
            1f);
        var popAmount = Mathf.Clamp(impactPopScale, 1f, 1.2f);
        var impact = new Vector3(popAmount, popAmount, 1f);

        if (progress < TakeoffPeakProgress)
            return EasedLerp(
                neutral,
                depart,
                Mathf.InverseLerp(0f, TakeoffPeakProgress, progress),
                Ease.OutSine);

        if (progress < TakeoffEndProgress)
            return EasedLerp(
                depart,
                neutral,
                Mathf.InverseLerp(TakeoffPeakProgress, TakeoffEndProgress, progress),
                Ease.OutCubic);

        if (progress < StretchStartProgress)
            return neutral;

        if (progress < StretchPeakProgress)
            return EasedLerp(
                neutral,
                stretch,
                Mathf.InverseLerp(StretchStartProgress, StretchPeakProgress, progress),
                Ease.OutQuad);

        return EasedLerp(
            stretch,
            impact,
            Mathf.InverseLerp(StretchPeakProgress, 1f, progress),
            Ease.InQuad);
    }

    private static Vector3 EasedLerp(Vector3 from, Vector3 to, float progress, Ease ease)
    {
        var eased = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(progress), ease);
        return Vector3.LerpUnclamped(from, to, eased);
    }
}
