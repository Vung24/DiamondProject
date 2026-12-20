using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FoodMaster.EditorTools
{
    /// <summary>
    /// Áp hàng loạt import settings của texture trên toàn project, phản chiếu đúng các tab override
    /// theo nền tảng trong Inspector của texture. Mỗi field có toggle "apply" riêng nên một lần chạy
    /// có thể chỉ đổi format mà không phá max size / quality đã chỉnh riêng cho từng texture.
    /// </summary>
    public class TextureFormatBatchTool : EditorWindow
    {
        private const string DefaultPlatform = "Default";

        private static readonly string[] Platforms = { DefaultPlatform, "Android", "iPhone", "WebGL", "Standalone" };

        private static readonly int[] MaxSizes = { 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192 };

        // Enum TextureImporterFormat gốc có ~80 mục, phần lớn không hỗ trợ trên mobile hoặc đã bỏ
        // từ lâu. Đây là những mục thực sự đáng chọn cho từng nền tảng.
        private static readonly TextureImporterFormat[] AndroidFormats =
        {
            TextureImporterFormat.Automatic,
            TextureImporterFormat.ASTC_4x4,
            TextureImporterFormat.ASTC_5x5,
            TextureImporterFormat.ASTC_6x6,
            TextureImporterFormat.ASTC_8x8,
            TextureImporterFormat.ASTC_10x10,
            TextureImporterFormat.ASTC_12x12,
            TextureImporterFormat.ETC2_RGBA8,
            TextureImporterFormat.ETC2_RGB4,
            TextureImporterFormat.ETC_RGB4,
            TextureImporterFormat.RGBA32,
            TextureImporterFormat.RGB24,
            TextureImporterFormat.RGBA16,
        };

        private static readonly TextureImporterFormat[] IosFormats =
        {
            TextureImporterFormat.Automatic,
            TextureImporterFormat.ASTC_4x4,
            TextureImporterFormat.ASTC_5x5,
            TextureImporterFormat.ASTC_6x6,
            TextureImporterFormat.ASTC_8x8,
            TextureImporterFormat.ASTC_10x10,
            TextureImporterFormat.ASTC_12x12,
            TextureImporterFormat.PVRTC_RGBA4,
            TextureImporterFormat.PVRTC_RGB4,
            TextureImporterFormat.RGBA32,
            TextureImporterFormat.RGB24,
            TextureImporterFormat.RGBA16,
        };

        private static readonly TextureImporterFormat[] DesktopFormats =
        {
            TextureImporterFormat.Automatic,
            TextureImporterFormat.DXT5,
            TextureImporterFormat.DXT1,
            TextureImporterFormat.BC7,
            TextureImporterFormat.RGBA32,
            TextureImporterFormat.RGB24,
            TextureImporterFormat.RGBA16,
        };

        private enum TypeFilter { Any, Sprite, Default, NormalMap }

        [SerializeField] private string _rootFolder = "Assets";
        [SerializeField] private string _excludeLines =
            "/MaxSdk/\n/GoogleMobileAds/\n/Spine/\n/StompyRobot/\n/Demigiant/\n/AppsFlyer/\n/Facebook/\n/TextMesh Pro/\n/PlayerPrefsEditor/";
        [SerializeField] private TypeFilter _typeFilter = TypeFilter.Any;

        [SerializeField] private int _platformIndex = 1;
        [SerializeField] private bool _overridden = true;

        [SerializeField] private bool _applyMaxSize = true;
        [SerializeField] private int _maxSize = 1024;

        [SerializeField] private bool _applyFormat = true;
        [SerializeField] private TextureImporterFormat _format = TextureImporterFormat.ASTC_6x6;

        [SerializeField] private bool _applyCompressorQuality = true;
        [SerializeField] private TextureCompressionQuality _compressorQuality = TextureCompressionQuality.Normal;

        [SerializeField] private bool _applyResizeAlgorithm;
        [SerializeField] private TextureResizeAlgorithm _resizeAlgorithm = TextureResizeAlgorithm.Mitchell;

        [SerializeField] private bool _applyEtc2Fallback;
        [SerializeField] private AndroidETC2FallbackOverride _etc2Fallback = AndroidETC2FallbackOverride.UseBuildSettings;

        [SerializeField] private List<string> _matched = new List<string>();
        [SerializeField] private bool _hasScanned;

        private Vector2 _scroll;

        [MenuItem("Tools/Textures/Batch Texture Format")]
        public static void ShowWindow()
        {
            var window = GetWindow<TextureFormatBatchTool>("Texture Format");
            window.minSize = new Vector2(460f, 520f);
        }

        private string Platform => Platforms[Mathf.Clamp(_platformIndex, 0, Platforms.Length - 1)];
        private bool IsDefaultPlatform => Platform == DefaultPlatform;

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            DrawScopeSection();
            EditorGUILayout.Space();
            DrawSettingsSection();
            EditorGUILayout.Space();
            DrawActionSection();
            DrawResultList();

            EditorGUILayout.EndScrollView();
        }

        private void DrawScopeSection()
        {
            EditorGUILayout.LabelField("Scope", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                _rootFolder = EditorGUILayout.TextField("Root Folder", _rootFolder);
                if (GUILayout.Button("...", GUILayout.Width(28f)))
                {
                    var picked = EditorUtility.OpenFolderPanel("Select folder", _rootFolder, "");
                    if (!string.IsNullOrEmpty(picked)) _rootFolder = ToAssetPath(picked);
                    GUI.FocusControl(null);
                }
            }

            _typeFilter = (TypeFilter)EditorGUILayout.EnumPopup("Texture Type", _typeFilter);

            EditorGUILayout.LabelField("Exclude paths containing (one per line)");
            _excludeLines = EditorGUILayout.TextArea(_excludeLines, GUILayout.Height(70f));
        }

        private void DrawSettingsSection()
        {
            EditorGUILayout.LabelField("Import Settings", EditorStyles.boldLabel);

            _platformIndex = EditorGUILayout.Popup("Platform", _platformIndex, Platforms);

            if (!IsDefaultPlatform)
            {
                _overridden = EditorGUILayout.Toggle($"Override For {Platform}", _overridden);
                if (!_overridden)
                {
                    EditorGUILayout.HelpBox(
                        $"Apply will clear the {Platform} override on every matched texture, so they fall back to Default.",
                        MessageType.Info);
                    return;
                }
            }

            DrawToggledRow(ref _applyMaxSize, () =>
            {
                int index = Mathf.Max(0, System.Array.IndexOf(MaxSizes, _maxSize));
                var labels = new string[MaxSizes.Length];
                for (int i = 0; i < MaxSizes.Length; i++) labels[i] = MaxSizes[i].ToString();
                _maxSize = MaxSizes[EditorGUILayout.Popup("Max Size", index, labels)];
            });

            DrawToggledRow(ref _applyFormat, () =>
            {
                var formats = FormatsFor(Platform);
                int index = Mathf.Max(0, System.Array.IndexOf(formats, _format));
                var labels = new string[formats.Length];
                for (int i = 0; i < formats.Length; i++) labels[i] = ObjectNames.NicifyVariableName(formats[i].ToString());
                _format = formats[EditorGUILayout.Popup("Format", index, labels)];
            });

            DrawToggledRow(ref _applyCompressorQuality, () =>
            {
                _compressorQuality =
                    (TextureCompressionQuality)EditorGUILayout.EnumPopup("Compressor Quality", _compressorQuality);
            });

            DrawToggledRow(ref _applyResizeAlgorithm, () =>
            {
                _resizeAlgorithm =
                    (TextureResizeAlgorithm)EditorGUILayout.EnumPopup("Resize Algorithm", _resizeAlgorithm);
            });

            if (Platform == "Android")
            {
                DrawToggledRow(ref _applyEtc2Fallback, () =>
                {
                    _etc2Fallback =
                        (AndroidETC2FallbackOverride)EditorGUILayout.EnumPopup("Override ETC2 Fallback", _etc2Fallback);
                });
            }
        }

        // Mỗi setting có một checkbox đứng trước; field không tick sẽ được giữ nguyên trên importer.
        private static void DrawToggledRow(ref bool apply, System.Action drawField)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                apply = EditorGUILayout.Toggle(apply, GUILayout.Width(16f));
                using (new EditorGUI.DisabledScope(!apply))
                {
                    drawField();
                }
            }
        }

        private void DrawActionSection()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan", GUILayout.Height(26f))) Scan();

                using (new EditorGUI.DisabledScope(!_hasScanned || _matched.Count == 0))
                {
                    if (GUILayout.Button($"Apply To {_matched.Count} Texture(s)", GUILayout.Height(26f))) Apply();
                }
            }
        }

        private void DrawResultList()
        {
            if (!_hasScanned) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Matched: {_matched.Count}", EditorStyles.boldLabel);

            int shown = Mathf.Min(_matched.Count, 200);
            for (int i = 0; i < shown; i++)
            {
                if (GUILayout.Button(_matched[i], EditorStyles.miniLabel))
                {
                    EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(_matched[i]));
                }
            }

            if (_matched.Count > shown)
                EditorGUILayout.LabelField($"... and {_matched.Count - shown} more");
        }

        private void Scan()
        {
            _matched.Clear();
            _hasScanned = true;

            string root = string.IsNullOrEmpty(_rootFolder) ? "Assets" : _rootFolder;
            if (!AssetDatabase.IsValidFolder(root))
            {
                EditorUtility.DisplayDialog("Texture Format", $"Not a folder inside the project:\n{root}", "OK");
                return;
            }

            var excludes = ParseExcludes();
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { root });

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (IsExcluded(path, excludes)) continue;

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                if (!MatchesTypeFilter(importer)) continue;

                _matched.Add(path);
            }

            Debug.Log($"[TextureFormat] Scan found {_matched.Count} texture(s) under \"{root}\".");
        }

        private void Apply()
        {
            string action = IsDefaultPlatform || _overridden
                ? $"apply the settings above to {_matched.Count} texture(s)"
                : $"clear the {Platform} override on {_matched.Count} texture(s)";

            if (!EditorUtility.DisplayDialog(
                    "Batch Texture Format",
                    $"This will {action} and reimport them.\n\nThis can take a while and cannot be undone.",
                    "Apply", "Cancel"))
                return;

            int changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < _matched.Count; i++)
                {
                    string path = _matched[i];
                    if (EditorUtility.DisplayCancelableProgressBar(
                            "Applying texture settings", path, (float)i / _matched.Count))
                        break;

                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    if (ApplyTo(importer))
                    {
                        importer.SaveAndReimport();
                        changed++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }

            Debug.Log($"[TextureFormat] Updated {changed} of {_matched.Count} texture(s) for platform \"{Platform}\".");
        }

        /// <summary>Trả về true khi importer thực sự cần thay đổi.</summary>
        private bool ApplyTo(TextureImporter importer)
        {
            var settings = IsDefaultPlatform
                ? importer.GetDefaultPlatformTextureSettings()
                : importer.GetPlatformTextureSettings(Platform);

            bool wasOverridden = settings.overridden;
            var before = Snapshot(settings);

            if (!IsDefaultPlatform)
            {
                settings.overridden = _overridden;
                if (!_overridden)
                {
                    if (!wasOverridden) return false;
                    importer.SetPlatformTextureSettings(settings);
                    return true;
                }
            }

            if (_applyMaxSize) settings.maxTextureSize = _maxSize;
            if (_applyFormat) settings.format = _format;
            if (_applyCompressorQuality) settings.compressionQuality = (int)_compressorQuality;
            if (_applyResizeAlgorithm) settings.resizeAlgorithm = _resizeAlgorithm;
            if (_applyEtc2Fallback && Platform == "Android") settings.androidETC2FallbackOverride = _etc2Fallback;

            if (Snapshot(settings) == before && settings.overridden == wasOverridden) return false;

            importer.SetPlatformTextureSettings(settings);
            return true;
        }

        private static string Snapshot(TextureImporterPlatformSettings s)
        {
            return $"{s.maxTextureSize}|{s.format}|{s.compressionQuality}|{s.resizeAlgorithm}|{s.androidETC2FallbackOverride}";
        }

        private bool MatchesTypeFilter(TextureImporter importer)
        {
            switch (_typeFilter)
            {
                case TypeFilter.Sprite: return importer.textureType == TextureImporterType.Sprite;
                case TypeFilter.Default: return importer.textureType == TextureImporterType.Default;
                case TypeFilter.NormalMap: return importer.textureType == TextureImporterType.NormalMap;
                default: return true;
            }
        }

        private List<string> ParseExcludes()
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(_excludeLines)) return result;

            foreach (var line in _excludeLines.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.Length > 0) result.Add(trimmed);
            }
            return result;
        }

        private static bool IsExcluded(string path, List<string> excludes)
        {
            for (int i = 0; i < excludes.Count; i++)
            {
                if (path.Contains(excludes[i])) return true;
            }
            return false;
        }

        private static TextureImporterFormat[] FormatsFor(string platform)
        {
            switch (platform)
            {
                case "Android": return AndroidFormats;
                case "iPhone": return IosFormats;
                default: return DesktopFormats;
            }
        }

        private static string ToAssetPath(string absolutePath)
        {
            absolutePath = absolutePath.Replace('\\', '/');
            string dataPath = Application.dataPath.Replace('\\', '/');
            return absolutePath.StartsWith(dataPath)
                ? "Assets" + absolutePath.Substring(dataPath.Length)
                : absolutePath;
        }
    }
}
