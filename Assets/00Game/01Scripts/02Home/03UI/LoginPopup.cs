using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    /// <summary>
    /// Daily login reward popup.
    /// Configure the seven reward entries and their visual states in the Inspector.
    /// </summary>
    public class LoginPopup : PopupBase
    {
        public const string AddressableKey = "Canvas_LoginPopup";

        private const int RewardDayCount = 7;
        private const string NextDayKey = "LoginReward_NextDay";
        private const string ClaimDateKey = "LoginReward_ClaimDate";
        private const string ClaimedDayKey = "LoginReward_ClaimedDay";
        private const string ClaimMultiplierKey = "LoginReward_ClaimMultiplier";

        [Header("Rewards")]
        [SerializeField] private LoginRewardDataSO rewardData;
        [SerializeField] private List<LoginRewardItemBase> dayViews = new List<LoginRewardItemBase>(RewardDayCount);

        [Header("Actions")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button claimButton;
        [SerializeField] private TextMeshProUGUI remainingTimeText;
        [SerializeField] private Button claimX2Button;
        [SerializeField] private GameObject comeBackTomorrowText;
        [SerializeField] private TMP_Text comeBackTomorrowLabel;

        [Header("Claim Effects")]
        [SerializeField] private LoginRewardClaimEffect claimEffect;

        private bool claimX2InProgress;
        private int pendingClaimX2Day;
        private string lastRefreshDateKey;
        private float nextCountdownRefreshTime;

        public static bool HasClaimedToday =>
            PlayerPrefs.GetString(ClaimDateKey, string.Empty) == GetTodayKey();

        public static bool ShouldShowToday => !HasClaimedToday;

        protected override void Awake()
        {
            base.Awake();

            // Item order follows the hierarchy: regular Day 1-6, then the final Day 7 item.
            dayViews = new List<LoginRewardItemBase>(GetComponentsInChildren<LoginRewardItemBase>(true));

            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (claimButton != null) claimButton.onClick.AddListener(ClaimOnce);
            if (claimX2Button != null) claimX2Button.onClick.AddListener(ClaimDouble);
            if (claimEffect == null) claimEffect = GetComponent<LoginRewardClaimEffect>();
        }

        private void OnDestroy()
        {
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (claimButton != null) claimButton.onClick.RemoveListener(ClaimOnce);
            if (claimX2Button != null) claimX2Button.onClick.RemoveListener(ClaimDouble);
            // base.OnDestroy();
        }

        public override void ShowPopup()
        {
            lastRefreshDateKey = GetTodayKey();
            RefreshUI();
            base.ShowPopup();
        }

        private void Update()
        {
            string todayKey = GetTodayKey();
            if (todayKey != lastRefreshDateKey)
            {
                lastRefreshDateKey = todayKey;
                claimX2InProgress = false;
                RefreshUI();
            }

            if (Time.unscaledTime >= nextCountdownRefreshTime)
            {
                nextCountdownRefreshTime = Time.unscaledTime + 1f;
                RefreshCountdown();
            }
        }

        public void Close()
        {
            HidePopup(true);
        }

        private void ClaimOnce()
        {
            if (claimX2InProgress || HasClaimedToday) return;

            AnalyticsNavigation.Button("login_reward", "claim");
            int day = GetNextRewardDay();
            if (!TryGetRewards(day, out IReadOnlyList<RewardData> rewards)) return;

            PlayClaimEffect(day, rewards);
            GrantRewards(rewards, 1, "free");
            SaveClaim(day, 1);
            RefreshUI();
        }

        private void ClaimDouble()
        {
            if (claimX2InProgress || GetClaimMultiplierToday() >= 2) return;

            AnalyticsNavigation.Button("login_reward", "claim_x2");
            int day = HasClaimedToday
                ? Mathf.Clamp(PlayerPrefs.GetInt(ClaimedDayKey, 1), 1, RewardDayCount)
                : GetNextRewardDay();

            if (!TryGetRewards(day, out _)) return;

            claimX2InProgress = true;
            pendingClaimX2Day = day;
            SetActionButtons(false, false);

            // Hide the popup before requesting the ad. The popup canvas uses a very
            // high sorting order and can otherwise cover an in-game rewarded-ad view.
            // OnPopupHidden is invoked after the close animation has fully finished.
            HidePopup(true);
        }

        protected override void OnPopupHidden()
        {
            base.OnPopupHidden();

            if (!claimX2InProgress || pendingClaimX2Day <= 0) return;

            int day = pendingClaimX2Day;
            pendingClaimX2Day = 0;

            if (!TryGetRewards(day, out IReadOnlyList<RewardData> rewards))
            {
                claimX2InProgress = false;
                ShowPopup();
                return;
            }

            AdsUtils.ShowReward(
                (success, _, _) =>
                {
                    if (this == null) return;

                    claimX2InProgress = false;
                    if (!success)
                    {
                        ShowPopup();
                        return;
                    }

                    int currentMultiplier = GetClaimMultiplierToday();
                    int missingMultiplier = currentMultiplier <= 0 ? 2 : 1;
                    GrantRewards(rewards, missingMultiplier, "ads");

                    if (currentMultiplier <= 0)
                        SaveClaim(day, 2);
                    else
                        PlayerPrefs.SetInt(ClaimMultiplierKey, 2);

                    PlayerPrefs.Save();
                    ShowPopup();
                    PlayClaimEffect(day, rewards);
                },
                location: "login_reward",
                reward: $"day_{day}_x2");
        }

        private void RefreshUI()
        {
            int nextDay = GetNextRewardDay();
            bool claimedToday = HasClaimedToday;
            int displayedDay = claimedToday
                ? Mathf.Clamp(PlayerPrefs.GetInt(ClaimedDayKey, nextDay), 1, RewardDayCount)
                : nextDay;
            int multiplier = claimedToday ? GetClaimMultiplierToday() : 0;
            bool canClaimOnce = !claimedToday;
            bool canClaimX2 = multiplier < 2;
            SetActionButtons(canClaimOnce, canClaimX2);
            if (comeBackTomorrowText != null)
                comeBackTomorrowText.SetActive(multiplier >= 2);
            if (multiplier >= 2 && comeBackTomorrowLabel != null)
                comeBackTomorrowLabel.text = "Come back tomorrow for\nmore rewards";
            RefreshCountdown();

            for (int i = 0; i < dayViews.Count; i++)
            {
                LoginRewardItemBase view = dayViews[i];
                if (view == null) continue;

                int day = i + 1;
                bool isClaimed = day < displayedDay || (day == displayedDay && claimedToday);
                bool isActive = day == displayedDay && !claimedToday;
                bool isLocked = day > displayedDay;
                bool isToday = day == displayedDay;

                if (TryGetDayData(day, out LoginRewardDayData dayData))
                {
                    view.Refresh(day, dayData.rewards, isClaimed, isActive, isLocked, isToday);
                }
                else
                {
                    view.Clear(day, isClaimed, isActive, isLocked, isToday);
                }
            }
        }

        private void SetActionButtons(bool canClaimOnce, bool canClaimX2)
        {
            // Once the x2 reward is complete there is no action left for today.
            // Hide both buttons and let RefreshUI show ComeBackTomorrow instead.
            bool showActionButtons = canClaimOnce || canClaimX2;

            if (claimButton != null)
            {
                claimButton.gameObject.SetActive(showActionButtons);
                claimButton.interactable = canClaimOnce && !claimX2InProgress;
            }

            if (claimX2Button != null)
            {
                claimX2Button.gameObject.SetActive(canClaimX2);
                claimX2Button.interactable = canClaimX2 && !claimX2InProgress;
            }
        }

        private void RefreshCountdown()
        {
            if (!HasClaimedToday)
            {
                if (remainingTimeText != null) remainingTimeText.text = "Claim";
                return;
            }

            TimeSpan remaining = DateTime.Today.AddDays(1) - DateTime.Now;
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
            string countdown = $"{remaining.Hours:00}H:{remaining.Minutes:00}M";
            if (remainingTimeText != null) remainingTimeText.text = countdown;
        }

        private static void GrantRewards(IReadOnlyList<RewardData> rewards, int multiplier, string manner)
        {
            if (rewards == null) return;
            foreach (RewardData reward in rewards)
            {
                if (reward == null) continue;

                switch (reward.type)
                {
                    case LoginRewardType.Coins:
                    {
                        int amount = Mathf.Max(0, reward.quantity) * Mathf.Max(1, multiplier);
                        if (amount > 0) CoinSystem.Add(amount, "login_reward", manner);
                        break;
                    }
                    case LoginRewardType.Booster:
                    {
                        int amount = Mathf.Max(0, reward.quantity) * Mathf.Max(1, multiplier);
                        if (amount > 0) BoostInventory.Grant(reward.boosterType, amount, "login_reward", manner);
                        break;
                    }
                    case LoginRewardType.InfiniteLife:
                    {
                        int durationMinutes = Mathf.Max(0, reward.durationMinutes) * Mathf.Max(1, multiplier);
                        if (durationMinutes > 0)
                            HeartSystem.AddUnlimitedMinutes(
                                durationMinutes,
                                "login_reward",
                                manner);
                        break;
                    }
                }
            }
        }

        private void SaveClaim(int day, int multiplier)
        {
            PlayerPrefs.SetString(ClaimDateKey, GetTodayKey());
            PlayerPrefs.SetInt(ClaimedDayKey, day);
            PlayerPrefs.SetInt(ClaimMultiplierKey, multiplier);

            if (multiplier >= 2 || multiplier == 1)
            {
                int nextDay = day >= RewardDayCount ? 1 : day + 1;
                PlayerPrefs.SetInt(NextDayKey, nextDay);
            }

            PlayerPrefs.Save();
        }

        private int GetNextRewardDay() =>
            Mathf.Clamp(PlayerPrefs.GetInt(NextDayKey, 1), 1, RewardDayCount);

        private int GetClaimMultiplierToday() =>
            HasClaimedToday ? PlayerPrefs.GetInt(ClaimMultiplierKey, 1) : 0;

        private bool TryGetRewards(int day, out IReadOnlyList<RewardData> rewards)
        {
            if (TryGetDayData(day, out LoginRewardDayData dayData))
            {
                rewards = dayData.rewards;
                return true;
            }

            rewards = null;
            Debug.LogError($"[LoginPopup] Reward data or reward for Day {day} is not configured.", this);
            return false;
        }

        private bool TryGetDayData(int day, out LoginRewardDayData dayData)
        {
            int index = day - 1;
            if (rewardData != null && index >= 0 && index < rewardData.Rewards.Count &&
                rewardData.Rewards[index] != null && rewardData.Rewards[index].rewards != null &&
                rewardData.Rewards[index].rewards.Count > 0)
            {
                dayData = rewardData.Rewards[index];
                return true;
            }

            dayData = null;
            return false;
        }

        private void PlayClaimEffect(int day, IReadOnlyList<RewardData> rewards)
        {
            int index = day - 1;
            if (claimEffect == null || index < 0 || index >= dayViews.Count) return;

            LoginRewardItemBase sourceView = dayViews[index];
            if (sourceView != null)
                claimEffect.Play(sourceView.transform as RectTransform, rewards);
        }

        private static string GetTodayKey() => DateTime.Today.ToString("yyyy-MM-dd");

    }
}
