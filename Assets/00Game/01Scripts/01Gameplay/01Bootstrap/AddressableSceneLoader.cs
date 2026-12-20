using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

public static class AddressableSceneLoader
{
    public const string HomeAddress = "Assets/00Game/00Scene/Home.unity";
    public const string GameAddress = "Assets/00Game/00Scene/Game.unity";

    private static AsyncOperationHandle<SceneInstance> _loadHandle;
    private static bool _isLoading;
    private static string _loadingAddress;

    public static bool IsLoading => _isLoading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        _loadHandle = default;
        _isLoading = false;
        _loadingAddress = null;
    }

    public static AsyncOperationHandle<SceneInstance> LoadSceneAsync(
        string sceneNameOrAddress,
        bool activateOnLoad = true)
    {
        if (_isLoading && _loadHandle.IsValid())
        {
            Debug.LogWarning(
                $"[AddressableSceneLoader] Ignored scene request '{sceneNameOrAddress}' because another scene is loading.");
            return _loadHandle;
        }

        string address = ResolveAddress(sceneNameOrAddress);
        _isLoading = true;
        _loadingAddress = address;
        _loadHandle = Addressables.LoadSceneAsync(
            address,
            LoadSceneMode.Single,
            activateOnLoad);
        _loadHandle.Completed += HandleSceneLoadCompleted;
        return _loadHandle;
    }

    private static void HandleSceneLoadCompleted(AsyncOperationHandle<SceneInstance> handle)
    {
        _isLoading = false;
        if (handle.Status != AsyncOperationStatus.Succeeded)
        {
            Debug.LogError(
                $"[AddressableSceneLoader] Failed to load '{_loadingAddress}': {handle.OperationException}");
        }

        _loadingAddress = null;
    }

    public static void LoadScene(string sceneNameOrAddress)
    {
        LoadSceneAsync(sceneNameOrAddress);
    }

    private static string ResolveAddress(string sceneNameOrAddress)
    {
        if (string.Equals(sceneNameOrAddress, "Home", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(sceneNameOrAddress, HomeAddress, StringComparison.OrdinalIgnoreCase))
            return HomeAddress;

        if (string.Equals(sceneNameOrAddress, "Game", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(sceneNameOrAddress, GameAddress, StringComparison.OrdinalIgnoreCase))
            return GameAddress;

        return sceneNameOrAddress;
    }
}
