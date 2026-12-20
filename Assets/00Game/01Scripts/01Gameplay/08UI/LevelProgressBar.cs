using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class LevelProgressBar : MonoBehaviour
{
    [Header("Bar")]
    [SerializeField] private Image fillImage;
    [SerializeField, Min(0f)] private float partitionFillDuration = 0.25f;

    [Header("Partition markers")]
    [SerializeField] private Sprite upcomingMarkerSprite;
    [SerializeField] private Sprite currentMarkerSprite;
    [SerializeField] private Sprite completedMarkerSprite;
    [SerializeField] private Vector2 markerSize = new Vector2(38f, 38f);

    private readonly List<Image> markers = new List<Image>();
    private readonly List<int> partitionEnds = new List<int>();
    private int partitionCount;
    private int completedPartitions;

    private void Awake()
    {
        ResetVisuals();
    }

    private void OnEnable()
    {
        GameEvents.OnLevelStarted += OnLevelStarted;
        GameEvents.OnProgressChanged += OnProgressChanged;
    }

    private void OnDisable()
    {
        GameEvents.OnLevelStarted -= OnLevelStarted;
        GameEvents.OnProgressChanged -= OnProgressChanged;
        if (fillImage != null) fillImage.DOKill();
    }

    private void OnLevelStarted(string _)
    {
        LevelData level = GameEvents.ActiveLevelData;
        bool show = level != null
            && level.IsSplit;

        if (!show)
        {
            ClearMarkers();
            gameObject.SetActive(false);
            return;
        }

        ConfigurePartitions(level);
    }

    private void ConfigurePartitions(LevelData level)
    {
        if (fillImage != null) fillImage.DOKill();
        ClearMarkers();
        partitionCount = level.StepCount;
        completedPartitions = 0;
        int requiredTotal = 0;

        for (int step = 0; step < partitionCount; step++)
        {
            int required = CountRequiredCells(level, step);
            requiredTotal += required;
            partitionEnds.Add(requiredTotal);
        }

        if (requiredTotal <= 0)
        {
            partitionEnds.Clear();
            for (int step = 0; step < partitionCount; step++)
                partitionEnds.Add(step + 1);
        }

        CreateMarkers();
        ApplyVisuals();
    }

    private static int CountRequiredCells(LevelData level, int step)
    {
        int cellCount = 0;
        foreach (Vector2Int _ in level.CellsInStep(step))
            cellCount++;

        int preSolved = 0;
        foreach (ItemEntry entry in level.ItemsInStep(step))
        {
            if (entry == null || entry.Color == ColorState.None) continue;
            if (entry.locked || entry.Color == level.GetBoardColor(entry.x, entry.y))
                preSolved++;
        }

        return Mathf.Max(0, cellCount - preSolved);
    }

    private void CreateMarkers()
    {
        if (fillImage == null || upcomingMarkerSprite == null) return;

        RectTransform fillRect = fillImage.rectTransform;
        Transform parent = fillRect.parent;
        int siblingIndex = fillRect.GetSiblingIndex() + 1;

        for (int i = 0; i < partitionCount; i++)
        {
            var markerObject = new GameObject(
                $"Partition {i + 1}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            markerObject.layer = gameObject.layer;

            RectTransform markerRect = markerObject.GetComponent<RectTransform>();
            markerRect.SetParent(parent, false);
            markerRect.SetSiblingIndex(siblingIndex + i);
            markerRect.anchorMin = fillRect.anchorMin;
            markerRect.anchorMax = fillRect.anchorMax;
            markerRect.pivot = new Vector2(0.5f, 0.5f);
            markerRect.sizeDelta = markerSize;

            float ratio = partitionCount > 1 ? i / (float)(partitionCount - 1) : 0f;
            float x = fillRect.anchoredPosition.x
                + (ratio - fillRect.pivot.x) * fillRect.rect.width;
            markerRect.anchoredPosition = new Vector2(x, fillRect.anchoredPosition.y);

            Image marker = markerObject.GetComponent<Image>();
            marker.raycastTarget = false;
            marker.preserveAspect = true;
            markers.Add(marker);
        }
    }

    private void OnProgressChanged(int solved, int _)
    {
        if (partitionEnds.Count != partitionCount || partitionCount <= 0) return;

        int completed = 0;
        while (completed < partitionCount && solved >= partitionEnds[completed])
            completed++;

        if (completed == completedPartitions) return;
        completedPartitions = completed;
        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        float ratio = partitionCount > 1
            ? Mathf.Clamp01(completedPartitions / (float)(partitionCount - 1))
            : 0f;
        if (fillImage != null)
        {
            fillImage.DOKill();
            fillImage.DOFillAmount(ratio, partitionFillDuration);
        }

        for (int i = 0; i < markers.Count; i++)
        {
            if (i < completedPartitions)
                markers[i].sprite = completedMarkerSprite;
            else if (i == completedPartitions)
                markers[i].sprite = currentMarkerSprite;
            else
                markers[i].sprite = upcomingMarkerSprite;
        }
    }

    private void ResetVisuals()
    {
        completedPartitions = 0;
        if (fillImage != null)
        {
            fillImage.DOKill();
            fillImage.fillAmount = 0f;
        }
    }

    private void ClearMarkers()
    {
        for (int i = 0; i < markers.Count; i++)
            if (markers[i] != null)
                Destroy(markers[i].gameObject);

        markers.Clear();
        partitionEnds.Clear();
        partitionCount = 0;
    }
}
