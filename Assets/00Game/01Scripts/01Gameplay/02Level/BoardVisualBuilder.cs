using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class BoardVisualBuilder : MonoBehaviour
{
    [SerializeField] private Tilemap boardTilemap;
    [SerializeField] private BoardOutlineRenderer boardOutlineRenderer;
    [SerializeField] private BoardColorMap boardColorMap;
    [SerializeField] private AllBoardTile allBoardTile;
    [SerializeField] private bool centerBoard = true;
    [SerializeField] private float fallbackCellSize = 1f;

    private readonly Dictionary<ColorState, BoardTile> tileByColor = new Dictionary<ColorState, BoardTile>();
    private readonly Dictionary<int, Color> dynamicById = new Dictionary<int, Color>();
    private RectInt region;
    private LevelData currentData;
    private int currentStepIndex;

    public Tilemap Tilemap => boardTilemap;
    public Vector2 CellStep
    {
        get
        {
            if (boardTilemap != null && boardTilemap.layoutGrid != null)
                return boardTilemap.layoutGrid.cellSize;
            return new Vector2(fallbackCellSize, fallbackCellSize);
        }
    }

    public void Configure(
        Tilemap tilemap,
        BoardOutlineRenderer outline,
        BoardColorMap colorMap,
        AllBoardTile tiles,
        bool shouldCenter,
        float cellSize)
    {
        boardTilemap = tilemap;
        boardOutlineRenderer = outline;
        boardColorMap = colorMap;
        allBoardTile = tiles;
        centerBoard = shouldCenter;
        fallbackCellSize = cellSize;
    }

    public void Build(LevelData data, int stepIndex, bool showOverview = false)
    {
        region = data.IsSplit
            ? new RectInt(0, 0, data.width, data.height)
            : data.StepRegion(stepIndex);
        currentData = data;
        currentStepIndex = stepIndex;
        BuildLookups(data);
        FitGridToTiles();
        CenterGrid();
        Paint(data, region);
        EnsureOutlineRenderer();

        if (data.IsSplit && !showOverview)
            ShowFocusedStepVisual();
        else
            ShowOverviewVisual();
    }

    public void ShowFocusedStepVisual()
    {
        if (currentData == null) return;
        Paint(currentData, region);
        PaintInactiveStepsBorder(currentData, currentStepIndex);
        boardOutlineRenderer?.Rebuild(
            CellsInRegion(currentData, currentData.StepRegion(currentStepIndex)));
    }

    public void ShowOverviewVisual()
    {
        if (currentData == null) return;
        Paint(currentData, region);
        boardOutlineRenderer?.Rebuild(CellsInRegion(currentData, region));
    }

    public void SetInactiveStepVisualAlpha(float alpha)
    {
        if (boardTilemap == null || currentData == null || !currentData.IsSplit) return;
        var value = Mathf.Clamp01(alpha);
        for (var step = 0; step < currentData.StepCount; step++)
        {
            if (step == currentStepIndex) continue;
            foreach (var point in CellsInRegion(currentData, currentData.StepRegion(step)))
            {
                var position = new Vector3Int(point.x, point.y, 0);
                var color = boardTilemap.GetColor(position);
                color.a = value;
                boardTilemap.SetColor(position, color);
            }
        }
    }

    public void SetOutlineAlpha(float alpha)
    {
        boardOutlineRenderer?.SetOpacity(alpha);
    }

    public bool TryGetBounds(LevelData data, RectInt focusRegion, out Bounds bounds, out Vector2 cellStep)
    {
        bounds = default;
        cellStep = WorldCellStep();
        if (data == null) return false;

        var found = false;
        foreach (var point in CellsInRegion(data, focusRegion))
        {
            var position = CellToWorld(point.x, point.y);
            if (!found)
            {
                bounds = new Bounds(position, Vector3.zero);
                found = true;
            }
            else
            {
                bounds.Encapsulate(position);
            }
        }

        if (!found) return false;
        bounds.Expand(new Vector3(cellStep.x, cellStep.y, 0f));
        return true;
    }

    public Vector3 CellToWorld(int x, int y)
    {
        if (boardTilemap != null)
            return boardTilemap.GetCellCenterWorld(new Vector3Int(x, y, 0));

        var step = CellStep;
        if (!centerBoard) return new Vector3(x * step.x, y * step.y, 0f);
        var cx = region.x + region.width * 0.5f;
        var cy = region.y + region.height * 0.5f;
        return new Vector3((x + 0.5f - cx) * step.x, (y + 0.5f - cy) * step.y, 0f);
    }

    public bool TryGetDynamicColor(ColorState state, out Color color) =>
        dynamicById.TryGetValue((int)state, out color);

    private void BuildLookups(LevelData data)
    {
        tileByColor.Clear();
        if (allBoardTile != null && allBoardTile.AllBoardTileList != null)
            foreach (var tile in allBoardTile.AllBoardTileList)
                if (tile != null && tile.AcceptedColorState != ColorState.None)
                    tileByColor[tile.AcceptedColorState] = tile;

        dynamicById.Clear();
        if (data.dynamicColors != null)
            foreach (var entry in data.dynamicColors)
                if (entry != null) dynamicById[entry.id] = entry.color;
    }

    private void FitGridToTiles()
    {
        if (boardTilemap == null || boardTilemap.layoutGrid == null ||
            allBoardTile == null || allBoardTile.AllBoardTileList == null) return;

        foreach (var tile in allBoardTile.AllBoardTileList)
        {
            if (tile == null || tile.sprite == null) continue;
            var sprite = tile.sprite;
            boardTilemap.layoutGrid.cellSize = new Vector3(
                sprite.rect.width / sprite.pixelsPerUnit,
                sprite.rect.height / sprite.pixelsPerUnit,
                1f);
            return;
        }
    }

    private void CenterGrid()
    {
        if (!centerBoard || boardTilemap == null || boardTilemap.layoutGrid == null) return;
        var cell = boardTilemap.layoutGrid.cellSize;
        var cx = region.x + region.width * 0.5f;
        var cy = region.y + region.height * 0.5f;
        boardTilemap.layoutGrid.transform.position = new Vector3(-cx * cell.x, -cy * cell.y, 0f);
    }

    private void Paint(LevelData data, RectInt paintRegion)
    {
        if (boardTilemap == null) return;
        boardTilemap.ClearAllTiles();

        foreach (var point in CellsInRegion(data, paintRegion))
        {
            var state = data.GetBoardColor(point.x, point.y);
            var position = new Vector3Int(point.x, point.y, 0);
            BoardTile tile = null;
            var tint = Color.white;

            if (ColorIds.IsDynamic(state) && dynamicById.TryGetValue((int)state, out var dynamicColor))
            {
                tileByColor.TryGetValue(ColorState.White, out tile);
                tint = dynamicColor;
                if (tile == null)
                    Debug.LogWarning("BoardVisualBuilder: missing White BoardTile for dynamic color.");
            }
            else if (!tileByColor.TryGetValue(state, out tile) &&
                     TryGetMappedBoardColor(state, out var mapped))
            {
                tileByColor.TryGetValue(ColorState.White, out tile);
                tint = mapped;
            }

            if (tile == null) continue;
            boardTilemap.SetTile(position, tile);
            boardTilemap.SetTileFlags(position, TileFlags.None);
            boardTilemap.SetColor(position, tint);
        }
    }

    private Vector2 WorldCellStep()
    {
        var origin = CellToWorld(0, 0);
        var right = CellToWorld(1, 0);
        var up = CellToWorld(0, 1);
        return new Vector2(
            Mathf.Max(0.0001f, Vector3.Distance(origin, right)),
            Mathf.Max(0.0001f, Vector3.Distance(origin, up)));
    }

    private static IEnumerable<Vector2Int> CellsInRegion(LevelData data, RectInt targetRegion)
    {
        var xMin = Mathf.Clamp(targetRegion.xMin, 0, data.width);
        var xMax = Mathf.Clamp(targetRegion.xMax, 0, data.width);
        var yMin = Mathf.Clamp(targetRegion.yMin, 0, data.height);
        var yMax = Mathf.Clamp(targetRegion.yMax, 0, data.height);

        for (var y = yMin; y < yMax; y++)
        for (var x = xMin; x < xMax; x++)
            if (data.GetBoard(x, y) != 0)
                yield return new Vector2Int(x, y);
    }

    private bool TryGetMappedBoardColor(ColorState state, out Color color)
    {
        color = Color.clear;
        if (boardColorMap == null || state == ColorState.None) return false;
        color = boardColorMap.GetColor(state);
        return color.a > 0f;
    }

    private void PaintInactiveStepsBorder(LevelData data, int stepIndex)
    {
        if (boardTilemap == null || !data.IsSplit) return;
        if (!tileByColor.TryGetValue(ColorState.Border, out var borderTile) || borderTile == null)
        {
            Debug.LogWarning("BoardVisualBuilder: missing Border BoardTile for inactive steps.", this);
            return;
        }

        for (var step = 0; step < data.StepCount; step++)
        {
            if (step == stepIndex) continue;
            foreach (var point in CellsInRegion(data, data.StepRegion(step)))
            {
                var position = new Vector3Int(point.x, point.y, 0);
                boardTilemap.SetTile(position, borderTile);
                boardTilemap.SetTileFlags(position, TileFlags.None);
                boardTilemap.SetColor(position, Color.white);
            }
        }
    }

    private void EnsureOutlineRenderer()
    {
        if (boardOutlineRenderer != null || boardTilemap == null) return;
        boardOutlineRenderer = boardTilemap.GetComponent<BoardOutlineRenderer>();
        if (boardOutlineRenderer == null)
            Debug.LogError("BoardVisualBuilder: BoardTilemap is missing its prebuilt BoardOutlineRenderer.", boardTilemap);
    }
}
