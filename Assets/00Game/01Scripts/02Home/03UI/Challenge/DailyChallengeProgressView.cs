using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public sealed class DailyChallengeProgressView : MonoBehaviour
    {
        [SerializeField] private Image _progressBarFill;
        [SerializeField] private List<RewardItem> _rewardItems = new List<RewardItem>();

        public void Refresh(DateTime month)
        {
            ChallengeManager manager = ChallengeManager.Instance;
            if (_progressBarFill != null)
            {
                _progressBarFill.fillAmount = manager != null
                    ? manager.GetNormalizedProgress(month)
                    : 0f;
            }

            foreach (RewardItem item in _rewardItems)
            {
                if (item == null) continue;

                int milestone = item.MilestoneDays;
                bool isClaimed = manager != null &&
                                 manager.IsMilestoneClaimed(month, milestone);
                DailyChallengeRewardConfig reward = manager != null
                    ? manager.GetMilestoneReward(milestone)
                    : null;
                string valueText = reward != null
                    ? reward.Coin.ToString()
                    : string.Empty;

                item.Setup(null, valueText, isClaimed);
            }
        }
    }
}
