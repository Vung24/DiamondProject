using DG.Tweening;
using DongA.GameDatas;
using DongA.UI;
using Inwave.Production.Ads;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public partial class WinPopup : PopupBase
{
    private const string NextLevelInterstitialLocation = "win_next_level";

    [SerializeField] private Button nextButton;
    [SerializeField] private UnityEvent onNext;
    [SerializeField] private WinPopupBoardPresentation boardPresentation;

    [Header("Coin reward")]
    [SerializeField] private int coinReward = 10;
    [SerializeField] private int hardCoinReward = 20;
    [SerializeField] private int superHardCoinReward = 30;
    [SerializeField] private TextMeshProUGUI coinRewardText;
    [SerializeField] private CoinAnim coinAnim;
    [SerializeField] private float coinAnimDelay = 0.35f;

    private bool rewardGranted;
    private bool isNavigating;
    private bool waitingForNextInterstitial;
    private bool returnHomeAfterInterstitial;
    private Tween rewardTween;

    protected override void Awake()
    {
        base.Awake();
        if (boardPresentation == null)
            boardPresentation = GetComponent<WinPopupBoardPresentation>();
        if (boardPresentation == null)
            boardPresentation = gameObject.AddComponent<WinPopupBoardPresentation>();

        // The prefab is Screen Space - Camera. Bind its runtime camera before any
        // coin or RectTransform conversion is calculated.
        boardPresentation.Initialize(GetComponent<Canvas>());
        if (nextButton != null) nextButton.onClick.AddListener(HandleNext);
    }

    protected override void OnDestroy()
    {
        StopRevealSequence();
        boardPresentation?.Restore();
        UnsubscribeNextInterstitialEvents();
        base.OnDestroy();
        if (nextButton != null) nextButton.onClick.RemoveListener(HandleNext);
    }

    protected override void OnShown()
    {
        GameBase.SoundManager.Instance?.PlayWinSound();
        isNavigating = false;
        returnHomeAfterInterstitial = false;
        if (nextButton != null)
        {
            nextButton.gameObject.SetActive(true);
            nextButton.interactable = false;
        }

        GameManager.GetOrCreate();
        RefreshCoinReward();
        rewardGranted = false;

        boardPresentation?.Prepare(
            panel,
            wellDoneContent,
            rewardContent,
            rewardCoinContent,
            nextButton);
        BeginRevealSequence(boardPresentation?.PresentedBoardObject);
    }

    protected override void OnHidden()
    {
        StopRevealSequence();
        rewardTween?.Kill();
        GrantReward();
        boardPresentation?.Restore();
    }

    private void RefreshCoinReward()
    {
        var builder = LevelBoardBuilder.Current;
        var difficulty = builder != null ? builder.CurrentDifficulty : LevelDifficulty.Normal;

        switch (difficulty)
        {
            case LevelDifficulty.Hard:
                coinReward = hardCoinReward;
                break;
            case LevelDifficulty.SuperHard:
                coinReward = superHardCoinReward;
                break;
            default:
                coinReward = 10;
                break;
        }

        if (coinRewardText != null) coinRewardText.text = $"x{coinReward}";
    }

    private void ScheduleRewardAnimation()
    {
        if (coinReward > 0)
            rewardTween = DOVirtual.DelayedCall(coinAnimDelay, StartRewardAnim, ignoreTimeScale: true)
                .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
        else
            rewardGranted = true;
    }

    private void StartRewardAnim()
    {
        if (rewardGranted) return;
        if (coinAnim != null)
        {
            var rewardLayer = rewardCoinContent != null
                ? rewardCoinContent.transform
                : coinAnim.transform.parent;
            rewardLayer?.SetAsLastSibling();
            coinAnim.PlayRewardBurst(GrantReward, boardPresentation?.GameplayCoinTarget);
        }
        else GrantReward();
    }

    private void GrantReward()
    {
        if (rewardGranted) return;
        rewardGranted = true;
        rewardTween?.Kill();
        CoinSystem.Add(coinReward, "win_popup", "level_win");
    }

    private void HandleNext()
    {
        if (isNavigating) return;
        isNavigating = true;
        if (nextButton != null) nextButton.interactable = false;

        bool wasChallenge = ChallengeManager.IsChallengeSessionActive;
        ChallengeManager.CompleteActiveChallengeForNext();
        bool completedChallenge = ChallengeManager.ConsumeReturnToChallengeAfterWin();

        GrantReward();
        Hide();

        if (wasChallenge || completedChallenge)
        {
            NavigateToChallengeScene();
            return;
        }

        returnHomeAfterInterstitial = GameManager.GetOrCreate()?.CanGoHome == true;
        SubscribeNextInterstitialEvents();
#if UNITY_EDITOR
        AdsUtils.TryShowInterstitial(NextLevelInterstitialLocation);
        ContinueAfterInterstitial();
#else
        if (!AdsUtils.TryShowInterstitial(NextLevelInterstitialLocation))
            ContinueAfterInterstitial();
#endif
    }

    private void SubscribeNextInterstitialEvents()
    {
        waitingForNextInterstitial = true;
        AdsEvents.Interstitial.OnAdClosed += HandleNextInterstitialClosed;
        AdsEvents.Interstitial.OnAdShowFailed += HandleNextInterstitialFailed;
        AdsEvents.Interstitial.OnAdShowNotReady += HandleNextInterstitialNotReady;
    }

    private void UnsubscribeNextInterstitialEvents()
    {
        AdsEvents.Interstitial.OnAdClosed -= HandleNextInterstitialClosed;
        AdsEvents.Interstitial.OnAdShowFailed -= HandleNextInterstitialFailed;
        AdsEvents.Interstitial.OnAdShowNotReady -= HandleNextInterstitialNotReady;
    }

    private void HandleNextInterstitialClosed(string location, AdNetwork.AdInfo adInfo)
    {
        if (location == NextLevelInterstitialLocation) ContinueAfterInterstitial();
    }

    private void HandleNextInterstitialFailed(
        string location,
        AdNetwork.AdInfo adInfo,
        AdNetwork.AdError error)
    {
        if (location == NextLevelInterstitialLocation) ContinueAfterInterstitial();
    }

    private void HandleNextInterstitialNotReady(string location, AdNetwork.AdInfo adInfo)
    {
        if (location == NextLevelInterstitialLocation) ContinueAfterInterstitial();
    }

    private void ContinueAfterInterstitial()
    {
        if (!waitingForNextInterstitial) return;
        waitingForNextInterstitial = false;
        UnsubscribeNextInterstitialEvents();

        onNext?.Invoke();
        if (returnHomeAfterInterstitial) NavigateToHomeScene();
        else GameManager.GetOrCreate()?.NextLevel();
    }

    private static void NavigateToHomeScene()
    {
        TabManager.LastActiveTab = TabType.Home;
        AddressableSceneLoader.LoadScene("Home");
    }

    private static void NavigateToChallengeScene()
    {
        TabManager.LastActiveTab = TabType.Challenge;
        AddressableSceneLoader.LoadScene("Home");
    }
}
