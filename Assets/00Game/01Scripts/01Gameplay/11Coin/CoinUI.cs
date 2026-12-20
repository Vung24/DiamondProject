using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;



public class CoinUI : MonoBehaviour
{
    private static readonly HashSet<CoinUI> ActiveInstances = new HashSet<CoinUI>();

    public static IEnumerable<CoinUI> Active => ActiveInstances;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => ActiveInstances.Clear();

    [SerializeField] private TextMeshProUGUI countText;
    [SerializeField] private bool shortFormat = true;
    [SerializeField] private float countDuration = 0.5f;

    [Header("Rung khi không đủ tiền")]
    [SerializeField] private RectTransform shakeTarget;
    [SerializeField] private float shakeDuration = 0.4f;
    [SerializeField] private float shakeStrength = 18f;

    [Header("Coin Fly Animation")]
    [SerializeField] private Image animationIcon;
    [Tooltip("Destination for Login Reward particles. Leave empty to use animationIcon.")]
    [SerializeField] private RectTransform animationTarget;
    [SerializeField, Min(1f)] private float receivePulseScale = 1.18f;
    [SerializeField, Min(0.01f)] private float receivePulseDuration = 0.22f;

    private int displayed;
    private Tween countTween;
    private Tween shakeTween;
    private Tween receivePulseTween;

    public RectTransform AnimationTarget =>
        animationTarget != null
            ? animationTarget
            : animationIcon != null
            ? animationIcon.rectTransform
            : shakeTarget != null
                ? shakeTarget
                : transform as RectTransform;

    public Sprite AnimationSprite =>
        animationIcon != null ? animationIcon.sprite : null;

    private void OnEnable()
    {
        ActiveInstances.Add(this);
        GameEvents.OnCoinsChanged += OnCoinsChanged;
        GameEvents.OnInsufficientCoins += Shake;
        displayed = CoinSystem.Current;
        SetText(displayed);
    }

    private void OnDisable()
    {
        ActiveInstances.Remove(this);
        GameEvents.OnCoinsChanged -= OnCoinsChanged;
        GameEvents.OnInsufficientCoins -= Shake;
        countTween?.Kill();
        shakeTween?.Kill();
        receivePulseTween?.Kill();
    }


    public void Shake()
    {
        var rt = shakeTarget != null ? shakeTarget : transform as RectTransform;
        if (rt == null) return;
        shakeTween?.Kill(true);
        shakeTween = rt.DOShakeAnchorPos(shakeDuration, new Vector2(shakeStrength, 0f), 20, 90f, false, true)
                       .SetUpdate(true);
    }

    public void PlayReceivePulse()
    {
        RectTransform target = animationIcon != null
            ? animationIcon.rectTransform
            : AnimationTarget;
        if (target == null) return;

        receivePulseTween?.Kill(true);
        Vector3 baseScale = target.localScale;
        receivePulseTween = DOTween.Sequence()
            .Append(target.DOScale(baseScale * receivePulseScale, receivePulseDuration * 0.45f)
                .SetEase(Ease.OutBack))
            .Append(target.DOScale(baseScale, receivePulseDuration * 0.55f)
                .SetEase(Ease.OutQuad))
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }

    private void OnCoinsChanged(int coins) => AnimateTo(coins);

    private void AnimateTo(int target)
    {
        countTween?.Kill();
        if (countDuration <= 0f) { displayed = target; SetText(target); return; }

        float from = displayed;
        countTween = DOVirtual.Float(from, target, countDuration, UpdateDisplayedCoinCount)
                              .SetEase(Ease.OutCubic)
                              .SetUpdate(true);
    }

    private void UpdateDisplayedCoinCount(float value)
    {
        displayed = Mathf.RoundToInt(value);
        SetText(displayed);
    }

    private void SetText(int coins)
    {
        if (countText == null) return;
        countText.text = shortFormat ? GamePrefs.FormatCoin(coins) : coins.ToString();
    }

    [ContextMenu("DEBUG: +100")]
    private void DebugAdd() => CoinSystem.Add(100);

    [ContextMenu("DEBUG: -100")]
    private void DebugSpend() => CoinSystem.TrySpend(100, "debug_coin_ui", "debug_spend");
}
