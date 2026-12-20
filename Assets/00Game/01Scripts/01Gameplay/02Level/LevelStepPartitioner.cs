using System.Collections.Generic;
using UnityEngine;

public static class LevelStepPartitioner
{
    public enum TwoStepOrientation
    {
        Columns,
        Rows,
    }

    public const int AutoBlockSize = 5;

    public static int AutoStepCount(int width, int height)
    {
        if (width <= 0 || height <= 0) return 1;
        var cols = Mathf.Max(1, Mathf.RoundToInt((float)width / AutoBlockSize));
        var rows = Mathf.Max(1, Mathf.RoundToInt((float)height / AutoBlockSize));
        return Mathf.Max(1, cols * rows);
    }

    public static List<RectInt> Partition(int width, int height, int stepCount)
        => Partition(width, height, stepCount, TwoStepOrientation.Columns);

    public static List<RectInt> Partition(
        int width,
        int height,
        int stepCount,
        TwoStepOrientation twoStepOrientation,
        int splitX = -1,
        int splitY = -1)
    {
        var regions = new List<RectInt>();
        if (width <= 0 || height <= 0) return regions;

        var n = Mathf.Clamp(stepCount, 1, width * height);
        if (n == 1) { regions.Add(new RectInt(0, 0, width, height)); return regions; }

        if (n == 2)
        {
            if ((twoStepOrientation == TwoStepOrientation.Rows || width <= 1) && height > 1)
            {
                var boundary = ValidBoundary(splitY, height);
                regions.Add(new RectInt(0, boundary, width, height - boundary));
                regions.Add(new RectInt(0, 0, width, boundary));
            }
            else
            {
                var boundary = ValidBoundary(splitX, width);
                regions.Add(new RectInt(0, 0, boundary, height));
                regions.Add(new RectInt(boundary, 0, width - boundary, height));
            }
            return regions;
        }

        if (n == 4 && width > 1 && height > 1)
        {
            var x = ValidBoundary(splitX, width);
            var y = ValidBoundary(splitY, height);
            regions.Add(new RectInt(0, y, x, height - y));
            regions.Add(new RectInt(x, y, width - x, height - y));
            regions.Add(new RectInt(0, 0, x, y));
            regions.Add(new RectInt(x, 0, width - x, y));
            return regions;
        }

        var cols = Mathf.Min(width, Mathf.CeilToInt(Mathf.Sqrt(n)));
        var rows = Mathf.CeilToInt((float)n / cols);

        var rowSlices = Slice(height, rows);
        var originY = new int[rows];
        var acc = 0;
        for (var r = 0; r < rows; r++) { originY[r] = acc; acc += rowSlices[r]; }

        for (var p = 0; p < rows; p++)
        {
            var colCount = n / rows + (p < n % rows ? 1 : 0);
            if (colCount <= 0) continue;

            var physical = rows - 1 - p;
            var ry = originY[physical];
            var rh = rowSlices[physical];

            var colSlices = Slice(width, colCount);
            var ox = 0;
            for (var c = 0; c < colCount; c++)
            {
                regions.Add(new RectInt(ox, ry, colSlices[c], rh));
                ox += colSlices[c];
            }
        }
        return regions;
    }

    private static int ValidBoundary(int requested, int total)
    {
        if (total <= 1) return total;
        var centredWithLeadingExtra = (total + 1) / 2;
        return Mathf.Clamp(requested < 1 ? centredWithLeadingExtra : requested, 1, total - 1);
    }

    private static int[] Slice(int total, int parts)
    {
        var res = new int[parts];
        var baseSize = total / parts;
        var rem = total % parts;
        for (var i = 0; i < parts; i++)
            res[i] = baseSize + (i < rem ? 1 : 0);
        return res;
    }
}
