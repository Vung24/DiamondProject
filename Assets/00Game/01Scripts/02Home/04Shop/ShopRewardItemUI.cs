using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace DongA.Shop
{
    public class ShopRewardItemUI : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI countText;

        public void Setup(Sprite icon, int quantity)
        {
            if (iconImage != null)
            {
                iconImage.sprite = icon;
                iconImage.gameObject.SetActive(icon != null);
            }
            if (countText != null)
            {
                countText.text = quantity > 1 ? $"x{quantity}" : "x1";
            }
        }
    }
}
