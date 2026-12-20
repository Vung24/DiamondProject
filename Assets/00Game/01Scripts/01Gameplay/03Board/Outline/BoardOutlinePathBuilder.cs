using System.Collections.Generic;
using UnityEngine;

public static class BoardOutlinePathBuilder
{
    private readonly struct BoundaryEdge
    {
        public readonly Vector2Int Start;
        public readonly Vector2Int End;

        public BoundaryEdge(Vector2Int start, Vector2Int end)
        {
            Start = start;
            End = end;
        }
    }

    public static List<List<Vector2>> Build(
        IEnumerable<Vector2Int> occupiedCells,
        float outwardOffset,
        float cornerRadius,
        int cornerSegments)
    {
        var result = new List<List<Vector2>>();
        if (occupiedCells == null) return result;

        var occupied = new HashSet<Vector2Int>(occupiedCells);
        if (occupied.Count == 0) return result;

        var boundaryLoops = BuildBoundaryLoops(occupied);
        for (var i = 0; i < boundaryLoops.Count; i++)
        {
            var offsetLoop = BuildOutwardOffsetLoop(
                boundaryLoops[i],
                Mathf.Max(0f, outwardOffset));
            var roundedLoop = BuildRoundedLoop(
                offsetLoop,
                Mathf.Max(0f, cornerRadius),
                Mathf.Max(0, cornerSegments));

            if (roundedLoop.Count >= 3)
                result.Add(roundedLoop);
        }

        return result;
    }

    private static List<List<Vector2Int>> BuildBoundaryLoops(HashSet<Vector2Int> occupied)
    {
        var edges = BuildBoundaryEdges(occupied);
        var outgoing = IndexOutgoingEdges(edges);
        var loops = new List<List<Vector2Int>>();
        var used = new bool[edges.Count];

        for (var seed = 0; seed < edges.Count; seed++)
        {
            if (used[seed]) continue;

            var rawLoop = TraceLoop(seed, edges, outgoing, used);
            if (rawLoop.Count < 3) continue;

            var simplified = RemoveCollinearPoints(rawLoop);
            if (simplified.Count >= 3)
                loops.Add(simplified);
        }

        return loops;
    }

    private static List<BoundaryEdge> BuildBoundaryEdges(HashSet<Vector2Int> occupied)
    {
        var edges = new List<BoundaryEdge>();
        foreach (var cell in occupied)
        {
            var x = cell.x;
            var y = cell.y;

            if (!occupied.Contains(new Vector2Int(x, y - 1)))
                edges.Add(new BoundaryEdge(new Vector2Int(x, y), new Vector2Int(x + 1, y)));
            if (!occupied.Contains(new Vector2Int(x + 1, y)))
                edges.Add(new BoundaryEdge(new Vector2Int(x + 1, y), new Vector2Int(x + 1, y + 1)));
            if (!occupied.Contains(new Vector2Int(x, y + 1)))
                edges.Add(new BoundaryEdge(new Vector2Int(x + 1, y + 1), new Vector2Int(x, y + 1)));
            if (!occupied.Contains(new Vector2Int(x - 1, y)))
                edges.Add(new BoundaryEdge(new Vector2Int(x, y + 1), new Vector2Int(x, y)));
        }

        return edges;
    }

    private static Dictionary<Vector2Int, List<int>> IndexOutgoingEdges(List<BoundaryEdge> edges)
    {
        var outgoing = new Dictionary<Vector2Int, List<int>>();
        for (var i = 0; i < edges.Count; i++)
        {
            if (!outgoing.TryGetValue(edges[i].Start, out var candidates))
            {
                candidates = new List<int>(2);
                outgoing.Add(edges[i].Start, candidates);
            }

            candidates.Add(i);
        }

        return outgoing;
    }

    private static List<Vector2Int> TraceLoop(
        int seed,
        List<BoundaryEdge> edges,
        Dictionary<Vector2Int, List<int>> outgoing,
        bool[] used)
    {
        var loop = new List<Vector2Int>();
        var first = edges[seed].Start;
        var current = seed;
        loop.Add(first);

        while (current >= 0 && !used[current])
        {
            var edge = edges[current];
            used[current] = true;

            if (edge.End == first) return loop;
            loop.Add(edge.End);
            current = FindNextEdge(edge, edges, outgoing, used);
        }

        loop.Clear();
        return loop;
    }

