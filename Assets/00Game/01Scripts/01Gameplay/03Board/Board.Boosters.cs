using System.Collections.Generic;
using UnityEngine;


public partial class Board
{
    public int ActivateVacuum()
    {
        if (tray == null) return 0;

        var occupiedTrayCells = new List<TrayCell>();
        foreach (var cell in tray.Cells)
            if (cell != null && cell.OccupyingItem != null) occupiedTrayCells.Add(cell);
        occupiedTrayCells.Sort(CompareTrayCellSlotIndex);

        var trayItems = new List<Item>(occupiedTrayCells.Count);
        foreach (var cell in occupiedTrayCells) trayItems.Add(cell.OccupyingItem);
        if (trayItems.Count == 0) return 0;

        CancelSelection();
        var cleared = 0;

        foreach (var gem in trayItems)
        {
            var target = FindEmptyCellAccepting(gem.ColorState);
            if (target == null)
            {
                var occupied = FindSwappableCellAccepting(gem.ColorState);
                if (occupied != null)
                {
                    var wrong = occupied.OccupyingItem;
                    var spot = FindEmptyCell(wrong.ColorState);
                    if (spot != null)
                    {
                        wrong.MoveToCell(
                            spot,
                            spot.AcceptsColorState(wrong.ColorState),
                            0f,
                            wandFlyDurationScale);
                        target = occupied;
                    }
                }
            }

            if (target == null) continue;
            gem.MoveToCell(target, true, 0f, wandFlyDurationScale);
            cleared++;
        }

        CompactTray(0f);
        EvaluateBoardCompletion();
        return cleared;
    }

    private BoardCell FindEmptyCellAccepting(ColorState color)
    {
        foreach (var cell in boardCells)
            if (cell != null && cell.IsEmpty && cell.AcceptsColorState(color)) return cell;
        return null;
    }

    private static int CompareTrayCellSlotIndex(TrayCell left, TrayCell right)
    {
        return left.SlotIndex.CompareTo(right.SlotIndex);
    }

    private BoardCell FindSwappableCellAccepting(ColorState color)
    {
        foreach (var cell in boardCells)
            if (cell != null
                && !cell.IsEmpty
                && cell.AcceptsColorState(color)
                && !cell.OccupyingItem.IsLockedInBoard)
                return cell;
        return null;
    }

    private BoardCell FindEmptyCell(ColorState color)
    {
        BoardCell fallback = null;
        foreach (var cell in boardCells)
        {
            if (cell == null || !cell.IsEmpty) continue;
            if (cell.AcceptsColorState(color)) return cell;
            if (fallback == null) fallback = cell;
        }
        return fallback;
    }

    public int ActivateSwap(int count) => ActivateSwap(count, wandFlyDurationScale, 0f);


    public int ActivateSwap(int count, float flyDurationScale, float staggerScale)
    {
        if (count <= 0) return 0;
        CancelSelection();

        var completed = 0;
        var delay = 0f;
        var usedTray = false;

        while (completed < count)
        {
            var gem = FindPrioritizedSwapGem(out var target, out var displaced);
            if (gem == null) break;

            var srcCell = gem.CurrentCell;
            var srcTray = gem.CurrentTrayCell;
            if (srcTray != null) usedTray = true;

            gem.MoveToCell(target, true, delay, flyDurationScale);

            if (displaced != null && displaced != gem)
            {
                if (srcCell != null)
                    displaced.MoveToCell(srcCell, srcCell.AcceptsColorState(displaced.ColorState), delay, flyDurationScale);
                else if (srcTray != null)
                { displaced.MoveToTray(srcTray, delay); usedTray = true; }
            }

            delay += GetFlightStaggerDelay(gem) * Mathf.Max(0f, staggerScale);
            completed++;
        }

        if (usedTray) CompactTray(delay);
        EvaluateBoardCompletion();
        return completed;
    }

    private Item FindPrioritizedSwapGem(out BoardCell target, out Item displaced)
    {
        target = null;
        displaced = null;

        var colors = new List<ColorMissingEntry>();
        foreach (var color in GetBoardColors())
        {
            int missing = CountMissingColorSlots(color);
            if (missing > 0) colors.Add(new ColorMissingEntry(color, missing));
        }
        colors.Sort(CompareMissingColors);

        foreach (var entry in colors)
        {
            var source = FindSwapSource(entry.Color);
            if (source == null) continue;

            target = FindEmptyCellAccepting(entry.Color);

            if (target == null)
            {
                foreach (var cell in boardCells)
                {
                    if (cell == null
                        || !cell.AcceptsColorState(entry.Color)
                        || cell.OccupyingItem == null
                        || cell.OccupyingItem.IsLockedInBoard
                        || cell.OccupyingItem.ColorState == entry.Color)
                        continue;

                    target = cell;
                    break;
                }
                if (target != null) displaced = target.OccupyingItem;
            }

            if (target != null) return source;
        }

        return null;
    }

