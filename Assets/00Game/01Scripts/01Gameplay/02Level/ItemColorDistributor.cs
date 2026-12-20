using System;
using System.Collections.Generic;
using UnityEngine;

public static class ItemColorDistributor
{
    private static readonly Vector2Int[] CardinalDirections =
    {
        Vector2Int.left,
        Vector2Int.right,
        Vector2Int.up,
        Vector2Int.down,
    };

    private static readonly Vector2Int[] DiagonalDirections =
    {
        new Vector2Int(-1, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(1, -1),
        new Vector2Int(1, 1),
    };

    private const int MaxOrganicClusterScan = 24;
    private const int PreserveShapeProbeCount = 8;
    private const int PreserveShapeMaxAttempts = 8000;

    public static ColorState[] DistributeBestEffort(
        int cellCount,
        Func<int, ColorState> cellColor,
        out int sameColorCount)
    {
        sameColorCount = 0;
        var result = new ColorState[cellCount];
        if (cellCount <= 0 || cellColor == null) return result;

        var remaining = new Dictionary<ColorState, int>();
        for (var i = 0; i < cellCount; i++)
            remaining[cellColor(i)] = remaining.GetValueOrDefault(cellColor(i)) + 1;

        var unassigned = CreateIndexList(cellCount);
        while (unassigned.Count > 0)
        {
            var color = FindMostRemainingColor(remaining);
            var idx = FindDifferentColorIndex(unassigned, cellColor, color);
            if (idx < 0) { idx = 0; sameColorCount++; }

            result[unassigned[idx]] = color;
            remaining[color]--;
            unassigned.RemoveAt(idx);
        }

        return result;
    }

    private static ColorState FindMostRemainingColor(Dictionary<ColorState, int> remaining)
    {
        var selectedColor = ColorState.None;
        var highestCount = int.MinValue;
        foreach (var pair in remaining)
        {
            if (pair.Value <= 0 || pair.Value <= highestCount) continue;
            selectedColor = pair.Key;
            highestCount = pair.Value;
        }
        return selectedColor;
    }

    private static int FindDifferentColorIndex(
        IReadOnlyList<int> indices,
        Func<int, ColorState> cellColor,
        ColorState color)
    {
        for (var i = 0; i < indices.Count; i++)
            if (cellColor(indices[i]) != color) return i;
        return -1;
    }

    public static ColorState[] DistributeClusteredBestEffort(
        IReadOnlyList<Vector2Int> positions,
        Func<int, ColorState> cellColor,
        float clustering,
        out int sameColorCount)
    {
        var cellCount = positions?.Count ?? 0;
        var result = DistributeBestEffort(cellCount, cellColor, out sameColorCount);
        return ShapeClusters(result, positions, cellColor, clustering);
    }

    public static ColorState[] ShapeClusters(
        ColorState[] assignment,
        IReadOnlyList<Vector2Int> positions,
        Func<int, ColorState> cellColor,
        float clustering)
    {
        var cellCount = positions?.Count ?? 0;
        if (assignment == null) return null;
        if (cellCount < 2 || positions == null || cellColor == null || assignment.Length < cellCount)
            return assignment;

        var indexAt = new Dictionary<Vector2Int, int>(cellCount);
        for (var i = 0; i < cellCount; i++) indexAt[positions[i]] = i;

        for (var attempt = 0; attempt < cellCount * 8; attempt++)
        {
            var a = UnityEngine.Random.Range(0, cellCount);
            var b = UnityEngine.Random.Range(0, cellCount);
            TrySwapWithoutMoreMatches(assignment, cellColor, a, b);
        }

        clustering = Mathf.Clamp01(clustering);
        if (clustering > 0f)
        {
            var organicSeed = UnityEngine.Random.Range(1, int.MaxValue);
            var visitMarks = new int[cellCount];
            var visitStamp = 0;
            var clusterQueue = new int[Mathf.Min(cellCount, MaxOrganicClusterScan)];
            var shapedClustering = Mathf.SmoothStep(0f, 1f, clustering);
            var attempts = Mathf.RoundToInt(cellCount * Mathf.Lerp(10f, 68f, shapedClustering));

            for (var attempt = 0; attempt < attempts; attempt++)
            {
                var a = UnityEngine.Random.Range(0, cellCount);
                var b = PickOrganicSwapCandidate(assignment, positions, indexAt, a);
                if (a == b || assignment[a] == assignment[b]) continue;

                var oldMatches = MatchCount(assignment, cellColor, a, b);
                var before = OrganicPlacementScore(
                                 assignment, positions, indexAt, a, clustering, organicSeed,
                                 visitMarks, clusterQueue, ref visitStamp) +
                             OrganicPlacementScore(
                                 assignment, positions, indexAt, b, clustering, organicSeed,
                                 visitMarks, clusterQueue, ref visitStamp);

                (assignment[a], assignment[b]) = (assignment[b], assignment[a]);
                var newMatches = MatchCount(assignment, cellColor, a, b);
                var after = OrganicPlacementScore(
                                assignment, positions, indexAt, a, clustering, organicSeed,
                                visitMarks, clusterQueue, ref visitStamp) +
                            OrganicPlacementScore(
                                assignment, positions, indexAt, b, clustering, organicSeed,
                                visitMarks, clusterQueue, ref visitStamp);

                var progress = attempts <= 1 ? 1f : attempt / (float)(attempts - 1);
                var temperature = Mathf.Lerp(0.42f, 0.025f, progress) *
                                  Mathf.Lerp(1f, 0.65f, clustering);
                var delta = after - before;
                var acceptShape = delta >= 0f ||
                                  UnityEngine.Random.value < Mathf.Exp(delta / Mathf.Max(0.001f, temperature));
                var accept = newMatches <= oldMatches && acceptShape;
                if (!accept) (assignment[a], assignment[b]) = (assignment[b], assignment[a]);
            }
        }

        return assignment;
    }

    public static ColorState[] DistributePreserveShape(
        IReadOnlyList<Vector2Int> positions,
        Func<int, ColorState> cellColor)
    {
        var cellCount = positions?.Count ?? 0;
        if (cellCount < 2 || positions == null || cellColor == null) return null;

        var boardColors = new ColorState[cellCount];
        for (var i = 0; i < cellCount; i++) boardColors[i] = cellColor(i);

        var seed = BuildPreserveShapeSeed(positions, boardColors);
        if (seed == null) return null;

        seed = ShapePreserveBestEffort(seed, positions, cellColor);
        for (var i = 0; i < cellCount; i++)
            if (seed[i] == boardColors[i])
                return null;
        return seed;
    }

    public static ColorState[] ShapePreserveBestEffort(
        ColorState[] assignment,
        IReadOnlyList<Vector2Int> positions,
        Func<int, ColorState> cellColor)
    {
        var cellCount = positions?.Count ?? 0;
        if (assignment == null) return null;
        if (cellCount < 2 || positions == null || cellColor == null || assignment.Length < cellCount)
            return assignment;

        var boardColors = new ColorState[cellCount];
        for (var i = 0; i < cellCount; i++) boardColors[i] = cellColor(i);

        var proximity = BuildColorDistanceLookup(positions, boardColors);
        ImprovePreserveShape(assignment, positions, boardColors, proximity);
        return assignment;
    }

    private static ColorState[] BuildPreserveShapeSeed(
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyList<ColorState> boardColors)
    {
        var orders = BuildTraversalOrders(positions);
        ColorState[] best = null;
        var bestCost = float.MaxValue;

        foreach (var order in orders)
        {
            var shifted = TryBuildShiftedAssignment(order, positions, boardColors, out var cost);
            if (shifted == null || cost >= bestCost) continue;
            best = shifted;
            bestCost = cost;
        }

        return best;
    }

    private static List<int[]> BuildTraversalOrders(IReadOnlyList<Vector2Int> positions)
    {
        var count = positions.Count;
        var rowMajor = CreateIndexArray(count);
        SortTraversalOrder(rowMajor, positions, horizontalFirst: true);
        var columnMajor = CreateIndexArray(count);
        SortTraversalOrder(columnMajor, positions, horizontalFirst: false);

        return new List<int[]>
        {
            rowMajor,
            BuildSnakeOrder(rowMajor, positions, horizontalBands: true),
            columnMajor,
            BuildSnakeOrder(columnMajor, positions, horizontalBands: false),
        };
    }

    private static void SortTraversalOrder(
        int[] indices,
        IReadOnlyList<Vector2Int> positions,
        bool horizontalFirst)
    {
        for (var i = 1; i < indices.Length; i++)
        {
            int value = indices[i];
            int insertAt = i;
            while (insertAt > 0
                   && IsPositionBefore(value, indices[insertAt - 1], positions, horizontalFirst))
            {
                indices[insertAt] = indices[insertAt - 1];
                insertAt--;
            }
            indices[insertAt] = value;
        }
    }

    private static bool IsPositionBefore(
        int leftIndex,
        int rightIndex,
        IReadOnlyList<Vector2Int> positions,
        bool horizontalFirst)
    {
        var left = positions[leftIndex];
        var right = positions[rightIndex];
        int primaryComparison = horizontalFirst
            ? left.y.CompareTo(right.y)
            : left.x.CompareTo(right.x);
        if (primaryComparison != 0) return primaryComparison < 0;
        return horizontalFirst ? left.x < right.x : left.y < right.y;
    }

    private static int[] BuildSnakeOrder(
        IReadOnlyList<int> sortedIndices,
        IReadOnlyList<Vector2Int> positions,
        bool horizontalBands)
    {
        var result = new List<int>(sortedIndices.Count);
        var band = int.MinValue;
        var buffer = new List<int>();

        void Flush()
        {
            if (buffer.Count == 0) return;
            if (((band - (horizontalBands ? positions[sortedIndices[0]].y : positions[sortedIndices[0]].x)) & 1) != 0)
                buffer.Reverse();
            result.AddRange(buffer);
            buffer.Clear();
        }

        for (var i = 0; i < sortedIndices.Count; i++)
        {
            var index = sortedIndices[i];
            var nextBand = horizontalBands ? positions[index].y : positions[index].x;
            if (band != int.MinValue && nextBand != band) Flush();
            band = nextBand;
            buffer.Add(index);
        }
        Flush();
        return result.ToArray();
    }

    private static ColorState[] TryBuildShiftedAssignment(
        IReadOnlyList<int> order,
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyList<ColorState> boardColors,
        out float bestCost)
    {
        bestCost = float.MaxValue;
        var count = order.Count;
        if (count < 2) return null;

        ColorState[] best = null;
        for (var shift = 1; shift < count; shift++)
        {
            var valid = true;
            var cost = 0f;
            for (var slot = 0; slot < count; slot++)
            {
                var target = order[slot];
                var source = order[(slot + shift) % count];
                if (boardColors[source] == boardColors[target])
                {
                    valid = false;
                    break;
                }

                cost += (positions[target] - positions[source]).sqrMagnitude;
                if (cost >= bestCost)
                {
                    valid = false;
                    break;
                }
            }

            if (!valid) continue;

            var candidate = new ColorState[count];
            for (var slot = 0; slot < count; slot++)
            {
                var target = order[slot];
                var source = order[(slot + shift) % count];
                candidate[target] = boardColors[source];
            }

            best = candidate;
            bestCost = cost;
        }

        return best;
    }

    private static Dictionary<ColorState, float[]> BuildColorDistanceLookup(
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyList<ColorState> boardColors)
    {
        var byColor = new Dictionary<ColorState, List<int>>();
        for (var i = 0; i < boardColors.Count; i++)
        {
            byColor.TryAdd(boardColors[i], new List<int>());
            byColor[boardColors[i]].Add(i);
        }

        var lookup = new Dictionary<ColorState, float[]>();
        foreach (var pair in byColor)
        {
            var costs = new float[positions.Count];
            for (var i = 0; i < positions.Count; i++)
            {
                var best = float.MaxValue;
                foreach (var sourceIndex in pair.Value)
                {
                    var dist = (positions[i] - positions[sourceIndex]).sqrMagnitude;
                    if (dist < best) best = dist;
                }
                costs[i] = best;
            }
            lookup[pair.Key] = costs;
        }
        return lookup;
    }

    private static void ImprovePreserveShape(
        ColorState[] assignment,
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyList<ColorState> boardColors,
        IReadOnlyDictionary<ColorState, float[]> proximity)
    {
        var cellCount = positions.Count;
        if (cellCount < 2) return;

        var attempts = Mathf.Clamp(cellCount * 10, 200, PreserveShapeMaxAttempts);
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            var a = UnityEngine.Random.Range(0, cellCount);
            var b = PickPreserveSwapCandidate(a, positions, boardColors, assignment, proximity);
            if (a == b || assignment[a] == assignment[b]) continue;
            if (assignment[b] == boardColors[a] || assignment[a] == boardColors[b]) continue;

            var before = proximity[assignment[a]][a] + proximity[assignment[b]][b];
            var after = proximity[assignment[b]][a] + proximity[assignment[a]][b];
            if (after > before) continue;

            (assignment[a], assignment[b]) = (assignment[b], assignment[a]);
        }
    }

