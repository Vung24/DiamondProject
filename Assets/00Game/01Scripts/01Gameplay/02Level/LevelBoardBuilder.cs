using System.Collections;
using DongA.GameDatas;
using DongA.UI;
using UnityEngine;
using UnityEngine.Tilemaps;

public partial class LevelBoardBuilder : MonoBehaviour
{
    public static LevelBoardBuilder Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => Current = null;

    [Header("Builders")]
    [SerializeField] private BoardVisualBuilder visualBuilder;
    [SerializeField] private BoardContentBuilder contentBuilder;
    [SerializeField] private TrayBuilder trayBuilder;
    [SerializeField] private BoardViewportFitter viewportFitter;

    [Header("References")]
    [SerializeField] private Board board;
    [SerializeField] private Tray tray;
    [SerializeField] private GameUIManager gameUI;
    [SerializeField] private Tilemap boardTilemap;
    [SerializeField] private BoardOutlineRenderer boardOutlineRenderer;
    [SerializeField] private Transform boardCellRoot;
    [SerializeField] private Transform itemRoot;
    [SerializeField] private Transform trayCellRoot;
    [SerializeField] private BoardPinchZoom boardPinchZoom;

    [Header("Prefabs")]
    [SerializeField] private BoardCell boardCellPrefab;
    [SerializeField] private Item itemPrefab;

    [Header("Board")]
    [SerializeField] private BoardColorMap boardColorMap;
    [SerializeField] private AllBoardTile allBoardTile;
    [SerializeField] private Transform contentRoot;
    [SerializeField] private bool centerBoard = true;
    [SerializeField] private float cellSize = 1f;

    [Header("Tray (legacy scene configuration)")]
    [SerializeField] private Transform trayCellUIContainer;
    [SerializeField] private float traySlotHorizontalSpacing = 8f;
    [SerializeField] private float traySlotVerticalSpacing = 8f;
    [SerializeField] private GameObject addTrayVfxPrefab;
    [SerializeField] private float trayPopDuration = 0.25f;
    [SerializeField] private float trayPopStagger = 0.04f;
    [SerializeField] private float trayVfxLife = 1.5f;

    private readonly TrayBuilder.Config trayConfig = new TrayBuilder.Config();

    public bool CanAddTrayRow => trayBuilder != null && trayBuilder.CanAddTrayRow;
    public Board Board => board;
    public Tray Tray => tray;
    public GameUIManager GameUI => gameUI;
    public BoardBackdropRenderer Backdrop =>
        contentBuilder != null ? contentBuilder.Backdrop : null;
    public BoardPinchZoom BoardPinchZoom => boardPinchZoom;
    public Transform BoardContentRoot => contentRoot;
    public BoardColorMap PreviewColorMap => boardColorMap;
    public event System.Action OnTrayChanged
    {
        add
        {
            EnsureBuilders();
            if (trayBuilder != null) trayBuilder.OnTrayChanged += value;
        }
        remove
        {
            if (trayBuilder != null) trayBuilder.OnTrayChanged -= value;
        }
    }

    public RectTransform TrayContainer => trayBuilder != null ? trayBuilder.TrayContainer : null;
    public float TraySlotSize => trayBuilder != null ? trayBuilder.TraySlotSize : 0f;
    public float TraySlotHorizontalSpacing =>
        trayBuilder != null ? trayBuilder.TraySlotHorizontalSpacing : traySlotHorizontalSpacing;
    public float TraySlotVerticalSpacing =>
        trayBuilder != null ? trayBuilder.TraySlotVerticalSpacing : traySlotVerticalSpacing;
    public int TrayPerRow => trayBuilder != null ? trayBuilder.TrayPerRow : 0;
    public int TrayRowCount => trayBuilder != null ? trayBuilder.TrayRowCount : 0;
    public LevelDifficulty CurrentDifficulty { get; private set; } = LevelDifficulty.Normal;

    private void Awake() => Current = this;

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    public void Build(LevelData data) => BuildStep(data, 0);

    public void BuildStep(LevelData data, int stepIndex) => BuildStep(data, stepIndex, false);

