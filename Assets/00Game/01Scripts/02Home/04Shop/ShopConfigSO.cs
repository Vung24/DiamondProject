using UnityEngine;
using System.Collections.Generic;

namespace DongA.Shop
{
    [CreateAssetMenu(fileName = "ShopConfigSO", menuName = "Shop/Config")]
    public class ShopConfigSO : ScriptableObject
    {
        public List<ShopProductSO> products = new List<ShopProductSO>();

        public ShopProductSO GetProductById(string id)
        {
            return products.Find(x => x.productId == id);
        }
    }
}
