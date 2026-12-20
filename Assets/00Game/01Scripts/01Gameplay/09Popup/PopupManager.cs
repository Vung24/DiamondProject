using UnityEngine;
using DongA.UI;


public class PopupManager : MonoBehaviour
{
    private const string WinPopupKey = "Canvas_WinPopup";
    private const string RevivePopupKey = "Canvas_OutOfTime";
    private const string LosePopupKey = "Canvas_LosePopup";
    private const string RefillLivesPopupKey = "Canvas_RefillLivesPopup";
    private const string PausePopupKey = "Canvas_PausePopup";

    private PopupAddressableManager addressableManager;

    private void Awake()
    {
        addressableManager = PopupAddressableManager.Instance;
        if (addressableManager == null) addressableManager = GetComponent<PopupAddressableManager>();
        if (addressableManager == null)
            Debug.LogError("PopupManager: prebuilt PopupAddressableManager is missing.", this);
    }

    private void OnEnable()
    {
        GameEvents.OnWin += ShowWin;
        GameEvents.OnLose += ShowRevive;
        GameEvents.OnFailed += ShowFailed;
        GameEvents.OnOutOfLives += ShowRefillLives;
        GameEvents.OnPause += ShowPause;
    }

    private void Start()
    {
        addressableManager?.PreloadPopup(WinPopupKey);
    }

    private void OnDisable()
    {
        GameEvents.OnWin -= ShowWin;
        GameEvents.OnLose -= ShowRevive;
        GameEvents.OnFailed -= ShowFailed;
        GameEvents.OnOutOfLives -= ShowRefillLives;
        GameEvents.OnPause -= ShowPause;
    }

    private void ShowWin() => addressableManager.ShowPopup<WinPopup>(WinPopupKey, ShowPopup);
    private void ShowRevive() => addressableManager.ShowPopup<RevivePopup>(RevivePopupKey, ShowPopup);
    private void ShowFailed() => addressableManager.ShowPopup<LosePopup>(LosePopupKey, ShowPopup);
    private void ShowRefillLives() => addressableManager.ShowPopup<RefillLivesPopup>(RefillLivesPopupKey, ShowPopup);

    private void ShowPause()
    {
        addressableManager.ShowPopup<PausePopup>(PausePopupKey, ShowPausePopup);
    }

    private static void ShowPopup(PopupBase popup)
    {
        popup.Show();
    }

    private static void ShowPausePopup(PausePopup popup)
    {
        var pauseController = popup.GetComponent<GamePauseController>();
        if (pauseController != null)
        {
            pauseController.SetPausePopup(popup);
            pauseController.Pause();
        }
        else popup.Show();
    }
}
