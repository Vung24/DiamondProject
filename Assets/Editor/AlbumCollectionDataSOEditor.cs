using System;
using System.Collections.Generic;
using System.IO;
using DongA.GameDatas;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AlbumCollectionDataSO))]
public sealed class AlbumCollectionDataSOEditor : Editor
{
    private const string ScreenshotFolder = "Assets/00Game/05OutResource/Screenshot level";

    public override void OnInspectorGUI()
    {
        DrawImportTool();
        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    private void DrawImportTool()
    {
        EditorGUILayout.LabelField("Album Picture Tool", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Gán Display Sprite từ Screenshot level theo Level Number. " +
            "Ví dụ: Level Number 7 sẽ dùng ảnh 007.png.",
            MessageType.Info);

        using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(ScreenshotFolder)))
        {
            if (GUILayout.Button("Gán ảnh theo Level Number", GUILayout.Height(30f)))
                AssignSpritesByLevelNumber();
        }

        if (!AssetDatabase.IsValidFolder(ScreenshotFolder))
            EditorGUILayout.HelpBox($"Không tìm thấy folder: {ScreenshotFolder}", MessageType.Error);
    }

    private void AssignSpritesByLevelNumber()
    {
        var spritesByLevel = FindSpritesByLevel(out var duplicateImageLevels);
        if (duplicateImageLevels.Count > 0)
        {
            EditorUtility.DisplayDialog(
                "Không thể gán ảnh",
                "Có nhiều ảnh trùng level: " + string.Join(", ", duplicateImageLevels) +
                ". Hãy giữ lại một ảnh cho mỗi level rồi thử lại.",
                "OK");
            return;
        }

        serializedObject.Update();
        var topics = serializedObject.FindProperty("topics");
        var missingLevels = new SortedSet<int>();
        var usedLevels = new HashSet<int>();
        var assignedCount = 0;

        Undo.RecordObject(target, "Assign Album Pictures By Level Number");

        for (var topicIndex = 0; topicIndex < topics.arraySize; topicIndex++)
        {
            var pictures = topics.GetArrayElementAtIndex(topicIndex).FindPropertyRelative("pictures");
            for (var pictureIndex = 0; pictureIndex < pictures.arraySize; pictureIndex++)
            {
                var picture = pictures.GetArrayElementAtIndex(pictureIndex);
                var levelNumber = picture.FindPropertyRelative("levelNumber").intValue;
                if (!spritesByLevel.TryGetValue(levelNumber, out var sprite))
                {
                    missingLevels.Add(levelNumber);
                    continue;
                }

                picture.FindPropertyRelative("displaySprite").objectReferenceValue = sprite;
                usedLevels.Add(levelNumber);
                assignedCount++;
            }
        }

        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
        AssetDatabase.SaveAssets();

        var message = $"Đã gán {assignedCount} ảnh theo Level Number.";
        if (missingLevels.Count > 0)
            message += $" Không tìm thấy ảnh cho level: {string.Join(", ", missingLevels)}.";

        var unusedImageCount = spritesByLevel.Count - usedLevels.Count;
        if (unusedImageCount > 0)
            message += $" Có {unusedImageCount} ảnh không được dùng vì không có Level Number tương ứng trong album.";

        Debug.Log($"[Album Picture Tool] {message}", target);
        EditorUtility.DisplayDialog("Gán ảnh hoàn tất", message, "OK");
    }

    private static Dictionary<int, Sprite> FindSpritesByLevel(out List<int> duplicateLevels)
    {
        var result = new Dictionary<int, Sprite>();
        var duplicates = new HashSet<int>();
        var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ScreenshotFolder });

        foreach (var guid in guids)
        {
            var assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (!IsDirectChild(assetPath, ScreenshotFolder))
                continue;

            var fileName = Path.GetFileNameWithoutExtension(assetPath);
            if (!int.TryParse(fileName, out var levelNumber) || levelNumber < 1)
                continue;

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
                continue;

            if (result.ContainsKey(levelNumber))
            {
                result.Remove(levelNumber);
                duplicates.Add(levelNumber);
                continue;
            }

            if (!duplicates.Contains(levelNumber))
                result.Add(levelNumber, sprite);
        }

        duplicateLevels = new List<int>(duplicates);
        duplicateLevels.Sort();
        return result;
    }

    private static bool IsDirectChild(string assetPath, string folderPath)
    {
        var parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
        return string.Equals(parent, folderPath.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }
}
