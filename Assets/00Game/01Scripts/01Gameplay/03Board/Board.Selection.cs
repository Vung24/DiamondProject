using System;
using System.Collections.Generic;
using UnityEngine;


public partial class Board
{
    private readonly List<Item> selectedItems = new List<Item>();
    private Item selectionRoot;


    private readonly Dictionary<Item, int> selectionPickPriority = new Dictionary<Item, int>();

    public bool HasSelection => selectedItems.Count > 0;

    public ColorState SelectedColor =>
        selectedItems.Count > 0 && selectedItems[0] != null ? selectedItems[0].ColorState : ColorState.None;

    public bool SelectGemAtWorldPosition(Vector2 worldPos) => SelectGem(FindClosestSelectableItem(worldPos));

    public bool SelectTrayGemNearScreenPoint(Vector2 screenPos, float paddingSlots)
    {
        return tray != null
            && tray.TryGetOccupiedItemNearScreenPoint(screenPos, paddingSlots, out var item)
            && SelectGem(item);
    }

    public bool SelectGem(Item item)
    {
        if (item == null || item.IsLockedInBoard || item.IsFlying) return false;

        GameBase.SoundManager.Instance?.PlayTapDiamondSound();

        if (item.IsSelected)
        {

            if (item.CurrentTrayCell != null)
                CancelSelectionByUser();
            return true;
        }

        Func<TrayCell, IEnumerable<TrayCell>> trayNeighbors = tray != null ? tray.GetNeighborCells : null;
        var selectedGroup = BoardBFS.CollectConnectedGroup(item, GetBoardNeighbors, trayNeighbors);
        if (selectedGroup.Count == 0) return false;

        AssignSelectionPriorityByTargetColor(item, selectedGroup);

        selectionRoot = ResolveSelectionRoot(item, selectedGroup);
        ApplySelection(selectedGroup);
        GameplayHapticManager.DiamondSelected();
        return true;
    }



    private void AssignSelectionPriorityByTargetColor(Item tappedItem, List<Item> selectedGroup)
    {
        selectionPickPriority.Clear();
        if (tappedItem?.CurrentCell == null || selectedGroup == null || selectedGroup.Count == 0)
            return;

        var selectableItems = new HashSet<Item>();
        foreach (var selectedItem in selectedGroup)
            if (selectedItem?.CurrentCell != null) selectableItems.Add(selectedItem);
        if (!selectableItems.Contains(tappedItem)) return;

        var priorityByTargetColor = new Dictionary<ColorState, int>();
        var visitedItems = new HashSet<Item>();
        var queue = new Queue<Item>();
        queue.Enqueue(tappedItem);

        while (queue.Count > 0)
        {
            var currentItem = queue.Dequeue();
            if (currentItem == null || !selectableItems.Contains(currentItem) || !visitedItems.Add(currentItem))
                continue;

            var boardColor = GetPrimaryTargetColor(currentItem.CurrentCell);
            if (boardColor != ColorState.None && !priorityByTargetColor.ContainsKey(boardColor))
                priorityByTargetColor[boardColor] = priorityByTargetColor.Count;

            foreach (var neighborCell in GetBoardNeighbors(currentItem.CurrentCell))
            {
                var neighborItem = neighborCell?.OccupyingItem;
                if (neighborItem != null && selectableItems.Contains(neighborItem) && !visitedItems.Contains(neighborItem))
                    queue.Enqueue(neighborItem);
            }
        }

        var fallbackPriority = priorityByTargetColor.Count;
        foreach (var item in selectedGroup)
        {
            if (item == null) continue;
            var boardColor = GetPrimaryTargetColor(item.CurrentCell);
            selectionPickPriority[item] = boardColor != ColorState.None
                && priorityByTargetColor.TryGetValue(boardColor, out var priority)
                    ? priority
                    : fallbackPriority;
        }
    }

    public void CancelSelection()
    {
        selectionRoot = null;
        selectionPickPriority.Clear();
        ApplySelection(null);
    }

    public void CancelSelectionByUser()
    {
        var landingItem = selectionRoot != null && selectedItems.Contains(selectionRoot)
            ? selectionRoot
            : FindFirstValidItem(selectedItems);

        selectionRoot = null;
        selectionPickPriority.Clear();
        ApplySelection(null, landingItem);
    }

