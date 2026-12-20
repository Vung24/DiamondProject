
using System;
using System.Globalization;
using GameIAP;
using UnityEngine;

[Serializable]
public class AnalyticData
{
    public int LastLevel;
    // Kept for compatibility with saves written before mode-specific properties existed.
    public int LevelMax;
    public int LevelMaxClassic;
    public int LevelMaxDaily;
    public int LevelMaxPast;
    public int TotalHeart;
    public int TotalBackGame;
    public int ValueBackGame;
    public int SessionBack;
    public int TotalGoldOutCome;
    public int TotalGoldInCome;
    public int IapCount;
    public int IapRev;
    public int TotalWatchedInterAds;
    public int TotalWatchedRewardAds;
    public int Day;
    public int DayLogin;
    public int GameCount;
    public int GameCountByLevel;
    public int GameCountClassic;
    public int GameCountDaily;
    public int GameCountPast;
    public string GameCountMode;
    public int GameCountLevel;
    public int GameCountMonth;
    public int GameCountYear;
    public float PlayTime;
    public float PlayTimeAds;

    public int GetPlayTime => (int)PlayTime;

    public void NewData()
    {
        LastLevel = 0;
        LevelMax = 0;
        LevelMaxClassic = 0;
        LevelMaxDaily = 0;
        LevelMaxPast = 0;
        TotalHeart = 5;
        TotalGoldOutCome = 0;
        TotalGoldInCome = 0;
        IapCount = 0;
        IapRev = 0;
        TotalWatchedInterAds = 0;
        TotalWatchedRewardAds = 0;
        Day = 0;
        DayLogin = 0;
        PlayTime = 0;
        PlayTimeAds = 0;
        GameCount = 0;
        GameCountByLevel = 0;
        GameCountClassic = 0;
        GameCountDaily = 0;
        GameCountPast = 0;
        GameCountMode = string.Empty;
        GameCountLevel = 0;
        GameCountMonth = 0;
        GameCountYear = 0;
    }
}

public class AnalyticManager : Singleton<AnalyticManager>
{
    public static Action OnIapCount;
    public static Action<int> OnTotalWatchedInterAds;
    public static Action<int> OnTotalWatchedRewardAds;
    public static Action<float> OnUpdatePlayTimeAds;

    [NonSerialized] public AnalyticData Data;

    private const float PlaytimePropertyPushInterval = 15f;

    private int _currentGold;
    private long _playtimeCache = 0;
    private long _playtimeAdsCache = 0;
    private int _lastFTUEMins = 0;
    private float _timeSinceLastPush = 0f;

    private static DateTime startDate;
    private const string KeySave = "data_analytic";
    private const string KeyDateInitialized = "DateInitialized";
    private bool _isLoad = false;
    private bool _hasFireNoSpace;
    private AnalyticsLevelContext _activeLevelContext;
    private bool _hasActiveLevel;
    private int _nextLevelStepMilestone = 10;
    private bool _isLevelRevived;

    protected override void Awake()
    {
        base.Awake();

        Init();

        OnIapCount += UpdateIapCount;
        OnTotalWatchedInterAds += UpdateTotalWatchedInterAds;
        OnTotalWatchedRewardAds += UpdateTotalWatchedRewardAds;
        OnUpdatePlayTimeAds += UpdatePlayTimeAds;

        GameEvents.OnLevelStarted += OnLevelStarted;
        GameEvents.OnWin += OnLevelWon;
        GameEvents.OnLevelFailed += OnLevelFailed;
        GameEvents.OnRevive += OnLevelRevived;
        GameEvents.OnProgressChanged += OnLevelProgressChanged;
        GameEvents.OnBoosterUsed += OnBoosterUsed;
        GameEvents.OnLevelInterrupted += OnLevelInterrupted;
        GameEvents.OnCoinsChanged += OnGoldUpdated;
        GameEvents.OnHeartsChanged += OnLifeUpdated;
        IAPManager.OnPurchaseCompleted += OnPurchaseCompleted;
    }

