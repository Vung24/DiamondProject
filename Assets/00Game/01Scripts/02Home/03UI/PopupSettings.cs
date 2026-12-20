using UnityEngine;
using UnityEngine.UI;
using DongA.Events;
using GameBase;
using System;
using DG.Tweening;

namespace DongA.UI
{
    public class PopupSettings : PopupBase
    {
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
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _rateUsButton;
        [SerializeField] private Button _homeButton;

        [Header("Rate Us Reference")]
        [SerializeField] private GameObject _rateUsPopupPrefab;

        private GameObject _soundUnactive;
        private GameObject _musicUnactive;
        private GameObject _vibrationUnactive;

        protected override void Awake()
        {
            base.Awake();
            InitializePopup();

            if (_closeButton != null)
                _closeButton.onClick.AddListener(OnCloseClicked);

            if (_rateUsButton != null)
                _rateUsButton.onClick.AddListener(OnRateUsClicked);

            if (_homeButton != null)
                _homeButton.onClick.AddListener(OnHomeClicked);

            if (_soundButton != null)
            {
                _soundButton.onClick.AddListener(OnSoundToggleClicked);
                _soundUnactive = GetDirectChild(_soundButton.transform, "unactive");
            }

            if (_musicButton != null)
            {
                _musicButton.onClick.AddListener(OnMusicToggleClicked);
                _musicUnactive = GetDirectChild(_musicButton.transform, "unactive");
            }

            if (_vibrationButton != null)
            {
                _vibrationButton.onClick.AddListener(OnVibrationToggleClicked);
                _vibrationUnactive = GetDirectChild(_vibrationButton.transform, "unactive");
            }
        }

        private static GameObject GetDirectChild(Transform parent, string childName)
        {
            for (var i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.name == childName) return child.gameObject;
            }
            return null;
        }

        void OnEnable()
        {
            RefreshUI();
        }

        private void RefreshUI()
        {
            if (_soundIcon != null && _soundOnSprite != null && _soundOffSprite != null)
            {
                _soundIcon.sprite = GamePrefs.SoundEnable ? _soundOnSprite : _soundOffSprite;
            }
            if (_soundUnactive != null)
            {
                _soundUnactive.SetActive(!GamePrefs.SoundEnable);
                var img = _soundUnactive.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                {
                    img.DOKill();
                    img.type = UnityEngine.UI.Image.Type.Filled;
                    img.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
                    img.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Top;
                    img.fillAmount = GamePrefs.SoundEnable ? 0f : 1f;
                }
            }

            if (_musicIcon != null && _musicOnSprite != null && _musicOffSprite != null)
            {
                _musicIcon.sprite = GamePrefs.MusicEnable ? _musicOnSprite : _musicOffSprite;
            }
            if (_musicUnactive != null)
            {
                _musicUnactive.SetActive(!GamePrefs.MusicEnable);
                var img = _musicUnactive.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                {
                    img.DOKill();
                    img.type = UnityEngine.UI.Image.Type.Filled;
                    img.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
                    img.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Top;
                    img.fillAmount = GamePrefs.MusicEnable ? 0f : 1f;
                }
            }

            if (_vibrationIcon != null && _vibrationOnSprite != null && _vibrationOffSprite != null)
            {
                _vibrationIcon.sprite = GamePrefs.HapticEnable ? _vibrationOnSprite : _vibrationOffSprite;
            }
            if (_vibrationUnactive != null)
            {
                _vibrationUnactive.SetActive(!GamePrefs.HapticEnable);
                var img = _vibrationUnactive.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                {
                    img.DOKill();
                    img.type = UnityEngine.UI.Image.Type.Filled;
                    img.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
                    img.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Top;
                    img.fillAmount = GamePrefs.HapticEnable ? 0f : 1f;
                }
            }
        }

