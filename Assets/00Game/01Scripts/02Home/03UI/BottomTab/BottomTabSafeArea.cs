using UnityEngine;

namespace DongA.UI
{
    [RequireComponent(typeof(RectTransform))]
    public class BottomTabSafeArea : MonoBehaviour
    {
        [SerializeField] private bool _applyBottomOnly = true;

        private RectTransform _rt;
        private void Awake()
        {
            _rt = (RectTransform)transform;
            Apply();
        }

        private void OnEnable()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            ScreenLayoutWatcher.AddListener(Apply);
            Apply();
        }

        private void OnDisable() => ScreenLayoutWatcher.RemoveListener(Apply);

        private void Apply()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;

            var safe = Screen.safeArea;

            Vector2 anchorMin = safe.position;
            Vector2 anchorMax = safe.position + safe.size;

            anchorMin.x /= Screen.width;
            anchorMax.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.y /= Screen.height;

            if (_applyBottomOnly)
            {
                _rt.anchorMin = new Vector2(_rt.anchorMin.x, anchorMin.y);
            }
            else
            {
                _rt.anchorMin = anchorMin;
                _rt.anchorMax = anchorMax;
            }
        }
    }
}
