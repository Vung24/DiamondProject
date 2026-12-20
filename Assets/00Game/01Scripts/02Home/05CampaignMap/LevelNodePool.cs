using System.Collections.Generic;
using UnityEngine;

namespace DongA.UI
{
    public class LevelNodePool : MonoBehaviour
    {
        [SerializeField] private LevelNode _nodePrefab;
        [SerializeField] private RectTransform _contentParent;
        [SerializeField, Min(1)] private int _capacity = 10;
        
        private readonly Queue<LevelNode> _pool = new Queue<LevelNode>();
        private readonly HashSet<LevelNode> _pooledNodes = new HashSet<LevelNode>();
        private bool _poolExhaustedWarningShown;

        private void Awake()
        {
            if (_contentParent == null || _nodePrefab == null) return;

            int capacity = Mathf.Max(1, _capacity);


            LevelNode[] existingNodes =
                _contentParent.GetComponentsInChildren<LevelNode>(includeInactive: true);
            foreach (LevelNode node in existingNodes)
            {
                if (node == null) continue;

                if (_pool.Count >= capacity)
                {
                    Destroy(node.gameObject);
                    continue;
                }

                node.ResetForPool();
                node.gameObject.SetActive(false);
                _pooledNodes.Add(node);
                _pool.Enqueue(node);
            }

            while (_pool.Count < capacity)
            {
                LevelNode instance = Instantiate(_nodePrefab, _contentParent);
                instance.ResetForPool();
                instance.gameObject.SetActive(false);
                _pooledNodes.Add(instance);
                _pool.Enqueue(instance);
            }
        }

        public LevelNode GetNode()
        {
            if (_pool.Count > 0)
            {
                var node = _pool.Dequeue();
                _pooledNodes.Remove(node);
                node.gameObject.SetActive(true);
                _poolExhaustedWarningShown = false;
                return node;
            }

            if (!_poolExhaustedWarningShown)
            {
                Debug.LogWarning(
                    $"LevelNodePool exhausted. Increase capacity above {_capacity} if more nodes must be visible at once.",
                    this);
                _poolExhaustedWarningShown = true;
            }

            return null;
        }

        public void ReturnNode(LevelNode node)
        {
            if (node == null || !_pooledNodes.Add(node)) return;

            node.ResetForPool();
            node.gameObject.SetActive(false);
            _pool.Enqueue(node);
        }
    }
}
