using UnityEngine;
using UnityEditor;
using DongA.UI;
using System.Collections.Generic;

public class GameplayDebugWindow : EditorWindow
{
    private const string UnlimitedHeartsEndTimeKey = "GamePref_UnlimitedEndTime";
    private const string LoginRewardNextDayKey = "LoginReward_NextDay";
    private const string LoginRewardClaimDateKey = "LoginReward_ClaimDate";
    private const string LoginRewardClaimedDayKey = "LoginReward_ClaimedDay";
    private const string LoginRewardClaimMultiplierKey = "LoginReward_ClaimMultiplier";
    private const string LoginRewardDataPath = "Assets/00Game/04SO/LoginReward/LoginRewardData.asset";
    private const double UIScanInterval = 0.25d;
    private static readonly HashSet<Canvas> HiddenCanvases = new HashSet<Canvas>();
    private static bool areAllUIsHidden;
    private static double nextUIScanTime;
    private Vector2 scrollPosition;

    static GameplayDebugWindow()
    {
        AssemblyReloadEvents.beforeAssemblyReload += ShowAllUI;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("Tools/Gameplay Debug Window")]
    public static void ShowWindow()
    {
        GetWindow<GameplayDebugWindow>("Gameplay Debug");
    }

    private void OnGUI()
    {
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        GUILayout.Label("<b>GAMEPLAY DEBUG CONTROLS</b>", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true, fontSize = 12 });
        
        GUILayout.Space(10);
        
        // Lấy các giá trị trực tiếp từ PlayerPrefs / GamePrefs
        int coin = PlayerPrefs.GetInt(KeyPrefs.Coin, 0);
        bool hasUnlimited = HeartSystem.HasUnlimited;
        int hearts = HeartSystem.Current;

        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("Coins", coin.ToString(), EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Hearts", hasUnlimited ? "∞ (Unlimited)" : hearts.ToString(), EditorStyles.boldLabel);
        EditorGUILayout.EndVertical();

        GUILayout.Space(15);
        
        // Chỉ cho phép kích hoạt Win/Lose khi đang chạy Play Mode
        bool isPlaying = Application.isPlaying;
        if (!isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode to use Win/Lose buttons.", MessageType.Info);
        }

        EditorGUI.BeginDisabledGroup(!isPlaying);

        if (GUILayout.Button("Win Current Partition", GUILayout.Height(35)))
        {
            var levelStepController = UnityEngine.Object.FindFirstObjectByType<LevelStepController>();
            if (levelStepController != null)
            {
                Debug.Log("[DebugWindow] Win Current Partition");
                levelStepController.DebugWinCurrentPartition();
            }
            else
            {
                Debug.LogWarning("[DebugWindow] LevelStepController was not found in the active scene.");
            }
        }

        GUILayout.Space(5);

        if (GUILayout.Button("🏆 Trigger WIN", GUILayout.Height(35)))
        {
            Debug.Log("[DebugWindow] Trigger Win");
            GameEvents.RaiseWin();
        }

        GUILayout.Space(5);

        if (GUILayout.Button("💔 Trigger LOSE (Time Up)", GUILayout.Height(35)))
        {
            Debug.Log("[DebugWindow] Trigger Lose");
            GameEvents.RaiseLose();
        }

        EditorGUI.EndDisabledGroup();

        GUILayout.Space(15);
        GUILayout.Label("<b>UI Visibility</b>", new GUIStyle(GUI.skin.label) { richText = true, fontStyle = FontStyle.Bold });

        EditorGUI.BeginDisabledGroup(!isPlaying);
        var previousColor = GUI.backgroundColor;
        GUI.backgroundColor = areAllUIsHidden ? new Color(0.55f, 1f, 0.65f) : new Color(1f, 0.75f, 0.45f);
        if (GUILayout.Button(areAllUIsHidden ? "Show All UI" : "Hide All UI", GUILayout.Height(35)))
        {
            if (areAllUIsHidden)
                ShowAllUI();
            else
                HideAllUI();
        }
        GUI.backgroundColor = previousColor;
        EditorGUI.EndDisabledGroup();

        GUILayout.Space(15);
        GUILayout.Label("<b>Modify Resources</b>", new GUIStyle(GUI.skin.label) { richText = true, fontStyle = FontStyle.Bold });

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("❤️ Hearts +1", GUILayout.Height(30)))
        {
            HeartSystem.Add(1);
            Debug.Log("[DebugWindow] Hearts +1. Current: " + HeartSystem.Current);
            Repaint();
        }
        if (GUILayout.Button("💔 Hearts = 0", GUILayout.Height(30)))
        {
            PlayerPrefs.DeleteKey(UnlimitedHeartsEndTimeKey);
            GamePrefs.Hearts = 0;
            PlayerPrefs.Save();
            Debug.Log("[DebugWindow] Hearts set to 0");
            Repaint();
        }
        GUILayout.EndHorizontal();

