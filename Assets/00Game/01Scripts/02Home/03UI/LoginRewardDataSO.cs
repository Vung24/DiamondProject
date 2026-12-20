using System;
using System.Collections.Generic;
using UnityEngine;

namespace DongA.UI
{
    public enum LoginRewardType
    {
        Coins,
        Booster,
        InfiniteLife,
    }

    [Serializable]
    public class RewardData
    {
        public Sprite sprite;
        [Min(1)] public int quantity = 1;
        public LoginRewardType type = LoginRewardType.Coins;
        public BoostType boosterType = BoostType.Vacuum;
        [Min(1)] public int durationMinutes = 30;
    }

    [Serializable]
    public class LoginRewardDayData
    {
        public List<RewardData> rewards = new List<RewardData>();
    }

    [CreateAssetMenu(fileName = "LoginRewardDataSO", menuName = "Diamond Puzzle/Login/Login Reward Data")]
    public class LoginRewardDataSO : ScriptableObject
    {
        [SerializeField] private List<LoginRewardDayData> rewards = new List<LoginRewardDayData>(7);

        public IReadOnlyList<LoginRewardDayData> Rewards => rewards;

        private void OnValidate()
        {
            for (int i = 0; i < rewards.Count; i++)
            {
                if (rewards[i] == null || rewards[i].rewards == null) continue;

                // Infinite Life is reserved for Day 7.
                if (i != 6)
                {
                    foreach (RewardData reward in rewards[i].rewards)
                    {
                        if (reward != null && reward.type == LoginRewardType.InfiniteLife)
                            reward.type = LoginRewardType.Coins;
                    }
                }
            }
        }
    }
}
