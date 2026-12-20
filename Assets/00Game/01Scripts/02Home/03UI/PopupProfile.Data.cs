using DongA.GameDatas;
using UnityEngine;
using UnityEngine.UI;
namespace DongA.UI
{
    public partial class PopupProfile
    {
        private Vector2 _dataSaveInitialAnchoredPos;
        private bool _isDataSavePosCached;
        private string _pendingAvatarID;
        private string _pendingAvatarName;
        private string _pendingFrameID;
        private string _pendingFrameName;
        private void InitializePendingProfile()
        {
            _pendingAvatarID = GamePrefs.CurrentAvatarID;
            _pendingAvatarName = GamePrefs.CurrentAvatarName;
            _pendingFrameID = GamePrefs.CurrentFrameID;
            _pendingFrameName = GamePrefs.CurrentFrameName;
        }

        private void CacheDataSaveInitialPos()
        {
            if (dataSave == null) return;
            RectTransform rect = dataSave.GetComponent<RectTransform>();
            if (rect == null) return;

            _dataSaveInitialAnchoredPos = rect.anchoredPosition;
            _isDataSavePosCached = true;
        }

        private void EnsureCurrentAvatarIsValid()
        {
            if (allAvatarDataSO == null || allAvatarDataSO.AvatarDatas == null || allAvatarDataSO.AvatarDatas.Count == 0)
                return;

            if (GetAvatarByID(GamePrefs.CurrentAvatarID) != null) return;
            AvatarData fallback = allAvatarDataSO.AvatarDatas[0];
            if (fallback == null) return;

            GamePrefs.CurrentAvatarID = fallback.AvatarNameID;
            GamePrefs.CurrentAvatarName = fallback.AvatarName;
            GamePrefs.SetAvatarOwned(fallback.AvatarNameID);
            PlayerPrefs.Save();
        }

        private void EnsureCurrentFrameIsValid()
        {
            if (allFrameDataSO == null || allFrameDataSO.FrameDatas == null || allFrameDataSO.FrameDatas.Count == 0)
                return;

            if (GetFrameByID(GamePrefs.CurrentFrameID) != null) return;
            FrameData fallback = allFrameDataSO.FrameDatas[0];
            if (fallback == null) return;

            GamePrefs.CurrentFrameID = fallback.FrameNameID;
            GamePrefs.CurrentFrameName = fallback.FrameName;
            GamePrefs.SetFrameOwned(fallback.FrameNameID);
            PlayerPrefs.Save();
        }

        private void UpdateProfilePreview()
        {
            AvatarData avatar = GetAvatarByID(string.IsNullOrEmpty(_pendingAvatarID) ? GamePrefs.CurrentAvatarID : _pendingAvatarID);
            if (avatar == null && allAvatarDataSO != null && allAvatarDataSO.AvatarDatas != null && allAvatarDataSO.AvatarDatas.Count > 0)
                avatar = allAvatarDataSO.AvatarDatas[0];
            SetPreview(selectedAvatarImage, avatar != null ? avatar.AvatarSprite : null);

            FrameData frame = GetFrameByID(string.IsNullOrEmpty(_pendingFrameID) ? GamePrefs.CurrentFrameID : _pendingFrameID);
            if (frame == null && allFrameDataSO != null && allFrameDataSO.FrameDatas != null && allFrameDataSO.FrameDatas.Count > 0)
                frame = allFrameDataSO.FrameDatas[0];
            SetPreview(selectedFrameImage, frame != null ? frame.FrameNoBackgroundSprite : null);

            if (saveButton != null) saveButton.interactable = true;
        }

        private static void SetPreview(Image image, Sprite sprite)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.gameObject.SetActive(sprite != null);
        }

        private AvatarData GetAvatarByID(string id)
        {
            if (allAvatarDataSO == null || allAvatarDataSO.AvatarDatas == null || string.IsNullOrEmpty(id)) return null;
            foreach (AvatarData data in allAvatarDataSO.AvatarDatas)
                if (data != null && data.AvatarNameID == id) return data;
            return null;
        }

        private FrameData GetFrameByID(string id)
        {
            if (allFrameDataSO == null || allFrameDataSO.FrameDatas == null || string.IsNullOrEmpty(id)) return null;
            foreach (FrameData data in allFrameDataSO.FrameDatas)
                if (data != null && data.FrameNameID == id) return data;
            return null;
        }
    }
}
