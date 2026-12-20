using System.Collections.Generic;
using DongA.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

public partial class BoardManager : MonoBehaviour
{
    [SerializeField] private Board board;
    [SerializeField] private Camera gameCamera;
    [SerializeField] private Tilemap boardTilemap;
    [Tooltip("Khi Wand đang nhắm vùng, bỏ qua tap để không chọn gem.")]
    [SerializeField] private WandTargeting wandTargeting;
    [Tooltip("Bán kính snap khi đặt (theo số ô) — cho phép tap lệch vẫn fill vào board.")]
    [SerializeField] private float placementToleranceCells = 1.5f;
    [Tooltip("Khi tap trúng gem đã khoá: bán kính (theo SỐ Ô lưới) tìm ô lân cận để đặt, thay vì huỷ selection.")]
    [SerializeField] private int lockedTapSearchCells = 2;
    [Tooltip("Bán kính nhận tap của tray (theo SỐ slot) — tap lệch ~1-2 slot vẫn đưa item vào tray.")]
    [SerializeField] private float trayTapToleranceSlots = 1.5f;
    [Tooltip("Phần vùng chạm nới thêm quanh mỗi item tray (theo kích thước slot).")]
    [SerializeField, Min(0f)] private float traySelectTouchPaddingSlots = 0.5f;

    [Tooltip("Di chuyển dưới ngưỡng (pixel) khi thả thì coi là tap chọn gem; hơn nữa coi là kéo board.")]
    [SerializeField] private float tapMaxMovePixels = 20f;

    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    private Vector2 pressStartPos;
    private bool pressActive;
    private bool pressMovedTooFar;

    private Camera ActiveCamera => gameCamera != null ? gameCamera : Camera.main;

    private void OnEnable()
    {
        GameEvents.OnPlayerStarted += HandlePlayerStarted;
    }

    private void OnDisable()
    {
        GameEvents.OnPlayerStarted -= HandlePlayerStarted;
    }

    private void HandlePlayerStarted()
    {
        playerStarted = true;
    }

    private void Update()
    {
        if (IsInputBlocked()) { pressActive = false; return; }
        if (!TryGetTapRelease(out var screenPos)) return;
        if (IsPointerOverInteractiveUI(screenPos)) return;

        if (board == null) return;
        var cam = ActiveCamera;
        if (cam == null) return;
        var worldPos = (Vector2)cam.ScreenToWorldPoint(screenPos);

        var boardItemAtTap = ResolveItemAt(worldPos);
        if (!board.HasSelection
            && boardItemAtTap == null
            && board.SelectTrayGemNearScreenPoint(screenPos, traySelectTouchPaddingSlots))
        {
            NotifyPlayerStarted();
            PublishHintTap(HintTapKind.ValidAction, null, null);
            return;
        }

        ProcessTap(worldPos, screenPos);
    }

    private bool IsInputBlocked()
    {
        if (TrayUnlockRowTutorial.TutorialActive) return true;
        if (BoosterUnlockManager.TutorialActive && !BoosterUnlockManager.AllowBoardInput) return true;
        if (TouchCompat.TouchCount >= 2) return true;
        if (PopupBase.AnyOpen) return true;
        if (ShopPanel.AnyOverlayOpen) return true;
        if (InteractionLock.IsInputLocked) return true;
        if (wandTargeting != null && wandTargeting.IsActive) return true;
        return false;
    }

    private void ProcessTap(Vector2 worldPos, Vector2 screenPos)
    {
        var lockedHit = ResolveLockedBoardItemAt(worldPos);
        var tapItem = lockedHit ?? ResolveItemAt(worldPos);
        var tapCell = ResolveBoardCellAt(worldPos, tapItem);

        if (board.HasSelection && TryHandlePlacementTap(worldPos, screenPos, tapCell, tapItem, lockedHit))
            return;

        TrySelectGemAt(worldPos, tapCell, tapItem);
    }

    private Item ResolveItemAt(Vector2 worldPos)
    {
        foreach (var hit in Physics2D.OverlapPointAll(worldPos))
        {
            var item = ResolveHitItem(hit) ?? hit.GetComponent<BoardCell>()?.OccupyingItem;
            if (item == null || item.CurrentTrayCell != null || item.IsFlying) continue;
            return item;
        }

        if (board != null
            && board.TryGetCellAtWorldPosition(worldPos, out var cell, ToleranceFor(0.65f))
            && cell != null)
        {
            var item = cell.OccupyingItem;
            if (item != null && item.CurrentTrayCell == null && !item.IsFlying)
                return item;
        }

        return null;
    }

