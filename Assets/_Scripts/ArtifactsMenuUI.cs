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
    [Tooltip("Opzionale: testo header della Matrice Attiva (auto-rilevato su 'Teorie Attive' se non assegnato).")]
    [SerializeField] private TextMeshProUGUI activeMatrixHeaderText;
    [Tooltip("Opzionale: testo secondario dedicato al riepilogo dei bonus attivi.")]
    [SerializeField] private TextMeshProUGUI activeBonusesSummaryText;

    [Header("Area Archivio (Scroll View)")]
    public Transform archiveGridContent; 
    public DraggableTheoryUI draggableSlotPrefab; 

    [Header("Popup Modale (Dettagli e Upgrade)")]
    public GameObject detailsPopupPanel;
    public Image detailsIconImage; 
    public TextMeshProUGUI detailsNameText;
    public TextMeshProUGUI detailsDescText;
    public TextMeshProUGUI detailsBonusText;
    [Tooltip("Opzionale: testo dedicato ai settori in cui reperire i dati (se vuoto, viene mostrato in coda alla descrizione).")]
    [SerializeField] private TextMeshProUGUI detailsSourceText;
    public TextMeshProUGUI dataProgressText; 
    public Button upgradeButton;
    public TextMeshProUGUI upgradeCostText; 
    
    [Header("Azione (Equipaggia da Popup)")]
    public Button equipButton; 
    public TextMeshProUGUI equipButtonText; 
    
    public Button closePopupButton;

    public static ArtifactsMenuUI Instance { get; private set; }

    private PhysicalTheorySO _selectedTheory;
    private readonly List<Transform> _runtimeMatrixSlots = new List<Transform>();
    private TextMeshProUGUI _resolvedMatrixHeaderText;
    private GameObject _replacePickerOverlay;
    private bool _isDragInProgress = false;
    private string _temporaryHintMessage = null;
    private float _temporaryHintUntil = 0f;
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

    private void OnEnable()
    {
        DroneManager.OnTheoriesVisualStateChanged += HandleTheoriesStateChanged;
    }

    private void OnDisable()
    {
        DroneManager.OnTheoriesVisualStateChanged -= HandleTheoriesStateChanged;
        ClearTemporaryHint();
        NotifyDragEnded();
        HideReplaceSlotPicker();
    }

    private void Update()
    {
        if (!string.IsNullOrEmpty(_temporaryHintMessage) && Time.unscaledTime >= _temporaryHintUntil)
        {
            ClearTemporaryHint();
            if (panelRoot != null && panelRoot.activeSelf && DroneManager.Instance != null)
            {
                UpdateActiveMatrixHeader(DroneManager.Instance.GetMaxActiveTheories(), DroneManager.Instance.activeTheoryIDs);
            }
        }
    }

    private void HandleTheoriesStateChanged()
    {
        if (panelRoot != null && panelRoot.activeSelf)
        {
            RefreshAll();
        }
        if (detailsPopupPanel != null && detailsPopupPanel.activeSelf && _selectedTheory != null)
        {
            UpdatePopupDetails();
        }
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
            ClearTemporaryHint();
            NotifyDragEnded();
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

    private void EnsureMatrixSlotContainers(int targetSlots)
    {
        if (_runtimeMatrixSlots.Count == 0 && topMatrixSlots != null)
        {
            for (int i = 0; i < topMatrixSlots.Length; i++)
            {
                if (topMatrixSlots[i] != null)
                {
                    _runtimeMatrixSlots.Add(topMatrixSlots[i]);
                }
            }
        }

        if (_runtimeMatrixSlots.Count == 0) return;

        Transform templateSlot = _runtimeMatrixSlots[_runtimeMatrixSlots.Count - 1];
        Transform matrixParent = templateSlot.parent;

        while (_runtimeMatrixSlots.Count < targetSlots && matrixParent != null)
        {
            int newIndex = _runtimeMatrixSlots.Count;
            GameObject clone = Instantiate(templateSlot.gameObject, matrixParent, false);
            clone.name = $"Slot_{newIndex + 1}";
            clone.transform.localScale = Vector3.one;

            for (int c = clone.transform.childCount - 1; c >= 0; c--)
            {
                Destroy(clone.transform.GetChild(c).gameObject);
            }

            TheoryDropZoneUI dropZone = clone.GetComponent<TheoryDropZoneUI>();
            if (dropZone == null) dropZone = clone.AddComponent<TheoryDropZoneUI>();
            dropZone.slotIndex = newIndex;
            dropZone.menuManager = this;

            _runtimeMatrixSlots.Add(clone.transform);
        }

        for (int i = 0; i < _runtimeMatrixSlots.Count; i++)
        {
            Transform slotTf = _runtimeMatrixSlots[i];
            if (slotTf == null) continue;

            slotTf.gameObject.SetActive(i < targetSlots);
            TheoryDropZoneUI dz = slotTf.GetComponent<TheoryDropZoneUI>();
            if (dz != null)
            {
                dz.slotIndex = i;
                dz.menuManager = this;
            }
        }
    }

    private void RefreshTopMatrix()
    {
        if (DroneManager.Instance == null) return;

        int maxSlots = DroneManager.Instance.GetMaxActiveTheories();
        EnsureMatrixSlotContainers(maxSlots);

        var activeList = DroneManager.Instance.activeTheoryIDs;
        TextMeshProUGUI headerText = ResolveMatrixHeaderText();
        TMP_FontAsset uiFont = headerText != null ? headerText.font : null;

        for (int i = 0; i < _runtimeMatrixSlots.Count; i++)
        {
            Transform slotTransform = _runtimeMatrixSlots[i];
            if (slotTransform == null) continue;

            for (int j = slotTransform.childCount - 1; j >= 0; j--)
            {
                Transform child = slotTransform.GetChild(j);
                if (child.name == "RuntimeMatrixOverlay") continue;
                Destroy(child.gameObject);
            }

            TheoryDropZoneUI dropZone = slotTransform.GetComponent<TheoryDropZoneUI>();
            bool isSlotActive = i < maxSlots;
            string occupiedTheoryId = null;

            if (isSlotActive && activeList != null && i < activeList.Count)
            {
                string theoryId = activeList[i];
                PhysicalTheorySO theory = DroneManager.Instance.allTheories != null
                    ? DroneManager.Instance.allTheories.Find(t => t != null && t.id == theoryId)
                    : null;
                if (theory != null && DroneManager.Instance.theoryDatabase.TryGetValue(theory.id, out var state))
                {
                    occupiedTheoryId = theory.id;
                    Color rarityColor = GetColorForRarity(theory.rarity);

                    ArtifactSlotUI equippedSlot = Instantiate(matrixSlotPrefab, slotTransform);
                    equippedSlot.transform.localScale = Vector3.one;
                    equippedSlot.Setup(theory, state, false, rarityColor);

                    // Rimuove eventuali Button sul root per evitare disequipaggiamenti accidentali al tap
                    Button rootBtn = equippedSlot.gameObject.GetComponent<Button>();
                    if (rootBtn != null)
                    {
                        Destroy(rootBtn);
                    }

                    // Abilita tap (dettagli) e drag-and-drop (scambio posizione nella Matrice)
                    DraggableTheoryUI draggable = equippedSlot.gameObject.GetComponent<DraggableTheoryUI>();
                    if (draggable == null) draggable = equippedSlot.gameObject.AddComponent<DraggableTheoryUI>();
                    draggable.Setup(theory, this, mainCanvas, isMatrixSlot: true);

                    CreateMatrixQuickRemoveButton(equippedSlot.transform, theory.id, uiFont);
                }
            }

            if (dropZone != null)
            {
                dropZone.SetSlotVisualState(isSlotActive, !string.IsNullOrEmpty(occupiedTheoryId), occupiedTheoryId, uiFont);
            }
        }

        UpdateActiveMatrixHeader(maxSlots, activeList);
    }

    private void CreateMatrixQuickRemoveButton(Transform parentSlot, string theoryId, TMP_FontAsset uiFont)
    {
        if (parentSlot == null || string.IsNullOrEmpty(theoryId)) return;

        GameObject btnGo = new GameObject("BTN_QuickRemove", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parentSlot, false);
        btnGo.transform.localScale = Vector3.one;
        btnGo.transform.SetAsLastSibling();

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-4f, -4f);
        rt.sizeDelta = new Vector2(30f, 30f);

        Image bg = btnGo.GetComponent<Image>();
        bg.color = new Color(0.12f, 0.14f, 0.20f, 0.90f);

        Button btn = btnGo.GetComponent<Button>();
        btn.transition = Selectable.Transition.ColorTint;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        string capturedId = theoryId;
        btn.onClick.AddListener(() => UnequipTheory(capturedId));

        GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(btnGo.transform, false);
        labelGo.transform.localScale = Vector3.one;

        RectTransform labelRt = labelGo.GetComponent<RectTransform>();
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = Vector2.zero;
        labelRt.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelGo.GetComponent<TextMeshProUGUI>();
        if (uiFont != null) label.font = uiFont;
        label.text = "×";
        label.fontSize = 22f;
        label.fontStyle = FontStyles.Bold;
        label.color = new Color(1f, 0.55f, 0.55f, 1f);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
    }

    private TextMeshProUGUI ResolveMatrixHeaderText()
    {
        if (activeMatrixHeaderText != null) return activeMatrixHeaderText;
        if (_resolvedMatrixHeaderText != null) return _resolvedMatrixHeaderText;
        if (panelRoot == null) return null;

        TextMeshProUGUI[] allTexts = panelRoot.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < allTexts.Length; i++)
        {
            TextMeshProUGUI tmp = allTexts[i];
            if (tmp == null) continue;
            string trimmed = tmp.text != null ? tmp.text.TrimStart() : string.Empty;
            if (trimmed.StartsWith("Teorie Attive"))
            {
                _resolvedMatrixHeaderText = tmp;
                break;
            }
        }

        return _resolvedMatrixHeaderText;
    }

    private void UpdateActiveMatrixHeader(int maxSlots, List<string> activeList)
    {
        TextMeshProUGUI header = ResolveMatrixHeaderText();
        int activeCount = activeList != null ? activeList.Count : 0;

        string detailText;
        string detailColorHex;

        if (!string.IsNullOrEmpty(_temporaryHintMessage) && Time.unscaledTime < _temporaryHintUntil)
        {
            detailText = _temporaryHintMessage;
            detailColorHex = "#FFD166";
        }
        else if (maxSlots <= 0)
        {
            detailText = "Costruisci la Sfera Dati per sbloccare slot";
            detailColorHex = "#FFAA55";
        }
        else if (activeCount == 0)
        {
            detailText = "Trascina qui o tocca una teoria per attivarla";
            detailColorHex = "#9AAEC2";
        }
        else
        {
            string summary = BuildActiveBonusesSummary(activeList);
            detailText = string.IsNullOrEmpty(summary) ? "Nessun bonus attivo" : summary;
            detailColorHex = "#A8D8EA";
        }

        if (activeBonusesSummaryText != null)
        {
            if (header != null)
            {
                header.text = $"Teorie Attive <color=#FFFFFF>({activeCount}/{maxSlots})</color>";
            }
            activeBonusesSummaryText.text = $"<color={detailColorHex}>{detailText}</color>";
        }
        else if (header != null)
        {
            header.text = $"Teorie Attive <color=#FFFFFF>({activeCount}/{maxSlots})</color>  <size=18><color={detailColorHex}>• {detailText}</color></size>";
        }
    }

    private string BuildActiveBonusesSummary(List<string> activeList)
    {
        if (DroneManager.Instance == null || DroneManager.Instance.allTheories == null || activeList == null || activeList.Count == 0)
            return string.Empty;

        var totalsByType = new Dictionary<TheoryBonusType, double>();
        var orderedTypes = new List<TheoryBonusType>();

        for (int i = 0; i < activeList.Count; i++)
        {
            string id = activeList[i];
            if (string.IsNullOrEmpty(id)) continue;

            PhysicalTheorySO theory = DroneManager.Instance.allTheories.Find(t => t != null && t.id == id);
            if (theory == null || !DroneManager.Instance.theoryDatabase.TryGetValue(id, out var state) || state == null || state.level <= 0)
                continue;

            double bonus = theory.GetBonusAtLevel(state.level);
            if (bonus <= 0.0) continue;

            if (!totalsByType.ContainsKey(theory.bonusType))
            {
                totalsByType[theory.bonusType] = 0.0;
                orderedTypes.Add(theory.bonusType);
            }
            totalsByType[theory.bonusType] += bonus;
        }

        if (orderedTypes.Count == 0) return string.Empty;

        var parts = new List<string>(orderedTypes.Count);
        for (int i = 0; i < orderedTypes.Count; i++)
        {
            TheoryBonusType type = orderedTypes[i];
            parts.Add(FormatBonusValue(type, totalsByType[type], compact: true));
        }

        return string.Join("  •  ", parts);
    }

    public void NotifyDragStarted(PhysicalTheorySO draggedTheory, bool isFromMatrix)
    {
        if (draggedTheory == null) return;
        _isDragInProgress = true;
        ClearTemporaryHint();

        for (int i = 0; i < _runtimeMatrixSlots.Count; i++)
        {
            Transform slotTf = _runtimeMatrixSlots[i];
            if (slotTf == null) continue;
            TheoryDropZoneUI dz = slotTf.GetComponent<TheoryDropZoneUI>();
            if (dz != null)
            {
                dz.SetDragHighlight(true, draggedTheory, isFromMatrix);
            }
        }
    }

    public void NotifyDragEnded()
    {
        if (!_isDragInProgress) return;
        _isDragInProgress = false;

        for (int i = 0; i < _runtimeMatrixSlots.Count; i++)
        {
            Transform slotTf = _runtimeMatrixSlots[i];
            if (slotTf == null) continue;
            TheoryDropZoneUI dz = slotTf.GetComponent<TheoryDropZoneUI>();
            if (dz != null)
            {
                dz.SetDragHighlight(false, null, false);
            }
        }
    }

    public void NotifyLockedTheoryDragAttempt(PhysicalTheorySO theory)
    {
        string namePart = theory != null && !string.IsNullOrEmpty(theory.theoryName) ? theory.theoryName : "Teoria";
        ShowTemporaryMatrixHint($"{namePart} non ancora formulata: toccala per vedere i dati");
    }

    public void OnEmptyMatrixSlotClicked(int slotIndex)
    {
        ShowTemporaryMatrixHint($"Slot {slotIndex + 1} vuoto: tieni premuto e trascina una teoria dall'inventario");
    }

    private void ShowTemporaryMatrixHint(string message, float duration = 2.6f)
    {
        _temporaryHintMessage = message;
        _temporaryHintUntil = Time.unscaledTime + duration;

        if (DroneManager.Instance != null)
        {
            UpdateActiveMatrixHeader(DroneManager.Instance.GetMaxActiveTheories(), DroneManager.Instance.activeTheoryIDs);
        }
    }

    private void ClearTemporaryHint()
    {
        _temporaryHintMessage = null;
        _temporaryHintUntil = 0f;
    }

    public void TryEquipTheory(PhysicalTheorySO newTheory, int dropIndex)
    {
        if (newTheory == null || DroneManager.Instance == null) return;
        if (!DroneManager.Instance.TryEquipTheory(newTheory.id, dropIndex)) return;
        RefreshAll();
    }

    private void UnequipTheory(string theoryId)
    {
        if (DroneManager.Instance == null) return;
        DroneManager.Instance.UnequipTheory(theoryId);
        RefreshAll();
        
        if (detailsPopupPanel != null && detailsPopupPanel.activeSelf && _selectedTheory != null && _selectedTheory.id == theoryId)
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
        HideReplaceSlotPicker();
        PlanetOrbitCamera.IsInputBlocked = true;
        UpdatePopupDetails();
    }

    public void CloseDetailsPopup()
    {
        HideReplaceSlotPicker();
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

        string rarityLabel = GetRarityDisplayName(_selectedTheory.rarity);
        string levelStatus = state.level == 0
            ? "<color=#AAAAAA>Non formulata</color>"
            : (state.level >= PhysicalTheorySO.MAX_LEVEL
                ? $"<color=#FFD700>Liv. MAX ({PhysicalTheorySO.MAX_LEVEL})</color>"
                : $"<color=#FFFFFF>Liv. {state.level}/{PhysicalTheorySO.MAX_LEVEL}</color>");
        string metaLine = $"<size=19><color=#9EB6CE>Rarità:</color> <color={colorHex}>{rarityLabel}</color>  •  {levelStatus}</size>";

        string sourceInfo = state.level < PhysicalTheorySO.MAX_LEVEL
            ? BuildTheorySourcesInfo(_selectedTheory)
            : string.Empty;

        if (detailsSourceText != null)
        {
            detailsSourceText.gameObject.SetActive(!string.IsNullOrEmpty(sourceInfo));
            if (!string.IsNullOrEmpty(sourceInfo))
            {
                detailsSourceText.text = $"<color=#88C8FF><b>Rilevamento dati:</b> {sourceInfo}</color>";
            }
        }

        if (detailsDescText)
        {
            string baseDesc = $"<i>\"{_selectedTheory.discoveryLog}\"</i>\n\n{metaLine}";
            if (detailsSourceText == null && !string.IsNullOrEmpty(sourceInfo))
            {
                detailsDescText.text = $"{baseDesc}\n<size=19><color=#88C8FF><b>Rilevamento dati:</b> {sourceInfo}</color></size>";
            }
            else
            {
                detailsDescText.text = baseDesc;
            }
        }
        
        if (detailsBonusText) 
        {
            string currentEffectStr = FormatTheoryEffect(_selectedTheory, state.level);
            string nextEffectStr = FormatTheoryEffect(_selectedTheory, state.level + 1);
            
            if (state.level == 0)
                detailsBonusText.text = $"Effetto attivo: Nessuno\n<color=#888888>Dopo formulazione: {nextEffectStr}</color>";
            else if (state.level >= PhysicalTheorySO.MAX_LEVEL)
                detailsBonusText.text = $"Effetto: {currentEffectStr}\n<color=#FFD700>LIVELLO MASSIMO RAGGIUNTO (Liv. {PhysicalTheorySO.MAX_LEVEL})</color>";
            else
                detailsBonusText.text = $"Effetto: {currentEffectStr}\n<color=#888888>Prossimo potenziamento: {nextEffectStr}</color>";
        }

        if (state.level >= PhysicalTheorySO.MAX_LEVEL)
        {
            int iriPerTB = _selectedTheory.GetIridiumPerDataConversion();
            int totalConvertibleIridium = state.accumulatedData * iriPerTB;

            if (dataProgressText)
            {
                dataProgressText.text = $"Dati: <color=#00FFCC>{state.accumulatedData} TB</color>  <size=19><color=#D5B8FF>(1 TB = {iriPerTB} Iridio Puro • Liv. MAX)</color></size>";
            }

            if (upgradeButton != null && upgradeCostText != null)
            {
                if (state.accumulatedData > 0)
                {
                    upgradeCostText.text = $"Converti in Iridio (+{totalConvertibleIridium} Iridio Puro)";
                    upgradeButton.interactable = true;
                    upgradeButton.onClick.RemoveAllListeners();
                    upgradeButton.onClick.AddListener(() =>
                    {
                        ConvertTheoryDataToIridium(_selectedTheory);
                    });
                }
                else
                {
                    upgradeCostText.text = $"Nessun dato (1 TB = {iriPerTB} Iridio Puro)";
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
            bool hasEnoughIridium = GameManager.Instance != null && GameManager.Instance.PureIridium >= requiredIridium;

            if (dataProgressText)
            {
                string dataColor = hasEnoughData ? "#00FF00" : "#FFFFFF";
                dataProgressText.text = $"Dati necessari: <color={dataColor}>{state.accumulatedData} / {requiredData} TB</color>";
            }

            if (upgradeButton != null && upgradeCostText != null)
            {
                string actionText = state.level == 0 ? "Teorizza" : "Espandi";
                if (!hasEnoughData)
                {
                    int missingData = Mathf.Max(1, requiredData - state.accumulatedData);
                    upgradeCostText.text = $"Servono {missingData} TB ({FormatNumber(requiredIridium)} Iridio)";
                }
                else if (!hasEnoughIridium)
                {
                    upgradeCostText.text = $"{actionText} (<color=#FF7777>{FormatNumber(requiredIridium)} Iridio Puro</color>)";
                }
                else
                {
                    upgradeCostText.text = $"{actionText} ({FormatNumber(requiredIridium)} Iridio Puro)";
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
                equipButtonText.text = "Non teorizzata";
                equipButton.interactable = false;
                HideReplaceSlotPicker();
            }
            else
            {
                bool isEquipped = DroneManager.Instance.activeTheoryIDs.Contains(_selectedTheory.id);

                if (isEquipped)
                {
                    equipButtonText.text = "Disattiva";
                    equipButton.interactable = true;
                    HideReplaceSlotPicker();
                    equipButton.onClick.AddListener(() => 
                    {
                        UnequipTheory(_selectedTheory.id);
                        UpdatePopupDetails(); 
                    });
                }
                else
                {
                    int maxSlots = DroneManager.Instance.GetMaxActiveTheories();
                    bool hasSpace = DroneManager.Instance.activeTheoryIDs.Count < maxSlots;
                    
                    if (hasSpace)
                    {
                        equipButtonText.text = "Attiva";
                        equipButton.interactable = true;
                        HideReplaceSlotPicker();
                        equipButton.onClick.AddListener(() => 
                        {
                            TryEquipTheory(_selectedTheory, 999); 
                            UpdatePopupDetails(); 
                        });
                    }
                    else if (maxSlots <= 0)
                    {
                        equipButtonText.text = "Costruisci Sfera Dati";
                        equipButton.interactable = false;
                        HideReplaceSlotPicker();
                    }
                    else
                    {
                        equipButtonText.text = "Sostituisci in Matrice...";
                        equipButton.interactable = true;
                        equipButton.onClick.AddListener(ShowReplaceSlotPicker);
                    }
                }
            }
        }
    }

    private string GetRarityDisplayName(TheoryRarity rarity)
    {
        switch (rarity)
        {
            case TheoryRarity.Avanzata: return "Avanzata";
            case TheoryRarity.Rivoluzionaria: return "Rivoluzionaria";
            case TheoryRarity.Unificata: return "Unificata";
            default: return "Base";
        }
    }

    private string BuildTheorySourcesInfo(PhysicalTheorySO theory)
    {
        if (theory == null || DroneManager.Instance == null || DroneManager.Instance.allSectors == null)
            return string.Empty;

        var unlockedSectors = new List<SectorTargetSO>();
        int lockedCount = 0;
        int minLockedTier = int.MaxValue;

        var allSectors = DroneManager.Instance.allSectors;
        var sectorDb = DroneManager.Instance.sectorDatabase;

        for (int i = 0; i < allSectors.Count; i++)
        {
            SectorTargetSO sector = allSectors[i];
            if (sector == null || sector.theoryPool == null) continue;

            bool containsTheory = false;
            for (int p = 0; p < sector.theoryPool.Count; p++)
            {
                var item = sector.theoryPool[p];
                if (item != null && item.theory == theory)
                {
                    containsTheory = true;
                    break;
                }
            }

            if (!containsTheory) continue;

            bool isUnlocked = DroneManager.IsTierUnlocked(allSectors, sectorDb, sector.tierDistanceLevel);
            if (isUnlocked)
            {
                unlockedSectors.Add(sector);
            }
            else
            {
                lockedCount++;
                if (sector.tierDistanceLevel < minLockedTier)
                {
                    minLockedTier = sector.tierDistanceLevel;
                }
            }
        }

        if (unlockedSectors.Count == 0 && lockedCount == 0)
            return string.Empty;

        if (unlockedSectors.Count == 0)
        {
            return $"Settori in Tier {minLockedTier}+ (esplora i Tier precedenti)";
        }

        unlockedSectors.Sort((a, b) => a.tierDistanceLevel.CompareTo(b.tierDistanceLevel));

        const int maxListed = 3;
        int shownCount = Mathf.Min(maxListed, unlockedSectors.Count);
        var names = new List<string>(shownCount);
        for (int i = 0; i < shownCount; i++)
        {
            string sName = !string.IsNullOrEmpty(unlockedSectors[i].targetName)
                ? unlockedSectors[i].targetName
                : unlockedSectors[i].id;
            names.Add(sName);
        }

        string result = string.Join(", ", names);
        int remainingUnlocked = unlockedSectors.Count - shownCount;
        if (remainingUnlocked > 0)
        {
            result += $" (+{remainingUnlocked})";
        }
        else if (lockedCount > 0)
        {
            result += $" (e Tier {minLockedTier}+)";
        }

        return result;
    }

    private void ShowReplaceSlotPicker()
    {
        if (detailsPopupPanel == null || _selectedTheory == null || DroneManager.Instance == null) return;

        HideReplaceSlotPicker();

        int maxSlots = DroneManager.Instance.GetMaxActiveTheories();
        var activeList = DroneManager.Instance.activeTheoryIDs;
        if (maxSlots <= 0 || activeList == null || activeList.Count == 0) return;

        TMP_FontAsset uiFont = detailsNameText != null
            ? detailsNameText.font
            : (equipButtonText != null ? equipButtonText.font : null);

        _replacePickerOverlay = new GameObject("RuntimeReplacePickerOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        _replacePickerOverlay.transform.SetParent(detailsPopupPanel.transform, false);
        _replacePickerOverlay.transform.localScale = Vector3.one;
        _replacePickerOverlay.transform.SetAsLastSibling();

        LayoutElement overlayLayout = _replacePickerOverlay.GetComponent<LayoutElement>();
        overlayLayout.ignoreLayout = true;

        RectTransform overlayRt = _replacePickerOverlay.GetComponent<RectTransform>();
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero;
        overlayRt.offsetMax = Vector2.zero;

        Image dimBg = _replacePickerOverlay.GetComponent<Image>();
        dimBg.color = new Color(0.03f, 0.05f, 0.10f, 0.86f);

        Button backdropBtn = _replacePickerOverlay.GetComponent<Button>();
        backdropBtn.transition = Selectable.Transition.None;
        backdropBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        backdropBtn.onClick.AddListener(HideReplaceSlotPicker);

        GameObject cardGo = new GameObject("ReplaceCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        cardGo.transform.SetParent(_replacePickerOverlay.transform, false);
        cardGo.transform.localScale = Vector3.one;

        RectTransform cardRt = cardGo.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(740f, 100f);

        Image cardBg = cardGo.GetComponent<Image>();
        cardBg.color = new Color(0.08f, 0.12f, 0.20f, 0.98f);

        VerticalLayoutGroup vlg = cardGo.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(24, 24, 22, 22);
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = cardGo.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        CreatePickerLabel(
            cardGo.transform,
            "Sostituisci uno slot attivo",
            $"Seleziona quale teoria sostituire con <color=#{ColorUtility.ToHtmlStringRGB(GetColorForRarity(_selectedTheory.rarity))}>{_selectedTheory.theoryName}</color>:",
            uiFont
        );

        int slotCount = Mathf.Min(maxSlots, activeList.Count);
        for (int i = 0; i < slotCount; i++)
        {
            string activeId = activeList[i];
            PhysicalTheorySO activeTheory = DroneManager.Instance.allTheories != null
                ? DroneManager.Instance.allTheories.Find(t => t != null && t.id == activeId)
                : null;
            if (activeTheory == null) continue;

            int activeLevel = DroneManager.Instance.theoryDatabase.TryGetValue(activeId, out var activeState) && activeState != null
                ? activeState.level
                : 1;

            CreatePickerSlotOption(cardGo.transform, i, activeTheory, activeLevel, uiFont);
        }

        CreatePickerCancelButton(cardGo.transform, uiFont);
    }

    private void CreatePickerLabel(Transform parent, string title, string subtitle, TMP_FontAsset uiFont)
    {
        GameObject headerGo = new GameObject("Header", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        headerGo.transform.SetParent(parent, false);
        headerGo.transform.localScale = Vector3.one;

        TextMeshProUGUI tmp = headerGo.GetComponent<TextMeshProUGUI>();
        if (uiFont != null) tmp.font = uiFont;
        tmp.text = $"<b>{title}</b>\n<size=20><color=#A8C0D8>{subtitle}</color></size>";
        tmp.fontSize = 26f;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;

        LayoutElement le = headerGo.GetComponent<LayoutElement>();
        le.preferredHeight = 76f;
    }

    private void CreatePickerSlotOption(Transform parent, int slotIndex, PhysicalTheorySO activeTheory, int level, TMP_FontAsset uiFont)
    {
        GameObject rowGo = new GameObject($"SlotOption_{slotIndex}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
        rowGo.transform.SetParent(parent, false);
        rowGo.transform.localScale = Vector3.one;

        LayoutElement rowLe = rowGo.GetComponent<LayoutElement>();
        rowLe.preferredHeight = 84f;

        Color rarityColor = GetColorForRarity(activeTheory.rarity);
        Image rowBg = rowGo.GetComponent<Image>();
        rowBg.color = new Color(0.14f, 0.19f, 0.29f, 1f);

        HorizontalLayoutGroup hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(14, 16, 10, 10);
        hlg.spacing = 14f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconGo.transform.SetParent(rowGo.transform, false);
        iconGo.transform.localScale = Vector3.one;
        iconGo.GetComponent<RectTransform>().sizeDelta = new Vector2(56f, 56f);
        Image iconImg = iconGo.GetComponent<Image>();
        iconImg.sprite = activeTheory.icon;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        GameObject textGo = new GameObject("Info", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        textGo.transform.SetParent(rowGo.transform, false);
        textGo.transform.localScale = Vector3.one;
        textGo.GetComponent<RectTransform>().sizeDelta = new Vector2(580f, 64f);
        LayoutElement textLe = textGo.GetComponent<LayoutElement>();
        textLe.flexibleWidth = 1f;
        textLe.preferredHeight = 64f;

        TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
        if (uiFont != null) tmp.font = uiFont;
        string colorHex = "#" + ColorUtility.ToHtmlStringRGB(rarityColor);
        string effectCompact = FormatBonusValue(activeTheory.bonusType, activeTheory.GetBonusAtLevel(level), compact: true);
        tmp.text = $"<color={colorHex}><b>{activeTheory.theoryName}</b></color> <size=18><color=#CCCCCC>(Slot {slotIndex + 1} • Liv. {level})</color></size>\n<size=20><color=#A8D8EA>{effectCompact}</color></size>";
        tmp.fontSize = 23f;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;

        Button btn = rowGo.GetComponent<Button>();
        btn.transition = Selectable.Transition.ColorTint;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        int capturedIndex = slotIndex;
        btn.onClick.AddListener(() =>
        {
            PhysicalTheorySO toEquip = _selectedTheory;
            HideReplaceSlotPicker();
            if (toEquip != null)
            {
                TryEquipTheory(toEquip, capturedIndex);
                UpdatePopupDetails();
            }
        });
    }

    private void CreatePickerCancelButton(Transform parent, TMP_FontAsset uiFont)
    {
        GameObject btnGo = new GameObject("BTN_CancelReplace", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnGo.transform.SetParent(parent, false);
        btnGo.transform.localScale = Vector3.one;

        LayoutElement le = btnGo.GetComponent<LayoutElement>();
        le.preferredHeight = 64f;

        Image bg = btnGo.GetComponent<Image>();
        bg.color = new Color(0.22f, 0.25f, 0.34f, 1f);

        Button btn = btnGo.GetComponent<Button>();
        btn.transition = Selectable.Transition.ColorTint;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(HideReplaceSlotPicker);

        GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(btnGo.transform, false);
        labelGo.transform.localScale = Vector3.one;

        RectTransform labelRt = labelGo.GetComponent<RectTransform>();
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = Vector2.zero;
        labelRt.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelGo.GetComponent<TextMeshProUGUI>();
        if (uiFont != null) label.font = uiFont;
        label.text = "Annulla";
        label.fontSize = 24f;
        label.fontStyle = FontStyles.Bold;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
    }

    private void HideReplaceSlotPicker()
    {
        if (_replacePickerOverlay != null)
        {
            Destroy(_replacePickerOverlay);
            _replacePickerOverlay = null;
        }
    }

    private string FormatTheoryEffect(PhysicalTheorySO theory, int level)
    {
        if (theory == null || level <= 0) return "Nessuno";
        return FormatBonusValue(theory.bonusType, theory.GetBonusAtLevel(level), compact: false);
    }

    private string FormatBonusValue(TheoryBonusType bonusType, double val, bool compact)
    {
        string bonusLabel = GetBonusTypeDisplayName(bonusType, compact);

        switch (bonusType)
        {
            case TheoryBonusType.ResearchCostDiscount:
            case TheoryBonusType.SpacecraftAndTravelDiscount:
            case TheoryBonusType.DroneCostDiscount:
            case TheoryBonusType.ProbeDuration:
            {
                double reductionPct = (1.0 - (1.0 / (1.0 + val))) * 100.0;
                string pctStr = reductionPct >= 99.0 ? $"{reductionPct:F2}%" : $"{reductionPct:F0}%";
                if (compact)
                {
                    return $"-{pctStr} {bonusLabel}";
                }
                string multStr = NumberFormatter.Format(1.0 + val, 1);
                return $"-{pctStr} {bonusLabel} (x{multStr})";
            }
            case TheoryBonusType.TapEfficiency:
            {
                double heatRedPct = (1.0 - (1.0 / (1.0 + val))) * 100.0;
                string heatPctStr = heatRedPct >= 99.0 ? $"{heatRedPct:F2}%" : $"{heatRedPct:F0}%";
                string boostStr = val >= 10.0 ? $"x{NumberFormatter.Format(1.0 + val, 1)}" : $"+{val * 100.0:F0}%";
                return compact
                    ? $"{boostStr} Pulsante / -{heatPctStr} Calore"
                    : $"{boostStr} Potenza Pulsante, -{heatPctStr} Calore";
            }
            default:
            {
                if (val >= 10.0)
                {
                    return $"x{NumberFormatter.Format(1.0 + val, 1)} {bonusLabel}";
                }
                return $"+{val * 100.0:F0}% {bonusLabel}";
            }
        }
    }

    private string GetBonusTypeDisplayName(TheoryBonusType bonusType, bool compact = false)
    {
        if (compact)
        {
            switch (bonusType)
            {
                case TheoryBonusType.StorageCapacity: return "Deposito";
                case TheoryBonusType.EmitterGrowthSpeed: return "Crescita";
                case TheoryBonusType.GlobalIncome: return "Prod. Globale";
                case TheoryBonusType.LogisticsCap: return "Logistica";
                case TheoryBonusType.ScientificNodesGain: return "Nodi Q.";
                case TheoryBonusType.OfflineProduction: return "Offline";
                case TheoryBonusType.AsteroidFrequency: return "Freq. Asteroidi";
                case TheoryBonusType.AsteroidIridiumReward: return "Iridio Ast.";
                case TheoryBonusType.ResearchCostDiscount: return "Costo Ricerche";
                case TheoryBonusType.SpacecraftAndTravelDiscount: return "Soglie Viaggi";
                case TheoryBonusType.DroneCostDiscount: return "Costo Sonde";
                case TheoryBonusType.CoolingDissipationBonus: return "Dissipazione";
                case TheoryBonusType.ProbeDuration: return "Durata Sonde";
                case TheoryBonusType.ProbeReward: return "Resa Sonde";
                case TheoryBonusType.TapEfficiency: return "Pulsante";
                case TheoryBonusType.EmitterCap: return "Cap Emettitori";
            }
        }

        switch (bonusType)
        {
            case TheoryBonusType.StorageCapacity: return "Capacità Deposito";
            case TheoryBonusType.EmitterGrowthSpeed: return "Crescita Emettitori";
            case TheoryBonusType.GlobalIncome: return "Produzione Globale";
            case TheoryBonusType.LogisticsCap: return "Capacità Logistica";
            case TheoryBonusType.ScientificNodesGain: return "Nodi Quantistici";
            case TheoryBonusType.OfflineProduction: return "Produzione Offline";
            case TheoryBonusType.AsteroidFrequency: return "Frequenza Asteroidi";
            case TheoryBonusType.AsteroidIridiumReward: return "Iridio da Asteroidi";
            case TheoryBonusType.ResearchCostDiscount: return "Costo Ricerche";
            case TheoryBonusType.SpacecraftAndTravelDiscount: return "Soglie Viaggio & Navi";
            case TheoryBonusType.DroneCostDiscount: return "Costo Energia Sonde";
            case TheoryBonusType.CoolingDissipationBonus: return "Dissipazione Termica";
            case TheoryBonusType.ProbeDuration: return "Durata Voli Sonde";
            case TheoryBonusType.ProbeReward: return "Resa Iridio & Dati Sonde";
            case TheoryBonusType.TapEfficiency: return "Efficienza Pulsante Energia";
            case TheoryBonusType.EmitterCap: return "Cap Massimo Emettitori";
            default: return bonusType.ToString();
        }
    }

    private string FormatNumber(BigDouble number)
    {
        return NumberFormatter.Format(number, 0);
    }
}