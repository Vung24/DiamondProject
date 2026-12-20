using DongA.GameDatas;

// Cầu nối tiến độ chiến dịch (nguồn sự thật cho Home, lưu qua CampaignSaveSystem). Gameplay gọi
// CompleteLevel() khi thắng để đánh dấu hoàn thành + mở level kế. Global namespace để gọi từ Game.
public static class CampaignProgress
{
    // Level hiện tại (level kế cần chơi).
    public static int Current => CampaignSaveSystem.Load().currentLevelNumber;

    // Đánh dấu thắng 1 level: thêm vào danh sách hoàn thành + tiến currentLevelNumber nếu đang ở đó.
    public static void CompleteLevel(int levelNumber)
    {
        if (levelNumber <= 0) return;
        var data = CampaignSaveSystem.Load();
        if (!data.completedLevels.Contains(levelNumber)) data.completedLevels.Add(levelNumber);
        if (levelNumber >= data.currentLevelNumber) data.currentLevelNumber = levelNumber + 1;
        CampaignSaveSystem.Save(data);
    }
}
