using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DG.Tweening;

[RequireComponent(typeof(TrayCell))]
[RequireComponent(typeof(Image))]
public class TraySlotView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private float selectedScale = 1.12f;
    [SerializeField] private float liftFraction = 0.25f;
    [SerializeField] private float tweenTime = 0.12f;
    [SerializeField, Range(0.3f, 1f)] private float iconFraction = 0.88f;
    [SerializeField] private float landPunch = 0.08f;
    [SerializeField] private float landPunchTime = 0.18f;
    [SerializeField, Min(0f)] private float touchPaddingSlots = 0.5f;
    [SerializeField] private Image icon;

    private TrayCell cell;
    private RectTransform slotRect;
    private Image slotHitImage;
    private RectTransform iconRect;

    private Item tracked;
    private SpriteRenderer trackedSR;
    private bool lastSelected;
    private bool wasShown;
    private bool landPunchActive;
    private float landPunchElapsed;
    private int landPunchStartFrame = -1;

    public RectTransform FlyVisualRect => icon != null && icon.enabled
        ? icon.rectTransform
        : null;

    private void Awake()
    {
        cell = GetComponent<TrayCell>();
        slotRect = (RectTransform)transform;
        slotHitImage = GetComponent<Image>();

        if (icon == null)
        {
            Debug.LogError("TraySlotView: GemIcon reference is missing from the TrayCell prefab.", this);
            enabled = false;
            return;
        }

        iconRect = icon.rectTransform;
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        icon.enabled = false;
        ApplyGeometry();
    }

    private void OnEnable()
    {
        if (cell == null) return;
        cell.OccupyingItemChanged += HandleOccupyingItemChanged;
        HandleOccupyingItemChanged(cell.OccupyingItem);
    }

    private void OnDisable()
    {
        if (cell != null)
            cell.OccupyingItemChanged -= HandleOccupyingItemChanged;
        TrackItem(null);
    }

    private void OnDestroy()
    {
        if (iconRect != null) iconRect.DOKill();
    }

    private void Update()
    {
        if (!landPunchActive || iconRect == null) return;
        if (landPunchStartFrame == Time.frameCount) return;

        landPunchElapsed += Mathf.Min(Time.deltaTime, 1f / 30f);
        var duration = Mathf.Max(0.01f, landPunchTime);
        var t = Mathf.Clamp01(landPunchElapsed / duration);
        var settle = DOVirtual.EasedValue(0f, 1f, t, Ease.OutBack);
        iconRect.localScale = Vector3.LerpUnclamped(LandPop(), Vector3.one, settle);

        if (t < 1f) return;
        landPunchActive = false;
        landPunchStartFrame = -1;
        iconRect.localScale = Vector3.one;
    }

    private void OnRectTransformDimensionsChange()
    {
        ApplyGeometry();
    }

    private void HandleOccupyingItemChanged(Item item)
    {
        TrackItem(item);
        RefreshVisual();
    }

    private void HandleItemVisualStateChanged()
    {
        RefreshVisual();
    }

    private void TrackItem(Item item)
    {
        if (tracked == item) return;

        if (tracked != null)
            tracked.VisualStateChanged -= HandleItemVisualStateChanged;

        tracked = item;
        trackedSR = item != null ? item.Renderer : null;

        if (tracked != null)
            tracked.VisualStateChanged += HandleItemVisualStateChanged;
    }

    private void RefreshVisual()
    {
        if (icon == null || iconRect == null) return;

        var show = tracked != null && trackedSR != null && !tracked.IsFlying;
        if (!show)
        {
            if (icon.enabled) icon.enabled = false;
            StopLandPunch();
            ApplyLift(false);
            wasShown = false;
            return;
        }

        icon.enabled = true;
        icon.sprite = trackedSR.sprite;
        icon.color = trackedSR.color;

        if (!wasShown && !tracked.IsSelected && landPunch > 0f)
            StartLandPunch();
        wasShown = true;

        ApplyLift(tracked.IsSelected);
    }

    private void ApplyGeometry()
    {
        if (slotRect == null || iconRect == null) return;
        iconRect.sizeDelta = slotRect.rect.size * iconFraction;
        ApplyTouchPadding();
    }

    private void ApplyTouchPadding()
    {
        if (slotHitImage == null) return;
        var padding = Mathf.Max(slotRect.rect.width, slotRect.rect.height) * touchPaddingSlots;
        slotHitImage.raycastPadding = new Vector4(-padding, -padding, -padding, 0f);
    }

    private void ApplyLift(bool selected)
    {
        if (selected == lastSelected) return;
        lastSelected = selected;
        StopLandPunch();

        var lift = selected ? slotRect.rect.height * liftFraction : 0f;
        var scale = selected
            ? selectedScale / Mathf.Max(iconFraction, 0.01f)
            : 1f;
        iconRect.DOKill();
        iconRect.DOLocalMoveY(lift, tweenTime).SetEase(Ease.OutBack);
        iconRect.DOScale(scale, tweenTime).SetEase(Ease.OutBack);
    }

    private void StartLandPunch()
    {
        iconRect.DOKill();
        iconRect.localScale = LandPop();
        landPunchElapsed = 0f;
        landPunchStartFrame = Time.frameCount;
        landPunchActive = true;
    }

    private Vector3 LandPop()
    {
        var scale = 1f + Mathf.Clamp(landPunch, 0f, 0.2f);
        return new Vector3(scale, scale, 1f);
    }

    private void StopLandPunch()
    {
        if (!landPunchActive) return;
        landPunchActive = false;
        landPunchElapsed = 0f;
        landPunchStartFrame = -1;
        if (iconRect != null) iconRect.localScale = Vector3.one;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (InteractionLock.IsInputLocked) return;
        var board = cell.Board;
        if (board == null) return;

        if (board.HasSelection)
        {
            if (cell.IsEmpty)
                board.PlaceSelectionInFirstEmptyTrayCell();
            else
                board.SelectGem(cell.OccupyingItem);
            return;
        }



        board.SelectTrayGemNearScreenPoint(eventData.position, touchPaddingSlots);
    }
}
