using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;


public class TrayBuilder : MonoBehaviour
{
    private const int SlotsPerRow = 12;

    [Serializable]
    public class Config
    {
        public Tray tray;
        public Transform trayCellUIContainer;
        public float traySlotHorizontalSpacing = 8f;
        public float traySlotVerticalSpacing = 12f;
        public GameObject addTrayVfxPrefab;
        public float trayPopDuration = 0.25f;
        public float trayPopStagger = 0.04f;
        public float trayVfxLife = 1.5f;
    }

    private readonly Config config = new Config();
    private readonly TrayRowAdder.Config trayRowAdderConfig = new TrayRowAdder.Config();

    private Board board;
    private Transform trayContainer;
    [SerializeField] private TrayRowAdder trayRowAdder;
    private int trayPerRow;
    private float traySlotSize;
    private readonly List<TrayCell> cellPool = new List<TrayCell>();
    private Transform pooledContainer;

    public event Action OnTrayChanged;

    public int ExtraTrayRowCount => Mathf.Max(0, TrayRowCount - 1);
    public bool CanAddTrayRow =>
        GamePrefs.Level >= TrayUnlockConfig.UnlockLevel
        && ExtraTrayRowCount < TrayUnlockConfig.MaxAddedRows
        && trayPerRow > 0
        && config.tray != null
        && config.tray.Cells.Count + trayPerRow <= cellPool.Count;
    public RectTransform TrayContainer => trayContainer as RectTransform;
    public float TraySlotSize => traySlotSize;
    public float TraySlotHorizontalSpacing => config.traySlotHorizontalSpacing;
    public float TraySlotVerticalSpacing => config.traySlotVerticalSpacing;
    public int TrayPerRow => trayPerRow;
    public int TrayRowCount =>
        trayPerRow > 0 && config.tray != null ? Mathf.CeilToInt((float)config.tray.Cells.Count / trayPerRow) : 0;

    public void Configure(Config source)
    {
        if (source == null) return;
        config.tray = source.tray;
        config.trayCellUIContainer = source.trayCellUIContainer;
        config.traySlotHorizontalSpacing = source.traySlotHorizontalSpacing;
        config.traySlotVerticalSpacing = source.traySlotVerticalSpacing;
        config.addTrayVfxPrefab = source.addTrayVfxPrefab;
        config.trayPopDuration = source.trayPopDuration;
        config.trayPopStagger = source.trayPopStagger;
        config.trayVfxLife = source.trayVfxLife;
        EnsureTrayRowAdder();
        SyncTrayRowAdderConfig();
    }

    public void Build(LevelData data, Board targetBoard)
    {
        board = targetBoard;
        if (config.tray == null) { Debug.LogWarning("TrayBuilder.Build: 'tray' chưa gán."); return; }
        if (data == null)
        {
            Debug.LogWarning("TrayBuilder.Build: level data is missing.");
            return;
        }

        var parent = config.trayCellUIContainer != null ? config.trayCellUIContainer : config.tray.transform;
        if (parent == null)
        {
            Debug.LogWarning("TrayBuilder.Build: không có container (trayCellUIContainer & tray.transform đều null).");
            return;
        }

        var parentRT = parent as RectTransform;
        EnsureFlyController(parent);
        PrepareCellPool(parent);

        trayContainer = parent;
        trayPerRow = SlotsPerRow;
        if (cellPool.Count < trayPerRow)
        {
            Debug.LogError(
                $"TrayBuilder: prebuilt pool has {cellPool.Count} TrayCells but this level needs {trayPerRow}.",
                parent);
            return;
        }

        var existingGrid = parent.GetComponent<GridLayoutGroup>();
        traySlotSize = existingGrid != null && existingGrid.cellSize.y > 1f
            ? existingGrid.cellSize.y
            : parentRT != null && parentRT.rect.height > 1f
                ? parentRT.rect.height
                : 100f;
        if (!ConfigureTrayGrid(parent, trayPerRow, traySlotSize))
            return;

        var cells = new List<TrayCell>(trayPerRow);
        for (var i = 0; i < trayPerRow; i++)
        {
            var cell = AcquireTraySlot(i, trayContainer, board);
            if (cell == null) return;
            cells.Add(cell);
        }

        config.tray.SetCells(cells);
        config.tray.BindBoard(board);
        OnTrayChanged?.Invoke();
    }