    private static int PickPreserveSwapCandidate(
        int source,
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyList<ColorState> boardColors,
        IReadOnlyList<ColorState> assignment,
        IReadOnlyDictionary<ColorState, float[]> proximity)
    {
        var best = source;
        var bestGain = 0f;

        for (var probe = 0; probe < PreserveShapeProbeCount; probe++)
        {
            var candidate = UnityEngine.Random.Range(0, positions.Count);
            if (candidate == source || assignment[candidate] == assignment[source]) continue;
            if (assignment[candidate] == boardColors[source] || assignment[source] == boardColors[candidate]) continue;

            var before = proximity[assignment[source]][source] + proximity[assignment[candidate]][candidate];
            var after = proximity[assignment[candidate]][source] + proximity[assignment[source]][candidate];
            var gain = before - after;
            if (gain <= bestGain) continue;
            bestGain = gain;
            best = candidate;
        }

        if (best != source) return best;

        var start = UnityEngine.Random.Range(0, positions.Count);
        for (var offset = 0; offset < positions.Count; offset++)
        {
            var candidate = (start + offset) % positions.Count;
            if (candidate == source || assignment[candidate] == assignment[source]) continue;
            if (assignment[candidate] == boardColors[source] || assignment[source] == boardColors[candidate]) continue;
            return candidate;
        }

        return source;
    }

