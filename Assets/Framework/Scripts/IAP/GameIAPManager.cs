using System.Collections.Generic;
using DongA.Shop;
using UnityEngine;
using UnityEngine.Purchasing;

namespace GameIAP
{
    public sealed class GameIAPManager : IAPManager
    {
        public const string PRODUCT_NEWBIE_BUNDLE = "com.diamond.puzzle.game.newbie_bundle";
        public const string PRODUCT_REMOVE_ADS_BUNDLE = "com.diamond.puzzle.game.remove_ads_bundle";
        public const string PRODUCT_NO_ADS = "com.diamond.puzzle.game.remove_ads";
        public const string PRODUCT_STORAGE_SLOT_BUNDLE = "com.diamond.puzzle.game.storage_slot_bundle";
        public const string PRODUCT_BASIC_BUNDLE = "com.diamond.puzzle.game.basic_bundle";
        public const string PRODUCT_GREAT_BUNDLE = "com.diamond.puzzle.game.great_bundle";
        public const string PRODUCT_EPIC_BUNDLE = "com.diamond.puzzle.game.epic_bundle";
        public const string PRODUCT_SUPER_BUNDLE = "com.diamond.puzzle.game.super_bundle";
        public const string PRODUCT_GIANT_BUNDLE = "com.diamond.puzzle.game.giant_bundle";
        public const string PRODUCT_UNLIMITED_RUSH = "com.diamond.puzzle.game.unlimited_rush";
        public const string PRODUCT_HEART_REFILL_PACK = "com.diamond.puzzle.game.heart_refill_pack";
        public const string PRODUCT_COIN_PACK_1 = "com.diamond.puzzle.game.coin_pack_1";
        public const string PRODUCT_COIN_PACK_2 = "com.diamond.puzzle.game.coin_pack_2";
        public const string PRODUCT_COIN_PACK_3 = "com.diamond.puzzle.game.coin_pack_3";
        public const string PRODUCT_COIN_PACK_4 = "com.diamond.puzzle.game.coin_pack_4";
        public const string PRODUCT_COIN_PACK_5 = "com.diamond.puzzle.game.coin_pack_5";
        public const string PRODUCT_COIN_PACK_6 = "com.diamond.puzzle.game.coin_pack_6";

        private const string GrantedTransactionKeyPrefix = "IAPGrantedTransaction_";

        private static readonly Dictionary<string, string> ShopBundleResourceNames =
            new Dictionary<string, string>
            {
                { PRODUCT_BASIC_BUNDLE, "bundle_basic" },
                { PRODUCT_GREAT_BUNDLE, "bundle_great" },
                { PRODUCT_EPIC_BUNDLE, "bundle_epic" },
                { PRODUCT_SUPER_BUNDLE, "bundle_super" },
                { PRODUCT_GIANT_BUNDLE, "bundle_giant" }
            };

        private static readonly Dictionary<string, int> CoinPackRewards =
            new Dictionary<string, int>
            {
                { PRODUCT_COIN_PACK_1, 300 },
                { PRODUCT_COIN_PACK_2, 900 },
                { PRODUCT_COIN_PACK_3, 1900 },
                { PRODUCT_COIN_PACK_4, 6000 },
                { PRODUCT_COIN_PACK_5, 15000 },
                { PRODUCT_COIN_PACK_6, 36000 }
            };

        public static GameIAPManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap() => EnsureInstance();

