using UnityEngine;
using System.Collections.Generic;
using DongA.GameDatas;

namespace DongA.GameDatas
{
    [CreateAssetMenu(fileName = "AllAvatarDataSO", menuName = "GameDatas/AllAvatarDataSO")]
    public class AllAvatarDataSO : ScriptableObject
    {
        [SerializeField] private List<AvatarData> allAvatarDataList;

        public List<AvatarData> AvatarDatas => allAvatarDataList;
    }
}
