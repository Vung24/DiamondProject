using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    /// <summary>Visual controller for the three-reward final login item.</summary>
    public class LoginRewardFinalItemView : LoginRewardItemBase
    {
        [Header("Final Rewards")]
        [SerializeField] private List<TMP_Text> rewardTexts = new List<TMP_Text>(3);
        [SerializeField] private List<Image> rewardIcons = new List<Image>(3);

        protected override void UpdateRewardContent(IReadOnlyList<RewardData> rewards)
        {
            for (int i = 0; i < rewardTexts.Count; i++)
            {
                if (rewardTexts[i] == null) continue;
                rewardTexts[i].text = rewards != null && i < rewards.Count
                    ? FormatReward(rewards[i])
                    : string.Empty;
            }

            for (int i = 0; i < rewardIcons.Count; i++)
            {
                if (rewardIcons[i] == null) continue;
                Sprite sprite = rewards != null && i < rewards.Count && rewards[i] != null
                    ? rewards[i].sprite
                    : null;
                rewardIcons[i].sprite = sprite;
                rewardIcons[i].enabled = sprite != null;
            }
        }
    }
}
