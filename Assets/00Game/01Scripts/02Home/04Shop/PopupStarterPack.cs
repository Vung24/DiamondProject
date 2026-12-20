using System;
using DongA.Events;
using DongA.Shop;
using GameIAP;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public class PopupStarterPack : PopupBase
    {
        public static PopupStarterPack Instance { get; private set; }

        public static event Action OnPurchaseStarted;
        public static event Action OnPurchaseSucceededAndClosed;
        public static event Action OnPopupClosed;

        [Header("Starter Pack")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button purchaseButton;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private TMP_Text timeLeftText;
        [SerializeField] private ShopProductSO product;
        [SerializeField, Min(0)] private int offerDurationSeconds = 4 * 24 * 60 * 60;
        [SerializeField, Min(0)] private int offerCooldownSeconds = 3 * 24 * 60 * 60;

        private const string OfferEndKey = "StarterPackOfferEndUtc";
        private const string OfferCooldownEndKey = "StarterPackOfferCooldownEndUtc";
        private const int DefaultOfferDurationSeconds = 4 * 24 * 60 * 60;
        private const int DefaultOfferCooldownSeconds = 3 * 24 * 60 * 60;
        private bool notifyPurchaseAfterClose;
        private bool purchaseInProgress;
        private float nextTimerRefreshTime;
        private long lastDisplayedRemaining = long.MinValue;
        private bool lastDisplayedOfferActive;

        private static bool offerWindowLoaded;
        private static long cachedOfferEndUtc;
        private static long cachedCooldownEndUtc;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOfferWindowCache()
        {
            offerWindowLoaded = false;
            cachedOfferEndUtc = 0;
            cachedCooldownEndUtc = 0;
        }

        public static PopupStarterPack FindSceneInstance()
        {
            return Instance != null && Instance.gameObject.scene.IsValid() ? Instance : null;
        }

        protected override void Awake()
        {
            base.Awake();
            Instance = this;
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (purchaseButton != null) purchaseButton.onClick.AddListener(Purchase);
            Refresh();
        }

        public static bool IsOfferAvailable()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return ResolveOfferWindow(
                now,
                DefaultOfferDurationSeconds,
                DefaultOfferCooldownSeconds,
                out _);
        }

        private void OnEnable()
        {
            IAPManager.OnStoreReady += Refresh;
            IAPManager.OnPurchaseCompleted += HandleIapPurchaseCompleted;
            nextTimerRefreshTime = 0f;
            Refresh();
        }

        private void OnDisable()
        {
            IAPManager.OnStoreReady -= Refresh;
            IAPManager.OnPurchaseCompleted -= HandleIapPurchaseCompleted;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (purchaseButton != null) purchaseButton.onClick.RemoveListener(Purchase);
        }

        private void Update()
        {
            if (Time.unscaledTime < nextTimerRefreshTime) return;

            nextTimerRefreshTime = Time.unscaledTime + 1f;
            RefreshOfferState();
        }

        public override void ShowPopup()
        {
            Refresh();
            base.ShowPopup();
        }

        public void Close()
        {
            UIEvent.OnClosePopupButtonClicked?.Invoke();
            HidePopup(true);
        }

        public void Purchase()
        {
            if (product == null || purchaseInProgress) return;

            AnalyticsNavigation.Button("starter_pack", "purchase");
            OnPurchaseStarted?.Invoke();
            purchaseInProgress = true;
            Refresh();

            GameIAPManager manager = GameIAPManager.EnsureInstance();
            if (manager != null && product.productId == GameIAPManager.PRODUCT_NEWBIE_BUNDLE)
            {
                manager.BuyProduct(product.productId);
                return;
            }

            purchaseInProgress = false;
            Refresh();
            Debug.LogError("[PopupStarterPack] Starter Pack IAP is not configured.", this);
        }

        private void HandleIapPurchaseCompleted(string productId, bool success)
        {
            if (!purchaseInProgress || product == null || product.productId != productId)
                return;

            purchaseInProgress = false;
            if (!success)
            {
                Refresh();
                return;
            }

            notifyPurchaseAfterClose = true;
            Refresh();
            HidePopup(true);
        }

        protected override void OnPopupHidden()
        {
            base.OnPopupHidden();
            if (notifyPurchaseAfterClose)
            {
                notifyPurchaseAfterClose = false;
                OnPurchaseSucceededAndClosed?.Invoke();
            }
            OnPopupClosed?.Invoke();
        }

        private void Refresh()
        {
            if (priceText != null && product != null)
            {
                string localizedPrice =
                    GameIAPManager.Instance?.TryGetLocalizedPriceString(product.productId);
                priceText.text = string.IsNullOrWhiteSpace(localizedPrice)
                    ? product.priceText
                    : localizedPrice;
            }

            RefreshOfferState();
        }

        private void RefreshOfferState()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            bool offerActive = ResolveOfferWindow(
                now,
                offerDurationSeconds,
                offerCooldownSeconds,
                out long remaining);

            bool available = product != null &&
                             !ShopManager.IsProductGranted(product) &&
                             offerActive;
            if (purchaseButton != null)
                purchaseButton.interactable = available && !purchaseInProgress;

            if (timeLeftText == null ||
                (remaining == lastDisplayedRemaining &&
                 offerActive == lastDisplayedOfferActive)) return;

            lastDisplayedRemaining = remaining;
            lastDisplayedOfferActive = offerActive;

            var span = TimeSpan.FromSeconds(remaining);
            string label = offerActive ? "Time left" : "Available in";
            timeLeftText.text =
                $"{label}: {(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
        }

        private static bool ResolveOfferWindow(
            long now,
            int durationSeconds,
            int cooldownSeconds,
            out long remaining)
        {
            LoadOfferWindowIfNeeded(now, durationSeconds);

            if (now < cachedOfferEndUtc)
            {
                remaining = cachedOfferEndUtc - now;
                return true;
            }

            if (cachedCooldownEndUtc <= 0)
            {
                cachedCooldownEndUtc = cachedOfferEndUtc + Mathf.Max(0, cooldownSeconds);
                PlayerPrefs.SetString(OfferCooldownEndKey, cachedCooldownEndUtc.ToString());
                PlayerPrefs.Save();
            }

            if (now < cachedCooldownEndUtc)
            {
                remaining = cachedCooldownEndUtc - now;
                return false;
            }

            StartNewOffer(now, durationSeconds);
            remaining = cachedOfferEndUtc - now;
            return true;
        }

        private static void LoadOfferWindowIfNeeded(long now, int durationSeconds)
        {
            if (offerWindowLoaded) return;

            offerWindowLoaded = true;
            bool hasOfferEnd = long.TryParse(
                PlayerPrefs.GetString(OfferEndKey, string.Empty),
                out cachedOfferEndUtc);
            long.TryParse(
                PlayerPrefs.GetString(OfferCooldownEndKey, string.Empty),
                out cachedCooldownEndUtc);

            if (!hasOfferEnd)
                StartNewOffer(now, durationSeconds);
        }

        private static void StartNewOffer(long now, int durationSeconds)
        {
            cachedOfferEndUtc = now + Mathf.Max(0, durationSeconds);
            cachedCooldownEndUtc = 0;
            PlayerPrefs.SetString(OfferEndKey, cachedOfferEndUtc.ToString());
            PlayerPrefs.DeleteKey(OfferCooldownEndKey);
            PlayerPrefs.Save();
        }
    }
}
