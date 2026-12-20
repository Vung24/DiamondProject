namespace DongA.GameDatas
{
    public enum AlbumPictureUnlockType
    {
        Normal = 0,
        RewardedAd = 1
    }

    [System.Serializable]
    public class CampaignLevelData
    {
        public int levelNumber;
        public LevelDifficulty difficulty;
        public AlbumPictureUnlockType albumUnlockType = AlbumPictureUnlockType.Normal;
    }
}
