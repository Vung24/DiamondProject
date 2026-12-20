using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.Shop
{
    public class RewardedCoinShopItem : MonoBehaviour
    {
        private const string NextClaimTimeKey = "ShopRewardedCoin_NextClaimUtc";
        private const string FirstFreeClaimedKey = "ShopRewardedCoin_FirstFreeClaimed";

        public static event Action AvailabilityChanged;

        [Header("Reward")]
        [SerializeField, Min(1)] private int coinReward = 30;
        [SerializeField, Min(1)] private int cooldownMinutes = 60;

        [Header("Views")]
        [SerializeField] private Button claimButton;
        [SerializeField] private GameObject claimState;
        [SerializeField] private GameObject cooldownState;
        [SerializeField] private TextMeshProUGUI rewardAmountText;
        [SerializeField] private TextMeshProUGUI claimText;
        [SerializeField] private Sprite freeClaimButtonSprite;
        [SerializeField] private Sprite rewardedClaimButtonSprite;
        [SerializeField] private GameObject adsIcon;
        [SerializeField] private TextMeshProUGUI cooldownText;
        [SerializeField] private GameObject badgeNotice;

        [Header("Badge Animation")]
        [SerializeField, Min(1f)] private float badgePulseScale = 1.15f;
        [SerializeField, Min(0.05f)] private float badgePulseDuration = 0.22f;
        [SerializeField, Min(0f)] private float badgeLoopDelay = 0.65f;
        [SerializeField, Range(0f, 30f)] private float badgeWobbleAngle = 10f;

        private bool isWaitingForAd;
        private long lastDisplayedSecond = -1;
        private Tween badgeTween;
        private Vector3 badgeBaseScale = Vector3.one;
        private Vector3 badgeBaseEulerAngles;

        private void Awake()
        {
            if (claimButton != null) claimButton.onClick.AddListener(Claim);
            if (rewardAmountText != null) rewardAmountText.text = coinReward.ToString();
            if (badgeNotice != null)
            {
                badgeBaseScale = badgeNotice.transform.localScale;
                badgeBaseEulerAngles = badgeNotice.transform.localEulerAngles;
            }
            RefreshState(force: true);
        }

        private void OnEnable()
        {
            RefreshState(force: true);
        }

        private void OnDisable()
        {
            StopBadgeAnimation();
        }

        private void OnDestroy()
        {
            if (claimButton != null) claimButton.onClick.RemoveListener(Claim);
            StopBadgeAnimation();
        }

        private void Update()
        {
            RefreshState(force: false);
        }

        private void Claim()
        {
            if (isWaitingForAd || GetRemainingSeconds() > 0) return;

            AnalyticsNavigation.Button(
                "shop",
                HasClaimedFirstFree ? "claim_coin_ads" : "claim_coin_free");
            if (!HasClaimedFirstFree)
            {
                PlayerPrefs.SetInt(FirstFreeClaimedKey, 1);
                PlayerPrefs.Save();
                CoinSystem.Add(coinReward, "shop_free_coin", "free");
                RefreshState(force: true);
                AvailabilityChanged?.Invoke();
                return;
            }

            isWaitingForAd = true;
            if (claimButton != null) claimButton.interactable = false;

            AdsUtils.ShowReward(
                (success, location, _) =>
                {
                    if (this == null) return;

                    isWaitingForAd = false;
                    if (!success)
                    {
                        RefreshState(force: true);
                        return;
                    }

                    long nextClaimUtc = DateTimeOffset.UtcNow
                        .AddMinutes(cooldownMinutes)
                        .ToUnixTimeSeconds();
                    PlayerPrefs.SetString(NextClaimTimeKey, nextClaimUtc.ToString());
                    PlayerPrefs.Save();
                    CoinSystem.Add(coinReward, location, "ads");
                    RefreshState(force: true);
                    AvailabilityChanged?.Invoke();
                },
                location: "shop_free_coin",
                reward: $"+{coinReward} coins");
        }

        private void RefreshState(bool force)
        {
            long remainingSeconds = GetRemainingSeconds();
            if (!force && remainingSeconds == lastDisplayedSecond) return;
            lastDisplayedSecond = remainingSeconds;

            bool canClaim = remainingSeconds <= 0;
            if (claimState != null) claimState.SetActive(canClaim);
            if (cooldownState != null) cooldownState.SetActive(!canClaim);
            SetBadgeVisible(canClaim);
            if (claimButton != null) claimButton.interactable = canClaim && !isWaitingForAd;
            bool requiresAd = HasClaimedFirstFree;
            if (claimText != null) claimText.text = requiresAd ? "CLAIM" : "FREE";
            if (adsIcon != null) adsIcon.SetActive(requiresAd);
            if (claimButton != null && claimButton.image != null)
            {
                var buttonSprite = requiresAd ? rewardedClaimButtonSprite : freeClaimButtonSprite;
                if (buttonSprite != null) claimButton.image.sprite = buttonSprite;
            }

            if (!canClaim && cooldownText != null)
            {
                long minutes = remainingSeconds / 60;
                long seconds = remainingSeconds % 60;
                cooldownText.text = $"{minutes}M{seconds:00}S";
            }
        }

        private void SetBadgeVisible(bool visible)
        {
            if (badgeNotice == null) return;

            if (!visible)
            {
                StopBadgeAnimation();
                badgeNotice.SetActive(false);
                return;
            }

            badgeNotice.SetActive(true);
            if (badgeTween != null && badgeTween.IsActive()) return;

            Transform badgeTransform = badgeNotice.transform;
            badgeTransform.localScale = badgeBaseScale;
            badgeTransform.localEulerAngles = badgeBaseEulerAngles;

            badgeTween = DOTween.Sequence()
                .Append(badgeTransform
                    .DOScale(badgeBaseScale * badgePulseScale, badgePulseDuration)
                    .SetEase(Ease.OutBack))
                .Join(badgeTransform
                    .DOLocalRotate(
                        badgeBaseEulerAngles + Vector3.forward * badgeWobbleAngle,
                        badgePulseDuration * 0.5f)
                    .SetEase(Ease.OutQuad))
                .Append(badgeTransform
                    .DOLocalRotate(
                        badgeBaseEulerAngles - Vector3.forward * badgeWobbleAngle,
                        badgePulseDuration * 0.5f)
                    .SetEase(Ease.InOutQuad))
                .Append(badgeTransform
                    .DOLocalRotate(badgeBaseEulerAngles, badgePulseDuration * 0.5f)
                    .SetEase(Ease.OutQuad))
                .Join(badgeTransform
                    .DOScale(badgeBaseScale, badgePulseDuration)
                    .SetEase(Ease.OutQuad))
                .AppendInterval(badgeLoopDelay)
                .SetLoops(-1, LoopType.Restart)
                .SetUpdate(true)
                .SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }

        private void StopBadgeAnimation()
        {
            badgeTween?.Kill();
            badgeTween = null;

            if (badgeNotice == null) return;
            badgeNotice.transform.localScale = badgeBaseScale;
            badgeNotice.transform.localEulerAngles = badgeBaseEulerAngles;
        }

        private static bool HasClaimedFirstFree => PlayerPrefs.GetInt(FirstFreeClaimedKey, 0) != 0;

        private static long GetRemainingSeconds()
        {
            string storedValue = PlayerPrefs.GetString(NextClaimTimeKey, "0");
            if (!long.TryParse(storedValue, out long nextClaimUtc)) return 0;

            long nowUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return Math.Max(0, nextClaimUtc - nowUtc);
        }

        public static bool IsClaimAvailable => GetRemainingSeconds() <= 0;
    }
}
