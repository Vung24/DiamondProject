using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;







public class TrayBarScaler : MonoBehaviour
{
    private const int PreviewPoolSize = 12;

    [SerializeField] private LevelBoardBuilder builder;
    [SerializeField] private RectTransform bar;
    [SerializeField] private RectTransform background;
    [SerializeField] private RectTransform separator;
    [SerializeField] private RectTransform previewRow;

    [SerializeField] private Sprite trayOneRowSprite;
    [SerializeField] private Sprite trayTwoRowSprite;
    [SerializeField] private Sprite trayThreeRowSprite;

    [SerializeField] private RectTransform boosterBar;

    [Header("Tuning")]
    [SerializeField] private float boosterGap = 24f;
    [SerializeField] private float barVerticalOffset = 20f;
    [SerializeField] private float paddingV = 40f;
    [SerializeField] private float paddingTop = 24f;
    [SerializeField] private float paddingH = 40f;
    [SerializeField] private float separatorGap = 8f;
    [SerializeField] private float separatorBottomInset = 12f;
    [SerializeField] private float gridVerticalOffset = 8f;
    [SerializeField] private float singleRowVerticalOffset = -12f;
    [SerializeField] private float trayRootVerticalOffset = 20f;
    [SerializeField] private float maxScale = 1f;


    [SerializeField, Range(1f, 1.25f)] private float previewSlotScale = 1.12f;

    public RectTransform Background => background;

    private void Reset() => bar = transform as RectTransform;

    private Vector2 initialBarPosition;
    private bool hasInitialBarPosition;
    private readonly List<GameObject> previewSlots = new List<GameObject>();
    private GridLayoutGroup previewGrid;
    private float appliedGridCenterOffsetY;

    private void Awake()
    {
        CachePreviewPool();
    }

    private void OnEnable()
    {
        if (bar != null && !hasInitialBarPosition)
        {
            initialBarPosition = bar.anchoredPosition;
            hasInitialBarPosition = true;
        }
        if (builder != null) builder.OnTrayChanged += Apply;
        Apply();
    }

    private void OnDisable()
    {
        if (builder != null) builder.OnTrayChanged -= Apply;
    }

    private void Apply()
    {
        if (bar == null || builder == null) return;
        var grid = builder.TrayContainer;
        if (grid == null) return;
        var rows = builder.TrayRowCount;
        if (rows <= 0) return;
        if (hasInitialBarPosition)
            bar.anchoredPosition = initialBarPosition + Vector2.up * barVerticalOffset;

        var slot = builder.TraySlotSize;
        var horizontalSpacing = builder.TraySlotHorizontalSpacing;
        var verticalSpacing = builder.TraySlotVerticalSpacing;
        var cols = Mathf.Max(1, builder.TrayPerRow);
        var rowWidth = cols * slot + Mathf.Max(0, cols - 1) * horizontalSpacing;
        var showWait = builder.CanAddTrayRow;
        var displayedRows = Mathf.Clamp(rows + (showWait ? 1 : 0), 1, 3);
        var backgroundImage = background != null ? background.GetComponent<Image>() : null;
        ApplyBackgroundSprite(backgroundImage, displayedRows);

        var layoutWidth = rowWidth;
        Image separatorImage = null;
        if (separator != null && separator.TryGetComponent(out separatorImage) && separatorImage.sprite != null)
        {
            separatorImage.enabled = true;
            separatorImage.SetNativeSize();
            layoutWidth = Mathf.Max(rowWidth, separator.rect.width - paddingH * 2f);
        }

        var gridH = rows * slot + Mathf.Max(0, rows - 1) * verticalSpacing;

        var baseGridCenter = new Vector2(
            grid.anchoredPosition.x + (0.5f - grid.pivot.x) * grid.rect.width,
            grid.anchoredPosition.y + (0.5f - grid.pivot.y) * grid.rect.height - appliedGridCenterOffsetY);
        var layoutGridOffsetY = gridVerticalOffset + (showWait
            ? Mathf.Max(0f, (paddingV - separatorGap * 0.5f) * 0.5f)
            : 0f);
        var layoutGridCenter = baseGridCenter + Vector2.up * layoutGridOffsetY;
        var rowOffsetY = displayedRows == 1 ? singleRowVerticalOffset : 0f;
        var trayRootCenter = layoutGridCenter + Vector2.up * (trayRootVerticalOffset + rowOffsetY);
        appliedGridCenterOffsetY = layoutGridOffsetY + trayRootVerticalOffset + rowOffsetY;
        grid.sizeDelta = new Vector2(layoutWidth, gridH);
        grid.anchoredPosition = new Vector2(
            trayRootCenter.x - (0.5f - grid.pivot.x) * layoutWidth,
            trayRootCenter.y - (0.5f - grid.pivot.y) * gridH);
        LayoutRebuilder.ForceRebuildLayoutImmediate(grid);


        var gridCenterX = layoutGridCenter.x;
        var gridCenterY = layoutGridCenter.y;
        var gridTop = gridCenterY + gridH * 0.5f;
        var gridBottom = gridCenterY - gridH * 0.5f;

        var waitingRowReferenceBottom = gridBottom - gridVerticalOffset;

        var previewVisualSize = slot * previewSlotScale;
        var previewTop = waitingRowReferenceBottom - separatorGap;
        var previewBottom = previewTop - previewVisualSize;
        var contentBottom = showWait ? previewBottom : gridBottom;

        RefreshPreviewPool(cols, slot, horizontalSpacing, previewSlotScale);
        if (previewRow != null)
        {
            previewRow.gameObject.SetActive(showWait);
            if (showWait)
            {
                previewRow.pivot = new Vector2(0.5f, 1f);
                previewRow.anchoredPosition = new Vector2(gridCenterX, previewTop);
                previewRow.sizeDelta = new Vector2(layoutWidth, previewVisualSize);
                LayoutRebuilder.ForceRebuildLayoutImmediate(previewRow);
            }
        }

        var backgroundTop = gridTop + paddingTop;
        var backgroundBottom = contentBottom - paddingV;
        var barH = backgroundTop - backgroundBottom;
        var backgroundCenterY = (backgroundTop + backgroundBottom) * 0.5f;
        var backgroundWidth = layoutWidth + paddingH * 2f;
        var backgroundSize = new Vector2(backgroundWidth, barH);
        if (backgroundImage != null && backgroundImage.sprite != null)
        {
            var nativeSize = backgroundImage.sprite.rect.size
                             / Mathf.Max(0.01f, backgroundImage.pixelsPerUnit);
            backgroundSize.x = nativeSize.x;
        }
        if (background != null)
        {
            background.pivot = new Vector2(0.5f, 0.5f);
            background.anchoredPosition = new Vector2(gridCenterX, backgroundCenterY);
            background.sizeDelta = backgroundSize;
        }

        if (separator != null)
        {
            separator.gameObject.SetActive(showWait);
            if (showWait)
            {
                var separatorTop = waitingRowReferenceBottom - separatorGap * 0.5f;
                var separatorBottom = previewBottom - separatorBottomInset;
                var separatorHeight = Mathf.Max(0f, separatorTop - separatorBottom);
                separator.anchoredPosition = new Vector2(gridCenterX, separatorBottom + separatorHeight * 0.5f);
                if (separatorImage == null)
                    separator.sizeDelta = new Vector2(backgroundWidth, separatorHeight);
            }
        }

        bar.localScale = Vector3.one * maxScale;

        KeepTrayAboveBooster();
    }

