// --- File: _Scripts\UI\HangarUI.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnityEngine.Serialization;

public class HangarUI : MonoBehaviour
{
    public static HangarUI Instance { get; private set; }

    [Header("Riferimenti Pannello Principale")]
    [SerializeField] private GameObject menuPanel;
    public GameObject MenuPanel => menuPanel;
    public bool IsMenuOpen => (menuPanel != null && menuPanel.activeSelf) || (sectorDetailPopup != null && sectorDetailPopup.IsOpen);
    
    [Header("Modalità Sola Scheda Sonde")]
    [Tooltip("Se true, rimuove completamente la parte della mappa/radar dall'Hangar. L'Hangar conterra' esclusivamente la scheda delle sonde disponibili e in viaggio.")]
    public bool dedicatedDronesOnly = true;

    [Header("Navigazione Tabs")]
    [SerializeField] private Button tabRadarButton;
    [SerializeField] private Button tabDronesButton;
    [SerializeField] private GameObject radarTabPanel;
    [SerializeField] private GameObject dronesTabPanel;
    [SerializeField] private Image tabRadarHighlight;
    [SerializeField] private Image tabDronesHighlight;

    [Header("Colori Tabs (Inspector)")]
    [Tooltip("Colore sfondo del tasto per la scheda attiva")]
    [SerializeField] private Color activeTabBackgroundColor = new Color(0f, 0.75f, 1f, 1f);

    [Tooltip("Colore testo del tasto per la scheda attiva")]
    [SerializeField] private Color activeTabTextColor = Color.white;

    [Tooltip("Colore sfondo del tasto per la scheda inattiva")]
    [SerializeField] private Color inactiveTabBackgroundColor = new Color(0.15f, 0.2f, 0.28f, 1f);

    [Tooltip("Colore testo del tasto per la scheda inattiva")]
    [SerializeField] private Color inactiveTabTextColor = new Color(0.7f, 0.8f, 0.9f, 1f);

    [Header("Riferimenti Grafici Tasti (Opzionali - auto-assegnati se vuoti)")]
    [SerializeField] private Image tabRadarImage;
    [SerializeField] private TextMeshProUGUI tabRadarText;
    [SerializeField] private Image tabDronesImage;
    [SerializeField] private TextMeshProUGUI tabDronesText;

    [Header("Radar Cartografico")]
    public RadarCartograficoController radarController;

    [Header("Popup Dettaglio Settore")]
    public SectorDetailPopup sectorDetailPopup;

    [Header("Scheda [STATO SONDE]")]
    [FormerlySerializedAs("listContent")]
    [SerializeField] private Transform activeDronesContainer;
    [FormerlySerializedAs("slotPrefab")]
    [SerializeField] private ActiveDroneSlotUI activeDroneSlotPrefab;
    [FormerlySerializedAs("dronesAvailableText")]
    [SerializeField] private TextMeshProUGUI availableSlotsSummaryText;

    [Header("Collegamento Popup Risultati")]
    [SerializeField] private DroneResultPopup resultPopup;

    private List<ActiveDroneSlotUI> _spawnedSlots = new List<ActiveDroneSlotUI>();
    private bool _openedViaButton = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) Destroy(this);
        else Instance = this;

        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        if (dedicatedDronesOnly)
        {
            if (radarTabPanel != null) radarTabPanel.SetActive(false);
            if (tabRadarButton != null) tabRadarButton.gameObject.SetActive(false);
            if (tabRadarHighlight != null) tabRadarHighlight.gameObject.SetActive(false);
            if (dronesTabPanel != null) dronesTabPanel.SetActive(true);
            if (tabDronesHighlight != null) tabDronesHighlight.gameObject.SetActive(true);
            ApplyTabColors(false);
            RefreshDronesTab();
            return;
        }
        bool isRadar = dronesTabPanel == null || !dronesTabPanel.activeSelf;
        ApplyTabColors(isRadar);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!gameObject.activeInHierarchy) return;
        ResolveReferences();
        bool isRadar = dronesTabPanel == null || !dronesTabPanel.activeSelf;
        ApplyTabColors(isRadar);
    }
