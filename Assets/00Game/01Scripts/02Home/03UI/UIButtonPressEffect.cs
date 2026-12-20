using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DongA.UI
{
    /// <summary>
    /// Hiệu ứng nhấn nút: khi click, nút thu NHỎ lại rồi bật TO trở lại (punch scale).
    /// Gắn trực tiếp vào bất kỳ UI nhận raycast (Button/Image) — bắt click qua EventSystem,
    /// KHÔNG cần wire onClick. Có thể gọi tay Play() từ code/onClick nếu muốn.
    ///
    /// Lưu ý: nếu cùng object đã có hiệu ứng đổi scale liên tục (vd [[UIBreathe]]) thì 2 tween
    /// sẽ tranh nhau localScale — nên gắn lên 2 object khác nhau (vd breathe ở cha, press ở con).
    /// </summary>
    [DisallowMultipleComponent]
    public class UIButtonPressEffect : MonoBehaviour, IPointerClickHandler
    {
        [Tooltip("Độ thu nhỏ ở đáy punch (0.1 = nhỏ lại ~10%).")]
        [SerializeField] private float punchAmount = 0.1f;
        [Tooltip("Thời gian hiệu ứng (giây).")]
        [SerializeField] private float duration = 0.25f;
        [Tooltip("Số lần rung trong punch (càng cao càng giật).")]
        [SerializeField] private int vibrato = 6;
        [Tooltip("Độ nảy 0..1 (càng cao càng vượt biên rồi mới ổn định).")]
        [SerializeField] private float elasticity = 0.5f;
        [Tooltip("Chạy theo unscaled time (vẫn chạy khi game pause).")]
        [SerializeField] private bool useUnscaledTime = true;

        private Tween _tween;
        private Vector3 _baseScale;
        private bool _cached;

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (_baseScale == Vector3.zero)
            {
                _baseScale = Vector3.one;
            }
            _cached = true;
        }

        public void OnPointerClick(PointerEventData eventData) => Play();

        /// <summary>Cập nhật lại scale gốc theo scale hiện tại — gọi khi chủ động đổi scale nền của object
        /// (vd reveal phóng giáo lên 1.2) để punch khi click không kéo về scale cũ.</summary>
        public void RecacheBaseScale()
        {
            _baseScale = transform.localScale;
            if (_baseScale == Vector3.zero)
            {
                _baseScale = Vector3.one;
            }
            _cached = true;
        }

        /// <summary>Phát hiệu ứng nhấn. Có thể gắn vào Button.onClick (UnityEvent) nếu cần.</summary>
        public void Play()
        {
            if (!_cached || _baseScale == Vector3.zero)
            {
                _baseScale = transform.localScale;
                if (_baseScale == Vector3.zero)
                {
                    _baseScale = Vector3.one;
                }
                _cached = true;
            }
            _tween?.Kill();
            transform.localScale = _baseScale;
            _tween = transform
                .DOPunchScale(_baseScale * -Mathf.Abs(punchAmount), Mathf.Max(0.05f, duration), vibrato, elasticity)
                .SetUpdate(useUnscaledTime)
                .OnComplete(() => transform.localScale = _baseScale);
        }

        private void OnDisable()
        {
            _tween?.Kill();
            _tween = null;
            if (_cached) transform.localScale = _baseScale;
        }
    }
}
