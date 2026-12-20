using DongA.Events;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DongA.UI
{
    public sealed class OfflineButtonClickCatcher : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
            if (NetworkUtils.IsNoInternet)
                UIEvent.OnShowPopup?.Invoke(PopupType.NoInternet);
        }
    }
}
