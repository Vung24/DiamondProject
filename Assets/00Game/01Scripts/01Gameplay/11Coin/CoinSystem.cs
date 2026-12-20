using UnityEngine;



public static class CoinSystem
{
    public static int Current => GamePrefs.Coin;

    public static bool CanAfford(int amount) => GamePrefs.Coin >= amount;

    public static void Add(
        int amount,
        string location = "unknown",
        string manner = "system")
    {
        if (amount <= 0) return;
        GamePrefs.Coin += amount;
        Save();
        Changed();
        AnalyticsResouces.InCome(
            string.IsNullOrWhiteSpace(location) ? "unknown" : location,
            string.IsNullOrWhiteSpace(manner) ? "system" : manner,
            ResourceType.coin,
            ResourceType.coin.ToString(),
            amount);
    }


    public static bool TrySpend(
        int amount,
        string location,
        string reward)
    {
        if (amount <= 0) return true;
        if (GamePrefs.Coin < amount) return false;
        GamePrefs.Coin -= amount;
        Save();
        Changed();
        AnalyticsResouces.OutCome(
            string.IsNullOrWhiteSpace(location) ? "unknown" : location,
            string.IsNullOrWhiteSpace(reward) ? "system" : reward,
            ResourceType.coin,
            amount);
        return true;
    }


    public static void Set(int amount)
    {
        GamePrefs.Coin = amount;
        Save();
        Changed();
    }

    private static void Save() => PlayerPrefs.Save();
    private static void Changed() => GameEvents.RaiseCoinsChanged(GamePrefs.Coin);
}
