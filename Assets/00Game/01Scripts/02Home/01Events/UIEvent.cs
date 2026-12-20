using System;
using DongA.UI;

namespace DongA.Events
{
    public class UIEvent
    {
        public static Action OnHomeTabChanged;
        public static Action<TabType> OnRequestSwitchTab;
        public static Action OnAvatarChosen;
        public static Action OnProfileSaved;
        public static Action OnSaveUserName;
        public static Action OnClosePopupButtonClicked;
        public static Action OnShowProfilePopup;
        public static Action<PopupType> OnShowPopup;
    }
}
