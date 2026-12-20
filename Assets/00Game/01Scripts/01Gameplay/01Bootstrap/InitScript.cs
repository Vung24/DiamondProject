using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;





public class InitScript : MonoBehaviour
{
    [Header("Init")]
    [Tooltip("Thời gian chờ tối thiểu ở màn Init (giây) — phần splash của progress bar.")]
    [SerializeField] private float initLoadingTime = 0.5f;
    [Tooltip("Scene fallback khi không tìm thấy GameManager (vd test scene Init độc lập).")]
    [SerializeField] private string fallbackScene = "Home";

    [Header("Progress")]
    [Tooltip("Tỉ lệ progress dành cho splash chờ tối thiểu; phần còn lại cho load scene.")]
    [Range(0f, 1f)] [SerializeField] private float splashFillShare = 0.6f;

    [SerializeField] private LoadingProgressView progressView;

    private void Awake()
    {
        Input.multiTouchEnabled = false;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        DOTween.defaultTimeScaleIndependent = false;
        if (progressView == null)
            Debug.LogError("InitScript: progressView reference is required.", this);
    }

    private IEnumerator Start()
    {
        var configuredInitLoadingTime = ResolveInitLoadingTime();
        SetProgress(0f);


        var elapsed = 0f;
        while (elapsed < configuredInitLoadingTime)
        {
            elapsed += Time.unscaledDeltaTime;
            var t = configuredInitLoadingTime > 0f ? Mathf.Clamp01(elapsed / configuredInitLoadingTime) : 1f;
            SetProgress(splashFillShare * t);
            yield return null;
        }
        SetProgress(splashFillShare);


        var scene = GameManager.Instance != null ? GameManager.Instance.ResolveBootstrapScene() : fallbackScene;

        var op = AddressableSceneLoader.LoadSceneAsync(scene, activateOnLoad: false);


        while (!op.IsDone)
        {
            SetProgress(Mathf.Lerp(splashFillShare, 1f, op.PercentComplete));
            yield return null;
        }

        if (op.Status != AsyncOperationStatus.Succeeded)
        {
            Debug.LogError($"InitScript: không load được Addressable scene '{scene}': {op.OperationException}");
            yield break;
        }

        SetProgress(1f);
        yield return null;

        var activation = op.Result.ActivateAsync();
        while (!activation.isDone)
            yield return null;
    }

    private void SetProgress(float value)
    {
        progressView?.SetProgress(value);
    }

    private float ResolveInitLoadingTime()
    {
        var configuredTime = initLoadingTime;
        var remoteConfig = RemoteConfig.instanceSafe;
        if (remoteConfig != null)
        {
            if (!remoteConfig.Initialized) remoteConfig.Initialize();
            configuredTime = remoteConfig.InitLoadingTime;
        }

        if (float.IsNaN(configuredTime) || float.IsInfinity(configuredTime))
            configuredTime = initLoadingTime;

        return Mathf.Max(0f, configuredTime);
    }
}
