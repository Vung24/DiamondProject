using UnityEngine;
using System.Collections.Generic;
public partial class RemoteConfig
{
    [Header("Game")]
    public bool AdminTool = true;
    public LevelUnlockConfig LevelUnlockConfig = new LevelUnlockConfig
    {
        UnlockHome = 5,
        UnlockShop = 5,
        UnlockDailyChallenge = 20,
        UnlockAlbum = 40,
        UnlockLeaderBoard = 50
    };
    public DailyChallengeConfig DailyChallengeConfig = new DailyChallengeConfig();
    public AdsConfig AdsConfig = new AdsConfig
    {
        Banner = new BannerConfig { Enable = true, Day = 0, Level = 3, TimeUnlock = 0 },
        Interstitial = new InterstitialConfig
        {
            Enable = true,
            EnableInterAll = true,
            EnableInterStep = true,
            Level = 4,
            Day = 0,
            TimeUnlock = 0,
            CdAny = 30,
            CdInter = 30,
            InterCountdownAnnounce = 3,
            EnableInterReward = false,
            RewardList = new List<InterstitialRewardConfig>
            {
                new InterstitialRewardConfig { Type = RewardType.HP, Quantity = 1, Weight = 100 }
            },

            // Keep current defaults until the new policy is wired into AdsUtils.
            FirstCooldownTime = 60,
            LastCooldownTime = 15,
            LevelChangeCooldownTime = 20
        },
        Reward = new RewardConfig { Enable = true, Day = 0, Level = 0 },
        Mrec = new MRECConfig { Enable = true, Day = 0, Level = 0, TimeUnlock = 0 },
        AOA = new AOAConfig { Enable = true, Day = 0, Level = 9, TimeUnlock = 30, TimeOpen = 2 }
    };
    public RemoveAdConfig RemoveAdConfig = new RemoveAdConfig
    {
        ProductId = "com.diamond.puzzle.game.remove_ads_bundle",
        FallbackPriceText = "$9.99",
        Enable = true,
        FirstSaleInter = 20,
        FirstSaleDay = 3,
        LastSaleInter = 50,
        LastSaleDay = 7,
        Duration = 0,
        RemoveInter = true,
        RemoveBanner = true,
        RemoveMREC = true,
        RemoveAOA = true,
        enableBonus = false,
        EnableRemind = true,
        CountDownRemind = 30,
        UnlockStorageSlot = true,
        BonusCoin = 1500,
        BonusVacuum = 4,
        BonusFreeze = 4,
        BonusSwap = 4,
        BonusWand = 4
    };
    public RemoveAdConfig RemoveAdsOnlyConfig = new RemoveAdConfig
    {
        ProductId = "com.diamond.puzzle.game.remove_ads",
        FallbackPriceText = "$3.99",
        Enable = true,
        RemoveInter = true,
        RemoveBanner = true,
        RemoveMREC = true,
        RemoveAOA = true
    };


    [Header("Booster - Price")]
    public int BoosterAddTrayPrice = 200;
    public int BoosterVacuumPrice = 250;
    public int BoosterFreezePrice = 300;
    public int BoosterSwapPrice = 300;
    public int BoosterWandPrice = 350;

    [Header("Booster - Duration (seconds)")]
    public int BoosterFreezeDuration = 30;

    [Header("Booster - Unlock Level")]
    public int BoosterAddTrayUnlockLevel = 3;
    public int BoosterWandUnlockLevel = 5;
    public int BoosterVacuumUnlockLevel = 9;
    public int BoosterSwapUnlockLevel = 7;
    public int BoosterFreezeUnlockLevel = 11;

    [Header("Tray")]
    public int TrayUnlockLevel = 3;
    public int TrayAddPrice = 300;
    // Số hàng phụ tối đa có thể thêm, không tính hàng tray ban đầu.
    public int MaxTrayAddCount = 2;
    // Số hàng phụ đầu tiên được mở bằng coin; các hàng còn lại dùng rewarded ads.
    public int MaxTrayCoinAddCount = 2;

    public void InitConfigValues()
    {
        // Migrate the legacy Remote Config pair that shipped with these two
        // unlock levels reversed. Keep other server-configured values intact.
        if (BoosterSwapUnlockLevel == 9 && BoosterVacuumUnlockLevel == 7)
        {
            BoosterSwapUnlockLevel = 7;
            BoosterVacuumUnlockLevel = 9;
        }
    }

    [Header("Coin")]
    public int CoinPerCoin = 5;
    public int CoinClaimWinLevel = 80;
    public int CoinRewardWinAd = 20;
    public int AvatarUnlockPrice = 100;
    public int FrameUnlockPrice = 100;

    [Header("Init")]
    // Thời gian chờ tối thiểu ở màn Init (giây). Firebase key: "InitLoadingTime".
    public float InitLoadingTime = 2f;
    [Header("Notification")]
    // Week-hour schedule (0=Mon 0h, 25=Tue 1h, 167=Sun 23h)
    // Default: Mon-Fri 12h, Sat-Sun 10h+12h
    public int[] NotificationSchedule = new int[] { 12, 36, 60, 84, 108, 130, 132, 154, 156 };

}
