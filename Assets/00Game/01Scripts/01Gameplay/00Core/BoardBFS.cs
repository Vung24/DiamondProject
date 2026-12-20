using System;
using System.Collections.Generic;
using UnityEngine;

public static class BoardBFS
{
    private static readonly Vector2Int[] NeighborOffsets =
    {
        new Vector2Int(-1, -1), new Vector2Int(0, -1), new Vector2Int(1, -1),
        new Vector2Int(-1,  0),                        new Vector2Int(1,  0),
        new Vector2Int(-1,  1), new Vector2Int(0,  1), new Vector2Int(1,  1),
    };

    public static List<Item> CollectConnectedGroup(
        Item rootItem,
        Func<BoardCell, IEnumerable<BoardCell>> getBoardNeighbors,
        Func<TrayCell, IEnumerable<TrayCell>> getTrayNeighbors)
    {
        var collected = new List<Item>();
        if (rootItem == null) return collected;

        var visited = new HashSet<Item>();
        var queue = new Queue<Item>();
        queue.Enqueue(rootItem);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == null || !visited.Add(current)) continue;
            if (current.ColorState != rootItem.ColorState) continue;

            // Locked/flying items are not selectable and must not connect two
            // otherwise separate selectable groups of the same color.
            if (current.IsLockedInBoard || current.IsFlying) continue;

            collected.Add(current);

            foreach (var neighbor in GetSelectableNeighbors(current, getBoardNeighbors, getTrayNeighbors))
                if (neighbor != null && !visited.Contains(neighbor))
                    queue.Enqueue(neighbor);
        }

        return collected;
    }

    public static List<BoardCell> CollectBoardPlacementRegion(
        BoardCell originCell,
        Item selectedItem,
        Func<BoardCell, IEnumerable<BoardCell>> getNeighbors)
    {
        var result = new List<BoardCell>();
        if (originCell == null || selectedItem == null || getNeighbors == null) return result;

        var visited = new HashSet<BoardCell>();
        var queue = new Queue<BoardCell>();
        queue.Enqueue(originCell);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == null || !visited.Add(current)) continue;
            if (!current.Accepts(selectedItem)) continue;

            result.Add(current);
            foreach (var neighbor in getNeighbors(current))
                if (neighbor != null && !visited.Contains(neighbor))
                    queue.Enqueue(neighbor);
        }

        return result;
    }

    public static List<TrayCell> CollectTrayPlacementRegion(
        TrayCell originCell,
        int maxCount,
        Func<TrayCell, IEnumerable<TrayCell>> getNeighbors)
    {
        var result = new List<TrayCell>();
        if (originCell == null || maxCount <= 0 || getNeighbors == null) return result;

        var visited = new HashSet<TrayCell>();
        var queue = new Queue<TrayCell>();
        queue.Enqueue(originCell);

        while (queue.Count > 0 && result.Count < maxCount)
        {
            var current = queue.Dequeue();
            if (current == null || !visited.Add(current)) continue;
            if (!current.IsEmpty) continue;

            result.Add(current);
            foreach (var neighbor in getNeighbors(current))
                if (neighbor != null && !visited.Contains(neighbor))
                    queue.Enqueue(neighbor);
        }

        int originSlotIndex = originCell.SlotIndex;
        for (var i = 0; i < result.Count - 1; i++)
        {
            var bestIndex = i;
            for (var j = i + 1; j < result.Count; j++)
            {
                int candidateDistance = Mathf.Abs(result[j].SlotIndex - originSlotIndex);
                int bestDistance = Mathf.Abs(result[bestIndex].SlotIndex - originSlotIndex);
                if (candidateDistance < bestDistance
                    || candidateDistance == bestDistance && result[j].SlotIndex < result[bestIndex].SlotIndex)
                    bestIndex = j;
            }

            if (bestIndex == i) continue;
            var cell = result[i];
            result[i] = result[bestIndex];
            result[bestIndex] = cell;
        }

        return result;
    }

    public static IEnumerable<BoardCell> GetBoardNeighborCells(
        BoardCell sourceCell,
        IReadOnlyDictionary<Vector2Int, BoardCell> cellLookup)
    {
        if (sourceCell == null || cellLookup == null) yield break;
        foreach (var offset in NeighborOffsets)
        {
            var coord = new Vector2Int(sourceCell.BoardX + offset.x, sourceCell.BoardY + offset.y);
            if (cellLookup.TryGetValue(coord, out var neighbor))
                yield return neighbor;
        }
    }

    public static IEnumerable<Item> GetSelectableNeighbors(
        Item item,
        Func<BoardCell, IEnumerable<BoardCell>> getBoardNeighbors,
        Func<TrayCell, IEnumerable<TrayCell>> getTrayNeighbors)
    {
        if (item == null) yield break;

        if (item.CurrentCell != null)
        {
            if (getBoardNeighbors == null) yield break;
            foreach (var cell in getBoardNeighbors(item.CurrentCell))
                if (cell?.OccupyingItem != null) yield return cell.OccupyingItem;
            yield break;
        }

        if (item.CurrentTrayCell == null || getTrayNeighbors == null) yield break;
        foreach (var cell in getTrayNeighbors(item.CurrentTrayCell))
            if (cell?.OccupyingItem != null) yield return cell.OccupyingItem;
    }
}
