// --- File: _Scripts\ArtifactsMenuUI.cs ---
using UnityEngine;
using TMPro;
using System.Collections.Generic;
using UnityEngine.UI;
using BreakInfinity;
using System.Linq;

public class ArtifactsMenuUI : MonoBehaviour
{
    [Header("Riferimenti Root")]
    public GameObject panelRoot;
    public Canvas mainCanvas; 

    [Header("Colori Rarità Teorie")]
    [SerializeField] private Color colorBase = Color.white;
    [SerializeField] private Color colorAvanzata = Color.cyan;
    [SerializeField] private Color colorRivoluzionaria = new Color(0.62f, 0.12f, 0.94f); // Viola
    [SerializeField] private Color colorUnificata = new Color(1f, 0.84f, 0f); // Oro

    [Header("Matrice Attiva (Drop Zones)")]
    public Transform[] topMatrixSlots; 
    public ArtifactSlotUI matrixSlotPrefab; 

    [Header("Area Archivio (Scroll View)")]
    public Transform archiveGridContent; 
    public DraggableTheoryUI draggableSlotPrefab; 

    [Header("Popup Modale (Dettagli e Upgrade)")]
    public GameObject detailsPopupPanel;
    public Image detailsIconImage; 
    public TextMeshProUGUI detailsNameText;
    public TextMeshProUGUI detailsDescText;
    public TextMeshProUGUI detailsBonusText;
    public TextMeshProUGUI dataProgressText; 
    public Button upgradeButton;
    public TextMeshProUGUI upgradeCostText; 
    
    [Header("Azione (Equipaggia da Popup)")]
    public Button equipButton; 
    public TextMeshProUGUI equipButtonText; 
    
    public Button closePopupButton;

    public static ArtifactsMenuUI Instance { get; private set; }

    private PhysicalTheorySO _selectedTheory;
    private bool _isOpenedByClick = false; 
    private bool _returnToOptionsOnClose = false;
    private bool _openedFromExternal = false;
    private System.Action _onExternalClosed;

    public bool IsDetailsPopupOpen => detailsPopupPanel != null && detailsPopupPanel.activeSelf;
    public bool IsMenuOpen => (panelRoot != null && panelRoot.activeSelf) || IsDetailsPopupOpen;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    private void Start()
    {
        if (panelRoot != null)
        {
            if (!_isOpenedByClick) panelRoot.SetActive(false);
            if (UIManager.Instance != null) UIManager.Instance.RegisterMenu(panelRoot);
        }
        
        if (detailsPopupPanel) detailsPopupPanel.SetActive(false);

        EnsureCloseButtonListener();
    }

    private void EnsureCloseButtonListener()
    {
        if (closePopupButton) 
        {
            closePopupButton.onClick.RemoveAllListeners();
            closePopupButton.onClick.AddListener(CloseDetailsPopup);
        }
    }

    public Color GetColorForRarity(TheoryRarity rarity)
    {
        switch (rarity)
        {
            case TheoryRarity.Avanzata: return colorAvanzata;
            case TheoryRarity.Rivoluzionaria: return colorRivoluzionaria;
            case TheoryRarity.Unificata: return colorUnificata;
            default: return colorBase;
        }
    }

    public void OpenFromOptions()
    {
        if (panelRoot == null) return;
        UIPopupEffect effect = panelRoot.GetComponent<UIPopupEffect>();
        bool isPanelOpen = panelRoot.activeSelf && (effect == null || !effect.IsClosing);
        if (!isPanelOpen)
        {
            ToggleMenuInternal(fromOptions: true);
        }
    }

    public void ToggleMenu()
    {
        ToggleMenuInternal(fromOptions: false);
    }

