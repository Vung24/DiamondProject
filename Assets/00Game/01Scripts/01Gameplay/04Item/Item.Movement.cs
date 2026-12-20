using System;
using UnityEngine;

public partial class Item
{
    private bool boardFlyLockHeld;
    private Action trayFlightStartCallback;
    private Action trayFlightLandCallback;
    private Action incomingTrayFlightLandCallback;

    public void MoveToCell(
        BoardCell targetCell,
        bool lockInBoard,
        float delay = 0f,
        float flyDurationScale = 1f,
        Action onDescentMidpoint = null,
        bool playLockFeedback = true)
    {
        if (targetCell == null) return;

        var fromBoard = CurrentCell != null;
        var fromSlot = CurrentTrayCell;
        var renderer = primaryRenderer;
        var sourceSprite = renderer != null ? renderer.sprite : null;
        var sourceColor = renderer != null ? renderer.color : Color.white;
        var trayFly = TrayFlyController.GetInstance();
        var trayStartPose = fromSlot != null && trayFly != null
            ? trayFly.CaptureSlotVisual(fromSlot.transform as RectTransform)
            : default;

        DetachFromCurrent();
        targetCell.Place(this);
        BindBoard(targetCell.Board);
        CurrentCell = targetCell;
        CurrentTrayCell = null;
        IsLockedInBoard = lockInBoard;
        liftItem?.CancelLift();

        if (lockInBoard)
            SetSelected(false);

        if (fromBoard)
        {
            SetWorldRendererVisible(true);
            PlayFlyTo(
                targetCell.transform,
                delay,
                targetCell,
                lockInBoard && playLockFeedback,
                flyDurationScale,
                onDescentMidpoint);
            RefreshSprite();
        }
        else if (fromSlot != null && trayFly != null && renderer != null)
        {
            AttachTo(targetCell.transform);
            SetWorldRendererVisible(false);
            RefreshSprite();
            SetFlying(true);
            InteractionLock.Acquire();
            var completion = new BoardFlightCompletion(
                this,
                targetCell,
                lockInBoard && playLockFeedback);
            trayFly.FlySlotToWorld(
                sourceSprite != null ? sourceSprite : renderer.sprite,
                sourceColor,
                fromSlot.transform as RectTransform,
                trayStartPose,
                targetCell.transform,
                renderer.bounds.size.y,
                FlySpeed() / Mathf.Max(0.01f, flyDurationScale),
                delay,
                completion.CompleteTrayToBoardFlight,
                onDescentMidpoint);
        }
        else
        {
            SetWorldRendererVisible(true);
            AttachTo(targetCell.transform);
            RefreshSprite();
            onDescentMidpoint?.Invoke();
            if (lockInBoard && playLockFeedback) PlayLockFeedback(targetCell);
        }
    }

    public void MoveToTray(TrayCell targetCell, float delay = 0f)
    {
        if (targetCell == null) return;

        var fromSlot = CurrentTrayCell;
        var renderer = primaryRenderer;
        var sourceSprite = renderer != null ? renderer.sprite : null;
        var sourceColor = renderer != null ? renderer.color : Color.white;
        var startBounds = renderer != null ? renderer.bounds : default;
        var trayFly = TrayFlyController.GetInstance();
        var trayStartPose = fromSlot != null && trayFly != null
            ? trayFly.CaptureSlotVisual(fromSlot.transform as RectTransform)
            : default;

        ClearSelectionForTrayMove();

        var targetSlot = targetCell.transform as RectTransform;
        var canFly = trayFly != null && renderer != null && targetSlot != null;

        DetachFromCurrent();
        SetFlying(canFly);
        targetCell.Place(this);
        BindBoard(targetCell.Board);
        CurrentTrayCell = targetCell;
        CurrentCell = null;
        IsLockedInBoard = false;
        liftItem?.CancelLift();
        RefreshSprite();

        if (!canFly)
        {
            SetWorldRendererVisible(false);
            SetFlying(false);
            if (fromSlot == null)
                GameplayHapticManager.DiamondLandedInWaitingTray();
            return;
        }

        InteractionLock.Acquire();

        if (fromSlot != null)
        {
            SetWorldRendererVisible(false);
            trayFly.FlySlotToSlot(
                sourceSprite != null ? sourceSprite : renderer.sprite,
                sourceColor,
                fromSlot.transform as RectTransform,
                targetSlot,
                trayStartPose,
                FlySpeed(),
                delay,
                trayFlightLandCallback);
        }
        else
        {
            trayFly.FlyWorldToSlot(
                sourceSprite != null ? sourceSprite : renderer.sprite,
                sourceColor,
                startBounds,
                targetSlot,
                FlySpeed(),
                delay,
                trayFlightStartCallback,
                incomingTrayFlightLandCallback);
        }
    }

