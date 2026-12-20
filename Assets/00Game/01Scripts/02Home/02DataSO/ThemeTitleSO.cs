using System.Collections.Generic;
using UnityEngine;

namespace DongA.GameDatas
{
    [CreateAssetMenu(fileName = "ThemeTitleSO", menuName = "GameDatas/ThemeTitleSO")]
    public sealed class ThemeTitleSO : ScriptableObject
    {
        [Tooltip("Title ribbon sprites in topic order. The list repeats when there are more topics than sprites.")]
        [SerializeField] private List<Sprite> titleSprites = new List<Sprite>();

        [Tooltip("Text outline colors matching titleSprites by index. The list repeats when there are more topics than colors.")]
        [SerializeField] private List<Color> outlineColors = new List<Color>();

        public IReadOnlyList<Sprite> TitleSprites => titleSprites;
        public IReadOnlyList<Color> OutlineColors => outlineColors;

        public Sprite GetTitleSprite(int topicIndex)
        {
            if (topicIndex < 0 || titleSprites == null || titleSprites.Count == 0)
                return null;

            return titleSprites[topicIndex % titleSprites.Count];
        }

        public Color GetOutlineColor(int topicIndex)
        {
            if (topicIndex < 0 || outlineColors == null || outlineColors.Count == 0)
                return Color.white;

            return outlineColors[topicIndex % outlineColors.Count];
        }
    }
}
