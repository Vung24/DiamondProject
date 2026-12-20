using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
[CreateAssetMenu(fileName = "AllBoardTile", menuName = "Diamond/All Board Tile")]
public class AllBoardTile : ScriptableObject
{
    [SerializeField] private List<BoardTile> allBoardTileList;
    public List<BoardTile> AllBoardTileList => allBoardTileList;
}
