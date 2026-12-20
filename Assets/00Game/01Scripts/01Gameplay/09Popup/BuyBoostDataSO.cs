using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[Serializable]
public class BuyBoostData
{
    [FormerlySerializedAs("boostType")]
    [SerializeField] private BoostType type;
    [FormerlySerializedAs("titleSprite")]
    [SerializeField] private Sprite titleSprite;
    [FormerlySerializedAs("description")]
    [SerializeField, TextArea(2, 4)] private string description;
    [FormerlySerializedAs("icon")]
    [SerializeField] private Sprite icon;
    [FormerlySerializedAs("rewardQuantity")]
    [SerializeField, Min(1)] private int rewardQuantity = 1;
    [FormerlySerializedAs("rewardedPlacement")]
    [SerializeField] private string rewardedAdPlacement;
    [FormerlySerializedAs("rewardedLabel")]
    [SerializeField] private string rewardedAdLabel = "Free";

    public BoostType Type => type;
    public Sprite TitleSprite => titleSprite;
    public string Description => description;
    public Sprite Icon => icon;
    public int RewardQuantity => rewardQuantity;
    public string RewardedAdPlacement => rewardedAdPlacement;
    public string RewardedAdLabel => rewardedAdLabel;
}

[CreateAssetMenu(fileName = "BuyBoostDataSO", menuName = "Diamond Puzzle/Boost/Buy Boost Data")]
public class BuyBoostDataSO : ScriptableObject
{
    [FormerlySerializedAs("boosts")]
    [SerializeField] private List<BuyBoostData> boostEntries = new List<BuyBoostData>();

    public IReadOnlyList<BuyBoostData> Boosts => boostEntries;

    public bool TryGetBoostData(BoostType boostType, out BuyBoostData boostData)
    {
        for (int i = 0; i < boostEntries.Count; i++)
        {
            if (boostEntries[i] != null && boostEntries[i].Type == boostType)
            {
                boostData = boostEntries[i];
                return true;
            }
        }

        boostData = null;
        return false;
    }
}
