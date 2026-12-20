using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public abstract class LoginRewardItemBase : MonoBehaviour
    {
        [Header("Common")]
        [SerializeField] private TMP_Text dayText;
        [SerializeField] private GameObject backgroundImage;
        [SerializeField] private Material todayTextMaterial;
        [Header("States")]
        // [SerializeField] private GameObject lockedState;
        [SerializeField] private GameObject claimedState;

        [SerializeField] private Sprite todaySprite;

        private Image background;
        private Sprite defaultBackgroundSprite;
        private Material defaultDayTextMaterial;

        protected virtual void Awake()
        {
            background = backgroundImage != null ? backgroundImage.GetComponent<Image>() : null;
            if (background != null)
                defaultBackgroundSprite = background.sprite;

            if (dayText != null)
                defaultDayTextMaterial = dayText.fontSharedMaterial;
        }

        public void Refresh(int day, IReadOnlyList<RewardData> rewards, bool isClaimed, bool isActive, bool isLocked, bool isToday)
        {
            UpdateDayText(day, isToday);
            UpdateRewardContent(rewards);
            SetStates(isClaimed, isActive, isLocked);
        }

        public void Clear(int day, bool isClaimed, bool isActive, bool isLocked, bool isToday)
        {
            UpdateDayText(day, isToday);
            UpdateRewardContent(null);
            SetStates(isClaimed, isActive, isLocked);
        }

        protected abstract void UpdateRewardContent(IReadOnlyList<RewardData> rewards);

        private void UpdateDayText(int day, bool isToday)
        {
            if (dayText == null) return;

            dayText.text = isToday ? "Today" : $"Day {day}";
            dayText.fontSharedMaterial = isToday && todayTextMaterial != null
                ? todayTextMaterial
                : defaultDayTextMaterial;
        }

        private void SetStates(bool isClaimed, bool isActive, bool isLocked)
        {
            if (claimedState != null) claimedState.SetActive(isClaimed);
            // if (lockedState != null) lockedState.SetActive(isLocked);
            if (background != null)
                background.sprite = isActive && todaySprite != null
                    ? todaySprite
                    : defaultBackgroundSprite;
        }

        protected static string FormatReward(RewardData reward)
        {
            if (reward == null) return string.Empty;
            if (reward.type == LoginRewardType.InfiniteLife)
                return $"{Mathf.Max(0, reward.durationMinutes)}";
            if (reward.type == LoginRewardType.Coins)
                return $"x{Mathf.Max(0, reward.quantity)}";
            return $"x{Mathf.Max(0, reward.quantity)}";
        }

        private static string GetBoosterDisplayName(BoostType boosterType) =>
            boosterType == BoostType.Swap ? "Swap" : boosterType.ToString();
    }
}
