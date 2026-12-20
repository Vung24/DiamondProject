using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

[DisallowMultipleComponent]
[RequireComponent(typeof(Tilemap))]
public sealed class BoardOutlineRenderer : MonoBehaviour
{
    private static readonly int ShadowOnlyId = Shader.PropertyToID("_ShadowOnly");
    private static readonly int OuterShadowColorId = Shader.PropertyToID("_OuterShadowColor");
    private static readonly int OuterRimColorId = Shader.PropertyToID("_OuterRimColor");
    private static readonly int HighlightColorId = Shader.PropertyToID("_HighlightColor");
    private static readonly int InnerBevelColorId = Shader.PropertyToID("_InnerBevelColor");
    private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");

    [Header("References")]
    [SerializeField] private Tilemap boardTilemap;
    [SerializeField] private TilemapRenderer boardTilemapRenderer;
    [SerializeField] private Material outlineMaterial;

    [Header("Shape (in cells)")]
    [Min(0f)] [SerializeField] private float outlineWidthInCells = 0.18f;
    [Min(0f)] [SerializeField] private float outlineOffsetInCells = 0.09f;
    [Min(0f)] [SerializeField] private float cornerRadiusInCells = 0.34f;
    [Range(1, 16)] [SerializeField] private int roundCornerVertices = 8;

    [Header("Bevel Colors (outside to inside)")]
    [SerializeField] private Color outerShadowColor = new Color(0.42f, 0.45f, 0.61f, 1f);
    [SerializeField] private Color outerRimColor = new Color(0.72f, 0.80f, 0.89f, 1f);
    [SerializeField] private Color highlightColor = Color.white;
    [SerializeField] private Color innerBevelColor = new Color(0.58f, 0.69f, 0.77f, 1f);

    [Header("Drop Shadow")]
    [Min(0f)] [SerializeField] private float shadowWidthInCells = 0.26f;
    [SerializeField] private Vector2 shadowOffsetInCells = new Vector2(-0.025f, -0.035f);
    [SerializeField] private Color shadowColor = new Color(0.35f, 0.31f, 0.54f, 0.28f);

    [Header("Sorting (relative to BoardTilemap)")]
    [SerializeField] private int shadowSortingOffset = -1;
    [SerializeField] private int outlineSortingOffset = 4;

    private List<OutlineLoopView> loopViews;
    private MaterialPropertyBlock mainProperties;
    private MaterialPropertyBlock shadowProperties;
    private Material runtimeMaterial;
    private float opacity = 1f;

    private sealed class OutlineLoopView
    {
        public GameObject Root;
        public Mesh MainMesh;
        public Mesh ShadowMesh;
        public MeshRenderer MainRenderer;
        public MeshRenderer ShadowRenderer;
    }

    private void Awake()
    {
        EnsureRuntimeState();
        ResolveReferences();
    }

    private void OnValidate()
    {
        outlineWidthInCells = Mathf.Max(0f, outlineWidthInCells);
        outlineOffsetInCells = Mathf.Max(0f, outlineOffsetInCells);
        cornerRadiusInCells = Mathf.Max(0f, cornerRadiusInCells);
        shadowWidthInCells = Mathf.Max(outlineWidthInCells, shadowWidthInCells);
        roundCornerVertices = Mathf.Clamp(roundCornerVertices, 1, 16);
        ResolveReferences();
    }

    private void OnDestroy()
    {
        if (loopViews != null)
        {
            for (var i = 0; i < loopViews.Count; i++)
            {
                DestroyMesh(loopViews[i].MainMesh);
                DestroyMesh(loopViews[i].ShadowMesh);
            }
        }
        if (runtimeMaterial != null) Destroy(runtimeMaterial);
    }

    public void Rebuild(IEnumerable<Vector2Int> occupiedCells)
    {
        EnsureRuntimeState();
        ResolveReferences();
        Clear();
        if (boardTilemap == null || occupiedCells == null) return;

        var material = ResolveMaterial();
        if (material == null)
        {
            Debug.LogWarning("BoardOutlineRenderer: missing gradient material/shader.", this);
            return;
        }

        var loops = BoardOutlinePathBuilder.Build(
            occupiedCells, outlineOffsetInCells, cornerRadiusInCells, roundCornerVertices);
        var cellSize = ResolveCellSize();
        var shadowOffset = ResolveShadowOffset();
        ConfigurePropertyBlocks();

        for (var i = 0; i < loops.Count; i++)
        {
            var points = ToLocalPoints(loops[i]);
            if (points.Count < 3) continue;
            var view = GetOrCreateLoopView(i);
            view.Root.SetActive(true);
            ConfigureRenderer(view.ShadowRenderer, material, shadowSortingOffset, shadowProperties);
            ConfigureRenderer(view.MainRenderer, material, outlineSortingOffset, mainProperties);
            BoardOutlineMeshBuilder.RebuildClosedRibbon(
                view.ShadowMesh, points, shadowWidthInCells * cellSize, shadowOffset);
            BoardOutlineMeshBuilder.RebuildClosedRibbon(
                view.MainMesh, points, outlineWidthInCells * cellSize, Vector3.zero);
        }
    }

    public void Clear()
    {
        if (loopViews == null) return;
        for (var i = 0; i < loopViews.Count; i++)
            if (loopViews[i].Root != null) loopViews[i].Root.SetActive(false);
    }

