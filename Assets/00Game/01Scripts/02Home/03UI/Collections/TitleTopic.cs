using System;
using DongA.GameDatas;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

namespace DongA.UI
{
    /// <summary>A topic card displayed in the Collection tab.</summary>
    public sealed class TitleTopic : MonoBehaviour
    {
        [Header("View")]
        [SerializeField] private Button openButton;
        [SerializeField] private Image titleBackground;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private Image progressFill;
        [SerializeField] private Image rewardImage;
        [SerializeField] private Image topicPicture;

        private Action<TitleTopic> clicked;
        private AsyncOperationHandle<Sprite> coverHandle;
        private bool hasCoverHandle;
        private bool coverWanted;
        private int coverRequestVersion;

        public AlbumTopicData Data { get; private set; }

        private void Awake()
        {
            if (openButton == null) openButton = GetComponent<Button>();
            if (titleBackground == null && titleText != null && titleText.transform.parent != null)
                titleBackground = titleText.transform.parent.GetComponent<Image>();
            if (openButton != null) openButton.onClick.AddListener(HandleClick);
        }

        public void Bind(
            AlbumTopicData data,
            int collected,
            Sprite titleSprite,
            Color titleOutlineColor,
            Action<TitleTopic> clickHandler)
        {
            coverWanted = false;
            ClearCover();
            Data = data;
            clicked = clickHandler;
            var total = data != null ? data.CompletionTarget : 0;
            collected = Mathf.Clamp(collected, 0, total);

            if (titleText != null)
            {
                titleText.text = data != null ? data.Title : string.Empty;
                titleText.gameObject.SetActive(true);

                // Every cloned topic starts with the same shared TMP material.
                // Work on the per-text material instance so one title cannot
                // overwrite (or keep) the outline color of all other titles.
                var titleMaterial = titleText.fontMaterial;
                titleMaterial.SetColor(ShaderUtilities.ID_OutlineColor, titleOutlineColor);
                titleText.outlineColor = titleOutlineColor;
                titleText.UpdateMeshPadding();
                titleText.SetMaterialDirty();
            }
            if (titleBackground != null)
            {
                titleBackground.sprite = titleSprite;
                titleBackground.enabled = titleBackground.sprite != null;
            }
            if (topicPicture != null)
            {
                topicPicture.sprite = null;
                topicPicture.color = Color.clear;
                topicPicture.preserveAspect = true;
            }
            if (rewardImage != null)
            {
                rewardImage.sprite = data != null ? data.RewardSprite : null;
                rewardImage.enabled = rewardImage.sprite != null;
                rewardImage.preserveAspect = true;
                rewardImage.raycastTarget = false;
            }
            if (progressText != null) progressText.text = $"{collected}/{total}";
            SetProgressFill(total > 0 ? collected / (float)total : 0f);

        }

        public void SetCoverVisible(bool visible)
        {
            coverWanted = visible;

            if (!visible)
            {
                ClearCover();
                return;
            }

            if (Data == null || topicPicture == null || hasCoverHandle || topicPicture.sprite != null)
                return;

            LoadCover(Data.CoverLevelNumber);
        }

        public void ReleaseCover() => SetCoverVisible(false);

        private void LoadCover(int levelNumber)
        {
            int requestVersion = ++coverRequestVersion;
            coverHandle = Addressables.LoadAssetAsync<Sprite>(
                LevelThumbnailAddress.GetSpriteKey(LevelThumbnailType.Campaign, levelNumber));
            hasCoverHandle = true;
            coverHandle.Completed += op =>
            {
                if (this == null || requestVersion != coverRequestVersion ||
                    Data == null || Data.CoverLevelNumber != levelNumber || !coverWanted)
                    return;

                if (op.Status != AsyncOperationStatus.Succeeded || op.Result == null ||
                    topicPicture == null)
                    return;

                topicPicture.sprite = op.Result;
                topicPicture.color = Color.white;
            };
        }

        private void ClearCover()
        {
            coverRequestVersion++;
            if (hasCoverHandle)
            {
                hasCoverHandle = false;
                if (coverHandle.IsValid()) Addressables.Release(coverHandle);
                coverHandle = default;
            }

            if (topicPicture == null) return;
            topicPicture.sprite = null;
            topicPicture.color = Color.clear;
        }

        private void SetProgressFill(float normalizedProgress)
        {
            if (progressFill == null) return;

            // Configure at runtime as well so every cloned topic behaves the
            // same even if an individual prefab instance was saved as Simple.
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFill.fillAmount = Mathf.Clamp01(normalizedProgress);
        }

        private void HandleClick()
        {
            AnalyticsNavigation.Button("collection", "topic");
            clicked?.Invoke(this);
        }

        private void OnDestroy()
        {
            ClearCover();
            if (openButton != null) openButton.onClick.RemoveListener(HandleClick);
        }
    }
}
