public static class BoosterTutorialSession
{
    public static bool IsActive { get; private set; }
    public static bool AllowBoardInput { get; private set; }

    private static BoostType allowedBooster;
    private static bool hasAllowedBooster;

    public static bool IsBoosterAllowed(BoostType type) =>
        hasAllowedBooster && allowedBooster == type;

    public static void Begin()
    {
        IsActive = true;
        AllowBoardInput = false;
        hasAllowedBooster = false;
    }

    public static void AllowBooster(BoostType type)
    {
        allowedBooster = type;
        hasAllowedBooster = true;
    }

    public static void SetBoardInputAllowed(bool allowed) => AllowBoardInput = allowed;

    public static void End()
    {
        IsActive = false;
        AllowBoardInput = false;
        hasAllowedBooster = false;
    }

    public static void Reset()
    {
        End();
        allowedBooster = default;
    }
}
