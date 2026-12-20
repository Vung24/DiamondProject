using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class TutorialController : MonoBehaviour
{
    public enum StepKind { SelectBoardGroup, SelectTray, PlaceOnTray, PlaceOnBoard }

    [Serializable]
    public class Step
    {
        [TextArea] public string text;
        public StepKind kind;
        public int color;
    }

    [Header("Trigger")]
    [SerializeField] private string tutorialLevelName = "level_01_Tutorial";

    [Header("Refs")]
    [SerializeField] private Board board;
    [SerializeField] private Camera gameCamera;
    [SerializeField] private GameObject root;
    [SerializeField] private TextMeshProUGUI instructionText;
    [SerializeField] private RectTransform handCursor;
    [SerializeField] private RectTransform trayTarget;
    [Tooltip("Tinh chỉnh nhỏ để ngón trỏ trúng item (đã tự dịch tay xuống nửa chiều cao).")]
    [SerializeField] private Vector2 handTipOffset = Vector2.zero;

    [Header("Steps")]
    [SerializeField] private List<Step> steps = new List<Step>();

    private void OnEnable() => GameEvents.OnLevelStarted += HandleLevelStarted;
    private void OnDisable() => GameEvents.OnLevelStarted -= HandleLevelStarted;

    private void Awake()
    {
        if (root != null) root.SetActive(false);
        if (handCursor != null)
            TutorialUiSpace.DisableRaycasts(handCursor);
    }

    private void HandleLevelStarted(string levelName)
    {
        if (board == null || steps.Count == 0) return;
        if (!string.Equals(levelName, tutorialLevelName, StringComparison.OrdinalIgnoreCase)) return;
        if (IsShown()) return;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        if (root != null) root.SetActive(true);
        foreach (var step in steps)
            yield return RunStep(step);
        MarkShown();
        Hide();
    }


    private string ShownKey => "GameplayTutorialShown_" + tutorialLevelName;
    private bool IsShown() => PlayerPrefs.GetInt(ShownKey, 0) == 1;
    private void MarkShown() { PlayerPrefs.SetInt(ShownKey, 1); PlayerPrefs.Save(); }

#if UNITY_EDITOR
    [ContextMenu("DEBUG: Reset tutorial")]
    private void DebugResetTutorial() { PlayerPrefs.DeleteKey(ShownKey); PlayerPrefs.Save(); }
#endif

    private IEnumerator RunStep(Step step)
    {
        if (instructionText != null) instructionText.text = step.text;
        var color = (ColorState)step.color;


        if (handCursor != null)
        {
            TutorialHand.StopTap(handCursor);
            handCursor.gameObject.SetActive(false);
        }
        while (InteractionLock.IsLocked) yield return null;

        var trayBase = board.TrayItemCount;
        var correctBase = board.CountCorrectCells();


        yield return RunPointAndTap(step, color, trayBase, correctBase);

        yield return new WaitForSeconds(0.15f);
    }

    private IEnumerator RunPointAndTap(Step step, ColorState color, int trayBase, int correctBase)
    {
        if (handCursor != null)
        {
            handCursor.gameObject.SetActive(true);
            TutorialHand.PlayTap(handCursor);
        }
        while (!IsDone(step, color, trayBase, correctBase))
        {
            UpdateHand(step, color);
            yield return null;
        }
    }

    private bool IsDone(Step step, ColorState color, int trayBase, int correctBase)
    {
        switch (step.kind)
        {
            case StepKind.SelectBoardGroup:
            case StepKind.SelectTray:
                return board.SelectedColor == color;
            case StepKind.PlaceOnTray:
                return board.TrayItemCount > trayBase;
            case StepKind.PlaceOnBoard:
                return board.CountCorrectCells() > correctBase;
        }
        return true;
    }


    private void UpdateHand(Step step, ColorState color)
    {
        if (handCursor == null) return;

        var world = Vector3.zero;
        var useWorld = false;
        var useTray = false;

        switch (step.kind)
        {
            case StepKind.SelectBoardGroup:
                useWorld = board.TryGetSelectableGroupCenter(color, out world);
                break;
            case StepKind.PlaceOnBoard:
                useWorld = board.TryGetEmptyTargetRegionCenter(color, out world);
                break;
            default:
                useTray = trayTarget != null;
                break;
        }

        if (useWorld)
            PlaceHand(WorldToScreen(world));
        else if (useTray)
            PlaceHand(TutorialUiSpace.RectToScreen(trayTarget));
    }



    private void PlaceHand(Vector3 screenPos)
    {
        TutorialUiSpace.PlaceAtScreen(handCursor, screenPos);
        handCursor.anchoredPosition += new Vector2(0f, -handCursor.rect.height * 0.5f) + handTipOffset;
    }

    private Vector3 WorldToScreen(Vector3 world)
    {
        var cam = gameCamera != null ? gameCamera : Camera.main;
        return cam != null ? cam.WorldToScreenPoint(world) : world;
    }

    private void Hide()
    {
        if (handCursor != null) { TutorialHand.StopTap(handCursor); handCursor.gameObject.SetActive(false); }
        if (root != null) root.SetActive(false);
    }
}
