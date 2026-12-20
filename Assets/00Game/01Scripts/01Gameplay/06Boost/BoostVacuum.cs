using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

public class BoostVacuum : BoostBase
{
    [SerializeField] private Board board;
    [SerializeField] private GameObject vacuumObject;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private float messageDuration = 1.5f;
    [SerializeField] private float slideDistance = 80f;

    [Header("Vacuum sweep")]
    [SerializeField] private VacuumSweepEffect sweepEffect;

    private CanvasGroup vacuumCanvasGroup;
    private Vector3 vacuumStartPosition;
    private Tween tween;
    private bool sweepLockHeld;

    public override BoostType Type => BoostType.Vacuum;

    protected override void Awake()
    {
        base.Awake();

        if (sweepEffect == null)
            sweepEffect = GetComponent<VacuumSweepEffect>();
        if (sweepEffect == null)
            sweepEffect = gameObject.AddComponent<VacuumSweepEffect>();

        if (vacuumObject == null) return;

        vacuumCanvasGroup = vacuumObject.GetComponent<CanvasGroup>();
        if (vacuumCanvasGroup == null)
            vacuumCanvasGroup = vacuumObject.AddComponent<CanvasGroup>();

        vacuumStartPosition = vacuumObject.transform.localPosition;
        vacuumObject.SetActive(false);
    }

    protected override bool Apply()
    {
        if (board == null) return false;
        if (board.TrayItemCount == 0)
        {
            ShowMessage();
            return false;
        }

        var occupiedCells = new List<TrayCell>();
        foreach (var cell in board.TrayCells)
            if (cell != null && cell.OccupyingItem != null)
                occupiedCells.Add(cell);

        occupiedCells.Sort(CompareTrayCellSlotIndex);
        if (sweepEffect == null
            || !sweepEffect.Play(TutorialIconRect, occupiedCells, CompleteSweep))
            return board.ActivateVacuum() > 0;

        InteractionLock.AcquireInput();
        sweepLockHeld = true;
        return true;
    }

    private void CompleteSweep()
    {
        tween = null;

        try
        {
            board?.ActivateVacuum();
        }
        finally
        {
            ReleaseSweepLock();
        }
    }

    private static int CompareTrayCellSlotIndex(TrayCell left, TrayCell right)
    {
        return left.SlotIndex.CompareTo(right.SlotIndex);
    }

    private void ReleaseSweepLock()
    {
        if (!sweepLockHeld) return;
        sweepLockHeld = false;
        InteractionLock.ReleaseInput();
    }

    private void ShowMessage()
    {
        if (vacuumObject == null) return;

        tween?.Kill();
        vacuumObject.SetActive(true);
        vacuumObject.transform.localPosition = vacuumStartPosition;
        vacuumCanvasGroup.alpha = 1f;

        var duration = Mathf.Max(0.05f, messageDuration);
        var sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Join(vacuumObject.transform
            .DOLocalMoveY(vacuumStartPosition.y + slideDistance, duration)
            .SetEase(Ease.OutCubic));
        sequence.Join(vacuumCanvasGroup
            .DOFade(0f, duration)
            .SetEase(Ease.InQuad));
        tween = sequence.OnComplete(HideMessage);
    }

    private void HideMessage()
    {
        tween = null;
        if (vacuumObject == null) return;

        vacuumObject.transform.localPosition = vacuumStartPosition;
        vacuumCanvasGroup.alpha = 1f;
        vacuumObject.SetActive(false);
    }

    protected override void OnDestroy()
    {
        tween?.Kill();
        sweepEffect?.Stop();
        ReleaseSweepLock();
        base.OnDestroy();
    }
}