    private static int CompareMissingColors(ColorMissingEntry left, ColorMissingEntry right)
    {
        int missingComparison = left.Missing.CompareTo(right.Missing);
        return missingComparison != 0
            ? missingComparison
            : ((int)left.Color).CompareTo((int)right.Color);
    }

    private readonly struct ColorMissingEntry
    {
        public readonly ColorState Color;
        public readonly int Missing;

        public ColorMissingEntry(ColorState color, int missing)
        {
            Color = color;
            Missing = missing;
        }
    }

    private int CountMissingColorSlots(ColorState color)
    {
        var missing = 0;
        foreach (var cell in boardCells)
        {
            if (cell == null || !cell.AcceptsColorState(color)) continue;
            var item = cell.OccupyingItem;
            if (item == null || item.ColorState != color || !item.IsLockedInBoard)
                missing++;
        }
        return missing;
    }

    private Item FindSwapSource(ColorState color)
    {
        if (tray != null)
        {
            foreach (var trayCell in tray.Cells)
            {
                var item = trayCell?.OccupyingItem;
                if (item != null && item.ColorState == color)
                    return item;
            }
        }

        foreach (var cell in boardCells)
        {
            var item = cell?.OccupyingItem;
            if (item != null && !item.IsLockedInBoard && item.ColorState == color)
                return item;
        }

        return null;
    }

    private Item FindCompletableGem(out BoardCell target, out Item displaced)
    {
        target = null;
        displaced = null;

        foreach (var cell in boardCells)
        {
            var item = cell?.OccupyingItem;
            if (item == null || item.IsLockedInBoard) continue;
            var t = FindEmptyCellAccepting(item.ColorState);
            if (t != null) { target = t; return item; }
        }

        if (tray != null)
        {
            foreach (var trayCell in tray.Cells)
            {
                var item = trayCell?.OccupyingItem;
                if (item == null) continue;
                var t = FindEmptyCellAccepting(item.ColorState);
                if (t != null) { target = t; return item; }
            }
        }

        foreach (var cell in boardCells)
        {
            var item = cell?.OccupyingItem;
            if (item == null || item.IsLockedInBoard) continue;
            var occ = FindSwappableCellAccepting(item.ColorState);
            if (occ != null && occ != cell) { target = occ; displaced = occ.OccupyingItem; return item; }
        }

        if (tray != null)
        {
            foreach (var trayCell in tray.Cells)
            {
                var item = trayCell?.OccupyingItem;
                if (item == null) continue;
                var occ = FindSwappableCellAccepting(item.ColorState);
                if (occ != null) { target = occ; displaced = occ.OccupyingItem; return item; }
            }
        }

        return null;
    }





    public int ActivateWand(IReadOnlyList<BoardCell> region, int nearbyRing = 2)
    {
        if (region == null || region.Count == 0) return 0;
        CancelSelection();

        var regionSet = new HashSet<BoardCell>();
        foreach (var c in region) if (c != null) regionSet.Add(c);
        if (regionSet.Count == 0) return 0;

        var minX = int.MaxValue; var minY = int.MaxValue; var maxX = int.MinValue; var maxY = int.MinValue;
        foreach (var c in regionSet)
        {
            if (c.BoardX < minX) minX = c.BoardX;
            if (c.BoardY < minY) minY = c.BoardY;
            if (c.BoardX > maxX) maxX = c.BoardX;
            if (c.BoardY > maxY) maxY = c.BoardY;
        }
        var center = new Vector2Int((minX + maxX) / 2, (minY + maxY) / 2);


        var colorCells = new Dictionary<ColorState, List<BoardCell>>();
        foreach (var cell in regionSet)
        {
            if (ContainsCorrectItem(cell)) continue;
            var color = GetPrimaryTargetColor(cell);
            if (color == ColorState.None) continue;
            if (!colorCells.TryGetValue(color, out var list)) { list = new List<BoardCell>(); colorCells[color] = list; }
            list.Add(cell);
        }
        if (colorCells.Count == 0) return 0;


        var fillable = new Dictionary<ColorState, bool>();
        var colors = new List<ColorState>();
        foreach (var pair in colorCells)
        {
            fillable[pair.Key] = CountWandSources(pair.Key) >= pair.Value.Count;
            colors.Add(pair.Key);
        }
        SortColorsByPriority(colors, colorCells, fillable);

        var committed = new HashSet<Item>();
        var filled = 0;

        foreach (var color in colors)
        {
            var cells = colorCells[color];
            SortCellsByCenter(cells, center);

            foreach (var target in cells)
            {
                if (ContainsCorrectItem(target)) continue;

                var source = FindWandSource(color, regionSet, center, minX, minY, maxX, maxY, nearbyRing, committed);
                if (source == null) break;

                var wrong = target.OccupyingItem;
                var srcCell = source.CurrentCell;
                var srcTray = source.CurrentTrayCell;

                committed.Add(source);
                source.MoveToCell(target, true, 0f, wandFlyDurationScale);

                if (wrong != null && wrong != source)
                {
                    var isWrongLocked = srcCell != null && srcCell.AcceptsColorState(wrong.ColorState);
                    if (srcCell != null)
                        wrong.MoveToCell(srcCell, isWrongLocked, 0f, wandFlyDurationScale);
                    else if (srcTray != null)
                        wrong.MoveToTray(srcTray, 0f);

                    if (isWrongLocked)
                        committed.Add(wrong);
                }

                filled++;
            }
        }

        CompactTray(0f);
        EvaluateBoardCompletion();
        return filled;
    }


