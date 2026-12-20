using System.Collections;
using System.Collections.Generic;
using DongA.GameDatas;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace DongA.UI
{
    public class CollectionsPanel : BasePanel
    {
        [Header("Album Data")]
        [SerializeField] private AlbumCollectionDataSO albumDatabase;
        [SerializeField] private ThemeTitleSO themeTitle;

        [Header("Topic List")]
        [FormerlySerializedAs("chapterRoot")]
        [SerializeField] private Transform topicRoot;
        [SerializeField] private ScrollRect topicScroll;
        [SerializeField, Min(0f)] private float coverPreloadMargin = 120f;
        [SerializeField] private TextMeshProUGUI totalProgressText;
        [SerializeField] private Image totalProgressFill;
        private readonly List<TitleTopic> topicViews = new List<TitleTopic>();
        private CampaignSaveData progress;
        private Coroutine visibleCoverRoutine;
        private bool initialized;
        private bool isShown;

        public override TabType Type => TabType.Collections;
        public override bool KeepAliveWhenHidden => true;

        public override void OnInit() => EnsureInitialized();

        public override void OnShow()
        {
            isShown = true;
            EnsureInitialized();
            Refresh(CampaignSaveSystem.Load());
        }

        public override void OnHide()
        {
            isShown = false;
            if (visibleCoverRoutine != null)
            {
                StopCoroutine(visibleCoverRoutine);
                visibleCoverRoutine = null;
            }

            foreach (var topicView in topicViews)
                topicView?.ReleaseCover();
        }

        public void Refresh(CampaignSaveData campaignProgress)
        {
            progress = campaignProgress ?? new CampaignSaveData();
            progress.completedLevels ??= new List<int>();
            progress.claimedAlbumTopicRewards ??= new List<string>();
            if (albumDatabase == null) return;

            var totalCollected = 0;
            for (var i = 0; i < topicViews.Count; i++)
            {
                var topic = albumDatabase.Topics[i];
                var collected = CountCollected(topic);
                totalCollected += Mathf.Min(collected, topic.CompletionTarget);
                var titleSprite = themeTitle != null ? themeTitle.GetTitleSprite(i) : null;
                var titleOutlineColor = themeTitle != null ? themeTitle.GetOutlineColor(i) : Color.white;
                topicViews[i].Bind(topic, collected, titleSprite, titleOutlineColor, OpenTopic);
                TryGrantCompletedTopicReward(topic, collected);
            }

            var totalPictures = albumDatabase.TotalCompletionTarget;
            totalCollected = Mathf.Clamp(totalCollected, 0, totalPictures);

            if (totalProgressText != null)
                totalProgressText.text = $"{totalCollected}/{totalPictures}";

            SetTotalProgressFill(totalPictures > 0 ? totalCollected / (float)totalPictures : 0f);
            TryGrantGrandPrize(totalCollected, totalPictures);
            ScheduleVisibleCoverRefresh();
        }

        private void SetTotalProgressFill(float normalizedProgress)
        {
            if (totalProgressFill == null) return;

            totalProgressFill.type = Image.Type.Filled;
            totalProgressFill.fillMethod = Image.FillMethod.Horizontal;
            totalProgressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            totalProgressFill.fillAmount = Mathf.Clamp01(normalizedProgress);
        }

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            BuildTopicViews();

            if (topicScroll == null && topicRoot != null)
                topicScroll = topicRoot.GetComponentInParent<ScrollRect>();

            if (topicScroll != null)
                topicScroll.onValueChanged.AddListener(HandleTopicScroll);
        }

        private void HandleTopicScroll(Vector2 _)
        {
            if (isShown) RefreshVisibleTopicCovers();
        }

        private void ScheduleVisibleCoverRefresh()
        {
            if (!isShown || !isActiveAndEnabled) return;
            if (visibleCoverRoutine != null) StopCoroutine(visibleCoverRoutine);
            visibleCoverRoutine = StartCoroutine(RefreshVisibleCoversAfterLayout());
        }

        private IEnumerator RefreshVisibleCoversAfterLayout()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();

            // The template is cloned into a GridLayoutGroup at runtime. Rebuild the
            // content explicitly before testing viewport bounds; otherwise every new
            // topic can still report its pre-layout position and all covers get culled.
            if (topicRoot is RectTransform contentRect)
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);

            RefreshVisibleTopicCovers();
            visibleCoverRoutine = null;
        }

        private void RefreshVisibleTopicCovers()
        {
            RectTransform viewport = topicScroll != null ? topicScroll.viewport : null;
            if (viewport == null)
            {
                // A missing/custom ScrollRect must not leave every cover transparent.
                foreach (var topicView in topicViews)
                    topicView?.SetCoverVisible(true);
                return;
            }

            foreach (var topicView in topicViews)
            {
                if (topicView == null) continue;
                var topicRect = topicView.transform as RectTransform;
                topicView.SetCoverVisible(
                    topicRect != null && IsInsideViewport(viewport, topicRect, coverPreloadMargin));
            }
        }

        private static bool IsInsideViewport(RectTransform viewport, RectTransform item, float margin)
        {
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, item);
            var viewportRect = viewport.rect;
            return bounds.max.x >= viewportRect.xMin - margin &&
                   bounds.min.x <= viewportRect.xMax + margin &&
                   bounds.max.y >= viewportRect.yMin - margin &&
                   bounds.min.y <= viewportRect.yMax + margin;
        }

        private void BuildTopicViews()
        {
            if (albumDatabase == null || topicRoot == null)
            {
                Debug.LogError("[Album] CollectionsPanel is missing AlbumCollectionDataSO or topicRoot.", this);
                return;
            }

            var existing = topicRoot.GetComponentsInChildren<TitleTopic>(true);
            if (existing.Length == 0)
            {
                Debug.LogError("[Album] Put one TitleTopic template below topicRoot.", this);
                return;
            }

            var template = existing[0];
            for (var index = 0; index < albumDatabase.Topics.Count; index++)
            {
                var view = index < existing.Length
                    ? existing[index]
                    : Instantiate(template, topicRoot);
                view.name = $"TitleTopic_{albumDatabase.Topics[index].Id}";
                view.gameObject.SetActive(true);
                topicViews.Add(view);
            }

            for (var index = albumDatabase.Topics.Count; index < existing.Length; index++)
                existing[index].gameObject.SetActive(false);
        }

        private void OpenTopic(TitleTopic view)
        {
            if (view == null || view.Data == null) return;
            var topic = view.Data;

            if (PopupAddressableManager.Instance == null)
            {
                Debug.LogError("[Album] PopupAddressableManager is missing in Home scene.", this);
                return;
            }

            PopupAddressableManager.Instance.ShowPopup<TitleTopicPopup>(
                TitleTopicPopup.AddressableKey,
                popup =>
                {
                    popup.Show(
                        topic,
                        CountCollected(topic),
                        picture => IsPictureCollected(topic, picture));
                });
        }

        private bool IsPictureCollected(AlbumTopicData topic, AlbumPictureData picture)
        {
            if (topic == null || picture == null || progress == null) return false;
            return CollectionLevelConnector.IsPictureCollected(
                albumDatabase, topic, picture, progress.completedLevels);
        }

        private int CountCollected(AlbumTopicData topic)
        {
            var count = 0;
            if (topic?.Pictures == null) return count;
            foreach (var picture in topic.Pictures)
                if (IsPictureCollected(topic, picture)) count++;
            return count;
        }

        private void TryGrantCompletedTopicReward(AlbumTopicData topic, int collected)
        {
            if (topic == null || topic.CompletionTarget <= 0 || collected < topic.CompletionTarget ||
                topic.RewardAmount <= 0 || string.IsNullOrWhiteSpace(topic.Id))
                return;

            if (progress.claimedAlbumTopicRewards.Exists(
                    id => string.Equals(id, topic.Id, System.StringComparison.OrdinalIgnoreCase)))
                return;

            switch (topic.RewardType)
            {
                case RewardType.HP:
                    HeartSystem.Add(topic.RewardAmount, "album_collection", "topic_complete");
                    break;
                case RewardType.Coins:
                    CoinSystem.Add(
                        topic.RewardAmount,
                        "album_collection",
                        "topic_complete");
                    break;
                case RewardType.Boost:
                    BoostInventory.Grant(
                        topic.RewardBoostType,
                        topic.RewardAmount,
                        "album_collection",
                        "topic_complete");
                    break;
                case RewardType.UnlimitedHP:
                    HeartSystem.AddUnlimitedMinutes(
                        topic.RewardAmount,
                        "album_collection",
                        "topic_complete");
                    break;
                default:
                    Debug.LogWarning($"[Album] Unsupported reward type for topic '{topic.Id}'.", this);
                    return;
            }

            progress.claimedAlbumTopicRewards.Add(topic.Id);
            CampaignSaveSystem.Save(progress);
        }

        private void TryGrantGrandPrize(int totalCollected, int totalPictures)
        {
            if (progress == null || progress.claimedAlbumGrandPrize || totalPictures <= 0 ||
                totalCollected < totalPictures)
                return;

            if (albumDatabase.GrandPrizeCoins > 0)
            {
                CoinSystem.Add(
                    albumDatabase.GrandPrizeCoins,
                    "album_collection",
                    "album_complete");
            }

            int boosterAmount = albumDatabase.GrandPrizeBoosterAmount;
            IReadOnlyList<BoostType> boosters = albumDatabase.GrandPrizeBoosters;
            if (boosterAmount > 0 && boosters != null)
            {
                var grantedTypes = new HashSet<BoostType>();
                foreach (BoostType booster in boosters)
                {
                    if (!grantedTypes.Add(booster)) continue;
                    BoostInventory.Grant(
                        booster,
                        boosterAmount,
                        "album_collection",
                        "album_complete");
                }
            }

            progress.claimedAlbumGrandPrize = true;
            CampaignSaveSystem.Save(progress);
        }

        private void OnDestroy()
        {
            if (topicScroll != null)
                topicScroll.onValueChanged.RemoveListener(HandleTopicScroll);
        }

    }
}
