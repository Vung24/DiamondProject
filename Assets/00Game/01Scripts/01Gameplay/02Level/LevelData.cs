using System;
using System.Collections.Generic;
using UnityEngine;
using DongA.GameDatas;

[Serializable]
public class LevelData
{
    public const string NoCollectionTopicId = "none";

    public string name = "level";
    public string collectionTopicId = "";
    public string collectionPictureId = "";
    public int width;
    public int height;
    public int[] board = Array.Empty<int>();
    public List<ItemEntry> items = new List<ItemEntry>();
    public int timeLimitSeconds = 60;
    public LevelDifficulty difficulty = LevelDifficulty.Normal;
    public List<DynamicColorEntry> dynamicColors = new List<DynamicColorEntry>();
    public List<LevelStepData> steps = new List<LevelStepData>();

    public int GetBoard(int x, int y)
    {
        if (x < 0 || y < 0 || x >= width || y >= height) return 0;
        return board[y * width + x];
    }

    public ColorState GetBoardColor(int x, int y) => (ColorState)GetBoard(x, y);

    public bool IsSplit => steps != null && steps.Count > 1;
    public int StepCount => steps != null && steps.Count > 0 ? steps.Count : 1;

    public RectInt StepRegion(int index)
    {
        if (steps != null && index >= 0 && index < steps.Count)
        {
            var s = steps[index];
            return new RectInt(s.x, s.y, s.width, s.height);
        }
        return new RectInt(0, 0, width, height);
    }

    public IEnumerable<Vector2Int> CellsInStep(int index)
    {
        var r = StepRegion(index);
        for (var y = r.yMin; y < r.yMax; y++)
            for (var x = r.xMin; x < r.xMax; x++)
                if (GetBoard(x, y) != 0) yield return new Vector2Int(x, y);
    }

    public IEnumerable<ItemEntry> ItemsInStep(int index)
    {
        var r = StepRegion(index);
        if (items == null) yield break;
        foreach (var it in items)
            if (it != null && it.x >= r.xMin && it.x < r.xMax && it.y >= r.yMin && it.y < r.yMax)
                yield return it;
    }

    public bool TryGetDynamicColor(int id, out Color color)
    {
        if (dynamicColors != null)
            foreach (var e in dynamicColors)
                if (e != null && e.id == id) { color = e.color; return true; }
        color = Color.clear;
        return false;
    }
}

[Serializable]
public class LevelStepData
{
    public int x;
    public int y;
    public int width;
    public int height;

    public LevelStepData() { }

    public LevelStepData(int x, int y, int width, int height)
    {
        this.x = x;
        this.y = y;
        this.width = width;
        this.height = height;
    }
}

[Serializable]
public class DynamicColorEntry
{
    public int id;
    public Color color;

    public DynamicColorEntry() { }

    public DynamicColorEntry(int id, Color color)
    {
        this.id = id;
        this.color = color;
    }
}

[Serializable]
public class ItemEntry
{
    public int x;
    public int y;
    public int color;
    public bool locked;

    public ItemEntry() { }

    public ItemEntry(int x, int y, ColorState color, bool locked)
    {
        this.x = x;
        this.y = y;
        this.color = (int)color;
        this.locked = locked;
    }

    public ColorState Color => (ColorState)color;
}
