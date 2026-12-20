using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class BoardOutlineMeshBuilder
{
    public static void RebuildClosedRibbon(
        Mesh mesh,
        IReadOnlyList<Vector3> centerPath,
        float width,
        Vector3 offset)
    {
        mesh.Clear();
        if (centerPath == null || centerPath.Count < 3 || width <= 0f) return;

        var count = centerPath.Count;
        var vertices = new Vector3[count * 2];
        var uvs = new Vector2[count * 2];
        var triangles = new int[count * 6];
        var distances = BuildDistances(centerPath, out var totalLength);
        var halfWidth = width * 0.5f;

        for (var i = 0; i < count; i++)
        {
            var previous = centerPath[(i - 1 + count) % count];
            var current = centerPath[i];
            var next = centerPath[(i + 1) % count];
            var tangent = next - previous;
            if (tangent.sqrMagnitude <= Mathf.Epsilon)
                tangent = next - current;
            tangent.Normalize();

            var outward = new Vector3(tangent.y, -tangent.x, 0f).normalized;
            var vertex = i * 2;
            vertices[vertex] = current + outward * halfWidth + offset;
            vertices[vertex + 1] = current - outward * halfWidth + offset;
            var u = totalLength > Mathf.Epsilon ? distances[i] / totalLength : 0f;
            uvs[vertex] = new Vector2(u, 0f);
            uvs[vertex + 1] = new Vector2(u, 1f);

            var nextVertex = ((i + 1) % count) * 2;
            var triangle = i * 6;
            triangles[triangle] = vertex;
            triangles[triangle + 1] = nextVertex;
            triangles[triangle + 2] = vertex + 1;
            triangles[triangle + 3] = nextVertex;
            triangles[triangle + 4] = nextVertex + 1;
            triangles[triangle + 5] = vertex + 1;
        }

        mesh.indexFormat = vertices.Length > ushort.MaxValue
            ? IndexFormat.UInt32
            : IndexFormat.UInt16;
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    private static float[] BuildDistances(
        IReadOnlyList<Vector3> path,
        out float totalLength)
    {
        var distances = new float[path.Count];
        totalLength = 0f;
        for (var i = 1; i < path.Count; i++)
        {
            totalLength += Vector3.Distance(path[i - 1], path[i]);
            distances[i] = totalLength;
        }
        totalLength += Vector3.Distance(path[path.Count - 1], path[0]);
        return distances;
    }
}
