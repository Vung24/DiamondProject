using Coffee.UIExtensions;
using UnityEngine;

public sealed class FullscreenParticleFitter : MonoBehaviour
{
    private static readonly Vector2 DefaultReferenceResolution = new(1080f, 2160f);

    [SerializeField] private float scaleMultiplier = 1.1f;

    private RectTransform viewport;
    private Vector2 referenceResolution = DefaultReferenceResolution;
    private UIParticle[] particles;
    private Vector3[] baseScales;
    private Vector2 lastViewportSize = new(float.NaN, float.NaN);

    public float ScaleMultiplier
    {
        get => scaleMultiplier;
        set { scaleMultiplier = value; RefreshFit(force: true); }
    }

    public void Configure(RectTransform targetViewport, Vector2 targetReferenceResolution = default, float customScaleMultiplier = -1f)
    {
        viewport = targetViewport;
        referenceResolution = targetReferenceResolution.x > 0f && targetReferenceResolution.y > 0f
            ? targetReferenceResolution
            : DefaultReferenceResolution;

        if (customScaleMultiplier > 0f)
            scaleMultiplier = customScaleMultiplier;

        if (particles == null || particles.Length == 0) CaptureParticles();
        RefreshFit(force: true);
    }

    private void LateUpdate()
    {
        RefreshFit(force: false);
    }

    public void CaptureParticles()
    {
        particles = GetComponentsInChildren<UIParticle>(true);
        baseScales = new Vector3[particles.Length];
        for (var i = 0; i < particles.Length; i++)
            baseScales[i] = particles[i].scale3D;
    }

    private void RefreshFit(bool force)
    {
        if (viewport == null) return;
        if (particles == null || particles.Length == 0) CaptureParticles();
        if (particles == null || particles.Length == 0) return;

        var viewportSize = viewport.rect.size;
        if (viewportSize.x <= 0f || viewportSize.y <= 0f) return;
        if (!force && Vector2.SqrMagnitude(viewportSize - lastViewportSize) < 0.01f) return;

        lastViewportSize = viewportSize;
        var mult = Mathf.Max(0.1f, scaleMultiplier);
        var widthScale = (viewportSize.x / referenceResolution.x) * mult;
        var heightScale = (viewportSize.y / referenceResolution.y) * mult;

        for (var i = 0; i < particles.Length; i++)
        {
            if (particles[i] == null) continue;

            var transform = particles[i].transform;
            var isRotatedX = Mathf.Abs(Vector3.Dot(transform.up, Vector3.forward)) > 0.5f
                          || Mathf.Abs(Vector3.Dot(transform.forward, Vector3.up)) > 0.5f;

            if (isRotatedX)
            {
                particles[i].scale3D = new Vector3(
                    baseScales[i].x * widthScale,
                    baseScales[i].y * Mathf.Max(widthScale, heightScale),
                    baseScales[i].z * heightScale);
            }
            else
            {
                particles[i].scale3D = new Vector3(
                    baseScales[i].x * widthScale,
                    baseScales[i].y * heightScale,
                    baseScales[i].z * Mathf.Max(widthScale, heightScale));
            }
        }
    }
}
