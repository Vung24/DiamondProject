using System.Collections.Generic;
using UnityEngine;

namespace DongA.GameDatas
{
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "Game/Level Database")]
    public class LevelDatabaseSO : ScriptableObject
    {
        [SerializeField] private List<CampaignLevelData> _predefinedLevels = new List<CampaignLevelData>();
        [SerializeField] private int _totalLevels = 1000;

        private readonly Dictionary<int, CampaignLevelData> _levelCache =
            new Dictionary<int, CampaignLevelData>();

        public int TotalLevels => _totalLevels;

        private void OnEnable()
        {
            _levelCache.Clear();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _levelCache.Clear();
        }
#endif

        public CampaignLevelData GetLevelData(int levelNumber)
        {
            if (levelNumber <= 0) return null;

            if (_levelCache.TryGetValue(levelNumber, out CampaignLevelData cached))
                return cached;

            int index = levelNumber - 1;
            CampaignLevelData existing = index < _predefinedLevels.Count
                ? _predefinedLevels[index]
                : null;

            TextAsset jsonAsset = Resources.Load<TextAsset>($"Levels/level_{levelNumber:00}");
            if (jsonAsset != null)
            {
                LevelData jsonLevel = JsonUtility.FromJson<LevelData>(jsonAsset.text);
                if (jsonLevel != null)
                {
                    existing = new CampaignLevelData
                    {
                        levelNumber = levelNumber,
                        difficulty = jsonLevel.difficulty,
                        albumUnlockType = existing != null
                            ? existing.albumUnlockType
                            : AlbumPictureUnlockType.Normal
                    };
                }
            }

            _levelCache[levelNumber] = existing;
            return existing;
        }
    }
}
