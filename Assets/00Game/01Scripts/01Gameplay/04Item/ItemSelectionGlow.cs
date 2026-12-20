using DG.Tweening;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ItemSelectionGlow : MonoBehaviour
{
    [SerializeField] private SpriteRenderer sourceRenderer;
    [SerializeField] private SpriteRenderer glowRenderer;
    [SerializeField, Range(0f, 1f)] private float minAlpha = 0.12f;
    [SerializeField, Range(0f, 1f)] private float maxAlpha = 0.65f;
    [SerializeField, Min(0.01f)] private float fadeInDuration = 0.35f;
    [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.55f;

    private Tween glowTween;
    private bool selected;
    private bool hinted;

    private void Awake()
    {
        HideGlow();
    }

    public void SetSelected(bool selected)
    {
        this.selected = selected;
        RefreshVisibility();
    }

    public void SetHinted(bool hinted)
    {
        this.hinted = hinted;
        RefreshVisibility();
    }

    public void RefreshVisibility()
    {
        KillTween();
        if (glowRenderer == null || sourceRenderer == null) return;

        if (!selected && !hinted)
        {
            HideGlow();
            return;
        }

        if (!sourceRenderer.enabled)
        {
            HideGlow();
            return;
        }

        SyncRenderer();
        glowRenderer.enabled = true;
        SetGlowObjectActive(true);
        enabled = true;

        SetAlpha(minAlpha);
        glowTween = DOTween.Sequence()
            .Append(glowRenderer.DOFade(maxAlpha, fadeInDuration).SetEase(Ease.OutSine))
            .Append(glowRenderer.DOFade(minAlpha, fadeOutDuration).SetEase(Ease.InOutSine))
            .SetLoops(-1, LoopType.Restart)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);
    }

    private void LateUpdate()
    {
        if (glowRenderer != null && glowRenderer.enabled)
            SyncRenderer();
    }

    private void SyncRenderer()
    {
        var alpha = glowRenderer.color.a;
        var sourceColor = sourceRenderer.color;

        glowRenderer.sprite = sourceRenderer.sprite;
        glowRenderer.flipX = sourceRenderer.flipX;
        glowRenderer.flipY = sourceRenderer.flipY;
        glowRenderer.drawMode = sourceRenderer.drawMode;
        glowRenderer.size = sourceRenderer.size;
        glowRenderer.maskInteraction = sourceRenderer.maskInteraction;
        glowRenderer.sortingLayerID = sourceRenderer.sortingLayerID;
        glowRenderer.sortingOrder = sourceRenderer.sortingOrder + 1;
        glowRenderer.color = new Color(sourceColor.r, sourceColor.g, sourceColor.b, alpha);
    }

    private void SetAlpha(float alpha)
    {
        if (glowRenderer == null) return;
        var color = glowRenderer.color;
        color.a = alpha;
        glowRenderer.color = color;
    }

    private void OnDisable()
    {
        KillTween();
        HideGlow();
    }

    private void OnDestroy() => KillTween();

    private void KillTween()
    {
        glowTween?.Kill();
        glowTween = null;
    }

    private void HideGlow()
    {
        SetAlpha(0f);
        if (glowRenderer == null) return;

        glowRenderer.enabled = false;
        SetGlowObjectActive(false);
        enabled = false;
    }

    private void SetGlowObjectActive(bool active)
    {
        if (glowRenderer == null) return;

        var glowObject = glowRenderer.gameObject;
        if (glowObject != gameObject && glowObject.activeSelf != active)
            glowObject.SetActive(active);
    }
}
