using UnityEngine;

public class ColorGem : Item
{
    [SerializeField] private ColorState colorState;
    [SerializeField] private ItemVisualConfig visualConfig;
    [SerializeField] private SpriteRenderer spriteRenderer;

    private ColorState visualKey;
    private Color tint = Color.white;

    public override ColorState ColorState => colorState;
    public ItemVisualConfig VisualConfig => visualConfig;

    public override void SetupColorState(ColorState nextColor)
    {
        colorState = nextColor;
        visualKey = nextColor;
        tint = Color.white;
        RefreshSprite();
    }

    public void SetupDynamic(int id, Color dynamicTint)
    {
        colorState = (ColorState)id;
        visualKey = ColorState.White;
        tint = dynamicTint;
        RefreshSprite();
    }

    protected override void RefreshSprite()
    {
        if (visualConfig == null || spriteRenderer == null) return;
        var sprite = visualConfig.GetSprite(visualKey, GetVisualState());
        if (sprite != null) spriteRenderer.sprite = sprite;
        spriteRenderer.color = tint;
    }

    private ItemVisualState GetVisualState()
    {
        if (CurrentTrayCell != null) return ItemVisualState.InTray;
        if (IsLockedInBoard)         return ItemVisualState.Locked;
        return ItemVisualState.Unmatched;
    }
}
