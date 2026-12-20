using UnityEngine;



public class HeartSessionBinder : MonoBehaviour
{
    private void OnEnable() => GameEvents.OnFailed += HeartSystem.FailLevel;
    private void OnDisable() => GameEvents.OnFailed -= HeartSystem.FailLevel;


    public void QuitLevel() => HeartSystem.FailLevel();
}
