using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;




[RequireComponent(typeof(CanvasGroup))]
public abstract class PopupBase : MonoBehaviour
{
    [SerializeField] private GameObject root;
    [SerializeField] protected RectTransform panel;
    [SerializeField] protected CanvasGroup canvasGroup;
    [SerializeField] protected Button closeButton;

    [Header("Anim")]
    [SerializeField] private float fadeDuration = 0.2f;
    [SerializeField] private float panelInDuration = 0.3f;
    [SerializeField] private float panelFromScale = 0.7f;
    [SerializeField] private Ease panelInEase = Ease.OutBack;

    [Header("Drop & Pull Up Anim Option")]
    [SerializeField] protected bool useDropAnimation = false;
    [SerializeField] private float dropOffsetY = 1600f;
    [SerializeField] private float dropDuration = 0.75f;
    [SerializeField] private float pullUpDuration = 0.4f;
    [SerializeField] private Ease pullUpEase = Ease.InBack;

    private Vector2 _initialPanelPos;
    private bool _hasInitialPanelPos;

    public bool IsShown { get; private set; }
    public event Action OnClosed;


    private static int openCount;
    public static bool AnyOpen => openCount > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => openCount = 0;

    private GameObject Root => root != null ? root : gameObject;

    protected virtual void Awake()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        EnsureRaycastBlocker();
        if (closeButton != null) closeButton.onClick.AddListener(OnCloseClicked);

        if (panel != null)
        {
            _initialPanelPos = panel.anchoredPosition;
            _hasInitialPanelPos = true;
        }



        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }

    private void EnsureRaycastBlocker()
    {
        var blocker = new GameObject("RaycastBlocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        blocker.transform.SetParent(transform, false);
        blocker.transform.SetAsFirstSibling();

        var rect = (RectTransform)blocker.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = blocker.GetComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = true;
    }

    protected virtual void OnDestroy()
    {


        if (IsShown)
        {
            IsShown = false;
            openCount = Mathf.Max(0, openCount - 1);
        }
        if (closeButton != null) closeButton.onClick.RemoveListener(OnCloseClicked);
        KillTweens();
    }


    protected virtual void OnCloseClicked() => Hide();

    public virtual void Show()
    {
        if (!IsShown)
        {
            openCount++;
            AnalyticsNavigation.Popup(gameObject.name, SceneManager.GetActiveScene().name);
        }

        IsShown = true;
        KillTweens();
        Root.SetActive(true);

        if (useDropAnimation)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }
        else
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
            canvasGroup.DOFade(1f, fadeDuration).SetUpdate(true);
        }

        if (panel != null)
        {
            if (useDropAnimation && _hasInitialPanelPos)
            {
                panel.anchoredPosition = new Vector2(_initialPanelPos.x, _initialPanelPos.y + dropOffsetY);
                panel.localScale = Vector3.one;



                var seq = DOTween.Sequence();
                seq.Append(panel.DOAnchorPos(
                    new Vector2(_initialPanelPos.x, _initialPanelPos.y - 32f),
                    dropDuration * 0.82f).SetEase(Ease.OutCubic));
                seq.Append(panel.DOAnchorPos(_initialPanelPos, dropDuration * 0.18f).SetEase(Ease.InOutSine));
                seq.SetTarget(panel).SetUpdate(true);
            }
            else
            {
                panel.localScale = Vector3.one * panelFromScale;
                panel.DOScale(1f, panelInDuration).SetEase(panelInEase).SetUpdate(true);
            }
        }

        OnShown();
    }

    public virtual void Hide()
    {
        if (!IsShown) return;
        IsShown = false;
        openCount = Mathf.Max(0, openCount - 1);
        KillTweens();
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = false;

        if (panel != null && useDropAnimation && _hasInitialPanelPos)
        {
            canvasGroup.DOFade(0f, pullUpDuration).SetUpdate(true);
            panel.DOAnchorPos(new Vector2(_initialPanelPos.x, _initialPanelPos.y + dropOffsetY), pullUpDuration)
                 .SetEase(pullUpEase)
                 .SetUpdate(true)
                 .OnComplete(CompleteHide);
        }
        else
        {
            canvasGroup.DOFade(0f, fadeDuration).SetUpdate(true).OnComplete(CompleteHide);
        }
    }

    private void CompleteHide()
    {
        canvasGroup.blocksRaycasts = false;
        Root.SetActive(false);
        OnHidden();
        OnClosed?.Invoke();
    }

    private void KillTweens()
    {
        if (canvasGroup != null) canvasGroup.DOKill();
        if (panel != null) panel.DOKill();
    }


    protected virtual void OnShown() { }
    protected virtual void OnHidden() { }
}
