using System.Collections.Generic;
using UnityEngine;

public class AnalyticsProduct : AnalyticsBase
{
    public static float TimeStartLevel;
    public static int PlayTimeSeconds => Mathf.Max(0, Mathf.RoundToInt(Time.time - TimeStartLevel));
    public static string PlayTime => PlayTimeSeconds.ToString();
    public static string GameCountByLevel => AnalyticManager.Instance.Data.GameCountByLevel.ToString();
    public static string LocationStartLevel => GlobalValues.LocationStartLevel;
    public static string MoveTime => Mathf.RoundToInt(GlobalValues.MoveTime).ToString();
    public static string TimeLimit => Mathf.RoundToInt(GlobalValues.PlayTimeRemain).ToString();
    public static string TotalSort => GlobalValues.CurrentLevelStage.TotalSort.ToString();
    public static string SortCount => GlobalValues.CurrentLevelStage.SortCount.ToString();
    public static string MoveCount => GlobalValues.MoveCount.ToString();
    public static string FailManner => GlobalValues.FailManner;

    public static string LastPlayTime
    {
        get => PlayerPrefs.GetString(KeyPrefs.LastPlayTime, null);
        set => PlayerPrefs.SetString(KeyPrefs.LastPlayTime, value);
    }

    public static string LastTimeLimit
    {
        get => PlayerPrefs.GetString(KeyPrefs.LastTimeLimit, null);
        set => PlayerPrefs.SetString(KeyPrefs.LastTimeLimit, value);
    }

    public static string LastFailManner
    {
        get => PlayerPrefs.GetString(KeyPrefs.LastFailManner, null);
        set => PlayerPrefs.SetString(KeyPrefs.LastFailManner, value);
    }

    public static int LastTotalCell
    {
        get => PlayerPrefs.GetInt(KeyPrefs.LastTotalCell, -1);
        set => SetOptionalInt(KeyPrefs.LastTotalCell, value);
    }

    public static int LastSolvedCell
    {
        get => PlayerPrefs.GetInt(KeyPrefs.LastSolvedCell, -1);
        set => SetOptionalInt(KeyPrefs.LastSolvedCell, value);
    }

