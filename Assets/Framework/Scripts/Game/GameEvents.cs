using System;

// Hub sự kiện toàn cục: logic game bắn (RaiseWin/RaiseLose), UI/PopupManager lắng nghe.
// Tách phụ thuộc trực tiếp -> dễ gọi & quản lý. Thêm sự kiện mới ở đây khi cần.
public static class GameEvents
{
    // Dữ liệu của level vừa hoàn thành để UI thắng có thể dựng lại toàn bộ bức tranh.
    // Giữ ở event hub giúp WinPopup không phải tham chiếu trực tiếp LevelStepController.
    public static LevelData LastCompletedLevel { get; private set; }
    public static LevelData ActiveLevelData { get; private set; }
    public static Action OnRemoteConfigLoaded;
    public static Action<bool> OnMusicStateChanged;
    public static Action<bool> OnSoundStateChanged;
    public static Action<bool> OnHapticStateChanged;
    public static event Action OnLevelInterrupted;

    public static event Action OnWin;
    // Fired as soon as gameplay has irrevocably completed, before the win VFX/popup delay.
    // Timer and other gameplay systems should stop on this event instead of waiting for OnWin.
    public static event Action OnWinCommitted;
    public static event Action OnLose;          // hết giờ -> mở Revive
    public static event Action OnFailed;        // từ chối revive -> Failed
    public static event Action OnLevelFailed;   // thất bại cuối cùng; không dùng cho level_revive
    public static event Action<int, string> OnRevive; // hồi sinh: số giây cộng thêm + cách hồi sinh (coin/ads)
    public static event Action OnOutOfLives;    // hết tim khi nhấn chơi lại -> mở RefillLives
    public static event Action<int> OnHeartsChanged;          // số tim hiện tại đổi
    public static event Action<int> OnCoinsChanged;           // số coin hiện tại đổi
    public static event Action OnInsufficientCoins;           // bấm mua nhưng không đủ coin -> CoinUI rung báo
    public static event Action<int, int> OnProgressChanged;   // (số ô đúng, tổng ô)
    public static event Action OnPause;                       // bấm nút Pause -> PopupManager mở PausePopup
    public static event Action OnPlayerStarted;               // người chơi tap item đầu tiên -> đồng hồ mới bắt đầu chạy
    public static event Action<string> OnLevelStarted;        // bắt đầu 1 level (tên level) -> tutorial bắt nhịp
    public static event Action<BoostType> OnBoosterDemoPrepare; // tutorial: chuẩn bị state để booster dùng thử được (vd Vacuum cần gem ở tray)
    public static event Action<BoostType> OnBoosterUnlocked;    // tutorial giới thiệu xong 1 booster -> chạy logic thật
    public static event Action<BoostType> OnBoosterUsed;        // boost đã apply thành công

    // HomeUI: bắn khi mở khoá avatar (invoke trực tiếp nên để field, không phải event).
    public static event Action<BoostType> OnBoosterPressed;
    public static event Action OnNoAdsChanged;
    public static event Action OnStorageSlotUnlocked;
    public static Action<string> OnAvatarUnlocked;

    private static bool winCommitted;
    private static bool winRaised;
    private static bool awaitingRevive;

    // Claims the current attempt for Win. A timeout that was already raised keeps priority
    // until the player revives, preventing OutOfTime and Win from being shown together.
    public static bool TryCommitWin()
    {
        if (awaitingRevive) return false;
        if (winCommitted) return true;

        winCommitted = true;
        OnWinCommitted?.Invoke();
        return true;
    }

    public static void RaiseWin(LevelData completedLevel = null)
    {
        if (!TryCommitWin() || winRaised) return;
        winRaised = true;
        LastCompletedLevel = completedLevel;
        OnWin?.Invoke();
    }
    public static void RaiseLose()
    {
        if (winCommitted || awaitingRevive) return;
        awaitingRevive = true;
        OnLose?.Invoke();
    }
    public static void RaiseFailed()
    {
        RaiseLevelFailed();
        OnFailed?.Invoke();
    }
    public static void RaiseLevelFailed() => OnLevelFailed?.Invoke();
    public static void RaiseRevive(int seconds, string manner)
    {
        awaitingRevive = false;
        OnRevive?.Invoke(seconds, manner);
    }
    public static void RaiseOutOfLives() => OnOutOfLives?.Invoke();
    public static void RaiseLevelInterrupted() => OnLevelInterrupted?.Invoke();
    public static void RaiseHeartsChanged(int hearts) => OnHeartsChanged?.Invoke(hearts);
    public static void RaiseCoinsChanged(int coins) => OnCoinsChanged?.Invoke(coins);
    public static void RaiseInsufficientCoins() => OnInsufficientCoins?.Invoke();
    public static void RaiseProgressChanged(int solved, int total) => OnProgressChanged?.Invoke(solved, total);
    public static void RaisePause() => OnPause?.Invoke();
    public static void RaisePlayerStarted() => OnPlayerStarted?.Invoke();
    public static void RaiseLevelStarted(string levelName)
    {
        ResetLevelResolution();
        ActiveLevelData = null;
        LastCompletedLevel = null;
        OnLevelStarted?.Invoke(levelName);
    }
    public static void RaiseLevelStarted(LevelData level, bool resetResolution = true)
    {
        if (resetResolution) ResetLevelResolution();
        ActiveLevelData = level;
        LastCompletedLevel = null;
        OnLevelStarted?.Invoke(level != null ? level.name : string.Empty);
    }

    // Called before a level is built because an already-solved/empty board can complete
    // synchronously during that build, before RaiseLevelStarted is announced to listeners.
    public static void PrepareLevelAttempt() => ResetLevelResolution();

    private static void ResetLevelResolution()
    {
        winCommitted = false;
        winRaised = false;
        awaitingRevive = false;
    }
    public static void RaiseBoosterDemoPrepare(BoostType type) => OnBoosterDemoPrepare?.Invoke(type);
    public static void RaiseBoosterUnlocked(BoostType type) => OnBoosterUnlocked?.Invoke(type);
    public static void RaiseBoosterPressed(BoostType type) => OnBoosterPressed?.Invoke(type);
    public static void RaiseBoosterUsed(BoostType type) => OnBoosterUsed?.Invoke(type);
    public static void RaiseNoAdsChanged() => OnNoAdsChanged?.Invoke();
    public static void RaiseStorageSlotUnlocked() => OnStorageSlotUnlocked?.Invoke();
}