    private static bool TrySwapWithoutMoreMatches(
        ColorState[] result,
        Func<int, ColorState> cellColor,
        int a,
        int b)
    {
        if (a == b || result[a] == result[b]) return false;
        var oldMatches = MatchCount(result, cellColor, a, b);
        (result[a], result[b]) = (result[b], result[a]);
        if (MatchCount(result, cellColor, a, b) <= oldMatches) return true;
        (result[a], result[b]) = (result[b], result[a]);
        return false;
    }

    private static int PickOrganicSwapCandidate(
        IReadOnlyList<ColorState> result,
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyDictionary<Vector2Int, int> indexAt,
        int target)
    {
        var roll = UnityEngine.Random.value;

        if (roll < 0.62f)
        {
            var directionOffset = UnityEngine.Random.Range(0, CardinalDirections.Length);
            for (var d = 0; d < CardinalDirections.Length; d++)
            {
                var direction = CardinalDirections[(directionOffset + d) % CardinalDirections.Length];
                if (!indexAt.TryGetValue(positions[target] + direction, out var neighbour)) continue;

                var wanted = result[neighbour];
                if (wanted == result[target]) continue;
                var start = UnityEngine.Random.Range(0, result.Count);
                for (var probe = 0; probe < result.Count; probe++)
                {
                    var candidate = (start + probe) % result.Count;
                    if (candidate != target && result[candidate] == wanted) return candidate;
                }
            }
        }

        if (roll < 0.84f)
        {
            for (var probe = 0; probe < 6; probe++)
            {
                var offset = new Vector2Int(
                    UnityEngine.Random.Range(-4, 5),
                    UnityEngine.Random.Range(-4, 5));
                if (offset == Vector2Int.zero) continue;
                if (indexAt.TryGetValue(positions[target] + offset, out var nearby) &&
                    result[nearby] != result[target])
                    return nearby;
            }
        }

        return UnityEngine.Random.Range(0, result.Count);
    }

