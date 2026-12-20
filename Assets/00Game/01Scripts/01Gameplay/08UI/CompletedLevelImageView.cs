using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class CompletedLevelImageView : MonoBehaviour
{
    [SerializeField] private Image targetImage;
    [SerializeField] private bool listenToGameEvents = true;

    private AsyncOperationHandle<Sprite> thumbnailHandle;
    private bool hasThumbnailHandle;
    private LevelPreviewAsset runtimePreview;
    private int showRequestVersion;
    private LevelData pendingPreviewLevel;
    private int pendingPreviewRequestVersion;

    private void Awake()
    {
        if (targetImage == null) targetImage = GetComponent<Image>();
        ClearImage();
    }

    private void OnEnable()
    {
        if (!listenToGameEvents) return;

        GameEvents.OnWin += HandleWin;
        Show(GameEvents.LastCompletedLevel);
    }

    private void OnDisable()
    {
        showRequestVersion++;
        if (listenToGameEvents) GameEvents.OnWin -= HandleWin;
        ClearImage();
    }

    private void HandleWin() => Show(GameEvents.LastCompletedLevel);

    public void Show(LevelData level)
    {
        ClearImage();
        int requestVersion = ++showRequestVersion;

        if (targetImage == null ||
            !TryParseLevelNumber(level?.name, out int levelNumber))
        {
            ShowPlaceholder();
            return;
        }

        bool isDailyChallenge = DongA.UI.ChallengeManager.IsChallengeSessionActive ||
                                DongA.UI.ChallengeManager.IsChallengeCompletionPending;

        LevelThumbnailType type = isDailyChallenge
            ? LevelThumbnailType.Daily
            : LevelThumbnailType.Campaign;
        LoadThumbnail(type, level, levelNumber, requestVersion);
    }

    private void LoadThumbnail(
        LevelThumbnailType type,
        LevelData level,
        int levelNumber,
        int requestVersion)
    {
        thumbnailHandle = Addressables.LoadAssetAsync<Sprite>(
            LevelThumbnailAddress.GetSpriteKey(type, levelNumber));
        hasThumbnailHandle = true;
        pendingPreviewLevel = level;
        pendingPreviewRequestVersion = requestVersion;
        thumbnailHandle.Completed += HandleThumbnailLoaded;
    }

    private void HandleThumbnailLoaded(AsyncOperationHandle<Sprite> operation)
    {
        if (!hasThumbnailHandle || !operation.Equals(thumbnailHandle)) return;

        int requestVersion = pendingPreviewRequestVersion;
        LevelData level = pendingPreviewLevel;
        pendingPreviewLevel = null;

        if (this == null || requestVersion != showRequestVersion) return;
        if (operation.Status == AsyncOperationStatus.Succeeded && operation.Result != null)
            ApplyScreenshot(operation.Result, requestVersion);
        else if (!TryApplyRuntimePreview(level, requestVersion))
            ShowPlaceholder();
    }

    private bool TryApplyRuntimePreview(LevelData level, int requestVersion)
    {
        LevelBoardBuilder builder = LevelBoardBuilder.Current;
        BoardColorMap colorMap = builder != null ? builder.PreviewColorMap : null;
        if (!LevelPreviewRenderer.TryCreate(
                level, colorMap, 12, 1024, out LevelPreviewAsset preview))
            return false;

        runtimePreview = preview;
        SetScreenshot(preview.Sprite, requestVersion);
        return true;
    }

    private void ApplyScreenshot(Sprite screenshot, int requestVersion)
    {
        if (requestVersion != showRequestVersion) return;
        if (screenshot == null)
        {
            ShowPlaceholder();
            return;
        }

        ReleaseRuntimePreview();
        SetScreenshot(screenshot, requestVersion);
    }

    private void SetScreenshot(Sprite screenshot, int requestVersion)
    {
        if (requestVersion != showRequestVersion || screenshot == null) return;
        targetImage.sprite = screenshot;
        targetImage.color = Color.white;
        targetImage.preserveAspect = true;
    }

    private void ClearImage()
    {
        ReleaseThumbnail();
        ReleaseRuntimePreview();
        if (targetImage == null) return;

        targetImage.sprite = null;
        targetImage.color = Color.clear;
        targetImage.preserveAspect = true;
    }

    private void ReleaseThumbnail()
    {
        if (!hasThumbnailHandle) return;
        hasThumbnailHandle = false;
        if (thumbnailHandle.IsValid()) Addressables.Release(thumbnailHandle);
        thumbnailHandle = default;
        pendingPreviewLevel = null;
        pendingPreviewRequestVersion = 0;
    }

    private void ReleaseRuntimePreview()
    {
        if (runtimePreview == null) return;
        runtimePreview.Release();
        runtimePreview = null;
    }

    private void ShowPlaceholder()
    {
        ClearImage();
    }

    private static bool TryParseLevelNumber(string levelName, out int levelNumber)
    {
        levelNumber = 0;
        if (string.IsNullOrEmpty(levelName)) return false;

        int index = 0;
        while (index < levelName.Length && !char.IsDigit(levelName[index])) index++;
        int start = index;
        while (index < levelName.Length && char.IsDigit(levelName[index])) index++;

        return index > start
            && int.TryParse(levelName.Substring(start, index - start), out levelNumber)
            && levelNumber > 0;
    }
}
