// LevelEditorWindow.Actions.cs — toolbar actions: New/Resize/Save/Load/Play, Import, Generate, Auto-Spawn, Fill.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DongA.GameDatas;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public partial class LevelEditorWindow
{
    private void NewLevel()
    {
        width = Mathf.Max(1, pendingWidth);
        height = Mathf.Max(1, pendingHeight);
        pendingWidth = width;
        pendingHeight = height;
        cells = new EditorCell[width, height];
        timeLimitSeconds = 240;
        difficulty = LevelDifficulty.Normal;
        collectionTopicId = "";
        collectionPictureId = "";
        splitEnabled = false;
        autoStepCount = false;
        stepCount = 4;
        stepRegions.Clear();
        twoStepOrientation = LevelStepPartitioner.TwoStepOrientation.Columns;
        ResetStepDividers();
        preserveLoadedStepRegions = false;
        dynamicColors.Clear();   // dynamic colors are level-scoped
    }

    // Blocks the "valid" save/play path when any step is unsolvable; GD may override.
    private bool ConfirmStepsSolvable(string action)
    {
        var bad = UnsolvableSteps();
        if (bad.Count == 0) return true;
        return EditorUtility.DisplayDialog("Unsolvable Steps",
            $"Step(s) {string.Join(", ", bad.Select(i => "#" + i))} are not solvable within their own region.\n" +
            $"{action} anyway?",
            $"{action} Anyway", "Cancel");
    }

    private bool ConfirmStepItemCountsMatch(string action, bool allowOverride = false)
    {
        var mismatches = GetStepMismatches();
        if (mismatches.Count == 0) return true;

        var sb = new StringBuilder("Item/board counts are not balanced inside each step:\n");
        foreach (var mismatch in mismatches)
            sb.AppendLine(
                $"- Step #{mismatch.step}, {DisplayColorName(mismatch.color)}: " +
                $"{mismatch.items} gem vs {mismatch.boards} board");

        sb.AppendLine();
        sb.AppendLine("A step cannot use gems from a later step and will never advance.");
        if (allowOverride)
        {
            sb.Append("Save the current work anyway?");
            return EditorUtility.DisplayDialog(
                "Step Validation Warning",
                sb.ToString().TrimEnd(),
                "Save Anyway",
                "Cancel");
        }

        sb.Append($"{action} is blocked until every color balances inside each step.");
        EditorUtility.DisplayDialog($"{action} Blocked", sb.ToString().TrimEnd(), "OK");
        return false;
    }

    // Play should only proceed when item counts still mirror board counts per color;
    // Save may explicitly keep an unfinished draft after showing the same warning.
    private bool ConfirmItemCountsMatch(string action, bool allowOverride = false)
    {
        var mismatches = GetMismatches();
        if (mismatches.Count == 0) return true;

        var sb = new StringBuilder();
        sb.AppendLine("Item/board counts are not balanced yet:");
        foreach (var mismatch in mismatches)
            sb.AppendLine(
                $"- {DisplayColorName(mismatch.color)}: {mismatch.items} gem vs {mismatch.boards} board");

        sb.AppendLine();
        if (allowOverride)
        {
            sb.Append("Save the current work anyway?");
            return EditorUtility.DisplayDialog(
                "Count Validation Warning",
                sb.ToString().TrimEnd(),
                "Save Anyway",
                "Cancel");
        }

        sb.Append($"{action} is blocked until the counts match.");
        EditorUtility.DisplayDialog($"{action} Blocked", sb.ToString().TrimEnd(), "OK");
        return false;
    }

    private void Resize(int newW, int newH)
    {
        newW = Mathf.Max(1, newW);
        newH = Mathf.Max(1, newH);
        var next = new EditorCell[newW, newH];

        if (cells != null)
        {
            var copyWidth = Mathf.Min(newW, width);
            var copyHeight = Mathf.Min(newH, height);

            // Keep the existing board centred. Growing distributes new cells
            // across opposite edges; shrinking crops evenly from those edges.
            var sourceStartX = Mathf.Max(0, (width - newW) / 2);
            var sourceStartY = Mathf.Max(0, (height - newH) / 2);
            var targetStartX = Mathf.Max(0, (newW - width) / 2);
            var targetStartY = Mathf.Max(0, (newH - height) / 2);

            for (var y = 0; y < copyHeight; y++)
            for (var x = 0; x < copyWidth; x++)
                next[targetStartX + x, targetStartY + y] =
                    cells[sourceStartX + x, sourceStartY + y];
        }

        width = newW;
        height = newH;
        pendingWidth = newW;
        pendingHeight = newH;
        cells = next;
        ResetStepDividers();
        preserveLoadedStepRegions = false;
        RecomputeStepRegions();
    }

    private void SaveLevel()
    {
        // Save must remain available for work-in-progress levels. Play keeps the
        // strict blockers below, while Save lets the designer explicitly accept
        // validation warnings instead of losing an unfinished edit.
        RecomputeStepRegions();
        if (!ConfirmItemCountsMatch("Save", allowOverride: true)) return;
        if (!ConfirmStepItemCountsMatch("Save", allowOverride: true)) return;
        if (!ConfirmStepsSolvable("Save")) return;

        LevelIO.EnsureFolder();
        var path = EditorUtility.SaveFilePanel("Save Level", LevelIO.FolderAbsolute, levelName, "json");
        if (string.IsNullOrEmpty(path)) return;

        levelName = Path.GetFileNameWithoutExtension(path);
        if (!ConfirmCollectionLink("Save", allowOverride: true)) return;
        var data = ToLevelData();
        if (!LevelIO.Save(data, path, out var err))
        {
            EditorUtility.DisplayDialog("Save Failed", err, "OK");
            return;
        }
        AssetDatabase.Refresh();
        ShowNotification(new GUIContent($"Saved {Path.GetFileName(path)}"));
        Debug.Log($"[LevelEditor] Saved level to '{path}'.");
    }

    private void LoadLevel()
    {
        LevelIO.EnsureFolder();
        var path = EditorUtility.OpenFilePanel("Load Level", LevelIO.FolderAbsolute, "json");
        if (string.IsNullOrEmpty(path)) return;

        var data = LevelIO.Load(path, out var err);
        if (data == null)
        {
            EditorUtility.DisplayDialog("Load Failed", err, "OK");
            return;
        }
        FromLevelData(data);
    }

    private void PlayLevel()
    {
        RecomputeStepRegions();
        if (!ConfirmItemCountsMatch("Play")) return;
        if (!ConfirmStepItemCountsMatch("Play")) return;
        if (!ConfirmStepsSolvable("Play")) return;
        if (!ConfirmCollectionLink("Play")) return;

        LevelIO.EnsureFolder();
        var path = LevelIO.PathForName(PlaytestFileName);
        if (!LevelIO.Save(ToLevelData(), path, out var err))
        {
            EditorUtility.DisplayDialog("Play Failed", err, "OK");
            return;
        }

        EditorPrefs.SetString(LevelLoader.PlaytestPrefKey, path);
        AssetDatabase.Refresh();

        if (!File.Exists(GameScenePath))
        {
            EditorUtility.DisplayDialog("Play Failed", $"Game scene not found: {GameScenePath}", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(GameScenePath);
        EditorApplication.isPlaying = true;
    }

    // Import image then auto-spawn items in one step; preview shows in the grid.
    private void GenerateLevel()
    {
        GenerateImportedLevel(() => ImportImage());
    }

    // Same flow as GenerateLevel but downscales oversized images by dominant color (majority vote)
    // instead of averaging, so designers can compare the two methods on the same image.
    private void GenerateLevelSlidingWindow()
    {
        GenerateImportedLevel(() => ImportImage(ImageLevelImporter.DownscaleMode.DominantColor));
    }

    // OKLab pipeline: perceptual classify-then-vote. Existing average/dominant paths untouched.
    private void GenerateLevelFinal()
    {
        GenerateImportedLevel(ImportImageOklab);
    }

    private void GenerateImportedLevel(System.Func<bool> import)
    {
        if (import == null || !import()) return;

        RecomputeStepRegions();
        var changedCells = RebalanceGeneratedBoardForSolvability();
        AutoSpawnItems(requireSolvableWholeBoard: true);
        if (changedCells > 0)
            ShowNotification(new GUIContent($"Rebalanced {changedCells} cell(s) for solvable generation"));
    }

    private bool ImportImage(ImageLevelImporter.DownscaleMode mode = ImageLevelImporter.DownscaleMode.Average)
    {
        if (sourceImage == null)
        {
            EditorUtility.DisplayDialog("Import Image", "Assign a Source Image first.", "OK");
            return false;
        }
        if (colorMap == null)
        {
            EditorUtility.DisplayDialog("Import Image", "Assign a Color Map first.", "OK");
            return false;
        }
        // Prefer reading the original file (exact pixels) over the imported/compressed texture.
        if (!ResolveImageOutputSize(out var targetWidth, out var targetHeight)) return false;
        ImageLevelImporter.Result res;
        string err;
        var path = AssetDatabase.GetAssetPath(sourceImage);
        RectInt? sourceBounds = imageSizeMode == ImageSizeMode.DetectGrid
            ? detectedImageBounds
            : (RectInt?)null;
        var ok = !string.IsNullOrEmpty(path)
            ? ImageLevelImporter.TryBuildLayoutFromFile(path, colorMap, tolerance, clusterThreshold, mode, out res, out err, targetSize, targetWidth, targetHeight, sourceBounds)
            : ImageLevelImporter.TryBuildLayout(sourceImage, colorMap, tolerance, clusterThreshold, mode, out res, out err, targetSize, targetWidth, targetHeight, sourceBounds);
        if (!ok)
        {
            EditorUtility.DisplayDialog("Import Image", err, "OK");
            return false;
        }
        ImageLevelImporter.LimitPlayableColors(res, colorMap, maxPlayableColors);
        return ApplyImportResult(res);
    }

    private bool ImportImageOklab()
    {
        if (sourceImage == null)
        {
            EditorUtility.DisplayDialog("Import Image", "Assign a Source Image first.", "OK");
            return false;
        }
        if (colorMap == null)
        {
            EditorUtility.DisplayDialog("Import Image", "Assign a Color Map first.", "OK");
            return false;
        }
        if (!ResolveImageOutputSize(out var targetWidth, out var targetHeight)) return false;
        var opt = new ImageLevelImporter.OklabOptions
        {
            tolerance = tolerance,
            coverageThreshold = coverageThreshold,
            alphaEpsilon = alphaEpsilon,
            kmeansSeed = kmeansSeed,
            lockToFixedPalette = lockToFixedPalette,
            minColorSeparation = minColorSeparation,
            snapTolerance = snapTolerance,
            maxPlayableColors = maxPlayableColors,
            maxSize = targetSize,
            targetWidth = targetWidth,
            targetHeight = targetHeight,
            useSourceBounds = imageSizeMode == ImageSizeMode.DetectGrid,
            sourceBounds = detectedImageBounds,
            backgroundMode = backgroundMode,
            backgroundDetect = backgroundDetect,
            floodTolerance = floodTolerance,
            edgeAware = edgeAware,
            edgeThreshold = edgeThreshold,
            lightnessWeight = lightnessWeight,
        };

        ImageLevelImporter.Result res;
        string err;
        var path = AssetDatabase.GetAssetPath(sourceImage);
        var ok = !string.IsNullOrEmpty(path)
            ? ImageLevelImporter.TryBuildLayoutOklabFromFile(path, colorMap, opt, out res, out err)
            : ImageLevelImporter.TryBuildLayoutOklab(sourceImage, colorMap, opt, out res, out err);
        if (!ok)
        {
            EditorUtility.DisplayDialog("Import Image", err, "OK");
            return false;
        }
        return ApplyImportResult(res);
    }

    private void DetectImageSizeAndResize()
    {
        if (!ResolveImageOutputSize(out var targetWidth, out var targetHeight)) return;

        Resize(targetWidth, targetHeight);
        ShowNotification(new GUIContent($"Grid resized to {targetWidth} × {targetHeight}"));
        Repaint();
    }

    private bool ResolveImageOutputSize(out int targetWidth, out int targetHeight)
    {
        targetWidth = 0;
        targetHeight = 0;
        if (imageSizeMode != ImageSizeMode.DetectGrid) return true;
        if (sourceImage == null)
        {
            EditorUtility.DisplayDialog("Detect Image Size", "Assign a Source Image first.", "OK");
            return false;
        }

        string error;
        RectInt detectedBounds;
        var path = AssetDatabase.GetAssetPath(sourceImage);
        var detected = !string.IsNullOrEmpty(path)
            ? ImageLevelImporter.TryDetectGridSizeFromFile(path, out targetWidth, out targetHeight, out detectedBounds, out error)
            : ImageLevelImporter.TryDetectGridSize(sourceImage, out targetWidth, out targetHeight, out detectedBounds, out error);
        if (!detected)
        {
            EditorUtility.DisplayDialog("Detect Image Size", error, "OK");
            return false;
        }

        detectedImageWidth = targetWidth;
        detectedImageHeight = targetHeight;
        detectedImageBounds = detectedBounds;
        return true;
    }

    private bool ApplyImportResult(ImageLevelImporter.Result res)
    {

        var layout = res.layout;
        dynamicColors = res.dynamicColors ?? new List<DynamicColorEntry>();
        width = layout.GetLength(0);
        height = layout.GetLength(1);
        pendingWidth = width;
        pendingHeight = height;
        cells = new EditorCell[width, height];
        ResetStepDividers();
        preserveLoadedStepRegions = false;
        var lockedBg = res.lockedBackground;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var c = new EditorCell { board = layout[x, y] };
            // Locked background: pre-fill with a matching, locked item (kept by Auto-Spawn).
            if (lockedBg != null && lockedBg[x, y] && c.board != ColorState.None)
            {
                c.hasItem = true;
                c.itemColor = c.board;
                c.locked = true;
            }
            cells[x, y] = c;
        }

        RecomputeStepRegions();
        if (res.capReached)
            EditorUtility.DisplayDialog("Import Image",
                $"Reached the dynamic color cap ({ColorIds.Cap}). Extra unmatched colors were merged into the nearest dynamic color.",
                "OK");
        Repaint();
        return true;
    }

    private bool AutoSpawnItems(bool requireSolvableWholeBoard = false)
    {
        RecomputeStepRegions();
        if (splitEnabled && stepRegions.Count > 0)
        {
            // Each step must be solvable using ONLY its own cells (backtracking per region).
            var failed = new List<int>();
            for (var s = 0; s < stepRegions.Count; s++)
                if (!SpawnItemsInRegion(stepRegions[s], requireSolvable: true)) failed.Add(s + 1);

            Repaint();
            if (failed.Count > 0)
                EditorUtility.DisplayDialog("Auto-Spawn",
                    $"Step(s) not solvable within their own region: {string.Join(", ", failed.Select(i => "#" + i))}.\n" +
                    "Used best-effort fill there. Lower the step count or rebalance colors.", "OK");
            return true;
        }

        if (!SpawnItemsInRegion(new RectInt(0, 0, width, height), requireSolvable: requireSolvableWholeBoard))
        {
            var message = requireSolvableWholeBoard
                ? "Could not generate a solvable item layout for this board."
                : "No board cells to fill.";
            EditorUtility.DisplayDialog("Auto-Spawn", message, "OK");
            return false;
        }
        Repaint();
        return true;
    }

    // Distribute item colors over the non-locked board cells inside 'region'.
    // The balanced assignment is spatially rearranged into organic clusters without changing
    // color counts or adding item/board color matches. Returns false when the region is empty,
    // or (in requireSolvable mode) when no solvable assignment was found.
    private bool SpawnItemsInRegion(RectInt region, bool requireSolvable)
    {
        var coords = new List<Vector2Int>();
        for (var y = region.yMin; y < region.yMax; y++)
        for (var x = region.xMin; x < region.xMax; x++)
            if (cells[x, y].board != ColorState.None && !cells[x, y].locked) coords.Add(new Vector2Int(x, y));

        if (coords.Count == 0) return false;

        var boardColors = coords.Select(p => cells[p.x, p.y].board).ToList();
        var assignment = BuildAutoSpawnAssignment(coords, boardColors, out var solvable);
        if (assignment == null)
            return false;

        // Clear existing items in the region (keep locked cells intact), then assign.
        for (var y = region.yMin; y < region.yMax; y++)
        for (var x = region.xMin; x < region.xMax; x++)
        {
            var c = cells[x, y];
            if (c.locked) continue;
            c.hasItem = false; c.itemColor = ColorState.None;
            cells[x, y] = c;
        }
        for (var i = 0; i < coords.Count; i++)
        {
            var p = coords[i];
            cells[p.x, p.y] = new EditorCell
            {
                board = cells[p.x, p.y].board,
                hasItem = true,
                itemColor = assignment[i],
                locked = false,
            };
        }
        return solvable || !requireSolvable;
    }

    private ColorState[] BuildAutoSpawnAssignment(
        List<Vector2Int> coords,
        List<ColorState> boardColors,
        out bool solvable)
    {
        solvable = false;
        if (coords == null || boardColors == null || coords.Count == 0 || coords.Count != boardColors.Count)
            return null;

        if (autoSpawnMode == AutoSpawnMode.PreserveShape)
        {
            var preserved = ItemColorDistributor.DistributePreserveShape(coords, i => boardColors[i]);
            if (preserved != null)
            {
                solvable = true;
                return preserved;
            }

            var fallback = ItemColorDistributor.DistributeBestEffort(
                coords.Count,
                i => boardColors[i],
                out var sameColorCount);
            solvable = sameColorCount == 0;
            return ItemColorDistributor.ShapePreserveBestEffort(
                fallback, coords, i => boardColors[i]);
        }

        var clustered = ItemColorDistributor.DistributeClusteredBestEffort(
            coords,
            i => boardColors[i],
            itemClustering,
            out var clusteredSameColorCount);
        solvable = clusteredSameColorCount == 0;
        return clustered;
    }

    private int RebalanceGeneratedBoardForSolvability()
    {
        var changed = 0;
        if (splitEnabled && stepRegions.Count > 0)
        {
            foreach (var region in stepRegions)
                changed += RebalanceRegionBoardColors(region);
            return changed;
        }

        return RebalanceRegionBoardColors(new RectInt(0, 0, width, height));
    }

    private int RebalanceRegionBoardColors(RectInt region)
    {
        var counts = new Dictionary<ColorState, int>();
        var total = 0;
        for (var y = region.yMin; y < region.yMax; y++)
        for (var x = region.xMin; x < region.xMax; x++)
        {
            if (!IsEditableBoardCell(x, y)) continue;
            var color = cells[x, y].board;
            counts[color] = counts.GetValueOrDefault(color) + 1;
            total++;
        }

        if (total < 2) return 0;

        var changed = 0;
        while (counts.Count > 0)
        {
            var donor = counts.OrderByDescending(kv => kv.Value).ThenBy(kv => (int)kv.Key).First();
            if (2 * donor.Value <= total) break;

            var receiver = PickReceiverColor(donor.Key, counts);
            var cell = FindBestRebalanceCell(region, donor.Key, receiver);
            if (cell.x < 0 || cell.y < 0) break;

            var entry = cells[cell.x, cell.y];
            entry.board = receiver;
            entry.hasItem = false;
            entry.itemColor = ColorState.None;
            cells[cell.x, cell.y] = entry;

            counts[donor.Key]--;
            if (counts[donor.Key] <= 0) counts.Remove(donor.Key);
            counts[receiver] = counts.GetValueOrDefault(receiver) + 1;
            changed++;
        }

        return changed;
    }

    private bool IsEditableBoardCell(int x, int y)
    {
        if (x < 0 || y < 0 || x >= width || y >= height) return false;
        var cell = cells[x, y];
        return cell.board != ColorState.None && !cell.locked;
    }

    private ColorState PickReceiverColor(ColorState donor, Dictionary<ColorState, int> counts)
    {
        var donorColor = ColorOf(donor);
        var best = ColorState.None;
        var bestCount = int.MaxValue;
        var bestDistance = float.MaxValue;

        foreach (var pair in counts)
        {
            if (pair.Key == donor) continue;
            var distance = ColorDistanceSq(donorColor, ColorOf(pair.Key));
            if (pair.Value < bestCount || (pair.Value == bestCount && distance < bestDistance))
            {
                best = pair.Key;
                bestCount = pair.Value;
                bestDistance = distance;
            }
        }
        if (best != ColorState.None) return best;

        if (colorMap != null)
        {
            foreach (var entry in colorMap.Entries)
            {
                if (entry == null || entry.state == ColorState.None || entry.state == donor || entry.color.a <= 0f)
                    continue;
                var distance = ColorDistanceSq(donorColor, entry.color);
                if (distance < bestDistance)
                {
                    best = entry.state;
                    bestDistance = distance;
                }
            }
        }

        if (best != ColorState.None) return best;

        foreach (ColorState fallback in System.Enum.GetValues(typeof(ColorState)))
            if (fallback != ColorState.None && fallback != donor)
                return fallback;

        return donor;
    }

    private Vector2Int FindBestRebalanceCell(RectInt region, ColorState donor, ColorState receiver)
    {
        var best = new Vector2Int(-1, -1);
        var bestScore = int.MinValue;
        for (var y = region.yMin; y < region.yMax; y++)
        for (var x = region.xMin; x < region.xMax; x++)
        {
            if (!IsEditableBoardCell(x, y) || cells[x, y].board != donor) continue;

            var receiverNeighbours = CountAdjacentColor(region, x, y, receiver);
            var donorNeighbours = CountAdjacentColor(region, x, y, donor);
            var exposedSides = 4 - donorNeighbours;
            var score = receiverNeighbours * 10 + exposedSides * 3;

            if (x == region.xMin || x == region.xMax - 1) score++;
            if (y == region.yMin || y == region.yMax - 1) score++;

            if (score <= bestScore) continue;
            bestScore = score;
            best = new Vector2Int(x, y);
        }
        return best;
    }

    private int CountAdjacentColor(RectInt region, int x, int y, ColorState color)
    {
        var count = 0;
        if (MatchesColor(region, x - 1, y, color)) count++;
        if (MatchesColor(region, x + 1, y, color)) count++;
        if (MatchesColor(region, x, y - 1, color)) count++;
        if (MatchesColor(region, x, y + 1, color)) count++;
        return count;
    }

    private bool MatchesColor(RectInt region, int x, int y, ColorState color)
    {
        if (x < region.xMin || y < region.yMin || x >= region.xMax || y >= region.yMax) return false;
        if (x < 0 || y < 0 || x >= width || y >= height) return false;
        return cells[x, y].board == color;
    }

    private static float ColorDistanceSq(Color a, Color b)
    {
        var dr = a.r - b.r;
        var dg = a.g - b.g;
        var db = a.b - b.b;
        return dr * dr + dg * dg + db * db;
    }

    // Fill every board cell with an item of the SAME color as its tile (item matches tile).
    private bool FillRightColor()
    {
        var filled = 0;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var c = cells[x, y];
            if (c.board == ColorState.None) continue;
            c.hasItem = true;
            c.itemColor = c.board;
            c.locked = false;
            cells[x, y] = c;
            filled++;
        }

        if (filled == 0)
        {
            EditorUtility.DisplayDialog("Fill Right Color", "No board cells to fill.", "OK");
            return false;
        }
        Repaint();
        return true;
    }
}
