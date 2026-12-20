using UnityEngine;
using DongA.GameDatas;

namespace DongA.UI
{
    public class CampaignMapController : MonoBehaviour
    {
        [Header("Database & Settings")]
        [SerializeField] private LevelDatabaseSO _levelDatabase;        
        [Header("Map References")]
        [SerializeField] private CampaignScrollController _scrollController;
        [SerializeField] private CampaignPlayButton _playButton;

        private CampaignSaveData _saveData;
        private bool _isInitialized;
        private int _selectedLevel = 1;     // level nút PLAY đang đại diện (mặc định = level hiện tại)

        private void Start()
        {
            LoadAndInitialize();
        }

        public void LoadAndInitialize()
        {
            CampaignSaveData loadedSaveData = CampaignSaveSystem.Load();
            if (_isInitialized && HasSameMapProgress(_saveData, loadedSaveData))
            {
                // Start and HomePanel.OnShow can run back-to-back on scene entry.
                // Rebuilding here would restart every node thumbnail request.
                return;
            }

            _saveData = loadedSaveData;
            _selectedLevel = _saveData.currentLevelNumber;

            // Bind first so map initialization cannot leave Play without a callback.
            if (_playButton != null) _playButton.Setup(OnPlayClicked);

            if (_scrollController != null && _levelDatabase != null)
            {
                _scrollController.Initialize(
                    _levelDatabase,
                    GetLevelState,
                    OnLevelNodeClicked,
                    _saveData.currentLevelNumber
                );
                _scrollController.OnCenterLevelChanged = OnCenterLevelChanged;   // cuộn tới level nào -> nút PLAY theo level đó
            }

            // Focus on active current level on start
            if (_scrollController != null && _saveData != null)
            {
                _scrollController.ScrollToLevel(_saveData.currentLevelNumber, duration: 0f);
            }

            RefreshPlayButton();
            _isInitialized = true;
        }

        private static bool HasSameMapProgress(CampaignSaveData current, CampaignSaveData loaded)
        {
            if (current == null || loaded == null ||
                current.currentLevelNumber != loaded.currentLevelNumber)
                return false;

            if (ReferenceEquals(current.completedLevels, loaded.completedLevels)) return true;
            if (current.completedLevels == null || loaded.completedLevels == null ||
                current.completedLevels.Count != loaded.completedLevels.Count)
                return false;

            for (int i = 0; i < current.completedLevels.Count; i++)
            {
                if (current.completedLevels[i] != loaded.completedLevels[i]) return false;
            }

            return true;
        }

        // Level đang ở giữa viewport đổi (do cuộn/snap) -> nút PLAY đại diện level đó.
        // Cuộn quá vùng đã mở khoá -> ghim nút PLAY ở level mở khoá cao nhất (currentLevelNumber).
        private void OnCenterLevelChanged(int _)
        {
            if (_saveData == null) return;
            _selectedLevel = _saveData.currentLevelNumber;
            RefreshPlayButton();
        }

        private LevelState GetLevelState(int levelNumber)
        {
            if (_saveData == null) return LevelState.Locked;

            // if (levelNumber < _saveData.currentLevelNumber)
            // {
            //     return LevelState.Completed;
            // }
            if (levelNumber == _saveData.currentLevelNumber)
            {
                return LevelState.Current;
            }
            return LevelState.Locked;
        }

        private void OnLevelNodeClicked(int levelNumber)
        {
            if (_saveData == null || levelNumber != _saveData.currentLevelNumber) return;

            // Tap node -> cuộn tới; nút PLAY tự cập nhật qua OnCenterLevelChanged khi node vào giữa.
            if (_scrollController != null)
            {
                _scrollController.ScrollToLevel(levelNumber, duration: 0.3f);
            }
        }

        private void OnPlayClicked()
        {
            if (_saveData == null) return;
            _selectedLevel = _saveData.currentLevelNumber;
            int level = _selectedLevel;   // chơi đúng level nút PLAY đang hiển thị -> nạp level_NN tương ứng

            // Use the same heart gate when Home is played directly in the Editor.
            GameManager.GetOrCreate()?.TryPlayLevel(level);
        }

        // Nút PLAY cố định ở đáy: luôn hiện 'PLAY N'. _selectedLevel đã được ghim trong [1, currentLevelNumber]
        // nên kể cả khi cuộn quá vùng khoá, nút vẫn hiện ở level mở khoá cao nhất.
        private void RefreshPlayButton()
        {
            if (_playButton == null || _saveData == null) return;

            _playButton.gameObject.SetActive(true);
            CampaignLevelData levelData = _levelDatabase != null
                ? _levelDatabase.GetLevelData(_selectedLevel)
                : null;
            _playButton.SetLevel(
                _selectedLevel,
                levelData != null ? levelData.difficulty : LevelDifficulty.Normal);
        }

        /// <summary>
        /// Call this method when a level is successfully completed.
        /// Triggers the full Royal Match style scroll & unlock animations.
        /// </summary>
        public void CompleteAndUnlockNextLevel()
        {
            if (_saveData == null || _levelDatabase == null) return;

            int oldLevel = _saveData.currentLevelNumber;
            int nextLevel = oldLevel + 1;

            if (nextLevel > _levelDatabase.TotalLevels)
            {
                Debug.Log("[CampaignMapController] Maximum levels reached!");
                return;
            }

            // Update Save State
            if (!_saveData.completedLevels.Contains(oldLevel))
            {
                _saveData.completedLevels.Add(oldLevel);
            }
            _saveData.currentLevelNumber = nextLevel;
            _selectedLevel = nextLevel;     // nút PLAY chuyển sang level vừa mở khoá
            CampaignSaveSystem.Save(_saveData);

            // Play old node lock/scale down pulse and transition to complete
            if (_scrollController != null)
            {
                _scrollController.SetFirstVisibleLevel(nextLevel);
                
                // Scroll to center new unlocked level
                _scrollController.ScrollToLevel(nextLevel, duration: 0.6f, onComplete: () =>
                {
                    // Play unlock scale pop animation on new level node
                    LevelNode nextNode = _scrollController.GetActiveNode(nextLevel);
                    if (nextNode != null)
                    {
                        nextNode.PlayUnlockAnimation(() =>
                        {
                            RefreshPlayButton();
                        });
                    }
                    else
                    {
                        RefreshPlayButton();
                    }
                });
            }
        }
    }
}