    protected void OnDestroy()
    {
        OnIapCount -= UpdateIapCount;
        OnTotalWatchedInterAds -= UpdateTotalWatchedInterAds;
        OnTotalWatchedRewardAds -= UpdateTotalWatchedRewardAds;
        OnUpdatePlayTimeAds -= UpdatePlayTimeAds;

        GameEvents.OnLevelStarted -= OnLevelStarted;
        GameEvents.OnWin -= OnLevelWon;
        GameEvents.OnLevelFailed -= OnLevelFailed;
        GameEvents.OnRevive -= OnLevelRevived;
        GameEvents.OnProgressChanged -= OnLevelProgressChanged;
        GameEvents.OnBoosterUsed -= OnBoosterUsed;
        GameEvents.OnLevelInterrupted -= OnLevelInterrupted;
        GameEvents.OnCoinsChanged -= OnGoldUpdated;
        GameEvents.OnHeartsChanged -= OnLifeUpdated;
        IAPManager.OnPurchaseCompleted -= OnPurchaseCompleted;

        if (FirebaseSDK.Instance != null)
        {
            FirebaseSDK.Instance.OnFirebaseReady -= OnFirebaseReady;
        }
    }

    private void Start()
    {
        _currentGold = GamePrefs.Coin;
        Data.TotalHeart = HeartSystem.Current;

        if (FirebaseSDK.Status == FirebaseSDK.FirebaseStatus.Ready)
        {
            LogUserProperties();
        }
        else if (FirebaseSDK.Instance != null)
        {
            FirebaseSDK.Instance.OnFirebaseReady += OnFirebaseReady;
        }

        AnalyticsFTUE.PlayGameDay(Data.DayLogin);
        AnalyticsFTUE.PlayGameSession(Data.SessionBack);

        _isLoad = true;
    }

    private void OnFirebaseReady()
    {
        LogUserProperties();
    }

    private void Init()
    {
        if (PlayerPrefs.HasKey(KeySave))
        {
            try
            {
                Data = JsonUtility.FromJson<AnalyticData>(PlayerPrefs.GetString(KeySave));
            }
            catch (Exception)
            {
                // Corrupt/truncated save string: JsonUtility throws instead of returning null.
                Data = null;
            }
        }

        if (Data == null)
        {
            Data = new AnalyticData();
            Data.NewData();
        }

        MigrateLegacyData();

        SetStartDate();
        GetDay();

        Data.SessionBack++;
    }

    private void OnGoldUpdated(int value)
    {
        int changedAmount = value - _currentGold;
        if (changedAmount > 0)
        {
            Data.TotalGoldInCome += changedAmount;
            UpdateUserProperty(UserProperty.total_cash_income, Data.TotalGoldInCome);
        }
        else if (changedAmount < 0)
        {
            Data.TotalGoldOutCome -= changedAmount;
            UpdateUserProperty(UserProperty.total_cash_outcome, Data.TotalGoldOutCome);
        }
        _currentGold = value;
        OnSave();
    }

    private void OnLifeUpdated(int value)
    {
        Data.TotalHeart = value;
        UpdateUserProperty(UserProperty.current_heart, Data.TotalHeart);
        OnSave();
    }

    private void OnLevelStarted(string levelName)
    {
        _hasFireNoSpace = false;
        _nextLevelStepMilestone = 10;
        _isLevelRevived = false;
        _activeLevelContext = AnalyticsLevelContext.Capture(levelName);
        _hasActiveLevel = _activeLevelContext.IsValid;

        if (!_hasActiveLevel) return;

        Data.LevelMax = Mathf.Max(Data.LevelMax, _activeLevelContext.Level);
        switch (_activeLevelContext.Mode)
        {
            case AnalyticsPlayMode.Classic:
                Data.LevelMaxClassic = Mathf.Max(Data.LevelMaxClassic, _activeLevelContext.Level);
                Data.GameCountClassic++;
                break;
            case AnalyticsPlayMode.Daily:
                Data.LevelMaxDaily = Mathf.Max(Data.LevelMaxDaily, _activeLevelContext.Level);
                Data.GameCountDaily++;
                break;
            case AnalyticsPlayMode.Past:
                Data.LevelMaxPast = Mathf.Max(Data.LevelMaxPast, _activeLevelContext.Level);
                Data.GameCountPast++;
                break;
        }

        Data.GameCount++;
        bool isSameLevel = Data.GameCountMode == _activeLevelContext.ModeName &&
                           Data.GameCountLevel == _activeLevelContext.Level &&
                           Data.GameCountMonth == _activeLevelContext.Month &&
                           Data.GameCountYear == _activeLevelContext.Year;
        if (isSameLevel)
        {
            Data.GameCountByLevel++;
        }
        else
        {
            Data.GameCountByLevel = 1;
            Data.GameCountMode = _activeLevelContext.ModeName;
            Data.GameCountLevel = _activeLevelContext.Level;
            Data.GameCountMonth = _activeLevelContext.Month;
            Data.GameCountYear = _activeLevelContext.Year;
        }
        UpdateLevelProperties();
        UpdateUserProperty(UserProperty.accumulated_game_count, Data.GameCount);
        UpdateUserProperty(UserProperty.game_count, Data.GameCountByLevel);
        UpdateModeGameCountProperties();
        LevelData levelData = GameEvents.ActiveLevelData;
        AnalyticsProduct.LevelStart(
            _activeLevelContext,
            Data.GameCountByLevel,
            levelData != null ? Mathf.Max(0, levelData.timeLimitSeconds) : 0,
            GetLevelStartLocation(),
            GetTotalCell());
        OnSave();
    }

