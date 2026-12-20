using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;



public class HeartUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI countText;
    [SerializeField] private GameObject timerRoot;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private Button addLivesButton;
    [SerializeField] private GameObject addLivesIcon;

    [Header("Receive Animation")]
    [SerializeField] private Image animationIcon;
    [SerializeField] private Sprite unlimitedHeartSprite;
    [SerializeField, Min(1f)] private float receivePulseScale = 1.22f;
    [SerializeField, Min(0.01f)] private float receivePulseDuration = 0.24f;

    private float pollTimer;
    private Button runtimeButton;
    private Tween receivePulseTween;
    private Sprite normalHeartSprite;

    public RectTransform AnimationTarget =>
        animationIcon != null ? animationIcon.rectTransform : transform as RectTransform;

    public Sprite AnimationSprite =>
        animationIcon != null ? animationIcon.sprite : null;

    private void Awake()
    {
        if (animationIcon != null) normalHeartSprite = animationIcon.sprite;



        runtimeButton = addLivesButton;
        if (runtimeButton == null) runtimeButton = GetComponent<Button>();
        if (runtimeButton == null)
        {
            Debug.LogError("HeartUI: prebuilt add-lives Button is missing.", this);
            return;
        }
        runtimeButton.onClick.AddListener(OpenRefillLives);
    }

    private void OnEnable()
    {
        GameEvents.OnHeartsChanged += OnHeartsChanged;
        Refresh();
    }

    private void OnDisable() => GameEvents.OnHeartsChanged -= OnHeartsChanged;

    private void OnDestroy()
    {
        if (runtimeButton != null) runtimeButton.onClick.RemoveListener(OpenRefillLives);
        receivePulseTween?.Kill();
    }

    public void PlayReceivePulse()
    {
        RectTransform target = AnimationTarget;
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

    private void Update()
    {
        pollTimer += Time.unscaledDeltaTime;
        if (pollTimer < 1f) return;
        pollTimer = 0f;
        Refresh();
    }

    private void OnHeartsChanged(int hearts)
    {
        if (countText != null) countText.text = hearts.ToString();
        RefreshTimer();
    }

    private void Refresh()
    {
        if (countText != null) countText.text = HeartSystem.Current.ToString();
        RefreshTimer();
    }

    private void RefreshTimer()
    {
        bool hasUnlimited = HeartSystem.HasUnlimited;
        bool isFull = HeartSystem.IsFull;
        if (timerRoot != null) timerRoot.SetActive(true);
        if (countText != null) countText.gameObject.SetActive(!hasUnlimited);
        if (addLivesIcon != null) addLivesIcon.SetActive(!isFull);
        if (runtimeButton != null) runtimeButton.interactable = !isFull;
        if (animationIcon != null)
            animationIcon.sprite = hasUnlimited && unlimitedHeartSprite != null
                ? unlimitedHeartSprite
                : normalHeartSprite;
        if (timerText == null) return;

        if (hasUnlimited)
        {
            int seconds = Mathf.CeilToInt(HeartSystem.UnlimitedSecondsRemaining);
            timerText.text = FormatDuration(seconds);
        }
        else if (isFull)
        {
            timerText.text = "Full";
        }
        else
        {
            var s = Mathf.CeilToInt(HeartSystem.SecondsToNext);
            timerText.text = $"{s / 60:00}:{s % 60:00}";
        }
    }

    private static string FormatDuration(int totalSeconds)
    {
        totalSeconds = Mathf.Max(0, totalSeconds);
        int hours = totalSeconds / 3600;
        int minutes = totalSeconds % 3600 / 60;
        int seconds = totalSeconds % 60;
        return hours > 0
            ? $"{hours:00}:{minutes:00}:{seconds:00}"
            : $"{minutes:00}:{seconds:00}";
    }

    private void OpenRefillLives()
    {
        if (!HeartSystem.IsFull) GameEvents.RaiseOutOfLives();
    }

    [ContextMenu("DEBUG: Consume 1")]
    private void DebugConsume() => HeartSystem.Consume("debug_heart_ui", "debug_consume");

    [ContextMenu("DEBUG: Add 1")]
    private void DebugAdd() => HeartSystem.Add(1);

    [ContextMenu("DEBUG: Refill")]
    private void DebugRefill() => HeartSystem.Refill();
}
