using UnityEngine;

public partial class GamePrefs
{
    public static string FormatCoin(int amount)
    {
        if (amount < 1000) return amount.ToString();
        float k = amount / 1000f;
        return $"{k:0.##}k";
    }
    // public static bool MusicEnable
    // {
    //     get => PlayerPrefs.GetInt(KeyPrefs.MusicEnable, 1) == 1;
    //     set
    //     {
    //         GlobalValues.MusicEnable = value;
    //         PlayerPrefs.SetInt(KeyPrefs.MusicEnable, value ? 1 : 0);
    //         GameEvents.OnMusicStateChanged?.Invoke(value);
    //     }
    // }
    public static bool SoundEnable
    {
        get => PlayerPrefs.GetInt(KeyPrefs.SoundEnable, 1) == 1;
        set
        {
            GlobalValues.SoundEnable = value;
            PlayerPrefs.SetInt(KeyPrefs.SoundEnable, value ? 1 : 0);
            GameEvents.OnSoundStateChanged?.Invoke(value);
        }
    }
    public static bool MusicEnable
    {
        get => PlayerPrefs.GetInt(KeyPrefs.MusicEnable, 1) == 1;
        set
        {
            GlobalValues.MusicEnable = value;
            PlayerPrefs.SetInt(KeyPrefs.MusicEnable, value ? 1 : 0);
            GameEvents.OnMusicStateChanged?.Invoke(value);
        }
    }
    public static bool HapticEnable
    {
        get => PlayerPrefs.GetInt(KeyPrefs.HapticEnable, 1) == 1;
        set
        {
            GlobalValues.HapticEnable = value;
            PlayerPrefs.SetInt(KeyPrefs.HapticEnable, value ? 1 : 0);
            GameEvents.OnHapticStateChanged?.Invoke(value);
        }
    }
    public static int Level
    {
        get => PlayerPrefs.GetInt(KeyPrefs.Level, 1);
        set
        {
            PlayerPrefs.SetInt(KeyPrefs.Level, value);
            // GameEvents.OnLevelChanged?.Invoke(value);
        }
    }
    public static bool HomeFlowUnlocked
    {
        get => PlayerPrefs.GetInt(KeyPrefs.HomeFlowUnlocked, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(KeyPrefs.HomeFlowUnlocked, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
    public static bool IsNoAds
    {
        get => PlayerPrefs.GetInt(KeyPrefs.IsNoAds, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(KeyPrefs.IsNoAds, value ? 1 : 0);
            if (value) AdsUtils.HideBanner();
            GameEvents.RaiseNoAdsChanged();
        }
    }
    public static bool HasStorageSlot
    {
        get => PlayerPrefs.GetInt(KeyPrefs.HasStorageSlot, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(KeyPrefs.HasStorageSlot, value ? 1 : 0);
            PlayerPrefs.Save();
            GameEvents.RaiseStorageSlotUnlocked();
        }
    }
    public static bool IsAdsFree
    {
        get => PlayerPrefs.GetInt(KeyPrefs.IsAdsFree, 0) == 1;
        set => PlayerPrefs.SetInt(KeyPrefs.IsAdsFree, value ? 1 : 0);
    }
    public static int Coin
    {
        get => PlayerPrefs.GetInt(KeyPrefs.Coin, 0);
        set => PlayerPrefs.SetInt(KeyPrefs.Coin, Mathf.Max(0, value));
    }
    public static bool IsGamePaused = false;
    public static bool IsIceFrozen = false;
    public static bool IsUIBlocked = false;
    public static bool IsShopTutorialPanelActive = false;
    // ── Tim / lượt chơi (logic hồi/đời lượt nằm ở HeartSystem) ───────────────────
    // Số tim hiện có; mặc định đầy, kẹp trong [0, Max].
    public static int Hearts
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(KeyPrefs.Hearts, HeartConfig.Max), 0, HeartConfig.Max);
        set => PlayerPrefs.SetInt(KeyPrefs.Hearts, Mathf.Clamp(value, 0, HeartConfig.Max));
    }

    // Mốc hồi tim kế tiếp, lưu dạng ticks (long) -> string vì PlayerPrefs không có long.
    public static string HeartsNextRegen
    {
        get => PlayerPrefs.GetString(KeyPrefs.HeartsNextRegen, "0");
        set => PlayerPrefs.SetString(KeyPrefs.HeartsNextRegen, value);
    }

    // Đang trong 1 lượt chơi (commit chưa kết toán — để trừ tim khi thua/thoát/kill app).
    public static bool HeartInLevel
    {
        get => PlayerPrefs.GetInt(KeyPrefs.HeartInLevel, 0) == 1;
        set => PlayerPrefs.SetInt(KeyPrefs.HeartInLevel, value ? 1 : 0);
    }

    // Daily Challenge có lượt chơi riêng, không dùng hoặc tiêu hao tim campaign.
    public static bool ChallengeInLevel
    {
        get => PlayerPrefs.GetInt(KeyPrefs.ChallengeInLevel, 0) == 1;
        set => PlayerPrefs.SetInt(KeyPrefs.ChallengeInLevel, value ? 1 : 0);
    }
    public static string UserName
    {
        get => PlayerPrefs.GetString("UserName", "");
        set => PlayerPrefs.SetString("UserName", value);
    }

    public static string PreviousUsername
    {
        get => PlayerPrefs.GetString("PreviousUsername", "");
        set => PlayerPrefs.SetString("PreviousUsername", value);
    }

    public static string CurrentAvatarID
    {
        get => PlayerPrefs.GetString("CurrentAvatar", "Normal");
        set => PlayerPrefs.SetString("CurrentAvatar", value);
    }

    public static string CurrentAvatarName
    {
        get => PlayerPrefs.GetString("CurrentAvatarName", "Normal");
        set => PlayerPrefs.SetString("CurrentAvatarName", value);
    }

    public static string PreviousAvatarName
    {
        get => PlayerPrefs.GetString("PreviousAvatarName", "");
        set => PlayerPrefs.SetString("PreviousAvatarName", value);
    }

    public static string CurrentFrameID
    {
        get => PlayerPrefs.GetString("CurrentFrame", "Normal");
        set => PlayerPrefs.SetString("CurrentFrame", value);
    }

    public static string CurrentFrameName
    {
        get => PlayerPrefs.GetString("CurrentFrameName", "Normal");
        set => PlayerPrefs.SetString("CurrentFrameName", value);
    }

    public static bool IsAvatarOwned(string avatarName)
    {
        if (avatarName == "Normal") return true;
        string raw = PlayerPrefs.GetString("OwnedAvatars", "");
        return ("," + raw + ",").Contains("," + avatarName + ",");
    }

    public static void SetAvatarOwned(string avatarName)
    {
        if (IsAvatarOwned(avatarName)) return;
        string raw = PlayerPrefs.GetString("OwnedAvatars", "");
        PlayerPrefs.SetString("OwnedAvatars", raw.Length > 0 ? raw + "," + avatarName : avatarName);
        PlayerPrefs.Save();
    }

    public static bool IsFrameOwned(string frameName)
    {
        if (frameName == "Normal") return true;
        string raw = PlayerPrefs.GetString("OwnedFrames", "");
        return ("," + raw + ",").Contains("," + frameName + ",");
    }

    public static void SetFrameOwned(string frameName)
    {
        if (IsFrameOwned(frameName)) return;
        string raw = PlayerPrefs.GetString("OwnedFrames", "");
        PlayerPrefs.SetString("OwnedFrames", raw.Length > 0 ? raw + "," + frameName : frameName);
        PlayerPrefs.Save();
    }
    // Số lượng boost đang sở hữu, lưu theo id.
    public static int GetBoost(string id) => PlayerPrefs.GetInt(KeyPrefs.Boost(id), 3);
    public static void SetBoost(string id, int count) => PlayerPrefs.SetInt(KeyPrefs.Boost(id), Mathf.Max(0, count));

    // (Đã bỏ GamePref.Lives — hệ mạng thống nhất về HeartSystem. "Unlimited" vẫn dùng cho tim vô hạn.)

    public static bool HasUnlimitedLives()
    {
        string endTimeStr = PlayerPrefs.GetString("GamePref_UnlimitedEndTime", string.Empty);
        if (string.IsNullOrEmpty(endTimeStr)) return false;
        if (long.TryParse(endTimeStr, out long utcTicks) && utcTicks > 0)
        {
            try { return System.DateTime.UtcNow < new System.DateTime(utcTicks, System.DateTimeKind.Utc); }
            catch (System.ArgumentOutOfRangeException) { return false; }
        }
        // Tương thích dữ liệu đã lưu bởi các bản cũ.
        if (System.DateTime.TryParse(endTimeStr, out System.DateTime endTime))
        {
            return System.DateTime.UtcNow < endTime.ToUniversalTime();
        }
        return false;
    }
    #region Ads
    public static int TotalWatchedInterAd
    {
        get => PlayerPrefs.GetInt(KeyPrefs.TotalWatchedInterAds, 0);
        set
        {
            PlayerPrefs.SetInt(KeyPrefs.TotalWatchedInterAds, value);
            if (AnalyticManager.Instance != null)
            {
                AnalyticManager.OnTotalWatchedInterAds?.Invoke(value);
            }
        }
    }
    public static int TotalWatchedRewardAd
    {
        get => PlayerPrefs.GetInt(KeyPrefs.TotalWatchedRewardAds, 0);
        set
        {
            PlayerPrefs.SetInt(KeyPrefs.TotalWatchedRewardAds, value);
            if (AnalyticManager.Instance != null)
            {
                AnalyticManager.OnTotalWatchedRewardAds?.Invoke(value);
            }
        }
    }
    #endregion
}

