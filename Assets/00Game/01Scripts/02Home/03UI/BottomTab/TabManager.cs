using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using DongA.Events;
using DongA.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public class TabManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RectTransform _contentContainer;
        [SerializeField] private List<BasePanel> _panels = new List<BasePanel>();
        [SerializeField] private List<TabButton> _tabButtons = new List<TabButton>();

        [Header("Animation")]
        [SerializeField] private float _slideDuration = 0.35f;

        [Header("Default")]
        [SerializeField] private TabType _defaultTab = TabType.Home;

        private static TabType _lastActiveTab = TabType.Home;
        private static bool _hasLastActiveTab;

        public static TabType LastActiveTab
        {
            get => _lastActiveTab;
            set
            {
                _lastActiveTab = value;
                _hasLastActiveTab = true;
            }
        }

        public bool IsTransitioning { get; private set; }
        public string CurrentUiName => _currentPanel != null
            ? _currentPanel.Type.ToString().ToLowerInvariant()
            : "home";
        public CommingSoonRight LockedFeaturePopup { get; private set; }

        private BasePanel _currentPanel;
        private TabType _currentTabType;
        private readonly Dictionary<TabType, BasePanel> _panelByType = new Dictionary<TabType, BasePanel>();
        private readonly Dictionary<TabType, int> _visualOrderByType = new Dictionary<TabType, int>();
        private readonly List<TabButton> _orderedTabButtons = new List<TabButton>();
        private readonly Dictionary<TabType, bool> _notificationSourceStates = new Dictionary<TabType, bool>();
        private readonly HashSet<TabType> _dismissedNotifications = new HashSet<TabType>();
        private Coroutine _slideRoutine;
        private float _panelWidth;
        private float _nextShopBadgeRefreshTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _lastActiveTab = TabType.Home;
            _hasLastActiveTab = false;
        }

        private void Awake()
        {
            for (int i = 0; i < _panels.Count; i++)
            {
                var panel = _panels[i];
                if (panel == null) continue;
                _panelByType[panel.Type] = panel;
                if (panel is CommingSoonRight comingSoonPopup)
                    LockedFeaturePopup = comingSoonPopup;
                panel.OnInit();
                panel.gameObject.SetActive(panel.KeepAliveWhenHidden);
                if (panel.KeepAliveWhenHidden && panel.transform is RectTransform keepAliveRect)
                    keepAliveRect.anchoredPosition = new Vector2(Screen.width + 64f, 0f);
            }

            for (int i = 0; i < _tabButtons.Count; i++)
            {
                var tabButton = _tabButtons[i];
                if (tabButton == null) continue;
                tabButton.Bind(this);

                _visualOrderByType[tabButton.Type] = tabButton.transform.GetSiblingIndex();
                _orderedTabButtons.Add(tabButton);
            }

            _orderedTabButtons.Sort((left, right) =>
                left.transform.GetSiblingIndex().CompareTo(right.transform.GetSiblingIndex()));
        }

        private void OnEnable()
        {
            UIEvent.OnRequestSwitchTab += HandleSwitchTabRequest;
            RewardedCoinShopItem.AvailabilityChanged += RefreshShopNotification;
            ChallengeManager.OnProgressUpdated += RefreshChallengeNotification;
        }

        private void OnDisable()
        {
            UIEvent.OnRequestSwitchTab -= HandleSwitchTabRequest;
            RewardedCoinShopItem.AvailabilityChanged -= RefreshShopNotification;
            ChallengeManager.OnProgressUpdated -= RefreshChallengeNotification;
        }

        private void HandleSwitchTabRequest(TabType target) => SwitchToTab(target);

        private void Start()
        {
            // Banner belongs to the Home scene and remains visible while switching tabs.
            AdsUtils.ShowBanner();

            if (_contentContainer != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentContainer);
            CachePanelWidth();
            ParkAllPanelsOffScreen();
            
            TabType initialTab =
                _hasLastActiveTab && _panelByType.ContainsKey(_lastActiveTab)
                ? _lastActiveTab
                : _defaultTab;
            LastActiveTab = initialTab;
            // Ensure initial panel is active before starting
            if (_panelByType.TryGetValue(initialTab, out var defaultPanel) && defaultPanel != null)
            {
                defaultPanel.gameObject.SetActive(true);
            }
            SwitchToTabInternal(initialTab, instant: true);
            RefreshShopNotification();
            RefreshChallengeNotification();
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextShopBadgeRefreshTime) return;
            _nextShopBadgeRefreshTime = Time.unscaledTime + 1f;
            RefreshShopNotification();
        }

        private void RefreshShopNotification()
        {
            SetTabNotification(TabType.Shop, RewardedCoinShopItem.IsClaimAvailable);
        }

        private void RefreshChallengeNotification()
        {
            ChallengeManager manager = ChallengeManager.Instance;
            bool canClaim = manager != null &&
                            manager.HasClaimableMilestone(System.DateTime.Today);
            SetTabNotification(TabType.Challenge, canClaim);
        }

        private void OnDestroy()
        {
            AdsUtils.HideBanner();
        }

        private void ParkAllPanelsOffScreen()
        {
            float parkX = _panelWidth + 64f;
            for (int i = 0; i < _panels.Count; i++)
            {
                var panel = _panels[i];
                if (panel == null) continue;
                var rt = panel.transform as RectTransform;
                if (rt == null) continue;
                rt.anchoredPosition = new Vector2(parkX, 0f);
            }
        }

        private void CachePanelWidth()
        {
            float width = 0f;
            if (_contentContainer != null) width = _contentContainer.rect.width;
            if (width <= 0f)
            {
                var canvas = GetComponentInParent<Canvas>();
                if (canvas != null)
                {
                    var canvasRt = canvas.transform as RectTransform;
                    if (canvasRt != null) width = canvasRt.rect.width;
                }
            }
            if (width <= 0f) width = Screen.width;
            _panelWidth = Mathf.Round(width);
        }

        public void SwitchToTab(TabType target) => SwitchToTabInternal(target, instant: false);

        private void SwitchToTabInternal(TabType target, bool instant)
        {
            if (!instant && IsTransitioning) return;
            if (target == _currentTabType && _currentPanel != null) return;
            if (!_panelByType.TryGetValue(target, out var nextPanel) || nextPanel == null) return;
            LastActiveTab = target;

            // Đổi tab thật (đã qua guard same-tab) và có tab trước đó → đóng popup đang mở trên Home (vd Profile).
            // Bỏ qua lần set tab mặc định đầu tiên (_currentPanel == null) vì lúc đó chưa có popup nào.
            if (_currentPanel != null) UIEvent.OnHomeTabChanged?.Invoke();

            UpdateTabButtonStates(target);
            CachePanelWidth();
            float width = _panelWidth;

            var inRt = nextPanel.transform as RectTransform;
            var outRt = _currentPanel != null ? _currentPanel.transform as RectTransform : null;

            if (instant || _currentPanel == null)
            {
                StopSlide();
                if (_currentPanel != null && _currentPanel != nextPanel)
                {
                    if (outRt != null) outRt.anchoredPosition = new Vector2(width + 64f, 0f);
                    _currentPanel.OnHide();
                    HidePanel(_currentPanel);
                }
                if (inRt != null) inRt.anchoredPosition = Vector2.zero;
                _currentPanel = nextPanel;
                _currentTabType = target;
                nextPanel.gameObject.SetActive(true); // Activate current panel
                nextPanel.OnShow();
                IsTransitioning = false;
                return;
            }

            // Move according to the actual left-to-right order of the bottom buttons.
            // TabType numeric values do not match that order in the Home scene.
            int currentOrder = GetVisualOrder(_currentTabType);
            int targetOrder = GetVisualOrder(target);
            float dir = targetOrder > currentOrder ? 1f : -1f;

            var outgoing = _currentPanel;
            _currentPanel = nextPanel;
            _currentTabType = target;

            nextPanel.gameObject.SetActive(true); // Activate the incoming panel before transition
            nextPanel.OnShow();
            StopSlide();
            _slideRoutine = StartCoroutine(SlideRoutine(outRt, inRt, dir * width, outgoing));
        }

        private void StopSlide()
        {
            if (_slideRoutine != null)
            {
                StopCoroutine(_slideRoutine);
                _slideRoutine = null;
            }
        }

        private int GetVisualOrder(TabType type)
        {
            return _visualOrderByType.TryGetValue(type, out int order)
                ? order
                : (int)type;
        }

        // Manual lerp instead of DOTween — predictable single-source-of-truth for both rect positions every frame.
        private IEnumerator SlideRoutine(RectTransform outRt, RectTransform inRt, float incomingStartX, BasePanel outgoing)
        {
            IsTransitioning = true;

            Vector2 outStart = Vector2.zero;
            Vector2 outEnd = new Vector2(-incomingStartX, 0f);
            Vector2 inStart = new Vector2(incomingStartX, 0f);
            Vector2 inEnd = Vector2.zero;

            if (outRt != null) outRt.anchoredPosition = outStart;
            if (inRt != null)
            {
                inRt.gameObject.SetActive(true); // Ensure incoming is active
                inRt.anchoredPosition = inStart;
            }

            float elapsed = 0f;
            float duration = Mathf.Max(0.01f, _slideDuration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = EaseInOutCubic(t);
                if (outRt != null) outRt.anchoredPosition = Vector2.LerpUnclamped(outStart, outEnd, eased);
                if (inRt != null) inRt.anchoredPosition = Vector2.LerpUnclamped(inStart, inEnd, eased);
                yield return null;
            }

            if (outRt != null)
            {
                outRt.anchoredPosition = outEnd;
                HidePanel(outgoing);
            }
            if (inRt != null) inRt.anchoredPosition = inEnd;
            if (outgoing != null) outgoing.OnHide();

            IsTransitioning = false;
            _slideRoutine = null;
        }

        private static void HidePanel(BasePanel panel)
        {
            if (panel != null && !panel.KeepAliveWhenHidden)
                panel.gameObject.SetActive(false);
        }


        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }

        // Bật/tắt badge noti cho tab theo loại (panel gọi tới, vd DailyQuest có phần thưởng chờ nhận).
        public void SetTabNotification(TabType type, bool on)
        {
            bool wasOn = _notificationSourceStates.TryGetValue(type, out bool previous) && previous;
            _notificationSourceStates[type] = on;

            // Nguồn tắt rồi bật lại nghĩa là có một lượt notification mới.
            if (!on || !wasOn)
                _dismissedNotifications.Remove(type);

            ApplyTabNotification(type, on && !_dismissedNotifications.Contains(type));
        }

        public void DismissTabNotification(TabType type)
        {
            // Challenge badge represents an unclaimed reward, so opening the tab
            // must not dismiss it. Claiming the reward turns its source off.
            if (type == TabType.Challenge) return;

            if (!_notificationSourceStates.TryGetValue(type, out bool sourceIsOn) || !sourceIsOn)
                return;

            _dismissedNotifications.Add(type);
            ApplyTabNotification(type, false);
        }

        private void ApplyTabNotification(TabType type, bool on)
        {
            for (int i = 0; i < _tabButtons.Count; i++)
            {
                var tabButton = _tabButtons[i];
                if (tabButton == null) continue;
                if (tabButton.Type == type)
                {
                    tabButton.SetNotification(on);
                    return;
                }
            }
        }

        private void UpdateTabButtonStates(TabType selected)
        {
            for (int i = 0; i < _tabButtons.Count; i++)
            {
                var tabButton = _tabButtons[i];
                if (tabButton == null) continue;
                tabButton.SetSelected(tabButton.Type == selected);
            }

            // A divider represents the single gap between this tab and the next
            // visual tab. Hide both gaps touching the selected tab.
            for (int i = 0; i < _orderedTabButtons.Count; i++)
            {
                bool hasTabOnRight = i + 1 < _orderedTabButtons.Count;
                bool touchesSelected = _orderedTabButtons[i].Type == selected ||
                    (hasTabOnRight && _orderedTabButtons[i + 1].Type == selected);

                _orderedTabButtons[i].SetRightDividerVisible(hasTabOnRight && !touchesSelected);
            }
        }
    }
}
