using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;


[DisallowMultipleComponent]
public sealed class TrayUnlockRowTutorial : MonoBehaviour
{
    private const string ShownKey = "TrayUnlockTutorialShown";
    private const int HandSortingOffset = 10;

    public static bool TutorialActive { get; private set; }

    [SerializeField] private GameObject banner;
    [SerializeField] private RectTransform hand;
    [SerializeField] private Button targetButton;
    [SerializeField] private CanvasGroup dimOverlay;
    [SerializeField] private Vector2 handOffset = new Vector2(20f, -50f);
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.8f;
    [SerializeField, Min(0f)] private float dimFade = 0.25f;

    private Transform tutorialRoot;
    private bool isActive;

    private Canvas targetCanvas;
    private GraphicRaycaster targetRaycaster;
    private bool targetCanvasAdded;
    private bool targetRaycasterAdded;
    private bool targetPreviousOverrideSorting;
    private int targetPreviousSortingLayerId;
    private int targetPreviousSortingOrder;
    private Canvas handCanvas;
    private bool handCanvasAdded;
    private bool handPreviousOverrideSorting;
    private int handPreviousSortingLayerId;
    private int handPreviousSortingOrder;

    public static bool IsPending => PlayerPrefs.GetInt(ShownKey, 0) != 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState() => TutorialActive = false;

    public void Show()
    {
        if (isActive) return;

        ResolveReferences();
        if (targetButton == null)
        {
            Debug.LogError("TrayUnlockRowTutorial: Add Tray target button is required.", this);
            return;
        }

        isActive = true;
        TutorialActive = true;
        if (tutorialRoot != null)
        {
            tutorialRoot.gameObject.SetActive(true);
            tutorialRoot.localScale = Vector3.one;
        }

        ShowDim();
        RaiseTargetAboveDim();
        if (banner != null) banner.SetActive(true);
        if (hand == null) return;

        TutorialUiSpace.DisableRaycasts(hand);
        hand.gameObject.SetActive(true);
        RefreshHandPosition();
        KeepHandAboveTarget();
        TutorialHand.PlayTap(hand);
    }

    private void LateUpdate()
    {
        if (!isActive) return;
        RefreshHandPosition();
        KeepHandAboveTarget();
    }

    private void RefreshHandPosition()
    {
        var targetRect = targetButton != null ? targetButton.transform as RectTransform : null;
        if (targetRect == null) return;

        var targetScreen = TutorialUiSpace.RectToScreen(targetRect);
        if (hand != null)
        {
            TutorialUiSpace.PlaceAtScreen(hand, targetScreen);
            hand.anchoredPosition += handOffset;
        }
    }

    public void Hide()
    {
        isActive = false;
        TutorialActive = false;
        HideDim();
        RestoreTargetSorting();
        if (banner != null) banner.SetActive(false);
        if (hand != null)
        {
            TutorialHand.StopTap(hand);
            hand.gameObject.SetActive(false);
        }
    }

    public static void MarkShown()
    {
        PlayerPrefs.SetInt(ShownKey, 1);
        PlayerPrefs.Save();
    }

    public static void ClearShown()
    {
        PlayerPrefs.DeleteKey(ShownKey);
        PlayerPrefs.Save();
    }

    private void OnDisable() => Hide();

    private void ResolveReferences()
    {
        if (targetButton == null)
        {
            var unlockRow = GetComponent<TrayUnlockRow>();
            targetButton = unlockRow != null ? unlockRow.BuyButton : GetComponentInChildren<Button>(true);
        }

        if (tutorialRoot == null && hand != null)
        {
            var canvas = hand.GetComponentInParent<Canvas>(true);
            if (canvas != null) tutorialRoot = canvas.transform;
        }

        if (dimOverlay == null && tutorialRoot != null)
        {
            for (var i = 0; i < tutorialRoot.childCount; i++)
            {
                var child = tutorialRoot.GetChild(i);
                if (child.name != "Dim") continue;
                dimOverlay = child.GetComponent<CanvasGroup>();
                break;
            }
        }
    }

    private void ShowDim()
    {
        EnsureDimOverlay();
        if (dimOverlay == null) return;

        dimOverlay.DOKill();
        dimOverlay.gameObject.SetActive(true);
        dimOverlay.interactable = true;
        dimOverlay.blocksRaycasts = true;
        dimOverlay.alpha = 0f;
        dimOverlay.DOFade(dimAlpha, dimFade).SetUpdate(true);
    }