    private void ApplyBackgroundSprite(Image image, int displayedRows)
    {
        if (image == null) return;

        Sprite sprite;
        switch (displayedRows)
        {
            case 1:
                sprite = trayOneRowSprite;
                break;
            case 2:
                sprite = trayTwoRowSprite;
                break;
            default:
                sprite = trayThreeRowSprite;
                break;
        }

        if (sprite != null)
            image.sprite = sprite;
    }


    private void RefreshPreviewPool(int cols, float slot, float horizontalSpacing, float visualScale)
    {
        if (previewRow == null) return;

        if (previewGrid == null)
            previewGrid = previewRow.GetComponent<GridLayoutGroup>();
        if (previewGrid == null)
        {
            Debug.LogError("TrayBarScaler: PreviewRow is missing its prebuilt GridLayoutGroup.", previewRow);
            return;
        }

        if (previewSlots.Count < cols)
        {
            Debug.LogError($"TrayBarScaler: preview pool has {previewSlots.Count} slots but needs {cols}.", previewRow);
            return;
        }

        for (var i = 0; i < previewSlots.Count; i++)
        {
            var previewSlot = previewSlots[i];
            previewSlot.SetActive(i < cols);
            previewSlot.transform.localScale = Vector3.one * visualScale;
        }

        previewGrid.cellSize = new Vector2(slot, slot);
        previewGrid.spacing = new Vector2(horizontalSpacing, 0f);
        previewGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        previewGrid.constraintCount = cols;
        previewGrid.childAlignment = TextAnchor.MiddleCenter;
    }

    private void CachePreviewPool()
    {
        previewSlots.Clear();
        if (previewRow == null) return;

        previewGrid = previewRow.GetComponent<GridLayoutGroup>();
        for (var i = 0; i < previewRow.childCount; i++)
            previewSlots.Add(previewRow.GetChild(i).gameObject);

        if (previewSlots.Count != PreviewPoolSize)
            Debug.LogError($"TrayBarScaler: PreviewRow must contain exactly {PreviewPoolSize} prebuilt GhostSlots, but found {previewSlots.Count}.", previewRow);
    }

    private void KeepTrayAboveBooster()
    {
        if (bar == null || background == null || boosterBar == null) return;
        var commonParent = bar.parent as RectTransform;
        if (commonParent == null || boosterBar.parent != commonParent) return;

        var trayBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(commonParent, background);
        var boosterBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(commonParent, boosterBar);
        var requiredOffset = boosterBounds.max.y + boosterGap - trayBounds.min.y;
        if (requiredOffset <= 0f) return;

        bar.anchoredPosition += Vector2.up * requiredOffset;
    }
}
