using DongA.Events;
using DongA.UI;
using GameIAP;
using Inwave.Production.Ads;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;




public class RefillLivesPopup : PopupBase
{
    private const string RewardedLivesCountKey = "RewardedLivesWatched";
    [Header("Option Containers")]
    [SerializeField] private GameObject watchAdOptionView;
    [SerializeField] private GameObject unlimitedOptionView;

    [Header("Buy 5 Lives (Option 1 - Left)")]
    [SerializeField] private Button buy5LivesButton;
    [SerializeField] private int buy5Cost = 500;

    [Header("Watch Ad (Optional)")]
    [SerializeField] private Button watchAdButton;
    [SerializeField] private int livesPerAd = 1;
    [SerializeField] private int maxRewardedAds = 3;
    [SerializeField] private TextMeshProUGUI rewardedAdsCountText;

    [Header("Buy Unlimited 6h (Option 2 - Right)")]
    [SerializeField] private Button buyUnlimitedButton;
    [SerializeField] private int unlimitedCost = 1000;
    [SerializeField] private int unlimitedHours = 6;

    [Header("IAP Bundle Offer (Bottom Panel)")]
    [SerializeField] private Button buyBundleButton;
    [SerializeField] private TextMeshProUGUI bundlePriceText;
    [SerializeField] private UnityEvent onBuyBundleClicked;

    [Header("Insufficient Coins Shop")]
    [SerializeField] private ShopPanel shopPanelPrefab;

    private bool isWaitingForRewardedAd;
    private string purchasingProductId;
    private ShopPanel openedShopPanel;

    protected override void Awake()
    {
        base.Awake();
        if (buy5LivesButton != null) buy5LivesButton.onClick.AddListener(Buy5Lives);
        if (watchAdButton != null) watchAdButton.onClick.AddListener(WatchAdForLife);
        if (buyUnlimitedButton != null) buyUnlimitedButton.onClick.AddListener(BuyUnlimitedLives);
        if (buyBundleButton != null) buyBundleButton.onClick.AddListener(BuyBundleOffer);
        IAPManager.OnStoreReady += RefreshIapPrices;
        IAPManager.OnPurchaseCompleted += HandleIapPurchaseCompleted;
    }

    protected override void OnDestroy()
    {
        OnClosed -= ShowRewardedAdAfterPopupClosed;
        base.OnDestroy();
        if (buy5LivesButton != null) buy5LivesButton.onClick.RemoveListener(Buy5Lives);
        if (watchAdButton != null) watchAdButton.onClick.RemoveListener(WatchAdForLife);
        if (buyUnlimitedButton != null) buyUnlimitedButton.onClick.RemoveListener(BuyUnlimitedLives);
        if (buyBundleButton != null) buyBundleButton.onClick.RemoveListener(BuyBundleOffer);
        IAPManager.OnStoreReady -= RefreshIapPrices;
        IAPManager.OnPurchaseCompleted -= HandleIapPurchaseCompleted;
    }

    protected override void OnShown()
    {
        base.OnShown();


        if (closeButton != null)
            closeButton.gameObject.SetActive(true);

        int watchedAds = PlayerPrefs.GetInt(RewardedLivesCountKey, 0);
        int rewardedAdsLimit = Mathf.Max(1, maxRewardedAds);
        bool canWatchFreeAd = watchedAds < rewardedAdsLimit;

        if (watchAdOptionView != null) watchAdOptionView.SetActive(canWatchFreeAd);
        if (unlimitedOptionView != null) unlimitedOptionView.SetActive(!canWatchFreeAd);
        if (rewardedAdsCountText != null)
            rewardedAdsCountText.text = $"{Mathf.Min(watchedAds, rewardedAdsLimit)}/{rewardedAdsLimit}";

        if (buy5LivesButton != null) buy5LivesButton.interactable = true;
        if (buyUnlimitedButton != null) buyUnlimitedButton.interactable = true;
        if (watchAdButton != null) watchAdButton.interactable = canWatchFreeAd;
        RefreshIapPrices();
    }

    private void Buy5Lives()
    {
        if (!CoinSystem.TrySpend(buy5Cost, "refill_lives_popup", "buy_5_lives"))
        {
            HandleInsufficientCoins();
            return;
        }

        HeartSystem.Add(5, "refill_lives_popup", "coin");
        OnShown();
    }

