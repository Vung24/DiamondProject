using DongA.Events;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DongA.GameDatas;
using TMPro;
namespace DongA.UI
{
    public partial class PopupProfile : PopupBase
    {
        [Header("Grid")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Transform avatarContent;
        [SerializeField] private Transform frameContent;

        [Header("Prefabs")]
        [SerializeField] private AvatarItemUI avatarItemPrefab;
        [SerializeField] private AvatarItemUI frameItemPrefab;

        [Header("Data")]
        [SerializeField] private AllAvatarDataSO allAvatarDataSO;
        [SerializeField] private AllFrameDataSO allFrameDataSO;
        [SerializeField] private AvatarItemUIThemeSO avatarItemUIThemeSO;

        [Header("Preview")]
        [SerializeField] private Image selectedAvatarImage;
        [SerializeField] private Image selectedFrameImage;

        [Header("Tab")]
        [SerializeField] private Button avatarTabButton;
        [SerializeField] private Button frameTabButton;
        [SerializeField] private Image tabProfile;
        [SerializeField] private Sprite profileTabSprite;
        [SerializeField] private Sprite frameTabSprite;

        [Header("User Name")]
        [SerializeField] private TMPro.TMP_InputField inputNameField;
        [SerializeField] private Button submitNameButton;

        [Header("Save")]
        [SerializeField] private Button saveButton;
        [SerializeField] private Button closePopupButton;
        [SerializeField] private GameObject dataSave;
        [SerializeField] private GameObject priceRoot;
        [SerializeField] private TextMeshProUGUI priceText;
        [SerializeField] private TextMeshProUGUI saveText;

        protected override void Awake()
        {
            base.Awake();
            closePopupButton.onClick.AddListener(OnClosePopupClicked);
            InitializePopup();
            CacheDataSaveInitialPos();
            BuildAvatarItems();
            BuildFrameItems();
            EnsureCurrentAvatarIsValid();
            EnsureCurrentFrameIsValid();
            InitializePendingProfile();
            LoadSavedName();

            _currentTab = ProfileTab.None;
            OpenPage(ProfileTab.Avatar);
        }

        private void Start()
        {
            submitNameButton.interactable = true;
            if (dataSave != null) dataSave.SetActive(false);
        }

        private void OnEnable()
        {
            inputNameField.onValueChanged.AddListener(OnNameChanged);
            submitNameButton.onClick.AddListener(OnSubmitNameButtonClicked);
            avatarTabButton.onClick.AddListener(OpenAvatarTab);
            frameTabButton.onClick.AddListener(OpenFrameTab);
            saveButton.onClick.AddListener(OnSaveButtonClicked);

            UIEvent.OnSaveUserName += LoadSavedName;
            UIEvent.OnAvatarChosen += OnAvatarChosenHandler;
            GameEvents.OnRemoteConfigLoaded += RefreshSaveButtonPrice;

            RefreshAllItems();
            UpdateProfilePreview();
            RefreshSaveButtonPrice();
            StartCoroutine(InvokeProfileOpenedNextFrame());
        }

        private void OnDisable()
        {
            StopGridTransition();
            KillEntrance(complete: true);

            avatarTabButton.onClick.RemoveListener(OpenAvatarTab);
            frameTabButton.onClick.RemoveListener(OpenFrameTab);
            inputNameField.onValueChanged.RemoveListener(OnNameChanged);
            submitNameButton.onClick.RemoveListener(OnSubmitNameButtonClicked);
            saveButton.onClick.RemoveListener(OnSaveButtonClicked);

            UIEvent.OnAvatarChosen -= OnAvatarChosenHandler;
            UIEvent.OnSaveUserName -= LoadSavedName;
            GameEvents.OnRemoteConfigLoaded -= RefreshSaveButtonPrice;
        }

        private void OnDestroy()
        {
            ClearSpawnedItems();
        }

        private void OnAvatarChosenHandler()
        {
            RefreshAllItems();
            UpdateProfilePreview();
        }

        private IEnumerator InvokeProfileOpenedNextFrame()
        {
            yield return null;
            UIEvent.OnShowProfilePopup?.Invoke();
        }

        private void OnClosePopupClicked()
        {
            UIEvent.OnClosePopupButtonClicked?.Invoke();
            HidePopup(true);
        }

        protected override void OnPopupHidden()
        {
            base.OnPopupHidden();
            Destroy(gameObject);
        }
    }

    public enum ProfileTab
    {
        None,
        Avatar,
        Frame
    }
}
