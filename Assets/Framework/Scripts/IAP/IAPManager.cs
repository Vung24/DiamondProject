using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace GameIAP
{
    /// <summary>
    /// Unity IAP 5 purchase flow:
    /// Connect -> FetchProducts -> OnPurchasePending -> grant -> ConfirmPurchase.
    /// </summary>
    public abstract class IAPManager : MonoBehaviour
    {
        [Header("IAP")]
        [SerializeField] private bool simulatePurchasesInEditor = true;
        [SerializeField] private bool showLogs = true;

        protected static StoreController m_StoreController;

        public static bool IsStoreReady { get; private set; }
        public static event Action OnStoreReady;
        public static event Action<string, bool> OnPurchaseCompleted;

        private bool _isInitializing;

        protected abstract IReadOnlyList<ProductDefinition> BuildProductDefinitions();
        protected abstract bool GrantPurchasedProduct(string productId, string transactionId);
        protected abstract void RestorePurchasedProduct(string productId);

        protected async void InitializePurchasing()
        {
            if (_isInitializing || m_StoreController != null) return;

            _isInitializing = true;
            m_StoreController = UnityIAPServices.StoreController();

            // Unity IAP 5 can immediately redeliver pending purchases after Connect,
            // therefore every event must be registered before connecting.
            m_StoreController.OnStoreConnected += HandleStoreConnected;
            m_StoreController.OnStoreDisconnected += HandleStoreDisconnected;
            m_StoreController.OnProductsFetched += HandleProductsFetched;
            m_StoreController.OnProductsFetchFailed += HandleProductsFetchFailed;
            m_StoreController.OnPurchasesFetched += HandlePurchasesFetched;
            m_StoreController.OnPurchasesFetchFailed += HandlePurchasesFetchFailed;
            m_StoreController.OnPurchasePending += HandlePurchasePending;
            m_StoreController.OnPurchaseConfirmed += HandlePurchaseConfirmed;
            m_StoreController.OnPurchaseFailed += HandlePurchaseFailed;
            m_StoreController.OnPurchaseDeferred += HandlePurchaseDeferred;

            try
            {
                Log("Connecting to store...");
                await m_StoreController.Connect();
            }
            catch (Exception exception)
            {
                Debug.LogError($"[IAP] Store connection exception: {exception}");
                _isInitializing = false;
            }
        }

        protected virtual void OnDestroy()
        {
            if (m_StoreController == null) return;

            m_StoreController.OnStoreConnected -= HandleStoreConnected;
            m_StoreController.OnStoreDisconnected -= HandleStoreDisconnected;
            m_StoreController.OnProductsFetched -= HandleProductsFetched;
            m_StoreController.OnProductsFetchFailed -= HandleProductsFetchFailed;
            m_StoreController.OnPurchasesFetched -= HandlePurchasesFetched;
            m_StoreController.OnPurchasesFetchFailed -= HandlePurchasesFetchFailed;
            m_StoreController.OnPurchasePending -= HandlePurchasePending;
            m_StoreController.OnPurchaseConfirmed -= HandlePurchaseConfirmed;
            m_StoreController.OnPurchaseFailed -= HandlePurchaseFailed;
            m_StoreController.OnPurchaseDeferred -= HandlePurchaseDeferred;
        }

        public virtual void BuyProduct(string productId)
        {
            if (string.IsNullOrWhiteSpace(productId))
            {
                NotifyPurchaseCompleted(productId, false);
                return;
            }

#if UNITY_EDITOR
            if (simulatePurchasesInEditor)
            {
                bool simulatedSuccess = TryGrantProduct(
                    productId,
                    $"editor_{Guid.NewGuid():N}");
                Log($"Editor simulated purchase {productId}: {simulatedSuccess}");
                NotifyPurchaseCompleted(productId, simulatedSuccess);
                return;
            }
#endif

            if (!IsStoreReady || m_StoreController == null)
            {
                Debug.LogWarning($"[IAP] Store is not ready. Cannot buy {productId}.");
                NotifyPurchaseCompleted(productId, false);
                return;
            }

            Product product = m_StoreController.GetProductById(productId);
            if (product == null)
            {
                Debug.LogError($"[IAP] Product was not fetched: {productId}");
                NotifyPurchaseCompleted(productId, false);
                return;
            }

            Log($"Purchasing {productId}...");
            m_StoreController.PurchaseProduct(product);
        }

        public float GetPrice(string productId)
        {
            Product product = GetProduct(productId);
            return product?.metadata == null ? 0f : (float)product.metadata.localizedPrice;
        }

        public string GetPriceString(string productId)
        {
            Product product = GetProduct(productId);
            return product?.metadata?.localizedPriceString;
        }

        public string TryGetLocalizedPriceString(string productId) => GetPriceString(productId);

        public string GetCurrencyCode(string productId)
        {
            Product product = GetProduct(productId);
            return product?.metadata?.isoCurrencyCode;
        }

        public ProductMetadata GetProductMetadata(string productId) => GetProduct(productId)?.metadata;

        public void RestorePurchases()
        {
            if (m_StoreController == null)
            {
                Debug.LogWarning("[IAP] Store is not connected; restore skipped.");
                return;
            }

            m_StoreController.RestoreTransactions((success, error) =>
            {
                if (success)
                    Log("Restore transactions completed.");
                else
                    Debug.LogError($"[IAP] Restore transactions failed: {error}");
            });
        }

        public void RefreshPurchases()
        {
            if (m_StoreController != null)
                m_StoreController.FetchPurchases();
        }

        private Product GetProduct(string productId)
        {
            if (!IsStoreReady || m_StoreController == null || string.IsNullOrEmpty(productId))
                return null;

            return m_StoreController.GetProductById(productId);
        }

        private void HandleStoreConnected()
        {
            Log("Store connected.");
            var products = BuildProductDefinitions();
            m_StoreController.FetchProducts(products == null
                ? new List<ProductDefinition>()
                : new List<ProductDefinition>(products));
        }

        private void HandleStoreDisconnected(StoreConnectionFailureDescription failure)
        {
            IsStoreReady = false;
            _isInitializing = false;
            Debug.LogError($"[IAP] Store disconnected: {failure?.message}");
        }

        private void HandleProductsFetched(List<Product> products)
        {
            IsStoreReady = true;
            _isInitializing = false;
            Log($"Fetched {products?.Count ?? 0} products.");
            OnStoreReady?.Invoke();
            m_StoreController.FetchPurchases();
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failure)
        {
            IsStoreReady = false;
            _isInitializing = false;
            Debug.LogError($"[IAP] Product fetch failed: {failure?.FailureReason}");
        }

        private void HandlePurchasePending(PendingOrder order)
        {
            Product product = GetFirstProduct(order);
            if (product == null)
            {
                Debug.LogError("[IAP] Pending order has no product.");
                return;
            }

            string productId = product.definition.id;
            bool granted = TryGrantProduct(productId, order.Info.TransactionID);
            NotifyPurchaseCompleted(productId, granted);

            // Never confirm before content is safely persisted. An unconfirmed order
            // is redelivered by Unity IAP, allowing the game to retry the grant.
            if (granted)
                m_StoreController.ConfirmPurchase(order);
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            if (order is FailedOrder failedOrder)
            {
                string failedId = GetFirstProduct(failedOrder)?.definition.id;
                Debug.LogError(
                    $"[IAP] Purchase confirmation failed for {failedId}: " +
                    $"{failedOrder.FailureReason} - {failedOrder.Details}");
                return;
            }

            string productId = GetFirstProduct(order)?.definition.id;
            Log($"Purchase confirmed: {productId}");
        }

        private void HandlePurchaseFailed(FailedOrder order)
        {
            string productId = GetFirstProduct(order)?.definition.id;
            Debug.LogWarning(
                $"[IAP] Purchase failed for {productId}: " +
                $"{order.FailureReason} - {order.Details}");
            NotifyPurchaseCompleted(productId, false);
        }

        private void HandlePurchaseDeferred(DeferredOrder order)
        {
            string productId = GetFirstProduct(order)?.definition.id;
            Log($"Purchase deferred: {productId}");
            NotifyPurchaseCompleted(productId, false);
        }

        private void HandlePurchasesFetched(Orders orders)
        {
            if (orders?.ConfirmedOrders == null) return;

            foreach (ConfirmedOrder order in orders.ConfirmedOrders)
            {
                Product product = GetFirstProduct(order);
                if (product != null)
                    RestorePurchasedProduct(product.definition.id);
            }
        }

        private void HandlePurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            Debug.LogWarning($"[IAP] Purchase history fetch failed: {failure?.Message}");
        }

        private bool TryGrantProduct(string productId, string transactionId)
        {
            try
            {
                return GrantPurchasedProduct(productId, transactionId);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[IAP] Could not grant {productId}: {exception}");
                return false;
            }
        }

        private static Product GetFirstProduct(Order order) =>
            order?.CartOrdered?.Items()?.FirstOrDefault()?.Product;

        private static void NotifyPurchaseCompleted(string productId, bool success) =>
            OnPurchaseCompleted?.Invoke(productId, success);

        private void Log(string message)
        {
            if (showLogs)
                Debug.Log($"[IAP] {message}");
        }
    }
}
