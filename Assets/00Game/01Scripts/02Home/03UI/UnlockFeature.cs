using UnityEngine;

namespace DongA.UI
{

    public class UnlockFeature : MonoBehaviour
    {
        [Header("Unlock Requirement")]
        [SerializeField] private UnlockFeatureType _featureType;
        [SerializeField, Min(1)] private int _customUnlockLevel = 1;

        [Header("Locked Popup")]
        [SerializeField] private CommingSoonRight _lockedPopup;

        public UnlockFeatureType FeatureType => _featureType;
        public int UnlockLevel => GetUnlockLevel(_featureType, _customUnlockLevel);
        public bool IsUnlocked =>
            _featureType != UnlockFeatureType.ComingSoon &&
            CampaignProgress.Current >= UnlockLevel;

        public void SetLockedPopup(CommingSoonRight popup)
        {
            if (_lockedPopup == null)
                _lockedPopup = popup;
        }

        public bool TryUse()
        {
            if (IsUnlocked) return true;

            if (_lockedPopup != null)
                ShowPopupForCurrentFeature();
            else
                Debug.LogWarning(
                    $"UnlockFeature '{name}' is locked, but no popup is assigned.",
                    this);

            return false;
        }

        public void ShowLockedPopup()
        {
            if (IsUnlocked || _lockedPopup == null) return;

            ShowPopupForCurrentFeature();
        }

        private void ShowPopupForCurrentFeature()
        {
            if (_featureType == UnlockFeatureType.ComingSoon)
            {
                // Tab ComingSoon uses local TitleCommingsoon tooltip animation on TabButton instead of Canvas_NoticePopup
                return;
            }
            if (_lockedPopup != null)
                _lockedPopup.ShowPopup(UnlockLevel);
        }

        public static int GetUnlockLevel(UnlockFeatureType featureType, int customLevel = 1)
        {
            LevelUnlockConfig config = RemoteConfig.instanceSafe.LevelUnlockConfig;
            if (config == null) return Mathf.Max(1, customLevel);

            int level = featureType switch
            {
                UnlockFeatureType.Home => config.UnlockHome,
                UnlockFeatureType.Shop => config.UnlockShop,
                UnlockFeatureType.Challenge => config.UnlockDailyChallenge,
                UnlockFeatureType.Collection => config.UnlockAlbum,
                UnlockFeatureType.Leaderboard => config.UnlockLeaderBoard,
                _ => customLevel
            };

            return Mathf.Max(1, level);
        }
    }
    public enum UnlockFeatureType
    {
        Custom,
        Home,
        Shop,
        Challenge,
        Collection,
        Leaderboard,
        ComingSoon
    }
}
