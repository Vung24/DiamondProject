using System.Collections.Generic;
using System;
using UnityEngine;

[CreateAssetMenu(fileName = "BoardColorMap", menuName = "Diamond/Board Color Map")]
public class BoardColorMap : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public ColorState state;
        public Color color = Color.white;
    }

    [SerializeField] private List<Entry> entries = new List<Entry>();
    [SerializeField, Range(0f, 1f)] private float defaultTolerance = 0.15f;

    public float DefaultTolerance => defaultTolerance;
    public IReadOnlyList<Entry> Entries => entries;

    private void OnValidate()
    {
        SyncEntriesWithColorState();
    }

    private void SyncEntriesWithColorState()
    {
        if (entries == null) entries = new List<Entry>();

        var seen = new HashSet<ColorState>();
        for (var i = entries.Count - 1; i >= 0; i--)
        {
            var entry = entries[i];
            if (entry == null || entry.state == ColorState.None || seen.Contains(entry.state))
            {
                entries.RemoveAt(i);
                continue;
            }

            seen.Add(entry.state);
        }

        foreach (ColorState state in Enum.GetValues(typeof(ColorState)))
        {
            if (state == ColorState.None || seen.Contains(state)) continue;
            entries.Add(new Entry { state = state, color = Color.clear });
        }

        entries.Sort(CompareColorState);
    }

    private static int CompareColorState(Entry left, Entry right)
    {
        return ((int)left.state).CompareTo((int)right.state);
    }

    public Color GetColor(ColorState state)
    {
        foreach (var e in entries)
            if (e != null && e.state == state) return e.color;
        return Color.clear;
    }

    public ColorState MatchState(Color pixel, float tolerance)
    {
        if (pixel.a < 0.5f) return ColorState.None;

        var best = ColorState.None;
        var bestDist = float.MaxValue;
        foreach (var e in entries)
        {
            if (e == null || e.state == ColorState.None) continue;
            if (e.color.a < 0.5f) continue;
            var dist = ColorDistance(pixel, e.color);
            if (dist < bestDist) { bestDist = dist; best = e.state; }
        }

        return bestDist <= tolerance ? best : ColorState.None;
    }

    private static float ColorDistance(Color a, Color b)
    {
        var dr = a.r - b.r;
        var dg = a.g - b.g;
        var db = a.b - b.b;
        return Mathf.Sqrt(dr * dr + dg * dg + db * db);
    }
}
