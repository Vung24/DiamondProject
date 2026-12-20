using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class BottomBannerPadding : MonoBehaviour
{
    [SerializeField] private float bannerHeight = 150f;
    [SerializeField] private bool addSafeAreaBottom = true;

    private RectTransform _rectTransform;
    private float _baseBottom;

    private void Awake()
    {
        _rectTransform = (RectTransform)transform;
        _baseBottom = _rectTransform.offsetMin.y;
        Apply();
    }

    private void OnEnable()
    {
        ScreenLayoutWatcher.AddListener(Apply);
        Apply();
    }

    private void OnDisable()
    {
        ScreenLayoutWatcher.RemoveListener(Apply);
    }

    private void Apply()
    {
        float safeBottom = 0f;

        if (addSafeAreaBottom)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.scaleFactor > 0
                ? canvas.scaleFactor
                : 1f;

            safeBottom = Screen.safeArea.yMin / scale;
        }

        Vector2 offsetMin = _rectTransform.offsetMin;
        offsetMin.y = _baseBottom + bannerHeight + safeBottom;
        _rectTransform.offsetMin = offsetMin;
    }
}