using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;




public class CoinAnim : MonoBehaviour
{
    private const string BurstPrefabResourcePath = "UI/CoinAnim";
    private static readonly Dictionary<Canvas, Stack<CoinAnim>> BurstPools =
        new Dictionary<Canvas, Stack<CoinAnim>>();
    private static CoinAnim burstPrefab;

    [SerializeField] private RectTransform target;
    [SerializeField] private List<Image> coinIcons = new List<Image>();
    [SerializeField] private float moveDuration = 0.5f;
    [SerializeField] private float arcFraction = 0.3f;
    [SerializeField] private float spawnInterval = 0.12f;

    [Header("Reward Burst")]
    [SerializeField, Min(0f)] private float burstRadiusMin = 115f;
    [SerializeField, Min(0f)] private float burstRadiusMax = 235f;
    [SerializeField, Min(0.01f)] private float burstDuration = 0.34f;
    [SerializeField, Min(0.01f)] private float burstFlyDuration = 0.72f;
    [SerializeField, Min(0f)] private float burstMaxFlyDelay = 0.14f;
    [SerializeField, Min(0f)] private float burstCurveStrength = 210f;
    [SerializeField, Range(0.01f, 1f)] private float burstEndScale = 0.16f;

    private int coinsCompleted;
    private int activeCoinCount;
    private Action onAllComplete;
    private readonly Dictionary<RectTransform, Vector2> homePositions = new Dictionary<RectTransform, Vector2>();
    private readonly Dictionary<RectTransform, Vector3> homeScales = new Dictionary<RectTransform, Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetBurstPool()
    {
        BurstPools.Clear();
        burstPrefab = null;
    }

    private void Awake()
    {
        CacheHomePositions();
    }

    private void OnDisable()
    {
        StopAnimations();
    }


    public void Play(Action onAllComplete = null, RectTransform customTarget = null)
    {
        StopAnimations();

        if (customTarget != null) target = customTarget;

        if (coinIcons.Count == 0 || target == null)
        {
            onAllComplete?.Invoke();
            return;
        }

        this.onAllComplete = onAllComplete;
        coinsCompleted = 0;
        activeCoinCount = 0;
        CacheHomePositions();
        foreach (var icon in coinIcons)
            if (icon != null) activeCoinCount++;

        if (activeCoinCount == 0)
        {
            this.onAllComplete = null;
            onAllComplete?.Invoke();
            return;
        }
        ReceiveCoinAnim();
    }


    public void PlayRewardBurst(Action onAllComplete = null, RectTransform customTarget = null)
    {
        StopAnimations();

        if (customTarget != null) target = customTarget;
        if (coinIcons.Count == 0 || target == null)
        {
            onAllComplete?.Invoke();
            return;
        }

        this.onAllComplete = onAllComplete;
        coinsCompleted = 0;
        activeCoinCount = 0;
        CacheHomePositions();
        foreach (var icon in coinIcons)
            if (icon != null) activeCoinCount++;

        if (activeCoinCount == 0)
        {
            this.onAllComplete = null;
            onAllComplete?.Invoke();
            return;
        }

        ReceiveRewardBurst();
    }

    private void StopAnimations()
    {
        foreach (var icon in coinIcons)
        {
            if (icon == null) continue;
            DOTween.Kill(icon);

            var rt = icon.rectTransform;
            if (homePositions.TryGetValue(rt, out var home)) rt.anchoredPosition = home;
            if (homeScales.TryGetValue(rt, out var scale)) rt.localScale = scale;
            icon.color = new Color(icon.color.r, icon.color.g, icon.color.b, 1f);
            icon.gameObject.SetActive(false);
        }

        onAllComplete = null;
        coinsCompleted = 0;
        activeCoinCount = 0;
    }

