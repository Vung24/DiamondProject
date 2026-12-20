using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public abstract class BasePanel : MonoBehaviour
    {
        private OfflineButtonClickCatcher offlineGuard;
        private bool guardLookupDone;

        public abstract TabType Type { get; }
        public virtual bool KeepAliveWhenHidden => false;

        public virtual void OnInit() { }
        public virtual void OnShow() { }
        public virtual void OnHide() { }

        protected virtual void Update()
        {
            if (!guardLookupDone)
            {
                offlineGuard = GetComponentInChildren<OfflineButtonClickCatcher>(true);
                if (offlineGuard == null)
                    offlineGuard = CreateOfflineGuard();
                guardLookupDone = true;
            }

            if (offlineGuard == null) return;

            bool shouldGuard = NetworkUtils.IsNoInternet;
            if (offlineGuard.gameObject.activeSelf == shouldGuard) return;

            if (shouldGuard) offlineGuard.transform.SetAsLastSibling();
            offlineGuard.gameObject.SetActive(shouldGuard);
        }

        private OfflineButtonClickCatcher CreateOfflineGuard()
        {
            var guardObject = new GameObject(
                "OfflineClickGuard",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(OfflineButtonClickCatcher));

            guardObject.layer = gameObject.layer;
            guardObject.transform.SetParent(transform, false);

            var guardRect = (RectTransform)guardObject.transform;
            guardRect.anchorMin = Vector2.zero;
            guardRect.anchorMax = Vector2.one;
            guardRect.anchoredPosition = Vector2.zero;
            guardRect.sizeDelta = Vector2.zero;

            var guardImage = guardObject.GetComponent<Image>();
            guardImage.color = new Color(0f, 0f, 0f, 0.001f);
            guardImage.raycastTarget = true;

            var guard = guardObject.GetComponent<OfflineButtonClickCatcher>();
            guardObject.SetActive(NetworkUtils.IsNoInternet);
            return guard;
        }
    }
}
