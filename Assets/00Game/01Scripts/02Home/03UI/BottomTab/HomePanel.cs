using UnityEngine;
using DongA.GameDatas;
using DongA.Events;
using DongA.Shop;
using GameIAP;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
namespace DongA.UI
{
    public class HomePanel : BasePanel
    {
        public override TabType Type => TabType.Home;

        [Header("Home References")]
        // [SerializeField] private Button _challengeButton;
        [SerializeField] private CampaignMapController _campaignMapController;

        [Header("Coin References")]
        [SerializeField] private Button _coinAddButton;

        [Header("Profile References")]
        [SerializeField] private Button _avatarButton;
        [SerializeField] private Image _avatarImage;
        [SerializeField] private Image _frameImage;
        // [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private AllAvatarDataSO _allAvatarDataSO;
        [SerializeField] private AllFrameDataSO _allFrameDataSO;
        [SerializeField] private GameObject _profilePopupPrefab;

        private GameObject _profilePopupInstance;

        [Header("Settings References")]
        [SerializeField] private Button _settingsButton;
        [SerializeField] private GameObject _settingsPopupPrefab;

        private GameObject _settingsPopupInstance;
        [SerializeField] private Button _loginRewardButton;

        [Header("Offer References")]
        [SerializeField] private Button _starterPackButton;
        [SerializeField] private Button _noAdsButton;
        [SerializeField] private ShopProductSO _starterPackProduct;

        private bool _loginPopupShownThisSession;
        private const string StarterPackPopupKey = "Canvas_StarterPack";
        private const string NoAdsPopupKey = "Canvas_RemoveAdsBundle";

        public override void OnInit()
        {
            // if (_challengeButton != null)
            // {
            //     _challengeButton.onClick.RemoveAllListeners();
            //     _challengeButton.onClick.AddListener(OnChallengeClick);
            // }

            if (_avatarButton != null)
            {
                _avatarButton.onClick.RemoveAllListeners();
                _avatarButton.onClick.AddListener(OnAvatarClick);
            }

            if (_settingsButton != null)
            {
                _settingsButton.onClick.RemoveAllListeners();
                _settingsButton.onClick.AddListener(OnSettingsClick);
            }

            if (_coinAddButton != null)
            {
                _coinAddButton.onClick.RemoveAllListeners();
                _coinAddButton.onClick.AddListener(OnCoinAddClick);
            }

            BindLoginRewardButton();

            if (_starterPackButton != null)
            {
                _starterPackButton.onClick.RemoveAllListeners();
                _starterPackButton.onClick.AddListener(ShowStarterPackPopup);
            }

            if (_noAdsButton != null)
            {
                _noAdsButton.onClick.RemoveAllListeners();
                _noAdsButton.onClick.AddListener(ShowNoAdsPopup);
            }

            RefreshOfferButtons();
        }

        private IEnumerator ShowLoginRewardPopupNextFrame()
        {
            yield return null;
            ShowLoginRewardPopupIfNeeded();
        }

        public override void OnShow()
        {
            base.OnShow();
            UpdateProfileDisplay();
            StartCoroutine(ShowLoginRewardPopupNextFrame());
            if (_campaignMapController != null)
            {
                _campaignMapController.LoadAndInitialize();
            }
        }

        private void OnEnable()
        {
            // TabManager disables panels after OnInit and enables them again when selected.
            // OnDisable removes this runtime listener, so it must be restored here.
            BindLoginRewardButton();
            UIEvent.OnAvatarChosen += UpdateProfileDisplay;
            UIEvent.OnProfileSaved += UpdateProfileDisplay;
            // UIEvent.OnSaveUserName += UpdateNameDisplay;
            UIEvent.OnShowPopup += HandleShowPopup;
            GameEvents.OnNoAdsChanged += RefreshOfferButtons;
            ShopManager.OnPurchaseSuccess += HandleOfferPurchaseSuccess;
            UpdateProfileDisplay();
            // UpdateNameDisplay();
            RefreshOfferButtons();
        }

        private void OnDisable()
        {
            UIEvent.OnAvatarChosen -= UpdateProfileDisplay;
            UIEvent.OnProfileSaved -= UpdateProfileDisplay;
            // UIEvent.OnSaveUserName -= UpdateNameDisplay;
            UIEvent.OnShowPopup -= HandleShowPopup;
            GameEvents.OnNoAdsChanged -= RefreshOfferButtons;
            ShopManager.OnPurchaseSuccess -= HandleOfferPurchaseSuccess;

            if (_loginRewardButton != null)
                _loginRewardButton.onClick.RemoveListener(OnLoginRewardClick);
        }

