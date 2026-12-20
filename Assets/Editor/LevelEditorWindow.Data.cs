// LevelEditorWindow.Data.cs — LevelData conversion + color map persistence + color lookup.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class LevelEditorWindow
{
    private LevelData ToLevelData()
    {
        // Keep serialized level-scoped colors limited to colors that are still
        // referenced after painting/replacing/erasing cells.
        RemoveUnusedDynamicColors();

        var data = new LevelData
        {
            name = levelName,
            collectionTopicId = collectionTopicId,
            collectionPictureId = collectionPictureId,
            width = width,
            height = height,
            board = new int[width * height],
            timeLimitSeconds = timeLimitSeconds,
            difficulty = difficulty,
            items = new List<ItemEntry>(),
            dynamicColors = new List<DynamicColorEntry>(dynamicColors),
        };

        if (splitEnabled)
        {
            RecomputeStepRegions();
            data.steps = stepRegions.Select(r => new LevelStepData(r.x, r.y, r.width, r.height)).ToList();
        }

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var c = cells[x, y];
            data.board[y * width + x] = (int)c.board;
            if (c.hasItem && c.itemColor != ColorState.None)
                data.items.Add(new ItemEntry(x, y, c.itemColor, c.locked));
        }
        return data;
    }

    private void FromLevelData(LevelData data)
    {
        levelName = data.name;
        collectionTopicId = data.collectionTopicId ?? "";
        collectionPictureId = data.collectionPictureId ?? "";
        width = data.width;
        height = data.height;
        pendingWidth = width;
        pendingHeight = height;
        timeLimitSeconds = data.timeLimitSeconds;
        difficulty = data.difficulty;
        if (data.steps != null && data.steps.Count > 0)
        {
            splitEnabled = data.steps.Count > 1;   // a single step = whole board → not split
            autoStepCount = false;
            stepCount = data.steps.Count;
            stepRegions = data.steps.Select(s => new RectInt(s.x, s.y, s.width, s.height)).ToList();
            preserveLoadedStepRegions = splitEnabled && !TryAdoptEditableStepLayout();
        }
        else
        {
            splitEnabled = false;
            autoStepCount = false;
            stepCount = 4;
            stepRegions.Clear();
            preserveLoadedStepRegions = false;
            twoStepOrientation = LevelStepPartitioner.TwoStepOrientation.Columns;
            ResetStepDividers();
        }
        dynamicColors = data.dynamicColors ?? new List<DynamicColorEntry>();
        cells = new EditorCell[width, height];

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            cells[x, y] = new EditorCell { board = data.GetBoardColor(x, y) };

        if (data.items != null)
            foreach (var item in data.items)
            {
                if (item.x < 0 || item.y < 0 || item.x >= width || item.y >= height) continue;
                var c = cells[item.x, item.y];
                c.hasItem = true;
                c.itemColor = item.Color;
                c.locked = item.locked;
                cells[item.x, item.y] = c;
            }
        // Older JSON files may contain dynamic palette entries whose last cell
        // was overwritten. Clean them as soon as the level is loaded.
        RemoveUnusedDynamicColors();
        Repaint();
    }

    // Recognise layouts produced by the editor so their dividers stay editable.
    // Unusual legacy/custom region sets are preserved verbatim on load/save.
    private bool TryAdoptEditableStepLayout()
    {
        ResetStepDividers();
        if (stepRegions == null) return false;

        if (stepRegions.Count == 2)
        {
            var a = stepRegions[0];
            var b = stepRegions[1];
            if (a.y == 0 && b.y == 0 && a.height == height && b.height == height &&
                a.x == 0 && b.x == a.xMax && b.xMax == width)
            {
                twoStepOrientation = LevelStepPartitioner.TwoStepOrientation.Columns;
                stepSplitX = a.xMax;
                return true;
            }
            if (a.x == 0 && b.x == 0 && a.width == width && b.width == width &&
                b.y == 0 && a.y == b.yMax && a.yMax == height)
            {
                twoStepOrientation = LevelStepPartitioner.TwoStepOrientation.Rows;
                stepSplitY = b.yMax;
                return true;
            }
        }

        if (stepRegions.Count == 4)
        {
            var expectedX = stepRegions[0].xMax;
            var expectedY = stepRegions[2].yMax;
            var expected = LevelStepPartitioner.Partition(
                width, height, 4, LevelStepPartitioner.TwoStepOrientation.Columns, expectedX, expectedY);
            if (expected.Count == stepRegions.Count && expected.SequenceEqual(stepRegions))
            {
                stepSplitX = expectedX;
                stepSplitY = expectedY;
                return true;
            }
        }
        return false;
    }

    private Color ColorOf(ColorState state)
    {
        if (TryDynamic(state, out var dyn)) return dyn;
        if (colorMap != null)
        {
            var c = colorMap.GetColor(state);
            if (c.a > 0f) return c;
        }
        return Color.magenta; // visible fallback when no map color set
    }

    private void StoreColorMap()
    {
        var path = colorMap != null ? AssetDatabase.GetAssetPath(colorMap) : "";
        EditorPrefs.SetString(ColorMapPrefKey, path);
    }

    private void RestoreColorMap()
    {
        if (colorMap != null) return;
        var path = EditorPrefs.GetString(ColorMapPrefKey, "");
        if (!string.IsNullOrEmpty(path))
            colorMap = AssetDatabase.LoadAssetAtPath<BoardColorMap>(path);
    }

    private void StoreAllBoardTile()
    {
        var path = allBoardTile != null ? AssetDatabase.GetAssetPath(allBoardTile) : "";
        EditorPrefs.SetString(AllBoardTilePrefKey, path);
    }

    private void RestoreAllBoardTile()
    {
        if (allBoardTile != null) return;
        var path = EditorPrefs.GetString(AllBoardTilePrefKey, "");
        if (!string.IsNullOrEmpty(path))
            allBoardTile = AssetDatabase.LoadAssetAtPath<AllBoardTile>(path);
    }
}
