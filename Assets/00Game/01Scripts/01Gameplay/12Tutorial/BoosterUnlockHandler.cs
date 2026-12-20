using UnityEngine;





public class BoosterUnlockHandler : MonoBehaviour
{
    [SerializeField] private BoostManager boostManager;
    [SerializeField] private LevelBoardBuilder builder;
    [SerializeField] private Board board;
    [SerializeField] private int vacuumDemoGems = 2;

    private void OnEnable()
    {
        GameEvents.OnBoosterDemoPrepare += HandlePrepare;
        GameEvents.OnBoosterUnlocked += HandleUnlocked;
    }

    private void OnDisable()
    {
        GameEvents.OnBoosterDemoPrepare -= HandlePrepare;
        GameEvents.OnBoosterUnlocked -= HandleUnlocked;
    }


    private void HandlePrepare(BoostType type)
    {
        switch (type)
        {
            case BoostType.Vacuum:
                if (board != null) board.DemoMoveGemsToTray(vacuumDemoGems);
                break;


            default:
                break;
        }
    }

    private void HandleUnlocked(BoostType type)
    {
        if (boostManager != null) boostManager.RefreshBoosterStates();

        switch (type)
        {
            default:
                break;
        }
    }
}
