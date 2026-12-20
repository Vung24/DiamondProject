using GameIAP;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.Shop
{
    public sealed class ShopCoinUI : MonoBehaviour
    {
        [Header("Static Shop Binding")]
        [SerializeField] private ShopProductSO configuredProduct;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI coinAmountText;
        [SerializeField] private TextMeshProUGUI priceText;
        [SerializeField] private Button purchaseButton;
        [SerializeField] private Image coinPackImage;

        [Header("Price Text")]
        [SerializeField, Min(1f)] private float minPriceFontSize = 28f;
        [SerializeField, Min(1f)] private float maxPriceFontSize = 44f;

        [Header("Purchase Success Animation")]
        [SerializeField, Range(1, 16)] private int coinFlyIconCount = 8;

        private ShopProductSO productData;
        private bool purchaseRequested;
        private bool successAnimationPlaying;
        private bool eventsSubscribed;
        private ShopPurchaseSuccessEffects successEffects;

        public ShopProductSO ConfiguredProduct => configuredProduct;

        public void Bind(
            ShopProductSO data,
            ShopAssetConfigSO assetConfig,
            RectTransform coinTarget = null,
            Sprite coinSpriteFallback = null)
        {
            productData = data;
            Sprite coinSprite =
                assetConfig != null && assetConfig.coinSprite != null
                    ? assetConfig.coinSprite
                    : coinSpriteFallback;

            if (successEffects == null)
                successEffects = new ShopPurchaseSuccessEffects(this, coinPackImage, purchaseButton);
            successEffects.Configure(coinSprite, coinTarget, coinFlyIconCount);

            if (coinPackImage != null && data != null && data.artwork != null)
                coinPackImage.sprite = data.artwork;

            if (purchaseButton != null)
            {
                purchaseButton.onClick.RemoveListener(OnPurchaseClick);
                purchaseButton.onClick.AddListener(OnPurchaseClick);
            }

            ConfigurePriceText();
            SubscribeEvents();
            RefreshUI();
        }

        private void ConfigurePriceText()
        {
            if (priceText == null) return;

            priceText.enableAutoSizing = true;
            priceText.fontSizeMin = Mathf.Min(minPriceFontSize, maxPriceFontSize);
            priceText.fontSizeMax = Mathf.Max(minPriceFontSize, maxPriceFontSize);
            priceText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        public void RefreshUI()
        {
            if (productData == null) return;

            if (coinAmountText != null)
                coinAmountText.text = GetCoinAmount(productData).ToString();

            if (priceText != null)
            {
                string localizedPrice =
                    GameIAPManager.Instance?.TryGetLocalizedPriceString(productData.productId);
                priceText.text = string.IsNullOrWhiteSpace(localizedPrice)
                    ? productData.priceText
                    : localizedPrice;
            }

            if (purchaseButton != null)
                purchaseButton.interactable =
                    !purchaseRequested && !successAnimationPlaying;
        }

        private static int GetCoinAmount(ShopProductSO product)
        {
            int total = 0;
            if (product?.rewards == null) return total;

            foreach (ShopReward reward in product.rewards)
            {
                if (reward != null && reward.type == ShopRewardType.Coins)
                    total += Mathf.Max(0, reward.quantity);
            }

            return total;
        }

        private void OnDestroy()
        {
            if (eventsSubscribed)
            {
                ShopManager.OnPurchaseSuccess -= HandlePurchaseSuccess;
                IAPManager.OnStoreReady -= RefreshUI;
                IAPManager.OnPurchaseCompleted -= HandleIapPurchaseCompleted;
            }

            purchaseButton?.onClick.RemoveListener(OnPurchaseClick);
            successEffects?.Dispose();
        }

        private void SubscribeEvents()
        {
            if (eventsSubscribed) return;

            eventsSubscribed = true;
            ShopManager.OnPurchaseSuccess += HandlePurchaseSuccess;
            IAPManager.OnStoreReady += RefreshUI;
            IAPManager.OnPurchaseCompleted += HandleIapPurchaseCompleted;
        }

        private void OnPurchaseClick()
        {
            if (productData == null || purchaseRequested || successAnimationPlaying)
                return;

            AnalyticsNavigation.Button("shop", "purchase_coin");
            purchaseRequested = true;
            RefreshUI();

            GameIAPManager manager = GameIAPManager.EnsureInstance();
            if (manager != null && GameIAPManager.IsCoinPackProduct(productData.productId))
            {
                manager.BuyProduct(productData.productId);
                return;
            }

            purchaseRequested = false;
            RefreshUI();
            Debug.LogError(
                $"[ShopCoinUI] Coin IAP product is not configured: {productData.productId}",
                this);
        }

        private void HandleIapPurchaseCompleted(string productId, bool success)
        {
            if (!purchaseRequested || productData == null || productData.productId != productId)
                return;

            if (success) return;

            purchaseRequested = false;
            RefreshUI();
        }

        private void HandlePurchaseSuccess(string productId)
        {
            if (!purchaseRequested || productData == null || productData.productId != productId)
                return;

            PlayPurchaseSuccessEffects();
        }

        private void PlayPurchaseSuccessEffects()
        {
            if (successAnimationPlaying) return;

            successAnimationPlaying = true;
            purchaseRequested = false;
            RefreshUI();

            void CompleteEffects()
            {
                successAnimationPlaying = false;
                RefreshUI();
            }

            if (successEffects == null)
            {
                CompleteEffects();
                return;
            }

            successEffects.PlayConsumablePulse(
                includeCoinFly: true,
                onComplete: CompleteEffects);
        }
    }
}
