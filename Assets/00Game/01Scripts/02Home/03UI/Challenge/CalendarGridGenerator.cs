using System;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public class CalendarGridGenerator : MonoBehaviour
    {
        private const int PoolSize = 31;

        [Header("References")]
        [SerializeField] private Transform _gridContainer;

        private CalendarDayItem[] _dayItems = Array.Empty<CalendarDayItem>();

        private void Awake()
        {
            CacheDayItems();
        }

        public void GenerateCalendar(DateTime targetMonth, DateTime selectedDate, Func<DateTime, bool> isCompletedFunc, Action<DateTime> onDayClick)
        {
            if (_dayItems.Length != PoolSize)
            {
                CacheDayItems();
                if (_dayItems.Length != PoolSize)
                {
                    Debug.LogError($"CalendarGridGenerator requires exactly {PoolSize} CalendarDayItem objects in the calendar prefab, but found {_dayItems.Length}.", this);
                    return;
                }
            }

            int year = targetMonth.Year;
            int month = targetMonth.Month;
            int daysInMonth = DateTime.DaysInMonth(year, month);

            DateTime today = DateTime.Today;

            for (int index = 0; index < _dayItems.Length; index++)
            {
                CalendarDayItem dayItem = _dayItems[index];
                bool isActiveDay = index < daysInMonth;
                dayItem.gameObject.SetActive(isActiveDay);

                if (!isActiveDay)
                {
                    continue;
                }

                int day = index + 1;
                DateTime date = new DateTime(year, month, day);
                bool isFuture = date > today;
                bool isCompleted = isCompletedFunc != null && isCompletedFunc(date);
                bool isSelected = !isFuture && selectedDate.Date == date;

                dayItem.Setup(day, date, isSelected, isCompleted, isFuture, onDayClick);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_gridContainer as RectTransform);
        }

        private void CacheDayItems()
        {
            if (_gridContainer == null)
            {
                _gridContainer = transform;
            }

            _dayItems = _gridContainer.GetComponentsInChildren<CalendarDayItem>(true);
            Array.Sort(_dayItems, CompareDayItems);

            for (int index = 0; index < _dayItems.Length; index++)
            {
                _dayItems[index].transform.SetSiblingIndex(index);
            }
        }

        private static int CompareDayItems(CalendarDayItem left, CalendarDayItem right)
        {
            return GetDayNumber(left).CompareTo(GetDayNumber(right));
        }

        private static int GetDayNumber(CalendarDayItem item)
        {
            const string prefix = "Day_";
            string itemName = item.gameObject.name;

            if (itemName.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(itemName.Substring(prefix.Length), out int day))
            {
                return day;
            }

            return int.MaxValue;
        }
    }
}