    private void ToggleMenuInternal(bool fromOptions)
    {
        if (panelRoot == null) return;
        _isOpenedByClick = true; 
        
        if (detailsPopupPanel != null && detailsPopupPanel.activeSelf)
        {
            CloseDetailsPopup();
            return;
        }

        UIPopupEffect effect = panelRoot.GetComponent<UIPopupEffect>();
        bool isPanelOpen = panelRoot.activeSelf && (effect == null || !effect.IsClosing);
        bool opening = !isPanelOpen;

        if (opening)
        {
            _returnToOptionsOnClose = fromOptions;
            if (UIManager.Instance != null) UIManager.Instance.CloseAllMenusExcept(panelRoot);

            if (panelRoot.activeSelf && effect != null && effect.IsClosing)
            {
                panelRoot.SetActive(false);
            }
            panelRoot.SetActive(true);
            if (detailsPopupPanel) detailsPopupPanel.SetActive(false);
            PlanetOrbitCamera.IsInputBlocked = true;
            RefreshAll();

            if (TutorialManager.Instance != null)
            {
                TutorialManager.Instance.NotifyTheoryDiscovered();
            }
        }
        else
        {
            if (effect != null) effect.Close();
            else { panelRoot.SetActive(false); OnFullyClosed(); }
        }
    }

    public void OnFullyClosed()
    {
        if (_returnToOptionsOnClose)
        {
            _returnToOptionsOnClose = false; 
            OptionsMenu optionsMenu = FindFirstObjectByType<OptionsMenu>(FindObjectsInactive.Include);
            if (optionsMenu != null) optionsMenu.ToggleMenu();
        }
        else
        {
            PlanetOrbitCamera.IsInputBlocked = false;
        }
    }

    private void RefreshAll()
    {
        RefreshArchive();
        RefreshTopMatrix();
    }

    private void RefreshArchive()
    {
        for (int i = archiveGridContent.childCount - 1; i >= 0; i--)
        {
            Destroy(archiveGridContent.GetChild(i).gameObject);
        }

        var sortedTheories = new List<(PhysicalTheorySO theory, DroneManager.RuntimeTheory state, int sortCategory)>();

        foreach (var kvp in DroneManager.Instance.theoryDatabase)
        {
            string theoryId = kvp.Key;
            var state = kvp.Value;
            PhysicalTheorySO theory = DroneManager.Instance.allTheories.Find(t => t.id == theoryId);

            if (theory != null)
            {
                int category = state.level == 0 ? 4 : 3 - (int)theory.rarity;
                sortedTheories.Add((theory, state, category));
            }
        }

        sortedTheories = sortedTheories
            .OrderBy(x => x.sortCategory)
            .ThenByDescending(x => (int)x.theory.rarity)
            .ToList();

        for (int i = 0; i < sortedTheories.Count; i++)
        {
            var item = sortedTheories[i];

            bool isEquipped = DroneManager.Instance.activeTheoryIDs.Contains(item.theory.id);
            Color rarityColor = GetColorForRarity(item.theory.rarity);

            DraggableTheoryUI newDraggable = Instantiate(draggableSlotPrefab, archiveGridContent);
            newDraggable.transform.localScale = Vector3.one;
            
            newDraggable.Setup(item.theory, this, mainCanvas);
            newDraggable.GetComponent<ArtifactSlotUI>().Setup(item.theory, item.state, isEquipped, rarityColor);
        }
    }