    private Item FindClosestSelectableItem(Vector2 worldPos)
    {
        Item closestItem = null;
        var nearestDistanceSquared = float.MaxValue;

        foreach (var cell in boardCells)
        {
            var item = cell?.OccupyingItem;
            if (item == null || item.IsLockedInBoard || item.IsFlying) continue;
            var itemCollider = item.Collider;
            if (itemCollider != null && !itemCollider.OverlapPoint(worldPos)) continue;
            var distanceSquared = ((Vector2)item.transform.position - worldPos).sqrMagnitude;
            if (distanceSquared < nearestDistanceSquared) { nearestDistanceSquared = distanceSquared; closestItem = item; }
        }

        return closestItem;
    }

    private Item ResolveSelectionRoot(Item tappedItem, IReadOnlyCollection<Item> selectedGroup)
    {
        if (tappedItem == null) return null;
        if (tappedItem.CurrentTrayCell == null) return tappedItem;

        Item firstTrayItem = null;
        foreach (var item in selectedGroup)
        {
            if (item?.CurrentTrayCell == null) continue;
            if (firstTrayItem == null
                || item.CurrentTrayCell.SlotIndex < firstTrayItem.CurrentTrayCell.SlotIndex)
                firstTrayItem = item;
        }
        return firstTrayItem ?? tappedItem;
    }

    private int GetSelectionPriority(Item item)
        => item != null && selectionPickPriority.TryGetValue(item, out var priority) ? priority : 0;

    private void RefreshSelectionAfterPlacement(IEnumerable<Item> placedItems)
    {
        var placedItemSet = CreateValidItemSet(placedItems);
        var remainingItems = new List<Item>();
        foreach (var item in selectedItems)
            if (item != null && !item.IsLockedInBoard && !placedItemSet.Contains(item))
                remainingItems.Add(item);

        foreach (var item in placedItemSet)
            selectionPickPriority.Remove(item);

        if (remainingItems.Count == 0)
            selectionRoot = null;
        else if (selectionRoot == null || !remainingItems.Contains(selectionRoot))
            // selectedItems is kept in BFS order from the original tap. When
            // the old root has just been placed, continue from its nearest
            // remaining item instead of falling back to board row/column order.
            selectionRoot = remainingItems[0];

        ApplySelection(remainingItems.Count == 0 ? null : remainingItems);
    }

    private void CommitSelectionForScheduledTray(IEnumerable<Item> placedItems)
    {
        var placedItemSet = CreateValidItemSet(placedItems);
        if (placedItemSet.Count == 0) return;

        for (var i = selectedItems.Count - 1; i >= 0; i--)
        {
            var item = selectedItems[i];
            if (item == null || item.IsLockedInBoard || placedItemSet.Contains(item))
                selectedItems.RemoveAt(i);
        }

        foreach (var item in placedItemSet)
            selectionPickPriority.Remove(item);

        if (selectedItems.Count == 0)
            selectionRoot = null;
        else if (selectionRoot == null || !selectedItems.Contains(selectionRoot))
            selectionRoot = selectedItems[0];
    }

    private void ApplySelection(IReadOnlyCollection<Item> newSelection, Item returnHapticItem = null)
    {
        foreach (var item in selectedItems)
        {
            if (item == null) continue;
            item.SetSelected(false);
            item.ToggleLift(
                false,
                item == returnHapticItem
                    ? GameplayHapticManager.DiamondReturnedToPosition
                    : (Action)null);
        }
        selectedItems.Clear();

        if (newSelection == null) return;
        foreach (var item in newSelection)
        {
            if (item == null) continue;
            item.SetSelected(true);
            item.ToggleLift(true);
            selectedItems.Add(item);
        }
    }

    private static Item FindFirstValidItem(IEnumerable<Item> items)
    {
        if (items == null) return null;
        foreach (var item in items)
            if (item != null) return item;
        return null;
    }

    private static HashSet<Item> CreateValidItemSet(IEnumerable<Item> items)
    {
        var result = new HashSet<Item>();
        if (items == null) return result;
        foreach (var item in items)
            if (item != null) result.Add(item);
        return result;
    }
}
