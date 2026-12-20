using System.Collections.Generic;
using UnityEngine;



public class Tray : MonoBehaviour
{
    public static Tray Current { get; private set; }

    [SerializeField] private Board board;
    [SerializeField] private List<TrayCell> trayCells = new List<TrayCell>();

    public IReadOnlyList<TrayCell> Cells => trayCells;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => Current = null;

    private void Awake()
    {
        Current = this;
        trayCells = new List<TrayCell>(GetComponentsInChildren<TrayCell>(true));
        trayCells.Sort(CompareSlotIndex);
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }
    public void SetCells(IEnumerable<TrayCell> cells)
    {
        trayCells = new List<TrayCell>();
        if (cells != null)
        {
            foreach (var cell in cells)
                if (cell != null) trayCells.Add(cell);
            trayCells.Sort(CompareSlotIndex);
        }
    }

    public void BindBoard(Board targetBoard)
    {
        board = targetBoard;
        foreach (var cell in trayCells)
        {
            if (cell == null) continue;
            cell.BindBoard(targetBoard);
            cell.OccupyingItem?.BindBoard(targetBoard);
        }
    }


    public int OccupiedCount()
    {
        var count = 0;
        foreach (var cell in trayCells)
            if (cell != null && cell.OccupyingItem != null) count++;
        return count;
    }

    public TrayCell GetFirstEmptyCell()
    {
        TrayCell firstEmptyCell = null;
        foreach (var cell in trayCells)
        {
            if (cell == null || !cell.IsEmpty) continue;
            if (firstEmptyCell == null || cell.SlotIndex < firstEmptyCell.SlotIndex)
                firstEmptyCell = cell;
        }
        return firstEmptyCell;
    }

    public IEnumerable<TrayCell> GetNeighborCells(TrayCell source)
    {
        if (source == null) yield break;
        foreach (var offset in new[] { -1, 1 })
        {
            TrayCell neighbor = null;
            int neighborIndex = source.SlotIndex + offset;
            foreach (var cell in trayCells)
            {
                if (cell == null || cell.SlotIndex != neighborIndex) continue;
                neighbor = cell;
                break;
            }
            if (neighbor != null) yield return neighbor;
        }
    }

    private static int CompareSlotIndex(TrayCell left, TrayCell right)
    {
        if (ReferenceEquals(left, right)) return 0;
        if (left == null) return 1;
        if (right == null) return -1;
        return left.SlotIndex.CompareTo(right.SlotIndex);
    }


    private static readonly Vector3[] cornerBuf = new Vector3[4];
    private Canvas canvas;
    private bool canvasResolved;


    private Camera ResolveUiCamera()
    {
        if (!canvasResolved)
        {
            foreach (var cell in trayCells)
                if (cell != null)
                {
                    var nearestCanvas = cell.GetComponentInParent<Canvas>();
                    canvas = nearestCanvas != null ? nearestCanvas.rootCanvas : null;
                    break;
                }
            canvasResolved = true;
        }
        if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
        return canvas.worldCamera;
    }



    public bool TryGetOccupiedItemNearScreenPoint(Vector2 screenPos, float paddingSlots, out Item item)
    {
        item = null;
        var uiCamera = ResolveUiCamera();
        var bestSqrDistance = float.MaxValue;
        var paddingScale = Mathf.Max(0f, paddingSlots);

        foreach (var cell in trayCells)
        {
            if (cell == null || cell.OccupyingItem == null) continue;
            var rt = cell.transform as RectTransform;
            if (rt == null) continue;

            rt.GetWorldCorners(cornerBuf);
            var p0 = (Vector2)RectTransformUtility.WorldToScreenPoint(uiCamera, cornerBuf[0]);
            var p2 = (Vector2)RectTransformUtility.WorldToScreenPoint(uiCamera, cornerBuf[2]);
            var min = Vector2.Min(p0, p2);
            var max = Vector2.Max(p0, p2);
            var padding = Mathf.Max(max.x - min.x, max.y - min.y) * paddingScale;

            if (screenPos.x < min.x - padding || screenPos.x > max.x + padding
                || screenPos.y < min.y - padding || screenPos.y > max.y + padding) continue;

            var sqrDistance = (screenPos - (min + max) * 0.5f).sqrMagnitude;
            if (sqrDistance >= bestSqrDistance) continue;
            bestSqrDistance = sqrDistance;
            item = cell.OccupyingItem;
        }

        return item != null;
    }



    public bool TryGetNearestEmptyScreenSlot(Vector2 screenPos, out float distancePixels, out float slotSizePixels)
    {
        distancePixels = float.MaxValue;
        slotSizePixels = 0f;
        var uiCamera = ResolveUiCamera();
        var found = false;
        foreach (var cell in trayCells)
        {
            if (cell == null || !cell.IsEmpty) continue;
            var rt = cell.transform as RectTransform;
            if (rt == null) continue;

            rt.GetWorldCorners(cornerBuf);
            var p0 = (Vector2)RectTransformUtility.WorldToScreenPoint(uiCamera, cornerBuf[0]);
            var p2 = (Vector2)RectTransformUtility.WorldToScreenPoint(uiCamera, cornerBuf[2]);
            var center = (p0 + p2) * 0.5f;
            var size = Mathf.Max(Mathf.Abs(p2.x - p0.x), Mathf.Abs(p2.y - p0.y));
            var dist = Vector2.Distance(screenPos, center);
            if (dist < distancePixels) { distancePixels = dist; slotSizePixels = size; found = true; }
        }
        return found;
    }
}
