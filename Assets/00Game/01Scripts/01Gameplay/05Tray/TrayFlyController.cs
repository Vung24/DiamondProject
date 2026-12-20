using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class TrayFlyController : MonoBehaviour
{
    private const float DescentMidpointProgress = 0.75f;

    public static TrayFlyController Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => Instance = null;

    public static TrayFlyController GetInstance() => Instance;

    [SerializeField] private Canvas canvas;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private RectTransform flyerRoot;
    [Tooltip("Tray supports up to 3 rows of 12 gems. Keep one flyer available for every gem in a full-tray move.")]
    [SerializeField, Min(1)] private int minimumFlyerPoolSize = 36;

    [Tooltip("Cỡ gem khi ở slot tray (tỉ lệ so với ô) — phải khớp TraySlotView.iconFraction.")]
    [SerializeField, Range(0.3f, 1f)] private float slotGemFraction = 0.88f;

    [Header("Feel")]
    [SerializeField] private Ease moveEase = Ease.OutQuad;
    [SerializeField, Range(0f, 0.6f)] private float arcFactor = 0.22f;
    [Tooltip("Lower dedicated Bezier arc for tray-to-tray compaction.")]
    [SerializeField, Range(0f, 0.4f)] private float compactArcFactor = 0.14f;
    [Tooltip("Minimum readable duration for short tray-to-tray hops.")]
    [SerializeField, Min(0.01f)] private float compactMinDuration = 0.16f;
    [SerializeField, Min(0f)] private float maxArcHeight = 180f;
    [SerializeField] private float departScale = 1.15f;
    [SerializeField] private Vector2 preImpactStretch = new Vector2(0.94f, 1.08f);
    [SerializeField, Range(1f, 1.2f)] private float impactPopScale = 1.06f;
    [SerializeField, Range(0.4f, 1f)] private float sizeSettle = 0.8f;
    [Tooltip("Fixed board-to-tray duration keeps later slots from landing before earlier slots.")]
    [SerializeField, Min(0.05f)] private float boardToTrayDuration = 0.45f;
    private RectTransform canvasRect;
    private Camera uiCamera;
    private readonly Vector3[] slotCorners = new Vector3[4];
    private readonly Stack<PooledFlyer> availableFlyers = new Stack<PooledFlyer>();
    private readonly List<PooledFlyer> activeFlyers = new List<PooledFlyer>(16);
    private bool isDestroying;
    private bool visualWarm;

    public readonly struct SlotVisualPose
    {
        public readonly Vector2 ScreenPosition;
        public readonly float CanvasSize;
        public readonly bool IsValid;

        public SlotVisualPose(Vector2 screenPosition, float canvasSize)
        {
            ScreenPosition = screenPosition;
            CanvasSize = canvasSize;
            IsValid = canvasSize > 0f;
        }
    }

    private void Awake()
    {
        Instance = this;
        if (canvas == null)
        {
            var nearestCanvas = GetComponentInParent<Canvas>();
            canvas = nearestCanvas != null ? nearestCanvas.rootCanvas : null;
        }
        canvasRect = canvas != null ? canvas.transform as RectTransform : null;
        if (worldCamera == null) worldCamera = Camera.main;
        uiCamera = ResolveUiCamera();

        InitializePool();

        if (availableFlyers.Count == 0)
        {
            Debug.LogError("TrayFlyController: FlyerRoot chưa có TrayFlyer Image để dùng.", this);
        }
    }

    private void OnDestroy()
    {
        isDestroying = true;
        AbortAllFlyers();
        availableFlyers.Clear();

        if (Instance == this) Instance = null;
    }

    private void OnDisable()
    {
        if (!isDestroying)
            AbortAllFlyers();
    }

    private void Update()
    {
        if (activeFlyers.Count == 0) return;

        var deltaTime = Mathf.Min(Time.deltaTime, 1f / 30f);
        for (var i = activeFlyers.Count - 1; i >= 0; i--)
        {
            var flyer = activeFlyers[i];
            RefreshWorldDestination(flyer);
            if (flyer == null
                || !flyer.InUse
                || !flyer.Tick(
                    deltaTime,
                    moveEase,
                    departScale,
                    preImpactStretch,
                    impactPopScale,
                    sizeSettle))
                continue;

            CompleteFlyer(flyer);
        }
    }

    public void WarmupVisual(Sprite sprite, Color color)
    {
        if (visualWarm || sprite == null) return;

        foreach (var flyer in availableFlyers)
        {
            flyer.Image.sprite = sprite;
            flyer.Image.color = color;
            flyer.Image.canvasRenderer.SetAlpha(0f);
        }

        Canvas.ForceUpdateCanvases();
        visualWarm = true;
    }

    public void FlyWorldToSlot(Sprite sprite, Color color, Bounds gemBounds, RectTransform slot,
                               float speed, float delay, Action onStart, Action onLand)
    {
        if (!Ready() || slot == null)
        {
            onStart?.Invoke();
            onLand?.Invoke();
            return;
        }
        var start = worldCamera.WorldToScreenPoint(gemBounds.center);
        var startSize = WorldHeightToCanvas(gemBounds.size.y, gemBounds.center);
        Fly(sprite, color, start, startSize, SlotToScreenPoint(slot), SlotHeightToCanvas(slot),
            speed, delay, true, true, onStart, onLand, boardToTrayDuration);
    }

    public void FlySlotToWorld(Sprite sprite, Color color, RectTransform slot, Vector3 worldEnd,
                               float gemWorldHeight, float speed, float delay, Action onLand)
    {
        FlySlotToWorld(
            sprite,
            color,
            slot,
            default,
            worldEnd,
            gemWorldHeight,
            speed,
            delay,
            onLand);
    }

    public void FlySlotToWorld(Sprite sprite, Color color, RectTransform slot, Transform worldEnd,
                               float gemWorldHeight, float speed, float delay, Action onLand)
    {
        FlySlotToWorld(
            sprite,
            color,
            slot,
            default,
            worldEnd,
            gemWorldHeight,
            speed,
            delay,
            onLand);
    }

    public void FlySlotToWorld(
        Sprite sprite,
        Color color,
        RectTransform slot,
        SlotVisualPose startPose,
        Vector3 worldEnd,
        float gemWorldHeight,
        float speed,
        float delay,
        Action onLand,
        Action onDescentMidpoint = null)
    {
        if (!Ready() || (slot == null && !startPose.IsValid))
        {
            onDescentMidpoint?.Invoke();
            onLand?.Invoke();
            return;
        }

        var end = worldCamera.WorldToScreenPoint(worldEnd);
        var endSize = WorldHeightToCanvas(gemWorldHeight, worldEnd);
        var start = startPose.IsValid ? startPose.ScreenPosition : SlotToScreenPoint(slot);
        var startSize = startPose.IsValid ? startPose.CanvasSize : SlotHeightToCanvas(slot);
        Fly(sprite, color, start, startSize, end, endSize,
            speed,
            delay, false, false, null, onLand, 0f, onDescentMidpoint);
    }

    public void FlySlotToWorld(
        Sprite sprite,
        Color color,
        RectTransform slot,
        SlotVisualPose startPose,
        Transform worldEnd,
        float gemWorldHeight,
        float speed,
        float delay,
        Action onLand,
        Action onDescentMidpoint = null)
    {
        if (!Ready() || (slot == null && !startPose.IsValid) || worldEnd == null)
        {
            onDescentMidpoint?.Invoke();
            onLand?.Invoke();
            return;
        }
        var end = worldCamera.WorldToScreenPoint(worldEnd.position);
        var endSize = WorldHeightToCanvas(gemWorldHeight, worldEnd.position);
        var start = startPose.IsValid ? startPose.ScreenPosition : SlotToScreenPoint(slot);
        var startSize = startPose.IsValid ? startPose.CanvasSize : SlotHeightToCanvas(slot);
        Fly(sprite, color, start, startSize, end, endSize,
            speed,
            delay, false, false, null, onLand, 0f, onDescentMidpoint,
            worldEndTarget: worldEnd,
            worldEndHeight: gemWorldHeight);
    }

    public SlotVisualPose CaptureSlotVisual(RectTransform slot)
    {
        if (!Ready() || slot == null) return default;

        var view = slot.GetComponent<TraySlotView>();
        var visual = view != null ? view.FlyVisualRect : null;
        if (visual == null) return default;

        return new SlotVisualPose(
            RectTransformUtility.WorldToScreenPoint(uiCamera, visual.position),
            RectHeightToCanvas(visual));
    }

    public void FlySlotToSlot(Sprite sprite, Color color, RectTransform from, RectTransform to,
                               float speed, float delay, Action onLand)
    {
        FlySlotToSlot(sprite, color, from, to, default, speed, delay, onLand);
    }

    public void FlySlotToSlot(
        Sprite sprite,
        Color color,
        RectTransform from,
        RectTransform to,
        SlotVisualPose startPose,
        float speed,
        float delay,
        Action onLand)
    {
        if (!Ready() || (from == null && !startPose.IsValid) || to == null)
        {
            onLand?.Invoke();
            return;
        }

        var start = startPose.IsValid ? startPose.ScreenPosition : SlotToScreenPoint(from);
        var startSize = startPose.IsValid ? startPose.CanvasSize : SlotHeightToCanvas(from);
        Fly(
            sprite,
            color,
            start,
            startSize,
            SlotToScreenPoint(to),
            SlotHeightToCanvas(to),
            speed,
            delay,
            false,
            true,
            null,
            onLand,
            arcFactorOverride: compactArcFactor,
            minimumDuration: compactMinDuration);
    }

    private void Fly(Sprite sprite, Color color, Vector2 startScreen, float startSize,
                     Vector2 endScreen, float endSize, float speed, float delay,
                      bool deferVisualUntilStart, bool useImpactResponse,
                      Action onStart, Action onLand, float durationOverride = 0f,
                      Action onDescentMidpoint = null, float arcFactorOverride = -1f,
                      float minimumDuration = 0f, Transform worldEndTarget = null,
                      float worldEndHeight = 0f)
    {
        var flyer = AcquireFlyer();
        if (flyer == null)
        {
            onStart?.Invoke();
            onLand?.Invoke();
            return;
        }

        var startLocal = ScreenToCanvasPoint(startScreen);
        var endLocal = ScreenToCanvasPoint(endScreen);
        var gemHeight = Mathf.Max(1f, (startSize + endSize) * 0.5f);
        var distanceInGemHeights = Vector2.Distance(startLocal, endLocal) / gemHeight;
        var duration = durationOverride > 0f
            ? durationOverride
            : distanceInGemHeights / Mathf.Max(0.01f, speed);
        duration = Mathf.Max(Mathf.Max(0.01f, minimumDuration), duration);

        var effectiveArcFactor = arcFactorOverride >= 0f ? arcFactorOverride : arcFactor;
        var arc = Mathf.Min(
            Vector2.Distance(startScreen, endScreen) * effectiveArcFactor,
            maxArcHeight);
        var ctrlLocal = ScreenToCanvasPoint(
            (startScreen + endScreen) * 0.5f + Vector2.up * (arc * 2f));
        flyer.Configure(
            sprite,
            color,
            startLocal,
            ctrlLocal,
            endLocal,
            startSize,
            endSize,
            duration,
            delay,
            useImpactResponse,
            onStart,
            onLand,
            onDescentMidpoint);
        if (worldEndTarget != null)
            flyer.TrackWorldDestination(
                worldEndTarget,
                worldEndHeight,
                startScreen,
                effectiveArcFactor);

        if (!deferVisualUntilStart || delay <= 0f)
            flyer.BeginVisual();
    }

    private PooledFlyer AcquireFlyer()
    {
        if (availableFlyers.Count == 0)
        {
            Debug.LogWarning("TrayFlyController: pool TrayFlyer đã dùng hết.", this);
            return null;
        }

        var flyer = availableFlyers.Pop();
        flyer.InUse = true;
        activeFlyers.Add(flyer);
        return flyer;
    }

    private void CompleteFlyer(PooledFlyer flyer)
    {
        if (flyer == null || !flyer.InUse) return;

        var onLand = flyer.OnLand;
        flyer.OnLand = null;
        ReleaseFlyer(flyer);
        onLand?.Invoke();
    }

    private void ReleaseFlyer(PooledFlyer flyer)
    {
        if (flyer == null || !flyer.InUse || !activeFlyers.Remove(flyer)) return;

        flyer.InUse = false;
        flyer.OnStart = null;
        flyer.OnLand = null;
        flyer.OnDescentMidpoint = null;
        flyer.ResetAnimation();
        flyer.RectTransform.anchoredPosition = Vector2.zero;
        flyer.RectTransform.sizeDelta = Vector2.zero;
        flyer.RectTransform.localScale = Vector3.one;
        flyer.Image.canvasRenderer.SetAlpha(0f);

        if (!isDestroying)
            availableFlyers.Push(flyer);
    }

    private void RefreshWorldDestination(PooledFlyer flyer)
    {
        if (flyer == null || !flyer.InUse || flyer.WorldEndTarget == null) return;

        var worldEnd = flyer.WorldEndTarget.position;
        var endScreen = (Vector2)worldCamera.WorldToScreenPoint(worldEnd);
        flyer.End = ScreenToCanvasPoint(endScreen);
        flyer.EndSize = WorldHeightToCanvas(flyer.WorldEndHeight, worldEnd);

        var arc = Mathf.Min(
            Vector2.Distance(flyer.StartScreen, endScreen) * flyer.WorldEndArcFactor,
            maxArcHeight);
        flyer.Control = ScreenToCanvasPoint(
            (flyer.StartScreen + endScreen) * 0.5f + Vector2.up * (arc * 2f));
    }

    private void AbortAllFlyers()
    {
        while (activeFlyers.Count > 0)
        {
            var flyer = activeFlyers[activeFlyers.Count - 1];
            if (flyer == null)
            {
                activeFlyers.RemoveAt(activeFlyers.Count - 1);
                continue;
            }

            var onStart = !flyer.Started ? flyer.OnStart : null;
            var onLand = flyer.OnLand;
            flyer.OnStart = null;
            flyer.OnLand = null;
            ReleaseFlyer(flyer);

            try
            {
                onStart?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            try
            {
                onLand?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }
    }

    private Vector2 ScreenToCanvasPoint(Vector2 screenPoint)
    {
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            screenPoint,
            uiCamera,
            out var localPoint)
            ? localPoint
            : screenPoint;
    }

    private Vector2 SlotToScreenPoint(RectTransform slot)
    {
        return RectTransformUtility.WorldToScreenPoint(uiCamera, slot.position);
    }

    private float SlotHeightToCanvas(RectTransform slot)
        => RectHeightToCanvas(slot) * slotGemFraction;

    private float RectHeightToCanvas(RectTransform rect)
    {
        rect.GetWorldCorners(slotCorners);
        var bottom = RectTransformUtility.WorldToScreenPoint(uiCamera, slotCorners[0]);
        var top = RectTransformUtility.WorldToScreenPoint(uiCamera, slotCorners[1]);
        var scale = canvas.scaleFactor <= 0f ? 1f : canvas.scaleFactor;
        return Vector2.Distance(bottom, top) / scale;
    }

    private Camera ResolveUiCamera()
    {
        var root = canvas != null ? canvas.rootCanvas : null;
        return root != null && root.renderMode != RenderMode.ScreenSpaceOverlay
            ? root.worldCamera
            : null;
    }

    private float WorldHeightToCanvas(float worldHeight, Vector3 atWorld)
    {
        var scale = canvas.scaleFactor <= 0f ? 1f : canvas.scaleFactor;
        var top = worldCamera.WorldToScreenPoint(atWorld + Vector3.up * (worldHeight * 0.5f));
        var bottom = worldCamera.WorldToScreenPoint(atWorld - Vector3.up * (worldHeight * 0.5f));
        return Mathf.Abs(top.y - bottom.y) / scale;
    }

    private bool Ready()
    {
        if (!isActiveAndEnabled || isDestroying) return false;

        if (canvas == null)
        {
            var nearestCanvas = GetComponentInParent<Canvas>();
            canvas = nearestCanvas != null ? nearestCanvas.rootCanvas : null;
        }
        if (canvasRect == null && canvas != null)
            canvasRect = canvas.transform as RectTransform;
        if (worldCamera == null) worldCamera = Camera.main;
        uiCamera = ResolveUiCamera();

        InitializePool();

        return canvas != null && canvasRect != null && worldCamera != null && availableFlyers.Count > 0;
    }

    private void InitializePool()
    {
        if (availableFlyers.Count > 0 || activeFlyers.Count > 0) return;
        if (flyerRoot == null) flyerRoot = transform as RectTransform;
        if (flyerRoot == null) return;

        var images = flyerRoot.GetComponentsInChildren<Image>(true);
        Image template = null;
        for (var i = images.Length - 1; i >= 0; i--)
        {
            var image = images[i];
            if (image == null || image.transform == flyerRoot) continue;

            template = image;
            AddFlyerToPool(image);
        }

        if (template == null)
        {
            Debug.LogError("TrayFlyController: FlyerRoot has no TrayFlyer Image.", this);
            return;
        }

        var targetSize = Mathf.Max(1, minimumFlyerPoolSize);
        while (availableFlyers.Count < targetSize)
        {
            var cloneObject = Instantiate(template.gameObject, flyerRoot);
            cloneObject.name = $"TrayFlyer_Runtime_{availableFlyers.Count + 1:00}";
            var cloneImage = cloneObject.GetComponent<Image>();
            if (cloneImage == null)
            {
                Destroy(cloneObject);
                break;
            }

            AddFlyerToPool(cloneImage);
        }
    }

    private void AddFlyerToPool(Image image)
    {
        if (image == null) return;

        image.raycastTarget = false;
        image.preserveAspect = true;
        image.gameObject.SetActive(true);
        image.canvasRenderer.SetAlpha(0f);
        availableFlyers.Push(new PooledFlyer(
            image.gameObject,
            image.rectTransform,
            image));
    }

    private sealed class PooledFlyer
    {
        public readonly GameObject GameObject;
        public readonly RectTransform RectTransform;
        public readonly Image Image;
        public Action OnStart;
        public Action OnLand;
        public Action OnDescentMidpoint;
        public Sprite Sprite;
        public Color Color;
        public Vector2 Start;
        public Vector2 Control;
        public Vector2 End;
        public float StartSize;
        public float EndSize;
        public float Duration;
        public float Delay;
        public float Elapsed;
        public bool Started;
        public bool InUse;
        public bool UseImpactResponse;
        public Transform WorldEndTarget;
        public float WorldEndHeight;
        public Vector2 StartScreen;
        public float WorldEndArcFactor;

        public PooledFlyer(GameObject gameObject, RectTransform rectTransform, Image image)
        {
            GameObject = gameObject;
            RectTransform = rectTransform;
            Image = image;
        }

        public void Configure(
            Sprite sprite,
            Color color,
            Vector2 start,
            Vector2 control,
            Vector2 end,
            float startSize,
            float endSize,
            float duration,
            float delay,
            bool useImpactResponse,
            Action onStart,
            Action onLand,
            Action onDescentMidpoint)
        {
            Sprite = sprite;
            Color = color;
            Start = start;
            Control = control;
            End = end;
            StartSize = startSize;
            EndSize = endSize;
            Duration = Mathf.Max(0.001f, duration);
            Delay = Mathf.Max(0f, delay);
            Elapsed = 0f;
            Started = false;
            UseImpactResponse = useImpactResponse;
            OnStart = onStart;
            OnLand = onLand;
            OnDescentMidpoint = onDescentMidpoint;
        }

        public void BeginVisual()
        {
            if (Started) return;
            Started = true;
            RectTransform.anchoredPosition = Start;
            RectTransform.sizeDelta = Vector2.one * StartSize;
            RectTransform.localScale = Vector3.one;
            Image.sprite = Sprite;
            Image.color = Color;
            Image.canvasRenderer.SetAlpha(1f);
            var onStart = OnStart;
            OnStart = null;
            onStart?.Invoke();
        }

        public void TrackWorldDestination(
            Transform target,
            float worldHeight,
            Vector2 startScreen,
            float arcFactor)
        {
            WorldEndTarget = target;
            WorldEndHeight = worldHeight;
            StartScreen = startScreen;
            WorldEndArcFactor = arcFactor;
        }

        public bool Tick(
            float deltaTime,
            Ease moveEase,
            float departScale,
            Vector2 preImpactStretch,
            float impactPopScale,
            float sizeSettle)
        {
            Elapsed += Mathf.Max(0f, deltaTime);
            if (Elapsed < Delay) return false;
            if (!Started) BeginVisual();

            var travelTime = Elapsed - Delay;
            var progress = Mathf.Clamp01(travelTime / Duration);
            if (progress >= DescentMidpointProgress && OnDescentMidpoint != null)
            {
                var onDescentMidpoint = OnDescentMidpoint;
                OnDescentMidpoint = null;
                onDescentMidpoint.Invoke();
            }
            var moveProgress = DOVirtual.EasedValue(0f, 1f, progress, moveEase);
            RectTransform.anchoredPosition = ItemFlyMotion.EvaluateQuadraticBezier(
                Start,
                Control,
                End,
                moveProgress);

            var sizeDuration = Mathf.Max(0.001f, Duration * Mathf.Max(0.01f, sizeSettle));
            var sizeProgress = Mathf.Clamp01(travelTime / sizeDuration);
            var sizeEase = DOVirtual.EasedValue(0f, 1f, sizeProgress, Ease.OutCubic);
            var size = Mathf.LerpUnclamped(StartSize, EndSize, sizeEase);
            RectTransform.sizeDelta = Vector2.one * size;

            RectTransform.localScale = EvaluateFlightScale(
                progress,
                departScale,
                UseImpactResponse ? preImpactStretch : Vector2.one,
                UseImpactResponse ? impactPopScale : 1f);
            return progress >= 1f;
        }

        private static Vector3 EvaluateFlightScale(
            float progress,
            float departScale,
            Vector2 preImpactStretch,
            float impactPopScale)
        {
            return ItemFlyMotion.EvaluateScale(
                progress,
                departScale,
                preImpactStretch,
                impactPopScale);
        }

        public void ResetAnimation()
        {
            Sprite = null;
            WorldEndTarget = null;
            WorldEndHeight = 0f;
            StartScreen = default;
            WorldEndArcFactor = 0f;
            Elapsed = 0f;
            Started = false;
        }
    }
}
