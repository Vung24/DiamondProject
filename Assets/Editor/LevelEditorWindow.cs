// LevelEditorWindow.cs — Editor only. Menu: DiamondPuzzle → Level Editor
// Split across partial files:
//   .cs            core: state, OnGUI, toolbar, settings
//   .Palette.cs    palette discovery + paint palettes
//   .Grid.cs       grid drawing + click painting + sprite/tint helpers
//   .Actions.cs    New/Save/Load/Play/Import/Generate/Auto-Spawn/Fill
//   .Validation.cs count mismatch + pre-solved warnings
//   .Data.cs       LevelData conversion + color map persistence
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using DongA.GameDatas;

public partial class LevelEditorWindow : EditorWindow
{
    private enum Mode { PaintBoard, PaintItem, ReplaceColor, ToggleLock, Erase }
    private enum EraseTarget { All, GemOnly }
    private enum ImageSizeMode { MaxDimension, DetectGrid }
    private enum AutoSpawnMode { Clustered, PreserveShape }

    private struct EditorCell
    {
        public ColorState board;
        public bool hasItem;
        public ColorState itemColor;
        public bool locked;
    }

    private const float CellPx = 30f;
    private const string AllBoardTilePrefKey = "leveleditor.allBoardTilePath";
    private const string ColorMapPrefKey = "leveleditor.colorMapPath";
    private const string PlaytestFileName = "__playtest";
    private const string GameScenePath = "Assets/00Game/00Scene/Game.unity";
    private const string DefaultAlbumDatabasePath = "Assets/00Game/04SO/AlbumCollectionDataSO.asset";

    private int width = 6;
    private int height = 4;
    private int pendingWidth = 6;       // grid-size input, applied on Resize/New
    private int pendingHeight = 4;
    private EditorCell[,] cells;
    private float itemClustering = 0.75f;   // 0 = random spread, 1 = strongly grouped
    private int timeLimitSeconds = 240;
    private LevelDifficulty difficulty = LevelDifficulty.Normal;
    private bool splitEnabled = false;
    private bool autoStepCount = false;
    private int stepCount = 4;
    private List<RectInt> stepRegions = new List<RectInt>();
    private LevelStepPartitioner.TwoStepOrientation twoStepOrientation =
        LevelStepPartitioner.TwoStepOrientation.Columns;
    private int stepSplitX = -1;
    private int stepSplitY = -1;
    private bool preserveLoadedStepRegions;
    private string levelName = "level_01";
    private AlbumCollectionDataSO albumDatabase;
    private string collectionTopicId = "";
    private string collectionPictureId = "";
    private float tolerance = 0.2f;

    private BoardColorMap colorMap;
    private AllBoardTile allBoardTile;
    private ItemVisualConfig itemVisualConfig;          // source of real item sprites
    private List<BoardTile> boardTiles = new List<BoardTile>();
    private Dictionary<ColorState, BoardTile> boardTileByColor = new Dictionary<ColorState, BoardTile>();
    private List<DynamicColorEntry> dynamicColors = new List<DynamicColorEntry>();  // captured from import, level-scoped
    private float clusterThreshold = 0f;                // 0 => use tolerance
    private int targetSize = ImageLevelImporter.MaxSize; // import: max output grid dimension (shared by both pipelines)
    private ImageSizeMode imageSizeMode = ImageSizeMode.MaxDimension;
    private int detectedImageWidth;
    private int detectedImageHeight;
    private RectInt detectedImageBounds;
    private float coverageThreshold = 0.40f;            // OKLab: min opaque coverage for a non-empty cell
    private float alphaEpsilon = 0.05f;                 // OKLab: alpha below this is treated as transparent
    private int kmeansSeed = 12345;                     // OKLab: fixed seed => deterministic dynamic colors
    private bool lockToFixedPalette = true;             // OKLab: snap everything to palette, no dynamic colors
    private float minColorSeparation = 0.12f;           // OKLab: merge output colors closer than this
    private float snapTolerance = 0.10f;                // OKLab: dynamic centroid -> fixed color if within this
    private int maxPlayableColors = 6;                  // shared cap for every image generation pipeline
    private ImageLevelImporter.BackgroundMode backgroundMode = ImageLevelImporter.BackgroundMode.None;
    private ImageLevelImporter.BackgroundDetect backgroundDetect = ImageLevelImporter.BackgroundDetect.FloodFill;
    private float floodTolerance = 0.10f;               // OKLab: flood distance between neighbouring background pixels
    private bool edgeAware = true;                      // OKLab: keep anti-aliased edge pixels out of clustering/voting
    private float edgeThreshold = 0.08f;                // OKLab: neighbour ΔE that marks a pixel as edge
    private float lightnessWeight = 0.6f;               // OKLab: L weight when classifying pixels (1 = plain OKLab)
    private Mode mode = Mode.PaintBoard;
    private ColorState selectedBoardColor = ColorState.Yellow;
    private ColorState selectedItemColor = ColorState.Blue;
    private Texture2D sourceImage;
    private bool showSourceOverlay = true;
    private float previewOpacity = 0.35f;
    private Vector2 scroll;

