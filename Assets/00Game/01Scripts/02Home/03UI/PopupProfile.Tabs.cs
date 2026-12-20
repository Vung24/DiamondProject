using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace DongA.UI
{
    public partial class PopupProfile
    {
        private const float ItemAppearDelay = 0.035f;
        private const float ItemAppearDuration = 0.16f;
        private const float ItemAppearOvershoot = 1.25f;

        private ProfileTab _currentTab = ProfileTab.None;
        private Coroutine _transitionCoroutine;
        private Sequence _entranceSequence;

        public void OpenAvatarTab()
        {
            AnalyticsNavigation.Button("profile", "avatar_tab");
            OpenPage(ProfileTab.Avatar);
        }

        public void OpenFrameTab()
        {
            AnalyticsNavigation.Button("profile", "frame_tab");
            OpenPage(ProfileTab.Frame);
        }

        private void OpenPage(ProfileTab tab)
        {
            if (_currentTab == tab) return;
            _currentTab = tab;
            UpdateTabVisuals();
            UpdateContentVisibility();

            StopGridTransition();
            KillEntrance(complete: true);
            _transitionCoroutine = StartCoroutine(TransitionGrid());
        }

        private void UpdateTabVisuals()
        {
            if (tabProfile != null)
                tabProfile.sprite = _currentTab == ProfileTab.Avatar ? profileTabSprite : frameTabSprite;
            if (scrollRect != null)
                scrollRect.content = (_currentTab == ProfileTab.Avatar ? avatarContent : frameContent)?.GetComponent<RectTransform>();
        }

        private void UpdateContentVisibility()
        {
            bool showAvatar = _currentTab == ProfileTab.Avatar;
            if (avatarContent != null) avatarContent.gameObject.SetActive(showAvatar);
            if (frameContent != null) frameContent.gameObject.SetActive(!showAvatar);
        }

        private IEnumerator TransitionGrid()
        {
            List<AvatarItemUI> items = _currentTab == ProfileTab.Avatar ? _spawnedAvatarItems : _spawnedFrameItems;
            foreach (AvatarItemUI item in items)
                if (item != null) item.transform.localScale = Vector3.zero;

            yield return null;
            PlayEntrance(items);
            _transitionCoroutine = null;
        }

        private void PlayEntrance(List<AvatarItemUI> items)
        {
            KillEntrance();
            if (items == null || items.Count == 0) return;

            _entranceSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
            int index = 0;
            foreach (AvatarItemUI item in items)
            {
                if (item == null) continue;
                item.transform.localScale = Vector3.zero;
                _entranceSequence.Insert(index++ * ItemAppearDelay,
                    item.transform.DOScale(1f, ItemAppearDuration)
                        .SetEase(Ease.OutBack, ItemAppearOvershoot).SetUpdate(true));
            }
        }

        private void StopGridTransition()
        {
            if (_transitionCoroutine == null) return;
            StopCoroutine(_transitionCoroutine);
            _transitionCoroutine = null;
        }

        private void KillEntrance(bool complete = false)
        {
            if (_entranceSequence == null) return;
            _entranceSequence.Kill(complete);
            _entranceSequence = null;
        }
    }
}
