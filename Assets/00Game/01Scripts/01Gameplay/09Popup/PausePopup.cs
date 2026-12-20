using DG.Tweening;
using DongA.UI;
using GameBase;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class PausePopup : PopupBase
{
    private const string InactiveChildName = "unactive";
    private const float SettingsStartScale = 0.8f;
    private const float AnimationStartDelay = 0.5f;
    private const float SettingsScaleDuration = 0.35f;
    private const float ActionButtonExtraDelay = 0.1f;

    [Header("Settings Toggles")]
    [SerializeField] private Button _soundButton;
    [SerializeField] private Image _soundIcon;
    [SerializeField] private Sprite _soundOnSprite;
    [SerializeField] private Sprite _soundOffSprite;

    [Space(10)]
    [SerializeField] private Button _musicButton;
    [SerializeField] private Image _musicIcon;
    [SerializeField] private Sprite _musicOnSprite;
    [SerializeField] private Sprite _musicOffSprite;

    [Space(10)]
    [SerializeField] private Button _vibrationButton;
    [SerializeField] private Image _vibrationIcon;
    [SerializeField] private Sprite _vibrationOnSprite;
    [SerializeField] private Sprite _vibrationOffSprite;

    [Header("Action Buttons")]
    [SerializeField] private Button _quitButton;
    [SerializeField] private Button _replayButton;

    private GameObject _soundInactive;
    private GameObject _musicInactive;
    private GameObject _vibrationInactive;

    private Button[] _settingsButtons;
    private Button[] _actionButtons;
    private Button[] _allButtons;

    protected override void Awake()
    {
        base.Awake();

        _settingsButtons = new[] { _soundButton, _musicButton, _vibrationButton };
        _actionButtons = new[] { _quitButton, _replayButton };
        _allButtons = new[]
        {
            _soundButton,
            _musicButton,
            _vibrationButton,
            _quitButton,
            _replayButton
        };

        _soundInactive = RegisterToggle(_soundButton, OnSoundToggleClicked);
        _musicInactive = RegisterToggle(_musicButton, OnMusicToggleClicked);
        _vibrationInactive = RegisterToggle(_vibrationButton, OnVibrationToggleClicked);
    }

    private void OnEnable()
    {
        RefreshUI();
    }

    protected override void OnShown()
    {
        base.OnShown();

        PrepareButtons(_settingsButtons, Vector3.one * SettingsStartScale);
        PrepareButtons(_actionButtons, Vector3.zero);

        foreach (var button in _settingsButtons)
            AnimateSettingsButton(button);

        var actionDelay = AnimationStartDelay + SettingsScaleDuration + ActionButtonExtraDelay;
        foreach (var button in _actionButtons)
            AnimateActionButton(button, actionDelay);
    }

    protected override void OnHidden()
    {
        base.OnHidden();
        KillButtonTweens();
    }

    protected override void OnDestroy()
    {
        UnregisterToggle(_soundButton, OnSoundToggleClicked);
        UnregisterToggle(_musicButton, OnMusicToggleClicked);
        UnregisterToggle(_vibrationButton, OnVibrationToggleClicked);
        KillButtonTweens();
        base.OnDestroy();
    }

    public void RefreshUI()
    {
        RefreshToggle(
            _soundIcon,
            _soundOnSprite,
            _soundOffSprite,
            _soundInactive,
            GamePrefs.SoundEnable);

        RefreshToggle(
            _musicIcon,
            _musicOnSprite,
            _musicOffSprite,
            _musicInactive,
            GamePrefs.MusicEnable);

        RefreshToggle(
            _vibrationIcon,
            _vibrationOnSprite,
            _vibrationOffSprite,
            _vibrationInactive,
            GamePrefs.HapticEnable);
    }

    private GameObject RegisterToggle(Button button, UnityAction callback)
    {
        if (button == null) return null;

        button.onClick.AddListener(callback);
        return FindDirectChild(button.transform, InactiveChildName);
    }

    private static void UnregisterToggle(Button button, UnityAction callback)
    {
        if (button != null)
            button.onClick.RemoveListener(callback);
    }

    private static GameObject FindDirectChild(Transform parent, string childName)
    {
        for (var index = 0; index < parent.childCount; index++)
        {
            var child = parent.GetChild(index);
            if (child.name == childName)
                return child.gameObject;
        }

        return null;
    }

    private static void PrepareButtons(Button[] buttons, Vector3 initialScale)
    {
        foreach (var button in buttons)
        {
            if (button == null) continue;

            button.transform.localScale = initialScale;
            button.transform.localRotation = Quaternion.identity;
        }
    }

    private void AnimateSettingsButton(Button button)
    {
        if (button == null) return;

        button.transform
            .DOScale(Vector3.one, SettingsScaleDuration)
            .SetEase(Ease.OutBack)
            .SetDelay(AnimationStartDelay)
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }

    private void AnimateActionButton(Button button, float delay)
    {
        if (button == null) return;

        DOTween.Sequence()
            .SetDelay(delay)
            .Append(button.transform.DOScale(new Vector3(0.6f, 1.4f, 1f), 0.25f).SetEase(Ease.OutSine))
            .Append(button.transform.DOScale(new Vector3(1.1f, 0.9f, 1f), 0.15f).SetEase(Ease.InOutSine))
            .Append(button.transform.DOScale(new Vector3(0.9f, 1.1f, 1f), 0.12f).SetEase(Ease.InOutSine))
            .Append(button.transform.DOScale(Vector3.one, 0.1f).SetEase(Ease.OutSine))
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);

        DOTween.Sequence()
            .SetDelay(delay)
            .Append(button.transform.DOPunchRotation(new Vector3(0f, 0f, 6f), 1f, 4, 0.4f))
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }

    private void KillButtonTweens()
    {
        if (_allButtons == null) return;

        foreach (var button in _allButtons)
        {
            if (button != null)
                button.transform.DOKill();
        }
    }

    private static void RefreshToggle(
        Image icon,
        Sprite enabledSprite,
        Sprite disabledSprite,
        GameObject inactiveOverlay,
        bool isEnabled)
    {
        SetIcon(icon, enabledSprite, disabledSprite, isEnabled);
        SetInactiveOverlayImmediate(inactiveOverlay, isEnabled);
    }

    private static void SetIcon(
        Image icon,
        Sprite enabledSprite,
        Sprite disabledSprite,
        bool isEnabled)
    {
        if (icon != null && enabledSprite != null && disabledSprite != null)
            icon.sprite = isEnabled ? enabledSprite : disabledSprite;
    }

    private static void SetInactiveOverlayImmediate(GameObject inactiveOverlay, bool isEnabled)
    {
        if (inactiveOverlay == null) return;

        inactiveOverlay.SetActive(!isEnabled);
        var image = inactiveOverlay.GetComponent<Image>();
        if (image == null) return;

        image.DOKill();
        ConfigureInactiveImage(image);
        image.fillOrigin = (int)Image.OriginVertical.Top;
        image.fillAmount = isEnabled ? 0f : 1f;
    }

    private void AnimateToggle(GameObject inactiveOverlay, bool isEnabled)
    {
        if (inactiveOverlay == null) return;

        var image = inactiveOverlay.GetComponent<Image>();
        if (image == null)
        {
            inactiveOverlay.SetActive(!isEnabled);
            return;
        }

        image.DOKill();
        ConfigureInactiveImage(image);

        if (!isEnabled)
        {
            inactiveOverlay.SetActive(true);
            image.fillOrigin = (int)Image.OriginVertical.Top;
            image.fillAmount = 0f;
            image.DOFillAmount(1f, 0.25f)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
            return;
        }

        image.fillOrigin = (int)Image.OriginVertical.Bottom;
        image.fillAmount = 1f;
        image.DOFillAmount(0f, 0.2f)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy)
            .OnComplete(new InactiveOverlayCompletion(inactiveOverlay).Invoke);
    }

    private static void ConfigureInactiveImage(Image image)
    {
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Vertical;
    }

    private sealed class InactiveOverlayCompletion
    {
        private readonly GameObject overlay;

        public InactiveOverlayCompletion(GameObject overlay)
        {
            this.overlay = overlay;
        }

        public void Invoke()
        {
            if (overlay != null) overlay.SetActive(false);
        }
    }

    private void OnSoundToggleClicked()
    {
        GamePrefs.SoundEnable = !GamePrefs.SoundEnable;
        SetIcon(_soundIcon, _soundOnSprite, _soundOffSprite, GamePrefs.SoundEnable);
        AnimateToggle(_soundInactive, GamePrefs.SoundEnable);

        if (GamePrefs.SoundEnable)
            PlayUiSound();
    }

    private void OnMusicToggleClicked()
    {
        GamePrefs.MusicEnable = !GamePrefs.MusicEnable;
        SetIcon(_musicIcon, _musicOnSprite, _musicOffSprite, GamePrefs.MusicEnable);
        AnimateToggle(_musicInactive, GamePrefs.MusicEnable);
        PlayUiSound();
    }

    private void OnVibrationToggleClicked()
    {
        GamePrefs.HapticEnable = !GamePrefs.HapticEnable;
        SetIcon(_vibrationIcon, _vibrationOnSprite, _vibrationOffSprite, GamePrefs.HapticEnable);
        AnimateToggle(_vibrationInactive, GamePrefs.HapticEnable);

        if (GamePrefs.HapticEnable)
        {
#if UNITY_ANDROID || UNITY_IOS
            GameplayHapticManager.Play(HapticStrength.Medium);
#endif
        }

        PlayUiSound();
    }

    private static void PlayUiSound()
    {
        if (GamePrefs.SoundEnable && SoundManager.Instance != null)
            SoundManager.Instance.PlayUISound();
    }
}
