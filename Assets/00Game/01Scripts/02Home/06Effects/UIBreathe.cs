using DG.Tweening;
using UnityEngine;

namespace DongA.UI
{
    /// <summary>
    /// Hiệu ứng "thở": phóng to/thu nhỏ scale nhẹ nhàng, lặp vô hạn (yoyo) để thu hút chú ý —
    /// vd gắn vào nút Play ở Home. Tự chạy khi enable, dừng + trả scale gốc khi disable.
    /// Gắn vào BẤT KỲ UI element nào; không phụ thuộc loại nút.
    /// </summary>
    public class UIBreathe : MonoBehaviour
    {
        [Tooltip("Tỉ lệ phóng to thêm ở đỉnh (0.06 = +6%).")]
        [SerializeField] private float scaleAmplitude = 0.06f;
        [Tooltip("Thời gian 1 nửa chu kỳ (giây).")]
        [SerializeField] private float duration = 0.8f;
        [SerializeField] private Ease ease = Ease.InOutSine;
        [Tooltip("Chạy theo unscaled time (vẫn thở khi Time.timeScale = 0).")]
        [SerializeField] private bool useUnscaledTime = true;
        [Tooltip("Trễ trước khi bắt đầu thở (giây).")]
        [SerializeField] private float startDelay = 0f;

        private Tween _tween;
        private Vector3 _baseScale;
        private bool _cached;

        private void Awake()
        {
            EnsureCached();
        }

        public void EnsureCached()
        {
            if (!_cached)
            {
                _baseScale = transform.localScale;
                if (_baseScale == Vector3.zero)
                {
                    _baseScale = Vector3.one;
                }
                _cached = true;
            }
        }

        private void OnEnable()
        {
            EnsureCached();
            Play();
        }

        private void OnDisable()
        {
            _tween?.Kill();
            _tween = null;
            if (_cached) transform.localScale = _baseScale;
        }

        private void Play()
        {
            _tween?.Kill();
            transform.localScale = _baseScale;
            _tween = transform
                .DOScale(_baseScale * (1f + scaleAmplitude), Mathf.Max(0.05f, duration))
                .SetEase(ease)
                .SetLoops(-1, LoopType.Yoyo)
                .SetDelay(Mathf.Max(0f, startDelay))
                .SetUpdate(useUnscaledTime);
        }
    }
}
