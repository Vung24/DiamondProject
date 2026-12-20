using System;
using DongA.GameDatas;
using UnityEngine;

namespace DongA.UI
{
    /// <summary>Owns Daily Challenge completion, milestone and progress calculations.</summary>
    public sealed class ChallengeProgress
    {
        public const int MaxProgressDays = 28;
        private static readonly int[] Milestones = { 7, 14, 21, MaxProgressDays };

        private readonly ChallengeSaveData _saveData;
        private readonly ChallengeRewardSO _rewardConfig;

        public ChallengeProgress(ChallengeSaveData saveData, ChallengeRewardSO rewardConfig)
        {
            _saveData = saveData;
            _rewardConfig = rewardConfig;
        }

        public int GetCompletedCount(DateTime month) =>
            _saveData != null ? _saveData.GetCompletedCount(month) : 0;

        public float GetNormalizedProgress(DateTime month) =>
            Mathf.Clamp01((float)GetCompletedCount(month) / MaxProgressDays);

        public bool IsDateCompleted(DateTime date) =>
            _saveData != null && _saveData.IsDateCompleted(date);

        public bool IsMilestoneClaimed(DateTime month, int milestone) =>
            _saveData != null && _saveData.IsMilestoneClaimed(month, milestone);

        public bool CompleteDate(string dateStr)
        {
            if (_saveData == null ||
                !ChallengeSaveData.TryParseDate(dateStr, out DateTime date) ||
                date.Date > DateTime.Today ||
                !_saveData.CompleteDate(dateStr))
                return false;

            return true;
        }

        public bool HasClaimableMilestone(DateTime month)
        {
            foreach (int milestone in Milestones)
            {
                if (CanClaimMilestone(month, milestone)) return true;
            }

            return false;
        }

        public bool TryClaimNextMilestone(DateTime month, out int claimedMilestone)
        {
            claimedMilestone = 0;
            if (_saveData == null) return false;

            foreach (int milestone in Milestones)
            {
                if (!CanClaimMilestone(month, milestone)) continue;

                DailyChallengeRewardConfig reward = GetMilestoneReward(milestone);
                if (reward == null || !_saveData.ClaimMilestone(month, milestone))
                    return false;

                // Save the claimed state before granting so repeated button taps
                // can never grant the same milestone more than once.
                GrantMilestoneReward(reward);
                claimedMilestone = milestone;
                return true;
            }

            return false;
        }

        private bool CanClaimMilestone(DateTime month, int milestone)
        {
            return GetCompletedCount(month) >= milestone &&
                   !IsMilestoneClaimed(month, milestone) &&
                   GetMilestoneReward(milestone) != null;
        }

        public DailyChallengeRewardConfig GetMilestoneReward(int milestone)
        {
            if (_rewardConfig != null)
                return _rewardConfig.GetReward(milestone);

            // Keep Remote Config as a safe fallback for scenes that have not yet
            // loaded the default ScriptableObject.
            DailyChallengeConfig config = RemoteConfig.instanceSafe.DailyChallengeConfig;
            return config != null ? config.GetReward(milestone) : null;
        }

        private static void GrantMilestoneReward(DailyChallengeRewardConfig reward)
        {
            if (reward == null) return;

            if (reward.Coin > 0)
                CoinSystem.Add(reward.Coin, "daily_challenge", "milestone_reward");
            if (reward.InfiniteLifeSeconds > 0)
                HeartSystem.AddUnlimitedSeconds(
                    reward.InfiniteLifeSeconds,
                    "daily_challenge",
                    "milestone_reward");

            GrantBooster(BoostType.Wand, reward.Wand);
            GrantBooster(BoostType.Vacuum, reward.Vacuum);
            GrantBooster(BoostType.Swap, reward.Swap);
            GrantBooster(BoostType.Freeze, reward.Freeze);
        }

        private static void GrantBooster(BoostType type, int quantity)
        {
            if (quantity <= 0) return;
            BoostInventory.Grant(type, quantity, "daily_challenge", "milestone_reward");
        }
    }
}