    public static void UpdateUserProperty(string userPropertyName, int value)
    {
        AnalyticHelper.SetUserProperty(userPropertyName, value);
    }

    public static void UpdateUserProperty(string userPropertyName, long value)
    {
        AnalyticHelper.SetUserProperty(userPropertyName, value);
    }

    private void OnLevelWon()
    {
        if (!_hasActiveLevel) return;

        AnalyticsProduct.LevelWin(
            _activeLevelContext,
            Data.GameCountByLevel,
            AnalyticsProduct.PlayTimeSeconds,
            GetRemainingTime(),
            GetLevelStartLocation(),
            GetTotalCell());
        FinishActiveLevel();
    }

    private void OnLevelFailed()
    {
        if (!_hasActiveLevel) return;

        int totalCell = GetTotalCell();
        int timeLimit = GetRemainingTime();
        string manner = string.IsNullOrWhiteSpace(GlobalValues.FailManner)
            ? (timeLimit <= 0 ? ParameterValue.out_of_time : "unknown")
            : GlobalValues.FailManner;
        AnalyticsProduct.LevelFail(
            _activeLevelContext,
            Data.GameCountByLevel,
            AnalyticsProduct.PlayTimeSeconds,
            timeLimit,
            GetLevelStartLocation(),
            manner,
            totalCell,
            Mathf.Clamp(GlobalValues.CurrentLevelStage.SortCount, 0, totalCell));
        FinishActiveLevel();
    }

    private static int GetRemainingTime() =>
        Mathf.Max(0, Mathf.RoundToInt(GlobalValues.PlayTimeRemain));

    private static int GetTotalCell() =>
        Mathf.Max(0, GlobalValues.CurrentLevelStage.TotalSort);

    private static string GetLevelStartLocation() =>
        string.IsNullOrWhiteSpace(GlobalValues.LocationStartLevel)
            ? "main_menu"
            : GlobalValues.LocationStartLevel;

    private void OnLevelRevived(int _, string manner)
    {
        if (!_hasActiveLevel) return;

        _isLevelRevived = true;
        int totalCell = GetTotalCell();
        AnalyticsProduct.LevelRevive(
            _activeLevelContext,
            Data.GameCountByLevel,
            AnalyticsProduct.PlayTimeSeconds,
            manner,
            totalCell,
            Mathf.Clamp(GlobalValues.CurrentLevelStage.SortCount, 0, totalCell));
    }

    private void OnBoosterUsed(BoostType booster)
    {
        if (!_hasActiveLevel) return;

        int totalCell = GetTotalCell();
        AnalyticsProduct.BoosterSpend(
            booster,
            _activeLevelContext,
            Data.GameCountByLevel,
            AnalyticsProduct.PlayTimeSeconds,
            ParameterValue.in_game,
            GetLevelStartLocation(),
            GetRemainingTime(),
            _isLevelRevived,
            totalCell,
            Mathf.Clamp(GlobalValues.CurrentLevelStage.SortCount, 0, totalCell));
    }

    private void OnLevelProgressChanged(int solved, int total)
    {
        if (!_hasActiveLevel ||
            _activeLevelContext.Mode != AnalyticsPlayMode.Classic ||
            _activeLevelContext.Level < 1 ||
            _activeLevelContext.Level > 10 ||
            total <= 0)
            return;

        int progressPercent = Mathf.Clamp(
            (int)((long)Mathf.Clamp(solved, 0, total) * 100L / total),
            0,
            100);

        while (_nextLevelStepMilestone <= 90 &&
               progressPercent >= _nextLevelStepMilestone)
        {
            AnalyticsProduct.LevelStepCompleted(
                _activeLevelContext,
                _nextLevelStepMilestone);
            _nextLevelStepMilestone += 10;
        }
    }

