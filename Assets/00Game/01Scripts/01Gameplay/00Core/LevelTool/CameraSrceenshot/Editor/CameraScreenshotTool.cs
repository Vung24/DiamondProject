#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CameraScreenshotTool : EditorWindow
{
    private const string GameSceneName = "Game";

    private Camera targetCamera;

    private bool squareMode = true;
    private int squareSize = 1080;

    private int width = 1080;
    private int height = 1080;

    private bool transparentBackground = false;
    private Color backgroundColor = Color.black;

    private string saveFolder = "Screenshots";
    [SerializeField]
    private string fileName = "capture_{1:000}.png";
    [SerializeField]
    private int captureIndex = 1;
    [SerializeField]
    private int lastCaptureIndex = 1000;

    private bool showSizeOnCamera = true;
    private bool showFrameOnCamera = true;
    private Color overlayColor = Color.cyan;

    private bool autoAdjustCamera = false;

    private float framedWorldSize = 10f;

    private enum PerspectiveAdjustMode { ChangeFOV, Dolly }
    private PerspectiveAdjustMode perspectiveAdjustMode = PerspectiveAdjustMode.Dolly;

    private float perspectiveFov = 60f;
    private float dollyDistance = 10f;
    private Transform pivot;
    private float pivotForwardOffset = 10f;

    private CameraOutputSizeGizmo.FitMode fitMode = CameraOutputSizeGizmo.FitMode.FitHeight;

    private bool excludeUIOnCapture = true;
    private string uiLayerName = "UI";

    [SerializeField]
    private bool centerCurrentLevel;
    [SerializeField]
    private float centerCurrentLevelZoom = 1f;
    [SerializeField]
    private CameraScreenshotLevelSource levelSource = CameraScreenshotLevelSource.Campaign;
    [SerializeField]
    private int levelToLoad = 1;


    [MenuItem("Tools/Camera Screenshot")]
    public static void ShowWindow()
    {
        var wnd = GetWindow<CameraScreenshotTool>();
        wnd.titleContent = new GUIContent("Camera Screenshot");
        wnd.minSize = new Vector2(460, 520);
        wnd.ApplySquareMode();
        wnd.RefreshGameSceneCamera();
    }

    private void OnEnable()
    {
        RefreshGameSceneCamera();
    }

    private void OnHierarchyChange()
    {
        RefreshGameSceneCamera();
        Repaint();
    }

    private void OnGUI()
    {
        RefreshGameSceneCamera();

        EditorGUILayout.LabelField("Camera", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("Game Scene Camera", targetCamera, typeof(Camera), true);
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Gameplay Tools", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            EditorGUI.BeginChangeCheck();
            centerCurrentLevel = EditorGUILayout.Toggle("Fit & Center Current Level", centerCurrentLevel);
            using (new EditorGUI.DisabledScope(!centerCurrentLevel))
            {
                centerCurrentLevelZoom = EditorGUILayout.Slider(
                    "Fit Zoom",
                    centerCurrentLevelZoom,
                    0.5f,
                    2f);
            }
            if (EditorGUI.EndChangeCheck())
                ApplyCenterCurrentLevel();

            levelSource = (CameraScreenshotLevelSource)EditorGUILayout.EnumPopup(
                "Level Source",
                levelSource);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Current Level: {CurrentLevelNumber}");
            if (GUILayout.Button("Next Level", GUILayout.Width(100f)))
                LoadNextLevel();
            levelToLoad = Mathf.Max(1, EditorGUILayout.IntField(levelToLoad, GUILayout.Width(55f)));
            if (GUILayout.Button("Load", GUILayout.Width(60f)))
                LoadLevel(levelToLoad);
            EditorGUILayout.EndHorizontal();
        }

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Center Current Level chỉ dùng được khi đang Play scene Game.", MessageType.Info);
        }
        else if (CameraScreenshotGameplayBridge.CenterCurrentLevel != centerCurrentLevel)
        {
            ApplyCenterCurrentLevel();
        }

        if (targetCamera == null)
        {
            EditorGUILayout.HelpBox($"Không tìm thấy Camera trong scene '{GameSceneName}'. Hãy mở hoặc load scene Game.", MessageType.Warning);
            return;
        }

        EditorGUILayout.Space(8);

        EditorGUILayout.LabelField("Output Size (pixels)", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();

        squareMode = EditorGUILayout.Toggle("Square (Width = Height)", squareMode);
        if (squareMode)
        {
            squareSize = Mathf.Max(1, EditorGUILayout.IntField("Size", squareSize));
            ApplySquareMode();
        }
        else
        {
            width = Mathf.Max(1, EditorGUILayout.IntField("Width", width));
            height = Mathf.Max(1, EditorGUILayout.IntField("Height", height));
        }

        if (EditorGUI.EndChangeCheck())
        {
            SyncOverlayToCamera();
        }

        EditorGUILayout.Space(8);

        EditorGUILayout.LabelField("Overlay on Target Camera (Scene View)", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        showSizeOnCamera = EditorGUILayout.Toggle("Show Label (WxH)", showSizeOnCamera);
        showFrameOnCamera = EditorGUILayout.Toggle("Show Frame (Crop)", showFrameOnCamera);
        overlayColor = EditorGUILayout.ColorField("Overlay Color", overlayColor);
        fitMode = (CameraOutputSizeGizmo.FitMode)EditorGUILayout.EnumPopup("Frame Fit Mode", fitMode);
        if (EditorGUI.EndChangeCheck())
        {
            SyncOverlayToCamera();
        }

        EditorGUILayout.Space(10);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Capture Options", EditorStyles.boldLabel);
        excludeUIOnCapture = EditorGUILayout.Toggle("Exclude UI (Culling Mask)", excludeUIOnCapture);
        using (new EditorGUI.DisabledScope(!excludeUIOnCapture))
        {
            uiLayerName = EditorGUILayout.TextField("UI Layer Name", uiLayerName);
        }


        EditorGUILayout.LabelField("Camera Framing (Adjust camera in editor)", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        autoAdjustCamera = EditorGUILayout.Toggle("Auto Adjust Camera", autoAdjustCamera);
        framedWorldSize = EditorGUILayout.FloatField("Framed World Size (Square)", Mathf.Max(0.01f, framedWorldSize));

        if (targetCamera.orthographic)
        {
            EditorGUILayout.HelpBox("Orthographic: tool sẽ set orthographicSize để khung crop vuông có chiều cao = Framed World Size.", MessageType.None);
        }
        else
        {
            perspectiveAdjustMode = (PerspectiveAdjustMode)EditorGUILayout.EnumPopup("Perspective Adjust", perspectiveAdjustMode);

            if (perspectiveAdjustMode == PerspectiveAdjustMode.ChangeFOV)
            {
                perspectiveFov = EditorGUILayout.Slider("Field Of View", perspectiveFov, 1f, 179f);
            }
            else
            {
                dollyDistance = EditorGUILayout.FloatField("Dolly Distance", Mathf.Max(0.01f, dollyDistance));
                pivot = (Transform)EditorGUILayout.ObjectField("Pivot (optional)", pivot, typeof(Transform), true);
                if (pivot == null)
                    pivotForwardOffset = EditorGUILayout.FloatField("Pivot Forward Offset", Mathf.Max(0.01f, pivotForwardOffset));
            }

            EditorGUILayout.HelpBox("Perspective: tool sẽ đảm bảo khung crop vuông (theo Frame Fit Mode) ôm vừa Framed World Size.", MessageType.None);
        }

        if (EditorGUI.EndChangeCheck())
        {
            if (autoAdjustCamera) ApplyCameraFraming();
            SyncOverlayToCamera();
        }

        if (autoAdjustCamera && GUILayout.Button("Apply Camera Framing Now"))
        {
            ApplyCameraFraming();
            SyncOverlayToCamera();
        }

        EditorGUILayout.Space(10);

        EditorGUILayout.LabelField("Background", EditorStyles.boldLabel);
        transparentBackground = EditorGUILayout.Toggle("Transparent (PNG)", transparentBackground);
        using (new EditorGUI.DisabledScope(transparentBackground))
        {
            backgroundColor = EditorGUILayout.ColorField("Background Color", backgroundColor);
        }

        EditorGUILayout.Space(10);

        EditorGUILayout.LabelField("Save", EditorStyles.boldLabel);
        saveFolder = EditorGUILayout.TextField("Folder (relative)", saveFolder);
        fileName = EditorGUILayout.TextField("File name format", fileName);
        captureIndex = Mathf.Max(1, EditorGUILayout.IntField("Current Number", captureIndex));
        lastCaptureIndex = Mathf.Max(1, EditorGUILayout.IntField("Last Number", lastCaptureIndex));
        EditorGUILayout.HelpBox("Format: {0} = date/time, {1} = capture number. Example: capture_{1:000}.png", MessageType.None);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Open Folder"))
        {
            var abs = GetAbsoluteFolderPath();
            EnsureFolderExists(abs);
            EditorUtility.RevealInFinder(abs);
        }

        using (new EditorGUI.DisabledScope(captureIndex > lastCaptureIndex))
        {
            if (GUILayout.Button("Capture", GUILayout.Height(28)))
            {
                if (squareMode) ApplySquareMode();

                if (autoAdjustCamera) ApplyCameraFraming();
                SyncOverlayToCamera();
                Capture();
            }
        }
        EditorGUILayout.EndHorizontal();

        if (captureIndex > lastCaptureIndex)
            EditorGUILayout.HelpBox($"Đã capture đủ đến {lastCaptureIndex:000}.", MessageType.Info);

        if (squareMode)
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox($"Square output: {width} x {height}", MessageType.None);
        }
    }

    private void ApplySquareMode()
    {
        width = squareSize;
        height = squareSize;
    }

    private void RefreshGameSceneCamera()
    {
        if (targetCamera != null &&
            targetCamera.gameObject.scene.IsValid() &&
            targetCamera.gameObject.scene.name == GameSceneName)
        {
            return;
        }

        Camera gameCamera = FindCameraInGameScene();
        if (gameCamera == targetCamera) return;

        targetCamera = gameCamera;
        if (targetCamera != null)
        {
            perspectiveFov = targetCamera.fieldOfView;
            SyncOverlayToCamera();
        }
    }

    private static Camera FindCameraInGameScene()
    {
        Scene gameScene = SceneManager.GetSceneByName(GameSceneName);
        if (!gameScene.IsValid() || !gameScene.isLoaded) return null;

        Camera firstCamera = null;
        foreach (GameObject root in gameScene.GetRootGameObjects())
        {
            Camera[] cameras = root.GetComponentsInChildren<Camera>(true);
            foreach (Camera camera in cameras)
            {
                if (firstCamera == null) firstCamera = camera;
                if (camera.CompareTag("MainCamera")) return camera;
            }
        }

        return firstCamera;
    }

    private void ApplyCenterCurrentLevel()
    {
        if (!Application.isPlaying) return;

        CameraScreenshotGameplayBridge.SetCenterCurrentLevel(
            centerCurrentLevel,
            centerCurrentLevelZoom);
        SceneView.RepaintAll();
    }

    private void LoadNextLevel()
    {
        if (!Application.isPlaying) return;

        int nextLevel = CurrentLevelNumber + 1;
        if (!CameraScreenshotGameplayBridge.LoadNextLevel(levelSource, CurrentLevelNumber)) return;

        levelToLoad = levelSource == CameraScreenshotLevelSource.Campaign
            ? GamePrefs.Level
            : nextLevel;
        Repaint();
        SceneView.RepaintAll();
    }

    private void LoadLevel(int levelNumber)
    {
        if (!Application.isPlaying) return;

        if (!CameraScreenshotGameplayBridge.LoadLevel(levelNumber, levelSource)) return;

        levelToLoad = levelSource == CameraScreenshotLevelSource.Campaign
            ? GamePrefs.Level
            : levelNumber;
        Repaint();
        SceneView.RepaintAll();
    }

    private int CurrentLevelNumber => levelSource == CameraScreenshotLevelSource.Campaign
        ? Mathf.Max(1, GamePrefs.Level)
        : Mathf.Max(1, levelToLoad);

    private void ApplyCameraFraming()
    {
        if (targetCamera == null) return;

        Undo.RecordObject(targetCamera, "Apply Camera Framing");

        float outAspect = (float)width / height;

        if (targetCamera.orthographic)
        {

            float desiredCropH;
            float desiredCropW;

            if (fitMode == CameraOutputSizeGizmo.FitMode.FitHeight)
            {
                desiredCropH = framedWorldSize;
                desiredCropW = desiredCropH * outAspect;
            }
            else
            {
                desiredCropW = framedWorldSize;
                desiredCropH = desiredCropW / outAspect;
            }

            float fullHNeeded = Mathf.Max(desiredCropH, desiredCropW / targetCamera.aspect);
            targetCamera.orthographicSize = fullHNeeded * 0.5f;
        }
        else
        {
            Vector3 pivotPos = pivot != null
                ? pivot.position
                : targetCamera.transform.position + targetCamera.transform.forward * pivotForwardOffset;

            if (perspectiveAdjustMode == PerspectiveAdjustMode.Dolly)
            {
                Vector3 dir = (targetCamera.transform.position - pivotPos).normalized;
                if (dir.sqrMagnitude < 1e-6f) dir = -targetCamera.transform.forward;

                targetCamera.transform.position = pivotPos + dir * dollyDistance;
                targetCamera.transform.LookAt(pivotPos);
            }
            else
            {
                targetCamera.fieldOfView = perspectiveFov;
            }

            float distance = Vector3.Distance(targetCamera.transform.position, pivotPos);
            distance = Mathf.Max(distance, 0.01f);

            float fullH = 2f * distance * Mathf.Tan(targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float fullW = fullH * targetCamera.aspect;

            float cropH, cropW;
            if (fitMode == CameraOutputSizeGizmo.FitMode.FitHeight)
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

            float targetCropSize = framedWorldSize;

            if (perspectiveAdjustMode == PerspectiveAdjustMode.Dolly)
            {
                float scaleNow = (fitMode == CameraOutputSizeGizmo.FitMode.FitHeight) ? cropH : cropW;
                if (scaleNow < 1e-6f) return;

                float k = targetCropSize / scaleNow;
                float newDist = distance * k;

                Vector3 back = (targetCamera.transform.position - pivotPos).normalized;
                targetCamera.transform.position = pivotPos + back * newDist;
                targetCamera.transform.LookAt(pivotPos);
            }
            else
            {
                float desiredFullH = (fitMode == CameraOutputSizeGizmo.FitMode.FitHeight)
                    ? targetCropSize
                    : targetCropSize / targetCamera.aspect;

                float newFov = 2f * Mathf.Atan((desiredFullH * 0.5f) / distance) * Mathf.Rad2Deg;
                targetCamera.fieldOfView = Mathf.Clamp(newFov, 1f, 179f);
            }
        }

        EditorUtility.SetDirty(targetCamera);
        SceneView.RepaintAll();
    }

    private void SyncOverlayToCamera()
    {
        if (targetCamera == null) return;

        var gizmo = targetCamera.GetComponent<CameraOutputSizeGizmo>();

        if (showSizeOnCamera || showFrameOnCamera)
        {
            if (gizmo == null)
                gizmo = Undo.AddComponent<CameraOutputSizeGizmo>(targetCamera.gameObject);

            Undo.RecordObject(gizmo, "Update Camera Output Gizmo");

            gizmo.outputWidth = width;
            gizmo.outputHeight = height;
            gizmo.showLabel = showSizeOnCamera;
            gizmo.showFrame = showFrameOnCamera;
            gizmo.frameColor = overlayColor;
            gizmo.fitMode = fitMode;

            EditorUtility.SetDirty(gizmo);
        }
        else
        {
            if (gizmo != null)
                Undo.DestroyObjectImmediate(gizmo);
        }

        SceneView.RepaintAll();
    }

    private void Capture()
    {
        var folderAbs = GetAbsoluteFolderPath();
        EnsureFolderExists(folderAbs);

        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        {
            antiAliasing = 1
        };

        var prevRT = RenderTexture.active;
        var prevTargetTexture = targetCamera.targetTexture;
        var prevClearFlags = targetCamera.clearFlags;
        var prevBgColor = targetCamera.backgroundColor;
        var prevCullingMask = targetCamera.cullingMask;


        try
        {
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = transparentBackground
                ? new Color(0, 0, 0, 0)
                : backgroundColor;

            targetCamera.targetTexture = rt;
            RenderTexture.active = rt;

            if (excludeUIOnCapture)
            {
                int uiLayer = LayerMask.NameToLayer(uiLayerName);
                if (uiLayer >= 0)
                {
                    targetCamera.cullingMask = prevCullingMask & ~(1 << uiLayer);
                }
                else
                {
                    Debug.LogWarning($"[CameraScreenshotTool] Layer '{uiLayerName}' not found. UI not excluded.");
                }
            }


            targetCamera.Render();

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply(false, false);

            var png = tex.EncodeToPNG();
            DestroyImmediate(tex);

            var finalName = string.Format(fileName, System.DateTime.Now, captureIndex);
            if (!finalName.EndsWith(".png")) finalName += ".png";

            var fullPath = Path.Combine(folderAbs, finalName);
            File.WriteAllBytes(fullPath, png);
            captureIndex++;

            AssetDatabase.Refresh();

            Debug.Log($"[CameraScreenshotTool] Saved: {fullPath}");
            EditorUtility.RevealInFinder(fullPath);
        }
        finally
        {
            targetCamera.cullingMask = prevCullingMask;
            targetCamera.targetTexture = prevTargetTexture;
            targetCamera.clearFlags = prevClearFlags;
            targetCamera.backgroundColor = prevBgColor;
            RenderTexture.active = prevRT;

            rt.Release();
            DestroyImmediate(rt);
        }
    }

    private string GetAbsoluteFolderPath()
    {
        var projectRoot = Directory.GetParent(Application.dataPath)!.FullName;
        return Path.Combine(projectRoot, saveFolder);
    }

    private static void EnsureFolderExists(string absPath)
    {
        if (!Directory.Exists(absPath))
            Directory.CreateDirectory(absPath);
    }
}
#endif