    private static int MatchCount(
        IReadOnlyList<ColorState> result,
        Func<int, ColorState> cellColor,
        int a,
        int b)
    {
        var count = result[a] == cellColor(a) ? 1 : 0;
        if (b != a && result[b] == cellColor(b)) count++;
        return count;
    }

    private static float OrganicPlacementScore(
        IReadOnlyList<ColorState> result,
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyDictionary<Vector2Int, int> indexAt,
        int index,
        float clustering,
        int organicSeed,
        int[] visitMarks,
        int[] clusterQueue,
        ref int visitStamp)
    {
        var score = NeighbourScore(result, positions, indexAt, index);

        score += OrganicFieldScore(positions[index], result[index], organicSeed) * 1.15f;

        var clusterLimit = OrganicClusterLimit(
            positions[index], result[index], clustering, organicSeed);
        var scannedSize = ConnectedSizeCapped(
            result, positions, indexAt, index,
            Mathf.Min(MaxOrganicClusterScan, clusterLimit + 6),
            visitMarks, clusterQueue, ref visitStamp);
        var overflow = Mathf.Max(0, scannedSize - clusterLimit);
        score -= overflow * overflow * 0.38f;

        return score;
    }

    private static float NeighbourScore(
        IReadOnlyList<ColorState> result,
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyDictionary<Vector2Int, int> indexAt,
        int index)
    {
        var score = 0f;
        for (var d = 0; d < CardinalDirections.Length; d++)
            if (indexAt.TryGetValue(positions[index] + CardinalDirections[d], out var neighbour) &&
                result[index] == result[neighbour])
                score += 1f;

        for (var d = 0; d < DiagonalDirections.Length; d++)
            if (indexAt.TryGetValue(positions[index] + DiagonalDirections[d], out var neighbour) &&
                result[index] == result[neighbour])
                score += 0.32f;

        return score;
    }

