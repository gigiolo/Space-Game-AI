// --- File: _Scripts\UI\SectorDetailPopup.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BreakInfinity;
using System;
using System.Collections;
using System.Collections.Generic;

public class SectorDetailPopup : MonoBehaviour
{
    [Header("Riferimenti Pannello Popup")]
    [SerializeField] private GameObject popupRoot;
    [SerializeField] private RectTransform windowRect;
    [Tooltip("Se attivo (default), centra la finestra nello schermo (pivot 0.5, 0.5 e anchoredPosition zero).")]
    [SerializeField] private bool autoCenterOnEnable = true;

    [Header("Informazioni Settore")]
    [SerializeField] private Image sectorIcon;
    [SerializeField] private TextMeshProUGUI sectorTitleText;
    [SerializeField] private TextMeshProUGUI sectorDescriptionText;
    [SerializeField] private TextMeshProUGUI distanceText;

    [Header("Progressione e Scansioni")]
    [SerializeField] private TextMeshProUGUI scanProgressText;
    [SerializeField] private Slider scanProgressBar;

    [Header("Costi e Tempi di Lancio")]
    [Tooltip("Contenitore opzionale (icona + valore) per il costo in Energia")]
    [SerializeField] private GameObject energyCostGroup;
    [Tooltip("Icona opzionale del costo in Energia")]
    [SerializeField] private Image energyCostIcon;
    [Tooltip("Testo costo energia (o valore numerico se affiancato all'icona energia)")]
    [SerializeField] private TextMeshProUGUI energyCostText;
    [Tooltip("Contenitore opzionale (icona + valore) per il costo in Iridio")]
    [SerializeField] private GameObject iridiumCostGroup;
    [Tooltip("Icona opzionale del costo in Iridio")]
    [SerializeField] private Image iridiumCostIcon;
    [Tooltip("Testo costo iridio (mostrato come numero affiancato all'icona iridio)")]
    [SerializeField] private TextMeshProUGUI iridiumCostText;
    [SerializeField] private TextMeshProUGUI flightDurationText;
    [SerializeField] private TextMeshProUGUI iridiumRewardText;

    [Header("Condizioni Spaziali / Meteo di Settore")]
    [SerializeField] private GameObject conditionGroup;
    [SerializeField] private TextMeshProUGUI textConditionTitle;
    [SerializeField] private TextMeshProUGUI textConditionDesc;
    [SerializeField] private TextMeshProUGUI textTimeRemaining;

    [Header("Teoria Fisica Esclusiva")]
    [SerializeField] private GameObject theoryRewardGroup;
    [SerializeField] private Image theoryIcon;
    [SerializeField] private TextMeshProUGUI theoryNameText;
    [SerializeField] private Transform theorySlotsContainer;
    [SerializeField] private ArtifactSlotUI theorySlotPrefab;
    [SerializeField] private Vector2 theorySlotCellSize = new Vector2(120f, 120f);
    [SerializeField] private Vector2 theorySlotSpacing = new Vector2(12f, 12f);

    [Header("Stato Settore Completato (100%)")]
    [SerializeField] private GameObject completedStatusGroup;
    [SerializeField] private TextMeshProUGUI passiveRewardText;

    [Header("Controlli Interazione")]
    [SerializeField] private Button launchButton;
    [SerializeField] private TextMeshProUGUI launchButtonLabel;
    [SerializeField] private Button closeButton;

    private SectorTargetSO currentSector;
    private bool _isOpen = false;
    public bool IsOpen => _isOpen;
    private long _lastTimeBucket = -1;
    private float _timerUpdateInterval = 0.5f;
    private float _timerUpdateCooldown = 0f;
    private bool _isCurrentCompleted = false;
    private bool _isCurrentColonized = false;
    private BigDouble _cachedFinalCost = 0;
    private Coroutine _prepareRoutine = null;
    private readonly List<GameObject> _spawnedTheorySlots = new List<GameObject>();

    private HangarUI GetHangarUI()
    {
        if (HangarUI.Instance != null) return HangarUI.Instance;
        return FindFirstObjectByType<HangarUI>(FindObjectsInactive.Include);
    }

    private void Awake()
    {
        if (popupRoot == null) popupRoot = gameObject;
        if (windowRect == null && popupRoot != null)
        {
            Transform win = popupRoot.transform.Find("Window");
            if (win != null) windowRect = win.GetComponent<RectTransform>();
        }
        CenterWindow();
        SetupButtons();
    }

    private void OnEnable()
    {
        if (autoCenterOnEnable)
        {
            CenterWindow();
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated -= UpdateLaunchButtonState;
            GameManager.Instance.OnEconomyUpdated += UpdateLaunchButtonState;
        }
    }

    public void CenterWindow()
    {
        if (windowRect != null)
        {
            windowRect.anchorMin = new Vector2(0.5f, 0.5f);
            windowRect.anchorMax = new Vector2(0.5f, 0.5f);
            windowRect.pivot = new Vector2(0.5f, 0.5f);
            windowRect.anchoredPosition = Vector2.zero;
        }
    }

    private void OnDisable()
    {
        _isOpen = false;
        if (_prepareRoutine != null)
        {
            StopCoroutine(_prepareRoutine);
            _prepareRoutine = null;
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated -= UpdateLaunchButtonState;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated -= UpdateLaunchButtonState;
        }
    }