        if (GUILayout.Button("❤️ Fill Full Hearts", GUILayout.Height(30)))
        {
            HeartSystem.Refill();
            Debug.Log("[DebugWindow] Hearts filled to max: " + HeartSystem.Current);
            Repaint();
        }

        previousColor = GUI.backgroundColor;
        GUI.backgroundColor = hasUnlimited ? new Color(1f, 0.55f, 0.55f) : new Color(0.55f, 1f, 0.65f);
        var unlimitedLabel = hasUnlimited
            ? "Disable Unlimited Hearts"
            : "Enable Unlimited Hearts";
        if (GUILayout.Button(unlimitedLabel, GUILayout.Height(32)))
        {
            SetUnlimitedHearts(!hasUnlimited);
            Repaint();
        }
        GUI.backgroundColor = previousColor;

        if (GUILayout.Button("🪙 Add 1000 Coins", GUILayout.Height(30)))
        {
            CoinSystem.Add(1000);   // qua CoinSystem -> bắn OnCoinsChanged, UI cập nhật ngay
            Debug.Log("[DebugWindow] Coins +1000. Current coins: " + GamePrefs.Coin);
            Repaint();
        }

        GUILayout.Space(15);
        GUILayout.Label("<b>Login Reward</b>", new GUIStyle(GUI.skin.label) { richText = true, fontStyle = FontStyle.Bold });

        if (GUILayout.Button("🎁 Reset & Show Login Reward", GUILayout.Height(35)))
        {
            ResetLoginRewardState();
            ShowLoginRewardPopup();
        }

        if (GUILayout.Button("🎁 Claim All Login Rewards", GUILayout.Height(35)))
        {
            GrantAllLoginRewards();
        }

        if (GUILayout.Button("🎁 Claim Next Login Reward Day", GUILayout.Height(35)))
        {
            ClaimNextLoginRewardDay();
        }

        DrawDailyChallengeDebug(isPlaying);

