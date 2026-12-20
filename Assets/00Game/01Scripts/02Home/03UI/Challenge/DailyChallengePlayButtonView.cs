using System;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace DongA.UI
{
    public sealed class DailyChallengePlayButtonView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private TextMeshProUGUI _label;
        [SerializeField] private Image adsIcon;

        private Image _buttonImage;
        private Vector2 _defaultLabelAnchoredPosition;
        private Action _onClick;

        public void Initialize(Action onClick)
        {
            if (_button == null) return;

            _onClick = onClick;
            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(HandleClick);
            _buttonImage = _button.image;
        }

        private void HandleClick() => _onClick?.Invoke();

        public void Refresh(
            DateTime selectedDate,
            bool isStarting,
            bool isCompleted,
            bool canClaimReward)
        {
            if (_button == null) return;

            DateTime today = DateTime.Today;
            bool isPast = selectedDate.Date < today;
            bool isFuture = selectedDate.Date > today;
            _button.interactable = !isStarting &&
                                   (canClaimReward || (!isFuture && !isCompleted));

            bool showAdsSprite = !canClaimReward && isPast && !isCompleted && adsIcon != null;
            if (adsIcon != null) adsIcon.gameObject.SetActive(showAdsSprite);

            if (canClaimReward) _label.text = "Claim";
            else if (isFuture) _label.text = "Coming Soon";
            else if (isCompleted) _label.text = "Completed";
            else _label.text = "Play";
        }
    }
}
