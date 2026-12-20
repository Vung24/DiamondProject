using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public partial class Board
{
    private struct TrayMoveCommand
    {
        public Item Item;
        public TrayCell TargetCell;
        public int TargetIndex;
        public float StartDelay;
    }

    private readonly List<TrayMoveCommand> scheduledTrayMoves = new List<TrayMoveCommand>(48);
    private int nextScheduledTrayMoveIndex;
    private int lastTrayMoveStartFrame = -1;
    private float trayMoveSchedulerTime;
    private float nextScheduledTrayMoveTime;
    private bool isTrayMoveBatchActive;

    private void Update()
    {
        if (!isTrayMoveBatchActive) return;
        trayMoveSchedulerTime += Mathf.Min(Time.deltaTime, 1f / 30f);
        TryStartNextScheduledTrayMove();
    }

    private void OnDisable()
    {
        if (isTrayMoveBatchActive)
            InteractionLock.Release();

        isTrayMoveBatchActive = false;
        scheduledTrayMoves.Clear();
        nextScheduledTrayMoveIndex = 0;
        nextScheduledTrayMoveTime = 0f;
    }

    public bool TryPlaceSelectionNear(Vector2 worldPos, float maxDistance)
    {
        if (selectedItems.Count == 0) return false;
        var nearestCell = FindNearestPlaceableCell(worldPos, maxDistance);
        return nearestCell != null && PlaceSelectionOnBoard(nearestCell);
    }

    private BoardCell FindNearestPlaceableCell(Vector2 worldPos, float maxDistance)
    {
        BoardCell nearestCell = null;
        var nearestDistanceSquared = maxDistance > 0f ? maxDistance * maxDistance : float.MaxValue;
        var firstSelectedItem = selectedItems[0];
        foreach (var cell in boardCells)
        {
            if (cell == null || !cell.Accepts(firstSelectedItem)) continue;
            var distanceSquared = ((Vector2)cell.transform.position - worldPos).sqrMagnitude;
            if (distanceSquared <= nearestDistanceSquared) { nearestDistanceSquared = distanceSquared; nearestCell = cell; }
        }
        return nearestCell;
    }

    public bool TryPlaceSelectionAround(BoardCell origin, int maxCellRadius)
    {
        if (selectedItems.Count == 0 || origin == null) return false;

        BoardCell nearestCell = null;
        var nearestDistanceSquared = float.MaxValue;
        var firstSelectedItem = selectedItems[0];
        var originPosition = (Vector2)origin.transform.position;
        foreach (var cell in boardCells)
        {
            if (cell == null || !cell.Accepts(firstSelectedItem)) continue;
            var cellRadius = Mathf.Max(Mathf.Abs(cell.BoardX - origin.BoardX), Mathf.Abs(cell.BoardY - origin.BoardY));
            if (cellRadius > maxCellRadius) continue;
            var distanceSquared = ((Vector2)cell.transform.position - originPosition).sqrMagnitude;
            if (distanceSquared < nearestDistanceSquared) { nearestDistanceSquared = distanceSquared; nearestCell = cell; }
        }
        return nearestCell != null && PlaceSelectionOnBoard(nearestCell);
    }

    public bool PlaceSelectionOnBoard(BoardCell targetCell)
    {
        if (targetCell == null)
        {
            Debug.LogWarning("PlaceSelectionOnBoard failed: targetCell is null.");
            return false;
        }

        if (selectedItems.Count == 0)
        {
            Debug.LogWarning("PlaceSelectionOnBoard failed: no selectedMove items.");
            return false;
        }

        if (!targetCell.Accepts(selectedItems[0]))
        {
            Debug.LogWarning(
                $"PlaceSelectionOnBoard failed: cell ({targetCell.BoardX}, {targetCell.BoardY}) does not accept item color {selectedItems[0].ColorState}.");
            return false;
        }

        var destinationCells = BoardBFS.CollectBoardPlacementRegion(targetCell, selectedItems[0], GetBoardNeighbors);
        if (destinationCells.Count == 0)
        {
            Debug.LogWarning(
                $"PlaceSelectionOnBoard failed: no reachable destination trayCells from ({targetCell.BoardX}, {targetCell.BoardY}).");
            return false;
        }

        var orderedItems = GetItemsInBoardPlacementOrder(selectedItems);
        if (selectionPickPriority.Count > 0)
            orderedItems = orderedItems.OrderBy(GetSelectionPriority).ToList();
        var count = Mathf.Min(orderedItems.Count, destinationCells.Count);
        var placedItems = new List<Item>(count);
        var delay = 0f;
        var lastTrayDepartureDelay = -1f;
        var matchedCount = 0;

        for (var i = 0; i < count; i++)
            if (destinationCells[i].AcceptsColorState(orderedItems[i].ColorState))
                matchedCount++;

        var hapticMatchIndex = matchedCount > 0 ? (matchedCount - 1) / 2 : -1;
        var currentMatchIndex = 0;

        GameplayHapticManager.CorrectBoardCellTapped();

        for (var i = 0; i < count; i++)
        {
            var item = orderedItems[i];
            var destination = destinationCells[i];
            var leavesTray = item.CurrentTrayCell != null;
            var shouldLock = destination.AcceptsColorState(item.ColorState);
            Action onDescentMidpoint = null;
            if (shouldLock)
            {
                if (currentMatchIndex == hapticMatchIndex)
                    onDescentMidpoint = new CorrectLandingHaptic(matchedCount).Invoke;
                currentMatchIndex++;
            }
            item.MoveToCell(destination, shouldLock, delay, 1f, onDescentMidpoint);
            if (leavesTray) lastTrayDepartureDelay = delay;
            placedItems.Add(item);
            delay += GetFlightStaggerDelay(item);
        }

        CompactTrayAfterItemsDepart(lastTrayDepartureDelay);
        RefreshSelectionAfterPlacement(placedItems);
        HeartSystem.RecordMove();
        EvaluateBoardCompletion();
        return count > 0;
    }

    private sealed class CorrectLandingHaptic
    {
        private readonly int diamondCount;

        public CorrectLandingHaptic(int diamondCount)
        {
            this.diamondCount = diamondCount;
        }

        public void Invoke()
        {
            GameplayHapticManager.CorrectDiamondsLanded(diamondCount);
        }
    }

    public bool PlaceSelectionInFirstEmptyTrayCell()
    {
        if (selectedItems.Count == 0 || tray == null) return false;

        var trayCells = GetOrderedTrayCells();
        var existingItems = trayCells.Select(GetOccupyingItem).Where(IsValidItem).ToList();
        var availableSlotCount = trayCells.Count - existingItems.Count;
        if (availableSlotCount <= 0) return false;

        var incomingItems = GetItemsInTrayPlacementOrder(selectedItems)
            .OrderBy(GetSelectionPriority)
            .Where(IsItemOutsideTray)
            .Take(availableSlotCount)
            .ToList();
        if (incomingItems.Count == 0) return false;

        ScheduleTrayLayout(trayCells, MergeTrayItemsIntoColorGroups(existingItems, incomingItems), 0f);
        CommitSelectionForScheduledTray(incomingItems);
        HeartSystem.RecordMove();
        return true;
    }

    public bool TryPlaceSelectionNearTray(Vector2 screenPos, float toleranceSlots)
    {
        if (selectedItems.Count == 0 || tray == null) return false;
        if (!tray.TryGetNearestEmptyScreenSlot(screenPos, out var distance, out var slotSize)) return false;
        if (slotSize <= 0f || distance > slotSize * (0.5f + toleranceSlots)) return false;
        return PlaceSelectionInFirstEmptyTrayCell();
    }

    public int DemoMoveGemsToTray(int count)
    {
        if (tray == null || count <= 0) return 0;

        var trayCells = GetOrderedTrayCells();
        var targetCells = new List<TrayCell>(count);
        foreach (var trayCell in trayCells)
            if (trayCell != null && trayCell.IsEmpty)
            {
                targetCells.Add(trayCell);
                if (targetCells.Count >= count) break;
            }

        if (targetCells.Count == 0) return 0;

        var moveCommands = new List<TrayMoveCommand>(targetCells.Count);
        var movedItemCount = 0;
        foreach (var cell in boardCells)
        {
            if (movedItemCount >= targetCells.Count) break;
            var item = cell?.OccupyingItem;
            if (item == null || item.IsLockedInBoard) continue;

            var targetTrayCell = targetCells[movedItemCount];
            moveCommands.Add(new TrayMoveCommand
            {
                Item = item,
                TargetCell = targetTrayCell,
                TargetIndex = targetTrayCell.SlotIndex,
                StartDelay = movedItemCount == 0 ? 0f : GetFlightStaggerDelay(item),
            });
            movedItemCount++;
        }

        ScheduleTrayMoves(moveCommands);
        return movedItemCount;
    }

    private List<Item> GetItemsInTrayPlacementOrder(IEnumerable<Item> items)
    {
        var orderedItems = items.Where(IsValidItem).ToList();
        if (orderedItems.Count <= 1 || selectionRoot == null || !orderedItems.Contains(selectionRoot))
            return orderedItems.OrderBy(GetTraySlotIndex).ToList();

        var itemSet = new HashSet<Item>(orderedItems);
        var result = new List<Item>(orderedItems.Count);
        var visited = new HashSet<Item>();
        var queue = new Queue<Item>();
        Func<TrayCell, IEnumerable<TrayCell>> trayNeighbors =
            tray != null ? tray.GetNeighborCells : null;
        queue.Enqueue(selectionRoot);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == null || !itemSet.Contains(current) || !visited.Add(current))
                continue;

            result.Add(current);
            foreach (var neighbor in BoardBFS.GetSelectableNeighbors(current, GetBoardNeighbors, trayNeighbors))
                if (neighbor != null && itemSet.Contains(neighbor) && !visited.Contains(neighbor))
                    queue.Enqueue(neighbor);
        }

        foreach (var item in orderedItems)
            if (!visited.Contains(item)) result.Add(item);

        return result;
    }

    private List<Item> GetItemsInBoardPlacementOrder(IEnumerable<Item> items)
    {
        var orderedItems = items.Where(IsValidItem).ToList();

        if (selectionRoot?.CurrentTrayCell != null)
            return orderedItems.OrderBy(GetTraySlotIndex).ToList();

        if (orderedItems.Count <= 1 || selectionRoot == null || !orderedItems.Contains(selectionRoot))
            return orderedItems
                .OrderBy(GetBoardPlacementBucket)
                .ThenBy(GetBoardRow)
                .ThenBy(GetBoardColumn)
                .ThenBy(GetTraySlotIndex)
                .ToList();

        var itemSet = new HashSet<Item>(orderedItems);
        var result = new List<Item>(orderedItems.Count);
        var visited = new HashSet<Item>();
        var queue = new Queue<Item>();
        queue.Enqueue(selectionRoot);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == null || !visited.Add(current) || !itemSet.Contains(current)) continue;
            result.Add(current);
            Func<TrayCell, IEnumerable<TrayCell>> trayNeighbors = tray != null ? tray.GetNeighborCells : null;
            foreach (var neighbor in BoardBFS.GetSelectableNeighbors(current, GetBoardNeighbors, trayNeighbors))
                if (neighbor != null && !visited.Contains(neighbor) && itemSet.Contains(neighbor))
                    queue.Enqueue(neighbor);
        }

        foreach (var item in orderedItems)
            if (!result.Contains(item)) result.Add(item);

        return result;
    }

    private List<TrayCell> GetOrderedTrayCells()
        => tray.Cells.Where(IsValidTrayCell).OrderBy(GetTrayCellSlotIndex).ToList();

    private static List<Item> MergeTrayItemsIntoColorGroups(List<Item> existingItems, List<Item> incomingItems)
    {
        var groups = new Dictionary<ColorState, List<Item>>();
        var colorOrder = new List<ColorState>();

        void AddToGroup(Item item)
        {
            if (item == null) return;

            var color = item.ColorState;
            if (!groups.TryGetValue(color, out var group))
            {
                group = new List<Item>();
                groups.Add(color, group);
                colorOrder.Add(color);
            }

            group.Add(item);
        }

        foreach (var item in existingItems) AddToGroup(item);
        foreach (var item in incomingItems) AddToGroup(item);

        var result = new List<Item>(existingItems.Count + incomingItems.Count);
        foreach (var color in colorOrder)
            result.AddRange(groups[color]);

        return result;
    }

    private void ScheduleTrayLayout(List<TrayCell> trayCells, List<Item> orderedItems, float initialDelay)
    {
        var trayShiftCommands = new List<TrayMoveCommand>();
        var incomingItems = new List<TrayMoveCommand>();
        for (var i = 0; i < orderedItems.Count && i < trayCells.Count; i++)
        {
            var item = orderedItems[i];
            if (item == null || item.CurrentTrayCell == trayCells[i]) continue;
            var move = new TrayMoveCommand
            {
                Item = item,
                TargetCell = trayCells[i],
                TargetIndex = i,
                StartDelay = 0f,
            };
            if (item.CurrentTrayCell != null) trayShiftCommands.Add(move);
            else incomingItems.Add(move);
        }

        if (trayShiftCommands.Count == 0 && incomingItems.Count == 0) return;

        var simulatedOccupancy = new Item[trayCells.Count];
        for (var i = 0; i < trayCells.Count; i++)
            simulatedOccupancy[i] = trayCells[i]?.OccupyingItem;

        var pendingMoves = new List<TrayMoveCommand>(trayShiftCommands);
        var movePlan = new List<TrayMoveCommand>(trayShiftCommands.Count + incomingItems.Count);
        var remainingResolutionPasses = pendingMoves.Count + 1;
        while (pendingMoves.Count > 0 && remainingResolutionPasses-- > 0)
        {
            var candidateIndex = -1;
            for (var i = 0; i < pendingMoves.Count; i++)
            {
                var move = pendingMoves[i];
                var targetOccupant = simulatedOccupancy[move.TargetIndex];
                if (targetOccupant != null && targetOccupant != move.Item) continue;
                candidateIndex = i;
                break;
            }

            if (candidateIndex < 0) break;

            var selectedMove = pendingMoves[candidateIndex];
            for (var i = 0; i < simulatedOccupancy.Length; i++)
                if (simulatedOccupancy[i] == selectedMove.Item)
                {
                    simulatedOccupancy[i] = null;
                    break;
                }

            simulatedOccupancy[selectedMove.TargetIndex] = selectedMove.Item;
            movePlan.Add(selectedMove);
            pendingMoves.RemoveAt(candidateIndex);
        }

        while (pendingMoves.Count > 0)
        {
            movePlan.Add(pendingMoves[0]);
            pendingMoves.RemoveAt(0);
        }

        incomingItems.Sort(CompareTrayMoveTargetIndex);
        for (var i = 0; i < incomingItems.Count; i++)
        {
            var move = incomingItems[i];
            move.StartDelay = i == 0
                ? (trayShiftCommands.Count > 0 ? trayInsertLead : initialDelay)
                : GetFlightStaggerDelay(move.Item);
            incomingItems[i] = move;
        }

        if (movePlan.Count > 0)
        {
            for (var i = 0; i < movePlan.Count; i++)
            {
                var move = movePlan[i];
                move.StartDelay = i == 0
                    ? initialDelay
                    : Mathf.Max(0f, trayCompactStagger);
                movePlan[i] = move;
            }
        }
        movePlan.AddRange(incomingItems);

        ScheduleTrayMoves(movePlan);
    }

    private void ScheduleTrayMoves(List<TrayMoveCommand> moveCommands)
    {
        if (moveCommands == null || moveCommands.Count == 0) return;

        if (isTrayMoveBatchActive)
        {
            Debug.LogError("Board: attempted to start a tray layout while another tray batch is pendingMoves.", this);
            return;
        }

        scheduledTrayMoves.Clear();
        scheduledTrayMoves.AddRange(moveCommands);
        nextScheduledTrayMoveIndex = 0;
        trayMoveSchedulerTime = 0f;
        nextScheduledTrayMoveTime = Mathf.Max(0f, scheduledTrayMoves[0].StartDelay);
        lastTrayMoveStartFrame = Time.frameCount;
        isTrayMoveBatchActive = true;
        InteractionLock.Acquire();
    }

    private void TryStartNextScheduledTrayMove()
    {
        if (!isTrayMoveBatchActive || nextScheduledTrayMoveIndex >= scheduledTrayMoves.Count)
        {
            CompleteScheduledTrayMoveBatch();
            return;
        }

        if (lastTrayMoveStartFrame == Time.frameCount) return;
        var move = scheduledTrayMoves[nextScheduledTrayMoveIndex];
        if (trayMoveSchedulerTime + 0.0001f < nextScheduledTrayMoveTime) return;

        lastTrayMoveStartFrame = Time.frameCount;
        nextScheduledTrayMoveIndex++;
        move.Item?.MoveToTray(move.TargetCell, 0f);

        if (nextScheduledTrayMoveIndex >= scheduledTrayMoves.Count)
            CompleteScheduledTrayMoveBatch();
        else
            nextScheduledTrayMoveTime = trayMoveSchedulerTime
                + Mathf.Max(0f, scheduledTrayMoves[nextScheduledTrayMoveIndex].StartDelay);
    }

    private void CompleteScheduledTrayMoveBatch()
    {
        if (!isTrayMoveBatchActive) return;
        isTrayMoveBatchActive = false;
        scheduledTrayMoves.Clear();
        nextScheduledTrayMoveIndex = 0;
        nextScheduledTrayMoveTime = 0f;
        InteractionLock.Release();
    }

    private void CompactTrayAfterItemsDepart(float lastDepartureDelay)
    {
        if (lastDepartureDelay < 0f) return;

        StartCoroutine(CompactTrayAfterDelay(
            lastDepartureDelay + Mathf.Max(0f, trayCompactDepartureLead)));
    }

    private IEnumerator CompactTrayAfterDelay(float delay)
    {
        var elapsed = 0f;
        while (elapsed < delay)
        {
            elapsed += Mathf.Min(Time.deltaTime, 1f / 30f);
            yield return null;
        }

        CompactTray(0f);
    }

    private void CompactTray(float initialDelay)
    {
        if (tray == null) return;
        var trayCells = GetOrderedTrayCells();
        var existingItems = trayCells.Select(GetOccupyingItem).Where(IsValidItem).ToList();
        ScheduleTrayLayout(trayCells, MergeTrayItemsIntoColorGroups(existingItems, new List<Item>()), initialDelay);
    }

    private static Item GetOccupyingItem(TrayCell cell) => cell?.OccupyingItem;

    private static bool IsValidItem(Item item) => item != null;

    private static bool IsItemOutsideTray(Item item) => item != null && item.CurrentTrayCell == null;

    private static int GetTraySlotIndex(Item item) => item?.CurrentTrayCell?.SlotIndex ?? int.MaxValue;

    private static int GetBoardPlacementBucket(Item item) => item?.CurrentCell == null ? 1 : 0;

    private static int GetBoardRow(Item item) => item?.CurrentCell?.BoardY ?? int.MaxValue;

    private static int GetBoardColumn(Item item) => item?.CurrentCell?.BoardX ?? int.MaxValue;

    private static bool IsValidTrayCell(TrayCell cell) => cell != null;

    private static int GetTrayCellSlotIndex(TrayCell cell) => cell.SlotIndex;

    private static int CompareTrayMoveTargetIndex(TrayMoveCommand left, TrayMoveCommand right)
    {
        return left.TargetIndex.CompareTo(right.TargetIndex);
    }
}
