using DongA.UI;
using Inwave.Production.Ads;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(TrayUnlockRowTutorial))]
public class TrayUnlockRow : MonoBehaviour
{
    [SerializeField] private LevelBoardBuilder builder;
    [SerializeField] private Button buyButton;
    [SerializeField] private TextMeshProUGUI priceText;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Mua AddTray sau tutorial")]
    [Tooltip("Root chứa đồng thời nút mua bằng coin và nút xem rewarded ads.")]
    [SerializeField] private GameObject rootBuy;
    [SerializeField] private Button rootCoinButton;
    [SerializeField] private TextMeshProUGUI rootCoinPriceText;
    [SerializeField] private Button rewardedButton;

    [SerializeField] private TrayUnlockRowTutorial tutorial;

    [Header("Insufficient Coins Shop")]
    [SerializeField] private ShopPanel shopPanelPrefab;

    private bool subscribedToBuilder;
    private bool isAdRequestPending;
    private ShopPanel openedShopPanel;

    public Button BuyButton => buyButton;

    private void Awake()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            Debug.LogError("TrayUnlockRow: prebuilt CanvasGroup is missing.", this);
            enabled = false;
            return;
        }
        if (tutorial == null) tutorial = GetComponent<TrayUnlockRowTutorial>();
        if (buyButton != null) buyButton.onClick.AddListener(TryUnlock);
        if (rootCoinButton != null && rootCoinButton != buyButton)
            rootCoinButton.onClick.AddListener(TryUnlock);
        if (rewardedButton != null) rewardedButton.onClick.AddListener(TryWatchAdForRow);
    }

    private void OnEnable()
    {
        SubscribeBuilder();
        HandleTrayChanged();
    }

    private void OnDisable()
    {
        UnsubscribeBuilder();
    }

    private void OnDestroy()
    {
        if (buyButton != null) buyButton.onClick.RemoveListener(TryUnlock);
        if (rootCoinButton != null && rootCoinButton != buyButton)
            rootCoinButton.onClick.RemoveListener(TryUnlock);
        if (rewardedButton != null) rewardedButton.onClick.RemoveListener(TryWatchAdForRow);
    }

    private void HandleTrayChanged()
    {
        var show = builder != null && builder.TrayContainer != null && builder.CanAddTrayRow;
        SetVisible(show);
        if (!show)
        {
            tutorial?.Hide();
            return;
        }

        transform.SetAsLastSibling();
        RefreshState();
    }

    private void SetVisible(bool visible)
    {
        if (canvasGroup == null) return;
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }

    private int ExtraRowsAdded() => builder != null ? Mathf.Max(0, builder.TrayRowCount - 1) : 0;
    private bool IsAdMode() => ExtraRowsAdded() >= TrayUnlockConfig.MaxCoinRows;

    private void UpdateRootBuyPosition()
    {
        if (rootBuy == null) return;
        var rt = rootBuy.transform as RectTransform;
        if (rt == null) return;

        int rowCount = builder != null ? builder.TrayRowCount : 1;
        rt.anchoredPosition = new Vector2(0f, rowCount >= 2 ? -15f : 15f);
    }

    private void RefreshState()
    {
        UpdateRootBuyPosition();

        var tutorialPending = TrayUnlockRowTutorial.IsPending;

        if (rootBuy != null)
        {
            if (buyButton != null) buyButton.gameObject.SetActive(tutorialPending);
            rootBuy.SetActive(!tutorialPending);
            if (rootCoinPriceText != null)
                rootCoinPriceText.text = TrayUnlockConfig.AddPrice.ToString();
        }

        if (tutorialPending)
        {
            if (priceText != null)
            {
                priceText.gameObject.SetActive(true);
                priceText.text = "0";
            }
            SetBuyButtonInteractable();
            tutorial?.Show();
            return;
        }


        if (rootBuy != null)
        {
            if (priceText != null)
            {
                priceText.gameObject.SetActive(true);
                priceText.text = TrayUnlockConfig.AddPrice.ToString();
            }
            SetBuyButtonInteractable();
            tutorial?.Hide();
            return;
        }


        if (IsAdMode())
        {
            if (priceText != null) priceText.gameObject.SetActive(false);
            SetBuyButtonInteractable();
            tutorial?.Hide();
            return;
        }

        if (priceText != null) priceText.gameObject.SetActive(true);
        if (priceText != null) priceText.text = TrayUnlockConfig.AddPrice.ToString();
        SetBuyButtonInteractable();
        tutorial?.Hide();
    }

    private void SetBuyButtonInteractable()
    {
        if (buyButton != null) buyButton.interactable = !isAdRequestPending;
        if (rootCoinButton != null) rootCoinButton.interactable = !isAdRequestPending;
        if (rewardedButton != null) rewardedButton.interactable = !isAdRequestPending;
    }

    public void TryUnlock()
    {
        if (builder == null || !builder.CanAddTrayRow) return;

        var free = TrayUnlockRowTutorial.IsPending;
        if (!free && rootBuy == null && IsAdMode())
        {
            TryWatchAdForRow();
            return;
        }

        var cost = free ? 0 : TrayUnlockConfig.AddPrice;
        if (!CoinSystem.TrySpend(cost, "tray_unlock", free ? "free_unlock" : "unlock_tray_row"))
        {
            GameEvents.RaiseInsufficientCoins();
            OpenShop();
            return;
        }

        if (free) TrayUnlockRowTutorial.MarkShown();
        if (!builder.AddTrayRow())
        {
            CoinSystem.Add(cost, "tray_unlock", "refund");
            if (free) TrayUnlockRowTutorial.ClearShown();
            return;
        }

        tutorial?.Hide();
    }

    private void OpenShop()
    {
        if (openedShopPanel != null) return;
        if (shopPanelPrefab == null)
        {
            Debug.LogError("[TrayUnlockRow] Shop panel prefab is not assigned.", this);
            return;
        }

        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas == null)
        {
            Debug.LogError("[TrayUnlockRow] Parent Canvas is missing.", this);
            return;
        }

        openedShopPanel = ShopPanel.OpenOverlay(
            shopPanelPrefab,
            parentCanvas.transform,
            null,
            HandleShopClosed);
    }

    private void HandleShopClosed()
    {
        openedShopPanel = null;
        HandleTrayChanged();
    }

    private void TryWatchAdForRow()
    {
        if (isAdRequestPending || builder == null || !builder.CanAddTrayRow) return;

        isAdRequestPending = true;
        SetBuyButtonInteractable();

        AdsUtils.ShowReward(
            HandleRewardedAdCompleted,
            location: "tray_unlock_row",
            reward: "extra_tray_row");
    }

    private void HandleRewardedAdCompleted(bool success, string _, AdNetwork.AdInfo __)
    {
        isAdRequestPending = false;

        if (!success || builder == null || !builder.CanAddTrayRow)
        {
            HandleTrayChanged();
            return;
        }

        if (builder.AddTrayRow()) tutorial?.Hide();
        else HandleTrayChanged();
    }

    [ContextMenu("TEST: Add Tray Row (no coin)")]
    public void TestAddRow()
    {
        if (builder != null) builder.AddTrayRow(true);
    }

    private void SubscribeBuilder()
    {
        if (builder == null || subscribedToBuilder) return;
        builder.OnTrayChanged += HandleTrayChanged;
        subscribedToBuilder = true;
    }

    private void UnsubscribeBuilder()
    {
        if (builder == null || !subscribedToBuilder) return;
        builder.OnTrayChanged -= HandleTrayChanged;
        subscribedToBuilder = false;
    }
}
