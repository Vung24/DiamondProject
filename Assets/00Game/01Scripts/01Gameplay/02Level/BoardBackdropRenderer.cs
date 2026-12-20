using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// Vẽ gem của các step không hoạt động bằng một Tilemap runtime thay vì mỗi ô một GameObject.
/// Win wave mượn tạm một pool Item có trần để chạy hiệu ứng rồi trả lại ngay.
public sealed class BoardBackdropRenderer
{
    private const string TilemapObjectName = "BackdropItemTilemap";

    private struct BackdropCell
    {
        public Vector3Int Position;
        public ColorState OverviewKey;
        public Color OverviewTint;
        public bool IsDynamic;
        public bool ShowLocked;
        public float WaveCoordinate;
    }

    private struct ActiveActor
    {
        public Item Item;
        public int CellIndex;
        public float ReleaseTime;
    }

    /// So sánh theo toạ độ sóng (x - y) để bắn hiệu ứng theo đúng thứ tự đường chéo.
    private sealed class WaveOrderComparer : IComparer<int>
    {
        private readonly List<BackdropCell> source;

        public WaveOrderComparer(List<BackdropCell> cells) => source = cells;

        public int Compare(int left, int right) =>
            source[left].WaveCoordinate.CompareTo(source[right].WaveCoordinate);
    }

    private readonly List<BackdropCell> cells = new List<BackdropCell>(1024);
    private readonly Dictionary<int, Tile> tileCache = new Dictionary<int, Tile>();
    private readonly List<Item> actorPool = new List<Item>();
    private readonly Stack<Item> freeActors = new Stack<Item>();
    private readonly List<ActiveActor> activeActors = new List<ActiveActor>();
    private readonly WaveOrderComparer waveOrderComparer;

    private Tilemap tilemap;
    private TilemapRenderer tilemapRenderer;
    private ItemVisualConfig visualConfig;
    private Item itemPrefab;
    private Transform actorRoot;

    private int[] waveOrder = System.Array.Empty<int>();
    private int nextWaveIndex;
    private float waveMinCoordinate;
    private float waveSpan = 1f;
    private float waveDuration;
    private float actorLifeSeconds = 0.9f;
    private int maxConcurrentActors = 384;
    private bool waveRunning;
    private bool showingBorder;

    public int CellCount => cells.Count;
    public bool IsWaveFinished => nextWaveIndex >= waveOrder.Length && activeActors.Count == 0;

    public void Configure(
        Tilemap boardTilemap,
        ItemVisualConfig config,
        Item prefab,
        Transform poolRoot,
        int maxWaveActors,
        float waveActorLifeSeconds)
    {
        visualConfig = config;
        itemPrefab = prefab;
        actorRoot = poolRoot;
        maxConcurrentActors = Mathf.Max(0, maxWaveActors);
        actorLifeSeconds = Mathf.Max(0.05f, waveActorLifeSeconds);
        EnsureTilemap(boardTilemap);
    }

    public void Clear()
    {
        EndWave();
        cells.Clear();
        waveOrder = System.Array.Empty<int>();
        if (tilemap != null) tilemap.ClearAllTiles();
    }

    public void AddCell(
        Vector3Int position,
        ColorState overviewKey,
        Color overviewTint,
        bool isDynamic,
        bool showLocked)
    {
        cells.Add(new BackdropCell
        {
            Position = position,
            OverviewKey = overviewKey,
            OverviewTint = overviewTint,
            IsDynamic = isDynamic,
            ShowLocked = showLocked,
            WaveCoordinate = position.x - position.y,
        });
    }

    public void ShowBorder()
    {
        showingBorder = true;
        Repaint();
    }

    public void ShowOverview()
    {
        showingBorder = false;
        Repaint();
    }

    /// Ép mọi ô về màu đã giải (dùng cho tool chụp ảnh level).
    public void ShowSolved(LevelData data)
    {
        if (data == null) return;
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            var solved = data.GetBoardColor(cell.Position.x, cell.Position.y);
            var key = solved;
            var tint = Color.white;
            var dynamic = false;
            if (ColorIds.IsDynamic(solved) && data.TryGetDynamicColor((int)solved, out var dynamicColor))
            {
                key = ColorState.White;
                tint = dynamicColor;
                dynamic = true;
            }

            cell.OverviewKey = key;
            cell.OverviewTint = tint;
            cell.IsDynamic = dynamic;
            cell.ShowLocked = true;
            cells[i] = cell;
        }

