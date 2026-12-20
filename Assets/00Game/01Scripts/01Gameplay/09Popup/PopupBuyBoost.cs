using System;
using System.Collections;
using DG.Tweening;
using DongA.Events;
using DongA.Shop;
using DongA.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public sealed class PopupBundleOfferPresenter
{
    [Tooltip("Bundle card objects authored in the popup prefab.")]
    [SerializeField] private ShopItemUI[] cards;
    [Tooltip("Bundle pages in display order: Storage, Newbie, Remove Ads.")]
    [SerializeField] private ShopProductSO[] products;
    [SerializeField] private ShopAssetConfigSO shopAssetConfig;
    [Tooltip("Page dot buttons authored in the popup prefab, matching Cards order.")]
    [SerializeField] private Button[] pageDots;
    [SerializeField] private Sprite dotSprite;
    [SerializeField] private Sprite selectedDotSprite;

    private int currentPage;
    private bool initialized;
    private Coroutine autoScrollRoutine;
    private MonoBehaviour coroutineOwner;

    private Vector2[] originalPositions;
    private Vector3[] originalScales;
    private CanvasGroup[] cardCanvasGroups;
    private PageDotClickHandler[] pageDotHandlers;

    [Header("Page transition")]
    [SerializeField, Min(0f)] private float slideOffset = 800f;
    [SerializeField, Min(0.05f)] private float transitionDuration = 0.3f;
    [SerializeField, Range(0.8f, 1f)] private float transitionScale = 0.97f;
    [SerializeField, Min(0f)] private float swipeThreshold = 60f;

    public void Initialize(MonoBehaviour owner)
    {
        coroutineOwner = owner;
        if (initialized) return;
        initialized = true;

        if (coroutineOwner == null && cards != null)
        {
            foreach (var card in cards)
            {
                if (card != null)
                {
                    coroutineOwner = card.GetComponentInParent<MonoBehaviour>();
                    if (coroutineOwner != null) break;
                }
            }
        }

        if (cards != null)
        {
            originalPositions = new Vector2[cards.Length];
            originalScales = new Vector3[cards.Length];
            cardCanvasGroups = new CanvasGroup[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] != null)
                {
                    RectTransform rect = (RectTransform)cards[i].transform;
                    originalPositions[i] = rect.anchoredPosition;
                    originalScales[i] = rect.localScale;
                    cardCanvasGroups[i] = cards[i].GetComponent<CanvasGroup>();
                }
            }
        }

        int pageCount = Mathf.Min(cards != null ? cards.Length : 0, products != null ? products.Length : 0);
        for (int i = 0; i < pageCount; i++)
        {
            if (cards[i] != null && products[i] != null)
                cards[i].Bind(products[i], shopAssetConfig);
        }

        if (pageDots != null)
        {
            pageDotHandlers = new PageDotClickHandler[pageDots.Length];
            for (int i = 0; i < pageDots.Length; i++)
            {
                if (pageDots[i] == null) continue;
                var handler = new PageDotClickHandler(this, i);
                pageDotHandlers[i] = handler;
                pageDots[i].onClick.AddListener(handler.Invoke);
            }
        }

        Refresh();
    }

    public void Dispose()
    {
        StopAutoScroll();
        if (pageDots == null || pageDotHandlers == null) return;

        int count = Mathf.Min(pageDots.Length, pageDotHandlers.Length);
        for (int i = 0; i < count; i++)
        {
            if (pageDots[i] != null && pageDotHandlers[i] != null)
                pageDots[i].onClick.RemoveListener(pageDotHandlers[i].Invoke);
        }

        pageDotHandlers = null;
    }

    public void Refresh()
    {
        if (cards == null) return;
        for (int i = 0; i < cards.Length; i++)
            if (cards[i] != null) cards[i].RefreshUI();

        if (!IsPageAvailable(currentPage))
            currentPage = FindNextAvailablePage(0);
        
        ShowPageImmediate(currentPage);

        StartAutoScroll();
    }

    private void ShowPageImmediate(int page)
    {
        if (cards == null || cards.Length == 0) return;
        currentPage = Mathf.Clamp(page, 0, cards.Length - 1);
        if (!IsPageAvailable(currentPage))
            currentPage = FindNextAvailablePage(currentPage);

        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] == null) continue;
            
            RectTransform rect = (RectTransform)cards[i].transform;
            rect.DOKill();
            CanvasGroup canvasGroup = GetCanvasGroup(i);
            canvasGroup?.DOKill();
            
            bool isActive = i == currentPage && IsPageAvailable(i);
            cards[i].gameObject.SetActive(isActive);
            if (originalPositions != null && i < originalPositions.Length)
            {
                rect.anchoredPosition = originalPositions[i];
                rect.localScale = originalScales[i];
            }
            if (canvasGroup != null) canvasGroup.alpha = 1f;

            if (pageDots == null || i >= pageDots.Length || pageDots[i] == null) continue;
            pageDots[i].gameObject.SetActive(IsPageAvailable(i));
            bool selected = i == currentPage;
            if (pageDots[i].image != null)
                pageDots[i].image.sprite = selected ? selectedDotSprite : dotSprite;
        }
    }

    private void ShowPage(int page, int transitionDirection = 0)
    {
        if (cards == null || cards.Length == 0) return;
        
        int prevPage = currentPage;
        currentPage = Mathf.Clamp(page, 0, cards.Length - 1);
        if (!IsPageAvailable(currentPage))
            currentPage = FindNextAvailablePage(currentPage);

        if (prevPage == currentPage) return;

        bool isForward = transitionDirection != 0
            ? transitionDirection > 0
            : currentPage > prevPage;
        if (transitionDirection == 0)
        {
            if (prevPage == cards.Length - 1 && currentPage == 0) isForward = true;
            else if (prevPage == 0 && currentPage == cards.Length - 1) isForward = false;
        }

        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] == null) continue;
            
            RectTransform rect = (RectTransform)cards[i].transform;
            rect.DOKill();
            CanvasGroup canvasGroup = GetCanvasGroup(i);
            canvasGroup?.DOKill();

            if (i == currentPage)
            {
                cards[i].gameObject.SetActive(true);

                float startX = isForward ? slideOffset : -slideOffset;
                if (originalPositions != null && i < originalPositions.Length)
                {
                    rect.anchoredPosition = new Vector2(originalPositions[i].x + startX, originalPositions[i].y);
                    rect.localScale = originalScales[i] * transitionScale;
                    if (canvasGroup != null) canvasGroup.alpha = 0f;

                    Sequence enterSequence = DOTween.Sequence().SetUpdate(true);
                    enterSequence.Join(rect.DOAnchorPos(originalPositions[i], transitionDuration).SetEase(Ease.OutCubic));
                    enterSequence.Join(rect.DOScale(originalScales[i], transitionDuration).SetEase(Ease.OutCubic));
                    if (canvasGroup != null)
                        enterSequence.Join(canvasGroup.DOFade(1f, transitionDuration * 0.75f).SetEase(Ease.OutQuad));
                }
            }
            else if (i == prevPage)
            {
                float targetX = isForward ? -slideOffset : slideOffset;
                int index = i;
                if (originalPositions != null && i < originalPositions.Length)
                {
                    Sequence exitSequence = DOTween.Sequence().SetUpdate(true);
                    exitSequence.Join(
                        rect.DOAnchorPos(
                                new Vector2(originalPositions[i].x + targetX, originalPositions[i].y),
                                transitionDuration)
                            .SetEase(Ease.InCubic));
                    exitSequence.Join(
                        rect.DOScale(originalScales[i] * transitionScale, transitionDuration)
                            .SetEase(Ease.InCubic));
                    if (canvasGroup != null)
                        exitSequence.Join(canvasGroup.DOFade(0f, transitionDuration * 0.6f).SetEase(Ease.InQuad));

                    exitSequence.OnComplete(new CardExitHandler(this, index).Invoke);
                }
                else
                {
                    cards[i].gameObject.SetActive(false);
                }
            }
            else
            {
                cards[i].gameObject.SetActive(false);
            }

            if (pageDots == null || i >= pageDots.Length || pageDots[i] == null) continue;
            pageDots[i].gameObject.SetActive(IsPageAvailable(i));
            bool selected = i == currentPage;
            if (pageDots[i].image != null)
                pageDots[i].image.sprite = selected ? selectedDotSprite : dotSprite;
        }
    }

    private CanvasGroup GetCanvasGroup(int index)
    {
        return cardCanvasGroups != null && index >= 0 && index < cardCanvasGroups.Length
            ? cardCanvasGroups[index]
            : null;
    }

    private bool IsPageAvailable(int page)
    {
        return page >= 0 &&
               products != null &&
               page < products.Length &&
               products[page] != null &&
               !ShopManager.IsProductGranted(products[page]);
    }

    private int FindNextAvailablePage(int start)
    {
        for (int offset = 0; offset < cards.Length; offset++)
        {
            int page = (Mathf.Max(0, start) + offset) % cards.Length;
            if (IsPageAvailable(page)) return page;
        }

        return 0;
    }

    public void StartAutoScroll()
    {
        if (coroutineOwner == null || !coroutineOwner.gameObject.activeInHierarchy) return;
        StopAutoScroll();
        autoScrollRoutine = coroutineOwner.StartCoroutine(AutoScrollRoutine());
    }

    public void StopAutoScroll()
    {
        if (autoScrollRoutine != null && coroutineOwner != null)
        {
            coroutineOwner.StopCoroutine(autoScrollRoutine);
            autoScrollRoutine = null;
        }
    }

    private void ResetAutoScrollTimer()
    {
        if (autoScrollRoutine != null)
        {
            StartAutoScroll();
        }
    }

    public void BeginDrag()
    {
        StopAutoScroll();
    }

    public void EndDrag(float horizontalDragDistance)
    {
        if (Mathf.Abs(horizontalDragDistance) >= swipeThreshold)
        {
            int direction = horizontalDragDistance < 0f ? 1 : -1;
            int targetPage = FindAvailablePage(currentPage, direction);
            if (targetPage != currentPage)
                ShowPage(targetPage, direction);
        }

        StartAutoScroll();
    }

    private int FindAvailablePage(int start, int direction)
    {
        if (cards == null || cards.Length == 0) return start;

        for (int offset = 1; offset < cards.Length; offset++)
        {
            int page = (start + direction * offset) % cards.Length;
            if (page < 0) page += cards.Length;
            if (IsPageAvailable(page)) return page;
        }

        return start;
    }

    private IEnumerator AutoScrollRoutine()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(3f);

            if (cards == null || cards.Length <= 1) continue;

            int pageCount = cards.Length;
            int nextPage = (currentPage + 1) % pageCount;

            int checkedCount = 0;
            while (!IsPageAvailable(nextPage) && checkedCount < pageCount)
            {
                nextPage = (nextPage + 1) % pageCount;
                checkedCount++;
            }

            if (IsPageAvailable(nextPage))
            {
                ShowPage(nextPage, 1);
            }
        }
    }

    private void CompleteCardExit(int index)
    {
        RectTransform completedRect = (RectTransform)cards[index].transform;
        completedRect.anchoredPosition = originalPositions[index];
        completedRect.localScale = originalScales[index];
        CanvasGroup completedGroup = GetCanvasGroup(index);
        if (completedGroup != null) completedGroup.alpha = 1f;
        cards[index].gameObject.SetActive(false);
    }

    private sealed class PageDotClickHandler
    {
        private readonly PopupBundleOfferPresenter presenter;
        private readonly int pageIndex;

        public PageDotClickHandler(PopupBundleOfferPresenter presenter, int pageIndex)
        {
            this.presenter = presenter;
            this.pageIndex = pageIndex;
        }

        public void Invoke()
        {
            presenter.ShowPage(pageIndex);
            presenter.ResetAutoScrollTimer();
        }
    }

    private sealed class CardExitHandler
    {
        private readonly PopupBundleOfferPresenter presenter;
        private readonly int cardIndex;

        public CardExitHandler(PopupBundleOfferPresenter presenter, int cardIndex)
        {
            this.presenter = presenter;
            this.cardIndex = cardIndex;
        }

        public void Invoke()
        {
            presenter.CompleteCardExit(cardIndex);
        }
    }
}

