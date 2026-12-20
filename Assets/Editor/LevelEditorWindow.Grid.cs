// LevelEditorWindow.Grid.cs — grid drawing, click painting, sprite/tint helpers.
using UnityEditor;
using UnityEngine;

public partial class LevelEditorWindow
{
    private enum StepDividerDrag { None, Vertical, Horizontal }
    private StepDividerDrag stepDividerDrag;

    private void DrawGrid()
    {
        DrawZoomBar();

        var cp = CellSize;
        scroll = EditorGUILayout.BeginScrollView(scroll);

        var gridW = width * cp;
        var gridH = height * cp;
        var viewW = EditorGUIUtility.currentViewWidth;
        var full = GUILayoutUtility.GetRect(Mathf.Max(viewW - 20f, gridW), gridH);

        // Center horizontally within the available view width.
        var ox = full.x + Mathf.Max(0f, (full.width - gridW) * 0.5f);
        var oy = full.y;
        var gridRect = new Rect(ox, oy, gridW, gridH);

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            // Draw highest y at the top so it matches world (y up) + image orientation.
            var r = new Rect(ox + x * cp, oy + (height - 1 - y) * cp, cp, cp);
            DrawCell(r, cells[x, y]);
        }

        DrawSourceImageOverlay(gridRect);
        DrawGridLines(gridRect, cp);
        DrawStepOverlay(ox, oy);
        HandleStepDividerInput(gridRect);
        HandleZoomScroll(gridRect);
        HandleGridInput(gridRect);
        EditorGUILayout.EndScrollView();
    }

    private void DrawSourceImageOverlay(Rect gridRect)
    {
        if (!showSourceOverlay || sourceImage == null || previewOpacity <= 0f) return;

        var previousColor = GUI.color;
        try
        {
            var overlayColor = previousColor;
            overlayColor.a = Mathf.Clamp01(previewOpacity);
            GUI.color = overlayColor;
            GUI.DrawTexture(gridRect, sourceImage, ScaleMode.StretchToFill, true);
        }
        finally
        {
            GUI.color = previousColor;
        }
    }

    private void DrawGridLines(Rect gridRect, float cellSize)
    {
        const float lineWidth = 1f;
        for (var x = 0; x <= width; x++)
        {
            var lineX = gridRect.x + x * cellSize;
            EditorGUI.DrawRect(
                new Rect(lineX - lineWidth * 0.5f, gridRect.y, lineWidth, gridRect.height),
                Color.black);
        }

        for (var y = 0; y <= height; y++)
        {
            var lineY = gridRect.y + y * cellSize;
            EditorGUI.DrawRect(
                new Rect(gridRect.x, lineY - lineWidth * 0.5f, gridRect.width, lineWidth),
                Color.black);
        }
    }

    private void DrawZoomBar()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Zoom", GUILayout.Width(40));
            gridZoom = GUILayout.HorizontalSlider(gridZoom, MinZoom, MaxZoom);
            EditorGUILayout.LabelField($"{gridZoom * 100f:0}%", GUILayout.Width(45));
            if (GUILayout.Button("Fit", GUILayout.Width(40))) ZoomToFit();
            if (GUILayout.Button("100%", GUILayout.Width(45))) gridZoom = 1f;
            GUILayout.Label("(Ctrl+Scroll)", EditorStyles.miniLabel, GUILayout.Width(80));
        }
    }

    // Scale so the whole board width fits the current view.
    private void ZoomToFit()
    {
        if (width <= 0) return;
        var viewW = Mathf.Max(50f, EditorGUIUtility.currentViewWidth - 25f);
        gridZoom = Mathf.Clamp(viewW / (width * CellPx), MinZoom, MaxZoom);
    }

    // Ctrl/Cmd + scroll wheel over the grid zooms around the cursor.
    private void HandleZoomScroll(Rect gridRect)
    {
        var e = Event.current;
        if (e.type != EventType.ScrollWheel || !e.control && !e.command) return;
        if (!gridRect.Contains(e.mousePosition)) return;

        gridZoom = Mathf.Clamp(gridZoom * (1f - e.delta.y * 0.03f), MinZoom, MaxZoom);
        e.Use();
        Repaint();
    }

    // Outline each step region and label it with its play order (#1 first).
    private void DrawStepOverlay(float ox, float oy)
    {
        if (!splitEnabled || stepRegions == null) return;
        var cp = CellSize;
        var border = new Color(1f, 0.85f, 0.2f, 0.95f);
        for (var i = 0; i < stepRegions.Count; i++)
        {
            var reg = stepRegions[i];
            var rx = ox + reg.xMin * cp;
            var ry = oy + (height - reg.yMax) * cp;   // screen y: top of region (y flipped)
            var rect = new Rect(rx, ry, reg.width * cp, reg.height * cp);
            DrawRectBorder(rect, border, 2f);
            GUI.Label(new Rect(rx + 3, ry + 1, 48, 18), $"#{i + 1}", EditorStyles.boldLabel);
        }

        if (preserveLoadedStepRegions) return;
        var n = EffectiveStepCount();
        if (width > 1 && ((n == 2 && twoStepOrientation == LevelStepPartitioner.TwoStepOrientation.Columns) || n == 4))
        {
            var x = ox + CurrentSplitX() * cp;
            EditorGUIUtility.AddCursorRect(
                new Rect(x - 5f, oy, 10f, height * cp), MouseCursor.ResizeHorizontal);
        }
        if (height > 1 && ((n == 2 && twoStepOrientation == LevelStepPartitioner.TwoStepOrientation.Rows) || n == 4))
        {
            var y = oy + (height - CurrentSplitY()) * cp;
            EditorGUIUtility.AddCursorRect(
                new Rect(ox, y - 5f, width * cp, 10f), MouseCursor.ResizeVertical);
        }
    }

    private void HandleStepDividerInput(Rect gridRect)
    {
        if (!splitEnabled || preserveLoadedStepRegions) return;
        var n = EffectiveStepCount();
        if (n != 2 && n != 4) return;
        if (n == 4 && (width <= 1 || height <= 1)) return;

        var e = Event.current;
        var cp = CellSize;
        var vertical = width > 1 &&
            ((n == 2 && twoStepOrientation == LevelStepPartitioner.TwoStepOrientation.Columns) || n == 4);
        var horizontal = height > 1 &&
            ((n == 2 && twoStepOrientation == LevelStepPartitioner.TwoStepOrientation.Rows) || n == 4);
        var verticalX = gridRect.x + CurrentSplitX() * cp;
        var horizontalY = gridRect.y + (height - CurrentSplitY()) * cp;

        if (e.type == EventType.MouseDown && e.button == 0 && gridRect.Contains(e.mousePosition))
        {
            var dx = vertical ? Mathf.Abs(e.mousePosition.x - verticalX) : float.MaxValue;
            var dy = horizontal ? Mathf.Abs(e.mousePosition.y - horizontalY) : float.MaxValue;
            if (Mathf.Min(dx, dy) <= 6f)
            {
                stepDividerDrag = dx <= dy ? StepDividerDrag.Vertical : StepDividerDrag.Horizontal;
                e.Use();
            }
        }
        else if (e.type == EventType.MouseDrag && stepDividerDrag != StepDividerDrag.None)
        {
            if (stepDividerDrag == StepDividerDrag.Vertical)
                stepSplitX = Mathf.Clamp(
                    Mathf.RoundToInt((e.mousePosition.x - gridRect.x) / cp), 1, width - 1);
            else
                stepSplitY = Mathf.Clamp(
                    height - Mathf.RoundToInt((e.mousePosition.y - gridRect.y) / cp), 1, height - 1);
            RecomputeStepRegions();
            e.Use();
            Repaint();
        }
        else if (e.rawType == EventType.MouseUp && stepDividerDrag != StepDividerDrag.None)
        {
            stepDividerDrag = StepDividerDrag.None;
            if (e.type != EventType.Used) e.Use();
            Repaint();
        }
    }

    private static void DrawRectBorder(Rect r, Color c, float t)
    {
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, t), c);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - t, r.width, t), c);
        EditorGUI.DrawRect(new Rect(r.x, r.y, t, r.height), c);
        EditorGUI.DrawRect(new Rect(r.xMax - t, r.y, t, r.height), c);
    }

    private void DrawCell(Rect r, EditorCell cell)
    {
        EditorGUI.DrawRect(r, new Color(0.15f, 0.15f, 0.15f));

        if (cell.board != ColorState.None)
        {
            var s = BoardVisualSprite(cell.board);
            if (s != null) DrawSprite(r, s, TintOf(cell.board));
            else EditorGUI.DrawRect(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), ColorOf(cell.board));
        }

        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1), Color.black);
        EditorGUI.DrawRect(new Rect(r.x, r.y, 1, r.height), Color.black);

        if (cell.hasItem)
        {
            var inner = new Rect(r.x + r.width * 0.15f, r.y + r.height * 0.15f, r.width * 0.7f, r.height * 0.7f);
            var s = ItemVisualSprite(cell.itemColor);
            if (s != null) DrawSprite(inner, s, TintOf(cell.itemColor));
            else EditorGUI.DrawRect(new Rect(r.x + r.width * 0.25f, r.y + r.height * 0.25f, r.width * 0.5f, r.height * 0.5f), ColorOf(cell.itemColor));
            if (cell.locked)
                GUI.Label(r, "L", EditorStyles.boldLabel);
        }
    }

    private Sprite BoardSprite(ColorState color)
        => boardTileByColor.TryGetValue(color, out var tile) ? tile.sprite : null;

    private Sprite ItemSprite(ColorState color)
        => itemVisualConfig != null ? itemVisualConfig.GetSprite(color, ItemVisualState.Unmatched) : null;

    // Dynamic colors render with the White sprite tinted; defined colors render as-is.
    private Sprite BoardVisualSprite(ColorState v) => BoardSprite(ColorIds.IsDynamic(v) ? ColorState.White : v);
    private Sprite ItemVisualSprite(ColorState v) => ItemSprite(ColorIds.IsDynamic(v) ? ColorState.White : v);
    private Color TintOf(ColorState v) => TryDynamic(v, out var c) ? c : Color.white;

    private bool TryDynamic(ColorState v, out Color color)
    {
        color = Color.white;
        if (!ColorIds.IsDynamic(v)) return false;
        foreach (var e in dynamicColors)
            if (e != null && e.id == (int)v) { color = e.color; return true; }
        return false;
    }

    private static void DrawSprite(Rect r, Sprite sprite, Color tint)
    {
        if (sprite == null || sprite.texture == null) return;
        var tr = sprite.textureRect;
        var tex = sprite.texture;
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        var prev = GUI.color;
        GUI.color = tint;
        GUI.DrawTextureWithTexCoords(r, tex, uv, true);
        GUI.color = prev;
    }

    private void HandleGridInput(Rect gridRect)
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag) return;
        if ((e.button != 0 && e.button != 1 && e.button != 2) || !gridRect.Contains(e.mousePosition)) return;

        var cp = CellSize;
        var px = (int)((e.mousePosition.x - gridRect.x) / cp);
        var screenRow = (int)((e.mousePosition.y - gridRect.y) / cp);
        var y = height - 1 - screenRow;
        if (px < 0 || px >= width || y < 0 || y >= height) return;

        // Middle mouse button samples the color under the cursor without painting.
        if (e.button == 2)
        {
            var cell = cells[px, y];
            if (mode == Mode.PaintItem && cell.hasItem && cell.itemColor != ColorState.None)
                selectedItemColor = cell.itemColor;
            else if (cell.board != ColorState.None)
                selectedBoardColor = cell.board;

            e.Use();
            Repaint();
            return;
        }

        // Right mouse button is always an eraser, regardless of the selected mode.
        if (e.button == 1)
            EraseArea(px, y);
        else
            ApplyMode(px, y);
        e.Use();
        Repaint();
    }

    private void ApplyMode(int x, int y)
    {
        if (mode == Mode.Erase)
        {
            EraseArea(x, y);
            return;
        }

        var c = cells[x, y];
        switch (mode)
        {
            case Mode.PaintBoard:
                c.board = selectedBoardColor;
                c.hasItem = true;
                c.itemColor = selectedBoardColor;
                break;
            case Mode.PaintItem:
                c.hasItem = true;
                c.itemColor = selectedItemColor;
                break;
            case Mode.ReplaceColor:
                ReplaceColor(c.board, selectedBoardColor);
                return;
            case Mode.ToggleLock:
                if (c.hasItem) c.locked = !c.locked;
                break;
        }
        cells[x, y] = c;
        // Painting can overwrite the last board/item that referenced a dynamic
        // color. Do not keep that orphaned color in the level JSON.
        RemoveUnusedDynamicColors();
    }

    private void ReplaceColor(ColorState source, ColorState destination)
    {
        if (source == ColorState.None || source == destination) return;

        var sourceName = DisplayColorName(source);
        var destinationName = DisplayColorName(destination);
        var changed = 0;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var c = cells[x, y];
            var cellChanged = false;
            if (c.board == source)
            {
                c.board = destination;
                cellChanged = true;
            }
            if (c.hasItem && c.itemColor == source)
            {
                c.itemColor = destination;
                cellChanged = true;
            }
            if (!cellChanged) continue;
            cells[x, y] = c;
            changed++;
        }

        RemoveUnusedDynamicColors();
        ShowNotification(new GUIContent(
            $"Replaced {sourceName} with {destinationName} ({changed} cells)"));
    }

    private void RemoveUnusedDynamicColors()
    {
        if (dynamicColors == null || cells == null) return;

        dynamicColors.RemoveAll(entry =>
        {
            if (entry == null) return true;
            var state = (ColorState)entry.id;
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var c = cells[x, y];
                if (c.board == state || c.hasItem && c.itemColor == state) return false;
            }
            return true;
        });
    }

    private string DisplayColorName(ColorState state)
    {
        if (!ColorIds.IsDynamic(state)) return state.ToString();
        return TryDynamic(state, out var color)
            ? $"#{ColorUtility.ToHtmlStringRGB(color)}"
            : $"Dynamic {(int)state}";
    }

    private void EraseArea(int centerX, int centerY)
    {
        var size = Mathf.Clamp(eraseBrushSize, 1, 5);
        var startX = centerX - size / 2;
        var startY = centerY - size / 2;

        for (var y = startY; y < startY + size; y++)
        for (var x = startX; x < startX + size; x++)
        {
            if (x < 0 || x >= width || y < 0 || y >= height) continue;
            var cell = cells[x, y];
            if (eraseTarget == EraseTarget.GemOnly)
            {
                cell.hasItem = false;
                cell.itemColor = ColorState.None;
                cell.locked = false;
                cells[x, y] = cell;
                continue;
            }

            cells[x, y] = default;
        }

        RemoveUnusedDynamicColors();
    }
}