        showingBorder = false;
        Repaint();
    }

    public void SetAlpha(float alpha)
    {
        if (tilemap == null) return;
        var color = tilemap.color;
        color.a = Mathf.Clamp01(alpha);
        tilemap.color = color;
    }

    public bool TryGetWaveCoordinateRange(out float minimum, out float maximum)
    {
        minimum = float.MaxValue;
        maximum = float.MinValue;
        for (var i = 0; i < cells.Count; i++)
        {
            var coordinate = cells[i].WaveCoordinate;
            if (coordinate < minimum) minimum = coordinate;
            if (coordinate > maximum) maximum = coordinate;
        }
        return cells.Count > 0;
    }

    public void BeginWave(float minimumCoordinate, float span, float duration)
    {
        EndWave();
        if (cells.Count == 0 || maxConcurrentActors <= 0) return;

        waveMinCoordinate = minimumCoordinate;
        waveSpan = Mathf.Max(0.0001f, span);
        waveDuration = Mathf.Max(0f, duration);

        if (waveOrder.Length != cells.Count)
            waveOrder = new int[cells.Count];
        for (var i = 0; i < cells.Count; i++) waveOrder[i] = i;
        System.Array.Sort(waveOrder, waveOrderComparer);

        nextWaveIndex = 0;
        waveRunning = true;
    }

    public void TickWave(float elapsed)
    {
        if (!waveRunning) return;

        while (nextWaveIndex < waveOrder.Length)
        {
            var cellIndex = waveOrder[nextWaveIndex];
            if (TriggerTimeOf(cellIndex) > elapsed) break;
            nextWaveIndex++;
            TrySpawnActor(cellIndex, elapsed);
        }

        for (var i = activeActors.Count - 1; i >= 0; i--)
        {
            if (activeActors[i].ReleaseTime > elapsed) continue;
            ReleaseActor(activeActors[i]);
            activeActors.RemoveAt(i);
        }
    }

    public void EndWave()
    {
        for (var i = 0; i < activeActors.Count; i++) ReleaseActor(activeActors[i]);
        activeActors.Clear();
        nextWaveIndex = waveOrder.Length;
        waveRunning = false;
    }

    private float TriggerTimeOf(int cellIndex) =>
        (cells[cellIndex].WaveCoordinate - waveMinCoordinate) / waveSpan * waveDuration;

    /// Hết trần actor thì bỏ qua ô đó — tile vẫn hiển thị, chỉ không có hiệu ứng nảy.
    private void TrySpawnActor(int cellIndex, float elapsed)
    {
        if (activeActors.Count >= maxConcurrentActors) return;
        if (tilemap == null || itemPrefab == null) return;

        var actor = AcquireActor();
        if (actor == null) return;

        var cell = cells[cellIndex];
        actor.transform.position = tilemap.GetCellCenterWorld(cell.Position);
        ApplyVisualToActor(actor, cell);
        actor.ConfigureAsBackdrop(showingBorder || cell.ShowLocked);
        SetCellAlpha(cell.Position, 0f);
        actor.PlayCompleteVfx();

        activeActors.Add(new ActiveActor
        {
            Item = actor,
            CellIndex = cellIndex,
            ReleaseTime = elapsed + actorLifeSeconds,
        });
    }

    private void ReleaseActor(ActiveActor actor)
    {
        SetCellAlpha(cells[actor.CellIndex].Position, 1f);
        if (actor.Item == null) return;
        actor.Item.PrepareForPool(actorRoot);
        freeActors.Push(actor.Item);
    }

    private Item AcquireActor()
    {
        while (freeActors.Count > 0)
        {
            var pooled = freeActors.Pop();
            if (pooled == null) continue;
            pooled.transform.SetParent(actorRoot, false);
            pooled.transform.localRotation = Quaternion.identity;
            pooled.transform.localScale = Vector3.one;
            pooled.gameObject.SetActive(true);
            return pooled;
        }

        if (actorPool.Count >= maxConcurrentActors) CompactActorPool();
        if (actorPool.Count >= maxConcurrentActors) return null;

        var spawned = Object.Instantiate(itemPrefab, actorRoot);
        var resolved = ResolveItem(spawned);
        if (resolved == null) return null;
        actorPool.Add(resolved);
        resolved.gameObject.SetActive(true);
        return resolved;
    }

    /// Actor có thể bị huỷ cùng scene cũ; dọn ô trống để trần pool không bị kẹt.
    private void CompactActorPool()
    {
        for (var i = actorPool.Count - 1; i >= 0; i--)
            if (actorPool[i] == null) actorPool.RemoveAt(i);
    }

    private static Item ResolveItem(Item reference)
    {
        if (reference == null) return null;
        foreach (var component in reference.GetComponents<Item>())
            if (component != null && component.GetType() != typeof(Item)) return component;
        return reference;
    }

    private void ApplyVisualToActor(Item actor, BackdropCell cell)
    {
        if (showingBorder)
        {
            actor.SetupColorState(ColorState.Border);
            return;
        }

        if (cell.IsDynamic && actor is ColorGem gem)
            gem.SetupDynamic((int)ColorState.White, cell.OverviewTint);
        else
            actor.SetupColorState(cell.OverviewKey);
    }

    private void Repaint()
    {
        if (tilemap == null) return;
        tilemap.ClearAllTiles();
        // tilemap.color sống xuyên level nên phải trả về đục, đúng như bản cũ reset alpha từng item.
        SetAlpha(1f);

        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            var key = showingBorder ? ColorState.Border : cell.OverviewKey;
            var locked = showingBorder || cell.ShowLocked;
            var tile = GetTile(key, locked);
            if (tile == null) continue;

            tilemap.SetTile(cell.Position, tile);
            tilemap.SetTileFlags(cell.Position, TileFlags.None);
            tilemap.SetColor(cell.Position, showingBorder ? Color.white : cell.OverviewTint);
        }
    }

    private void SetCellAlpha(Vector3Int position, float alpha)
    {
        if (tilemap == null || !tilemap.HasTile(position)) return;
        var color = tilemap.GetColor(position);
        color.a = alpha;
        tilemap.SetColor(position, color);
    }

    private Tile GetTile(ColorState key, bool locked)
    {
        if (visualConfig == null) return null;

        var cacheKey = ((int)key << 1) | (locked ? 1 : 0);
        if (tileCache.TryGetValue(cacheKey, out var cached)) return cached;

        var sprite = visualConfig.GetSprite(
            key,
            locked ? ItemVisualState.Locked : ItemVisualState.Unmatched);
        if (sprite == null)
        {
            tileCache[cacheKey] = null;
            return null;
        }

        var tile = ScriptableObject.CreateInstance<Tile>();
        tile.hideFlags = HideFlags.HideAndDontSave;
        tile.sprite = sprite;
        tile.colliderType = Tile.ColliderType.None;
        tileCache[cacheKey] = tile;
        return tile;
    }

    private void EnsureTilemap(Tilemap boardTilemap)
    {
        if (tilemap != null || boardTilemap == null || boardTilemap.layoutGrid == null) return;

        var host = new GameObject(TilemapObjectName);
        host.transform.SetParent(boardTilemap.layoutGrid.transform, false);
        tilemap = host.AddComponent<Tilemap>();
        tilemapRenderer = host.AddComponent<TilemapRenderer>();

        // Backdrop thay chỗ gem nên bám sorting của prefab gem; tilemap board chỉ là fallback.
        var gemRenderer = itemPrefab != null ? itemPrefab.GetComponent<SpriteRenderer>() : null;
        if (gemRenderer != null)
        {
            tilemapRenderer.sortingLayerID = gemRenderer.sortingLayerID;
            tilemapRenderer.sortingOrder = gemRenderer.sortingOrder;
        }
        else
        {
            var boardRenderer = boardTilemap.GetComponent<TilemapRenderer>();
            if (boardRenderer != null)
            {
                tilemapRenderer.sortingLayerID = boardRenderer.sortingLayerID;
                tilemapRenderer.sortingOrder = boardRenderer.sortingOrder + 1;
            }
        }
        tilemapRenderer.mode = TilemapRenderer.Mode.Chunk;
    }

    public BoardBackdropRenderer()
    {
        waveOrderComparer = new WaveOrderComparer(cells);
    }
}
