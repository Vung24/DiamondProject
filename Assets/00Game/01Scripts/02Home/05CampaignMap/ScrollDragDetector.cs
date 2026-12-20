using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DongA.UI
{
    // Forwards ScrollRect drag lifecycle to the campaign navigation service.
    public sealed class ScrollDragDetector : MonoBehaviour, IBeginDragHandler, IEndDragHandler
    {
        public Action OnBeginDragEvent;
        public Action OnEndDragEvent;

        public void OnBeginDrag(PointerEventData eventData) => OnBeginDragEvent?.Invoke();
        public void OnEndDrag(PointerEventData eventData) => OnEndDragEvent?.Invoke();
    }
}
