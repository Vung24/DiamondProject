using System.Collections.Generic;
using UnityEngine;

public static class BoosterTutorialProgress
{
    private const string PreferencePrefix = "BoosterIntroShown_";

    public static bool HasBeenShown(BoostType type) =>
        PlayerPrefs.GetInt(GetKey(type), 0) == 1;

    public static void MarkAsShown(BoostType type)
    {
        PlayerPrefs.SetInt(GetKey(type), 1);
        PlayerPrefs.Save();
    }

    public static void Clear(BoostType type) => PlayerPrefs.DeleteKey(GetKey(type));

    public static void RepairPrematureFlags(IEnumerable<BoosterIntroEntry> entries, int currentLevel)
    {
        var changed = false;
        foreach (var entry in entries)
        {
            if (entry == null || !HasBeenShown(entry.Type)) continue;
            if (currentLevel >= BoostUnlockConfig.GetUnlockLevel(entry.Type)) continue;
            Clear(entry.Type);
            changed = true;
        }
        if (changed) PlayerPrefs.Save();
    }

    public static void ClearAll(IEnumerable<BoosterIntroEntry> entries)
    {
        foreach (var entry in entries)
            if (entry != null) Clear(entry.Type);
        PlayerPrefs.Save();
    }

    private static string GetKey(BoostType type) => PreferencePrefix + type;
}