    private void OnLevelInterrupted()
    {
        if (!_hasActiveLevel) return;

        AnalyticsProduct.LevelInterrupted();
        FinishActiveLevel();
    }

    private void FinishActiveLevel()
    {
        if (!_hasActiveLevel) return;

        Data.LastLevel = _activeLevelContext.Level;
        UpdateUserProperty(UserProperty.last_level, Data.LastLevel);
        _hasActiveLevel = false;
        OnSave();
    }

    private void OnPurchaseCompleted(string productId, bool success)
    {
        if (!success || string.IsNullOrEmpty(productId)) return;

        OnIapCount?.Invoke();

        var iapManager = GameIAPManager.Instance;
        if (iapManager == null) return;

        int revenue = Mathf.RoundToInt(iapManager.GetPrice(productId));
        if (revenue > 0)
            UpdateIapRev(revenue);
    }

    private void UpdateIapCount()
    {
        Data.IapCount++;
        UpdateUserProperty(UserProperty.iap_count, Data.IapCount);
        OnSave();
    }

    public void UpdateIapRev(int addedValue)
    {
        Data.IapRev += addedValue;
        UpdateUserProperty(UserProperty.iap_rev, Data.IapRev);
        OnSave();
    }

    private void UpdateTotalWatchedInterAds(int value)
    {
        Data.TotalWatchedInterAds = value;
        UpdateUserProperty(UserProperty.total_watched_inter_ads, Data.TotalWatchedInterAds);
        OnSave();
    }

    private void UpdateTotalWatchedRewardAds(int value)
    {
        Data.TotalWatchedRewardAds = value;
        UpdateUserProperty(UserProperty.total_watched_reward_ads, Data.TotalWatchedRewardAds);
        OnSave();
    }

    private void MigrateLegacyData()
    {
        if (Data.LevelMaxClassic <= 0 && Data.LevelMax > 0)
            Data.LevelMaxClassic = Data.LevelMax;

        Data.LevelMax = Mathf.Max(
            Data.LevelMax,
            Mathf.Max(Data.LevelMaxClassic, Mathf.Max(Data.LevelMaxDaily, Data.LevelMaxPast)));
    }

    private void UpdateLevelProperties()
    {
        UpdateUserProperty(UserProperty.level_max_classic, Data.LevelMaxClassic);
        UpdateUserProperty(UserProperty.level_max_daily, Data.LevelMaxDaily);
        UpdateUserProperty(UserProperty.level_max_past, Data.LevelMaxPast);
    }

    private void UpdateModeGameCountProperties()
    {
        UpdateUserProperty(UserProperty.acc_game_count_classic, Data.GameCountClassic);
        UpdateUserProperty(UserProperty.acc_game_count_daily, Data.GameCountDaily);
        UpdateUserProperty(UserProperty.acc_game_count_past, Data.GameCountPast);
    }

    private void OnSave()
    {
        if (!_isLoad) return;

        string data = JsonUtility.ToJson(Data);

        PlayerPrefs.SetString(KeySave, data);

        PlayerPrefs.Save();

        //Debug.Log("OnSave " + data);
    }

    private void SetStartDate()
    {
        if (PlayerPrefs.HasKey(KeyDateInitialized)
            && TryParseStartDate(PlayerPrefs.GetString(KeyDateInitialized), out startDate))
        {
            return;
        }

        startDate = DateTime.Now;
        PlayerPrefs.SetString(KeyDateInitialized, startDate.Ticks.ToString(CultureInfo.InvariantCulture));
    }

