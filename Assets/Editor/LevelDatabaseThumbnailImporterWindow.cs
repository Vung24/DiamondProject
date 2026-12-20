#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using DongA.GameDatas;
using UnityEditor;
using UnityEngine;

public sealed class LevelDatabaseThumbnailImporterWindow : EditorWindow
{
    private const string DefaultDatabasePath = "Assets/00Game/04SO/LevelDatabase.asset";
    private const string DefaultFolderPath = "Assets/00Game/05OutResource/Screenshot level";

    [SerializeField] private LevelDatabaseSO levelDatabase;
    [SerializeField] private DefaultAsset sourceFolder;
    [SerializeField] private bool includeSubfolders = true;

    private Vector2 scrollPosition;
    private ScanResult lastScan;

    [MenuItem("Tools/Level Database/Import Thumbnails")]
    private static void Open()
    {
        LevelDatabaseThumbnailImporterWindow window =
            GetWindow<LevelDatabaseThumbnailImporterWindow>("Level Thumbnails");
        window.minSize = new Vector2(520f, 360f);
        window.TryAssignDefaults();
    }

    private void OnEnable()
    {
        TryAssignDefaults();
    }

    private void OnSelectionChange()
    {
        if (Selection.activeObject is LevelDatabaseSO selectedDatabase)
        {
            levelDatabase = selectedDatabase;
            lastScan = null;
            Repaint();
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Import thumbnail theo index", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Tên file dạng số được dùng làm level number. Ví dụ: 001.png -> index 0, " +
            "002.png -> index 1. Các tên không hoàn toàn là số sẽ được bỏ qua.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        levelDatabase = (LevelDatabaseSO)EditorGUILayout.ObjectField(
            "Level Database", levelDatabase, typeof(LevelDatabaseSO), false);

        EditorGUILayout.BeginHorizontal();
        sourceFolder = (DefaultAsset)EditorGUILayout.ObjectField(
            "Folder ảnh", sourceFolder, typeof(DefaultAsset), false);
        if (GUILayout.Button("Chọn folder...", GUILayout.Width(105f)))
        {
            SelectFolder();
        }
        EditorGUILayout.EndHorizontal();

        includeSubfolders = EditorGUILayout.Toggle("Quét subfolder", includeSubfolders);
        if (EditorGUI.EndChangeCheck())
        {
            lastScan = null;
        }

        string folderPath = GetFolderPath();
        if (!string.IsNullOrEmpty(folderPath))
        {
            EditorGUILayout.LabelField("Path", folderPath);
        }

        EditorGUILayout.Space(8f);
        using (new EditorGUI.DisabledScope(levelDatabase == null || string.IsNullOrEmpty(folderPath)))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Kiểm tra", GUILayout.Height(28f)))
            {
                lastScan = Scan(folderPath);
            }

            if (GUILayout.Button("Gán vào LevelDatabaseSO", GUILayout.Height(28f)))
            {
                Import(folderPath);
            }
            EditorGUILayout.EndHorizontal();
        }

