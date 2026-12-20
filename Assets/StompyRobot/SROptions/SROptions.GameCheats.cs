using System;
using System.Collections.Generic;
using System.ComponentModel;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class SROptions
{
    [Category("Cheats - Network"), DisplayName("Force Offline")]
    [Description("Giả lập mất mạng để test popup và trạng thái khóa nút trong Unity.")]
    public bool DebugForceOffline
    {
        get => DebugNetwork.ForceNoInternet;
        set
        {
            DebugNetwork.ForceNoInternet = value;
            OnPropertyChanged(nameof(DebugForceOffline));
        }
    }

    
    [Category("Turn On MaxSDK Debugger")]
    [Description("Bật MaxSDK Debugger để xem log quảng cáo")]
    [SRDebugger.Sort(1)]
    public void EnableMaxSDKDebugger()
    {
        MaxSdk.ShowMediationDebugger();
    }
    private const string UnlimitedLivesEndKey = "GamePref_UnlimitedEndTime";

    [Category("Cheats - Economy"), DisplayName("Coins")]
    [NumberRange(0, 1000000), Increment(100)]
    public int DebugCoins
    {
        get => CoinSystem.Current;
        set
        {
            CoinSystem.Set(value);
            OnPropertyChanged(nameof(DebugCoins));
        }
    }

    [Category("Cheats - Economy"), DisplayName("Add 10,000 Coins")]
    public void AddTenThousandCoins()
    {
        CoinSystem.Add(10000);
        OnPropertyChanged(nameof(DebugCoins));
    }

    [Category("Cheats - Lives"), DisplayName("Hearts")]
    [NumberRange(0, 10), Increment(1)]
    public int DebugHearts
    {
        get => HeartSystem.Current;
        set
        {
            GamePrefs.Hearts = value;
            GamePrefs.HeartsNextRegen = GamePrefs.Hearts >= HeartConfig.Max
                ? "0"
                : DateTime.UtcNow.AddSeconds(HeartConfig.RegenSeconds).Ticks.ToString();
            PlayerPrefs.Save();
            GameEvents.RaiseHeartsChanged(GamePrefs.Hearts);
            OnPropertyChanged(nameof(DebugHearts));
        }
    }

    [Category("Cheats - Lives"), DisplayName("Unlimited Lives (24h)")]
    public bool DebugUnlimitedLives
    {
        get => HeartSystem.HasUnlimited;
        set
        {
            if (value)
                PlayerPrefs.SetString(UnlimitedLivesEndKey, DateTime.UtcNow.AddHours(24).Ticks.ToString());
            else
                PlayerPrefs.DeleteKey(UnlimitedLivesEndKey);

            PlayerPrefs.Save();
            GameEvents.RaiseHeartsChanged(HeartSystem.Current);
            OnPropertyChanged(nameof(DebugUnlimitedLives));
            OnPropertyChanged(nameof(DebugHearts));
        }
    }

    [Category("Cheats - Lives"), DisplayName("Refill Hearts")]
    public void RefillDebugHearts()
    {
        HeartSystem.Refill();
        OnPropertyChanged(nameof(DebugHearts));
    }

    [Category("Cheats - Entitlements"), DisplayName("No Ads")]
    public bool DebugNoAds
    {
        get => GamePrefs.IsNoAds;
        set
        {
            GamePrefs.IsNoAds = value;
            PlayerPrefs.Save();
            OnPropertyChanged(nameof(DebugNoAds));
        }
    }

    [Category("Cheats - Entitlements"), DisplayName("Storage Slot")]
    public bool DebugStorageSlot
    {
        get => GamePrefs.HasStorageSlot;
        set
        {
            GamePrefs.HasStorageSlot = value;
            OnPropertyChanged(nameof(DebugStorageSlot));
        }
    }

    [Category("Cheats - Progress"), DisplayName("Current Level")]
    [NumberRange(1, 1000), Increment(1)]
    public int DebugLevel
    {
        get => Mathf.Max(1, CampaignProgress.Current);
        set
        {
            SetDebugLevel(Mathf.Max(1, value));
            OnPropertyChanged(nameof(DebugLevel));
        }
    }

    [Category("Cheats - Progress"), DisplayName("Reload Current Scene")]
    public void ReloadCurrentScene()
    {
        var activeScene = SceneManager.GetActiveScene();
        if (activeScene.name == "Home" || activeScene.name == "Game")
            AddressableSceneLoader.LoadScene(activeScene.name);
        else
            SceneManager.LoadScene(activeScene.buildIndex);
    }

    [Category("Cheats - Gameplay"), DisplayName("Near Timeout (Test Warning VFX)")]
    [Description("Sets the current level timer near timeout and shows the warning VFX immediately.")]
    public void TestNearTimeoutWarning()
    {
        var timeManager = UnityEngine.Object.FindFirstObjectByType<TimeManager>();
        if (timeManager == null)
        {
            Debug.LogWarning("[GameDebug] TimeManager was not found in the current scene.");
            return;
        }

        timeManager.DebugSetNearTimeout();
    }

    [Category("Cheats - Boosts"), DisplayName("Vacuum")]
    [NumberRange(0, 99), Increment(1)]
    public int DebugVacuum
    {
        get => BoostInventory.GetCount(BoostType.Vacuum);
        set => SetBoostCount(BoostType.Vacuum, value, nameof(DebugVacuum));
    }

    [Category("Cheats - Boosts"), DisplayName("Freeze")]
    [NumberRange(0, 99), Increment(1)]
    public int DebugFreeze
    {
        get => BoostInventory.GetCount(BoostType.Freeze);
        set => SetBoostCount(BoostType.Freeze, value, nameof(DebugFreeze));
    }

    [Category("Cheats - Boosts"), DisplayName("Swap")]
    [NumberRange(0, 99), Increment(1)]
    public int DebugSwap
    {
        get => BoostInventory.GetCount(BoostType.Swap);
        set => SetBoostCount(BoostType.Swap, value, nameof(DebugSwap));
    }

    [Category("Cheats - Boosts"), DisplayName("Wand")]
    [NumberRange(0, 99), Increment(1)]
    public int DebugWand
    {
        get => BoostInventory.GetCount(BoostType.Wand);
        set => SetBoostCount(BoostType.Wand, value, nameof(DebugWand));
    }

    [Category("Cheats - Boosts"), DisplayName("Add Tray")]
    [NumberRange(0, 99), Increment(1)]
    public int DebugAddTray
    {
        get => BoostInventory.GetCount(BoostType.AddTray);
        set => SetBoostCount(BoostType.AddTray, value, nameof(DebugAddTray));
    }

    [Category("Cheats - Boosts"), DisplayName("Set All Boosts To 99")]
    public void MaxAllBoosts()
    {
        foreach (BoostType type in Enum.GetValues(typeof(BoostType)))
            BoostInventory.SetCount(type, 99);

        RefreshBoostUi();
        OnPropertyChanged(nameof(DebugVacuum));
        OnPropertyChanged(nameof(DebugFreeze));
        OnPropertyChanged(nameof(DebugSwap));
        OnPropertyChanged(nameof(DebugWand));
        OnPropertyChanged(nameof(DebugAddTray));
    }

    private static void SetDebugLevel(int level)
    {
        GamePrefs.Level = level;

        var data = CampaignSaveSystem.Load();
        data.currentLevelNumber = level;
        data.completedLevels ??= new List<int>();
        data.completedLevels.Clear();
        for (var completedLevel = 1; completedLevel < level; completedLevel++)
            data.completedLevels.Add(completedLevel);

        CampaignSaveSystem.Save(data);
        PlayerPrefs.Save();
    }

    private void SetBoostCount(BoostType type, int value, string propertyName)
    {
        BoostInventory.SetCount(type, Mathf.Clamp(value, 0, 99));
        RefreshBoostUi();
        OnPropertyChanged(propertyName);
    }

    private static void RefreshBoostUi()
    {
        var manager = UnityEngine.Object.FindFirstObjectByType<BoostManager>();
        if (manager != null) manager.RefreshBoosterStates();
    }
}
