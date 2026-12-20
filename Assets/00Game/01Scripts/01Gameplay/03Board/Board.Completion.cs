using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class Board
{
    public event Action OnStepCleared;
    public event Action OnBoardChanged;
    public event Action<ColorState> OnColorCompleted;

    private readonly HashSet<ColorState> notifiedCompletedColors = new HashSet<ColorState>();
    private bool isColorCompletionInitialized;
    private bool suppressNextColorCompleteWave;

    public bool IsStepCleared()
    {
        var hasBoardItems = false;
        foreach (var cell in boardCells)
        {
            var item = cell?.OccupyingItem;
            if (item == null) continue;
            hasBoardItems = true;
            if (!item.IsLockedInBoard) return false;
        }
        if (tray != null)
            foreach (var trayCell in tray.Cells)
                if (trayCell?.OccupyingItem != null) return false;
        return hasBoardItems;
    }

    private void EvaluateBoardCompletion()
    {
        OnBoardChanged?.Invoke();
        EvaluateColorCompletion();
        if (IsStepCleared()) OnStepCleared?.Invoke();
    }

    public void InitializeColorCompletion()
    {
        notifiedCompletedColors.Clear();
        foreach (var color in GetBoardColors())
            if (IsColorComplete(color)) notifiedCompletedColors.Add(color);
        isColorCompletionInitialized = true;
    }

    private void EvaluateColorCompletion()
    {
        if (!isColorCompletionInitialized) return;
        foreach (var color in GetBoardColors())
        {
            if (notifiedCompletedColors.Contains(color) || !IsColorComplete(color)) continue;
            notifiedCompletedColors.Add(color);
            suppressNextColorCompleteWave = false;
            OnColorCompleted?.Invoke(color);
            if (!suppressNextColorCompleteWave)
                StartCoroutine(PlayColorCompleteWhenSettled(color));
            suppressNextColorCompleteWave = false;
        }
    }

    public void SuppressNextColorCompleteWave() => suppressNextColorCompleteWave = true;

    private bool IsColorComplete(ColorState color)
    {
        var hasTargetCells = false;
        foreach (var cell in boardCells)
        {
            if (cell == null || !cell.AcceptsColorState(color)) continue;
            hasTargetCells = true;
            var item = cell.OccupyingItem;
            if (item == null || !item.IsLockedInBoard || item.ColorState != color) return false;
        }
        return hasTargetCells;
    }

    private HashSet<ColorState> GetBoardColors()
    {
        var colors = new HashSet<ColorState>();
        foreach (var cell in boardCells)
        {
            if (cell == null) continue;
            foreach (var acceptedColor in cell.AcceptedColorStates)
                if (acceptedColor != ColorState.None) colors.Add(acceptedColor);
        }
        return colors;
    }

    private IEnumerator PlayColorCompleteWhenSettled(ColorState color)
    {
        while (InteractionLock.IsLocked) yield return null;
        if (IsStepCleared()) yield break;
        yield return PlayCompletionWave(color, false);
    }

    public IEnumerator PlayWinWave(BoardBackdropRenderer backdrop = null) =>
        PlayCompletionWave(ColorState.None, true, backdrop);


    public IEnumerator PlayColorCompleteWave(ColorState color) => PlayCompletionWave(color, false);

    private IEnumerator PlayCompletionWave(
        ColorState color,
        bool includeAllColors,
        BoardBackdropRenderer backdrop = null)
    {
        var targetItems = new List<Item>();
        var uniqueItems = new HashSet<Item>();
        foreach (var cell in boardCells)
        {
            var item = cell != null ? cell.OccupyingItem : null;
            if (item == null) continue;
            if (!includeAllColors && (item.ColorState != color || !item.IsLockedInBoard)) continue;
            if (uniqueItems.Add(item)) targetItems.Add(item);
        }

        var useBackdrop = includeAllColors && backdrop != null && backdrop.CellCount > 0;

        var minimumWaveCoordinate = float.MaxValue;
        var maximumWaveCoordinate = float.MinValue;
        foreach (var item in targetItems)
        {
            var position = item.transform.position;
            var waveCoordinate = position.x - position.y;
            if (waveCoordinate < minimumWaveCoordinate) minimumWaveCoordinate = waveCoordinate;
            if (waveCoordinate > maximumWaveCoordinate) maximumWaveCoordinate = waveCoordinate;
        }

        // Sóng phải liên tục qua cả gem thật lẫn vùng backdrop nên dùng chung một dải toạ độ.
        if (useBackdrop && backdrop.TryGetWaveCoordinateRange(out var backdropMinimum, out var backdropMaximum))
        {
            if (backdropMinimum < minimumWaveCoordinate) minimumWaveCoordinate = backdropMinimum;
            if (backdropMaximum > maximumWaveCoordinate) maximumWaveCoordinate = backdropMaximum;
        }
        if (minimumWaveCoordinate == float.MaxValue) yield break;

        var waveSpan = Mathf.Max(0.0001f, maximumWaveCoordinate - minimumWaveCoordinate);
        var waveDuration = Mathf.Max(0f, winWaveDuration);

        var pendingItems = new List<Item>();
        var triggerTimes = new List<float>();
        foreach (var item in targetItems)
        {
            var position = item.transform.position;
            var waveCoordinate = position.x - position.y;
            pendingItems.Add(item);
            triggerTimes.Add((waveCoordinate - minimumWaveCoordinate) / waveSpan * waveDuration);
        }

        if (useBackdrop) backdrop.BeginWave(minimumWaveCoordinate, waveSpan, waveDuration);

        var elapsedTime = 0f;
        var remainingItemCount = pendingItems.Count;
        while (remainingItemCount > 0 || (useBackdrop && !backdrop.IsWaveFinished))
        {
            for (var i = 0; i < pendingItems.Count; i++)
            {
                if (pendingItems[i] == null || elapsedTime < triggerTimes[i]) continue;
                pendingItems[i].PlayCompleteVfx();
                pendingItems[i] = null;
                remainingItemCount--;
            }
            if (useBackdrop) backdrop.TickWave(elapsedTime);
            if (remainingItemCount <= 0 && (!useBackdrop || backdrop.IsWaveFinished)) break;
            yield return null;
            elapsedTime += Time.unscaledDeltaTime;
        }

        if (useBackdrop) backdrop.EndWave();
    }
}
