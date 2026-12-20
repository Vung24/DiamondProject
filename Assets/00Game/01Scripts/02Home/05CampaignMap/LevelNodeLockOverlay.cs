using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    // Owns the grey veil shown over a locked level preview. The overlay is created
    // inside the thumbnail viewport so it never covers the level number or badges.
    public sealed class LevelNodeLockOverlay : MonoBehaviour
    {
        [SerializeField] private RectTransform _thumbnailViewport;
        [SerializeField] private Graphic _thumbnailGraphic;
        [SerializeField] private Material _grayscaleMaterial;
        [SerializeField] private Image _overlay;
        [SerializeField] private Color _lockedColor = new Color(0.35f, 0.35f, 0.35f, 0.68f);

        private readonly Dictionary<Graphic, Material> _originalMaterials =
            new Dictionary<Graphic, Material>();

        public void Initialize(RectTransform thumbnailViewport, Graphic thumbnailGraphic)
        {
            if (_thumbnailViewport == null)
                _thumbnailViewport = thumbnailViewport;
            if (_thumbnailGraphic == null)
                _thumbnailGraphic = thumbnailGraphic;

            if (_grayscaleMaterial == null) EnsureOverlay();
        }

        public void SetLocked(bool isLocked)
        {
            if (_thumbnailViewport != null && _grayscaleMaterial != null)
            {
                ApplyMaterialToPreview(isLocked);
                if (_overlay != null) _overlay.gameObject.SetActive(false);
                return;
            }

            EnsureOverlay();
            if (_overlay == null) return;

            _overlay.color = _lockedColor;
            _overlay.gameObject.SetActive(isLocked);
            if (isLocked) _overlay.transform.SetAsLastSibling();
        }

        private void ApplyMaterialToPreview(bool isLocked)
        {
            RemoveDestroyedGraphics();

            var graphics = _thumbnailViewport.GetComponentsInChildren<Graphic>(true);
            foreach (var graphic in graphics)
            {
                if (graphic == null || graphic == _overlay) continue;

                if (isLocked)
                {
                    if (!_originalMaterials.ContainsKey(graphic))
                        _originalMaterials.Add(graphic, graphic.material);
                    graphic.material = _grayscaleMaterial;
                }
                else if (_originalMaterials.TryGetValue(graphic, out var originalMaterial))
                {
                    graphic.material = originalMaterial;
                }
            }

            if (!isLocked) _originalMaterials.Clear();
        }

        private void RemoveDestroyedGraphics()
        {
            if (_originalMaterials.Count == 0) return;

            var destroyed = new List<Graphic>();
            foreach (var pair in _originalMaterials)
                if (pair.Key == null) destroyed.Add(pair.Key);
            foreach (var graphic in destroyed)
                _originalMaterials.Remove(graphic);
        }

        private void EnsureOverlay()
        {
            if (_overlay != null || _thumbnailViewport == null) return;
            Debug.LogError(
                "LevelNodeLockOverlay: assign a grayscale material or a prebuilt overlay Image.",
                this);
        }
    }
}
