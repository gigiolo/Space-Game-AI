// --- File: _Scripts\StorySlotUI.cs ---
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class StorySlotUI : MonoBehaviour
{
    [Header("Riferimenti UI")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI subtitleText; 
    public Image iconImage;
    public Button openButton;

    private StoryChapterSO _chapterData;
    private System.Action<StoryChapterSO> _onOpenAction;

    public void Setup(StoryChapterSO chapter, System.Action<StoryChapterSO> onOpenAction)
    {
        _chapterData = chapter;
        _onOpenAction = onOpenAction;

        if (titleText != null) titleText.text = chapter.chapterTitle;
        if (subtitleText != null) subtitleText.text = $"Capitolo {chapter.requiredPlanetIndex + 1}";
        
        if (iconImage != null && chapter.chapterIcon != null)
        {
            iconImage.sprite = chapter.chapterIcon;
        }

        if (openButton != null)
        {
            openButton.onClick.RemoveAllListeners();
            openButton.onClick.AddListener(OnButtonClicked);
        }
    }

    private void OnButtonClicked()
    {
        _onOpenAction?.Invoke(_chapterData);
    }
}