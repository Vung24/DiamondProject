using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using DongA.Events;
using GameBase;
using DG.Tweening;

namespace DongA.UI
{
    public class PopupRateUs : PopupBase
    {
        [Header("Star Rating")]
        [SerializeField] private List<Button> _starButtons = new List<Button>();
        [SerializeField] private List<Image> _starImages = new List<Image>();
        [SerializeField] private Sprite _activeStarSprite;
        [SerializeField] private Sprite _inactiveStarSprite;

        [Header("Action Buttons")]
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _laterButton;
        [SerializeField] private Button _rateButton;

        private int _selectedRating = 5;

        protected override void Awake()
        {
            base.Awake();
            InitializePopup();

            if (_closeButton != null)
                _closeButton.onClick.AddListener(OnCloseClicked);

            if (_laterButton != null)
                _laterButton.onClick.AddListener(OnLaterClicked);

            if (_rateButton != null)
                _rateButton.onClick.AddListener(OnRateClicked);

            for (int i = 0; i < _starButtons.Count; i++)
            {
                int index = i; // Copy cục bộ cho closure
                if (_starButtons[i] != null)
                {
                    _starButtons[i].onClick.AddListener(() => OnStarClicked(index + 1));
                }
            }
        }

        void OnEnable()
        {
            // Mặc định chọn 5 sao khi mở
            _selectedRating = 5;
            RefreshStarsUI();
            AnimateStars();
        }

        private void AnimateStars()
        {
            float startDelay = 0.5f; // Đợi popup xuất hiện xong
            float normalStagger = 0.12f;
            float scaleDuration = 0.35f;

            for (int i = 0; i < _starButtons.Count; i++)
            {
                var star = _starButtons[i];
                if (star == null) continue;

                star.transform.localScale = Vector3.zero;

                float delay = startDelay + i * normalStagger;
                if (i == _starButtons.Count - 1)
                {
                    delay += 0.15f; // Ngôi sao cuối cùng delay hơn một chút
                }

                star.transform.DOKill();
                // Scale từ 0 -> 1.1 -> 1 bằng Ease.OutBack
                star.transform.DOScale(Vector3.one, scaleDuration)
                    .SetEase(Ease.OutBack)
                    .SetDelay(delay)
                    .SetUpdate(true);
            }
        }

        private void OnStarClicked(int rating)
        {
            AnalyticsNavigation.Button("rate_us", $"star_{rating}");
            _selectedRating = rating;
            RefreshStarsUI();
            
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayUISound();
            }
        }

        private void RefreshStarsUI()
        {
            for (int i = 0; i < _starImages.Count; i++)
            {
                if (_starImages[i] == null) continue;
                
                if (i < _selectedRating)
                {
                    _starImages[i].sprite = _activeStarSprite;
                }
                else
                {
                    _starImages[i].sprite = _inactiveStarSprite;
                }
            }
        }

        private void OnRateClicked()
        {
            AnalyticsNavigation.Button("rate_us", "rate");
            Debug.Log($"[PopupRateUs] Rated {_selectedRating} stars!");
            
            if (_selectedRating >= 4)
            {
                Debug.Log("[PopupRateUs] Opening Store page for rating...");
            }
            else
            {
                Debug.Log("[PopupRateUs] Feedback flow for low ratings.");
            }

            CloseAndDestroy();
        }

        private void OnLaterClicked()
        {
            AnalyticsNavigation.Button("rate_us", "later");
            Debug.Log("[PopupRateUs] Later clicked.");
            CloseAndDestroy();
        }

        private void OnCloseClicked()
        {
            UIEvent.OnClosePopupButtonClicked?.Invoke();
            CloseAndDestroy();
        }

        private void CloseAndDestroy()
        {
            HidePopup(true);
        }

        protected override void OnPopupHidden()
        {
            base.OnPopupHidden();
            Destroy(gameObject);
        }
    }
}
