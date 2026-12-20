using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    /// <summary>
    /// Visual-only feedback for login rewards: burst from the claimed day, then
    /// curve into the matching HUD icon.
    /// </summary>
    public class LoginRewardClaimEffect : MonoBehaviour
    {
        [Header("Particles")]
        [SerializeField] private RectTransform effectLayer;
        [SerializeField] private RectTransform particlePrefab;
        [SerializeField, Min(1)] private int poolCapacity = 28;
        [SerializeField, Min(11)] private int particleCount = 14;
        [SerializeField, Min(1f)] private float particleSize = 96f;
        [SerializeField, Min(0f)] private float burstRadiusMin = 115f;
        [SerializeField, Min(0f)] private float burstRadiusMax = 235f;
        [SerializeField, Min(0.01f)] private float burstDuration = 0.34f;
        [SerializeField, Min(0.01f)] private float flyDuration = 0.72f;
        [SerializeField, Min(0f)] private float maxFlyDelay = 0.14f;

        [Header("Motion")]
        [SerializeField] private Ease burstEase = Ease.OutCubic;
        [SerializeField] private Ease flyEase = Ease.InCubic;
        [SerializeField, Min(0f)] private float curveStrength = 210f;
        [SerializeField, Range(0.01f, 1f)] private float endScale = 0.16f;

        private readonly Queue<RectTransform> particlePool = new Queue<RectTransform>();
        private LoginRewardEffectTargets targets;

        private void Awake()
        {
            targets = LoginRewardEffectTargets.Active;
            PrewarmPool();
        }

        public void Play(RectTransform source, IReadOnlyList<RewardData> rewards)
        {
            if (source == null || rewards == null) return;

            bool hasCoins = false;
            bool hasHearts = false;
            foreach (RewardData reward in rewards)
            {
                if (reward == null) continue;
                hasCoins |= reward.type == LoginRewardType.Coins;
                hasHearts |= reward.type == LoginRewardType.InfiniteLife;
            }

            if (hasCoins)
            {
                CoinUI coinUI = ResolveTargets()?.CoinUI;
                if (coinUI != null)
                    PlayBurst(source, coinUI.AnimationTarget, coinUI.AnimationSprite, coinUI.PlayReceivePulse);
            }

            if (hasHearts)
            {
                HeartUI heartUI = ResolveTargets()?.HeartUI;
                if (heartUI != null)
                    PlayBurst(source, heartUI.AnimationTarget, heartUI.AnimationSprite, heartUI.PlayReceivePulse);
            }
        }

        private void PlayBurst(RectTransform source, RectTransform target, Sprite sprite, Action onFirstArrival)
        {
            if (target == null || sprite == null) return;

            RectTransform layer = effectLayer;
            if (layer == null || particlePrefab == null)
            {
                Debug.LogError("[LoginRewardClaimEffect] EffectLayer or ParticlePrefab is not configured.", this);
                return;
            }
            Vector2 start = layer.InverseTransformPoint(source.position);
            Vector2 destination = layer.InverseTransformPoint(target.position);
            int count = Mathf.Max(11, particleCount);
            bool hasArrived = false;

            for (int i = 0; i < count; i++)
            {
                RectTransform particle = GetParticle(sprite, start);
                float angle = (360f / count) * i + UnityEngine.Random.Range(-12f, 12f);
                Vector2 direction = new Vector2(
                    Mathf.Cos(angle * Mathf.Deg2Rad),
                    Mathf.Sin(angle * Mathf.Deg2Rad));
                float radius = UnityEngine.Random.Range(
                    Mathf.Min(burstRadiusMin, burstRadiusMax),
                    Mathf.Max(burstRadiusMin, burstRadiusMax));
                Vector2 spreadPoint = start + direction * radius;
                Vector2 control1 = spreadPoint + direction * curveStrength;
                Vector2 control2 = destination + new Vector2(
                    Mathf.Abs(destination.x - spreadPoint.x) * 0.18f + curveStrength * 0.35f,
                    -curveStrength * 0.35f);
                float scale = UnityEngine.Random.Range(0.86f, 1.12f);
                particle.localScale = Vector3.one * scale;

                Sequence sequence = DOTween.Sequence()
                    .SetTarget(this)
                    .SetUpdate(true)
                    .SetLink(gameObject, LinkBehaviour.KillOnDestroy);

                sequence.Append(DOVirtual.Float(0f, 1f, burstDuration, value =>
                {
                    float progress = DOVirtual.EasedValue(0f, 1f, value, burstEase);
                    particle.anchoredPosition = QuadraticBezier(
                        start,
                        start + direction * radius * 0.9f + Vector2.up * radius * 0.35f,
                        spreadPoint,
                        progress);
                    particle.localScale = Vector3.one * Mathf.Lerp(scale, scale * 0.78f, progress);
                }).SetEase(Ease.Linear));

                sequence.AppendInterval(UnityEngine.Random.Range(0f, maxFlyDelay));
                sequence.Append(DOVirtual.Float(0f, 1f, flyDuration, value =>
                {
                    float progress = DOVirtual.EasedValue(0f, 1f, value, flyEase);
                    particle.anchoredPosition = CubicBezier(
                        spreadPoint,
                        control1,
                        control2,
                        destination,
                        progress);
                    particle.localScale = Vector3.one * Mathf.Lerp(scale * 0.78f, scale * endScale, progress);
                }).SetEase(Ease.Linear));

                bool returnedToPool = false;
                TweenCallback returnToPool = () =>
                {
                    if (returnedToPool) return;
                    returnedToPool = true;
                    ReleaseParticle(particle);
                };

                sequence.OnComplete(() =>
                {
                    if (!hasArrived)
                    {
                        hasArrived = true;
                        onFirstArrival?.Invoke();
                    }

                    returnToPool();
                }).OnKill(returnToPool);
            }
        }

        private void PrewarmPool()
        {
            if (effectLayer == null || particlePrefab == null) return;

            int capacity = Mathf.Max(1, poolCapacity);
            for (int i = particlePool.Count; i < capacity; i++)
                CreatePooledParticle();
        }

        private void CreatePooledParticle()
        {
            RectTransform particle = Instantiate(particlePrefab, effectLayer);
            particle.name = particlePrefab.name;
            particle.gameObject.SetActive(false);
            particlePool.Enqueue(particle);
        }

        private RectTransform GetParticle(Sprite sprite, Vector2 position)
        {
            if (particlePool.Count == 0) CreatePooledParticle();
            RectTransform particle = particlePool.Dequeue();
            particle.SetParent(effectLayer, false);
            particle.anchorMin = particle.anchorMax = new Vector2(0.5f, 0.5f);
            particle.sizeDelta = Vector2.one * Mathf.Max(1f, particleSize);
            particle.anchoredPosition = position;
            particle.localScale = Vector3.one;

            Image image = particle.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            particle.gameObject.SetActive(true);
            particle.SetAsLastSibling();
            return particle;
        }

        private void ReleaseParticle(RectTransform particle)
        {
            if (particle == null) return;
            Image image = particle.GetComponent<Image>();
            if (image != null) image.sprite = null;
            particle.localScale = Vector3.one;
            particle.gameObject.SetActive(false);
            particlePool.Enqueue(particle);
        }

        private LoginRewardEffectTargets ResolveTargets()
        {
            if (targets == null) targets = LoginRewardEffectTargets.Active;
            return targets;
        }

        private static Vector2 QuadraticBezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float inverse = 1f - t;
            return inverse * inverse * a + 2f * inverse * t * b + t * t * c;
        }

        private static Vector2 CubicBezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float inverse = 1f - t;
            float inverseSquared = inverse * inverse;
            float tSquared = t * t;
            return inverseSquared * inverse * a
                   + 3f * inverseSquared * t * b
                   + 3f * inverse * tSquared * c
                   + tSquared * t * d;
        }

        private void OnDestroy() => DOTween.Kill(this);
    }
}
