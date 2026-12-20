// Runtime values shared by gameplay and analytics.
// Keep this as the only GlobalValues declaration in the project.
public static class GlobalValues
{
    public sealed class LevelStageMetrics
    {
        public int TotalSort;
        public int SortCount;
    }
    public static bool MusicEnable;
    public static bool SoundEnable;
    public static bool HapticEnable;
    public static int CurrentLevel => GamePrefs.Level;
    public static string LocationStartLevel = string.Empty;
    public static string LocationAds = ParameterValue.init;
    public static string RewardAds = "none";

    public static float MoveTime;
    public static float PlayTimeRemain;
    public static int MoveCount;
    public static string FailManner = string.Empty;
    public static LevelStageMetrics CurrentLevelStage { get; } = new LevelStageMetrics();

    public static int Total_Change_Avatar;
}
