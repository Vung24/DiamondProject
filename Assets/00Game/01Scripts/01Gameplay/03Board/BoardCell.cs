using System.Collections.Generic;
using UnityEngine;
public class BoardCell : CellBase
{
    private int boardX;
    private int boardY;
    private List<ColorState> acceptedColorStates = new List<ColorState>();

    public int BoardX => boardX;
    public int BoardY => boardY;
    public IReadOnlyList<ColorState> AcceptedColorStates => acceptedColorStates;

    public void Setup(int x, int y, IEnumerable<ColorState> colorStates)
    {
        boardX = x;
        boardY = y;
        acceptedColorStates = colorStates != null
            ? new List<ColorState>(colorStates)
            : new List<ColorState>();
    }

    public bool AcceptsColorState(ColorState colorState)
    {
        if (colorState == ColorState.None) return true;
        if (acceptedColorStates.Count == 0) return true;
        return acceptedColorStates.Contains(colorState);
    }

    public override bool Accepts(Item item)
    {
        return item != null && IsEmpty && AcceptsColorState(item.ColorState);
    }
}
