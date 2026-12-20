using UnityEngine;

public partial class Board
{
    public event System.Action OnBoardRebuilt;

    public bool TryGetHintPlacementCell(
        ColorState color,
        BoardCell sourceCell,
        out BoardCell cell)
    {
        cell = null;
        var bestSqr = float.MaxValue;
        var sourcePos = sourceCell != null ? (Vector2)sourceCell.transform.position : Vector2.zero;

        foreach (var candidate in boardCells)
        {
            if (candidate == null || !candidate.IsEmpty || !candidate.AcceptsColorState(color))
                continue;

            var sqr = sourceCell != null
                ? ((Vector2)candidate.transform.position - sourcePos).sqrMagnitude
                : 0f;
            if (cell != null && sqr >= bestSqr) continue;

            cell = candidate;
            bestSqr = sqr;
        }

        return cell != null;
    }

    public bool TryGetHintTarget(Item excludedItem, out Item item)
    {
        item = null;
        var trayHasSpace = tray != null && tray.GetFirstEmptyCell() != null;
        Item excludedPreferred = null;
        Item fallback = null;
        Item excludedFallback = null;

        foreach (var cell in boardCells)
        {
            var candidate = cell?.OccupyingItem;
            if (!IsHintCandidate(candidate)) continue;

            if (HasHintEmptyCell(candidate.ColorState))
            {
                if (candidate != excludedItem)
                {
                    item = candidate;
                    return true;
                }

                excludedPreferred ??= candidate;
                continue;
            }

            if (!trayHasSpace) continue;
            if (candidate == excludedItem)
                excludedFallback ??= candidate;
            else if (fallback == null)
                fallback = candidate;
        }

        item = excludedPreferred ?? fallback ?? excludedFallback;
        return item != null;
    }

    private bool IsHintCandidate(Item item)
    {
        return item != null
            && item.CurrentCell != null
            && item.CurrentTrayCell == null
            && !item.IsLockedInBoard
            && !item.IsFlying
            && !item.IsSelected;
    }

    private bool HasHintEmptyCell(ColorState color)
    {
        foreach (var cell in boardCells)
            if (cell != null && cell.IsEmpty && cell.AcceptsColorState(color))
                return true;
        return false;
    }
}
