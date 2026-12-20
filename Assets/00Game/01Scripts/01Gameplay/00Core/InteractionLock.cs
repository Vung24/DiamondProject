using UnityEngine;

public static class InteractionLock
{
    private const float SafetySeconds = 5f;

    private static int active;
    private static int inputActive;
    private static float deadline;

    public static bool IsLocked
    {
        get
        {
            ClearExpiredLocks();
            return active > 0;
        }
    }

    public static bool IsInputLocked
    {
        get
        {
            ClearExpiredLocks();
            return inputActive > 0;
        }
    }

    public static void Acquire()
    {
        ClearExpiredLocks();
        active++;
        Touch();
    }

    public static void Release()
    {
        ClearExpiredLocks();
        // Input locks also contribute to active, but must be released separately.
        if (active <= inputActive) return;
        active--;
        Touch();
    }

    public static void AcquireInput()
    {
        ClearExpiredLocks();
        active++;
        inputActive++;
        Touch();
    }

    public static void ReleaseInput()
    {
        ClearExpiredLocks();
        if (inputActive <= 0) return;
        inputActive--;
        active--;
        Touch();
    }

    public static void Reset()
    {
        active = 0;
        inputActive = 0;
        deadline = 0f;
    }

    private static void ClearExpiredLocks()
    {
        if (active <= 0 || Time.unscaledTime < deadline) return;
        Reset();
    }

    private static void Touch() => deadline = Time.unscaledTime + SafetySeconds;
}
