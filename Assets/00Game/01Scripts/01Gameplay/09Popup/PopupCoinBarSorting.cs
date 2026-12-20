using UnityEngine;


public class PopupCoinBarSorting : MonoBehaviour
{
    [SerializeField] private Canvas popupCanvas;
    [SerializeField] private RectTransform coinBarOverride;
    [SerializeField] private int sortingOffset = 1;

    private Canvas coinBarCanvas;
    private bool previousCanvasEnabled;
    private bool previousOverrideSorting;
    private int previousSortingLayerId;
    private int previousSortingOrder;

    private void OnEnable()
    {
        RaiseCoinBar();
    }

    private void OnDisable()
    {
        RestoreCoinBar();
    }

    private void RaiseCoinBar()
    {
        if (coinBarCanvas != null) return;
        if (popupCanvas == null) popupCanvas = GetComponentInParent<Canvas>();

        var coinBar = coinBarOverride != null ? coinBarOverride : FindActiveCoinBar();
        if (popupCanvas == null || coinBar == null) return;

        coinBarCanvas = coinBar.GetComponent<Canvas>();
        if (coinBarCanvas == null)
        {
            Debug.LogError("PopupCoinBarSorting: active Coin bar is missing its prebuilt Canvas.", coinBar);
            return;
        }

        previousCanvasEnabled = coinBarCanvas.enabled;
        previousOverrideSorting = coinBarCanvas.overrideSorting;
        previousSortingLayerId = coinBarCanvas.sortingLayerID;
        previousSortingOrder = coinBarCanvas.sortingOrder;

        coinBarCanvas.enabled = true;
        coinBarCanvas.overrideSorting = true;
        coinBarCanvas.sortingLayerID = popupCanvas.sortingLayerID;
        coinBarCanvas.sortingOrder = popupCanvas.sortingOrder + sortingOffset;
    }

    private RectTransform FindActiveCoinBar()
    {
        foreach (var coinUi in CoinUI.Active)
        {
            if (coinUi == null || coinUi.transform.root == transform.root) continue;

            var candidate = coinUi.transform.parent as RectTransform;
            if (candidate != null && candidate.name == "Coin") return candidate;
        }

        return null;
    }

    private void RestoreCoinBar()
    {
        if (coinBarCanvas == null) return;

        coinBarCanvas.enabled = previousCanvasEnabled;
        coinBarCanvas.overrideSorting = previousOverrideSorting;
        coinBarCanvas.sortingLayerID = previousSortingLayerId;
        coinBarCanvas.sortingOrder = previousSortingOrder;

        coinBarCanvas = null;
    }
}
