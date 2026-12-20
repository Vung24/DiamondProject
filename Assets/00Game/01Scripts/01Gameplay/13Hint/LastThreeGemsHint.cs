using System.Collections;
using System.Collections.Generic;
using UnityEngine;



public sealed partial class LastThreeGemsHint : MonoBehaviour
{
    public static LastThreeGemsHint Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => Current = null;

    [SerializeField] private Board board;
    [SerializeField] private GameObject glowPrefab;
    [SerializeField, Min(1)] private int incompleteGemThreshold = 3;
    [SerializeField, Min(0f)] private float hintDelaySeconds = 3f;
    [SerializeField] private Vector3 glowLocalOffset = new Vector3(0f, 0f, -0.1f);
    [SerializeField] private float glowScale = 0.35f;
    [Tooltip("Minimum on-screen size of the glow. Keeps hints visible when a large board is scaled down to fit.")]
    [SerializeField, Min(0f)] private float minGlowSizePixels = 14f;
    [SerializeField] private int glowSortingOrder = 10;

    private readonly Dictionary<BoardCell, GameObject> glows = new Dictionary<BoardCell, GameObject>();
    private readonly HashSet<Item> incompleteItems = new HashSet<Item>();
    private readonly HashSet<Item> hintedItems = new HashSet<Item>();
    private readonly HashSet<ColorState> incompleteColors = new HashSet<ColorState>();
    private readonly List<BoardCell> subscribedCells = new List<BoardCell>();
    private readonly List<TrayCell> subscribedTrayCells = new List<TrayCell>();
    private Coroutine hintDelayRoutine;
    private bool hintsVisible;

