using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace DongA.UI
{
    public sealed class DailyChallengeCountdownView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _countdownText;

        private Coroutine _countdownCoroutine;

        public void Show()
        {
            Hide();
            UpdateText();

            if (_countdownText != null && isActiveAndEnabled)
                _countdownCoroutine = StartCoroutine(UpdateRoutine());
        }

        public void Hide()
        {
            if (_countdownCoroutine == null) return;

            StopCoroutine(_countdownCoroutine);
            _countdownCoroutine = null;
        }

        private IEnumerator UpdateRoutine()
        {
            WaitForSecondsRealtime interval = new WaitForSecondsRealtime(60f);
            while (true)
            {
                yield return interval;
                UpdateText();
            }
        }

        private void UpdateText()
        {
            if (_countdownText == null) return;

            DateTime now = DateTime.Now;
            DateTime nextMonth = new DateTime(now.Year, now.Month, 1).AddMonths(1);
            TimeSpan remaining = nextMonth - now;
            int days = Mathf.Max(0, (int)remaining.TotalDays);
            int hours = Mathf.Max(0, remaining.Hours);
            _countdownText.text = $"{days}D{hours}H";
        }
    }
}