        private void AnimateToggle(GameObject unactive, bool isNowEnabled)
        {
            if (unactive == null) return;

            var img = unactive.GetComponent<Image>();
            if (img == null)
            {
                unactive.SetActive(!isNowEnabled);
                return;
            }

            // Đảm bảo cấu hình là Filled Image
            img.type = UnityEngine.UI.Image.Type.Filled;
            img.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;

            img.DOKill();

            if (!isNowEnabled)
            {
                // Bật (Chuyển sang trạng thái Tắt/Unactive): Vẽ dấu gạch từ trên xuống dưới
                unactive.SetActive(true);
                img.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Top;
                img.fillAmount = 0f;
                img.DOFillAmount(1f, 0.25f).SetEase(Ease.OutQuad).SetUpdate(true);
            }
            else
            {
                // Tắt (Chuyển sang trạng thái Bật/Active): Xoá dấu gạch từ trên xuống dưới
                img.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Bottom;
                img.fillAmount = 1f;
                img.DOFillAmount(0f, 0.2f)
                    .SetEase(Ease.InQuad)
                    .SetUpdate(true)
                    .OnComplete(() =>
                    {
                        unactive.SetActive(false);
                    });
            }
        }

        private void OnSoundToggleClicked()
        {
            AnalyticsNavigation.Button("settings", "sound");
            GamePrefs.SoundEnable = !GamePrefs.SoundEnable;
            
            if (_soundIcon != null && _soundOnSprite != null && _soundOffSprite != null)
            {
                _soundIcon.sprite = GamePrefs.SoundEnable ? _soundOnSprite : _soundOffSprite;
            }

            AnimateToggle(_soundUnactive, GamePrefs.SoundEnable);

            // Chỉ phát âm thanh tap phản hồi khi đã bật
            if (GamePrefs.SoundEnable && SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayUISound();
            }
        }

        private void OnMusicToggleClicked()
        {
            AnalyticsNavigation.Button("settings", "music");
            GamePrefs.MusicEnable = !GamePrefs.MusicEnable;
            
            if (_musicIcon != null && _musicOnSprite != null && _musicOffSprite != null)
            {
                _musicIcon.sprite = GamePrefs.MusicEnable ? _musicOnSprite : _musicOffSprite;
            }

            AnimateToggle(_musicUnactive, GamePrefs.MusicEnable);
        }

        private void OnVibrationToggleClicked()
        {
            AnalyticsNavigation.Button("settings", "vibration");
            GamePrefs.HapticEnable = !GamePrefs.HapticEnable;
            
            if (_vibrationIcon != null && _vibrationOnSprite != null && _vibrationOffSprite != null)
            {
                _vibrationIcon.sprite = GamePrefs.HapticEnable ? _vibrationOnSprite : _vibrationOffSprite;
            }

            AnimateToggle(_vibrationUnactive, GamePrefs.HapticEnable);

            if (GamePrefs.HapticEnable)
            {
#if UNITY_ANDROID || UNITY_IOS
                GameplayHapticManager.Play(HapticStrength.Medium);
#endif
            }
        }

        private void OnRateUsClicked()
        {
            AnalyticsNavigation.Button("settings", "rate_us");
            if (_rateUsPopupPrefab != null)
            {
                GameObject rateUsInstance = Instantiate(_rateUsPopupPrefab);
                PopupRateUs rateUsPopup = rateUsInstance.GetComponent<PopupRateUs>();
                if (rateUsPopup != null)
                {
                    rateUsPopup.ShowPopup();
                }
            }
            else
            {
                Debug.LogWarning("[PopupSettings] _rateUsPopupPrefab is not assigned!");
            }

            // Ẩn và hủy popup Settings nhưng KHÔNG resumeGame vì popup Rate Us đang hiển thị
            HidePopup(false);
        }

        private void OnHomeClicked()
        {
            AnalyticsNavigation.Button("settings", "home");
            UIEvent.OnRequestSwitchTab?.Invoke(TabType.Home);
            OnCloseClicked();
        }

        private void OnCloseClicked()
        {
            UIEvent.OnClosePopupButtonClicked?.Invoke();
            HidePopup(true);
        }

        protected override void OnPopupHidden()
        {
            Destroy(gameObject);
        }
    }
}
