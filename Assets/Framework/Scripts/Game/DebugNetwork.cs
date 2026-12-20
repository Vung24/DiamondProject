using UnityEngine;

public static class DebugNetwork
{
    public static bool ForceNoInternet = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        ForceNoInternet = false;
    }
}
