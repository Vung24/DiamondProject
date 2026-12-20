using System;
using System.Collections.Generic;

namespace DongA.GameDatas
{
    [Serializable]
    public class CampaignSaveData
    {
        public int currentLevelNumber = 1;
        public List<int> completedLevels = new List<int>();
        public List<int> adUnlockedAlbumPictures = new List<int>();
        public List<string> claimedAlbumTopicRewards = new List<string>();
        public bool claimedAlbumGrandPrize;
    }
}
