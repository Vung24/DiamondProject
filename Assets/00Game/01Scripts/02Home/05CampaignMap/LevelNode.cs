using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using DongA.GameDatas;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DongA.UI
{
    public class LevelNode : MonoBehaviour
    {
        public const float PlayableScale = 1.1f;

        [Header("UI Fields")]
        [SerializeField] private Image bgImage;
        [Header("Thumbnail & Artwork")]
        [SerializeField] private Image _thumbnailImage;
        [Header("Difficulty Sprite")]
        // [SerializeField] private GameObject _difficultyBadge;
        // [SerializeField] private TextMeshProUGUI _difficultyText;
        [SerializeField] private TextMeshProUGUI _levelText;
        [Header("Level Text Colors")]
        [SerializeField] private Color _normalLevelTextColor = new Color(0.84313725f, 0.18039216f, 0.49803922f, 1f); // #D72E7F
        [SerializeField] private Color _hardLevelTextColor = new Color(0.6666667f, 0.050980393f, 0f, 1f); // #AA0D00
        [SerializeField] private Color _superHardLevelTextColor = new Color(0.3647059f, 0.09019608f, 0.6f, 1f); // #5D1799
        [SerializeField] private Color _lockedLevelTextColor = new Color(0.45f, 0.45f, 0.45f, 1f);

        [SerializeField] private GameObject _lockIcon;
        [SerializeField] private GameObject _currentHighlight;
        [SerializeField] private Button _clickButton;
        [Header("Theme UI")]
        [SerializeField] private ThemeNodeSO _themeNodeSO;
        [Header("Thumbnail Layout")]
        public int LevelNumber { get; private set; }
        public LevelState State { get; private set; }
        public RectTransform RectTransform => transform as RectTransform;

        private Action<int> _onClickedCallback;
        private LevelNodeLockOverlay _lockOverlay;
        private Color _unlockedLevelTextColor = Color.white;
        private AsyncOperationHandle<Sprite> _thumbnailHandle;
        private bool _hasThumbnailHandle;
        private int _thumbnailRequestVersion;

        private void Awake()
        {
            _lockOverlay = GetComponent<LevelNodeLockOverlay>();
            if (_lockOverlay == null)
                Debug.LogError("LevelNode: prebuilt LevelNodeLockOverlay is missing.", this);
            if (_thumbnailImage != null)
                _lockOverlay?.Initialize(
                    _thumbnailImage.transform.parent as RectTransform,
                    _thumbnailImage);

            if (_currentHighlight != null)
            {
                _currentHighlight.transform.SetAsFirstSibling();
            }
        }

        public void Setup(
            CampaignLevelData data,
            LevelState state,
            Action<int> onClicked)
        {
            if (data == null) return;
            LevelNumber = data.levelNumber;
            State = state;
            _onClickedCallback = onClicked;

            if (_levelText != null)
            {
                _levelText.text = data.levelNumber.ToString();
            }

            if (_thumbnailImage != null)
            {
                ClearThumbnail();
                _thumbnailImage.preserveAspect = true;
                _thumbnailImage.raycastTarget = false;
                _thumbnailImage.gameObject.SetActive(true);
                LoadThumbnail(data.levelNumber);
            }

            ApplyTheme(state == LevelState.Locked ? LevelDifficulty.Locked : data.difficulty);

            if (_clickButton != null)
            {
                _clickButton.onClick.RemoveAllListeners();
                _clickButton.onClick.AddListener(HandleClick);
            }

            // Set visual components per state
            ApplyStateVisuals(state);
        }

        private void ApplyTheme(LevelDifficulty difficulty)
        {
            if (_themeNodeSO != null)
            {
                var theme = _themeNodeSO.GetTheme(difficulty);
                if (theme != null && bgImage != null)
                {
                    bgImage.sprite = theme.backgroundNodeSprites;
                    bgImage.gameObject.SetActive(theme.backgroundNodeSprites != null);
                }
            }

            _unlockedLevelTextColor = GetLevelTextColor(difficulty);
        }

        private Color GetLevelTextColor(LevelDifficulty difficulty)
        {
            switch (difficulty)
            {
                case LevelDifficulty.Normal:
                    return _normalLevelTextColor;
                case LevelDifficulty.Hard:
                    return _hardLevelTextColor;
                case LevelDifficulty.SuperHard:
                    return _superHardLevelTextColor;
                case LevelDifficulty.Locked:
                default:
                    return _lockedLevelTextColor;
            }
        }

        private void ApplyStateVisuals(LevelState state)
        {
            StopAnimations();
            transform.localScale = Vector3.one;

            if (_lockIcon != null) _lockIcon.SetActive(state == LevelState.Locked);
            if (_lockOverlay != null) _lockOverlay.SetLocked(state == LevelState.Locked);
            if (_levelText != null)
                _levelText.color = state == LevelState.Locked
                    ? _lockedLevelTextColor
                    : _unlockedLevelTextColor;
            // Keep the existing node artwork; the playable node is distinguished by scale below.
            if (_currentHighlight != null) _currentHighlight.SetActive(true);

            if (_thumbnailImage != null)
            {
                // Giữ nguyên màu ảnh level; trạng thái đã có lock/completed/highlight riêng.
                _thumbnailImage.color = _thumbnailImage.sprite != null
                    ? Color.white
                    : Color.clear;
            }

            if (_clickButton != null)
            {
                _clickButton.interactable = state != LevelState.Locked;
            }

            if (state == LevelState.Current)
            {
                transform.localScale = new Vector3(PlayableScale, PlayableScale, 1f);
            }
        }

        private void StopAnimations()
        {
            transform.DOKill();
        }

        private void HandleClick()
        {
            if (State == LevelState.Locked) return;

            AnalyticsNavigation.Button("home", "level");
            // Play select scale animation
            transform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 10, 1)
                .OnComplete(() => _onClickedCallback?.Invoke(LevelNumber));
        }

        public void PlayUnlockAnimation(Action onComplete)
        {
            StopAnimations();

            if (_lockIcon != null) _lockIcon.SetActive(true);
            transform.localScale = Vector3.zero;

            transform.DOScale(1.2f, 0.4f)
                .SetEase(Ease.OutBack)
                .OnComplete(() =>
                {
                    if (_lockIcon != null) _lockIcon.SetActive(false);
                    transform.DOScale(PlayableScale, 0.2f)
                        .OnComplete(() =>
                        {
                            ApplyStateVisuals(LevelState.Current);
                            onComplete?.Invoke();
                        });
                });
        }

        public void ResetForPool()
        {
            StopAnimations();
            ClearThumbnail();
            _onClickedCallback = null;
            LevelNumber = 0;
            State = LevelState.Locked;
            transform.localScale = Vector3.one;

            if (_levelText != null)
            {
                _levelText.text = string.Empty;
                _levelText.color = _unlockedLevelTextColor;
            }
            if (_thumbnailImage != null)
            {
                _thumbnailImage.sprite = null;
                _thumbnailImage.color = Color.clear;
            }

            if (_clickButton != null)
            {
                _clickButton.onClick.RemoveAllListeners();
                _clickButton.interactable = false;
            }
        }

        private void OnDisable()
        {
            StopAnimations();
        }

        private void OnDestroy()
        {
            ClearThumbnail();
        }

        private void LoadThumbnail(int levelNumber)
        {
            int requestVersion = ++_thumbnailRequestVersion;
            _thumbnailHandle = Addressables.LoadAssetAsync<Sprite>(
                LevelThumbnailAddress.GetSpriteKey(LevelThumbnailType.Campaign, levelNumber));
            _hasThumbnailHandle = true;
            _thumbnailHandle.Completed += op =>
            {
                if (this == null || requestVersion != _thumbnailRequestVersion ||
                    LevelNumber != levelNumber) return;

                if (op.Status == AsyncOperationStatus.Succeeded && op.Result != null)
                {
                    _thumbnailImage.sprite = op.Result;
                    _thumbnailImage.color = Color.white;
                }
            };
        }

        private void ClearThumbnail()
        {
            _thumbnailRequestVersion++;
            if (_hasThumbnailHandle)
            {
                _hasThumbnailHandle = false;
                if (_thumbnailHandle.IsValid()) Addressables.Release(_thumbnailHandle);
                _thumbnailHandle = default;
            }

            if (_thumbnailImage == null) return;
            _thumbnailImage.sprite = null;
            _thumbnailImage.color = Color.clear;
        }
    }
}
