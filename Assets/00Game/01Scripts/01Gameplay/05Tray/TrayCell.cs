public class TrayCell : CellBase
{
    private int slotIndex;
    public int SlotIndex => slotIndex;

    public void Setup(int index)
    {
        slotIndex = index;
    }
}
