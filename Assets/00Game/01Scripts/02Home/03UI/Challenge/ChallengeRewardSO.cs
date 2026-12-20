using System;
using System.Collections.Generic;
using UnityEngine;

namespace DongA.UI
{
    [Serializable]
    public sealed class ChallengeMilestoneReward
    {
        [Min(1)] public int MilestoneDays;
        public DailyChallengeRewardConfig Reward = new DailyChallengeRewardConfig();
    }

    [CreateAssetMenu(
        fileName = "DailyChallengeReward",
        menuName = "Diamond Puzzle/Challenge/Reward Config")]
    public sealed class ChallengeRewardSO : ScriptableObject
    {
        [SerializeField] private List<ChallengeMilestoneReward> rewards =
            new List<ChallengeMilestoneReward>
            {
                CreateReward(7, coin: 100),
                CreateReward(14, coin: 150, freeze: 1),
                CreateReward(21, coin: 200, infiniteLifeSeconds: 900, swap: 1),
                CreateReward(
                    28,
                    coin: 300,
                    infiniteLifeSeconds: 1800,
                    wand: 1,
                    vacuum: 1,
                    swap: 1,
                    freeze: 1)
            };

        public IReadOnlyList<ChallengeMilestoneReward> Rewards => rewards;

        public DailyChallengeRewardConfig GetReward(int milestoneDays)
        {
            foreach (ChallengeMilestoneReward entry in rewards)
            {
                if (entry != null && entry.MilestoneDays == milestoneDays)
                    return entry.Reward;
            }

            return null;
        }

        private void OnValidate()
        {
            rewards.RemoveAll(entry => entry == null);
            rewards.Sort((left, right) => left.MilestoneDays.CompareTo(right.MilestoneDays));

            foreach (ChallengeMilestoneReward entry in rewards)
            {
                entry.MilestoneDays = Mathf.Max(1, entry.MilestoneDays);
                if (entry.Reward == null)
                    entry.Reward = new DailyChallengeRewardConfig();

                ClampReward(entry.Reward);
            }
        }

        private static ChallengeMilestoneReward CreateReward(
            int milestoneDays,
            int coin,
            int infiniteLifeSeconds = 0,
            int wand = 0,
            int vacuum = 0,
            int swap = 0,
            int freeze = 0)
        {
            return new ChallengeMilestoneReward
            {
                MilestoneDays = milestoneDays,
                Reward = new DailyChallengeRewardConfig
                {
                    Coin = coin,
                    InfiniteLifeSeconds = infiniteLifeSeconds,
                    Wand = wand,
                    Vacuum = vacuum,
                    Swap = swap,
                    Freeze = freeze
                }
            };
        }

        private static void ClampReward(DailyChallengeRewardConfig reward)
        {
            reward.Coin = Mathf.Max(0, reward.Coin);
            reward.InfiniteLifeSeconds = Mathf.Max(0, reward.InfiniteLifeSeconds);
            reward.Wand = Mathf.Max(0, reward.Wand);
            reward.Vacuum = Mathf.Max(0, reward.Vacuum);
            reward.Swap = Mathf.Max(0, reward.Swap);
            reward.Freeze = Mathf.Max(0, reward.Freeze);
        }
    }
}
