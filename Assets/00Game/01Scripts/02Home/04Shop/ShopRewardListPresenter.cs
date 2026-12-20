using System.Collections.Generic;
using UnityEngine;

namespace DongA.Shop
{
    /// <summary>
    /// Owns the pooled reward rows used by a shop item.
    /// This is intentionally not a MonoBehaviour so existing prefabs do not need migration.
    /// </summary>
    internal sealed class ShopRewardListPresenter
    {
        private readonly Transform container;
        private readonly ShopRewardItemUI itemPrefab;
        private readonly List<ShopRewardItemUI> itemPool = new List<ShopRewardItemUI>();

        public ShopRewardListPresenter(Transform container, ShopRewardItemUI itemPrefab)
        {
            this.container = container;
            this.itemPrefab = itemPrefab;
        }

        public void Bind(IReadOnlyList<ShopReward> rewards, ShopAssetConfigSO assetConfig)
        {
            HidePool();

            if (container == null || itemPrefab == null || assetConfig == null || rewards == null)
                return;

            int itemIndex = 0;
            for (int i = 0; i < rewards.Count; i++)
            {
                ShopReward reward = rewards[i];
                if (reward == null) continue;

                ShopRewardItemUI item = GetOrCreate(itemIndex++);
                if (item == null) continue;

                Sprite icon = assetConfig.GetRewardSprite(reward.type, reward.boosterType);
                item.transform.SetParent(container, false);
                item.Setup(icon, reward.quantity);
                item.gameObject.SetActive(true);
            }
        }

        private ShopRewardItemUI GetOrCreate(int index)
        {
            if (index < itemPool.Count)
                return itemPool[index];

            ShopRewardItemUI item = Object.Instantiate(itemPrefab, container);
            itemPool.Add(item);
            return item;
        }

        private void HidePool()
        {
            for (int i = 0; i < itemPool.Count; i++)
            {
                if (itemPool[i] != null)
                    itemPool[i].gameObject.SetActive(false);
            }
        }
    }
}