    private void WatchAdForLife()
    {
        if (isWaitingForRewardedAd) return;

        int watchedAds = PlayerPrefs.GetInt(RewardedLivesCountKey, 0);
        if (watchedAds >= Mathf.Max(1, maxRewardedAds))
        {
            OnShown();
            return;
        }

        if (watchAdButton != null) watchAdButton.interactable = false;
        isWaitingForRewardedAd = true;
        OnClosed -= ShowRewardedAdAfterPopupClosed;
        OnClosed += ShowRewardedAdAfterPopupClosed;
        Hide();
    }

    private void ShowRewardedAdAfterPopupClosed()
    {
        OnClosed -= ShowRewardedAdAfterPopupClosed;
        if (!isWaitingForRewardedAd) return;

        AdsUtils.ShowReward(
            HandleRewardedAdCompleted,
            location: "refill_lives_popup",
            reward: $"+{livesPerAd} life");
    }

    private void HandleRewardedAdCompleted(bool success, string location, AdNetwork.AdInfo _)
    {
        isWaitingForRewardedAd = false;
        if (!success)
        {
            Show();
            return;
        }

        int watchedAds = PlayerPrefs.GetInt(RewardedLivesCountKey, 0);
        int rewardedAdsLimit = Mathf.Max(1, maxRewardedAds);
        PlayerPrefs.SetInt(RewardedLivesCountKey, Mathf.Min(watchedAds + 1, rewardedAdsLimit));
        PlayerPrefs.Save();
        HeartSystem.Add(livesPerAd, location, "ads");
        Show();
    }

    private void BuyUnlimitedLives()
    {
        if (!CoinSystem.TrySpend(unlimitedCost, "refill_lives_popup", "buy_unlimited_lives"))
        {
            HandleInsufficientCoins();
            return;
        }

        HeartSystem.AddUnlimitedSeconds(
            unlimitedHours * 60 * 60,
            "refill_lives_popup",
            "coin");

        Debug.Log("[RefillLivesPopup] Bought unlimited lives for " + unlimitedHours + " hours.");
        OnShown();
    }

    private void HandleInsufficientCoins()
    {
        GameEvents.RaiseInsufficientCoins();

        if (SceneManager.GetActiveScene().name == SceneId.Home)
        {
            Hide();
            UIEvent.OnRequestSwitchTab?.Invoke(TabType.Shop);
            return;
        }

        if (openedShopPanel != null) return;
        if (shopPanelPrefab == null)
        {
            Debug.LogError("[RefillLivesPopup] Shop panel prefab is not assigned.", this);
            return;
        }

        openedShopPanel = ShopPanel.OpenOverlay(
            shopPanelPrefab,
            transform,
            panel != null ? panel.gameObject : null,
            HandleShopClosed);
    }

    private void HandleShopClosed()
    {
        openedShopPanel = null;
    }

    private void BuyBundleOffer()
    {
        if (!string.IsNullOrEmpty(purchasingProductId)) return;
        onBuyBundleClicked?.Invoke();
        StartIapPurchase(GameIAPManager.PRODUCT_UNLIMITED_RUSH);
    }

    private void StartIapPurchase(string productId)
    {
        if (!string.IsNullOrEmpty(purchasingProductId)) return;

        purchasingProductId = productId;
        RefreshIapButtons();

        GameIAPManager manager = GameIAPManager.EnsureInstance();
        if (manager != null)
        {
            manager.BuyProduct(productId);
            return;
        }

        purchasingProductId = null;
        RefreshIapButtons();
        Debug.LogError("[RefillLivesPopup] IAP manager is unavailable.", this);
    }

    private void HandleIapPurchaseCompleted(string productId, bool success)
    {
        if (purchasingProductId != productId) return;

        purchasingProductId = null;
        RefreshIapButtons();
        if (!success) return;

        Hide();
    }

    private void RefreshIapPrices()
    {
        GameIAPManager manager = GameIAPManager.Instance;
        if (bundlePriceText != null)
        {
            string price = manager?.TryGetLocalizedPriceString(
                GameIAPManager.PRODUCT_UNLIMITED_RUSH);
            bundlePriceText.text = string.IsNullOrWhiteSpace(price) ? "$1.99" : price;
        }

        RefreshIapButtons();
    }

    private void RefreshIapButtons()
    {
        bool canPurchase = string.IsNullOrEmpty(purchasingProductId);
        if (buyUnlimitedButton != null) buyUnlimitedButton.interactable = canPurchase;
        if (buyBundleButton != null) buyBundleButton.interactable = canPurchase;
    }
}