    public void SetOpacity(float value)
    {
        opacity = Mathf.Clamp01(value);
        EnsureRuntimeState();
        ConfigurePropertyBlocks();
        if (loopViews == null) return;
        for (var i = 0; i < loopViews.Count; i++)
        {
            var view = loopViews[i];
            if (view?.MainRenderer != null)
                view.MainRenderer.SetPropertyBlock(mainProperties);
            if (view?.ShadowRenderer != null)
                view.ShadowRenderer.SetPropertyBlock(shadowProperties);
        }
    }

    private void EnsureRuntimeState()
    {
        loopViews ??= new List<OutlineLoopView>();
        mainProperties ??= new MaterialPropertyBlock();
        shadowProperties ??= new MaterialPropertyBlock();
    }

    private void ResolveReferences()
    {
        if (boardTilemap == null) boardTilemap = GetComponent<Tilemap>();
        if (boardTilemapRenderer == null && boardTilemap != null)
            boardTilemapRenderer = boardTilemap.GetComponent<TilemapRenderer>();
    }

    private Material ResolveMaterial()
    {
        if (outlineMaterial != null) return outlineMaterial;
        if (runtimeMaterial != null) return runtimeMaterial;
        var shader = Shader.Find("DiamondPuzzle/Board Outline Gradient");
        if (shader == null) return null;
        runtimeMaterial = new Material(shader) { name = "Board Outline Gradient (Runtime)" };
        return runtimeMaterial;
    }

    private float ResolveCellSize()
    {
        if (boardTilemap == null || boardTilemap.layoutGrid == null) return 1f;
        var size = boardTilemap.layoutGrid.cellSize;
        return Mathf.Max(0.0001f, Mathf.Min(Mathf.Abs(size.x), Mathf.Abs(size.y)));
    }

    private Vector3 ResolveShadowOffset()
    {
        if (boardTilemap == null || boardTilemap.layoutGrid == null)
            return new Vector3(shadowOffsetInCells.x, shadowOffsetInCells.y, 0f);
        var size = boardTilemap.layoutGrid.cellSize;
        return new Vector3(
            shadowOffsetInCells.x * Mathf.Abs(size.x),
            shadowOffsetInCells.y * Mathf.Abs(size.y), 0f);
    }

    private List<Vector3> ToLocalPoints(List<Vector2> cellPoints)
    {
        var points = new List<Vector3>(cellPoints.Count);
        for (var i = 0; i < cellPoints.Count; i++)
        {
            var point = cellPoints[i];
            points.Add(boardTilemap.CellToLocalInterpolated(
                new Vector3(point.x, point.y, 0f)));
        }
        return points;
    }

    private OutlineLoopView GetOrCreateLoopView(int index)
    {
        while (loopViews.Count <= index)
            loopViews.Add(CreateLoopView(loopViews.Count));
        return loopViews[index];
    }

    private OutlineLoopView CreateLoopView(int index)
    {
        var root = new GameObject($"BoardOutline_{index}");
        root.transform.SetParent(transform, false);
        var shadow = CreateMeshLayer(root.transform, "Shadow", out var shadowMesh);
        var main = CreateMeshLayer(root.transform, "Bevel", out var mainMesh);
        return new OutlineLoopView
        {
            Root = root, MainMesh = mainMesh, ShadowMesh = shadowMesh,
            MainRenderer = main, ShadowRenderer = shadow
        };
    }

    private static MeshRenderer CreateMeshLayer(Transform parent, string name, out Mesh mesh)
    {
        var layer = new GameObject(name);
        layer.transform.SetParent(parent, false);
        var filter = layer.AddComponent<MeshFilter>();
        var renderer = layer.AddComponent<MeshRenderer>();
        mesh = new Mesh { name = $"BoardOutline_{name}_Mesh" };
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return renderer;
    }

    private void ConfigureRenderer(MeshRenderer renderer, Material material,
        int sortingOffset, MaterialPropertyBlock properties)
    {
        renderer.sharedMaterial = material;
        renderer.SetPropertyBlock(properties);
        if (boardTilemapRenderer == null) return;
        renderer.sortingLayerID = boardTilemapRenderer.sortingLayerID;
        renderer.sortingOrder = boardTilemapRenderer.sortingOrder + sortingOffset;
    }

    private void ConfigurePropertyBlocks()
    {
        EnsureRuntimeState();
        mainProperties.Clear();
        mainProperties.SetFloat(ShadowOnlyId, 0f);
        mainProperties.SetColor(OuterShadowColorId, WithOpacity(outerShadowColor));
        mainProperties.SetColor(OuterRimColorId, WithOpacity(outerRimColor));
        mainProperties.SetColor(HighlightColorId, WithOpacity(highlightColor));
        mainProperties.SetColor(InnerBevelColorId, WithOpacity(innerBevelColor));
        shadowProperties.Clear();
        shadowProperties.SetFloat(ShadowOnlyId, 1f);
        shadowProperties.SetColor(ShadowColorId, WithOpacity(shadowColor));
    }

    private Color WithOpacity(Color color)
    {
        color.a *= opacity;
        return color;
    }

    private static void DestroyMesh(Mesh mesh)
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }
}
