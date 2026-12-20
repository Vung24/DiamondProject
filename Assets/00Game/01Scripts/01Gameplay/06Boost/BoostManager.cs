using Inwave.Production.Ads;
using UnityEngine;
using UnityEngine.UI;



public class BoostManager : MonoBehaviour
{
    public static BoostManager Current { get; private set; }

    [Header("Buy Boost")]
    [SerializeField] private PopupBuyBoost buyBoostPopupPrefab;

    [Header("Vacuum")]
    [SerializeField] private Button vacuumButton;
    [SerializeField] private BoostVacuum vacuum;

    [Header("Freeze")]
    [SerializeField] private Button freezeButton;
    [SerializeField] private BoostFreeze freeze;

    [Header("Swap")]
    [SerializeField] private Button swapButton;
    [SerializeField] private BoostSwap swap;

    [Header("Wand")]
    [SerializeField] private Button wandButton;
    [SerializeField] private BoostWand wand;

    private PopupBuyBoost buyBoostPopup;
    private BuyBoostData pendingRewardedPurchase;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => Current = null;

    private void Awake()
    {
        Current = this;
        BindBuyRequests();

        if (wandButton != null && wand != null)
            wandButton.onClick.AddListener(wand.Activate);

        if (vacuumButton != null && vacuum != null)
            vacuumButton.onClick.AddListener(vacuum.Activate);

        if (swapButton != null && swap != null)
            swapButton.onClick.AddListener(swap.Activate);

        if (freezeButton != null && freeze != null)
        {
            freezeButton.onClick.AddListener(freeze.Activate);
            freeze.OnStarted += DisableFreezeButton;
            freeze.OnEnded += EnableFreezeButton;
        }
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        UnbindBuyRequests();
        UnbindBuyPopup();
        pendingRewardedPurchase = null;

        if (vacuumButton != null && vacuum != null)
            vacuumButton.onClick.RemoveListener(vacuum.Activate);

        if (swapButton != null && swap != null)
            swapButton.onClick.RemoveListener(swap.Activate);

        if (wandButton != null && wand != null)
            wandButton.onClick.RemoveListener(wand.Activate);

        if (freezeButton != null && freeze != null)
        {
            freezeButton.onClick.RemoveListener(freeze.Activate);
            freeze.OnStarted -= DisableFreezeButton;
            freeze.OnEnded -= EnableFreezeButton;
        }
    }

    private void DisableFreezeButton() { if (freezeButton != null) freezeButton.interactable = false; }
    private void EnableFreezeButton() { if (freezeButton != null) freezeButton.interactable = true; }

    private void BindBuyRequests()
    {
        BindBuyRequest(vacuum);
        BindBuyRequest(freeze);
        BindBuyRequest(swap);
        BindBuyRequest(wand);
    }
    private void UnbindBuyRequests()
    {
        UnbindBuyRequest(vacuum);
        UnbindBuyRequest(freeze);
        UnbindBuyRequest(swap);
        UnbindBuyRequest(wand);
    }

    private void BindBuyRequest(BoostBase boost)
    {
        if (boost == null) return;
        boost.BuyRequested -= ShowBuyBoostPopup;
        boost.BuyRequested += ShowBuyBoostPopup;
    }

    private void UnbindBuyRequest(BoostBase boost)
    {
        if (boost != null) boost.BuyRequested -= ShowBuyBoostPopup;
    }

    private void ShowBuyBoostPopup(BoostType type)
    {
        if (buyBoostPopup == null)
        {
            if (buyBoostPopupPrefab == null)
            {
                Debug.LogWarning("[BoostManager] Buy Boost popup prefab is not assigned.", this);
                return;
            }

            buyBoostPopup = Instantiate(buyBoostPopupPrefab);
            buyBoostPopup.CoinPurchaseRequested += BuyWithCoins;
            buyBoostPopup.RewardedPurchaseRequested += BuyWithRewardedAd;
        }

        buyBoostPopup.Show(type);
    }

    private void BuyWithCoins(BuyBoostData data)
    {
        if (data == null) return;
        if (!BoostInventory.Buy(data.Type, data.RewardQuantity, "buy_boost_popup", data.Type.ToString()))
        {
            GameEvents.RaiseInsufficientCoins();
            return;
        }

        RefreshBoosterStates();
        GameBase.SoundManager.Instance?.PlayBuySuccessSound();
        buyBoostPopup.Hide();
    }

    private void BuyWithRewardedAd(BuyBoostData data)
    {
        if (data == null) return;

        pendingRewardedPurchase = data;
        AdsUtils.ShowReward(
            HandleRewardedPurchaseCompleted,
            location: string.IsNullOrEmpty(data.RewardedAdPlacement) ? "buy_boost" : data.RewardedAdPlacement,
            reward: $"+{data.RewardQuantity} {data.Type}");
    }

    private void HandleRewardedPurchaseCompleted(bool success, string location, AdNetwork.AdInfo _)
    {
        var purchase = pendingRewardedPurchase;
        pendingRewardedPurchase = null;
        if (!success || this == null || purchase == null) return;

        BoostInventory.Grant(
            purchase.Type,
            purchase.RewardQuantity,
            location,
            "ads");
        RefreshBoosterStates();
        GameBase.SoundManager.Instance?.PlayBuySuccessSound();
        if (buyBoostPopup != null) buyBoostPopup.Hide();
    }

    private void UnbindBuyPopup()
    {
        if (buyBoostPopup == null) return;
        buyBoostPopup.CoinPurchaseRequested -= BuyWithCoins;
        buyBoostPopup.RewardedPurchaseRequested -= BuyWithRewardedAd;
    }

    public Button GetButton(BoostType type)
    {
        switch (type)
        {
            case BoostType.Vacuum: return vacuumButton;
            case BoostType.Freeze: return freezeButton;
            case BoostType.Swap: return swapButton;
            case BoostType.Wand: return wandButton;
            default: return null;
        }
    }



    public void RefreshBoosterStates()
    {
        vacuum?.RefreshVisualState();
        freeze?.RefreshVisualState();
        swap?.RefreshVisualState();
        wand?.RefreshVisualState();
    }

    [SerializeField] private int debugBoostCount = 9;

    [ContextMenu("DEBUG: Refill boosts")]
    private void DebugRefillBoosts()
    {
        GiveBoost(vacuum);
        GiveBoost(freeze);
        GiveBoost(swap);
        GiveBoost(wand);
    }

    private void GiveBoost(BoostBase boost)
    {
        if (boost == null) return;
        BoostInventory.SetCount(boost.Type, debugBoostCount);
        boost.RefreshVisualState();
    }
}
