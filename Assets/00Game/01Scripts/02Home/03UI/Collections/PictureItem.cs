using DongA.GameDatas;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public sealed class PictureItem : MonoBehaviour
    {
        [SerializeField] private Image frameImage;
        [SerializeField] private Image pictureImage;

        private LevelNodeLockOverlay lockOverlay;
        private bool lockOverlayErrorLogged;

        public AlbumPictureData Data { get; private set; }
        public bool IsUnlocked { get; private set; }

        private void Awake()
        {
            EnsureLockOverlay();
            DisableRaycast();
        }

        public void Bind(AlbumPictureData data, bool isUnlocked)
        {
            Data = data;
            IsUnlocked = isUnlocked;
            DisableRaycast();

            if (pictureImage != null)
            {
                pictureImage.preserveAspect = true;
                pictureImage.sprite = null;
                pictureImage.color = Color.clear;
            }

            EnsureLockOverlay();
            lockOverlay?.SetLocked(!isUnlocked);

            // if (frameImage != null) frameImage.color = Color.white;
            // transform.localScale = Vector3.one;
            gameObject.SetActive(true);
        }

        public void SetPicture(Sprite sprite)
        {
            if (pictureImage == null) return;
            pictureImage.sprite = sprite;
            pictureImage.color = sprite != null ? Color.white : Color.clear;
        }

        private void EnsureLockOverlay()
        {
            if (lockOverlay == null)
                lockOverlay = GetComponent<LevelNodeLockOverlay>();

            if (lockOverlay != null)
            {
                if (pictureImage != null)
                    lockOverlay.Initialize(pictureImage.rectTransform, pictureImage);
                return;
            }

            if (lockOverlayErrorLogged) return;
            lockOverlayErrorLogged = true;
            Debug.LogError("PictureItem: prebuilt LevelNodeLockOverlay is missing.", this);
        }

        private void DisableRaycast()
        {
            if (frameImage != null) frameImage.raycastTarget = false;
            if (pictureImage != null) pictureImage.raycastTarget = false;
        }
    }
}
