using System;
using System.Collections.Generic;
using UnityEngine;

namespace DongA.UI
{
    // Owns connector virtualization, pooling and geometry for the campaign map.
    internal sealed class CampaignConnectorController
    {
        private readonly RectTransform _content;
        private readonly RectTransform _connectorPrefab;
        private readonly float _connectorEndInset;
        private readonly float _connectorOffsetTowardNextNode;
        private readonly Func<int, Vector2> _getPosition;
        private readonly Func<int, LevelNode> _getActiveNode;

        private readonly Dictionary<int, RectTransform> _activeConnectors =
            new Dictionary<int, RectTransform>();
        private readonly Queue<RectTransform> _connectorPool = new Queue<RectTransform>();
        private readonly List<int> _keysToRecycle = new List<int>();

        public CampaignConnectorController(
            RectTransform content,
            RectTransform connectorPrefab,
            float connectorEndInset,
            float connectorOffsetTowardNextNode,
            Func<int, Vector2> getPosition,
            Func<int, LevelNode> getActiveNode)
        {
            _content = content;
            _connectorPrefab = connectorPrefab;
            _connectorEndInset = Mathf.Max(0f, connectorEndInset);
            _connectorOffsetTowardNextNode = connectorOffsetTowardNextNode;
            _getPosition = getPosition;
            _getActiveNode = getActiveNode;
        }

        public void UpdateVisible(
            int firstVisibleLevel,
            int minVisibleLevel,
            int maxVisibleLevel,
            int totalLevels)
        {
            int firstConnector = Mathf.Max(firstVisibleLevel, minVisibleLevel - 1);
            int lastConnector = Mathf.Min(totalLevels - 1, maxVisibleLevel);

            _keysToRecycle.Clear();
            foreach (var pair in _activeConnectors)
            {
                if (pair.Key < firstConnector || pair.Key > lastConnector)
                {
                    _keysToRecycle.Add(pair.Key);
                }
            }

            foreach (int levelNumber in _keysToRecycle)
            {
                ReturnConnector(_activeConnectors[levelNumber]);
                _activeConnectors.Remove(levelNumber);
            }

            for (int levelNumber = firstConnector; levelNumber <= lastConnector; levelNumber++)
            {
                if (!_activeConnectors.TryGetValue(levelNumber, out RectTransform connector))
                {
                    connector = GetConnector();
                    if (connector == null) continue;
                    _activeConnectors[levelNumber] = connector;
                }

                PositionConnector(levelNumber, connector);
            }
        }

        public void Refresh()
        {
            foreach (var pair in _activeConnectors)
            {
                PositionConnector(pair.Key, pair.Value);
            }
        }

        public void Reset()
        {
            _keysToRecycle.Clear();
            foreach (var pair in _activeConnectors)
            {
                _keysToRecycle.Add(pair.Key);
            }

            foreach (int levelNumber in _keysToRecycle)
            {
                ReturnConnector(_activeConnectors[levelNumber]);
            }

            _activeConnectors.Clear();
        }

        private RectTransform GetConnector()
        {
            RectTransform connector;
            if (_connectorPool.Count > 0)
            {
                connector = _connectorPool.Dequeue();
                connector.gameObject.SetActive(true);
            }
            else
            {
                if (_connectorPrefab == null || _content == null) return null;
                connector = UnityEngine.Object.Instantiate(_connectorPrefab, _content);
            }

            connector.SetAsLastSibling();
            return connector;
        }

        private void ReturnConnector(RectTransform connector)
        {
            if (connector == null) return;
            connector.gameObject.SetActive(false);
            _connectorPool.Enqueue(connector);
        }

        private void PositionConnector(int levelNumber, RectTransform connector)
        {
            GetConnectorEndpoint(
                levelNumber,
                true,
                out Vector2 from,
                out float fromInset);
            GetConnectorEndpoint(
                levelNumber + 1,
                false,
                out Vector2 to,
                out float toInset);
            PositionConnector(
                connector,
                from,
                fromInset,
                to,
                toInset,
                _connectorOffsetTowardNextNode);
        }

        private void GetConnectorEndpoint(
            int levelNumber,
            bool extendFromUnscaledNode,
            out Vector2 position,
            out float inset)
        {
            position = _getPosition != null ? _getPosition(levelNumber) : Vector2.zero;
            inset = _connectorEndInset;

            LevelNode node = _getActiveNode != null ? _getActiveNode(levelNumber) : null;
            RectTransform rectTransform = node != null ? node.RectTransform : null;
            if (rectTransform == null) return;

            position = rectTransform.anchoredPosition;

            // Keep the original inset at the upper node so the connector stops
            // inside its dark border. Only extend the lower endpoint when that
            // node is no longer using the playable scale.
            if (extendFromUnscaledNode)
            {
                float nodeScale = Mathf.Max(
                    Mathf.Abs(rectTransform.localScale.x),
                    Mathf.Abs(rectTransform.localScale.y));
                inset *= Mathf.Max(0.01f, nodeScale) / LevelNode.PlayableScale;
            }
        }

        private static void PositionConnector(
            RectTransform connector,
            Vector2 from,
            float fromInset,
            Vector2 to,
            float toInset,
            float offsetTowardNextNode)
        {
            if (connector == null) return;

            Vector2 direction = to - from;
            float fullLength = direction.magnitude;
            if (fullLength <= Mathf.Epsilon)
            {
                connector.gameObject.SetActive(false);
                return;
            }

            Vector2 normalizedDirection = direction / fullLength;
            float clampedFromInset = Mathf.Max(0f, fromInset);
            float clampedToInset = Mathf.Max(0f, toInset);
            float totalInset = clampedFromInset + clampedToInset;
            if (totalInset >= fullLength)
            {
                float remainingLength = Mathf.Max(0f, fullLength - 1f);
                float scale = remainingLength / Mathf.Max(totalInset, 1f);
                clampedFromInset *= scale;
                clampedToInset *= scale;
            }

            Vector2 start = from + normalizedDirection * clampedFromInset;
            Vector2 end = to - normalizedDirection * clampedToInset;
            Vector2 connectorOffset = normalizedDirection * offsetTowardNextNode;
            start += connectorOffset;
            end += connectorOffset;
            Vector2 visibleDirection = end - start;
            if (visibleDirection.sqrMagnitude <= Mathf.Epsilon)
            {
                connector.gameObject.SetActive(false);
                return;
            }

            connector.gameObject.SetActive(true);
            connector.SetAsLastSibling();
            connector.anchorMin = new Vector2(0.5f, 1f);
            connector.anchorMax = new Vector2(0.5f, 1f);
            connector.pivot = new Vector2(0.5f, 0.5f);
            connector.anchoredPosition = (start + end) * 0.5f;

            // The connector artwork is authored vertically, so Y is its length axis.
            float thickness = connector.sizeDelta.x;
            connector.sizeDelta = new Vector2(thickness, visibleDirection.magnitude);
            connector.localRotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Atan2(visibleDirection.y, visibleDirection.x) * Mathf.Rad2Deg - 90f);
        }
    }
}
