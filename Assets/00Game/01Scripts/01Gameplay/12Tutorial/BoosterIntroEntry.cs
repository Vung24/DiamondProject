using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;



[Serializable]
public class BoosterIntroEntry
{
    [FormerlySerializedAs("type")]
    [SerializeField] private BoostType type;

    [Header("Nội dung")]
    [FormerlySerializedAs("icon")]
    [SerializeField] private Sprite icon;
    [FormerlySerializedAs("title")]
    [SerializeField] private string title;
    [FormerlySerializedAs("description")]
    [SerializeField, TextArea] private string description;

    [Header("Scene refs")]
    [FormerlySerializedAs("boosterButton")]
    [SerializeField] private Button boosterButton;

    [Header("Chờ người chơi (vd Vacuum)")]
    [FormerlySerializedAs("waitForTrayFill")]
    [SerializeField] private bool waitForTrayFill;
    [FormerlySerializedAs("trayFillThreshold")]
    [SerializeField] private int trayFillThreshold = 2;
    [FormerlySerializedAs("fallbackSeconds")]
    [SerializeField] private float fallbackSeconds = 25f;

    public BoostType Type => type;
    public Sprite Icon => icon;
    public string Title => title;
    public string Description => description;
    public Button BoosterButton
    {
        get => boosterButton;
        set => boosterButton = value;
    }
    public bool WaitForTrayFill => waitForTrayFill;
    public int TrayFillThreshold => trayFillThreshold;
    public float FallbackSeconds => fallbackSeconds;


}
