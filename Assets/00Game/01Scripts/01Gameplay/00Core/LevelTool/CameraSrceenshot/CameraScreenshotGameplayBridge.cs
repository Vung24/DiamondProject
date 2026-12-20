#if UNITY_EDITOR
using DG.Tweening;
using UnityEngine;

public enum CameraScreenshotLevelSource
{
    Campaign,
    DailyChallenge
}

public static class CameraScreenshotGameplayBridge
{
    public static bool CenterCurrentLevel { get; private set; }
    public static float CenterCurrentLevelZoom { get; private set; } = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        CenterCurrentLevel = false;
        CenterCurrentLevelZoom = 1f;
    }

    public static bool SetCenterCurrentLevel(bool enabled, float zoom)
    {
        CenterCurrentLevel = enabled;
        CenterCurrentLevelZoom = Mathf.Clamp(zoom, 0.5f, 2f);

        var builder = LevelBoardBuilder.Current;
        if (builder == null)
        {
            Debug.LogWarning("[CameraScreenshotTool] Không tìm thấy LevelBoardBuilder trong scene Game.");
            return false;
        }

        return builder.CameraToolApplyCenter(enabled);
    }

    public static bool LoadNextLevel(CameraScreenshotLevelSource source, int currentLevel)
    {
        int nextLevel = source == CameraScreenshotLevelSource.Campaign
            ? GamePrefs.Level + 1
            : currentLevel + 1;
        return LoadLevel(Mathf.Max(1, nextLevel), source);
    }

    public static bool LoadLevel(int levelNumber, CameraScreenshotLevelSource source)
    {
        SuppressGameplayHints();

        var loader = LevelLoader.Current;
        if (loader == null)
        {
            Debug.LogWarning("[CameraScreenshotTool] Không tìm thấy LevelLoader trong scene Game.");
            return false;
        }

        return loader.CameraToolLoadLevel(
            Mathf.Max(1, levelNumber),
            source == CameraScreenshotLevelSource.DailyChallenge);
    }

    private static void SuppressGameplayHints()
    {
        var hint = LastThreeGemsHint.Current;
        if (hint != null) hint.CameraToolSuppress();
    }
}

public partial class BoardViewportFitter
{
    internal bool CameraToolFit(Board targetBoard)
    {
        if (!CameraToolTryCalculateBoardPose(targetBoard, out var pose)) return false;
        ApplyAndComplete(pose);
        return true;
    }

    internal bool CameraToolFit(LevelData data, BoardVisualBuilder visualBuilder, RectInt region)
    {
        if (!CameraToolTryCalculateRegionPose(data, visualBuilder, region, out var pose)) return false;
        ApplyAndComplete(pose);
        return true;
    }

    private bool CameraToolTryCalculateBoardPose(Board targetBoard, out FitPose pose)
    {
        pose = default;
        if (targetBoard == null || !PrepareMeasurement()) return false;

        var savedPosition = contentRoot.localPosition;
        var savedScale = contentRoot.localScale;
        try
        {
            SetCanonicalPose();
            if (!TryGetBoardBounds(targetBoard, out var bounds)) return false;
            return CameraToolTryCalculatePose(bounds, out pose);
        }
        finally
        {
            contentRoot.localPosition = savedPosition;
            contentRoot.localScale = savedScale;
        }
    }

    private bool CameraToolTryCalculateRegionPose(
        LevelData data,
        BoardVisualBuilder visualBuilder,
        RectInt region,
        out FitPose pose)
    {
        pose = default;
        if (data == null || visualBuilder == null || !PrepareMeasurement()) return false;

        var savedPosition = contentRoot.localPosition;
        var savedScale = contentRoot.localScale;
        try
        {
            SetCanonicalPose();
            if (!visualBuilder.TryGetBounds(data, region, out var bounds, out _)) return false;
            return CameraToolTryCalculatePose(bounds, out pose);
        }
        finally
        {
            contentRoot.localPosition = savedPosition;
            contentRoot.localScale = savedScale;
        }
    }

    private bool CameraToolTryCalculatePose(Bounds boardBounds, out FitPose pose)
    {
        pose = default;
        Rect cameraRect = gameCamera.pixelRect;
        if (cameraRect.width <= 1f || cameraRect.height <= 1f) return false;

        float depth = WorldDepth();
        var bottomLeft = gameCamera.ScreenToWorldPoint(
            new Vector3(cameraRect.xMin, cameraRect.yMin, depth));
        var topRight = gameCamera.ScreenToWorldPoint(
            new Vector3(cameraRect.xMax, cameraRect.yMax, depth));
        float availableHeight = Mathf.Abs(topRight.y - bottomLeft.y);
        if (availableHeight <= 0f) return false;

        var boardCenterLocal = contentRoot.InverseTransformPoint(boardBounds.center);
        float scale = availableHeight / Mathf.Max(0.0001f, boardBounds.size.y);
        scale = Mathf.Max(
            0.0001f,
            scale * 0.985f * fitScaleMultiplier *
            CameraScreenshotGameplayBridge.CenterCurrentLevelZoom);
        contentRoot.localScale = Vector3.one * scale;

        var cameraCenter = (bottomLeft + topRight) * 0.5f;
        var scaledCenter = contentRoot.TransformPoint(boardCenterLocal);
        var targetWorld = contentRoot.position + (cameraCenter - scaledCenter);
        contentRoot.position = new Vector3(targetWorld.x, targetWorld.y, contentRoot.position.z);

        pose.localPosition = contentRoot.localPosition;
        pose.localScale = contentRoot.localScale;
        return true;
    }
}

