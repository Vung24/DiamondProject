using System;
using System.Collections.Generic;
using DongA.UI;
using UnityEngine;

public enum AnalyticsPlayMode
{
    Classic,
    Daily,
    Past
}

/// <summary>
/// Shared analytics identity for the level currently being played.
/// Capture once when the level starts so later events keep the same mode even
/// if the Challenge session is completed/cancelled before those events fire.
/// </summary>
public sealed class AnalyticsLevelContext
{
    public const string ClassicModeName = "classic";
    public const string DailyModeName = "daily";
    public const string PastModeName = "past";

    private static AnalyticsLevelContext _current;

    public AnalyticsPlayMode Mode { get; }
    public int Level { get; }
    public int Month { get; }
    public int Year { get; }

    public bool IsValid => Level > 0;
    public bool HasMonth => Mode != AnalyticsPlayMode.Classic;

    public string ModeName
    {
        get
        {
            switch (Mode)
            {
                case AnalyticsPlayMode.Daily: return DailyModeName;
                case AnalyticsPlayMode.Past: return PastModeName;
                default: return ClassicModeName;
            }
        }
    }

    public static AnalyticsLevelContext Current =>
        _current ?? (_current = Resolve(null));

    private AnalyticsLevelContext(AnalyticsPlayMode mode, int level, int month, int year)
    {
        Mode = mode;
        Level = level;
        Month = month;
        Year = year;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        _current = null;
    }

    public static AnalyticsLevelContext Capture(string levelName)
    {
        _current = Resolve(levelName);
        return _current;
    }

    public static AnalyticsLevelContext Resolve(string levelName = null)
    {
        if (ChallengeManager.TryGetActiveChallengeDate(out DateTime challengeDate))
        {
            AnalyticsPlayMode mode = challengeDate.Date < DateTime.Today
                ? AnalyticsPlayMode.Past
                : AnalyticsPlayMode.Daily;
            return new AnalyticsLevelContext(
                mode,
                challengeDate.Day,
                challengeDate.Month,
                challengeDate.Year);
        }

        return new AnalyticsLevelContext(
            AnalyticsPlayMode.Classic,
            ResolveClassicLevel(levelName),
            0,
            0);
    }

    /// <summary>Adds mode/level/month to any gameplay event payload.</summary>
    public void AddEventParameters(IDictionary<string, object> parameters)
    {
        if (parameters == null) return;

        parameters[ParameterName.mode] = ModeName;
        parameters[ParameterName.level] = Level;
        if (HasMonth)
            parameters[ParameterName.month] = Month;
    }

    private static int ResolveClassicLevel(string levelName)
    {
        // Campaign can loop a lower-numbered asset, so progress is the source of truth.
        if (GamePrefs.Level > 0)
            return GamePrefs.Level;

        if (TryParseLevelNumber(levelName, out int levelNumber))
            return levelNumber;

        return 0;
    }

    private static bool TryParseLevelNumber(string levelName, out int levelNumber)
    {
        levelNumber = 0;
        if (string.IsNullOrEmpty(levelName)) return false;

        int start = -1;
        for (int i = 0; i < levelName.Length; i++)
        {
            if (!char.IsDigit(levelName[i])) continue;
            start = i;
            break;
        }

        if (start < 0) return false;

        int end = start;
        while (end < levelName.Length && char.IsDigit(levelName[end]))
            end++;

        return int.TryParse(levelName.Substring(start, end - start), out levelNumber);
    }
}
