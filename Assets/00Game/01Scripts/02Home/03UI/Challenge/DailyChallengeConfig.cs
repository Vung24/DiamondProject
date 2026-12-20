using System;

[Serializable]
public class DailyChallengeConfig
{
    public DailyChallengeRewardConfig Reward7D = new DailyChallengeRewardConfig
    {
        Coin = 100
    };

    public DailyChallengeRewardConfig Reward14D = new DailyChallengeRewardConfig
    {
        Coin = 150,
        Freeze = 1
    };

    public DailyChallengeRewardConfig Reward21D = new DailyChallengeRewardConfig
    {
        Coin = 200,
        InfiniteLifeSeconds = 900,
        Swap = 1
    };

    public DailyChallengeRewardConfig Reward28D = new DailyChallengeRewardConfig
    {
        Coin = 300,
        InfiniteLifeSeconds = 1800,
        Wand = 1,
        Vacuum = 1,
        Swap = 1,
        Freeze = 1
    };

    public DailyChallengeRewardConfig GetReward(int milestone)
    {
        switch (milestone)
        {
            case 7: return Reward7D;
            case 14: return Reward14D;
            case 21: return Reward21D;
            case 28: return Reward28D;
            default: return null;
        }
    }
}

[Serializable]
public class DailyChallengeRewardConfig
{
    public int Coin;
    public int InfiniteLifeSeconds;
    public int Wand;
    public int Vacuum;
    public int Swap;
    public int Freeze;
}
