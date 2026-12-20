using System.Collections;
using System.Collections.Generic;
using DongA.Events;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DongA.UI
{
    public class PopupNoInternet : PopupBase
    {
        [SerializeField] private Button closeButton;
        private bool _autoCloseWhenOnline;

        void Start()
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(OnCloseButtonClicked);

            _autoCloseWhenOnline = IsInGameScene();
            if (closeButton != null)
                closeButton.gameObject.SetActive(!_autoCloseWhenOnline);
        }

        private void Update()
        {
            if (!_autoCloseWhenOnline) return;
            if (NetworkUtils.IsNoInternet) return;

            HidePopup();
            _autoCloseWhenOnline = false;
        }

        void OnCloseButtonClicked()
        {
            HidePopup();
        }

        private static bool IsInGameScene()
        {
            return SceneManager.GetActiveScene().name == SceneId.Game;
        }
    }
}
