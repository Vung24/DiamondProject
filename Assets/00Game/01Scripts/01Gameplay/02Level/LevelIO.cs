using System.IO;
using UnityEngine;
using System.Collections.Generic;
using System;

public static class LevelIO
{
    public const string LevelFolder = "Assets/00Game/03Data/Resources/Levels";

    public static string FolderAbsolute => Path.Combine(Directory.GetCurrentDirectory(), LevelFolder);

    public static string PathForName(string levelName) =>
        Path.Combine(FolderAbsolute, levelName + ".json");

    public static void EnsureFolder()
    {
        if (!Directory.Exists(FolderAbsolute))
            Directory.CreateDirectory(FolderAbsolute);
    }

    public static bool Save(LevelData data, string absolutePath, out string error)
    {
        error = null;
        if (data == null) { error = "LevelData is null."; return false; }

        try
        {
            EnsureFolder();
            var json = JsonUtility.ToJson(data, false);
            File.WriteAllText(absolutePath, json);
            return true;
        }
        catch (Exception e)
        {
            error = e.Message;
            return false;
        }
    }

    public static LevelData Load(string absolutePath, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(absolutePath) || !File.Exists(absolutePath))
        {
            error = $"File not found: {absolutePath}";
            return null;
        }

        try
        {
            var json = File.ReadAllText(absolutePath);
            var data = JsonUtility.FromJson<LevelData>(json);
            if (data == null || data.width <= 0 || data.height <= 0 ||
                data.board == null || data.board.Length != data.width * data.height)
            {
                error = "Invalid level data.";
                return null;
            }
            data.items ??= new List<ItemEntry>();
            data.dynamicColors ??= new List<DynamicColorEntry>();
            return data;
        }
        catch (Exception e)
        {
            error = e.Message;
            return null;
        }
    }
}
