using System;
using System.Collections;
using UnityEngine;

public partial class BoardViewportFitter : MonoBehaviour
{
    [SerializeField] private Transform contentRoot;
    [SerializeField] private Camera gameCamera;
    [SerializeField] private RectTransform hudBackground;
    [SerializeField] private RectTransform trayBackground;
    [SerializeField] private BoardPinchZoom pinchZoom;
    [SerializeField, Range(0f, 0.25f)] private float margin = 0.04f;
    [Tooltip("Điều chỉnh độ lấp đầy sau khi fit. 1 = vừa tối đa, 0.8 = nhỏ còn 80%.")]
    [SerializeField, Range(0.1f, 1f)] private float fitScaleMultiplier = 1f;
    [Tooltip("Giới hạn scale tuyệt đối của BoardContent. Có thể đặt dưới 1 để ép board nhỏ hơn kích thước gốc.")]
    [SerializeField, Min(0.1f)] private float maxUpscale = 4f;
    [Tooltip("Giới hạn kích thước một ô trên màn hình. Chỉ kìm các board ít hàng/cột; board lớn vẫn fit tối đa.")]
    [SerializeField, Min(1f)] private float maxCellSizePixels = 48f;
    [Tooltip("Kích thước ô mong muốn tối thiểu. Giới hạn này sẽ nhường cho việc fit nếu không đủ chỗ giữa HUD và tray.")]
    [SerializeField, Min(1f)] private float minCellSizePixels = 40f;
    [SerializeField, Min(0f)] private float fallbackHalfCell = 0.5f;

    private readonly Vector3[] corners = new Vector3[4];
    private Vector3 baseLocalPosition;
    private bool basePositionCaptured;

    private struct FitPose
    {
        public Vector3 localPosition;
        public Vector3 localScale;
    }

    public void Configure(
        Transform root,
        Camera camera,
        RectTransform hud,
        RectTransform tray,
        BoardPinchZoom zoom)
    {
        contentRoot = root;
        gameCamera = camera;
        hudBackground = hud;
        trayBackground = tray;
        pinchZoom = zoom;
    }

    public bool Fit(Board board, RectInt region)
    {
        if (!TryCalculateBoardPose(board, out var pose)) return false;
        ApplyAndComplete(pose);
        return true;
    }

    public void ResetContentForBuild()
    {
        if (contentRoot == null) return;
        if (!basePositionCaptured)
        {
            baseLocalPosition = contentRoot.localPosition;
            basePositionCaptured = true;
        }
        SetCanonicalPose();
    }

    public bool Fit(LevelData data, BoardVisualBuilder visualBuilder, RectInt region)
    {
        if (!TryCalculateRegionPose(data, visualBuilder, region, out var pose)) return false;
        ApplyAndComplete(pose);
        return true;
    }

    public IEnumerator FitAnimated(Board board, float duration)
    {
        yield return FitAnimated(board, duration, null);
    }

    public IEnumerator FitAnimated(Board board, float duration, Action<float> onProgress)
    {
        if (!TryCalculateBoardPose(board, out var pose)) yield break;
        yield return AnimateTo(pose, duration, onProgress);
    }

    public IEnumerator FitAnimated(
        LevelData data,
        BoardVisualBuilder visualBuilder,
        RectInt region,
        float duration)
    {
        yield return FitAnimated(data, visualBuilder, region, duration, null);
    }

    public IEnumerator FitAnimated(
        LevelData data,
        BoardVisualBuilder visualBuilder,
        RectInt region,
        float duration,
        Action<float> onProgress)
    {
        if (!TryCalculateRegionPose(data, visualBuilder, region, out var pose)) yield break;
        yield return AnimateTo(pose, duration, onProgress);
    }

    private bool TryCalculateBoardPose(Board board, out FitPose pose)
    {
        pose = default;
        if (board == null || !PrepareMeasurement()) return false;

        var savedPosition = contentRoot.localPosition;
        var savedScale = contentRoot.localScale;
        try
        {
            SetCanonicalPose();
            if (!TryGetBoardBounds(board, out var bounds)) return false;
            return TryCalculatePose(bounds, board.GetCellWorldSpacing(), out pose);
        }
        finally
        {
            contentRoot.localPosition = savedPosition;
            contentRoot.localScale = savedScale;
        }
    }

    private bool TryCalculateRegionPose(
        LevelData data,
        BoardVisualBuilder visualBuilder,
        RectInt region,
        out FitPose pose)
    {
        pose = default;
        if (visualBuilder == null || !PrepareMeasurement()) return false;

        var savedPosition = contentRoot.localPosition;
        var savedScale = contentRoot.localScale;
        try
        {
            SetCanonicalPose();
            if (!visualBuilder.TryGetBounds(data, region, out var bounds, out var cellStep))
                return false;
            return TryCalculatePose(bounds, cellStep, out pose);
        }
        finally
        {
            contentRoot.localPosition = savedPosition;
            contentRoot.localScale = savedScale;
        }
    }

    private bool PrepareMeasurement()
    {
        if (contentRoot == null) return false;
        if (gameCamera == null && pinchZoom != null) gameCamera = pinchZoom.GameCamera;
        if (gameCamera == null) return false;

        if (!basePositionCaptured)
        {
            baseLocalPosition = contentRoot.localPosition;
            basePositionCaptured = true;
        }

        pinchZoom?.PrepareForContentFit();
        Canvas.ForceUpdateCanvases();
        return true;
    }

