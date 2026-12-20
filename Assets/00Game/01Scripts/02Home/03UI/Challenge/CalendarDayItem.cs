using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System;

namespace DongA.UI
{
    public class CalendarDayItem : MonoBehaviour, IPointerClickHandler
    {
        [Header("References")]
        [SerializeField] private Image _normalVisual;
        [SerializeField] private TMP_Text _normalDayText;
        [SerializeField] private GameObject _selectedVisual;
        [SerializeField] private TMP_Text _selectedDayText;
        [SerializeField] private GameObject _futureVisual;
        [SerializeField] private TMP_Text _futureDayText;
        [SerializeField] private GameObject _completedCheckmark;

        private DateTime _date;
        private bool _isFuture;
        private Action<DateTime> _onClickAction;

        public void Setup(int dayNum, DateTime date, bool isSelected, bool isCompleted, bool isFuture, Action<DateTime> onClick)
        {
            _date = date;
            _isFuture = isFuture;
            _onClickAction = onClick;

            string dayText = dayNum.ToString();
            SetDayText(_normalDayText, dayText);
            SetDayText(_selectedDayText, dayText);
            SetDayText(_futureDayText, dayText);

            bool showSelected = isSelected && !isFuture;
            if (_normalVisual != null)
            {
                _normalVisual.enabled = !showSelected && !isFuture;
                _normalVisual.raycastTarget = !isFuture;
            }

            if (_normalDayText != null)
                _normalDayText.gameObject.SetActive(!showSelected && !isFuture);
            if (_selectedVisual != null)
                _selectedVisual.SetActive(showSelected);
            if (_futureVisual != null)
                _futureVisual.SetActive(isFuture);

            if (_completedCheckmark != null)
            {
                _completedCheckmark.SetActive(isCompleted && !isFuture);
            }

            // Bật/tắt các component tương tác để ngày trong tương lai không thể nhấn được
            var btn = GetComponent<Button>();
            if (btn != null) btn.interactable = !isFuture;

            var pressEffect = GetComponent<UIButtonPressEffect>();
            if (pressEffect != null) pressEffect.enabled = !isFuture;

            var soundTrigger = GetComponent<UITapSoundTrigger>();
            if (soundTrigger != null) soundTrigger.enabled = !isFuture;
        }

        private static void SetDayText(TMP_Text label, string value)
        {
            if (label != null) label.text = value;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_isFuture) return;
            _onClickAction?.Invoke(_date);
        }
    }
}
