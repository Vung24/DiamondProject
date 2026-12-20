using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ItemVisualConfig", menuName = "Diamond/Item Visual Config")]
public class ItemVisualConfig : ScriptableObject
{
    [System.Serializable]
    public class StateSprites
    {
        public Sprite unmatched;
        public Sprite locked;

        public Sprite GetSprite(ItemVisualState state)
        {
            switch (state)
            {
                case ItemVisualState.Selected:  return unmatched;
                case ItemVisualState.InTray:    return locked;
                case ItemVisualState.Locked:    return locked;
                default:                        return unmatched;
            }
        }
    }

    [System.Serializable]
    public class ColorEntry
    {
        public ColorState colorState;
        public StateSprites sprites;
    }

    [SerializeField] private List<ColorEntry> entries = new List<ColorEntry>();

    private Dictionary<ColorState, StateSprites> lookup;

    private void OnEnable() => lookup = null;
    private void OnValidate() => lookup = null;

    public Sprite GetSprite(ColorState colorState, ItemVisualState state)
    {
        if (lookup == null)
            BuildLookup();

        return lookup.TryGetValue(colorState, out var sprites) ? sprites.GetSprite(state) : null;
    }

    private void BuildLookup()
    {
        lookup = new Dictionary<ColorState, StateSprites>();
        foreach (var entry in entries)
        {
            if (entry != null)
                lookup[entry.colorState] = entry.sprites;
        }
    }
}
