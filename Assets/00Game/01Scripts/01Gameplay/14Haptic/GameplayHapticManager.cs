using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class GameplayHapticManager : MonoBehaviour
{
    private const float SoftCooldown = 0.045f;
    private const float MediumPulseInterval = 0.12f;
    private const float HardPriorityDuration = 0.35f;

    private static GameplayHapticManager instance;

    private Coroutine activePattern;
    private HapticStrength activePriority;
    private float priorityUntil;
    private float lastSoftTime = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap() => GetOrCreate();

    public static void DiamondSelected() => Request(HapticStrength.Soft);

    public static void DiamondReturnedToPosition() => Request(HapticStrength.Soft);

    public static void CorrectBoardCellTapped() => Request(HapticStrength.Soft);

    public static void DiamondLandedInWaitingTray() => Request(HapticStrength.Soft);

    public static void CorrectDiamondsLanded(int matchedCellCount)
    {
        if (matchedCellCount <= 0) return;
        Request(HapticStrength.Medium, PulseCountForMatchedCells(matchedCellCount));
    }

    public static void AllColorAreasCompleted() => Request(HapticStrength.Hard);

    public static int PulseCountForMatchedCells(int matchedCellCount)
    {
        if (matchedCellCount <= 0) return 0;
        if (matchedCellCount <= 3) return 1;
        if (matchedCellCount <= 9) return 2;
        if (matchedCellCount <= 15) return 3;
        return 4;
    }

    public static void Play(HapticStrength strength, int pulseCount = 1)
        => Request(strength, pulseCount);

    private static void Request(HapticStrength strength, int pulseCount = 1)
    {
        if (!GamePrefs.HapticEnable || !MobileHapticPlatform.IsSupported) return;
        GetOrCreate().PlayInternal(strength, Mathf.Clamp(pulseCount, 1, 4));
    }

    private static GameplayHapticManager GetOrCreate()
    {
        if (instance != null) return instance;

        var root = new GameObject("[Gameplay Haptic Manager]");
        instance = root.AddComponent<GameplayHapticManager>();
        DontDestroyOnLoad(root);
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        MobileHapticPlatform.Prepare();
        GameEvents.OnHapticStateChanged += HandleHapticStateChanged;
    }

    private void PlayInternal(HapticStrength strength, int pulseCount)
    {
        var now = Time.unscaledTime;
        if (strength == HapticStrength.Soft && now - lastSoftTime < SoftCooldown)
            return;

        if (now < priorityUntil && (int)strength < (int)activePriority)
            return;

        StopActivePattern();

        if (strength == HapticStrength.Soft)
            lastSoftTime = now;

        activePriority = strength;
        priorityUntil = now + PatternPriorityDuration(strength, pulseCount);

        if (pulseCount <= 1)
        {
            MobileHapticPlatform.Play(strength);
            return;
        }

        activePattern = StartCoroutine(PlayPattern(strength, pulseCount));
    }

    private IEnumerator PlayPattern(HapticStrength strength, int pulseCount)
    {
        for (var pulse = 0; pulse < pulseCount; pulse++)
        {
            if (!GamePrefs.HapticEnable) break;
            MobileHapticPlatform.Play(strength);
            if (pulse < pulseCount - 1)
                yield return new WaitForSecondsRealtime(MediumPulseInterval);
        }

        activePattern = null;
    }

    private static float PatternPriorityDuration(HapticStrength strength, int pulseCount)
    {
        if (strength == HapticStrength.Hard)
            return HardPriorityDuration;
        if (pulseCount > 1)
            return MediumPulseInterval * pulseCount;
        return SoftCooldown;
    }

    private void StopActivePattern()
    {
        if (activePattern == null) return;
        StopCoroutine(activePattern);
        activePattern = null;
        MobileHapticPlatform.Cancel();
    }

    private void HandleHapticStateChanged(bool enabled)
    {
        if (enabled) return;
        StopActivePattern();
        MobileHapticPlatform.Cancel();
        priorityUntil = 0f;
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused) return;
        StopActivePattern();
        MobileHapticPlatform.Cancel();
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        GameEvents.OnHapticStateChanged -= HandleHapticStateChanged;
        StopActivePattern();
        MobileHapticPlatform.Shutdown();
        instance = null;
    }
}
