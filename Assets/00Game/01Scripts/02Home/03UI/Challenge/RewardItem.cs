using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DongA.UI
{
    public class RewardItem : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Image _iconImage;
        [SerializeField] private TMP_Text _valueText;
        [SerializeField] private GameObject _dayReward;
        [SerializeField] private TMP_Text _dayText;
        [SerializeField] private int _milestoneDays;
        [SerializeField] private Sprite _defaultDaySprite;
        [SerializeField] private Sprite _claimedSprite;
        [SerializeField, Range(0f, 1f)] private float _claimedRewardAlpha = 0.45f;

        public int MilestoneDays => _milestoneDays;

        public void Setup(Sprite icon, string valueStr, bool isClaimed)
        {
            if (_iconImage != null && icon != null)
            {
                _iconImage.sprite = icon;
            }

            if (_valueText != null)
            {
                _valueText.text = valueStr;
            }

            if (_dayText != null)
            {
                _dayText.text = _milestoneDays.ToString();
            }

            if (_dayReward != null)
            {
                _dayReward.SetActive(true);

                Image image = _dayReward.GetComponent<Image>();
                if (image != null)
                {
                    image.sprite = isClaimed && _claimedSprite != null
                        ? _claimedSprite
                        : _defaultDaySprite;
                }
            }

            if (_dayText != null)
            {
                _dayText.gameObject.SetActive(!isClaimed);
            }

            SetAlpha(_iconImage, isClaimed ? _claimedRewardAlpha : 1f);
            SetAlpha(_valueText, isClaimed ? _claimedRewardAlpha : 1f);
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            if (graphic == null) return;

            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
