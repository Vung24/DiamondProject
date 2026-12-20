using DongA.GameDatas;
using DongA.Events;
using GameBase;
using System.Collections.Generic;
using UnityEngine;

namespace DongA.UI
{
    public partial class PopupProfile
    {
        private readonly List<AvatarItemUI> _spawnedAvatarItems = new List<AvatarItemUI>();
        private readonly List<AvatarItemUI> _spawnedFrameItems = new List<AvatarItemUI>();
        private readonly Stack<AvatarItemUI> _avatarItemPool = new Stack<AvatarItemUI>();
        private readonly Stack<AvatarItemUI> _frameItemPool = new Stack<AvatarItemUI>();

        private void BuildAvatarItems()
        {
            ClearAvatarItems();
            if (avatarItemPrefab == null || avatarContent == null || allAvatarDataSO == null || allAvatarDataSO.AvatarDatas == null)
                return;

            AvatarItemUITheme theme = avatarItemUIThemeSO != null ? avatarItemUIThemeSO.avatarItemUITheme : null;
            for (int i = 0; i < allAvatarDataSO.AvatarDatas.Count; i++)
            {
                AvatarData data = allAvatarDataSO.AvatarDatas[i];
                if (data == null) continue;
                AvatarItemUI item = AcquireItem(_avatarItemPool, avatarItemPrefab, avatarContent);
                if (item == null) continue;
                data.avatarTransform = item.transform;
                item.SetupAvatar(data, theme, i);
                item.SetSelectionSaveMode(true);
                item.SelectionRequested += OnSelectionRequested;
                item.ShopRequested += OnShopRequested;
                _spawnedAvatarItems.Add(item);
            }
        }

        private void BuildFrameItems()
        {
            ClearFrameItems();
            if (frameItemPrefab == null || frameContent == null || allFrameDataSO == null || allFrameDataSO.FrameDatas == null)
                return;

            AvatarItemUITheme theme = avatarItemUIThemeSO != null ? avatarItemUIThemeSO.avatarItemUITheme : null;
            for (int i = 0; i < allFrameDataSO.FrameDatas.Count; i++)
            {
                FrameData data = allFrameDataSO.FrameDatas[i];
                if (data == null) continue;
                AvatarItemUI item = AcquireItem(_frameItemPool, frameItemPrefab, frameContent);
                if (item == null) continue;
                item.SetupFrame(data, theme, i);
                item.SetSelectionSaveMode(true);
                item.SelectionRequested += OnSelectionRequested;
                item.ShopRequested += OnShopRequested;
                _spawnedFrameItems.Add(item);
            }
        }

        private void RefreshAllItems()
        {
            ApplyPendingSelectionToItems();
            RefreshItems(_spawnedAvatarItems);
            RefreshItems(_spawnedFrameItems);
        }

        private void OnSelectionRequested(AvatarData avatar, FrameData frame)
        {
            if (avatar != null)
            {
                _pendingAvatarID = avatar.AvatarNameID;
                _pendingAvatarName = avatar.AvatarName;
            }

            if (frame != null)
            {
                _pendingFrameID = frame.FrameNameID;
                _pendingFrameName = frame.FrameName;
            }

            ApplyPendingSelectionToItems();
            UpdateProfilePreview();
            RefreshSaveButtonPrice();
            saveButton.interactable = true;
        }

        private void OnShopRequested()
        {
            OnClosePopupClicked();
            UIEvent.OnRequestSwitchTab?.Invoke(TabType.Shop);
        }

        private void ApplyPendingSelectionToItems()
        {
            foreach (AvatarItemUI item in _spawnedAvatarItems)
                if (item != null) item.SetPendingSelection(_pendingAvatarID, _pendingFrameID);
            foreach (AvatarItemUI item in _spawnedFrameItems)
                if (item != null) item.SetPendingSelection(_pendingAvatarID, _pendingFrameID);
        }

