using UnityEngine;

public partial class LevelLoader : MonoBehaviour
{
    public static LevelLoader Current { get; private set; }

    public const string PlaytestPrefKey = "leveleditor.playtestPath";
    private const string ChallengeLevelResourceFolder = "DailyLevels";

    [SerializeField] private LevelBoardBuilder builder;
    [SerializeField] private LevelStepController stepController;
    [SerializeField] private TextAsset defaultLevel;
    [SerializeField] private string defaultLevelName;
    [SerializeField] private string levelResourceFolder = "Levels";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => Current = null;

    private void Awake() => Current = this;

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    private void Start()
    {
        if (builder == null && stepController == null)
        {
            Debug.LogWarning("LevelLoader: builder/stepController not assigned.");
            return;
        }

        var data = ResolveLevel();
        if (data == null)
        {
            Debug.LogWarning("LevelLoader: no level to load.");
            return;
        }

        if (stepController != null) stepController.Begin(data);
        else builder.Build(data);
    }

    private LevelData ResolveLevel()
    {
#if UNITY_EDITOR
        var path = UnityEditor.EditorPrefs.GetString(PlaytestPrefKey, "");
        if (!string.IsNullOrEmpty(path))
        {
            UnityEditor.EditorPrefs.DeleteKey(PlaytestPrefKey);
            var data = LevelIO.Load(path, out var err);
            if (data != null) return data;
            Debug.LogWarning($"LevelLoader: playtest load failed: {err}");
        }
#endif

        int levelNumber = GamePrefs.Level;
        var resourceFolder = levelResourceFolder;
        if (DongA.UI.ChallengeManager.TryGetActiveChallengeLevel(out var challengeLevel))
        {
            levelNumber = challengeLevel;
            resourceFolder = ChallengeLevelResourceFolder;
        }

        var byNumber = LoadByLevelNumber(levelNumber, resourceFolder);
        if (byNumber != null) return byNumber;

        if (defaultLevel != null)
        {
            var parsed = JsonUtility.FromJson<LevelData>(defaultLevel.text);
            if (parsed != null) return parsed;
        }

        if (!string.IsNullOrEmpty(defaultLevelName))
            return LevelIO.Load(LevelIO.PathForName(defaultLevelName), out _);

        return null;
    }



    private LevelData LoadByLevelNumber(int level, string resourceFolder)
    {
        if (level < 1) return null;
        var name = $"level_{level:00}";

        var asset = Resources.Load<TextAsset>($"{resourceFolder}/{name}");
        if (asset != null)
        {
            var parsed = JsonUtility.FromJson<LevelData>(asset.text);
            if (parsed != null) return parsed;
        }


        int loopedLevel = ((level - 1) % 13) + 1;
        var loopedName = $"level_{loopedLevel:00}";
        var loopedAsset = Resources.Load<TextAsset>($"{resourceFolder}/{loopedName}");
        if (loopedAsset != null)
        {
            var parsed = JsonUtility.FromJson<LevelData>(loopedAsset.text);
            if (parsed != null) return parsed;
        }

#if UNITY_EDITOR
        return LevelIO.Load(LevelIO.PathForName(name), out _);
#else
        return null;
#endif
    }
}