    private int CountWandSources(ColorState color)
    {
        var n = 0;
        foreach (var c in boardCells)
        {
            var it = c?.OccupyingItem;
            if (it == null || it.IsLockedInBoard || it.ColorState != color) continue;
            if (c.AcceptsColorState(it.ColorState)) continue;
            n++;
        }
        if (tray != null)
            foreach (var tc in tray.Cells)
            {
                var it = tc?.OccupyingItem;
                if (it != null && it.ColorState == color) n++;
            }
        return n;
    }


    private static void SortColorsByPriority(List<ColorState> colors,
        Dictionary<ColorState, List<BoardCell>> colorCells, Dictionary<ColorState, bool> fillable)
    {
        for (var i = 0; i < colors.Count - 1; i++)
        {
            var best = i;
            for (var j = i + 1; j < colors.Count; j++)
                if (ColorPriorityLess(colors[j], colors[best], colorCells, fillable)) best = j;
            if (best != i) { var tmp = colors[i]; colors[i] = colors[best]; colors[best] = tmp; }
        }
    }

    private static bool ColorPriorityLess(ColorState a, ColorState b,
        Dictionary<ColorState, List<BoardCell>> colorCells, Dictionary<ColorState, bool> fillable)
    {
        if (fillable[a] != fillable[b]) return fillable[a];
        return colorCells[a].Count > colorCells[b].Count;
    }

    private static void SortCellsByCenter(List<BoardCell> cells, Vector2Int center)
    {
        for (var i = 0; i < cells.Count - 1; i++)
        {
            var best = i;
            for (var j = i + 1; j < cells.Count; j++)
                if (CellDistTo(cells[j], center) < CellDistTo(cells[best], center)) best = j;
            if (best != i) { var tmp = cells[i]; cells[i] = cells[best]; cells[best] = tmp; }
        }
    }

    private static int CellDistTo(BoardCell c, Vector2Int center)
        => Mathf.Abs(c.BoardX - center.x) + Mathf.Abs(c.BoardY - center.y);


    private Item FindWandSource(ColorState color, HashSet<BoardCell> regionSet, Vector2Int center,
        int minX, int minY, int maxX, int maxY, int nearbyRing, HashSet<Item> committed)
    {
        Item best = null;
        var bestRank = int.MaxValue;
        var bestDist = int.MaxValue;

        foreach (var c in boardCells)
        {
            var it = c?.OccupyingItem;
            if (it == null || it.IsLockedInBoard || it.ColorState != color) continue;
            if (committed.Contains(it)) continue;
            if (c.AcceptsColorState(it.ColorState)) continue;

            var dx = Mathf.Max(0, Mathf.Max(minX - c.BoardX, c.BoardX - maxX));
            var dy = Mathf.Max(0, Mathf.Max(minY - c.BoardY, c.BoardY - maxY));
            var ring = Mathf.Max(dx, dy);
            var rank = regionSet.Contains(c) ? 0 : (ring <= nearbyRing ? 1 : 3);
            var dist = Mathf.Abs(c.BoardX - center.x) + Mathf.Abs(c.BoardY - center.y);
            if (rank < bestRank || (rank == bestRank && dist < bestDist))
            { bestRank = rank; bestDist = dist; best = it; }
        }

        if (tray != null && bestRank > 2)
        {
            foreach (var trayCell in tray.Cells)
            {
                var it = trayCell?.OccupyingItem;
                if (it == null || it.ColorState != color || committed.Contains(it)) continue;
                bestRank = 2; bestDist = 0; best = it;
                break;
            }
        }

        return best;
    }
}