        private static void RefreshItems(List<AvatarItemUI> items)
        {
            foreach (AvatarItemUI item in items)
                if (item != null) item.Refresh();
        }

        private AvatarItemUI FindPendingItem(List<AvatarItemUI> items, string avatarID, string frameID)
        {
            foreach (AvatarItemUI item in items)
                if (item != null && item.MatchesSelection(avatarID, frameID)) return item;
            return null;
        }

        private int GetPendingCoinPrice(
            out AvatarItemUI pendingAvatarItem,
            out AvatarItemUI pendingFrameItem)
        {
            pendingAvatarItem = FindPendingItem(_spawnedAvatarItems, _pendingAvatarID, null);
            pendingFrameItem = FindPendingItem(_spawnedFrameItems, null, _pendingFrameID);

            long total = 0;
            if (pendingAvatarItem != null && pendingAvatarItem.TryGetDeferredCoinPrice(out int avatarPrice))
                total += avatarPrice;
            if (pendingFrameItem != null && pendingFrameItem.TryGetDeferredCoinPrice(out int framePrice))
                total += framePrice;

            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        private void RefreshSaveButtonPrice()
        {
            int price = GetPendingCoinPrice(out AvatarItemUI avatarItem, out AvatarItemUI frameItem);
            bool showPrice =
                (avatarItem != null && avatarItem.TryGetDeferredCoinPrice(out _)) ||
                (frameItem != null && frameItem.TryGetDeferredCoinPrice(out _));

            if (priceRoot != null) priceRoot.SetActive(showPrice);
            if (saveText != null) saveText.gameObject.SetActive(!showPrice);
            if (priceText != null && showPrice) priceText.text = price.ToString();
        }

        private bool TryPurchasePendingItems()
        {
            int price = GetPendingCoinPrice(out AvatarItemUI avatarItem, out AvatarItemUI frameItem);
            bool purchaseAvatar = avatarItem != null && avatarItem.TryGetDeferredCoinPrice(out _);
            bool purchaseFrame = frameItem != null && frameItem.TryGetDeferredCoinPrice(out _);
            if (!purchaseAvatar && !purchaseFrame) return true;

            if (!CoinSystem.TrySpend(price, "profile", "unlock_profile_item"))
            {
                GameEvents.RaiseInsufficientCoins();
                OnShopRequested();
                return false;
            }

            AnalyticsNavigation.Button(ParameterName.avatar, ParameterValue.buy_button);
            if (purchaseAvatar) avatarItem.ConfirmDeferredCoinPurchase();
            if (purchaseFrame) frameItem.ConfirmDeferredCoinPurchase();
            if (SoundManager.Instance != null) SoundManager.Instance.PlayItemUnlockSound();
            return true;
        }

        private void ClearSpawnedItems()
        {
            ReturnItems(_spawnedAvatarItems, _avatarItemPool);
            ReturnItems(_spawnedFrameItems, _frameItemPool);
        }

        private void ReturnItems(List<AvatarItemUI> items, Stack<AvatarItemUI> pool)
        {
            foreach (AvatarItemUI item in items)
            {
                if (item == null) continue;
                item.SelectionRequested -= OnSelectionRequested;
                item.ShopRequested -= OnShopRequested;
                item.gameObject.SetActive(false);
                pool.Push(item);
            }
            items.Clear();
        }

        private static AvatarItemUI AcquireItem(
            Stack<AvatarItemUI> pool,
            AvatarItemUI prefab,
            Transform parent)
        {
            AvatarItemUI item = null;
            while (pool.Count > 0 && item == null) item = pool.Pop();
            if (item == null) item = Instantiate(prefab, parent);
            else item.transform.SetParent(parent, false);
            item.gameObject.SetActive(true);
            return item;
        }

        private void ClearAvatarItems() => ReturnItems(_spawnedAvatarItems, _avatarItemPool);
        private void ClearFrameItems() => ReturnItems(_spawnedFrameItems, _frameItemPool);
    }
}
