using UnityEngine;
using System;

namespace DongA.Shop
{
    public static class ShopManager
    {
        private const string GrantedProductKeyPrefix = "ShopProductGranted_";

        public static event Action<string> OnPurchaseSuccess;

        public static bool BuyProduct(ShopProductSO product)
        {
            if (!ValidateProduct(product)) return false;

            // Simulating purchase success (would call real IAP flow in production)
            return GrantProduct(product);
        }

        /// <summary>
        /// Call this only after the store confirms a successful purchase.
        /// Non-consumable products are protected from duplicate callbacks.
        /// </summary>
        public static bool GrantProduct(ShopProductSO product)
        {
            if (!ValidateProduct(product)) return false;

            bool isNonConsumable = IsNonConsumable(product);
            if (isNonConsumable && IsProductGranted(product))
            {
                Debug.Log($"[ShopManager] Product already granted: {product.productId}");
                return false;
            }

            foreach (var reward in product.rewards)
            {
                if (reward == null || reward.quantity <= 0) continue;

                switch (reward.type)
                {
                    case ShopRewardType.Coins:
                        CoinSystem.Add(reward.quantity, "shop", "in_app");
                        break;

                    case ShopRewardType.Booster:
                        BoostInventory.Grant(
                            reward.boosterType,
                            reward.quantity,
                            "shop",
                            "in_app");
                        break;

                    case ShopRewardType.RemoveAds:
                        GamePrefs.IsNoAds = true;
                        AnalyticsResouces.InCome(
                            "shop",
                            "in_app",
                            ResourceType.effect,
                            "remove_ads",
                            1);
                        break;

                    case ShopRewardType.StorageSlot:
                        GamePrefs.HasStorageSlot = true;
                        AnalyticsResouces.InCome(
                            "shop",
                            "in_app",
                            ResourceType.effect,
                            "storage_slot",
                            1);
                        break;
                }
            }

            if (isNonConsumable)
                PlayerPrefs.SetInt(GetGrantedProductKey(product.productId), 1);

            PlayerPrefs.Save();
            Debug.Log($"[ShopManager] Purchased product successfully: {product.productId}");
            OnPurchaseSuccess?.Invoke(product.productId);
            return true;
        }

        public static bool GrantCoins(string productId, int quantity)
        {
            if (string.IsNullOrWhiteSpace(productId) || quantity <= 0)
            {
                Debug.LogError("[ShopManager] Coin product ID or quantity is invalid.");
                return false;
            }

            CoinSystem.Add(quantity, "shop", "in_app");
            PlayerPrefs.Save();
            Debug.Log($"[ShopManager] Purchased product successfully: {productId}");
            OnPurchaseSuccess?.Invoke(productId);
            return true;
        }

        public static bool GrantPack(
            string productId,
            bool oneTime,
            int coins,
            int unlimitedLifeSeconds,
            bool unlockStorageSlot,
            int wand,
            int swap,
            int vacuum,
            int freeze)
        {
            if (string.IsNullOrWhiteSpace(productId))
            {
                Debug.LogError("[ShopManager] Pack product ID is invalid.");
                return false;
            }

            if (oneTime && PlayerPrefs.GetInt(GetGrantedProductKey(productId), 0) == 1)
                return true;

            if (coins > 0)
                CoinSystem.Add(coins, "shop", "in_app");
            if (unlimitedLifeSeconds > 0)
                HeartSystem.AddUnlimitedSeconds(unlimitedLifeSeconds, "shop", "in_app");
            if (unlockStorageSlot)
                GamePrefs.HasStorageSlot = true;

            AddBooster(BoostType.Wand, wand);
            AddBooster(BoostType.Swap, swap);
            AddBooster(BoostType.Vacuum, vacuum);
            AddBooster(BoostType.Freeze, freeze);

            if (oneTime)
                PlayerPrefs.SetInt(GetGrantedProductKey(productId), 1);

            PlayerPrefs.Save();
            Debug.Log($"[ShopManager] Purchased product successfully: {productId}");
            OnPurchaseSuccess?.Invoke(productId);
            return true;
        }

        public static bool IsProductGranted(ShopProductSO product)
        {
            if (!ValidateProduct(product, false))
                return false;

            if (PlayerPrefs.GetInt(GetGrantedProductKey(product.productId), 0) == 1)
                return true;

            if (!IsNonConsumable(product)) return false;

            // Nếu người chơi đã sở hữu No Ads (qua bất kỳ gói nào), 
            // coi như toàn bộ các gói có chứa RemoveAds đều đã được sở hữu để ẩn khỏi shop.
            if (GamePrefs.IsNoAds)
            {
                foreach (var reward in product.rewards)
                {
                    if (reward != null && reward.type == ShopRewardType.RemoveAds)
                        return true;
                }
            }

            bool hasPermanentReward = false;
            foreach (var reward in product.rewards)
            {
                if (reward == null) continue;

                switch (reward.type)
                {
                    case ShopRewardType.RemoveAds:
                        hasPermanentReward = true;
                        if (!GamePrefs.IsNoAds) return false;
                        break;

                    case ShopRewardType.StorageSlot:
                        hasPermanentReward = true;
                        if (!GamePrefs.HasStorageSlot) return false;
                        break;
                }
            }

            return hasPermanentReward;
        }

