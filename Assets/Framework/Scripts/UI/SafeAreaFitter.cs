using UnityEngine;

// Fit RectTransform vào Safe Area (tránh tai thỏ ở trên, home bar ở dưới) + chừa thêm chiều cao cho
// ads banner ở đáy. Gắn vào 1 panel CHỨA toàn bộ nội dung game (TopBar/board/tray/boosters nằm trong).
// Banner đặt RIÊNG ở đáy canvas; bannerHeight đẩy đáy nội dung lên để không bị banner che.
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    [SerializeField] private bool applyTop = true;      // tránh tai thỏ (mép trên)
    [SerializeField] private bool applyBottom = true;   // tránh home bar (mép dưới)
    [SerializeField] private bool applySides = false;   // tránh notch ngang (landscape)
    [SerializeField] private float bannerHeight = 0f;   // chừa thêm ở đáy cho ads banner (px theo reference resolution)

    private RectTransform rt;
    private void Awake() { rt = (RectTransform)transform; Apply(); }
    private void OnEnable()
    {
        if (rt == null) rt = (RectTransform)transform;
        ScreenLayoutWatcher.AddListener(Apply);
        Apply();
    }

    private void OnDisable() => ScreenLayoutWatcher.RemoveListener(Apply);

    private void Apply()
    {
        if (Screen.width <= 0 || Screen.height <= 0) return;

        var safe = Screen.safeArea;
        var min = safe.position;
        var max = safe.position + safe.size;
        min.x /= Screen.width; max.x /= Screen.width;
        min.y /= Screen.height; max.y /= Screen.height;

        var aMin = rt.anchorMin;
        var aMax = rt.anchorMax;
        if (applyBottom) aMin.y = min.y;
        if (applyTop) aMax.y = max.y;
        if (applySides) { aMin.x = min.x; aMax.x = max.x; }
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;

        // căn khít vùng đã neo; chừa bannerHeight ở đáy
        rt.offsetMin = new Vector2(applySides ? 0f : rt.offsetMin.x, bannerHeight);
        rt.offsetMax = new Vector2(applySides ? 0f : rt.offsetMax.x, 0f);
    }
}
