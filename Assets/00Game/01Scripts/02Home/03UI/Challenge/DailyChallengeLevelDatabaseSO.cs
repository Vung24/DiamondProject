using System;
using System.Collections.Generic;
using UnityEngine;

namespace DongA.GameDatas
{
    [CreateAssetMenu(
        fileName = "DailyChallengeLevelDatabase",
        menuName = "Diamond Puzzle/Challenge/Level Database")]
    public sealed class DailyChallengeLevelDatabaseSO : ScriptableObject
    {
        [SerializeField] private string resourceFolder = "DailyLevels";
        [SerializeField] private List<LevelDifficulty> eligibleDifficulties =
            new List<LevelDifficulty>
            {
                LevelDifficulty.Hard,
                LevelDifficulty.SuperHard
            };
        private readonly List<int> _eligibleLevelNumbers = new List<int>();
        private bool _isCacheBuilt;

        public int GetLevelForDate(DateTime date)
        {
            BuildCacheIfNeeded();
            if (_eligibleLevelNumbers.Count == 0) return 0;

            DateTime day = date.Date;
            int dateKey = day.Year * 10000 + day.Month * 100 + day.Day;
            return _eligibleLevelNumbers[dateKey % _eligibleLevelNumbers.Count];
        }

        public void RebuildCache()
        {
            _isCacheBuilt = false;
            _eligibleLevelNumbers.Clear();
            BuildCacheIfNeeded();
        }

        private void OnEnable()
        {
            _isCacheBuilt = false;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            resourceFolder = resourceFolder?.Trim().Trim('/');
            eligibleDifficulties ??= new List<LevelDifficulty>();
            eligibleDifficulties.RemoveAll((difficulty) =>
                !Enum.IsDefined(typeof(LevelDifficulty), difficulty));
            _isCacheBuilt = false;
        }
#endif

        private void BuildCacheIfNeeded()
        {
            if (_isCacheBuilt) return;

            _isCacheBuilt = true;
            _eligibleLevelNumbers.Clear();

            if (string.IsNullOrEmpty(resourceFolder))
            {
                Debug.LogError("Daily Challenge level resource folder is empty.", this);
                return;
            }

            var uniqueLevelNumbers = new HashSet<int>();
            foreach (TextAsset asset in Resources.LoadAll<TextAsset>(resourceFolder))
            {
                if (asset == null) continue;

                LevelData data = JsonUtility.FromJson<LevelData>(asset.text);
                if (data == null || eligibleDifficulties == null ||
                    !eligibleDifficulties.Contains(data.difficulty)) continue;

                int levelNumber = ExtractLevelNumber(asset.name, data.name);
                if (levelNumber > 0 && uniqueLevelNumbers.Add(levelNumber))
                    _eligibleLevelNumbers.Add(levelNumber);
            }

            _eligibleLevelNumbers.Sort();
            if (_eligibleLevelNumbers.Count == 0)
            {
                Debug.LogWarning(
                    $"Daily Challenge: no eligible levels found in Resources/{resourceFolder}.",
                    this);
            }
        }

        private static int ExtractLevelNumber(string assetName, string dataName)
        {
            string source = string.IsNullOrEmpty(dataName) ? assetName : dataName;
            int start = -1;
            for (int i = 0; i < source.Length; i++)
            {
                if (!char.IsDigit(source[i])) continue;
                start = i;
                break;
            }

            if (start < 0) return 0;

            int end = start;
            while (end < source.Length && char.IsDigit(source[end])) end++;
            return int.TryParse(source.Substring(start, end - start), out int result)
                ? result
                : 0;
        }
    }
}