    private static float OrganicFieldScore(Vector2Int position, ColorState color, int seed)
    {
        var hash = OrganicHash((int)color, 0x4f1bbcdc, seed);
        var offsetX = (hash & 0x7ff) * 0.137f;
        var offsetY = ((hash >> 11) & 0x7ff) * 0.173f;
        var x = position.x * 0.19f + offsetX;
        var y = position.y * 0.19f + offsetY;
        var broad = Mathf.PerlinNoise(x, y);
        var detail = Mathf.PerlinNoise(x * 2.17f + 29.3f, y * 2.17f + 47.1f);
        return broad * 0.72f + detail * 0.28f;
    }

    private static int OrganicClusterLimit(
        Vector2Int position,
        ColorState color,
        float clustering,
        int seed)
    {
        var baseLimit = Mathf.RoundToInt(Mathf.Lerp(5f, 15f, Mathf.SmoothStep(0f, 1f, clustering)));
        var variation = OrganicHash(position.x, position.y + (int)color * 31, seed) % 5 - 2;
        return Mathf.Clamp(baseLimit + variation, 4, MaxOrganicClusterScan - 6);
    }

    private static int ConnectedSizeCapped(
        IReadOnlyList<ColorState> result,
        IReadOnlyList<Vector2Int> positions,
        IReadOnlyDictionary<Vector2Int, int> indexAt,
        int start,
        int cap,
        int[] visitMarks,
        int[] queue,
        ref int visitStamp)
    {
        if (cap <= 0 || queue.Length == 0) return 0;

        if (visitStamp == int.MaxValue)
        {
            Array.Clear(visitMarks, 0, visitMarks.Length);
            visitStamp = 0;
        }

        visitStamp++;
        var stamp = visitStamp;
        var color = result[start];
        var head = 0;
        var tail = 1;
        queue[0] = start;
        visitMarks[start] = stamp;

        while (head < tail && tail < cap)
        {
            var current = queue[head++];
            for (var d = 0; d < CardinalDirections.Length && tail < cap; d++)
            {
                if (!indexAt.TryGetValue(positions[current] + CardinalDirections[d], out var neighbour) ||
                    visitMarks[neighbour] == stamp || result[neighbour] != color)
                    continue;

                visitMarks[neighbour] = stamp;
                queue[tail++] = neighbour;
            }
        }

        return tail;
    }

