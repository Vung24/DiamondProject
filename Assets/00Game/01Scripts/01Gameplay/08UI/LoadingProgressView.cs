using TMPro;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class LoadingProgressView : MonoBehaviour
{
    [SerializeField] private Image fillImage;
    [SerializeField] private TMP_Text fillText;
    [SerializeField] private RectTransform handle;
    [SerializeField] private float minHandleX = -360f;
    [SerializeField] private float maxHandleX = 360f;
    [SerializeField] private float handleRotationSpeed = 180f;

    private float lastProgress = -1f;

    public void SetProgress(float value)
    {
        if (fillImage != null)
            fillImage.fillAmount = Mathf.Clamp01(value);
    }

    private void LateUpdate()
    {
        if (fillImage == null || handle == null)
            return;

        float progress = Mathf.Clamp01(fillImage.fillAmount);
        bool isFilling = progress > lastProgress && !Mathf.Approximately(progress, lastProgress);
        if (!Mathf.Approximately(progress, lastProgress))
        {
            Vector2 position = handle.anchoredPosition;
            position.x = Mathf.Lerp(minHandleX, maxHandleX, progress);
            handle.anchoredPosition = position;

            if (fillText != null)
                fillText.SetText("{0:0}%", progress * 100f);

            lastProgress = progress;
        }

        if (Application.isPlaying && isFilling && progress < 1f)
            handle.Rotate(0f, 0f, -handleRotationSpeed * Time.unscaledDeltaTime);
    }
}
