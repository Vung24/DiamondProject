using System.Collections.Generic;
using UnityEngine;

public class BoostWand : BoostBase
{
    private const int RegionSize = 6;

    [SerializeField] private Board board;
    [SerializeField] private WandTargeting targeting;
    [Tooltip("Số ô coi là 'gần vùng' khi tìm viên bù (ưu tiên trước tray).")]
    [SerializeField] private int nearbyRingCells = 2;

    public override BoostType Type => BoostType.Wand;

    protected override bool Apply()
    {
        if (board == null || targeting == null || targeting.IsActive) return false;
        board.CancelSelection();
        targeting.Begin(RegionSize, RegionSize, OnRegionConfirmed);
        return false;
    }

    private void OnRegionConfirmed(List<BoardCell> region)
    {
        if (region == null || region.Count == 0) return;
        if (board.ActivateWand(region, nearbyRingCells) <= 0) return;

        CompleteSuccessfulUse("boost_wand");
    }
}