public partial class Item
{
    internal void CameraToolMoveToCellImmediate(BoardCell targetCell, bool lockInBoard)
    {
        if (targetCell == null) return;

        flyAnim?.StopImmediate();
        transform.DOKill();
        if (boardFlyLockHeld)
        {
            boardFlyLockHeld = false;
            InteractionLock.Release();
        }

        DetachFromCurrent();
        targetCell.Place(this);
        BindBoard(targetCell.Board);
        CurrentCell = targetCell;
        CurrentTrayCell = null;
        IsLockedInBoard = lockInBoard;
        liftItem?.CancelLift();
        SetSelected(false);
        SetFlying(false);
        SetBoardFlySorting(false);
        SetWorldRendererVisible(true);
        AttachTo(targetCell.transform);
        RefreshSprite();
    }
}

public partial class Board
{
    internal int CameraToolArrangeAllGems()
    {
        CancelSelection();

        int completed = 0;
        int guard = Mathf.Max(1, boardCells.Count * 2);
        while (completed < guard)
        {
            var gem = FindPrioritizedSwapGem(out var target, out var displaced);
            if (gem == null || target == null) break;

            var sourceCell = gem.CurrentCell;
            gem.CameraToolMoveToCellImmediate(target, true);

            if (displaced != null && displaced != gem && sourceCell != null)
            {
                displaced.CameraToolMoveToCellImmediate(
                    sourceCell,
                    sourceCell.AcceptsColorState(displaced.ColorState));
            }

            completed++;
        }

        return completed;
    }
}

public partial class BoardContentBuilder
{
    internal void CameraToolShowSolvedOverview()
    {
        if (backdropData == null) return;
        Backdrop.ShowSolved(backdropData);
    }
}

public partial class LevelBoardBuilder
{
    private LevelData cameraToolCurrentLevel;

    internal bool CameraToolApplyCenter(bool enabled)
    {
        if (viewportFitter == null || board == null) return false;
        if (!enabled) return viewportFitter.Fit(board, default);

        if (cameraToolCurrentLevel != null
            && cameraToolCurrentLevel.IsSplit
            && visualBuilder != null)
        {
            return viewportFitter.CameraToolFit(
                cameraToolCurrentLevel,
                visualBuilder,
                FullRegion(cameraToolCurrentLevel));
        }

        return viewportFitter.CameraToolFit(board);
    }

    internal void CameraToolPrepareSolvedView(LevelData data)
    {
        if (data == null || board == null) return;

        cameraToolCurrentLevel = data;
        EnsureBuilders();
        board.CameraToolArrangeAllGems();
        visualBuilder?.ShowOverviewVisual();
        contentBuilder?.CameraToolShowSolvedOverview();

        if (viewportFitter == null) return;
        RectInt region = FullRegion(data);
        if (CameraScreenshotGameplayBridge.CenterCurrentLevel)
            viewportFitter.CameraToolFit(data, visualBuilder, region);
        else
            viewportFitter.Fit(data, visualBuilder, region);
    }
}

public partial class LevelStepController
{
    internal void CameraToolBegin(LevelData level)
    {
        StopAllCoroutines();
        CancelInvoke();
        advanceRoutine = null;
        EndViewportTransition();
        autoWinRunning = false;
        if (autoWinButton != null) autoWinButton.interactable = true;

        Begin(level);

        StopAllCoroutines();
        advanceRoutine = null;
        EndViewportTransition();
        finished = true;
        builder.CameraToolPrepareSolvedView(level);
    }
}

public partial class LevelLoader
{
    internal bool CameraToolLoadLevel(int levelNumber, bool useChallengeLevels)
    {
        levelNumber = Mathf.Max(1, levelNumber);
        string resourceFolder = useChallengeLevels
            ? ChallengeLevelResourceFolder
            : levelResourceFolder;
        var data = LoadByLevelNumber(levelNumber, resourceFolder);
        if (data == null)
        {
            Debug.LogWarning(
                $"LevelLoader: cannot load {resourceFolder}/level_{levelNumber:00} for Camera Screenshot.");
            return false;
        }

        if (!useChallengeLevels)
            GamePrefs.Level = levelNumber;
        if (stepController != null)
        {
            stepController.CameraToolBegin(data);
        }
        else if (builder != null)
        {
            builder.Build(data);
            builder.CameraToolPrepareSolvedView(data);
            GameEvents.RaiseLevelStarted(data);
        }
        else
        {
            Debug.LogWarning("LevelLoader: builder/stepController not assigned.");
            return false;
        }

        return true;
    }
}

public sealed partial class LastThreeGemsHint
{
    internal void CameraToolSuppress()
    {
        SetAllGlowsActive(false);
        enabled = false;
    }
}
#endif
