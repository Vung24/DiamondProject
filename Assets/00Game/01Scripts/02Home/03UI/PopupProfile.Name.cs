using DongA.Events;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace DongA.UI
{
    public partial class PopupProfile
    {
        private const int MinNameLength = 3;
        private const int MaxNameLength = 10;

        private void OnSubmitNameButtonClicked()
        {
            if (inputNameField == null) return;
            AnalyticsNavigation.Button("profile", "edit_name");
            inputNameField.ActivateInputField();
            inputNameField.Select();
        }

        private void OnNameChanged(string newName)
        {
            saveButton.interactable = IsNameValid(newName);
        }

        private void OnSaveButtonClicked()
        {
            AnalyticsNavigation.Button("profile", "save");
            if (!TryPurchasePendingItems()) return;

            SubmitName();
            CommitPendingProfile();
            UIEvent.OnProfileSaved?.Invoke();
            UpdateProfilePreview();
            LoadSavedName();
            RefreshSaveButtonPrice();
            saveButton.interactable = false;
            ShowSavedNotification();
        }

        private void CommitPendingProfile()
        {
            bool avatarChanged = !string.IsNullOrEmpty(_pendingAvatarID) &&
                GamePrefs.CurrentAvatarID != _pendingAvatarID;
            bool frameChanged = !string.IsNullOrEmpty(_pendingFrameID) &&
                GamePrefs.CurrentFrameID != _pendingFrameID;

            if (avatarChanged)
            {
                GamePrefs.PreviousAvatarName = GamePrefs.CurrentAvatarName;
                GamePrefs.CurrentAvatarID = _pendingAvatarID;
                GamePrefs.CurrentAvatarName = _pendingAvatarName;
            }

            if (frameChanged)
            {
                GamePrefs.CurrentFrameID = _pendingFrameID;
                GamePrefs.CurrentFrameName = _pendingFrameName;
            }

            if (!avatarChanged && !frameChanged) return;

            PlayerPrefs.Save();
            GlobalValues.Total_Change_Avatar += (avatarChanged || frameChanged) ? 1 : 0;
            UIEvent.OnAvatarChosen?.Invoke();
        }

        private void SubmitName()
        {
            string userName = inputNameField.text.Trim();
            if (!IsNameValid(userName)) return;

            string currentUserName = GamePrefs.UserName;
            if (!string.Equals(currentUserName, userName))
                GamePrefs.PreviousUsername = currentUserName;

            GamePrefs.UserName = userName;
            PlayerPrefs.Save();
            inputNameField.text = userName;
            UIEvent.OnSaveUserName?.Invoke();
        }

        private bool IsNameValid(string name)
        {
            name = name.Trim();
            if (string.IsNullOrWhiteSpace(name) || name.Length < MinNameLength || name.Length > MaxNameLength)
                return false;

            foreach (char character in name)
            {
                if (!char.IsLetterOrDigit(character) && character != ' ')
                    return false;
            }

            return true;
        }

        private void LoadSavedName()
        {
            if (inputNameField == null) return;

            string savedName = GamePrefs.UserName;
            if (!string.IsNullOrWhiteSpace(savedName))
            {
                inputNameField.SetTextWithoutNotify(savedName);
                inputNameField.text = savedName;
            }
        }

        private void ShowSavedNotification()
        {
            if (dataSave == null) return;

            dataSave.SetActive(true);
            CanvasGroup canvasGroup = dataSave.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                Debug.LogError("PopupProfile: DataSave is missing its prebuilt CanvasGroup.", dataSave);
                return;
            }
            RectTransform rect = dataSave.GetComponent<RectTransform>();
            if (canvasGroup == null || rect == null) return;
            if (!_isDataSavePosCached) CacheDataSaveInitialPos();

            canvasGroup.DOKill();
            rect.DOKill();
            canvasGroup.alpha = 1f;
            rect.anchoredPosition = _dataSaveInitialAnchoredPos;

            DG.Tweening.Sequence sequence = DG.Tweening.DOTween.Sequence().SetUpdate(true);
            sequence.Append(canvasGroup.DOFade(0f, 1f).SetEase(DG.Tweening.Ease.OutQuad).SetUpdate(true));
            sequence.Join(rect.DOAnchorPosY(_dataSaveInitialAnchoredPos.y + 200f, 1f)
                .SetEase(DG.Tweening.Ease.OutQuad).SetUpdate(true));
            sequence.OnComplete(() =>
            {
                if (dataSave == null) return;
                rect.anchoredPosition = _dataSaveInitialAnchoredPos;
                dataSave.SetActive(false);
            });
        }
    }
}
