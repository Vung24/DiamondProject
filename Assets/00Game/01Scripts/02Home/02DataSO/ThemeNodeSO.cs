using UnityEngine;
using System.Collections.Generic;

namespace DongA.GameDatas
{
    [CreateAssetMenu(fileName = "ThemeNodeSO", menuName = "GameDatas/ThemeNodeSO")]
    public class ThemeNodeSO : ScriptableObject
    {
        [SerializeField] private List<ThemeNodeUI> allThemeNodeList;
        public List<ThemeNodeUI> ThemeNodes => allThemeNodeList;


        public ThemeNodeUI GetTheme(LevelDifficulty difficulty)
        {
            if (allThemeNodeList == null) return null;

            for (var i = 0; i < allThemeNodeList.Count; i++)
            {
                var theme = allThemeNodeList[i];
                if (theme != null && theme.difficultyLevel == difficulty)
                    return theme;
            }

            return null;
        }
    }
    [System.Serializable]
    public class ThemeNodeUI
    {
        public LevelDifficulty difficultyLevel;
        public Sprite backgroundNodeSprites; 
        public Sprite buttonPlaySprites;
        public Color color;
        public Color textColor;
    }
}
