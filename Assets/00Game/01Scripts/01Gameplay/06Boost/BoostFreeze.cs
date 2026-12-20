using System;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;



public class BoostFreeze : BoostBase
{
    private const string EffectOverlayAddress = "EffectOverlayCanvas";
    [SerializeField] private GameUIManager gameUI;
    [SerializeField] private float freezeDuration = 30f;
    [SerializeField] private GameObject countdownRoot;
    [SerializeField] private TextMeshProUGUI countdownText;
    [SerializeField] private GameObject freezeEffect;

    public event Action OnStarted;
    public event Action OnEnded;

    public override BoostType Type => BoostType.Freeze;
    public bool IsFrozen { get; private set; }

    private float remaining;
    private BoardPinchZoom boardPinchZoom;
    private Camera freezeEffectCamera;
    private Canvas freezeEffectOverlayCanvas;
    private FullscreenParticleFitter freezeEffectFitter;
    private Vector3 freezeEffectBaseScale = Vector3.one;
    private float freezeEffectReferenceOrthoSize;
    private bool freezeEffectScaleReady;
    private AsyncOperationHandle<GameObject> freezeOverlayHandle;
    private bool freezeOverlayLoadStarted;

    protected override void Awake()
    {
        base.Awake();
        if (freezeEffect != null) freezeEffectBaseScale = freezeEffect.transform.localScale;
        ShowCountdown(false);
        if (freezeEffect != null) freezeEffect.SetActive(false);
    }

    private void Start()
    {
        LoadFreezeEffectOverlay();
        ResolveFreezeEffectScalingContext();
    }

    protected override void OnDestroy()
    {
        if (freezeOverlayLoadStarted && freezeOverlayHandle.IsValid())
            Addressables.ReleaseInstance(freezeOverlayHandle);
        base.OnDestroy();
    }

    protected override bool Apply()
    {
        if (IsFrozen || gameUI == null) return false;

        IsFrozen = true;
        remaining = RemoteConfigBoost.GetFreezeDuration(freezeDuration);
        gameUI.StopCountdown();
        gameUI.SetFreezeState(true);
        if (freezeEffect != null)
        {
            freezeEffect.SetActive(true);
            RefreshFreezeEffectScale(forceReferenceRefresh: true);
        }
        ShowCountdown(true);
        RefreshCountdown();
        OnStarted?.Invoke();
        return true;
    }

    private void Update()
    {
        if (!IsFrozen) return;

        RefreshFreezeEffectScale();
        remaining -= Time.unscaledDeltaTime;
        if (remaining <= 0f) { EndFreeze(); return; }
        RefreshCountdown();
    }

    private void EndFreeze()
    {
        IsFrozen = false;
        if (freezeEffect != null) freezeEffect.SetActive(false);
        gameUI.SetFreezeCountdown(0f);
        ShowCountdown(false);
        gameUI.SetFreezeState(false);
        gameUI.StartCountdown();
        OnEnded?.Invoke();
    }


    private void ShowCountdown(bool show)
    {
        var go = countdownRoot != null ? countdownRoot
               : countdownText != null ? countdownText.gameObject : null;
        if (go != null) go.SetActive(show);
    }

    private void RefreshCountdown()
    {
        gameUI?.SetFreezeCountdown(remaining);
        if (countdownText == null) return;
        var secs = Mathf.CeilToInt(Mathf.Max(0f, remaining));
        countdownText.text = $"{secs / 60:00}:{secs % 60:00}";
    }




    private void RefreshFreezeEffectScale(bool forceReferenceRefresh = false)
    {
        if (freezeEffect == null) return;

        ResolveFreezeEffectScalingContext();
        if (freezeEffectCamera == null || !freezeEffectCamera.orthographic)
        {
            freezeEffect.transform.localScale = freezeEffectBaseScale;
            return;
        }

        if (forceReferenceRefresh || !freezeEffectScaleReady || freezeEffectReferenceOrthoSize <= 0f)
        {
            freezeEffectReferenceOrthoSize = ResolveReferenceOrthoSize();
            freezeEffectScaleReady = freezeEffectReferenceOrthoSize > 0f;
        }

        if (!freezeEffectScaleReady)
        {
            freezeEffect.transform.localScale = freezeEffectBaseScale;
            return;
        }

        var ratio = freezeEffectCamera.orthographicSize / freezeEffectReferenceOrthoSize;
        freezeEffect.transform.localScale = freezeEffectBaseScale * ratio;
    }