    private void SetCanonicalPose()
    {
        contentRoot.localPosition = baseLocalPosition;
        contentRoot.localScale = Vector3.one;
    }

    private bool TryCalculatePose(Bounds boardBounds, Vector2 cellStep, out FitPose pose)
    {
        pose = default;
        GetUsableScreenBand(out var bottom, out var top);
        if (top <= bottom + 1f) return false;

        var bottomLeft = gameCamera.ScreenToWorldPoint(new Vector3(0f, bottom, WorldDepth()));
        var topRight = gameCamera.ScreenToWorldPoint(new Vector3(Screen.width, top, WorldDepth()));
        var availableWidth = Mathf.Abs(topRight.x - bottomLeft.x);
        var availableHeight = Mathf.Abs(topRight.y - bottomLeft.y);
        if (availableWidth <= 0f || availableHeight <= 0f) return false;

        var boardCenterLocal = contentRoot.InverseTransformPoint(boardBounds.center);
        var fitScale = Mathf.Min(
            availableWidth / Mathf.Max(0.0001f, boardBounds.size.x),
            availableHeight / Mathf.Max(0.0001f, boardBounds.size.y));
        fitScale *= (1f - margin) * fitScaleMultiplier;
        var scale = fitScale;

        var worldUnitsPerPixel = gameCamera.orthographicSize * 2f / Mathf.Max(1f, Screen.height);
        var baseCellSize = Mathf.Max(cellStep.x, cellStep.y);
        if (baseCellSize > 0f && worldUnitsPerPixel > 0f)
        {
            var minPixels = Mathf.Min(minCellSizePixels, maxCellSizePixels);
            var maxPixels = Mathf.Max(minCellSizePixels, maxCellSizePixels);
            scale = Mathf.Clamp(
                scale,
                minPixels * worldUnitsPerPixel / baseCellSize,
                maxPixels * worldUnitsPerPixel / baseCellSize);
        }

        scale = Mathf.Min(scale, fitScale);
        scale = Mathf.Clamp(scale, 0.0001f, Mathf.Max(0.1f, maxUpscale));
        contentRoot.localScale = Vector3.one * scale;

        var usableCenter = (bottomLeft + topRight) * 0.5f;
        var scaledCenter = contentRoot.TransformPoint(boardCenterLocal);
        var targetWorld = contentRoot.position + (usableCenter - scaledCenter);
        contentRoot.position = new Vector3(targetWorld.x, targetWorld.y, contentRoot.position.z);

        pose.localPosition = contentRoot.localPosition;
        pose.localScale = contentRoot.localScale;
        return true;
    }

    private IEnumerator AnimateTo(FitPose target, float duration, Action<float> onProgress)
    {
        var startPosition = contentRoot.localPosition;
        var startScale = contentRoot.localScale;
        var safeDuration = Mathf.Max(0f, duration);

        if (safeDuration > 0f)
        {
            var elapsed = 0f;
            onProgress?.Invoke(0f);
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                var progress = Mathf.Clamp01(elapsed / safeDuration);
                var t = Mathf.SmoothStep(0f, 1f, progress);
                contentRoot.localPosition = Vector3.LerpUnclamped(startPosition, target.localPosition, t);
                contentRoot.localScale = Vector3.LerpUnclamped(startScale, target.localScale, t);
                onProgress?.Invoke(progress);
                yield return null;
            }
        }
        else
        {
            onProgress?.Invoke(1f);
        }

        ApplyAndComplete(target);
    }

    private void ApplyAndComplete(FitPose pose)
    {
        contentRoot.localPosition = pose.localPosition;
        contentRoot.localScale = pose.localScale;
        pinchZoom?.RefreshBoardFraming();
    }

    private float WorldDepth() =>
        Mathf.Abs(contentRoot.position.z - gameCamera.transform.position.z);

    private bool TryGetBoardBounds(Board board, out Bounds bounds)
    {
        bounds = default;
        var cells = board.BoardCells;
        if (cells == null || cells.Count == 0) return false;

        var found = false;
        foreach (var cell in cells)
        {
            if (cell == null) continue;
            if (!found) { bounds = new Bounds(cell.transform.position, Vector3.zero); found = true; }
            else bounds.Encapsulate(cell.transform.position);
        }
        if (!found) return false;

        var step = board.GetCellWorldSpacing();
        var halfX = step.x > 0f ? step.x * 0.5f : fallbackHalfCell;
        var halfY = step.y > 0f ? step.y * 0.5f : fallbackHalfCell;
        bounds.Expand(new Vector3(halfX * 2f, halfY * 2f, 0f));
        return true;
    }

    private void GetUsableScreenBand(out float bottom, out float top)
    {
        bottom = 0f;
        top = Screen.height;
        if (trayBackground != null)
        {
            trayBackground.GetWorldCorners(corners);
            bottom = Mathf.Clamp(UiToScreenY(trayBackground, corners[1]), 0f, Screen.height);
        }
        if (hudBackground != null)
        {
            hudBackground.GetWorldCorners(corners);
            top = Mathf.Clamp(UiToScreenY(hudBackground, corners[0]), 0f, Screen.height);
        }
    }

    private static float UiToScreenY(RectTransform rect, Vector3 point)
    {
        var canvas = rect.GetComponentInParent<Canvas>();
        var camera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.rootCanvas.worldCamera
            : null;
        return RectTransformUtility.WorldToScreenPoint(camera, point).y;
    }
}
