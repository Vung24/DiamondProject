using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public class LoginRewardItemView : LoginRewardItemBase
    {
        [Header("Item Reward")]
        [SerializeField] private TMPro.TMP_Text rewardText;
        [SerializeField] private Image rewardIcon;

        protected override void UpdateRewardContent(IReadOnlyList<RewardData> rewards)
        {
            RewardData reward = rewards != null && rewards.Count > 0 ? rewards[0] : null;
            if (rewardText != null) rewardText.text = FormatReward(reward);

            if (rewardIcon != null)
            {
                rewardIcon.sprite = reward != null ? reward.sprite : null;
                rewardIcon.enabled = reward != null && reward.sprite != null;
            }
        }
    }
}