    private void Awake()
    {
        Current = this;
        if (board == null) board = GetComponent<Board>();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    private void OnEnable()
    {
        if (board == null) return;
        board.OnBoardRebuilt += HandleBoardRebuilt;
        board.OnBoardChanged += Refresh;
        GameEvents.OnLevelStarted += HandleLevelStarted;
        RebindCells();
    }

    private void OnDisable()
    {
        if (board != null)
        {
            board.OnBoardRebuilt -= HandleBoardRebuilt;
            board.OnBoardChanged -= Refresh;
        }
        GameEvents.OnLevelStarted -= HandleLevelStarted;

        UnsubscribeCells();
        ResetHintDelay();
        SetAllItemHintsActive(false);
        ClearGlows();
    }

    private void HandleBoardRebuilt()
    {
        ResetHintDelay();
        SetAllItemHintsActive(false);
        ClearGlows();
        RebindCells();
    }

    /// <summary>
    /// Starts a fresh last-three hint cycle for the newly built partition.
    /// Called after the board and tray have both finished rebinding so every
    /// partition gets its own hint cycle.
    /// </summary>
    public void RestartForPartition(Board partitionBoard)
    {
        if (partitionBoard == null || partitionBoard != board || !isActiveAndEnabled)
            return;

        ResetHintDelay();
        SetAllItemHintsActive(false);
        ClearGlows();
        RebindCells();
    }

    private void HandleLevelStarted(string _) => RebindCells();

    private void RebindCells()
    {
        UnsubscribeCells();
        if (board == null) return;

        foreach (var cell in board.BoardCells)
        {
            if (cell == null) continue;
            subscribedCells.Add(cell);
            cell.OccupyingItemChanged += HandleCellChanged;
        }

        foreach (var cell in board.TrayCells)
        {
            if (cell == null) continue;
            subscribedTrayCells.Add(cell);
            cell.OccupyingItemChanged += HandleCellChanged;
        }

        Refresh();
    }

    private void UnsubscribeCells()
    {
        foreach (var cell in subscribedCells)
            if (cell != null) cell.OccupyingItemChanged -= HandleCellChanged;
        subscribedCells.Clear();

        foreach (var cell in subscribedTrayCells)
            if (cell != null) cell.OccupyingItemChanged -= HandleCellChanged;
        subscribedTrayCells.Clear();
    }

    private void HandleCellChanged(Item _) => Refresh();

    private void Refresh()
    {
        if (board == null || glowPrefab == null)
        {
            ResetHintDelay();
            SetAllGlowsActive(false);
            SetAllItemHintsActive(false);
            return;
        }

        incompleteItems.Clear();
        incompleteColors.Clear();
        foreach (var cell in board.BoardCells)
        {
            var item = cell != null ? cell.OccupyingItem : null;
            if (item != null && !item.IsLockedInBoard)
                AddIncompleteItem(item);
        }

        AddTrayItems();

        var incompleteCount = incompleteItems.Count;
        var shouldShow = incompleteCount > 0
            && incompleteCount <= incompleteGemThreshold;

        if (!shouldShow)
        {
            ResetHintDelay();
            SetAllGlowsActive(false);
            SetAllItemHintsActive(false);
            return;
        }

        if (!hintsVisible)
        {
            SetAllGlowsActive(false);
            SetAllItemHintsActive(false);
            if (hintDelayRoutine == null)
                hintDelayRoutine = StartCoroutine(ShowHintsAfterDelay());
            return;
        }

        foreach (var cell in board.BoardCells)
        {
            if (cell == null) continue;
            SetGlowActive(cell, IsDestinationForIncompleteGem(cell));
        }

        SyncItemHints();
    }

    private IEnumerator ShowHintsAfterDelay()
    {
        if (hintDelaySeconds > 0f)
            yield return new WaitForSeconds(hintDelaySeconds);

        hintDelayRoutine = null;
        hintsVisible = true;
        Refresh();
    }

    private void ResetHintDelay()
    {
        if (hintDelayRoutine != null)
        {
            StopCoroutine(hintDelayRoutine);
            hintDelayRoutine = null;
        }

        hintsVisible = false;
    }

    private void SyncItemHints()
    {
        hintedItems.RemoveWhere(RemoveStaleHint);

        foreach (var item in incompleteItems)
        {
            if (item == null || !hintedItems.Add(item)) continue;
            item.SetHinted(true);
        }
    }

    private void SetAllItemHintsActive(bool active)
    {
        foreach (var item in hintedItems)
            if (item != null) item.SetHinted(active);

        if (!active)
            hintedItems.Clear();
    }

    private void AddTrayItems()
    {
        foreach (var cell in board.TrayCells)
            if (cell != null) AddIncompleteItem(cell.OccupyingItem);
    }

    private void AddIncompleteItem(Item item)
    {
        if (item == null || !incompleteItems.Add(item)) return;
        incompleteColors.Add(item.ColorState);
    }

    private bool IsDestinationForIncompleteGem(BoardCell cell)
    {
        if (cell == null || !cell.IsEmpty) return false;

        foreach (var color in incompleteColors)
            if (cell.AcceptsColorState(color)) return true;

        return false;
    }

    private void SetGlowActive(BoardCell cell, bool active)
    {
        var created = false;
        if (!glows.TryGetValue(cell, out var glow) || glow == null)
        {
            if (!active) return;
            glow = Instantiate(glowPrefab, cell.transform);
            glow.name = "LastThreeGemsGlow";
            PrepareGlowForWorld(glow);
            glows[cell] = glow;
            created = true;
        }

        glow.transform.SetParent(cell.transform, false);
        glow.transform.localPosition = glowLocalOffset;
        glow.transform.localRotation = Quaternion.identity;
        glow.transform.localScale = Vector3.one * GetVisibleGlowScale(cell.transform);

        var wasActive = glow.activeSelf;
        if (wasActive != active) glow.SetActive(active);

        if (active && (created || !wasActive))
            RestartGlowParticles(glow);
    }

    private float GetVisibleGlowScale(Transform parent)
    {
        var scale = Mathf.Max(0f, glowScale);
        if (minGlowSizePixels <= 0f || parent == null || Screen.height <= 0)
            return scale;

        var camera = Camera.main;
        if (camera == null || !camera.orthographic)
            return scale;

        var parentWorldScale = Mathf.Max(
            Mathf.Abs(parent.lossyScale.x),
            Mathf.Abs(parent.lossyScale.y));
        if (parentWorldScale <= 0.0001f)
            return scale;

        var worldUnitsPerPixel = camera.orthographicSize * 2f / Screen.height;
        var minimumLocalScale = minGlowSizePixels * worldUnitsPerPixel / parentWorldScale;
        return Mathf.Max(scale, minimumLocalScale);
    }

    private void PrepareGlowForWorld(GameObject glow)
    {
        if (glow == null) return;

        foreach (var behaviour in glow.GetComponentsInChildren<Behaviour>(true))
            if (behaviour.GetType().Name == "UIParticle") behaviour.enabled = false;

        foreach (var canvasRenderer in glow.GetComponentsInChildren<CanvasRenderer>(true))
            canvasRenderer.SetAlpha(0f);

        foreach (var particleRenderer in glow.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            particleRenderer.enabled = true;
            particleRenderer.sortingOrder = glowSortingOrder;
        }

        foreach (var particleSystem in glow.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = particleSystem.main;
            main.loop = true;
        }
    }

    private bool RemoveStaleHint(Item item)
    {
        if (item != null && incompleteItems.Contains(item)) return false;
        if (item != null) item.SetHinted(false);
        return true;
    }

    private static void RestartGlowParticles(GameObject glow)
    {
        foreach (var particleSystem in glow.GetComponentsInChildren<ParticleSystem>(true))
        {
            particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particleSystem.Play(true);
        }
    }

    private void SetAllGlowsActive(bool active)
    {
        foreach (var glow in glows.Values)
            if (glow != null) glow.SetActive(active);
    }

    private void ClearGlows()
    {
        foreach (var glow in glows.Values)
            if (glow != null) Destroy(glow);
        glows.Clear();
    }
}
