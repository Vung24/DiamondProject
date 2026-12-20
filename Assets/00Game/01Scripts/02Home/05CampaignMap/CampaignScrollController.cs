using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DongA.GameDatas;

namespace DongA.UI
{
    [DefaultExecutionOrder(100)]
    public class CampaignScrollController : MonoBehaviour
    {
        [Header("Scroll References")]
        [SerializeField] private ScrollRect _scrollRect;
        [SerializeField] private RectTransform _viewport;
        [SerializeField] private RectTransform _content;
        [SerializeField] private LevelNodePool _nodePool;

        [Header("Layout Settings")]
        [SerializeField] private float _nodeSpacingY = 650f;
        [SerializeField] private float _bottomPadding = 250f;
        [SerializeField] private float _topPadding = 250f;
        
        // Horizontal offset pattern to create a winding path (flat list in this case)
        [SerializeField] private float[] _horizontalOffsets = new float[] { 0f };

        [Header("Node Connector Settings")]
        [SerializeField] private RectTransform _connectorPrefab;
        [SerializeField, Min(0f)] private float _connectorEndInset = 240f;
        [SerializeField] private float _connectorOffsetTowardNextNode = 30f;

        [Header("Snap Settings")]
        [SerializeField, Min(0f)] private float _snapVelocityThreshold = 20f;
        [SerializeField, Min(0.05f)] private float _snapDuration = 0.3f;
        [SerializeField, Range(1f, 1.6f)] private float _focusedNodeScale = 1.3f;

        [Header("Visible Node Limit")]
        [SerializeField, Min(1)] private int _maxVisibleNodeCount = 5;

        // Bắn khi level ở giữa viewport đổi (lúc cuộn/snap) -> nút PLAY bám theo.
        public Action<int> OnCenterLevelChanged;

        private int _totalLevels;
        private int _firstVisibleLevel = 1;
        private int _lastVisibleLevel = 1;
        private Func<int, LevelState> _getStateCallback;
        private Action<int> _onNodeClickedCallback;
        private LevelDatabaseSO _levelDatabase;
        private readonly Dictionary<int, LevelNode> _activeNodes = new Dictionary<int, LevelNode>();
        private readonly List<int> _keysToRecycle = new List<int>();

        private float _viewportHeight;
        private float _contentHeight;
        private float _effectiveBottomPadding;
        private int _minVisibleIndex = -1;
        private int _maxVisibleIndex = -1;

        private CampaignConnectorController _connectorController;
        private CampaignScrollNavigator _navigator;
        private bool _scrollDirty;

        public void Initialize(
            LevelDatabaseSO db,
            Func<int, LevelState> getState,
            Action<int> onNodeClicked,
            int firstVisibleLevel = 1)
        {
            _levelDatabase = db;
            _totalLevels = db.TotalLevels;
            _firstVisibleLevel = Mathf.Clamp(firstVisibleLevel, 1, Mathf.Max(1, _totalLevels));
            _getStateCallback = getState;
            _onNodeClickedCallback = onNodeClicked;

            _viewportHeight = _viewport != null ? _viewport.rect.height : 800f;
            RebuildContentLayout();

            if (_scrollRect != null)
            {
                _scrollRect.onValueChanged.RemoveListener(OnScroll);
                _scrollRect.onValueChanged.AddListener(OnScroll);
            }

            if (_connectorController == null)
            {
                _connectorController = new CampaignConnectorController(
                    _content,
                    _connectorPrefab,
                    _connectorEndInset,
                    _connectorOffsetTowardNextNode,
                    GetPositionForLevel,
                    GetActiveNode);
            }
            else
            {
                _connectorController.Reset();
            }

            _navigator?.Dispose();
            _navigator = new CampaignScrollNavigator(
                _scrollRect,
                _content,
                GetPositionForLevel,
                MarkScrollDirty,
                _snapVelocityThreshold,
                _snapDuration,
                _focusedNodeScale);

            UpdateVisibleNodes(forceRefresh: true);
            RefreshNodeScaling();
            MarkScrollDirty();
        }

