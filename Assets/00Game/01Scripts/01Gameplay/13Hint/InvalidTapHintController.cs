using UnityEngine;

public sealed class InvalidTapHintController : MonoBehaviour
{
    private const int MinHintLevel = 1;
    private const int MaxHintLevel = 3;

    [Header("Refs")]
    [SerializeField] private Board board;
    [SerializeField] private BoardManager boardManager;
    [SerializeField] private Camera gameCamera;
    [SerializeField] private GameObject hintRoot;
    [SerializeField] private RectTransform handCursor;
    [SerializeField] private Vector2 handTipOffset = Vector2.zero;

    private Board subscribedBoard;
    private BoardManager subscribedBoardManager;

    private BoardCell trackedCell;
    private BoardCell activeTriggerCell;
    private HintTapKind trackedKind = HintTapKind.None;
    private Item targetItem;
    private int trackedCount;

    private bool IsVisible => hintRoot != null
        ? hintRoot.activeSelf
        : handCursor != null && handCursor.gameObject.activeSelf;

    private void Awake()
    {
        HideVisual();
        TutorialUiSpace.DisableRaycasts(hintRoot != null ? hintRoot.transform : handCursor);
    }

    private void OnEnable()
    {
        AttachEvents();
        GameEvents.OnWin += HandleGameplayEnded;
        GameEvents.OnLose += HandleGameplayEnded;
        GameEvents.OnFailed += HandleGameplayEnded;
    }

    private void Start() => AttachEvents();

    private void Update()
    {
        AttachEvents();
        if (!IsVisible) return;
        if (!CanShowHint())
        {
            ResetState();
            return;
        }

        if (!IsValidTarget(targetItem) && !TryAssignTarget(activeTriggerCell, false))
        {
            ResetState();
            return;
        }

        UpdateHandPosition();
    }

    private void OnDisable()
    {
        DetachEvents();
        GameEvents.OnWin -= HandleGameplayEnded;
        GameEvents.OnLose -= HandleGameplayEnded;
        GameEvents.OnFailed -= HandleGameplayEnded;
        ResetState();
    }

    private void HandleHintTapTracked(HintTapInfo tapInfo)
    {
        if (!CanShowHint())
        {
            ResetState();
            return;
        }

        switch (tapInfo.Kind)
        {
            case HintTapKind.ValidAction:
                ResetTapTracking();
                var selectedTarget = targetItem != null && targetItem.IsSelected;
                if ((tapInfo.Item != null && tapInfo.Item == targetItem) || selectedTarget)
                {
                    HideVisual();
                }
                break;

            case HintTapKind.EmptyCell:
            case HintTapKind.CompletedItem:
                RegisterInvalidTap(tapInfo);
                break;

            default:
                ResetTapTracking();
                break;
        }
    }

    private void RegisterInvalidTap(HintTapInfo tapInfo)
    {
        if (tapInfo.Cell == null)
        {
            ResetTapTracking();
            return;
        }

        if (trackedCell == tapInfo.Cell && trackedKind == tapInfo.Kind)
        {
            trackedCount++;
        }
        else
        {
            trackedCell = tapInfo.Cell;
            trackedKind = tapInfo.Kind;
            trackedCount = 1;
        }

        if (trackedCount < 2) return;

        var preferDifferentTarget = IsVisible && activeTriggerCell != null && activeTriggerCell != tapInfo.Cell;
        if (!TryAssignTarget(tapInfo.Cell, preferDifferentTarget))
        {
            HideVisual();
            return;
        }

        ShowVisual();
    }

    private bool TryAssignTarget(BoardCell triggerCell, bool preferDifferentTarget)
    {
        if (board == null) return false;

        var excludedItem = preferDifferentTarget ? targetItem : null;
        if (!board.TryGetHintTarget(excludedItem, out var nextTarget) || nextTarget == null) return false;

        activeTriggerCell = triggerCell;
        targetItem = nextTarget;
        return true;
    }

    private bool CanShowHint()
    {
        return GamePrefs.Level >= MinHintLevel
            && GamePrefs.Level <= MaxHintLevel
            && board != null
            && boardManager != null
            && handCursor != null;
    }

    private bool IsValidTarget(Item item)
    {
        return item != null
            && item.CurrentCell != null
            && item.CurrentTrayCell == null
            && !item.IsLockedInBoard
            && !item.IsFlying;
    }

    private void UpdateHandPosition()
    {
        if (handCursor == null) return;
        var cam = gameCamera != null ? gameCamera : Camera.main;
        if (cam == null) return;

        if (!IsValidTarget(targetItem)) return;
        Vector3 worldTarget = targetItem.Collider != null
            ? targetItem.Collider.bounds.center
            : targetItem.CurrentCell != null
                ? targetItem.CurrentCell.transform.position
                : targetItem.transform.position;

        TutorialUiSpace.PlaceAtScreen(handCursor, cam.WorldToScreenPoint(worldTarget));

        var visualSize = Mathf.Min(handCursor.rect.width, handCursor.rect.height);
        var fingerAnchor = new Vector2(visualSize * 0.20f, -visualSize * 0.42f);
        handCursor.anchoredPosition += fingerAnchor + handTipOffset;
    }

    private void ShowVisual()
    {
        if (hintRoot != null) hintRoot.SetActive(true);
        if (handCursor == null) return;
        handCursor.gameObject.SetActive(true);
        TutorialHand.PlayTap(handCursor);
        UpdateHandPosition();
    }

    private void HideVisual()
    {
        if (handCursor != null)
        {
            TutorialHand.StopTap(handCursor);
            handCursor.gameObject.SetActive(false);
        }

        if (hintRoot != null)
            hintRoot.SetActive(false);

        targetItem = null;
        activeTriggerCell = null;
    }

    private void ResetTapTracking()
    {
        trackedCell = null;
        trackedKind = HintTapKind.None;
        trackedCount = 0;
    }

    private void ResetState()
    {
        ResetTapTracking();
        HideVisual();
    }

    private void HandleGameplayEnded() => ResetState();

    private void HandleBoardRebuilt() => ResetState();

    private void HandleStepCleared() => ResetState();

    private void AttachEvents()
    {
        if (gameCamera == null) gameCamera = Camera.main;

        if (subscribedBoardManager != boardManager)
        {
            if (subscribedBoardManager != null)
                subscribedBoardManager.HintTapTracked -= HandleHintTapTracked;

            subscribedBoardManager = boardManager;
            if (subscribedBoardManager != null)
                subscribedBoardManager.HintTapTracked += HandleHintTapTracked;
        }

        if (subscribedBoard != board)
        {
            if (subscribedBoard != null)
            {
                subscribedBoard.OnBoardRebuilt -= HandleBoardRebuilt;
                subscribedBoard.OnStepCleared -= HandleStepCleared;
            }

            subscribedBoard = board;
            if (subscribedBoard != null)
            {
                subscribedBoard.OnBoardRebuilt += HandleBoardRebuilt;
                subscribedBoard.OnStepCleared += HandleStepCleared;
            }
        }
    }

    private void DetachEvents()
    {
        if (subscribedBoardManager != null)
            subscribedBoardManager.HintTapTracked -= HandleHintTapTracked;
        if (subscribedBoard != null)
        {
            subscribedBoard.OnBoardRebuilt -= HandleBoardRebuilt;
            subscribedBoard.OnStepCleared -= HandleStepCleared;
        }

        subscribedBoardManager = null;
        subscribedBoard = null;
    }
}