    private float FlySpeed() => flyAnim != null ? flyAnim.FlySpeed : 10f;

    private void HideWorldRendererForTrayFlight() => SetWorldRendererVisible(false);

    private void HandleTrayFlightLanded()
    {
        try
        {
            SetFlying(false);
        }
        finally
        {
            InteractionLock.Release();
        }
    }

    private void HandleIncomingTrayFlightLanded()
    {
        GameplayHapticManager.DiamondLandedInWaitingTray();
        HandleTrayFlightLanded();
    }

    private void SetWorldRendererVisible(bool visible)
    {
        foreach (var renderer in cachedRenderers)
        {
            if (renderer != null)
                renderer.enabled = visible;
        }

        selectionGlow?.RefreshVisibility();
    }

    private void DetachFromCurrent()
    {
        if (CurrentCell != null)
        {
            CurrentCell.Clear(this);
            CurrentCell = null;
        }

        if (CurrentTrayCell != null)
        {
            CurrentTrayCell.Clear(this);
            CurrentTrayCell = null;
        }
    }

    private void AttachTo(Transform container)
    {
        transform.SetParent(container, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        liftItem?.UpdateRestPosition();
    }

    private void PlayFlyTo(
        Transform container,
        float delay,
        BoardCell targetCell,
        bool playLockFeedback,
        float flyDurationScale = 1f,
        Action onDescentMidpoint = null)
    {
        transform.SetParent(container, worldPositionStays: true);

        if (flyAnim == null)
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            liftItem?.UpdateRestPosition();
            onDescentMidpoint?.Invoke();
            if (playLockFeedback) PlayLockFeedback(targetCell);
            return;
        }

        if (boardFlyLockHeld)
            InteractionLock.Release();

        boardFlyLockHeld = true;
        SetFlying(true);
        SetBoardFlySorting(true);
        InteractionLock.Acquire();
        var completion = new BoardFlightCompletion(this, targetCell, playLockFeedback);
        flyAnim.PlayFlyTo(
            Vector3.zero,
            delay,
            completion.CompleteBoardFlight,
            flyDurationScale,
            onDescentMidpoint);
    }

    private void CompleteBoardFlight(BoardCell targetCell, bool playLockFeedback)
    {
        boardFlyLockHeld = false;
        try
        {
            SetFlying(false);
            SetBoardFlySorting(false);
            liftItem?.UpdateRestPosition();
            if (playLockFeedback) PlayLockFeedback(targetCell);
        }
        finally
        {
            InteractionLock.Release();
        }
    }

    private void CompleteTrayToBoardFlight(BoardCell targetCell, bool playLockFeedback)
    {
        try
        {
            SetFlying(false);
            flyAnim?.StopLandSettle();
            SetWorldRendererVisible(true);
            if (playLockFeedback) PlayLockFeedback(targetCell);
        }
        finally
        {
            InteractionLock.Release();
        }
    }

    private sealed class BoardFlightCompletion
    {
        private readonly Item item;
        private readonly BoardCell targetCell;
        private readonly bool playLockFeedback;

        public BoardFlightCompletion(Item item, BoardCell targetCell, bool playLockFeedback)
        {
            this.item = item;
            this.targetCell = targetCell;
            this.playLockFeedback = playLockFeedback;
        }

        public void CompleteBoardFlight()
        {
            item.CompleteBoardFlight(targetCell, playLockFeedback);
        }

        public void CompleteTrayToBoardFlight()
        {
            item.CompleteTrayToBoardFlight(targetCell, playLockFeedback);
        }
    }
}
