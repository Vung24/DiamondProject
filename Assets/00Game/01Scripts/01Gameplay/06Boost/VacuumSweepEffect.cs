using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class VacuumSweepEffect : MonoBehaviour
{
    [Tooltip("Thoi gian icon Vacuum bay tu nut booster len gem dau tien tren tray.")]
    [SerializeField, Min(0.05f)] private float moveToTrayDuration = 0.35f;
    [Tooltip("Tong thoi gian icon Vacuum quet tu gem dau den gem cuoi tren tray.")]
    [SerializeField, Min(0.05f)] private float sweepDuration = 0.65f;
    [Tooltip("Kich thuoc icon Vacuum so voi mot o tray.")]
    [SerializeField, Min(0.1f)] private float iconSizeInTraySlots = 2f;
    [Tooltip("Do lech cua icon so voi tam gem (don vi UI cua Canvas tray).")]
    [SerializeField] private Vector2 trayOffset = new Vector2(0f, 25f);

    private RectTransform effectObject;
    private Tween tween;
    private Action completionCallback;

    public bool Play(RectTransform sourceIcon, IReadOnlyList<TrayCell> occupiedCells, Action onComplete)
    {
        if (sourceIcon == null || occupiedCells == null || occupiedCells.Count == 0)
            return false;

        var firstCellRect = occupiedCells[0].transform as RectTransform;
        var trayCanvas = firstCellRect != null
            ? firstCellRect.GetComponentInParent<Canvas>()?.rootCanvas
            : null;
        var canvasRect = trayCanvas != null ? trayCanvas.transform as RectTransform : null;
        var sourceImage = sourceIcon.GetComponent<Image>();
        if (sourceImage == null)
            sourceImage = sourceIcon.GetComponentInChildren<Image>(true);
        if (firstCellRect == null || canvasRect == null || sourceImage == null || sourceImage.sprite == null)
            return false;

        PrepareEffectObject(canvasRect, sourceImage, firstCellRect);
        Stop();
        completionCallback = onComplete;
        effectObject.gameObject.SetActive(true);
        effectObject.SetAsLastSibling();
        effectObject.anchoredPosition = RectCenterInCanvas(sourceIcon, canvasRect);
        effectObject.localScale = Vector3.one;

        var sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Append(effectObject.DOAnchorPos(
            RectCenterInCanvas(firstCellRect, canvasRect) + trayOffset,
            Mathf.Max(0.05f, moveToTrayDuration)).SetEase(Ease.OutCubic));

        if (occupiedCells.Count > 1)
        {
            var stepDuration = Mathf.Max(0.01f, sweepDuration / (occupiedCells.Count - 1));
            for (var i = 1; i < occupiedCells.Count; i++)
            {
                var cellRect = occupiedCells[i].transform as RectTransform;
                if (cellRect == null) continue;
                sequence.Append(effectObject.DOAnchorPos(
                    RectCenterInCanvas(cellRect, canvasRect) + trayOffset,
                    stepDuration).SetEase(Ease.Linear));
            }
        }
        else
        {
            sequence.AppendInterval(Mathf.Max(0.05f, sweepDuration));
        }

        tween = sequence.OnComplete(HandleSweepCompleted);
        return true;
    }

    public void Stop()
    {
        tween?.Kill();
        tween = null;
        completionCallback = null;
        if (effectObject != null)
            effectObject.gameObject.SetActive(false);
    }

    private void HandleSweepCompleted()
    {
        tween = null;
        if (effectObject != null)
            effectObject.gameObject.SetActive(false);

        var callback = completionCallback;
        completionCallback = null;
        callback?.Invoke();
    }

    private void PrepareEffectObject(RectTransform canvasRect, Image sourceImage, RectTransform trayCell)
    {
        if (effectObject == null)
        {
            var go = new GameObject("VacuumSweepIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            effectObject = go.GetComponent<RectTransform>();
        }

        effectObject.SetParent(canvasRect, false);
        effectObject.anchorMin = effectObject.anchorMax = new Vector2(0.5f, 0.5f);
        effectObject.pivot = new Vector2(0.5f, 0.5f);
        var size = Mathf.Max(trayCell.rect.width, trayCell.rect.height)
            * Mathf.Max(0.1f, iconSizeInTraySlots);
        effectObject.sizeDelta = Vector2.one * size;

        var image = effectObject.GetComponent<Image>();
        image.sprite = sourceImage.sprite;
        image.color = sourceImage.color;
        image.material = sourceImage.material;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    private static Vector2 RectCenterInCanvas(RectTransform source, RectTransform canvasRect)
    {
        var sourceCanvas = source.GetComponentInParent<Canvas>()?.rootCanvas;
        var sourceCamera = sourceCanvas == null || sourceCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : sourceCanvas.worldCamera;
        var targetCanvas = canvasRect.GetComponent<Canvas>();
        var targetCamera = targetCanvas == null || targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : targetCanvas.worldCamera;
        var worldCenter = source.TransformPoint(source.rect.center);
        var screenPoint = RectTransformUtility.WorldToScreenPoint(sourceCamera, worldCenter);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect, screenPoint, targetCamera, out var localPoint);
        return localPoint;
    }

    private void OnDestroy()
    {
        Stop();
        if (effectObject != null)
            Destroy(effectObject.gameObject);
    }
}
