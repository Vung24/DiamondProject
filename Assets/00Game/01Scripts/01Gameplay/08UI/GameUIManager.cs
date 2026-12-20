using DongA.UI;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

public class GameUIManager : MonoBehaviour
{
    public static GameUIManager Current { get; private set; }

    [Header("Time")]
    [SerializeField] private TimeManager timeManager;

    [Header("Pause")]
    [SerializeField] private Button pauseButton;

    [Header("Remove Ads")]
    [SerializeField] private Button removeAdsButton;
    [SerializeField] private LevelBoardBuilder levelBoardBuilder;

    private const string NoAdsPopupKey = "Canvas_RemoveAdsBundle";
    private const string BoosterTutorialKey = "Assets/00Game/02Prefabs/Game/Tutorial/Canvas_BoosterTutorial.prefab";

    private AsyncOperationHandle<GameObject> boosterTutorialHandle;
    private bool boosterTutorialLoading;
    private bool releaseBoosterTutorialWhenLoaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => Current = null;

    private void Awake() => Current = this;

    private void Start()
    {
        LoadBoosterTutorial();
    }

    private void OnEnable()
    {
        if (pauseButton != null) pauseButton.onClick.AddListener(OnPauseClicked);
        if (removeAdsButton != null) removeAdsButton.onClick.AddListener(OnRemoveAdsClicked);

        GameEvents.OnNoAdsChanged += RefreshRemoveAdsButton;
        PopupNoAds.OnBundlePurchaseSucceededAndClosed += AddPurchasedStorageTray;
        RefreshRemoveAdsButton();
        AdsUtils.ShowBanner();
    }

    private void OnDisable()
    {
        if (pauseButton != null) pauseButton.onClick.RemoveListener(OnPauseClicked);
        if (removeAdsButton != null) removeAdsButton.onClick.RemoveListener(OnRemoveAdsClicked);

        GameEvents.OnNoAdsChanged -= RefreshRemoveAdsButton;
        PopupNoAds.OnBundlePurchaseSucceededAndClosed -= AddPurchasedStorageTray;
        AdsUtils.HideBanner();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        if (!boosterTutorialHandle.IsValid()) return;

        if (!boosterTutorialHandle.IsDone)
        {
            releaseBoosterTutorialWhenLoaded = true;
            return;
        }

        ReleaseBoosterTutorial(boosterTutorialHandle);
    }

    private void LoadBoosterTutorial()
    {
        if (boosterTutorialLoading || boosterTutorialHandle.IsValid()) return;

        boosterTutorialLoading = true;
        boosterTutorialHandle = Addressables.InstantiateAsync(BoosterTutorialKey);
        boosterTutorialHandle.Completed += HandleBoosterTutorialLoaded;
    }

    private void HandleBoosterTutorialLoaded(AsyncOperationHandle<GameObject> handle)
    {
        boosterTutorialLoading = false;

        if (releaseBoosterTutorialWhenLoaded)
        {
            ReleaseBoosterTutorial(handle);
            return;
        }

        if (handle.Status != AsyncOperationStatus.Succeeded)
        {
            Debug.LogError($"[GameUIManager] Failed to load '{BoosterTutorialKey}': {handle.OperationException}", this);
            return;
        }

        var tutorialCanvas = handle.Result.GetComponent<Canvas>();
        if (tutorialCanvas != null && tutorialCanvas.worldCamera == null)
            tutorialCanvas.worldCamera = Camera.main;
    }

    private static void ReleaseBoosterTutorial(AsyncOperationHandle<GameObject> handle)
    {
        if (handle.Status == AsyncOperationStatus.Succeeded)
            Addressables.ReleaseInstance(handle);
        else
            Addressables.Release(handle);
    }

    private void OnPauseClicked() => GameEvents.RaisePause();

    private void OnRemoveAdsClicked()
    {
        if (GamePrefs.IsNoAds)
        {
            RefreshRemoveAdsButton();
            return;
        }

        if (PopupAddressableManager.Instance == null)
        {
            Debug.LogError("[GameUIManager] PopupAddressableManager is not present in scene.", this);
            return;
        }

        PopupAddressableManager.Instance.ShowPopup<PopupNoAds>(NoAdsPopupKey, ShowRemoveAdsPopup);
    }

    private static void ShowRemoveAdsPopup(PopupNoAds popup)
    {
        popup.ShowPopup(RemoveAdsOfferType.RemoveAdsOnly);
    }

    private void RefreshRemoveAdsButton()
    {
        if (removeAdsButton != null)
            removeAdsButton.gameObject.SetActive(!GamePrefs.IsNoAds);
    }

    private void AddPurchasedStorageTray()
    {
        if (levelBoardBuilder == null)
        {
            Debug.LogError("[GameUIManager] Cannot add purchased tray: LevelBoardBuilder reference is not assigned.", this);
            return;
        }

        if (!levelBoardBuilder.AddTrayRow(ignoreUnlock: true))
            Debug.LogWarning("[GameUIManager] Remove Ads purchase succeeded but the tray row could not be added.", this);
    }



    public float RemainingTime => timeManager != null ? timeManager.RemainingTime : 0f;
    public bool IsCountingDown => timeManager != null && timeManager.IsCountingDown;

    public void StartCountdown() { if (timeManager != null) timeManager.StartCountdown(); }
    public void StopCountdown() { if (timeManager != null) timeManager.StopCountdown(); }
    public void SetFreezeState(bool frozen) { if (timeManager != null) timeManager.SetFreezeState(frozen); }
    public void SetFreezeCountdown(float seconds) { if (timeManager != null) timeManager.SetFreezeCountdown(seconds); }
    public void SetDuration(float seconds, bool start = true) { if (timeManager != null) timeManager.SetDuration(seconds, start); }
    public void SetLevelDifficulty(LevelDifficulty difficulty) { if (timeManager != null) timeManager.SetLevelDifficulty(difficulty); }
    public void AddTime(float seconds) { if (timeManager != null) timeManager.AddTime(seconds); }
}
