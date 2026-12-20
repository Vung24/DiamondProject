using UnityEngine;

public partial class KeyPrefs
{
    public static string MusicEnable = "MusicEnable";
    public static string SoundEnable = "SoundEnable";
    public static string HapticEnable = "HapticEnable";
    public static string Level = "Level";

    public static string IsNoAds = "IsNoAds";
    public static string IsAdsFree = "IsAdsFree";
    public static string UnlockedElement = "UnlockedElement";
    public static string BoosterCount = "BoosterCount_{0}";
    public static string LevelLoopData = "LevelLoopData";
    public static string IsCachedPopupWin = "IsCachedPopupWin";
    // public static string IsBoosterUnlocked = "IsBoosterUnlocked_{0}";
    public static string IsIAPFree = "IsIAPFree";
    public static string LastPlayTime = "LastPlayTime";
    public static string LastTimeLimit = "LastTimeLimit";
    public static string LastSortCount = "LastSortCount";
    public static string LastTotalCell = "LastTotalCell";
    public static string LastSolvedCell = "LastSolvedCell";
    public static string LastFailManner = "LastFailManner";
    public static string Gold = "Gold";
    public static string MKTCollectItem = "MKTCollectItem";
    public static string GoldWin = "GoldWin";
    public static string Theme = "Theme";
    public static string ThemeID = "ThemeID";
    // Progress Reward
    public static string RewardNextIndex = "RewardNextIndex";
    public static string MainRewardLastClaimedLevel = "MainRewardLastClaimedLevel";

    // Rate Us
    public static string NextRateLevel = "NextRateLevel";
    public static string HasStorageSlot = "HasStorageSlot";

    public static string OutOfLevel = "OutOfLevel";
    public static string PowerupTutorialSeen = "PowerupTutorialSeen";
    public static string ShopTutorialSeen = "ShopTutorialSeen";
    public static string CurrentAvatar = "CurrentAvatar";
    public static string CurrentFrame = "CurrentFrame";
    public static string CurrentAvatarName = "CurrentAvatarName";
    public static string CurrentFrameName = "CurrentFrameName";
    public static string PreviousAvatarName = "PreviousAvatarName";
    public static string OwnedCharacterSkins = "OwnedCharacterSkins";
    public static string OwnedAvatars = "OwnedAvatars";
    public static string OwnedFrames = "OwnedFrames";
    // Tim / lượt chơi
    public static string Hearts = "Hearts";
    public static string HeartsNextRegen = "HeartsNextRegen";
    public static string HeartInLevel = "HeartInLevel";
    public static string ChallengeInLevel = "ChallengeInLevel";

    #region Save Game Values
    // Launch / first-session routing (revamp-game-launch-flow)
    public static string AppLaunchCount = "AppLaunchCount";
    public static string HomeFlowUnlocked = "HomeFlowUnlocked";
    public static string HighestLevelUnlocked = "HighestLevelUnlocked";
    public static string Coin = "Coin";
    public static string DeadEnemyCount = "DeadEnemyCount";
    public static string UserName = "UserName";
    public static string PreviousUsername = "PreviousUsername";
    public static string TotalWatchedInterAds = "TotalWatchedInterAds";
    public static string TotalWatchedRewardAds = "TotalWatchedRewardAds";

    #endregion

    // Key lưu số lượng boost đang sở hữu, theo id (vd: "Boost_Vacuum").
    public static string Boost(string id) => $"Boost_{id}";

}