        public static bool GrantRemoveAdsBundle(RemoveAdConfig config)
        {
            if (!ValidateRemoveAdsConfig(config)) return false;

            if (IsRemoveAdsBundleGranted(config))
            {
                Debug.Log($"[ShopManager] Product already granted: {config.ProductId}");
                return false;
            }

            if (config.RemoveInter || config.RemoveBanner || config.RemoveMREC || config.RemoveAOA)
            {
                GamePrefs.IsNoAds = true;
                AnalyticsResouces.InCome(
                    "shop",
                    "in_app",
                    ResourceType.effect,
                    "remove_ads",
                    1);
            }

            if (config.UnlockStorageSlot)
            {
                GamePrefs.HasStorageSlot = true;
                AnalyticsResouces.InCome(
                    "shop",
                    "in_app",
                    ResourceType.effect,
                    "storage_slot",
                    1);
            }

            if (config.BonusCoin > 0)
                CoinSystem.Add(config.BonusCoin, "shop", "in_app");

            AddBooster(BoostType.Vacuum, config.BonusVacuum);
            AddBooster(BoostType.Freeze, config.BonusFreeze);
            AddBooster(BoostType.Swap, config.BonusSwap);
            AddBooster(BoostType.Wand, config.BonusWand);

            PlayerPrefs.SetInt(GetGrantedProductKey(config.ProductId), 1);
            PlayerPrefs.Save();
            Debug.Log($"[ShopManager] Purchased product successfully: {config.ProductId}");
            OnPurchaseSuccess?.Invoke(config.ProductId);
            return true;
        }

        public static bool IsRemoveAdsBundleGranted(RemoveAdConfig config)
        {
            if (!ValidateRemoveAdsConfig(config, false))
                return false;

            if (PlayerPrefs.GetInt(GetGrantedProductKey(config.ProductId), 0) == 1)
                return true;

            // Nếu đã sở hữu No Ads thì coi như gói Bundle cũng đã được nhận
            if (GamePrefs.IsNoAds)
                return true;

            // Compatibility with saves created before the bundle used RemoveAdConfig.
            bool hasRequiredEntitlement = true;
            if (config.RemoveInter || config.RemoveBanner || config.RemoveMREC || config.RemoveAOA)
                hasRequiredEntitlement &= GamePrefs.IsNoAds;
            if (config.UnlockStorageSlot)
                hasRequiredEntitlement &= GamePrefs.HasStorageSlot;
            return hasRequiredEntitlement;
        }

        public static bool GrantRemoveAdsOnly(RemoveAdConfig config)
        {
            if (!ValidateRemoveAdsConfig(config)) return false;

            if (IsRemoveAdsOnlyGranted(config))
            {
                Debug.Log($"[ShopManager] Product already granted: {config.ProductId}");
                return false;
            }

            GamePrefs.IsNoAds = true;
            AnalyticsResouces.InCome(
                "shop",
                "in_app",
                ResourceType.effect,
                "remove_ads",
                1);
            PlayerPrefs.SetInt(GetGrantedProductKey(config.ProductId), 1);
            PlayerPrefs.Save();
            Debug.Log($"[ShopManager] Purchased product successfully: {config.ProductId}");
            OnPurchaseSuccess?.Invoke(config.ProductId);
            return true;
        }

        public static bool IsRemoveAdsOnlyGranted(RemoveAdConfig config)
        {
            if (!ValidateRemoveAdsConfig(config, false)) return false;

            return PlayerPrefs.GetInt(GetGrantedProductKey(config.ProductId), 0) == 1 ||
                   GamePrefs.IsNoAds;
        }

        private static bool IsNonConsumable(ShopProductSO product)
        {
            foreach (var reward in product.rewards)
            {
                if (reward == null) continue;
                if (reward.type == ShopRewardType.RemoveAds ||
                    reward.type == ShopRewardType.StorageSlot)
                    return true;
            }

            return false;
        }

        private static bool ValidateProduct(ShopProductSO product, bool logError = true)
        {
            if (product != null &&
                !string.IsNullOrWhiteSpace(product.productId) &&
                product.rewards != null)
                return true;

            if (logError)
                Debug.LogError("[ShopManager] Product, productId, or rewards is invalid.");

            return false;
        }

        private static bool ValidateRemoveAdsConfig(RemoveAdConfig config, bool logError = true)
        {
            bool isValid = config != null && !string.IsNullOrWhiteSpace(config.ProductId);
            if (!isValid && logError)
                Debug.LogError("[ShopManager] RemoveAdConfig or ProductId is invalid.");
            return isValid;
        }

        private static void AddBooster(BoostType type, int quantity)
        {
            if (quantity <= 0) return;
            BoostInventory.Grant(type, quantity, "shop", "in_app");
        }

        private static string GetGrantedProductKey(string productId) =>
            GrantedProductKeyPrefix + productId;
    }
}
