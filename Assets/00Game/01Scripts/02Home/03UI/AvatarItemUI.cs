using DongA.Events;
using DongA.GameDatas;
using GameBase;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public class AvatarItemUI : MonoBehaviour
    {
        [Header("Item")]
        [SerializeField] private AvatarItemType avatarItemType;
        [SerializeField] private GameObject newItemNoti;
        [SerializeField] private GameObject usedIcon;
        [SerializeField] private GameObject lockItem;
        [SerializeField] private Image avatarImage;

        [Header("Unlock Method")]
        [SerializeField] private Image unlockMethodIcon;

        [Header("Button")]
        [SerializeField] private Button actionButton;

        private IAvatarData _avatarData;
        private IFrameData _frameData;
        private AvatarItemUITheme _theme;
        private int _itemIndex = -1;
        private bool _deferSelectionSave;
        private bool _rewardAdInProgress;
        private string _pendingAvatarID;
        private string _pendingFrameID;
        private Sprite _rewardAdsUnlockSprite;
        private GameObject _lockIcon;

        private const int FreeFrameMax = 12;
        private const int CoinFrameMin = 13;
        private const int CoinFrameMax = 17;
        private const int RewardAdsFrameMin = 19;
        private const int RewardAdsFrameMax = 22;
        public event Action<AvatarData, FrameData> SelectionRequested;
        public event Action ShopRequested;

        private void OnEnable()
        {
            SubcribeEvents();
        }

        private void OnDisable()
        {
            UnsubcribeEvents();
            _rewardAdInProgress = false;
        }

        public void SetupAvatar(IAvatarData data, AvatarItemUITheme theme, int itemIndex = -1)
        {
            _avatarData = data;
            _frameData = null;
            _theme = theme;
            _itemIndex = itemIndex;
            if (_avatarData == null || _theme == null) return;

            SetAvatar();
            Refresh();
        }
        public void SetupFrame(IFrameData data, AvatarItemUITheme theme, int itemIndex = -1)
        {
            _frameData = data;
            _avatarData = null;
            _theme = theme;
            _itemIndex = itemIndex;
            if (_frameData == null || _theme == null) return;

            SetAvatar();
            Refresh();
        }
        public string GetAvatarNameID() => (_avatarData != null) ? _avatarData.AvatarNameID : "";

        public void SubcribeEvents()
        {
            UIEvent.OnAvatarChosen -= Refresh;
            GameEvents.OnCoinsChanged -= OnCoinsChanged;
            GameEvents.OnRemoteConfigLoaded -= Refresh;
            UIEvent.OnAvatarChosen += Refresh;
            GameEvents.OnCoinsChanged += OnCoinsChanged;
            GameEvents.OnRemoteConfigLoaded += Refresh;
        }
        public void UnsubcribeEvents()
        {
            UIEvent.OnAvatarChosen -= Refresh;
            GameEvents.OnCoinsChanged -= OnCoinsChanged;
            GameEvents.OnRemoteConfigLoaded -= Refresh;
        }

        private void OnCoinsChanged(int _) => Refresh();

        public void SetSelectionSaveMode(bool deferSave)
        {
            _deferSelectionSave = deferSave;
        }

        public void SetPendingSelection(string avatarID, string frameID)
        {
            _pendingAvatarID = avatarID;
            _pendingFrameID = frameID;
            Refresh();
        }
        public void Refresh()
        {
            if ((_avatarData == null && _frameData == null) || this == null) return;

            DefaultItemsUnlocked();

            actionButton.onClick.RemoveAllListeners();
            bool owned = IsOwned();
            bool current = IsCurrentAvatar();
            bool canUse = owned && !current;
            UnlockMethod unlockMethod = GetUnlockMethod();

            if (current)
            {
                actionButton.interactable = false;
            }
            else if (owned)
            {
                actionButton.interactable = canUse;
                if (canUse)
                {
                    actionButton.onClick.AddListener(SelecetAvatar);
                }
            }
            else
            {
                actionButton.interactable = unlockMethod != UnlockMethod.None;
                if (actionButton.interactable)
                    actionButton.onClick.AddListener(OnUnlockClicked);
            }

            if (newItemNoti != null) newItemNoti.SetActive(IsNewItem() && !current);
            if (usedIcon != null) usedIcon.SetActive(current);
            if (lockItem != null) lockItem.SetActive(!owned);
            RefreshUnlockMethodIndicator(owned, unlockMethod);
        }

        private void SetAvatar()
        {
            if (avatarImage != null)
            {
                if (avatarItemType == AvatarItemType.Avatar)
                {
                    avatarImage.sprite = _avatarData != null ? _avatarData.AvatarSprite : null;
                    if (avatarImage.sprite != null)
                    {
                        avatarImage.SetNativeSize();
                        var iconRt = avatarImage.rectTransform;
                        var iconSize = iconRt.sizeDelta;
                        float maxSize = 200f;
                        float maxDim = Mathf.Max(iconSize.x, iconSize.y);
                        if (maxDim > maxSize)
                        {
                            float scale = maxSize / maxDim;
                            iconRt.sizeDelta = iconSize * scale;
                        }
                    }
                }
                else if (avatarItemType == AvatarItemType.Frame)
                {
                    avatarImage.sprite = _frameData != null ? _frameData.FrameNoBackgroundSprite : null;
                }
                avatarImage.gameObject.SetActive(avatarImage.sprite != null);
            }
        }
        private void OnUnlockClicked()
        {
            switch (GetUnlockMethod())
            {
                case UnlockMethod.Coins:
                    if (_deferSelectionSave)
                        SelecetAvatar();
                    else
                        UnlockWithCoins();
                    break;
                case UnlockMethod.RewardAds:
                    UnlockWithRewardAds();
                    break;
            }
        }

        private void UnlockWithCoins()
        {
            if (IsOwned() || IsCurrentAvatar()) return;

            AnalyticsNavigation.Button(ParameterName.avatar, ParameterValue.buy_button);
            string itemID = _avatarData != null
                ? _avatarData.AvatarNameID
                : _frameData != null ? _frameData.FrameNameID : string.Empty;
            string source = _avatarData != null ? "profile_avatar" : "profile_frame";
            int price = GetUnlockCoinPrice();
            if (!CoinSystem.TrySpend(price, source, $"unlock_{itemID}"))
            {
                GameEvents.RaiseInsufficientCoins();
                ShopRequested?.Invoke();
                return;
            }

            BuyAvatarConfirmed();
        }

        private void UnlockWithRewardAds()
        {
            if (_rewardAdInProgress || !CanUnlockByAds()) return;

            if (AdsUtils.IsNoInternet)
            {
                UIEvent.OnShowPopup(PopupType.NoInternet);
                return;
            }

            AnalyticsNavigation.Button(ParameterName.avatar, ParameterValue.buy_button);
            _rewardAdInProgress = true;
            actionButton.interactable = false;

            string itemID = _avatarData != null
                ? _avatarData.AvatarNameID
                : _frameData != null ? _frameData.FrameNameID : string.Empty;

            AdsUtils.ShowReward(
                (success, _, _) =>
                {
                    if (this == null) return;

                    _rewardAdInProgress = false;
                    if (success && CanUnlockByAds())
                    {
                        BuyAvatarConfirmed();
                        return;
                    }

                    Refresh();
                },
                location: $"profile_{GetCurrentAvatarTab().ToLowerInvariant()}",
                reward: $"unlock_{itemID}");
        }
        private void BuyAvatarConfirmed()
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayItemUnlockSound();
            if(_avatarData != null)
            {
                GamePrefs.SetAvatarOwned(_avatarData.AvatarNameID);
                GameEvents.OnAvatarUnlocked?.Invoke(_avatarData.AvatarNameID);
                SelecetAvatar();
            }
            if(_frameData != null)
            {
                GamePrefs.SetFrameOwned(_frameData.FrameNameID);
                SelecetAvatar();
            }
        }

        public bool TryGetDeferredCoinPrice(out int price)
        {
            price = 0;
            if (IsOwned() || GetUnlockMethod() != UnlockMethod.Coins) return false;

            price = GetUnlockCoinPrice();
            return true;
        }

        public void ConfirmDeferredCoinPurchase()
        {
            if (IsOwned() || GetUnlockMethod() != UnlockMethod.Coins) return;

            if (_avatarData is AvatarData avatarData)
            {
                GamePrefs.SetAvatarOwned(avatarData.AvatarNameID);
                GameEvents.OnAvatarUnlocked?.Invoke(avatarData.AvatarNameID);
            }
            else if (_frameData is FrameData frameData)
            {
                GamePrefs.SetFrameOwned(frameData.FrameNameID);
            }
        }

        public bool MatchesSelection(string avatarID, string frameID)
        {
            if (_avatarData is AvatarData avatarData)
                return !string.IsNullOrEmpty(avatarID) && avatarData.AvatarNameID == avatarID;

            if (_frameData is FrameData frameData)
                return !string.IsNullOrEmpty(frameID) && frameData.FrameNameID == frameID;

            return false;
        }
        private void SelecetAvatar()
        {
            if (_deferSelectionSave)
            {
                SelectionRequested?.Invoke(_avatarData as AvatarData, _frameData as FrameData);
                AnalyticsNavigation.Button(ParameterName.avatar, ParameterValue.use_button);
                return;
            }

            if (_avatarData is AvatarData)
            {
                if (!string.Equals(GamePrefs.CurrentAvatarName, _avatarData.AvatarName))
                {
                    GamePrefs.PreviousAvatarName = GamePrefs.CurrentAvatarName;
                }

                GamePrefs.CurrentAvatarID = _avatarData.AvatarNameID;
                GamePrefs.CurrentAvatarName = _avatarData.AvatarName;
                PlayerPrefs.Save();
                GlobalValues.Total_Change_Avatar += 1;
                // AnalyticManager.Instance?.OnChangeAvatar();
                actionButton.interactable = false;
                UIEvent.OnAvatarChosen?.Invoke();
            }
            if (_frameData is FrameData)
            {
                GamePrefs.CurrentFrameID = _frameData.FrameNameID;
                GamePrefs.CurrentFrameName = _frameData.FrameName;
                PlayerPrefs.Save();
                actionButton.interactable = false;
                GlobalValues.Total_Change_Avatar += 1;
                UIEvent.OnAvatarChosen?.Invoke();
            }
            AnalyticsNavigation.Button(ParameterName.avatar, ParameterValue.use_button);
        }
        private bool IsOwned()
        {
            if (_avatarData is AvatarData) return GamePrefs.IsAvatarOwned(_avatarData.AvatarNameID);
            else if (_frameData is FrameData) return GamePrefs.IsFrameOwned(_frameData.FrameNameID);
            return false;
        }
        private bool IsCurrentAvatar()
        {
            if (_avatarData is AvatarData avatarData)
            {
                if (string.IsNullOrEmpty(avatarData.AvatarNameID)) return false;
                string currentID = string.IsNullOrEmpty(_pendingAvatarID) ? GamePrefs.CurrentAvatarID : _pendingAvatarID;
                return currentID == avatarData.AvatarNameID;
            }
            else if (_frameData is FrameData)
            {
                if (string.IsNullOrEmpty(_frameData.FrameNameID)) return false;
                string currentID = string.IsNullOrEmpty(_pendingFrameID) ? GamePrefs.CurrentFrameID : _pendingFrameID;
                return currentID == _frameData.FrameNameID;
            }
            return false;
        }
        private string GetCurrentAvatarTab()
        {
            if (_avatarData is AvatarData) return "Avatar";
            else return "Frame";
        }
        private bool IsNewItem()
        {
            if (_avatarData != null) return _avatarData.IsNew;
            if (_frameData != null) return _frameData.IsNew;
            return false;
        }
        public string GetBuyMethod()
        {
            return GetUnlockMethod() == UnlockMethod.Coins
                ? "buy_by_coin"
                : ParameterValue.buy_by_ads;
        }

        private void DefaultItemsUnlocked()
        {
            if (IsOwned()) return;

            if (!IsDefaultUnlockedItem()) return;

            if (_avatarData is AvatarData)
            {
                GamePrefs.SetAvatarOwned(_avatarData.AvatarNameID);
                return;
            }

            if (_frameData is FrameData)
            {
                GamePrefs.SetFrameOwned(_frameData.FrameNameID);
            }
        }

        private bool CanUnlockByAds()
        {
            return GetUnlockMethod() == UnlockMethod.RewardAds && !IsOwned() && !IsCurrentAvatar();
        }

        private bool IsDefaultUnlockedItem()
        {
            if (_frameData is FrameData)
                return TryGetFrameNumber(out int frameNumber) && frameNumber <= FreeFrameMax;

            return _avatarData is AvatarData avatarData && avatarData.AvatarType == AvatarType.Common;
        }

        private UnlockMethod GetUnlockMethod()
        {
            if (_avatarData is AvatarData avatarData)
            {
                switch (avatarData.AvatarType)
                {
                    case AvatarType.Common:
                        return UnlockMethod.Free;
                    case AvatarType.Legendary:
                        return UnlockMethod.Coins;
                    case AvatarType.Ads:
                        return UnlockMethod.RewardAds;
                    default:
                        return UnlockMethod.None;
                }
            }

            if (!(_frameData is FrameData) || !TryGetFrameNumber(out int frameNumber))
                return UnlockMethod.None;

            if (frameNumber <= FreeFrameMax) return UnlockMethod.Free;
            if (frameNumber >= CoinFrameMin && frameNumber <= CoinFrameMax) return UnlockMethod.Coins;
            if (frameNumber >= RewardAdsFrameMin && frameNumber <= RewardAdsFrameMax)
                return UnlockMethod.RewardAds;
            return UnlockMethod.None;
        }

        private bool TryGetFrameNumber(out int frameNumber)
        {
            frameNumber = 0;
            if (_frameData == null) return false;

            if (int.TryParse(_frameData.FrameNameID, out frameNumber)) return true;
            if (int.TryParse(_frameData.FrameName, out frameNumber)) return true;

            // The first frame uses the legacy ID "Normal".
            if (_itemIndex == 0)
            {
                frameNumber = 1;
                return true;
            }

            return false;
        }

        private void RefreshUnlockMethodIndicator(bool owned, UnlockMethod unlockMethod)
        {
            ResolveUnlockMethodIcon();
            if (_lockIcon != null) _lockIcon.SetActive(false);
            if (unlockMethodIcon != null) unlockMethodIcon.gameObject.SetActive(false);
            if (owned || unlockMethod == UnlockMethod.Free || unlockMethod == UnlockMethod.None) return;

            if (unlockMethod == UnlockMethod.Coins)
            {
                if (_lockIcon != null) _lockIcon.SetActive(true);
                return;
            }

            if (unlockMethodIcon != null)
            {
                if (_rewardAdsUnlockSprite != null)
                    unlockMethodIcon.sprite = _rewardAdsUnlockSprite;
                unlockMethodIcon.gameObject.SetActive(true);
            }
        }

        private void ResolveUnlockMethodIcon()
        {
            if (unlockMethodIcon == null && lockItem != null)
            {
                for (var i = 0; i < lockItem.transform.childCount; i++)
                {
                    Transform child = lockItem.transform.GetChild(i);
                    if (child.name == "Ads") unlockMethodIcon = child.GetComponent<Image>();
                    else if (child.name == "LockIcon" && _lockIcon == null) _lockIcon = child.gameObject;
                }
            }

            if (_rewardAdsUnlockSprite == null && unlockMethodIcon != null)
                _rewardAdsUnlockSprite = unlockMethodIcon.sprite;

            if (_lockIcon == null && lockItem != null)
            {
                for (var i = 0; i < lockItem.transform.childCount; i++)
                {
                    Transform child = lockItem.transform.GetChild(i);
                    if (child.name != "LockIcon") continue;
                    _lockIcon = child.gameObject;
                    break;
                }
            }
        }

        private int GetUnlockCoinPrice()
        {
            RemoteConfig config = RemoteConfig.instanceSafe;
            int price = _avatarData is AvatarData
                ? config.AvatarUnlockPrice
                : config.FrameUnlockPrice;
            return Mathf.Max(0, price);
        }

        private enum UnlockMethod
        {
            None,
            Free,
            Coins,
            RewardAds
        }
        public enum AvatarItemType
        {
            Avatar, Frame
        }
    }
}
