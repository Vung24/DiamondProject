using System;
using UnityEngine;

public abstract class CellBase : MonoBehaviour
{
    [SerializeField] private Board board;

    public Board Board => board;
    public Item OccupyingItem { get; private set; }
    public bool IsEmpty => OccupyingItem == null;
    public event Action<Item> OccupyingItemChanged;

    public void BindBoard(Board targetBoard)
    {
        board = targetBoard;
    }

    public virtual bool Accepts(Item item)
    {
        return item != null && IsEmpty;
    }

    public void Place(Item item)
    {
        if (OccupyingItem == item) return;
        OccupyingItem = item;
        OccupyingItemChanged?.Invoke(OccupyingItem);
    }

    public void Clear(Item item)
    {
        if (OccupyingItem == item)
        {
            OccupyingItem = null;
            OccupyingItemChanged?.Invoke(null);
        }
    }

    public void ResetOccupancy()
    {
        if (OccupyingItem == null) return;
        OccupyingItem = null;
        OccupyingItemChanged?.Invoke(null);
    }
}
