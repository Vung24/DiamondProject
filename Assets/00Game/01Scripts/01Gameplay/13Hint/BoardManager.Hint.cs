using System;
using UnityEngine;

public partial class BoardManager
{
    public event Action<HintTapInfo> HintTapTracked;

    private bool TryHandlePlacementTap(
        Vector2 worldPos,
        Vector2 screenPos,
        BoardCell tappedCell,
        Item tappedItem,
        Item lockedHit)
    {
        if (lockedHit != null && lockedHit.CurrentCell != null)
        {
            if (board.TryPlaceSelectionAround(lockedHit.CurrentCell, lockedTapSearchCells))
            {
                PublishHintTap(HintTapKind.ValidAction, lockedHit.CurrentCell, lockedHit);
            }
            else
            {
                PublishHintTap(HintTapKind.CompletedItem, lockedHit.CurrentCell, lockedHit);
            }
            return true;
        }



        if (board.TryPlaceSelectionNear(worldPos, ToleranceFor(placementToleranceCells)))
        {
            PublishHintTap(HintTapKind.ValidAction, tappedCell, tappedItem);
            return true;
        }



        if (board.TryPlaceSelectionNearTray(screenPos, trayTapToleranceSlots))
        {
            PublishHintTap(HintTapKind.ValidAction, tappedCell, tappedItem);
            return true;
        }

        return false;
    }

    private Item ResolveLockedBoardItemAt(Vector2 worldPos)
    {
        Item best = null;
        var bestDist = float.MaxValue;
        foreach (var hit in Physics2D.OverlapPointAll(worldPos))
        {
            var item = ResolveHitItem(hit) ?? hit.GetComponent<BoardCell>()?.OccupyingItem;
            if (item == null
                || item.CurrentTrayCell != null
                || item.IsFlying
                || !item.IsLockedInBoard)
                continue;
            var dist = ((Vector2)item.transform.position - worldPos).sqrMagnitude;
            if (dist >= bestDist) continue;
            bestDist = dist;
            best = item;
        }
        return best;
    }

    private BoardCell ResolveBoardCellAt(Vector2 worldPos, Item tappedItem)
    {
        if (tappedItem != null && tappedItem.CurrentCell != null)
            return tappedItem.CurrentCell;

        foreach (var hit in Physics2D.OverlapPointAll(worldPos))
        {
            var cell = hit.GetComponent<BoardCell>() ?? hit.GetComponentInParent<BoardCell>();
            if (cell != null) return cell;
        }

        return board != null && board.TryGetCellAtWorldPosition(worldPos, out var nearestCell, ToleranceFor(0.65f))
            ? nearestCell
            : null;
    }

    private HintTapKind ClassifyHintTap(BoardCell tappedCell, Item tappedItem)
    {
        if (tappedItem != null && tappedItem.CurrentTrayCell == null && tappedItem.IsLockedInBoard)
            return HintTapKind.CompletedItem;
        if (tappedCell != null && tappedCell.IsEmpty)
            return HintTapKind.EmptyCell;
        return HintTapKind.Other;
    }

    private void PublishHintTap(HintTapKind kind, BoardCell cell, Item item)
    {
        HintTapTracked?.Invoke(new HintTapInfo(kind, cell, item));
    }
}
