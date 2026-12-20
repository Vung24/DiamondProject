using System;
using System.Collections.Generic;
using DG.Tweening;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    // Owns drag state, snapping, programmatic scrolling and focus scaling.
    internal sealed class CampaignScrollNavigator
    {
        private readonly ScrollRect _scrollRect;
        private readonly RectTransform _content;
        private readonly Func<int, Vector2> _getPosition;
        private readonly Action _requestUpdate;
        private readonly float _snapVelocityThreshold;
        private readonly float _snapDuration;
        private readonly float _focusedNodeScale;

        private ScrollDragDetector _dragDetector;
        private bool _isDragging;
        private bool _isSnapping;
        private int _lastCenterLevel = -1;

        public bool RequiresTick =>
            _isDragging ||
            _isSnapping ||
            (_scrollRect != null && _scrollRect.velocity.sqrMagnitude > 0.01f);

        public CampaignScrollNavigator(
            ScrollRect scrollRect,
            RectTransform content,
            Func<int, Vector2> getPosition,
            Action requestUpdate,
            float snapVelocityThreshold,
            float snapDuration,
            float focusedNodeScale)
        {
            _scrollRect = scrollRect;
            _content = content;
            _getPosition = getPosition;
            _requestUpdate = requestUpdate;
            _snapVelocityThreshold = Mathf.Max(0f, snapVelocityThreshold);
            _snapDuration = Mathf.Max(0.05f, snapDuration);
            _focusedNodeScale = Mathf.Clamp(focusedNodeScale, 1f, 1.6f);

            BindDragDetector();
        }

        public void Tick(
            IReadOnlyDictionary<int, LevelNode> activeNodes,
            int firstVisibleLevel,
            int totalLevels,
            float viewportHeight,
            float effectiveBottomPadding,
            float contentHeight,
            float nodeSpacingY,
            Action<int> onCenterLevelChanged)
        {
            if (_content == null || viewportHeight <= 0f || totalLevels <= 0) return;

            UpdateCenterLevel(
                firstVisibleLevel,
                totalLevels,
                viewportHeight,
                effectiveBottomPadding,
                contentHeight,
                nodeSpacingY,
                onCenterLevelChanged);

            UpdateDynamicScaling(
                activeNodes,
                viewportHeight,
                effectiveBottomPadding,
                nodeSpacingY);

            TryStartSnap(
                firstVisibleLevel,
                totalLevels,
                viewportHeight,
                effectiveBottomPadding,
                contentHeight,
                nodeSpacingY);
        }

        public void ScrollToLevel(
            int levelNumber,
            float duration,
            float viewportHeight,
            float effectiveBottomPadding,
            float contentHeight,
            Action onComplete)
        {
            if (_scrollRect == null || _content == null) return;

            float targetContentY = GetTargetContentY(
                levelNumber,
                viewportHeight,
                effectiveBottomPadding,
                contentHeight);

            _scrollRect.velocity = Vector2.zero;

            if (duration <= 0f)
            {
                _isSnapping = false;
                _content.anchoredPosition = new Vector2(
                    _content.anchoredPosition.x,
                    targetContentY);
                _requestUpdate?.Invoke();
                onComplete?.Invoke();
                return;
            }

            _isSnapping = true;
            _content.DOKill();
            _content.DOAnchorPosY(targetContentY, duration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(UpdateType.Late, true)
                .OnUpdate(() => _requestUpdate?.Invoke())
                .OnComplete(() =>
                {
                    _isSnapping = false;
                    _requestUpdate?.Invoke();
                    onComplete?.Invoke();
                });
        }

        public void RefreshScaling(
            IReadOnlyDictionary<int, LevelNode> activeNodes,
            float viewportHeight,
            float effectiveBottomPadding,
            float nodeSpacingY)
        {
            if (_content == null || viewportHeight <= 0f) return;

            UpdateDynamicScaling(
                activeNodes,
                viewportHeight,
                effectiveBottomPadding,
                nodeSpacingY);
        }

        public void Dispose()
        {
            if (_dragDetector != null)
            {
                _dragDetector.OnBeginDragEvent = null;
                _dragDetector.OnEndDragEvent = null;
            }

            if (_content != null) _content.DOKill();
        }

        private void BindDragDetector()
        {
            if (_scrollRect == null) return;

            _dragDetector = _scrollRect.GetComponent<ScrollDragDetector>();
            if (_dragDetector == null)
            {
                Debug.LogError("CampaignScrollNavigator: ScrollRect is missing its prebuilt ScrollDragDetector.", _scrollRect);
                return;
            }

            _dragDetector.OnBeginDragEvent = () =>
            {
                _isDragging = true;
                _isSnapping = false;
                if (_content != null) _content.DOKill();
                _requestUpdate?.Invoke();
            };
            _dragDetector.OnEndDragEvent = () =>
            {
                _isDragging = false;
                _requestUpdate?.Invoke();
            };
        }

        private void UpdateCenterLevel(
            int firstVisibleLevel,
            int totalLevels,
            float viewportHeight,
            float effectiveBottomPadding,
            float contentHeight,
            float nodeSpacingY,
            Action<int> onCenterLevelChanged)
        {
            int centerLevel = GetCenterLevel(
                firstVisibleLevel,
                totalLevels,
                viewportHeight,
                effectiveBottomPadding,
                contentHeight,
                nodeSpacingY);

            if (centerLevel == _lastCenterLevel) return;

            _lastCenterLevel = centerLevel;
            onCenterLevelChanged?.Invoke(centerLevel);
        }

        private int GetCenterLevel(
            int firstVisibleLevel,
            int totalLevels,
            float viewportHeight,
            float effectiveBottomPadding,
            float contentHeight,
            float nodeSpacingY)
        {
            float contentY = _content.anchoredPosition.y;
            float focusLocalY = -contentY - viewportHeight + effectiveBottomPadding;
            float rawIndex =
                (focusLocalY + contentHeight - effectiveBottomPadding) / nodeSpacingY;

            return Mathf.Clamp(
                firstVisibleLevel + Mathf.RoundToInt(rawIndex),
                firstVisibleLevel,
                totalLevels);
        }

        private void UpdateDynamicScaling(
            IReadOnlyDictionary<int, LevelNode> activeNodes,
            float viewportHeight,
            float effectiveBottomPadding,
            float nodeSpacingY)
        {
            if (activeNodes == null) return;

            foreach (var pair in activeNodes)
            {
                LevelNode node = pair.Value;
                if (node == null) continue;

                // Only the level currently available to play is scaled up.
                // Scrolling must not make another node look like the active level.
                float scale = node.State == LevelState.Current
                    ? LevelNode.PlayableScale
                    : 1f;

                node.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private void TryStartSnap(
            int firstVisibleLevel,
            int totalLevels,
            float viewportHeight,
            float effectiveBottomPadding,
            float contentHeight,
            float nodeSpacingY)
        {
            if (_scrollRect == null || _isDragging || _isSnapping) return;
            if (Mathf.Abs(_scrollRect.velocity.y) >= _snapVelocityThreshold) return;

            float contentY = _content.anchoredPosition.y;
            int closestLevel = GetCenterLevel(
                firstVisibleLevel,
                totalLevels,
                viewportHeight,
                effectiveBottomPadding,
                contentHeight,
                nodeSpacingY);

            float targetContentY = GetTargetContentY(
                closestLevel,
                viewportHeight,
                effectiveBottomPadding,
                contentHeight);

            if (Mathf.Abs(contentY - targetContentY) > 2f)
            {
                SnapToLevel(
                    closestLevel,
                    viewportHeight,
                    effectiveBottomPadding,
                    contentHeight);
            }
        }

        private void SnapToLevel(
            int levelNumber,
            float viewportHeight,
            float effectiveBottomPadding,
            float contentHeight)
        {
            _isSnapping = true;
            _scrollRect.velocity = Vector2.zero;

            float targetContentY = GetTargetContentY(
                levelNumber,
                viewportHeight,
                effectiveBottomPadding,
                contentHeight);

            _content.DOKill();
            _content.DOAnchorPosY(targetContentY, _snapDuration)
                .SetEase(Ease.InOutSine)
                .SetUpdate(UpdateType.Late, true)
                .OnUpdate(() => _requestUpdate?.Invoke())
                .OnComplete(() =>
                {
                    _isSnapping = false;
                    _requestUpdate?.Invoke();
                });
        }

        private float GetTargetContentY(
            int levelNumber,
            float viewportHeight,
            float effectiveBottomPadding,
            float contentHeight)
        {
            Vector2 targetPosition =
                _getPosition != null ? _getPosition(levelNumber) : Vector2.zero;
            float targetContentY =
                -targetPosition.y - viewportHeight + effectiveBottomPadding;
            float maxContentY = Mathf.Max(0f, contentHeight - viewportHeight);
            return Mathf.Clamp(targetContentY, 0f, maxContentY);
        }
    }
}
