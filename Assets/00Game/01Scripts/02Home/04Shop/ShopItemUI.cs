using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.Shop
{
    /// <summary>
    /// View for one shop product. Purchase routing and effects live in dedicated helpers.
    /// </summary>
    public class ShopItemUI : MonoBehaviour
    {
        [Header("Static Shop Binding")]
        [SerializeField] private ShopProductSO configuredProduct;

        [SerializeField] private TextMeshProUGUI priceText;
        [SerializeField] private Button purchaseButton;
        [SerializeField] private Image mainVisualImage;

        [Header("Dynamic Rewards (Optional)")]
        [SerializeField] private Transform rewardsContainer;
        [SerializeField] private ShopRewardItemUI rewardItemPrefab;

        [Header("Purchase Success Animation")]
        [SerializeField, Min(0.05f)] private float successPullUpDuration = 0.4f;
        [SerializeField, Min(50f)] private float successPullUpDistance = 500f;
        [SerializeField, Range(1, 16)] private int coinFlyIconCount = 8;

        private ShopItemPurchaseController purchaseController;
        private ShopRewardListPresenter rewardListPresenter;
        private ShopPurchaseSuccessEffects successEffects;
        private Transform bestValueBadge;
        private bool bestValueBadgeResolved;

        public ShopProductSO ConfiguredProduct => configuredProduct;

        public void Bind(
            ShopProductSO data,
            ShopAssetConfigSO assetConfig,
            RectTransform coinTarget = null,
            Sprite coinSpriteFallback = null)
        {
            if (data == null)
            {
                Debug.LogError("[ShopItemUI] Cannot bind a null product.", this);
                return;
            }

            Sprite coinSprite =
                assetConfig != null && assetConfig.coinSprite != null
                    ? assetConfig.coinSprite
                    : coinSpriteFallback;

            if (mainVisualImage != null && data.artwork != null)
                mainVisualImage.sprite = data.artwork;

            SetupBestValueBadge(data.showBestValue, assetConfig);

            if (rewardListPresenter == null)
                rewardListPresenter = new ShopRewardListPresenter(rewardsContainer, rewardItemPrefab);
            rewardListPresenter.Bind(data.rewards, assetConfig);

            if (successEffects == null)
                successEffects = new ShopPurchaseSuccessEffects(this, mainVisualImage, purchaseButton);
            successEffects.Configure(
                coinSprite,
                coinTarget,
                coinFlyIconCount,
                successPullUpDuration,
                successPullUpDistance);

            if (purchaseButton != null)
            {
                purchaseButton.onClick.RemoveListener(HandlePurchaseClick);
                purchaseButton.onClick.AddListener(HandlePurchaseClick);
            }

            if (purchaseController == null)
                purchaseController = new ShopItemPurchaseController(this);
            purchaseController.Bind(data);
        }

        public void RefreshUI()
        {
            purchaseController?.Refresh();
        }

        private void OnDestroy()
        {
            if (purchaseButton != null)
                purchaseButton.onClick.RemoveListener(HandlePurchaseClick);

            purchaseController?.Dispose();
            successEffects?.Dispose();
        }

        private void HandlePurchaseClick()
        {
            AnalyticsNavigation.Button("shop", "purchase");
            purchaseController?.Purchase();
        }

        internal void SetPrice(string value)
        {
            if (priceText != null)
                priceText.text = value;
        }

        internal void SetPurchaseInteractable(bool interactable)
        {
            if (purchaseButton != null)
                purchaseButton.interactable = interactable;
        }

        internal void SetItemVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }

        internal void PlayPurchaseSuccessEffects(
            bool hideAfterAnimation,
            bool includeCoinFly,
            Action onComplete)
        {
            if (successEffects == null)
            {
                onComplete?.Invoke();
                return;
            }

            if (hideAfterAnimation)
                successEffects.PlayOwnedExit(includeCoinFly, onComplete);
            else
                successEffects.PlayConsumablePulse(includeCoinFly, onComplete);
        }

        private void SetupBestValueBadge(bool visible, ShopAssetConfigSO assetConfig)
        {
            const string badgeName = "BestValueBadge";
            Transform badgeTransform = ResolveBestValueBadge(badgeName);
            Sprite badgeSprite = assetConfig != null ? assetConfig.bestValueSprite : null;

            if (!visible || badgeSprite == null)
            {
                if (badgeTransform != null)
                    badgeTransform.gameObject.SetActive(false);
                return;
            }

            Image badgeImage;
            if (badgeTransform == null)
            {
                var badgeObject = new GameObject(
                    badgeName,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                badgeTransform = badgeObject.transform;
                bestValueBadge = badgeTransform;
                badgeTransform.SetParent(transform, false);
                badgeImage = badgeObject.GetComponent<Image>();

                var rect = (RectTransform)badgeTransform;
                rect.anchorMin = Vector2.one;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(-42f, -36f);
                rect.sizeDelta = new Vector2(140f, 140f);
            }
            else
            {
                badgeImage = badgeTransform.GetComponent<Image>();
                if (badgeImage == null)
                    badgeImage = badgeTransform.gameObject.AddComponent<Image>();
            }

            badgeImage.sprite = badgeSprite;
            badgeImage.preserveAspect = true;
            badgeImage.raycastTarget = false;
            badgeTransform.gameObject.SetActive(true);
            badgeTransform.SetAsLastSibling();
        }

        private Transform ResolveBestValueBadge(string badgeName)
        {
            if (bestValueBadgeResolved) return bestValueBadge;
            bestValueBadgeResolved = true;
            for (var i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.name != badgeName) continue;
                bestValueBadge = child;
                break;
            }
            return bestValueBadge;
        }
    }
}
