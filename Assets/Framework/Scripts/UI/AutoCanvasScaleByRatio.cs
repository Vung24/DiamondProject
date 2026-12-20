using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasScaler))]
public class AutoCanvasScaleByRatio : MonoBehaviour
{
    [Header("Reference Resolution trong CanvasScaler")]
    private Vector2 referenceResolution = new Vector2(1080, 2160);

    [Header("Auto Match")]
    [Range(0f, 1f)]
    public float narrowScreenMatch = 0f; // Match Width

    [Range(0f, 1f)]
    public float wideScreenMatch = 1f; // Match Height

    [Header("Optional")]
    public bool updateEveryFrame = false;

    private CanvasScaler canvasScaler;
    private void Awake()
    {
        canvasScaler = GetComponent<CanvasScaler>();

        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasScaler.referenceResolution = referenceResolution;
        canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;

        ApplyScale();
    }

    private void OnEnable()
    {
        if (updateEveryFrame) ScreenLayoutWatcher.AddListener(ApplyScale);
        ApplyScale();
    }

    private void OnDisable() => ScreenLayoutWatcher.RemoveListener(ApplyScale);

    private void OnRectTransformDimensionsChange()
    {
        ApplyScale();
    }

    private void ApplyScale()
    {
        if (canvasScaler == null)
            return;

        if (Screen.height <= 0)
            return;

        float screenRatio = (float)Screen.width / Screen.height;
        float referenceRatio = referenceResolution.x / referenceResolution.y;

        /*
         * Reference 1080x2160 = ratio 0.5
         * Device 9:20 = ratio 0.45
         *
         * Nếu màn hình hẹp hơn reference:
         * dùng Match Width để UI không bị tràn ngang.
         *
         * Nếu màn hình rộng hơn reference:
         * dùng Match Height để UI không bị tràn dọc.
         */

        if (screenRatio < referenceRatio)
        {
            canvasScaler.matchWidthOrHeight = narrowScreenMatch;
        }
        else
        {
            canvasScaler.matchWidthOrHeight = wideScreenMatch;
        }
    }
}
