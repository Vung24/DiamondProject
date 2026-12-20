using UnityEngine;






public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Scenes")]
    [SerializeField] private string homeScene = "Home";
    [SerializeField] private string gameScene = "Game";

    [Header("Onboarding")]
    [SerializeField] private bool bootstrapOnStart = true;
    [SerializeField] private int onboardingStartLevel = 1;
    [SerializeField] private int onboardingEndLevel = 5;

    [Header("Coin")]
    [SerializeField] private int startingCoins = 500;

    private const string StartedKey = "OnboardingStarted";
    private const string CoinGrantedKey = "StartingCoinsGranted";

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        GrantStartingCoinsOnce();
    }


    private void GrantStartingCoinsOnce()
    {
        if (startingCoins <= 0 || PlayerPrefs.GetInt(CoinGrantedKey, 0) == 1) return;
        PlayerPrefs.SetInt(CoinGrantedKey, 1);
        PlayerPrefs.Save();
        CoinSystem.Add(startingCoins, "bootstrap", "starting_grant");
    }

    private void Start()
    {
        if (bootstrapOnStart) Bootstrap();
    }



    public void Bootstrap()
    {
        GlobalValues.LocationStartLevel = "main_menu";
        AddressableSceneLoader.LoadScene(ResolveBootstrapScene());
    }




    public static GameManager GetOrCreate()
    {
        if (Instance == null)
        {
            new GameObject("GameManager (auto)").AddComponent<GameManager>();
            if (Instance != null) Instance.bootstrapOnStart = false;
        }
        return Instance;
    }



    public string ResolveBootstrapScene()
    {
        if (InOnboarding)
        {
            if (PlayerPrefs.GetInt(StartedKey, 0) == 0)
            {
                PlayerPrefs.SetInt(StartedKey, 1);
                PlayerPrefs.Save();
                GamePrefs.Level = onboardingStartLevel;
            }
            return gameScene;
        }
        return homeScene;
    }



    public bool InOnboarding => !EnsureHomeUnlockedFromProgress();

    public bool CanGoHome => !InOnboarding;

    public int HomeUnlockLevel
    {
        get
        {
            var configuredLevel = RemoteConfig.instanceSafe.LevelUnlockConfig.UnlockHome;
            return configuredLevel > 0 ? configuredLevel : Mathf.Max(1, onboardingEndLevel);
        }
    }


    public bool CheckHomeUnlockAfterLevelCompleted(int completedLevel)
    {
        if (GamePrefs.HomeFlowUnlocked || completedLevel < HomeUnlockLevel) return false;

        GamePrefs.HomeFlowUnlocked = true;
        return true;
    }

    private bool EnsureHomeUnlockedFromProgress()
    {
        if (GamePrefs.HomeFlowUnlocked) return true;
        if (CampaignProgress.Current <= HomeUnlockLevel) return false;

        GamePrefs.HomeFlowUnlocked = true;
        return true;
    }


    public void GoHome()
    {
        if (!CanGoHome) return;
        AddressableSceneLoader.LoadScene(homeScene);
    }



    public bool TryPlayLevel(int level) => TryPlayLevelInternal(level, isChallenge: false);

    public bool TryPlayChallengeLevel(int level)
    {
        if (level <= 0) return false;

        GlobalValues.LocationStartLevel = "main_menu";
        AddressableSceneLoader.LoadScene(AddressableSceneLoader.GameAddress);
        return true;
    }

    private bool TryPlayLevelInternal(int level, bool isChallenge, string location = "main_menu")
    {
        GlobalValues.LocationStartLevel = location;
        if (!isChallenge)
            DongA.UI.ChallengeManager.Instance?.CancelActiveChallenge();

        if (!isChallenge)
            GamePrefs.Level = level;
        if (!isChallenge && !HeartSystem.HasHeart)
        {
            GameEvents.RaiseOutOfLives();
            return false;
        }
        PlayLevel(level);
        return true;
    }


    public void PlayLevel(int level)
    {
        if (!DongA.UI.ChallengeManager.IsChallengeSessionActive)
            GamePrefs.Level = level;
        AddressableSceneLoader.LoadScene(gameScene);
    }


    public void Replay()
    {
        if (!DongA.UI.ChallengeManager.IsChallengeSessionActive && !HeartSystem.HasHeart)
        {
            GameEvents.RaiseOutOfLives();
            return;
        }

        GlobalValues.LocationStartLevel = "fail";
        var sceneAddress = DongA.UI.ChallengeManager.IsChallengeSessionActive
            ? AddressableSceneLoader.GameAddress
            : gameScene;
        AddressableSceneLoader.LoadScene(sceneAddress);
    }


    public void NextLevel()
    {
        TryPlayLevelInternal(CampaignProgress.Current, isChallenge: false, location: "win");
    }
}