        public static GameIAPManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            var managerObject = new GameObject(nameof(GameIAPManager));
            Instance = managerObject.AddComponent<GameIAPManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializePurchasing();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this)
                Instance = null;
        }

        protected override IReadOnlyList<ProductDefinition> BuildProductDefinitions()
        {
            var definitions = new List<ProductDefinition>();
            AddNonConsumable(definitions, GetRemoveAdsConfig());
            AddNonConsumable(definitions, GetRemoveAdsOnlyConfig());

            foreach (string productId in ShopBundleResourceNames.Keys)
                AddProduct(definitions, productId, ProductType.Consumable);

            AddProduct(definitions, PRODUCT_NEWBIE_BUNDLE, ProductType.NonConsumable);
            AddProduct(definitions, PRODUCT_STORAGE_SLOT_BUNDLE, ProductType.NonConsumable);
            AddProduct(definitions, PRODUCT_UNLIMITED_RUSH, ProductType.Consumable);
            AddProduct(definitions, PRODUCT_HEART_REFILL_PACK, ProductType.Consumable);

            foreach (string productId in CoinPackRewards.Keys)
                AddProduct(definitions, productId, ProductType.Consumable);

            return definitions;
        }

        protected override bool GrantPurchasedProduct(string productId, string transactionId)
        {
            if (productId == GetRemoveAdsConfig().ProductId)
                return GrantRemoveAdsBundle();
            if (productId == GetRemoveAdsOnlyConfig().ProductId)
                return GrantRemoveAdsOnly();
            if (IsShopBundleProduct(productId))
                return GrantShopBundle(productId, transactionId);
            if (productId == PRODUCT_NEWBIE_BUNDLE)
                return GrantSpecialPack(productId, transactionId, true, 500, 0, false, 1, 1, 1, 1);
            if (productId == PRODUCT_STORAGE_SLOT_BUNDLE)
                return GrantSpecialPack(productId, transactionId, true, 0, 0, true, 1, 1, 1, 1);
            if (productId == PRODUCT_UNLIMITED_RUSH)
                return GrantSpecialPack(productId, transactionId, false, 0, 600, false, 5, 0, 0, 0);
            if (productId == PRODUCT_HEART_REFILL_PACK)
                return GrantSpecialPack(productId, transactionId, false, 300, 1800, false, 1, 1, 1, 1);
            if (IsCoinPackProduct(productId))
                return GrantCoinPack(productId, transactionId);

            Debug.LogError($"[IAP] No reward mapping for product: {productId}");
            return false;
        }

        protected override void RestorePurchasedProduct(string productId)
        {
            // Consumables must never be restored/granted from confirmed history.
            if (productId == GetRemoveAdsConfig().ProductId)
                GrantRemoveAdsBundle();
            else if (productId == GetRemoveAdsOnlyConfig().ProductId)
                GrantRemoveAdsOnly();
            else if (productId == PRODUCT_STORAGE_SLOT_BUNDLE)
                ShopManager.GrantPack(productId, true, 0, 0, true, 1, 1, 1, 1);
            else if (productId == PRODUCT_NEWBIE_BUNDLE)
                ShopManager.GrantPack(productId, true, 500, 0, false, 1, 1, 1, 1);
        }

        private bool GrantRemoveAdsBundle()
        {
            RemoveAdConfig config = GetRemoveAdsConfig();
            bool grantedNow = ShopManager.GrantRemoveAdsBundle(config);
            return grantedNow || ShopManager.IsRemoveAdsBundleGranted(config);
        }

        private bool GrantRemoveAdsOnly()
        {
            RemoveAdConfig config = GetRemoveAdsOnlyConfig();
            bool grantedNow = ShopManager.GrantRemoveAdsOnly(config);
            return grantedNow || ShopManager.IsRemoveAdsOnlyGranted(config);
        }

        public static bool IsNoAdsProduct(string productId) =>
            productId == GetRemoveAdsConfig().ProductId ||
            productId == GetRemoveAdsOnlyConfig().ProductId;

        public static bool IsShopBundleProduct(string productId) =>
            !string.IsNullOrWhiteSpace(productId) &&
            ShopBundleResourceNames.ContainsKey(productId);

        public static bool IsShopIapProduct(string productId) =>
            IsShopBundleProduct(productId) ||
            IsNoAdsProduct(productId) ||
            productId == PRODUCT_NEWBIE_BUNDLE ||
            productId == PRODUCT_STORAGE_SLOT_BUNDLE;

        public static bool IsCoinPackProduct(string productId) =>
            !string.IsNullOrWhiteSpace(productId) &&
            CoinPackRewards.ContainsKey(productId);

        public void BuyNoAds() => BuyProduct(GetRemoveAdsOnlyConfig().ProductId);

        public void CheckAndRestoreNoAds() => RefreshPurchases();

        public float GetNoAdsPrice() => GetPrice(GetRemoveAdsOnlyConfig().ProductId);
        public string GetNoAdsPriceString() => GetPriceString(GetRemoveAdsOnlyConfig().ProductId);
        public string GetCurrencyString() => GetCurrencyCode(GetRemoveAdsOnlyConfig().ProductId);

        public static RemoveAdConfig GetRemoveAdsConfig()
        {
            if (RemoteConfig.Instance != null && RemoteConfig.Instance.RemoveAdConfig != null)
            {
                RemoveAdConfig remoteConfig = RemoteConfig.Instance.RemoveAdConfig;
                if (remoteConfig.ProductId == "bundle_remove_ads")
                    remoteConfig.ProductId = PRODUCT_REMOVE_ADS_BUNDLE;
                return remoteConfig;
            }

            return new RemoveAdConfig
            {
                ProductId = PRODUCT_REMOVE_ADS_BUNDLE,
                FallbackPriceText = "$9.99",
                Enable = true,
                RemoveInter = true,
                RemoveBanner = true,
                RemoveMREC = true,
                RemoveAOA = true,
                UnlockStorageSlot = true,
                BonusCoin = 1500,
                BonusVacuum = 4,
                BonusFreeze = 4,
                BonusSwap = 4,
                BonusWand = 4
            };
        }

        public static RemoveAdConfig GetRemoveAdsOnlyConfig()
        {
            if (RemoteConfig.Instance != null && RemoteConfig.Instance.RemoveAdsOnlyConfig != null)
            {
                RemoveAdConfig remoteConfig = RemoteConfig.Instance.RemoveAdsOnlyConfig;
                if (remoteConfig.ProductId == "pack_remove_ads")
                    remoteConfig.ProductId = PRODUCT_NO_ADS;
                return remoteConfig;
            }

            return new RemoveAdConfig
            {
                ProductId = PRODUCT_NO_ADS,
                FallbackPriceText = "$3.99",
                Enable = true,
                RemoveInter = true,
                RemoveBanner = true,
                RemoveMREC = true,
                RemoveAOA = true
            };
        }

        private static void AddNonConsumable(
            ICollection<ProductDefinition> definitions,
            RemoveAdConfig config)
        {
            if (config == null || string.IsNullOrWhiteSpace(config.ProductId)) return;

            AddProduct(definitions, config.ProductId, ProductType.NonConsumable);
        }

        private static void AddProduct(
            ICollection<ProductDefinition> definitions,
            string productId,
            ProductType productType)
        {
            if (string.IsNullOrWhiteSpace(productId)) return;

            foreach (ProductDefinition definition in definitions)
                if (definition.id == productId)
                    return;

            definitions.Add(new ProductDefinition(productId, productType));
        }

        private static bool GrantShopBundle(string productId, string transactionId)
        {
            if (WasTransactionGranted(productId, transactionId))
            {
                Debug.Log($"[IAP] Transaction was already granted: {productId}");
                return true;
            }

            if (!ShopBundleResourceNames.TryGetValue(productId, out string resourceName))
                return false;

            ShopProductSO product = Resources.Load<ShopProductSO>($"Shop/{resourceName}");
            if (product == null || product.productId != productId)
            {
                Debug.LogError(
                    $"[IAP] Shop product asset is missing or invalid: " +
                    $"Resources/Shop/{resourceName}");
                return false;
            }

            if (!ShopManager.GrantProduct(product))
                return false;

            MarkTransactionGranted(productId, transactionId);
            return true;
        }

        private static bool GrantSpecialPack(
            string productId,
            string transactionId,
            bool oneTime,
            int coins,
            int unlimitedLifeSeconds,
            bool unlockStorageSlot,
            int wand,
            int swap,
            int vacuum,
            int freeze)
        {
            if (WasTransactionGranted(productId, transactionId))
            {
                Debug.Log($"[IAP] Transaction was already granted: {productId}");
                return true;
            }

            if (!ShopManager.GrantPack(
                    productId,
                    oneTime,
                    coins,
                    unlimitedLifeSeconds,
                    unlockStorageSlot,
                    wand,
                    swap,
                    vacuum,
                    freeze))
                return false;

            MarkTransactionGranted(productId, transactionId);
            return true;
        }

        private static bool GrantCoinPack(string productId, string transactionId)
        {
            if (WasTransactionGranted(productId, transactionId))
            {
                Debug.Log($"[IAP] Transaction was already granted: {productId}");
                return true;
            }

            if (!CoinPackRewards.TryGetValue(productId, out int coinAmount))
                return false;

            if (!ShopManager.GrantCoins(productId, coinAmount))
                return false;

            MarkTransactionGranted(productId, transactionId);
            return true;
        }

        private static bool WasTransactionGranted(string productId, string transactionId)
        {
            if (string.IsNullOrWhiteSpace(transactionId)) return false;
            return PlayerPrefs.GetInt(GetTransactionKey(productId, transactionId), 0) == 1;
        }

        private static void MarkTransactionGranted(string productId, string transactionId)
        {
            if (string.IsNullOrWhiteSpace(transactionId)) return;

            PlayerPrefs.SetInt(GetTransactionKey(productId, transactionId), 1);
            PlayerPrefs.Save();
        }

        private static string GetTransactionKey(string productId, string transactionId) =>
            GrantedTransactionKeyPrefix + Hash128.Compute($"{productId}|{transactionId}");
    }
}