    public bool AddTrayRow(bool ignoreUnlock = false)
    {
        EnsureTrayRowAdder();
        SyncTrayRowAdderConfig();

        var currentCount = config.tray != null ? config.tray.Cells.Count : 0;
        var requiredCount = currentCount + trayPerRow;
        if (trayPerRow <= 0 || requiredCount > cellPool.Count)
        {
            Debug.LogError(
                $"TrayBuilder: prebuilt TrayCell pool has {cellPool.Count} slots but needs {requiredCount}.",
                pooledContainer);
            return false;
        }

        return trayRowAdder != null
               && trayRowAdder.AddRow(trayContainer, trayPerRow, board, ignoreUnlock, RaiseTrayChanged);
    }

    private void RaiseTrayChanged()
    {
        OnTrayChanged?.Invoke();
    }

    private TrayCell AcquireTraySlot(int index, Transform parent, Board targetBoard)
    {
        if (index < 0 || index >= cellPool.Count || cellPool[index] == null)
        {
            Debug.LogError($"TrayBuilder: missing prebuilt TrayCell at pool index {index}.", parent);
            return null;
        }

        var cell = cellPool[index];
        cell.transform.DOKill();
        cell.transform.SetParent(parent, false);
        cell.transform.SetSiblingIndex(index);
        cell.transform.localScale = Vector3.one;
        cell.ResetOccupancy();
        cell.name = $"TrayCell_{index}";
        cell.Setup(index);
        cell.BindBoard(targetBoard);
        cell.gameObject.SetActive(true);
        return cell;
    }

    private void PrepareCellPool(Transform parent)
    {
        if (pooledContainer != parent)
        {
            pooledContainer = parent;
            cellPool.Clear();

            for (var i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                var cell = child.GetComponent<TrayCell>();
                if (cell != null && child.GetComponent<TraySlotView>() != null)
                    cellPool.Add(cell);
                else
                    child.gameObject.SetActive(false);
            }
        }

        foreach (var cell in cellPool)
        {
            if (cell == null) continue;
            cell.transform.DOKill();
            cell.ResetOccupancy();
            cell.gameObject.SetActive(false);
        }

    }

    private bool ConfigureTrayGrid(Transform parent, int perRow, float cellSize)
    {
        var grid = parent.GetComponent<GridLayoutGroup>();
        if (grid == null)
        {
            Debug.LogError("TrayBuilder: trayCellUIContainer is missing its prebuilt GridLayoutGroup.", parent);
            return false;
        }

        grid.cellSize = new Vector2(cellSize, cellSize);
        grid.spacing = new Vector2(config.traySlotHorizontalSpacing, config.traySlotVerticalSpacing);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Mathf.Max(1, perRow);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.MiddleCenter;
        return true;
    }

    private void EnsureFlyController(Transform trayParent)
    {
        var nearestCanvas = trayParent.GetComponentInParent<Canvas>();
        var canvas = nearestCanvas != null ? nearestCanvas.rootCanvas : null;
        if (canvas == null) return;
        if (canvas.GetComponentInChildren<TrayFlyController>(true) == null)
            Debug.LogError("TrayBuilder: Canvas chưa có TrayFlyerRoot/TrayFlyController được dựng sẵn.", canvas);
    }

    private void EnsureTrayRowAdder()
    {
        if (trayRowAdder == null)
            trayRowAdder = GetComponent<TrayRowAdder>();

        if (trayRowAdder == null)
            Debug.LogError("TrayBuilder: prebuilt TrayRowAdder is missing.", this);
    }

    private void SyncTrayRowAdderConfig()
    {
        if (trayRowAdder == null) return;
        trayRowAdderConfig.tray = config.tray;
        trayRowAdderConfig.addTrayVfxPrefab = config.addTrayVfxPrefab;
        trayRowAdderConfig.trayPopDuration = config.trayPopDuration;
        trayRowAdderConfig.trayPopStagger = config.trayPopStagger;
        trayRowAdderConfig.trayVfxLife = config.trayVfxLife;
        trayRowAdderConfig.acquireCell = AcquireTraySlot;
        trayRowAdder.Configure(trayRowAdderConfig);
    }
}