public class PopupBuyBoost : PopupBase, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const string NoAdsBundlePopupKey = "Canvas_RemoveAdsBundle";
    private const string StarterPackPopupKey = "Canvas_StarterPack";

    [Header("Data")]
    [SerializeField] private BuyBoostDataSO dataSource;

    [Header("Content")]
    [SerializeField] private Image titleImage;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private Image boostIcon;
    [SerializeField] private TextMeshProUGUI coinPriceText;
    [SerializeField] private TextMeshProUGUI rewardedLabelText;

    [Header("Actions")]
    [SerializeField] private Button coinButton;
    [SerializeField] private Button rewardedButton;

    [Header("Bundle offer")]
    [SerializeField] private PopupBundleOfferPresenter bundleOffer;

    [Header("Insufficient Coins Shop")]
    [SerializeField] private ShopPanel shopPanelPrefab;

    private ShopPanel openedShopPanel;

    public BuyBoostData CurrentData { get; private set; }
    public int CurrentCoinPrice => CurrentData != null
        ? RemoteConfigBoost.GetPrice(CurrentData.Type)
        : 300;
    public event Action<BuyBoostData> CoinPurchaseRequested;
    public event Action<BuyBoostData> RewardedPurchaseRequested;

    protected override void Awake()
    {
        base.Awake();
        if (coinButton != null) coinButton.onClick.AddListener(RequestCoinPurchase);
        if (rewardedButton != null) rewardedButton.onClick.AddListener(RequestRewardedPurchase);
        bundleOffer?.Initialize(this);
    }

    private void OnEnable()
    {
        GameEvents.OnRemoteConfigLoaded += RefreshPrice;
        UIEvent.OnShowPopup += HandleShowPopup;
        RefreshPrice();
    }

    private void OnDisable()
    {
        GameEvents.OnRemoteConfigLoaded -= RefreshPrice;
        UIEvent.OnShowPopup -= HandleShowPopup;
        bundleOffer?.StopAutoScroll();
    }

    protected override void OnDestroy()
    {
        if (coinButton != null) coinButton.onClick.RemoveListener(RequestCoinPurchase);
        if (rewardedButton != null) rewardedButton.onClick.RemoveListener(RequestRewardedPurchase);
        bundleOffer?.Dispose();
        base.OnDestroy();
    }

    protected override void OnShown()
    {
        bundleOffer?.Refresh();
    }

    public bool Show(BoostType type)
    {
        if (dataSource == null || !dataSource.TryGetBoostData(type, out BuyBoostData data))
        {
            Debug.LogWarning($"[PopupBuyBoost] Missing data for {type}.", this);
            return false;
        }

        Show(data);
        return true;
    }

    public void Show(BuyBoostData data)
    {
        if (data == null) return;
        CurrentData = data;
        ApplyData(data);
        base.Show();
    }

    private void ApplyData(BuyBoostData data)
    {
        if (titleImage != null)
        {
            titleImage.sprite = data.TitleSprite;
            titleImage.enabled = data.TitleSprite != null;
            if (data.TitleSprite != null)
            {
                titleImage.SetNativeSize();
            }
        }
        if (descriptionText != null) descriptionText.text = data.Description;
        RefreshPrice();
        if (rewardedLabelText != null) rewardedLabelText.text = data.RewardedAdLabel;
        if (boostIcon != null)
        {
            boostIcon.sprite = data.Icon;
            boostIcon.enabled = data.Icon != null;
        }
    }

    private void RefreshPrice()
    {
        if (coinPriceText != null && CurrentData != null)
            coinPriceText.text = RemoteConfigBoost.GetPrice(CurrentData.Type).ToString();
    }

    private void RequestCoinPurchase()
    {
        if (CurrentData == null) return;

        if (!BoostInventory.CanBuy(CurrentData.Type, CurrentData.RewardQuantity))
        {
            GameEvents.RaiseInsufficientCoins();
            OpenShop();
            return;
        }

        CoinPurchaseRequested?.Invoke(CurrentData);
    }

    private void OpenShop()
    {
        if (SceneManager.GetActiveScene().name == SceneId.Home)
        {
            Hide();
            UIEvent.OnRequestSwitchTab?.Invoke(TabType.Shop);
            return;
        }

        if (openedShopPanel != null) return;
        if (shopPanelPrefab == null)
        {
            Debug.LogError("[PopupBuyBoost] Shop panel prefab is not assigned.", this);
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

    private void RequestRewardedPurchase()
    {
        if (CurrentData != null) RewardedPurchaseRequested?.Invoke(CurrentData);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        bundleOffer?.BeginDrag();
    }

    public void OnDrag(PointerEventData eventData)
    {
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (eventData == null) return;
        bundleOffer?.EndDrag(eventData.position.x - eventData.pressPosition.x);
    }

    private void HandleShowPopup(PopupType popupType)
    {
        if (PopupAddressableManager.Instance == null) return;

        if (popupType == PopupType.NoAdsBundle)
        {
            PopupAddressableManager.Instance.ShowPopup<PopupNoAds>(NoAdsBundlePopupKey, ShowNoAdsBundle);
        }
        else if (popupType == PopupType.StarterPack)
        {
            PopupAddressableManager.Instance.ShowPopup<PopupStarterPack>(StarterPackPopupKey, ShowStarterPack);
        }
    }

    private static void ShowNoAdsBundle(PopupNoAds popup)
    {
        popup.ShowPopup(RemoveAdsOfferType.Bundle);
    }

    private static void ShowStarterPack(PopupStarterPack popup)
    {
        popup.ShowPopup();
    }

}
