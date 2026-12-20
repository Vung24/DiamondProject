using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using DongA.UI;





public class LevelFailedBannerPopup : PopupBase
{
    public static LevelFailedBannerPopup Instance { get; private set; }

    [Header("Banner Config")]
    [SerializeField] private float autoDismissDelay = 5.0f;
    [SerializeField] private Button fullScreenTouchButton;
    private const string RetryPopupKey = "Canvas_LevelFailedRetryPopup";
    private LevelFailedRetryPopup nextRetryPopup;
    private bool returnHomeAfterDismiss;
    private float? dismissDelayOverride;

    private Tween _dismissTween;

    protected override void Awake()
    {
        base.Awake();
        Instance = this;
        useDropAnimation = true;

        if (fullScreenTouchButton != null)
        {
            fullScreenTouchButton.onClick.AddListener(Dismiss);
        }
    }

    protected override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        base.OnDestroy();
        if (fullScreenTouchButton != null)
        {
            fullScreenTouchButton.onClick.RemoveListener(Dismiss);
        }
        KillDismissTween();
    }

    protected override void OnShown()
    {
        base.OnShown();
        KillDismissTween();

        float dismissDelay = dismissDelayOverride ?? autoDismissDelay;
        if (dismissDelay > 0f)
        {
            _dismissTween = DOVirtual.DelayedCall(dismissDelay, Dismiss, ignoreTimeScale: true);
        }
    }

    protected override void OnHidden()
    {
        base.OnHidden();
        KillDismissTween();

        if (returnHomeAfterDismiss)
        {
            returnHomeAfterDismiss = false;
            dismissDelayOverride = null;
            GameManager.GetOrCreate()?.GoHome();
            return;
        }

        dismissDelayOverride = null;
        if (nextRetryPopup != null)
        {
            nextRetryPopup.Show();
        }
        else if (PopupAddressableManager.Instance != null)
        {
            PopupAddressableManager.Instance.ShowPopup<LevelFailedRetryPopup>(RetryPopupKey, ShowRetryPopup);
        }
    }

    private static void ShowRetryPopup(LevelFailedRetryPopup popup)
    {
        popup.Show();
    }

    public void Dismiss()
    {
        if (!IsShown) return;
        KillDismissTween();
        Hide();
    }

    private void KillDismissTween()
    {
        if (_dismissTween != null && _dismissTween.IsActive())
        {
            _dismissTween.Kill();
            _dismissTween = null;
        }
    }

    public void SetNextPopup(LevelFailedRetryPopup retryPopup)
    {
        nextRetryPopup = retryPopup;
    }

    public void ShowThenReturnHome(float delay)
    {
        returnHomeAfterDismiss = true;
        dismissDelayOverride = Mathf.Max(0f, delay);
        Show();
    }
}