    private void Update()
    {
        if (!_isOpen || currentSector == null) return;

        UpdateLaunchButtonState();

        _timerUpdateCooldown -= Time.unscaledDeltaTime;
        if (_timerUpdateCooldown <= 0f)
        {
            _timerUpdateCooldown = _timerUpdateInterval;

            if (_isCurrentColonized)
            {
                RefreshColonyShipmentText();
            }

            if (SectorConditionManager.Instance != null)
            {
                long windowSec = Mathf.Max(60, SectorConditionManager.Instance.RotationWindowMinutes * 60);
                long currentBucket = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / windowSec;

                // Se la finestra temporale è scaduta, aggiorna la condizione attiva in tempo reale e ricalcola il layout
                if (currentBucket != _lastTimeBucket)
                {
                    _lastTimeBucket = currentBucket;
                    RefreshSectorConditionView(_isCurrentCompleted);
                    AdjustLayoutAndCenter();
                }
                else if (textTimeRemaining != null)
                {
                    textTimeRemaining.text = $"Rotazione tra: {SectorConditionManager.Instance.FormatTimeRemaining()}";
                }
            }
        }
    }

    private void SetupButtons()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() => Close(reopenHangar: true));
        }

        if (launchButton != null)
        {
            launchButton.onClick.RemoveAllListeners();
            launchButton.onClick.AddListener(OnLaunchClicked);
        }
    }

    private void Start()
    {
        if (popupRoot == null) popupRoot = gameObject;

        if (UIManager.Instance != null && popupRoot != null)
        {
            UIManager.Instance.RegisterMenu(popupRoot);
        }

        // All'avvio della scena il popup deve essere chiuso solo se non è già stato aperto programmaticamente
        if (!_isOpen && popupRoot != null && popupRoot.activeSelf)
        {
            popupRoot.SetActive(false);
        }
    }

    public void Open(SectorTargetSO sector)
    {
        _isOpen = true;
        currentSector = sector;
        if (currentSector == null) return;

        if (popupRoot == null) popupRoot = gameObject;

        // Se popupRoot è accidentalmente figlio di MenuPanel, spostalo sul genitore (es. MainHUD)
        // per evitare che venga disattivato quando l'Hangar viene chiuso
        HangarUI hangar = GetHangarUI();
        if (hangar != null && hangar.MenuPanel != null && popupRoot.transform.IsChildOf(hangar.MenuPanel.transform))
        {
            popupRoot.transform.SetParent(hangar.MenuPanel.transform.parent, false);
            popupRoot.transform.SetAsLastSibling();
        }

        // Chiude il pannello Hangar quando si apre il popup SectorDetailPopup
        if (hangar != null)
        {
            hangar.CloseMenu(closeSubPopups: false);
        }

        SetupButtons();

        // 1. Recupero stato da DroneManager
        SectorProgressSaveData progress = null;
        int scans = 0;
        bool isCompleted = false;
        bool isColonized = false;
        int colProbes = 0;
        int reqColProbes = currentSector.GetEffectiveRequiredColonizationProbes();

        if (DroneManager.Instance != null && DroneManager.Instance.sectorDatabase != null)
        {
            if (DroneManager.Instance.sectorDatabase.TryGetValue(currentSector.id, out progress))
            {
                scans = progress.currentScans;
                isCompleted = progress.isCompleted;
                isColonized = progress.isColonized;
                colProbes = progress.currentColonizationProbes;
            }
        }

        _isCurrentColonized = isColonized;

        // 2. Dati generali del settore
        if (sectorTitleText != null)
        {
            if (isColonized)
            {
                sectorTitleText.text = $"<color=#00FFAA>★ {currentSector.targetName.ToUpper()} ★</color>";
            }
            else if (isCompleted)
            {
                sectorTitleText.text = $"<color=#FFD700>-- {currentSector.targetName.ToUpper()} --</color>";
            }
            else
            {
                sectorTitleText.text = $"-- {currentSector.targetName.ToUpper()} --";
            }
        }

        if (sectorDescriptionText != null)
        {
            if (isColonized)
            {
                if (currentSector.celestialType == SectorCelestialType.RemoteStar && progress != null && progress.isWormholeOpen)
                {
                    sectorDescriptionText.text = $"{currentSector.description}\n<color=#00FFFF><b>[WORMHOLE ATTIVO]</b> Sfera di Dyson al 100%: rotte remote a velocità quadruplicata (-75% durata)!</color>";
                }
                else
                {
                    sectorDescriptionText.text = $"{currentSector.description}\n<color=#00FFAA>Colonia Operativa al 100%</color>";
                }
            }
            else if (currentSector.celestialType == SectorCelestialType.Singularity)
            {
                sectorDescriptionText.text = $"{currentSector.description}\n<color=#A020F0><b>[POZZO GRAVITAZIONALE]</b> Dilatazione temporale ({currentSector.GetTimeDilationSimulatedHours():F1}h simulate). Rilascia una Crono-Capsula di energia al rientro.</color>";
            }
            else if (isCompleted)
            {
                sectorDescriptionText.text = $"{currentSector.description}\n<color=#FFD700>Rotta Cartografata | Pronto per l'insediamento coloniale.</color>";
            }
            else
            {
                sectorDescriptionText.text = currentSector.description;
            }
        }

        if (sectorIcon != null)
        {
            if (currentSector.icon != null)
            {
                sectorIcon.gameObject.SetActive(true);
                sectorIcon.sprite = currentSector.icon;
            }
            else
            {
                sectorIcon.gameObject.SetActive(false);
            }
        }

        if (distanceText != null)
        {
            distanceText.text = $"Distanza: {currentSector.distanceLightYears:F2} Anni Luce | Fascia {currentSector.tierDistanceLevel}";
        }

        // 3. Progresso di scansione / colonizzazione
        if (isColonized)
        {
            if (scanProgressBar != null) scanProgressBar.value = 1f;
            if (scanProgressText != null)
            {
                scanProgressText.text = currentSector.celestialType == SectorCelestialType.RemoteStar
                    ? $"Colonia Stellare | Sfera di Dyson: {(progress != null ? progress.dysonSphereProgress : 0):F0}%"
                    : $"Colonia Fondata (Colonizzazione 100%)";
            }
        }
        else if (isCompleted)
        {
            float colRatio = Mathf.Clamp01((float)colProbes / Mathf.Max(1, reqColProbes));
            if (scanProgressBar != null) scanProgressBar.value = colRatio;
            if (scanProgressText != null)
            {
                scanProgressText.text = currentSector.celestialType == SectorCelestialType.RemoteStar
                    ? $"Moduli Dyson: {colProbes} / {reqColProbes} ({(int)(colRatio * 100)}%)"
                    : $"Moduli Coloniali: {colProbes} / {reqColProbes} ({(int)(colRatio * 100)}%)";
            }
        }
        else
        {
            float progressRatio = Mathf.Clamp01((float)scans / Mathf.Max(1, currentSector.requiredScans));
            if (scanProgressBar != null) scanProgressBar.value = progressRatio;
            if (scanProgressText != null)
            {
                scanProgressText.text = $"Scansioni: {scans} / {currentSector.requiredScans} ({(int)(progressRatio * 100)}%)";
            }
        }

        // 4. Teorie fisiche recuperabili (sempre visibili come icone centrate e cliccabili)
        RefreshTheorySlotsView();

        // 5. Configurazione per stato completato / colonia
        if (isColonized)
        {
            if (completedStatusGroup != null) completedStatusGroup.SetActive(true);
            RefreshColonyShipmentText();
        }
        else if (isCompleted)
        {
            if (completedStatusGroup != null) completedStatusGroup.SetActive(true);
            if (passiveRewardText != null)
            {
                passiveRewardText.text = "Rotta Cartografata | Pronto per l'insediamento coloniale.";
            }
        }
        else
        {
            if (completedStatusGroup != null) completedStatusGroup.SetActive(false);
        }

        // 6. Costi e parametri di visualizzazione
        if (isColonized)
        {
            BigDouble baseCost = BigDouble.Parse(currentSector.fixedEnergyCost);
            double discountBonus = DroneManager.Instance != null 
                ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.DroneCostDiscount) 
                : 0;
            _cachedFinalCost = discountBonus > 0 ? (baseCost / (1.0 + discountBonus)) : baseCost;
            if (GameManager.Instance != null && GameManager.Instance.globalProbeCostMultiplier > 0)
            {
                _cachedFinalCost *= GameManager.Instance.globalProbeCostMultiplier;
            }

            if (energyCostText != null)
            {
                if (iridiumCostText != null)
                {
                    energyCostText.text = FormatNumber(_cachedFinalCost);
                }
                else
                {
                    energyCostText.text = $"Costo Ricerca: {FormatNumber(_cachedFinalCost)} Energia";
                }
            }

            if (iridiumCostGroup != null)
            {
                iridiumCostGroup.SetActive(false);
            }
            else if (iridiumCostText != null)
            {
                iridiumCostText.text = "";
            }

            if (flightDurationText != null)
            {
                float stationDurMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetProbeDurationMultiplier() : 1.0f;
                float wormholeMult = DroneManager.Instance != null ? DroneManager.Instance.GetWormholeDurationMultiplier(currentSector) : 1.0f;
                float probeDurMult = (GameManager.Instance != null && GameManager.Instance.globalProbeDurationMultiplier > 0)
                    ? GameManager.Instance.globalProbeDurationMultiplier
                    : 1.0f;
                TimeSpan t = TimeSpan.FromSeconds(currentSector.durationSeconds * stationDurMult * wormholeMult * probeDurMult);
                string baseDuration = t.TotalHours >= 1 
                    ? $"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}" 
                    : $"{t.Minutes:D2}:{t.Seconds:D2}";
                flightDurationText.text = wormholeMult < 1.0f 
                    ? $"Durata: {baseDuration} <color=#00FFFF>(Wormhole -75%)</color>" 
                    : $"Durata: {baseDuration}";
            }
        }
        else if (isCompleted)
        {
            BigDouble colCost = currentSector.GetColonizationEnergyCost();
            int colIri = currentSector.GetColonizationIridiumCost();
            if (energyCostText != null)
            {
                if (iridiumCostText != null)
                {
                    energyCostText.text = FormatNumber(colCost);
                }
                else
                {
                    energyCostText.text = $"Costo Modulo: {FormatNumber(colCost)} E | {colIri} Iridio";
                }
            }
            if (iridiumCostText != null)
            {
                iridiumCostText.text = colIri > 0 ? FormatNumber(colIri, 0) : "0";
            }
            if (iridiumCostGroup != null)
            {
                iridiumCostGroup.SetActive(colIri > 0);
            }
            if (flightDurationText != null)
            {
                float stationDurMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetProbeDurationMultiplier() : 1.0f;
                float wormholeMult = DroneManager.Instance != null ? DroneManager.Instance.GetWormholeDurationMultiplier(currentSector) : 1.0f;
                float probeDurMult = (GameManager.Instance != null && GameManager.Instance.globalProbeDurationMultiplier > 0)
                    ? GameManager.Instance.globalProbeDurationMultiplier
                    : 1.0f;
                TimeSpan t = TimeSpan.FromSeconds(currentSector.durationSeconds * stationDurMult * wormholeMult * probeDurMult);
                string baseDuration = t.TotalHours >= 1 
                    ? $"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}" 
                    : $"{t.Minutes:D2}:{t.Seconds:D2}";
                flightDurationText.text = wormholeMult < 1.0f 
                    ? $"Durata: {baseDuration} <color=#00FFFF>(Wormhole -75%)</color>" 
                    : $"Durata: {baseDuration}";
            }
        }
        else
        {
            BigDouble baseCost = BigDouble.Parse(currentSector.fixedEnergyCost);
            double discountBonus = DroneManager.Instance != null 
                ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.DroneCostDiscount) 
                : 0;
            _cachedFinalCost = discountBonus > 0 ? (baseCost / (1.0 + discountBonus)) : baseCost;
            if (GameManager.Instance != null && GameManager.Instance.globalProbeCostMultiplier > 0)
            {
                _cachedFinalCost *= GameManager.Instance.globalProbeCostMultiplier;
            }

            if (energyCostText != null)
            {
                if (iridiumCostText != null)
                {
                    energyCostText.text = FormatNumber(_cachedFinalCost);
                }
                else
                {
                    energyCostText.text = $"Costo: {FormatNumber(_cachedFinalCost)} Energia";
                }
            }

            if (iridiumCostGroup != null)
            {
                iridiumCostGroup.SetActive(false);
            }
            else if (iridiumCostText != null)
            {
                iridiumCostText.text = "";
            }

            if (flightDurationText != null)
            {
                float stationDurMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetProbeDurationMultiplier() : 1.0f;
                float wormholeMult = DroneManager.Instance != null ? DroneManager.Instance.GetWormholeDurationMultiplier(currentSector) : 1.0f;
                float probeDurMult = (GameManager.Instance != null && GameManager.Instance.globalProbeDurationMultiplier > 0)
                    ? GameManager.Instance.globalProbeDurationMultiplier
                    : 1.0f;
                TimeSpan t = TimeSpan.FromSeconds(currentSector.durationSeconds * stationDurMult * wormholeMult * probeDurMult);
                string baseDuration = t.TotalHours >= 1 
                    ? $"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}" 
                    : $"{t.Minutes:D2}:{t.Seconds:D2}";
                flightDurationText.text = wormholeMult < 1.0f 
                    ? $"Durata: {baseDuration} <color=#00FFFF>(Wormhole -75%)</color>" 
                    : $"Durata: {baseDuration}";
            }
        }

        // Verifica e aggiornamento reattivo dello stato del pulsante
        UpdateLaunchButtonState();

        // 7. Aggiornamento modulo Condizioni Spaziali / Meteo di Settore
        if (SectorConditionManager.Instance != null)
        {
            long windowSec = Mathf.Max(60, SectorConditionManager.Instance.RotationWindowMinutes * 60);
            _lastTimeBucket = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / windowSec;
        }
        RefreshSectorConditionView(isCompleted);

        // 8. Preparazione grafica popup: calcolo dimensioni (ContentSizeFitter) e centratura PRIMA della visualizzazione a video
        PrepareAndOpen();
    }

    private void RefreshTheorySlotsView()
    {
        ClearSpawnedTheorySlots();

        if (theoryIcon != null) theoryIcon.gameObject.SetActive(false);
        if (theoryNameText != null) theoryNameText.gameObject.SetActive(false);

        if (theoryRewardGroup == null || currentSector == null || currentSector.theoryPool == null)
        {
            if (theoryRewardGroup != null) theoryRewardGroup.SetActive(false);
            return;
        }

        List<PhysicalTheorySO> theories = new List<PhysicalTheorySO>();
        for (int i = 0; i < currentSector.theoryPool.Count; i++)
        {
            var item = currentSector.theoryPool[i];
            if (item != null && item.theory != null && !theories.Contains(item.theory))
            {
                theories.Add(item.theory);
            }
        }

        if (theories.Count == 0)
        {
            theoryRewardGroup.SetActive(false);
            return;
        }

        theoryRewardGroup.SetActive(true);

        Transform container = EnsureTheorySlotsContainer();
        ArtifactSlotUI slotPrefab = theorySlotPrefab != null ? theorySlotPrefab : ArtifactsMenuUI.GetDefaultSlotPrefab();

        if (container == null || slotPrefab == null)
        {
            Debug.LogWarning("[SectorDetailPopup] Container o prefab ArtifactSlotUI mancante per le teorie.");
            return;
        }

        for (int i = 0; i < theories.Count; i++)
        {
            PhysicalTheorySO theory = theories[i];
            ArtifactSlotUI slot = Instantiate(slotPrefab, container, false);
            slot.name = $"SectorTheorySlot_{theory.id}";
            slot.transform.localScale = Vector3.one;
            slot.gameObject.SetActive(true);

            PhysicalTheorySO capturedTheory = theory;
            ArtifactsMenuUI.ConfigureTheorySlotButton(slot, theory, () => OnTheorySlotClicked(capturedTheory));

            _spawnedTheorySlots.Add(slot.gameObject);
        }
    }

    private void ClearSpawnedTheorySlots()
    {
        for (int i = _spawnedTheorySlots.Count - 1; i >= 0; i--)
        {
            GameObject slotGo = _spawnedTheorySlots[i];
            if (slotGo != null)
            {
                slotGo.SetActive(false);
                slotGo.transform.SetParent(null, false);
                Destroy(slotGo);
            }
        }
        _spawnedTheorySlots.Clear();
    }

    private Transform EnsureTheorySlotsContainer()
    {
        if (theoryRewardGroup == null) return null;

        HorizontalLayoutGroup groupHlg = theoryRewardGroup.GetComponent<HorizontalLayoutGroup>();
        if (groupHlg != null)
        {
            groupHlg.padding = new RectOffset(12, 12, 10, 10);
            groupHlg.childAlignment = TextAnchor.MiddleCenter;
            groupHlg.childControlWidth = true;
            groupHlg.childControlHeight = true;
            groupHlg.childForceExpandWidth = true;
            groupHlg.childForceExpandHeight = false;
        }

        LayoutElement groupLe = theoryRewardGroup.GetComponent<LayoutElement>();
        if (groupLe != null)
        {
            groupLe.minHeight = -1f;
            groupLe.preferredHeight = -1f;
        }

        ContentSizeFitter groupCsf = theoryRewardGroup.GetComponent<ContentSizeFitter>();
        if (groupCsf == null) groupCsf = theoryRewardGroup.AddComponent<ContentSizeFitter>();
        groupCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        groupCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (theorySlotsContainer == null)
        {
            Transform existing = theoryRewardGroup.transform.Find("TheorySlotsContainer");
            if (existing != null)
            {
                theorySlotsContainer = existing;
            }
            else
            {
                GameObject containerGo = new GameObject(
                    "TheorySlotsContainer",
                    typeof(RectTransform),
                    typeof(GridLayoutGroup),
                    typeof(ContentSizeFitter),
                    typeof(LayoutElement)
                );
                containerGo.transform.SetParent(theoryRewardGroup.transform, false);
                theorySlotsContainer = containerGo.transform;
            }
        }

        GridLayoutGroup grid = theorySlotsContainer.GetComponent<GridLayoutGroup>();
        if (grid == null) grid = theorySlotsContainer.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = theorySlotCellSize;
        grid.spacing = theorySlotSpacing;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.MiddleCenter;
        grid.constraint = GridLayoutGroup.Constraint.Flexible;

        ContentSizeFitter containerCsf = theorySlotsContainer.GetComponent<ContentSizeFitter>();
        if (containerCsf == null) containerCsf = theorySlotsContainer.gameObject.AddComponent<ContentSizeFitter>();
        containerCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        containerCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        LayoutElement containerLe = theorySlotsContainer.GetComponent<LayoutElement>();
        if (containerLe == null) containerLe = theorySlotsContainer.gameObject.AddComponent<LayoutElement>();
        containerLe.minWidth = 0f;
        containerLe.flexibleWidth = 1f;

        return theorySlotsContainer;
    }

    private void OnTheorySlotClicked(PhysicalTheorySO theory)
    {
        if (theory == null || currentSector == null) return;

        SectorTargetSO sectorToRestore = currentSector;
        Close(reopenHangar: false);
        ArtifactsMenuUI.ShowTheoryDetails(theory, () =>
        {
            Open(sectorToRestore);
        });
    }

    private void PrepareAndOpen()
    {
        if (popupRoot == null) popupRoot = gameObject;

        if (_prepareRoutine != null)
        {
            StopCoroutine(_prepareRoutine);
            _prepareRoutine = null;
        }

        // Assicura che l'alpha sia 0 finché le dimensioni e la posizione non sono state completamente ricalcolate
        CanvasGroup cg = popupRoot.GetComponent<CanvasGroup>();
        if (cg == null) cg = popupRoot.AddComponent<CanvasGroup>();
        cg.alpha = 0f;

        // Attiva popupRoot (se era disattivo) per consentire a TextMeshPro, VerticalLayoutGroup
        // e ContentSizeFitter di essere attivi nella gerarchia ed eseguire i calcoli di layout
        if (!popupRoot.activeSelf)
        {
            popupRoot.SetActive(true);
        }
        else
        {
            // Se era già attivo, riavvia per innescare un ciclo pulito di apertura e animazione
            popupRoot.SetActive(false);
            popupRoot.SetActive(true);
        }

        // Primo passaggio di aggiornamento sincrono immediato (ancora con alpha = 0)
        AdjustLayoutAndCenter();

        // Secondo passaggio differito al frame successivo (invisibile) per assicurare la perfetta convergenza dei layout annidati
        _prepareRoutine = StartCoroutine(DelayedAdjustmentRoutine());
    }

    private IEnumerator DelayedAdjustmentRoutine()
    {
        yield return null;

        AdjustLayoutAndCenter();

        UIPopupEffect popupEffect = popupRoot != null ? popupRoot.GetComponent<UIPopupEffect>() : null;
        if (popupEffect == null)
        {
            // Se non c'è UIPopupEffect, rendi visibile il pannello ora che è perfettamente centrato e dimensionato
            CanvasGroup cg = popupRoot != null ? popupRoot.GetComponent<CanvasGroup>() : null;
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
                cg.interactable = true;
            }
        }

        _prepareRoutine = null;
    }

    public void AdjustLayoutAndCenter()
    {
        if (windowRect == null) return;

        // Salva la scala temporanea (es. se UIPopupEffect ha impostato la scala iniziale a 0.9)
        // per calcolare il layout a scala 1:1 senza distorsioni
        Vector3 prevScale = windowRect.localScale;
        windowRect.localScale = Vector3.one;

        // 1. Centra la finestra impostando gli ancoraggi e il pivot al centro
        CenterWindow();

        // 2. Forza l'aggiornamento della geometria di tutti i testi TextMeshPro attivi
        // affinché ContentSizeFitter riceva i valori corretti di preferredWidth e preferredHeight
        TMP_Text[] texts = windowRect.GetComponentsInChildren<TMP_Text>(false);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null)
            {
                texts[i].ForceMeshUpdate();
            }
        }

        // 3. Rebuild dei layout dal basso verso l'alto (dai figli al pannello Window principale)
        Canvas.ForceUpdateCanvases();
        RectTransform[] childrenRects = windowRect.GetComponentsInChildren<RectTransform>(false);
        for (int i = childrenRects.Length - 1; i >= 0; i--)
        {
            if (childrenRects[i] != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(childrenRects[i]);
            }
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(windowRect);
        Canvas.ForceUpdateCanvases();

        // Secondo passaggio di rebuild per propagare le dimensioni nei layout annidati
        for (int i = childrenRects.Length - 1; i >= 0; i--)
        {
            if (childrenRects[i] != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(childrenRects[i]);
            }
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(windowRect);
        Canvas.ForceUpdateCanvases();

        // 4. Centra nuovamente la finestra nello schermo dopo che le dimensioni sono definitive
        CenterWindow();

        // 5. Ripristina la scala locale
        windowRect.localScale = prevScale;

        // 6. Sincronizza subito il bordo neon (UIBorderSyncer), se presente
        if (popupRoot != null)
        {
            UIBorderSyncer syncer = popupRoot.GetComponentInChildren<UIBorderSyncer>(true);
            if (syncer != null)
            {
                syncer.SyncBorder();
            }
        }
    }

    private bool CheckLaunchWindowStatus(out float waitSeconds)
    {
        waitSeconds = 0f;
        if (currentSector == null) return true;
        if (currentSector.tierDistanceLevel < 2) return true;

        if (HolographicMap3DController.Instance != null)
        {
            var dot = HolographicMap3DController.Instance.GetCelestialDot(currentSector.id);
            if (dot != null && dot.parentOrbit != null)
            {
                bool isOpen = dot.parentOrbit.IsLaunchWindowOpen(out float remaining, out _);
                waitSeconds = remaining;
                return isOpen;
            }
        }
        return true;
    }

    private void UpdateLaunchButtonState()
    {
        if (!_isOpen || currentSector == null) return;

        SectorProgressSaveData progress = DroneManager.Instance != null 
            ? DroneManager.Instance.GetSectorProgress(currentSector.id) 
            : null;

        bool isColonized = progress != null && progress.isColonized;
        bool isCompleted = progress != null && progress.isCompleted;

        bool isWindowOpen = CheckLaunchWindowStatus(out float waitSeconds);
        int secInt = Mathf.CeilToInt(waitSeconds);
        string countdownStr = secInt >= 60 ? $"{secInt / 60:D2}:{secInt % 60:D2}" : $"00:{secInt:D2}";

        if (isColonized)
        {
            // --- CASO COLONIA: LANCIO SONDA DI RICERCA ---
            bool allTheoriesMaxed = DroneManager.Instance != null && DroneManager.Instance.AreAllTheoriesMaxed(currentSector);
            bool colCanAfford = GameManager.Instance != null && GameManager.Instance.CurrentEnergy >= _cachedFinalCost;
            bool colHasFreeSlot = DroneManager.Instance != null && DroneManager.Instance.HasAvailableSlot();

            bool colShouldBeInteractable = !allTheoriesMaxed && colCanAfford && colHasFreeSlot;
            if (launchButton != null && launchButton.interactable != colShouldBeInteractable)
            {
                launchButton.interactable = colShouldBeInteractable;
            }

            if (launchButtonLabel != null)
            {
                string targetText;
                if (allTheoriesMaxed)
                {
                    targetText = "TEORIE COMPLETATE";
                }
                else if (!colHasFreeSlot)
                {
                    targetText = "NESSUNA SONDA IN BAIA";
                }
                else if (!colCanAfford)
                {
                    targetText = "ENERGIA INSUFFICIENTE";
                }
                else if (isWindowOpen)
                {
                    targetText = "INVIA SONDA DI RICERCA";
                }
                else
                {
                    targetText = $"PROGRAMMA RICERCA (T -{countdownStr})";
                }

                if (launchButtonLabel.text != targetText)
                {
                    launchButtonLabel.text = targetText;
                }
            }
            return;
        }

        if (isCompleted)
        {
            // --- CASO COLONIZZAZIONE ---
            string reason = "";
            bool canColonize = false;
            if (DroneManager.Instance != null)
            {
                canColonize = DroneManager.Instance.CanLaunchColonizationDrone(currentSector, out reason);
            }

            if (launchButton != null && launchButton.interactable != canColonize)
            {
                launchButton.interactable = canColonize;
            }

            if (launchButtonLabel != null)
            {
                string btnText;
                if (!canColonize)
                {
                    btnText = reason.ToUpper();
                }
                else if (isWindowOpen)
                {
                    btnText = "INVIA SONDA COLONIALE";
                }
                else
                {
                    btnText = $"PROGRAMMA COLONIA (T -{countdownStr})";
                }

                if (launchButtonLabel.text != btnText)
                {
                    launchButtonLabel.text = btnText;
                }
            }
            return;
        }

        // --- CASO SCANSIONE STANDARD ---
        bool canAfford = GameManager.Instance != null && GameManager.Instance.CurrentEnergy >= _cachedFinalCost;
        bool hasFreeSlot = DroneManager.Instance != null && DroneManager.Instance.HasAvailableSlot();

        bool shouldBeInteractable = canAfford && hasFreeSlot;
        if (launchButton != null && launchButton.interactable != shouldBeInteractable)
        {
            launchButton.interactable = shouldBeInteractable;
        }

        if (launchButtonLabel != null)
        {
            string targetText;
            if (!hasFreeSlot)
            {
                targetText = "NESSUNA SONDA IN BAIA";
            }
            else if (!canAfford)
            {
                targetText = "ENERGIA INSUFFICIENTE";
            }
            else if (isWindowOpen)
            {
                targetText = "LANCIA SUBITO (FINESTRA APERTA)";
            }
            else
            {
                targetText = $"PROGRAMMA LANCIO (T -{countdownStr})";
            }

            if (launchButtonLabel.text != targetText)
            {
                launchButtonLabel.text = targetText;
            }
        }
    }

    private void RefreshSectorConditionView(bool isCompleted)
    {
        _isCurrentCompleted = isCompleted;

        if (currentSector == null)
        {
            if (conditionGroup != null) conditionGroup.SetActive(false);
            if (iridiumRewardText != null) iridiumRewardText.text = "";
            return;
        }

        SectorConditionSO condition = SectorConditionManager.Instance != null 
            ? SectorConditionManager.Instance.GetActiveCondition(currentSector.id) 
            : null;

        if (condition == null)
        {
            if (conditionGroup != null) conditionGroup.SetActive(false);
            return;
        }

        if (conditionGroup != null) conditionGroup.SetActive(true);

        if (textConditionTitle != null)
        {
            textConditionTitle.text = condition.conditionName;
            textConditionTitle.color = condition.statusColor;
        }

        if (textConditionDesc != null)
        {
            textConditionDesc.text = condition.telemetryDescription;
        }

        if (textTimeRemaining != null)
        {
            textTimeRemaining.text = SectorConditionManager.Instance != null 
                ? $"Rotazione tra: {SectorConditionManager.Instance.FormatTimeRemaining()}" 
                : "";
        }

        // Calcolo e formattazione durata effettiva ricalcolata
        float stationDurMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetProbeDurationMultiplier() : 1.0f;
        float probeDurMult = (GameManager.Instance != null && GameManager.Instance.globalProbeDurationMultiplier > 0)
            ? GameManager.Instance.globalProbeDurationMultiplier
            : 1.0f;
        float effDuration = Mathf.Max(1f, currentSector.durationSeconds * condition.durationMultiplier * stationDurMult * probeDurMult);
        TimeSpan t = TimeSpan.FromSeconds(effDuration);
        string baseTime = t.TotalHours >= 1 
            ? $"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}" 
            : $"{t.Minutes:D2}:{t.Seconds:D2}";

        if (flightDurationText != null)
        {
            if (Mathf.Abs(condition.durationMultiplier - 1.0f) > 0.01f)
            {
                int delta = Mathf.RoundToInt((condition.durationMultiplier - 1.0f) * 100f);
                string sign = delta > 0 ? "+" : "";
                // Delta negativo = durata ridotta (favorevole, ciano/verde), delta positivo = durata allungata (malus, ambra)
                string colorHex = delta < 0 ? "#00FFCC" : "#FF9933";
                flightDurationText.text = $"Durata: {baseTime} <color={colorHex}>({sign}{delta}%)</color>";
            }
            else
            {
                flightDurationText.text = $"Durata: {baseTime}";
            }
        }

        // Calcolo e visualizzazione resa Iridio effettiva ricalcolata
        float vaultMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetVaultIridiumMultiplier() : 1.0f;
        float globalIri = (GameManager.Instance != null && GameManager.Instance.globalIridiumYieldMultiplier > 0)
            ? GameManager.Instance.globalIridiumYieldMultiplier
            : 1.0f;
        int effMinIri = Mathf.RoundToInt(currentSector.minIridiumPerScan * condition.iridiumMultiplier * vaultMult * globalIri);
        int effMaxIri = Mathf.RoundToInt(currentSector.maxIridiumPerScan * condition.iridiumMultiplier * vaultMult * globalIri);

        if (iridiumRewardText != null)
        {
            if (effMaxIri > 0)
            {
                if (Mathf.Abs(condition.iridiumMultiplier - 1.0f) > 0.01f)
                {
                    int delta = Mathf.RoundToInt((condition.iridiumMultiplier - 1.0f) * 100f);
                    string sign = delta > 0 ? "+" : "";
                    string colorHex = delta > 0 ? "#00FFCC" : "#FF9933";
                    iridiumRewardText.text = $"Resa Iridio: <color={colorHex}>{effMinIri} - {effMaxIri} ({sign}{delta}%)</color>";
                }
                else
                {
                    iridiumRewardText.text = $"Resa Iridio: {effMinIri} - {effMaxIri}";
                }
            }
            else
            {
                iridiumRewardText.text = "";
            }
        }
    }

    private void RefreshColonyShipmentText()
    {
        if (passiveRewardText != null && currentSector != null)
        {
            int amount = currentSector.GetColonyShipmentIridiumAmount();
            float interval = currentSector.GetColonyShipmentIntervalMinutes();
            float remSec = DroneManager.Instance != null ? DroneManager.Instance.GetRemainingTimeUntilColonyShipment(currentSector.id) : 0f;
            TimeSpan tRem = TimeSpan.FromSeconds(remSec);
            string timeStr = tRem.TotalHours >= 1 ? $"{(int)tRem.TotalHours:D2}:{tRem.Minutes:D2}:{tRem.Seconds:D2}" : $"{tRem.Minutes:D2}:{tRem.Seconds:D2}";
            passiveRewardText.text = $"Spedizione: +{amount} Iridio ogni {interval:F0}m (Prossimo arrivo: {timeStr})";
        }
    }

    public void Close()
    {
        Close(reopenHangar: true);
    }

    public void Close(bool reopenHangar)
    {
        bool wasOpen = _isOpen || (popupRoot != null && popupRoot.activeSelf);
        _isOpen = false;

        if (_prepareRoutine != null)
        {
            StopCoroutine(_prepareRoutine);
            _prepareRoutine = null;
        }

        if (popupRoot != null)
        {
            UIPopupEffect popupEffect = popupRoot.GetComponent<UIPopupEffect>();
            if (popupEffect != null)
            {
                popupEffect.Close();
            }
            else
            {
                popupRoot.SetActive(false);
            }
        }

        // Quando il pannello sectordetailpopup viene chiuso, si riapre il pannello hangar solo se NON si e' nella Mappa 3D
        bool isInHoloMap = (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen)
                        || (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsInHoloMapMode);

        if (wasOpen && reopenHangar && !isInHoloMap)
        {
            HangarUI hangar = GetHangarUI();
            if (hangar != null)
            {
                hangar.OpenMenu(forceRadarTab: true);
            }
        }
    }

    private void OnLaunchClicked()
    {
        if (currentSector == null || DroneManager.Instance == null) return;

        SectorProgressSaveData progress = DroneManager.Instance.GetSectorProgress(currentSector.id);
        bool isColonized = progress != null && progress.isColonized;
        bool isCompleted = progress != null && progress.isCompleted;

        int freeSlotIndex = DroneManager.Instance.GetFirstFreeSlotIndex();
        if (freeSlotIndex == -1) return;

        bool isWindowOpen = CheckLaunchWindowStatus(out float waitSeconds);
        float delaySeconds = isWindowOpen ? 0f : waitSeconds;

        if (isColonized)
        {
            if (DroneManager.Instance.AreAllTheoriesMaxed(currentSector)) return;
            // Lancio sonda di ricerca (immediato o programmato alla finestra)
            DroneManager.Instance.LaunchResearchDrone(freeSlotIndex, currentSector, delaySeconds);
        }
        else if (isCompleted)
        {
            // Lancio sonda di colonizzazione (immediato o programmato alla finestra)
            DroneManager.Instance.LaunchColonizationDrone(freeSlotIndex, currentSector, delaySeconds);
        }
        else
        {
            // Lancio sonda esplorativa standard (immediato o programmato alla finestra)
            DroneManager.Instance.LaunchDrone(freeSlotIndex, currentSector, delaySeconds);
        }

        bool inHoloMode = (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen)
                       || (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsInHoloMapMode);

        // Chiusura del popup modale
        Close(reopenHangar: false);

        if (inHoloMode)
        {
            // Requisito utente: Rimani nella Mappa 3D con animazione olografica senza tornare al dock del pianeta
            if (HolographicMap3DController.Instance != null)
            {
                HolographicMap3DController.Instance.DeselectCurrent();
                HolographicMap3DController.Instance.RefreshFlightsImmediate();
            }
        }
        else
        {
            HangarUI hangar = GetHangarUI();
            if (hangar != null)
            {
                hangar.CloseMenu(closeSubPopups: true);
            }

            // Ruota il pianeta/camera fino a inquadrare obliquamente il dock delle sonde per una visuale panoramica del lancio
            FocusCameraOnLaunchDock();

            // Aggiorna subito la mappa radar per quando verrà riaperta
            if (hangar != null && hangar.radarController != null)
            {
                hangar.radarController.RefreshRadarView();
            }
        }
    }

    private void FocusCameraOnLaunchDock()
    {
        if (PlanetOrbitCamera.Instance != null && DroneManager.Instance != null)
        {
            Vector3 dockPos = DroneManager.Instance.GetLaunchDockPosition();
            if (dockPos != Vector3.zero)
            {
                PlanetOrbitCamera.Instance.AnimateToPanoramicDockView(
                    dockPos,
                    angleOffset: 35f,   // Inquadratura obliqua (35° a lato del dock)
                    pitchAngle: 18f,    // Inclinazione panoramica dall'alto (18°)
                    targetDist: 5.2f,   // Distanza panoramica confortevole
                    duration: 0.9f      // Durata fluida e cinematica della rotazione
                );
            }
        }
    }

    private string FormatNumber(BigDouble number, int decimals = 2)
    {
        return UIManager.FormatNumber(number, decimals);
    }
}
