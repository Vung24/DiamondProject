using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using DongA.Events;
using DongA.Shop;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DongA.UI
{
    public class ShopPanel : BasePanel
    {
        public override TabType Type => TabType.Shop;

        [Header("Shop Config")]
        [SerializeField] private ShopConfigSO shopConfig;
        [SerializeField] private ShopAssetConfigSO assetConfig;

        [Header("Container References")]
        [SerializeField] private Transform scrollContent;
        [SerializeField] private CoinUI coinDisplay;
        [SerializeField] private Button closeButton;

        [Header("Generated Bundle Section")]
        [SerializeField] private ShopItemUI bundleItemPrefab;
        [SerializeField] private RectTransform coinsSectionHeader;
        [SerializeField] private Transform coinGrid;
        [SerializeField] private Transform rewardedCoinItem;

        [Header("Static Shop Items")]
        [Tooltip("ShopItemUI được đặt sẵn trong ScrollContent; mỗi item cần Configured Product.")]
        [SerializeField] private ShopItemUI[] shopItems;

        [Header("Coin Shop Items")]
        [SerializeField] private ShopCoinUI[] coinItems;

        private readonly List<ShopItemUI> generatedBundleItems = new List<ShopItemUI>();
        private RectTransform generatedBundleHeader;
        private GameObject overlayReturnView;
        private Action overlayClosed;
        private bool isOverlay;
        private bool overlayCounted;

        private static int openOverlayCount;
        public static bool AnyOverlayOpen => openOverlayCount > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOverlayCount() => openOverlayCount = 0;

        private const string NoAdsBundlePopupKey = "Canvas_RemoveAdsBundle";
        private const string StarterPackPopupKey = "Canvas_StarterPack";

        private void OnEnable()
        {
            UIEvent.OnShowPopup += HandleShowPopup;
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(CloseOverlay);
                closeButton.onClick.AddListener(CloseOverlay);
                closeButton.gameObject.SetActive(
                    SceneManager.GetActiveScene().name == SceneId.Game);
            }
        }

        private void OnDisable()
        {
            UIEvent.OnShowPopup -= HandleShowPopup;
            if (closeButton != null)
                closeButton.onClick.RemoveListener(CloseOverlay);
        }

        private void OnDestroy()
        {
            ReleaseOverlayCount();
        }

        public static ShopPanel OpenOverlay(
            ShopPanel prefab,
            Transform parent,
            GameObject returnView,
            Action onClosed = null)
        {
            if (prefab == null || parent == null) return null;

            ShopPanel instance = Instantiate(prefab, parent, false);
            instance.name = prefab.name;
            instance.isOverlay = true;
            instance.overlayCounted = true;
            openOverlayCount++;
            instance.overlayReturnView = returnView;
            instance.overlayClosed = onClosed;

            if (instance.transform is RectTransform rect)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }

            instance.transform.SetAsLastSibling();
            if (returnView != null) returnView.SetActive(false);
            instance.OnInit();
            instance.OnShow();
            return instance;
        }

        public void CloseOverlay()
        {
            if (!isOverlay) return;

            isOverlay = false;
            ReleaseOverlayCount();
            OnHide();
            if (overlayReturnView != null) overlayReturnView.SetActive(true);

            Action callback = overlayClosed;
            overlayReturnView = null;
            overlayClosed = null;
            callback?.Invoke();
            Destroy(gameObject);
        }

        private void ReleaseOverlayCount()
        {
            if (!overlayCounted) return;
            overlayCounted = false;
            openOverlayCount = Mathf.Max(0, openOverlayCount - 1);
        }

        public override void OnInit()
        {
            base.OnInit();
            RenderShop();
        }

        public override void OnShow()
        {
            base.OnShow();
            RefreshAllItems();
        }

        public void RenderShop()
        {
            if (shopConfig == null || scrollContent == null) return;

            if (shopItems == null || shopItems.Length == 0)
                shopItems = scrollContent.GetComponentsInChildren<ShopItemUI>(true);

            if (shopItems == null || shopItems.Length == 0)
            {
                Debug.LogWarning("[ShopPanel] No static ShopItemUI found under ScrollContent.", this);
                return;
            }

            BuildBundleSection();

            foreach (var item in shopItems)
            {
                if (item == null) continue;

                var product = item.ConfiguredProduct;
                if (product == null)
                {
                    Debug.LogError($"[ShopPanel] Static shop item '{item.name}' has no Configured Product.", item);
                    item.gameObject.SetActive(false);
                    continue;
                }

                item.gameObject.SetActive(true);
                item.Bind(
                    product,
                    assetConfig,
                    coinDisplay != null ? coinDisplay.AnimationTarget : null,
                    coinDisplay != null ? coinDisplay.AnimationSprite : null);
            }

            BindCoinItems();
            ArrangeSections();
        }

        private void BindCoinItems()
        {
            if ((coinItems == null || coinItems.Length == 0) && coinGrid != null)
                coinItems = coinGrid.GetComponentsInChildren<ShopCoinUI>(true);

            if (coinItems == null) return;

            foreach (ShopCoinUI item in coinItems)
            {
                if (item == null) continue;

                ShopProductSO product = item.ConfiguredProduct;
                if (product == null)
                {
                    Debug.LogError(
                        $"[ShopPanel] Coin shop item '{item.name}' has no Configured Product.",
                        item);
                    item.gameObject.SetActive(false);
                    continue;
                }

                item.gameObject.SetActive(true);
                item.Bind(
                    product,
                    assetConfig,
                    coinDisplay != null ? coinDisplay.AnimationTarget : null,
                    coinDisplay != null ? coinDisplay.AnimationSprite : null);
            }
        }

        private void BuildBundleSection()
        {
            if (generatedBundleItems.Count > 0 || bundleItemPrefab == null) return;

            List<ShopProductSO> bundleProducts = shopConfig.products
                .Where(product => product != null && product.section == ShopProductSection.Bundle)
                .OrderBy(product => product.displayOrder)
                .ToList();

            if (bundleProducts.Count == 0) return;

            if (coinsSectionHeader != null)
            {
                generatedBundleHeader = Instantiate(coinsSectionHeader, scrollContent);
                generatedBundleHeader.name = "BundleHeader";
                TextMeshProUGUI title = generatedBundleHeader.GetComponentInChildren<TextMeshProUGUI>(true);
                if (title != null) title.text = "Bundle";
            }

            foreach (ShopProductSO product in bundleProducts)
            {
                ShopItemUI item = Instantiate(bundleItemPrefab, scrollContent);
                item.name = product.productId;
                item.Bind(
                    product,
                    assetConfig,
                    coinDisplay != null ? coinDisplay.AnimationTarget : null,
                    coinDisplay != null ? coinDisplay.AnimationSprite : null);
                generatedBundleItems.Add(item);
            }
        }

        private void ArrangeSections()
        {
            int siblingIndex = 0;
            IEnumerable<ShopItemUI> featuredItems = shopItems
                .Where(item =>
                    item != null &&
                    item.transform.parent == scrollContent &&
                    item.ConfiguredProduct != null &&
                    item.ConfiguredProduct.section == ShopProductSection.Featured)
                .OrderBy(item => item.ConfiguredProduct.displayOrder);

            foreach (ShopItemUI item in featuredItems)
                item.transform.SetSiblingIndex(siblingIndex++);

            if (rewardedCoinItem != null)
                rewardedCoinItem.SetSiblingIndex(siblingIndex++);

            if (generatedBundleHeader != null)
                generatedBundleHeader.SetSiblingIndex(siblingIndex++);

            foreach (ShopItemUI item in generatedBundleItems)
                item.transform.SetSiblingIndex(siblingIndex++);

            if (coinsSectionHeader != null)
                coinsSectionHeader.SetSiblingIndex(siblingIndex++);

            if (coinGrid != null)
                coinGrid.SetSiblingIndex(siblingIndex);
        }

        private void RefreshAllItems()
        {
            if (shopItems != null)
            {
                foreach (var item in shopItems)
                {
                    if (item != null) item.RefreshUI();
                }
            }

            foreach (var item in generatedBundleItems)
                if (item != null) item.RefreshUI();

            if (coinItems != null)
            {
                foreach (ShopCoinUI item in coinItems)
                    if (item != null) item.RefreshUI();
            }
        }

        private void HandleShowPopup(PopupType popupType)
        {
            if (popupType == PopupType.StarterPack)
            {
                ShowStarterPackPopup();
                return;
            }

            if (popupType == PopupType.NoAdsBundle)
            {
                if (PopupAddressableManager.Instance == null)
                {
                    Debug.LogError("[ShopPanel] PopupAddressableManager is not present in scene.", this);
                    return;
                }

                PopupAddressableManager.Instance.ShowPopup<PopupNoAds>(NoAdsBundlePopupKey, popup =>
                {
                    popup.ShowPopup(RemoveAdsOfferType.Bundle);
                });
            }
        }

        private void ShowStarterPackPopup()
        {
            if (PopupAddressableManager.Instance == null)
            {
                Debug.LogError("[ShopPanel] PopupAddressableManager is not present in scene.", this);
                return;
            }

            PopupAddressableManager.Instance.ShowPopup<PopupStarterPack>(StarterPackPopupKey, popup =>
            {
                popup.ShowPopup();
            });
        }
    }
}
