using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public class TrayRowAdder : MonoBehaviour
{
    [Serializable]
    public class Config
    {
        public Tray tray;
        public GameObject addTrayVfxPrefab;
        public float trayPopDuration = 0.25f;
        public float trayPopStagger = 0.04f;
        public float trayVfxLife = 1.5f;
        public Func<int, Transform, Board, TrayCell> acquireCell;
    }

    private readonly Config config = new Config();

    public bool CanAddTrayRow => GamePrefs.Level >= TrayUnlockConfig.UnlockLevel;

    public void Configure(Config source)
    {
        if (source == null) return;
        config.tray = source.tray;
        config.addTrayVfxPrefab = source.addTrayVfxPrefab;
        config.trayPopDuration = source.trayPopDuration;
        config.trayPopStagger = source.trayPopStagger;
        config.trayVfxLife = source.trayVfxLife;
        config.acquireCell = source.acquireCell;
    }

    public bool AddRow(Transform trayContainer, int trayPerRow, Board board, bool ignoreUnlock = false, Action onTrayChanged = null)
    {
        if (!ignoreUnlock && !CanAddTrayRow) return false;
        if (trayContainer == null || trayPerRow <= 0 || config.tray == null || config.acquireCell == null) return false;

        var cells = new List<TrayCell>(config.tray.Cells);
        var currentRowCount = Mathf.CeilToInt((float)cells.Count / trayPerRow);
        var addedRowCount = Mathf.Max(0, currentRowCount - 1);
        if (addedRowCount >= TrayUnlockConfig.MaxAddedRows) return false;

        var start = cells.Count;
        var added = new List<TrayCell>(trayPerRow);
        for (var i = 0; i < trayPerRow; i++)
        {
            var cell = AcquireTraySlot(start + i, trayContainer, board);
            if (cell == null) return false;
            cells.Add(cell);
            added.Add(cell);
        }

        config.tray.SetCells(cells);
        config.tray.BindBoard(board);
        PlayAddTrayFx(added, trayContainer);
        onTrayChanged?.Invoke();
        return true;
    }

    private TrayCell AcquireTraySlot(int index, Transform trayContainer, Board board)
    {
        return config.acquireCell(index, trayContainer, board);
    }

    private void PlayAddTrayFx(List<TrayCell> added, Transform trayContainer)
    {
        var delay = 0f;
        foreach (var cell in added)
        {
            if (!(cell.transform is RectTransform rt)) continue;
            rt.localScale = Vector3.zero;
            rt.DOScale(1f, config.trayPopDuration).SetEase(Ease.OutBack).SetDelay(delay);
            delay += config.trayPopStagger;
        }

        if (config.addTrayVfxPrefab == null || added.Count == 0) return;
        ItemVfxPool.PlayAtWorldPosition(
            config.addTrayVfxPrefab,
            trayContainer,
            added[added.Count / 2].transform.position,
            1f,
            config.trayVfxLife);
    }
}
