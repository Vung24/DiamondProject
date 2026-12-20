public static class ColorIds
{
    public const int DynamicBase = 1000;
    public const int Cap = 16;

    public static bool IsDynamic(ColorState v) => (int)v >= DynamicBase;
    public static int DynamicIndex(ColorState v) => (int)v - DynamicBase;
    public static ColorState FromIndex(int index) => (ColorState)(DynamicBase + index);
}
