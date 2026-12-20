// LevelEditorWindow.Validation.cs — item/board count mismatch + pre-solved warnings.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public partial class LevelEditorWindow
{
    private struct Mismatch { public ColorState color; public int items; public int boards; }
    private struct StepMismatch { public int step; public ColorState color; public int items; public int boards; }

    private void DrawValidation()
    {
        var mismatches = GetMismatches();
        if (mismatches.Count == 0)
            EditorGUILayout.HelpBox("Item/board counts match for all colors.", MessageType.Info);
        else
        {
            var sb = new StringBuilder("Item/board count mismatch:\n");
            foreach (var m in mismatches)
                sb.AppendLine($"  {m.color}: {m.items} items vs {m.boards} board cells (diff {m.items - m.boards:+0;-0})");
            EditorGUILayout.HelpBox(sb.ToString().TrimEnd(), MessageType.Warning);
        }

        var preSolved = CountPreSolved();
        if (preSolved > 0)
            EditorGUILayout.HelpBox(
                $"{preSolved} item(s) share their cell's color → pre-solved at start. " +
                "Use more balanced board colors (no single color over half) to avoid this.",
                MessageType.Warning);

        DrawStepValidation();

        if (!TryValidateCollectionLink(out var collectionError))
            EditorGUILayout.HelpBox(collectionError, MessageType.Error);
    }

    private bool ConfirmCollectionLink(string action, bool allowOverride = false)
    {
        if (TryValidateCollectionLink(out var error)) return true;

        if (allowOverride)
            return EditorUtility.DisplayDialog(
                "Collection Link Warning",
                error + "\n\nSave the current work anyway?",
                "Save Anyway",
                "Cancel");

        EditorUtility.DisplayDialog($"{action} Blocked", error, "OK");
        return false;
    }

    private bool TryValidateCollectionLink(out string error)
    {
        error = "";
        if (string.Equals(
                collectionTopicId,
                LevelData.NoCollectionTopicId,
                System.StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(collectionPictureId)) return true;
            error = "Collection Topic is None, but Collection Picture is still set.";
            return false;
        }

        if (albumDatabase == null)
        {
            error = "Album database is missing.";
            return false;
        }

        var topic = albumDatabase.Topics.FirstOrDefault(candidate =>
            candidate != null && string.Equals(
                candidate.Id, collectionTopicId, System.StringComparison.OrdinalIgnoreCase));
        if (topic == null)
        {
            error = $"Collection topic '{collectionTopicId}' does not exist in the album database.";
            return false;
        }

        var picture = topic.Pictures?.FirstOrDefault(candidate =>
            candidate != null && string.Equals(
                candidate.Id, collectionPictureId, System.StringComparison.OrdinalIgnoreCase));
        if (picture == null)
        {
            error = $"Collection picture '{collectionPictureId}' does not exist in topic '{topic.Id}'.";
            return false;
        }

        var match = Regex.Match(levelName ?? "", @"level_(\d+)", RegexOptions.IgnoreCase);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var campaignLevel))
        {
            error = $"Cannot read the campaign level number from '{levelName}'.";
            return false;
        }

        if (picture.LevelNumber != campaignLevel)
        {
            error = $"Album link mismatch: level {campaignLevel} points to " +
                    $"'{topic.Id}/{picture.Id}', which represents level {picture.LevelNumber}.";
            return false;
        }

        return true;
    }

    // Each step must be solvable using only its own cells (the next step loads only
    // after the current one is fully cleared, so the tray must end empty).
    private void DrawStepValidation()
    {
        if (!splitEnabled || stepRegions == null || stepRegions.Count == 0) return;

        var stepMismatches = GetStepMismatches();
        var bad = UnsolvableSteps();
        if (stepMismatches.Count == 0 && bad.Count == 0)
        {
            EditorGUILayout.HelpBox(
                $"All {stepRegions.Count} steps have balanced item/board counts and are solvable within their own region.",
                MessageType.Info);
            return;
        }

        if (stepMismatches.Count > 0)
        {
            var sb = new StringBuilder("Step item/board count mismatch:\n");
            foreach (var mismatch in stepMismatches)
                sb.AppendLine(
                    $"  Step #{mismatch.step}, {DisplayColorName(mismatch.color)}: " +
                    $"{mismatch.items} items vs {mismatch.boards} board cells " +
                    $"(diff {mismatch.items - mismatch.boards:+0;-0})");
            sb.Append("A step cannot use items from a later step, so every color must balance inside each step.");
            EditorGUILayout.HelpBox(sb.ToString(), MessageType.Error);
        }

        if (bad.Count > 0)
            EditorGUILayout.HelpBox(
                $"Unsolvable step(s): {string.Join(", ", bad.Select(i => "#" + i))}. " +
                "Each step must be solvable using only its own cells. Lower the step count or rebalance colors.",
                MessageType.Error);
    }

    private List<StepMismatch> GetStepMismatches()
    {
        var result = new List<StepMismatch>();
        if (!splitEnabled || stepRegions == null) return result;

        for (var s = 0; s < stepRegions.Count; s++)
        {
            var boardCount = new Dictionary<ColorState, int>();
            var itemCount = new Dictionary<ColorState, int>();
            var region = stepRegions[s];

            for (var y = region.yMin; y < region.yMax; y++)
            for (var x = region.xMin; x < region.xMax; x++)
            {
                if (x < 0 || y < 0 || x >= width || y >= height) continue;
                var cell = cells[x, y];
                if (cell.board != ColorState.None)
                    boardCount[cell.board] = boardCount.GetValueOrDefault(cell.board) + 1;
                if (cell.hasItem && cell.itemColor != ColorState.None)
                    itemCount[cell.itemColor] = itemCount.GetValueOrDefault(cell.itemColor) + 1;
            }

            foreach (var color in boardCount.Keys.Union(itemCount.Keys))
            {
                var boards = boardCount.GetValueOrDefault(color);
                var items = itemCount.GetValueOrDefault(color);
                if (boards == items) continue;
                result.Add(new StepMismatch
                {
                    step = s + 1,
                    color = color,
                    items = items,
                    boards = boards
                });
            }
        }

        return result;
    }

    private List<int> UnsolvableSteps()
    {
        var list = new List<int>();
        if (!splitEnabled || stepRegions == null) return list;
        for (var s = 0; s < stepRegions.Count; s++)
            if (!IsRegionSolvable(stepRegions[s])) list.Add(s + 1);
        return list;
    }

    // A step is solvable iff its cells can each get a non-self color with balanced counts.
    // That transportation problem is feasible iff no single color exceeds half the cells
    // (2*max <= total) — an O(n) check instead of exponential backtracking.
    private bool IsRegionSolvable(RectInt region)
    {
        var counts = new Dictionary<ColorState, int>();
        var total = 0;
        for (var y = region.yMin; y < region.yMax; y++)
        for (var x = region.xMin; x < region.xMax; x++)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) continue;
            var c = cells[x, y];
            if (c.board == ColorState.None || c.locked) continue;
            counts[c.board] = counts.GetValueOrDefault(c.board) + 1;
            total++;
        }
        if (total == 0) return true;
        return 2 * counts.Values.Max() <= total;
    }

    // Cells whose item already matches the cell color (would lock/solve immediately).
    private int CountPreSolved()
    {
        var n = 0;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var c = cells[x, y];
            // Locked items intentionally match their cell (e.g. locked background) — not a pre-solve.
            if (c.hasItem && !c.locked && c.board != ColorState.None && c.itemColor == c.board) n++;
        }
        return n;
    }

    private List<Mismatch> GetMismatches()
    {
        var boardCount = new Dictionary<ColorState, int>();
        var itemCount = new Dictionary<ColorState, int>();
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var c = cells[x, y];
            if (c.board != ColorState.None)
                boardCount[c.board] = boardCount.GetValueOrDefault(c.board) + 1;
            if (c.hasItem && c.itemColor != ColorState.None)
                itemCount[c.itemColor] = itemCount.GetValueOrDefault(c.itemColor) + 1;
        }

        var result = new List<Mismatch>();
        foreach (var color in boardCount.Keys.Union(itemCount.Keys))
        {
            var b = boardCount.GetValueOrDefault(color);
            var i = itemCount.GetValueOrDefault(color);
            if (b != i) result.Add(new Mismatch { color = color, items = i, boards = b });
        }
        return result;
    }
}
