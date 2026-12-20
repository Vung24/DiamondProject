using UnityEngine;
using System.Collections.Generic;

namespace DongA.GameDatas
{
    public static class CampaignSaveSystem
    {
        private const string SaveKey = "CampaignSaveData";

        public static CampaignSaveData Load()
        {
            if (PlayerPrefs.HasKey(SaveKey))
            {
                string json = PlayerPrefs.GetString(SaveKey);
                try
                {
                    var data = JsonUtility.FromJson<CampaignSaveData>(json);
                    if (data != null)
                    {
                        if (data.completedLevels == null)
                        {
                            data.completedLevels = new List<int>();
                        }
                        if (data.adUnlockedAlbumPictures == null)
                        {
                            data.adUnlockedAlbumPictures = new List<int>();
                        }
                        if (data.claimedAlbumTopicRewards == null)
                        {
                            data.claimedAlbumTopicRewards = new List<string>();
                        }
                        return data;
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[CampaignSaveSystem] Error parsing save: {ex.Message}");
                }
            }
            return new CampaignSaveData();
        }

        public static void Save(CampaignSaveData data)
        {
            if (data == null) return;
            string json = JsonUtility.ToJson(data);
            PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.Save();
        }
    }
}
