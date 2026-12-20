using UnityEngine;

public partial class Item
{
    [SerializeField] private GameObject lockVfxPrefab;
    [SerializeField] private float lockVfxScale = 0.25f;
    [SerializeField] private GameObject completeVfxPrefab;
    [SerializeField] private float completeVfxScale = 0.3f;

    public void PlayCompleteVfx()
    {
        flyAnim?.PlayLandPunch();
        flyAnim?.PlayCompletionBounce();
        if (completeVfxPrefab == null) return;

        ItemVfxPool.Play(completeVfxPrefab, transform, completeVfxScale);
    }

    private void PlayLockFeedback(BoardCell cell)
    {
        flyAnim?.PlayLandPunch();
        GameBase.SoundManager.Instance?.PlayDiamondFilledSound();
        PlayLockVfx(cell);
    }

    private void PlayLockVfx(BoardCell cell)
    {
        if (lockVfxPrefab == null || cell == null) return;

        ItemVfxPool.Play(lockVfxPrefab, transform, lockVfxScale, primaryRenderer);
    }



}
