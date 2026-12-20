using UnityEngine;

public static class NetworkUtils
{
    public static bool IsNoInternet => DebugNetwork.ForceNoInternet || Application.internetReachability == NetworkReachability.NotReachable;
}