    private void RefreshTopMatrix()
    {
        var activeList = DroneManager.Instance.activeTheoryIDs;

        for (int i = 0; i < topMatrixSlots.Length; i++)
        {
            for (int j = topMatrixSlots[i].childCount - 1; j >= 0; j--)
            {
                Destroy(topMatrixSlots[i].GetChild(j).gameObject);
            }

            if (i < activeList.Count)
            {
                PhysicalTheorySO theory = DroneManager.Instance.allTheories.Find(t => t.id == activeList[i]);
                var state = DroneManager.Instance.theoryDatabase[theory.id];
                Color rarityColor = GetColorForRarity(theory.rarity); 

                ArtifactSlotUI equippedSlot = Instantiate(matrixSlotPrefab, topMatrixSlots[i]);
                equippedSlot.transform.localScale = Vector3.one;
                equippedSlot.Setup(theory, state, false, rarityColor); 
                
                Button btn = equippedSlot.gameObject.GetComponent<Button>();
                if (btn == null) btn = equippedSlot.gameObject.AddComponent<Button>();
                
                string idToRemove = theory.id;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => UnequipTheory(idToRemove));
            }
        }
    }

    public void TryEquipTheory(PhysicalTheorySO newTheory, int dropIndex)
    {
        if (DroneManager.Instance.theoryDatabase[newTheory.id].level == 0) return;

        var activeList = DroneManager.Instance.activeTheoryIDs;

        if (activeList.Contains(newTheory.id)) return;

        if (dropIndex < activeList.Count)
        {
            activeList[dropIndex] = newTheory.id;
        }
        else
        {
            if (activeList.Count < DroneManager.Instance.maxActiveTheories)
            {
                activeList.Add(newTheory.id);
            }
        }

        if (GameManager.Instance != null) GameManager.Instance.RecalculateCaps();
        RefreshAll();
    }

    private void UnequipTheory(string theoryId)
    {
        DroneManager.Instance.activeTheoryIDs.Remove(theoryId);
        if (GameManager.Instance != null) GameManager.Instance.RecalculateCaps();
        RefreshAll();
        
        if (detailsPopupPanel.activeSelf && _selectedTheory != null && _selectedTheory.id == theoryId)
        {
            UpdatePopupDetails();
        }
    }

    private void ConvertTheoryDataToIridium(PhysicalTheorySO theory)
    {
        if (theory == null) return;
        if (!DroneManager.Instance.theoryDatabase.TryGetValue(theory.id, out var state)) return;
        if (state.level < PhysicalTheorySO.MAX_LEVEL || state.accumulatedData <= 0) return;

        int iriPerTB = theory.GetIridiumPerDataConversion();
        int iridiumGained = state.accumulatedData * iriPerTB;
        state.accumulatedData = 0;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddPureIridium(iridiumGained);
            GameManager.Instance.SaveGame();
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowPureIridiumFeedback(iridiumGained);
        }

        UpdatePopupDetails();
        RefreshAll();
    }

    public static ArtifactsMenuUI GetMenuInstance()
    {
        return Instance != null ? Instance : FindFirstObjectByType<ArtifactsMenuUI>(FindObjectsInactive.Include);
    }

    public static ArtifactSlotUI GetDefaultSlotPrefab()
    {
        ArtifactsMenuUI menu = GetMenuInstance();
        return (menu != null && menu.draggableSlotPrefab != null)
            ? menu.draggableSlotPrefab.GetComponent<ArtifactSlotUI>()
            : null;
    }

    public static Color GetRarityColor(TheoryRarity rarity)
    {
        ArtifactsMenuUI menu = GetMenuInstance();
        if (menu != null) return menu.GetColorForRarity(rarity);
        switch (rarity)
        {
            case TheoryRarity.Avanzata: return Color.cyan;
            case TheoryRarity.Rivoluzionaria: return new Color(0.62f, 0.12f, 0.94f);
            case TheoryRarity.Unificata: return new Color(1f, 0.84f, 0f);
            default: return new Color(0.5f, 0.5f, 0.5f, 1f);
        }
    }

    public static void ConfigureTheorySlotButton(ArtifactSlotUI slot, PhysicalTheorySO theory, System.Action onClick)
    {
        if (slot == null || theory == null) return;

        DraggableTheoryUI draggable = slot.GetComponent<DraggableTheoryUI>();
        if (draggable != null)
        {
            draggable.enabled = false;
            Destroy(draggable);
        }

        DroneManager.RuntimeTheory state = null;
        if (DroneManager.Instance != null && DroneManager.Instance.theoryDatabase != null)
        {
            DroneManager.Instance.theoryDatabase.TryGetValue(theory.id, out state);
        }
        if (state == null)
        {
            state = new DroneManager.RuntimeTheory { level = 0, accumulatedData = 0 };
        }

        bool isEquipped = DroneManager.Instance != null
            && DroneManager.Instance.activeTheoryIDs != null
            && DroneManager.Instance.activeTheoryIDs.Contains(theory.id);

        slot.Setup(theory, state, isEquipped, GetRarityColor(theory.rarity));

        Button btn = slot.GetComponent<Button>();
        if (btn == null) btn = slot.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.RemoveAllListeners();
        if (onClick != null)
        {
            btn.onClick.AddListener(() => onClick());
        }
    }

    public static void ShowTheoryDetails(PhysicalTheorySO theory)
    {
        ShowTheoryDetails(theory, null);
    }

    public static void ShowTheoryDetails(PhysicalTheorySO theory, System.Action onExternalClosed)
    {
        if (theory == null) return;
        ArtifactsMenuUI menu = GetMenuInstance();
        if (menu != null)
        {
            menu.OpenDetailsPopup(theory, true, onExternalClosed);
        }
        else
        {
            Debug.LogWarning($"[ArtifactsMenuUI] Istanza non trovata per mostrare la teoria {theory.id}");
        }
    }

    public void OpenDetailsPopup(PhysicalTheorySO theory)
    {
        OpenDetailsPopup(theory, false, null);
    }

    public void OpenDetailsPopup(PhysicalTheorySO theory, bool fromExternal)
    {
        OpenDetailsPopup(theory, fromExternal, null);
    }

    public void OpenDetailsPopup(PhysicalTheorySO theory, bool fromExternal, System.Action onExternalClosed)
    {
        if (theory == null) return;
        _selectedTheory = theory;
        _openedFromExternal = fromExternal;
        _onExternalClosed = fromExternal ? onExternalClosed : null;

        EnsureCloseButtonListener();

        if (fromExternal && UIManager.Instance != null && detailsPopupPanel != null)
        {
            UIManager.Instance.CloseAllMenusExcept(detailsPopupPanel);
        }

        if (panelRoot != null) panelRoot.SetActive(false);
        if (detailsPopupPanel != null) detailsPopupPanel.SetActive(true);
        PlanetOrbitCamera.IsInputBlocked = true;
        UpdatePopupDetails();
    }

    public void CloseDetailsPopup()
    {
        if (detailsPopupPanel != null) detailsPopupPanel.SetActive(false);

        bool wasExternal = _openedFromExternal;
        System.Action externalCallback = _onExternalClosed;
        _openedFromExternal = false;
        _onExternalClosed = null;

        if (!wasExternal && panelRoot != null)
        {
            panelRoot.SetActive(true);
            PlanetOrbitCamera.IsInputBlocked = true;
            RefreshAll();
        }
        else if (wasExternal)
        {
            PlanetOrbitCamera.IsInputBlocked = false;
            externalCallback?.Invoke();
        }
    }

    private void UpdatePopupDetails()
    {
        if (_selectedTheory == null) return;

        if (!DroneManager.Instance.theoryDatabase.TryGetValue(_selectedTheory.id, out var state))
        {
            state = new DroneManager.RuntimeTheory { level = 0, accumulatedData = 0 };
            DroneManager.Instance.theoryDatabase[_selectedTheory.id] = state;
        }
        
        if (detailsIconImage != null)
        {
            detailsIconImage.sprite = _selectedTheory.icon;
            detailsIconImage.color = state.level == 0 ? new Color(0.1f, 0.1f, 0.1f, 0.8f) : Color.white;
        }
        
        Color titleColor = GetColorForRarity(_selectedTheory.rarity);
        string colorHex = "#" + ColorUtility.ToHtmlStringRGB(titleColor); 

        if (detailsNameText) 
        {
            detailsNameText.text = $"<color={colorHex}>{_selectedTheory.theoryName}</color>";
        }

        if (detailsDescText) detailsDescText.text = $"<i>\"{_selectedTheory.discoveryLog}\"</i>";
        
        if (detailsBonusText) 
        {
            double currentBonus = _selectedTheory.GetBonusAtLevel(state.level) * 100;
            double nextBonus = _selectedTheory.GetBonusAtLevel(state.level + 1) * 100;
            
            if (state.level == 0)
                detailsBonusText.text = $"Active effect: None\n<color=#888888>Post theorize: +{nextBonus:F0}% {_selectedTheory.bonusType}</color>";
            else if (state.level >= PhysicalTheorySO.MAX_LEVEL)
                detailsBonusText.text = $"Effect: +{currentBonus:F0}% {_selectedTheory.bonusType}\n<color=#FFD700>MAX LEVEL REACHED (Lv. {PhysicalTheorySO.MAX_LEVEL})</color>";
            else
                detailsBonusText.text = $"Effect: +{currentBonus:F0}% {_selectedTheory.bonusType}\n<color=#888888>Next upgrade: +{nextBonus:F0}%</color>";
        }

        if (state.level >= PhysicalTheorySO.MAX_LEVEL)
        {
            int iriPerTB = _selectedTheory.GetIridiumPerDataConversion();
            int totalConvertibleIridium = state.accumulatedData * iriPerTB;

            if (dataProgressText)
            {
                dataProgressText.text = $"Data accumulated: <color=#00FFCC>{state.accumulatedData} TB</color> (Max Level)";
            }

            if (upgradeButton != null && upgradeCostText != null)
            {
                if (state.accumulatedData > 0)
                {
                    upgradeCostText.text = $"Convert to Iridium (+{totalConvertibleIridium} Pure Iridium)";
                    upgradeButton.interactable = true;
                    upgradeButton.onClick.RemoveAllListeners();
                    upgradeButton.onClick.AddListener(() =>
                    {
                        ConvertTheoryDataToIridium(_selectedTheory);
                    });
                }
                else
                {
                    upgradeCostText.text = "No data to convert";
                    upgradeButton.interactable = false;
                    upgradeButton.onClick.RemoveAllListeners();
                }
            }
        }
        else
        {
            int requiredData = _selectedTheory.GetDataRequiredForLevel(state.level);
            BigDouble requiredIridium = _selectedTheory.GetIridiumCostForLevel(state.level);
            bool hasEnoughData = state.accumulatedData >= requiredData;
            bool hasEnoughIridium = GameManager.Instance.PureIridium >= requiredIridium;

            if (dataProgressText)
            {
                string dataColor = hasEnoughData ? "#00FF00" : "#FFFFFF";
                dataProgressText.text = $"Data needed: <color={dataColor}>{state.accumulatedData} / {requiredData}</color>";
            }

            if (upgradeButton != null && upgradeCostText != null)
            {
                if (!hasEnoughData)
                {
                    upgradeCostText.text = "Insufficient data";
                }
                else
                {
                    string actionText = state.level == 0 ? "Theorize" : "Expand";
                    upgradeCostText.text = $"{actionText} ({FormatNumber(requiredIridium)} Pure Iridium)";
                }
                
                upgradeButton.interactable = hasEnoughData && hasEnoughIridium;
                
                upgradeButton.onClick.RemoveAllListeners();
                upgradeButton.onClick.AddListener(() => 
                {
                    if (DroneManager.Instance.TryUpgradeTheory(_selectedTheory.id)) 
                    {
                        UpdatePopupDetails(); 
                    }
                });
            }
        }

        if (equipButton != null && equipButtonText != null)
        {
            equipButton.onClick.RemoveAllListeners();

            if (state.level == 0)
            {
                equipButtonText.text = "Untheorized";
                equipButton.interactable = false;
            }
            else
            {
                bool isEquipped = DroneManager.Instance.activeTheoryIDs.Contains(_selectedTheory.id);

                if (isEquipped)
                {
                    equipButtonText.text = "Deactivate";
                    equipButton.interactable = true;
                    equipButton.onClick.AddListener(() => 
                    {
                        UnequipTheory(_selectedTheory.id);
                        UpdatePopupDetails(); 
                    });
                }
                else
                {
                    bool hasSpace = DroneManager.Instance.activeTheoryIDs.Count < DroneManager.Instance.maxActiveTheories;
                    
                    if (hasSpace)
                    {
                        equipButtonText.text = "Activate";
                        equipButton.interactable = true;
                        equipButton.onClick.AddListener(() => 
                        {
                            TryEquipTheory(_selectedTheory, 999); 
                            UpdatePopupDetails(); 
                        });
                    }
                    else
                    {
                        equipButtonText.text = "Matrix full";
                        equipButton.interactable = false;
                    }
                }
            }
        }
    }

    private string FormatNumber(BigDouble number)
    {
        if (number < 1000) return number.ToString("F0");
        return $"{number.Mantissa:F2}e{number.Exponent}";
    }
}