    private static int OrganicHash(int a, int b, int seed)
    {
        unchecked
        {
            var hash = (uint)seed;
            hash ^= (uint)a * 0x9E3779B9u;
            hash = (hash << 13) | (hash >> 19);
            hash ^= (uint)b * 0x85EBCA6Bu;
            hash ^= hash >> 16;
            return (int)(hash & 0x7fffffffu);
        }
    }

    public static ColorState[] TryDistribute(
        int cellCount,
        IReadOnlyList<ColorState> rawPalette,
        Func<int, ColorState, bool> accepts,
        bool randomize)
    {
        if (cellCount <= 0 || rawPalette == null || accepts == null) return null;

        var palette = new List<ColorState>();
        var uniqueColors = new HashSet<ColorState>();
        foreach (var color in rawPalette)
            if (color != ColorState.None && uniqueColors.Add(color)) palette.Add(color);
        if (palette.Count == 0) return null;

        var targetCounts = new Dictionary<ColorState, int>();
        foreach (var color in palette)
        {
            var count = 0;
            for (var i = 0; i < cellCount; i++)
                if (accepts(i, color)) count++;
            targetCounts[color] = count;
        }

        var totalTargetCount = 0;
        foreach (var count in targetCounts.Values) totalTargetCount += count;
        if (totalTargetCount != cellCount) return null;

        var order = CreateIndexList(cellCount);
        if (randomize) Shuffle(order);

        var result = new ColorState[cellCount];
        var working = new Dictionary<ColorState, int>(targetCounts);
        return Assign(order, 0, palette, accepts, working, result, randomize) ? result : null;
    }

    private static bool Assign(
        List<int> order,
        int index,
        List<ColorState> palette,
        Func<int, ColorState, bool> accepts,
        Dictionary<ColorState, int> remaining,
        ColorState[] result,
        bool randomize)
    {
        if (index >= order.Count)
        {
            foreach (var count in remaining.Values)
                if (count != 0) return false;
            return true;
        }

        var cell = order[index];
        var candidates = new List<ColorState>();
        foreach (var color in palette)
            if (remaining[color] > 0 && !accepts(cell, color)) candidates.Add(color);
        if (randomize) Shuffle(candidates);

        foreach (var color in candidates)
        {
            remaining[color]--;
            result[cell] = color;

            if (Assign(order, index + 1, palette, accepts, remaining, result, randomize))
                return true;

            remaining[color]++;
        }

        return false;
    }

    private static List<int> CreateIndexList(int count)
    {
        var indices = new List<int>(count);
        for (var i = 0; i < count; i++) indices.Add(i);
        return indices;
    }

    private static int[] CreateIndexArray(int count)
    {
        var indices = new int[count];
        for (var i = 0; i < count; i++) indices[i] = i;
        return indices;
    }

    private static void Shuffle<T>(IList<T> values)
    {
        for (var i = values.Count - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            var value = values[i];
            values[i] = values[swapIndex];
            values[swapIndex] = value;
        }
    }
}