        DrawScanResult();
    }

    private void DrawScanResult()
    {
        if (lastScan == null) return;

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Kết quả kiểm tra", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Ảnh hợp lệ", lastScan.spritesByLevel.Count.ToString());
        EditorGUILayout.LabelField("Tên file bị bỏ qua", lastScan.ignoredPaths.Count.ToString());
        EditorGUILayout.LabelField("Level bị trùng", lastScan.duplicateLevels.Count.ToString());

        if (lastScan.duplicateLevels.Count == 0 && lastScan.ignoredPaths.Count == 0) return;

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, GUILayout.MaxHeight(150f));
        foreach (int levelNumber in lastScan.duplicateLevels)
        {
            EditorGUILayout.HelpBox($"Trùng level {levelNumber:000}; level này sẽ không được gán.", MessageType.Error);
        }

        foreach (string ignoredPath in lastScan.ignoredPaths)
        {
            EditorGUILayout.LabelField($"Bỏ qua: {ignoredPath}", EditorStyles.miniLabel);
        }
        EditorGUILayout.EndScrollView();
    }

    private void Import(string folderPath)
    {
        lastScan = Scan(folderPath);
        if (lastScan.duplicateLevels.Count > 0)
        {
            EditorUtility.DisplayDialog(
                "Không thể import",
                "Có nhiều ảnh cùng số level. Hãy đổi tên hoặc xóa file trùng rồi thử lại.",
                "OK");
            return;
        }

        SerializedObject serializedDatabase = new SerializedObject(levelDatabase);
        SerializedProperty levels = serializedDatabase.FindProperty("_predefinedLevels");
        if (levels == null)
        {
            Debug.LogError("[Level Thumbnail Importer] Không tìm thấy _predefinedLevels.", levelDatabase);
            return;
        }

        int assignedCount = 0;
        int outsideDatabaseCount = 0;
        Undo.RecordObject(levelDatabase, "Import Level Thumbnails");

        foreach (KeyValuePair<int, Sprite> pair in lastScan.spritesByLevel)
        {
            int index = pair.Key - 1;
            if (index < 0 || index >= levels.arraySize)
            {
                outsideDatabaseCount++;
                continue;
            }

            SerializedProperty entry = levels.GetArrayElementAtIndex(index);
            SerializedProperty thumbnail = entry.FindPropertyRelative("thumbnailSprite");
            SerializedProperty levelNumber = entry.FindPropertyRelative("levelNumber");
            if (thumbnail == null) continue;

            thumbnail.objectReferenceValue = pair.Value;
            if (levelNumber != null)
            {
                levelNumber.intValue = index + 1;
            }
            assignedCount++;
        }

        serializedDatabase.ApplyModifiedProperties();
        EditorUtility.SetDirty(levelDatabase);
        AssetDatabase.SaveAssets();

        string message = $"Đã gán {assignedCount} thumbnail theo index.";
        if (outsideDatabaseCount > 0)
        {
            message += $" Bỏ qua {outsideDatabaseCount} ảnh nằm ngoài số phần tử của database.";
        }

        Debug.Log($"[Level Thumbnail Importer] {message}", levelDatabase);
        EditorUtility.DisplayDialog("Import hoàn tất", message, "OK");
    }

    private ScanResult Scan(string folderPath)
    {
        var result = new ScanResult();
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folderPath });

        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (!includeSubfolders && !IsDirectChild(assetPath, folderPath)) continue;

            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            if (!int.TryParse(fileName, out int levelNumber) || levelNumber <= 0)
            {
                result.ignoredPaths.Add(assetPath);
                continue;
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
            {
                result.ignoredPaths.Add(assetPath + " (Texture Type chưa phải Sprite)");
                continue;
            }

            if (result.spritesByLevel.ContainsKey(levelNumber))
            {
                result.spritesByLevel.Remove(levelNumber);
                result.duplicateLevels.Add(levelNumber);
                continue;
            }

            if (!result.duplicateLevels.Contains(levelNumber))
            {
                result.spritesByLevel.Add(levelNumber, sprite);
            }
        }

        result.duplicateLevels.Sort();
        result.ignoredPaths.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    private void SelectFolder()
    {
        string currentPath = GetFolderPath();
        string absoluteStartPath = string.IsNullOrEmpty(currentPath)
            ? Application.dataPath
            : Path.GetFullPath(currentPath);

        string selectedAbsolutePath = EditorUtility.OpenFolderPanel(
            "Chọn folder chứa thumbnail", absoluteStartPath, string.Empty);
        if (string.IsNullOrEmpty(selectedAbsolutePath)) return;

        string normalizedSelected = selectedAbsolutePath.Replace('\\', '/');
        string normalizedAssets = Application.dataPath.Replace('\\', '/');
        if (!normalizedSelected.Equals(normalizedAssets, StringComparison.OrdinalIgnoreCase) &&
            !normalizedSelected.StartsWith(normalizedAssets + "/", StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog(
                "Folder không hợp lệ",
                "Folder phải nằm bên trong Assets của project.",
                "OK");
            return;
        }

        string assetPath = "Assets" + normalizedSelected.Substring(normalizedAssets.Length);
        sourceFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(assetPath);
        lastScan = null;
    }

    private string GetFolderPath()
    {
        if (sourceFolder == null) return string.Empty;
        string path = AssetDatabase.GetAssetPath(sourceFolder);
        return AssetDatabase.IsValidFolder(path) ? path : string.Empty;
    }

    private static bool IsDirectChild(string assetPath, string folderPath)
    {
        string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
        return string.Equals(parent, folderPath.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }

    private void TryAssignDefaults()
    {
        if (levelDatabase == null)
        {
            levelDatabase = Selection.activeObject as LevelDatabaseSO;
            if (levelDatabase == null)
            {
                levelDatabase = AssetDatabase.LoadAssetAtPath<LevelDatabaseSO>(DefaultDatabasePath);
            }
        }

        if (sourceFolder == null)
        {
            sourceFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(DefaultFolderPath);
        }
    }

    [Serializable]
    private sealed class ScanResult
    {
        public readonly Dictionary<int, Sprite> spritesByLevel = new Dictionary<int, Sprite>();
        public readonly List<int> duplicateLevels = new List<int>();
        public readonly List<string> ignoredPaths = new List<string>();
    }
}
#endif