        private void OnScroll(Vector2 _) => MarkScrollDirty();

        private void MarkScrollDirty() => _scrollDirty = true;

        private void OnRectTransformDimensionsChange()
        {
            if (_levelDatabase == null || _viewport == null) return;

            float viewportHeight = _viewport.rect.height;
            if (Mathf.Approximately(viewportHeight, _viewportHeight)) return;

            _viewportHeight = viewportHeight;
            _minVisibleIndex = -1;
            _maxVisibleIndex = -1;
            RebuildContentLayout();
            MarkScrollDirty();
        }

        public Vector2 GetPositionForLevel(int levelNumber)
        {
            int relativeIndex = Mathf.Max(0, levelNumber - _firstVisibleLevel);
            // The current level is the bottom-most node; completed levels are outside the content.
            float y = -_contentHeight + _effectiveBottomPadding + relativeIndex * _nodeSpacingY;
            float xOffset = 0f;
            if (_horizontalOffsets != null && _horizontalOffsets.Length > 0)
            {
                xOffset = _horizontalOffsets[(levelNumber - 1) % _horizontalOffsets.Length];
            }
            return new Vector2(xOffset, y);
        }

        public void SetFirstVisibleLevel(int levelNumber)
        {
            int clampedLevel = Mathf.Clamp(levelNumber, 1, Mathf.Max(1, _totalLevels));
            if (_firstVisibleLevel == clampedLevel) return;

            _firstVisibleLevel = clampedLevel;
            _minVisibleIndex = -1;
            _maxVisibleIndex = -1;
            RebuildContentLayout();
            UpdateVisibleNodes(forceRefresh: true);
            RefreshNodeScaling();
            MarkScrollDirty();
        }

