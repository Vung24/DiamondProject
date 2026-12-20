using System.Collections.Generic;
using UnityEngine;

namespace DongA.Shop
{
    public enum ShopProductSection
    {
        Featured,
        Bundle,
        Coins
    }

    public enum ShopRewardType
    {
        Coins,
        RemoveAds,
        StorageSlot,
        Booster
    }

    [System.Serializable]
    public class ShopReward
    {
        public ShopRewardType type;
        public BoostType boosterType;
        public int quantity;
    }

    [CreateAssetMenu(fileName = "ShopProductSO", menuName = "Shop/Product")]
    public class ShopProductSO : ScriptableObject
    {
        [Header("Identity")]
        public string productId;

        [Header("Pricing")]
        public string priceText;

        [Header("Presentation")]
        public ShopProductSection section;
        public int displayOrder;
        public Sprite artwork;
        public bool showBestValue;

        [Header("Rewards")]
        public List<ShopReward> rewards = new List<ShopReward>();
    }
}
