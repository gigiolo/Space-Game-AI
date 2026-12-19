// --- File: _Scripts/World/TheoryAstrolabeController.cs ---
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Gestisce la Sfera Astrolabio 3D (Archivio / Elaboratore delle Teorie Fisiche):
/// 1. Nucleo centrale scuro con circuiti integrati neon ciano che accelerano all'arrivo di Dati.
/// 2. Anelli orbitali dinamici (3, 4 o 5 a seconda di maxSlots) a raggio fisso per indice:
///    sbloccare nuovi slot aggiunge anelli più esterni senza rimpicciolire i precedenti.
/// 3. 3 nodi/gemme per anello che mostrano il livello della teoria equipaggiata (1..3) e il colore di rarità.
/// 4. Singolo guscio sferico trasparente Fresnel che si adatta dinamicamente al raggio dell'anello più esterno.
/// 5. Click/tap sulla sfera apre direttamente il pannello delle Teorie Fisiche (ArtifactsMenuUI).
/// </summary>
public class TheoryAstrolabeController : MonoBehaviour, IOrbitalSphereStageTarget
{
    public static TheoryAstrolabeController Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<TheoryAstrolabeController>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static TheoryAstrolabeController _instance;

    [Header("Riferimenti Struttura")]
    [Tooltip("Radice visuale della sfera astrolabio (attivata solo quando costruita o in cantiere).")]
    [SerializeField] private GameObject visualRoot;

    [Tooltip("Transform contenitore degli anelli orbitali generati dinamicamente.")]
    [SerializeField] private Transform ringsContainer;

    [Tooltip("Renderer della sfera centrale scura con shader Aetheris/AstrolabeCoreCircuits.")]
    [SerializeField] private MeshRenderer coreRenderer;

    [Tooltip("Transform del guscio trasparente Fresnel esterno (mesh Sphere standard diametro 1).")]
    [SerializeField] private Transform outerShellTransform;

    [Tooltip("Renderer del guscio trasparente Fresnel esterno.")]
    [SerializeField] private MeshRenderer outerShellRenderer;

    [Tooltip("Collider sferico opzionale per il click/tap in scena (ridimensionato col guscio esterno).")]
    [SerializeField] private SphereCollider interactionCollider;

    [Header("Materiali (Aetheris/Astrolabe*)")]
    [SerializeField] private Material coreMaterialAsset;
    [SerializeField] private Material ringMaterialAsset;
    [SerializeField] private Material outerShellMaterialAsset;

    [Header("Progressione Dimensioni Standard (Livelli 1..5)")]
    [Tooltip("Se attivo, mantiene nucleo, spessori e gemme fissi al Livello 1 e posiziona ogni anello i dentro R(i) di OrbitalSphereScaleProfile.")]
    [SerializeField] private bool useStandardStageScale = true;

    [Header("Dimensioni & Geometria Non-Scalante")]
    [Tooltip("Raggio della piccola sfera centrale dei circuiti.")]
    [SerializeField] private float coreRadius = 0.16f;

    [Tooltip("Raggio del primo anello (slot 0). Gli anelli successivi si aggiungono esternamente senza scalare i precedenti.")]
    [SerializeField] private float baseRingRadius = 0.25f;

    [Tooltip("Incremento di raggio fisso tra un anello e il successivo.")]
    [SerializeField] private float ringRadiusStep = 0.065f;

    [Tooltip("Spessore radiale e altezza assiale di ogni anello.")]
    [SerializeField] private float ringRadialThickness = 0.014f;
    [SerializeField] private float ringAxialHeight = 0.020f;

    [Tooltip("Raggio e altezza delle gemme/nodi di livello (1..3) incastonati sugli anelli.")]
    [SerializeField] private float levelNodeRadius = 0.016f;
    [SerializeField] private float levelNodeHeight = 0.034f;

    [Tooltip("Margine tra l'anello più esterno e la sottile sfera trasparente esterna.")]
    [SerializeField] private float outerShellMargin = 0.055f;

    [Tooltip("Velocità con cui la sfera esterna si adatta al nuovo anello sbloccato.")]
    [SerializeField] private float shellResizeSmoothSpeed = 4.5f;

    [Header("Animazione & Rotazione")]
    [Tooltip("Velocità di rotazione base di un anello vuoto (gradi/sec).")]
    [SerializeField] private float emptyRingSpinSpeed = 4f;

    [Tooltip("Velocità di rotazione di un anello con teoria attiva (gradi/sec).")]
    [SerializeField] private float activeRingSpinSpeed = 24f;

    [Tooltip("Velocità extra per ogni livello della teoria (1..3).")]
    [SerializeField] private float spinSpeedPerLevel = 6f;

    [Tooltip("Velocità di precessione perpendicolare alla circonferenza per anelli vuoti (gradi/sec).")]
    [SerializeField] private float emptyRingPerpSpeed = 2.5f;

    [Tooltip("Velocità di precessione perpendicolare alla circonferenza per anelli attivi (gradi/sec).")]
    [SerializeField] private float activeRingPerpSpeed = 14f;

    [Tooltip("Velocità di precessione extra per ogni livello della teoria (1..3).")]
    [SerializeField] private float perpSpeedPerLevel = 4f;

