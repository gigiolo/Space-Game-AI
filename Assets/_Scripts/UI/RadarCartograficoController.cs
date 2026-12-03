// --- File: _Scripts\UI\RadarCartograficoController.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;

/// <summary>
/// Controller dell'interfaccia utente del Radar Cartografico Olografico 3D (Space Engine Style).
/// Coordina la navigazione tra le fasce (Tier), la logica di sblocco della progressione,
/// e la configurazione visuale di HolographicMap3DController.
/// </summary>
public class RadarCartograficoController : MonoBehaviour
{
    private static RadarCartograficoController _instance;
    public static RadarCartograficoController Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<RadarCartograficoController>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set { _instance = value; }
    }

    [Header("Integrazione Mappa Olografica 3D (Space Engine)")]
    [SerializeField] private HolographicMap3DController holo3DController;
    [SerializeField] private RawImage holo3DViewport;
    [SerializeField] private Button holo3DFullscreenButton;
    [SerializeField] private RectTransform zoomContainer;

    [Header("Navigazione Fasce (Tier)")]
    public int currentTier = 1;
    public int maxTiers = DroneManager.DEFAULT_MAX_TIERS;
    [SerializeField] private TextMeshProUGUI tierIndicatorText;
    [SerializeField] private Button prevTierButton;
    [SerializeField] private Button nextTierButton;
    [SerializeField] private GameObject tierLockedFeedback;

    [Header("Visualizzazione Sonde in Volo 3D")]
    [Tooltip("Sprite per l'icona della sonda in volo nella mappa 3D.")]
    [SerializeField] private Sprite probeIconSprite;
    public Sprite ProbeIconSprite => probeIconSprite;
    [Tooltip("Colore/tinta della sonda 3D in volo.")]
    public Color probeColor = new Color(0.2f, 1f, 0.95f, 1f);

    [Header("Parametri Visivi Orbite & Traiettorie 3D")]
    [Tooltip("Se VERO, sovrascrive i parametri di HolographicMap3DController con i campi di questo Radar. Lasciare FALSO (predefinito) affinché valgano sempre le impostazioni regolate nell'Inspector di HolographicMap3DController.")]
    public bool overrideHolo3DSettings = false;
    [Tooltip("Spessore ultra-fine omogeneo delle orbite dei pianeti e delle traiettorie delle sonde.")]
    [Range(0.01f, 0.20f)] public float orbitLineWidth = 0.024f;
    [Tooltip("Colore base di tutte le orbite della mappa 3D (Gray 4: R=0.4, G=0.4, B=0.4, A=0.45).")]
    public Color orbitColor = new Color(0.4f, 0.4f, 0.4f, 0.45f);

    [Header("Parametri Particelle di Sfondo (Doppio Strato: Stelle 3D + Polvere)")]
    [Tooltip("Numero totale di micro-particelle cosmiche e stelle di fondo.")]
    [Range(200, 4000)] public int bgParticleCount = 2800;
    [Tooltip("Raggio interno ed esterno del campo di particelle.")]
    public float bgInnerRadius = 3.5f;
    public float bgOuterRadius = 75f;
    [Tooltip("Spessore/dispersione verticale del campo di particelle.")]
    public float bgVerticalSpread = 2.5f;
    [Tooltip("Dimensione di ciascun puntino luminoso.")]
    [Range(0.05f, 1.5f)] public float bgParticleSize = 0.22f;
    [Tooltip("Luminosità/trasparenza delle particelle.")]
    [Range(0.05f, 1f)] public float bgOverallAlpha = 0.85f;
    [Tooltip("Tinta globale moltiplicativa per tutte le particelle.")]
    public Color bgParticleTintColor = Color.white;
    [Tooltip("Colore primario particelle (Azzurro cosmico).")]
    public Color bgDimColorA = new Color(0.70f, 0.85f, 1.0f, 1f);
    [Tooltip("Colore secondario particelle (Ciano neon).")]
    public Color bgDimColorB = new Color(0.20f, 0.90f, 1.0f, 1f);
    [Tooltip("Colore terziario particelle (Ambra / Oro stellare).")]
    public Color bgDimColorC = new Color(0.95f, 0.85f, 0.65f, 1f);
    [Tooltip("Se true, le micro-particelle guardano sempre la telecamera (Billboard).")]
    public bool bgEnableBillboard = true;

    [Header("Parametri Telecamera 3D & Distanze Tier")]
    [Tooltip("Inclinazione fissa verticale (Pitch) della telecamera.")]
    public float camPitchAngle = 36f;
    public float camDistTier1 = 18f;
    public float camDistTier2 = 180f;
    public float camDistTier3 = 1800f;
    public float camDistTier4 = 18000f;
    public float camDistTier5 = 180000f;

    [Header("Personalizzazione Pianeta Centrale 3D (Cerchietto Pieno)")]
    [Tooltip("Sprite per il pianeta centrale (cerchietto pieno). Se null carica Circle2 o procedurale.")]
    public Sprite centralPlanetSprite;
    [Tooltip("Dimensione/diametro base del cerchietto del pianeta centrale.")]
    public float centralPlanetScale = 0.12f;
    [Tooltip("Colore del cerchietto pieno del pianeta centrale.")]
    public Color centralPlanetColor = new Color(0.85f, 0.96f, 1.0f, 1.0f);
    [Tooltip("Se true, le dimensioni del cerchietto del pianeta rimangono costanti a schermo durante lo zoom tra i vari Tier.")]
    public bool keepCentralPlanetConstantScreenSize = true;
    [Tooltip("Distanza focale di riferimento per le dimensioni costanti su schermo (default Tier 1 = 18).")]
    public float planetReferenceDistance = 18f;
    [Tooltip("Colore dell'anello atmosferico attorno al pianeta.")]
    public Color centralPlanetAtmosphereColor = new Color(0.75f, 0.88f, 1.0f, 0.45f);

    [Header("Mirino Olografico & Etichetta 3D")]
    [Tooltip("Modalità colore della selezione (Rosso fisso o colore della destinazione).")]
    public HolographicSelectionMarker.MarkerColorMode selectionMarkerColorMode = HolographicSelectionMarker.MarkerColorMode.AlwaysRed;
    [Tooltip("Colore rosso usato se selectionMarkerColorMode è AlwaysRed.")]
    public Color selectionMarkerRedColor = new Color(1.00f, 0.22f, 0.32f, 1.0f);
    [Tooltip("Dimensioni (larghezza, altezza) dell'etichetta informativa.")]
    public Vector2 selectionLabelSize = new Vector2(250f, 58f);
    [Tooltip("Offset 3D di posizionamento dell'etichetta rispetto all'astro.")]
    public Vector2 selectionLabelOffset = new Vector2(2.6f, 1.6f);
    [Tooltip("Modalità con cui il pannello compare a partire dalla fine del segmento.")]
    public HolographicSelectionMarker.LabelRevealMode selectionRevealMode = HolographicSelectionMarker.LabelRevealMode.ExpandFromSegmentTip;
    [Tooltip("Se true, l'anello dei pianeti e l'etichetta informativa mantengono sempre la stessa dimensione a schermo a prescindere dal livello di zoom.")]
    public bool keepMarkerConstantScreenSize = true;

    [Header("Eventi")]
    public Action<SectorTargetSO> OnSectorSelected;

    // Campi legacy conservati per retrocompatibilità con script Editor
    [System.Obsolete("Non più utilizzato: sostituito dalla Mappa Olografica 3D.")]
    [HideInInspector] public Transform radarGridContainer;
    [System.Obsolete("Non più utilizzato: sostituito dalla Mappa Olografica 3D.")]
    [HideInInspector] public List<TextMeshProUGUI> ringDistanceLabels = new List<TextMeshProUGUI>();

    private int _lastPlanetIndex = -1;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnValidate()
    {
        CleanLegacy2DObjects();
        if (Application.isPlaying && holo3DController != null)
        {
            ApplyVisualSettingsToHolo3D();
        }
    }

    private void Start()
    {
        CleanLegacy2DObjects();
        EnsureHolographic3D();

        if (prevTierButton != null)
        {
            prevTierButton.onClick.RemoveAllListeners();
            prevTierButton.onClick.AddListener(OnPrevTierClicked);
        }

        if (nextTierButton != null)
        {
            nextTierButton.onClick.RemoveAllListeners();
            nextTierButton.onClick.AddListener(OnNextTierClicked);
        }

        RefreshRadarView();
    }

    private void OnEnable()
    {
        CleanLegacy2DObjects();
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnPlanetChanged -= HandlePlanetChanged;
            PlanetManager.Instance.OnPlanetChanged += HandlePlanetChanged;
        }
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;

        EnsureHolographic3D();
        if (holo3DController != null)
        {
            holo3DController.SetCameraActive(true);
        }

        RefreshRadarView();
    }

    private void OnDisable()
    {
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnPlanetChanged -= HandlePlanetChanged;
        }
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;

        if (holo3DController != null)
        {
            holo3DController.SetCameraActive(false);
            if (holo3DController.IsFullscreen)
            {
                holo3DController.SetFullscreen(false);
            }
        }
    }

    private void HandlePlanetChanged()
    {
        // Requisito: al cambio pianeta mantiene il Tier attuale (senza resettare a Tier 1)
        // e aggiorna esclusivamente il pianeta centrale attivo e le viste collegate.
        if (holo3DController != null)
        {
            holo3DController.UpdateCentralPlanetVisuals();
            holo3DController.RefreshFlightsImmediate();
        }
        UpdateTierProgressionAndUI();
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        RefreshRadarView();
    }

    public void EnsureHolographic3D()
    {
        if (zoomContainer == null)
        {
            Transform rcr = transform.Find("RadarViewport/RadarContentRoot") ?? transform.Find("RadarContentRoot");
            if (rcr != null) zoomContainer = rcr.GetComponent<RectTransform>();
        }

        CleanLegacy2DObjects();

        if (holo3DController == null)
        {
            holo3DController = HolographicMap3DController.Instance;
            if (holo3DController == null)
            {
                GameObject ctrlGo = new GameObject("HolographicMap3DController");
                holo3DController = ctrlGo.AddComponent<HolographicMap3DController>();
            }
        }

        // Viewport RawImage dentro zoomContainer
        if (holo3DViewport == null && zoomContainer != null)
        {
            Transform existing = zoomContainer.Find("HoloMap3D_Viewport");
            if (existing != null)
            {
                holo3DViewport = existing.GetComponent<RawImage>();
            }
            else
            {
                GameObject vpGo = new GameObject("HoloMap3D_Viewport", typeof(RectTransform), typeof(RawImage));
                vpGo.transform.SetParent(zoomContainer, false);
                RectTransform rt = vpGo.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                holo3DViewport = vpGo.GetComponent<RawImage>();
                holo3DViewport.raycastTarget = true;
                vpGo.transform.SetAsFirstSibling();
            }
        }

        // Bottone Schermo Intero
        if (holo3DFullscreenButton == null && zoomContainer != null)
        {
            Transform existingBtn = zoomContainer.Find("BTN_HoloFullscreen");
            if (existingBtn != null)
            {
                holo3DFullscreenButton = existingBtn.GetComponent<Button>();
            }
            else
            {
                GameObject btnGo = new GameObject("BTN_HoloFullscreen", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(zoomContainer, false);
                RectTransform rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-15f, -15f);
                rt.sizeDelta = new Vector2(46f, 46f);

                Image img = btnGo.GetComponent<Image>();
                img.color = new Color(0.04f, 0.16f, 0.32f, 0.92f);

                GameObject iconTxtGo = new GameObject("Icon", typeof(RectTransform), typeof(TextMeshProUGUI));
                iconTxtGo.transform.SetParent(btnGo.transform, false);
                RectTransform iRt = iconTxtGo.GetComponent<RectTransform>();
                iRt.anchorMin = Vector2.zero;
                iRt.anchorMax = Vector2.one;
                iRt.sizeDelta = Vector2.zero;

                TextMeshProUGUI iconTmp = iconTxtGo.GetComponent<TextMeshProUGUI>();
                iconTmp.text = "[  ]";
                iconTmp.fontSize = 20f;
                iconTmp.fontStyle = FontStyles.Bold;
                iconTmp.alignment = TextAlignmentOptions.Center;
                iconTmp.color = new Color(0f, 0.95f, 1f, 1f);

                btnGo.transform.SetAsLastSibling();
                holo3DFullscreenButton = btnGo.GetComponent<Button>();
            }
        }

        if (holo3DController != null)
        {
            ApplyVisualSettingsToHolo3D();
        }

        if (holo3DController != null && holo3DViewport != null)
        {
            holo3DController.BindViewport(holo3DViewport, zoomContainer, holo3DFullscreenButton);
            holo3DController.OnSectorSelected = (sec) => OnSectorSelected?.Invoke(sec);
            holo3DController.OnTierChanged = (t) =>
            {
                currentTier = t;
                UpdateTierProgressionAndUI();
            };
        }
    }

    public void ApplyVisualSettingsToHolo3D()
    {
        if (!overrideHolo3DSettings || holo3DController == null) return;

        holo3DController.fixedPitchAngle = camPitchAngle;
        holo3DController.tier1Distance = camDistTier1;
        holo3DController.tier2Distance = camDistTier2;
        holo3DController.tier3Distance = camDistTier3;
        holo3DController.tier4Distance = camDistTier4;
        holo3DController.tier5Distance = camDistTier5;
        holo3DController.maxTiers = Mathf.Max(maxTiers, DroneManager.DEFAULT_MAX_TIERS);
        holo3DController.orbitLineWidth = orbitLineWidth;
        holo3DController.orbitColor = orbitColor;
        holo3DController.useUnifiedOrbitColor = true;
        holo3DController.SetLineWidth(orbitLineWidth);
        holo3DController.centralPlanetSprite = centralPlanetSprite;
        holo3DController.centralPlanetScale = centralPlanetScale;
        holo3DController.centralPlanetColor = centralPlanetColor;
        holo3DController.keepCentralPlanetConstantScreenSize = keepCentralPlanetConstantScreenSize;
        holo3DController.planetReferenceDistance = planetReferenceDistance;
        holo3DController.centralAtmosphereColor = centralPlanetAtmosphereColor;
        holo3DController.UpdateCentralPlanetVisuals();
        holo3DController.SetProbeVisuals(probeIconSprite, probeColor);

        if (holo3DController.SelectionMarker != null)
        {
            var marker = holo3DController.SelectionMarker;
            marker.colorMode = selectionMarkerColorMode;
            marker.redSelectionColor = selectionMarkerRedColor;
            marker.labelSize = selectionLabelSize;
            marker.labelWorldOffset = selectionLabelOffset;
            marker.revealMode = selectionRevealMode;
            marker.keepConstantScreenSize = keepMarkerConstantScreenSize;
        }

        if (holo3DController.AsteroidBelt != null)
        {
            var belt = holo3DController.AsteroidBelt;
            belt.enableBillboard = bgEnableBillboard;
            belt.particleCount = bgParticleCount;
            belt.innerRadius = bgInnerRadius;
            belt.outerRadius = bgOuterRadius;
            belt.verticalSpread = bgVerticalSpread;
            belt.particleSize = bgParticleSize;
            belt.overallAlpha = bgOverallAlpha;
            belt.particleTintColor = bgParticleTintColor;
            belt.dimColorA = bgDimColorA;
            belt.dimColorB = bgDimColorB;
            belt.dimColorC = bgDimColorC;
            belt.RebuildMesh();
        }
    }

    /// <summary>
    /// Rimuove o disattiva automaticamente tutti i residui della vecchia mappa 2D (cerchi concentrici, pianeta 2D, container nodi)
    /// affinché non appaiano sopra alla vista olografica 3D.
    /// </summary>
    public void CleanLegacy2DObjects()
    {
        Transform root = zoomContainer != null ? zoomContainer : transform;

        string[] legacyNames = new string[]
        {
            "RadarGridContainer",
            "CenterPlanetContainer",
            "NodesContainer",
            "ProbesContainer",
            "TethersContainer",
            "ScanwaveRing",
            "CenterPlanet"
        };

        for (int k = 0; k < legacyNames.Length; k++)
        {
            Transform t = root.Find(legacyNames[k]);
            if (t != null)
            {
                t.gameObject.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(t.gameObject);
                }
            }
        }

        if (root != transform)
        {
            for (int k = 0; k < legacyNames.Length; k++)
            {
                Transform t = transform.Find(legacyNames[k]) ?? transform.Find("RadarViewport/" + legacyNames[k]);
                if (t != null)
                {
                    t.gameObject.SetActive(false);
                    if (Application.isPlaying)
                    {
                        Destroy(t.gameObject);
                    }
                }
            }
        }
    }

    private List<SectorTargetSO> GetUniversalSectorsList()
    {
        if (DroneManager.Instance != null)
        {
            return DroneManager.Instance.EnsureUniversalSectorsLoaded();
        }

        SectorTargetSO[] fromRes = Resources.LoadAll<SectorTargetSO>("Sectors");
        List<SectorTargetSO> list = fromRes != null ? new List<SectorTargetSO>(fromRes) : new List<SectorTargetSO>();
        list.RemoveAll(s => s == null);
        return list;
    }

    private IReadOnlyDictionary<string, SectorProgressSaveData> GetSectorDatabase()
    {
        return DroneManager.Instance != null ? DroneManager.Instance.sectorDatabase : null;
    }

    private int GetEffectiveMaxTiers()
    {
        int holoMax = holo3DController != null ? holo3DController.GetEffectiveMaxTiers() : 0;
        return Mathf.Max(1, Mathf.Max(maxTiers, holoMax));
    }

    public void RefreshRadarView()
    {
        EnsureHolographic3D();

        if (zoomContainer != null) zoomContainer.localEulerAngles = Vector3.zero;

        int pIdx = PlanetManager.Instance != null ? PlanetManager.Instance.currentPlanetIndex : 0;
        _lastPlanetIndex = pIdx;

        List<SectorTargetSO> allSectorsList = GetUniversalSectorsList();
        int effectiveMax = GetEffectiveMaxTiers();
        var db = GetSectorDatabase();

        if (!DroneManager.CanNavigateToTier(allSectorsList, db, currentTier, effectiveMax))
        {
            currentTier = DroneManager.GetHighestUnlockedPopulatedTier(allSectorsList, db, effectiveMax);
        }

        // Popola la mappa olografica 3D con il set universale (senza fallback su Tier futuri non popolati)
        if (holo3DController != null)
        {
            holo3DController.PopulateMap(pIdx, currentTier, allSectorsList);
            currentTier = holo3DController.CurrentTier;
        }

        UpdateTierProgressionAndUI();
    }

    public void UpdateTierProgressionAndUI()
    {
        List<SectorTargetSO> allSectorsList = GetUniversalSectorsList();
        var db = GetSectorDatabase();
        int effectiveMax = GetEffectiveMaxTiers();

        if (!DroneManager.CanNavigateToTier(allSectorsList, db, currentTier, effectiveMax))
        {
            currentTier = DroneManager.GetHighestUnlockedPopulatedTier(allSectorsList, db, effectiveMax);
        }

        bool isNextPopulated = DroneManager.IsTierPopulated(allSectorsList, currentTier + 1) && (currentTier + 1 <= effectiveMax);
        bool isCurrentTier80Pct = DroneManager.IsTierCompletedForUnlock(allSectorsList, db, currentTier);
        bool canGoNext = CanGoToNextTier();
        bool canGoPrev = CanGoToPrevTier();

        if (nextTierButton != null)
        {
            nextTierButton.interactable = canGoNext;
        }

        if (prevTierButton != null)
        {
            prevTierButton.interactable = canGoPrev;
        }

        if (tierLockedFeedback != null)
        {
            tierLockedFeedback.SetActive(isNextPopulated && !isCurrentTier80Pct);
        }

        UpdateTierIndicatorUI();
    }

    public void UpdateTierIndicatorUI()
    {
        if (tierIndicatorText != null)
        {
            switch (currentTier)
            {
                case 1:
                    tierIndicatorText.text = "FASCIA 1: 0.01 - 0.10 AL";
                    break;
                case 2:
                    tierIndicatorText.text = "FASCIA 2: 0.10 - 0.50 AL";
                    break;
                case 3:
                    tierIndicatorText.text = "FASCIA 3: 0.50 - 2.00 AL";
                    break;
                case 4:
                    tierIndicatorText.text = "FASCIA 4: INTERSTELLARE (2+ AL)";
                    break;
                case 5:
                    tierIndicatorText.text = "FASCIA 5: SPAZIO PROFONDO (STATICO)";
                    break;
                default:
                    tierIndicatorText.text = $"FASCIA {currentTier}: SPAZIO REMOTO";
                    break;
            }
        }

        if (prevTierButton != null)
        {
            prevTierButton.interactable = CanGoToPrevTier();
        }
        if (nextTierButton != null)
        {
            nextTierButton.interactable = CanGoToNextTier();
        }
    }

    public bool CanGoToNextTier()
    {
        return DroneManager.CanNavigateToTier(GetUniversalSectorsList(), GetSectorDatabase(), currentTier + 1, GetEffectiveMaxTiers());
    }

    public bool CanGoToPrevTier()
    {
        return DroneManager.CanNavigateToTier(GetUniversalSectorsList(), GetSectorDatabase(), currentTier - 1, GetEffectiveMaxTiers());
    }

    private void OnPrevTierClicked()
    {
        if (CanGoToPrevTier())
        {
            ChangeTier(-1);
        }
    }

    private void OnNextTierClicked()
    {
        if (CanGoToNextTier())
        {
            ChangeTier(1);
        }
    }

    public void ChangeTier(int direction)
    {
        if (holo3DController != null && holo3DController.IsTransitioningTier) return;

        int targetTier = currentTier + direction;
        if (!DroneManager.CanNavigateToTier(GetUniversalSectorsList(), GetSectorDatabase(), targetTier, GetEffectiveMaxTiers()))
        {
            UpdateTierProgressionAndUI();
            return;
        }

        currentTier = targetTier;
        if (holo3DController != null)
        {
            holo3DController.SnapToTierDistance(currentTier);
        }
        UpdateTierProgressionAndUI();
    }

    [System.Obsolete("Deprecato: il sistema usa solo destinazioni universali reali caricate da Resources/Sectors/Universal.")]
    public List<SectorTargetSO> GetOrCreateRuntimeFallbackSectors(int planetIdx, int tier)
    {
        return new List<SectorTargetSO>();
    }
}
