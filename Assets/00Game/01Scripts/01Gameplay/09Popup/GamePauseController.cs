using UnityEngine;
using UnityEngine.UI;
using DongA.UI;

public class GamePauseController : MonoBehaviour
{
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button homeButton;
    [SerializeField] private Sprite lockedHomeButtonSprite;
    [SerializeField] private GameObject replayHeartCostIcon;
    [SerializeField] private PausePopup pausePopup;
    [SerializeField] private QuitLevelPopup quitLevelPopup;

    private const string QuitLevelPopupKey = "Canvas_QuitLevel";
    private Sprite unlockedHomeButtonSprite;
    private QuitLevelPopup pendingQuitPopup;

    private void Awake()
    {
        if (replayHeartCostIcon != null) replayHeartCostIcon.SetActive(false);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (homeButton != null)
        {
            homeButton.onClick.AddListener(GoHome);
            if (homeButton.targetGraphic is Image homeButtonImage)
                unlockedHomeButtonSprite = homeButtonImage.sprite;
        }
    }

    private void OnDestroy()
    {
        if (resumeButton != null) resumeButton.onClick.RemoveListener(Resume);
        if (restartButton != null) restartButton.onClick.RemoveListener(Restart);
        if (homeButton != null) homeButton.onClick.RemoveListener(GoHome);
        if (pausePopup != null) pausePopup.OnClosed -= HandlePauseClosed;
        pendingQuitPopup = null;
        Time.timeScale = 1f;
    }

    public void Pause()
    {
        if (PopupBase.AnyOpen) return;

        if (pausePopup == null)
            pausePopup = GetComponentInChildren<PausePopup>(true);

        ApplyPauseState(true);
        var gameManager = GameManager.Instance;
        RefreshHomeButtonState(gameManager == null || gameManager.CanGoHome);
        if (replayHeartCostIcon != null)
            replayHeartCostIcon.SetActive(DoesReplayConsumeHeart());
        if (pausePopup != null) pausePopup.Show();
    }

    private void RefreshHomeButtonState(bool canGoHome)
    {
        if (homeButton == null) return;

        homeButton.interactable = canGoHome;
        if (homeButton.targetGraphic is Image homeButtonImage &&
            lockedHomeButtonSprite != null)
        {
            homeButtonImage.sprite = canGoHome
                ? unlockedHomeButtonSprite
                : lockedHomeButtonSprite;
        }
    }

    public void Resume()
    {
        if (pausePopup != null) pausePopup.Hide();
        ApplyPauseState(false);
    }

    public void Restart()
    {
        ApplyPauseState(false);
        var gameManager = GameManager.GetOrCreate();

        if (DoesReplayConsumeHeart())
            HeartSystem.FailLevel("pause_popup", "replay");

        gameManager.Replay();
    }

    private static bool DoesReplayConsumeHeart() => HeartSystem.InLevel;

    public void GoHome()
    {
        if (ChallengeManager.IsChallengeSessionActive || HeartSystem.InChallengeLevel)
        {
            ApplyPauseState(false);
            HeartSystem.FailLevel("pause_popup", "quit_daily_challenge");
            ChallengeManager.Instance?.CancelActiveChallenge();
            TabManager.LastActiveTab = TabType.Challenge;
            GameManager.GetOrCreate().GoHome();
            return;
        }

        if (!IsLoadedRuntimePopup(quitLevelPopup))
            quitLevelPopup = IsLoadedRuntimePopup(QuitLevelPopup.Instance)
                ? QuitLevelPopup.Instance
                : null;

        if (quitLevelPopup != null)
        {
            quitLevelPopup.SetPauseController(this);
            ShowQuitPopupAfterPauseClosed(quitLevelPopup);
        }
        else if (PopupAddressableManager.Instance != null)
        {
            PopupAddressableManager.Instance.ShowPopup<QuitLevelPopup>(QuitLevelPopupKey, HandleQuitPopupLoaded);
        }
        else
        {
            PerformQuit();
        }
    }

    private void HandleQuitPopupLoaded(QuitLevelPopup popup)
    {
        quitLevelPopup = popup;
        popup.SetPauseController(this);
        ShowQuitPopupAfterPauseClosed(popup);
    }

    private static bool IsLoadedRuntimePopup(QuitLevelPopup popup)
    {
        return popup != null
            && popup.gameObject.scene.IsValid()
            && popup.gameObject.scene.isLoaded;
    }

    public void ShowPausePopup()
    {
        if (pausePopup != null) pausePopup.Show();
    }

    public void SetPausePopup(PausePopup popup)
    {
        pausePopup = popup;
    }

    private void ShowQuitPopupAfterPauseClosed(QuitLevelPopup popup)
    {
        if (pausePopup != null && pausePopup.IsShown)
        {
            pendingQuitPopup = popup;
            pausePopup.OnClosed -= HandlePauseClosed;
            pausePopup.OnClosed += HandlePauseClosed;
            pausePopup.Hide();
        }
        else
        {
            popup.Show();
        }
    }

    private void HandlePauseClosed()
    {
        if (pausePopup != null) pausePopup.OnClosed -= HandlePauseClosed;

        var popup = pendingQuitPopup;
        pendingQuitPopup = null;
        popup?.Show();
    }

    public void PerformQuit()
    {
        ApplyPauseState(false);
        HeartSystem.FailLevel("pause_popup", "quit_to_home");
        GameManager.GetOrCreate().GoHome();
    }

    private void ApplyPauseState(bool paused)
    {
        GamePrefs.IsGamePaused = paused;
        Time.timeScale = paused ? 0f : 1f;
    }
}