    // Collapsible settings sections so the grid gets more room. Persisted across sessions.
    private bool showImageImport;
    private bool showOklab;
    private bool showSteps = true;
    private bool showPaletteAssets = true;
    private const string FoldStepsKey = "leveleditor.fold.steps";
    private const string FoldPaletteAssetsKey = "leveleditor.fold.paletteAssets";
    private const string FoldImageImportKey = "leveleditor.fold.imageImport";
    private const string FoldOklabKey = "leveleditor.fold.oklab";
    private const string ShowSourceOverlayKey = "leveleditor.preview.showSourceOverlay";
    private const string PreviewOpacityKey = "leveleditor.preview.opacity";

    // Grid zoom: scales the drawn cell size so large boards can be viewed smaller.
    private float gridZoom = 1f;
    private const float MinZoom = 0.15f;
    private const float MaxZoom = 2f;
    private const string ZoomKey = "leveleditor.gridZoom";
    private const string ItemClusteringKey = "leveleditor.itemClustering";
    private const string AutoSpawnModeKey = "leveleditor.autoSpawnMode";
    private const string EraseBrushSizeKey = "leveleditor.eraseBrushSize";
    private const string EraseTargetKey = "leveleditor.eraseTarget";
    private float CellSize => CellPx * gridZoom;
    private int eraseBrushSize = 1;
    private EraseTarget eraseTarget = EraseTarget.All;
    private AutoSpawnMode autoSpawnMode = AutoSpawnMode.Clustered;

    private static List<ColorState> EnumPaletteColors()
    {
        var colors = new List<ColorState>();
        foreach (ColorState color in System.Enum.GetValues(typeof(ColorState)))
        {
            if (color != ColorState.None)
                colors.Add(color);
        }
        return colors;
    }

    [MenuItem("DiamondPuzzle/Level Editor", priority = 0)]
    public static void Open() => GetWindow<LevelEditorWindow>("Level Editor");

    private void OnEnable()
    {
        if (cells == null) NewLevel();
        if (albumDatabase == null)
            albumDatabase = AssetDatabase.LoadAssetAtPath<AlbumCollectionDataSO>(DefaultAlbumDatabasePath);
        RestoreColorMap();
        RestoreAllBoardTile();
        DiscoverPalettes();
        showSteps = EditorPrefs.GetBool(FoldStepsKey, true);
        showPaletteAssets = EditorPrefs.GetBool(FoldPaletteAssetsKey, true);
        showImageImport = EditorPrefs.GetBool(FoldImageImportKey, false);
        showOklab = EditorPrefs.GetBool(FoldOklabKey, false);
        showSourceOverlay = EditorPrefs.GetBool(ShowSourceOverlayKey, true);
        previewOpacity = Mathf.Clamp01(EditorPrefs.GetFloat(PreviewOpacityKey, 0.35f));
        gridZoom = Mathf.Clamp(EditorPrefs.GetFloat(ZoomKey, 1f), MinZoom, MaxZoom);
        itemClustering = Mathf.Clamp01(EditorPrefs.GetFloat(ItemClusteringKey, 0.75f));
        autoSpawnMode = (AutoSpawnMode)Mathf.Clamp(EditorPrefs.GetInt(AutoSpawnModeKey, (int)AutoSpawnMode.Clustered), 0, 1);
        eraseBrushSize = Mathf.Clamp(EditorPrefs.GetInt(EraseBrushSizeKey, 1), 1, 5);
        eraseTarget = (EraseTarget)Mathf.Clamp(EditorPrefs.GetInt(EraseTargetKey, (int)EraseTarget.All), 0, 1);
    }

