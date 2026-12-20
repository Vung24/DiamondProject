using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public class DailyQuestPanel : BasePanel
    {
        public override TabType Type => TabType.Challenge;

        [Header("Calendar")]
        [SerializeField] private CalendarGridGenerator _calendarGenerator;
        [SerializeField] private TMP_Text _monthText;

        [Header("Views")]
        [SerializeField] private DailyChallengeCountdownView _countdownView;
        [SerializeField] private DailyChallengePlayButtonView _playButtonView;
        [SerializeField] private DailyChallengeProgressView _progressView;

        private DateTime _currentMonth;
        private DateTime _selectedDate;
        private bool _isStartingChallenge;

        public override void OnInit()
        {
            base.OnInit();
            _currentMonth = DateTime.Today;
            _selectedDate = DateTime.Today;
            
            _playButtonView?.Initialize(OnPlayClick);
        }

        public override void OnShow()
        {
            ChallengeManager.OnProgressUpdated -= RefreshUI;
            ChallengeManager.OnProgressUpdated += RefreshUI;

            // Return to the same date after either winning or leaving an attempt.
            // An unfinished past date will therefore refresh back to the Ads play button.
            if (ChallengeManager.TryConsumeLastChallengeDate(out DateTime challengeDate))
            {
                _selectedDate = challengeDate;
                _currentMonth = challengeDate;
            }

            RefreshUI();
            _countdownView?.Show();
        }

        public override void OnHide()
        {
            ChallengeManager.OnProgressUpdated -= RefreshUI;
            _countdownView?.Hide();
        }

        private void OnDisable()
        {
            ChallengeManager.OnProgressUpdated -= RefreshUI;
            _countdownView?.Hide();
        }

        private void RefreshUI()
        {
            DateTime today = DateTime.Today;
            if (_selectedDate.Date > today)
            {
                _selectedDate = today;
                _currentMonth = today;
            }

            if (_monthText != null)
                _monthText.text = _currentMonth.ToString("MMMM");

            if (_calendarGenerator != null)
                _calendarGenerator.GenerateCalendar(_currentMonth, _selectedDate, CheckDateCompleted, OnDayClicked);

            bool isCompleted = CheckDateCompleted(_selectedDate);
            ChallengeManager manager = ChallengeManager.Instance;
            bool canClaimReward = manager != null &&
                                  manager.HasClaimableMilestone(_currentMonth);
            _playButtonView?.Refresh(
                _selectedDate,
                _isStartingChallenge,
                isCompleted,
                canClaimReward);
            _progressView?.Refresh(_currentMonth);
        }

        private bool CheckDateCompleted(DateTime date)
        {
            string dateStr = date.ToString("yyyy-MM-dd");
            return ChallengeManager.Instance != null && ChallengeManager.Instance.IsDateCompleted(dateStr);
        }

        private void OnDayClicked(DateTime date)
        {
            if (date.Date > DateTime.Today) return;

            AnalyticsDailyChallenge.CalendarClick(gameObject.name, $"Day_{date.Day}");
            _selectedDate = date;
            RefreshUI();
        }

        private void OnPlayClick()
        {
            ChallengeManager manager = ChallengeManager.Instance;
            if (!_isStartingChallenge &&
                manager != null &&
                manager.TryClaimNextMilestone(_currentMonth, out int claimedMilestone))
            {
                Debug.Log($"Claimed Daily Challenge milestone: {claimedMilestone} days.");
                RefreshUI();
                return;
            }

            if (_isStartingChallenge ||
                _selectedDate.Date > DateTime.Today ||
                CheckDateCompleted(_selectedDate))
            {
                RefreshUI();
                return;
            }

            DateTime requestedDate = _selectedDate.Date;
            string buttonName = _playButtonView != null
                ? _playButtonView.gameObject.name
                : "Play";
            if (requestedDate == DateTime.Today)
                AnalyticsDailyChallenge.PlayDaily(gameObject.name, buttonName);
            else
                AnalyticsDailyChallenge.PlayPast(gameObject.name, buttonName);

            _isStartingChallenge = true;
            RefreshUI();
            Debug.Log($"Starting Daily Challenge for {requestedDate:yyyy-MM-dd}...");

            if (requestedDate < DateTime.Today)
            {
                AdsUtils.ShowReward((success, _, _) =>
                {
                    if (this == null) return;
                    if (success) StartSelectedChallenge(requestedDate);
                    else
                    {
                        _isStartingChallenge = false;
                        RefreshUI();
                    }
                }, location: "daily_challenge", reward: requestedDate.ToString("yyyy-MM-dd"));
                return;
            }

            StartSelectedChallenge(requestedDate);
        }

        private void StartSelectedChallenge(DateTime requestedDate)
        {
            ChallengeManager challengeManager = ChallengeManager.Instance;
            int levelToPlay = challengeManager != null
                ? challengeManager.GetChallengeLevel(requestedDate)
                : 0;
            if (challengeManager == null ||
                !challengeManager.BeginChallenge(requestedDate, levelToPlay))
            {
                _isStartingChallenge = false;
                RefreshUI();
                return;
            }

            GameManager gameManager = GameManager.GetOrCreate();
            TabManager.LastActiveTab = TabType.Challenge;

            if (gameManager == null || !gameManager.TryPlayChallengeLevel(levelToPlay))
            {
                challengeManager.CancelActiveChallenge();
                _isStartingChallenge = false;
                RefreshUI();
            }
        }

    }
}
