#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraOutputSizeGizmo : MonoBehaviour
{
    public int outputWidth = 1080;
    public int outputHeight = 1080;

    public bool showFrame = true;
    public bool showLabel = true;
    public Color frameColor = Color.cyan;

    public enum FitMode { FitHeight, FitWidth }
    public FitMode fitMode = FitMode.FitHeight;

    private Camera _cam;

    private void OnEnable()
    {
        _cam = GetComponent<Camera>();
        SceneView.RepaintAll();
    }

    private void OnValidate()
    {
        if (_cam == null) _cam = GetComponent<Camera>();
        SceneView.RepaintAll();
    }

    private void OnDrawGizmos()
    {
        if (_cam == null || !_cam.enabled) return;
        if (outputWidth <= 0 || outputHeight <= 0) return;

        if (showFrame) DrawCropFrame();
        if (showLabel) DrawLabel();
    }

    private void DrawCropFrame()
    {
        Gizmos.color = frameColor;

        float outAspect = (float)outputWidth / outputHeight;

        float distance = _cam.nearClipPlane + 0.05f;

        float fullH = _cam.orthographic
            ? _cam.orthographicSize * 2f
            : 2f * distance * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);

        float fullW = fullH * _cam.aspect;

        float cropW = fullW;
        float cropH = fullH;

        float fullAspect = fullW / fullH;

        if (fitMode == FitMode.FitHeight)
        {
            cropH = fullH;
            cropW = cropH * outAspect;
            cropW = Mathf.Min(cropW, fullW);
        }
        else
        {
            cropW = fullW;
            cropH = cropW / outAspect;
            cropH = Mathf.Min(cropH, fullH);
        }

        Vector3 center = _cam.transform.position + _cam.transform.forward * distance;
        Quaternion rot = _cam.transform.rotation;

        Vector3[] corners =
        {
            center + rot * new Vector3(-cropW/2, -cropH/2, 0),
            center + rot * new Vector3(-cropW/2,  cropH/2, 0),
            center + rot * new Vector3( cropW/2,  cropH/2, 0),
            center + rot * new Vector3( cropW/2, -cropH/2, 0),
        };

        for (int i = 0; i < 4; i++)
            Gizmos.DrawLine(corners[i], corners[(i + 1) % 4]);
    }

    private void DrawLabel()
    {
        Handles.color = frameColor;

        string text = $"{outputWidth} x {outputHeight}  | Fit: {fitMode}";
        Vector3 pos = _cam.transform.position + _cam.transform.forward * (_cam.nearClipPlane + 0.06f);

        var style = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
        style.normal.textColor = frameColor;

        Handles.Label(pos, text, style);
    }
}
#endif
