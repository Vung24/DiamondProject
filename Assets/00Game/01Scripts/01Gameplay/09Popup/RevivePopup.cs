using DongA.UI;
using Inwave.Production.Ads;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RevivePopup : PopupBase
{
    [SerializeField] private Button coinButton;
    [SerializeField] private Button freeButton;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private int reviveSeconds = 60;
    [SerializeField] private int coinCost = 900;

    [Header("State Views")]
    [SerializeField] private GameObject normalStateView;
    [SerializeField] private GameObject warningStateView;

    [Header("Bundle offer")]
    [SerializeField] private PopupBundleOfferPresenter bundleOffer;

    [Header("Insufficient Coins Shop")]
    [SerializeField] private ShopPanel shopPanelPrefab;

    private bool isWarningStateActive;
    private ShopPanel openedShopPanel;

    protected override void Awake()
    {
        base.Awake();
        if (costText != null) costText.text = coinCost.ToString();
        if (coinButton != null) coinButton.onClick.AddListener(ReviveByCoin);
        if (freeButton != null) freeButton.onClick.AddListener(ReviveByAd);
        bundleOffer?.Initialize(this);
    }

    private void OnDisable()
    {
        bundleOffer?.StopAutoScroll();
    }

    protected override void OnDestroy()
    {
        if (coinButton != null) coinButton.onClick.RemoveListener(ReviveByCoin);
        if (freeButton != null) freeButton.onClick.RemoveListener(ReviveByAd);
        base.OnDestroy();
    }

    protected override void OnShown()
    {
        bundleOffer?.Refresh();
        GameBase.SoundManager.Instance?.PlayOutOfTimeSound();

        if (coinButton != null) coinButton.interactable = true;
        if (freeButton != null) freeButton.interactable = true;
        isWarningStateActive = false;
        if (normalStateView != null) normalStateView.SetActive(true);
        if (warningStateView != null) warningStateView.SetActive(false);
    }

    private void ReviveByCoin()
    {
        if (!CoinSystem.TrySpend(coinCost, "revive_popup", "revive"))
        {
            GameEvents.RaiseInsufficientCoins();
            OpenShop();
            return;
        }

        Revive(ParameterValue.coin);
    }

    private void OpenShop()
    {
        if (openedShopPanel != null) return;
        if (shopPanelPrefab == null)
        {
            Debug.LogError("[RevivePopup] Shop panel prefab is not assigned.", this);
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
        bundleOffer?.Refresh();
    }


    private void ReviveByAd()
    {
        if (freeButton != null) freeButton.interactable = false;

        AdsUtils.ShowReward(
            HandleRewardedAdCompleted,
            location: "revive_popup",
            reward: $"+{reviveSeconds}s");
    }

    private void HandleRewardedAdCompleted(bool success, string _, AdNetwork.AdInfo __)
    {
        if (success)
        {
            Revive(ParameterValue.ads);
            return;
        }

        if (freeButton != null) freeButton.interactable = true;
    }

    private void Revive(string manner)
    {
        GameEvents.RaiseRevive(reviveSeconds, manner);
        Hide();
    }


    protected override void OnCloseClicked()
    {
        if (ChallengeManager.IsChallengeSessionActive || HeartSystem.InChallengeLevel)
        {
            GameEvents.RaiseLevelFailed();
            HeartSystem.FailLevel("revive_popup", "daily_challenge_failed");
            ChallengeManager.Instance?.CancelActiveChallenge();
            TabManager.LastActiveTab = TabType.Challenge;
            Hide();
            GameManager.GetOrCreate()?.GoHome();
            return;
        }

        if (!isWarningStateActive)
        {
            isWarningStateActive = true;
            if (normalStateView != null) normalStateView.SetActive(false);
            if (warningStateView != null) warningStateView.SetActive(true);
        }
        else
        {
            GameEvents.RaiseFailed();
            Hide();
        }
    }
}