    public void BuildStep(LevelData data, int stepIndex, bool fitOverview)
    {
        if (data == null || board == null || boardCellPrefab == null)
        {
            Debug.LogWarning("LevelBoardBuilder: Missing data, board, or boardCellPrefab.");
            return;
        }

        EnsureBuilders();
        if (visualBuilder == null || contentBuilder == null)
        {
            Debug.LogError("LevelBoardBuilder: required prebuilt builders are missing.", this);
            return;
        }

        if (stepIndex == 0)
        {
            SyncLevelNumber(data.name);
            CurrentDifficulty = data.difficulty;
        }
        InteractionLock.Reset();
        ConfigureBuilders();

        if (viewportFitter != null) viewportFitter.ResetContentForBuild();
        else if (contentRoot != null) contentRoot.localScale = Vector3.one;
        if (trayCellRoot != null && trayCellRoot != trayCellUIContainer && trayCellRoot != tray?.transform)
            ClearChildren(trayCellRoot);

        visualBuilder.Build(data, stepIndex, fitOverview);
        var cells = contentBuilder.Build(data, stepIndex);
        if (data.IsSplit && !fitOverview)
            contentBuilder.ShowFocusedStepVisual();
        else
            contentBuilder.ShowOverviewVisual();
        board.SetBoardCells(cells);

        if (trayBuilder != null && stepIndex == 0)
        {
            trayBuilder.Build(data, board);
            if (data.difficulty == LevelDifficulty.Hard
                || data.difficulty == LevelDifficulty.SuperHard)
                trayBuilder.AddTrayRow(ignoreUnlock: true);

            if (GamePrefs.HasStorageSlot)
                trayBuilder.AddTrayRow(ignoreUnlock: true);
        }
        else
        {
            // A partition rebuild only replaces the board content. Keep the current
            // tray capacity (including runtime-added rows) instead of rebuilding it.
            tray?.BindBoard(board);
        }

        board.RebuildCache();
        board.InitializeColorCompletion();
        LastThreeGemsHint.Current?.RestartForPartition(board);
        if (fitOverview && data.IsSplit)
            viewportFitter?.Fit(data, visualBuilder, FullRegion(data));
        else
            viewportFitter?.Fit(board, data.StepRegion(stepIndex));
        WarmupTrayFlyer(cells);

        if (gameUI != null && stepIndex == 0)
        {
            gameUI.SetLevelDifficulty(data.difficulty);
            if (data.timeLimitSeconds > 0)
                gameUI.SetDuration(data.timeLimitSeconds);
        }

        if (stepIndex == 0)
            ShowLevelDifficultyPopup(data.difficulty);
    }

    public IEnumerator FocusCurrentStep(float duration)
    {
        yield return AnimateViewportAndVisualChange(duration, null, showFocused: true);
    }

    public IEnumerator ShowOverview(LevelData data, float duration)
    {
        yield return AnimateViewportAndVisualChange(duration, data, showFocused: false);
    }

    private IEnumerator AnimateViewportAndVisualChange(
        float duration,
        LevelData overviewData,
        bool showFocused)
    {
        var safeDuration = Mathf.Max(0f, duration);
        var transition = new SplitVisualTransition(this, showFocused);

        if (viewportFitter != null)
        {
            if (showFocused)
                yield return viewportFitter.FitAnimated(board, safeDuration, transition.Update);
            else if (overviewData != null)
                yield return viewportFitter.FitAnimated(
                    overviewData,
                    visualBuilder,
                    FullRegion(overviewData),
                    safeDuration,
                    transition.Update);
        }
        else if (safeDuration > 0f)
        {
            var elapsed = 0f;
            transition.Update(0f);
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                transition.Update(Mathf.Clamp01(elapsed / safeDuration));
                yield return null;
            }
        }