    [Tooltip("Durata della transizione graduale (colore, luminosità e velocità) quando una teoria viene attivata o disattivata (secondi).")]
    [SerializeField] private float activationDuration = 3.0f;

    [Header("Impulso Circuiti Neon (Arrivo Dati)")]
    [Tooltip("Velocità di scorrimento della corrente durante un impulso dati.")]
    [SerializeField] private float dataSurgeFlowSpeed = 32f;

    [Tooltip("Durata decadimento dell'impulso sui circuiti (secondi).")]
    [SerializeField] private float dataSurgeDecaySpeed = 1.65f;

    [Header("Colori Rarità Teorie")]
    [SerializeField] private Color colorBase = new Color(0.95f, 0.98f, 1.0f, 1f);
    [SerializeField] private Color colorAvanzata = new Color(0.0f, 0.92f, 1.0f, 1f);
    [SerializeField] private Color colorRivoluzionaria = new Color(0.68f, 0.22f, 1.0f, 1f);
    [SerializeField] private Color colorUnificata = new Color(1.0f, 0.84f, 0.10f, 1f);

    [Header("Interazione Click / Tap")]
    [Tooltip("Spostamento massimo in pixel tra pressione e rilascio per considerarlo un click valido (evita aperture durante drag o zoom).")]
    [SerializeField] private float clickMaxDragPixels = 12f;

    private class RingSlotVisual
    {
        public int slotIndex;
        public float radius;
        public Transform pivotTransform;
        public Transform spinTransform;
        public MeshRenderer ringRenderer;
        public MeshFilter ringFilter;
        public MeshRenderer[] levelNodeRenderers = new MeshRenderer[PhysicalTheorySO.MAX_LEVEL];
        public Vector3 baseTiltEuler;
        public float spinDirection;
        public Vector3 perpAxis;
        public float perpDirection;
        public bool isActive;
        public int activeLevel;
        public Color targetColor;
        public Color currentColor;
        public float activationProgress;
        public float[] nodeActivation = new float[PhysicalTheorySO.MAX_LEVEL];
    }

    private readonly List<RingSlotVisual> _ringSlots = new List<RingSlotVisual>();
    private Mesh _sharedNodeMesh;
    private MaterialPropertyBlock _mpb;

    private float _pulseLevel;
    private float _pulsePhase;
    private float _currentOuterRadius;
    private float _startOuterRadius;
    private float _targetOuterRadius;
    private float _outerGrowthElapsed;
    private float _outerGrowthDuration = 0.75f;
    private bool _isOuterGrowing;
    private int _currentStageLevel = 1;
    private bool _hasExplicitStageLevel;
    private int _previewUpgradeTargetLevel;
    private float _previewProgress01;
    private Color _previewHoloColor = new Color(0.0f, 0.85f, 1.0f, 1.0f);
    private float _nextSyncTime;
    private bool _isVisible = false;
    private bool _isBuilt = false;
    private bool _hasCompletedInitialSync;
    private bool _pointerDownOnAstrolabe;
    private Vector2 _pointerDownPos;

    public string StationPieceId => "mod_astrolabe";
    public float CurrentOuterRadius => _currentOuterRadius > 0.001f
        ? _currentOuterRadius
        : OrbitalSphereScaleProfile.Instance.GetRadiusForLevel(Mathf.Max(1, _currentStageLevel));
    public Vector3 GetSphereWorldCenter() => coreRenderer != null ? coreRenderer.transform.position : transform.position;

    private static readonly int PropIsActive = Shader.PropertyToID("_IsActive");
    private static readonly int PropRingColor = Shader.PropertyToID("_RingColor");
    private static readonly int PropEmissionIntensity = Shader.PropertyToID("_EmissionIntensity");
    private static readonly int PropFlowSpeed = Shader.PropertyToID("_FlowSpeed");
    private static readonly int PropPulseLevel = Shader.PropertyToID("_PulseLevel");
    private static readonly int PropPulsePhase = Shader.PropertyToID("_PulsePhase");
    private static readonly int PropHologramBlend = Shader.PropertyToID("_HologramBlend");
    private static readonly int PropHologramColor = Shader.PropertyToID("_HologramColor");
    private static readonly int PropFadeAlpha = Shader.PropertyToID("_FadeAlpha");
    private static readonly int PropPowerProgress = Shader.PropertyToID("_PowerProgress");

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        _mpb = new MaterialPropertyBlock();

        if (useStandardStageScale)
        {
            ApplyProfileBaseDimensions();
            int initLevel = OrbitalStationManager.ActiveInstance != null
                ? Mathf.Max(1, OrbitalStationManager.ActiveInstance.GetPieceLevel("mod_astrolabe"))
                : 1;
            _currentStageLevel = Mathf.Clamp(initLevel, 1, DroneManager.MAX_ACTIVE_THEORY_SLOTS);
        }

