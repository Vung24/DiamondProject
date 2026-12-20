using UnityEngine;



public sealed class LevelPreviewAsset
{
    public Texture2D Texture { get; }
    public Sprite Sprite { get; }

    public LevelPreviewAsset(Texture2D texture, Sprite sprite)
    {
        Texture = texture;
        Sprite = sprite;
    }

    public void Release()
    {
        if (Sprite != null) Object.Destroy(Sprite);
        if (Texture != null) Object.Destroy(Texture);
    }
}


public static class LevelPreviewRenderer
{
    public static bool TryCreate(
        LevelData level,
        BoardColorMap boardColorMap,
        int pixelsPerCell,
        int maxPreviewSize,
        out LevelPreviewAsset preview)
    {
        preview = null;
        if (level == null || level.board == null || level.width <= 0 || level.height <= 0)
            return false;

        if (!TryGetContentBounds(level, out var minX, out var minY, out var maxX, out var maxY))
            return false;

        var cellWidth = maxX - minX + 1;
        var cellHeight = maxY - minY + 1;
        var requestedScale = Mathf.Max(1, pixelsPerCell);
        var sizeLimit = Mathf.Max(32, maxPreviewSize);
        var scale = Mathf.Max(1, Mathf.Min(
            requestedScale,
            sizeLimit / Mathf.Max(cellWidth, cellHeight)));
        var textureWidth = cellWidth * scale;
        var textureHeight = cellHeight * scale;

        var texture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false)
        {
            name = $"Completed_{level.name}",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color32[textureWidth * textureHeight];
        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
        {
            var state = level.GetBoardColor(x, y);
            if (state == ColorState.None) continue;

            var color = ResolveColor(level, boardColorMap, state);
            if (color.a <= 0f) continue;

            var px = (x - minX) * scale;
            var py = (y - minY) * scale;
            var color32 = (Color32)color;
            for (var oy = 0; oy < scale; oy++)
            for (var ox = 0; ox < scale; ox++)
                pixels[(py + oy) * textureWidth + px + ox] = color32;
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        var sprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, textureWidth, textureHeight),
            new Vector2(0.5f, 0.5f),
            scale,
            0,
            SpriteMeshType.FullRect);
        sprite.name = texture.name;
        preview = new LevelPreviewAsset(texture, sprite);
        return true;
    }

    private static bool TryGetContentBounds(
        LevelData level, out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = level.width;
        minY = level.height;
        maxX = -1;
        maxY = -1;

        for (var y = 0; y < level.height; y++)
        for (var x = 0; x < level.width; x++)
        {
            if (level.GetBoard(x, y) == 0) continue;
            minX = Mathf.Min(minX, x);
            minY = Mathf.Min(minY, y);
            maxX = Mathf.Max(maxX, x);
            maxY = Mathf.Max(maxY, y);
        }

        return maxX >= minX && maxY >= minY;
    }

    private static Color ResolveColor(LevelData level, BoardColorMap boardColorMap, ColorState state)
    {
        if (ColorIds.IsDynamic(state) && level.TryGetDynamicColor((int)state, out var dynamicColor))
            return dynamicColor;

        if (boardColorMap != null)
        {
            var mapped = boardColorMap.GetColor(state);
            if (mapped.a > 0f) return mapped;
        }


        return Color.white;
    }
}
