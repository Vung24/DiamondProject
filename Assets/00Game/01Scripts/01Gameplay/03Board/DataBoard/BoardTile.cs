using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(fileName = "BoardTile", menuName = "Diamond/Board Tile")]
public class BoardTile : Tile
{
    [SerializeField] private ColorState acceptedColorState = ColorState.None;
    public ColorState AcceptedColorState => acceptedColorState;

}
