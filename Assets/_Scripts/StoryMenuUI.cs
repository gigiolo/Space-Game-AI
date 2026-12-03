// --- File: _Scripts\StoryMenuUI.cs ---
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine.UI;

public class StoryMenuUI : MonoBehaviour
{
    [Header("Riferimenti Root")]
    public GameObject panelRoot; // Il pannello con la lista dei capitoli
    
    [Header("Lista Capitoli")]
    public Transform listContent;
    public StorySlotUI slotPrefab;

    [Header("Popup Lettura Capitolo")]
    public GameObject detailsPopupPanel;
    public TextMeshProUGUI popupTitleText;
    public TextMeshProUGUI popupContentText;
    public Button closePopupButton;

    [Header("Database Storia")]
    [Tooltip("Trascina qui tutti i capitoli (ScriptableObject)")]
    public List<StoryChapterSO> storyDatabase;

    private bool _isOpenedByClick = false;
    private List<StorySlotUI> _activeSlots = new List<StorySlotUI>();

    private void Start()
    {
        if (panelRoot != null)
        {
            if (!_isOpenedByClick) panelRoot.SetActive(false);
            if (UIManager.Instance != null) UIManager.Instance.RegisterMenu(panelRoot);
        }

        if (detailsPopupPanel != null) detailsPopupPanel.SetActive(false);

        if (closePopupButton != null)
        {
            closePopupButton.onClick.RemoveAllListeners();
            closePopupButton.onClick.AddListener(CloseDetailsPopup);
        }

        if (storyDatabase != null)
        {
            storyDatabase = storyDatabase.OrderBy(c => c.requiredPlanetIndex).ToList();
        }

        InitializeList();
    }

    public void ToggleMenu()
    {
        if (panelRoot == null) return;

        _isOpenedByClick = true;
        
        // Se il popup di lettura è aperto, la pressione del tasto menu lo chiude
        if (detailsPopupPanel != null && detailsPopupPanel.activeSelf)
        {
            CloseDetailsPopup();
            return;
        }

        bool opening = !panelRoot.activeSelf;

        if (opening)
        {
            if (UIManager.Instance != null) UIManager.Instance.CloseAllMenusExcept(panelRoot);
            panelRoot.SetActive(true);
            if (detailsPopupPanel != null) detailsPopupPanel.SetActive(false);
            RefreshList();
        }
        else
        {
            UIPopupEffect effect = panelRoot.GetComponent<UIPopupEffect>();
            if (effect != null) effect.Close();
            else panelRoot.SetActive(false);
        }
    }

    private void InitializeList()
    {
        if (listContent == null || slotPrefab == null || storyDatabase == null) return;

        foreach (Transform child in listContent) Destroy(child.gameObject);
        _activeSlots.Clear();

        foreach (var chapter in storyDatabase)
        {
            StorySlotUI newSlot = Instantiate(slotPrefab, listContent);
            newSlot.transform.localScale = Vector3.one;
            
            // Passiamo la funzione OpenDetailsPopup come azione al click del bottone
            newSlot.Setup(chapter, OpenDetailsPopup); 
            _activeSlots.Add(newSlot);
        }
    }

    private void RefreshList()
    {
        if (PlanetManager.Instance == null || _activeSlots.Count == 0) return;

        int currentPlanet = PlanetManager.Instance.currentPlanetIndex;

        for (int i = 0; i < storyDatabase.Count; i++)
        {
            bool isUnlocked = currentPlanet >= storyDatabase[i].requiredPlanetIndex;
            
            // Spegne letteralmente l'oggetto: il Layout Group comprimerà gli spazi vuoti
            if (_activeSlots[i].gameObject.activeSelf != isUnlocked)
            {
                _activeSlots[i].gameObject.SetActive(isUnlocked);
            }
        }
    }

    private void OpenDetailsPopup(StoryChapterSO chapter)
    {
        if (popupTitleText != null) popupTitleText.text = chapter.chapterTitle;
        if (popupContentText != null) popupContentText.text = chapter.chapterContent;

        if (panelRoot != null) panelRoot.SetActive(false);
        if (detailsPopupPanel != null) detailsPopupPanel.SetActive(true);
    }

    private void CloseDetailsPopup()
    {
        if (detailsPopupPanel != null) detailsPopupPanel.SetActive(false);
        if (panelRoot != null) panelRoot.SetActive(true);
        RefreshList();
    }
}