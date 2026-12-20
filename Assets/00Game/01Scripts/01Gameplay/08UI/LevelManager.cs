using DongA.UI;
using TMPro;
using UnityEngine;

public class LevelManager : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private BoostManager boostManager;

    [Header("Debug")]
    [SerializeField] private int debugLevel = 99;

    private void OnEnable()
    {
        GameEvents.OnLevelStarted += HandleLevelStarted;
        UpdateLevelText();
    }

    private void OnDisable()
    {
        GameEvents.OnLevelStarted -= HandleLevelStarted;
    }

    private void HandleLevelStarted(string levelName) => UpdateLevelText();

    public void UpdateLevelText()
    {
        int displayLevel = ChallengeManager.Instance != null &&
                           ChallengeManager.Instance.IsActiveChallenge
            ? ChallengeManager.Instance.ActiveChallengeLevel
            : GamePrefs.Level;
        if (levelText != null) levelText.text = $"Level {displayLevel}";
    }

    public void CompleteLevel()
    {
        SetLevel(GamePrefs.Level + 1);
    }

    public void SetLevel(int level)
    {
        if (ChallengeManager.Instance != null &&
            ChallengeManager.Instance.IsActiveChallenge)
        {
            UpdateLevelText();
            return;
        }

        GamePrefs.Level = Mathf.Max(1, level);
        UpdateLevelText();
        if (boostManager != null) boostManager.RefreshBoosterStates();
    }

    [ContextMenu("DEBUG: Set Level (debugLevel)")]
    private void DebugSetLevel() => SetLevel(debugLevel);

    [ContextMenu("DEBUG: +1 Level")]
    private void DebugNextLevel() => SetLevel(GamePrefs.Level + 1);

    [ContextMenu("DEBUG: Reset Level = 1")]
    private void DebugResetLevel() => SetLevel(1);
}