        private void RebuildContentLayout()
        {
            int maxVisibleCount = Mathf.Max(1, _maxVisibleNodeCount);
            _lastVisibleLevel = Mathf.Min(
                _totalLevels,
                _firstVisibleLevel + maxVisibleCount - 1);
            int visibleLevelCount = Mathf.Max(1, _lastVisibleLevel - _firstVisibleLevel + 1);
            _effectiveBottomPadding = Mathf.Max(0f, _bottomPadding);
            _contentHeight = Mathf.Max(
                _viewportHeight,
                _effectiveBottomPadding +
                (visibleLevelCount - 1) * _nodeSpacingY +
                _topPadding);

            if (_content == null) return;

            _content.anchorMin = new Vector2(0.5f, 1f);
            _content.anchorMax = new Vector2(0.5f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.sizeDelta = new Vector2(_content.sizeDelta.x, _contentHeight);
            float maxContentY = Mathf.Max(0f, _contentHeight - _viewportHeight);
            _content.anchoredPosition = new Vector2(
                _content.anchoredPosition.x,
                Mathf.Clamp(_content.anchoredPosition.y, 0f, maxContentY));

            foreach (var pair in _activeNodes)
            {
                if (pair.Value != null)
                    pair.Value.RectTransform.anchoredPosition = GetPositionForLevel(pair.Key);
            }
        }

        public void UpdateVisibleNodes(bool forceRefresh)
        {
            if (_levelDatabase == null || _content == null || _nodePool == null) return;

            // Viewport bounds in content local coordinates
            float contentY = _content.anchoredPosition.y; // goes from 0 (scrolled to top) to contentHeight - viewportHeight (scrolled to bottom)
            
            // Top of viewport in content Y coordinate: -contentY
            // Bottom of viewport in content Y coordinate: -contentY - viewportHeight
            float minY = -contentY - _viewportHeight;
            float maxY = -contentY;

            // Buffer range to load extra nodes off-screen for smooth scroll
            float buffer = 500f;
            minY -= buffer;
            maxY += buffer;

            // Calculate min/max level index that falls in this range
            // y = -contentHeight + bottomPadding + index * spacing
            // index = (y + contentHeight - bottomPadding) / spacing
            int calculatedMin = _firstVisibleLevel +
                Mathf.FloorToInt((minY + _contentHeight - _effectiveBottomPadding) / _nodeSpacingY);
            int calculatedMax = _firstVisibleLevel +
                Mathf.CeilToInt((maxY + _contentHeight - _effectiveBottomPadding) / _nodeSpacingY);

            // Nodes after the fifth one still exist just outside the capped
            // ScrollRect content. Elastic overscroll can briefly reveal them,
            // but the content bounds prevent scrolling to them permanently.
            calculatedMin = Mathf.Clamp(calculatedMin, _firstVisibleLevel, _totalLevels);
            calculatedMax = Mathf.Clamp(calculatedMax, _firstVisibleLevel, _totalLevels);

            if (!forceRefresh && calculatedMin == _minVisibleIndex && calculatedMax == _maxVisibleIndex)
            {
                return;
            }

            _minVisibleIndex = calculatedMin;
            _maxVisibleIndex = calculatedMax;

            // Recycle nodes no longer in viewport
            _keysToRecycle.Clear();
            foreach (var kvp in _activeNodes)
            {
                int lvlNum = kvp.Key;
                if (lvlNum < _minVisibleIndex || lvlNum > _maxVisibleIndex)
                {
                    _keysToRecycle.Add(lvlNum);
                }
            }

            foreach (int lvlNum in _keysToRecycle)
            {
                _nodePool.ReturnNode(_activeNodes[lvlNum]);
                _activeNodes.Remove(lvlNum);
            }

            // Create/update visible nodes
            for (int i = _minVisibleIndex; i <= _maxVisibleIndex; i++)
            {
                bool isNewNode = false;

                if (!_activeNodes.TryGetValue(i, out var node))
                {
                    node = _nodePool.GetNode();
                    if (node != null)
                    {
                        node.RectTransform.anchoredPosition = GetPositionForLevel(i);
                        _activeNodes[i] = node;
                        isNewNode = true;
                    }
                }

                // Existing nodes already contain the correct level data. Re-running
                // Setup on every virtualization boundary resets their scale to one,
                // which creates a visible pop while dragging between levels.
                if (node != null && (isNewNode || forceRefresh))
                {
                    var state = _getStateCallback(i);
                    var data = _levelDatabase.GetLevelData(i);
                    node.Setup(data, state, _onNodeClickedCallback);
                }
            }

            _connectorController?.UpdateVisible(
                _firstVisibleLevel,
                _minVisibleIndex,
                _maxVisibleIndex,
                _totalLevels);
        }

        private void OnDestroy()
        {
            if (_scrollRect != null)
                _scrollRect.onValueChanged.RemoveListener(OnScroll);
            _navigator?.Dispose();
        }

        public LevelNode GetActiveNode(int levelNumber)
        {
            _activeNodes.TryGetValue(levelNumber, out var node);
            return node;
        }

        public void ScrollToLevel(int levelNumber, float duration, Action onComplete = null)
        {
            int visibleLevel = Mathf.Clamp(levelNumber, _firstVisibleLevel, _lastVisibleLevel);
            _navigator?.ScrollToLevel(
                visibleLevel,
                duration,
                _viewportHeight,
                _effectiveBottomPadding,
                _contentHeight,
                onComplete);
        }

        private void LateUpdate()
        {
            if (!_scrollDirty && !(_navigator?.RequiresTick ?? false)) return;

            _scrollDirty = false;
            UpdateVisibleNodes(forceRefresh: false);
            _navigator?.Tick(
                _activeNodes,
                _firstVisibleLevel,
                _lastVisibleLevel,
                _viewportHeight,
                _effectiveBottomPadding,
                _contentHeight,
                _nodeSpacingY,
                OnCenterLevelChanged);
            _connectorController?.Refresh();
        }

        private void RefreshNodeScaling()
        {
            _navigator?.RefreshScaling(
                _activeNodes,
                _viewportHeight,
                _effectiveBottomPadding,
                _nodeSpacingY);
        }
    }
}
