using System;
using Inwave.Production.Ads;
using UnityEngine;
// using GamePopup;

public static class AdsUtils
{

    public static bool IsNoInternet => DebugNetwork.ForceNoInternet || Application.internetReachability == NetworkReachability.NotReachable;
    public static void ShowReward(Action<bool, string, object> callback, string parameterName, string location)
    {
        // Immediately invoke success callback to simulate ad-watch success
        callback?.Invoke(true, location, null);
    }
    public static void ShowReward(Action<bool, string, AdNetwork.AdInfo> onCompleted = null, string location = "", string reward = "")
    {
        GlobalValues.LocationAds = location;
        GlobalValues.RewardAds = reward;
        if (GamePrefs.IsAdsFree)
        {
            onCompleted?.Invoke(true, location, new AdNetwork.AdInfo());
            return;
        }

        if (AdsManager.Instance == null || !AdsManager.Instance.IsRewardedAvailable())
        {
            onCompleted?.Invoke(false, location, new AdNetwork.AdInfo());
            AnalyticsAds.VideoAdsShowNotReady(location, reward);
            return;
        }

        AnalyticsAds.VideoAdsShowReady(location, reward);
        AdsManager.Instance.ShowRewardAds(
            (success, callbackLocation, adInfo) =>
            {
                if (success) GamePrefs.TotalWatchedRewardAd++;
                onCompleted?.Invoke(success, callbackLocation, adInfo);
            },
            location,
            reward);
    }

    public static void ShowInterstitial(string location)
    {
        TryShowInterstitial(location);
    }

    public static bool TryShowInterstitial(string location)
    {
        if (GamePrefs.IsNoAds || AdsManager.Instance == null) return false;
        if (!RemoteConfig.Instance.AdsConfig.Interstitial.Enable) return false;
        if (GamePrefs.Level < RemoteConfig.Instance.AdsConfig.Interstitial.Level) return false;
        if (AnalyticManager.Instance.Data.DayLogin < RemoteConfig.Instance.AdsConfig.Interstitial.Day - 1) return false;
        if (Time.time < AdsManager.Instance.LastTimeShowAds + RemoteConfig.Instance.AdsConfig.Interstitial.GetCooldownTime(GamePrefs.Level)) return false;

        AnalyticsAds.FullAdsClick(location);
        return AdsManager.Instance.RequestShowInterstitial(location);
    }

    public static void ShowBanner()
    {
        if (!CanShowBanner()) return;
        AdsManager.Instance.ShowBanner();
    }
    public static void HideBanner()
    {
        if (AdsManager.Instance == null) return;
        AdsManager.Instance.HideBanner();
    }
    public static void ShowBanner(bool isInGame)
    {
        if (!CanShowBanner()) return;
        if (isInGame)
        {
            if (AdsManager.Instance.IsBannerCollapsibleAvailable)
            {
                //EventFirebase.BannerCollapShowReady();

                AdsManager.Instance.HideBanner();
                AdsManager.Instance.ShowBannerCollapsible(position);
            }
            else
            {
                //EventFirebase.BannerCollapShowNotReady();

                AdsManager.Instance.ShowBanner();
                AdsManager.Instance.LoadBannerCollapsible(position);
            }
        }
        else
        {
            AdsManager.Instance.HideBannerCollapsible();
            AdsManager.Instance.ShowBanner();
        }
    }

    private static bool CanShowBanner()
    {
        if (GamePrefs.IsNoAds || AdsManager.Instance == null) return false;

        BannerConfig config = RemoteConfig.Instance.AdsConfig.Banner;
        if (config == null || !config.Enable) return false;
        if (GamePrefs.Level < config.Level) return false;
        if (AnalyticManager.Instance != null &&
            AnalyticManager.Instance.Data.DayLogin < config.Day - 1) return false;

        return true;
    }

    public static void HideBanner(bool isCollapsible)
    {
        if (AdsManager.Instance == null) return;
        AdsManager.Instance.HideBannerCollapsible();
    }

    public static void LoadBannerCollapsible()
    {
        if (GamePrefs.IsNoAds || AdsManager.Instance == null) return;
        AdsManager.Instance.LoadBannerCollapsible(position);
    }

    public static void ShowAOA()
    {
        if (GamePrefs.IsNoAds || AdsManager.Instance == null) return;
        AdsManager.Instance.Show();
    }

    private static BannerCollapsibleNetwork.BannerCollapsiblePosition position =
        BannerCollapsibleNetwork.BannerCollapsiblePosition.BOTTOM;
    public static void ShowMRecAd(string location)
    {
        if (GamePrefs.IsNoAds || AdsManager.Instance == null) return;
        if (GamePrefs.Level < RemoteConfig.Instance.AdsConfig.Mrec.Level) return;
        if (AnalyticManager.Instance.Data.DayLogin < RemoteConfig.Instance.AdsConfig.Mrec.Day - 1) return;
        if (!RemoteConfig.Instance.AdsConfig.Mrec.Enable) return;

        Debug.Log("[AdsUtils] ShowMRecAd at location: " + location);
        GlobalValues.LocationAds = location;
        AdsManager.Instance.ShowMRecAd();
        // AdsEvents.MRec.OnAdShowed();
        AnalyticsAds.MRecAdsShow(location);
    }
    public static void HideMRecAd()
    {
        if (AdsManager.Instance == null) return;
        Debug.Log("[AdsUtils] HideMRecAd");
        AdsManager.Instance.HideMRecAd();
        //AnalyticsAds.MRecAdsShow(location);
    }
}
