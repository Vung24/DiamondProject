using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace DongA.GameDatas
{
    [CreateAssetMenu(fileName = "AlbumCollectionData", menuName = "GameDatas/Album Collection Data")]
    public sealed class AlbumCollectionDataSO : ScriptableObject
    {
        [SerializeField] private List<AlbumTopicData> topics = new List<AlbumTopicData>();

        [Header("Grand Prize")]
        [SerializeField, Min(0)] private int grandPrizeCoins = 500;
        [SerializeField, Min(0)] private int grandPrizeBoosterAmount = 3;
        [SerializeField] private List<BoostType> grandPrizeBoosters = new List<BoostType>
        {
            BoostType.Vacuum,
            BoostType.Freeze,
            BoostType.Swap,
            BoostType.Wand
        };

        public IReadOnlyList<AlbumTopicData> Topics => topics;
        public int GrandPrizeCoins => Mathf.Max(0, grandPrizeCoins);
        public int GrandPrizeBoosterAmount => Mathf.Max(0, grandPrizeBoosterAmount);
        public IReadOnlyList<BoostType> GrandPrizeBoosters => grandPrizeBoosters;

        public int TotalPictures
        {
            get
            {
                var total = 0;
                if (topics == null) return total;
                foreach (var topic in topics)
                    if (topic?.Pictures != null) total += topic.Pictures.Count;
                return total;
            }
        }

        public int TotalCompletionTarget
        {
            get
            {
                var total = 0;
                if (topics == null) return total;
                foreach (var topic in topics)
                    if (topic != null) total += topic.CompletionTarget;
                return total;
            }
        }
    }

    [Serializable]
    public sealed class AlbumTopicData
    {
        [SerializeField] private string id;
        [SerializeField] private string title;
        [Tooltip("Campaign thumbnail used as this topic's cover. Loaded lazily through Addressables.")]
        [SerializeField, Min(1)] private int coverLevelNumber = 1;
        [SerializeField] private Sprite titleSprite;
        [SerializeField] private Sprite rewardSprite;
        [Tooltip("Number of collected pictures required to complete this topic. Uses PictureCount when left at 0.")]
        [SerializeField, Min(0)] private int completionTarget;
        [SerializeField] private RewardType rewardType = RewardType.Coins;
        [Tooltip("Chỉ dùng khi Reward Type là Boost.")]
        [SerializeField] private BoostType rewardBoostType = BoostType.Vacuum;
        [SerializeField, Min(0)] private int rewardAmount;
        [SerializeField] private List<AlbumPictureData> pictures = new List<AlbumPictureData>();

        public string Id => id;
        public string Title => string.IsNullOrWhiteSpace(title) ? id : title;
        public int CoverLevelNumber => Mathf.Max(1, coverLevelNumber);
        public Sprite ThemeTopicSprite => titleSprite;
        public Sprite RewardSprite => rewardSprite;
        public int CompletionTarget => completionTarget > 0 ? completionTarget : PictureCount;
        public RewardType RewardType => rewardType;
        public BoostType RewardBoostType => rewardBoostType;
        public int RewardAmount => Mathf.Max(0, rewardAmount);
        public IReadOnlyList<AlbumPictureData> Pictures => pictures;
        public int PictureCount => pictures != null ? pictures.Count : 0;
    }

    [Serializable]
    public sealed class AlbumPictureData
    {
        [SerializeField] private string id;
        [FormerlySerializedAs("requiredLevel")]
        [Tooltip("Level represented by this album picture. The picture is collected only after this exact level is completed.")]
        [SerializeField, Min(1)] private int levelNumber = 1;
        public string Id => id;
        public int LevelNumber => Mathf.Max(1, levelNumber);
    }
}
