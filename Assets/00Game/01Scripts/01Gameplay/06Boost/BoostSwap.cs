using System.Collections;
using TMPro;
using UnityEngine;

public class BoostSwap : BoostBase
{
    [SerializeField] private Board board;
    [SerializeField] private int count = 12;
    [SerializeField] private TextMeshProUGUI completedText;
    [SerializeField] private GameObject swapEffect;
    [SerializeField] private float effectDuration = 0.8f;

    private static readonly int MagnetBoostState = Animator.StringToHash("DM_Booster_Magnet");
    private Animator swapAnimator;
    private Coroutine swapRoutine;
    private bool effectLockHeld;

    public override BoostType Type => BoostType.Swap;

    protected override void Awake()
    {
        base.Awake();
        if (swapEffect != null)
        {
            swapAnimator = swapEffect.GetComponentInChildren<Animator>(true);
            swapEffect.SetActive(false);
        }
    }

    protected override void OnDisable()
    {
        CancelSwapSequence();
        base.OnDisable();
    }

    protected override bool Apply()
    {
        if (board == null || swapRoutine != null) return false;

        InteractionLock.AcquireInput();
        effectLockHeld = true;
        swapRoutine = StartCoroutine(PlayEffectThenSwap());
        return false;
    }

    private IEnumerator PlayEffectThenSwap()
    {
        try
        {
            if (swapEffect != null)
                swapEffect.SetActive(true);

            if (swapAnimator != null && swapAnimator.HasState(0, MagnetBoostState))
            {
                swapAnimator.Rebind();
                swapAnimator.Play(MagnetBoostState, 0, 0f);
                swapAnimator.Update(0f);


                while (swapAnimator != null && swapAnimator.gameObject.activeInHierarchy)
                {
                    var state = swapAnimator.GetCurrentAnimatorStateInfo(0);
                    if (state.shortNameHash == MagnetBoostState && state.normalizedTime >= 1f)
                        break;
                    yield return null;
                }
            }
            else if (effectDuration > 0f)
            {
                yield return new WaitForSeconds(effectDuration);
            }
            else
            {
                yield return null;
            }

            if (swapEffect != null)
                swapEffect.SetActive(false);

            var done = board != null ? board.ActivateSwap(count) : 0;
            if (done <= 0) yield break;

            if (completedText != null) completedText.text = done.ToString();
            CompleteSuccessfulUse("boost_button");
        }
        finally
        {
            swapRoutine = null;
            if (swapEffect != null)
                swapEffect.SetActive(false);
            ReleaseEffectLock();
        }
    }

    private void CancelSwapSequence()
    {
        if (swapRoutine != null)
        {
            StopCoroutine(swapRoutine);
            swapRoutine = null;
        }
        if (swapEffect != null)
            swapEffect.SetActive(false);
        ReleaseEffectLock();
    }

    private void ReleaseEffectLock()
    {
        if (!effectLockHeld) return;
        effectLockHeld = false;
        InteractionLock.ReleaseInput();
    }
}
