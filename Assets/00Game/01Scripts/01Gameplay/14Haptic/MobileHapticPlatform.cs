using System;
using System.Runtime.InteropServices;
using UnityEngine;

internal static class MobileHapticPlatform
{
    private const int SoftDurationMs = 12;
    private const int SoftAmplitude = 45;
    private const int MediumDurationMs = 40;
    private const int MediumAmplitude = 200;
    private const int HardDurationMs = 90;
    private const int HardAmplitude = 255;

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject vibrator;
    private static int androidSdk;
    private static bool androidInitializationAttempted;
#endif

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void DiamondPuzzle_HapticPrepare();

    [DllImport("__Internal")]
    private static extern void DiamondPuzzle_HapticImpact(int strength);

    [DllImport("__Internal")]
    private static extern void DiamondPuzzle_HapticSuccess();
#endif

    public static bool IsSupported
    {
        get
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            return SystemInfo.supportsVibration;
#else
            return false;
#endif
        }
    }

    public static void Prepare()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        EnsureAndroidVibrator();
#elif UNITY_IOS && !UNITY_EDITOR
        DiamondPuzzle_HapticPrepare();
#endif
    }

    public static void Play(HapticStrength strength)
    {
        if (!IsSupported) return;

#if UNITY_ANDROID && !UNITY_EDITOR
        switch (strength)
        {
            case HapticStrength.Soft:
                PlayAndroid(SoftDurationMs, SoftAmplitude);
                break;
            case HapticStrength.Medium:
                PlayAndroid(MediumDurationMs, MediumAmplitude);
                break;
            case HapticStrength.Hard:
                PlayAndroid(HardDurationMs, HardAmplitude);
                break;
        }
#elif UNITY_IOS && !UNITY_EDITOR
        if (strength == HapticStrength.Hard)
            DiamondPuzzle_HapticSuccess();
        else
            DiamondPuzzle_HapticImpact(strength == HapticStrength.Soft ? 0 : 1);
#endif
    }

    public static void Cancel()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            vibrator?.Call("cancel");
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Cannot cancel Android haptic: {exception.Message}");
        }
#endif
    }

    public static void Shutdown()
    {
        Cancel();
#if UNITY_ANDROID && !UNITY_EDITOR
        vibrator?.Dispose();
        vibrator = null;
        androidInitializationAttempted = false;
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static void EnsureAndroidVibrator()
    {
        if (vibrator != null || androidInitializationAttempted) return;
        androidInitializationAttempted = true;

        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");

            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            androidSdk = version.GetStatic<int>("SDK_INT");
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Cannot initialize Android haptic: {exception.Message}");
        }
    }

    private static void PlayAndroid(int durationMs, int amplitude)
    {
        EnsureAndroidVibrator();
        if (vibrator == null) return;

        try
        {
            if (androidSdk >= 26)
            {
                using var vibrationEffect = new AndroidJavaClass("android.os.VibrationEffect");
                using var effect = vibrationEffect.CallStatic<AndroidJavaObject>(
                    "createOneShot",
                    (long)Mathf.Max(1, durationMs),
                    Mathf.Clamp(amplitude, 1, 255));
                vibrator.Call("vibrate", effect);
            }
            else
            {
                vibrator.Call("vibrate", (long)Mathf.Max(1, durationMs));
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Cannot play Android haptic: {exception.Message}");
        }
    }
#endif
}
