using DG.Tweening;
using DongA.GameDatas;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class CanvasLevelHard : MonoBehaviour
{
    public const string AddressableKey = "Canvas_LevelHard";
    public static bool BlocksBoosterTutorial { get; private set; }
    public static bool IsShowRequestActive => BlocksBoosterTutorial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState() => BlocksBoosterTutorial = false;

    public static void BeginShowRequest() => BlocksBoosterTutorial = true;
    public static void CancelShowRequest() => BlocksBoosterTutorial = false;

    [Header("References")]
    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private Graphic dim;
    [SerializeField] private RectTransform icon;
    [FormerlySerializedAs("hardSprite")]
    [SerializeField] private Sprite hardIcon;
    [FormerlySerializedAs("superHardSprite")]
    [SerializeField] private Sprite superHardIcon;

    [Header("Center Impact")]
    [FormerlySerializedAs("dropStartScale")]
    [SerializeField, Min(1f)] private float startScale = 1.55f;
    [SerializeField, Min(1f)] private float impactScale = 1.18f;
    [SerializeField] private float impactRotation = 6f;
    [SerializeField, Min(0.01f)] private float impactInDuration = 0.2f;
    [SerializeField, Min(0.01f)] private float impactDuration = 0.08f;
    [SerializeField, Min(0.01f)] private float settleDuration = 0.14f;

    [Header("Timing")]
    [SerializeField, Min(0f)] private float holdDuration = 0.6f;
    [SerializeField, Min(0.01f)] private float hideDuration = 0.16f;
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.32f;

    private Sequence sequence;
    private Vector2 iconPosition;
    private Vector3 iconScale;

    private void Awake()
    {
        ResolveReferences();
        CacheIconTransform();
        HideImmediate();
    }

    private void OnDestroy()
    {
        sequence?.Kill();
        CancelShowRequest();
    }

    public void Play(LevelDifficulty difficulty)
    {
        var isHard = difficulty == LevelDifficulty.Hard;
        var isSuperHard = difficulty == LevelDifficulty.SuperHard;
        if (!isHard && !isSuperHard)
        {
            HideImmediate();
            CancelShowRequest();
            return;
        }

        ResolveReferences();
        if (icon == null)
        {
            Debug.LogWarning("CanvasLevelHard: Icon reference is missing.", this);
            HideImmediate();
            CancelShowRequest();
            return;
        }

        sequence?.Kill();
        ApplyDifficultyIcon(isSuperHard);
        GameBase.SoundManager.Instance?.PlayHardLevelSound();

        transform.localScale = Vector3.one;
        if (targetCanvas != null) targetCanvas.enabled = true;

        icon.anchoredPosition = iconPosition;
        icon.localRotation = Quaternion.Euler(0f, 0f, -impactRotation);
        icon.localScale = iconScale * startScale;
        SetGraphicAlpha(dim, 0f);

        sequence = DOTween.Sequence()
            .SetTarget(this)
            .SetUpdate(true);

        sequence.Append(icon.DOScale(iconScale * impactScale, impactInDuration).SetEase(Ease.InCubic));
        sequence.Join(icon.DOLocalRotate(
            Vector3.zero,
            impactInDuration).SetEase(Ease.OutQuad));
        if (dim != null)
            sequence.Join(dim.DOFade(dimAlpha, impactInDuration).SetEase(Ease.OutQuad));

        sequence.Append(icon.DOScale(iconScale * 0.92f, impactDuration).SetEase(Ease.OutQuad));

        sequence.Append(icon.DOScale(iconScale, settleDuration).SetEase(Ease.OutBack));
        sequence.AppendInterval(holdDuration);
        sequence.Append(icon.DOScale(iconScale * 1.08f, hideDuration).SetEase(Ease.InQuad));
        if (dim != null)
            sequence.Join(dim.DOFade(0f, hideDuration));
        sequence.OnComplete(CompletePlayback);
    }

    private void CompletePlayback()
    {
        HideImmediate();
        CancelShowRequest();
    }

    public void HideImmediate()
    {
        sequence?.Kill();
        sequence = null;

        if (icon != null)
        {
            icon.anchoredPosition = iconPosition;
            icon.localRotation = Quaternion.identity;
            icon.localScale = iconScale;
        }

        SetGraphicAlpha(dim, 0f);
        transform.localScale = Vector3.one;
        if (targetCanvas != null) targetCanvas.enabled = false;
    }

    private void ResolveReferences()
    {
        if (targetCanvas == null) targetCanvas = GetComponent<Canvas>();
        if (targetCanvas != null)
            targetCanvas.sortingLayerID = SortingLayer.NameToID(GameTags.SLUIPopup);
    }

    private void CacheIconTransform()
    {
        if (icon == null) return;
        iconPosition = icon.anchoredPosition;
        iconScale = icon.localScale;
    }

    private Transform FindChild(string childName)
    {
        var children = GetComponentsInChildren<Transform>(true);
        foreach (var child in children)
            if (child.name == childName) return child;
        return null;
    }

    private void ApplyDifficultyIcon(bool isSuperHard)
    {
        if (icon == null || !icon.TryGetComponent<Image>(out var image)) return;

        var sprite = isSuperHard ? superHardIcon : hardIcon;
        if (sprite != null) image.sprite = sprite;
    }

    private static void SetGraphicAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null) return;
        var color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

#if UNITY_EDITOR
    [ContextMenu("DEBUG: Play Hard")]
    private void DebugPlayHard()
    {
        if (Application.isPlaying) Play(LevelDifficulty.Hard);
    }

    [ContextMenu("DEBUG: Play Super Hard")]
    private void DebugPlaySuperHard()
    {
        if (Application.isPlaying) Play(LevelDifficulty.SuperHard);
    }
#endif
}
