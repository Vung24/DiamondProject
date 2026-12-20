using System.Collections.Generic;
using UnityEngine;

public partial class BoardContentBuilder : MonoBehaviour
{
    [SerializeField] private Board board;
    [SerializeField] private BoardVisualBuilder visualBuilder;
    [SerializeField] private Transform boardCellRoot;
    [SerializeField] private Transform itemRoot;
    [SerializeField] private BoardCell boardCellPrefab;
    [SerializeField] private Item itemPrefab;

    [Header("Backdrop")]
    [Tooltip("Số gem tối đa được mượn cùng lúc để chạy win wave trên vùng backdrop. Vượt trần thì ô đó chỉ đứng yên.")]
    [SerializeField, Min(0)] private int maxBackdropWaveActors = 384;
    [Tooltip("Thời gian giữ một gem backdrop khi chạy win wave (nảy + đuôi VFX), tính bằng giây.")]
    [SerializeField, Min(0.05f)] private float backdropWaveActorLife = 0.9f;

    private readonly List<BoardCell> cellPool = new List<BoardCell>();
    private readonly List<Item> itemPool = new List<Item>();
    private readonly BoardBackdropRenderer backdrop = new BoardBackdropRenderer();
    private LevelData backdropData;

    public BoardBackdropRenderer Backdrop => backdrop;

    public void Configure(
        Board targetBoard,
        BoardVisualBuilder visuals,
        Transform cellRoot,
        Transform itemsRoot,
        BoardCell cellPrefab,
        Item sourceItemPrefab)
    {
        board = targetBoard;
        visualBuilder = visuals;
        boardCellRoot = cellRoot;
        itemRoot = itemsRoot;
        boardCellPrefab = cellPrefab;
        itemPrefab = sourceItemPrefab;
    }

    public List<BoardCell> Build(LevelData data, int stepIndex)
    {
        var cellParent = boardCellRoot != null ? boardCellRoot : board.transform;
        var pooledItemRoot = itemRoot != null ? itemRoot : board.transform;
        ResetPools(cellParent, pooledItemRoot);
        backdropData = data;
        ConfigureBackdrop(pooledItemRoot);
        backdrop.Clear();

        var cells = new List<BoardCell>();
        var lookup = new Dictionary<Vector2Int, BoardCell>();
        var cellIndex = 0;

        foreach (var point in data.CellsInStep(stepIndex))
        {
            var color = data.GetBoardColor(point.x, point.y);
            var cell = AcquireCell(cellIndex++, cellParent);
            if (cell == null) continue;
            cell.name = $"Cell_{point.x}_{point.y}";
            cell.transform.position = visualBuilder.CellToWorld(point.x, point.y);
            cell.Setup(point.x, point.y, new[] { color });
            cell.BindBoard(board);
            cells.Add(cell);
            lookup[new Vector2Int(point.x, point.y)] = cell;
        }

        SpawnItems(data, stepIndex, lookup, pooledItemRoot);
        if (data.IsSplit)
            CollectBackdropCells(data, stepIndex);
        return cells;
    }

    public void ShowFocusedStepVisual()
    {
        backdrop.ShowBorder();
    }

    public void ShowOverviewVisual()
    {
        backdrop.ShowOverview();
    }

    public void SetInactiveStepVisualAlpha(float alpha)
    {
        backdrop.SetAlpha(alpha);
    }

    private void ConfigureBackdrop(Transform pooledItemRoot)
    {
        var config = itemPrefab as ColorGem;
        backdrop.Configure(
            visualBuilder != null ? visualBuilder.Tilemap : null,
            config != null ? config.VisualConfig : null,
            itemPrefab,
            pooledItemRoot,
            maxBackdropWaveActors,
            backdropWaveActorLife);
    }

