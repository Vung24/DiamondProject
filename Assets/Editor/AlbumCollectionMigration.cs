using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using DongA.GameDatas;
using UnityEditor;
using UnityEngine;

public static class AlbumCollectionMigration
{
    private const string AlbumPath = "Assets/00Game/04SO/AlbumCollectionDataSO.asset";
    private const string LevelFolder = "Assets/00Game/03Data/Resources/Levels";

    private sealed class Link
    {
        public string TopicId;
        public string PictureId;
    }

    [MenuItem("DiamondPuzzle/Album/Migrate Collection Links")]
    public static void MigrateCollectionLinks()
    {
        var album = AssetDatabase.LoadAssetAtPath<AlbumCollectionDataSO>(AlbumPath);
        if (album == null)
        {
            EditorUtility.DisplayDialog("Album Migration", $"Album database not found:\n{AlbumPath}", "OK");
            return;
        }

        var linksByLevel = new Dictionary<int, Link>();
        var errors = new List<string>();
        var serializedAlbum = new SerializedObject(album);
        var topics = serializedAlbum.FindProperty("topics");

        for (var topicIndex = 0; topicIndex < topics.arraySize; topicIndex++)
        {
            var topic = topics.GetArrayElementAtIndex(topicIndex);
            var topicId = topic.FindPropertyRelative("id").stringValue.Trim();
            var pictures = topic.FindPropertyRelative("pictures");

            for (var pictureIndex = 0; pictureIndex < pictures.arraySize; pictureIndex++)
            {
                var picture = pictures.GetArrayElementAtIndex(pictureIndex);
                var pictureId = picture.FindPropertyRelative("id").stringValue.Trim();
                var sprite = picture.FindPropertyRelative("displaySprite").objectReferenceValue as Sprite;
                var spritePath = sprite != null ? AssetDatabase.GetAssetPath(sprite) : "";
                var fileName = Path.GetFileNameWithoutExtension(spritePath);

                if (!int.TryParse(fileName, out var campaignLevel) || campaignLevel < 1)
                {
                    errors.Add($"{topicId}/{pictureId}: cannot read a level number from '{spritePath}'.");
                    continue;
                }

                if (linksByLevel.ContainsKey(campaignLevel))
                {
                    errors.Add($"Level {campaignLevel} is linked by more than one album picture.");
                    continue;
                }

                picture.FindPropertyRelative("levelNumber").intValue = campaignLevel;
                linksByLevel.Add(campaignLevel, new Link
                {
                    TopicId = topicId,
                    PictureId = pictureId
                });
            }
        }

        if (errors.Count > 0)
        {
            EditorUtility.DisplayDialog("Album Migration Failed", string.Join("\n", errors), "OK");
            return;
        }

        serializedAlbum.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(album);

        var updatedLevels = 0;
        foreach (var path in Directory.GetFiles(LevelFolder, "level_*.json", SearchOption.TopDirectoryOnly))
        {
            var match = Regex.Match(Path.GetFileNameWithoutExtension(path), @"^level_(\d+)$", RegexOptions.IgnoreCase);
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out var campaignLevel))
                continue;

            if (!linksByLevel.TryGetValue(campaignLevel, out var link))
            {
                errors.Add($"Level {campaignLevel} has no album picture.");
                continue;
            }

            var json = File.ReadAllText(path);
            json = UpsertStringProperty(json, "collectionTopicId", link.TopicId);
            json = UpsertStringProperty(json, "collectionPictureId", link.PictureId);
            File.WriteAllText(path, json, new UTF8Encoding(false));
            updatedLevels++;
        }

        if (errors.Count > 0)
        {
            EditorUtility.DisplayDialog("Album Migration Incomplete", string.Join("\n", errors), "OK");
            return;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        CollectionLevelConnector.ClearCache();
        EditorUtility.DisplayDialog(
            "Album Migration Complete",
            $"Updated {linksByLevel.Count} album pictures and {updatedLevels} level JSON files.",
            "OK");
    }

    private static string UpsertStringProperty(string json, string propertyName, string value)
    {
        var escapedValue = value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        var propertyPattern = $"(?m)^([ \\t]*)\"{Regex.Escape(propertyName)}\"[ \\t]*:[ \\t]*\"[^\"]*\"[ \\t]*,?[ \\t]*\\r?$";
        if (Regex.IsMatch(json, propertyPattern))
            return Regex.Replace(
                json,
                propertyPattern,
                match => $"{match.Groups[1].Value}\"{propertyName}\": \"{escapedValue}\",");

        var namePattern = "(?m)^([ \\t]*)\"name\"[ \\t]*:[ \\t]*\"[^\"]*\"[ \\t]*,?[ \\t]*\\r?$";
        return new Regex(namePattern).Replace(
            json,
            match => match.Value.TrimEnd().TrimEnd(',') + "," + DetectNewLine(json) +
                     match.Groups[1].Value + $"\"{propertyName}\": \"{escapedValue}\",",
            1);
    }

    private static string DetectNewLine(string text) => text.Contains("\r\n") ? "\r\n" : "\n";
}
