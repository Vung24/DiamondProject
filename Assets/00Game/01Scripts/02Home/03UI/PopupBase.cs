
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DongA.UI
{
    public class PopupBase : MonoBehaviour
    {
        [SerializeField] protected Canvas canvas;
        [SerializeField] protected Canvas backgroundCanvas;
        [SerializeField] protected GameObject backgroundPanel;
        [SerializeField] protected GameObject popup;

        [Header("Canvas Sorting")]
        [SerializeField] private int popupSortingOrder = 1000;
        [SerializeField] private int backgroundSortingOrder = 999;

        [Header("Dim Fade")]
        [SerializeField, Min(0.01f)] private float dimFadeOutDuration = 0.4f;
        [SerializeField] private Ease dimFadeOutEase = Ease.OutQuad;

        [Header("Drop & Pull Up Anim Option")]
        [SerializeField] protected bool useDropAnimation = false;
        [SerializeField] private float dropOffsetY = 1600f;
        [SerializeField] private float dropDuration = 0.75f;
        [SerializeField] private Ease dropEase = Ease.OutCubic;
        [SerializeField] private float pullUpDuration = 0.4f;
        [SerializeField] private Ease pullUpEase = Ease.InBack;

        protected Vector2 _initialPopupPos;
        protected bool _hasInitialPopupPos;
        private GameObject _raycastBlocker;
        private CanvasGroup _backgroundCanvasGroup;
        private float _backgroundVisibleAlpha = 1f;
        private Sequence _hideSequence;
        private bool _isHiding;

        protected virtual void Awake()
        {
            EnsureRaycastBlocker();
            EnsureBackgroundCanvasGroup();
            if (popup != null)
            {
                var rect = popup.GetComponent<RectTransform>();
                if (rect != null)
                {
                    _initialPopupPos = rect.anchoredPosition;
                    _hasInitialPopupPos = true;
                }
            }
        }

        private void EnsureRaycastBlocker()
        {
            Transform blockerParent = backgroundCanvas != null
                ? backgroundCanvas.transform
                : canvas != null ? canvas.transform : transform;

            var blocker = new GameObject("RaycastBlocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            blocker.transform.SetParent(blockerParent, false);
            blocker.transform.SetAsFirstSibling();

            var rect = (RectTransform)blocker.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = blocker.GetComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = true;

            _raycastBlocker = blocker;
            _raycastBlocker.SetActive(false);
        }

        private void EnsureBackgroundCanvasGroup()
        {
            if (backgroundPanel == null || _backgroundCanvasGroup != null) return;

            _backgroundCanvasGroup = backgroundPanel.GetComponent<CanvasGroup>();
            if (_backgroundCanvasGroup == null)
                _backgroundCanvasGroup = backgroundPanel.AddComponent<CanvasGroup>();

            _backgroundVisibleAlpha = _backgroundCanvasGroup.alpha;
        }

        private void SetRaycastBlockerActive(bool active)
        {
            if (_raycastBlocker != null)
                _raycastBlocker.SetActive(active);
        }

        public virtual void InitializePopup()
        {
            if (canvas == null)
            {
                Debug.LogError("PopupBase: No Canvas component found!");
                return;
            }
            if (backgroundCanvas != null)
            {
                backgroundCanvas.worldCamera = Camera.main;
                backgroundCanvas.overrideSorting = true;
                backgroundCanvas.sortingOrder = backgroundSortingOrder;
            }
            canvas.worldCamera = Camera.main;
            canvas.overrideSorting = true;
            canvas.sortingOrder = popupSortingOrder;
            canvas.sortingLayerID = SortingLayer.NameToID(GameTags.SLUIPopup);
        }

        public virtual void ShowPopup()
        {
            AnalyticsNavigation.Popup(gameObject.name, SceneManager.GetActiveScene().name);
            InitializePopup();
            _hideSequence?.Kill();
            _hideSequence = null;
            _isHiding = false;
            SetRaycastBlockerActive(true);
            if (backgroundPanel != null)
            {
                EnsureBackgroundCanvasGroup();
                backgroundPanel.SetActive(true);
                if (_backgroundCanvasGroup != null)
                {
                    _backgroundCanvasGroup.DOKill();
                    _backgroundCanvasGroup.alpha = _backgroundVisibleAlpha;
                }
            }
            if (popup != null)
            {
                popup.SetActive(true);
                var rect = popup.GetComponent<RectTransform>();
                if (useDropAnimation && _hasInitialPopupPos && rect != null)
                {
                    rect.DOKill();
                    rect.anchoredPosition = new Vector2(_initialPopupPos.x, _initialPopupPos.y + dropOffsetY);
                    rect.localScale = Vector3.one;

                    // Rơi qua đích một chút rồi settle. Hai ease đều có vận tốc bằng 0 tại
                    // điểm nối, tránh cú đổi hướng đột ngột của chuỗi bounce cũ.
                    var seq = DOTween.Sequence();
                    seq.Append(rect.DOAnchorPos(
                        new Vector2(_initialPopupPos.x, _initialPopupPos.y - 32f),
                        dropDuration * 0.82f).SetEase(dropEase));
                    seq.Append(rect.DOAnchorPos(_initialPopupPos, dropDuration * 0.18f).SetEase(Ease.InOutSine));
                    seq.SetTarget(rect).SetUpdate(true);
                }
                else
                {
                    popup.transform.DOKill();
                    popup.transform.DOScale(1, 0.45f).From(0).SetEase(Ease.OutBack).SetUpdate(true);
                }
            }
            GamePrefs.IsGamePaused = true;
            Time.timeScale = 0f;
        }

        public void HidePopup(bool resumeGame = true)
        {
            if (_isHiding) return;
            _isHiding = true;

            var hasCloseTween = false;
            var sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);

            if (backgroundPanel != null)
            {
                EnsureBackgroundCanvasGroup();
                backgroundPanel.SetActive(true);
                if (_backgroundCanvasGroup != null && dimFadeOutDuration > 0f)
                {
                    _backgroundCanvasGroup.DOKill();
                    sequence.Join(_backgroundCanvasGroup
                        .DOFade(0f, dimFadeOutDuration)
                        .SetEase(dimFadeOutEase)
                        .SetUpdate(true));
                    hasCloseTween = true;
                }
                else if (_backgroundCanvasGroup != null)
                {
                    _backgroundCanvasGroup.alpha = 0f;
                }
            }

            if (popup != null)
            {
                var rect = popup.GetComponent<RectTransform>();
                if (useDropAnimation && _hasInitialPopupPos && rect != null)
                {
                    rect.DOKill();
                    sequence.Join(rect
                        .DOAnchorPos(
                            new Vector2(_initialPopupPos.x, _initialPopupPos.y + dropOffsetY),
                            pullUpDuration)
                        .SetEase(pullUpEase));
                    hasCloseTween = true;
                }
                else
                {
                    popup.SetActive(false);
                }
            }

            if (!hasCloseTween)
            {
                sequence.Kill();
                CompleteHide(resumeGame);
                return;
            }

            _hideSequence = sequence.OnComplete(() => CompleteHide(resumeGame));
        }

        private void CompleteHide(bool resumeGame)
        {
            _hideSequence = null;
            _isHiding = false;

            if (backgroundPanel != null)
            {
                backgroundPanel.SetActive(false);
                if (_backgroundCanvasGroup != null)
                    _backgroundCanvasGroup.alpha = _backgroundVisibleAlpha;
            }

            if (popup != null) popup.SetActive(false);
            SetRaycastBlockerActive(false);
            HandleResumeGame(resumeGame);
        }

        private void HandleResumeGame(bool resumeGame)
        {
            if (resumeGame)
            {
                GamePrefs.IsGamePaused = false;
                Time.timeScale = 1f;
                if (!GamePrefs.IsIceFrozen)
                    DOTween.PlayAll();
            }

            OnPopupHidden();
        }

        protected virtual void OnPopupHidden() { }
    }
    public enum PopupType
    {
        Win,
        Lose,
        Pause,
        Shop,
        NoAds,
        StarterPack,
        SpearCoinPack,
        RateUs,
        Reward,
        NoInternet,
        Profile,
        Settings,
        NoAdsBundle,
    }
}
