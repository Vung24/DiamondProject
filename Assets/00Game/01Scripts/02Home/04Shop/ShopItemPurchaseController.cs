using DongA.Events;
using DongA.UI;
using GameIAP;
using UnityEngine;

namespace DongA.Shop
{
    /// <summary>
    /// Coordinates purchase routes and store/popup callbacks for one ShopItemUI.
    /// </summary>
    internal sealed class ShopItemPurchaseController
    {
        private readonly ShopItemUI view;
        private ShopProductSO product;
        private bool purchaseRequested;
        private bool successAnimationPlaying;
        private bool eventsSubscribed;

        public ShopItemPurchaseController(ShopItemUI view)
        {
            this.view = view;
        }

        public void Bind(ShopProductSO data)
        {
            product = data;
            SubscribeEvents();
            Refresh();
        }

        public void Dispose()
        {
            if (!eventsSubscribed) return;
            eventsSubscribed = false;

            GameEvents.OnNoAdsChanged -= Refresh;
            GameEvents.OnStorageSlotUnlocked -= Refresh;
            ShopManager.OnPurchaseSuccess -= HandlePurchaseSuccess;
            IAPManager.OnStoreReady -= Refresh;
            IAPManager.OnPurchaseCompleted -= HandleIapPurchaseCompleted;
            PopupNoAds.OnPurchaseStarted -= HandleNoAdsPurchaseStarted;
            PopupNoAds.OnPurchaseSucceededAndClosed -= HandleNoAdsPurchaseSucceededAndClosed;
            PopupNoAds.OnPopupClosed -= HandleNoAdsPopupClosed;
            PopupStarterPack.OnPurchaseStarted -= HandleStarterPackPurchaseStarted;
            PopupStarterPack.OnPurchaseSucceededAndClosed -= HandleStarterPackPurchaseSucceededAndClosed;
            PopupStarterPack.OnPopupClosed -= HandleStarterPackPopupClosed;
        }

        public void Refresh()
        {
            if (product == null) return;

            string displayPrice = product.priceText;
            if (IsIapBundle())
            {
                string localizedPrice =
                    GameIAPManager.Instance?.TryGetLocalizedPriceString(product.productId);
                if (!string.IsNullOrWhiteSpace(localizedPrice))
                    displayPrice = localizedPrice;
            }

            view.SetPrice(displayPrice);

            bool isOwned = ShopManager.IsProductGranted(product);
            if (IsStarterPack() && !PopupStarterPack.IsOfferAvailable())
            {
                view.SetPurchaseInteractable(false);
                view.SetItemVisible(false);
                return;
            }

            if (isOwned && !purchaseRequested && !successAnimationPlaying)
            {
                view.SetPurchaseInteractable(false);
                view.SetItemVisible(false);
                return;
            }

            view.SetItemVisible(true);
            view.SetPurchaseInteractable(
                !purchaseRequested && !successAnimationPlaying && !isOwned);
        }

        public void Purchase()
        {
            if (product == null || purchaseRequested || successAnimationPlaying) return;

            if (ContainsReward(ShopRewardType.RemoveAds))
            {
                if (IsRemoveAdsBundle())
                    UIEvent.OnShowPopup?.Invoke(PopupType.NoAdsBundle);
                else
                    BuyIapProduct();
            }
            else if (IsStarterPack())
            {
                UIEvent.OnShowPopup?.Invoke(PopupType.StarterPack);
            }
            else if (IsIapBundle())
            {
                BuyIapProduct();
            }
            else
            {
                purchaseRequested = true;
                view.SetPurchaseInteractable(false);
                if (!ShopManager.BuyProduct(product))
                {
                    purchaseRequested = false;
                    Refresh();
                }
            }
        }

        private void SubscribeEvents()
        {
            if (eventsSubscribed) return;
            eventsSubscribed = true;

            GameEvents.OnNoAdsChanged += Refresh;
            GameEvents.OnStorageSlotUnlocked += Refresh;
            ShopManager.OnPurchaseSuccess += HandlePurchaseSuccess;
            IAPManager.OnStoreReady += Refresh;
            IAPManager.OnPurchaseCompleted += HandleIapPurchaseCompleted;
            PopupNoAds.OnPurchaseStarted += HandleNoAdsPurchaseStarted;
            PopupNoAds.OnPurchaseSucceededAndClosed += HandleNoAdsPurchaseSucceededAndClosed;
            PopupNoAds.OnPopupClosed += HandleNoAdsPopupClosed;
            PopupStarterPack.OnPurchaseStarted += HandleStarterPackPurchaseStarted;
            PopupStarterPack.OnPurchaseSucceededAndClosed += HandleStarterPackPurchaseSucceededAndClosed;
            PopupStarterPack.OnPopupClosed += HandleStarterPackPopupClosed;
        }

