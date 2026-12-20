using DongA.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;




public class LevelFailedRetryPopup : PopupBase
{
    public static LevelFailedRetryPopup Instance { get; private set; }

    [Header("Retry UI References")]
    [SerializeField] private TextMeshProUGUI levelTitleText;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button homeCloseButton;

    [Header("Events")]
    [SerializeField] private UnityEvent onRetry;
    [SerializeField] private UnityEvent onHome;

    [Header("Custom Options")]
    [SerializeField] private string customMessage = "You pressed the quit button!";

    protected override void Awake()
    {
        base.Awake();
        Instance = this;
        useDropAnimation = true;

        if (retryButton != null) retryButton.onClick.AddListener(HandleRetry);
        if (homeCloseButton != null) homeCloseButton.onClick.AddListener(HandleHome);
    }

    protected override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        base.OnDestroy();
        if (retryButton != null) retryButton.onClick.RemoveListener(HandleRetry);
        if (homeCloseButton != null) homeCloseButton.onClick.RemoveListener(HandleHome);
    }

    protected override void OnShown()
    {
        base.OnShown();

        if (levelTitleText != null)
        {
            levelTitleText.text = $"Level {GamePrefs.Level}";
        }

        if (messageText != null && !string.IsNullOrEmpty(customMessage))
        {
            messageText.text = customMessage;
        }

        if (homeCloseButton != null)
        {
            homeCloseButton.interactable = GameManager.Instance == null || GameManager.Instance.CanGoHome;
        }

        EnableButtonBreathe(retryButton);
        EnableButtonBreathe(homeCloseButton);
    }

    private void HandleRetry()
    {
        Hide();
        onRetry?.Invoke();
        GameManager.GetOrCreate().Replay();
    }

    private void HandleHome()
    {
        Hide();
        onHome?.Invoke();
        GameManager.GetOrCreate()?.GoHome();
    }

    private void EnableButtonBreathe(Button btn)
    {
        if (btn == null) return;
        var breathe = btn.GetComponent<UIBreathe>();
        if (breathe != null)
        {
            breathe.enabled = true;
        }
    }
}
