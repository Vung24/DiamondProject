
public static class BoostUnlockConfig
{
    public static int GetUnlockLevel(BoostType type)
    {
        RemoteConfig config = RemoteConfig.instanceSafe;

        switch (type)
        {
            case BoostType.AddTray:
                return config.BoosterAddTrayUnlockLevel;
            case BoostType.Vacuum:
                return config.BoosterVacuumUnlockLevel;
            case BoostType.Freeze:
                return config.BoosterFreezeUnlockLevel;
            case BoostType.Swap:
                return config.BoosterSwapUnlockLevel;
            case BoostType.Wand:
                return config.BoosterWandUnlockLevel;
            default:
                return 1;
        }
    }
}
