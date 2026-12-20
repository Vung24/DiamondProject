using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class ImageLevelImporter
{
    public const int MaxSize = 50;

    public enum DownscaleMode { Average, DominantColor }

    public enum BackgroundMode { None, Locked, Playable }
    public enum BackgroundDetect { FloodFill, Dominant, Border }

    public class OklabOptions
    {
        public float tolerance = 0.05f;
        public float coverageThreshold = 0.40f;
        public float alphaEpsilon = 0.05f;
        public int kmeansSeed = 12345;
        public bool lockToFixedPalette = true;
        public float minColorSeparation = 0.12f;
        public float snapTolerance = 0.10f;
        public int maxPlayableColors = 6;
        public int maxSize = MaxSize;
        public BackgroundMode backgroundMode = BackgroundMode.None;
        public BackgroundDetect backgroundDetect = BackgroundDetect.FloodFill;
        public float floodTolerance = 0.10f;
        public bool edgeAware = true;
        public float edgeThreshold = 0.08f;
        public float lightnessWeight = 0.6f;
        public int targetWidth;
        public int targetHeight;
        public bool useSourceBounds;
        public RectInt sourceBounds;
    }

    public class Result
    {
        public ColorState[,] layout;
        public List<DynamicColorEntry> dynamicColors = new List<DynamicColorEntry>();
        public bool capReached;
        public bool[,] lockedBackground;
    }

    public static bool TryDetectGridSizeFromFile(
        string path, out int columns, out int rows, out string error)
    {
        return TryDetectGridSizeFromFile(path, out columns, out rows, out _, out error);
    }

    public static bool TryDetectGridSizeFromFile(
        string path, out int columns, out int rows, out RectInt gridBounds, out string error)
    {
        columns = 0;
        rows = 0;
        gridBounds = default;
        error = null;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            error = $"Image file not found: {path}";
            return false;
        }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        if (!tex.LoadImage(File.ReadAllBytes(path)))
        {
            Object.DestroyImmediate(tex);
            error = "Could not decode image file.";
            return false;
        }

        var ok = DetectGridSize(tex, out columns, out rows, out gridBounds, out error);
        Object.DestroyImmediate(tex);
        return ok;
    }

    public static bool TryDetectGridSize(
        Texture2D source, out int columns, out int rows, out string error)
    {
        return TryDetectGridSize(source, out columns, out rows, out _, out error);
    }

    public static bool TryDetectGridSize(
        Texture2D source, out int columns, out int rows, out RectInt gridBounds, out string error)
    {
        columns = 0;
        rows = 0;
        gridBounds = default;
        error = null;
        if (source == null)
        {
            error = "No image selected.";
            return false;
        }

        var readable = GetReadable(source, out var temp);
        var ok = DetectGridSize(readable, out columns, out rows, out gridBounds, out error);
        if (temp != null) Object.DestroyImmediate(temp);
        return ok;
    }

    private static bool DetectGridSize(
        Texture2D readable, out int columns, out int rows, out RectInt gridBounds, out string error)
    {
        columns = 0;
        rows = 0;
        gridBounds = default;
        error = null;
        var w = readable.width;
        var h = readable.height;
        if (w < 3 || h < 3)
        {
            error = "Image is too small to detect a grid.";
            return false;
        }

        var pixels = readable.GetPixels();
        var border = new List<Color>(2 * w + 2 * h);
        for (var x = 0; x < w; x++)
        {
            border.Add(pixels[x]);
            border.Add(pixels[(h - 1) * w + x]);
        }
        for (var y = 1; y < h - 1; y++)
        {
            border.Add(pixels[y * w]);
            border.Add(pixels[y * w + w - 1]);
        }

        var transparentBorder = 0;
        var bins = new Dictionary<int, int>();
        foreach (var c in border)
        {
            if (c.a < 0.15f)
            {
                transparentBorder++;
                continue;
            }

            var key = QuantizedRgbKey(c);
            bins.TryGetValue(key, out var count);
            bins[key] = count + 1;
        }

        var useAlphaBackground = transparentBorder >= border.Count / 2;
        var background = Color.clear;
        var backgroundThreshold = 0.08f;
        if (!useAlphaBackground)
        {
            if (bins.Count == 0)
            {
                error = "Could not determine the image background.";
                return false;
            }

            var backgroundKey = 0;
            var bestCount = -1;
            foreach (var pair in bins)
            {
                if (pair.Value <= bestCount) continue;
                backgroundKey = pair.Key;
                bestCount = pair.Value;
            }

            var samples = new List<Color>();
            foreach (var c in border)
                if (c.a >= 0.15f && QuantizedRgbKey(c) == backgroundKey)
                    samples.Add(c);

            foreach (var c in samples) background += c;
            background /= Mathf.Max(1, samples.Count);
            background.a = 1f;

            var distances = new List<float>(samples.Count);
            foreach (var c in samples) distances.Add(ColorDistance(c, background));
            distances.Sort();
            var p90 = distances.Count > 0
                ? distances[Mathf.Clamp(Mathf.RoundToInt((distances.Count - 1) * 0.9f), 0, distances.Count - 1)]
                : 0f;
            backgroundThreshold = Mathf.Clamp(p90 * 2f + 0.03f, 0.08f, 0.25f);
        }

        var foreground = new bool[pixels.Length];
        var foregroundCount = 0;
        var minX = w;
        var minY = h;
        var maxX = -1;
        var maxY = -1;
        for (var i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i];
            var isForeground = c.a >= 0.15f &&
                               (useAlphaBackground || ColorDistance(c, background) > backgroundThreshold);
            foreground[i] = isForeground;
            if (!isForeground) continue;
            foregroundCount++;
            var x = i % w;
            var y = i / w;
            minX = Mathf.Min(minX, x);
            minY = Mathf.Min(minY, y);
            maxX = Mathf.Max(maxX, x);
            maxY = Mathf.Max(maxY, y);
        }

        if (foregroundCount < Mathf.Max(4, pixels.Length / 1000))
        {
            error = "No tile pixels were found. Use an image with a transparent or plain-color border.";
            return false;
        }

        var bandColumns = CountProjectionBands(foreground, w, h, true, out var bandColumnConfidence);
        var bandRows = CountProjectionBands(foreground, w, h, false, out var bandRowConfidence);
        var periodicColumns = DetectPeriodicGridCount(pixels, w, h, true, out var periodicColumnConfidence);
        var periodicRows = DetectPeriodicGridCount(pixels, w, h, false, out var periodicRowConfidence);

        columns = SelectGridCount(bandColumns, bandColumnConfidence, periodicColumns, periodicColumnConfidence);
        rows = SelectGridCount(bandRows, bandRowConfidence, periodicRows, periodicRowConfidence);
        gridBounds = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);

        if (columns <= 0 || rows <= 0 || columns > MaxSize || rows > MaxSize)
        {
            columns = 0;
            rows = 0;
            error = $"Could not detect a valid grid (maximum {MaxSize} × {MaxSize}). " +
                    "Keep a small transparent/plain-color gap between tile rows and columns.";
            return false;
        }

        return true;
    }

    private static Color[] CropToDetectedGrid(
        Color[] pixels, int width, int height, int targetWidth, int targetHeight,
        RectInt? sourceBounds, out int croppedWidth, out int croppedHeight)
    {
        croppedWidth = width;
        croppedHeight = height;
        if (targetWidth <= 0 || targetHeight <= 0) return pixels;
        RectInt bounds;
        if (sourceBounds.HasValue)
            bounds = sourceBounds.Value;
        else if (!DetectGridSizeFromPixels(pixels, width, height, targetWidth, targetHeight, out bounds))
            return pixels;

        bounds.xMin = Mathf.Clamp(bounds.xMin, 0, width - 1);
        bounds.yMin = Mathf.Clamp(bounds.yMin, 0, height - 1);
        bounds.xMax = Mathf.Clamp(bounds.xMax, bounds.xMin + 1, width);
        bounds.yMax = Mathf.Clamp(bounds.yMax, bounds.yMin + 1, height);

        var cropped = new Color[bounds.width * bounds.height];
        for (var y = 0; y < bounds.height; y++)
            System.Array.Copy(pixels, (bounds.y + y) * width + bounds.x,
                cropped, y * bounds.width, bounds.width);
        croppedWidth = bounds.width;
        croppedHeight = bounds.height;
        return cropped;
    }

    private static bool DetectGridSizeFromPixels(
        Color[] pixels, int width, int height, int expectedWidth, int expectedHeight, out RectInt bounds)
    {
        bounds = default;
        var temp = new Texture2D(width, height, TextureFormat.RGBA32, false);
        temp.SetPixels(pixels);
        var ok = DetectGridSize(temp, out var columns, out var rows, out bounds, out _);
        Object.DestroyImmediate(temp);
        return ok && columns == expectedWidth && rows == expectedHeight && bounds.width > 0 && bounds.height > 0;
    }

    private static int QuantizedRgbKey(Color c)
    {
        var r = Mathf.Clamp(Mathf.RoundToInt(c.r * 31f), 0, 31);
        var g = Mathf.Clamp(Mathf.RoundToInt(c.g * 31f), 0, 31);
        var b = Mathf.Clamp(Mathf.RoundToInt(c.b * 31f), 0, 31);
        return (r << 10) | (g << 5) | b;
    }

    private static int SelectGridCount(int bandCount, float bandConfidence, int periodicCount, float periodicConfidence)
    {
        if (periodicCount <= 0) return bandCount;
        if (bandCount <= 2) return periodicCount;
        if (bandCount == periodicCount) return bandCount;

        if (bandConfidence >= 0.82f && bandConfidence >= periodicConfidence + 0.08f)
            return bandCount;
        return periodicConfidence >= 0.32f ? periodicCount : bandCount;
    }

    private static int CountProjectionBands(
        bool[] foreground, int w, int h, bool horizontal, out float confidence)
    {
        confidence = 0f;
        var length = horizontal ? w : h;
        var crossLength = horizontal ? h : w;
        var minimumPixels = Mathf.Max(1, Mathf.RoundToInt(crossLength * 0.01f));
        var active = new bool[length];

        for (var axis = 0; axis < length; axis++)
        {
            var count = 0;
            for (var cross = 0; cross < crossLength; cross++)
            {
                var x = horizontal ? axis : cross;
                var y = horizontal ? cross : axis;
                if (foreground[y * w + x]) count++;
            }
            active[axis] = count >= minimumPixels;
        }

        var widths = new List<int>();
        for (var i = 0; i < length;)
        {
            if (!active[i]) { i++; continue; }
            var start = i;
            while (i < length && active[i]) i++;
            widths.Add(i - start);
        }
        if (widths.Count == 0) return 0;

        var sorted = new List<int>(widths);
        sorted.Sort();
        var medianWidth = sorted[sorted.Count / 2];
        var minimumBandWidth = Mathf.Max(2, Mathf.RoundToInt(medianWidth * 0.35f));
        var accepted = new List<int>();
        foreach (var bandWidth in widths)
            if (bandWidth >= minimumBandWidth)
                accepted.Add(bandWidth);
        if (accepted.Count == 0) return 0;

        var meanWidth = 0f;
        foreach (var value in accepted) meanWidth += value;
        meanWidth /= accepted.Count;
        var deviation = 0f;
        foreach (var value in accepted) deviation += Mathf.Abs(value - meanWidth);
        deviation /= accepted.Count * Mathf.Max(1f, meanWidth);
        var retained = accepted.Count / (float)widths.Count;
        confidence = Mathf.Clamp01(retained * (1f - deviation * 2.5f));
        return accepted.Count;
    }

    private static int DetectPeriodicGridCount(
        Color[] pixels, int w, int h, bool horizontal, out float confidence)
    {
        confidence = 0f;
        var length = horizontal ? w : h;
        var crossLength = horizontal ? h : w;
        if (length < 16 || crossLength < 2) return 0;

        var edge = new float[length];
        for (var axis = 1; axis < length; axis++)
        {
            var sum = 0f;
            for (var cross = 0; cross < crossLength; cross++)
            {
                var x0 = horizontal ? axis - 1 : cross;
                var y0 = horizontal ? cross : axis - 1;
                var x1 = horizontal ? axis : cross;
                var y1 = horizontal ? cross : axis;
                sum += ColorDistance(pixels[y0 * w + x0], pixels[y1 * w + x1]);
            }
            edge[axis] = sum / crossLength;
        }

        var smoothed = new float[length];
        for (var i = 1; i < length - 1; i++)
            smoothed[i] = edge[i - 1] * 0.25f + edge[i] * 0.5f + edge[i + 1] * 0.25f;
        edge = smoothed;

        var mean = 0f;
        for (var i = 0; i < edge.Length; i++) mean += edge[i];
        mean /= edge.Length;

        const int minPitch = 6;
        var maxPitch = Mathf.Min(80, length / 2);
        if (maxPitch <= minPitch) return 0;

        var correlation = new float[maxPitch + 1];
        var bestCorrelation = float.MinValue;
        for (var lag = minPitch; lag <= maxPitch; lag++)
        {
            double numerator = 0d;
            double leftEnergy = 0d;
            double rightEnergy = 0d;
            for (var i = 0; i < length - lag; i++)
            {
                var a = edge[i] - mean;
                var b = edge[i + lag] - mean;
                numerator += a * b;
                leftEnergy += a * a;
                rightEnergy += b * b;
            }

            var denominator = System.Math.Sqrt(leftEnergy * rightEnergy);
            correlation[lag] = denominator > 0d ? (float)(numerator / denominator) : 0f;
            if (correlation[lag] > bestCorrelation) bestCorrelation = correlation[lag];
        }

        if (bestCorrelation < 0.15f) return 0;

        var selectedLag = 0;
        var strongPeak = bestCorrelation * 0.60f;
        for (var lag = minPitch + 1; lag < maxPitch; lag++)
        {
            if (correlation[lag] < strongPeak ||
                correlation[lag] < correlation[lag - 1] ||
                correlation[lag] < correlation[lag + 1])
                continue;
            selectedLag = lag;
            break;
        }
        if (selectedLag == 0)
        {
            for (var lag = minPitch; lag <= maxPitch; lag++)
                if (correlation[lag] >= bestCorrelation)
                {
                    selectedLag = lag;
                    break;
                }
        }
        if (selectedLag <= 0) return 0;

        var pitch = (float)selectedLag;
        if (selectedLag > minPitch && selectedLag < maxPitch)
        {
            var left = correlation[selectedLag - 1];
            var center = correlation[selectedLag];
            var right = correlation[selectedLag + 1];
            var denominator = left - 2f * center + right;
            if (Mathf.Abs(denominator) > 0.0001f)
                pitch += Mathf.Clamp(0.5f * (left - right) / denominator, -0.5f, 0.5f);
        }
        if (pitch < minPitch) return 0;

        var maxEdge = 0f;
        for (var i = 1; i < edge.Length; i++) maxEdge = Mathf.Max(maxEdge, edge[i]);
        var minimumPeak = Mathf.Max(mean * 1.25f, maxEdge * 0.035f);
        var peaks = new List<int>();
        for (var i = 1; i < edge.Length - 1; i++)
            if (edge[i] >= minimumPeak && edge[i] >= edge[i - 1] && edge[i] >= edge[i + 1])
                peaks.Add(i);
        if (peaks.Count < 2) return 0;

        var tolerance = Mathf.Max(2f, pitch * 0.15f);
        var longestLines = 0;
        for (var startIndex = 0; startIndex < peaks.Count; startIndex++)
        {
            var current = peaks[startIndex];
            var lines = 1;
            while (lines <= MaxSize)
            {
                var expected = current + pitch;
                var next = -1;
                var nextScore = float.MinValue;
                for (var p = startIndex + 1; p < peaks.Count; p++)
                {
                    var position = peaks[p];
                    if (position <= current) continue;
                    var distance = Mathf.Abs(position - expected);
                    if (distance > tolerance) continue;

                    var score = edge[position] - distance * maxEdge * 0.02f;
                    if (score <= nextScore) continue;
                    nextScore = score;
                    next = position;
                }
                if (next < 0) break;
                current = next;
                lines++;
            }
            longestLines = Mathf.Max(longestLines, lines);
        }

        var count = Mathf.Clamp(longestLines - 1, 0, MaxSize);
        if (count <= 0) return 0;

        var spanCoverage = Mathf.Clamp01(count * pitch / Mathf.Max(1f, length));
        confidence = Mathf.Clamp01(bestCorrelation * 0.65f + spanCoverage * 0.35f);
        return count;
    }

    public static void LimitPlayableColors(Result result, BoardColorMap map, int maxColors)
    {
        if (result == null || result.layout == null || maxColors <= 0) return;

        var counts = new Dictionary<ColorState, int>();
        var colors = new Dictionary<ColorState, Color>();
        var width = result.layout.GetLength(0);
        var height = result.layout.GetLength(1);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var state = result.layout[x, y];
            if (state == ColorState.None) continue;
            counts.TryGetValue(state, out var count);
            counts[state] = count + 1;
        }
        if (counts.Count <= maxColors) return;

        foreach (var pair in counts)
        {
            var state = pair.Key;
            var color = map != null ? map.GetColor(state) : Color.clear;
            if (ColorIds.IsDynamic(state) && result.dynamicColors != null)
            {
                foreach (var entry in result.dynamicColors)
                    if (entry != null && entry.id == (int)state)
                    {
                        color = entry.color;
                        break;
                    }
            }
            colors[state] = color.a > 0f ? color : Color.white;
        }

        while (counts.Count > maxColors)
        {
            var states = new List<ColorState>(counts.Keys);
            var first = ColorState.None;
            var second = ColorState.None;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < states.Count; i++)
            for (var j = i + 1; j < states.Count; j++)
            {
                var distance = ColorDistance(colors[states[i]], colors[states[j]]);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                first = states[i];
                second = states[j];
            }
            if (first == ColorState.None || second == ColorState.None) break;

            var keep = counts[first] > counts[second] ||
                       (counts[first] == counts[second] && (int)first < (int)second)
                ? first
                : second;
            var drop = keep == first ? second : first;
            var keepCount = counts[keep];
            var dropCount = counts[drop];

            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                if (result.layout[x, y] == drop)
                    result.layout[x, y] = keep;

            colors[keep] = (colors[keep] * keepCount + colors[drop] * dropCount) /
                           Mathf.Max(1, keepCount + dropCount);
            counts[keep] = keepCount + dropCount;
            counts.Remove(drop);
            colors.Remove(drop);
        }

        if (result.dynamicColors == null) return;
        var usedIds = new HashSet<int>();
        foreach (var state in counts.Keys)
            if (ColorIds.IsDynamic(state))
                usedIds.Add((int)state);
        for (var i = result.dynamicColors.Count - 1; i >= 0; i--)
        {
            var entry = result.dynamicColors[i];
            if (entry == null || !usedIds.Contains(entry.id))
                result.dynamicColors.RemoveAt(i);
        }
    }

    public static bool TryBuildLayoutFromFile(
        string path, BoardColorMap map, float tolerance, float clusterThreshold,
        DownscaleMode mode, out Result result, out string error, int maxSize = MaxSize,
        int targetWidth = 0, int targetHeight = 0, RectInt? sourceBounds = null)
    {
        result = null;
        error = null;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            error = $"Image file not found: {path}";
            return false;
        }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        if (!tex.LoadImage(File.ReadAllBytes(path)))
        {
            Object.DestroyImmediate(tex);
            error = "Could not decode image file.";
            return false;
        }

        var ok = Build(tex, map, tolerance, clusterThreshold, mode, out result, out error,
            maxSize, targetWidth, targetHeight, sourceBounds);
        Object.DestroyImmediate(tex);
        return ok;
    }

    public static bool TryBuildLayout(
        Texture2D source, BoardColorMap map, float tolerance, float clusterThreshold,
        DownscaleMode mode, out Result result, out string error, int maxSize = MaxSize,
        int targetWidth = 0, int targetHeight = 0, RectInt? sourceBounds = null)
    {
        result = null;
        error = null;
        if (source == null) { error = "No image selected."; return false; }

        var readable = GetReadable(source, out var temp);
        var ok = Build(readable, map, tolerance, clusterThreshold, mode, out result, out error,
            maxSize, targetWidth, targetHeight, sourceBounds);
        if (temp != null) Object.DestroyImmediate(temp);
        return ok;
    }

    private static bool Build(
        Texture2D readable, BoardColorMap map, float tolerance, float clusterThreshold,
        DownscaleMode mode, out Result result, out string error, int maxSize = MaxSize,
        int targetWidth = 0, int targetHeight = 0, RectInt? sourceBounds = null)
    {
        result = null;
        error = null;
        if (map == null) { error = "No BoardColorMap assigned."; return false; }
        if (clusterThreshold <= 0f) clusterThreshold = tolerance;

        var w = readable.width;
        var h = readable.height;
        var pixels = readable.GetPixels();
        pixels = CropToDetectedGrid(
            pixels, w, h, targetWidth, targetHeight, sourceBounds, out w, out h);
        TargetSize(w, h, maxSize, targetWidth, targetHeight, out var outW, out var outH);
        var downscaling = outW != w || outH != h;

        var r = new Result { layout = new ColorState[outW, outH] };

        var pendingPos = new List<Vector2Int>();
        var pendingCol = new List<Color>();
        for (var oy = 0; oy < outH; oy++)
        for (var ox = 0; ox < outW; ox++)
        {
            Color rep;
            bool opaque;
            if (downscaling)
            {
                rep = BlockAverage(pixels, w, h, ox, oy, outW, outH, out var count);
                opaque = count > 0;
            }
            else
            {
                rep = pixels[oy * w + ox];
                opaque = rep.a >= 0.5f;
            }

            if (!opaque) { r.layout[ox, oy] = ColorState.None; continue; }

            var matched = downscaling && mode == DownscaleMode.DominantColor
                ? BlockDominant(pixels, w, h, ox, oy, outW, outH, map, tolerance)
                : map.MatchState(rep, tolerance);

            if (matched != ColorState.None)
            {
                r.layout[ox, oy] = matched;
            }
            else
            {
                pendingPos.Add(new Vector2Int(ox, oy));
                pendingCol.Add(rep);
                r.layout[ox, oy] = ColorState.None;
            }
        }

        var centroids = Cluster(pendingCol, clusterThreshold, out r.capReached);
        for (var i = 0; i < centroids.Count; i++)
        {
            var c = centroids[i];
            r.dynamicColors.Add(new DynamicColorEntry(ColorIds.DynamicBase + i, new Color(c.r, c.g, c.b, 1f)));
        }

        for (var k = 0; k < pendingPos.Count; k++)
        {
            var idx = Nearest(centroids, pendingCol[k]);
            if (idx >= 0) r.layout[pendingPos[k].x, pendingPos[k].y] = ColorIds.FromIndex(idx);
        }

        result = r;
        return true;
    }

    private static List<Color> Cluster(List<Color> colors, float threshold, out bool capReached)
    {
        capReached = false;
        var centroids = new List<Color>();
        var counts = new List<int>();

        foreach (var c in colors)
        {
            var nearest = Nearest(centroids, c);
            var dist = nearest >= 0 ? ColorDistance(c, centroids[nearest]) : float.MaxValue;

            if (nearest >= 0 && dist <= threshold)
            {
                var n = counts[nearest];
                centroids[nearest] = (centroids[nearest] * n + c) / (n + 1);
                counts[nearest] = n + 1;
            }
            else if (centroids.Count < ColorIds.Cap)
            {
                centroids.Add(c);
                counts.Add(1);
            }
            else
            {
                capReached = true;
                if (nearest >= 0)
                {
                    var n = counts[nearest];
                    centroids[nearest] = (centroids[nearest] * n + c) / (n + 1);
                    counts[nearest] = n + 1;
                }
            }
        }
        return centroids;
    }

    private static int Nearest(List<Color> centroids, Color c)
    {
        var best = -1;
        var bestDist = float.MaxValue;
        for (var i = 0; i < centroids.Count; i++)
        {
            var d = ColorDistance(c, centroids[i]);
            if (d < bestDist) { bestDist = d; best = i; }
        }
        return best;
    }

    private static float ColorDistance(Color a, Color b)
    {
        float dr = a.r - b.r, dg = a.g - b.g, db = a.b - b.b;
        return Mathf.Sqrt(dr * dr + dg * dg + db * db);
    }

    private static void TargetSize(
        int w, int h, int maxSize, int targetWidth, int targetHeight,
        out int outW, out int outH)
    {
        if (targetWidth > 0 && targetHeight > 0)
        {
            outW = Mathf.Clamp(targetWidth, 1, MaxSize);
            outH = Mathf.Clamp(targetHeight, 1, MaxSize);
            return;
        }
        if (maxSize <= 0) maxSize = MaxSize;
        if (w <= maxSize && h <= maxSize) { outW = w; outH = h; return; }
        var scale = (float)maxSize / Mathf.Max(w, h);
        outW = Mathf.Max(1, Mathf.RoundToInt(w * scale));
        outH = Mathf.Max(1, Mathf.RoundToInt(h * scale));
    }

    private static Color BlockAverage(
        Color[] pixels, int w, int h, int ox, int oy, int outW, int outH, out int opaque)
    {
        var x0 = ox * w / outW;
        var x1 = (ox + 1) * w / outW;
        var y0 = oy * h / outH;
        var y1 = (oy + 1) * h / outH;
        if (x1 <= x0) x1 = x0 + 1;
        if (y1 <= y0) y1 = y0 + 1;

        float r = 0, g = 0, b = 0;
        opaque = 0;
        for (var y = y0; y < y1 && y < h; y++)
        for (var x = x0; x < x1 && x < w; x++)
        {
            var p = pixels[y * w + x];
            if (p.a < 0.5f) continue;
            r += p.r; g += p.g; b += p.b; opaque++;
        }

        if (opaque == 0) return Color.clear;
        return new Color(r / opaque, g / opaque, b / opaque, 1f);
    }

    private static ColorState BlockDominant(
        Color[] pixels, int w, int h, int ox, int oy, int outW, int outH,
        BoardColorMap map, float tolerance)
    {
        var x0 = ox * w / outW;
        var x1 = (ox + 1) * w / outW;
        var y0 = oy * h / outH;
        var y1 = (oy + 1) * h / outH;
        if (x1 <= x0) x1 = x0 + 1;
        if (y1 <= y0) y1 = y0 + 1;

        var counts = new Dictionary<ColorState, int>();
        for (var y = y0; y < y1 && y < h; y++)
        for (var x = x0; x < x1 && x < w; x++)
        {
            var p = pixels[y * w + x];
            if (p.a < 0.5f) continue;
            var s = map.MatchState(p, tolerance);
            if (s == ColorState.None) continue;
            counts.TryGetValue(s, out var c);
            counts[s] = c + 1;
        }

        var best = ColorState.None;
        var bestCount = 0;
        foreach (var kv in counts)
            if (kv.Value > bestCount || (kv.Value == bestCount && (int)kv.Key < (int)best))
            { best = kv.Key; bestCount = kv.Value; }
        return best;
    }

    private static Texture2D GetReadable(Texture2D source, out Texture2D temp)
    {
        temp = null;
        if (source.isReadable) return source;

        var rt = RenderTexture.GetTemporary(source.width, source.height, 0,
            RenderTextureFormat.Default, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);

        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        temp = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        temp.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        temp.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return temp;
    }


    private const int KmeansMaxIter = 25;
    private const int KmeansSubsampleMax = 40000;
    private const float MinClusterWeightFrac = 0.001f;

    public static bool TryBuildLayoutOklabFromFile(
        string path, BoardColorMap map, OklabOptions opt, out Result result, out string error)
    {
        result = null;
        error = null;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            error = $"Image file not found: {path}";
            return false;
        }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        if (!tex.LoadImage(File.ReadAllBytes(path)))
        {
            Object.DestroyImmediate(tex);
            error = "Could not decode image file.";
            return false;
        }

        var ok = BuildOklab(tex, map, opt, out result, out error);
        Object.DestroyImmediate(tex);
        return ok;
    }

    public static bool TryBuildLayoutOklab(
        Texture2D source, BoardColorMap map, OklabOptions opt, out Result result, out string error)
    {
        result = null;
        error = null;
        if (source == null) { error = "No image selected."; return false; }

        var readable = GetReadable(source, out var temp);
        var ok = BuildOklab(readable, map, opt, out result, out error);
        if (temp != null) Object.DestroyImmediate(temp);
        return ok;
    }

    private static bool BuildOklab(Texture2D readable, BoardColorMap map, OklabOptions opt, out Result result, out string error)
    {
        result = null;
        error = null;
        if (map == null) { error = "No BoardColorMap assigned."; return false; }
        if (opt == null) opt = new OklabOptions();

        var w = readable.width;
        var h = readable.height;
        var pixels = readable.GetPixels();
        pixels = CropToDetectedGrid(
            pixels, w, h, opt.targetWidth, opt.targetHeight,
            opt.useSourceBounds ? opt.sourceBounds : (RectInt?)null, out w, out h);
        var n = pixels.Length;

        var palStates = new List<ColorState>();
        var palLab = new List<OkLab>();
        foreach (var e in map.Entries)
        {
            if (e == null || e.state == ColorState.None) continue;
            if (e.color.a < 0.5f) continue;
            palStates.Add(e.state);
            palLab.Add(SrgbToOkLab(e.color));
        }

        var px = new OkLab[n];
        var alpha = new float[n];
        var transparent = new bool[n];
        for (var i = 0; i < n; i++)
        {
            var c = pixels[i];
            alpha[i] = Mathf.Clamp01(c.a);
            if (alpha[i] < opt.alphaEpsilon) { transparent[i] = true; continue; }
            px[i] = SrgbToOkLab(c);
        }

        var edge = opt.edgeAware && opt.edgeThreshold > 0f
            ? DetectEdges(px, transparent, w, h, opt.edgeThreshold)
            : null;

        var wL = Mathf.Max(0f, opt.lightnessWeight);
        var tol2 = opt.tolerance * opt.tolerance;
        var unmatched = new List<int>();
        if (!opt.lockToFixedPalette)
        {
            var unmatchedEdge = new List<int>();
            for (var i = 0; i < n; i++)
            {
                if (transparent[i]) continue;
                NearestFixed(px[i], palLab, wL, out var nd);
                if (nd <= tol2) continue;
                if (edge != null && edge[i]) unmatchedEdge.Add(i);
                else unmatched.Add(i);
            }
            if (unmatched.Count == 0) unmatched = unmatchedEdge;
        }

        var floodActive = opt.backgroundDetect == BackgroundDetect.FloodFill
                          && opt.backgroundMode != BackgroundMode.Playable;
        var isBg = floodActive ? FloodFillBackground(px, alpha, transparent, w, h, opt) : null;

        var dynLabs = new List<OkLab>();
        if (!opt.lockToFixedPalette && unmatched.Count > 0)
        {
            var rng = new System.Random(opt.kmeansSeed);
            List<int> sample;
            if (unmatched.Count > KmeansSubsampleMax)
            {
                var copy = new List<int>(unmatched);
                sample = new List<int>(KmeansSubsampleMax);
                for (var i = 0; i < KmeansSubsampleMax; i++)
                {
                    var j = i + rng.Next(copy.Count - i);
                    var tmp = copy[i]; copy[i] = copy[j]; copy[j] = tmp;
                    sample.Add(copy[i]);
                }
            }
            else sample = unmatched;

            var m = sample.Count;
            var pts = new OkLab[m];
            var wts = new float[m];
            var totalW = 0f;
            for (var i = 0; i < m; i++) { pts[i] = px[sample[i]]; wts[i] = alpha[sample[i]]; totalW += wts[i]; }

            var centroids = KMeansPlusPlus(pts, wts, ColorIds.Cap, rng);
            var cw = new float[centroids.Count];
            for (var i = 0; i < m; i++)
            {
                var best = 0; var bd = float.MaxValue;
                for (var j = 0; j < centroids.Count; j++) { var d = DistSq(pts[i], centroids[j]); if (d < bd) { bd = d; best = j; } }
                cw[best] += wts[i];
            }

            var minW = MinClusterWeightFrac * totalW;
            var snap2 = opt.snapTolerance * opt.snapTolerance;
            for (var j = 0; j < centroids.Count; j++)
            {
                if (cw[j] < minW) continue;
                NearestFixed(centroids[j], palLab, wL, out var nd);
                if (nd <= snap2) continue;
                dynLabs.Add(centroids[j]);
            }
            dynLabs.Sort(CompareOkLabLightness);
        }

        var candLab = new List<OkLab>();
        var candState = new List<ColorState>();
        var candFixed = new List<bool>();
        for (var k = 0; k < palLab.Count; k++) { candLab.Add(palLab[k]); candState.Add(palStates[k]); candFixed.Add(true); }
        foreach (var d in dynLabs) { candLab.Add(d); candState.Add(ColorState.None); candFixed.Add(false); }

        TargetSize(w, h, opt.maxSize, opt.targetWidth, opt.targetHeight, out var outW, out var outH);
        var layout = new ColorState[outW, outH];
        var lockedBg = new bool[outW, outH];
        var r = new Result { layout = layout, lockedBackground = lockedBg };

        if (candLab.Count == 0) { result = r; return true; }

        var labelIdx = new int[n];
        for (var i = 0; i < n; i++)
        {
            if (transparent[i]) { labelIdx[i] = -1; continue; }
            var best = -1; var bd = float.MaxValue;
            for (var k = 0; k < candLab.Count; k++) { var d = ClassifyDistSq(px[i], candLab[k], wL); if (d < bd) { bd = d; best = k; } }
            labelIdx[i] = best;
        }

        var trackBg = floodActive && opt.backgroundMode == BackgroundMode.Locked;
        var cell = new int[outW, outH];
        var bgCell = floodActive ? new bool[outW, outH] : null;
        var bgLabel = trackBg ? new int[outW, outH] : null;
        var votes = new Dictionary<int, float>();
        var edgeVotes = edge != null ? new Dictionary<int, float>() : null;
        var bgVotes = trackBg ? new Dictionary<int, float>() : null;
        for (var oy = 0; oy < outH; oy++)
        for (var ox = 0; ox < outW; ox++)
        {
            var x0 = ox * w / outW; var x1 = (ox + 1) * w / outW;
            var y0 = oy * h / outH; var y1 = (oy + 1) * h / outH;
            if (x1 <= x0) x1 = x0 + 1;
            if (y1 <= y0) y1 = y0 + 1;

            votes.Clear();
            edgeVotes?.Clear();
            bgVotes?.Clear();
            var opaqueWeight = 0f;
            var bgWeight = 0f;
            float area = (x1 - x0) * (y1 - y0);
            for (var y = y0; y < y1 && y < h; y++)
            for (var x = x0; x < x1 && x < w; x++)
            {
                var idx = y * w + x;
                if (transparent[idx]) continue;
                if (isBg != null && isBg[idx])
                {
                    bgWeight += alpha[idx];
                    if (trackBg) { bgVotes.TryGetValue(labelIdx[idx], out var bc); bgVotes[labelIdx[idx]] = bc + alpha[idx]; }
                    continue;
                }
                var li = labelIdx[idx];
                if (edge != null && edge[idx])
                {
                    edgeVotes.TryGetValue(li, out var ec);
                    edgeVotes[li] = ec + alpha[idx];
                }
                else
                {
                    votes.TryGetValue(li, out var cur);
                    votes[li] = cur + alpha[idx];
                }
                opaqueWeight += alpha[idx];
            }
            var coverage = area > 0 ? opaqueWeight / area : 0f;
            if (coverage < opt.coverageThreshold)
            {
                cell[ox, oy] = -1;
                if (bgCell != null && area > 0 && bgWeight / area >= opt.coverageThreshold)
                {
                    bgCell[ox, oy] = true;
                    if (trackBg)
                    {
                        var bb = -1; var bv = -1f;
                        foreach (var kv in bgVotes)
                            if (kv.Value > bv || (kv.Value == bv && kv.Key < bb)) { bv = kv.Value; bb = kv.Key; }
                        bgLabel[ox, oy] = bb;
                    }
                }
                continue;
            }

            var pool = votes.Count > 0 || edgeVotes == null ? votes : edgeVotes;
            var bestLi = -1; var bestVote = -1f;
            foreach (var kv in pool)
                if (kv.Value > bestVote || (kv.Value == bestVote && kv.Key < bestLi)) { bestVote = kv.Value; bestLi = kv.Key; }
            cell[ox, oy] = bestLi;
        }

        var parent = new int[candLab.Count];
        for (var i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }

        int[] RepWeights()
        {
            var wgt = new int[candLab.Count];
            for (var oy = 0; oy < outH; oy++)
            for (var ox = 0; ox < outW; ox++)
                if (cell[ox, oy] >= 0) wgt[Find(cell[ox, oy])]++;
            return wgt;
        }

        List<int> ActiveReps()
        {
            var set = new HashSet<int>();
            for (var oy = 0; oy < outH; oy++)
            for (var ox = 0; ox < outW; ox++)
                if (cell[ox, oy] >= 0) set.Add(Find(cell[ox, oy]));
            var list = new List<int>(set);
            list.Sort();
            return list;
        }

        void MergePair(int a, int b, int[] wgt)
        {
            a = Find(a); b = Find(b);
            if (a == b) return;
            bool fa = candFixed[a], fb = candFixed[b];
            int keep, drop;
            if (fa && !fb) { keep = a; drop = b; }
            else if (fb && !fa) { keep = b; drop = a; }
            else if (wgt[a] > wgt[b] || (wgt[a] == wgt[b] && a <= b)) { keep = a; drop = b; }
            else { keep = b; drop = a; }
            parent[drop] = keep;
        }

        int ClosestPair(List<int> reps, out int outA, out int outB)
        {
            outA = -1; outB = -1;
            var bd = float.MaxValue;
            for (var i = 0; i < reps.Count; i++)
            for (var j = i + 1; j < reps.Count; j++)
            {
                var d = DistSq(candLab[reps[i]], candLab[reps[j]]);
                if (d < bd) { bd = d; outA = reps[i]; outB = reps[j]; }
            }
            return outA >= 0 ? 1 : 0;
        }

        var sep2 = opt.minColorSeparation * opt.minColorSeparation;
        while (true)
        {
            var reps = ActiveReps();
            if (ClosestPair(reps, out var a, out var b) == 0) break;
            if (DistSq(candLab[a], candLab[b]) >= sep2) break;
            MergePair(a, b, RepWeights());
        }

        var background = -1;
        if (opt.backgroundMode != BackgroundMode.Playable && !floodActive)
        {
            var wgt = RepWeights();
            var reps = ActiveReps();
            if (opt.backgroundDetect == BackgroundDetect.Dominant)
            {
                var total = 0;
                foreach (var rp in reps) total += wgt[rp];
                var bestRp = -1; var bestC = 0;
                foreach (var rp in reps) if (wgt[rp] > bestC) { bestC = wgt[rp]; bestRp = rp; }
                if (bestRp >= 0 && bestC > 0.5f * total) background = bestRp;
            }
            else
            {
                var bc = new Dictionary<int, int>();
                void Tally(int ox, int oy)
                {
                    var li = cell[ox, oy];
                    if (li < 0) return;
                    var rp = Find(li);
                    bc.TryGetValue(rp, out var c2); bc[rp] = c2 + 1;
                }
                for (var ox = 0; ox < outW; ox++) { Tally(ox, 0); Tally(ox, outH - 1); }
                for (var oy = 0; oy < outH; oy++) { Tally(0, oy); Tally(outW - 1, oy); }
                var bestRp = -1; var bestC = 0;
                foreach (var kv in bc) if (kv.Value > bestC || (kv.Value == bestC && kv.Key < bestRp)) { bestC = kv.Value; bestRp = kv.Key; }
                background = bestRp;
            }
        }

        if (opt.maxPlayableColors > 0)
        {
            while (true)
            {
                var reps = ActiveReps();
                if (background >= 0)
                    for (var i = reps.Count - 1; i >= 0; i--)
                        if (reps[i] == background) reps.RemoveAt(i);
                if (reps.Count <= opt.maxPlayableColors) break;
                if (ClosestPair(reps, out var a, out var b) == 0) break;
                MergePair(a, b, RepWeights());
            }
        }

        if (background >= 0)
        {
            for (var oy = 0; oy < outH; oy++)
            for (var ox = 0; ox < outW; ox++)
            {
                if (cell[ox, oy] < 0 || Find(cell[ox, oy]) != background) continue;
                if (opt.backgroundMode == BackgroundMode.None) cell[ox, oy] = -1;
                else if (opt.backgroundMode == BackgroundMode.Locked) lockedBg[ox, oy] = true;
            }
        }

        if (trackBg)
        {
            for (var oy = 0; oy < outH; oy++)
            for (var ox = 0; ox < outW; ox++)
            {
                if (!bgCell[ox, oy] || bgLabel[ox, oy] < 0) continue;
                cell[ox, oy] = Find(bgLabel[ox, oy]);
                lockedBg[ox, oy] = true;
            }
        }

        var present = ActiveReps();
        var dynReps = new List<int>();
        foreach (var rp in present) if (!candFixed[rp]) dynReps.Add(rp);
        for (var i = 0; i < dynReps.Count - 1; i++)
        {
            var lightestIndex = i;
            for (var j = i + 1; j < dynReps.Count; j++)
                if (candLab[dynReps[j]].L < candLab[dynReps[lightestIndex]].L)
                    lightestIndex = j;

            if (lightestIndex == i) continue;
            var value = dynReps[i];
            dynReps[i] = dynReps[lightestIndex];
            dynReps[lightestIndex] = value;
        }

        var finalState = new ColorState[candLab.Count];
        for (var i = 0; i < finalState.Length; i++) finalState[i] = ColorState.None;
        foreach (var rp in present) if (candFixed[rp]) finalState[rp] = candState[rp];
        for (var i = 0; i < dynReps.Count; i++)
        {
            finalState[dynReps[i]] = ColorIds.FromIndex(i);
            r.dynamicColors.Add(new DynamicColorEntry(ColorIds.DynamicBase + i, OkLabToSRGB(candLab[dynReps[i]])));
        }

        for (var oy = 0; oy < outH; oy++)
        for (var ox = 0; ox < outW; ox++)
            layout[ox, oy] = cell[ox, oy] < 0 ? ColorState.None : finalState[Find(cell[ox, oy])];

        r.capReached = dynReps.Count >= ColorIds.Cap;
        result = r;
        return true;
    }

    private static bool[] FloodFillBackground(OkLab[] px, float[] alpha, bool[] transparent, int w, int h, OklabOptions opt)
    {
        var n = w * h;
        var isBg = new bool[n];
        var visited = new bool[n];
        var refs = DominantBorderColors(px, alpha, transparent, w, h, opt);
        var ft2 = opt.floodTolerance * opt.floodTolerance;
        var globalCap = opt.floodTolerance * 2.5f;
        var gc2 = globalCap * globalCap;
        var queue = new Queue<int>();

        void TrySeed(int x, int y)
        {
            var i = y * w + x;
            if (visited[i]) return;
            if (transparent[i] || (refs.Count > 0 && MinDistSq(px[i], refs) <= ft2))
            { visited[i] = true; queue.Enqueue(i); }
        }
        for (var x = 0; x < w; x++) { TrySeed(x, 0); TrySeed(x, h - 1); }
        for (var y = 0; y < h; y++) { TrySeed(0, y); TrySeed(w - 1, y); }

        void Visit(int qx, int qy, OkLab curLab, bool curTrans)
        {
            if (qx < 0 || qy < 0 || qx >= w || qy >= h) return;
            var q = qy * w + qx;
            if (visited[q]) return;
            bool pass;
            if (transparent[q]) pass = true;
            else if (refs.Count == 0) pass = false;
            else
            {
                var nearRef = MinDistSq(px[q], refs) <= gc2;
                var localOk = curTrans || DistSq(curLab, px[q]) <= ft2;
                pass = nearRef && localOk;
            }
            if (pass) { visited[q] = true; queue.Enqueue(q); }
        }

        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            isBg[p] = true;
            var pTrans = transparent[p];
            var lab = px[p];
            int x0 = p % w, y0 = p / w;
            Visit(x0 - 1, y0, lab, pTrans);
            Visit(x0 + 1, y0, lab, pTrans);
            Visit(x0, y0 - 1, lab, pTrans);
            Visit(x0, y0 + 1, lab, pTrans);
        }

        var bgCount = 0;
        var opaqueCount = 0;
        var bgOpaque = 0;
        for (var i = 0; i < n; i++)
        {
            if (isBg[i]) bgCount++;
            if (!transparent[i]) { opaqueCount++; if (isBg[i]) bgOpaque++; }
        }
        if (bgCount < 0.05f * n) return new bool[n];
        if (opaqueCount > 0 && bgOpaque > 0.85f * opaqueCount) return new bool[n];
        return isBg;
    }

    private static List<OkLab> DominantBorderColors(OkLab[] px, float[] alpha, bool[] transparent, int w, int h, OklabOptions opt)
    {
        var labs = new List<OkLab>();
        var wts = new List<float>();
        void Add(int x, int y) { var i = y * w + x; if (transparent[i]) return; labs.Add(px[i]); wts.Add(alpha[i]); }
        for (var x = 0; x < w; x++) { Add(x, 0); Add(x, h - 1); }
        for (var y = 0; y < h; y++) { Add(0, y); Add(w - 1, y); }

        var result = new List<OkLab>();
        if (labs.Count == 0) return result;

        var rng = new System.Random(opt.kmeansSeed);
        var pts = labs.ToArray();
        var warr = wts.ToArray();
        var cents = KMeansPlusPlus(pts, warr, 2, rng);

        var cw = new float[cents.Count];
        var total = 0f;
        for (var i = 0; i < pts.Length; i++)
        {
            var best = 0; var bd = float.MaxValue;
            for (var j = 0; j < cents.Count; j++) { var d = DistSq(pts[i], cents[j]); if (d < bd) { bd = d; best = j; } }
            cw[best] += warr[i]; total += warr[i];
        }
        for (var j = 0; j < cents.Count; j++) if (total > 0 && cw[j] >= 0.15f * total) result.Add(cents[j]);
        if (result.Count == 0 && cents.Count > 0)
        {
            var bj = 0; for (var j = 1; j < cents.Count; j++) if (cw[j] > cw[bj]) bj = j;
            result.Add(cents[bj]);
        }
        return result;
    }

    private static float MinDistSq(OkLab c, List<OkLab> refs)
    {
        var best = float.MaxValue;
        for (var i = 0; i < refs.Count; i++) { var d = DistSq(c, refs[i]); if (d < best) best = d; }
        return best;
    }

    private static int NearestFixed(OkLab lab, List<OkLab> palLab, float wL, out float bestDist)
    {
        var best = -1;
        bestDist = float.MaxValue;
        for (var k = 0; k < palLab.Count; k++)
        {
            var d = ClassifyDistSq(lab, palLab[k], wL);
            if (d < bestDist) { bestDist = d; best = k; }
        }
        return best;
    }

    private const float NeutralChromaSq = 0.04f * 0.04f;

    private static float ClassifyDistSq(OkLab x, OkLab y, float wL)
    {
        float dL = x.L - y.L, dA = x.a - y.a, dB = x.b - y.b;
        if (wL < 1f)
        {
            var cx = x.a * x.a + x.b * x.b;
            var cy = y.a * y.a + y.b * y.b;
            if (cx >= NeutralChromaSq && cy >= NeutralChromaSq)
                return wL * wL * dL * dL + dA * dA + dB * dB;
        }
        return dL * dL + dA * dA + dB * dB;
    }

    private static bool[] DetectEdges(OkLab[] px, bool[] transparent, int w, int h, float threshold)
    {
        var edge = new bool[px.Length];
        var t2 = threshold * threshold;

        bool IsStep(int i, int nx, int ny)
        {
            if (nx < 0 || ny < 0 || nx >= w || ny >= h) return false;
            var j = ny * w + nx;
            if (transparent[j]) return true;
            return DistSq(px[i], px[j]) > t2;
        }

        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var i = y * w + x;
            if (transparent[i]) continue;
            edge[i] = IsStep(i, x - 1, y) || IsStep(i, x + 1, y) || IsStep(i, x, y - 1) || IsStep(i, x, y + 1);
        }
        return edge;
    }

    private static List<OkLab> KMeansPlusPlus(OkLab[] pts, float[] wts, int k, System.Random rng)
    {
        var m = pts.Length;
        k = Mathf.Min(k, m);
        var centroids = new List<OkLab>(k);
        if (m == 0) return centroids;

        centroids.Add(pts[WeightedPick(wts, rng)]);
        var dist = new double[m];
        for (var c = 1; c < k; c++)
        {
            double sum = 0;
            for (var i = 0; i < m; i++)
            {
                var bd = float.MaxValue;
                for (var j = 0; j < centroids.Count; j++)
                {
                    var d = DistSq(pts[i], centroids[j]);
                    if (d < bd) bd = d;
                }
                dist[i] = (double)bd * wts[i];
                sum += dist[i];
            }
            if (sum <= 0) break;

            var target = rng.NextDouble() * sum;
            var pick = m - 1;
            double acc = 0;
            for (var i = 0; i < m; i++) { acc += dist[i]; if (acc >= target) { pick = i; break; } }
            centroids.Add(pts[pick]);
        }

        var assign = new int[m];
        for (var iter = 0; iter < KmeansMaxIter; iter++)
        {
            for (var i = 0; i < m; i++)
            {
                var best = 0;
                var bd = float.MaxValue;
                for (var j = 0; j < centroids.Count; j++)
                {
                    var d = DistSq(pts[i], centroids[j]);
                    if (d < bd) { bd = d; best = j; }
                }
                assign[i] = best;
            }

            var kc = centroids.Count;
            var sumL = new double[kc];
            var sumA = new double[kc];
            var sumB = new double[kc];
            var sumW = new double[kc];
            for (var i = 0; i < m; i++)
            {
                var a = assign[i];
                var wt = wts[i];
                sumL[a] += pts[i].L * wt;
                sumA[a] += pts[i].a * wt;
                sumB[a] += pts[i].b * wt;
                sumW[a] += wt;
            }

            var move = 0f;
            for (var j = 0; j < kc; j++)
            {
                OkLab nc;
                if (sumW[j] <= 0)
                    nc = pts[FarthestPoint(pts, centroids)];
                else
                    nc = new OkLab((float)(sumL[j] / sumW[j]), (float)(sumA[j] / sumW[j]), (float)(sumB[j] / sumW[j]));
                move += Mathf.Sqrt(DistSq(centroids[j], nc));
                centroids[j] = nc;
            }
            if (move < 1e-5f) break;
        }
        return centroids;
    }

    private static int WeightedPick(float[] wts, System.Random rng)
    {
        double sum = 0;
        for (var i = 0; i < wts.Length; i++) sum += wts[i];
        if (sum <= 0) return 0;
        var target = rng.NextDouble() * sum;
        double acc = 0;
        for (var i = 0; i < wts.Length; i++) { acc += wts[i]; if (acc >= target) return i; }
        return wts.Length - 1;
    }

    private static int FarthestPoint(OkLab[] pts, List<OkLab> centroids)
    {
        var far = 0;
        var bd = -1f;
        for (var i = 0; i < pts.Length; i++)
        {
            var nd = float.MaxValue;
            for (var j = 0; j < centroids.Count; j++)
            {
                var d = DistSq(pts[i], centroids[j]);
                if (d < nd) nd = d;
            }
            if (nd > bd) { bd = nd; far = i; }
        }
        return far;
    }


    private static int CompareOkLabLightness(OkLab left, OkLab right)
    {
        return left.L.CompareTo(right.L);
    }

    private struct OkLab
    {
        public float L, a, b;
        public OkLab(float l, float a, float b) { L = l; this.a = a; this.b = b; }
    }

    private static float DistSq(OkLab x, OkLab y)
    {
        float dL = x.L - y.L, dA = x.a - y.a, dB = x.b - y.b;
        return dL * dL + dA * dA + dB * dB;
    }

    private static float SrgbToLinear(float c) =>
        c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

    private static float LinearToSrgb(float c)
    {
        c = Mathf.Clamp01(c);
        return c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
    }

    private static OkLab SrgbToOkLab(Color c) =>
        LinearToOkLab(SrgbToLinear(c.r), SrgbToLinear(c.g), SrgbToLinear(c.b));

    private static OkLab LinearToOkLab(float r, float g, float b)
    {
        var l = 0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b;
        var m = 0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b;
        var s = 0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b;

        var l_ = Mathf.Pow(Mathf.Max(0f, l), 1f / 3f);
        var m_ = Mathf.Pow(Mathf.Max(0f, m), 1f / 3f);
        var s_ = Mathf.Pow(Mathf.Max(0f, s), 1f / 3f);

        return new OkLab(
            0.2104542553f * l_ + 0.7936177850f * m_ - 0.0040720468f * s_,
            1.9779984951f * l_ - 2.4285922050f * m_ + 0.4505937099f * s_,
            0.0259040371f * l_ + 0.7827717662f * m_ - 0.8086757660f * s_);
    }

    private static Color OkLabToSRGB(OkLab c)
    {
        var l_ = c.L + 0.3963377774f * c.a + 0.2158037573f * c.b;
        var m_ = c.L - 0.1055613458f * c.a - 0.0638541728f * c.b;
        var s_ = c.L - 0.0894841775f * c.a - 1.2914855480f * c.b;

        var l = l_ * l_ * l_;
        var m = m_ * m_ * m_;
        var s = s_ * s_ * s_;

        var r = 4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s;
        var g = -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s;
        var b = -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s;

        return new Color(LinearToSrgb(r), LinearToSrgb(g), LinearToSrgb(b), 1f);
    }
}
