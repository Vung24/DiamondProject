using DG.Tweening;
using TMPro;
using UnityEngine;

namespace DongA.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public class CommingSoonRight : BasePanel
    {
        public override TabType Type => TabType.ComingSoon;

        [Header("Popup Animation")]
        [SerializeField, Min(0f)] private float _moveUpDistance = 180f;
        [SerializeField, Min(0.01f)] private float _duration = 1.2f;
        [SerializeField, Min(0f)] private float _startDelay = 0.15f;
        [SerializeField] private TMP_Text _messageLabel;

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;
        private Sequence _popupSequence;
        private Vector2 _initialPosition;
        private string _defaultMessage;
        private bool _initialPositionCached;
        private bool _defaultMessageCached;
        private bool _shownAsPopup;

        public override void OnInit()
        {
            base.OnInit();
            CacheReferences();
            CacheInitialPosition();
            ResetVisual();
        }

        public override void OnShow()
        {
            base.OnShow();
            _shownAsPopup = false;
            CacheReferences();
            SetMessage(_defaultMessage);
            CacheInitialPosition();
            PlayPopupAnimation();
        }

        public void ShowPopup()
        {
            CacheReferences();
            SetMessage(_defaultMessage);
            ShowPopupInternal();
        }

        public void ShowPopup(int unlockLevel)
        {
            CacheReferences();
            SetMessage($"Unlocked after clearing\nLevel {Mathf.Max(1, unlockLevel)}");
            ShowPopupInternal();
        }

        private void ShowPopupInternal()
        {
            _shownAsPopup = true;
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            CacheReferences();
            CacheInitialPosition();
            PlayPopupAnimation();
        }

        public override void OnHide()
        {
            base.OnHide();
            _shownAsPopup = false;
            StopAnimation();
            ResetVisual();
        }

        private void OnDisable()
        {
            StopAnimation();
            ResetVisual();
        }

        private void CacheReferences()
        {
            if (_rectTransform == null)
                _rectTransform = transform as RectTransform;
            if (_canvasGroup == null)
                _canvasGroup = GetComponent<CanvasGroup>();
            if (_messageLabel == null)
                _messageLabel = GetComponentInChildren<TMP_Text>(true);
            if (!_defaultMessageCached && _messageLabel != null)
            {
                _defaultMessage = _messageLabel.text;
                _defaultMessageCached = true;
            }
        }

        private void SetMessage(string message)
        {
            if (_messageLabel != null && !string.IsNullOrEmpty(message))
                _messageLabel.text = message;
        }

        private void CacheInitialPosition()
        {
            if (_initialPositionCached || _rectTransform == null) return;

            _initialPosition = _rectTransform.anchoredPosition;
            _initialPositionCached = true;
        }

        private void PlayPopupAnimation()
        {
            if (_rectTransform == null || _canvasGroup == null) return;

            StopAnimation();
            ResetVisual();

            _popupSequence = DOTween.Sequence().SetUpdate(true);
            _popupSequence.AppendInterval(_startDelay);
            _popupSequence.Append(
                _rectTransform.DOAnchorPosY(
                        _initialPosition.y + _moveUpDistance,
                        Mathf.Max(0.01f, _duration))
                    .SetEase(Ease.OutCubic));
            _popupSequence.Join(
                _canvasGroup.DOFade(0f, Mathf.Max(0.01f, _duration))
                    .SetEase(Ease.InQuad));
            _popupSequence.OnComplete(() =>
            {
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
                bool shouldHide = _shownAsPopup;
                _shownAsPopup = false;
                _popupSequence = null;
                if (shouldHide)
                    gameObject.SetActive(false);
            });
        }

        private void StopAnimation()
        {
            if (_popupSequence == null) return;

            _popupSequence.Kill();
            _popupSequence = null;
        }

        private void ResetVisual()
        {
            if (!_initialPositionCached) return;

            if (_rectTransform != null)
                _rectTransform.anchoredPosition = _initialPosition;

            if (_canvasGroup == null) return;
            _canvasGroup.alpha = 1f;
            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;
        }
    }
}
