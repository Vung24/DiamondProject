using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BoosterUnlockManager : MonoBehaviour
{
    public static bool TutorialActive => BoosterTutorialSession.IsActive;

    public static bool IsBoosterAllowed(BoostType type) => BoosterTutorialSession.IsBoosterAllowed(type);


    public static bool AllowBoardInput => BoosterTutorialSession.AllowBoardInput;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState() => BoosterTutorialSession.Reset();

    [Header("Refs chung")]
    [SerializeField] private GameUIManager gameUI;
    [SerializeField] private BoostManager boostManager;
    [SerializeField] private CanvasGroup dimOverlay;
    [SerializeField] private Tray tray;
    [SerializeField] private bool dimDuringGuide = true;

    [Header("Intro (popup giữa màn)")]
    [SerializeField] private BuyBoostDataSO buyBoostData;
    [SerializeField] private GameObject introRoot;
    [SerializeField] private GameObject introTitle;
    [SerializeField] private Image introIcon;
    [SerializeField] private TextMeshProUGUI introDescriptionText;
    [SerializeField] private Transform introGlow;
    [SerializeField] private Button tapToClaimButton;

    [Header("Guide (hướng dẫn)")]
    [SerializeField] private GameObject guideRoot;
    [SerializeField] private GameObject tooltipBubble;
    [SerializeField] private TextMeshProUGUI tooltipText;
    [SerializeField] private RectTransform handCursor;
    [SerializeField] private Vector2 handOffset = new Vector2(0f, -90f);
    [SerializeField] private Vector2 boostFocusPadding = Vector2.zero;

    [Header("Tuning")]
    [SerializeField] private float dimAlpha = 0.8f;
    [SerializeField] private float dimFade = 0.25f;
    [SerializeField] private float iconPopDuration = 0.5f;
    [SerializeField] private float iconIdleZoomScale = 1.1f;
    [SerializeField] private float iconIdleZoomDuration = 0.8f;
    [SerializeField] private float iconMoveDuration = 0.7f;
    [SerializeField] private float iconFlightArcHeight = 70f;
    [SerializeField] private float iconArriveScale = 0.55f;
    [SerializeField] private float iconAbsorbDuration = 0.32f;

    [Header("Tutorial FX")]
    [SerializeField] private Transform claimImpactFx;
    [SerializeField] private float claimImpactLife = 1f;
    [SerializeField] private float claimImpactPause = 0.5f;
    [SerializeField] private Transform arriveBlowFx;
    [SerializeField] private float arriveBlowLife = 1f;

    [Header("Boosters")]
    [SerializeField] private List<BoosterIntroEntry> entries = new List<BoosterIntroEntry>();

    private bool waitingGuide;
    private BoostType waitingGuideType;
    private Vector2 iconHomePos;
    private BoostBase hiddenTargetBoost;
    private Coroutine claimImpactHideRoutine;
    private Coroutine arriveBlowHideRoutine;

    private void Awake()
    {
        ResolveRuntimeReferences();
        RefreshBoosterButtonReferences();
        if (introRoot != null && (introTitle == null || introDescriptionText == null))
        {
            for (var i = 0; i < introRoot.transform.childCount; i++)
            {
                var child = introRoot.transform.GetChild(i);
                if (introTitle == null && child.name == "Title") introTitle = child.gameObject;
                else if (introDescriptionText == null && child.name == "DescriptionText")
                    introDescriptionText = child.GetComponent<TextMeshProUGUI>();
            }
        }
        if (introIcon != null) iconHomePos = introIcon.rectTransform.anchoredPosition;
        DisableGuideVisualRaycasts();
        HideAllTutorialVisuals();
    }

    private void OnDisable()
    {
        GameEvents.OnBoosterPressed -= HandleGuidedBoosterPressed;
        GameEvents.OnBoosterUsed -= HandleGuidedBoosterUsed;
        BoosterTutorialSession.End();
        ShowTargetBoosterIcon();
    }

    private IEnumerator Start()
    {
        _ = RemoteConfig.instanceSafe;
        yield return null;
        RefreshBoosterButtonReferences();
        ClearPrematureTutorialFlags();
        var entry = FindPendingEntryForCurrentLevel();
        if (entry != null)
        {
            while (CanvasLevelHard.BlocksBoosterTutorial)
                yield return null;
            yield return RunBoosterUnlockTutorial(entry);
        }
    }


    private BoosterIntroEntry FindPendingEntryForCurrentLevel()
    {
        var level = GamePrefs.Level;
        foreach (var entry in entries)
        {
            if (entry == null || BoosterTutorialProgress.HasBeenShown(entry.Type)) continue;
            if (BoostUnlockConfig.GetUnlockLevel(entry.Type) == level) return entry;
        }
        return null;
    }

    private IEnumerator RunBoosterUnlockTutorial(BoosterIntroEntry entry, bool persist = true)
    {
        BoosterTutorialSession.Begin();
        HideTargetBoosterIcon(entry);
        if (gameUI != null) gameUI.StopCountdown();

        yield return ShowIntroPhase(entry);
        yield return WaitForClaimTap();
        yield return PlayClaimImpactPhase();

        yield return PlayIconFlyToBooster(entry);
        HideIntroPhase();

        if (entry.WaitForTrayFill)
            yield return WaitForRequiredTrayFill(entry);
        else
            GameEvents.RaiseBoosterDemoPrepare(entry.Type);

        ShowGuidePhase(entry);
        yield return WaitForGuidedBoosterUse(entry);

        HideGuidePhase();
        GameEvents.RaiseBoosterUnlocked(entry.Type);

        if (persist) BoosterTutorialProgress.MarkAsShown(entry.Type);
        CompleteTutorial();
    }

    private IEnumerator ShowIntroPhase(BoosterIntroEntry entry)
    {
        if (tapToClaimButton != null) tapToClaimButton.gameObject.SetActive(true);

        if (dimOverlay != null)
        {
            dimOverlay.DOKill();
            dimOverlay.gameObject.SetActive(true);
            dimOverlay.blocksRaycasts = true;
            dimOverlay.alpha = 0f;
            dimOverlay.DOFade(dimAlpha, dimFade);
        }
        if (introRoot != null) introRoot.SetActive(true);
        ApplyIntroTitle(entry);
        if (introDescriptionText != null)
        {
            introDescriptionText.text = entry.Description;
            introDescriptionText.gameObject.SetActive(true);
        }
        if (introIcon != null)
        {
            introIcon.sprite = entry.Icon;
            introIcon.SetNativeSize();
            int maxSize = 350;
            if (introIcon.rectTransform.sizeDelta.x > maxSize || introIcon.rectTransform.sizeDelta.y > maxSize)
            {
                var scale = Mathf.Min(maxSize / introIcon.rectTransform.sizeDelta.x, maxSize / introIcon.rectTransform.sizeDelta.y);
                introIcon.rectTransform.sizeDelta *= scale;
            }
            introIcon.transform.localPosition = Vector3.zero;
            introIcon.transform.localRotation = Quaternion.identity;
            introIcon.rectTransform.anchoredPosition = iconHomePos;
            introIcon.transform.localScale = Vector3.zero;
            var iconColor = introIcon.color;
            iconColor.a = 1f;
            introIcon.color = iconColor;
            introIcon.transform.DOScale(1f, iconPopDuration).SetEase(Ease.OutBack);
            if (iconIdleZoomScale > 1f)
                introIcon.transform.DOScale(iconIdleZoomScale, iconIdleZoomDuration)
                         .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetDelay(iconPopDuration);
        }
        if (introGlow != null)
        {
            introGlow.gameObject.SetActive(true);
            introGlow.DOKill();
            introGlow.DORotate(new Vector3(0f, 0f, 360f), 6f, RotateMode.FastBeyond360)
                     .SetLoops(-1, LoopType.Restart).SetEase(Ease.Linear);
        }
        yield return new WaitForSeconds(iconPopDuration);
    }

    private void ApplyIntroTitle(BoosterIntroEntry entry)
    {
        if (introTitle == null) return;

        var titleImage = introTitle.GetComponent<Image>();
        BuyBoostData data = null;
        var hasTitle = buyBoostData != null
            && entry != null
            && buyBoostData.TryGetBoostData(entry.Type, out data)
            && data.TitleSprite != null;

        if (titleImage != null && hasTitle)
        {
            titleImage.sprite = data.TitleSprite;
            titleImage.SetNativeSize();
        }

        introTitle.SetActive(titleImage == null || titleImage.sprite != null);
    }


    private IEnumerator WaitForClaimTap()
    {
        yield return null;
        while (!IsClaimTapPressed()) yield return null;
        if (introTitle != null) introTitle.SetActive(false);
        if (introDescriptionText != null) introDescriptionText.gameObject.SetActive(false);
        if (tapToClaimButton != null) tapToClaimButton.gameObject.SetActive(false);
    }

    private static bool IsClaimTapPressed()
    {
        if (TouchCompat.TouchCount > 0
            && TouchCompat.TryGetTouch(0, out var touch)
            && touch.Phase == TouchPhase.Began) return true;
        return Input.GetMouseButtonDown(0);
    }

    private void HideIntroPhase()
    {
        if (introGlow != null) introGlow.DOKill();
        if (introRoot != null) introRoot.SetActive(false);
    }

    private IEnumerator PlayClaimImpactPhase()
    {
        if (introGlow != null)
        {
            introGlow.DOKill();
            introGlow.gameObject.SetActive(false);
        }

        claimImpactHideRoutine = PlayTutorialEffect(
            claimImpactFx,
            introIcon != null ? introIcon.transform : null,
            claimImpactLife,
            claimImpactHideRoutine);

        var pause = Mathf.Max(0f, claimImpactPause);
        if (pause > 0f) yield return new WaitForSeconds(pause);
    }

    private IEnumerator PlayIconFlyToBooster(BoosterIntroEntry entry)
    {


        if (dimOverlay != null)
        {
            dimOverlay.blocksRaycasts = false;
            dimOverlay.DOFade(0f, dimFade);
        }

        if (introIcon == null || entry.BoosterButton == null)
        {
            ShowTargetBoosterIcon();
            yield break;
        }

        var rt = introIcon.rectTransform;
        rt.DOKill();
        var buttonRect = entry.BoosterButton.transform as RectTransform;
        var targetRect = hiddenTargetBoost != null && hiddenTargetBoost.TutorialIconRect != null
            ? hiddenTargetBoost.TutorialIconRect
            : buttonRect;
        var targetScale = ScaleToMatchTarget(rt, targetRect);
        var startScreen = TutorialUiSpace.RectToScreen(rt);
        var targetScreen = TutorialUiSpace.RectToScreen(targetRect);
        var arcScreen = Vector2.Lerp(startScreen, targetScreen, 0.5f)
            + Vector2.up * Mathf.Max(0f, iconFlightArcHeight);
        var arcPoint = TutorialUiSpace.ScreenToWorldPoint(rt, arcScreen);
        var targetWorld = TutorialUiSpace.ScreenToWorldPoint(rt, targetScreen);
        var duration = Mathf.Max(0.05f, iconMoveDuration);
        var flight = DOTween.Sequence();
        flight.Append(rt.DOPath(
                new[] { arcPoint, targetWorld },
                duration,
                PathType.CatmullRom)
            .SetEase(Ease.InOutSine));
        flight.Join(rt.DOScale(targetScale, duration).SetEase(Ease.InOutSine));
        yield return flight.WaitForCompletion();


        SpawnArrivalEffect(entry.BoosterButton.transform);
        yield return PlayIconAbsorption(entry.BoosterButton, targetScale);
    }

    private Vector3 ScaleToMatchTarget(RectTransform moving, RectTransform target)
    {
        var movingSize = TutorialUiSpace.RectToScreenSize(moving);
        var targetSize = TutorialUiSpace.RectToScreenSize(target);
        if (movingSize.x <= 0.01f || movingSize.y <= 0.01f ||
            targetSize.x <= 0.01f || targetSize.y <= 0.01f)
            return Vector3.one * iconArriveScale;

        var ratioX = targetSize.x / movingSize.x;
        var ratioY = targetSize.y / movingSize.y;
        var ratio = (ratioX + ratioY) * 0.5f;
        return moving.localScale * ratio;
    }

    private IEnumerator PlayIconAbsorption(Button targetButton, Vector3 targetScale)
    {
        if (introIcon == null || targetButton == null)
        {
            ShowTargetBoosterIcon();
            yield break;
        }

        var duration = Mathf.Max(0.05f, iconAbsorbDuration);

        introIcon.rectTransform.DOKill();
        RevealTargetBoosterIcon(duration);
        var absorb = DOTween.Sequence();
        absorb.Append(introIcon.DOFade(0f, duration).SetEase(Ease.InSine));
        absorb.Join(introIcon.rectTransform
            .DOScale(targetScale * 0.82f, duration)
            .SetEase(Ease.InCubic));
        yield return absorb.WaitForCompletion();
    }

    private void HideTargetBoosterIcon(BoosterIntroEntry entry)
    {
        ShowTargetBoosterIcon();
        if (entry == null || entry.BoosterButton == null) return;

        hiddenTargetBoost = entry.BoosterButton.GetComponent<BoostBase>();
        if (hiddenTargetBoost != null) hiddenTargetBoost.SetTutorialIconHidden(true);
    }

    private void ShowTargetBoosterIcon()
    {
        if (hiddenTargetBoost != null)
            hiddenTargetBoost.SetTutorialIconHidden(false);
        hiddenTargetBoost = null;
    }

    private void RevealTargetBoosterIcon(float duration)
    {
        if (hiddenTargetBoost != null)
            hiddenTargetBoost.RevealTutorialIcon(duration);
        hiddenTargetBoost = null;
    }


    private void SpawnArrivalEffect(Transform target)
    {
        arriveBlowHideRoutine = PlayTutorialEffect(arriveBlowFx, target, arriveBlowLife, arriveBlowHideRoutine);
    }

    private Coroutine PlayTutorialEffect(Transform effect, Transform target, float life, Coroutine currentHideRoutine)
    {
        if (effect == null || target == null) return null;
        if (currentHideRoutine != null) StopCoroutine(currentHideRoutine);

        PositionTutorialEffect(effect, target);
        RestartTutorialEffect(effect);

        if (life <= 0f) return null;
        return StartCoroutine(HideTutorialEffectAfterDelay(effect.gameObject, life));
    }

    private static void PositionTutorialEffect(Transform effect, Transform target)
    {
        if (effect == null || target == null) return;

        if (effect is RectTransform effectRect && target is RectTransform targetRect)
        {
            effectRect.position = TutorialUiSpace.TargetWorldPoint(effectRect, targetRect);
            return;
        }

        effect.position = target.position;
    }

    private static void RestartTutorialEffect(Transform effect)
    {
        if (effect == null) return;

        effect.DOKill();
        effect.gameObject.SetActive(false);
        effect.gameObject.SetActive(true);

        foreach (var ps in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }

        foreach (var animator in effect.GetComponentsInChildren<Animator>(true))
        {
            animator.Rebind();
            animator.Update(0f);
            animator.Play(0, -1, 0f);
        }
    }

    private IEnumerator HideTutorialEffectAfterDelay(GameObject effect, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (effect != null) effect.SetActive(false);
    }

    private void HideTutorialEffectImmediate(Transform effect, ref Coroutine hideRoutine)
    {
        if (hideRoutine != null)
        {
            StopCoroutine(hideRoutine);
            hideRoutine = null;
        }

        if (effect != null) effect.gameObject.SetActive(false);
    }



    private IEnumerator WaitForRequiredTrayFill(BoosterIntroEntry entry)
    {
        BoosterTutorialSession.SetBoardInputAllowed(true);
        var threshold = GetRequiredTrayFillCount(entry);
        var elapsed = 0f;
        while (GetTrayGemCount() < threshold)
        {
            if (entry.FallbackSeconds > 0f && elapsed >= entry.FallbackSeconds)
            {
                GameEvents.RaiseBoosterDemoPrepare(entry.Type);
                elapsed = 0f;
            }
            elapsed += Time.deltaTime;
            yield return null;
            threshold = GetRequiredTrayFillCount(entry);
        }
        while (InteractionLock.IsLocked) yield return null;
        BoosterTutorialSession.SetBoardInputAllowed(false);
    }

    private int GetTrayGemCount() => tray != null ? tray.OccupiedCount() : 0;

    private int GetRequiredTrayFillCount(BoosterIntroEntry entry)
    {
        var capacity = tray != null && tray.Cells != null ? tray.Cells.Count : 0;
        if (entry != null && entry.TrayFillThreshold > 0) return entry.TrayFillThreshold;
        return Mathf.Max(1, capacity);
    }

    private void ResolveRuntimeReferences()
    {
        if (gameUI == null) gameUI = GameUIManager.Current;
        if (boostManager == null) boostManager = BoostManager.Current;
        if (tray == null) tray = Tray.Current;
    }

    private void RefreshBoosterButtonReferences()
    {
        if (boostManager == null || entries == null) return;
        foreach (var entry in entries)
        {
            if (entry == null) continue;
            var runtimeButton = boostManager.GetButton(entry.Type);
            if (runtimeButton != null) entry.BoosterButton = runtimeButton;
        }
    }

    private Button _currentGuidedButton;
    private Canvas _elevatedCanvas;
    private GraphicRaycaster _elevatedRaycaster;
    private bool _createdCanvas;

    private void ShowGuidePhase(BoosterIntroEntry entry)
    {
        BoosterTutorialSession.AllowBooster(entry.Type);
        _currentGuidedButton = entry.BoosterButton;

        var useDim = dimDuringGuide && dimOverlay != null
            && entry.Type != BoostType.AddTray;
        if (useDim)
        {
            ClearDimCutout();
            dimOverlay.DOKill();
            dimOverlay.gameObject.SetActive(true);
            dimOverlay.blocksRaycasts = true;
            dimOverlay.alpha = 0f;
            dimOverlay.DOFade(dimAlpha, dimFade);

            ElevateBoosterButton(entry.BoosterButton);
        }
        if (guideRoot != null) guideRoot.SetActive(true);
        if (tooltipText != null) tooltipText.text = entry.Description;
        if (tooltipBubble != null) tooltipBubble.SetActive(true);

        if (handCursor != null && entry.BoosterButton != null)
        {
            handCursor.gameObject.SetActive(true);
            handCursor.position = TutorialUiSpace.TargetWorldPoint(
                handCursor,
                entry.BoosterButton.transform as RectTransform);
            handCursor.anchoredPosition += handOffset;
            TutorialHand.PlayTap(handCursor);
        }
    }

    private void DisableGuideVisualRaycasts()
    {
        TutorialUiSpace.DisableRaycasts(guideRoot != null ? guideRoot.transform : null);
    }

    private IEnumerator WaitForGuidedBoosterUse(BoosterIntroEntry entry)
    {
        if (entry.BoosterButton == null)
        {
            yield return new WaitForSeconds(1.5f);
            yield break;
        }
        waitingGuide = true;
        waitingGuideType = entry.Type;
        GameEvents.OnBoosterPressed += HandleGuidedBoosterPressed;
        GameEvents.OnBoosterUsed += HandleGuidedBoosterUsed;
        while (waitingGuide) yield return null;
        GameEvents.OnBoosterPressed -= HandleGuidedBoosterPressed;
        GameEvents.OnBoosterUsed -= HandleGuidedBoosterUsed;
    }

    private void HandleGuidedBoosterPressed(BoostType type)
    {
        if (type != waitingGuideType) return;

        HideGuidePhase();
    }

    private void HandleGuidedBoosterUsed(BoostType type)
    {
        if (type == waitingGuideType) waitingGuide = false;
    }

    private void HideGuidePhase()
    {
        ClearDimCutout();
        RestoreBoosterButton(_currentGuidedButton);
        _currentGuidedButton = null;

        if (dimOverlay != null)
        {
            dimOverlay.DOKill();
            dimOverlay.blocksRaycasts = false;
            dimOverlay.DOFade(0f, dimFade).OnComplete(HideDimOverlay);
        }

        HideGuidePrompt();
    }

    private void HideDimOverlay()
    {
        if (dimOverlay != null) dimOverlay.gameObject.SetActive(false);
    }

    private void HideGuidePrompt()
    {
        if (handCursor != null) { TutorialHand.StopTap(handCursor); handCursor.gameObject.SetActive(false); }
        if (tooltipBubble != null) tooltipBubble.SetActive(false);
        if (guideRoot != null) guideRoot.SetActive(false);
    }

    private Canvas _dimCanvas;

    private void ElevateBoosterButton(Button button)
    {
        if (button == null) return;

        int tutorialCanvasOrder = 1100;
        var myCanvas = GetComponentInParent<Canvas>();
        if (myCanvas != null)
        {
            tutorialCanvasOrder = myCanvas.sortingOrder;
        }

        if (dimOverlay != null)
        {
            var dimGo = dimOverlay.gameObject;
            _dimCanvas = dimGo.GetComponent<Canvas>();
            if (_dimCanvas == null)
            {
                _dimCanvas = dimGo.AddComponent<Canvas>();
            }
            _dimCanvas.overrideSorting = true;
            _dimCanvas.sortingOrder = tutorialCanvasOrder - 2;
        }

        var go = button.gameObject;
        _elevatedCanvas = go.GetComponent<Canvas>();
        if (_elevatedCanvas == null)
        {
            _elevatedCanvas = go.AddComponent<Canvas>();
            _createdCanvas = true;
        }
        else
        {
            _createdCanvas = false;
        }

        _elevatedCanvas.overrideSorting = true;
        _elevatedCanvas.sortingOrder = tutorialCanvasOrder - 1;

        _elevatedRaycaster = go.GetComponent<GraphicRaycaster>();
        if (_elevatedRaycaster == null)
        {
            _elevatedRaycaster = go.AddComponent<GraphicRaycaster>();
        }
    }

    private void RestoreBoosterButton(Button button)
    {
        if (button != null)
        {
            var go = button.gameObject;
            if (_createdCanvas)
            {
                if (_elevatedRaycaster != null) Destroy(_elevatedRaycaster);
                if (_elevatedCanvas != null) Destroy(_elevatedCanvas);
            }
            else if (_elevatedCanvas != null)
            {
                _elevatedCanvas.overrideSorting = false;
            }
        }

        if (_dimCanvas != null)
        {
            _dimCanvas.overrideSorting = false;
            _dimCanvas = null;
        }

        _elevatedCanvas = null;
        _elevatedRaycaster = null;
        _createdCanvas = false;
    }

    [SerializeField] private Image[] guideDimPieces = new Image[4];

    private void ShowDimWithBoosterCutout(Button button)
    {
        ClearDimCutout();
        if (dimOverlay == null || button == null) return;

        var overlayRoot = dimOverlay.transform.parent as RectTransform;
        var target = GetBoostCutoutTarget(button);
        if (overlayRoot == null || target == null) return;

        Canvas.ForceUpdateCanvases();
        var targetBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(overlayRoot, target);
        var rootRect = overlayRoot.rect;
        var holeMin = new Vector2(
            Mathf.Clamp(targetBounds.min.x - boostFocusPadding.x, rootRect.xMin, rootRect.xMax),
            Mathf.Clamp(targetBounds.min.y - boostFocusPadding.y, rootRect.yMin, rootRect.yMax));
        var holeMax = new Vector2(
            Mathf.Clamp(targetBounds.max.x + boostFocusPadding.x, rootRect.xMin, rootRect.xMax),
            Mathf.Clamp(targetBounds.max.y + boostFocusPadding.y, rootRect.yMin, rootRect.yMax));

        ConfigureDimPanel(0, overlayRoot,
            new Rect(rootRect.xMin, holeMax.y, rootRect.width, rootRect.yMax - holeMax.y));
        ConfigureDimPanel(1, overlayRoot,
            new Rect(rootRect.xMin, rootRect.yMin, rootRect.width, holeMin.y - rootRect.yMin));
        ConfigureDimPanel(2, overlayRoot,
            new Rect(rootRect.xMin, holeMin.y, holeMin.x - rootRect.xMin, holeMax.y - holeMin.y));
        ConfigureDimPanel(3, overlayRoot,
            new Rect(holeMax.x, holeMin.y, rootRect.xMax - holeMax.x, holeMax.y - holeMin.y));
    }

    private static RectTransform GetBoostCutoutTarget(Button button)
    {
        if (button == null) return null;

        var boost = button.GetComponent<BoostBase>();
        if (boost != null && boost.TutorialIconRect != null)
            return boost.TutorialIconRect;

        return button.transform as RectTransform;
    }

    private void ConfigureDimPanel(int index, RectTransform parent, Rect rect)
    {
        if (index < 0 || index >= guideDimPieces.Length) return;
        var image = guideDimPieces[index];
        if (image == null || rect.width <= 0f || rect.height <= 0f) return;

        var rt = image.rectTransform;
        if (rt.parent != parent) rt.SetParent(parent, false);
        rt.SetSiblingIndex(dimOverlay.transform.GetSiblingIndex() + 1);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = rect.size;
        rt.localPosition = new Vector3(rect.center.x, rect.center.y, 0f);

        image.gameObject.SetActive(true);
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;
        image.DOFade(dimAlpha, dimFade);
    }

    private void ClearDimCutout()
    {
        foreach (var piece in guideDimPieces)
        {
            if (piece == null) continue;
            piece.DOKill();
            piece.gameObject.SetActive(false);
        }
    }

    private void CompleteTutorial()
    {
        ShowTargetBoosterIcon();
        HideAllTutorialVisuals();
        if (gameUI != null) gameUI.StartCountdown();
        BoosterTutorialSession.End();
    }

    private void HideAllTutorialVisuals()
    {
        ClearDimCutout();
        RestoreBoosterButton(_currentGuidedButton);
        _currentGuidedButton = null;

        if (dimOverlay != null)
        {
            dimOverlay.DOKill();
            dimOverlay.alpha = 0f;
            dimOverlay.blocksRaycasts = false;
            dimOverlay.gameObject.SetActive(false);
        }
        HideTutorialEffectImmediate(claimImpactFx, ref claimImpactHideRoutine);
        HideTutorialEffectImmediate(arriveBlowFx, ref arriveBlowHideRoutine);
        HideIntroPhase();
        HideGuidePrompt();
    }

    private void ClearPrematureTutorialFlags()
    {
        BoosterTutorialProgress.RepairPrematureFlags(entries, GamePrefs.Level);
    }

#if UNITY_EDITOR
    [SerializeField] private int debugEntryIndex = 0;


    [ContextMenu("DEBUG: Play intro now")]
    private void DebugPlaySelectedTutorial()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[BoosterUnlock] Vào Play mode rồi right-click để chạy thử.");
            return;
        }
        if (debugEntryIndex < 0 || debugEntryIndex >= entries.Count)
        {
            Debug.LogWarning($"[BoosterUnlock] debugEntryIndex={debugEntryIndex} ngoài phạm vi entries ({entries.Count}).");
            return;
        }
        StopAllCoroutines();
        BoosterTutorialSession.Reset();
        StartCoroutine(RunBoosterUnlockTutorial(entries[debugEntryIndex], persist: false));
    }


    [ContextMenu("DEBUG: Reset all intros")]
    private void DebugResetAllTutorials()
    {
        BoosterTutorialProgress.ClearAll(entries);
    }
#endif
}
