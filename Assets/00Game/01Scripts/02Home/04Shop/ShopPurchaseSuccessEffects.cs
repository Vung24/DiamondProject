using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.Shop
{
    /// <summary>
    /// Plays the visual feedback shared by regular shop cards and coin cards.
    /// </summary>
    internal sealed class ShopPurchaseSuccessEffects : IDisposable
    {
        private readonly MonoBehaviour context;
        private readonly RectTransform root;
        private readonly Image primaryImage;
        private readonly Button purchaseButton;

        private RectTransform coinTarget;
        private Sprite coinSprite;
        private int coinIconCount;
        private float ownedExitDuration;
        private float ownedExitDistance;
        private Sequence sequence;

        public ShopPurchaseSuccessEffects(
            MonoBehaviour context,
            Image primaryImage,
            Button purchaseButton)
        {
            this.context = context;
            root = context != null ? context.transform as RectTransform : null;
            this.primaryImage = primaryImage;
            this.purchaseButton = purchaseButton;
        }

        public void Configure(
            Sprite sprite,
            RectTransform target,
            int iconCount,
            float exitDuration = 0.4f,
            float exitDistance = 500f)
        {
            coinSprite = sprite;
            coinTarget = target;
            coinIconCount = Mathf.Max(1, iconCount);
            ownedExitDuration = Mathf.Max(0.05f, exitDuration);
            ownedExitDistance = Mathf.Max(50f, exitDistance);
        }

        public void PlayOwnedExit(bool includeCoinFly, Action onComplete)
        {
            RectTransform source = GetCoinSource();
            if (CanPlayCoinFly(includeCoinFly, source))
                CoinAnim.PlayBurst(coinSprite, source, coinTarget, coinIconCount);

            if (root == null)
            {
                onComplete?.Invoke();
                return;
            }

            CanvasGroup canvasGroup = context.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                Debug.LogError("Shop purchase effect requires a prebuilt CanvasGroup.", context);
                onComplete?.Invoke();
                return;
            }

            Vector2 startPosition = root.anchoredPosition;
            Vector3 startScale = root.localScale;
            float exitDistance = Mathf.Max(ownedExitDistance, root.rect.height);

            root.DOKill();
            canvasGroup.DOKill();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.alpha = 1f;

            sequence = DOTween.Sequence().SetUpdate(true);
            sequence.Append(root.DOPunchScale(Vector3.one * 0.08f, 0.18f, 8, 0.7f));
            sequence.Append(
                root.DOAnchorPosY(startPosition.y + exitDistance, ownedExitDuration)
                    .SetEase(Ease.InBack));
            sequence.Join(
                canvasGroup.DOFade(0f, ownedExitDuration * 0.65f)
                    .SetDelay(ownedExitDuration * 0.35f));
            sequence.OnComplete(() =>
            {
                root.anchoredPosition = startPosition;
                root.localScale = startScale;
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
                sequence = null;
                onComplete?.Invoke();
            });
        }

        public void PlayConsumablePulse(bool includeCoinFly, Action onComplete)
        {
            RectTransform source = GetCoinSource();
            bool playCoinFly = CanPlayCoinFly(includeCoinFly, source);
            int remainingEffects = playCoinFly ? 2 : 1;

            void CompleteEffect()
            {
                remainingEffects--;
                if (remainingEffects > 0) return;
                sequence = null;
                onComplete?.Invoke();
            }

            if (playCoinFly)
                CoinAnim.PlayBurst(coinSprite, source, coinTarget, coinIconCount, CompleteEffect);

            if (root == null)
            {
                CompleteEffect();
                return;
            }

            root.DOKill();
            sequence = DOTween.Sequence().SetUpdate(true);
            sequence.Append(root.DOPunchScale(Vector3.one * 0.1f, 0.32f, 10, 0.75f));
            sequence.OnComplete(CompleteEffect);
        }

        public void Dispose()
        {
            sequence?.Kill();
            sequence = null;
            root?.DOKill();

            if (context != null)
                context.GetComponent<CanvasGroup>()?.DOKill();
        }

        private bool CanPlayCoinFly(bool requested, RectTransform source) =>
            requested && coinSprite != null && source != null && coinTarget != null;

        private RectTransform GetCoinSource()
        {
            if (primaryImage != null && primaryImage.gameObject.activeInHierarchy)
                return primaryImage.rectTransform;
            if (purchaseButton != null)
                return purchaseButton.transform as RectTransform;
            return root;
        }
    }
}
