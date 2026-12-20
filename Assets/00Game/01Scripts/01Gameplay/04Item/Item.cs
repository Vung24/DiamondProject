using DG.Tweening;
using UnityEngine;

public partial class Item : MonoBehaviour
{
    [SerializeField] private Board board;
    [SerializeField] private LiftItem liftItem;

    private SpriteRenderer[] cachedRenderers;
    private SpriteRenderer primaryRenderer;
    private ItemFlyAnim flyAnim;
    private Collider2D cachedCollider;

    public SpriteRenderer Renderer => primaryRenderer;
    public ItemFlyAnim FlyAnim => flyAnim;
    public Collider2D Collider => cachedCollider;

    public virtual ColorState ColorState => ColorState.None;
    public bool IsSelected { get; private set; }
    public bool IsLockedInBoard { get; private set; }
    public bool IsFlying { get; private set; }
    public BoardCell CurrentCell { get; private set; }
    public TrayCell CurrentTrayCell { get; private set; }
    public event System.Action VisualStateChanged;

    protected virtual void Awake()
    {
        cachedRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        primaryRenderer = GetComponent<SpriteRenderer>();
        if (primaryRenderer == null && cachedRenderers.Length > 0)
            primaryRenderer = cachedRenderers[0];

        flyAnim = GetComponent<ItemFlyAnim>();
        cachedCollider = GetComponent<Collider2D>();
        trayFlightStartCallback = HideWorldRendererForTrayFlight;
        trayFlightLandCallback = HandleTrayFlightLanded;
        incomingTrayFlightLandCallback = HandleIncomingTrayFlightLanded;
    }

    public void BindBoard(Board targetBoard) => board = targetBoard;

    public void PrepareForPool(Transform poolRoot)
    {
        DetachFromCurrent();
        flyAnim?.StopImmediate();
        liftItem?.CancelLift();
        transform.DOKill();

        if (boardFlyLockHeld)
        {
            boardFlyLockHeld = false;
            InteractionLock.Release();
        }

        SetSelected(false);
        SetHinted(false);
        SetBoardFlySorting(false);
        SetFlying(false);
        SetWorldRendererVisible(true);
        board = null;

        if (poolRoot != null)
            transform.SetParent(poolRoot, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        gameObject.SetActive(false);
    }

    public void ConfigureAsBackdrop(bool showLockedVisual)
    {
        DetachFromCurrent();
        BindBoard(null);
        SetSelected(false);
        SetHinted(false);
        SetFlying(false);
        IsLockedInBoard = showLockedVisual;
        if (cachedCollider != null) cachedCollider.enabled = false;
        SetWorldRendererVisible(true);
        RefreshSprite();
    }

    public void SetVisualAlpha(float alpha)
    {
        var value = Mathf.Clamp01(alpha);
        if (cachedRenderers == null) return;
        foreach (var spriteRenderer in cachedRenderers)
        {
            if (spriteRenderer == null) continue;
            var color = spriteRenderer.color;
            color.a = value;
            spriteRenderer.color = color;
        }
    }

    public virtual void SetupColorState(ColorState colorState) { }

    public void RemoveFromBoardLock()
    {
        IsLockedInBoard = false;
        RefreshSprite();
    }

    protected virtual void RefreshSprite() { }

    private void SetFlying(bool flying)
    {
        if (IsFlying == flying) return;
        IsFlying = flying;
        VisualStateChanged?.Invoke();
    }

    private void RaiseVisualStateChanged() => VisualStateChanged?.Invoke();
}
