using UnityEngine;

public class AnalyticsBase
{
    // public static string Level => (GamePrefs.Level + 1).ToString();
    public static AnalyticsLevelContext LevelContext => AnalyticsLevelContext.Current;
    public static string Level => LevelContext.Level.ToString();
    public static string Mode => LevelContext.ModeName;
    public static int? Month => LevelContext.HasMonth ? (int?)LevelContext.Month : null;
}