    public static void LevelStart(
        AnalyticsLevelContext context,
        int gameCount,
        int timeLimit,
        string location,
        int totalCell)
    {
        TimeStartLevel = Time.time;

        var param = new Dictionary<string, object>(){
            { ParameterName.game_count, gameCount },
            { ParameterName.time_limit, timeLimit },
            { ParameterName.location, location },
            { ParameterName.total_cell, totalCell },
        };
        (context ?? AnalyticsLevelContext.Current).AddEventParameters(param);

        AnalyticHelper.LogEvent(EventName.level_start, param);
        LogClassicLevelEvent(EventName.level_start_x, context);

        if (gameCount >= 2)
        {
            int previousTimeLimit = 0;
            int.TryParse(LastTimeLimit, out previousTimeLimit);
            int retryTotalCell = LastTotalCell >= 0 ? LastTotalCell : totalCell;
            int retrySolvedCell = LastSolvedCell >= 0 ? LastSolvedCell : 0;
            LevelRetry(
                context,
                gameCount,
                Mathf.Max(0, previousTimeLimit),
                location,
                retryTotalCell,
                Mathf.Clamp(retrySolvedCell, 0, retryTotalCell));
        }

        LastPlayTime = null;
        LastTimeLimit = null;
        LastFailManner = null;
        LastTotalCell = -1;
        LastSolvedCell = -1;
    }
    public static void LevelInterrupted()
    {
        // WinStreak = 0;
        LastPlayTime = PlayTime;
        LastTimeLimit = TimeLimit;
        LastFailManner = FailManner;
        LastTotalCell = Mathf.Max(0, GlobalValues.CurrentLevelStage.TotalSort);
        LastSolvedCell = Mathf.Clamp(
            GlobalValues.CurrentLevelStage.SortCount,
            0,
            LastTotalCell);
    }
    public static void LevelNoSpace()
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.level, Level},
            { ParameterName.game_count, GameCountByLevel},
            { ParameterName.playtime, PlayTime},
            { ParameterName.location, LocationStartLevel},
            { ParameterName.time_limit, TimeLimit},
            { ParameterName.sort_count, SortCount},
            { ParameterName.manner, ParameterValue.no_space},
            { ParameterName.move_count, MoveCount},
            { ParameterName.move_time, MoveTime},
        };
        AnalyticHelper.LogEvent(EventName.level_no_space, param);
    }
    public static void LevelFail(
        AnalyticsLevelContext context,
        int gameCount,
        int playtime,
        int timeLimit,
        string location,
        string manner,
        int totalCell,
        int solvedCell)
    {
        LastPlayTime = playtime.ToString();
        LastTimeLimit = timeLimit.ToString();
        LastFailManner = manner;
        LastTotalCell = totalCell;
        LastSolvedCell = solvedCell;

        var param = new Dictionary<string, object>(){
            { ParameterName.game_count, gameCount },
            { ParameterName.playtime, playtime },
            { ParameterName.time_limit, timeLimit },
            { ParameterName.location, location },
            { ParameterName.manner, manner },
            { ParameterName.total_cell, totalCell },
            { ParameterName.solved_cell, solvedCell },
        };
        (context ?? AnalyticsLevelContext.Current).AddEventParameters(param);
        AnalyticHelper.LogEvent(EventName.level_fail, param);
        LogClassicLevelEvent(EventName.level_fail_x, context);
    }
    public static void LevelWin(
        AnalyticsLevelContext context,
        int gameCount,
        int playtime,
        int timeLimit,
        string location,
        int totalCell)
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.game_count, gameCount },
            { ParameterName.playtime, playtime },
            { ParameterName.time_limit, timeLimit },
            { ParameterName.location, location },
            { ParameterName.total_cell, totalCell },
        };
        (context ?? AnalyticsLevelContext.Current).AddEventParameters(param);
        AnalyticHelper.LogEvent(EventName.level_win, param);
        LogClassicLevelEvent(EventName.level_win_x, context);
    }
    public static void LevelReplay()
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.level, Level},
            { ParameterName.game_count, GameCountByLevel},
            { ParameterName.playtime, PlayTime},
            { ParameterName.location, LocationStartLevel},
        };
        AnalyticHelper.LogEvent(EventName.level_replay, param);
    }
    public static void LevelRetry(
        AnalyticsLevelContext context,
        int gameCount,
        int timeLimit,
        string location,
        int totalCell,
        int solvedCell)
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.game_count, gameCount },
            { ParameterName.time_limit, timeLimit },
            { ParameterName.location, location },
            { ParameterName.total_cell, totalCell },
            { ParameterName.solved_cell, solvedCell },
        };
        (context ?? AnalyticsLevelContext.Current).AddEventParameters(param);
        AnalyticHelper.LogEvent(EventName.level_retry, param);
        LogClassicLevelEvent(EventName.level_retry_x, context);
    }

    public static void LevelRevive(
        AnalyticsLevelContext context,
        int gameCount,
        int playtime,
        string reviveManner,
        int totalCell,
        int solvedCell)
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.game_count, gameCount },
            { ParameterName.playtime, playtime },
            { ParameterName.revive_manner, reviveManner },
            { ParameterName.total_cell, totalCell },
            { ParameterName.solved_cell, solvedCell },
        };
        (context ?? AnalyticsLevelContext.Current).AddEventParameters(param);
        AnalyticHelper.LogEvent(EventName.level_revive, param);
        LogClassicLevelEvent(EventName.level_revive_x, context);
    }

    public static void LevelStepCompleted(
        AnalyticsLevelContext context,
        int milestone)
    {
        context = context ?? AnalyticsLevelContext.Current;
        if (context.Mode != AnalyticsPlayMode.Classic ||
            context.Level < 1 ||
            context.Level > 10 ||
            milestone < 10 ||
            milestone > 90 ||
            milestone % 10 != 0)
            return;

        var param = new Dictionary<string, object>(){
            { ParameterName.level, context.Level },
            { ParameterName.milestone, milestone },
        };
        AnalyticHelper.LogEvent(EventName.level_step_completed, param);
    }

    public static void AddMoreTime(string manner, int time_added)
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.level, Level},
            { ParameterName.game_count, GameCountByLevel},
            { ParameterName.playtime, PlayTime},
            { ParameterName.location, LocationStartLevel},
            { ParameterName.manner, manner},
            { ParameterName.time_added, time_added.ToString()},
        };
        AnalyticHelper.LogEvent(EventName.add_more_time, param);
    }
    public static void BoosterReceive(
        BoostType booster,
        string location,
        string manner,
        int count)
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.count, count },
            { ParameterName.location, location },
            { ParameterName.manner, manner },
        };
        AnalyticHelper.LogEvent(
            string.Format(EventName.booster_receive, GetBoosterAnalyticsName(booster)),
            param);
    }

    public static void BoosterSpend(
        BoostType booster,
        AnalyticsLevelContext context,
        int gameCount,
        int playtime,
        string type,
        string location,
        int timeRemaining,
        bool isRevived,
        int totalCell,
        int solvedCell)
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.game_count, gameCount },
            { ParameterName.playtime, playtime },
            { ParameterName.type, type },
            { ParameterName.location, location },
            { ParameterName.time_remaining, timeRemaining },
            { ParameterName.is_revived, isRevived ? "true" : "false" },
            { ParameterName.total_cell, totalCell },
            { ParameterName.solved_cell, solvedCell },
        };
        (context ?? AnalyticsLevelContext.Current).AddEventParameters(param);
        AnalyticHelper.LogEvent(
            string.Format(EventName.booster_spend, GetBoosterAnalyticsName(booster)),
            param);
    }
    public static void MoveMerge()
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.level, Level},
            { ParameterName.game_count, GameCountByLevel},
            { ParameterName.playtime, PlayTime},
        };
        AnalyticHelper.LogEvent(EventName.move_merge, param);
    }
    public static void SolvedPuzzle()
    {
        var param = new Dictionary<string, object>(){
            { ParameterName.level, Level},
            { ParameterName.move_count, MoveCount},
            { ParameterName.playtime, PlayTime},
            { ParameterName.game_count, GameCountByLevel},
            { ParameterName.sort_count, SortCount},
        };
        AnalyticHelper.LogEvent(EventName.solved_5_puzzle, param);
    }

    private static void LogClassicLevelEvent(
        string eventNameFormat,
        AnalyticsLevelContext context)
    {
        context = context ?? AnalyticsLevelContext.Current;
        if (context.Mode != AnalyticsPlayMode.Classic ||
            context.Level < 1 ||
            context.Level > 10)
            return;

        AnalyticHelper.LogEvent(string.Format(eventNameFormat, context.Level));
    }

    private static void SetOptionalInt(string key, int value)
    {
        if (value < 0)
            PlayerPrefs.DeleteKey(key);
        else
            PlayerPrefs.SetInt(key, value);
    }

    private static string GetBoosterAnalyticsName(BoostType booster)
    {
        switch (booster)
        {
            case BoostType.AddTray: return "add_tray";
            case BoostType.Vacuum: return "vacuum";
            case BoostType.Freeze: return "freeze";
            case BoostType.Swap: return "swap";
            case BoostType.Wand: return "wand";
            default: return booster.ToString().ToLowerInvariant();
        }
    }
}
