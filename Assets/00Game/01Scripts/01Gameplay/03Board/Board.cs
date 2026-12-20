using System.Collections.Generic;
using UnityEngine;






public partial class Board : MonoBehaviour
{
    [SerializeField] private List<BoardCell> boardCells = new List<BoardCell>();
    [SerializeField] private Tray tray;
    [Tooltip("Khoảng trễ giữa lúc các gem cũ đẩy ra và lúc gem mới rơi vào (giây).")]
    [SerializeField] private float trayInsertLead = 0.12f;
    [Tooltip("Trễ giữa các viên khi fill (giây). Nhỏ -> các viên bay chồng nhau như sóng, mượt hơn.")]
    [SerializeField] private float fillStagger = 0.05f;
    [Tooltip("How long after the final tray item departs before compaction begins (seconds).")]
    [SerializeField, Min(0f)] private float trayCompactDepartureLead = 0.035f;
    [Tooltip("Delay between items in the tray compaction wave (seconds).")]
    [SerializeField, Min(0f)] private float trayCompactStagger = 0.025f;
    [Tooltip("Tổng thời gian sóng WIN quét hết tranh từ trên-trái xuống dưới-phải (giây). Nhỏ -> lướt nhanh hơn.")]
    [SerializeField] private float winWaveDuration = 0.6f;
    [Tooltip("Hệ số thời gian bay của gem khi dùng Wand (<1 = bay nhanh hơn bình thường).")]
    [SerializeField, Range(0.05f, 2f)] private float wandFlyDurationScale = 0.15f;

    private readonly Dictionary<Vector2Int, BoardCell> cellLookup = new Dictionary<Vector2Int, BoardCell>();

    public IReadOnlyList<BoardCell> BoardCells => boardCells;
    public IReadOnlyList<TrayCell> TrayCells =>
        tray != null ? tray.Cells : System.Array.Empty<TrayCell>();

    private void Awake()
    {
        CacheBoard();
        BindReferences();
    }

    public void SetBoardCells(IEnumerable<BoardCell> cells)
    {
        boardCells = new List<BoardCell>();
        if (cells != null)
            foreach (var cell in cells)
                if (cell != null) boardCells.Add(cell);
        notifiedCompletedColors.Clear();
        isColorCompletionInitialized = false;
        RebuildCache();
        OnBoardRebuilt?.Invoke();
    }

    public void RebuildCache()
    {
        CacheBoard();
        BindReferences();
    }

    private void CacheBoard()
    {
        cellLookup.Clear();
        boardCells.RemoveAll(IsNullBoardCell);
        foreach (var cell in boardCells)
            cellLookup[new Vector2Int(cell.BoardX, cell.BoardY)] = cell;
    }

    private static bool IsNullBoardCell(BoardCell cell)
    {
        return cell == null;
    }

    private void BindReferences()
    {
        foreach (var cell in boardCells)
        {
            if (cell == null) continue;
            cell.BindBoard(this);
            cell.OccupyingItem?.BindBoard(this);
        }
        tray?.BindBoard(this);
    }

    private IEnumerable<BoardCell> GetBoardNeighbors(BoardCell source)
        => BoardBFS.GetBoardNeighborCells(source, cellLookup);


    public bool TryGetCell(Vector2Int coordinate, out BoardCell cell)
    {
        if (cellLookup.Count == 0) CacheBoard();
        return cellLookup.TryGetValue(coordinate, out cell);
    }

    public bool TryGetCellAtWorldPosition(Vector2 worldPosition, out BoardCell cell, float maxDistance = 0.6f)
    {
        cell = null;
        var nearestDistanceSquared = maxDistance * maxDistance;
        foreach (var candidateCell in boardCells)
        {
            if (candidateCell == null) continue;
            var distanceSquared = ((Vector2)candidateCell.transform.position - worldPosition).sqrMagnitude;
            if (distanceSquared <= nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                cell = candidateCell;
            }
        }
        return cell != null;
    }


    public bool TryGetCellCoordinateAtWorldPosition(Vector2 worldPosition, out Vector2Int coordinate, float maxDistance = 9999f)
    {
        coordinate = default;
        if (!TryGetCellAtWorldPosition(worldPosition, out var cell, maxDistance) || cell == null) return false;
        coordinate = new Vector2Int(cell.BoardX, cell.BoardY);
        return true;
    }


