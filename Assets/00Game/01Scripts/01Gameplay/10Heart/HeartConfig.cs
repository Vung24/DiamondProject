using UnityEngine;



public static class HeartConfig
{
    public static int Max { get; private set; } = 5;
    public static int RegenSeconds { get; private set; } = 30 * 60;

    public static void Configure(int max, int regenSeconds)
    {
        Max = Mathf.Max(1, max);
        RegenSeconds = Mathf.Max(1, regenSeconds);
    }
}