        private void OnChallengeClick()
        {
            AnalyticsNavigation.Button("home", "challenge");
            UIEvent.OnRequestSwitchTab?.Invoke(TabType.Challenge);
        }

        private void OnCoinAddClick()
        {
            AnalyticsNavigation.Button("home", "coin_add");
            UIEvent.OnRequestSwitchTab?.Invoke(TabType.Shop);
        }

        private void OnAvatarClick()
        {
            AnalyticsNavigation.Button("home", "avatar");
            UIEvent.OnShowPopup?.Invoke(PopupType.Profile);
        }

        private void OnSettingsClick()
        {
            AnalyticsNavigation.Button("home", "settings");
            UIEvent.OnShowPopup?.Invoke(PopupType.Settings);
        }

        private void OnLoginRewardClick()
        {
            AnalyticsNavigation.Button("home", "login_reward");
            ShowLoginRewardPopup();
        }

        private void BindLoginRewardButton()
        {
            if (_loginRewardButton == null) return;

            _loginRewardButton.onClick.RemoveListener(OnLoginRewardClick);
            _loginRewardButton.onClick.AddListener(OnLoginRewardClick);
        }

        private void ShowStarterPackPopup()
        {
            AnalyticsNavigation.Button("home", "starter_pack");
            if (PopupAddressableManager.Instance == null)
            {
                Debug.LogError("[HomePanel] PopupAddressableManager is not present in scene.", this);
                return;
            }

            PopupAddressableManager.Instance.ShowPopup<PopupStarterPack>(StarterPackPopupKey, popup =>
            {
                popup.ShowPopup();
            });
        }

        private void ShowNoAdsPopup()
        {
            AnalyticsNavigation.Button("home", "no_ads");
            if (GamePrefs.IsNoAds)
            {
                RefreshOfferButtons();
                return;
            }

            if (PopupAddressableManager.Instance == null)
            {
                Debug.LogError("[HomePanel] PopupAddressableManager is not present in scene.", this);
                return;
            }

            PopupAddressableManager.Instance.ShowPopup<PopupNoAds>(NoAdsPopupKey, popup =>
            {
                popup.ShowPopup(RemoveAdsOfferType.RemoveAdsOnly);
            });
        }

        private void HandleOfferPurchaseSuccess(string _)
        {
            RefreshOfferButtons();
        }

        private void RefreshOfferButtons()
        {
            if (_starterPackButton != null)
            {
                bool starterPackAvailable = _starterPackProduct != null &&
                                            !ShopManager.IsProductGranted(_starterPackProduct);
                _starterPackButton.gameObject.SetActive(starterPackAvailable);
            }

            if (_noAdsButton != null)
                _noAdsButton.gameObject.SetActive(!GamePrefs.IsNoAds);
        }

        private void ShowLoginRewardPopupIfNeeded()
        {
            if (_loginPopupShownThisSession || !LoginPopup.ShouldShowToday) return;
            ShowLoginRewardPopup();
        }

        private void ShowLoginRewardPopup()
        {
            if (_loginPopupShownThisSession && PopupAddressableManager.Instance == null) return;
            if (PopupAddressableManager.Instance == null)
            {
                Debug.LogError("[HomePanel] PopupAddressableManager is not present in scene.", this);
                return;
            }

            _loginPopupShownThisSession = true;
            PopupAddressableManager.Instance.ShowPopup<LoginPopup>(LoginPopup.AddressableKey, popup =>
            {
                popup.ShowPopup();
            });
        }

        private void HandleShowPopup(PopupType popupType)
        {
            if (popupType == PopupType.Profile)
            {
                if (_profilePopupInstance == null && _profilePopupPrefab != null)
                {
                    _profilePopupInstance = Instantiate(_profilePopupPrefab);
                    PopupProfile popup = _profilePopupInstance.GetComponent<PopupProfile>();
                    if (popup != null)
                    {
                        popup.ShowPopup();
                    }
                }
            }
            else if (popupType == PopupType.Settings)
            {
                if (_settingsPopupInstance == null && _settingsPopupPrefab != null)
                {
                    _settingsPopupInstance = Instantiate(_settingsPopupPrefab);
                    PopupSettings popup = _settingsPopupInstance.GetComponent<PopupSettings>();
                    if (popup != null)
                    {
                        popup.ShowPopup();
                    }
                }
            }
        }