    private void OnDisable()
    {
        EditorPrefs.SetBool(FoldStepsKey, showSteps);
        EditorPrefs.SetBool(FoldPaletteAssetsKey, showPaletteAssets);
        EditorPrefs.SetBool(FoldImageImportKey, showImageImport);
        EditorPrefs.SetBool(FoldOklabKey, showOklab);
        EditorPrefs.SetBool(ShowSourceOverlayKey, showSourceOverlay);
        EditorPrefs.SetFloat(PreviewOpacityKey, previewOpacity);
        EditorPrefs.SetFloat(ZoomKey, gridZoom);
        EditorPrefs.SetFloat(ItemClusteringKey, itemClustering);
        EditorPrefs.SetInt(AutoSpawnModeKey, (int)autoSpawnMode);
        EditorPrefs.SetInt(EraseBrushSizeKey, eraseBrushSize);
        EditorPrefs.SetInt(EraseTargetKey, (int)eraseTarget);
    }

    private void OnGUI()
    {
        DrawToolbar();
        EditorGUILayout.Space();
        DrawSettings();
        EditorGUILayout.Space();
        DrawModeAndPalette();
        EditorGUILayout.Space();
        DrawGrid();
        EditorGUILayout.Space();
        DrawValidation();
    }

    private void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button("New", EditorStyles.toolbarButton)) NewLevel();
            if (GUILayout.Button("Save", EditorStyles.toolbarButton)) SaveLevel();
            if (GUILayout.Button("Load", EditorStyles.toolbarButton)) LoadLevel();
            if (GUILayout.Button("Play", EditorStyles.toolbarButton)) PlayLevel();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Generate Level", EditorStyles.toolbarButton)) GenerateLevel();
            if (GUILayout.Button("Generate (Window)", EditorStyles.toolbarButton)) GenerateLevelSlidingWindow();
            if (GUILayout.Button("GenerateLevelFinal", EditorStyles.toolbarButton)) GenerateLevelFinal();
            if (GUILayout.Button("Import Image", EditorStyles.toolbarButton)) ImportImage();
            if (GUILayout.Button("Auto-Spawn Items", EditorStyles.toolbarButton)) AutoSpawnItems();
            if (GUILayout.Button("FillRightColor", EditorStyles.toolbarButton)) FillRightColor();
        }
    }

    private void DrawSettings()
    {
        levelName = EditorGUILayout.TextField("Level Name", levelName);

        DrawCollectionLinkSettings();

        using (new EditorGUILayout.HorizontalScope())
        {
            pendingWidth = Mathf.Max(1, EditorGUILayout.IntField("Width", pendingWidth));
            pendingHeight = Mathf.Max(1, EditorGUILayout.IntField("Height", pendingHeight));
            if (GUILayout.Button("Resize", GUILayout.Width(70))) Resize(pendingWidth, pendingHeight);
        }

        EditorGUILayout.LabelField("Tray Slots / Row", "12 (fixed)");
        autoSpawnMode = (AutoSpawnMode)EditorGUILayout.EnumPopup(
            new GUIContent("Auto-Spawn Mode", "Clustered = tao cum mau de choi. PreserveShape = doi cho gem nhung uu tien giu hinh dang buc tranh."),
            autoSpawnMode);
        itemClustering = EditorGUILayout.Slider(
            new GUIContent("Item Clustering", "0 = rải ngẫu nhiên, 1 = cụm rõ và lớn hơn. Auto-Spawn tạo nhiều cụm nhỏ có biên tự nhiên, mỗi lần sinh ra một bố cục khác."),
            itemClustering, 0f, 1f);
        timeLimitSeconds = Mathf.Max(0, EditorGUILayout.IntField(
            new GUIContent("Time Limit (s)", "Thời gian giới hạn của màn, tính bằng giây (0 = không đổi mặc định)."),
            timeLimitSeconds));
        difficulty = (LevelDifficulty)EditorGUILayout.EnumPopup(
            new GUIContent("Difficulty", "Độ khó của màn: Normal / Hard / Super Hard."),
            difficulty);

        showSteps = EditorGUILayout.Foldout(showSteps, "Steps", true, EditorStyles.foldoutHeader);
        if (showSteps)
        {
            EditorGUI.indentLevel++;
            DrawStepSettings();
            EditorGUI.indentLevel--;
        }
        else
        {
            RecomputeStepRegions();
        }

        showPaletteAssets = EditorGUILayout.Foldout(
            showPaletteAssets, "Palette Assets", true, EditorStyles.foldoutHeader);
        if (showPaletteAssets)
        {
            EditorGUI.indentLevel++;
            using (new EditorGUILayout.HorizontalScope())
            {
                var newMap = (BoardColorMap)EditorGUILayout.ObjectField("Color Map", colorMap, typeof(BoardColorMap), false);
                if (newMap != colorMap) { colorMap = newMap; StoreColorMap(); }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                var newBoardTiles = (AllBoardTile)EditorGUILayout.ObjectField(
                    "Board Tiles", allBoardTile, typeof(AllBoardTile), false);
                if (newBoardTiles != allBoardTile)
                {
                    allBoardTile = newBoardTiles;
                    StoreAllBoardTile();
                    RebuildBoardTilePalette();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                itemVisualConfig = (ItemVisualConfig)EditorGUILayout.ObjectField("Item Visuals", itemVisualConfig, typeof(ItemVisualConfig), false);
                if (GUILayout.Button("Refresh Palette", GUILayout.Width(110))) DiscoverPalettes();
            }
            EditorGUI.indentLevel--;
        }

        showImageImport = EditorGUILayout.Foldout(showImageImport, "Image Import", true, EditorStyles.foldoutHeader);
        if (showImageImport)
        {
        EditorGUI.indentLevel++;
        imageSizeMode = (ImageSizeMode)EditorGUILayout.EnumPopup(
            new GUIContent("Size Mode", "Max Dimension keeps the old aspect-ratio resize. Detect Grid reads the repeated cell rows/columns from the image and imports at that exact Width × Height."),
            imageSizeMode);
        if (imageSizeMode == ImageSizeMode.MaxDimension)
            targetSize = Mathf.Max(1, EditorGUILayout.IntField(
                new GUIContent("Target Size", "Max output grid dimension. Larger images downscale to fit (aspect ratio preserved). Applies to both Image Import and Final (OKLab) Import."),
                targetSize));
        tolerance = EditorGUILayout.Slider("Image Tolerance", tolerance, 0f, 1f);
        clusterThreshold = EditorGUILayout.Slider(
            new GUIContent("Dynamic Cluster", "Grouping distance for unmatched colors. 0 = use Image Tolerance."),
            clusterThreshold, 0f, 1f);
        maxPlayableColors = Mathf.Max(0, EditorGUILayout.IntField(
            new GUIContent("Max Colors", "Maximum number of playable colors used by Generate Level, Generate (Window), GenerateLevelFinal and Import Image. 0 = unlimited."),
            maxPlayableColors));
        var nextSourceImage = (Texture2D)EditorGUILayout.ObjectField("Source Image", sourceImage, typeof(Texture2D), false);
        if (nextSourceImage != sourceImage)
        {
            sourceImage = nextSourceImage;
            detectedImageWidth = 0;
            detectedImageHeight = 0;
            detectedImageBounds = default;
        }
        using (new EditorGUI.DisabledScope(sourceImage == null))
        {
            showSourceOverlay = EditorGUILayout.Toggle(
                new GUIContent("Show Image Overlay", "Show the source image over the level grid for visual comparison."),
                showSourceOverlay);
            using (new EditorGUI.DisabledScope(!showSourceOverlay))
            {
                previewOpacity = EditorGUILayout.Slider(
                    new GUIContent("Preview Opacity", "Transparency of the source image overlay. This does not affect imported level data."),
                    previewOpacity, 0f, 1f);
            }
        }
        if (imageSizeMode == ImageSizeMode.DetectGrid)
        {
            using (new EditorGUI.DisabledScope(sourceImage == null))
            {
                if (GUILayout.Button("Detect Size & Resize Board"))
                    DetectImageSizeAndResize();
            }
            if (detectedImageWidth > 0 && detectedImageHeight > 0)
                EditorGUILayout.LabelField($"Detected Grid: {detectedImageWidth} × {detectedImageHeight}");
        }
        EditorGUI.indentLevel--;
        }

        showOklab = EditorGUILayout.Foldout(showOklab, "Final (OKLab) Import", true, EditorStyles.foldoutHeader);
        if (showOklab)
        {
        EditorGUI.indentLevel++;
        lockToFixedPalette = EditorGUILayout.Toggle(
            new GUIContent("Lock To Fixed Palette", "Disable dynamic colors; snap every pixel to the nearest defined ColorState."),
            lockToFixedPalette);
        edgeAware = EditorGUILayout.Toggle(
            new GUIContent("Edge-Aware Sampling", "Ignore anti-aliased/fringe pixels (strong color step to a neighbour) during clustering and cell voting. Off = old behavior."),
            edgeAware);
        if (edgeAware)
            edgeThreshold = EditorGUILayout.Slider(
                new GUIContent("Edge Threshold", "OKLab ΔE to a 4-neighbour above which a pixel counts as an edge. Lower = more pixels treated as edges."),
                edgeThreshold, 0f, 0.3f);
        lightnessWeight = EditorGUILayout.Slider(
            new GUIContent("Lightness Weight", "Weight of L (lightness) when snapping pixels to colors. <1 makes shaded variants of a hue land on the same color; near-neutral colors always use full L. 1 = old behavior."),
            lightnessWeight, 0f, 1f);
        coverageThreshold = EditorGUILayout.Slider(
            new GUIContent("Coverage Threshold", "Min opaque coverage for a cell to be non-empty (GenerateLevelFinal)."),
            coverageThreshold, 0f, 1f);
        alphaEpsilon = EditorGUILayout.Slider(
            new GUIContent("Alpha Epsilon", "Alpha below this is treated as transparent (GenerateLevelFinal)."),
            alphaEpsilon, 0f, 1f);
        minColorSeparation = EditorGUILayout.Slider(
            new GUIContent("Min Color Separation", "Merge any two output colors closer than this in OKLab (ΔE_min)."),
            minColorSeparation, 0f, 0.5f);
        snapTolerance = EditorGUILayout.Slider(
            new GUIContent("Snap Tolerance", "Dynamic centroid within this OKLab distance of a fixed color merges into it."),
            snapTolerance, 0f, 0.5f);
        backgroundMode = (ImageLevelImporter.BackgroundMode)EditorGUILayout.EnumPopup(
            new GUIContent("Background Mode", "How the dominant/background color is treated: None (empty), Locked (filled & locked), Playable."),
            backgroundMode);
        backgroundDetect = (ImageLevelImporter.BackgroundDetect)EditorGUILayout.EnumPopup(
            new GUIContent("Background Detect", "How background is found: FloodFill (region reached from the border — keeps enclosed same-color areas like a white face on white bg), or the color-based fallbacks Dominant (>50% of cells) / Border (image edge)."),
            backgroundDetect);
        if (backgroundDetect == ImageLevelImporter.BackgroundDetect.FloodFill)
            floodTolerance = EditorGUILayout.Slider(
                new GUIContent("Flood Tolerance", "OKLab ΔE to flood between neighbouring background pixels. Lower = the outline blocks the flood more easily; higher = bridges dithered backgrounds. If a character lacks a closed outline and matches the bg, separation is impossible — use a different bg or transparent alpha."),
                floodTolerance, 0f, 0.5f);
        kmeansSeed = EditorGUILayout.IntField(
            new GUIContent("K-means Seed", "Fixed seed for deterministic dynamic colors (GenerateLevelFinal)."),
            kmeansSeed);
        EditorGUI.indentLevel--;
        }
    }

    private void DrawCollectionLinkSettings()
    {
        albumDatabase = (AlbumCollectionDataSO)EditorGUILayout.ObjectField(
            new GUIContent("Album Database", "Collection database used to link this JSON level to an album picture."),
            albumDatabase, typeof(AlbumCollectionDataSO), false);

        if (albumDatabase == null || albumDatabase.Topics.Count == 0)
        {
            EditorGUILayout.Popup("Collection Topic", 0, new[] { "None" });
            collectionTopicId = LevelData.NoCollectionTopicId;
            collectionPictureId = "";
            EditorGUILayout.HelpBox("Assign AlbumCollectionDataSO to select a topic and picture.", MessageType.Info);
            return;
        }

        var topicIndex = 0;
        var topicNames = new string[albumDatabase.Topics.Count + 1];
        topicNames[0] = "None";
        for (var i = 0; i < albumDatabase.Topics.Count; i++)
        {
            topicNames[i + 1] = albumDatabase.Topics[i]?.Id ?? $"Topic {i + 1}";
            if (string.Equals(topicNames[i + 1], collectionTopicId, System.StringComparison.OrdinalIgnoreCase))
                topicIndex = i + 1;
        }

        topicIndex = EditorGUILayout.Popup("Collection Topic", topicIndex, topicNames);
        if (topicIndex == 0)
        {
            collectionTopicId = LevelData.NoCollectionTopicId;
            collectionPictureId = "";
            EditorGUILayout.LabelField("Collection Picture", "None");
            return;
        }

        var topic = albumDatabase.Topics[topicIndex - 1];
        collectionTopicId = topic?.Id ?? "";

        if (topic?.Pictures == null || topic.Pictures.Count == 0)
        {
            collectionPictureId = "";
            EditorGUILayout.HelpBox("The selected topic has no pictures.", MessageType.Warning);
            return;
        }

        var pictureIndex = 0;
        var pictureNames = new string[topic.Pictures.Count];
        for (var i = 0; i < topic.Pictures.Count; i++)
        {
            var picture = topic.Pictures[i];
            pictureNames[i] = picture != null ? $"{picture.Id} (Level {picture.LevelNumber})" : $"Picture {i + 1}";
            if (picture != null && string.Equals(picture.Id, collectionPictureId, System.StringComparison.OrdinalIgnoreCase))
                pictureIndex = i;
        }

        pictureIndex = EditorGUILayout.Popup("Collection Picture", pictureIndex, pictureNames);
        collectionPictureId = topic.Pictures[pictureIndex]?.Id ?? "";
    }

    // The common 2/4-step layouts expose their centre grid lines so designers can
    // resize regions without hand-editing level JSON.
    private void DrawStepSettings()
    {
        var previousSplitEnabled = splitEnabled;
        splitEnabled = EditorGUILayout.Toggle(
            new GUIContent("Split Into Steps", "Chia màn thành nhiều step vuông, chơi tuần tự; mỗi step phải giải được trong vùng của nó."),
            splitEnabled);
        if (splitEnabled != previousSplitEnabled)
        {
            preserveLoadedStepRegions = false;
            ResetStepDividers();
        }

        if (splitEnabled)
        {
            var previousAuto = autoStepCount;
            autoStepCount = EditorGUILayout.Toggle(
                new GUIContent("Auto Step Count", "Tự suy ra số step theo kích thước board."),
                autoStepCount);
            var previousStepCount = stepCount;
            using (new EditorGUI.DisabledScope(autoStepCount))
            {
                var shown = autoStepCount ? LevelStepPartitioner.AutoStepCount(width, height) : stepCount;
                var entered = Mathf.Max(1, EditorGUILayout.IntField("Step Count", shown));
                if (!autoStepCount) stepCount = entered;
            }
            if (autoStepCount != previousAuto || stepCount != previousStepCount)
            {
                preserveLoadedStepRegions = false;
                ResetStepDividers();
            }

            var n = EffectiveStepCount();
            if (n == 2)
            {
                if (width <= 1) twoStepOrientation = LevelStepPartitioner.TwoStepOrientation.Rows;
                if (height <= 1) twoStepOrientation = LevelStepPartitioner.TwoStepOrientation.Columns;
                var previousOrientation = twoStepOrientation;
                twoStepOrientation = (LevelStepPartitioner.TwoStepOrientation)EditorGUILayout.EnumPopup(
                    new GUIContent("2-Step Direction", "Columns = chia theo cột; Rows = chia theo hàng."),
                    twoStepOrientation);
                if (width <= 1) twoStepOrientation = LevelStepPartitioner.TwoStepOrientation.Rows;
                if (height <= 1) twoStepOrientation = LevelStepPartitioner.TwoStepOrientation.Columns;
                if (twoStepOrientation != previousOrientation)
                    preserveLoadedStepRegions = false;
            }

            using (new EditorGUI.DisabledScope(preserveLoadedStepRegions))
            {
                if (width > 1 && ((n == 2 && twoStepOrientation == LevelStepPartitioner.TwoStepOrientation.Columns) || n == 4))
                    stepSplitX = EditorGUILayout.IntSlider("Vertical Divider", CurrentSplitX(), 1, width - 1);
                if (height > 1 && ((n == 2 && twoStepOrientation == LevelStepPartitioner.TwoStepOrientation.Rows) || n == 4))
                    stepSplitY = EditorGUILayout.IntSlider("Horizontal Divider", CurrentSplitY(), 1, height - 1);
            }

            var hasEditableDivider = n == 2 || n == 4 && width > 1 && height > 1;
            if (hasEditableDivider && GUILayout.Button("Reset Dividers To Center"))
            {
                preserveLoadedStepRegions = false;
                ResetStepDividers();
            }
        }

        RecomputeStepRegions();
        if (splitEnabled)
        {
            EditorGUILayout.LabelField($"Regions: {stepRegions.Count} (play order #1 = top/left)");
            var n = EffectiveStepCount();
            if (!preserveLoadedStepRegions && (n == 2 || n == 4 && width > 1 && height > 1))
                EditorGUILayout.HelpBox("Drag the yellow divider directly on the grid to resize the steps.", MessageType.None);
        }
    }

    private void RecomputeStepRegions()
    {
        if (!splitEnabled) { stepRegions.Clear(); preserveLoadedStepRegions = false; return; }
        if (preserveLoadedStepRegions && stepRegions != null && stepRegions.Count == EffectiveStepCount()) return;
        stepRegions = LevelStepPartitioner.Partition(
            width, height, EffectiveStepCount(), twoStepOrientation, stepSplitX, stepSplitY);
    }

    private int EffectiveStepCount()
        => Mathf.Clamp(autoStepCount ? LevelStepPartitioner.AutoStepCount(width, height) : stepCount, 1, width * height);

    private int CurrentSplitX()
        => Mathf.Clamp(stepSplitX < 1 ? (width + 1) / 2 : stepSplitX, 1, Mathf.Max(1, width - 1));

    private int CurrentSplitY()
        => Mathf.Clamp(stepSplitY < 1 ? (height + 1) / 2 : stepSplitY, 1, Mathf.Max(1, height - 1));

    private void ResetStepDividers()
    {
        stepSplitX = -1;
        stepSplitY = -1;
    }
}
