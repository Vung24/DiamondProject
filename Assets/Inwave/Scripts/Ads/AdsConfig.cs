using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class AdsConfig
{
    public BannerConfig Banner;
    public InterstitialConfig Interstitial;
    public RewardConfig Reward;
    public MRECConfig Mrec;
    public AOAConfig AOA;
}

[Serializable]
public class BannerConfig
{
    public bool Enable;
    public int Day;
    public int Level;
    public int TimeUnlock;
}

[Serializable]
public class InterstitialConfig
{
    // Legacy/global switch. Keep this for existing callers while the new
    // switches below allow the product team to control each placement group.
    public bool Enable;
    public bool EnableInterAll;
    public bool EnableInterStep;
    public int Level;
    public int Day;
    public int TimeUnlock;

    public int CdAny;
    public int CdInter;

    public int InterCountdownAnnounce;
    public bool EnableInterReward;
    public List<InterstitialRewardConfig> RewardList = new List<InterstitialRewardConfig>();

    // Legacy fields used by the current level-based cooldown implementation.
    public int FirstCooldownTime;
    public int LastCooldownTime;
    public int LevelChangeCooldownTime;

    public float GetCooldownTime(int currentLevel)
    {
        if (currentLevel >= LevelChangeCooldownTime)
            return LastCooldownTime;

        if (currentLevel <= Level)
            return FirstCooldownTime;

        float t = (float)(currentLevel - Level) / (LevelChangeCooldownTime - Level);
        return Mathf.Lerp(FirstCooldownTime, LastCooldownTime, t);
    }
}

[Serializable]
public class InterstitialRewardConfig
{
    public RewardType Type; //type sửa sau có thể là hp hoặc coin hoặc boost
    public int Quantity;
    public int Weight;
}

[Serializable]
public class RewardConfig
{
    public bool Enable;
    public int Day;
    public int Level;
}
[Serializable]
public class MRECConfig
{
    public bool Enable;
    public int Day;
    public int Level;
    public int TimeUnlock;
}
[Serializable]
public class AOAConfig
{
    public bool Enable;
    public int Day;
    public int Level;
    public int TimeUnlock;
    public int TimeOpen;
}