    private void HideDim()
    {
        if (dimOverlay == null) return;

        dimOverlay.DOKill();
        dimOverlay.alpha = 0f;
        dimOverlay.interactable = false;
        dimOverlay.blocksRaycasts = false;
        dimOverlay.gameObject.SetActive(false);
    }

    private void EnsureDimOverlay()
    {
        if (dimOverlay != null) return;
        Debug.LogError("TrayUnlockRowTutorial: prebuilt Dim CanvasGroup is missing from Canvas_TrayTutorial.", this);
    }

    private void RaiseTargetAboveDim()
    {
        if (targetButton == null || tutorialRoot == null || targetCanvas != null) return;

        targetCanvas = targetButton.GetComponent<Canvas>();
        targetCanvasAdded = targetCanvas == null;
        if (targetCanvasAdded) targetCanvas = targetButton.gameObject.AddComponent<Canvas>();

        targetPreviousOverrideSorting = targetCanvas.overrideSorting;
        targetPreviousSortingLayerId = targetCanvas.sortingLayerID;
        targetPreviousSortingOrder = targetCanvas.sortingOrder;
        targetCanvas.overrideSorting = true;
        targetCanvas.sortingLayerID = TutorialSortingLayerId;
        targetCanvas.sortingOrder = TutorialSortingOrder + 1;

        targetRaycaster = targetButton.GetComponent<GraphicRaycaster>();
        targetRaycasterAdded = targetRaycaster == null;
        if (targetRaycasterAdded)
            targetRaycaster = targetButton.gameObject.AddComponent<GraphicRaycaster>();

        RaiseHandAboveTarget();
    }

    private void RaiseHandAboveTarget()
    {
        if (hand == null || handCanvas != null) return;

        handCanvas = hand.GetComponent<Canvas>();
        handCanvasAdded = handCanvas == null;
        if (handCanvasAdded) handCanvas = hand.gameObject.AddComponent<Canvas>();

        handPreviousOverrideSorting = handCanvas.overrideSorting;
        handPreviousSortingLayerId = handCanvas.sortingLayerID;
        handPreviousSortingOrder = handCanvas.sortingOrder;
        handCanvas.overrideSorting = true;
        handCanvas.sortingLayerID = TutorialSortingLayerId;
        KeepHandAboveTarget();
    }

    private void KeepHandAboveTarget()
    {
        if (hand == null || handCanvas == null) return;



        var targetOrder = targetCanvas != null
            ? targetCanvas.sortingOrder
            : TutorialSortingOrder + 1;
        handCanvas.overrideSorting = true;
        handCanvas.sortingLayerID = targetCanvas != null
            ? targetCanvas.sortingLayerID
            : TutorialSortingLayerId;
        handCanvas.sortingOrder = Mathf.Min(short.MaxValue, targetOrder + HandSortingOffset);


        hand.SetAsLastSibling();
    }

    private void RestoreTargetSorting()
    {
        if (handCanvas != null)
        {
            if (handCanvasAdded) Destroy(handCanvas);
            else
            {
                handCanvas.overrideSorting = handPreviousOverrideSorting;
                handCanvas.sortingLayerID = handPreviousSortingLayerId;
                handCanvas.sortingOrder = handPreviousSortingOrder;
            }
        }

        if (targetRaycasterAdded && targetRaycaster != null) Destroy(targetRaycaster);

        if (targetCanvas != null)
        {
            if (targetCanvasAdded) Destroy(targetCanvas);
            else
            {
                targetCanvas.overrideSorting = targetPreviousOverrideSorting;
                targetCanvas.sortingLayerID = targetPreviousSortingLayerId;
                targetCanvas.sortingOrder = targetPreviousSortingOrder;
            }
        }

        targetCanvas = null;
        targetRaycaster = null;
        targetCanvasAdded = false;
        targetRaycasterAdded = false;
        handCanvas = null;
        handCanvasAdded = false;
    }

    private int TutorialSortingOrder
    {
        get => TutorialCanvas != null ? TutorialCanvas.sortingOrder : 1040;
    }

    private int TutorialSortingLayerId =>
        TutorialCanvas != null ? TutorialCanvas.sortingLayerID : 0;

    private Canvas TutorialCanvas =>
        tutorialRoot != null ? tutorialRoot.GetComponent<Canvas>() : null;

#if UNITY_EDITOR
    [ContextMenu("DEBUG: Reset tray tutorial")]
    private void DebugResetTutorial() => ClearShown();
#endif
}
