using System.Collections.Generic;
using UnityEngine;

public class AnalyticsNavigation : AnalyticsBase
{
    private static readonly Dictionary<string, float> _times = new Dictionary<string, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        _times.Clear();
    }

    public static void Button(string ui_name, string button_name)
    {
        string eventName = $"bc_{button_name}";
        if (!CanLog(eventName, 3f)) return;

        var param = new Dictionary<string, object>(){
            { ParameterName.ui_name, ui_name},
            { ParameterName.button_name, button_name}
        };
        AnalyticHelper.LogEvent(eventName, param);
    }

    public static void Popup(string ui_name, string screen_name)
    {
        string eventName = $"pa_{ui_name}";
        if (!CanLog(eventName, 1f)) return;

        var param = new Dictionary<string, object>(){
            { ParameterName.ui_name, ui_name},
            { ParameterName.screen_name, screen_name}
        };
        AnalyticHelper.LogEvent(eventName, param);
    }

    private static bool CanLog(string key, float timeout)
    {
        float now = Time.unscaledTime;
        if (_times.TryGetValue(key, out float lastTime) && now - lastTime < timeout)
            return false;

        _times[key] = now;
        return true;
    }
}

public static class AnalyticsDailyChallenge
{
    public static void Feature(string uiName, string buttonName)
    {
        Log(EventName.bc_challenge_feature, uiName, buttonName);
    }

    public static void CalendarClick(string uiName, string buttonName)
    {
        Log(EventName.bc_challenge_click, uiName, buttonName);
    }

    public static void PlayDaily(string uiName, string buttonName)
    {
        Log(EventName.bc_challenge_daily, uiName, buttonName);
    }

    public static void PlayPast(string uiName, string buttonName)
    {
        Log(EventName.bc_challenge_past, uiName, buttonName);
    }

    private static void Log(string eventName, string uiName, string buttonName)
    {
        var parameters = new Dictionary<string, object>
        {
            { ParameterName.ui_name, uiName },
            { ParameterName.button_name, buttonName }
        };

        AnalyticHelper.LogEvent(eventName, parameters);
    }
}
