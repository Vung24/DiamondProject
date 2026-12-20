using System;
using DongA.Events;
using GameIAP;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public enum RemoveAdsOfferType
    {
        Auto,
        Bundle,
        RemoveAdsOnly
    }

    public class PopupNoAds : PopupBase
    {
        public static PopupNoAds Instance { get; private set; }

        public static event Action<string> OnPurchaseStarted;
        public static event Action<string> OnPurchaseSucceededAndClosed;
        public static event Action OnBundlePurchaseSucceededAndClosed;
        public static event Action<string> OnPopupClosed;

        [Header("No Ads Actions")]
        [SerializeField] private RemoveAdsOfferType _offerType = RemoveAdsOfferType.Auto;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _purchaseButton;
        [SerializeField] private TMP_Text _priceText;

        private bool _purchaseInProgress;
        private bool _notifyPurchaseAfterClose;
        private RemoveAdsOfferType _activeOfferType = RemoveAdsOfferType.Auto;
        private string _activeProductId;

        protected override void Awake()
        {
            base.Awake();
            Instance = this;

            if (_closeButton != null)
                _closeButton.onClick.AddListener(Close);

            if (_purchaseButton != null)
                _purchaseButton.onClick.AddListener(RequestPurchase);

            RefreshPurchaseState();
        }

        private void OnEnable()
        {
            IAPManager.OnStoreReady += RefreshPurchaseState;
            IAPManager.OnPurchaseCompleted += HandleIAPPurchaseCompleted;
            GameEvents.OnNoAdsChanged += RefreshPurchaseState;
            GameEvents.OnStorageSlotUnlocked += RefreshPurchaseState;
            RefreshPurchaseState();
        }

        private void OnDisable()
        {
            IAPManager.OnStoreReady -= RefreshPurchaseState;
            IAPManager.OnPurchaseCompleted -= HandleIAPPurchaseCompleted;
            GameEvents.OnNoAdsChanged -= RefreshPurchaseState;
            GameEvents.OnStorageSlotUnlocked -= RefreshPurchaseState;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (_closeButton != null)
                _closeButton.onClick.RemoveListener(Close);

            if (_purchaseButton != null)
                _purchaseButton.onClick.RemoveListener(RequestPurchase);
        }

        public void SetPrice(string localizedPrice)
        {
            if (_priceText != null && !string.IsNullOrWhiteSpace(localizedPrice))
                _priceText.text = localizedPrice;
        }

        public void ShowPopup(RemoveAdsOfferType offerType)
        {
            _activeOfferType = offerType;
            RefreshPurchaseState();
            base.ShowPopup();
        }

        public void Close()
        {
            UIEvent.OnClosePopupButtonClicked?.Invoke();
            HidePopup(true);
        }

        public void RequestPurchase()
        {
            if (_purchaseInProgress) return;

            AnalyticsNavigation.Button("no_ads", "purchase");
            RemoveAdConfig config = GetOfferConfig();
            if (config == null || !config.Enable || string.IsNullOrWhiteSpace(config.ProductId))
            {
                Debug.LogError("[PopupNoAds] Remove Ads config is disabled or invalid.", this);
                return;
            }

            if (IsOfferGranted(config))
            {
                CompletePurchaseUI();
                return;
            }

            _purchaseInProgress = true;
            _activeProductId = config.ProductId;
            OnPurchaseStarted?.Invoke(config.ProductId);
            RefreshPurchaseState();

            GameIAPManager manager = GameIAPManager.EnsureInstance();
            if (manager == null)
            {
                Debug.LogError("[PopupNoAds] IAP manager is unavailable.", this);
                PurchaseFailed();
                return;
            }

            manager.BuyProduct(config.ProductId);
        }

        public void PurchaseFailed()
        {
            _purchaseInProgress = false;
            RefreshPurchaseState();
        }

        private void HandleIAPPurchaseCompleted(string productId, bool success)
        {
            RemoveAdConfig config = GetOfferConfig();
            if (config == null) return;
            if (productId != config.ProductId) return;

            if (success && IsOfferGranted(config))
            {
                // Chỉ thưởng tray runtime khi giao dịch được bấm từ chính popup này.
                // Restore entitlement hoặc mở lại gói đã sở hữu không được cộng thêm lần nữa.
                _notifyPurchaseAfterClose = _purchaseInProgress;
                CompletePurchaseUI();
            }
            else
                PurchaseFailed();
        }

        private void CompletePurchaseUI()
        {
            _purchaseInProgress = false;
            HidePopup(true);
        }

        protected override void OnPopupHidden()
        {
            base.OnPopupHidden();
            if (_notifyPurchaseAfterClose)
            {
                _notifyPurchaseAfterClose = false;
                OnPurchaseSucceededAndClosed?.Invoke(_activeProductId);
                if (ResolvedOfferType == RemoveAdsOfferType.Bundle)
                    OnBundlePurchaseSucceededAndClosed?.Invoke();
            }

            OnPopupClosed?.Invoke(_activeProductId ?? GetOfferConfig()?.ProductId);
            _activeProductId = null;
        }

        private void RefreshPurchaseState()
        {
            RemoveAdConfig config = GetOfferConfig();
            bool hasProduct = config != null && config.Enable &&
                              !string.IsNullOrWhiteSpace(config.ProductId);
            bool isOwned = hasProduct && IsOfferGranted(config);

            if (_priceText != null)
            {
                if (isOwned)
                    _priceText.text = "OWNED";
                else
                {
                    string localizedPrice = hasProduct
                        ? GameIAPManager.Instance?.TryGetLocalizedPriceString(config.ProductId)
                        : null;

                    if (!string.IsNullOrWhiteSpace(localizedPrice))
                        _priceText.text = localizedPrice;
                    else if (hasProduct && !string.IsNullOrWhiteSpace(config.FallbackPriceText))
                        _priceText.text = config.FallbackPriceText;
                }
            }

            if (_purchaseButton != null)
                _purchaseButton.interactable = hasProduct && !isOwned && !_purchaseInProgress;
        }

        private RemoveAdsOfferType ResolvedOfferType
        {
            get
            {
                if (_activeOfferType != RemoveAdsOfferType.Auto) return _activeOfferType;
                if (_offerType != RemoveAdsOfferType.Auto) return _offerType;
                return gameObject.name.IndexOf("Bundle", StringComparison.OrdinalIgnoreCase) >= 0
                    ? RemoveAdsOfferType.Bundle
                    : RemoveAdsOfferType.RemoveAdsOnly;
            }
        }

        private RemoveAdConfig GetOfferConfig() =>
            ResolvedOfferType == RemoveAdsOfferType.Bundle
                ? GameIAPManager.GetRemoveAdsConfig()
                : GameIAPManager.GetRemoveAdsOnlyConfig();

        private bool IsOfferGranted(RemoveAdConfig config) =>
            ResolvedOfferType == RemoveAdsOfferType.Bundle
                ? DongA.Shop.ShopManager.IsRemoveAdsBundleGranted(config)
                : DongA.Shop.ShopManager.IsRemoveAdsOnlyGranted(config);
    }
}
