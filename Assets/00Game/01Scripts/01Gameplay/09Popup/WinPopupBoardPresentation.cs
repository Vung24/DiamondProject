using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class WinPopupBoardPresentation : MonoBehaviour
{
    [Header("Completed board fit")]
    [Tooltip("Optional explicit area for the completed board. When empty, the area is calculated between Well Done and the reward/Next UI.")]
    [SerializeField] private RectTransform completedBoardArea;
    [Tooltip("Gap from the board to popup UI, in Canvas reference pixels.")]
    [SerializeField, Min(0f)] private float completedBoardUiGap = 32f;
    [SerializeField, Range(0f, 0.2f)] private float completedBoardHorizontalMargin = 0.04f;
    [Tooltip("Prevents a small picture from becoming larger at the win screen; large pictures are still reduced to fit.")]
    [SerializeField] private bool completedBoardShrinkOnly = true;

    private Canvas popupCanvas;
    private Transform presentedBoardRoot;
    private Canvas raisedGameplayCoinCanvas;
    private RectTransform gameplayCoinRoot;
    private Transform gameplayCoinOriginalParent;
    private int gameplayCoinOriginalSiblingIndex;
    private Vector3 gameplayCoinOriginalLocalPosition;
    private Quaternion gameplayCoinOriginalLocalRotation;
    private Vector3 gameplayCoinOriginalLocalScale;
    private bool coinCanvasWasEnabled;
    private bool coinCanvasOverrodeSorting;
    private int coinCanvasSortingLayerId;
    private int coinCanvasSortingOrder;
    private bool presentationActive;
    private bool boardPoseSaved;
    private Vector3 boardOriginalLocalPosition;
    private Vector3 boardOriginalLocalScale;
    private readonly Vector3[] uiCorners = new Vector3[4];
    private readonly List<Canvas> hiddenGameplayCanvases = new List<Canvas>();
    private readonly List<RendererSortingState> boardRendererStates =
        new List<RendererSortingState>();

    public GameObject PresentedBoardObject =>
        presentedBoardRoot != null && presentedBoardRoot.gameObject.activeInHierarchy
            ? presentedBoardRoot.gameObject
            : null;

    public RectTransform GameplayCoinTarget { get; private set; }

    private readonly struct RendererSortingState
    {
        public readonly Renderer Renderer;
        public readonly int SortingLayerId;
        public readonly int SortingOrder;

        public RendererSortingState(Renderer renderer)
        {
            Renderer = renderer;
            SortingLayerId = renderer.sortingLayerID;
            SortingOrder = renderer.sortingOrder;
        }
    }

    public void Initialize(Canvas canvas)
    {
        popupCanvas = canvas != null ? canvas : GetComponent<Canvas>();
        BindPopupToGameplayCamera();
    }

    public void Prepare(
        RectTransform panel,
        GameObject topContent,
        GameObject rewardContent,
        GameObject rewardCoinContent,
        Button nextButton)
    {
        Restore();
        presentationActive = true;
        BindPopupToGameplayCamera();

        var builder = LevelBoardBuilder.Current;
        presentedBoardRoot = builder != null ? builder.BoardContentRoot : null;
        FitCompletedBoard(panel, topContent, rewardContent, rewardCoinContent, nextButton);
        RaiseGameplayCoin();
        HideGameplayCanvases();
        RaiseBoardRenderers();
    }

    public void Restore()
    {
        if (!presentationActive) return;
        presentationActive = false;

        foreach (var candidate in hiddenGameplayCanvases)
        {
            if (candidate != null) candidate.enabled = true;
        }
        hiddenGameplayCanvases.Clear();

        foreach (var state in boardRendererStates)
        {
            if (state.Renderer == null) continue;
            state.Renderer.sortingLayerID = state.SortingLayerId;
            state.Renderer.sortingOrder = state.SortingOrder;
        }
        boardRendererStates.Clear();

        if (boardPoseSaved && presentedBoardRoot != null)
        {
            presentedBoardRoot.localPosition = boardOriginalLocalPosition;
            presentedBoardRoot.localScale = boardOriginalLocalScale;
        }
        boardPoseSaved = false;

        RestoreGameplayCoin();
        GameplayCoinTarget = null;
        presentedBoardRoot = null;
    }

    private void OnDestroy() => Restore();

    private Camera BindPopupToGameplayCamera()
    {
        if (popupCanvas == null) popupCanvas = GetComponent<Canvas>();
        var gameCamera = LevelBoardBuilder.Current?.BoardPinchZoom?.GameCamera;
        if (gameCamera == null) gameCamera = Camera.main;
        if (popupCanvas == null || gameCamera == null) return gameCamera;

        popupCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        popupCanvas.worldCamera = gameCamera;
        return gameCamera;
    }

    private void RaiseGameplayCoin()
    {
        if (popupCanvas == null) return;

        foreach (var coinUi in CoinUI.Active)
        {
            if (coinUi == null || coinUi.transform.root == transform.root) continue;
            var coinRoot = coinUi.transform.parent as RectTransform;
            if (coinRoot == null || coinRoot.name != "Coin") continue;
            var coinCanvas = coinRoot.GetComponent<Canvas>();
            if (coinCanvas == null) continue;

            raisedGameplayCoinCanvas = coinCanvas;
            gameplayCoinRoot = coinRoot;
            GameplayCoinTarget = coinUi.AnimationTarget;
            coinCanvasWasEnabled = coinCanvas.enabled;
            coinCanvasOverrodeSorting = coinCanvas.overrideSorting;
            coinCanvasSortingLayerId = coinCanvas.sortingLayerID;
            coinCanvasSortingOrder = coinCanvas.sortingOrder;
            gameplayCoinOriginalParent = coinRoot.parent;
            gameplayCoinOriginalSiblingIndex = coinRoot.GetSiblingIndex();
            gameplayCoinOriginalLocalPosition = coinRoot.localPosition;
            gameplayCoinOriginalLocalRotation = coinRoot.localRotation;
            gameplayCoinOriginalLocalScale = coinRoot.localScale;

            var targetScreen = GameplayCoinTarget != null
                ? RectTransformUtility.WorldToScreenPoint(
                    CanvasCamera(GameplayCoinTarget), GameplayCoinTarget.position)
                : RectTransformUtility.WorldToScreenPoint(CanvasCamera(coinRoot), coinRoot.position);

            coinRoot.SetParent(transform, true);
            MoveCoinTargetToScreenPoint(targetScreen);
            coinCanvas.enabled = true;
            coinCanvas.overrideSorting = true;
            coinCanvas.sortingLayerID = popupCanvas.sortingLayerID;
            coinCanvas.sortingOrder = popupCanvas.sortingOrder + 1;
            return;
        }
    }

    private void MoveCoinTargetToScreenPoint(Vector2 targetScreen)
    {
        if (gameplayCoinRoot == null || popupCanvas == null) return;
        var movingTarget = GameplayCoinTarget != null ? GameplayCoinTarget : gameplayCoinRoot;
        var popupCamera = popupCanvas.worldCamera;
        var currentTargetScreen = RectTransformUtility.WorldToScreenPoint(
            popupCamera, movingTarget.position);
        var rootScreen = RectTransformUtility.WorldToScreenPoint(
            popupCamera, gameplayCoinRoot.position);
        var desiredRootScreen = rootScreen + (targetScreen - currentTargetScreen);

        if (transform is RectTransform popupRect &&
            RectTransformUtility.ScreenPointToWorldPointInRectangle(
                popupRect, desiredRootScreen, popupCamera, out var worldPoint))
            gameplayCoinRoot.position = worldPoint;
    }

    private void RestoreGameplayCoin()
    {
        if (raisedGameplayCoinCanvas == null) return;
        if (gameplayCoinOriginalParent != null && gameplayCoinRoot != null)
        {
            gameplayCoinRoot.SetParent(gameplayCoinOriginalParent, false);
            gameplayCoinRoot.localPosition = gameplayCoinOriginalLocalPosition;
            gameplayCoinRoot.localRotation = gameplayCoinOriginalLocalRotation;
            gameplayCoinRoot.localScale = gameplayCoinOriginalLocalScale;
            gameplayCoinRoot.SetSiblingIndex(gameplayCoinOriginalSiblingIndex);
        }

        raisedGameplayCoinCanvas.enabled = coinCanvasWasEnabled;
        raisedGameplayCoinCanvas.overrideSorting = coinCanvasOverrodeSorting;
        raisedGameplayCoinCanvas.sortingLayerID = coinCanvasSortingLayerId;
        raisedGameplayCoinCanvas.sortingOrder = coinCanvasSortingOrder;
        raisedGameplayCoinCanvas = null;
        gameplayCoinRoot = null;
        gameplayCoinOriginalParent = null;
    }

    private void HideGameplayCanvases()
    {
        hiddenGameplayCanvases.Clear();
        var popupScene = gameObject.scene;
        var canvases = FindObjectsByType<Canvas>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        foreach (var candidate in canvases)
        {
            if (candidate == null || !candidate.enabled || candidate.gameObject.scene != popupScene)
                continue;
            if (candidate.transform == transform || candidate.transform.IsChildOf(transform))
                continue;
            if (candidate == raisedGameplayCoinCanvas) continue;
            hiddenGameplayCanvases.Add(candidate);
            candidate.enabled = false;
        }
    }

    private void RaiseBoardRenderers()
    {
        boardRendererStates.Clear();
        if (presentedBoardRoot == null) return;
        var renderers = presentedBoardRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        var targetLayerId = popupCanvas != null ? popupCanvas.sortingLayerID : 0;
        var targetTopOrder = popupCanvas != null ? popupCanvas.sortingOrder - 1 : 999;
        var currentTopOrder = int.MinValue;
        foreach (var boardRenderer in renderers)
        {
            if (boardRenderer != null)
                currentTopOrder = Mathf.Max(currentTopOrder, boardRenderer.sortingOrder);
        }
        if (currentTopOrder == int.MinValue) return;

        var orderOffset = targetTopOrder - currentTopOrder;
        foreach (var boardRenderer in renderers)
        {
            if (boardRenderer == null) continue;
            boardRendererStates.Add(new RendererSortingState(boardRenderer));
            boardRenderer.sortingLayerID = targetLayerId;
            boardRenderer.sortingOrder += orderOffset;
        }
    }

    private void FitCompletedBoard(
        RectTransform panel,
        GameObject topContent,
        GameObject rewardContent,
        GameObject rewardCoinContent,
        Button nextButton)
    {
        if (presentedBoardRoot == null) return;
        var gameCamera = BindPopupToGameplayCamera();
        if (gameCamera == null ||
            !TryGetPresentedBoardBounds(out var boardBounds) ||
            !TryGetCompletedBoardScreenArea(
                panel, topContent, rewardContent, rewardCoinContent, nextButton, out var screenArea) ||
            !TryProjectBounds(gameCamera, boardBounds, out var boardScreenRect))
            return;

        if (boardScreenRect.width <= 0.01f || boardScreenRect.height <= 0.01f ||
            screenArea.width <= 0.01f || screenArea.height <= 0.01f)
            return;

        var scaleFactor = Mathf.Min(
            screenArea.width / boardScreenRect.width,
            screenArea.height / boardScreenRect.height);
        if (completedBoardShrinkOnly) scaleFactor = Mathf.Min(1f, scaleFactor);
        scaleFactor = Mathf.Max(0.0001f, scaleFactor);

        boardOriginalLocalPosition = presentedBoardRoot.localPosition;
        boardOriginalLocalScale = presentedBoardRoot.localScale;
        boardPoseSaved = true;

        var boardCenterLocal = presentedBoardRoot.InverseTransformPoint(boardBounds.center);
        presentedBoardRoot.localScale = boardOriginalLocalScale * scaleFactor;
        var scaledBoardCenter = presentedBoardRoot.TransformPoint(boardCenterLocal);
        var depth = gameCamera.WorldToScreenPoint(scaledBoardCenter).z;
        var targetCenter = gameCamera.ScreenToWorldPoint(new Vector3(
            screenArea.center.x, screenArea.center.y, depth));
        presentedBoardRoot.position += targetCenter - scaledBoardCenter;
    }

    private bool TryGetPresentedBoardBounds(out Bounds bounds)
    {
        bounds = default;
        var found = false;
        var renderers = presentedBoardRoot.GetComponentsInChildren<Renderer>(true);
        foreach (var boardRenderer in renderers)
        {
            if (boardRenderer == null || !boardRenderer.enabled ||
                !boardRenderer.gameObject.activeInHierarchy)
                continue;
            if (!found) { bounds = boardRenderer.bounds; found = true; }
            else bounds.Encapsulate(boardRenderer.bounds);
        }
        return found;
    }

    private bool TryGetCompletedBoardScreenArea(
        RectTransform panel,
        GameObject topContent,
        GameObject rewardContent,
        GameObject rewardCoinContent,
        Button nextButton,
        out Rect area)
    {
        var safeArea = Screen.safeArea;
        var canvasScale = popupCanvas != null
            ? Mathf.Max(0.0001f, popupCanvas.rootCanvas.scaleFactor)
            : 1f;
        var gap = completedBoardUiGap * canvasScale;
        var panelScale = panel != null ? panel.localScale : Vector3.one;
        if (panel != null) panel.localScale = Vector3.one;
        Canvas.ForceUpdateCanvases();

        var success = false;
        try
        {
            if (completedBoardArea != null &&
                TryGetScreenRect(completedBoardArea, out var explicitArea))
            {
                area = Intersect(explicitArea, safeArea);
                success = area.width > 0.01f && area.height > 0.01f;
                return success;
            }

            var horizontalMargin = safeArea.width * completedBoardHorizontalMargin;
            var left = safeArea.xMin + horizontalMargin;
            var right = safeArea.xMax - horizontalMargin;
            var bottom = safeArea.yMin + gap;
            var top = safeArea.yMax - gap;

            if (topContent != null &&
                TryGetScreenRect(topContent.transform as RectTransform, out var topUi))
                top = Mathf.Min(top, topUi.yMin - gap);

            bottom = Mathf.Max(bottom, GetBottomUiTop(rewardContent, gap));
            bottom = Mathf.Max(bottom, GetBottomUiTop(rewardCoinContent, gap));
            bottom = Mathf.Max(bottom, GetBottomUiTop(
                nextButton != null ? nextButton.gameObject : null, gap));
            area = Rect.MinMaxRect(left, bottom, right, top);
            success = area.width > 0.01f && area.height > 0.01f;
            return success;
        }
        finally
        {
            if (panel != null) panel.localScale = panelScale;
            if (!success) area = default;
        }
    }

    private float GetBottomUiTop(GameObject content, float gap)
    {
        if (content == null ||
            !TryGetScreenRect(content.transform as RectTransform, out var rect))
            return float.MinValue;
        return rect.yMax + gap;
    }

    private bool TryGetScreenRect(RectTransform rect, out Rect screenRect)
    {
        screenRect = default;
        if (rect == null) return false;
        rect.GetWorldCorners(uiCorners);
        var camera = CanvasCamera(rect);
        var min = RectTransformUtility.WorldToScreenPoint(camera, uiCorners[0]);
        var max = min;
        for (var i = 1; i < uiCorners.Length; i++)
        {
            var point = RectTransformUtility.WorldToScreenPoint(camera, uiCorners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        screenRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    private static Camera CanvasCamera(RectTransform rect)
    {
        var canvas = rect != null ? rect.GetComponentInParent<Canvas>() : null;
        var root = canvas != null ? canvas.rootCanvas : null;
        return root != null && root.renderMode != RenderMode.ScreenSpaceOverlay
            ? root.worldCamera
            : null;
    }

    private static bool TryProjectBounds(Camera camera, Bounds bounds, out Rect rect)
    {
        rect = default;
        var min = bounds.min;
        var max = bounds.max;
        var screenMin = new Vector2(float.MaxValue, float.MaxValue);
        var screenMax = new Vector2(float.MinValue, float.MinValue);
        for (var x = 0; x < 2; x++)
        for (var y = 0; y < 2; y++)
        for (var z = 0; z < 2; z++)
        {
            var world = new Vector3(
                x == 0 ? min.x : max.x,
                y == 0 ? min.y : max.y,
                z == 0 ? min.z : max.z);
            var screen = camera.WorldToScreenPoint(world);
            if (screen.z <= 0f) return false;
            screenMin = Vector2.Min(screenMin, screen);
            screenMax = Vector2.Max(screenMax, screen);
        }
        rect = Rect.MinMaxRect(screenMin.x, screenMin.y, screenMax.x, screenMax.y);
        return true;
    }

    private static Rect Intersect(Rect a, Rect b)
    {
        return Rect.MinMaxRect(
            Mathf.Max(a.xMin, b.xMin),
            Mathf.Max(a.yMin, b.yMin),
            Mathf.Min(a.xMax, b.xMax),
            Mathf.Min(a.yMax, b.yMax));
    }
}