        private void HandlePurchaseSuccess(string productId)
        {
            if (!IsMatchingProduct(productId)) return;

            if (ContainsReward(ShopRewardType.RemoveAds))
            {
                if (!IsRemoveAdsBundle())
                {
                    if (purchaseRequested) PlayPurchaseSuccessEffects();
                    else Refresh();
                    return;
                }

                if (!purchaseRequested) Refresh();
                return;
            }

            if (IsStarterPack() && purchaseRequested) return;

            if (purchaseRequested)
                PlayPurchaseSuccessEffects();
            else
                Refresh();
        }

        private void HandleNoAdsPurchaseStarted(string productId)
        {
            if (!IsMatchingProduct(productId)) return;
            purchaseRequested = true;
            view.SetPurchaseInteractable(false);
        }

        private void HandleNoAdsPurchaseSucceededAndClosed(string productId)
        {
            if (!purchaseRequested || !IsMatchingProduct(productId)) return;

            if (ShopManager.IsProductGranted(product))
                PlayPurchaseSuccessEffects();
            else
            {
                purchaseRequested = false;
                Refresh();
            }
        }

        private void HandleNoAdsPopupClosed(string productId)
        {
            if (!purchaseRequested || successAnimationPlaying || !IsMatchingProduct(productId))
                return;

            purchaseRequested = false;
            Refresh();
        }

        private void HandleIapPurchaseCompleted(string productId, bool success)
        {
            if (!purchaseRequested || IsRemoveAdsBundle() || !IsMatchingProduct(productId))
                return;

            if (success)
            {
                if (!successAnimationPlaying) PlayPurchaseSuccessEffects();
                return;
            }

            purchaseRequested = false;
            Refresh();
        }

        private void HandleStarterPackPurchaseStarted()
        {
            if (!IsStarterPack()) return;
            purchaseRequested = true;
            view.SetPurchaseInteractable(false);
        }

        private void HandleStarterPackPurchaseSucceededAndClosed()
        {
            if (!purchaseRequested || !IsStarterPack()) return;
            PlayPurchaseSuccessEffects();
        }

        private void HandleStarterPackPopupClosed()
        {
            if (!purchaseRequested || successAnimationPlaying || !IsStarterPack()) return;
            purchaseRequested = false;
            Refresh();
        }

        private void BuyIapProduct()
        {
            purchaseRequested = true;
            view.SetPurchaseInteractable(false);

            GameIAPManager manager = GameIAPManager.EnsureInstance();
            if (manager != null)
            {
                manager.BuyProduct(product.productId);
                return;
            }

            purchaseRequested = false;
            Refresh();
            Debug.LogError("[ShopItemUI] IAP manager is unavailable.", view);
        }

        private void PlayPurchaseSuccessEffects()
        {
            if (successAnimationPlaying || product == null) return;

            successAnimationPlaying = true;
            purchaseRequested = false;

            bool hideAfterAnimation = ShopManager.IsProductGranted(product);
            bool includeCoinFly = GetRewardQuantity(ShopRewardType.Coins) > 0;

            view.PlayPurchaseSuccessEffects(
                hideAfterAnimation,
                includeCoinFly,
                () => FinishPurchaseSuccessEffects(hideAfterAnimation));
        }

        private void FinishPurchaseSuccessEffects(bool hideAfterAnimation)
        {
            successAnimationPlaying = false;

            if (hideAfterAnimation)
                view.SetItemVisible(false);
            else
                Refresh();
        }

        private bool IsStarterPack() =>
            product != null && product.productId == GameIAPManager.PRODUCT_NEWBIE_BUNDLE;

        private bool IsRemoveAdsBundle() =>
            product != null && product.productId == GameIAPManager.GetRemoveAdsConfig().ProductId;

        private bool IsIapBundle() =>
            product != null && GameIAPManager.IsShopIapProduct(product.productId);

        private bool IsMatchingProduct(string productId) =>
            product != null && product.productId == productId;

        private int GetRewardQuantity(ShopRewardType rewardType)
        {
            if (product == null || product.rewards == null) return 0;

            int total = 0;
            foreach (ShopReward reward in product.rewards)
            {
                if (reward != null && reward.type == rewardType)
                    total += Mathf.Max(0, reward.quantity);
            }

            return total;
        }

        private bool ContainsReward(ShopRewardType rewardType)
        {
            if (product == null || product.rewards == null) return false;

            foreach (ShopReward reward in product.rewards)
            {
                if (reward != null && reward.type == rewardType)
                    return true;
            }

            return false;
        }
    }
}