    private static int FindNextEdge(
        BoundaryEdge incoming,
        List<BoundaryEdge> edges,
        Dictionary<Vector2Int, List<int>> outgoing,
        bool[] used)
    {
        if (!outgoing.TryGetValue(incoming.End, out var candidates)) return -1;

        var incomingDirection = incoming.End - incoming.Start;
        var bestIndex = -1;
        var bestRank = int.MaxValue;

        for (var i = 0; i < candidates.Count; i++)
        {
            var candidateIndex = candidates[i];
            if (used[candidateIndex]) continue;

            var edge = edges[candidateIndex];
            var outgoingDirection = edge.End - edge.Start;
            var rank = TurnRank(incomingDirection, outgoingDirection);
            if (rank >= bestRank) continue;

            bestRank = rank;
            bestIndex = candidateIndex;
        }

        return bestIndex;
    }

    private static int TurnRank(Vector2Int incoming, Vector2Int outgoing)
    {
        var cross = incoming.x * outgoing.y - incoming.y * outgoing.x;
        var dot = incoming.x * outgoing.x + incoming.y * outgoing.y;
        if (cross > 0) return 0;
        if (dot > 0) return 1;
        if (cross < 0) return 2;
        return 3;
    }

    private static List<Vector2Int> RemoveCollinearPoints(List<Vector2Int> points)
    {
        if (points.Count <= 3) return points;

        var result = new List<Vector2Int>(points.Count);
        for (var i = 0; i < points.Count; i++)
        {
            var previous = points[(i - 1 + points.Count) % points.Count];
            var current = points[i];
            var next = points[(i + 1) % points.Count];
            var incoming = current - previous;
            var outgoing = next - current;
            var cross = incoming.x * outgoing.y - incoming.y * outgoing.x;
            var dot = incoming.x * outgoing.x + incoming.y * outgoing.y;

            if (cross == 0 && dot > 0) continue;
            result.Add(current);
        }

        return result;
    }

    private static List<Vector2> BuildOutwardOffsetLoop(List<Vector2Int> loop, float offset)
    {
        var result = new List<Vector2>(loop.Count);
        for (var i = 0; i < loop.Count; i++)
        {
            var previous = (Vector2)loop[(i - 1 + loop.Count) % loop.Count];
            var current = (Vector2)loop[i];
            var next = (Vector2)loop[(i + 1) % loop.Count];
            var incoming = (current - previous).normalized;
            var outgoing = (next - current).normalized;

            var incomingOutward = new Vector2(incoming.y, -incoming.x);
            var outgoingOutward = new Vector2(outgoing.y, -outgoing.x);
            result.Add(current + (incomingOutward + outgoingOutward) * offset);
        }

        return result;
    }

    private static List<Vector2> BuildRoundedLoop(
        List<Vector2> loop,
        float radius,
        int segments)
    {
        if (radius <= 0f || segments <= 0)
            return loop;

        var result = new List<Vector2>(loop.Count * (segments + 1));
        for (var i = 0; i < loop.Count; i++)
        {
            var previous = loop[(i - 1 + loop.Count) % loop.Count];
            var current = loop[i];
            var next = loop[(i + 1) % loop.Count];
            var incoming = current - previous;
            var outgoing = next - current;
            var incomingLength = incoming.magnitude;
            var outgoingLength = outgoing.magnitude;
            if (incomingLength <= Mathf.Epsilon || outgoingLength <= Mathf.Epsilon)
                continue;

            var trim = Mathf.Min(radius, incomingLength * 0.5f, outgoingLength * 0.5f);
            var start = current - incoming / incomingLength * trim;
            var end = current + outgoing / outgoingLength * trim;
            result.Add(start);

            for (var step = 1; step <= segments; step++)
            {
                var t = step / (float)segments;
                result.Add(QuadraticBezier(start, current, end, t));
            }
        }

        return result;
    }

    private static Vector2 QuadraticBezier(Vector2 start, Vector2 control, Vector2 end, float t)
    {
        var inverse = 1f - t;
        return inverse * inverse * start
             + 2f * inverse * t * control
             + t * t * end;
    }
}
