using UnityEngine;
using DongA.UI;



public class RefillLivesBinder : MonoBehaviour
{
    private const string RefillLivesPopupKey = "Canvas_RefillLivesPopup";

    private void OnEnable() => GameEvents.OnOutOfLives += ShowRefill;
    private void OnDisable() => GameEvents.OnOutOfLives -= ShowRefill;

    private void ShowRefill()
    {
        if (PopupAddressableManager.Instance == null)
        {
            Debug.LogError("[RefillLivesBinder] PopupAddressableManager is not present in scene.", this);
            return;
        }

        PopupAddressableManager.Instance.ShowPopup<RefillLivesPopup>(RefillLivesPopupKey, ShowPopup);
    }

    private static void ShowPopup(RefillLivesPopup popup)
    {
        popup.Show();
    }
}
