// LevelEditorWindow.Palette.cs — palette discovery + Paint Board/Item palettes.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class LevelEditorWindow
{
    private const float PaletteSwatchSize = 34f;
    private const float PaletteEstimatedSpacing = 4f;
    private const float PaletteWindowPadding = 24f;
    private const float PaletteRowSpacing = 2f;

    // AllBoardTile is the single source of truth for the board palette.
    private void DiscoverPalettes()
    {
        if (colorMap == null)
            DiscoverColorMap();

        if (allBoardTile == null)
            DiscoverAllBoardTile();
        RebuildBoardTilePalette();

        if (itemVisualConfig == null)
        {
            var found = AssetDatabase.FindAssets("t:ItemVisualConfig");
            if (found.Length > 0)
                itemVisualConfig = AssetDatabase.LoadAssetAtPath<ItemVisualConfig>(AssetDatabase.GUIDToAssetPath(found[0]));
        }

        var boardColors = BoardColorsAvailable();
        if (boardColors.Count > 0 && !boardColors.Contains(selectedBoardColor))
            selectedBoardColor = boardColors[0];
    }

    private void RebuildBoardTilePalette()
    {
        boardTiles = new List<BoardTile>();
        boardTileByColor = new Dictionary<ColorState, BoardTile>();
        if (allBoardTile != null && allBoardTile.AllBoardTileList != null)
            foreach (var tile in allBoardTile.AllBoardTileList)
                AddBoardTile(tile);

        var boardColors = BoardColorsAvailable();
        if (boardColors.Count > 0 && !boardColors.Contains(selectedBoardColor))
            selectedBoardColor = boardColors[0];
    }

    private void DiscoverColorMap()
    {
        var found = AssetDatabase.FindAssets("t:BoardColorMap");
        if (found.Length == 0) return;
        colorMap = AssetDatabase.LoadAssetAtPath<BoardColorMap>(AssetDatabase.GUIDToAssetPath(found[0]));
        StoreColorMap();
    }

    private void DiscoverAllBoardTile()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AllBoardTile"))
        {
            var all = AssetDatabase.LoadAssetAtPath<AllBoardTile>(AssetDatabase.GUIDToAssetPath(guid));
            if (all == null) continue;
            allBoardTile = all;
            StoreAllBoardTile();
            return;
        }
    }

    private void AddBoardTile(BoardTile tile)
    {
        if (tile == null || tile.AcceptedColorState == ColorState.None) return;
        if (boardTileByColor.ContainsKey(tile.AcceptedColorState)) return;
        boardTiles.Add(tile);
        boardTileByColor[tile.AcceptedColorState] = tile;
    }

    private List<ColorState> FixedColorsAvailable()
    {
        if (boardTiles.Count > 0)
            return boardTiles.Select(t => t.AcceptedColorState).Distinct().ToList();

        if (colorMap != null && colorMap.Entries != null)
        {
            var fromMap = colorMap.Entries
                .Where(e => e != null && e.state != ColorState.None && e.color.a > 0f)
                .Select(e => e.state)
                .Distinct()
                .ToList();
            if (fromMap.Count > 0) return fromMap;
        }

        return EnumPaletteColors();
    }

    private List<ColorState> BoardColorsAvailable()
        => boardTiles
            .Select(t => t.AcceptedColorState)
            .Where(c => c != ColorState.None)
            .Distinct()
            .ToList();

    private List<ColorState> ItemColorsAvailable()
    {
        var colors = FixedColorsAvailable();
        if (itemVisualConfig == null) return colors;
        return colors
            .Where(c => itemVisualConfig.GetSprite(c, ItemVisualState.Unmatched) != null)
            .DefaultIfEmpty(ColorState.Blue)
            .ToList();
    }

    private void DrawModeAndPalette()
    {
        var previousMode = mode;
        mode = (Mode)GUILayout.Toolbar((int)mode,
            new[] { "Paint Board", "Paint Item", "Replace Color", "Toggle Lock", "Erase" });

        if (previousMode == Mode.PaintBoard && mode == Mode.PaintItem)
            selectedItemColor = selectedBoardColor;

        var paletteHeight = CalculatePaletteAreaHeight();
        if (mode == Mode.ReplaceColor) paletteHeight += 42f;
        using (new EditorGUILayout.VerticalScope(GUILayout.Height(paletteHeight)))
        {
            if (mode == Mode.PaintBoard) DrawBoardPalette();
            else if (mode == Mode.PaintItem) DrawItemPalette();
            else if (mode == Mode.ReplaceColor) DrawReplaceColorPalette();
            else if (mode == Mode.Erase) DrawEraseOptions();
            else GUILayout.Space(paletteHeight);
        }
    }

    private void DrawReplaceColorPalette()
    {
        EditorGUILayout.HelpBox(
            "Chọn màu đích bên dưới, sau đó click một ô trên tranh để thay toàn bộ màu của ô đó.",
            MessageType.Info);
        DrawWrappedPalette("Replace With", FixedColorsAvailable(), true);
    }

    private void DrawEraseOptions()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PrefixLabel("Erase Brush");
            eraseBrushSize = EditorGUILayout.IntSlider(eraseBrushSize, 1, 5);
            GUILayout.Label(
                $"{eraseBrushSize} x {eraseBrushSize}",
                EditorStyles.miniLabel,
                GUILayout.Width(42f));
        }

        eraseTarget = (EraseTarget)EditorGUILayout.EnumPopup(
            new GUIContent("Erase Target", "All = xoa ca board va gem. Gem Only = chi xoa gem, giu nguyen board."),
            eraseTarget);
    }

    private void DrawBoardPalette()
    {
        if (allBoardTile == null)
        {
            EditorGUILayout.HelpBox("Assign an AllBoardTile asset to edit the board palette.", MessageType.Warning);
            return;
        }
        if (boardTiles.Count == 0)
        {
            EditorGUILayout.HelpBox("The selected AllBoardTile has no usable BoardTile entries.", MessageType.Warning);
            return;
        }

        DrawWrappedPalette("Board Tile", BoardColorsAvailable(), true);
    }

    private void DrawItemPalette()
    {
        DrawWrappedPalette("Item", ItemColorsAvailable(), false);
    }

    private void DrawWrappedPalette(string label, List<ColorState> fixedColors, bool board)
    {
        var dynamicEntries = dynamicColors.Where(e => e != null).ToList();
        var total = fixedColors.Count + dynamicEntries.Count;
        if (total == 0) return;

        var columns = CalculatePaletteColumns();

        for (var rowStart = 0; rowStart < total; rowStart += columns)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (rowStart == 0)
                    EditorGUILayout.PrefixLabel(label);
                else
                    GUILayout.Space(EditorGUIUtility.labelWidth);

                var rowEnd = Mathf.Min(rowStart + columns, total);
                for (var i = rowStart; i < rowEnd; i++)
                {
                    if (i < fixedColors.Count)
                    {
                        var color = fixedColors[i];
                        var sprite = board ? BoardSprite(color) : ItemSprite(color);
                        var selected = color == (board ? selectedBoardColor : selectedItemColor);
                        if (!PaletteSwatch(sprite, Color.white, ColorOf(color), selected)) continue;

                        if (board) selectedBoardColor = color;
                        else selectedItemColor = color;
                        continue;
                    }

                    var dynamicEntry = dynamicEntries[i - fixedColors.Count];
                    var dynamicColor = (ColorState)dynamicEntry.id;
                    var dynamicSprite = board
                        ? BoardSprite(ColorState.White)
                        : ItemSprite(ColorState.White);
                    var dynamicSelected = dynamicColor
                                          == (board ? selectedBoardColor : selectedItemColor);
                    if (!PaletteSwatch(
                            dynamicSprite,
                            dynamicEntry.color,
                            dynamicEntry.color,
                            dynamicSelected))
                        continue;

                    if (board) selectedBoardColor = dynamicColor;
                    else selectedItemColor = dynamicColor;
                }

                GUILayout.FlexibleSpace();
            }
        }
    }

    private int CalculatePaletteColumns()
    {
        var availableWidth = EditorGUIUtility.currentViewWidth
                             - EditorGUIUtility.labelWidth
                             - PaletteWindowPadding;
        return Mathf.Max(1, Mathf.FloorToInt(
            availableWidth / (PaletteSwatchSize + PaletteEstimatedSpacing)));
    }

    private float CalculatePaletteAreaHeight()
    {
        var dynamicCount = dynamicColors.Count(e => e != null);
        var maxColorCount = Mathf.Max(
            BoardColorsAvailable().Count,
            ItemColorsAvailable().Count) + dynamicCount;
        var rows = Mathf.Max(1, Mathf.CeilToInt(
            maxColorCount / (float)CalculatePaletteColumns()));
        return rows * PaletteSwatchSize + (rows - 1) * PaletteRowSpacing;
    }

    // Draws a selectable swatch (tinted sprite preferred, color fallback). Returns true when clicked.
    private bool PaletteSwatch(Sprite sprite, Color tint, Color fallback, bool selected)
    {
        var r = GUILayoutUtility.GetRect(
            PaletteSwatchSize,
            PaletteSwatchSize,
            GUILayout.Width(PaletteSwatchSize),
            GUILayout.Height(PaletteSwatchSize));
        EditorGUI.DrawRect(r, selected ? new Color(0.3f, 0.6f, 1f) : new Color(0.15f, 0.15f, 0.15f));
        var inner = new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4);
        if (sprite != null) DrawSprite(inner, sprite, tint);
        else EditorGUI.DrawRect(inner, fallback);

        var e = Event.current;
        if (e.type == EventType.MouseDown && r.Contains(e.mousePosition)) { e.Use(); return true; }
        return false;
    }
}