        if (!transition.HasSwitched) ApplySplitVisual(showFocused);
        SetSplitVisualAlpha(1f);
    }

    private void ApplySplitVisual(bool showFocused)
    {
        if (showFocused)
        {
            visualBuilder?.ShowFocusedStepVisual();
            contentBuilder?.ShowFocusedStepVisual();
        }
        else
        {
            visualBuilder?.ShowOverviewVisual();
            contentBuilder?.ShowOverviewVisual();
        }
    }

    private void SetSplitVisualAlpha(float alpha)
    {
        visualBuilder?.SetInactiveStepVisualAlpha(alpha);
        visualBuilder?.SetOutlineAlpha(alpha);
        contentBuilder?.SetInactiveStepVisualAlpha(alpha);
    }

    public void SetViewportTransitionActive(bool active)
    {
        if (boardPinchZoom != null)
            boardPinchZoom.SetViewportTransitionActive(active);
    }

    public bool AddTrayRow(bool ignoreUnlock = false)
    {
        EnsureBuilders();
        if (trayBuilder == null || !trayBuilder.AddTrayRow(ignoreUnlock))
            return false;

        return true;
    }

    private void EnsureBuilders()
    {
        if (visualBuilder == null)
            visualBuilder = GetComponent<BoardVisualBuilder>();
        if (contentBuilder == null)
            contentBuilder = GetComponent<BoardContentBuilder>();
    }

    private void ConfigureBuilders()
    {
        visualBuilder.Configure(
            boardTilemap,
            boardOutlineRenderer,
            boardColorMap,
            allBoardTile,
            centerBoard,
            cellSize);
        contentBuilder.Configure(
            board,
            visualBuilder,
            boardCellRoot,
            itemRoot,
            boardCellPrefab,
            itemPrefab);

        trayConfig.tray = tray;
        trayConfig.trayCellUIContainer = trayCellUIContainer;
        trayConfig.traySlotHorizontalSpacing = traySlotHorizontalSpacing;
        trayConfig.traySlotVerticalSpacing = traySlotVerticalSpacing;
        trayConfig.addTrayVfxPrefab = addTrayVfxPrefab;
        trayConfig.trayPopDuration = trayPopDuration;
        trayConfig.trayPopStagger = trayPopStagger;
        trayConfig.trayVfxLife = trayVfxLife;
        trayBuilder.Configure(trayConfig);

        var zoom = boardPinchZoom;
        viewportFitter.Configure(
            contentRoot,
            zoom != null ? zoom.GameCamera : Camera.main,
            zoom != null ? zoom.HudBackground : null,
            zoom != null ? zoom.TrayBackground : null,
            zoom);
    }

    private static void SyncLevelNumber(string levelName)
    {
        if (DongA.UI.ChallengeManager.Instance != null &&
            DongA.UI.ChallengeManager.Instance.IsActiveChallenge)
            return;

        if (TryParseLevelNumber(levelName, out var number) && GamePrefs.Level != number)
            GamePrefs.Level = number;
    }

    private static void WarmupTrayFlyer(System.Collections.Generic.IEnumerable<BoardCell> cells)
    {
        var trayFlyer = TrayFlyController.GetInstance();
        if (trayFlyer == null || cells == null) return;

        foreach (var cell in cells)
        {
            var renderer = cell?.OccupyingItem?.Renderer;
            if (renderer == null || renderer.sprite == null) continue;
            trayFlyer.WarmupVisual(renderer.sprite, renderer.color);
            return;
        }
    }

    private static void ShowLevelDifficultyPopup(LevelDifficulty difficulty)
    {
        if (difficulty != LevelDifficulty.Hard && difficulty != LevelDifficulty.SuperHard)
            return;

        var popupManager = PopupAddressableManager.Instance;
        if (popupManager == null)
        {
            Debug.LogWarning("LevelBoardBuilder: PopupAddressableManager is missing; cannot show level difficulty popup.");
            return;
        }

        CanvasLevelHard.BeginShowRequest();
        popupManager.ShowPopup<CanvasLevelHard>(
            CanvasLevelHard.AddressableKey,
            new DifficultyPopupHandler(difficulty).Show,
            CanvasLevelHard.CancelShowRequest);
    }

    private sealed class SplitVisualTransition
    {
        private const float SwitchPoint = 0.4f;

        private readonly LevelBoardBuilder builder;
        private readonly bool showFocused;

        public bool HasSwitched { get; private set; }

        public SplitVisualTransition(LevelBoardBuilder builder, bool showFocused)
        {
            this.builder = builder;
            this.showFocused = showFocused;
        }

        public void Update(float progress)
        {
            if (!HasSwitched && progress >= SwitchPoint)
            {
                builder.SetSplitVisualAlpha(0f);
                builder.ApplySplitVisual(showFocused);
                HasSwitched = true;
            }

            var alpha = progress < SwitchPoint
                ? 1f - Mathf.SmoothStep(0f, 1f, progress / SwitchPoint)
                : Mathf.SmoothStep(0f, 1f, (progress - SwitchPoint) / (1f - SwitchPoint));
            builder.SetSplitVisualAlpha(alpha);
        }
    }

    private sealed class DifficultyPopupHandler
    {
        private readonly LevelDifficulty difficulty;

        public DifficultyPopupHandler(LevelDifficulty difficulty)
        {
            this.difficulty = difficulty;
        }

        public void Show(CanvasLevelHard popup)
        {
            popup.Play(difficulty);
        }
    }

    private static bool TryParseLevelNumber(string name, out int number)
    {
        number = 0;
        if (string.IsNullOrEmpty(name)) return false;
        var index = 0;
        while (index < name.Length && !char.IsDigit(name[index])) index++;
        var start = index;
        while (index < name.Length && char.IsDigit(name[index])) index++;
        return index > start && int.TryParse(name.Substring(start, index - start), out number);
    }

    private static void ClearChildren(Transform root)
    {
        if (root == null) return;
        for (var i = root.childCount - 1; i >= 0; i--)
            Destroy(root.GetChild(i).gameObject);
    }

    private static RectInt FullRegion(LevelData data) =>
        new RectInt(0, 0, data.width, data.height);
}
