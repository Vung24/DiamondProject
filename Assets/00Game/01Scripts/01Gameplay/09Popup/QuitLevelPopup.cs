using UnityEngine;
using UnityEngine.UI;
using DongA.UI;


public class QuitLevelPopup : PopupBase
{
    public static QuitLevelPopup Instance { get; private set; }

    [Header("Quit Level UI")]
    [SerializeField] private Button playOnButton;
    [SerializeField] private Button quitLevelButton;
    [SerializeField] private GamePauseController pauseController;
    [SerializeField] private LevelFailedBannerPopup bannerPopup;

    private const string BannerPopupKey = "Canvas_LevelFailedBannerPopup";
    private const float ReturnHomeDelay = 3f;
    private LevelFailedBannerPopup pendingBannerPopup;

    protected override void Awake()
    {
        base.Awake();
        Instance = this;
        if (playOnButton != null) playOnButton.onClick.AddListener(OnCancelClicked);
        if (quitLevelButton != null) quitLevelButton.onClick.AddListener(OnQuitClicked);
    }

    protected override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        base.OnDestroy();
        if (playOnButton != null) playOnButton.onClick.RemoveListener(OnCancelClicked);
        if (quitLevelButton != null) quitLevelButton.onClick.RemoveListener(OnQuitClicked);
        OnClosed -= HandleClosedThenShowBanner;
        OnClosed -= HandleClosedThenReturnHome;
    }

    protected override void OnCloseClicked()
    {
        OnCancelClicked();
    }

    private void OnCancelClicked()
    {
        Hide();

        if (pauseController != null)
            pauseController.Resume();
        else
        {
            GamePrefs.IsGamePaused = false;
            Time.timeScale = 1f;
        }
    }

    private void OnQuitClicked()
    {
        HeartSystem.FailLevel("quit_level_popup", "quit_level");

        if (bannerPopup != null)
        {
            ShowBannerAfterClosed(bannerPopup);
            Hide();
            return;
        }

        if (PopupAddressableManager.Instance != null)
        {
            PopupAddressableManager.Instance.ShowPopup<LevelFailedBannerPopup>(
                BannerPopupKey,
                HandleBannerPopupLoaded,
                ReturnHomeAfterClosed);
            Hide();
            return;
        }

        ReturnHomeAfterClosed();
        Hide();
    }

    private void HandleBannerPopupLoaded(LevelFailedBannerPopup popup)
    {
        bannerPopup = popup;
        ShowBannerAfterClosed(popup);
    }


    public void SetPauseController(GamePauseController controller)
    {
        pauseController = controller;
    }

    private void ShowBannerAfterClosed(LevelFailedBannerPopup popup)
    {
        if (!IsShown)
        {
            popup.ShowThenReturnHome(ReturnHomeDelay);
            return;
        }

        pendingBannerPopup = popup;
        OnClosed -= HandleClosedThenShowBanner;
        OnClosed += HandleClosedThenShowBanner;
    }

    private void ReturnHomeAfterClosed()
    {
        if (!IsShown)
        {
            PerformReturnHome();
            return;
        }

        OnClosed -= HandleClosedThenReturnHome;
        OnClosed += HandleClosedThenReturnHome;
    }

    private void HandleClosedThenShowBanner()
    {
        OnClosed -= HandleClosedThenShowBanner;
        var popup = pendingBannerPopup;
        pendingBannerPopup = null;
        popup?.ShowThenReturnHome(ReturnHomeDelay);
    }

    private void HandleClosedThenReturnHome()
    {
        OnClosed -= HandleClosedThenReturnHome;
        PerformReturnHome();
    }

    private void PerformReturnHome()
    {
        if (pauseController != null)
            pauseController.PerformQuit();
        else
        {
            GamePrefs.IsGamePaused = false;
            Time.timeScale = 1f;
            GameManager.GetOrCreate().GoHome();
        }
    }
}
