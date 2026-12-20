using UnityEngine;

[DefaultExecutionOrder(-1000)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class OrthographicCameraAspectFitter : MonoBehaviour
{
    [SerializeField] private Vector2 referenceResolution = new(1080f, 2160f);
    [SerializeField, Min(0.01f)] private float referenceOrthographicSize = 5f;
    [SerializeField] private bool onlyExpandView = true;

    private Camera targetCamera;

    private void Awake()
    {
        Apply();
    }

    private void OnEnable()
    {
        Apply();
    }

    public void Apply()
    {
        if (targetCamera == null)
            targetCamera = GetComponent<Camera>();

        if (targetCamera == null || !targetCamera.orthographic)
            return;

        var referenceWidth = Mathf.Max(1f, referenceResolution.x);
        var referenceHeight = Mathf.Max(1f, referenceResolution.y);
        var referenceAspect = referenceWidth / referenceHeight;
        var screenAspect = Mathf.Max(0.0001f, targetCamera.aspect);

        var sizeForWidth = referenceOrthographicSize * referenceAspect / screenAspect;
        targetCamera.orthographicSize = onlyExpandView
            ? Mathf.Max(referenceOrthographicSize, sizeForWidth)
            : sizeForWidth;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        referenceResolution.x = Mathf.Max(1f, referenceResolution.x);
        referenceResolution.y = Mathf.Max(1f, referenceResolution.y);
        referenceOrthographicSize = Mathf.Max(0.01f, referenceOrthographicSize);

        if (!Application.isPlaying)
            Apply();
    }
#endif
}
