using UnityEngine;
using System;

namespace DongA.GameDatas
{
    public interface IFrameData
    {
        string FrameName { get; }
        string FrameNameID { get; }
        // Sprite FrameSprite { get; }
        Sprite FrameNoBackgroundSprite { get; }
        bool IsNew { get; }
    }
    [Serializable]
    public class FrameData : IFrameData
    {
        public string frameName;
        public string frameNameID;
        // public Sprite frameSprite;
        public Sprite frameNoBackgroundSprite;
        public bool isNew;

        public string FrameName => frameName;
        public string FrameNameID => frameNameID;
        // public Sprite FrameSprite => frameSprite;
        public Sprite FrameNoBackgroundSprite => frameNoBackgroundSprite;
        public bool IsNew => isNew;
    }
}