        EditorGUILayout.EndScrollView();
    }

    private static void DrawDailyChallengeDebug(bool isPlaying)
    {
        GUILayout.Space(15);
        GUILayout.Label(
            "<b>Daily Challenge Reward Test</b>",
            new GUIStyle(GUI.skin.label) { richText = true, fontStyle = FontStyle.Bold });

        ChallengeManager manager = isPlaying ? ChallengeManager.Instance : null;
        if (manager == null)
        {
            EditorGUILayout.HelpBox(
                isPlaying
                    ? "ChallengeManager is not available in the active scene."
                    : "Enter Play Mode to edit Daily Challenge progress.",
                MessageType.Info);
        }
        else
        {
            System.DateTime month = System.DateTime.Today;
            int completedCount = manager.GetCompletedCount(month);
            bool canClaim = manager.HasClaimableMilestone(month);
            EditorGUILayout.LabelField("Month", month.ToString("MMMM yyyy"));
            EditorGUILayout.LabelField("Completed Days", completedCount.ToString());
            EditorGUILayout.LabelField(
                "Reward State",
                canClaim ? "CLAIM AVAILABLE" : "No pending reward");
        }

        EditorGUI.BeginDisabledGroup(manager == null);

        if (GUILayout.Button("Complete Next Challenge Day", GUILayout.Height(30)))
        {
            System.DateTime month = System.DateTime.Today;
            int nextCount = Mathf.Min(
                ChallengeProgress.MaxProgressDays,
                manager.GetCompletedCount(month) + 1);
            SetDailyChallengeProgress(manager, nextCount);
        }

        GUILayout.BeginHorizontal();
        DrawDailyChallengeTargetButton(manager, 7);
        DrawDailyChallengeTargetButton(manager, 14);
        DrawDailyChallengeTargetButton(manager, 21);
        DrawDailyChallengeTargetButton(manager, 28);
        GUILayout.EndHorizontal();

        Color previousColor = GUI.backgroundColor;
        GUI.backgroundColor = new Color(1f, 0.65f, 0.65f);
        if (GUILayout.Button("Reset Current Month Challenge", GUILayout.Height(30)))
        {
            manager.DebugSetMonthProgress(System.DateTime.Today, 0, resetClaims: true);
            Debug.Log("[DebugWindow] Daily Challenge progress and claimed rewards reset for the current month.");
        }
        GUI.backgroundColor = previousColor;

        EditorGUI.EndDisabledGroup();
    }

    private static void DrawDailyChallengeTargetButton(ChallengeManager manager, int days)
    {
        if (GUILayout.Button($"Set {days} Days", GUILayout.Height(28)))
            SetDailyChallengeProgress(manager, days);
    }

    private static void SetDailyChallengeProgress(ChallengeManager manager, int completedDays)
    {
        manager.DebugSetMonthProgress(System.DateTime.Today, completedDays);
        Debug.Log(
            $"[DebugWindow] Daily Challenge progress set to {completedDays} days. " +
            "Open the Challenge tab and press Claim to test the real reward flow.");
    }

    private static void GrantAllLoginRewards()
    {
        LoginRewardDataSO data = AssetDatabase.LoadAssetAtPath<LoginRewardDataSO>(LoginRewardDataPath);
        if (data == null)
        {
            Debug.LogError($"[DebugWindow] Login reward data not found at '{LoginRewardDataPath}'.");
            return;
        }

        int coinsGranted = 0;
        int minutesGranted = 0;
        int rewardCount = 0;

        foreach (LoginRewardDayData day in data.Rewards)
        {
            if (day?.rewards == null) continue;
            foreach (RewardData reward in day.rewards)
            {
                if (reward == null) continue;
                rewardCount++;

                switch (reward.type)
                {
                    case LoginRewardType.Coins:
                        CoinSystem.Add(Mathf.Max(0, reward.quantity), "gameplay_debug", "login_reward_all");
                        coinsGranted += Mathf.Max(0, reward.quantity);
                        break;
                    case LoginRewardType.Booster:
                        BoostInventory.Grant(reward.boosterType, Mathf.Max(0, reward.quantity), "gameplay_debug", "login_reward_all");
                        break;
                    case LoginRewardType.InfiniteLife:
                        int minutes = Mathf.Max(0, reward.durationMinutes);
                        HeartSystem.AddUnlimitedMinutes(minutes);
                        minutesGranted += minutes;
                        break;
                }
            }
        }

        PlayerPrefs.Save();
        RefreshOpenLoginRewardPopup();
        Debug.Log($"[DebugWindow] Granted {rewardCount} login rewards, {coinsGranted} coins and {minutesGranted} unlimited-life minutes.");
    }

    private static void ClaimNextLoginRewardDay()
    {
        LoginRewardDataSO data = AssetDatabase.LoadAssetAtPath<LoginRewardDataSO>(LoginRewardDataPath);
        if (data == null)
        {
            Debug.LogError($"[DebugWindow] Login reward data not found at '{LoginRewardDataPath}'.");
            return;
        }

        int day = Mathf.Clamp(PlayerPrefs.GetInt(LoginRewardNextDayKey, 1), 1, 7);
        int index = day - 1;
        if (index >= data.Rewards.Count || data.Rewards[index] == null || data.Rewards[index].rewards == null)
        {
            Debug.LogError($"[DebugWindow] Login reward Day {day} is not configured.");
            return;
        }

        foreach (RewardData reward in data.Rewards[index].rewards)
        {
            if (reward == null) continue;

            switch (reward.type)
            {
                case LoginRewardType.Coins:
                    CoinSystem.Add(Mathf.Max(0, reward.quantity), "gameplay_debug", $"login_reward_day_{day}");
                    break;
                case LoginRewardType.Booster:
                    BoostInventory.Grant(reward.boosterType, Mathf.Max(0, reward.quantity), "gameplay_debug", $"login_reward_day_{day}");
                    break;
                case LoginRewardType.InfiniteLife:
                    HeartSystem.AddUnlimitedMinutes(Mathf.Max(0, reward.durationMinutes));
                    break;
            }
        }

        int nextDay = day >= 7 ? 1 : day + 1;
        PlayerPrefs.SetString(LoginRewardClaimDateKey, System.DateTime.Today.ToString("yyyy-MM-dd"));
        PlayerPrefs.SetInt(LoginRewardClaimedDayKey, day);
        PlayerPrefs.SetInt(LoginRewardClaimMultiplierKey, 1);
        PlayerPrefs.SetInt(LoginRewardNextDayKey, nextDay);
        PlayerPrefs.Save();
        RefreshOpenLoginRewardPopup();

        Debug.Log($"[DebugWindow] Claimed login reward Day {day}. Next debug claim is Day {nextDay}.");
    }

    private static void RefreshOpenLoginRewardPopup()
    {
        LoginPopup popup = UnityEngine.Object.FindFirstObjectByType<LoginPopup>();
        if (popup != null)
            popup.ShowPopup();
    }

    private static void ResetLoginRewardState()
    {
        PlayerPrefs.DeleteKey(LoginRewardNextDayKey);
        PlayerPrefs.DeleteKey(LoginRewardClaimDateKey);
        PlayerPrefs.DeleteKey(LoginRewardClaimedDayKey);
        PlayerPrefs.DeleteKey(LoginRewardClaimMultiplierKey);
        PlayerPrefs.Save();
        Debug.Log("[DebugWindow] Login reward state reset. Next claim is Day 1.");
    }

    private static void ShowLoginRewardPopup()
    {
        if (PopupAddressableManager.Instance == null)
        {
            Debug.LogError("[DebugWindow] PopupAddressableManager is not present in the active scene.");
            return;
        }

        PopupAddressableManager.Instance.ShowPopup<LoginPopup>(LoginPopup.AddressableKey, popup =>
        {
            popup.ShowPopup();
        });
    }

    private static void SetUnlimitedHearts(bool enabled)
    {
        if (enabled)
        {
            // Mốc rất xa chỉ dành cho debug; ISO round-trip giữ đúng UTC trên mọi máy.
            var endTime = System.DateTime.UtcNow.AddYears(100).ToString("O");
            PlayerPrefs.SetString(UnlimitedHeartsEndTimeKey, endTime);
            Debug.Log("[DebugWindow] Unlimited Hearts enabled");
        }
        else
        {
            PlayerPrefs.DeleteKey(UnlimitedHeartsEndTimeKey);
            Debug.Log("[DebugWindow] Unlimited Hearts disabled");
        }

        PlayerPrefs.Save();
        GameEvents.RaiseHeartsChanged(HeartSystem.Current);
    }

    private static void HideAllUI()
    {
        int hiddenCountBeforeScan = HiddenCanvases.Count;
        Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            if (canvas == null || !canvas.enabled)
                continue;

            HiddenCanvases.Add(canvas);
            canvas.enabled = false;
        }

        areAllUIsHidden = true;
        nextUIScanTime = EditorApplication.timeSinceStartup + UIScanInterval;
        if (HiddenCanvases.Count > hiddenCountBeforeScan)
            Debug.Log($"[DebugWindow] Hidden {HiddenCanvases.Count} UI canvases.");
    }

    private static void ShowAllUI()
    {
        int restoredCount = 0;
        foreach (Canvas canvas in HiddenCanvases)
        {
            if (canvas != null)
            {
                canvas.enabled = true;
                restoredCount++;
            }
        }

        HiddenCanvases.Clear();
        areAllUIsHidden = false;
        nextUIScanTime = 0d;
        if (restoredCount > 0)
            Debug.Log($"[DebugWindow] Restored {restoredCount} UI canvases.");
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode)
            ShowAllUI();
    }

    private void Update()
    {
        // Liên tục cập nhật để hiển thị đúng số Coin/Tim trong khi chơi
        if (Application.isPlaying)
        {
            if (areAllUIsHidden && EditorApplication.timeSinceStartup >= nextUIScanTime)
                HideAllUI();

            Repaint();
        }
    }
}
