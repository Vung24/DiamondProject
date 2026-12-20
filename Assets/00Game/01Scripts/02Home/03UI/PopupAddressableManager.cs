using System;
using System.Collections.Generic;
using DongA.Events;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DongA.UI
{
    public class PopupAddressableManager : MonoBehaviour
    {
        private const string NoInternetPopupKey = "Canvas_NoInternet";

        public static PopupAddressableManager Instance { get; private set; }

        private readonly Dictionary<string, MonoBehaviour> _cachedPopups = new();

        private readonly Dictionary<string, AsyncOperationHandle<GameObject>> _handles = new();

        // Asset-only handles used to warm important popup bundles before they are needed.
        // Keeping the handle alive prevents Addressables from unloading the prefab and its
        // dependencies before InstantiateAsync is called.
        private readonly Dictionary<string, AsyncOperationHandle<GameObject>> _preloadHandles = new();

        private readonly HashSet<string> _loading = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            if (Instance == this)
                UIEvent.OnShowPopup += HandleShowPopup;
        }

        private void OnDisable()
        {
            UIEvent.OnShowPopup -= HandleShowPopup;
        }

        private void HandleShowPopup(PopupType popupType)
        {
            if (popupType != PopupType.NoInternet)
                return;

            ShowPopup<PopupNoInternet>(NoInternetPopupKey, popup => popup.ShowPopup());
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            ReleaseAll();
        }

        public void ShowPopup<T>(
            string addressableKey,
            Action<T> onLoaded = null,
            Action onFailed = null) where T : MonoBehaviour
        {
            // 1. Cache hit — popup đã tồn tại, chỉ bật lại
            if (_cachedPopups.TryGetValue(addressableKey, out var existing) && existing != null)
            {
                Debug.Log($"[PopupAddressableManager] Show popup '{addressableKey}' from cache.");
                existing.gameObject.SetActive(true);
                if (existing is T typed)
                    onLoaded?.Invoke(typed);
                else
                {
                    Debug.LogError($"[PopupAddressableManager] Cached popup '{addressableKey}' is not type '{typeof(T).Name}'.", this);
                    onFailed?.Invoke();
                }
                return;
            }

            if (_loading.Contains(addressableKey))
            {
                Debug.LogWarning($"[PopupAddressableManager] '{addressableKey}' is already loading. Ignoring duplicate request.", this);
                onFailed?.Invoke();
                return;
            }

            // 3. Load mới từ Addressables
            _loading.Add(addressableKey);

            var handle = Addressables.InstantiateAsync(addressableKey);
            handle.Completed += op =>
            {
                _loading.Remove(addressableKey);

                if (op.Status != AsyncOperationStatus.Succeeded)
                {
                    Debug.LogError($"[PopupAddressableManager] Failed to load Addressable '{addressableKey}': {op.OperationException}", this);
                    onFailed?.Invoke();
                    return;
                }

                GameObject spawned = op.Result;
                T popup = spawned.GetComponent<T>();

                if (popup == null)
                {
                    Debug.LogError($"[PopupAddressableManager] Prefab '{addressableKey}' does not have component '{typeof(T).Name}'!", this);
                    Addressables.ReleaseInstance(spawned);
                    onFailed?.Invoke();
                    return;
                }

                // Lưu cache & handle
                _cachedPopups[addressableKey] = popup;
                _handles[addressableKey] = op;

                Debug.Log($"[PopupAddressableManager] Successfully loaded and instantiated popup '{addressableKey}' from Addressables.");
                popup.gameObject.SetActive(true);
                onLoaded?.Invoke(popup);
            };
        }

        public void PreloadPopup(string addressableKey)
        {
            if (string.IsNullOrWhiteSpace(addressableKey) ||
                _cachedPopups.ContainsKey(addressableKey) ||
                _preloadHandles.ContainsKey(addressableKey))
                return;

            var handle = Addressables.LoadAssetAsync<GameObject>(addressableKey);
            _preloadHandles[addressableKey] = handle;
            handle.Completed += op =>
            {
                if (op.Status == AsyncOperationStatus.Succeeded)
                {
                    Debug.Log($"[PopupAddressableManager] Preloaded popup '{addressableKey}'.");
                    return;
                }

                if (_preloadHandles.TryGetValue(addressableKey, out var stored) && stored.Equals(op))
                    _preloadHandles.Remove(addressableKey);
                if (op.IsValid()) Addressables.Release(op);
                Debug.LogWarning(
                    $"[PopupAddressableManager] Could not preload popup '{addressableKey}': {op.OperationException}",
                    this);
            };
        }

        public void ReleasePopup(string addressableKey)
        {
            if (_cachedPopups.TryGetValue(addressableKey, out var popup))
            {
                _cachedPopups.Remove(addressableKey);

                if (popup != null)
                    Destroy(popup.gameObject);
            }

            if (_handles.TryGetValue(addressableKey, out var handle))
            {
                _handles.Remove(addressableKey);

                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            if (_preloadHandles.TryGetValue(addressableKey, out var preloadHandle))
            {
                _preloadHandles.Remove(addressableKey);
                if (preloadHandle.IsValid())
                    Addressables.Release(preloadHandle);
            }
        }
        private void ReleaseAll()
        {
            foreach (var kvp in _handles)
            {
                if (kvp.Value.IsValid())
                    Addressables.Release(kvp.Value);
            }

            foreach (var kvp in _preloadHandles)
            {
                if (kvp.Value.IsValid())
                    Addressables.Release(kvp.Value);
            }

            _handles.Clear();
            _preloadHandles.Clear();
            _cachedPopups.Clear();
            _loading.Clear();
        }
    }
}
