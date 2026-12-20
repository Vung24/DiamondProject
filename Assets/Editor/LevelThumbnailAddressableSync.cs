using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

[InitializeOnLoad]
internal static class LevelThumbnailAddressableSync
{
    private const string GroupName = "Level Thumbnails";
    private const string CampaignFolder =
        "Assets/00Game/05OutResource/07ScreenshotLevel";
    private const string DailyFolder =
        "Assets/00Game/05OutResource/08ScreenShotDaily";

    private static bool syncQueued;

    static LevelThumbnailAddressableSync()
    {
        QueueSync();
    }

    [MenuItem("Tools/Diamond Puzzle/Sync Level Thumbnails")]
    public static void SyncFromMenu()
    {
        Sync(logResult: true);
    }

    public static void QueueSync()
    {
        if (syncQueued) return;
        syncQueued = true;
        EditorApplication.delayCall += RunQueuedSync;
    }

    private static void RunQueuedSync()
    {
        syncQueued = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        {
            QueueSync();
            return;
        }

        Sync(logResult: false);
    }

    private static void Sync(bool logResult)
    {
        AddressableAssetSettings settings =
            AddressableAssetSettingsDefaultObject.Settings;
        if (settings == null)
        {
            Debug.LogWarning("Level thumbnails: Addressables settings were not found.");
            return;
        }

        AddressableAssetGroup group = settings.FindGroup(GroupName);
        bool changed = false;
        if (group == null)
        {
            group = settings.CreateGroup(
                GroupName,
                false,
                false,
                false,
                null,
                typeof(BundledAssetGroupSchema),
                typeof(ContentUpdateGroupSchema));

            BundledAssetGroupSchema schema =
                group.GetSchema<BundledAssetGroupSchema>();
            schema.BuildPath.SetVariableByName(
                settings, AddressableAssetSettings.kLocalBuildPath);
            schema.LoadPath.SetVariableByName(
                settings, AddressableAssetSettings.kLocalLoadPath);
            schema.BundleMode =
                BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
            schema.IncludeAddressInCatalog = true;
            schema.IncludeGUIDInCatalog = false;
            schema.IncludeLabelsInCatalog = false;
            changed = true;
        }

        int campaignCount = SyncFolder(
            settings, group, CampaignFolder, LevelThumbnailType.Campaign, ref changed);
        int dailyCount = SyncFolder(
            settings, group, DailyFolder, LevelThumbnailType.Daily, ref changed);

        if (changed)
        {
            settings.SetDirty(
                AddressableAssetSettings.ModificationEvent.BatchModification,
                group,
                true,
                true);
            AssetDatabase.SaveAssets();
        }

        if (logResult)
        {
            Debug.Log(
                $"Level thumbnails synced: {campaignCount} campaign, " +
                $"{dailyCount} daily. Group uses Pack Separately.");
        }
    }

    private static int SyncFolder(
        AddressableAssetSettings settings,
        AddressableAssetGroup group,
        string folder,
        LevelThumbnailType type,
        ref bool changed)
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
        var registeredLevels = new HashSet<int>();
        int count = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                !int.TryParse(Path.GetFileNameWithoutExtension(path), out int levelNumber) ||
                levelNumber <= 0)
                continue;

            if (!registeredLevels.Add(levelNumber))
            {
                Debug.LogError(
                    $"Duplicate {type} thumbnail number {levelNumber}: {path}");
                continue;
            }

            AddressableAssetEntry oldEntry = settings.FindAssetEntry(guid);
            string address = LevelThumbnailAddress.GetAddress(type, levelNumber);
            if (oldEntry == null || oldEntry.parentGroup != group ||
                oldEntry.address != address)
            {
                AddressableAssetEntry entry = settings.CreateOrMoveEntry(
                    guid, group, false, false);
                entry.SetAddress(address, false);
                changed = true;
            }

            count++;
        }

        return count;
    }
}

internal sealed class LevelThumbnailAssetPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (ContainsThumbnail(importedAssets) || ContainsThumbnail(deletedAssets) ||
            ContainsThumbnail(movedAssets) || ContainsThumbnail(movedFromAssetPaths))
            LevelThumbnailAddressableSync.QueueSync();
    }

    private static bool ContainsThumbnail(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            if (path.StartsWith(
                    "Assets/00Game/05OutResource/07ScreenshotLevel/",
                    StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(
                    "Assets/00Game/05OutResource/08ScreenShotDaily/",
                    StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
