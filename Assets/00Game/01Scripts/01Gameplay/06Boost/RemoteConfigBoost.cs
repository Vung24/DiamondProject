
public static class RemoteConfigBoost
{
    public static float GetFreezeDuration(float fallbackSeconds = 30f)
    {
        RemoteConfig config = RemoteConfig.instanceSafe;
        return config.BoosterFreezeDuration > 0
            ? config.BoosterFreezeDuration
            : fallbackSeconds;
    }

    public static int GetPrice(BoostType type)
    {
        RemoteConfig config = RemoteConfig.instanceSafe;

        switch (type)
        {
            case BoostType.AddTray:
                return config.BoosterAddTrayPrice;
            case BoostType.Vacuum:
                return config.BoosterVacuumPrice;
            case BoostType.Freeze:
                return config.BoosterFreezePrice;
            case BoostType.Swap:
                return config.BoosterSwapPrice;
            case BoostType.Wand:
                return config.BoosterWandPrice;
            default:
                return 0;
        }
    }
}
