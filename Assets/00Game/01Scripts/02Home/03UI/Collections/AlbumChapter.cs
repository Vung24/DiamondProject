using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DongA.UI
{
    public sealed class AlbumChapter : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private Transform itemRoot;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private TextMeshProUGUI arrowText;
        [SerializeField] private Button headerButton;
        private bool expanded;
        private Action onExpanded;

        public Transform ItemRoot => itemRoot;

        public void Initialize(
            int chapterNumber,
            bool initiallyExpanded,
            Action expandedHandler)
        {
            titleText.text = $"CHAPTER {chapterNumber}";
            expanded = initiallyExpanded;
            onExpanded = expandedHandler;
            content.SetActive(expanded);
            arrowText.text = expanded ? "−" : "+";
            headerButton.onClick.RemoveListener(Toggle);
            headerButton.onClick.AddListener(Toggle);
            if (expanded) onExpanded?.Invoke();
        }

        public void SetProgress(int collected, int total)
        {
            progressText.text = $"{collected}/{total}";
        }

        private void Toggle()
        {
            AnalyticsNavigation.Button("collection", "chapter");
            expanded = !expanded;
            content.SetActive(expanded);
            arrowText.text = expanded ? "−" : "+";
            if (expanded) onExpanded?.Invoke();
        }

        private void OnDestroy()
        {
            if (headerButton != null) headerButton.onClick.RemoveListener(Toggle);
        }
    }
}