    private void TrySelectGemAt(Vector2 worldPos, BoardCell tappedCell, Item tappedItem)
    {
        var pick = PickSelectableAt(worldPos, out var sawLocked, out var sawSelected);

        if (pick == null
            && tappedItem != null
            && tappedItem.CurrentTrayCell == null
            && !tappedItem.IsFlying)
        {
            if (tappedItem.IsLockedInBoard)
                sawLocked = true;
            else if (tappedItem.IsSelected)
                sawSelected = true;
            else
                pick = tappedItem;
        }

        if (pick != null)
        {
            if (board.SelectGem(pick))
            {
                NotifyPlayerStarted();
                PublishHintTap(HintTapKind.ValidAction, pick.CurrentCell, pick);
            }
            return;
        }


        if (sawSelected && board.HasSelection)
        {
            board.CancelSelectionByUser();
            PublishHintTap(HintTapKind.ValidAction, tappedCell, tappedItem);
            return;
        }
        if (sawLocked && board.HasSelection)
        {
            PublishHintTap(ClassifyHintTap(tappedCell, tappedItem), tappedCell, tappedItem);
            return;
        }

        if (!board.HasSelection && board.SelectGemAtWorldPosition(worldPos))
        {
            NotifyPlayerStarted();
            PublishHintTap(HintTapKind.ValidAction, tappedCell, tappedItem);
            return;
        }

        PublishHintTap(ClassifyHintTap(tappedCell, tappedItem), tappedCell, tappedItem);
    }



    private bool playerStarted;
    private void NotifyPlayerStarted()
    {
        if (playerStarted) return;
        playerStarted = true;
        GameEvents.RaisePlayerStarted();
    }



    private Item PickSelectableAt(Vector2 worldPos, out bool sawLocked, out bool sawSelected)
    {
        sawLocked = false;
        sawSelected = false;
        Item best = null;
        var bestDist = float.MaxValue;
        foreach (var hit in Physics2D.OverlapPointAll(worldPos))
        {
            var item = ResolveHitItem(hit) ?? hit.GetComponent<BoardCell>()?.OccupyingItem;
            if (item == null || item.CurrentTrayCell != null || item.IsFlying) continue;
            if (item.IsLockedInBoard) { sawLocked = true; continue; }
            if (item.IsSelected) { sawSelected = true; continue; }
            var dist = ((Vector2)item.transform.position - worldPos).sqrMagnitude;
            if (dist < bestDist) { bestDist = dist; best = item; }
        }
        return best;
    }

    private float ToleranceFor(float cells)
    {
        if (boardTilemap != null)
        {
            var step = Vector2.Distance(
                boardTilemap.GetCellCenterWorld(Vector3Int.zero),
                boardTilemap.GetCellCenterWorld(new Vector3Int(1, 0, 0)));
            if (step > 0.0001f) return step * cells;
        }
        return cells;
    }

    private static bool IsPointerOverInteractiveUI(Vector2 screenPos)
    {
        var es = EventSystem.current;
        if (es == null) return false;

        var data = new PointerEventData(es) { position = screenPos };
        uiHits.Clear();
        es.RaycastAll(data, uiHits);

        foreach (var hit in uiHits)
        {
            if (hit.gameObject == null) continue;
            if (hit.gameObject.GetComponentInParent<TraySlotView>() != null) return true;
            if (hit.gameObject.GetComponentInParent<Selectable>() != null) return true;
        }
        return false;
    }

    private static Item ResolveHitItem(Component hit)
    {
        if (hit == null) return null;
        return ResolvePreferred(hit.GetComponents<Item>())
            ?? ResolvePreferred(hit.GetComponentsInParent<Item>());
    }

    private static Item ResolvePreferred(Item[] items)
    {
        if (items == null || items.Length == 0) return null;
        foreach (var item in items)
            if (item != null && item.GetType() != typeof(Item)) return item;
        foreach (var item in items)
            if (item != null) return item;
        return null;
    }



    private bool TryGetTapRelease(out Vector2 screenPos)
    {
        screenPos = default;

        if (TouchCompat.TouchCount > 0 && TouchCompat.TryGetTouch(0, out var touch))
        {
            switch (touch.Phase)
            {
                case TouchPhase.Began:
                    pressStartPos = touch.Position;
                    pressActive = true;
                    pressMovedTooFar = false;
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    if (pressActive && (touch.Position - pressStartPos).magnitude > tapMaxMovePixels) pressMovedTooFar = true;
                    break;
                case TouchPhase.Ended:
                    var tap = pressActive && !pressMovedTooFar && !BoardPinchZoom.IsDragging;
                    pressActive = false;
                    if (tap) { screenPos = touch.Position; return true; }
                    break;
                case TouchPhase.Canceled:
                    pressActive = false;
                    break;
            }
            return false;
        }

        if (Input.GetMouseButtonDown(0))
        {
            pressStartPos = Input.mousePosition;
            pressActive = true;
            pressMovedTooFar = false;
        }
        else if (pressActive && Input.GetMouseButton(0))
        {
            if (((Vector2)Input.mousePosition - pressStartPos).magnitude > tapMaxMovePixels) pressMovedTooFar = true;
        }
        else if (Input.GetMouseButtonUp(0))
        {
            var tap = pressActive && !pressMovedTooFar && !BoardPinchZoom.IsDragging;
            pressActive = false;
            if (tap) { screenPos = Input.mousePosition; return true; }
        }
        return false;
    }
}
