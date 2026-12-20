using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;




public static class TutorialHand
{
    public static void PlayTap(Transform hand, float tapScale = 0.8f, float baseScale = 1f)
    {
        if (hand == null) return;
        hand.DOKill();
        hand.localScale = Vector3.one * baseScale;

        var seq = DOTween.Sequence().SetTarget(hand);
        seq.Append(hand.DOScale(baseScale * tapScale, 0.28f).SetEase(Ease.InOutSine));
        seq.Append(hand.DOScale(baseScale, 0.34f).SetEase(Ease.InOutSine));
        seq.AppendInterval(0.45f);
        seq.SetLoops(-1);
    }

    public static void StopTap(Transform hand)
    {
        if (hand == null) return;
        hand.DOKill();
        hand.localScale = Vector3.one;
    }
}

public static class TutorialUiSpace
{
    public static void DisableRaycasts(Transform visualRoot)
    {
        if (visualRoot == null) return;
        foreach (var graphic in visualRoot.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
    }

    public static Vector2 RectToScreen(RectTransform target)
    {
        if (target == null) return Vector2.zero;
        var worldCenter = target.TransformPoint(target.rect.center);
        return RectTransformUtility.WorldToScreenPoint(CanvasCamera(target), worldCenter);
    }

    public static Vector2 RectToScreenSize(RectTransform target)
    {
        if (target == null) return Vector2.zero;
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        var camera = CanvasCamera(target);
        var bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        var topLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
        var bottomRight = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
        return new Vector2(
            Vector2.Distance(bottomLeft, bottomRight),
            Vector2.Distance(bottomLeft, topLeft));
    }

    public static void PlaceAtScreen(RectTransform moving, Vector2 screenPoint)
    {
        if (moving == null) return;
        if (TryScreenToWorldPoint(moving, screenPoint, out var worldPoint))
            moving.position = worldPoint;
    }

    public static Vector3 ScreenToWorldPoint(RectTransform moving, Vector2 screenPoint)
    {
        return TryScreenToWorldPoint(moving, screenPoint, out var worldPoint)
            ? worldPoint
            : moving != null ? moving.position : Vector3.zero;
    }

    public static Vector3 TargetWorldPoint(RectTransform moving, RectTransform target)
    {
        if (moving == null || target == null) return moving != null ? moving.position : Vector3.zero;
        return ScreenToWorldPoint(moving, RectToScreen(target));
    }

    private static bool TryScreenToWorldPoint(RectTransform moving, Vector2 screenPoint, out Vector3 worldPoint)
    {
        worldPoint = moving != null ? moving.position : Vector3.zero;
        if (moving == null) return false;

        var plane = moving.parent as RectTransform;
        return plane != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
            plane, screenPoint, CanvasCamera(moving), out worldPoint);
    }

    private static Camera CanvasCamera(RectTransform rect)
    {
        var canvas = rect != null ? rect.GetComponentInParent<Canvas>() : null;
        var root = canvas != null ? canvas.rootCanvas : null;
        return root != null && root.renderMode != RenderMode.ScreenSpaceOverlay
            ? root.worldCamera
            : null;
    }
}
