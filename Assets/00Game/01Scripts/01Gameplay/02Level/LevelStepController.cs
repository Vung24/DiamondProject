using System.Collections;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;


    public partial class LevelStepController : MonoBehaviour
    {
        [SerializeField] private LevelBoardBuilder builder;
        [SerializeField] private Board board;
        [SerializeField] private float advanceDelay = 0.5f;
        [Tooltip("Extra hold after the final item lands, before rebuilding the next step.")]
        [SerializeField, Min(0f)] private float postFlightSettleDelay = 0.18f;
        [Tooltip("Khoảng nghỉ sau khi item cuối đáp xuống, trước khi lướt sáng toàn board.")]
        [SerializeField, Min(0f)] private float winWaveDelay = 0.3f;
        [Tooltip("Delay after the final color-complete wave before the full level-complete wave.")]
        [SerializeField, Min(0f)] private float finalColorToWinWaveDelay = 1f;
        [SerializeField] private float winDelay = 0.5f;
        [Header("Step viewport transition")]
        [Tooltip("How long the full reference picture remains visible when a split level starts.")]
        [SerializeField, Min(0f)] private float initialOverviewHold = 0.7f;
        [Tooltip("Extra overview hold after the Hard/SuperHard intro canvas has closed.")]
        [SerializeField, Min(0f)] private float postDifficultyPopupOverviewHold = 1f;
        [Tooltip("Duration of the zoom-out from a completed step to the full reference picture.")]
        [SerializeField, Min(0f)] private float overviewTransitionDuration = 0.45f;
        [Tooltip("Duration of the move/zoom from the full reference picture to the active step.")]
        [SerializeField, Min(0f)] private float stepFocusTransitionDuration = 0.45f;

        [SerializeField] private Button autoWinButton;
        [Header("Auto-win (debug) speed")]
        [Tooltip("Hệ số thời gian bay khi auto-win (<1 = nhanh hơn).")]
        [SerializeField] private float autoWinFlyScale = 0.35f;
        [Tooltip("Số gem tối đa được animate đồng thời trong một batch Auto Win.")]
        [SerializeField, Min(1)] private int autoWinBatchSize = 96;
        [Tooltip("Khoảng nghỉ giữa hai batch Auto Win.")]
        [FormerlySerializedAs("autoWinStaggerScale")]
        [SerializeField, Min(0f)] private float autoWinBatchInterval = 0.05f;
        [Tooltip("Chờ trước khi hiện Win khi auto-win (giây). Nhỏ hơn winDelay thường để thắng nhanh.")]
        [SerializeField] private float autoWinDelay = 0.15f;
        private LevelData data;
        private int stepIndex;
        private bool finished;
        private bool autoWinRunning;
        private Coroutine advanceRoutine;
        private bool viewportTransitionLocked;
        private ColorState finalCompletedColor = ColorState.None;

        private int totalCells;
        private int solvedBase;
        private int preSolvedCells;

        void Awake()
        {
            if (autoWinButton != null) autoWinButton.onClick.AddListener(DebugWinLevel);
        }
        public void Begin(LevelData level)
        {
            if (builder == null || board == null || level == null)
            {
                Debug.LogWarning("LevelStepController: missing builder/board/level.");
                return;
            }

            CancelScheduledAdvance();
            GameEvents.PrepareLevelAttempt();
            data = level;
            stepIndex = 0;
            finished = false;
            finalCompletedColor = ColorState.None;
            totalCells = CountLevelCells(level);
            preSolvedCells = CountPreSolvedCells(level);
            solvedBase = 0;
            GlobalValues.CurrentLevelStage.TotalSort = Mathf.Max(0, totalCells - preSolvedCells);
            GlobalValues.CurrentLevelStage.SortCount = 0;
            bool isDailyChallenge = DongA.UI.ChallengeManager.IsChallengeSessionActive;
            HeartSystem.BeginLevel(isDailyChallenge);
            board.OnStepCleared -= OnStepCleared;
            board.OnStepCleared += OnStepCleared;
            board.OnBoardChanged -= NotifyProgress;
            board.OnBoardChanged += NotifyProgress;
            board.OnColorCompleted -= OnColorCompleted;
            board.OnColorCompleted += OnColorCompleted;
            GameEvents.OnRevive -= HandleRevive;
            GameEvents.OnRevive += HandleRevive;
            if (data.IsSplit)
            {
                BuildCurrentStep(fitOverview: true, checkCompletion: false);
                advanceRoutine = StartCoroutine(FocusInitialStep());
            }
            else
            {
                BuildCurrentStep();
            }
            GameEvents.RaiseLevelStarted(level, resetResolution: false);
        }

        private void OnDestroy()
        {
            CancelScheduledAdvance();
            EndViewportTransition();
            if (autoWinButton != null) autoWinButton.onClick.RemoveListener(DebugWinLevel);
            if (board != null)
            {
                board.OnStepCleared -= OnStepCleared;
                board.OnBoardChanged -= NotifyProgress;
                board.OnColorCompleted -= OnColorCompleted;
            }
            GameEvents.OnRevive -= HandleRevive;
        }

        private int CountLevelCells(LevelData level)
        {
            var count = 0;
            for (var i = 0; i < level.board.Length; i++)
                if (level.board[i] != 0) count++;
            return count;
        }
        private int CountPreSolvedCells(LevelData level)
        {
            var count = 0;
            for (var s = 0; s < level.StepCount; s++)
                count += CountPreSolvedCells(level, s);
            return count;
        }

        private int CountPreSolvedCells(LevelData level, int step)
        {
            var count = 0;
            foreach (var entry in level.ItemsInStep(step))
            {
                if (entry == null || entry.Color == ColorState.None) continue;
                if (entry.locked || entry.Color == level.GetBoardColor(entry.x, entry.y)) count++;
            }
            return count;
        }

        private void RecomputeSolvedBase()
        {
            var count = 0;
            for (var s = 0; s < stepIndex; s++)
            {
                foreach (var _ in data.CellsInStep(s)) count++;
                count -= CountPreSolvedCells(data, s);
            }
            solvedBase = count;
        }

        private void NotifyProgress()
        {
            if (totalCells <= 0) return;
            var playerTotal = totalCells - preSolvedCells;
            if (playerTotal <= 0)
            {
                GlobalValues.CurrentLevelStage.SortCount = 0;
                GameEvents.RaiseProgressChanged(1, 1);
                return;
            }
            var currentStepSolved = Mathf.Max(
                0,
                board.CountCorrectCells() - CountPreSolvedCells(data, stepIndex));
            var playerSolved = Mathf.Clamp(solvedBase + currentStepSolved, 0, playerTotal);
            GlobalValues.CurrentLevelStage.SortCount = playerSolved;
            GameEvents.RaiseProgressChanged(playerSolved, playerTotal);
        }

        private void OnStepCleared()
        {
            if (finished) return;
            if (stepIndex >= data.StepCount - 1) { finished = true; CompleteLevel(); return; }

            CancelScheduledAdvance();
            advanceRoutine = StartCoroutine(AdvanceStepWhenSettled());
        }

        private void OnColorCompleted(ColorState color)
        {
            var isFinalBoard = data != null
                && stepIndex >= data.StepCount - 1
                && board != null
                && board.IsStepCleared();
            if (isFinalBoard)
            {
                finalCompletedColor = color;
                board.SuppressNextColorCompleteWave();
            }
            else
                StartCoroutine(PlayColorCompletedSoundWhenSettled());
        }

        private IEnumerator PlayColorCompletedSoundWhenSettled()
        {
            while (InteractionLock.IsLocked) yield return null;
            GameBase.SoundManager.Instance?.PlayColorCompletedSound();
        }

        private IEnumerator AdvanceStepWhenSettled()
        {
            var earliestAdvanceTime = Time.time + Mathf.Max(0f, advanceDelay);
            var settledSince = -1f;

            while (true)
            {
                if (InteractionLock.IsLocked)
                {
                    settledSince = -1f;
                }
                else
                {
                    if (settledSince < 0f)
                        settledSince = Time.time;

                    var heldAfterLanding = Time.time - settledSince
                        >= Mathf.Max(0f, postFlightSettleDelay);
                    if (heldAfterLanding && Time.time >= earliestAdvanceTime)
                        break;
                }

                yield return null;
            }

            BeginViewportTransition();
            yield return builder.ShowOverview(data, overviewTransitionDuration);

            stepIndex++;
            builder.BuildStep(data, stepIndex, fitOverview: true);
            RefreshViewportTransitionLockAfterBuild();
            RecomputeSolvedBase();
            NotifyProgress();
            yield return builder.FocusCurrentStep(stepFocusTransitionDuration);

            EndViewportTransition();
            advanceRoutine = null;
            CheckCurrentStepCompletion();
        }

        private void CancelScheduledAdvance()
        {
            CancelInvoke(nameof(AdvanceStep));
            if (advanceRoutine == null) return;
            StopCoroutine(advanceRoutine);
            advanceRoutine = null;
            EndViewportTransition();
        }

        private void AdvanceStep()
        {
            stepIndex++;
            BuildCurrentStep();
        }

        private void BuildCurrentStep(bool fitOverview = false, bool checkCompletion = true)
        {
            builder.BuildStep(data, stepIndex, fitOverview);
            RecomputeSolvedBase();
            NotifyProgress();
            if (checkCompletion) CheckCurrentStepCompletion();
        }

        private IEnumerator FocusInitialStep()
        {
            BeginViewportTransition();
            if (initialOverviewHold > 0f)
                yield return new WaitForSecondsRealtime(initialOverviewHold);

            while (CanvasLevelHard.IsShowRequestActive)
                yield return null;

            var hasDifficultyIntro = data != null
                && (data.difficulty == LevelDifficulty.Hard
                    || data.difficulty == LevelDifficulty.SuperHard);
            if (hasDifficultyIntro && postDifficultyPopupOverviewHold > 0f)
                yield return new WaitForSecondsRealtime(postDifficultyPopupOverviewHold);

            yield return builder.FocusCurrentStep(stepFocusTransitionDuration);

            EndViewportTransition();
            advanceRoutine = null;
            CheckCurrentStepCompletion();
        }

        private void CheckCurrentStepCompletion()
        {
            if (board.IsStepCleared()) OnStepCleared();
        }

        private void BeginViewportTransition()
        {
            builder.SetViewportTransitionActive(true);
            if (viewportTransitionLocked) return;
            viewportTransitionLocked = true;
            InteractionLock.AcquireInput();
        }

        private void RefreshViewportTransitionLockAfterBuild()
        {
            if (viewportTransitionLocked)
                InteractionLock.AcquireInput();
        }

        private void EndViewportTransition()
        {
            builder?.SetViewportTransitionActive(false);
            if (!viewportTransitionLocked) return;
            viewportTransitionLocked = false;
            InteractionLock.ReleaseInput();
        }

        private void CompleteLevel() => CompleteLevel(winDelay);

        private void CompleteLevel(float delayBeforeWin)
        {
            if (!GameEvents.TryCommitWin())
            {
                finished = false;
                return;
            }

            board.OnStepCleared -= OnStepCleared;
            HeartSystem.WinLevel();
            var completedLevel = GamePrefs.Level;
            bool isDailyChallenge = DongA.UI.ChallengeManager.IsChallengeSessionActive;
            if (!isDailyChallenge)
            {
                CampaignProgress.CompleteLevel(completedLevel);
                GamePrefs.Level = CampaignProgress.Current;
                GameManager.GetOrCreate()?.CheckHomeUnlockAfterLevelCompleted(completedLevel);
            }
            else
            {
                DongA.UI.ChallengeManager.Instance?.MarkChallengeWin();
            }
            PlayerPrefs.Save();
            StartCoroutine(RaiseWinAfterFill(delayBeforeWin));
        }

        private void HandleRevive(int _, string __)
        {
            if (!finished && board != null && board.IsStepCleared())
                OnStepCleared();
        }

        private IEnumerator RaiseWinAfterFill(float delayBeforeWin)
        {
            while (InteractionLock.IsLocked) yield return null;
            while (BoosterUnlockManager.TutorialActive) yield return null;
            if (finalCompletedColor != ColorState.None)
            {
                yield return board.PlayColorCompleteWave(finalCompletedColor);
                if (finalColorToWinWaveDelay > 0f)
                    yield return new WaitForSecondsRealtime(finalColorToWinWaveDelay);
            }
            if (data != null && data.IsSplit)
            {
                BeginViewportTransition();
                yield return builder.ShowOverview(data, overviewTransitionDuration);
                EndViewportTransition();
            }
            if (finalCompletedColor == ColorState.None && winWaveDelay > 0f)
                yield return new WaitForSecondsRealtime(winWaveDelay);
            GameplayHapticManager.AllColorAreasCompleted();
            GameBase.SoundManager.Instance?.PlayBoardCompletedSound();
            yield return board.PlayWinWave(builder.Backdrop);
            yield return new WaitForSecondsRealtime(delayBeforeWin);
            GameEvents.RaiseWin(data);
        }

        [ContextMenu("DEBUG: Win Level Now")]
        public void DebugWinLevel()
        {
            if (finished || autoWinRunning || board == null) return;
            StartCoroutine(RunDebugAutoWin());
        }

        [ContextMenu("DEBUG: Win Current Partition")]
        public void DebugWinCurrentPartition()
        {
            if (finished || autoWinRunning || board == null || data == null) return;
            StartCoroutine(RunDebugAutoWinCurrentPartition());
        }

        private IEnumerator RunDebugAutoWinCurrentPartition()
        {
            autoWinRunning = true;
            if (autoWinButton != null) autoWinButton.interactable = false;

            var targetStep = stepIndex;
            while (!finished && stepIndex == targetStep)
            {
                var completed = board.ActivateSwap(
                    Mathf.Max(1, autoWinBatchSize),
                    autoWinFlyScale,
                    0f);
                if (completed <= 0) break;

                while (InteractionLock.IsLocked) yield return null;
                if (autoWinBatchInterval > 0f)
                    yield return new WaitForSeconds(autoWinBatchInterval);
            }

            autoWinRunning = false;
            if (autoWinButton != null) autoWinButton.interactable = true;
        }

        private IEnumerator RunDebugAutoWin()
        {
            autoWinRunning = true;
            if (autoWinButton != null) autoWinButton.interactable = false;

            while (!finished)
            {
                var completed = board.ActivateSwap(
                    Mathf.Max(1, autoWinBatchSize),
                    autoWinFlyScale,
                    0f);
                if (completed <= 0) break;

                while (InteractionLock.IsLocked) yield return null;
                if (autoWinBatchInterval > 0f)
                    yield return new WaitForSeconds(autoWinBatchInterval);
            }

            autoWinRunning = false;
            if (finished) yield break;

            CancelScheduledAdvance();
            CompleteLevel(autoWinDelay);
        }

        [ContextMenu("DEBUG: Play Win Wave")]
        public void DebugPlayWinWave()
        {
            if (!Application.isPlaying || board == null) return;
            StartCoroutine(board.PlayWinWave());
        }
    }

