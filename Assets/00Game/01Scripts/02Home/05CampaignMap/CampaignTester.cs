using UnityEngine;
using DongA.GameDatas;

namespace DongA.UI
{
    public class CampaignTester : MonoBehaviour
    {
        [SerializeField] private CampaignMapController _mapController;

        [ContextMenu("Complete Current Level")]
        public void CompleteCurrentLevel()
        {
            if (_mapController != null)
            {
                Debug.Log("[CampaignTester] Simulating current level completion...");
                _mapController.CompleteAndUnlockNextLevel();
            }
            else
            {
                Debug.LogError("[CampaignTester] CampaignMapController reference is missing!");
            }
        }

        [ContextMenu("Reset Save Data")]
        public void ResetSaveData()
        {
            Debug.Log("[CampaignTester] Resetting campaign save data...");
            var emptySave = new CampaignSaveData
            {
                currentLevelNumber = 1,
                completedLevels = new System.Collections.Generic.List<int>()
            };
            CampaignSaveSystem.Save(emptySave);

            if (_mapController != null)
            {
                _mapController.LoadAndInitialize();
            }
        }
    }
}
