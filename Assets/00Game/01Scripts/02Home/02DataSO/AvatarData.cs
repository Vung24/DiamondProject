using UnityEngine;
using System;

namespace DongA.GameDatas
{
    public interface IAvatarData
    {
        string AvatarName { get; }
        string AvatarNameID { get; }
        Transform AvatarTransform { get; }
        AvatarType AvatarType { get; }
        Sprite AvatarSprite { get; }
        Sprite FrameDefaultSprite { get; }
        bool IsNew { get; }
    }
    [Serializable]
    public class AvatarData : IAvatarData
    {
        public string avatarName;
        public string avatarNameID;
        [HideInInspector] public Transform avatarTransform; // runtime only
        public AvatarType avatarType;
        public Sprite avatarSprite;
        public Sprite frameDefaultSprite;
        public bool isNew;

        public string AvatarName => avatarName;
        public string AvatarNameID => avatarNameID;
        public Transform AvatarTransform => avatarTransform;
        public AvatarType AvatarType => avatarType;
        public Sprite AvatarSprite => avatarSprite;
        public Sprite FrameDefaultSprite => frameDefaultSprite;
        public bool IsNew => isNew;
    }
    public enum AvatarType
    {
        Ads,
        Common,
        Legendary,
    }
}
