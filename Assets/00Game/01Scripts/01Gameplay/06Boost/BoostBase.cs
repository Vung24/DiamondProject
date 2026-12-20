using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public abstract class BoostBase : MonoBehaviour
{
    [Header("Icon")]
    [SerializeField] private GameObject boostIcon;

    [Header("Locked (chua du level)")]
    [FormerlySerializedAs("lockOverlay")]
    [SerializeField] private GameObject lockGroup;
    [SerializeField] private TextMeshProUGUI unlockLevelText;

    [Header("Unlocked, con so luong")]
    [SerializeField] private GameObject countGroup;
    [SerializeField] private TextMeshProUGUI countText;

    [Header("Unlocked, het so luong")]
    [SerializeField] private GameObject priceGroup;
    [SerializeField] private Button buyButton;

    private bool tutorialIconHidden;

    public abstract BoostType Type { get; }
    public event Action<BoostType> BuyRequested;
    public RectTransform TutorialIconRect => boostIcon != null
        ? boostIcon.transform as RectTransform
        : null;

    public bool IsUnlocked => GamePrefs.Level >= BoostUnlockConfig.GetUnlockLevel(Type);

    protected virtual void Awake()
    {
        BindBuyButton();
        RefreshVisualState();
    }

    protected virtual void OnDestroy()
    {
        UnbindBuyButton();
    }

    private void OnEnable()
    {
        GameEvents.OnRemoteConfigLoaded += RefreshVisualState;
        BindBuyButton();
        RefreshState();
    }

    protected virtual void OnDisable()
    {
        GameEvents.OnRemoteConfigLoaded -= RefreshVisualState;
        UnbindBuyButton();
    }

    private void BindBuyButton()
    {
        if (buyButton == null && priceGroup != null)
            buyButton = priceGroup.GetComponentInChildren<Button>(true);
        if (buyButton == null) return;

        buyButton.onClick.RemoveListener(BuyOne);
        buyButton.onClick.AddListener(BuyOne);
    }

    private void UnbindBuyButton()
    {
        if (buyButton != null) buyButton.onClick.RemoveListener(BuyOne);
    }

    public void BuyOne()
    {
        if (!IsUnlocked || BoosterUnlockManager.TutorialActive) return;
        if (InteractionLock.IsLocked) return;
        if (BoostInventory.CanUse(Type))
        {
            RefreshVisualState();
            return;
        }

        if (BuyRequested != null)
        {
            BuyRequested.Invoke(Type);
            return;
        }

        if (!BoostInventory.Buy(Type, 1, "boost_button", Type.ToString()))
        {
            GameEvents.RaiseInsufficientCoins();
            return;
        }

        RefreshState();
    }

    public void Activate()
    {
        var allowedInTutorial = BoosterUnlockManager.IsBoosterAllowed(Type);
        if (BoosterUnlockManager.TutorialActive && !allowedInTutorial) return;
        if (!IsUnlocked && !allowedInTutorial) return;
        if (InteractionLock.IsLocked) return;
        if (!allowedInTutorial && !BoostInventory.CanUse(Type)) return;

        GameEvents.RaiseBoosterPressed(Type);
        if (Apply())
            CompleteSuccessfulUse("boost_button");

        RefreshState();
    }

    protected abstract bool Apply();

    protected void CompleteSuccessfulUse(string source)
    {
        if (!BoosterUnlockManager.IsBoosterAllowed(Type))
            BoostInventory.Use(Type, source, Type.ToString());

        GameEvents.RaiseBoosterUsed(Type);
        GameEvents.RaisePlayerStarted();
        RefreshVisualState();
    }

    public void RefreshVisualState()
    {
        RefreshState();
    }

    public void SetTutorialIconHidden(bool hidden)
    {
        tutorialIconHidden = hidden;
        ResetTutorialIconFade();
        RefreshVisualState();
    }

    public void RevealTutorialIcon(float duration)
    {
        tutorialIconHidden = false;
        RefreshVisualState();
        if (boostIcon == null || !boostIcon.activeInHierarchy) return;

        var fade = boostIcon.GetComponent<CanvasGroup>();
        if (fade == null)
        {
            Debug.LogError("BoostBase: boostIcon is missing its prebuilt CanvasGroup.", boostIcon);
            return;
        }
        fade.DOKill();
        fade.alpha = 0f;
        fade.DOFade(1f, Mathf.Max(0.05f, duration)).SetEase(Ease.OutCubic);
    }

    private void ResetTutorialIconFade()
    {
        if (boostIcon == null) return;
        var fade = boostIcon.GetComponent<CanvasGroup>();
        if (fade == null) return;
        fade.DOKill();
        fade.alpha = 1f;
    }

    private void RefreshState()
    {
        var unlocked = IsUnlocked;
        var count = BoostInventory.GetCount(Type);
        var hasCount = count > 0;

        SetActive(lockGroup, !unlocked);
        SetActive(boostIcon, unlocked && !tutorialIconHidden);
        SetActive(CountObject(), unlocked && hasCount);
        SetActive(priceGroup, unlocked && !hasCount);
        if (buyButton != null) buyButton.interactable = unlocked && !hasCount;

        if (!unlocked && unlockLevelText != null)
            unlockLevelText.text = "Level " + BoostUnlockConfig.GetUnlockLevel(Type);
        if (unlocked && hasCount && countText != null)
            countText.text = count.ToString();
    }

    private GameObject CountObject()
        => countGroup != null ? countGroup : (countText != null ? countText.gameObject : null);

    private static void SetActive(GameObject go, bool on)
    {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