    public Vector2 GetCellWorldSpacing()
    {
        if (cellLookup.Count == 0) CacheBoard();
        var horizontalSpacing = 0f;
        var verticalSpacing = 0f;
        foreach (var cellEntry in cellLookup)
        {
            if (horizontalSpacing <= 0f && cellLookup.TryGetValue(cellEntry.Key + Vector2Int.right, out var rightNeighbor))
                horizontalSpacing = Mathf.Abs(rightNeighbor.transform.position.x - cellEntry.Value.transform.position.x);
            if (verticalSpacing <= 0f && cellLookup.TryGetValue(cellEntry.Key + Vector2Int.up, out var upperNeighbor))
                verticalSpacing = Mathf.Abs(upperNeighbor.transform.position.y - cellEntry.Value.transform.position.y);
            if (horizontalSpacing > 0f && verticalSpacing > 0f) break;
        }
        if (horizontalSpacing <= 0f) horizontalSpacing = verticalSpacing > 0f ? verticalSpacing : 1f;
        if (verticalSpacing <= 0f) verticalSpacing = horizontalSpacing;
        return new Vector2(horizontalSpacing, verticalSpacing);
    }


    public List<BoardCell> GetRegionCells(Vector2Int center, int width, int height)
        => GetRegionCells(center, width, height, out _);



    public List<BoardCell> GetRegionCells(Vector2Int center, int width, int height, out RectInt regionRect)
    {
        var regionCells = new List<BoardCell>();
        regionRect = default;
        if (width <= 0 || height <= 0 || boardCells.Count == 0) return regionCells;
        if (cellLookup.Count == 0) CacheBoard();

        GetBoardBounds(out var minX, out var minY, out var maxX, out var maxY);
        var clampedWidth = Mathf.Min(width, maxX - minX + 1);
        var clampedHeight = Mathf.Min(height, maxY - minY + 1);
        var originX = Mathf.Clamp(center.x - clampedWidth / 2, minX, maxX - clampedWidth + 1);
        var originY = Mathf.Clamp(center.y - clampedHeight / 2, minY, maxY - clampedHeight + 1);
        regionRect = new RectInt(originX, originY, clampedWidth, clampedHeight);

        for (var y = regionRect.yMin; y < regionRect.yMax; y++)
        for (var x = regionRect.xMin; x < regionRect.xMax; x++)
            if (cellLookup.TryGetValue(new Vector2Int(x, y), out var cell))
                regionCells.Add(cell);
        return regionCells;
    }

    public Vector2Int GetBoardCenterCoordinate()
    {
        GetBoardBounds(out var minX, out var minY, out var maxX, out var maxY);
        return new Vector2Int((minX + maxX) / 2, (minY + maxY) / 2);
    }

    private void GetBoardBounds(out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = minY = int.MaxValue;
        maxX = maxY = int.MinValue;
        foreach (var cell in boardCells)
        {
            if (cell == null) continue;
            minX = Mathf.Min(minX, cell.BoardX); minY = Mathf.Min(minY, cell.BoardY);
            maxX = Mathf.Max(maxX, cell.BoardX); maxY = Mathf.Max(maxY, cell.BoardY);
        }
    }



    public int CountCorrectCells()
    {
        var count = 0;
        foreach (var cell in boardCells)
        {
            if (cell == null) continue;
            var item = cell.OccupyingItem;
            if (item != null && cell.AcceptsColorState(item.ColorState)) count++;
        }
        return count;
    }

    public int TrayItemCount
    {
        get
        {
            if (tray == null) return 0;
            var occupiedCellCount = 0;
            foreach (var trayCell in tray.Cells)
                if (trayCell != null && trayCell.OccupyingItem != null) occupiedCellCount++;
            return occupiedCellCount;
        }
    }



    public bool TryGetSelectableGroupCenter(ColorState color, out Vector3 centerWorldPosition)
    {
        var positionSum = Vector3.zero;
        var itemCount = 0;
        foreach (var cell in boardCells)
        {
            var item = cell?.OccupyingItem;
            if (item != null && !item.IsLockedInBoard && item.ColorState == color)
            { positionSum += item.transform.position; itemCount++; }
        }
        centerWorldPosition = itemCount > 0 ? positionSum / itemCount : default;
        return itemCount > 0;
    }


    public bool TryGetEmptyTargetRegionCenter(ColorState color, out Vector3 centerWorldPosition)
    {
        var positionSum = Vector3.zero;
        var cellCount = 0;
        foreach (var cell in boardCells)
            if (cell != null && cell.IsEmpty && cell.AcceptsColorState(color))
            { positionSum += cell.transform.position; cellCount++; }
        centerWorldPosition = cellCount > 0 ? positionSum / cellCount : default;
        return cellCount > 0;
    }


    private static ColorState GetPrimaryTargetColor(BoardCell cell)
        => cell != null && cell.AcceptedColorStates.Count > 0 ? cell.AcceptedColorStates[0] : ColorState.None;

    private static bool ContainsCorrectItem(BoardCell cell)
        => cell?.OccupyingItem != null && cell.AcceptsColorState(cell.OccupyingItem.ColorState);


    private float GetFlightStaggerDelay(Item item) => fillStagger;
}
