using System;
using System.Collections.Generic;
using UnityEngine;

public partial class Item
{
    [SerializeField] private int selectedSortingOrder = 100;
    [SerializeField] private ItemSelectionGlow selectionGlow;

    private readonly Dictionary<SpriteRenderer, int> baseSortingOrders =
        new Dictionary<SpriteRenderer, int>();
    private bool hasBoardFlySorting;
    private bool isHinted;

    public void SetSelected(bool selected)
    {
        if (IsSelected == selected) return;
        IsSelected = selected;
        ApplyRendererSorting();
        RefreshSprite();
        selectionGlow?.SetSelected(selected);
        RaiseVisualStateChanged();
    }

    public void SetHinted(bool hinted)
    {
        if (isHinted == hinted) return;
        isHinted = hinted;
        selectionGlow?.SetHinted(hinted);
    }

    private void ClearSelectionForTrayMove()
    {
        if (!IsSelected) return;
        IsSelected = false;
        ApplyRendererSorting();
        selectionGlow?.SetSelected(false);
    }

    public void ToggleLift(bool lift, Action onComplete = null)
    {
        if (lift)
            flyAnim?.StopLandSettle();
        if (liftItem != null)
            liftItem.ToggleLift(lift, onComplete);
        else
            onComplete?.Invoke();
    }

    private void SetBoardFlySorting(bool flying)
    {
        hasBoardFlySorting = flying;
        ApplyRendererSorting();
    }

    private void ApplyRendererSorting()
    {
        foreach (var renderer in cachedRenderers)
        {
            if (renderer == null) continue;

            if (IsSelected || hasBoardFlySorting)
            {
                if (!baseSortingOrders.ContainsKey(renderer))
                    baseSortingOrders[renderer] = renderer.sortingOrder;

                renderer.sortingOrder = hasBoardFlySorting
                    ? selectedSortingOrder + 1
                    : selectedSortingOrder;
            }
            else if (baseSortingOrders.TryGetValue(renderer, out var order))
            {
                renderer.sortingOrder = order;
                baseSortingOrders.Remove(renderer);
            }
        }
    }

}
