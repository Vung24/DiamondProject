public enum HintTapKind
{
    None = 0,
    EmptyCell = 1,
    CompletedItem = 2,
    ValidAction = 3,
    Other = 4
}

public struct HintTapInfo
{
    public HintTapInfo(HintTapKind kind, BoardCell cell, Item item)
    {
        Kind = kind;
        Cell = cell;
        Item = item;
    }

    public HintTapKind Kind { get; }
    public BoardCell Cell { get; }
    public Item Item { get; }
}
