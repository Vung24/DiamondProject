using UnityEngine;

namespace DongA.GameDatas
{
    [CreateAssetMenu(fileName = "AvatarItemUIThemeSO", menuName = "GameDatas/AvatarItemUIThemeSO")]
    public class AvatarItemUIThemeSO : ScriptableObject
    {
        public AvatarItemUITheme avatarItemUITheme;
    }
    [System.Serializable]
    public class AvatarItemUITheme
    {
        public Sprite[] avatarBackgroundSprites; // [0] = locked (not owned), [1] = unlocked (owned)
        public Sprite[] buttonSprites; // 0: Ads - Use, 1: Buy, 2: Using
    }
}
