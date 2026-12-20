using System;
using System.Collections;
using UnityEngine;






public class BoardPinchZoom : MonoBehaviour
{
    public static BoardPinchZoom Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Current = null;
        IsDragging = false;
    }

    public event Action ZoomPerformed;

    [SerializeField] private Camera gameCamera;
    [SerializeField] private Board board;
    [SerializeField] private WandTargeting wandTargeting;
    [SerializeField] private float edgePadding = 0.5f;
    [SerializeField] private float minOrthoSize = 2f;
    [SerializeField] private float zoomSpeed = 0.01f;
    [SerializeField] private float dragThresholdPixels = 12f;
    [Tooltip("Khoảng kéo dư theo chiều dọc, tính theo tỷ lệ chiều cao vùng chơi. Cho phép kéo board vượt nhẹ qua HUD/tray.")]
    [SerializeField, Range(0f, 0.5f)] private float verticalPanMarginFraction = 0.1f;
    [Tooltip("Khoảng kéo dư theo chiều ngang, tính theo tỷ lệ chiều rộng vùng nhìn.")]
    [SerializeField, Range(0f, 0.5f)] private float horizontalPanMarginFraction = 0.1f;

    [Header("Fit lúc load (mọi level đều vừa khung, không tràn)")]
    [SerializeField] private bool fitOnStart = true;
    [SerializeField] private float fitMargin = 0.04f;
    [SerializeField] private float topReservedFraction = 0f;
    [SerializeField] private float bottomReservedFraction = 0f;
    [SerializeField] private RectTransform hudBackground;
    [SerializeField] private RectTransform trayBackground;

#if UNITY_EDITOR
    [SerializeField] private float editorScrollSpeed = 1f;