        private void UpdateProfileDisplay()
        {
            EnsureDefaultProfileIsSaved();

            // Ensure parent AvatarDisplay GameObject is active
            if (_avatarButton != null)
            {
                _avatarButton.gameObject.SetActive(true);
            }

            // Update Avatar image
            if (_avatarImage != null && _allAvatarDataSO != null)
            {
                _avatarImage.gameObject.SetActive(true);
                string currentAvatarID = GamePrefs.CurrentAvatarID;
                List<AvatarData> avatarDatas = _allAvatarDataSO.AvatarDatas;
                if (avatarDatas != null && avatarDatas.Count > 0)
                {
                    AvatarData matchedAvatar = avatarDatas.Find(x => x.AvatarNameID == currentAvatarID);
                    if (matchedAvatar != null && matchedAvatar.AvatarSprite != null)
                    {
                        _avatarImage.sprite = matchedAvatar.AvatarSprite;
                    }
                }
                _avatarImage.enabled = (_avatarImage.sprite != null);
            }

            // Update Frame image (Image component on AvatarDisplay)
            if (_frameImage != null && _allFrameDataSO != null)
            {
                _frameImage.gameObject.SetActive(true);
                string currentFrameID = GamePrefs.CurrentFrameID;
                List<FrameData> frameDatas = _allFrameDataSO.FrameDatas;
                if (frameDatas != null && frameDatas.Count > 0)
                {
                    FrameData matchedFrame = frameDatas.Find(x => x.FrameNameID == currentFrameID);
                    if (matchedFrame != null && matchedFrame.FrameNoBackgroundSprite != null)
                    {
                        _frameImage.sprite = matchedFrame.FrameNoBackgroundSprite;
                    }
                }
                _frameImage.enabled = (_frameImage.sprite != null);
            }
        }

        private void EnsureDefaultProfileIsSaved()
        {
            bool profileChanged = false;

            List<AvatarData> avatarDatas = _allAvatarDataSO != null ? _allAvatarDataSO.AvatarDatas : null;
            if (avatarDatas != null && avatarDatas.Count > 0)
            {
                AvatarData currentAvatar = avatarDatas.Find(data =>
                    data != null && data.AvatarNameID == GamePrefs.CurrentAvatarID);
                AvatarData avatarToUse = currentAvatar ?? avatarDatas.Find(data => data != null);

                if (avatarToUse != null &&
                    (!PlayerPrefs.HasKey("CurrentAvatar") ||
                     !PlayerPrefs.HasKey("CurrentAvatarName") ||
                     GamePrefs.CurrentAvatarID != avatarToUse.AvatarNameID ||
                     GamePrefs.CurrentAvatarName != avatarToUse.AvatarName))
                {
                    GamePrefs.CurrentAvatarID = avatarToUse.AvatarNameID;
                    GamePrefs.CurrentAvatarName = avatarToUse.AvatarName;
                    GamePrefs.SetAvatarOwned(avatarToUse.AvatarNameID);
                    profileChanged = true;
                }
            }

            List<FrameData> frameDatas = _allFrameDataSO != null ? _allFrameDataSO.FrameDatas : null;
            if (frameDatas != null && frameDatas.Count > 0)
            {
                FrameData currentFrame = frameDatas.Find(data =>
                    data != null && data.FrameNameID == GamePrefs.CurrentFrameID);
                FrameData frameToUse = currentFrame ?? frameDatas.Find(data => data != null);

                if (frameToUse != null &&
                    (!PlayerPrefs.HasKey("CurrentFrame") ||
                     !PlayerPrefs.HasKey("CurrentFrameName") ||
                     GamePrefs.CurrentFrameID != frameToUse.FrameNameID ||
                     GamePrefs.CurrentFrameName != frameToUse.FrameName))
                {
                    GamePrefs.CurrentFrameID = frameToUse.FrameNameID;
                    GamePrefs.CurrentFrameName = frameToUse.FrameName;
                    GamePrefs.SetFrameOwned(frameToUse.FrameNameID);
                    profileChanged = true;
                }
            }

            if (profileChanged) PlayerPrefs.Save();
        }

        // private void UpdateNameDisplay()
        // {
        //     if (_nameText != null)
        //     {
        //         string savedName = GamePrefs.UserName;
        //         _nameText.text = string.IsNullOrWhiteSpace(savedName) ? "Player" : savedName;
        //     }
        // }
    }
}
