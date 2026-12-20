using UnityEngine;

// Đẩy 1 element UI (neo đáy) lên TRÊN ads banner: cộng bannerHeight (+ safe area đáy) vào anchoredPosition.y.
// Gắn trực tiếp vào thanh Booster / Tray... — không cần reparent vào SafeArea (an toàn với prefab instance).
[RequireComponent(typeof(RectTransform))]
[DisallowMultipleComponent]
public class BannerOffset : MonoBehaviour
{
    [SerializeField] private float bannerHeight = 150f;   // px theo reference resolution
    [SerializeField] private bool addSafeAreaBottom = true;  // cộng thêm home bar (nếu có)

    private RectTransform rt;
    private float baseY;
    private bool captured;
    private void Awake()
    {
        rt = (RectTransform)transform;
        baseY = rt.anchoredPosition.y;   // vị trí gốc (chưa đẩy)
        captured = true;
        Apply();
    }

    private void OnEnable()
    {
        ScreenLayoutWatcher.AddListener(Apply);
        if (captured) Apply();
    }

    private void OnDisable() => ScreenLayoutWatcher.RemoveListener(Apply);

    private void Apply()
    {
        if (rt == null) return;

        var extra = bannerHeight + (addSafeAreaBottom ? SafeBottomInCanvasUnits() : 0f);
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY + extra);
    }

    // Home bar (safe area đáy) đổi từ px màn hình sang đơn vị canvas (reference) qua tỉ lệ scaler.
    private float SafeBottomInCanvasUnits()
    {
        if (Screen.height <= 0) return 0f;
        var canvas = GetComponentInParent<Canvas>();
        var scale = (canvas != null && canvas.scaleFactor > 0f) ? canvas.scaleFactor : 1f;
        return Screen.safeArea.yMin / scale;
    }
}
