using System.Collections;
using System.Collections.Generic;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public sealed class TitleTopicPopup : PopupBase
    {
        public const string AddressableKey = "Canvas_TitleTopicPopup";

        [Header("Topic Popup")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Image titleBannerImage;
        [SerializeField] private Image rewardImage;
        [SerializeField] private TMPro.TextMeshProUGUI rewardCountText;
        [SerializeField] private TMPro.TextMeshProUGUI progressText;
        [SerializeField] private Image progressFill;
        [SerializeField] private ScrollRect pictureScroll;
        [SerializeField] private Transform pictureRoot;
        [SerializeField] private PictureItem picturePrefab;

        private readonly List<PictureItem> spawnedItems = new List<PictureItem>();
        private readonly Dictionary<AlbumPictureData, PictureItem> pictureItems =
            new Dictionary<AlbumPictureData, PictureItem>();
        private CollectionTopicSpriteLoader spriteLoader;
        private Coroutine resetScrollRoutine;

        protected override void Awake()
        {
            base.Awake();
            spriteLoader = GetComponent<CollectionTopicSpriteLoader>();
            if (spriteLoader == null)
                spriteLoader = gameObject.AddComponent<CollectionTopicSpriteLoader>();

            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (backdropButton != null) backdropButton.onClick.AddListener(Close);
        }

        public void Show(
            AlbumTopicData topic,
            int collected,
            System.Func<AlbumPictureData, bool> isUnlocked)
        {
            if (topic == null || picturePrefab == null || pictureRoot == null)
            {
                Debug.LogError("[Album] TitleTopicPopup is missing topic or prefab references.", this);
                return;
            }

            if (titleBannerImage != null)
            {
                titleBannerImage.sprite = topic.ThemeTopicSprite;
                titleBannerImage.enabled = titleBannerImage.sprite != null;
                if (titleBannerImage.sprite != null) titleBannerImage.SetNativeSize();
            }
            if (rewardImage != null)
            {
                rewardImage.sprite = topic.RewardSprite;
                rewardImage.enabled = rewardImage.sprite != null;
            }
            if (rewardCountText != null)
            {
                rewardCountText.text = $"x{topic.RewardAmount}";
                rewardCountText.gameObject.SetActive(topic.RewardAmount > 0);
            }
            SetProgress(collected, topic.CompletionTarget);
            spriteLoader.ReleaseTopic();
            ClearItems();

            foreach (var pictureData in topic.Pictures)
            {
                var item = Instantiate(picturePrefab, pictureRoot);
                item.name = $"Picture_{pictureData.Id}";
                item.Bind(pictureData, isUnlocked(pictureData));
                spawnedItems.Add(item);
                pictureItems[pictureData] = item;
            }

            base.ShowPopup();
            ResetScrollToTop();
            spriteLoader.LoadTopic(topic, HandlePictureLoaded);
        }

        public override void InitializePopup()
        {
            base.InitializePopup();
            BringToFront();
        }

        private void BringToFront()
        {
            // Addressable popup must not inherit the Collection panel's hierarchy/sorting.
            if (transform.parent != null) transform.SetParent(null, false);
            transform.SetAsLastSibling();

            if (canvas != null)
            {
                // Screen Space - Camera is always rendered behind a Screen Space - Overlay canvas.
                // The Home/Collection UI uses Overlay, so this popup must use the same render mode.
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 32000;
            }

            if (backgroundPanel != null) backgroundPanel.transform.SetAsFirstSibling();
            if (popup != null) popup.transform.SetAsLastSibling();
        }

        public void SetProgress(int collected, int total)
        {
            total = Mathf.Max(1, total);
            collected = Mathf.Clamp(collected, 0, total);
            if (progressText != null) progressText.text = $"{collected}/{total}";
            if (progressFill != null)
            {
                progressFill.type = Image.Type.Filled;
                progressFill.fillMethod = Image.FillMethod.Horizontal;
                progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
                progressFill.fillAmount = collected / (float)total;
            }
        }

        private void Close() => HidePopup();

        protected override void OnPopupHidden()
        {
            spriteLoader?.ReleaseTopic();
            foreach (var item in spawnedItems)
                item?.SetPicture(null);
            base.OnPopupHidden();
        }

        private void HandlePictureLoaded(AlbumPictureData picture, Sprite sprite)
        {
            if (picture != null && pictureItems.TryGetValue(picture, out var item) && item != null)
                item.SetPicture(sprite);
        }

        private void ClearItems()
        {
            foreach (var item in spawnedItems)
            {
                if (item == null) continue;
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
            spawnedItems.Clear();
            pictureItems.Clear();
        }

        private void ResetScrollToTop()
        {
            if (pictureScroll == null) return;

            pictureScroll.StopMovement();
            pictureScroll.verticalNormalizedPosition = 1f;

            if (resetScrollRoutine != null) StopCoroutine(resetScrollRoutine);
            resetScrollRoutine = StartCoroutine(ResetScrollAfterLayout());
        }

        private IEnumerator ResetScrollAfterLayout()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();

            if (pictureRoot is RectTransform contentRect)
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);

            pictureScroll.StopMovement();
            pictureScroll.verticalNormalizedPosition = 1f;
            resetScrollRoutine = null;
        }

        private void OnDestroy()
        {
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (backdropButton != null) backdropButton.onClick.RemoveListener(Close);
        }
    }
}
