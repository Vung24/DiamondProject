    using UnityEngine;
using System.Collections.Generic;
using DongA.GameDatas;

namespace DongA.GameDatas
{
    [CreateAssetMenu(fileName = "AllFrameDataSO", menuName = "GameDatas/AllFrameDataSO")]
    public class AllFrameDataSO : ScriptableObject
    {
        [SerializeField] private List<FrameData> allFrameDataList;

        public List<FrameData> FrameDatas => allFrameDataList;
    }
}
