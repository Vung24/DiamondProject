using System;
using UnityEngine;



public static class HeartSystem
{
    private const string UnlimitedEndTimeKey = "GamePref_UnlimitedEndTime";
    private static bool hasMovedThisLevel;

    public static bool HasUnlimited => UnlimitedSecondsRemaining > 0f;
    public static bool HasMovedThisLevel => hasMovedThisLevel;

    public static float UnlimitedSecondsRemaining
    {
        get
        {
            string rawEndTime = PlayerPrefs.GetString(UnlimitedEndTimeKey, string.Empty);
            if (string.IsNullOrEmpty(rawEndTime)) return 0f;

            DateTime endTime;
            if (long.TryParse(rawEndTime, out long ticks) && ticks > 0)
            {
                try
                {
                    endTime = new DateTime(ticks, DateTimeKind.Utc);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return 0f;
                }
            }
            else if (DateTime.TryParse(rawEndTime, out DateTime legacyEndTime))
            {
                endTime = legacyEndTime.ToUniversalTime();
            }
            else
            {
                return 0f;
            }

            return (float)Math.Max(0d, (endTime - DateTime.UtcNow).TotalSeconds);
        }
    }

    public static int Current
    {
        get
        {
            if (HasUnlimited) return HeartConfig.Max;
            Regenerate();
            return GamePrefs.Hearts;
        }
    }

    public static bool IsFull => HasUnlimited || Current >= HeartConfig.Max;
    public static bool HasHeart => HasUnlimited || Current > 0;

    public static float SecondsToNext
    {
        get
        {
            if (HasUnlimited) return 0f;
            Regenerate();
            if (GamePrefs.Hearts >= HeartConfig.Max) return 0f;
            var remain = (NextRegenTime - DateTime.UtcNow).TotalSeconds;
            return (float)Math.Max(0d, remain);
        }
    }

    public static bool Consume(
        string location,
        string reward)
    {
        if (HasUnlimited) return true;
        Regenerate();
        if (GamePrefs.Hearts <= 0) return false;

        var wasFull = GamePrefs.Hearts >= HeartConfig.Max;
        GamePrefs.Hearts -= 1;
        if (wasFull) NextRegenTime = DateTime.UtcNow.AddSeconds(HeartConfig.RegenSeconds);
        Save();
        Changed();
        AnalyticsResouces.OutCome(
            string.IsNullOrWhiteSpace(location) ? "unknown" : location,
            string.IsNullOrWhiteSpace(reward) ? "system" : reward,
            ResourceType.heart,
            1);
        return true;
    }

    public static void Add(
        int amount,
        string location = "unknown",
        string manner = "system")
    {
        if (amount <= 0) return;
        Regenerate();
        var before = GamePrefs.Hearts;
        GamePrefs.Hearts = before + amount;
        var gained = GamePrefs.Hearts - before;
        if (gained <= 0) return;
        Save();
        Changed();
        AnalyticsResouces.InCome(
            string.IsNullOrWhiteSpace(location) ? "unknown" : location,
            string.IsNullOrWhiteSpace(manner) ? "system" : manner,
            ResourceType.heart,
            ResourceType.heart.ToString(),
            gained);
    }

    public static void Refill() => Add(HeartConfig.Max);

    public static void AddUnlimitedMinutes(
        int minutes,
        string location = "unknown",
        string manner = "system")
        => AddUnlimitedSeconds(minutes * 60, location, manner);

    public static void AddUnlimitedSeconds(
        int seconds,
        string location = "unknown",
        string manner = "system")
    {
        if (seconds <= 0) return;

        var now = DateTime.UtcNow;
        var currentEnd = now;
        string rawEndTime = PlayerPrefs.GetString(UnlimitedEndTimeKey, string.Empty);

        if (long.TryParse(rawEndTime, out long ticks) && ticks > 0)
        {
            try
            {
                var savedEnd = new DateTime(ticks, DateTimeKind.Utc);
                if (savedEnd > currentEnd) currentEnd = savedEnd;
            }
            catch (ArgumentOutOfRangeException)
            {
                currentEnd = now;
            }
        }
        else if (DateTime.TryParse(rawEndTime, out DateTime legacyEnd))
        {
            var savedEnd = legacyEnd.ToUniversalTime();
            if (savedEnd > currentEnd) currentEnd = savedEnd;
        }

        PlayerPrefs.SetString(
            UnlimitedEndTimeKey,
            currentEnd.AddSeconds(seconds).Ticks.ToString());
        Save();
        Changed();
        AnalyticsResouces.InCome(
            string.IsNullOrWhiteSpace(location) ? "unknown" : location,
            string.IsNullOrWhiteSpace(manner) ? "system" : manner,
            ResourceType.effect,
            "unlimited_life",
            seconds);
    }

    public static bool InLevel => GamePrefs.HeartInLevel;
    public static bool InChallengeLevel => GamePrefs.ChallengeInLevel;

    public static void BeginLevel(bool isChallenge = false)
    {
        hasMovedThisLevel = false;
        GamePrefs.HeartInLevel = !isChallenge;
        GamePrefs.ChallengeInLevel = isChallenge;
        Save();
    }

    public static void RecordMove() => hasMovedThisLevel = true;

    public static void WinLevel()
    {
        GamePrefs.HeartInLevel = false;
        GamePrefs.ChallengeInLevel = false;
        Save();
    }

    public static void FailLevel()
        => FailLevel("gameplay", "level_failed");

    public static void FailLevel(
        string location = "gameplay",
        string reward = "level_failed")
        => ConsumeAttempt(location, reward);

    private static void ConsumeAttempt(string location, string reward)
    {
        if (GamePrefs.ChallengeInLevel)
        {
            GameEvents.RaiseLevelInterrupted();
            GamePrefs.ChallengeInLevel = false;
            Save();
            return;
        }

        if (!GamePrefs.HeartInLevel) return;
        GameEvents.RaiseLevelInterrupted();
        GamePrefs.HeartInLevel = false;
        Consume(location, reward);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResolveAbandonedOnBoot() => ConsumeAttempt("heart_system", "abandoned_level");

    private static DateTime NextRegenTime
    {
        get => long.TryParse(GamePrefs.HeartsNextRegen, out var ticks) && ticks > 0
            ? new DateTime(ticks, DateTimeKind.Utc)
            : DateTime.UtcNow;
        set => GamePrefs.HeartsNextRegen = value.Ticks.ToString();
    }

    private static void Regenerate()
    {
        var hearts = GamePrefs.Hearts;
        if (hearts >= HeartConfig.Max) return;

        var now = DateTime.UtcNow;
        var next = NextRegenTime;
        if (now < next) return;

        var elapsed = (now - next).TotalSeconds;
        var intervals = 1 + (int)(elapsed / HeartConfig.RegenSeconds);
        var gained = Mathf.Min(intervals, HeartConfig.Max - hearts);
        if (gained <= 0) return;

        GamePrefs.Hearts = hearts + gained;
        if (GamePrefs.Hearts < HeartConfig.Max)
            NextRegenTime = next.AddSeconds(gained * (double)HeartConfig.RegenSeconds);

        Save();
        Changed();
        AnalyticsResouces.InCome(
            "heart_system",
            "regen",
            ResourceType.heart,
            ResourceType.heart.ToString(),
            gained);
    }

    private static void Save() => PlayerPrefs.Save();
    private static void Changed() => GameEvents.RaiseHeartsChanged(GamePrefs.Hearts);
}