    private void ResolveFreezeEffectScalingContext()
    {
        if (freezeEffect == null) return;

        var canvas = freezeEffect.GetComponentInParent<Canvas>();
        var rootCanvas = canvas != null ? canvas.rootCanvas : null;
        if (rootCanvas != null)
        {
            freezeEffectCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceCamera
                ? rootCanvas.worldCamera
                : null;
            if (freezeEffectCamera != null) return;
            if (rootCanvas.renderMode != RenderMode.ScreenSpaceCamera) return;
        }

        if (boardPinchZoom == null) boardPinchZoom = BoardPinchZoom.Current;
        if (freezeEffectCamera != null) return;

        if (boardPinchZoom != null && boardPinchZoom.GameCamera != null)
        {
            freezeEffectCamera = boardPinchZoom.GameCamera;
            return;
        }

        if (rootCanvas != null && rootCanvas.renderMode == RenderMode.ScreenSpaceCamera)
            freezeEffectCamera = rootCanvas.worldCamera;
    }

    private float ResolveReferenceOrthoSize()
    {
        if (boardPinchZoom != null && boardPinchZoom.DefaultOrthoSize > 0f)
            return boardPinchZoom.DefaultOrthoSize;

        return freezeEffectCamera != null ? freezeEffectCamera.orthographicSize : 0f;
    }

    private void MoveFreezeEffectToOverlayCanvas()
    {
        if (freezeEffect == null) return;
        if (freezeEffectOverlayCanvas == null) return;

        var freezeRect = freezeEffect.transform as RectTransform;
        if (freezeRect == null) return;

        freezeRect.SetParent(freezeEffectOverlayCanvas.transform, false);
        freezeRect.anchorMin = Vector2.zero;
        freezeRect.anchorMax = Vector2.one;
        freezeRect.offsetMin = Vector2.zero;
        freezeRect.offsetMax = Vector2.zero;
        freezeRect.anchoredPosition3D = Vector3.zero;
        freezeRect.localRotation = Quaternion.identity;
        freezeRect.localScale = freezeEffectBaseScale;
        freezeRect.SetAsLastSibling();

        var childRects = freezeEffect.GetComponentsInChildren<RectTransform>(true);
        foreach (var rect in childRects)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.anchoredPosition3D = Vector3.zero;
        }

        freezeEffectFitter = freezeEffect.GetComponent<FullscreenParticleFitter>();
        if (freezeEffectFitter == null)
            freezeEffectFitter = freezeEffect.AddComponent<FullscreenParticleFitter>();
        freezeEffectFitter.Configure(
            freezeEffectOverlayCanvas.transform as RectTransform,
            new Vector2(1080f, 2160f));

        freezeEffectCamera = null;
        freezeEffectScaleReady = false;
    }

    private void LoadFreezeEffectOverlay()
    {
        if (freezeOverlayLoadStarted || freezeEffect == null) return;
        freezeOverlayLoadStarted = true;
        freezeOverlayHandle = Addressables.InstantiateAsync(EffectOverlayAddress);
        freezeOverlayHandle.Completed += HandleFreezeOverlayLoaded;
    }

    private void HandleFreezeOverlayLoaded(AsyncOperationHandle<GameObject> handle)
    {
        if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
        {
            Debug.LogError($"BoostFreeze: cannot load Addressable '{EffectOverlayAddress}'.", this);
            return;
        }

        var root = handle.Result;
        root.layer = freezeEffect != null ? freezeEffect.layer : 5;
        freezeEffectOverlayCanvas = root.GetComponent<Canvas>();
        MoveFreezeEffectToOverlayCanvas();
        if (freezeEffect != null) freezeEffect.SetActive(IsFrozen);
    }
}