#endif


    public static bool IsDragging { get; private set; }
    public Camera GameCamera => gameCamera;
    public RectTransform HudBackground => hudBackground;
    public RectTransform TrayBackground => trayBackground;
    public float DefaultOrthoSize => defaultSize;

    private float designSize;
    private float defaultSize;
    private Vector3 homePos;
    private Vector3 designHomePos;

    private Bounds boardBounds;
    private bool boundsReady;

    private readonly Vector3[] uiCorners = new Vector3[4];

    private bool dragActive;
    private Vector2 dragStart;
    private Vector2 lastMousePos;
    private bool viewportTransitionActive;

    private void Awake()
    {
        Current = this;
        if (gameCamera == null)
        {
            enabled = false;
            Debug.LogError("BoardPinchZoom: gameCamera reference is required.", this);
            return;
        }
        designSize = gameCamera.orthographicSize;
        defaultSize = designSize;
        designHomePos = gameCamera.transform.position;
        homePos = designHomePos;
        IsDragging = false;
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    private IEnumerator LegacyStart()
    {
        if (!fitOnStart) yield break;


        var guard = 0;
        while ((board == null || board.BoardCells == null || board.BoardCells.Count == 0) && guard < 120)
        {
            guard++;
            yield return null;
        }



        yield return null;
        Canvas.ForceUpdateCanvases();
        FitToBoard();
    }


    private void FitToBoard()
    {
        EnsureBounds();
        if (!boundsReady) return;

        var sizeForHeight = boardBounds.extents.y;
        var sizeForWidth = boardBounds.extents.x / gameCamera.aspect;
        var fitSize = Mathf.Max(sizeForHeight, sizeForWidth) * (1f + fitMargin);
        var targetSize = Mathf.Max(fitSize, designSize);

        gameCamera.orthographicSize = targetSize;
        var topFrac = CurrentTopReservedFraction();
        var bottomFrac = CurrentBottomReservedFraction();
        var visibleCenterOffset = targetSize * (topFrac - bottomFrac);
        gameCamera.transform.position = new Vector3(
            boardBounds.center.x,
            boardBounds.center.y + visibleCenterOffset,
            gameCamera.transform.position.z);

        defaultSize = targetSize;
        homePos = gameCamera.transform.position;
    }

    public void PrepareForContentFit()
    {
        if (gameCamera == null) return;
        boundsReady = false;
        gameCamera.orthographicSize = designSize;
        gameCamera.transform.position = designHomePos;
        defaultSize = designSize;
        homePos = designHomePos;
    }

    public void RefreshBoardFraming()
    {
        if (gameCamera == null) return;
        boundsReady = false;
        EnsureBounds();
        gameCamera.orthographicSize = designSize;
        gameCamera.transform.position = designHomePos;
        defaultSize = designSize;
        homePos = designHomePos;
    }

    private void Update()
    {
        if (PopupBase.AnyOpen)
        {
            EndDrag();
            return;
        }

        if (viewportTransitionActive)
        {
            EndDrag();
            return;
        }

        if (TrayUnlockRowTutorial.TutorialActive)
        {
            EndDrag();
            return;
        }



        if (wandTargeting != null && wandTargeting.IsActive)
        {
            EndDrag();
            return;
        }

#if UNITY_EDITOR
        if (HandleEditorMouse()) return;
#endif
        if (TouchCompat.TouchCount >= 2) { Pinch(); EndDrag(); return; }

        if (TouchCompat.TouchCount == 1 && TouchCompat.TryGetTouch(0, out var touch))
        {
            if (touch.Phase == TouchPhase.Began) BeginDrag(touch.Position);
            else if (touch.Phase == TouchPhase.Ended || touch.Phase == TouchPhase.Canceled) EndDrag();
            else UpdateDrag(touch.Position, touch.Position - touch.DeltaPosition);
            return;
        }

        EndDrag();
    }

    public void SetViewportTransitionActive(bool active)
    {
        viewportTransitionActive = active;
        if (active) EndDrag();
    }

    private void Pinch()
    {
        if (!TouchCompat.TryGetTouch(0, out var t0) || !TouchCompat.TryGetTouch(1, out var t1)) return;
        var prevDist = ((t0.Position - t0.DeltaPosition) - (t1.Position - t1.DeltaPosition)).magnitude;
        var currDist = (t0.Position - t1.Position).magnitude;
        var delta = currDist - prevDist;
        if (Mathf.Approximately(delta, 0f)) return;
        ApplyZoom(-delta * zoomSpeed, (t0.Position + t1.Position) * 0.5f);
    }

    private void BeginDrag(Vector2 pos) { dragStart = pos; dragActive = true; IsDragging = false; }
    private void EndDrag() { dragActive = false; IsDragging = false; }

    private void UpdateDrag(Vector2 pos, Vector2 prevPos)
    {
        if (!dragActive) return;
        if (!CanPanBoard())
        {
            IsDragging = false;
            return;
        }

        if (!IsDragging && (pos - dragStart).magnitude > dragThresholdPixels) IsDragging = true;
        if (!IsDragging) return;

        var worldPrev = gameCamera.ScreenToWorldPoint(prevPos);
        var worldNow = gameCamera.ScreenToWorldPoint(pos);
        var p = gameCamera.transform.position + (worldPrev - worldNow);
        ClampToBoard(ref p);
        gameCamera.transform.position = p;
    }


    private void ApplyZoom(float sizeDelta, Vector2 screenAnchor)
    {
        var sizeBefore = gameCamera.orthographicSize;
        var worldBefore = gameCamera.ScreenToWorldPoint(screenAnchor);
        var minSize = Mathf.Min(minOrthoSize, defaultSize);
        var targetSize = Mathf.Clamp(gameCamera.orthographicSize + sizeDelta, minSize, defaultSize);
        gameCamera.orthographicSize = targetSize;

        var worldAfter = gameCamera.ScreenToWorldPoint(screenAnchor);
        var pos = gameCamera.transform.position + (worldBefore - worldAfter);



        if (targetSize >= defaultSize - 0.001f) pos = homePos;
        else if (CanPanBoard()) ClampToBoard(ref pos);
        else pos = homePos;
        gameCamera.transform.position = pos;

        if (Mathf.Abs(gameCamera.orthographicSize - sizeBefore) > 0.001f)
            ZoomPerformed?.Invoke();
    }


    private bool CanPanBoard()
    {
        EnsureBounds();
        if (!boundsReady)
            return gameCamera.orthographicSize < defaultSize - 0.001f;

        var halfHeight = gameCamera.orthographicSize;
        var visibleWidth = halfHeight * 2f * gameCamera.aspect;
        var usableHeightFraction = Mathf.Max(
            0.05f,
            1f - CurrentTopReservedFraction() - CurrentBottomReservedFraction());
        var visibleHeight = halfHeight * 2f * usableHeightFraction;
        const float tolerance = 0.01f;

        return boardBounds.size.x > visibleWidth + tolerance
            || boardBounds.size.y > visibleHeight + tolerance;
    }

    private void ClampToBoard(ref Vector3 pos)
    {
        EnsureBounds();
        var halfH = gameCamera.orthographicSize;
        var halfW = halfH * gameCamera.aspect;

        if (boundsReady)
        {
            var horizontalMargin = halfW * 2f * horizontalPanMarginFraction;
            var slackX = Mathf.Max(0f, boardBounds.extents.x - halfW) + horizontalMargin;
            pos.x = Mathf.Clamp(pos.x, homePos.x - slackX, homePos.x + slackX);





            var topFrac = CurrentTopReservedFraction();
            var botFrac = CurrentBottomReservedFraction();
            var usableHeight = halfH * 2f * Mathf.Max(0.05f, 1f - topFrac - botFrac);
            var panMargin = usableHeight * verticalPanMarginFraction;
            if (boardBounds.size.y <= usableHeight + 0.01f)
            {
                pos.y = Mathf.Clamp(pos.y, homePos.y - panMargin, homePos.y + panMargin);
            }
            else
            {
                var yA = boardBounds.min.y + halfH * (1f - 2f * botFrac);
                var yB = boardBounds.max.y - halfH * (1f - 2f * topFrac);
                pos.y = Mathf.Clamp(
                    pos.y,
                    Mathf.Min(yA, yB) - panMargin,
                    Mathf.Max(yA, yB) + panMargin);
            }
        }
        else
        {
            var dy = Mathf.Max(0f, defaultSize - gameCamera.orthographicSize);
            var dx = dy * gameCamera.aspect;
            pos.x = Mathf.Clamp(pos.x, homePos.x - dx, homePos.x + dx);
            pos.y = Mathf.Clamp(pos.y, homePos.y - dy, homePos.y + dy);
        }
        pos.z = homePos.z;
    }



    private float CurrentBottomReservedFraction()
    {
        if (trayBackground == null || Screen.height <= 0) return Mathf.Clamp01(bottomReservedFraction);
        trayBackground.GetWorldCorners(uiCorners);
        var topPixel = UiWorldToScreenY(trayBackground, uiCorners[1]);
        return Mathf.Clamp01(topPixel / Screen.height);
    }


    private float CurrentTopReservedFraction()
    {
        if (hudBackground == null || Screen.height <= 0) return Mathf.Clamp01(topReservedFraction);
        hudBackground.GetWorldCorners(uiCorners);
        var bottomPixel = UiWorldToScreenY(hudBackground, uiCorners[0]);
        return Mathf.Clamp01(1f - bottomPixel / Screen.height);
    }

    private static float UiWorldToScreenY(RectTransform rect, Vector3 worldPoint)
    {
        var canvas = rect.GetComponentInParent<Canvas>();
        var uiCamera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.rootCanvas.worldCamera
            : null;
        return RectTransformUtility.WorldToScreenPoint(uiCamera, worldPoint).y;
    }


    private void EnsureBounds()
    {
        if (boundsReady || board == null) return;
        var cells = board.BoardCells;
        if (cells == null || cells.Count == 0) return;

        var any = false;
        var b = new Bounds();
        foreach (var c in cells)
        {
            if (c == null) continue;
            var p = c.transform.position;
            if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
            else b.Encapsulate(p);
        }
        if (!any) return;

        var cellStep = board.GetCellWorldSpacing();
        var paddingX = cellStep.x > 0f ? cellStep.x * 0.5f : edgePadding;
        var paddingY = cellStep.y > 0f ? cellStep.y * 0.5f : edgePadding;
        b.Expand(new Vector3(paddingX * 2f, paddingY * 2f, 0f));
        boardBounds = b;
        boundsReady = true;
    }

    public void ResetZoom()
    {
        gameCamera.orthographicSize = defaultSize;
        gameCamera.transform.position = homePos;
    }

#if UNITY_EDITOR

    private bool HandleEditorMouse()
    {
        var scroll = Input.GetAxis("Mouse ScrollWheel");
        if (!Mathf.Approximately(scroll, 0f))
        {
            ApplyZoom(-scroll * editorScrollSpeed, Input.mousePosition);
            return true;
        }

        var mousePos = (Vector2)Input.mousePosition;
        if (Input.GetMouseButtonDown(0)) { BeginDrag(mousePos); lastMousePos = mousePos; return true; }
        if (Input.GetMouseButtonUp(0)) { EndDrag(); return true; }
        if (Input.GetMouseButton(0))
        {
            UpdateDrag(mousePos, lastMousePos);
            lastMousePos = mousePos;
            return true;
        }
        return false;
    }
#endif
}
