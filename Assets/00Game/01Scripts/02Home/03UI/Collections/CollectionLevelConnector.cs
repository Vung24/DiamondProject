using System;
using System.Collections.Generic;
using UnityEngine;

namespace DongA.GameDatas
{
    /// <summary>
    /// Resolves the album picture represented by a level JSON.
    /// JSON metadata is authoritative; levelNumber is retained as a fallback
    /// for levels created before collectionTopicId/collectionPictureId existed.
    /// </summary>
    public static class CollectionLevelConnector
    {
        private const string LevelResourceFolder = "Levels";
        private static readonly Dictionary<int, LevelData> LevelCache =
            new Dictionary<int, LevelData>();
        private static readonly HashSet<int> MissingLevelCache = new HashSet<int>();

        public static bool TryResolve(
            AlbumCollectionDataSO database,
            LevelData level,
            int levelNumber,
            out AlbumTopicData topic,
            out AlbumPictureData picture)
        {
            topic = null;
            picture = null;
            if (database == null) return false;

            var topicId = Normalize(level != null ? level.collectionTopicId : null);
            var pictureId = Normalize(level != null ? level.collectionPictureId : null);

            // Explicit opt-out must not fall through to the legacy level-number lookup.
            if (SameId(topicId, LevelData.NoCollectionTopicId)) return false;

            if (!string.IsNullOrEmpty(topicId))
            {
                topic = FindTopic(database, topicId);
                if (topic == null) return false;

                // Prefer the stable explicit link. If old/stale JSON contains a
                // missing or invalid picture id, fall back to the campaign level.
                // AlbumPictureData.levelNumber stores the real campaign level.
                if (!string.IsNullOrEmpty(pictureId))
                    picture = FindPicture(topic, pictureId);
                if (picture == null)
                    picture = FindPicture(topic, levelNumber);
                return picture != null;
            }

            if (!string.IsNullOrEmpty(pictureId))
                return TryFindUniquePicture(database, pictureId, out topic, out picture);

            return TryFindByLevelNumber(database, levelNumber, out topic, out picture);
        }

        public static bool IsPictureCollected(
            AlbumCollectionDataSO database,
            AlbumTopicData expectedTopic,
            AlbumPictureData expectedPicture,
            IEnumerable<int> completedLevels)
        {
            if (database == null || expectedTopic == null || expectedPicture == null || completedLevels == null)
                return false;

            foreach (var levelNumber in completedLevels)
            {
                var level = LoadLevel(levelNumber);

                // Old JSON files have no album metadata. Preserve their former
                // level-number lookup, but resolve it to exactly one topic so
                // duplicate level numbers cannot advance every topic at once.
                if (!HasExplicitLink(level))
                {
                    if (TryFindByLevelNumber(database, levelNumber, out var legacyTopic, out var legacyPicture) &&
                        ReferenceEquals(legacyTopic, expectedTopic) &&
                        ReferenceEquals(legacyPicture, expectedPicture))
                        return true;
                    continue;
                }

                if (!TryResolve(database, level, levelNumber, out var topic, out var picture))
                    continue;

                if (ReferenceEquals(topic, expectedTopic) && ReferenceEquals(picture, expectedPicture))
                    return true;
            }

            return false;
        }

        public static bool HasExplicitLink(LevelData level) =>
            level != null &&
            (!string.IsNullOrWhiteSpace(level.collectionTopicId) ||
             !string.IsNullOrWhiteSpace(level.collectionPictureId));

        public static void ClearCache()
        {
            LevelCache.Clear();
            MissingLevelCache.Clear();
        }

        private static LevelData LoadLevel(int levelNumber)
        {
            if (levelNumber < 1 || MissingLevelCache.Contains(levelNumber)) return null;
            if (LevelCache.TryGetValue(levelNumber, out var cached)) return cached;

            var asset = Resources.Load<TextAsset>($"{LevelResourceFolder}/level_{levelNumber:00}");
            if (asset == null)
            {
                MissingLevelCache.Add(levelNumber);
                return null;
            }

            try
            {
                var level = JsonUtility.FromJson<LevelData>(asset.text);
                if (level != null) LevelCache[levelNumber] = level;
                else MissingLevelCache.Add(levelNumber);
                return level;
            }
            catch (Exception exception)
            {
                MissingLevelCache.Add(levelNumber);
                Debug.LogWarning($"[Album] Cannot parse level_{levelNumber:00}: {exception.Message}");
                return null;
            }
        }

        private static AlbumTopicData FindTopic(AlbumCollectionDataSO database, string topicId)
        {
            foreach (var candidate in database.Topics)
                if (candidate != null && SameId(candidate.Id, topicId)) return candidate;
            return null;
        }

        private static AlbumPictureData FindPicture(AlbumTopicData topic, string pictureId)
        {
            if (topic?.Pictures == null) return null;
            foreach (var candidate in topic.Pictures)
                if (candidate != null && SameId(candidate.Id, pictureId)) return candidate;
            return null;
        }

        private static AlbumPictureData FindPicture(AlbumTopicData topic, int levelNumber)
        {
            if (topic?.Pictures == null) return null;
            foreach (var candidate in topic.Pictures)
                if (candidate != null && candidate.LevelNumber == levelNumber) return candidate;
            return null;
        }

        private static bool TryFindByLevelNumber(
            AlbumCollectionDataSO database,
            int levelNumber,
            out AlbumTopicData topic,
            out AlbumPictureData picture)
        {
            foreach (var candidateTopic in database.Topics)
            {
                var candidatePicture = FindPicture(candidateTopic, levelNumber);
                if (candidatePicture == null) continue;
                topic = candidateTopic;
                picture = candidatePicture;
                return true;
            }

            topic = null;
            picture = null;
            return false;
        }

        private static bool TryFindUniquePicture(
            AlbumCollectionDataSO database,
            string pictureId,
            out AlbumTopicData topic,
            out AlbumPictureData picture)
        {
            topic = null;
            picture = null;
            foreach (var candidateTopic in database.Topics)
            {
                var candidatePicture = FindPicture(candidateTopic, pictureId);
                if (candidatePicture == null) continue;
                if (picture != null) return false; // Ambiguous ID: require topicId.
                topic = candidateTopic;
                picture = candidatePicture;
            }
            return picture != null;
        }

        private static string Normalize(string value) =>
            string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();

        private static bool SameId(string left, string right) =>
            string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);
    }
}
