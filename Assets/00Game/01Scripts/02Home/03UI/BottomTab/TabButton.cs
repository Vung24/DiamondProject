using DG.Tweening;
using GameBase;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public class TabButton : MonoBehaviour, ICustomButtonSound
    {
        [Header("Identity")]
        [SerializeField] private TabType _type;
        [SerializeField] private bool _isComingSoon;

        [Header("References")]
        [SerializeField] private Button _button;
        [SerializeField] private RectTransform _visualRoot;
        [SerializeField] private Image _background;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private CanvasGroup _labelGroup;
        [Tooltip("Divider on this tab's right edge. The last tab does not need one.")]
        [SerializeField] private GameObject _rightDivider;

        [Header("Visuals")]
        // [SerializeField] private Color _selectedBgColor = new Color(0.92f, 0.32f, 0.20f, 1f);
        // [SerializeField] private Color _unselectedBgColor = new Color(1f, 1f, 1f, 0f);
        // [SerializeField] private Color _disabledIconTint = new Color(0.55f, 0.55f, 0.55f, 1f);
        [SerializeField] private float _selectedYOffset = 60f;
        [SerializeField] private float _selectedFrameYOffset = 20f;
        [SerializeField] private float _selectedFrameHeight = 20f;
        [SerializeField] private float _selectedFrameBottomInset = 20f;
        [SerializeField] private float _stateTweenDuration = 0.25f;
        [SerializeField] private Sprite _selectedSprite;
        [SerializeField] private Sprite _unselectedSprite;
        [SerializeField] private RectTransform _visualImageRect;
        [SerializeField] private float _selectedIconScale = 1.3f;
        [SerializeField] private float _normalIconScale = 0.9f;       // ô chưa chọn icon nhỏ lại

        [Header("Expandable Width")]
        [SerializeField] private float _selectedWidthWeight = 1.5f;    // flexibleWidth khi được chọn → ô giãn rộng
        [SerializeField] private float _normalWidthWeight = 1f;        // flexibleWidth khi không chọn

        [Header("Coming Soon Tooltip")]
        [SerializeField] private UnlockFeature _unlockFeature;
        [SerializeField] private GameObject _comingSoonTooltip;
        [SerializeField] private float _tooltipDuration = 1.2f;

        [Header("Notification")]
        [SerializeField] private bool _showNotificationWhenSelected;
        [SerializeField] private GameObject _badgeNoti; // chấm đỏ: tab có phần thưởng chờ nhận
        [SerializeField] private float _notiBobAmplitude = 8f;   // biên độ nhún lên-xuống của chấm đỏ
        [SerializeField] private float _notiBobDuration = 0.6f;  // 1 nửa chu kỳ nhún (giây)
        [SerializeField] private float _iconShakeStrength = 12f; // biên độ lắc icon (khi chưa chọn + có noti)
        [SerializeField] private float _iconShakeInterval = 1.6f;// khoảng nghỉ giữa 2 lần lắc

        private TabManager _tabManager;
        private LayoutElement _layoutElement;
        private RectTransform _barRect;
        private Tween _stateTween;
        private Vector2 _visualBasePos;
        private Vector2 _iconBasePos;
        private Vector2 _visualImageBaseOffsetMin;
        private Vector2 _visualImageBaseOffsetMax;
        private Image _visualImage;
        private bool _visualBaseCached;

        private bool _hasNoti;
        private bool _isSelectedState;
        private Tween _notiTween;
        private Tween _iconShakeTween;
        private Vector2 _notiBasePos;
        private bool _notiBaseCached;

        public TabType Type => _type;
        public bool IsComingSoon => _isComingSoon;

        public void SetRightDividerVisible(bool visible)
        {
            if (_rightDivider != null && _rightDivider.activeSelf != visible)
                _rightDivider.SetActive(visible);
        }

        public void Bind(TabManager manager)
        {
            _tabManager = manager;
            if (_unlockFeature == null)
                _unlockFeature = GetComponent<UnlockFeature>();
            if (_unlockFeature != null)
                _unlockFeature.SetLockedPopup(manager != null ? manager.LockedFeaturePopup : null);
            EnsureLayoutRefs();
            CacheVisualBase();
            if (_button != null)
            {
                _button.onClick.RemoveAllListeners();
                _button.onClick.AddListener(OnClick);
            }
            if (_comingSoonTooltip == null)
            {
                for (var i = 0; i < transform.childCount; i++)
                {
                    var child = transform.GetChild(i);
                    var childName = child.name;
                    if (childName != "TitleCommingsoon" &&
                        childName != "Title_CommingSoon" &&
                        childName != "TitleCommingSoon" &&
                        childName != "CommingSoonTooltip" &&
                        childName != "ComingSoonTooltip") continue;
                    _comingSoonTooltip = child.gameObject;
                    break;
                }
            }
            if (_comingSoonTooltip != null)
            {
                _comingSoonTooltip.transform.localScale = Vector3.zero;
                _comingSoonTooltip.SetActive(false);
            }
            SetSelected(false, instant: true);
        }

        // LayoutElement điều khiển bề ngang ô qua flexibleWidth (HorizontalLayoutGroup của BottomTabBar).
        // min/preferred = 0 để bề ngang TỈ LỆ THUẦN theo flexibleWidth, tổng luôn lấp đầy thanh bar.
        private void EnsureLayoutRefs()
        {
            if (_layoutElement == null) _layoutElement = GetComponent<LayoutElement>();
            if (_layoutElement == null)
            {
                Debug.LogError("TabButton: prebuilt LayoutElement is missing.", this);
                return;
            }
            _layoutElement.minWidth = 0f;
            _layoutElement.preferredWidth = 0f;
            if (_barRect == null) _barRect = transform.parent as RectTransform;
        }

        // flexibleWidth thay đổi → bắt HorizontalLayoutGroup tính lại ngay trong frame (Unity gộp nhiều mark thành 1 rebuild).
        private void MarkBarDirty()
        {
            if (_barRect != null) LayoutRebuilder.MarkLayoutForRebuild(_barRect);
        }

        private void CacheVisualBase()
        {
            if (_visualBaseCached || _visualRoot == null) return;
            _visualBasePos = _visualRoot.anchoredPosition;
            if (_icon != null && _icon.transform is RectTransform iconRt)
                _iconBasePos = iconRt.anchoredPosition;
            if (_visualImageRect != null)
            {
                _visualImage = _visualImageRect.GetComponent<Image>();
                _visualImageBaseOffsetMin = _visualImageRect.offsetMin;
                _visualImageBaseOffsetMax = _visualImageRect.offsetMax;
            }
            _visualBaseCached = true;
        }

        private void ApplyFrameHeight(bool selected)
        {
            if (_visualImageRect == null) return;

            _visualImageRect.offsetMin = selected
                ? _visualImageBaseOffsetMin + new Vector2(0f, _selectedFrameBottomInset)
                : _visualImageBaseOffsetMin;
            _visualImageRect.offsetMax = selected
                ? _visualImageBaseOffsetMax + new Vector2(0f, _selectedFrameHeight)
                : _visualImageBaseOffsetMax;
        }

        private void ApplySortingOverride(bool selected)
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("TabButton: prebuilt Canvas is missing.", this);
                return;
            }
            canvas.overrideSorting = true;
            canvas.sortingOrder = selected ? 2 : 1;
        }

        private Sequence _tooltipSequence;

        private void OnClick()
        {
            if (_isComingSoon || (_unlockFeature != null && _unlockFeature.FeatureType == UnlockFeatureType.ComingSoon))
            {
                // Tab bị khóa / Coming Soon → tiếng khóa + tooltip TitleCommingsoon scale animation.
                if (SoundManager.Instance != null) SoundManager.Instance.PlayTabLockedSound();
                ShowComingSoonTooltip();
                return;
            }

            if (_unlockFeature != null && !_unlockFeature.TryUse())
            {
                if (SoundManager.Instance != null) SoundManager.Instance.PlayTabLockedSound();
                return;
            }

            if (_tabManager == null || _tabManager.IsTransitioning) return;
            if (_hasNoti) _tabManager.DismissTabNotification(_type);
            if (_type == TabType.Challenge)
                AnalyticsDailyChallenge.Feature(_tabManager.CurrentUiName, gameObject.name);
            AnalyticsNavigation.Button(
                _tabManager.CurrentUiName,
                _type.ToString().ToLowerInvariant());
            // Chuyển tab Home (#1).
            if (SoundManager.Instance != null) SoundManager.Instance.PlayTabHomeSound();
            _tabManager.SwitchToTab(_type);
        }

        public void SetSelected(bool selected, bool instant = false)
        {
            _isSelectedState = selected;
            ApplyNotiVisual();
            if (_stateTween != null && _stateTween.IsActive()) _stateTween.Kill();
            CacheVisualBase();

            ApplySortingOverride(selected);
            if (_visualImageRect != null)
            {
                var sprite = selected ? _selectedSprite : _unselectedSprite;
                if (_visualImage != null && sprite != null) _visualImage.sprite = sprite;
            }

            EnsureLayoutRefs();
            ApplyFrameHeight(selected);

            // Use width weights to expand the selected tab cell.
            float targetWeight = selected ? _selectedWidthWeight : _normalWidthWeight; 
            float visualTargetY = selected ? _visualBasePos.y + _selectedFrameYOffset : _visualBasePos.y; // Shift selection frame up.
            float iconTargetY = selected ? _iconBasePos.y + _selectedYOffset - _selectedFrameYOffset : _iconBasePos.y; // Shift icon up (accounting for frame shift).
            float labelAlpha = selected ? 1f : 0f; // Show label text when selected, hide otherwise.
            float frameAlpha = selected ? 1f : 0f; // Fade frame bar in/out.

            // Keep the visual root at its original scale so the frame, icon and
            // label preserve their proportions.
            Vector3 visualScale = Vector3.one;
            Vector3 iconScale = Vector3.one * (selected ? _selectedIconScale : _normalIconScale);

            if (instant)
            {
                if (_layoutElement != null) { _layoutElement.flexibleWidth = targetWeight; MarkBarDirty(); }
                if (_visualRoot != null)
                {
                    _visualRoot.localScale = visualScale;
                    _visualRoot.anchoredPosition = new Vector2(_visualBasePos.x, visualTargetY);
                }
                if (_icon != null)
                {
                    _icon.transform.localScale = iconScale;
                    if (_icon.transform is RectTransform iconRt)
                        iconRt.anchoredPosition = new Vector2(_iconBasePos.x, iconTargetY);
                }
                if (_visualImage != null)
                {
                    var col = _visualImage.color;
                    col.a = frameAlpha;
                    _visualImage.color = col;
                }
                if (_labelGroup != null)
                {
                    _labelGroup.alpha = labelAlpha;
                }
                return;
            }

            var seq = DOTween.Sequence();
            if (_layoutElement != null)
                seq.Join(DOTween.To(() => _layoutElement.flexibleWidth,
                    v => { _layoutElement.flexibleWidth = v; MarkBarDirty(); },
                    targetWeight, _stateTweenDuration).SetEase(Ease.OutCubic));
            if (_visualRoot != null)
            {
                seq.Join(_visualRoot.DOScale(visualScale, _stateTweenDuration).SetEase(Ease.OutCubic));
                seq.Join(_visualRoot.DOAnchorPosY(visualTargetY, _stateTweenDuration).SetEase(Ease.OutCubic));
            }
            if (_icon != null)
            {
                seq.Join(_icon.transform.DOScale(iconScale, _stateTweenDuration).SetEase(Ease.OutCubic));
                if (_icon.transform is RectTransform iconRt)
                    seq.Join(iconRt.DOAnchorPosY(iconTargetY, _stateTweenDuration).SetEase(Ease.OutCubic));
            }
            if (_visualImage != null)
            {
                seq.Join(_visualImage.DOFade(frameAlpha, _stateTweenDuration).SetEase(Ease.OutCubic));
            }
            if (_labelGroup != null)
            {
                seq.Join(_labelGroup.DOFade(labelAlpha, _stateTweenDuration).SetEase(Ease.Linear));
            }
            _stateTween = seq;
        }

        private void ShowComingSoonTooltip()
        {
            if (_comingSoonTooltip == null) return;

            CancelInvoke(nameof(HideTooltip));

            if (_tooltipSequence != null)
            {
                _tooltipSequence.Kill();
                _tooltipSequence = null;
            }

            _comingSoonTooltip.transform.localScale = Vector3.zero;
            _comingSoonTooltip.SetActive(true);

            _tooltipSequence = DOTween.Sequence().SetUpdate(true);
            _tooltipSequence.Append(_comingSoonTooltip.transform.DOScale(Vector3.one, 0.25f).SetEase(Ease.OutBack));
            _tooltipSequence.AppendInterval(Mathf.Max(1.0f, _tooltipDuration));
            _tooltipSequence.Append(_comingSoonTooltip.transform.DOScale(Vector3.zero, 0.2f).SetEase(Ease.InBack));
            _tooltipSequence.OnComplete(() =>
            {
                _comingSoonTooltip.SetActive(false);
                _tooltipSequence = null;
            });
        }

        private void HideTooltip()
        {
            if (_tooltipSequence != null)
            {
                _tooltipSequence.Kill();
                _tooltipSequence = null;
            }
            if (_comingSoonTooltip != null)
            {
                _comingSoonTooltip.transform.localScale = Vector3.zero;
                _comingSoonTooltip.SetActive(false);
            }
        }

        // Chấm đỏ noti trên tab đáy (vd: DailyQuest có phần thưởng chờ nhận).
        // Bật → chấm đỏ nhún nhẹ lên-xuống; icon lắc nhẹ định kỳ (chỉ khi tab CHƯA được chọn).
        public void SetNotification(bool hasNotification)
        {
            _hasNoti = hasNotification;
            ApplyNotiVisual();
        }

        // Chấm đỏ chỉ hiện khi còn thông báo chưa được người chơi xem.
        // TabManager chịu trách nhiệm dismiss khi click và chỉ bật lại ở lượt thông báo mới.
        private void ApplyNotiVisual()
        {
            bool show = _hasNoti && (!_isSelectedState || _showNotificationWhenSelected);
            if (_badgeNoti != null)
            {
                _badgeNoti.SetActive(show);
                if (show) StartNotiBob();
                else StopNotiBob();
            }
            UpdateIconShake();
        }

        private void StartNotiBob()
        {
            if (_badgeNoti == null) return;
            if (_badgeNoti.transform is not RectTransform rt) return;
            if (!_notiBaseCached) { _notiBasePos = rt.anchoredPosition; _notiBaseCached = true; }
            rt.anchoredPosition = _notiBasePos;
            _notiTween?.Kill();
            _notiTween = rt.DOAnchorPosY(_notiBasePos.y + _notiBobAmplitude, Mathf.Max(0.05f, _notiBobDuration))
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }

        private void StopNotiBob()
        {
            if (_notiTween != null) { _notiTween.Kill(); _notiTween = null; }
            if (_notiBaseCached && _badgeNoti != null && _badgeNoti.transform is RectTransform rt)
                rt.anchoredPosition = _notiBasePos;
        }

        // Lắc icon định kỳ khi tab có noti VÀ chưa được chọn. Khi chọn → ngừng lắc.
        private void UpdateIconShake()
        {
            if (_hasNoti && !_isSelectedState) StartIconShake();
            else StopIconShake();
        }

        private void StartIconShake()
        {
            if (_icon == null) return;
            CacheVisualBase();
            if (_iconShakeTween != null && _iconShakeTween.IsActive()) return;
            if (_icon.transform is not RectTransform iconRt) return;
            _iconShakeTween = DOTween.Sequence()
                .SetUpdate(true)
                .SetLoops(-1)
                .AppendInterval(Mathf.Max(0.1f, _iconShakeInterval))
                .Append(iconRt.DOShakeAnchorPos(0.5f, new Vector2(_iconShakeStrength, 0f), 10, 90f, false, false))
                .AppendCallback(() => { if (iconRt != null) iconRt.anchoredPosition = _iconBasePos; });
        }

        private void StopIconShake()
        {
            if (_iconShakeTween != null) { _iconShakeTween.Kill(); _iconShakeTween = null; }
            if (_icon == null || !_visualBaseCached) return;
            if (_icon.transform is not RectTransform iconRt) return;

            // Shake chỉ làm lệch theo X. Kill giữa chừng lúc click VÀO tab từng làm icon kẹt lệch X
            // vĩnh viễn vì SetSelected chỉ tween Y → luôn trả X về gốc bất kể trạng thái chọn;
            // Y giữ nguyên cho tween chọn/bỏ chọn của SetSelected xử lý (khi chọn icon được nâng lên).
            iconRt.anchoredPosition = _isSelectedState
                ? new Vector2(_iconBasePos.x, iconRt.anchoredPosition.y)
                : _iconBasePos;
        }

        private void OnDisable()
        {
            if (_notiTween != null) { _notiTween.Kill(); _notiTween = null; }
            if (_iconShakeTween != null) { _iconShakeTween.Kill(); _iconShakeTween = null; }
            if (_tooltipSequence != null) { _tooltipSequence.Kill(); _tooltipSequence = null; }
        }
    }
}