        EnsureHierarchyAndMaterials();
    }

    private void Start()
    {
        RefreshBuiltStateFromStationManager();
    }

    private void OnEnable()
    {
        TheoryDataTransferVFXController.EnsureExists(transform);
        DroneManager.OnTheoryDataReceived += HandleTheoryDataReceived;
        DroneManager.OnTheoriesVisualStateChanged += SyncWithDroneManager;
        if (_isVisible)
        {
            SyncWithDroneManager();
        }
    }

    private void OnDisable()
    {
        DroneManager.OnTheoryDataReceived -= HandleTheoryDataReceived;
        DroneManager.OnTheoriesVisualStateChanged -= SyncWithDroneManager;
    }

    private void OnDestroy()
    {
        if (_sharedNodeMesh != null) Destroy(_sharedNodeMesh);
        for (int i = 0; i < _ringSlots.Count; i++)
        {
            if (_ringSlots[i].ringFilter != null && _ringSlots[i].ringFilter.sharedMesh != null)
            {
                Destroy(_ringSlots[i].ringFilter.sharedMesh);
            }
        }
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        if (!_isVisible) return;

        // Annulla l'intento di click se inizia un pinch-to-zoom multi-touch o uno zoom con rotella
        if (_pointerDownOnAstrolabe && (Input.touchCount > 1 || Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f))
        {
            _pointerDownOnAstrolabe = false;
        }

        // Sync periodico leggero nel caso maxSlots venga sbloccato da ricerche
        if (Time.unscaledTime >= _nextSyncTime)
        {
            _nextSyncTime = Time.unscaledTime + 0.5f;
            SyncWithDroneManager();
        }

        UpdateCoreCircuitPulse();
        UpdateRingsRotation();
        UpdateOuterShellScale();
    }

    private void OnMouseDown()
    {
        _pointerDownOnAstrolabe = false;
        if (!_isVisible || !_isBuilt) return;
        if (Input.touchCount > 1) return;
        if (IsPointerOverUI()) return;

        _pointerDownOnAstrolabe = true;
        _pointerDownPos = GetCurrentPointerPosition();
    }

    private void OnMouseUpAsButton()
    {
        if (!_pointerDownOnAstrolabe) return;
        _pointerDownOnAstrolabe = false;

        if (!_isVisible || !_isBuilt) return;
        if (Input.touchCount > 1) return;
        if (IsPointerOverUI()) return;

        float dragDist = Vector2.Distance(_pointerDownPos, GetCurrentPointerPosition());
        if (dragDist > clickMaxDragPixels) return;

        ArtifactsMenuUI menu = ArtifactsMenuUI.GetMenuInstance();
        if (menu != null && !menu.IsMenuOpen)
        {
            menu.ToggleMenu();
        }
    }

    private static Vector2 GetCurrentPointerPosition()
    {
        return Input.touchCount > 0 ? Input.GetTouch(0).position : (Vector2)Input.mousePosition;
    }

    private static bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;
        if (Input.touchCount > 0)
        {
            return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        }
        return EventSystem.current.IsPointerOverGameObject();
    }

    public bool IsVisible
    {
        get
        {
            GameObject root = GetVisualRoot();
            return _isVisible && gameObject.activeInHierarchy && (root == null || root.activeInHierarchy);
        }
    }

    public Vector3 GetCoreWorldPosition()
    {
        return coreRenderer != null ? coreRenderer.transform.position : transform.position;
    }

    public Color GetRarityColor(TheoryRarity rarity)
    {
        return GetColorForRarity(rarity);
    }

    public GameObject GetVisualRoot()
    {
        return visualRoot != null ? visualRoot : gameObject;
    }

    public void RefreshBuiltStateFromStationManager()
    {
        if (OrbitalStationManager.Instance == null)
        {
            SetAstrolabeVisible(false, false);
            return;
        }

        int currentLevel = OrbitalStationManager.Instance.GetPieceLevel("mod_astrolabe");
        if (useStandardStageScale)
        {
            ApplyStageLevel(Mathf.Max(1, currentLevel), instant: true);
        }

        bool isBuilt = OrbitalStationManager.Instance.IsTheoryAstrolabeBuilt();
        bool isBuilding = OrbitalStationManager.Instance.IsPieceUnderConstruction("mod_astrolabe");
        SetAstrolabeVisible(isBuilt || isBuilding, isBuilt);
    }

    public void SetAstrolabeVisible(bool visible, bool isBuilt)
    {
        _isVisible = visible;
        _isBuilt = isBuilt;
        if (!visible || !isBuilt)
        {
            _pointerDownOnAstrolabe = false;
        }

        GameObject root = GetVisualRoot();
        if (root != null && root != gameObject && root.activeSelf != visible)
        {
            root.SetActive(visible);
        }

        // Fallback quando visualRoot coincide con questo GameObject (generato a runtime)
        if (ringsContainer != null && ringsContainer.gameObject.activeSelf != visible)
        {
            ringsContainer.gameObject.SetActive(visible);
        }
        if (coreRenderer != null)
        {
            coreRenderer.enabled = visible;
        }
        if (outerShellRenderer != null)
        {
            outerShellRenderer.enabled = visible;
        }
        if (interactionCollider != null)
        {
            interactionCollider.enabled = visible && isBuilt;
        }

        if (visible)
        {
            SyncWithDroneManager();
        }
    }

    /// <summary>
    /// Ripristina le dimensioni standard di Livello 1 allineate a OrbitalSphereScaleProfile.
    /// </summary>
    [ContextMenu("Applica Dimensioni Standard (OrbitalSphereScaleProfile)")]
    public void ApplyStandardDimensions()
    {
        ApplyProfileBaseDimensions();
        for (int i = 0; i < _ringSlots.Count; i++)
        {
            EnsureRingSlotGeometryMatchesProfile(_ringSlots[i]);
        }
        SyncWithDroneManager();
    }

    private void ApplyProfileBaseDimensions()
    {
        if (!useStandardStageScale) return;

        OrbitalSphereScaleProfile profile = OrbitalSphereScaleProfile.Instance;
        bool nodeChanged = !Mathf.Approximately(levelNodeRadius, profile.astrolabeLevelNodeRadius)
                        || !Mathf.Approximately(levelNodeHeight, profile.astrolabeLevelNodeHeight);

        coreRadius = profile.astrolabeCoreRadius;
        ringRadialThickness = profile.astrolabeRingRadialThickness;
        ringAxialHeight = profile.astrolabeRingAxialHeight;
        levelNodeRadius = profile.astrolabeLevelNodeRadius;
        levelNodeHeight = profile.astrolabeLevelNodeHeight;
        outerShellMargin = profile.astrolabeOuterShellMargin;
        baseRingRadius = profile.GetAstrolabeRingRadius(0);

        if (coreRenderer != null)
        {
            coreRenderer.transform.localScale = Vector3.one * (coreRadius * 2f);
        }

        if (nodeChanged && _sharedNodeMesh != null)
        {
            DestroyObjectSafe(_sharedNodeMesh);
            _sharedNodeMesh = null;
        }
    }

    private static void DestroyObjectSafe(Object obj)
    {
        if (obj == null) return;
        #if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            DestroyImmediate(obj);
            return;
        }
        #endif
        Destroy(obj);
    }

    /// <summary>
    /// Aggiorna il numero di anelli e il raggio del guscio esterno Fresnel in base al livello (1..5),
    /// mantenendo nucleo, spessori e gemme identici al Livello 1.
    /// </summary>
    public void ApplyStageLevel(int level, bool instant = false)
    {
        int clampedLevel = Mathf.Clamp(level, 1, DroneManager.MAX_ACTIVE_THEORY_SLOTS);
        _currentStageLevel = clampedLevel;
        _hasExplicitStageLevel = true;

        if (useStandardStageScale)
        {
            ApplyProfileBaseDimensions();
        }

        SyncWithDroneManager();

        float desiredOuter = useStandardStageScale
            ? OrbitalSphereScaleProfile.Instance.GetRadiusForLevel(clampedLevel)
            : _targetOuterRadius;

        if (instant || _currentOuterRadius <= 0.001f)
        {
            _currentOuterRadius = desiredOuter;
            _startOuterRadius = desiredOuter;
            _targetOuterRadius = desiredOuter;
            _isOuterGrowing = false;
            ApplyOuterShellRadius(_currentOuterRadius);
        }
        else if (!Mathf.Approximately(_targetOuterRadius, desiredOuter))
        {
            _startOuterRadius = _currentOuterRadius;
            _targetOuterRadius = desiredOuter;
            _outerGrowthElapsed = 0f;
            _outerGrowthDuration = Mathf.Max(0.05f, OrbitalSphereScaleProfile.Instance.growthTransitionDuration);
            _isOuterGrowing = true;
        }
    }

    /// <summary>
    /// Mostra il nuovo anello N+1 in modalità olografica durante la costruzione di un upgrade (Livello > 1).
    /// </summary>
    public void SetUpgradePreviewRing(int targetLevel, float progress01, Color holoColor)
    {
        if (targetLevel <= 1)
        {
            ClearUpgradePreviewRing();
            return;
        }

        bool levelChanged = _previewUpgradeTargetLevel != targetLevel;
        _previewUpgradeTargetLevel = Mathf.Clamp(targetLevel, 2, DroneManager.MAX_ACTIVE_THEORY_SLOTS);
        _previewProgress01 = Mathf.Clamp01(progress01);
        _previewHoloColor = holoColor;

        if (levelChanged)
        {
            SyncWithDroneManager();
        }

        int previewIdx = _previewUpgradeTargetLevel - 1;
        if (previewIdx >= 0 && previewIdx < _ringSlots.Count)
        {
            ApplyPreviewShaderStateToRing(_ringSlots[previewIdx], isPreview: true);
        }
    }

    /// <summary>
    /// Termina l'anteprima olografica dell'anello in costruzione e ripristina il materiale solido standard.
    /// </summary>
    public void ClearUpgradePreviewRing()
    {
        int prevTarget = _previewUpgradeTargetLevel;
        _previewUpgradeTargetLevel = 0;
        _previewProgress01 = 0f;

        int previewIdx = prevTarget - 1;
        if (previewIdx >= 0 && previewIdx < _ringSlots.Count)
        {
            ApplyPreviewShaderStateToRing(_ringSlots[previewIdx], isPreview: false);
        }

        if (_isVisible)
        {
            SyncWithDroneManager();
        }
    }

    private void ApplyPreviewShaderStateToRing(RingSlotVisual slot, bool isPreview)
    {
        if (slot == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        float holoBlend = isPreview ? Mathf.Lerp(1f, 0f, _previewProgress01) : 0f;
        float fadeAlpha = isPreview ? Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0f, 1f, _previewProgress01)) : 1f;
        float powerProg = isPreview ? 0.25f : 1f;

        if (slot.ringRenderer != null)
        {
            slot.ringRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropHologramBlend, holoBlend);
            _mpb.SetColor(PropHologramColor, _previewHoloColor);
            _mpb.SetFloat(PropFadeAlpha, fadeAlpha);
            _mpb.SetFloat(PropPowerProgress, powerProg);
            slot.ringRenderer.SetPropertyBlock(_mpb);
        }

        for (int n = 0; n < slot.levelNodeRenderers.Length; n++)
        {
            MeshRenderer nodeMr = slot.levelNodeRenderers[n];
            if (nodeMr == null) continue;
            nodeMr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropHologramBlend, holoBlend);
            _mpb.SetColor(PropHologramColor, _previewHoloColor);
            _mpb.SetFloat(PropFadeAlpha, fadeAlpha);
            _mpb.SetFloat(PropPowerProgress, powerProg);
            nodeMr.SetPropertyBlock(_mpb);
        }
    }

    /// <summary>
    /// Attiva l'impulso velocissimo lungo i circuiti neon della sfera centrale.
    /// </summary>
    [ContextMenu("Test Data Surge Pulse")]
    public void TriggerDataPulse(float intensity = 1f)
    {
        _pulseLevel = Mathf.Clamp01(Mathf.Max(_pulseLevel, intensity));
    }

    private void HandleTheoryDataReceived(int amount)
    {
        if (!_isVisible) return;
        // Se il VFX di trasferimento 3D è partito in questo frame, sarà l'arrivo dei pacchetti a innescare i pulse
        if (TheoryDataTransferVFXController.Instance != null && TheoryDataTransferVFXController.Instance.LastTransferSucceeded)
        {
            return;
        }
        float strength = Mathf.Clamp(0.65f + amount * 0.05f, 0.65f, 1.0f);
        TriggerDataPulse(strength);
    }

    /// <summary>
    /// Sincronizza numero di anelli (1..5 in base al livello di mod_astrolabe), colori rarità e nodi livello con DroneManager.
    /// </summary>
    public void SyncWithDroneManager()
    {
        if (useStandardStageScale)
        {
            ApplyProfileBaseDimensions();
        }
        EnsureHierarchyAndMaterials();

        DroneManager dm = DroneManager.Instance;
        int builtLevel = _currentStageLevel;
        if (OrbitalStationManager.ActiveInstance != null)
        {
            int osmLvl = OrbitalStationManager.ActiveInstance.GetPieceLevel("mod_astrolabe");
            if (osmLvl > 0)
            {
                builtLevel = osmLvl;
                _currentStageLevel = Mathf.Clamp(osmLvl, 1, DroneManager.MAX_ACTIVE_THEORY_SLOTS);
            }
            else if (!_hasExplicitStageLevel)
            {
                builtLevel = 1;
            }
        }
        else if (dm != null && !_hasExplicitStageLevel)
        {
            builtLevel = Mathf.Clamp(dm.GetMaxActiveTheories(), 1, DroneManager.MAX_ACTIVE_THEORY_SLOTS);
        }

        builtLevel = Mathf.Clamp(builtLevel, 1, DroneManager.MAX_ACTIVE_THEORY_SLOTS);
        int maxSlots = builtLevel;
        int visibleRings = (_previewUpgradeTargetLevel > maxSlots)
            ? Mathf.Clamp(_previewUpgradeTargetLevel, maxSlots, DroneManager.MAX_ACTIVE_THEORY_SLOTS)
            : maxSlots;

        List<string> activeIds = dm != null ? dm.activeTheoryIDs : null;

        // Aggiunge solo eventuali nuovi anelli esterni senza toccare o scalare quelli già esistenti
        while (_ringSlots.Count < visibleRings)
        {
            CreateRingSlot(_ringSlots.Count);
        }

        for (int i = 0; i < _ringSlots.Count; i++)
        {
            RingSlotVisual slot = _ringSlots[i];
            if (useStandardStageScale)
            {
                EnsureRingSlotGeometryMatchesProfile(slot);
            }

            bool isPreviewRing = _previewUpgradeTargetLevel > maxSlots && i == _previewUpgradeTargetLevel - 1;
            bool slotUnlocked = i < maxSlots || isPreviewRing;
            if (slot.pivotTransform.gameObject.activeSelf != slotUnlocked)
            {
                slot.pivotTransform.gameObject.SetActive(slotUnlocked);
            }
            if (!slotUnlocked) continue;

            if (isPreviewRing)
            {
                slot.isActive = false;
                slot.activeLevel = 0;
                slot.targetColor = Color.black;
                slot.activationProgress = 0f;
                for (int n = 0; n < slot.nodeActivation.Length; n++)
                {
                    slot.nodeActivation[n] = 0f;
                }
                ApplyRingVisualState(slot);
                ApplyPreviewShaderStateToRing(slot, isPreview: true);
                continue;
            }

            PhysicalTheorySO theory = null;
            int level = 0;

            if (dm != null && activeIds != null && i < activeIds.Count && !string.IsNullOrEmpty(activeIds[i]))
            {
                theory = dm.GetTheoryDefinition(activeIds[i]);
                if (theory != null && dm.theoryDatabase != null && dm.theoryDatabase.TryGetValue(theory.id, out DroneManager.RuntimeTheory rt))
                {
                    level = Mathf.Clamp(rt.level, 0, PhysicalTheorySO.MAX_LEVEL);
                }
            }

            slot.isActive = theory != null && level > 0;
            slot.activeLevel = level;
            slot.targetColor = slot.isActive ? GetColorForRarity(theory.rarity) : Color.black;

            if (!_hasCompletedInitialSync)
            {
                slot.activationProgress = slot.isActive ? 1f : 0f;
                slot.currentColor = slot.targetColor;
                for (int n = 0; n < slot.nodeActivation.Length; n++)
                {
                    slot.nodeActivation[n] = (slot.isActive && n < slot.activeLevel) ? 1f : 0f;
                }
                ApplyRingVisualState(slot);
            }
            else if (slot.isActive && slot.activationProgress <= 0.001f)
            {
                // Quando passa da spento ad acceso, parte subito dal colore della nuova teoria a luminosità 0
                slot.currentColor = slot.targetColor;
            }
        }

        _hasCompletedInitialSync = true;

        float targetShellRadius = useStandardStageScale
            ? OrbitalSphereScaleProfile.Instance.GetRadiusForLevel(maxSlots)
            : (baseRingRadius + Mathf.Max(0, maxSlots - 1) * ringRadiusStep + outerShellMargin);

        if (_currentOuterRadius <= 0.001f)
        {
            _targetOuterRadius = targetShellRadius;
            _currentOuterRadius = _targetOuterRadius;
            ApplyOuterShellRadius(_currentOuterRadius);
        }
        else if (!_isOuterGrowing)
        {
            _targetOuterRadius = targetShellRadius;
        }
    }

    private void EnsureHierarchyAndMaterials()
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        if (visualRoot == null) visualRoot = gameObject;

        if (ringsContainer == null)
        {
            GameObject container = new GameObject("Astrolabe_Rings");
            container.transform.SetParent(visualRoot.transform, false);
            ringsContainer = container.transform;
        }

        if (coreRenderer == null)
        {
            GameObject coreObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coreObj.name = "Astrolabe_CircuitCore";
            coreObj.transform.SetParent(visualRoot.transform, false);
            coreObj.transform.localScale = Vector3.one * (coreRadius * 2f);
            Collider col = coreObj.GetComponent<Collider>();
            if (col != null) DestroyObjectSafe(col);
            coreRenderer = coreObj.GetComponent<MeshRenderer>();
        }

        if (coreMaterialAsset == null)
        {
            Shader s = Shader.Find("Aetheris/AstrolabeCoreCircuits");
            if (s != null) coreMaterialAsset = new Material(s);
        }
        if (coreRenderer != null && coreMaterialAsset != null && coreRenderer.sharedMaterial != coreMaterialAsset)
        {
            coreRenderer.sharedMaterial = coreMaterialAsset;
        }

        if (ringMaterialAsset == null)
        {
            Shader s = Shader.Find("Aetheris/AstrolabeRing");
            if (s != null) ringMaterialAsset = new Material(s);
        }

        if (outerShellTransform == null)
        {
            GameObject shellObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shellObj.name = "Astrolabe_OuterFresnelShell";
            shellObj.transform.SetParent(visualRoot.transform, false);
            Collider col = shellObj.GetComponent<Collider>();
            if (col != null) DestroyObjectSafe(col);
            outerShellTransform = shellObj.transform;
            outerShellRenderer = shellObj.GetComponent<MeshRenderer>();
        }

        if (outerShellMaterialAsset == null)
        {
            Shader s = Shader.Find("Aetheris/AstrolabeOuterShell");
            if (s != null) outerShellMaterialAsset = new Material(s);
        }
        if (outerShellRenderer != null && outerShellMaterialAsset != null && outerShellRenderer.sharedMaterial != outerShellMaterialAsset)
        {
            outerShellRenderer.sharedMaterial = outerShellMaterialAsset;
        }

        if (interactionCollider == null)
        {
            interactionCollider = GetComponent<SphereCollider>();
            if (interactionCollider == null)
            {
                interactionCollider = gameObject.AddComponent<SphereCollider>();
            }
        }

        if (_sharedNodeMesh == null)
        {
            _sharedNodeMesh = AstrolabeSphereBuilder.CreateLevelNodeMesh(levelNodeRadius, levelNodeHeight);
        }
    }

    private void CreateRingSlot(int index)
    {
        float radius = useStandardStageScale
            ? OrbitalSphereScaleProfile.Instance.GetAstrolabeRingRadius(index)
            : (baseRingRadius + index * ringRadiusStep);

        GameObject pivotObj = new GameObject($"RingSlot_{index}");
        pivotObj.transform.SetParent(ringsContainer, false);

        // Inclinazioni ordinate e sfalsate per evitare allineamenti piatti
        Vector3 tilt = new Vector3(
            24f + (index * 33f) % 120f,
            (index * 47f) % 180f,
            -18f + (index * 29f) % 90f
        );
        pivotObj.transform.localRotation = Quaternion.Euler(tilt);

        GameObject spinObj = new GameObject("Spin");
        spinObj.transform.SetParent(pivotObj.transform, false);

        MeshFilter mf = spinObj.AddComponent<MeshFilter>();
        mf.sharedMesh = AstrolabeSphereBuilder.CreateRingMesh(radius, ringRadialThickness, ringAxialHeight, 72);

        MeshRenderer mr = spinObj.AddComponent<MeshRenderer>();
        if (ringMaterialAsset != null) mr.sharedMaterial = ringMaterialAsset;

        float perpAngleRad = (index * 53f) * Mathf.Deg2Rad;
        Vector3 perpAxis = new Vector3(Mathf.Cos(perpAngleRad), 0f, Mathf.Sin(perpAngleRad)).normalized;

        var slot = new RingSlotVisual
        {
            slotIndex = index,
            radius = radius,
            pivotTransform = pivotObj.transform,
            spinTransform = spinObj.transform,
            ringRenderer = mr,
            ringFilter = mf,
            baseTiltEuler = tilt,
            spinDirection = (index % 2 == 0) ? 1f : -1f,
            perpAxis = perpAxis,
            perpDirection = (index % 3 == 0) ? -1f : 1f
        };

        // 3 nodi/gemme incastonati a 0°, 120°, 240° lungo la circonferenza dell'anello
        for (int n = 0; n < PhysicalTheorySO.MAX_LEVEL; n++)
        {
            float angleRad = (n * 120f) * Mathf.Deg2Rad;
            GameObject nodeObj = new GameObject($"LevelNode_{n + 1}");
            nodeObj.transform.SetParent(spinObj.transform, false);
            nodeObj.transform.localPosition = new Vector3(
                Mathf.Cos(angleRad) * radius,
                0f,
                Mathf.Sin(angleRad) * radius
            );
            nodeObj.transform.localRotation = Quaternion.Euler(0f, -n * 120f, 0f);

            MeshFilter nodeMf = nodeObj.AddComponent<MeshFilter>();
            nodeMf.sharedMesh = _sharedNodeMesh;

            MeshRenderer nodeMr = nodeObj.AddComponent<MeshRenderer>();
            if (ringMaterialAsset != null) nodeMr.sharedMaterial = ringMaterialAsset;
            slot.levelNodeRenderers[n] = nodeMr;
        }

        _ringSlots.Add(slot);
    }

    private void EnsureRingSlotGeometryMatchesProfile(RingSlotVisual slot)
    {
        if (slot == null || !useStandardStageScale) return;

        float expectedRadius = OrbitalSphereScaleProfile.Instance.GetAstrolabeRingRadius(slot.slotIndex);
        if (Mathf.Abs(slot.radius - expectedRadius) <= 0.0005f) return;

        slot.radius = expectedRadius;
        if (slot.ringFilter != null)
        {
            if (slot.ringFilter.sharedMesh != null)
            {
                DestroyObjectSafe(slot.ringFilter.sharedMesh);
            }
            slot.ringFilter.sharedMesh = AstrolabeSphereBuilder.CreateRingMesh(expectedRadius, ringRadialThickness, ringAxialHeight, 72);
        }

        for (int n = 0; n < slot.levelNodeRenderers.Length; n++)
        {
            MeshRenderer nodeMr = slot.levelNodeRenderers[n];
            if (nodeMr == null) continue;

            float angleRad = (n * 120f) * Mathf.Deg2Rad;
            nodeMr.transform.localPosition = new Vector3(
                Mathf.Cos(angleRad) * expectedRadius,
                0f,
                Mathf.Sin(angleRad) * expectedRadius
            );

            MeshFilter nodeMf = nodeMr.GetComponent<MeshFilter>();
            if (nodeMf != null && _sharedNodeMesh != null && nodeMf.sharedMesh != _sharedNodeMesh)
            {
                nodeMf.sharedMesh = _sharedNodeMesh;
            }
        }
    }

    private void ApplyRingVisualState(RingSlotVisual slot)
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        float ease = Mathf.SmoothStep(0f, 1f, slot.activationProgress);

        if (slot.ringRenderer != null)
        {
            float targetEmission = 1.45f + (slot.activeLevel * 0.25f);
            float targetFlow = 1.4f + (slot.activeLevel * 0.6f);

            slot.ringRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropIsActive, ease);
            _mpb.SetColor(PropRingColor, slot.currentColor);
            _mpb.SetFloat(PropEmissionIntensity, Mathf.Lerp(0f, targetEmission, ease));
            _mpb.SetFloat(PropFlowSpeed, Mathf.Lerp(0f, targetFlow, ease));
            slot.ringRenderer.SetPropertyBlock(_mpb);
        }

        for (int n = 0; n < slot.levelNodeRenderers.Length; n++)
        {
            MeshRenderer nodeMr = slot.levelNodeRenderers[n];
            if (nodeMr == null) continue;

            float nodeEase = Mathf.SmoothStep(0f, 1f, slot.nodeActivation[n]);
            nodeMr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropIsActive, nodeEase);
            _mpb.SetColor(PropRingColor, slot.currentColor);
            _mpb.SetFloat(PropEmissionIntensity, Mathf.Lerp(0f, 2.8f, nodeEase));
            _mpb.SetFloat(PropFlowSpeed, Mathf.Lerp(0f, 2.5f, nodeEase));
            nodeMr.SetPropertyBlock(_mpb);
        }
    }

    private void UpdateCoreCircuitPulse()
    {
        if (_pulseLevel > 0.001f)
        {
            _pulsePhase += Time.deltaTime * dataSurgeFlowSpeed;
            _pulseLevel = Mathf.MoveTowards(_pulseLevel, 0f, Time.deltaTime * dataSurgeDecaySpeed);
        }
        else
        {
            _pulseLevel = 0f;
        }

        if (coreRenderer != null)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            coreRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropPulseLevel, _pulseLevel);
            _mpb.SetFloat(PropPulsePhase, _pulsePhase);
            coreRenderer.SetPropertyBlock(_mpb);
        }
    }

    private void UpdateRingsRotation()
    {
        float dt = Time.deltaTime;
        float step = dt / Mathf.Max(0.05f, activationDuration);

        for (int i = 0; i < _ringSlots.Count; i++)
        {
            RingSlotVisual slot = _ringSlots[i];
            if (!slot.pivotTransform.gameObject.activeSelf) continue;

            bool visualDirty = false;
            float targetProgress = slot.isActive ? 1f : 0f;
            if (!Mathf.Approximately(slot.activationProgress, targetProgress))
            {
                slot.activationProgress = Mathf.MoveTowards(slot.activationProgress, targetProgress, step);
                visualDirty = true;
            }

            if (slot.isActive && slot.currentColor != slot.targetColor)
            {
                slot.currentColor = Color.Lerp(slot.currentColor, slot.targetColor, dt * 4f);
                visualDirty = true;
            }

            for (int n = 0; n < slot.nodeActivation.Length; n++)
            {
                float targetNode = (slot.isActive && n < slot.activeLevel) ? 1f : 0f;
                if (!Mathf.Approximately(slot.nodeActivation[n], targetNode))
                {
                    slot.nodeActivation[n] = Mathf.MoveTowards(slot.nodeActivation[n], targetNode, step);
                    visualDirty = true;
                }
            }

            if (visualDirty)
            {
                ApplyRingVisualState(slot);
            }

            float ease = Mathf.SmoothStep(0f, 1f, slot.activationProgress);
            float targetSpin = activeRingSpinSpeed + (slot.activeLevel * spinSpeedPerLevel);
            float targetPerp = activeRingPerpSpeed + (slot.activeLevel * perpSpeedPerLevel);

            float speed = Mathf.Lerp(emptyRingSpinSpeed, targetSpin, ease);
            float perpSpeed = Mathf.Lerp(emptyRingPerpSpeed, targetPerp, ease);

            slot.spinTransform.Rotate(Vector3.up, speed * slot.spinDirection * dt, Space.Self);
            slot.pivotTransform.Rotate(slot.perpAxis, perpSpeed * slot.perpDirection * dt, Space.Self);
        }
    }

    private void UpdateOuterShellScale()
    {
        if (_isOuterGrowing)
        {
            _outerGrowthElapsed += Time.deltaTime;
            float t = _outerGrowthDuration > 0.001f ? Mathf.Clamp01(_outerGrowthElapsed / _outerGrowthDuration) : 1f;
            _currentOuterRadius = Mathf.SmoothStep(_startOuterRadius, _targetOuterRadius, t);
            ApplyOuterShellRadius(_currentOuterRadius);
            if (t >= 1f)
            {
                _currentOuterRadius = _targetOuterRadius;
                _isOuterGrowing = false;
            }
            return;
        }

        if (Mathf.Abs(_currentOuterRadius - _targetOuterRadius) > 0.0005f)
        {
            _currentOuterRadius = Mathf.Lerp(_currentOuterRadius, _targetOuterRadius, Time.deltaTime * shellResizeSmoothSpeed);
            ApplyOuterShellRadius(_currentOuterRadius);
        }
    }

    private void ApplyOuterShellRadius(float radius)
    {
        if (outerShellTransform != null)
        {
            outerShellTransform.localScale = Vector3.one * (radius * 2f);
        }
        if (interactionCollider != null)
        {
            interactionCollider.radius = radius;
        }
    }

    private Color GetColorForRarity(TheoryRarity rarity)
    {
        switch (rarity)
        {
            case TheoryRarity.Avanzata: return colorAvanzata;
            case TheoryRarity.Rivoluzionaria: return colorRivoluzionaria;
            case TheoryRarity.Unificata: return colorUnificata;
            default: return colorBase;
        }
    }
}
