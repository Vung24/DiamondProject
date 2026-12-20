using TMPro;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class TimeManager : MonoBehaviour
{
    private const string WarningEffectCanvasAddress = "EffectOverlayCanvas";
    [Header("Remaining time")]
    [SerializeField] private TextMeshProUGUI timeText;
    [FormerlySerializedAs("timeFreezeRoot")]
    [SerializeField] private GameObject freezeTimerRoot;
    [FormerlySerializedAs("timeFrezeeText")]
    [FormerlySerializedAs("timeFreezeText")]
    [SerializeField] private TextMeshProUGUI freezeTimeText;
    [FormerlySerializedAs("levelDuration")]
    [SerializeField] private float levelDurationSeconds = 60f;

    [Header("Time bar (Image type = Filled)")]
    [SerializeField] private Image timeBar;
    [FormerlySerializedAs("barNormalSprite")]
    [SerializeField] private Sprite normalTimeBarSprite;

    [Header("Difficulty icon")]
    [SerializeField] private GameObject hardIcon;
    [SerializeField] private GameObject superHardIcon;

    [Header("Warning")]
    [FormerlySerializedAs("warningTime")]
    [SerializeField] private float warningThresholdSeconds = 20f;
    [FormerlySerializedAs("warningVfx")]
    [SerializeField] private GameObject warningEffect;

    public float RemainingTime { get; private set; }
    public bool IsCountingDown { get; private set; }
    public bool IsTimeFrozen { get; private set; }

    private bool isWarningActive;
    private Canvas warningEffectCanvas;
    private FullscreenParticleFitter warningEffectFitter;
    private AsyncOperationHandle<GameObject> warningEffectCanvasHandle;
    private bool hasStartedWarningEffectLoad;
    private Vector3 warningEffectBaseScale = Vector3.one;
    private Sprite defaultTimeBarSprite;
    private LevelDifficulty currentLevelDifficulty = LevelDifficulty.Normal;
    private bool hasPlayerStarted;
    private int lastDisplayedSecond = -1;

    private void Awake()
    {
        if (timeBar != null) defaultTimeBarSprite = timeBar.sprite;
        if (warningEffect != null) warningEffectBaseScale = warningEffect.transform.localScale;
        RemainingTime = levelDurationSeconds;
        SyncAnalyticsTime();
        SetFreezeState(false);
        RefreshDifficultyIcon();
        if (warningEffect != null) warningEffect.SetActive(false);
        RefreshTimeText();
        RefreshTimeBar();
    }

    private void Start()
    {
        LoadWarningEffectCanvas();
    }

    private void OnDestroy()
    {
        if (hasStartedWarningEffectLoad && warningEffectCanvasHandle.IsValid())
            Addressables.ReleaseInstance(warningEffectCanvasHandle);
    }

    private void OnEnable()
    {
        GameEvents.OnWinCommitted += StopCountdown;
        GameEvents.OnLose += StopCountdown;
        GameEvents.OnRevive += Revive;
        GameEvents.OnPlayerStarted += HandlePlayerStarted;
    }

    private void OnDisable()
    {
        GameEvents.OnWinCommitted -= StopCountdown;
        GameEvents.OnLose -= StopCountdown;
        GameEvents.OnRevive -= Revive;
        GameEvents.OnPlayerStarted -= HandlePlayerStarted;
    }


    private void HandlePlayerStarted() => hasPlayerStarted = true;

    private void Revive(int seconds, string _)
    {
        AddTime(seconds);
        StartCountdown();
    }

    private void Update()
    {
        if (IsTimeFrozen || !IsCountingDown || !hasPlayerStarted) return;
        if (PopupBase.AnyOpen) return;

        RemainingTime -= Time.deltaTime;
        SyncAnalyticsTime();
        if (RemainingTime <= 0f)
        {
            RemainingTime = 0f;
            GlobalValues.FailManner = ParameterValue.out_of_time;
            SyncAnalyticsTime();
            IsCountingDown = false;
            SetWarningActive(false);
            RefreshTimeText();
            RefreshTimeBar();
            GameEvents.RaiseLose();
            return;
        }

        SetWarningActive(RemainingTime <= warningThresholdSeconds);
        RefreshTimeBar();

        var displayedSecond = Mathf.CeilToInt(RemainingTime);
        if (displayedSecond != lastDisplayedSecond) RefreshTimeText();
    }


    public void StartCountdown()
    {
        if (IsTimeFrozen) return;
        IsCountingDown = true;
    }
    public void StopCountdown() { IsCountingDown = false; SetWarningActive(false); }

    public void SetDuration(float seconds, bool start = true)
    {
        levelDurationSeconds = Mathf.Max(0f, seconds);
        RemainingTime = levelDurationSeconds;
        GlobalValues.FailManner = string.Empty;
        SyncAnalyticsTime();
        IsCountingDown = !IsTimeFrozen && start && RemainingTime > 0f;
        hasPlayerStarted = false;
        SetWarningActive(false);
        RefreshTimeText();
        RefreshTimeBar();
    }

    public void AddTime(float seconds)
    {
        RemainingTime = Mathf.Max(0f, RemainingTime + seconds);
        SyncAnalyticsTime();
        RefreshTimeText();
        RefreshTimeBar();
    }

    public void SetLevelDifficulty(LevelDifficulty difficulty)
    {
        currentLevelDifficulty = difficulty;
        RefreshDifficultyIcon();
    }

    public void DebugSetNearTimeout()
    {
        var warningThresholdTime = Mathf.Min(levelDurationSeconds, warningThresholdSeconds);
        RemainingTime = Mathf.Max(0.1f, warningThresholdTime - 1f);
        SyncAnalyticsTime();
        SetWarningActive(true);
        RefreshTimeText();
        RefreshTimeBar();
    }

    public void SetFreezeState(bool frozen)
    {
        IsTimeFrozen = frozen;
        var freezeDisplayRoot = freezeTimerRoot != null
            ? freezeTimerRoot
            : freezeTimeText != null && freezeTimeText.transform.parent != null
                ? freezeTimeText.transform.parent.gameObject
                : freezeTimeText != null ? freezeTimeText.gameObject : null;
        if (freezeDisplayRoot != null) freezeDisplayRoot.SetActive(frozen);
        RefreshDifficultyIcon();
        if (timeBar == null) return;

        timeBar.gameObject.SetActive(true);
        if (!frozen) RefreshTimeBar();
    }

    public void SetFreezeCountdown(float seconds)
    {
        if (freezeTimeText == null) return;

        var totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        freezeTimeText.text = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }


    private void SetWarningActive(bool on)
    {
        var changed = on != isWarningActive;
        isWarningActive = on;
        ApplyWarningEffectState(on, changed);
    }

    private void ApplyWarningEffectState(bool on, bool restartParticles)
    {
        if (warningEffect == null) return;

        var wasInactive = !warningEffect.activeSelf;
        warningEffect.SetActive(on);
        if (!on || (!restartParticles && !wasInactive)) return;

        var particles = warningEffect.GetComponentsInChildren<ParticleSystem>(true);
        foreach (var particle in particles)
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particle.Play(true);
        }
    }

    private void AttachWarningEffectToOverlayCanvas()
    {
        if (warningEffect == null) return;
        if (warningEffectCanvas == null) return;

        var warningRect = warningEffect.transform as RectTransform;
        if (warningRect == null) return;

        warningRect.SetParent(warningEffectCanvas.transform, false);
        warningRect.anchorMin = Vector2.zero;
        warningRect.anchorMax = Vector2.one;
        warningRect.offsetMin = Vector2.zero;
        warningRect.offsetMax = Vector2.zero;
        warningRect.anchoredPosition3D = Vector3.zero;
        warningRect.localRotation = Quaternion.identity;
        warningRect.localScale = warningEffectBaseScale;
        warningRect.SetAsLastSibling();

        var childRects = warningEffect.GetComponentsInChildren<RectTransform>(true);
        foreach (var rect in childRects)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.anchoredPosition3D = Vector3.zero;
        }

        warningEffectFitter = warningEffect.GetComponent<FullscreenParticleFitter>();
        if (warningEffectFitter == null)
            warningEffectFitter = warningEffect.AddComponent<FullscreenParticleFitter>();
        warningEffectFitter.Configure(
            warningEffectCanvas.transform as RectTransform,
            new Vector2(1080f, 2160f));
    }

    private void LoadWarningEffectCanvas()
    {
        if (hasStartedWarningEffectLoad || warningEffect == null) return;
        hasStartedWarningEffectLoad = true;
        warningEffectCanvasHandle = Addressables.InstantiateAsync(WarningEffectCanvasAddress);
        warningEffectCanvasHandle.Completed += HandleWarningEffectCanvasLoaded;
    }

    private void HandleWarningEffectCanvasLoaded(AsyncOperationHandle<GameObject> handle)
    {
        if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
        {
            Debug.LogError($"TimeManager: cannot load Addressable '{WarningEffectCanvasAddress}'.", this);
            return;
        }

        var instantiatedCanvas = handle.Result;
        instantiatedCanvas.layer = warningEffect != null ? warningEffect.layer : 5;
        warningEffectCanvas = instantiatedCanvas.GetComponent<Canvas>();
        AttachWarningEffectToOverlayCanvas();
        ApplyWarningEffectState(isWarningActive, restartParticles: isWarningActive);
    }

    private void RefreshTimeText()
    {
        var totalSeconds = Mathf.CeilToInt(RemainingTime);
        lastDisplayedSecond = totalSeconds;
        var formattedTime = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
        if (timeText != null) timeText.text = formattedTime;
    }

    private void SyncAnalyticsTime()
    {
        GlobalValues.PlayTimeRemain = Mathf.Max(0f, RemainingTime);
    }

    private void RefreshDifficultyIcon()
    {
        var shouldShowDifficultyIcons = !IsTimeFrozen;
        if (hardIcon != null)
            hardIcon.SetActive(shouldShowDifficultyIcons && currentLevelDifficulty == LevelDifficulty.Hard);
        if (superHardIcon != null)
            superHardIcon.SetActive(shouldShowDifficultyIcons && currentLevelDifficulty == LevelDifficulty.SuperHard);
    }

    private void RefreshTimeBar()
    {
        if (timeBar == null) return;
        if (IsTimeFrozen) return;

        var remainingFraction = levelDurationSeconds > 0f ? Mathf.Clamp01(RemainingTime / levelDurationSeconds) : 0f;
        timeBar.fillAmount = remainingFraction;
        timeBar.sprite = normalTimeBarSprite != null ? normalTimeBarSprite : defaultTimeBarSprite;
    }
}
