using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DongA.GameDatas;

namespace DongA.UI
{
    public class CampaignPlayButton : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private TextMeshProUGUI _playLabel;
        [SerializeField] private TextMeshProUGUI _difficultyLabel;

        [Header("Theme")]
        [SerializeField] private ThemeNodeSO _themeNodeSO;

        private System.Action _onClick;

        public void Setup(System.Action onClick)
        {
            _onClick = onClick;
            if (_button != null)
            {
                _button.onClick.RemoveAllListeners();
                _button.onClick.AddListener(HandleClick);
            }
        }

        private void HandleClick()
        {
            AnalyticsNavigation.Button("home", "play");
            _onClick?.Invoke();
        }

        public void SetLevel(int levelNumber, LevelDifficulty difficulty = LevelDifficulty.Normal)
        {
            if (_playLabel != null)
            {
                _playLabel.text = $"LEVEL {levelNumber}";
            }

            Image buttonImage = _button != null ? _button.targetGraphic as Image : null;
            if (buttonImage == null) return;

            var theme = _themeNodeSO != null ? _themeNodeSO.GetTheme(difficulty) : null;
            if (theme == null) return;

            if (theme.buttonPlaySprites != null)
                buttonImage.sprite = theme.buttonPlaySprites;

            if (_playLabel != null)
            {
                var labelMaterial = _playLabel.fontMaterial;
                labelMaterial.SetColor(ShaderUtilities.ID_OutlineColor, theme.color);
                _playLabel.outlineColor = theme.color;
                _playLabel.UpdateMeshPadding();
                _playLabel.SetMaterialDirty();
            }

            if (_difficultyLabel != null)
            {
                _difficultyLabel.text = theme.difficultyLevel.ToString();
                _difficultyLabel.color = theme.color;
            }
        }
    }
}