    private void ReceiveCoinAnim()
    {
        const float spawnDuration = 0.22f;
        const float holdDuration = 0.18f;
        const float dropDuration = 0.13f;
        const float fadeDuration = 0.15f;

        for (int i = 0; i < coinIcons.Count; i++)
        {
            var icon = coinIcons[i];
            if (icon == null) continue;

            var rt = icon.rectTransform;
            var initScale = rt.localScale;
            var home = homePositions[rt];

            DOTween.Kill(icon);
            rt.anchoredPosition = home;

            icon.color = new Color(icon.color.r, icon.color.g, icon.color.b, 1f);
            rt.localScale = Vector3.zero;
            icon.gameObject.SetActive(true);

            float startDelay = i * spawnInterval;

            Sequence seq = DOTween.Sequence().SetTarget(icon).SetUpdate(true);
            seq.AppendInterval(startDelay);
            seq.AppendCallback(PlayCoinSound);

            seq.Append(rt.DOScale(initScale, spawnDuration).SetEase(Ease.OutBack));
            seq.AppendInterval(holdDuration);

            var canvasScale = CanvasScale(rt);
            var startScreen = ToScreen(rt);
            var dropScreen = startScreen + Vector2.down * (40f * canvasScale)
                + Vector2.right * UnityEngine.Random.Range(-15f, 15f) * canvasScale;
            var dropPos = ScreenToWorld(rt, dropScreen);
            seq.Append(rt.DOMove(dropPos, dropDuration).SetEase(Ease.OutQuad));
            seq.Join(rt.DOScale(initScale * 0.75f, dropDuration).SetEase(Ease.OutQuad));

            var endScreen = ToScreen(target);
            var arcScreen = Vector2.Lerp(dropScreen, endScreen, 0.5f)
                + Vector2.up * (Vector2.Distance(dropScreen, endScreen) * arcFraction);
            var endPos = ScreenToWorld(rt, endScreen);
            var arcMid = ScreenToWorld(rt, arcScreen);
            seq.Append(rt.DOPath(new[] { arcMid, endPos }, moveDuration, PathType.CatmullRom).SetEase(Ease.InSine));
            seq.Join(rt.DOScale(initScale * 1.15f, moveDuration * 0.25f).SetEase(Ease.OutBack));

            float fadeAt = startDelay + spawnDuration + holdDuration + dropDuration + moveDuration - fadeDuration;
            seq.Insert(fadeAt, icon.DOFade(0f, fadeDuration).SetEase(Ease.InQuad));

            seq.OnComplete(new DropIconCompletion(this, icon, initScale, home).Invoke);
        }
    }

    private static void PlayCoinSound()
    {
        GameBase.SoundManager.Instance?.PlayCoinSound();
    }

    private void CompleteDropIcon(Image icon, Vector3 initialScale, Vector2 home)
    {
        icon.color = new Color(icon.color.r, icon.color.g, icon.color.b, 1f);
        icon.rectTransform.localScale = initialScale;
        icon.rectTransform.anchoredPosition = home;
        icon.gameObject.SetActive(false);

        coinsCompleted++;
        if (coinsCompleted < activeCoinCount) return;

        var callback = onAllComplete;
        onAllComplete = null;
        callback?.Invoke();
    }

    private void ReceiveRewardBurst()
    {
        int count = activeCoinCount;
        int burstIndex = 0;

        foreach (var icon in coinIcons)
        {
            if (icon == null) continue;

            var rt = icon.rectTransform;
            var home = homePositions[rt];
            var initialScale = rt.localScale;
            float angle = (360f / count) * burstIndex++ + UnityEngine.Random.Range(-12f, 12f);
            var direction = new Vector2(
                Mathf.Cos(angle * Mathf.Deg2Rad),
                Mathf.Sin(angle * Mathf.Deg2Rad));
            float radius = UnityEngine.Random.Range(
                Mathf.Min(burstRadiusMin, burstRadiusMax),
                Mathf.Max(burstRadiusMin, burstRadiusMax));
            var spreadPoint = home + direction * radius;
            // Source and destination can belong to different camera-space canvases.
            // Convert through screen space so the flight remains on the coin UI
            // plane instead of interpolating toward the camera/world depth.
            var destinationScreen = ToScreen(target);
            var destinationWorld = ScreenToWorld(rt, destinationScreen);
            var destination = rt.parent.InverseTransformPoint(destinationWorld);
            var control1 = spreadPoint + direction * burstCurveStrength;
            var control2 = (Vector2)destination + new Vector2(
                Mathf.Abs(destination.x - spreadPoint.x) * 0.18f + burstCurveStrength * 0.35f,
                -burstCurveStrength * 0.35f);
            float scale = UnityEngine.Random.Range(0.86f, 1.12f);

            DOTween.Kill(icon);
            rt.anchoredPosition = home;
            rt.localScale = initialScale * scale;
            icon.color = new Color(icon.color.r, icon.color.g, icon.color.b, 1f);
            icon.gameObject.SetActive(true);

            Sequence sequence = DOTween.Sequence().SetTarget(icon).SetUpdate(true);
            var context = new BurstIconTweenContext(
                this,
                icon,
                initialScale,
                home,
                direction,
                radius,
                spreadPoint,
                control1,
                control2,
                destination,
                scale);
            sequence.Append(DOVirtual.Float(0f, 1f, burstDuration, context.UpdateSpread).SetEase(Ease.Linear));
            sequence.AppendInterval(UnityEngine.Random.Range(0f, burstMaxFlyDelay));
            sequence.Append(DOVirtual.Float(0f, 1f, burstFlyDuration, context.UpdateFlight).SetEase(Ease.Linear));
            sequence.OnComplete(context.Complete);
        }
    }

