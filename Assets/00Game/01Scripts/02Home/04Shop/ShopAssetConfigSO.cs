using UnityEngine;

namespace DongA.Shop
{
    [CreateAssetMenu(fileName = "ShopAssetConfigSO", menuName = "Shop/AssetConfig")]
    public class ShopAssetConfigSO : ScriptableObject
    {
        [Header("General Currencies / Systems")]
        public Sprite coinSprite;
        public Sprite removeAdsSprite;
        public Sprite storageSlotSprite;
        public Sprite bestValueSprite;
        
        [Header("Boosters")]
        public Sprite vacuumSprite;
        public Sprite freezeSprite;
        public Sprite swapSprite;
        public Sprite wandSprite;
        public Sprite addTraySprite;

        public Sprite GetRewardSprite(ShopRewardType type, BoostType boosterType)
        {
            switch (type)
            {
                case ShopRewardType.Coins: 
                    return coinSprite;
                case ShopRewardType.RemoveAds: 
                    return removeAdsSprite;
                case ShopRewardType.StorageSlot: 
                    return storageSlotSprite;
                case ShopRewardType.Booster:
                    switch (boosterType)
                    {
                        case BoostType.Vacuum: return vacuumSprite;
                        case BoostType.Freeze: return freezeSprite;
                        case BoostType.Swap: return swapSprite;
                        case BoostType.Wand: return wandSprite;
                        case BoostType.AddTray: return addTraySprite;
                    }
                    break;
            }
            return null;
        }
    }
}
