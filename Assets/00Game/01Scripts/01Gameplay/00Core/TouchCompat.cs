using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.EnhancedTouch;
using InputSystemTouchPhase = UnityEngine.InputSystem.TouchPhase;
#endif

public readonly struct TouchCompatSample
{
    public TouchCompatSample(int fingerId, Vector2 position, Vector2 deltaPosition, TouchPhase phase)
    {
        FingerId = fingerId;
        Position = position;
        DeltaPosition = deltaPosition;
        Phase = phase;
    }

    public int FingerId { get; }
    public Vector2 Position { get; }
    public Vector2 DeltaPosition { get; }
    public TouchPhase Phase { get; }
}

public static class TouchCompat
{
#if ENABLE_INPUT_SYSTEM
    private static bool enhancedTouchEnabled;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
#if ENABLE_INPUT_SYSTEM
        enhancedTouchEnabled = false;
#endif
    }

    public static int TouchCount
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            EnsureEnhancedTouch();
            var activeTouches = UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches;
            if (activeTouches.Count > 0) return activeTouches.Count;
#endif
            return Input.touchCount;
        }
    }

    public static bool TryGetTouch(int index, out TouchCompatSample sample)
    {
#if ENABLE_INPUT_SYSTEM
        EnsureEnhancedTouch();
        var activeTouches = UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches;
        if (index >= 0 && index < activeTouches.Count)
        {
            var touch = activeTouches[index];
            sample = new TouchCompatSample(
                touch.finger.index,
                touch.screenPosition,
                touch.delta,
                ConvertPhase(touch.phase));
            return true;
        }
#endif

        if (index >= 0 && index < Input.touchCount)
        {
            var touch = Input.GetTouch(index);
            sample = new TouchCompatSample(
                touch.fingerId,
                touch.position,
                touch.deltaPosition,
                touch.phase);
            return true;
        }

        sample = default;
        return false;
    }

#if ENABLE_INPUT_SYSTEM
    private static void EnsureEnhancedTouch()
    {
        if (enhancedTouchEnabled) return;
        EnhancedTouchSupport.Enable();
        enhancedTouchEnabled = true;
    }

    private static TouchPhase ConvertPhase(InputSystemTouchPhase phase)
    {
        switch (phase)
        {
            case InputSystemTouchPhase.Began:
                return TouchPhase.Began;
            case InputSystemTouchPhase.Moved:
                return TouchPhase.Moved;
            case InputSystemTouchPhase.Stationary:
                return TouchPhase.Stationary;
            case InputSystemTouchPhase.Ended:
                return TouchPhase.Ended;
            case InputSystemTouchPhase.Canceled:
                return TouchPhase.Canceled;
            default:
                return TouchPhase.Canceled;
        }
    }
#endif
}
