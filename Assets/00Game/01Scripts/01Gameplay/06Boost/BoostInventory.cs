
public static class BoostInventory
{
    public static int GetCount(BoostType type) => GamePrefs.GetBoost(type.ToString());

    public static void SetCount(BoostType type, int count)
    {
        GamePrefs.SetBoost(type.ToString(), count);
        UnityEngine.PlayerPrefs.Save();
    }

    public static bool CanUse(BoostType type) => GetCount(type) > 0;

    public static void Grant(
        BoostType type,
        int quantity = 1,
        string location = "unknown",
        string manner = "system")
    {
        if (quantity <= 0) return;
        SetCount(type, GetCount(type) + quantity);
        string analyticsLocation = string.IsNullOrWhiteSpace(location) ? "unknown" : location;
        string analyticsManner = string.IsNullOrWhiteSpace(manner) ? "system" : manner;
        AnalyticsProduct.BoosterReceive(
            type,
            analyticsLocation,
            analyticsManner,
            quantity);
        AnalyticsResouces.InCome(
            analyticsLocation,
            analyticsManner,
            ResourceType.booster,
            type.ToString(),
            quantity);
    }

    public static bool Use(
        BoostType type,
        string location,
        string reward)
    {
        var count = GetCount(type);
        if (count <= 0) return false;

        SetCount(type, count - 1);
        AnalyticsResouces.OutCome(
            string.IsNullOrWhiteSpace(location) ? "unknown" : location,
            string.IsNullOrEmpty(reward)
                ? type.ToString()
                : (string.IsNullOrWhiteSpace(reward) ? "system" : reward),
            ResourceType.booster,
            1);
        return true;
    }

    public static bool CanBuy(BoostType type, int quantity = 1)
        => quantity > 0 && CoinSystem.CanAfford(RemoteConfigBoost.GetPrice(type) * quantity);

    public static bool Buy(
        BoostType type,
        int quantity = 1,
        string location = "unknown",
        string reward = null)
    {
        if (quantity <= 0) return false;

        var price = RemoteConfigBoost.GetPrice(type) * quantity;
        if (!CoinSystem.TrySpend(price, location, string.IsNullOrEmpty(reward) ? type.ToString() : reward))
            return false;

        Grant(type, quantity, location, "coin");
        return true;
    }
}
