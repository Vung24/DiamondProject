public enum LevelThumbnailType
{
    Campaign,
    Daily
}

public static class LevelThumbnailAddress
{
    public static string GetAddress(LevelThumbnailType type, int levelNumber)
    {
        string category = type == LevelThumbnailType.Daily ? "Daily" : "Campaign";
        return $"LevelThumbnail/{category}/{levelNumber:000}";
    }

    public static string GetSpriteKey(LevelThumbnailType type, int levelNumber)
    {
        return GetAddress(type, levelNumber);
    }
}