    private static bool TryParseStartDate(string saved, out DateTime result)
    {
        // Current locale-free format: raw ticks.
        if (long.TryParse(saved, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)
            && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks)
        {
            result = new DateTime(ticks);
            return true;
        }

        // Legacy value written via DateTime.ToString() under some culture — parse leniently, then migrate to ticks.
        if (DateTime.TryParse(saved, CultureInfo.CurrentCulture, DateTimeStyles.None, out result)
            || DateTime.TryParse(saved, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
        {
            PlayerPrefs.SetString(KeyDateInitialized, result.Ticks.ToString(CultureInfo.InvariantCulture));
            return true;
        }

        result = default;
        return false;
    }

    private void GetDay()
    {
        Data.ValueBackGame = 0;
        TryAdvanceDay();
    }

    private bool TryAdvanceDay()
    {
        var dayPass = DayPass;
        if (Data.Day == dayPass) return false;

        Data.Day = dayPass;
        Data.DayLogin++;
        Data.TotalBackGame = 0;
        return true;
    }

    public int DayPass => (int)(DateTime.Now - startDate).TotalDays;

    private void OnApplicationPause(bool isPause)
    {
        if (isPause)
        {
            PushPlaytimeProperties();
        }
        OnSave();
        if (!isPause && _isLoad)
        {
            Data.ValueBackGame++;
            Data.TotalBackGame++;

            if (TryAdvanceDay())
            {
                AnalyticsFTUE.PlayGameDay(Data.DayLogin);
            }
        }
    }

    private void OnApplicationQuit()
    {
        OnSave();
    }

    private void Update()
    {
        Data.PlayTime += Time.unscaledDeltaTime;
        Data.PlayTimeAds += Time.unscaledDeltaTime;

        _timeSinceLastPush += Time.unscaledDeltaTime;
        if (_timeSinceLastPush >= PlaytimePropertyPushInterval)
        {
            _timeSinceLastPush = 0f;
            PushPlaytimeProperties();
        }

        var iPlayTimeMins = (int)Data.PlayTime / 60;
        if (iPlayTimeMins != _lastFTUEMins)
        {
            _lastFTUEMins = iPlayTimeMins;
            switch (iPlayTimeMins)
            {
                case 1:
                case 3:
                case 5:
                case 10:
                case 15:
                case 20:
                case 30:
                    AnalyticsFTUE.LogEvent(string.Format(EventName.FTUE_user_playtime_mins, iPlayTimeMins));
                    break;
            }
        }
    }

    private void PushPlaytimeProperties()
    {
        var iPlayTime = ToMilliseconds(Data.PlayTime);
        var iPlayTimeAds = ToMilliseconds(Data.PlayTimeAds);

        if (iPlayTime != _playtimeCache)
        {
            _playtimeCache = iPlayTime;
            UpdateUserProperty(UserProperty.time_in_app_no_ads, _playtimeCache);
        }
        if (iPlayTimeAds != _playtimeAdsCache)
        {
            _playtimeAdsCache = iPlayTimeAds;
            UpdateUserProperty(UserProperty.time_in_app, _playtimeAdsCache);
        }
    }

    public void PushPlaytimePropertiesNow()
    {
        if (Data != null)
            PushPlaytimeProperties();
    }

    public void UpdatePlayTimeAds(float adsDuration)
    {
        Data.PlayTimeAds += adsDuration;
        _playtimeAdsCache = ToMilliseconds(Data.PlayTimeAds);
        UpdateUserProperty(UserProperty.time_in_app, _playtimeAdsCache);
    }

    private static long ToMilliseconds(float seconds)
    {
        return seconds <= 0f ? 0L : (long)Math.Round(seconds * 1000d);
    }

    public void LogUserProperties()
    {
        UpdateUserProperty(UserProperty.last_level, Data.LastLevel);
        UpdateLevelProperties();
        UpdateUserProperty(UserProperty.total_cash_income, Data.TotalGoldInCome);
        UpdateUserProperty(UserProperty.total_cash_outcome, Data.TotalGoldOutCome);
        UpdateUserProperty(UserProperty.iap_count, Data.IapCount);
        UpdateUserProperty(UserProperty.iap_rev, Data.IapRev);
        UpdateUserProperty(UserProperty.total_watched_inter_ads, Data.TotalWatchedInterAds);
        UpdateUserProperty(UserProperty.total_watched_reward_ads, Data.TotalWatchedRewardAds);
        UpdateUserProperty(UserProperty.day_diff, Data.Day);
        UpdateUserProperty(UserProperty.playtime, Data.GetPlayTime);
        UpdateUserProperty(UserProperty.time_in_app, ToMilliseconds(Data.PlayTimeAds));
        UpdateUserProperty(UserProperty.time_in_app_no_ads, ToMilliseconds(Data.PlayTime));
        UpdateUserProperty(UserProperty.accumulated_game_count, Data.GameCount);
        UpdateUserProperty(UserProperty.game_count, Data.GameCountByLevel);
        UpdateModeGameCountProperties();
        UpdateUserProperty(UserProperty.current_heart, Data.TotalHeart);
    }
}
