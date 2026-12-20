using GameBase;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DongA.UI
{
    public class UITapSoundTrigger : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayUISound();
        }
    }
}