#endif

    private void Start()
    {
        // Spegniamo il pannello all'avvio SOLO se non è stato appena aperto dal bottone
        if (!_openedViaButton && menuPanel != null)
        {
            menuPanel.SetActive(false);
        }

        if (menuPanel != null && UIManager.Instance != null) 
        {
            UIManager.Instance.RegisterMenu(menuPanel);
        }

        if (tabRadarButton != null)
        {
            tabRadarButton.onClick.RemoveAllListeners();
            tabRadarButton.onClick.AddListener(OpenHoloMap);
        }

        if (tabDronesButton != null)
        {
            tabDronesButton.onClick.RemoveAllListeners();
            tabDronesButton.onClick.AddListener(SwitchToDronesTab);
        }

        if (radarController == null && radarTabPanel != null)
        {
            radarController = radarTabPanel.GetComponentInChildren<RadarCartograficoController>(true);
        }

        if (radarController != null)
        {
            radarController.OnSectorSelected += HandleSectorClicked;
        }

        if (sectorDetailPopup == null)
        {
            sectorDetailPopup = GetComponentInChildren<SectorDetailPopup>(true);
            if (sectorDetailPopup == null)
            {
                sectorDetailPopup = FindFirstObjectByType<SectorDetailPopup>(FindObjectsInactive.Include);
            }
        }

        // Scheda iniziale predefinita dell'Hangar: Stato Sonde (Flotta)
        SwitchToDronesTab();
    }

    private void OnDestroy()
    {
        if (radarController != null)
        {
            radarController.OnSectorSelected -= HandleSectorClicked;
        }
    }

    /// <summary>
    /// Apre la finestra Hangar (apre direttamente la scheda sonde/flotta).
    /// </summary>
    public void OpenMenu(bool forceRadarTab = false)
    {
        if (forceRadarTab || dedicatedDronesOnly)
        {
            OpenHoloMap();
            return;
        }

        if (menuPanel == null) return;

        _openedViaButton = true;

        if (sectorDetailPopup != null && sectorDetailPopup.IsOpen)
        {
            sectorDetailPopup.Close(reopenHangar: false);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.CloseAllMenusExcept(menuPanel);
        }

        UIPopupEffect effect = menuPanel.GetComponent<UIPopupEffect>();
        if (!menuPanel.activeSelf)
        {
            menuPanel.SetActive(true);
        }
        else if (effect != null && effect.IsClosing)
        {
            menuPanel.SetActive(false);
            menuPanel.SetActive(true);
        }

        SwitchToDronesTab();

        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.NotifyHangarOpened();
        }
    }

    /// <summary>
    /// Chiude la finestra Hangar.
    /// </summary>
    public void CloseMenu(bool closeSubPopups = true)
    {
        if (menuPanel == null) return;

        if (closeSubPopups && sectorDetailPopup != null && sectorDetailPopup.IsOpen)
        {
            sectorDetailPopup.Close(reopenHangar: false);
        }

        if (menuPanel.activeSelf)
        {
            UIPopupEffect effect = menuPanel.GetComponent<UIPopupEffect>();
            if (effect != null)
            {
                effect.Close();
            }
            else
            {
                menuPanel.SetActive(false);
            }
        }
    }

    public void ToggleMenu()
    {
        if (dedicatedDronesOnly)
        {
            if (PlanetOrbitCamera.Instance != null)
            {
                PlanetOrbitCamera.Instance.ToggleHoloMap();
            }
            else
            {
                OpenHoloMap();
            }
            return;
        }

        if (menuPanel == null) return;
        
        _openedViaButton = true;

        UIPopupEffect effect = menuPanel.GetComponent<UIPopupEffect>();
        bool isPanelOpen = menuPanel.activeSelf && (effect == null || !effect.IsClosing);

        if (!isPanelOpen)
        {
            OpenMenu(forceRadarTab: false);
        }
        else
        {
            CloseMenu(closeSubPopups: true);
        }
    }

    /// <summary>
    /// Apre direttamente la finestra Hangar visualizzando la scheda di stato delle sonde.
    /// </summary>
    public void OpenDronesTab()
    {
        if (dedicatedDronesOnly)
        {
            if (DroneManager.Instance != null)
            {
                DroneManager.Instance.OpenDroneStatusPanel();
            }
            else
            {
                OpenHoloMap();
            }
            return;
        }

        if (menuPanel == null) return;

        _openedViaButton = true;

        if (sectorDetailPopup != null && sectorDetailPopup.IsOpen)
        {
            sectorDetailPopup.Close(reopenHangar: false);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.CloseAllMenusExcept(menuPanel);
        }

        UIPopupEffect effect = menuPanel.GetComponent<UIPopupEffect>();
        if (!menuPanel.activeSelf)
        {
            menuPanel.SetActive(true);
        }
        else if (effect != null && effect.IsClosing)
        {
            menuPanel.SetActive(false);
            menuPanel.SetActive(true);
        }

        SwitchToDronesTab();

        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.NotifyHangarOpened();
        }
    }

    /// <summary>
    /// Avvia la transizione cinematografica verso la Mappa Olografica 3D a schermo intero.
    /// </summary>
    public void OpenHoloMap()
    {
        CloseMenu(closeSubPopups: true);
        if (PlanetOrbitCamera.Instance != null)
        {
            PlanetOrbitCamera.Instance.StartTransitionToHoloMap();
        }
        else if (HolographicMap3DController.Instance != null)
        {
            HolographicMap3DController.Instance.EnterFullscreenMapMode();
        }
    }

    public void SwitchToRadarTab()
    {
        if (dedicatedDronesOnly)
        {
            OpenHoloMap();
            return;
        }
        SetTabVisual(isRadar: true);
        if (radarController != null)
        {
            radarController.RefreshRadarView();
        }
    }

    public void SwitchToDronesTab()
    {
        if (sectorDetailPopup != null && sectorDetailPopup.IsOpen)
        {
            sectorDetailPopup.Close(reopenHangar: false);
        }
        SetTabVisual(isRadar: false);
        RefreshDronesTab();
    }

    private void SetTabVisual(bool isRadar)
    {
        if (dedicatedDronesOnly)
        {
            if (radarTabPanel != null) radarTabPanel.SetActive(false);
            if (dronesTabPanel != null) dronesTabPanel.SetActive(true);
            if (tabRadarButton != null) tabRadarButton.gameObject.SetActive(false);
            if (tabRadarHighlight != null) tabRadarHighlight.gameObject.SetActive(false);
            if (tabDronesHighlight != null) tabDronesHighlight.gameObject.SetActive(true);
            ApplyButtonVisual(tabDronesButton, tabDronesImage, tabDronesText, isActive: true);
            return;
        }

        if (radarTabPanel != null) radarTabPanel.SetActive(isRadar);
        if (dronesTabPanel != null) dronesTabPanel.SetActive(!isRadar);

        if (tabRadarHighlight != null)
        {
            tabRadarHighlight.gameObject.SetActive(isRadar);
        }
        if (tabDronesHighlight != null)
        {
            tabDronesHighlight.gameObject.SetActive(!isRadar);
        }

        ApplyTabColors(isRadar);
    }

    private void ApplyTabColors(bool isRadar)
    {
        ResolveReferences();

        if (dedicatedDronesOnly)
        {
            if (tabRadarButton != null) tabRadarButton.gameObject.SetActive(false);
            ApplyButtonVisual(tabDronesButton, tabDronesImage, tabDronesText, isActive: true);
            return;
        }

        // Scheda Mappa 3D: attiva se isRadar == true
        ApplyButtonVisual(tabRadarButton, tabRadarImage, tabRadarText, isActive: isRadar);

        // Scheda Stato Sonde: attiva se isRadar == false
        ApplyButtonVisual(tabDronesButton, tabDronesImage, tabDronesText, isActive: !isRadar);
    }

    private void ApplyButtonVisual(Button button, Image bgImage, TextMeshProUGUI labelText, bool isActive)
    {
        Color targetBgColor = isActive ? activeTabBackgroundColor : inactiveTabBackgroundColor;
        Color targetTextColor = isActive ? activeTabTextColor : inactiveTabTextColor;

        if (bgImage != null)
        {
            bgImage.color = targetBgColor;
            if (bgImage.canvasRenderer != null)
            {
                bgImage.canvasRenderer.SetColor(Color.white);
            }
        }

        if (labelText != null)
        {
            labelText.color = targetTextColor;
        }

        if (button != null && button.transition == Selectable.Transition.ColorTint)
        {
            ColorBlock cb = button.colors;
            cb.normalColor = Color.white;
            cb.selectedColor = Color.white;
            button.colors = cb;
        }
    }

    public void ResolveReferences()
    {
        if (menuPanel == null)
        {
            menuPanel = gameObject;
        }

        if (tabRadarButton == null)
        {
            Button[] buttons = GetComponentsInChildren<Button>(true);
            foreach (var btn in buttons)
            {
                if (btn.name.IndexOf("Radar", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tabRadarButton = btn;
                    break;
                }
            }
        }

        if (tabDronesButton == null)
        {
            Button[] buttons = GetComponentsInChildren<Button>(true);
            foreach (var btn in buttons)
            {
                if (btn.name.IndexOf("Drone", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    btn.name.IndexOf("Sonde", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tabDronesButton = btn;
                    break;
                }
            }
        }

        if (tabRadarImage == null && tabRadarButton != null)
        {
            tabRadarImage = tabRadarButton.targetGraphic as Image;
            if (tabRadarImage == null) tabRadarImage = tabRadarButton.GetComponent<Image>();
        }

        if (tabRadarText == null && tabRadarButton != null)
        {
            tabRadarText = tabRadarButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (tabDronesImage == null && tabDronesButton != null)
        {
            tabDronesImage = tabDronesButton.targetGraphic as Image;
            if (tabDronesImage == null) tabDronesImage = tabDronesButton.GetComponent<Image>();
        }

        if (tabDronesText == null && tabDronesButton != null)
        {
            tabDronesText = tabDronesButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    public void RefreshDronesTab()
    {
        if (DroneManager.Instance == null) return;

        UpdateSummaryText();

        if (activeDronesContainer == null || activeDroneSlotPrefab == null) return;

        // Pulizia degli slot istanziati in precedenza: disattiviamo subito per evitare salti di layout
        foreach (Transform child in activeDronesContainer)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        _spawnedSlots.Clear();

        int totalSlots = DroneManager.Instance.unlockedSlots;

        // Genera esattamente unlockedSlots istanze
        for (int i = 0; i < totalSlots; i++)
        {
            int slotIdx = i;
            var activeData = DroneManager.Instance.activeDrones.Find(d => d.slotIndex == slotIdx);

            var newSlot = Instantiate(activeDroneSlotPrefab, activeDronesContainer);
            newSlot.transform.localScale = Vector3.one;
            newSlot.Setup(slotIdx, activeData, () => OnClaimClicked(slotIdx));
            _spawnedSlots.Add(newSlot);
        }

        ResetScrollToTop();
    }

    private void ResetScrollToTop()
    {
        if (activeDronesContainer == null) return;

        Canvas.ForceUpdateCanvases();

        RectTransform contentRt = activeDronesContainer as RectTransform;
        if (contentRt != null)
        {
            contentRt.anchoredPosition = new Vector2(contentRt.anchoredPosition.x, 0f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
        }

        ScrollRect scrollRect = activeDronesContainer.GetComponentInParent<ScrollRect>();
        if (scrollRect != null)
        {
            scrollRect.velocity = Vector2.zero;
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 1f;
        }

        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(ResetScrollToTopDelayed());
        }
    }

    private System.Collections.IEnumerator ResetScrollToTopDelayed()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (activeDronesContainer != null)
        {
            RectTransform contentRt = activeDronesContainer as RectTransform;
            if (contentRt != null)
            {
                contentRt.anchoredPosition = new Vector2(contentRt.anchoredPosition.x, 0f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
            }

            ScrollRect scrollRect = activeDronesContainer.GetComponentInParent<ScrollRect>();
            if (scrollRect != null)
            {
                scrollRect.velocity = Vector2.zero;
                scrollRect.StopMovement();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }
    }

    private void Update()
    {
        if (menuPanel != null && menuPanel.activeSelf)
        {
            if (dronesTabPanel == null || dronesTabPanel.activeSelf)
            {
                UpdateSummaryText();
            }
        }
    }

    private void UpdateSummaryText()
    {
        if (availableSlotsSummaryText == null || DroneManager.Instance == null) return;

        int totalDrones = DroneManager.Instance.unlockedSlots;
        int busyDrones = DroneManager.Instance.activeDrones.Count;
        int freeDrones = Mathf.Max(0, totalDrones - busyDrones);

        availableSlotsSummaryText.text = $"SONDE DISPONIBILI: {freeDrones}/{totalDrones}";
    }

    private void HandleSectorClicked(SectorTargetSO sector)
    {
        if (sector == null) return;
        if (sectorDetailPopup != null)
        {
            // Chiude il pannello Hangar e apre il popup di dettaglio settore
            CloseMenu(closeSubPopups: false);
            sectorDetailPopup.Open(sector);
        }
        else
        {
            Debug.Log($"[HangarUI] {sector.targetName} selezionato!");
        }
    }

    private void OnClaimClicked(int slotIndex)
    {
        if (DroneManager.Instance == null) return;

        var droneData = DroneManager.Instance.activeDrones.Find(d => d.slotIndex == slotIndex);
        if (droneData == null) return;

        // Chiude eventuale terminale di bordo attivo per non sovrapporre testi all'HUD inferiore
        if (ShipTerminalController.Instance != null)
        {
            ShipTerminalController.Instance.CloseTerminal();
        }

        if (resultPopup != null)
        {
            if (!DroneManager.Instance.PrepareDroneClaim(droneData, out DroneManager.DroneTripResult previewResult))
            {
                return;
            }

            resultPopup.Show(previewResult, () =>
            {
                DroneManager.Instance.CommitDroneClaim(droneData);
                RefreshDronesTab();
            });
        }
        else
        {
            DroneManager.Instance.ClaimDrone(droneData, (result) =>
            {
                if (ShipTerminalController.Instance != null)
                {
                    string sectorName = droneData.targetData != null ? droneData.targetData.targetName : "Settore";
                    ShipTerminalController.Instance.ShowLog($"SONDA RIENTRATA DA {sectorName.ToUpper()}.", LogCategory.Logistics, true);
                }

                RefreshDronesTab();
            });
        }
    }
}