    private void CompleteIcon(Image icon, Vector3 initialScale, Vector2 home)
    {
        icon.color = new Color(icon.color.r, icon.color.g, icon.color.b, 1f);
        icon.rectTransform.localScale = initialScale;
        icon.rectTransform.anchoredPosition = home;
        icon.gameObject.SetActive(false);

        coinsCompleted++;
        if (coinsCompleted == 1 && target != null)
            target.GetComponentInParent<CoinUI>()?.PlayReceivePulse();
        if (coinsCompleted < activeCoinCount) return;

        var callback = onAllComplete;
        onAllComplete = null;
        callback?.Invoke();
    }

    private static Vector2 QuadraticBezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float inverse = 1f - t;
        return inverse * inverse * a + 2f * inverse * t * b + t * t * c;
    }

    private static Vector2 CubicBezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
    {
        float inverse = 1f - t;
        float inverseSquared = inverse * inverse;
        float tSquared = t * t;
        return inverseSquared * inverse * a
               + 3f * inverseSquared * t * b
               + 3f * inverse * tSquared * c
               + tSquared * t * d;
    }

    private void CacheHomePositions()
    {
        foreach (var icon in coinIcons)
        {
            if (icon == null) continue;
            var rt = icon.rectTransform;
            if (!homePositions.ContainsKey(rt)) homePositions.Add(rt, rt.anchoredPosition);
            if (!homeScales.ContainsKey(rt)) homeScales.Add(rt, rt.localScale);
        }
    }

    private static Vector2 ToScreen(RectTransform rect)
    {
        return RectTransformUtility.WorldToScreenPoint(CanvasCamera(rect), rect.position);
    }

    private static Vector3 ScreenToWorld(RectTransform moving, Vector2 screenPoint)
    {
        var plane = moving.parent as RectTransform;
        if (plane != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                plane, screenPoint, CanvasCamera(moving), out var worldPoint))
            return worldPoint;
        return moving.position;
    }

    private static float CanvasScale(RectTransform rect)
    {
        var canvas = rect.GetComponentInParent<Canvas>();
        return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
    }

    private static Camera CanvasCamera(RectTransform rect)
    {
        var canvas = rect != null ? rect.GetComponentInParent<Canvas>() : null;
        var root = canvas != null ? canvas.rootCanvas : null;
        return root != null && root.renderMode != RenderMode.ScreenSpaceOverlay
            ? root.worldCamera
            : null;
    }

    public static void PlayBurst(
        Sprite coinSprite,
        RectTransform source,
        RectTransform destination,
        int iconCount = 8,
        Action onAllComplete = null)
    {
        if (coinSprite == null || source == null || destination == null || iconCount <= 0)
        {
            onAllComplete?.Invoke();
            return;
        }

        var sourceCanvas = source.GetComponentInParent<Canvas>();
        var rootCanvas = sourceCanvas != null ? sourceCanvas.rootCanvas : null;
        if (burstPrefab == null) burstPrefab = Resources.Load<CoinAnim>(BurstPrefabResourcePath);
        if (rootCanvas == null || burstPrefab == null)
        {
            if (burstPrefab == null) Debug.LogError($"Missing Resources/{BurstPrefabResourcePath} prefab.");
            onAllComplete?.Invoke();
            return;
        }

        var instance = AcquireBurst(rootCanvas);
        if (instance == null)
        {
            onAllComplete?.Invoke();
            return;
        }

        var layer = instance.transform as RectTransform;
        layer.SetAsLastSibling();
        layer.position = ScreenToLayerWorld(layer, RectTransformUtility.WorldToScreenPoint(
            CanvasCamera(source), source.position));

        var burstCanvas = instance.GetComponent<Canvas>();
        burstCanvas.overrideSorting = true;
        burstCanvas.sortingLayerID = rootCanvas.sortingLayerID;
        burstCanvas.sortingOrder = rootCanvas.sortingOrder + 100;

        int enabledCount = 0;
        for (int i = 0; i < instance.coinIcons.Count; i++)
        {
            var icon = instance.coinIcons[i];
            if (icon == null) continue;
            bool enabled = enabledCount < iconCount;
            icon.gameObject.SetActive(enabled);
            if (!enabled) continue;
            enabledCount++;
            icon.sprite = coinSprite;
        }

        instance.Play(new BurstReleaseHandler(rootCanvas, instance, onAllComplete).Invoke, destination);
    }

    private static CoinAnim AcquireBurst(Canvas rootCanvas)
    {
        if (!BurstPools.TryGetValue(rootCanvas, out var pool))
        {
            pool = new Stack<CoinAnim>();
            BurstPools.Add(rootCanvas, pool);
        }

        CoinAnim instance = null;
        while (pool.Count > 0 && instance == null)
            instance = pool.Pop();

        if (instance == null)
            instance = Instantiate(burstPrefab, rootCanvas.transform, false);
        else
            instance.transform.SetParent(rootCanvas.transform, false);

        instance.gameObject.SetActive(true);
        return instance;
    }

    private static void ReleaseBurst(Canvas rootCanvas, CoinAnim instance)
    {
        if (instance == null || rootCanvas == null) return;
        instance.gameObject.SetActive(false);

        if (!BurstPools.TryGetValue(rootCanvas, out var pool))
        {
            pool = new Stack<CoinAnim>();
            BurstPools.Add(rootCanvas, pool);
        }
        pool.Push(instance);
    }

    private static Vector3 ScreenToLayerWorld(RectTransform layer, Vector2 screenPoint)
    {
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                layer, screenPoint, CanvasCamera(layer), out var worldPoint))
            return worldPoint;

        return layer.position;
    }

    private sealed class DropIconCompletion
    {
        private readonly CoinAnim owner;
        private readonly Image icon;
        private readonly Vector3 initialScale;
        private readonly Vector2 home;

        public DropIconCompletion(CoinAnim owner, Image icon, Vector3 initialScale, Vector2 home)
        {
            this.owner = owner;
            this.icon = icon;
            this.initialScale = initialScale;
            this.home = home;
        }

        public void Invoke()
        {
            owner.CompleteDropIcon(icon, initialScale, home);
        }
    }

    private sealed class BurstIconTweenContext
    {
        private readonly CoinAnim owner;
        private readonly Image icon;
        private readonly RectTransform rect;
        private readonly Vector3 initialScale;
        private readonly Vector2 home;
        private readonly Vector2 spreadControl;
        private readonly Vector2 spreadPoint;
        private readonly Vector2 flightControl1;
        private readonly Vector2 flightControl2;
        private readonly Vector2 destination;
        private readonly float scale;

        public BurstIconTweenContext(
            CoinAnim owner,
            Image icon,
            Vector3 initialScale,
            Vector2 home,
            Vector2 direction,
            float radius,
            Vector2 spreadPoint,
            Vector2 flightControl1,
            Vector2 flightControl2,
            Vector2 destination,
            float scale)
        {
            this.owner = owner;
            this.icon = icon;
            rect = icon.rectTransform;
            this.initialScale = initialScale;
            this.home = home;
            spreadControl = home + direction * radius * 0.9f + Vector2.up * radius * 0.35f;
            this.spreadPoint = spreadPoint;
            this.flightControl1 = flightControl1;
            this.flightControl2 = flightControl2;
            this.destination = destination;
            this.scale = scale;
        }

        public void UpdateSpread(float value)
        {
            float progress = DOVirtual.EasedValue(0f, 1f, value, Ease.OutCubic);
            rect.anchoredPosition = QuadraticBezier(home, spreadControl, spreadPoint, progress);
            rect.localScale = initialScale * Mathf.Lerp(scale, scale * 0.78f, progress);
        }

        public void UpdateFlight(float value)
        {
            float progress = DOVirtual.EasedValue(0f, 1f, value, Ease.InCubic);
            rect.anchoredPosition = CubicBezier(
                spreadPoint,
                flightControl1,
                flightControl2,
                destination,
                progress);
            rect.localScale = initialScale * Mathf.Lerp(
                scale * 0.78f,
                scale * owner.burstEndScale,
                progress);
        }

        public void Complete()
        {
            owner.CompleteIcon(icon, initialScale, home);
        }
    }

    private sealed class BurstReleaseHandler
    {
        private readonly Canvas rootCanvas;
        private readonly CoinAnim instance;
        private readonly Action onComplete;

        public BurstReleaseHandler(Canvas rootCanvas, CoinAnim instance, Action onComplete)
        {
            this.rootCanvas = rootCanvas;
            this.instance = instance;
            this.onComplete = onComplete;
        }

        public void Invoke()
        {
            onComplete?.Invoke();
            ReleaseBurst(rootCanvas, instance);
        }
    }
}
