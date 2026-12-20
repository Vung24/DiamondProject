using UnityEditor;
using UnityEngine;
using System;
using System.IO;

public class AutoBundleVersionTool : EditorWindow
{
    private string _versionName = "1.0.0";
    private int _versionCode;

    private BuildType _buildType = BuildType.AAB;

    private enum BuildType
    {
        APK,
        AAB
    }

    [MenuItem("Tools/Build/Auto Bundle Version Tool")]
    public static void ShowWindow()
    {
        GetWindow<AutoBundleVersionTool>("Auto Bundle Version Tool");
    }

    private void OnEnable()
    {
        // Load current values from PlayerSettings
        _versionName = PlayerSettings.bundleVersion;
        _versionCode = PlayerSettings.Android.bundleVersionCode;
    }

    private void OnGUI()
    {
        GUILayout.Space(10);
        GUILayout.Label("📦 Android Bundle Version Settings", EditorStyles.boldLabel);
        GUILayout.Space(5);

        // --- Version Name ---
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Version Name:", GUILayout.Width(120));
        _versionName = EditorGUILayout.TextField(_versionName);
        EditorGUILayout.EndHorizontal();

        // --- Version Code ---
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Version Code:", GUILayout.Width(120));
        _versionCode = EditorGUILayout.IntField(_versionCode);
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(10);

        // --- Buttons ---
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("💾 Save Version", GUILayout.Height(25)))
        {
            SaveVersion();
        }

        if (GUILayout.Button("⚙️ Generate Auto Code", GUILayout.Height(25)))
        {
            GenerateBundleVersionCode();
        }
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(10);
        EditorGUILayout.HelpBox(
            "Auto Code format: yyMMddHH\nExample: 25103114 → 2025-10-31 14h",
            MessageType.Info);

        GUILayout.Space(15);
        GUILayout.Label("🏗 Build", EditorStyles.boldLabel);

        _buildType = (BuildType)EditorGUILayout.EnumPopup("Build Type", _buildType);

        using (new EditorGUI.DisabledScope(!IsAndroidBuildTarget()))
        {
            if (GUILayout.Button("🚀 Build", GUILayout.Height(30)))
            {
                BuildNow();
            }
        }

        if (!IsAndroidBuildTarget())
        {
            EditorGUILayout.HelpBox("Please switch Build Target to Android to enable Build.", MessageType.Warning);
        }
    }

    private void SaveVersion()
    {
        PlayerSettings.bundleVersion = _versionName;
        PlayerSettings.Android.bundleVersionCode = _versionCode;

        Debug.Log($"✅ Saved Version → Name: {_versionName}, Code: {_versionCode}");
        EditorUtility.DisplayDialog("Saved",
            $"Saved version:\nName: {_versionName}\nCode: {_versionCode}", "OK");
    }

    private void GenerateBundleVersionCode()
    {
        string newCodeStr = DateTime.Now.ToString("yyMMddHH");
        int newCode = int.Parse(newCodeStr);

        _versionCode = newCode;

        PlayerSettings.bundleVersion = _versionName;
        PlayerSettings.Android.bundleVersionCode = newCode;

        Debug.Log($"✅ Generated Bundle Version Code: {newCode}");
        EditorUtility.DisplayDialog("Generated Bundle Version Code",
            $"Bundle Version Code set to:\n{newCode}", "OK");
    }

    private void BuildNow()
    {
        // Ensure current UI values are applied to PlayerSettings before build
        PlayerSettings.bundleVersion = _versionName;
        PlayerSettings.Android.bundleVersionCode = _versionCode;

        string productName = PlayerSettings.productName;
        string version = PlayerSettings.bundleVersion;
        int code = PlayerSettings.Android.bundleVersionCode;

        string safeProductName = MakeSafeFileName(productName);
        string safeVersion = MakeSafeFileName(version);

        string ext = _buildType == BuildType.AAB ? "aab" : "apk";
        string defaultFileName = $"{safeProductName}_{safeVersion}_{code}.{ext}";

        string title = _buildType == BuildType.AAB ? "Save Android App Bundle (.aab)" : "Save Android APK (.apk)";
        string path = EditorUtility.SaveFilePanel(title, "", defaultFileName, ext);

        if (string.IsNullOrEmpty(path))
            return;

        // Set build output type
        EditorUserBuildSettings.buildAppBundle = (_buildType == BuildType.AAB);

        // Build
        var options = new BuildPlayerOptions
        {
            scenes = GetEnabledScenes(),
            locationPathName = path,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);

        if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.Log($"✅ Build succeeded: {path}");
            EditorUtility.DisplayDialog("Build Succeeded", $"Output:\n{path}", "OK");
        }
        else
        {
            Debug.LogError($"❌ Build failed: {report.summary.result}\n{path}");
            EditorUtility.DisplayDialog("Build Failed", $"Result: {report.summary.result}\nOutput:\n{path}", "OK");
        }
    }

    private static string[] GetEnabledScenes()
    {
        var scenes = EditorBuildSettings.scenes;
        int count = 0;
        for (int i = 0; i < scenes.Length; i++)
            if (scenes[i].enabled) count++;

        var result = new string[count];
        int idx = 0;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (!scenes[i].enabled) continue;
            result[idx++] = scenes[i].path;
        }
        return result;
    }

    private static bool IsAndroidBuildTarget()
    {
        return EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
    }

    private static string MakeSafeFileName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "Unknown";
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Trim();
    }
}
