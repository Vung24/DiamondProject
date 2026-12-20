
public static class TrayUnlockConfig
{
    public static int UnlockLevel =>
        RemoteConfig.instanceSafe.TrayUnlockLevel;

    public static int AddPrice =>
        RemoteConfig.instanceSafe.TrayAddPrice;

    public static int MaxAddedRows =>
        RemoteConfig.instanceSafe.MaxTrayAddCount;

    public static int MaxCoinRows =>
        RemoteConfig.instanceSafe.MaxTrayCoinAddCount;
}
