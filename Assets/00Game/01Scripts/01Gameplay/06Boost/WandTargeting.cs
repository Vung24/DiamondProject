using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WandTargeting : MonoBehaviour
{
    private const float CandyScale = 0.5f;
    private const float CandyFrameVisibleRatio = 0.8f;

    [SerializeField] private Board board;
    [SerializeField] private Camera gameCamera;
    [SerializeField] private SpriteRenderer highlight;
    [Header("Booster Candy")]
    [Tooltip("Candy nằm giữa vùng khi kéo. Nếu bỏ trống sẽ tự tìm Animator trong object con.")]
    [SerializeField] private Animator boosterCandy;
    [Tooltip("Khung vuông biểu diễn vùng Wand. Nếu bỏ trống sẽ tự tìm object Magic_Frame.")]
    [SerializeField] private SpriteRenderer candyRegionFrame;

    public bool IsActive { get; private set; }

    private int regionW, regionH;
    private Action<List<BoardCell>> onConfirm;
    private List<BoardCell> current = new List<BoardCell>();
    private RectInt currentRect;
    private bool pressedSinceBegin;
    private bool draggingOutsideBoard;
    private Vector2 outsideDragOffset;
    private bool isConfirming;
    private bool effectLockHeld;
    private Coroutine confirmRoutine;

    private static readonly int CandyIdleState = Animator.StringToHash("DM_Booster_Candy_Idle");
    private static readonly int CandyBoostState = Animator.StringToHash("DM_Booster_Candy");

    private Camera Cam => gameCamera != null ? gameCamera : Camera.main;

    private void Awake()
    {
        if (boosterCandy == null)
            boosterCandy = GetComponentInChildren<Animator>(true);
        ResolveCandyRegionFrame();
        ApplyCandyScale();
        if (highlight != null) highlight.enabled = false;
        SetCandyVisible(false);
    }

    public void Begin(int w, int h, Action<List<BoardCell>> confirm)
    {
        if (board == null) return;
        regionW = Mathf.Max(1, w);
        regionH = Mathf.Max(1, h);
        onConfirm = confirm;
        pressedSinceBegin = false;
        draggingOutsideBoard = false;
        outsideDragOffset = Vector2.zero;
        isConfirming = false;
        IsActive = true;
        if (highlight != null) highlight.enabled = true;
        ShowCandyIdle();
        UpdateRegion(board.GetBoardCenterCoordinate());
    }

    public void Cancel()
    {
        if (confirmRoutine != null)
        {
            StopCoroutine(confirmRoutine);
            confirmRoutine = null;
        }
        ReleaseEffectLock();
        isConfirming = false;
        IsActive = false;
        pressedSinceBegin = false;
        draggingOutsideBoard = false;
        outsideDragOffset = Vector2.zero;
        onConfirm = null;
        if (highlight != null) highlight.enabled = false;
        SetCandyVisible(false);
    }

    private void OnDisable() => Cancel();

    private void Update()
    {
        if (!IsActive || isConfirming) return;
        if (PopupBase.AnyOpen)
        {
            pressedSinceBegin = false;
            return;
        }

        var cam = Cam;
        if (cam == null) return;

        if (!GetPointer(out var screen, out var phase)) return;

        if (phase == PointerPhase.Cancelled)
        {
            Cancel();
        }
        else if (phase != PointerPhase.Up)
        {
            pressedSinceBegin = true;
            var world = (Vector2)cam.ScreenToWorldPoint(screen);
            if (TryGetBoardCoord(world, out var coord))
            {
                draggingOutsideBoard = false;
                UpdateRegion(coord);
            }
            else
            {
                PositionOutsideBoard(world);
            }
        }
        else if (pressedSinceBegin)
        {
            var releaseWorld = (Vector2)cam.ScreenToWorldPoint(screen);
            if (TryGetBoardCoord(releaseWorld, out var releaseCoord))
            {
                UpdateRegion(releaseCoord);
                Confirm();
            }
            else
            {
                Cancel();
            }
        }
    }


    private void PositionOutsideBoard(Vector2 world)
    {
        if (!draggingOutsideBoard)
        {
            outsideDragOffset = (Vector2)transform.position - world;
            draggingOutsideBoard = true;
        }

        var target = world + outsideDragOffset;
        var position = transform.position;
        transform.position = new Vector3(target.x, target.y, position.z);
        if (highlight != null) highlight.enabled = false;
    }




    private bool TryGetBoardCoord(Vector2 world, out Vector2Int coord)
    {
        coord = default;
        var step = board.GetCellWorldSpacing();
        var halfWidth = Mathf.Abs(step.x) * 0.5f;
        var halfHeight = Mathf.Abs(step.y) * 0.5f;
        BoardCell closest = null;
        var closestSqr = float.MaxValue;

        foreach (var cell in board.BoardCells)
        {
            if (cell == null) continue;

            var center = (Vector2)cell.transform.position;
            var delta = world - center;
            if (Mathf.Abs(delta.x) > halfWidth || Mathf.Abs(delta.y) > halfHeight)
                continue;

            var sqr = delta.sqrMagnitude;
            if (sqr >= closestSqr) continue;
            closest = cell;
            closestSqr = sqr;
        }

        if (closest == null) return false;
        coord = new Vector2Int(closest.BoardX, closest.BoardY);
        return true;
    }

    private void UpdateRegion(Vector2Int center)
    {
        current = board.GetRegionCells(center, regionW, regionH, out currentRect);
        if (highlight != null) highlight.enabled = true;
        PositionTarget(current, currentRect);
    }

    private void Confirm()
    {
        if (isConfirming) return;
        isConfirming = true;
        pressedSinceBegin = false;
        if (highlight != null) highlight.enabled = false;

        InteractionLock.AcquireInput();
        effectLockHeld = true;
        confirmRoutine = StartCoroutine(PlayCandyThenConfirm());
    }

    private IEnumerator PlayCandyThenConfirm()
    {
        if (boosterCandy != null && boosterCandy.HasState(0, CandyBoostState))
        {
            boosterCandy.Play(CandyBoostState, 0, 0f);
            boosterCandy.Update(0f);



            while (boosterCandy != null && boosterCandy.gameObject.activeInHierarchy)
            {
                var state = boosterCandy.GetCurrentAnimatorStateInfo(0);
                if (state.shortNameHash == CandyBoostState && state.normalizedTime >= 1f)
                    break;
                yield return null;
            }
        }

        var region = current;
        var cb = onConfirm;

        confirmRoutine = null;
        isConfirming = false;
        IsActive = false;
        onConfirm = null;
        SetCandyVisible(false);

        try
        {
            cb?.Invoke(region);
        }
        finally
        {
            ReleaseEffectLock();
        }
    }

    private void ShowCandyIdle()
    {
        if (boosterCandy == null) return;
        SetCandyVisible(true);
        boosterCandy.Rebind();
        if (boosterCandy.HasState(0, CandyIdleState))
        {
            boosterCandy.Play(CandyIdleState, 0, 0f);
            boosterCandy.Update(0f);
        }
    }

    private void SetCandyVisible(bool visible)
    {
        if (boosterCandy != null && boosterCandy.gameObject.activeSelf != visible)
            boosterCandy.gameObject.SetActive(visible);
    }

    private void ReleaseEffectLock()
    {
        if (!effectLockHeld) return;
        effectLockHeld = false;
        InteractionLock.ReleaseInput();
    }


    private void PositionTarget(List<BoardCell> region, RectInt regionRect)
    {
        if (region == null || region.Count == 0 || regionRect.width <= 0 || regionRect.height <= 0) return;

        var step = board.GetCellWorldSpacing();
        var anchor = region[0];
        var centerCoord = new Vector2(
            regionRect.xMin + (regionRect.width - 1) * 0.5f,
            regionRect.yMin + (regionRect.height - 1) * 0.5f);
        var center = (Vector2)anchor.transform.position + new Vector2(
            (centerCoord.x - anchor.BoardX) * step.x,
            (centerCoord.y - anchor.BoardY) * step.y);



        var t = transform;
        t.position = new Vector3(center.x, center.y, t.position.z);
        FitCandyToRegion(step, regionRect);
    }

    private void FitCandyToRegion(Vector2 cellStep, RectInt regionRect)
    {
        if (boosterCandy == null) return;

        ResolveCandyRegionFrame();
        if (candyRegionFrame == null || candyRegionFrame.sprite == null)
        {
            ApplyCandyScale();
            return;
        }

        var candyTransform = boosterCandy.transform;

        candyTransform.localScale = Vector3.one;
        var authoredSize = candyRegionFrame.bounds.size;
        if (authoredSize.x <= Mathf.Epsilon || authoredSize.y <= Mathf.Epsilon)
        {
            ApplyCandyScale();
            return;
        }

        var targetWidth = Mathf.Abs(cellStep.x) * regionRect.width;
        var targetHeight = Mathf.Abs(cellStep.y) * regionRect.height;
        var scaleX = targetWidth / (authoredSize.x * CandyFrameVisibleRatio);
        var scaleY = targetHeight / (authoredSize.y * CandyFrameVisibleRatio);
        candyTransform.localScale = new Vector3(scaleX, scaleY, Mathf.Min(scaleX, scaleY));
    }

    private void ResolveCandyRegionFrame()
    {
        if (candyRegionFrame != null || boosterCandy == null) return;

        var renderers = boosterCandy.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var renderer in renderers)
        {
            if (renderer.name != "Magic_Frame") continue;
            candyRegionFrame = renderer;
            break;
        }
    }

    private void ApplyCandyScale()
    {
        if (boosterCandy == null) return;
        boosterCandy.transform.localScale = Vector3.one * CandyScale;
    }

    private enum PointerPhase { Down, Held, Up, Cancelled }

    private static bool GetPointer(out Vector2 pos, out PointerPhase phase)
    {
        if (TouchCompat.TouchCount > 0 && TouchCompat.TryGetTouch(0, out var touch))
        {
            pos = touch.Position;
            phase = touch.Phase == TouchPhase.Began ? PointerPhase.Down
                : touch.Phase == TouchPhase.Canceled ? PointerPhase.Cancelled
                : touch.Phase == TouchPhase.Ended ? PointerPhase.Up
                : PointerPhase.Held;
            return true;
        }
        if (Input.GetMouseButtonDown(0)) { pos = Input.mousePosition; phase = PointerPhase.Down; return true; }
        if (Input.GetMouseButton(0)) { pos = Input.mousePosition; phase = PointerPhase.Held; return true; }
        if (Input.GetMouseButtonUp(0)) { pos = Input.mousePosition; phase = PointerPhase.Up; return true; }
        pos = default; phase = PointerPhase.Up; return false;
    }
}
