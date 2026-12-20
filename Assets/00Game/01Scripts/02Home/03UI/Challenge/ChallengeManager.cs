using System;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DongA.UI
{
    public class ChallengeManager : MonoBehaviour
    {
        private const string LevelDatabaseResourcePath = "Configs/DailyChallengeLevelDatabase";
        private const string RewardConfigResourcePath = "Configs/DailyChallengeReward";

        public static ChallengeManager Instance { get; private set; }

        public static event Action OnProgressUpdated;

        [Tooltip("Runtime scene name used only to validate the active session after an Addressables load.")]
        [SerializeField] private string _gameSceneName = "Game";
        [SerializeField] private DailyChallengeLevelDatabaseSO _levelDatabase;
        [SerializeField] private ChallengeRewardSO _rewardConfig;

        private ChallengeSaveData _saveData;
        private ChallengeProgress _progress;
        private string _activeChallengeDate;
        private int _activeChallengeLevel;

        // Keep the active run available even while the Home/Game scene changes.
        private static bool _sessionActive;
        private static int _sessionLevel;
        private static string _lastAttemptedChallengeDate;
        private static string _lastCompletedChallengeDate;

        public bool IsActiveChallenge => _sessionActive && !string.IsNullOrEmpty(_activeChallengeDate);
        public int ActiveChallengeLevel => _activeChallengeLevel;
        public static bool IsChallengeSessionActive => _sessionActive;
        public static bool IsChallengeCompletionPending => _returnToChallengeAfterWinStatic;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState()
        {
            Instance = null;
            OnProgressUpdated = null;
            _sessionActive = false;
            _sessionLevel = 0;
            _lastAttemptedChallengeDate = null;
            _lastCompletedChallengeDate = null;
            _returnToChallengeAfterWinStatic = false;
        }

        public static bool TryGetActiveChallengeLevel(out int level)
        {
            level = _sessionLevel;
            return _sessionActive && level > 0;
        }

        public static bool TryGetActiveChallengeDate(out DateTime date)
        {
            date = default;
            return _sessionActive &&
                   Instance != null &&
                   ChallengeSaveData.TryParseDate(Instance._activeChallengeDate, out date);
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                // Unity only preserves root GameObjects. In the Home scene this
                // manager is nested under another object, so detach it before
                // DontDestroyOnLoad or the instance disappears on entering Game.
                transform.SetParent(null);
                DontDestroyOnLoad(gameObject);
                LoadData();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnEnable()
        {
            if (Instance != this) return;

            GameEvents.OnWin -= HandleChallengeWin;
            GameEvents.OnWin += HandleChallengeWin;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            GameEvents.OnWin -= HandleChallengeWin;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void LoadData()
        {
            if (_levelDatabase == null)
                _levelDatabase = Resources.Load<DailyChallengeLevelDatabaseSO>(LevelDatabaseResourcePath);

            if (_levelDatabase == null)
                Debug.LogError($"Daily Challenge level database is missing at Resources/{LevelDatabaseResourcePath}.", this);

            if (_rewardConfig == null)
                _rewardConfig = Resources.Load<ChallengeRewardSO>(RewardConfigResourcePath);

            if (_rewardConfig == null)
                Debug.LogError($"Daily Challenge reward config is missing at Resources/{RewardConfigResourcePath}.", this);

            _saveData = ChallengeSaveData.Load();
            _progress = new ChallengeProgress(_saveData, _rewardConfig);
        }

        public ChallengeSaveData SaveData => _saveData;

        public string GetTodayDateString()
        {
            return DateTime.Today.ToString("yyyy-MM-dd");
        }

        public bool IsTodayCompleted()
        {
            return IsDateCompleted(GetTodayDateString());
        }

        public bool IsDateCompleted(string dateStr)
        {
            return _saveData != null &&
                   ChallengeSaveData.TryParseDate(dateStr, out DateTime date) &&
                   _progress != null && _progress.IsDateCompleted(date);
        }

        public bool BeginChallenge(DateTime date, int levelNumber)
        {
            date = date.Date;
            if (_saveData == null ||
                date > DateTime.Today ||
                _saveData.IsDateCompleted(date) ||
                levelNumber <= 0)
                return false;

            _activeChallengeDate = date.ToString("yyyy-MM-dd");
            _activeChallengeLevel = levelNumber;
            _sessionActive = true;
            _sessionLevel = levelNumber;
            _lastAttemptedChallengeDate = _activeChallengeDate;
            _returnToChallengeAfterWinStatic = false;
            return true;
        }

        public static bool ConsumeReturnToChallengeAfterWin()
        {
            if (!(_sessionActive == false && _returnToChallengeAfterWinStatic)) return false;
            _returnToChallengeAfterWinStatic = false;
            return true;
        }

        public static void CompleteActiveChallengeForNext()
        {
            Instance?.MarkChallengeWin();
        }

        public static bool TryConsumeLastChallengeDate(out DateTime date)
        {
            string returnDate = !string.IsNullOrEmpty(_lastCompletedChallengeDate)
                ? _lastCompletedChallengeDate
                : _lastAttemptedChallengeDate;
            bool hasDate = ChallengeSaveData.TryParseDate(
                returnDate,
                out date);
            _lastAttemptedChallengeDate = null;
            _lastCompletedChallengeDate = null;
            return hasDate;
        }

        private static bool _returnToChallengeAfterWinStatic;

        public void MarkChallengeWin()
        {
            if (!IsActiveChallenge) return;

            string completedDate = _activeChallengeDate;
            CancelActiveChallenge();
            _returnToChallengeAfterWinStatic = true;
            if (TryCompleteDate(completedDate) || IsDateCompleted(completedDate))
                _lastCompletedChallengeDate = completedDate;
        }

        public int GetChallengeLevel(DateTime date)
        {
            int selected = _levelDatabase != null
                ? _levelDatabase.GetLevelForDate(date)
                : 0;
            if (selected <= 0)
            {
                Debug.LogWarning("Daily Challenge: no Hard/SuperHard levels found; using campaign level.");
                return Mathf.Max(1, CampaignProgress.Current);
            }

            Debug.Log($"Daily Challenge {date:yyyy-MM-dd}: selected level_{selected:00}.");
            return selected;
        }

        public void CancelActiveChallenge()
        {
            _activeChallengeDate = null;
            _activeChallengeLevel = 0;
            _sessionActive = false;
            _sessionLevel = 0;
            _returnToChallengeAfterWinStatic = false;
        }

        public bool TryCompleteDate(string dateStr)
        {
            if (_saveData == null ||
                !ChallengeSaveData.TryParseDate(dateStr, out DateTime date) ||
                date.Date > DateTime.Today)
                return false;

            if (_progress != null && _progress.CompleteDate(dateStr))
            {
                OnProgressUpdated?.Invoke();
                return true;
            }
            return false;
        }

        public int GetCompletedCount(DateTime month) =>
            _progress != null ? _progress.GetCompletedCount(month) : 0;

        public float GetNormalizedProgress(DateTime month) =>
            _progress != null ? _progress.GetNormalizedProgress(month) : 0f;

        public bool IsMilestoneClaimed(DateTime month, int milestone) =>
            _progress != null && _progress.IsMilestoneClaimed(month, milestone);

        public bool HasClaimableMilestone(DateTime month) =>
            _progress != null && _progress.HasClaimableMilestone(month);

        public bool TryClaimNextMilestone(DateTime month, out int claimedMilestone)
        {
            claimedMilestone = 0;
            if (_progress == null ||
                !_progress.TryClaimNextMilestone(month, out claimedMilestone))
                return false;

            OnProgressUpdated?.Invoke();
            return true;
        }

        public DailyChallengeRewardConfig GetMilestoneReward(int milestone)
        {
            return _progress != null ? _progress.GetMilestoneReward(milestone) : null;
        }

#if UNITY_EDITOR
        public void DebugSetMonthProgress(DateTime month, int completedCount, bool resetClaims = false)
        {
            if (_saveData == null) LoadData();
            if (_saveData == null) return;

            _saveData.DebugSetMonthProgress(month, completedCount, resetClaims);
            _progress = new ChallengeProgress(_saveData, _rewardConfig);
            OnProgressUpdated?.Invoke();
        }
#endif

        private void HandleChallengeWin()
        {
            MarkChallengeWin();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string gameSceneName = string.IsNullOrEmpty(_gameSceneName) ? "Game" : _gameSceneName;
            
            if (!string.IsNullOrEmpty(_activeChallengeDate) &&
                !string.Equals(scene.name, gameSceneName, StringComparison.Ordinal))
            {
                CancelActiveChallenge();
            }
        }

    }
}
