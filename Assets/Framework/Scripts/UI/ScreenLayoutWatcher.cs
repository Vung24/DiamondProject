using System;
using UnityEngine;

// Polls screen dimensions and safe area once per frame for the whole application.
// UI layout components subscribe instead of each running its own Update.
[DefaultExecutionOrder(-10000)]
public sealed class ScreenLayoutWatcher : MonoBehaviour
{
    private static ScreenLayoutWatcher instance;
    private static Action changed;

    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    public static void AddListener(Action listener)
    {
        if (listener == null) return;
        changed -= listener;
        changed += listener;
        EnsureInstance();
    }

    public static void RemoveListener(Action listener)
    {
        if (listener != null) changed -= listener;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        changed = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        EnsureInstance();
    }

    private static void EnsureInstance()
    {
        if (instance != null || !Application.isPlaying) return;

        var go = new GameObject(nameof(ScreenLayoutWatcher));
        instance = go.AddComponent<ScreenLayoutWatcher>();
        DontDestroyOnLoad(go);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        CaptureState();
    }

    private void Update()
    {
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        var safeArea = Screen.safeArea;
        if (screenSize == lastScreenSize && safeArea == lastSafeArea) return;

        lastScreenSize = screenSize;
        lastSafeArea = safeArea;
        changed?.Invoke();
    }

    private void CaptureState()
    {
        lastScreenSize = new Vector2Int(Screen.width, Screen.height);
        lastSafeArea = Screen.safeArea;
    }
}