    private void SpawnItems(
        LevelData data,
        int stepIndex,
        Dictionary<Vector2Int, BoardCell> lookup,
        Transform pooledItemRoot)
    {
        if (itemPrefab == null) return;
        var itemIndex = 0;

        foreach (var entry in data.ItemsInStep(stepIndex))
        {
            if (entry == null || entry.Color == ColorState.None) continue;
            if (!lookup.TryGetValue(new Vector2Int(entry.x, entry.y), out var cell) || cell == null) continue;

            var item = AcquireItem(itemIndex++, pooledItemRoot);
            if (item == null) continue;
            item.name = $"Item_{entry.x}_{entry.y}";
            item.BindBoard(board);

            if (ColorIds.IsDynamic(entry.Color) &&
                visualBuilder.TryGetDynamicColor(entry.Color, out var dynamicColor) &&
                item is ColorGem gem)
                gem.SetupDynamic(entry.color, dynamicColor);
            else
                item.SetupColorState(entry.Color);

            item.MoveToCell(
                cell,
                entry.locked || cell.AcceptsColorState(entry.Color),
                playLockFeedback: false);
        }
    }

    private void CollectBackdropCells(LevelData data, int stepIndex)
    {
        if (data.items == null) return;

        var activeRegion = data.StepRegion(stepIndex);
        foreach (var entry in data.items)
        {
            if (entry == null || entry.Color == ColorState.None) continue;
            if (activeRegion.Contains(new Vector2Int(entry.x, entry.y))) continue;

            var completedStep = IsInCompletedStep(data, stepIndex, entry.x, entry.y);
            var visualColor = completedStep
                ? data.GetBoardColor(entry.x, entry.y)
                : entry.Color;
            var showLockedVisual =
                completedStep || entry.locked || visualColor == data.GetBoardColor(entry.x, entry.y);

            var visualKey = visualColor;
            var tint = Color.white;
            var isDynamic = false;
            if (ColorIds.IsDynamic(visualColor) &&
                data.TryGetDynamicColor((int)visualColor, out var dynamicColor))
            {
                visualKey = ColorState.White;
                tint = dynamicColor;
                isDynamic = true;
            }

            backdrop.AddCell(
                new Vector3Int(entry.x, entry.y, 0),
                visualKey,
                tint,
                isDynamic,
                showLockedVisual);
        }
    }

    private static bool IsInCompletedStep(LevelData data, int currentStep, int x, int y)
    {
        var point = new Vector2Int(x, y);
        for (var step = 0; step < currentStep; step++)
            if (data.StepRegion(step).Contains(point))
                return true;
        return false;
    }

    private static Item ResolveItem(Item reference)
    {
        if (reference == null) return null;
        foreach (var component in reference.GetComponents<Item>())
            if (component != null && component.GetType() != typeof(Item)) return component;
        return reference;
    }

    private void ResetPools(Transform cellParent, Transform pooledItemRoot)
    {
        foreach (var item in itemPool)
            if (item != null) item.PrepareForPool(pooledItemRoot);

        foreach (var cell in cellPool)
        {
            if (cell == null) continue;
            cell.ResetOccupancy();
            cell.transform.SetParent(cellParent, false);
            cell.gameObject.SetActive(false);
        }
    }

    private BoardCell AcquireCell(int index, Transform parent)
    {
        while (cellPool.Count <= index)
            cellPool.Add(Instantiate(boardCellPrefab, parent));

        var cell = cellPool[index];
        if (cell == null) return null;
        cell.transform.SetParent(parent, false);
        cell.transform.localRotation = Quaternion.identity;
        cell.transform.localScale = Vector3.one;
        cell.ResetOccupancy();
        cell.gameObject.SetActive(true);
        return cell;
    }

    private Item AcquireItem(int index, Transform parent)
    {
        while (itemPool.Count <= index)
        {
            var spawned = Instantiate(itemPrefab, parent);
            itemPool.Add(ResolveItem(spawned));
        }

        var item = itemPool[index];
        if (item == null) return null;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = Vector3.zero;
        item.transform.localRotation = Quaternion.identity;
        item.transform.localScale = Vector3.one;
        item.gameObject.SetActive(true);
        return item;
    }
}
