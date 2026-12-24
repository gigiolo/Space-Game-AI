// --- File: _Scripts/World/SuperCondenserController.cs ---
using System.Collections.Generic;
using BreakInfinity;
using UnityEngine;

/// <summary>
/// Gestisce il Super Condensatore Orbitante e il relativo flusso particellare a vortice dagli emitter:
/// 1. Posizionamento adattivo sopra il Polo Nord del pianeta orbitato.
/// 2. Bagliore istantaneo reattivo al flusso energetico reale, al moltiplicatore e alla temperatura.
/// 3. ParticleSystem centralizzato con budget adattivo (High/Low Quality) e traiettoria
///    a vortice calcolata interamente in Vertex Shader (Shader "Aetheris/EnergySpiralFlow").
/// </summary>
public class SuperCondenserController : MonoBehaviour, IOrbitalSphereStageTarget
{
    public static SuperCondenserController Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<SuperCondenserController>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static SuperCondenserController _instance;

    [Header("Riferimenti Visivi Condensatore (Placeholder / Modello)")]
    [Tooltip("Radice visuale del condensatore (attivata solo quando costruito o in cantiere).")]
    [SerializeField] private GameObject visualRoot = null;

    [Tooltip("Renderer del placeholder o del modello 3D definitivo (pilotati via MaterialPropertyBlock).")]
    [SerializeField] private List<Renderer> condenserRenderers = new List<Renderer>();

    [Tooltip("Luce opzionale del nucleo del condensatore.")]
    [SerializeField] private Light condenserLight = null;

    [Tooltip("Crea automaticamente una Point Light leggera (no ombre, spenta su Low Quality) se non assegnata nel prefab.")]
    [SerializeField] private bool autoCreateCoreLight = true;

    [Header("Guscio Geodesico Olografico (Esagoni & Pentagoni)")]
    [Tooltip("Abilita il guscio esterno arancione olografico semitrasparente a rete di esagoni e pentagoni.")]
    [SerializeField] private bool enableHexHoloShell = true;

    [Tooltip("Frequenza geodetica: 4 = 162 celle (150 esagoni + 12 pentagoni), 5 = 252 celle (240 esagoni + 12 pentagoni).")]
    [Range(2, 24)]
    [SerializeField] private int geodesicFrequency = 5;

    [Header("Progressione Dimensioni Standard (Livelli 1..5)")]
    [Tooltip("Se attivo, sincronizza raggio della sfera centrale/guscio e frequenza geodetica ai livelli tramite OrbitalSphereScaleProfile.")]
    [SerializeField] private bool useStandardStageScale = true;

    [Tooltip("Raggio locale del guscio geodetico rispetto a VisualRoot.")]
    [SerializeField] private float hexShellRadius = 0.5f;

    [Tooltip("Scala della sfera interna rispetto a VisualRoot per lasciar spazio al guscio olografico.")]
    [Range(0.25f, 0.90f)]
    [SerializeField] private float innerCoreScaleRatio = 0.66f;

    [Tooltip("Rotazione relativa del guscio geodetico rispetto al nucleo interno (gradi/sec).")]
    [SerializeField] private float hexShellRelativeSpinSpeed = -6f;

    [Tooltip("Renderer del guscio geodetico arancione olografico.")]
    [SerializeField] private MeshRenderer hexShellRenderer = null;

    [Tooltip("Materiale del guscio geodetico (shader Aetheris/SuperCondenserHexShell).")]
    [SerializeField] private Material hexShellMaterialAsset = null;

    [Tooltip("Materiale della sfera interna (fallback se il prefab ha materiali mancanti).")]
    [SerializeField] private Material innerCoreMaterialAsset = null;

    [Tooltip("Intensità olografica del guscio a riposo (arancione fisso).")]
    [SerializeField] private float hexShellIdleIntensity = 1.0f;

    [Tooltip("Intensità olografica del guscio al picco del moltiplicatore (arancione fisso).")]
    [SerializeField] private float hexShellBoostIntensity = 1.75f;

    [Tooltip("Intensità del riflesso interno del nucleo sul guscio geodetico (a riposo -> boost).")]
    [SerializeField] private float hexShellCoreBounceBase = 0.26f;
    [SerializeField] private float hexShellCoreBounceBoost = 0.58f;

    [Header("Posizionamento Orbitale")]
    [Tooltip("Quota extra sopra il raggio superficiale al Polo Nord del pianeta.")]
    [SerializeField] private float northPoleClearance = 0.72f;

    [Tooltip("Velocità base di rotazione del condensatore attorno al proprio asse (gradi/sec).")]
    [SerializeField] private float idleSpinSpeed = 24f;

    [Header("Flusso Particellare a Vortice (GPU)")]
    [Tooltip("ParticleSystem dedicato al flusso dagli emitter verso il condensatore.")]
    [SerializeField] private ParticleSystem energyFlowPS = null;

    [Tooltip("Materiale con shader Aetheris/EnergySpiralFlow.")]
    [SerializeField] private Material flowMaterialAsset = null;

    [Tooltip("Durata del viaggio delle particelle a riposo (1x).")]
    [SerializeField] private float baseTravelDuration = 18.5f;

    [Tooltip("Durata del viaggio al picco del moltiplicatore (più rapido e intenso).")]
    [SerializeField] private float boostTravelDuration = 10.5f;

    [Tooltip("Dimensione base delle particelle a riposo.")]
    [SerializeField] private float baseParticleSize = 0.0275f;

    [Tooltip("Dimensione delle particelle al picco del moltiplicatore.")]
    [SerializeField] private float boostParticleSize = 0.095f;

    [Tooltip("Numero massimo di particelle vive nel pool Shuriken (High / Low).")]
    [SerializeField] private int maxParticlesHigh = 240;
    [SerializeField] private int maxParticlesLow = 72;

    [Header("Progressione Visiva Globale (Pianeta 1 -> 6)")]
    [Tooltip("Esponente log10 della produzione nominale/sec associato all'inizio di Pianeta 1 (es. -2 = 0.01/s).")]
    [SerializeField] private float minLog10Income = -2f;

    [Tooltip("Esponente log10 della produzione nominale/sec associato al picco endgame (es. 38 = 1e38/s).")]
    [SerializeField] private float maxLog10Income = 38f;

    [Tooltip("Durata del viaggio delle particelle a riposo in endgame (più veloce = più emissioni/s a parità di particelle vive).")]
    [SerializeField] private float endgameBaseTravelDuration = 3.2f;

    [Tooltip("Durata del viaggio delle particelle al picco Energy Button in endgame.")]
    [SerializeField] private float endgameBoostTravelDuration = 2.0f;

    [Tooltip("Soglia di globalProgress01 entro cui il numero simultaneo di particelle raggiunge il plateau mobile (protezione GPU).")]
    [Range(0.2f, 1.0f)] [SerializeField] private float particleCountPlateauProgress = 0.65f;

    [Tooltip("Allungamento cometa minimo a inizio Pianeta 1 (1 = scintilla tonda) vs endgame (Pianeta 6).")]
    [Range(1.0f, 3.0f)] [SerializeField] private float earlyCometStretch = 1.0f;
    [Range(1.5f, 8.0f)] [SerializeField] private float endgameCometStretch = 4.6f;

    [Tooltip("Giri elicoidali (_SwirlTurns) a inizio Pianeta 1 vs endgame (Pianeta 6).")]
    [Range(0.1f, 2.0f)] [SerializeField] private float earlySwirlTurns = 0.425f;
    [Range(0.2f, 2.5f)] [SerializeField] private float endgameSwirlTurns = 0.72f;

    [Header("Profilo Plasma Shader (Pianeta 1 -> 6)")]
    [Tooltip("Dimensione base delle particelle a riposo in endgame (Pianeta 6) prima del picco Energy Button.")]
    [SerializeField] private float endgameBaseParticleSize = 0.068f;

    [Tooltip("Dimensione delle particelle al picco Energy Button in endgame (Pianeta 6).")]
    [SerializeField] private float endgameBoostParticleSize = 0.145f;

    [Tooltip("Raggio del nucleo incandescente (_CoreSize) a inizio Pianeta 1 vs fine Pianeta 6.")]
    [Range(0.05f, 0.8f)] [SerializeField] private float earlyCoreSize = 0.18f;
    [Range(0.05f, 0.8f)] [SerializeField] private float endgameCoreSize = 0.46f;

    [Tooltip("Intensità del nucleo (_CoreIntensity) a inizio Pianeta 1 vs fine Pianeta 6.")]
    [Range(0.5f, 6.0f)] [SerializeField] private float earlyCoreIntensity = 1.6f;
    [Range(0.5f, 6.0f)] [SerializeField] private float endgameCoreIntensity = 4.2f;

    [Tooltip("Ampiezza dell'alone esterno (_HaloFalloff: valori più bassi = alone più ampio e ricco).")]
    [Range(0.5f, 5.0f)] [SerializeField] private float earlyHaloFalloff = 2.4f;
    [Range(0.5f, 5.0f)] [SerializeField] private float endgameHaloFalloff = 0.95f;

    [Tooltip("Moltiplicatore massimo di _MasterBrightness in endgame (continua la crescita dopo il plateau particelle).")]
    [Range(1.0f, 4.0f)] [SerializeField] private float endgameBrightnessMultiplier = 2.60f;

    [Header("Scalabilità Flusso con Emitter & Ricerche")]
    [Tooltip("Intervallo base in secondi tra un'emissione e la successiva per singolo emitter a inizio partita (es. 4.0 = 1 particella ogni 4s per emitter).")]
    [Range(0.2f, 15.0f)] [SerializeField] private float baseSecondsPerEmitter = 4.0f;

    [Tooltip("Fattore di accelerazione per decade (x10) di produzione per emitter data dalle ricerche (es. 0.6 = +60% frequenza ogni x10).")]
    [Range(0.0f, 3.0f)] [SerializeField] private float researchRateLogWeight = 0.6f;

    [Tooltip("Bonus massimo alla dimensione delle particelle dato dalle ricerche (es. 0.35 = +35%).")]
    [Range(0.0f, 1.0f)] [SerializeField] private float researchSizeBonusMax = 0.35f;

    [Tooltip("Bonus massimo alla luminosità delle particelle dato dalle ricerche (es. 0.45 = +45%).")]
    [Range(0.0f, 1.5f)] [SerializeField] private float researchBrightnessBonusMax = 0.45f;

    [Header("Palette Termica & Moltiplicatore")]
    [ColorUsage(true, true)] [SerializeField] private Color nominalColor = new Color(0.25f, 0.85f, 1.0f, 1.0f);
    [ColorUsage(true, true)] [SerializeField] private Color maxPowerColor = new Color(0.55f, 0.95f, 1.0f, 1.0f);
    [ColorUsage(true, true)] [SerializeField] private Color overheatColor = new Color(1.0f, 0.35f, 0.05f, 1.0f);
    [ColorUsage(true, true)] [SerializeField] private Color meltdownColor = new Color(0.95f, 0.05f, 0.05f, 1.0f);

    [SerializeField] private float minCondenserEmissionIntensity = 0.9f;
    [SerializeField] private float maxCondenserEmissionIntensity = 4.2f;
    [SerializeField] private float maxLightIntensity = 3.5f;

    [Header("Collo di Bottiglia Logistico (Deriva Tangenziale)")]
    [Tooltip("Frazione minima del tragitto (0..1) da cui le particelle in eccesso iniziano a staccarsi.")]
    [Range(0.05f, 0.95f)] [SerializeField] private float rejectSplitMinT = 0.35f;

    [Tooltip("Frazione massima del tragitto (0..1) entro cui le particelle in eccesso si staccano.")]
    [Range(0.05f, 0.95f)] [SerializeField] private float rejectSplitMaxT = 0.70f;

    [Tooltip("Distanza di deriva lungo la tangente della spirale per un distacco a metà tragitto.")]
    [Range(0.0f, 5.0f)] [SerializeField] private float rejectTangentDriftDistance = 1.45f;

    [Tooltip("Spinta radiale verso l'esterno al momento del distacco (allontana dal pianeta/condensatore).")]
    [Range(0.0f, 3.0f)] [SerializeField] private float rejectOutwardPushDistance = 0.55f;

    [Tooltip("Decelerazione balistica della particella alla deriva nello spazio.")]
    [Range(0.5f, 6.0f)] [SerializeField] private float rejectDriftDeceleration = 2.4f;

    [Tooltip("Moltiplicatore velocità di dissolvenza (opacità e dimensione) durante la deriva.")]
    [Range(0.5f, 4.0f)] [SerializeField] private float rejectFadeSpeed = 1.35f;

    [Header("Nastri Elicoidali Continui (Legacy / Sostituito)")]
    [Tooltip("Legacy: sostituito da EnergyConvergenceVFXController (scariche convergenti + flusso vorticoso concentrato). Lasciare spento salvo test.")]
    [SerializeField] private bool enableSpiralRibbons = false;

    [Tooltip("MeshRenderer dedicato ai nastri elicoidali continui (1 sola Draw Call).")]
    [SerializeField] private MeshRenderer spiralRibbonsRenderer = null;

    [Tooltip("Materiale con shader Aetheris/EnergySpiralRibbons.")]
    [SerializeField] private Material ribbonMaterialAsset = null;

    [Tooltip("Soglia di globalProgress01 oltre cui emergono i nastri elicoidali continui.")]
    [Range(0.0f, 0.9f)] [SerializeField] private float ribbonsActivationProgress = 0.30f;

    [SerializeField] private float ribbonBaseHalfWidth = 0.030f;
    [SerializeField] private float ribbonEndgameHalfWidth = 0.068f;
    [SerializeField] private float ribbonSwirlTurns = 0.50f;
    [SerializeField] private float ribbonPulseSpeedBase = 2.6f;
    [SerializeField] private float ribbonPulseSpeedBoost = 7.5f;

    [Header("Corona Energetica Condensatore")]
    [Tooltip("MeshRenderer billboard dedicato alla corona/aura attorno al condensatore (non altera la scala della mesh).")]
    [SerializeField] private MeshRenderer condenserCoronaRenderer = null;

    [Tooltip("Materiale con shader Aetheris/ProbeGlowParticle per la corona.")]
    [SerializeField] private Material coronaMaterialAsset = null;

    [SerializeField] private float coronaEarlyScale = 0.35f;
    [SerializeField] private float coronaEndgameScale = 1.65f;
    [SerializeField] private float coronaBoostScaleAdd = 0.45f;

    [Header("Scariche Convergenti & Flusso Concentrato")]
    [Tooltip("Controller delle onde di plasma lungo le connessioni degli emitter e del fascio di comete concatenate verso il condensatore (creato automaticamente se non assegnato).")]
    [SerializeField] private EnergyConvergenceVFXController convergenceVfx = null;

    private OrbitalStructure _orbitalStructure;
    private PlanetPopulationVisuals _populationVisuals;
    private ParticleSystemRenderer _flowRenderer;
    private Material _runtimeFlowMaterial;
    private Material _runtimeRibbonMaterial;
    private Material _runtimeCoronaMaterial;
    private Material _runtimeHexShellMaterial;
    private Material _runtimeInnerCoreMaterial;
    private Mesh _runtimeHexShellMesh;
    private Mesh _runtimeRibbonMesh;
    private Mesh _runtimeCoronaMesh;
    private MaterialPropertyBlock _condenserMpb;
    private MaterialPropertyBlock _hexShellMpb;
    private MaterialPropertyBlock _ribbonsMpb;
    private MaterialPropertyBlock _coronaMpb;
    private Camera _cachedMainCamera;

    private Vector3 _baseVisualScale = Vector3.one;
    private bool _capturedBaseScale = false;
    private bool _isBuilt = false;
    private bool _isVisible = false;
    private float _emitAccumulator = 0f;
    private float _boundsAnchorTimer = 0f;
    private float _populationLookupCooldown = 0f;
    private bool _renderersChecked = false;
    private int _roundRobinIndex = 0;
    private float _currentGlobalProgress01 = 0f;
    private float _ribbonFlowPhase = 0f;
    private bool _isPlayingIntroReveal = false;
    private bool _introStreamActive = false;

    private int _currentStageLevel = 1;
    private float _currentWorldRadius = 0.20f;
    private float _startWorldRadius = 0.20f;
    private float _targetWorldRadius = 0.20f;
    private float _growthElapsed = 0f;
    private float _growthDuration = 0.75f;
    private bool _isGrowing = false;
    private bool _stageScaleInitialized = false;
    private float _baseHexEdgeWidth = -1f;
    private float _baseHexScanlineFreq = -1f;

    public string StationPieceId => "mod_condenser";
    public float CurrentWorldRadius => _currentWorldRadius;
    public Vector3 GetSphereWorldCenter() => visualRoot != null ? visualRoot.transform.position : transform.position;
    public bool IsPlayingIntroReveal => _isPlayingIntroReveal;
    private float _ribbonSpinPhase = 0f;
    private float _flowWavePhase = 0f;
    private float _absorptionPulse = 0f;
    private float _coreYawAngle = 0f;
    private float _hexShellRelativeYaw = 0f;

    // Ultimi parametri shader calcolati da UpdateFlowVfx, condivisi con EnergyConvergenceVFXController
    private float _lastFlowMasterBrightness = 1.6f;
    private float _lastFlowCoreSize = 0.25f;
    private float _lastFlowCoreIntensity = 2.0f;
    private float _lastFlowHaloFalloff = 1.8f;
    private float _lastFlowCometStretch = 1.6f;
    private float _lastFlowSwirlTurns = 0.425f;
    private float _lastFlowTravelLife = 8.0f;
    private float _lastFlowParticleSize = 0.045f;

    public float GlobalProgress01 => _currentGlobalProgress01;

    private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropCoreHotColor = Shader.PropertyToID("_CoreHotColor");
    private static readonly int PropEnergyLevel = Shader.PropertyToID("_EnergyLevel");
    private static readonly int PropFlowWavePhase = Shader.PropertyToID("_FlowWavePhase");
    private static readonly int PropAbsorptionPulse = Shader.PropertyToID("_AbsorptionPulse");
    private static readonly int PropPlanetDirection = Shader.PropertyToID("_PlanetDirection");
    private static readonly int PropPlanetBounceColor = Shader.PropertyToID("_PlanetBounceColor");
    private static readonly int PropCoreBounceColor = Shader.PropertyToID("_CoreBounceColor");
    private static readonly int PropCoreBounceStrength = Shader.PropertyToID("_CoreBounceStrength");
    private static readonly int PropPowerProgress = Shader.PropertyToID("_PowerProgress");
    private static readonly int PropHologramBlend = Shader.PropertyToID("_HologramBlend");
    private static readonly int PropFadeAlpha = Shader.PropertyToID("_FadeAlpha");
    private static readonly int PropPlanetCenter = Shader.PropertyToID("_PlanetCenter");
    private static readonly int PropTargetPos = Shader.PropertyToID("_TargetPos");
    private static readonly int PropPlanetSafeRadius = Shader.PropertyToID("_PlanetSafeRadius");
    private static readonly int PropMasterBrightness = Shader.PropertyToID("_MasterBrightness");
    private static readonly int PropNoBloomBoost = Shader.PropertyToID("_NoBloomBoost");
    private static readonly int PropCoreSize = Shader.PropertyToID("_CoreSize");
    private static readonly int PropCoreIntensity = Shader.PropertyToID("_CoreIntensity");
    private static readonly int PropHaloFalloff = Shader.PropertyToID("_HaloFalloff");
    private static readonly int PropCometStretch = Shader.PropertyToID("_CometStretch");
    private static readonly int PropBottleneckRejectRatio = Shader.PropertyToID("_BottleneckRejectRatio");
    private static readonly int PropRejectSplitMin = Shader.PropertyToID("_RejectSplitMin");
    private static readonly int PropRejectSplitMax = Shader.PropertyToID("_RejectSplitMax");
    private static readonly int PropRejectTangentSpeed = Shader.PropertyToID("_RejectTangentSpeed");
    private static readonly int PropRejectOutwardSpeed = Shader.PropertyToID("_RejectOutwardSpeed");
    private static readonly int PropRejectDriftDrag = Shader.PropertyToID("_RejectDriftDrag");
    private static readonly int PropRejectFadeSpeed = Shader.PropertyToID("_RejectFadeSpeed");
    private static readonly int PropEfficiencyFactor = Shader.PropertyToID("_EfficiencyFactor");
    private static readonly int PropFlowColor = Shader.PropertyToID("_FlowColor");
    private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
    private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");
    private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
    private static readonly int PropActiveArms = Shader.PropertyToID("_ActiveArms");
    private static readonly int PropRibbonWidth = Shader.PropertyToID("_RibbonWidth");
    private static readonly int PropSwirlTurns = Shader.PropertyToID("_SwirlTurns");
    private static readonly int PropOrbitLift = Shader.PropertyToID("_OrbitLift");
    private static readonly int PropFlowPhase = Shader.PropertyToID("_FlowPhase");
    private static readonly int PropSpinPhase = Shader.PropertyToID("_SpinPhase");
    private static readonly int PropHoloIntensity = Shader.PropertyToID("_HoloIntensity");
    private static readonly int PropPulseSpeed = Shader.PropertyToID("_PulseSpeed");
    private static readonly int PropEdgeWidth = Shader.PropertyToID("_EdgeWidth");
    private static readonly int PropScanlineFreq = Shader.PropertyToID("_ScanlineFreq");

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;

        _condenserMpb = new MaterialPropertyBlock();
        _hexShellMpb = new MaterialPropertyBlock();
        _ribbonsMpb = new MaterialPropertyBlock();
        _coronaMpb = new MaterialPropertyBlock();
        _orbitalStructure = GetComponentInParent<OrbitalStructure>();

        if (visualRoot == null)
        {
            visualRoot = gameObject;
        }

        if (!_capturedBaseScale && visualRoot != null)
        {
            _baseVisualScale = visualRoot.transform.localScale;
            _capturedBaseScale = true;
        }

        if (useStandardStageScale)
        {
            int initLevel = OrbitalStationManager.ActiveInstance != null
                ? Mathf.Max(1, OrbitalStationManager.ActiveInstance.GetPieceLevel("mod_condenser"))
                : 1;
            ApplyStageLevel(initLevel, instant: true);
        }

        EnsureDualSphereVisuals();
        EnsureRendererListPopulated();
        InitializeFlowParticleSystem();
        InitializeSpiralRibbons();
        InitializeCondenserCorona();
        InitializeConvergenceVfx();
        ApplyVisualRootStageScale();
        ApplyHexShellScaleProperties();
    }

    private void Start()
    {
        RefreshBuiltStateFromStationManager();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
        if (_runtimeFlowMaterial != null)
        {
            Destroy(_runtimeFlowMaterial);
            _runtimeFlowMaterial = null;
        }
        if (_runtimeRibbonMaterial != null)
        {
            Destroy(_runtimeRibbonMaterial);
            _runtimeRibbonMaterial = null;
        }
        if (_runtimeCoronaMaterial != null)
        {
            Destroy(_runtimeCoronaMaterial);
            _runtimeCoronaMaterial = null;
        }
        if (_runtimeHexShellMaterial != null)
        {
            Destroy(_runtimeHexShellMaterial);
            _runtimeHexShellMaterial = null;
        }
        if (_runtimeInnerCoreMaterial != null)
        {
            Destroy(_runtimeInnerCoreMaterial);
            _runtimeInnerCoreMaterial = null;
        }
        if (_runtimeHexShellMesh != null)
        {
            Destroy(_runtimeHexShellMesh);
            _runtimeHexShellMesh = null;
        }
        if (_runtimeRibbonMesh != null)
        {
            Destroy(_runtimeRibbonMesh);
            _runtimeRibbonMesh = null;
        }
        if (_runtimeCoronaMesh != null)
        {
            Destroy(_runtimeCoronaMesh);
            _runtimeCoronaMesh = null;
        }
    }

    private void EnsureDualSphereVisuals()
    {
        if (visualRoot == null) return;

        Transform rootTf = visualRoot.transform;

        // Rimuove eventuali residui di prototipi precedenti con shader o mesh mancanti
        string[] legacyNames = { "OuterShell_Funnel", "Condenser_Shell", "Condenser_Core", "HexCage", "PlasmaCore" };
        bool removedBrokenLegacy = false;
        for (int i = 0; i < legacyNames.Length; i++)
        {
            Transform legacy = rootTf.Find(legacyNames[i]);
            if (legacy == null) continue;

            MeshFilter legacyMf = legacy.GetComponent<MeshFilter>();
            MeshRenderer legacyMr = legacy.GetComponent<MeshRenderer>();
            bool isBroken = legacyMr == null
                            || (legacyMf != null && legacyMf.sharedMesh == null)
                            || legacyMr.sharedMaterial == null
                            || legacyMr.sharedMaterial.shader == null
                            || legacyMr.sharedMaterial.shader.name == "Hidden/InternalErrorShader"
                            || legacy.name == "OuterShell_Funnel";

            if (isBroken)
            {
                Destroy(legacy.gameObject);
                removedBrokenLegacy = true;
            }
        }

        if (removedBrokenLegacy && condenserRenderers != null)
        {
            condenserRenderers.RemoveAll(r => r == null);
            _renderersChecked = false;
        }

        // Assicura la sfera interna (l'attuale sfera / nucleo)
        Transform coreTf = rootTf.Find("Placeholder_Core");
        if (coreTf == null)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Placeholder_Core";
            sphere.transform.SetParent(rootTf, false);
            Collider col = sphere.GetComponent<Collider>();
            if (col != null) DestroyObjectSafe(col);
            coreTf = sphere.transform;
        }

        if (enableHexHoloShell)
        {
            coreTf.localScale = Vector3.one * innerCoreScaleRatio;
        }

        MeshRenderer coreMr = coreTf.GetComponent<MeshRenderer>();
        if (coreMr != null)
        {
            bool needsCoreMat = coreMr.sharedMaterial == null
                                || coreMr.sharedMaterial.shader == null
                                || coreMr.sharedMaterial.shader.name == "Hidden/InternalErrorShader";
            if (needsCoreMat)
            {
                #if UNITY_EDITOR
                if (innerCoreMaterialAsset == null)
                {
                    innerCoreMaterialAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(
                        "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_SuperCondenser.mat");
                }
                #endif

                if (innerCoreMaterialAsset != null)
                {
                    coreMr.sharedMaterial = innerCoreMaterialAsset;
                }
                else
                {
                    Shader coreShader = Shader.Find("Aetheris/SuperCondenserCore");
                    if (coreShader == null)
                    {
                        coreShader = Shader.Find("Aetheris/SpaceStationEmissive");
                    }
                    if (coreShader != null)
                    {
                        _runtimeInnerCoreMaterial = new Material(coreShader);
                        _runtimeInnerCoreMaterial.name = "Mat_SuperCondenser_Runtime";
                        _runtimeInnerCoreMaterial.SetColor("_BaseColor", new Color(0.08f, 0.14f, 0.22f, 1f));
                        _runtimeInnerCoreMaterial.SetColor("_EmissionColor", new Color(0.25f, 0.85f, 1.0f, 1f) * 1.4f);
                        _runtimeInnerCoreMaterial.SetFloat("_PowerProgress", 0.5f);
                        coreMr.sharedMaterial = _runtimeInnerCoreMaterial;
                    }
                }
            }
        }

        EnsureCoreLight();
        EnsureGeodesicHexShell();
    }

    private void EnsureCoreLight()
    {
        if (!autoCreateCoreLight) return;

        if (condenserLight == null)
        {
            Transform existing = transform.Find("Condenser_CoreLight");
            if (existing != null)
            {
                condenserLight = existing.GetComponent<Light>();
            }
            if (condenserLight == null)
            {
                GameObject lightGo = new GameObject("Condenser_CoreLight");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.localPosition = Vector3.zero;
                condenserLight = lightGo.AddComponent<Light>();
            }
        }

        condenserLight.type = LightType.Point;
        condenserLight.shadows = LightShadows.None;
        condenserLight.renderMode = LightRenderMode.ForcePixel;
        condenserLight.range = 3.2f;
        condenserLight.enabled = _isVisible && _isBuilt && !QualityManager.IsLowQuality;
    }

    private void EnsureGeodesicHexShell()
    {
        if (visualRoot == null) return;

        if (!enableHexHoloShell)
        {
            if (hexShellRenderer != null)
            {
                hexShellRenderer.enabled = false;
            }
            return;
        }

        Transform rootTf = visualRoot.transform;
        if (hexShellRenderer == null)
        {
            Transform existing = rootTf.Find("Condenser_HexShell");
            if (existing != null)
            {
                hexShellRenderer = existing.GetComponent<MeshRenderer>();
            }
            if (hexShellRenderer == null)
            {
                GameObject shellGo = new GameObject("Condenser_HexShell");
                shellGo.transform.SetParent(rootTf, false);
                shellGo.AddComponent<MeshFilter>();
                hexShellRenderer = shellGo.AddComponent<MeshRenderer>();
            }
        }

        MeshFilter mf = hexShellRenderer.GetComponent<MeshFilter>();
        if (mf == null) mf = hexShellRenderer.gameObject.AddComponent<MeshFilter>();

        string expectedMeshName = $"SuperCondenser_GeodesicHexSphere_F{Mathf.Clamp(geodesicFrequency, 2, 24)}";
        if (mf.sharedMesh == null || mf.sharedMesh.name != expectedMeshName)
        {
            if (_runtimeHexShellMesh != null)
            {
                DestroyObjectSafe(_runtimeHexShellMesh);
            }
            _runtimeHexShellMesh = GeodesicHexSphereBuilder.CreateHexPentSphere(geodesicFrequency, hexShellRadius);
            mf.sharedMesh = _runtimeHexShellMesh;
        }

        hexShellRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        hexShellRenderer.receiveShadows = false;
        hexShellRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        hexShellRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        #if UNITY_EDITOR
        if (hexShellMaterialAsset == null)
        {
            hexShellMaterialAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_SuperCondenserHexShell.mat");
        }
        #endif

        if (hexShellMaterialAsset != null)
        {
            hexShellRenderer.sharedMaterial = hexShellMaterialAsset;
        }
        else if (hexShellRenderer.sharedMaterial == null
                 || hexShellRenderer.sharedMaterial.shader == null
                 || hexShellRenderer.sharedMaterial.shader.name == "Hidden/InternalErrorShader")
        {
            Shader hexShader = Shader.Find("Aetheris/SuperCondenserHexShell");
            if (hexShader != null)
            {
                if (_runtimeHexShellMaterial == null)
                {
                    _runtimeHexShellMaterial = new Material(hexShader);
                    _runtimeHexShellMaterial.name = "Mat_SuperCondenserHexShell_Runtime";
                }
                hexShellRenderer.sharedMaterial = _runtimeHexShellMaterial;
            }
        }

        CacheBaseHexMaterialValues();
    }

    private void CacheBaseHexMaterialValues()
    {
        if (hexShellRenderer == null || hexShellRenderer.sharedMaterial == null) return;
        Material mat = hexShellRenderer.sharedMaterial;
        if (_baseHexEdgeWidth < 0f && mat.HasProperty(PropEdgeWidth))
        {
            _baseHexEdgeWidth = mat.GetFloat(PropEdgeWidth);
        }
        if (_baseHexScanlineFreq < 0f && mat.HasProperty(PropScanlineFreq))
        {
            _baseHexScanlineFreq = mat.GetFloat(PropScanlineFreq);
        }
    }

    /// <summary>
    /// Aggiorna il livello visivo standard del Supercondensatore (raggio condiviso + densità esagoni/pentagoni costante).
    /// </summary>
    public void ApplyStageLevel(int level, bool instant = false)
    {
        if (!useStandardStageScale) return;

        OrbitalSphereScaleProfile profile = OrbitalSphereScaleProfile.Instance;
        int clampedLevel = Mathf.Max(1, level);
        _currentStageLevel = clampedLevel;

        float targetRadius = profile.GetRadiusForLevel(clampedLevel);
        int targetFrequency = profile.GetCondenserGeodesicFrequency(clampedLevel);

        if (visualRoot == null)
        {
            visualRoot = gameObject;
        }
        if (visualRoot.transform.Find("Placeholder_Core") == null || hexShellRenderer == null)
        {
            EnsureDualSphereVisuals();
        }

        if (geodesicFrequency != targetFrequency)
        {
            geodesicFrequency = Mathf.Clamp(targetFrequency, 2, 24);
            if (visualRoot != null)
            {
                EnsureGeodesicHexShell();
            }
        }

        if (instant || !_stageScaleInitialized)
        {
            _currentWorldRadius = targetRadius;
            _startWorldRadius = targetRadius;
            _targetWorldRadius = targetRadius;
            _growthElapsed = 0f;
            _isGrowing = false;
            _stageScaleInitialized = true;
            ApplyVisualRootStageScale();
            ApplyHexShellScaleProperties();
        }
        else if (!Mathf.Approximately(_targetWorldRadius, targetRadius))
        {
            _startWorldRadius = _currentWorldRadius;
            _targetWorldRadius = targetRadius;
            _growthElapsed = 0f;
            _growthDuration = Mathf.Max(0.05f, profile.growthTransitionDuration);
            _isGrowing = !Mathf.Approximately(_startWorldRadius, _targetWorldRadius);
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

    private float ComputeVisualRootScaleForWorldRadius(float worldRadius)
    {
        float parentScale = 1f;
        if (visualRoot != null && visualRoot != gameObject && visualRoot.transform.parent != null)
        {
            Vector3 ps = visualRoot.transform.parent.lossyScale;
            parentScale = Mathf.Max(0.001f, Mathf.Max(ps.x, Mathf.Max(ps.y, ps.z)));
        }

        float localRadius = enableHexHoloShell ? Mathf.Max(0.05f, hexShellRadius) : 0.5f;
        return Mathf.Max(0.01f, worldRadius) / (localRadius * parentScale);
    }

    private void ApplyVisualRootStageScale()
    {
        if (!useStandardStageScale || visualRoot == null) return;
        float desiredScale = ComputeVisualRootScaleForWorldRadius(_currentWorldRadius);
        if (visualRoot != gameObject)
        {
            visualRoot.transform.localScale = Vector3.one * desiredScale;
        }
    }

    private void ApplyHexShellScaleProperties()
    {
        if (!useStandardStageScale || hexShellRenderer == null) return;
        CacheBaseHexMaterialValues();
        if (_hexShellMpb == null) _hexShellMpb = new MaterialPropertyBlock();

        hexShellRenderer.GetPropertyBlock(_hexShellMpb);
        ApplyHexShellEdgeCompensation(_hexShellMpb);
        hexShellRenderer.SetPropertyBlock(_hexShellMpb);
    }

    private void ApplyHexShellEdgeCompensation(MaterialPropertyBlock mpb)
    {
        if (!useStandardStageScale || mpb == null) return;
        float baseR = Mathf.Max(0.05f, OrbitalSphereScaleProfile.Instance.baseRadiusLevel1);
        float scaleFactor = Mathf.Max(0.1f, _currentWorldRadius / baseR);

        if (_baseHexEdgeWidth > 0f)
        {
            mpb.SetFloat(PropEdgeWidth, _baseHexEdgeWidth / scaleFactor);
        }
        if (_baseHexScanlineFreq > 0f)
        {
            mpb.SetFloat(PropScanlineFreq, _baseHexScanlineFreq * scaleFactor);
        }
    }

    private void EnsureRendererListPopulated()
    {
        if (condenserRenderers == null) condenserRenderers = new List<Renderer>();
        condenserRenderers.RemoveAll(r => r == null || r == hexShellRenderer);
        if (_renderersChecked || condenserRenderers.Count > 0) return;
        _renderersChecked = true;
        if (visualRoot != null)
        {
            Renderer[] found = visualRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null &&
                    !(found[i] is ParticleSystemRenderer) &&
                    found[i] != spiralRibbonsRenderer &&
                    found[i] != condenserCoronaRenderer &&
                    found[i] != hexShellRenderer)
                {
                    condenserRenderers.Add(found[i]);
                }
            }
        }
    }

    private void InitializeFlowParticleSystem()
    {
        if (energyFlowPS == null)
        {
            Transform existingChild = transform.Find("EnergyFlowVFX");
            if (existingChild != null)
            {
                energyFlowPS = existingChild.GetComponent<ParticleSystem>();
            }
            if (energyFlowPS == null)
            {
                GameObject psGo = new GameObject("EnergyFlowVFX");
                psGo.transform.SetParent(transform, false);
                energyFlowPS = psGo.AddComponent<ParticleSystem>();
            }
        }

        var main = energyFlowPS.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.maxParticles = QualityManager.IsLowQuality ? maxParticlesLow : maxParticlesHigh;

        var emission = energyFlowPS.emission;
        emission.enabled = false;

        var shape = energyFlowPS.shape;
        shape.enabled = false;

        _flowRenderer = energyFlowPS.GetComponent<ParticleSystemRenderer>();
        if (_flowRenderer != null)
        {
            _flowRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            _flowRenderer.alignment = ParticleSystemRenderSpace.View;
            _flowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _flowRenderer.receiveShadows = false;

            if (_runtimeFlowMaterial == null)
            {
                Material sourceMat = flowMaterialAsset;
                if (sourceMat == null)
                {
                    Shader spiralShader = Shader.Find("Aetheris/EnergySpiralFlow");
                    if (spiralShader != null)
                    {
                        _runtimeFlowMaterial = new Material(spiralShader);
                    }
                }
                else
                {
                    _runtimeFlowMaterial = new Material(sourceMat);
                }
            }

            if (_runtimeFlowMaterial != null)
            {
                _flowRenderer.sharedMaterial = _runtimeFlowMaterial;
            }

            // Streams compatibili con Shader "Aetheris/EnergySpiralFlow":
            // TEXCOORD0 = UV.xy + AgePercent.z + StableRandomX.w | TEXCOORD1 = Center.xyz
            _flowRenderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.AgePercent,
                ParticleSystemVertexStream.StableRandomX,
                ParticleSystemVertexStream.Center
            });
        }

        if (!energyFlowPS.isPlaying)
        {
            energyFlowPS.Play();
        }
    }

    private void InitializeSpiralRibbons()
    {
        if (spiralRibbonsRenderer == null)
        {
            Transform existing = transform.Find("EnergySpiralRibbonsVFX");
            if (existing != null)
            {
                spiralRibbonsRenderer = existing.GetComponent<MeshRenderer>();
            }
            if (spiralRibbonsRenderer == null)
            {
                GameObject go = new GameObject("EnergySpiralRibbonsVFX");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                spiralRibbonsRenderer = go.AddComponent<MeshRenderer>();
            }
        }

        MeshFilter mf = spiralRibbonsRenderer.GetComponent<MeshFilter>();
        if (mf == null) mf = spiralRibbonsRenderer.gameObject.AddComponent<MeshFilter>();
        if (mf.sharedMesh == null)
        {
            _runtimeRibbonMesh = BuildSpiralRibbonsMesh(4, 36);
            mf.sharedMesh = _runtimeRibbonMesh;
        }

        spiralRibbonsRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        spiralRibbonsRenderer.receiveShadows = false;
        spiralRibbonsRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        spiralRibbonsRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        if (ribbonMaterialAsset != null)
        {
            spiralRibbonsRenderer.sharedMaterial = ribbonMaterialAsset;
        }
        else if (spiralRibbonsRenderer.sharedMaterial == null)
        {
            Shader ribbonShader = Shader.Find("Aetheris/EnergySpiralRibbons");
            if (ribbonShader != null)
            {
                _runtimeRibbonMaterial = new Material(ribbonShader);
                spiralRibbonsRenderer.sharedMaterial = _runtimeRibbonMaterial;
            }
        }

        spiralRibbonsRenderer.enabled = false;
    }

    private void InitializeCondenserCorona()
    {
        if (condenserCoronaRenderer == null)
        {
            Transform existing = transform.Find("CondenserCoronaVFX");
            if (existing != null)
            {
                condenserCoronaRenderer = existing.GetComponent<MeshRenderer>();
            }
            if (condenserCoronaRenderer == null)
            {
                GameObject go = new GameObject("CondenserCoronaVFX");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                condenserCoronaRenderer = go.AddComponent<MeshRenderer>();
            }
        }

        MeshFilter mf = condenserCoronaRenderer.GetComponent<MeshFilter>();
        if (mf == null) mf = condenserCoronaRenderer.gameObject.AddComponent<MeshFilter>();
        if (mf.sharedMesh == null)
        {
            _runtimeCoronaMesh = BuildBillboardQuadMesh();
            mf.sharedMesh = _runtimeCoronaMesh;
        }

        condenserCoronaRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        condenserCoronaRenderer.receiveShadows = false;
        condenserCoronaRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        condenserCoronaRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        if (coronaMaterialAsset != null)
        {
            condenserCoronaRenderer.sharedMaterial = coronaMaterialAsset;
        }
        else if (condenserCoronaRenderer.sharedMaterial == null)
        {
            Shader coronaShader = Shader.Find("Aetheris/ProbeGlowParticle");
            if (coronaShader != null)
            {
                _runtimeCoronaMaterial = new Material(coronaShader);
                condenserCoronaRenderer.sharedMaterial = _runtimeCoronaMaterial;
            }
        }

        condenserCoronaRenderer.enabled = false;
    }

    private static Mesh BuildSpiralRibbonsMesh(int armCount, int segmentsPerArm)
    {
        int vertsPerArm = (segmentsPerArm + 1) * 2;
        int totalVerts = armCount * vertsPerArm;
        int totalIndices = armCount * segmentsPerArm * 6;

        Vector3[] vertices = new Vector3[totalVerts];
        Vector2[] uvs = new Vector2[totalVerts];
        Vector2[] armData = new Vector2[totalVerts];
        int[] indices = new int[totalIndices];

        int vIdx = 0;
        int iIdx = 0;

        for (int arm = 0; arm < armCount; arm++)
        {
            int armStartVert = vIdx;
            for (int s = 0; s <= segmentsPerArm; s++)
            {
                float t = (float)s / segmentsPerArm;

                vertices[vIdx] = Vector3.zero;
                uvs[vIdx] = new Vector2(t, 0f);
                armData[vIdx] = new Vector2(arm, -1f);
                vIdx++;

                vertices[vIdx] = Vector3.zero;
                uvs[vIdx] = new Vector2(t, 1f);
                armData[vIdx] = new Vector2(arm, 1f);
                vIdx++;
            }

            for (int s = 0; s < segmentsPerArm; s++)
            {
                int row0 = armStartVert + s * 2;
                int row1 = row0 + 2;

                indices[iIdx++] = row0;
                indices[iIdx++] = row1;
                indices[iIdx++] = row0 + 1;

                indices[iIdx++] = row0 + 1;
                indices[iIdx++] = row1;
                indices[iIdx++] = row1 + 1;
            }
        }

        Mesh mesh = new Mesh { name = "ProceduralEnergySpiralRibbons" };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.uv2 = armData;
        mesh.triangles = indices;
        // Bounds generosi: i vertici vengono posizionati dal vertex shader in world space tra pianeta e condensatore
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 48f);
        return mesh;
    }

    private static Mesh BuildBillboardQuadMesh()
    {
        Mesh mesh = new Mesh { name = "ProceduralCondenserCoronaQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1.5f);
        return mesh;
    }

    public GameObject GetVisualRoot()
    {
        return visualRoot != null ? visualRoot : gameObject;
    }

    public void RefreshBuiltStateFromStationManager()
    {
        if (OrbitalStationManager.Instance == null)
        {
            SetCondenserVisible(false, false);
            return;
        }

        int currentLevel = OrbitalStationManager.Instance.GetPieceLevel("mod_condenser");
        if (useStandardStageScale)
        {
            ApplyStageLevel(Mathf.Max(1, currentLevel), instant: true);
        }

        bool isBuilt = OrbitalStationManager.Instance.IsSuperCondenserBuilt();
        bool isBuilding = OrbitalStationManager.Instance.IsPieceUnderConstruction("mod_condenser");
        SetCondenserVisible(isBuilt || isBuilding, isBuilt);
    }

    public void SetCondenserVisible(bool visible, bool isBuilt)
    {
        _isVisible = visible;
        _isBuilt = isBuilt;

        GameObject root = GetVisualRoot();
        if (root != null && root != gameObject && root.activeSelf != visible)
        {
            root.SetActive(visible);
        }

        if (condenserRenderers != null)
        {
            for (int i = 0; i < condenserRenderers.Count; i++)
            {
                if (condenserRenderers[i] != null)
                {
                    condenserRenderers[i].enabled = visible;
                }
            }
        }

        if (hexShellRenderer != null)
        {
            hexShellRenderer.enabled = visible && enableHexHoloShell;
        }

        if (condenserLight != null)
        {
            condenserLight.enabled = visible && isBuilt && !QualityManager.IsLowQuality;
        }

        if ((!visible || !isBuilt) && !_isPlayingIntroReveal && energyFlowPS != null)
        {
            energyFlowPS.Clear(true);
            _emitAccumulator = 0f;
        }

        if (!visible || !isBuilt)
        {
            if (spiralRibbonsRenderer != null) spiralRibbonsRenderer.enabled = false;
            if (condenserCoronaRenderer != null) condenserCoronaRenderer.enabled = false;
            if (convergenceVfx != null) convergenceVfx.ClearAll();
        }
    }

    /// <summary>
    /// Sequenza introduttiva sul primo pianeta: dopo aver generato il 1° emitter,
    /// attende brevemente ed emette la prima particella di energia verso la posizione del Super Condensatore.
    /// All'arrivo della particella invoca il callback per sbloccare/rivelare il Condensatore di Livello 1.
    /// </summary>
    public System.Collections.IEnumerator PlayFirstTapRevealSequence(
        System.Action onCondenserRevealed,
        float preWaitSeconds = 1.1f,
        float particleTravelSeconds = -1f)
    {
        _isPlayingIntroReveal = true;
        InitializeFlowParticleSystem();
        if (energyFlowPS != null && !energyFlowPS.isPlaying)
        {
            energyFlowPS.Play();
        }

        float waited = 0f;
        float waitCap = Mathf.Max(0.2f, preWaitSeconds);
        while (waited < waitCap)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        // Assicura il riferimento a PlanetPopulationVisuals e al primo emitter visibile
        float extraWait = 0f;
        while (extraWait < 1.2f)
        {
            if (_populationVisuals == null)
            {
                _populationVisuals = FindFirstObjectByType<PlanetPopulationVisuals>();
            }
            if (_populationVisuals != null)
            {
                var positions = _populationVisuals.GetOccupiedPositions();
                if (positions != null && positions.Count > 0) break;
            }
            extraWait += Time.deltaTime;
            yield return null;
        }

        if (_isGrowing)
        {
            _growthElapsed += Time.deltaTime;
            float t = _growthDuration > 0.001f ? Mathf.Clamp01(_growthElapsed / _growthDuration) : 1f;
            _currentWorldRadius = Mathf.SmoothStep(_startWorldRadius, _targetWorldRadius, t);
            if (t >= 1f)
            {
                _currentWorldRadius = _targetWorldRadius;
                _isGrowing = false;
            }
            ApplyHexShellScaleProperties();
        }

        bool isCruising = _orbitalStructure != null && _orbitalStructure.IsCruising;
        UpdateAdaptiveTransform(isCruising, out Vector3 planetCenter, out _, out float safeRadius);

        Vector3 startWorld = planetCenter + Vector3.forward * (safeRadius * 0.96f);
        if (_populationVisuals != null)
        {
            var occupied = _populationVisuals.GetOccupiedPositions();
            if (occupied != null && occupied.Count > 0)
            {
                startWorld = _populationVisuals.transform.TransformPoint(occupied[0]);
                _populationVisuals.TriggerEmitterPulse(0, maxPowerColor);
            }
        }

        float earlyTravelDuration = Mathf.Max(
            0.5f,
            Mathf.Lerp(baseTravelDuration, endgameBaseTravelDuration, Mathf.Pow(ComputeGlobalProgress01(), 0.82f)));
        float travelDur = particleTravelSeconds > 0f
            ? Mathf.Max(0.6f, particleTravelSeconds)
            : earlyTravelDuration;
        if (_runtimeFlowMaterial != null)
        {
            _runtimeFlowMaterial.SetVector(PropPlanetCenter, planetCenter);
            _runtimeFlowMaterial.SetVector(PropTargetPos, transform.position);
            _runtimeFlowMaterial.SetFloat(PropPlanetSafeRadius, safeRadius);
            _runtimeFlowMaterial.SetFloat(PropMasterBrightness, 2.75f);
            _runtimeFlowMaterial.SetFloat(PropNoBloomBoost, QualityManager.IsLowQuality ? 1.5f : 0.65f);
            _runtimeFlowMaterial.SetFloat(PropCoreSize, Mathf.Max(0.22f, earlyCoreSize * 1.35f));
            _runtimeFlowMaterial.SetFloat(PropCoreIntensity, Mathf.Max(2.2f, earlyCoreIntensity * 1.45f));
            _runtimeFlowMaterial.SetFloat(PropHaloFalloff, Mathf.Max(1.0f, earlyHaloFalloff * 0.85f));
            _runtimeFlowMaterial.SetFloat(PropCometStretch, 1.85f);
            _runtimeFlowMaterial.SetFloat(PropSwirlTurns, earlySwirlTurns);
            _runtimeFlowMaterial.SetFloat(PropEfficiencyFactor, 1f);
            _runtimeFlowMaterial.SetFloat(PropBottleneckRejectRatio, 0f);
        }

        if (energyFlowPS != null)
        {
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
            {
                position = startWorld,
                velocity = Vector3.zero,
                startLifetime = travelDur,
                startSize = Mathf.Max(0.06f, baseParticleSize * 2.25f),
                startColor = maxPowerColor,
                randomSeed = (uint)Random.Range(1, int.MaxValue)
            };
            energyFlowPS.Emit(ep, 1);
        }

        _introStreamActive = true;

        if (StationConstructionVisualController.Instance != null)
        {
            StationConstructionVisualController.Instance.PlayTutorialRevealAnimation("mod_condenser", travelDur);
        }

        yield return new WaitForSeconds(travelDur);

        _introStreamActive = false;
        _isPlayingIntroReveal = false;
        onCondenserRevealed?.Invoke();
    }

    private void LateUpdate()
    {
        if (!_isVisible && !_isPlayingIntroReveal) return;

        if (_orbitalStructure == null)
        {
            _orbitalStructure = GetComponentInParent<OrbitalStructure>();
        }
        if (_populationVisuals == null)
        {
            _populationLookupCooldown -= Time.deltaTime;
            if (_populationLookupCooldown <= 0f)
            {
                _populationLookupCooldown = 0.5f;
                _populationVisuals = FindFirstObjectByType<PlanetPopulationVisuals>(FindObjectsInactive.Include);
            }
        }

        if (_isGrowing)
        {
            _growthElapsed += Time.deltaTime;
            float t = _growthDuration > 0.001f ? Mathf.Clamp01(_growthElapsed / _growthDuration) : 1f;
            _currentWorldRadius = Mathf.SmoothStep(_startWorldRadius, _targetWorldRadius, t);
            if (t >= 1f)
            {
                _currentWorldRadius = _targetWorldRadius;
                _isGrowing = false;
            }
            ApplyHexShellScaleProperties();
        }

        bool isCruising = _orbitalStructure != null && _orbitalStructure.IsCruising;
        UpdateAdaptiveTransform(isCruising, out Vector3 planetCenter, out Vector3 anchorCenter, out float safeRadius);

        ComputeLiveEnergyVisualState(
            out Color flowColor,
            out float tMult,
            out float incomeFactor,
            out float glowIntensity,
            out float thermalEfficiency,
            out float effNorm);

        bool isUnderConstruction = OrbitalStationManager.Instance != null &&
                                   OrbitalStationManager.Instance.IsPieceUnderConstruction("mod_condenser");
        bool isPoweringUp = StationConstructionVisualController.Instance != null &&
                            StationConstructionVisualController.Instance.IsPiecePoweringUp("mod_condenser");

        float activity = Mathf.Max(tMult, incomeFactor * 0.55f);
        float waveSpeed = Mathf.Lerp(2.2f, 6.8f, activity) * Mathf.Lerp(0.38f, 1.0f, effNorm);
        _flowWavePhase = (_flowWavePhase + waveSpeed * Time.deltaTime) % 62.831853f;
        _absorptionPulse = Mathf.MoveTowards(_absorptionPulse, 0f, Time.deltaTime * Mathf.Lerp(1.6f, 3.2f, tMult));

        Vector3 planetDir = (anchorCenter - transform.position).sqrMagnitude > 0.0001f
            ? (anchorCenter - transform.position).normalized
            : Vector3.down;

        if (_isBuilt && !isUnderConstruction && !isPoweringUp)
        {
            ApplyCondenserPlaceholderGlow(flowColor, tMult, incomeFactor, glowIntensity, effNorm, planetDir, safeRadius);
            UpdateHexShellVisuals(flowColor, tMult, incomeFactor, effNorm, planetDir, isCruising);
        }

        bool pauseCondenserEffects = isCruising || !_isBuilt || isUnderConstruction;
        bool pauseFlowEmission = isCruising || ((!_isBuilt || isUnderConstruction) && !_introStreamActive);
        UpdateFlowVfx(planetCenter, safeRadius, flowColor, tMult, incomeFactor, thermalEfficiency, effNorm, pauseFlowEmission, out float rejectRatio);
        UpdateConvergenceVfx(planetCenter, safeRadius, flowColor, tMult, effNorm, rejectRatio, pauseCondenserEffects);
        UpdateSpiralRibbonsVfx(planetCenter, safeRadius, flowColor, tMult, effNorm, rejectRatio, pauseCondenserEffects);
        UpdateCondenserCoronaVfx(safeRadius, flowColor, tMult, effNorm, !_isBuilt || isUnderConstruction || isPoweringUp, isCruising);
    }

    /// <summary>
    /// Sincronizza immediatamente posizione, orientamento e scala del condensatore rispetto al pianeta o alla stazione in crociera.
    /// </summary>
    public void SyncAdaptiveTransformImmediate()
    {
        if (_orbitalStructure == null)
        {
            _orbitalStructure = GetComponentInParent<OrbitalStructure>();
        }
        if (_populationVisuals == null)
        {
            _populationVisuals = FindFirstObjectByType<PlanetPopulationVisuals>(FindObjectsInactive.Include);
        }

        bool isCruising = _orbitalStructure != null && _orbitalStructure.IsCruising;
        UpdateAdaptiveTransform(isCruising, out _, out _, out _);
    }

    private void UpdateAdaptiveTransform(bool isCruising, out Vector3 planetCenter, out Vector3 anchorCenter, out float safeRadius)
    {
        planetCenter = Vector3.zero;
        if (_orbitalStructure != null && _orbitalStructure.planetTarget != null)
        {
            planetCenter = _orbitalStructure.planetTarget.position;
        }
        else if (_populationVisuals != null)
        {
            planetCenter = _populationVisuals.transform.position;
        }

        float surfaceRadius = _populationVisuals != null ? Mathf.Max(0.4f, _populationVisuals.surfaceRadius) : 1.6f;
        safeRadius = surfaceRadius * 1.045f;

        if (!_capturedBaseScale && visualRoot != null)
        {
            _baseVisualScale = visualRoot.transform.localScale;
            _capturedBaseScale = true;
        }

        // Durante la crociera interplanetaria resta ancorato al centro della stazione in movimento
        // mantenendo esattamente la stessa posizione relativa tra sfera dell'iridio e astrolabio.
        anchorCenter = isCruising && _orbitalStructure != null
            ? _orbitalStructure.transform.position
            : planetCenter;

        // Sempre centrato sopra il Polo Nord del pianeta/stazione e allineato all'asse verticale world (ignora il tilt del parent orbitale)
        float radiusScale = Mathf.Max(0.85f, surfaceRadius / 1.6f);
        float polarDistance = surfaceRadius + (northPoleClearance * radiusScale);
        transform.position = anchorCenter + Vector3.up * polarDistance;
        transform.rotation = Quaternion.identity;

        if (visualRoot != null && visualRoot != gameObject)
        {
            visualRoot.transform.localScale = useStandardStageScale
                ? Vector3.one * ComputeVisualRootScaleForWorldRadius(_currentWorldRadius)
                : _baseVisualScale * Mathf.Clamp(radiusScale, 0.85f, 1.35f);
        }

        float multSpinBoost = GameManager.Instance != null && GameManager.Instance.EffectiveMaxMultiplier > 1f
            ? Mathf.Clamp01((GameManager.Instance.CurrentEnergyMultiplier - 1f) / (GameManager.Instance.EffectiveMaxMultiplier - 1f))
            : 0f;
        _coreYawAngle = (_coreYawAngle + idleSpinSpeed * (1f + multSpinBoost * 2.5f) * Time.deltaTime) % 360f;
        Transform spinTarget = (visualRoot != null && visualRoot != gameObject) ? visualRoot.transform : transform;
        spinTarget.rotation = Quaternion.Euler(0f, _coreYawAngle, 0f);
    }

    private void ComputeLiveEnergyVisualState(
        out Color flowColor,
        out float tMult,
        out float incomeFactor,
        out float glowIntensity,
        out float thermalEfficiency,
        out float effNorm)
    {
        tMult = 0f;
        incomeFactor = 0f;
        thermalEfficiency = 1f;
        effNorm = 1f;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.EffectiveMaxMultiplier > 1.0f)
            {
                tMult = Mathf.Clamp01((GameManager.Instance.CurrentEnergyMultiplier - 1.0f) / (GameManager.Instance.EffectiveMaxMultiplier - 1.0f));
            }
            thermalEfficiency = Mathf.Clamp01(GameManager.Instance.ThermalEfficiency);
            float minEff = Mathf.Clamp(GameManager.Instance.minThermalEfficiency, 0.01f, 0.99f);
            effNorm = Mathf.Clamp01(Mathf.InverseLerp(minEff, 1.0f, thermalEfficiency));

            _currentGlobalProgress01 = ComputeGlobalProgress01();
            int emitters = Mathf.Max(0, GameManager.Instance.EmitterCount);
            ComputeResearchScaling(out _, out float researchVisual01);
            float emitterFactor = Mathf.Clamp01(Mathf.Log10(1f + emitters) / 3.3f);
            float localFactor = Mathf.Clamp01(emitterFactor * 0.7f + researchVisual01 * 0.3f);
            incomeFactor = Mathf.Clamp01(Mathf.Lerp(localFactor, 1f, _currentGlobalProgress01) * Mathf.Clamp01(0.25f + _currentGlobalProgress01 * 0.75f + localFactor * 0.25f));
        }
        else
        {
            _currentGlobalProgress01 = 0f;
        }

        float lossFactor = 1f - effNorm;
        Color thermalBase = Color.Lerp(nominalColor, overheatColor, lossFactor);
        if (lossFactor > 0.65f)
        {
            float tMeltdown = (lossFactor - 0.65f) / 0.35f;
            thermalBase = Color.Lerp(overheatColor, meltdownColor, tMeltdown);
        }

        // Attenuazione progressiva fino al "rosso spento" quando l'efficienza termica crolla, restando comunque leggibile
        float thermalAttenuation = Mathf.Lerp(1.0f, 0.42f, lossFactor);
        if (lossFactor >= 0.95f && Random.value < 0.25f)
        {
            thermalAttenuation *= 0.55f;
        }

        Color attenuatedThermal = thermalBase * thermalAttenuation;
        // Durante la tenuta dell'Energy Button il colore termico prevale su maxPowerColor in base alla perdita di efficienza
        Color boostTargetColor = Color.Lerp(maxPowerColor, attenuatedThermal, lossFactor);
        flowColor = Color.Lerp(attenuatedThermal, boostTargetColor, tMult);

        float pulsePrimary = Mathf.Sin(Time.time * (2.3f + tMult * 7.2f));
        float pulseSecondary = Mathf.Sin(Time.time * (5.1f + tMult * 11.5f) + 1.37f);
        float pulse = 0.90f + 0.065f * pulsePrimary + 0.035f * pulseSecondary;
        float levelBoost = OrbitalStationManager.Instance != null
            ? 1f + 0.12f * Mathf.Max(0, OrbitalStationManager.Instance.GetPieceLevel("mod_condenser") - 1)
            : 1f;

        float effGlowScale = Mathf.Lerp(0.32f, 1.0f, effNorm);
        glowIntensity = Mathf.Lerp(minCondenserEmissionIntensity, maxCondenserEmissionIntensity, Mathf.Max(tMult, incomeFactor * 0.45f)) * pulse * levelBoost * effGlowScale;
    }

    private void ApplyCondenserPlaceholderGlow(
        Color flowColor,
        float tMult,
        float incomeFactor,
        float glowIntensity,
        float effNorm,
        Vector3 planetDir,
        float safeRadius)
    {
        EnsureRendererListPopulated();
        if (condenserRenderers == null || condenserRenderers.Count == 0) return;

        float energyLevel = Mathf.Clamp01(Mathf.Max(tMult, incomeFactor * 0.65f));
        float powerProgress = Mathf.Lerp(0.48f, 1.0f, energyLevel);
        Color hdrEmission = flowColor * glowIntensity;
        Color hotCoreColor = Color.Lerp(flowColor * 1.45f, new Color(2.15f, 2.45f, 2.85f, 1f), effNorm * 0.58f + tMult * 0.22f) * Mathf.Lerp(0.65f, 1.25f, effNorm);
        Color baseTint = Color.Lerp(new Color(0.07f, 0.11f, 0.18f, 1f), flowColor * 0.34f, 0.25f + 0.45f * tMult);
        Color planetBounceTint = Color.Lerp(new Color(0.24f, 0.44f, 0.64f, 1f), flowColor * 0.72f, 0.45f);
        float pulseClamped = Mathf.Clamp(_absorptionPulse, 0f, 1.5f);

        for (int i = 0; i < condenserRenderers.Count; i++)
        {
            Renderer r = condenserRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(_condenserMpb);
            _condenserMpb.SetColor(PropEmissionColor, hdrEmission);
            _condenserMpb.SetColor(PropCoreHotColor, hotCoreColor);
            _condenserMpb.SetColor(PropBaseColor, baseTint);
            _condenserMpb.SetColor(PropPlanetBounceColor, planetBounceTint);
            _condenserMpb.SetVector(PropPlanetDirection, planetDir);
            _condenserMpb.SetFloat(PropEnergyLevel, energyLevel);
            _condenserMpb.SetFloat(PropEfficiencyFactor, effNorm);
            _condenserMpb.SetFloat(PropFlowWavePhase, _flowWavePhase);
            _condenserMpb.SetFloat(PropAbsorptionPulse, pulseClamped);
            _condenserMpb.SetFloat(PropPowerProgress, powerProgress);
            _condenserMpb.SetFloat(PropHologramBlend, 0f);
            _condenserMpb.SetFloat(PropFadeAlpha, 1f);
            r.SetPropertyBlock(_condenserMpb);
        }

        if (condenserLight != null)
        {
            bool allowLight = !QualityManager.IsLowQuality;
            condenserLight.enabled = allowLight;
            if (allowLight)
            {
                condenserLight.color = Color.Lerp(flowColor, Color.white, 0.15f * effNorm);
                float lightRange = Mathf.Max(2.4f, safeRadius * 2.1f);
                condenserLight.range = lightRange;
                float pulseBoost = 1f + pulseClamped * 0.22f;
                condenserLight.intensity = Mathf.Lerp(0.85f, maxLightIntensity, Mathf.Max(tMult, incomeFactor * 0.45f))
                                         * Mathf.Lerp(0.32f, 1.0f, effNorm)
                                         * pulseBoost;
            }
        }
    }

    private void UpdateHexShellVisuals(
        Color flowColor,
        float tMult,
        float incomeFactor,
        float effNorm,
        Vector3 planetDir,
        bool isCruising)
    {
        if (!enableHexHoloShell || hexShellRenderer == null) return;

        if (!hexShellRenderer.enabled)
        {
            hexShellRenderer.enabled = true;
        }

        if (!isCruising)
        {
            if (Mathf.Abs(hexShellRelativeSpinSpeed) > 0.01f)
            {
                _hexShellRelativeYaw = (_hexShellRelativeYaw + hexShellRelativeSpinSpeed * (1f + tMult * 1.5f) * Time.deltaTime) % 360f;
            }
            hexShellRenderer.transform.localRotation = Quaternion.Euler(0f, _hexShellRelativeYaw, 0f);
        }

        float pulse = 0.93f + 0.045f * Mathf.Sin(Time.time * (2.2f + tMult * 5.0f)) + 0.025f * Mathf.Sin(Time.time * (4.9f + tMult * 8.0f) + 0.8f);
        float activity = Mathf.Max(tMult, incomeFactor * 0.45f);
        float holoIntensity = Mathf.Lerp(hexShellIdleIntensity, hexShellBoostIntensity, activity) * pulse;
        float pulseSpeed = Mathf.Lerp(1.8f, 4.6f, tMult);
        float coreBounceStrength = Mathf.Lerp(hexShellCoreBounceBase, hexShellCoreBounceBoost, activity) * Mathf.Lerp(0.45f, 1.0f, effNorm);

        if (_hexShellMpb == null) _hexShellMpb = new MaterialPropertyBlock();
        hexShellRenderer.GetPropertyBlock(_hexShellMpb);
        _hexShellMpb.SetFloat(PropHoloIntensity, holoIntensity);
        _hexShellMpb.SetFloat(PropPulseSpeed, pulseSpeed);
        _hexShellMpb.SetColor(PropCoreBounceColor, flowColor);
        _hexShellMpb.SetFloat(PropCoreBounceStrength, coreBounceStrength);
        _hexShellMpb.SetVector(PropPlanetDirection, planetDir);
        _hexShellMpb.SetFloat(PropFlowWavePhase, _flowWavePhase);
        _hexShellMpb.SetFloat(PropAbsorptionPulse, Mathf.Clamp(_absorptionPulse, 0f, 1.5f));
        _hexShellMpb.SetFloat(PropPowerProgress, 1f);
        _hexShellMpb.SetFloat(PropHologramBlend, 0f);
        _hexShellMpb.SetFloat(PropFadeAlpha, 1f);
        ApplyHexShellEdgeCompensation(_hexShellMpb);
        hexShellRenderer.SetPropertyBlock(_hexShellMpb);
    }

    private void UpdateFlowVfx(Vector3 planetCenter, float safeRadius, Color flowColor, float tMult, float incomeFactor, float thermalEfficiency, float effNorm, bool pauseEmission, out float rejectRatio)
    {
        rejectRatio = ComputeBottleneckRejectRatio();
        if (energyFlowPS == null) return;

        bool isLow = QualityManager.IsLowQuality;
        var main = energyFlowPS.main;
        int desiredCap = isLow ? maxParticlesLow : maxParticlesHigh;
        if (main.maxParticles != desiredCap)
        {
            main.maxParticles = desiredCap;
        }

        ComputeResearchScaling(out float researchRateMult, out float researchVisual01);
        float progress01 = _currentGlobalProgress01;

        Vector3 targetWorldPos = transform.position;
        if (_runtimeFlowMaterial != null)
        {
            float splitMin = Mathf.Min(rejectSplitMinT, rejectSplitMaxT);
            float splitMax = Mathf.Max(rejectSplitMinT, rejectSplitMaxT);
            float effBrightnessScale = Mathf.Lerp(0.75f, 1.0f, effNorm);
            float researchBrightMult = 1f + researchVisual01 * researchBrightnessBonusMax;

            float globalBrightMult = Mathf.Lerp(1.0f, endgameBrightnessMultiplier, Mathf.Pow(progress01, 0.80f));
            float thermalSafeGlobalBright = Mathf.Lerp(1.0f, globalBrightMult, Mathf.Lerp(0.18f, 1.0f, effNorm));
            float masterBrightness = Mathf.Min(5.8f, Mathf.Lerp(1.20f, 2.55f, tMult) * effBrightnessScale * researchBrightMult * thermalSafeGlobalBright);

            float coreSize = Mathf.Lerp(earlyCoreSize, endgameCoreSize, progress01);
            float coreIntensity = Mathf.Lerp(earlyCoreIntensity, endgameCoreIntensity, progress01) * Mathf.Lerp(0.45f, 1.0f, effNorm) + 0.80f * tMult * effNorm;
            float haloFalloff = Mathf.Lerp(earlyHaloFalloff, endgameHaloFalloff, Mathf.Pow(progress01, 0.85f));

            float rawCometStretch = Mathf.Lerp(earlyCometStretch, endgameCometStretch, Mathf.Pow(progress01, 0.85f)) + 1.60f * tMult * effNorm;
            float cometStretch = Mathf.Lerp(1.0f, rawCometStretch, Mathf.Lerp(0.12f, 1.0f, effNorm));
            float swirlTurns = Mathf.Lerp(earlySwirlTurns, endgameSwirlTurns, progress01) + 0.14f * tMult * effNorm;

            _lastFlowMasterBrightness = masterBrightness;
            _lastFlowCoreSize = coreSize;
            _lastFlowCoreIntensity = coreIntensity;
            _lastFlowHaloFalloff = haloFalloff;
            _lastFlowCometStretch = cometStretch;
            _lastFlowSwirlTurns = swirlTurns;

            _runtimeFlowMaterial.SetVector(PropPlanetCenter, planetCenter);
            _runtimeFlowMaterial.SetVector(PropTargetPos, targetWorldPos);
            _runtimeFlowMaterial.SetFloat(PropPlanetSafeRadius, safeRadius);
            _runtimeFlowMaterial.SetFloat(PropMasterBrightness, masterBrightness);
            _runtimeFlowMaterial.SetFloat(PropNoBloomBoost, isLow ? Mathf.Lerp(0.95f, 2.2f, tMult) : Mathf.Lerp(0.25f, 0.85f, tMult));
            _runtimeFlowMaterial.SetFloat(PropCoreSize, coreSize);
            _runtimeFlowMaterial.SetFloat(PropCoreIntensity, coreIntensity);
            _runtimeFlowMaterial.SetFloat(PropHaloFalloff, haloFalloff);
            _runtimeFlowMaterial.SetFloat(PropCometStretch, cometStretch);
            _runtimeFlowMaterial.SetFloat(PropSwirlTurns, swirlTurns);
            _runtimeFlowMaterial.SetFloat(PropEfficiencyFactor, effNorm);

            _runtimeFlowMaterial.SetFloat(PropBottleneckRejectRatio, rejectRatio);
            _runtimeFlowMaterial.SetFloat(PropRejectSplitMin, splitMin);
            _runtimeFlowMaterial.SetFloat(PropRejectSplitMax, splitMax);
            _runtimeFlowMaterial.SetFloat(PropRejectTangentSpeed, rejectTangentDriftDistance);
            _runtimeFlowMaterial.SetFloat(PropRejectOutwardSpeed, rejectOutwardPushDistance);
            _runtimeFlowMaterial.SetFloat(PropRejectDriftDrag, rejectDriftDeceleration);
            _runtimeFlowMaterial.SetFloat(PropRejectFadeSpeed, rejectFadeSpeed);
        }

        if (pauseEmission || _populationVisuals == null || GameManager.Instance == null || GameManager.Instance.EffectiveIncomePerSec <= 0)
        {
            return;
        }

        IReadOnlyList<Vector3> occupiedPositions = _populationVisuals.GetOccupiedPositions();
        int emitterCount = occupiedPositions != null ? occupiedPositions.Count : 0;
        if (emitterCount <= 0) return;

        float plateau01 = Mathf.Clamp01(progress01 / Mathf.Max(0.05f, particleCountPlateauProgress));

        float speedCurve01 = Mathf.Pow(progress01, 0.82f);
        float dynamicBaseTravel = Mathf.Max(0.5f, Mathf.Lerp(baseTravelDuration, endgameBaseTravelDuration, speedCurve01));
        float dynamicBoostTravel = Mathf.Max(0.5f, Mathf.Lerp(boostTravelDuration, endgameBoostTravelDuration, speedCurve01));
        float travelLife = Mathf.Lerp(dynamicBaseTravel, dynamicBoostTravel, tMult);
        _lastFlowTravelLife = travelLife;

        float idleFillFactor = Mathf.Lerp(0.12f, 0.88f, Mathf.Pow(plateau01, 0.90f));
        float idlePoolCeiling = (desiredCap * idleFillFactor) / dynamicBaseTravel;

        float boostFillFactor = Mathf.Lerp(0.50f, 0.90f, plateau01);
        float boostPoolCeiling = (desiredCap * boostFillFactor) / dynamicBoostTravel;

        float baseRatePerEmitter = 1f / Mathf.Max(0.2f, baseSecondsPerEmitter);
        float lowQualityEmitterScale = isLow ? 0.55f : 1.0f;

        // Crescita combinata: emitter + ricerche locali + indice globale log10,
        // senza saturare il pool su Pianeta 1 e con accelerazione progressiva fino a Pianeta 6 (Legge di Little).
        float uncappedIdleRate = emitterCount * baseRatePerEmitter * researchRateMult * lowQualityEmitterScale;
        float globalIdleFloor = idlePoolCeiling * (0.45f * Mathf.Pow(plateau01, 1.35f));
        float naturalIdleRate = Mathf.Min(Mathf.Max(uncappedIdleRate, globalIdleFloor), idlePoolCeiling);

        float poolSafeLimitAtTravel = (desiredCap * Mathf.Lerp(idleFillFactor, boostFillFactor, tMult)) / Mathf.Max(0.5f, travelLife);
        float effRateScale = Mathf.Lerp(0.22f, 1.0f, effNorm);
        float targetRate = Mathf.Min(Mathf.Lerp(naturalIdleRate, boostPoolCeiling, tMult), poolSafeLimitAtTravel) * effRateScale;

        _emitAccumulator += targetRate * Time.deltaTime;
        int toEmit = Mathf.FloorToInt(_emitAccumulator);
        if (toEmit > 0)
        {
            _emitAccumulator -= toEmit;
            int maxPerFrameBurst = Mathf.Clamp(Mathf.CeilToInt(targetRate * 0.20f), 12, 40);
            int clampedEmit = Mathf.Min(toEmit, maxPerFrameBurst);

            float boostSizeGrowthScale = Mathf.Lerp(0.22f, 1.0f, effNorm);
            float researchSizeMult = 1f + researchVisual01 * researchSizeBonusMax;
            float nominalBaseSize = Mathf.Lerp(baseParticleSize, Mathf.Max(baseParticleSize, endgameBaseParticleSize), Mathf.Pow(progress01, 0.85f)) * researchSizeMult;
            float meltdownSmallSize = baseParticleSize * 1.22f;
            float baseScaledSize = Mathf.Lerp(meltdownSmallSize, nominalBaseSize, Mathf.Lerp(0.15f, 1.0f, effNorm));
            float dynamicBoostSize = Mathf.Lerp(boostParticleSize, Mathf.Max(boostParticleSize, endgameBoostParticleSize), progress01);
            float pSize = baseScaledSize + Mathf.Max(0f, dynamicBoostSize - baseScaledSize) * boostSizeGrowthScale * tMult;
            if (isLow) pSize *= 1.15f;
            _lastFlowParticleSize = pSize;

            float boostColorIntensity = Mathf.Lerp(1.0f, 1.85f, effNorm);
            Color particleColor = flowColor * Mathf.Lerp(1.0f, boostColorIntensity, tMult);
            particleColor.a = Mathf.Lerp(0.78f, 1.0f, tMult) * Mathf.Lerp(0.75f, 1.0f, effNorm);

            Color emitterPulseColor = flowColor;
            emitterPulseColor.a = Mathf.Lerp(0.45f, 1.0f, effNorm);

            Transform planetTransform = _populationVisuals.transform;
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
            {
                velocity = Vector3.zero,
                startColor = particleColor
            };

            for (int i = 0; i < clampedEmit; i++)
            {
                int idx;
                if (emitterCount <= 32)
                {
                    _roundRobinIndex = (_roundRobinIndex + 1) % emitterCount;
                    idx = _roundRobinIndex;
                }
                else
                {
                    idx = Random.Range(0, emitterCount);
                }

                Vector3 startWorld = planetTransform.TransformPoint(occupiedPositions[idx]);
                ep.position = startWorld;
                ep.startLifetime = travelLife * Random.Range(0.90f, 1.10f);
                ep.startSize = pSize * Random.Range(0.85f, 1.20f);
                ep.randomSeed = (uint)Random.Range(1, int.MaxValue);
                energyFlowPS.Emit(ep, 1);
                _populationVisuals.TriggerEmitterPulse(idx, emitterPulseColor);
            }

            float emitBoost = Mathf.Clamp01(clampedEmit / 6f) * Mathf.Lerp(0.28f, 0.82f, Mathf.Max(tMult, progress01 * 0.65f)) * Mathf.Lerp(0.45f, 1.0f, effNorm);
            _absorptionPulse = Mathf.Min(1.25f, Mathf.Max(_absorptionPulse, _absorptionPulse * 0.65f + emitBoost));
        }

        // Particella ancora invisibile (size 0) sul bersaglio: mantiene i bounds del ParticleSystem estesi
        // anche in StationView sui giganti gassosi evitando frustum culling prematuro.
        _boundsAnchorTimer += Time.deltaTime;
        if (_boundsAnchorTimer >= 0.35f)
        {
            _boundsAnchorTimer = 0f;
            ParticleSystem.EmitParams anchor = new ParticleSystem.EmitParams
            {
                position = targetWorldPos,
                velocity = Vector3.zero,
                startSize = 0f,
                startLifetime = 0.45f,
                startColor = new Color(0f, 0f, 0f, 0f)
            };
            energyFlowPS.Emit(anchor, 1);
        }
    }

    private void InitializeConvergenceVfx()
    {
        if (convergenceVfx == null)
        {
            convergenceVfx = GetComponent<EnergyConvergenceVFXController>();
            if (convergenceVfx == null)
            {
                convergenceVfx = gameObject.AddComponent<EnergyConvergenceVFXController>();
            }
        }
        convergenceVfx.Initialize(flowMaterialAsset);
    }

    private void UpdateConvergenceVfx(
        Vector3 planetCenter,
        float safeRadius,
        Color flowColor,
        float tMult,
        float effNorm,
        float rejectRatio,
        bool pauseFlow)
    {
        if (convergenceVfx == null) return;

        bool noIncome = GameManager.Instance == null || GameManager.Instance.EffectiveIncomePerSec <= 0;
        var updateParams = new EnergyConvergenceVFXController.ConvergenceUpdateParams
        {
            population = _populationVisuals,
            planetCenter = planetCenter,
            targetWorldPos = transform.position,
            safeRadius = safeRadius,
            flowColor = flowColor,
            globalProgress01 = _currentGlobalProgress01,
            tMult = tMult,
            effNorm = effNorm,
            rejectRatio = rejectRatio,
            swirlTurns = _lastFlowSwirlTurns,
            baseTravelLife = _lastFlowTravelLife,
            baseParticleSize = _lastFlowParticleSize,
            masterBrightness = _lastFlowMasterBrightness,
            coreSize = _lastFlowCoreSize,
            coreIntensity = _lastFlowCoreIntensity,
            haloFalloff = _lastFlowHaloFalloff,
            cometStretch = _lastFlowCometStretch,
            paused = pauseFlow || noIncome,
            onCondenserImpact = HandleConvergenceImpact
        };
        convergenceVfx.Tick(in updateParams);
    }

    private void HandleConvergenceImpact(float impactStrength)
    {
        float pulseAdd = Mathf.Lerp(0.45f, 0.92f, Mathf.Clamp01(impactStrength));
        _absorptionPulse = Mathf.Min(1.45f, Mathf.Max(_absorptionPulse, _absorptionPulse * 0.5f + pulseAdd));
    }

    private void UpdateSpiralRibbonsVfx(Vector3 planetCenter, float safeRadius, Color flowColor, float tMult, float effNorm, float rejectRatio, bool pauseFlow)
    {
        if (spiralRibbonsRenderer == null) return;

        float progress01 = _currentGlobalProgress01;
        if (!enableSpiralRibbons || pauseFlow || progress01 <= ribbonsActivationProgress || spiralRibbonsRenderer.sharedMaterial == null)
        {
            if (spiralRibbonsRenderer.enabled) spiralRibbonsRenderer.enabled = false;
            return;
        }

        if (GameManager.Instance == null || GameManager.Instance.EffectiveIncomePerSec <= 0)
        {
            if (spiralRibbonsRenderer.enabled) spiralRibbonsRenderer.enabled = false;
            return;
        }

        bool isLow = QualityManager.IsLowQuality;
        float ribbonT = Mathf.InverseLerp(ribbonsActivationProgress, 1.0f, progress01);
        float smoothRibbonT = Mathf.SmoothStep(0f, 1f, ribbonT);

        float rejectDampen = 1f - Mathf.Clamp01(rejectRatio) * 0.45f;
        float thermalScale = Mathf.Lerp(0.24f, 1.0f, effNorm);
        float qualityScale = isLow ? 0.68f : 1.0f;

        float baseOpacity = Mathf.Lerp(0.06f, 0.78f, smoothRibbonT) * thermalScale * rejectDampen * qualityScale;
        float finalOpacity = Mathf.Clamp01(baseOpacity + tMult * 0.22f * smoothRibbonT * effNorm);
        if (finalOpacity <= 0.005f)
        {
            if (spiralRibbonsRenderer.enabled) spiralRibbonsRenderer.enabled = false;
            return;
        }

        spiralRibbonsRenderer.enabled = true;

        float waveSpeed = Mathf.Lerp(ribbonPulseSpeedBase, ribbonPulseSpeedBoost, Mathf.Max(tMult, smoothRibbonT * 0.45f)) * Mathf.Lerp(0.35f, 1.0f, effNorm);
        _ribbonFlowPhase = (_ribbonFlowPhase + waveSpeed * Time.deltaTime) % 62.831853f;

        float spinSpeed = (0.16f + smoothRibbonT * 0.24f + tMult * 0.50f) * Mathf.Lerp(0.30f, 1.0f, effNorm);
        _ribbonSpinPhase = (_ribbonSpinPhase + spinSpeed * Time.deltaTime) % 62.831853f;

        float radiusFactor = Mathf.Clamp(safeRadius / 1.65f, 0.80f, 2.20f);
        float width = Mathf.Lerp(ribbonBaseHalfWidth, ribbonEndgameHalfWidth, smoothRibbonT) * (1f + 0.35f * tMult) * Mathf.Clamp(radiusFactor, 0.85f, 1.35f);
        float intensity = Mathf.Lerp(1.05f, 2.35f, smoothRibbonT) * (1f + 0.55f * tMult) * Mathf.Lerp(0.45f, 1.0f, effNorm);

        spiralRibbonsRenderer.GetPropertyBlock(_ribbonsMpb);
        _ribbonsMpb.SetColor(PropFlowColor, flowColor);
        _ribbonsMpb.SetColor(PropCoreColor, Color.Lerp(flowColor * 1.4f, new Color(2.2f, 2.4f, 2.8f, 1f), effNorm * 0.7f));
        _ribbonsMpb.SetFloat(PropOpacity, finalOpacity);
        _ribbonsMpb.SetFloat(PropIntensity, intensity);
        _ribbonsMpb.SetFloat(PropEfficiencyFactor, effNorm);
        _ribbonsMpb.SetFloat(PropActiveArms, isLow ? 1.0f : 4.0f);
        _ribbonsMpb.SetFloat(PropRibbonWidth, width);
        _ribbonsMpb.SetFloat(PropSwirlTurns, ribbonSwirlTurns);
        _ribbonsMpb.SetFloat(PropOrbitLift, 0.24f * radiusFactor);
        _ribbonsMpb.SetVector(PropPlanetCenter, planetCenter);
        _ribbonsMpb.SetVector(PropTargetPos, transform.position);
        _ribbonsMpb.SetFloat(PropPlanetSafeRadius, safeRadius);
        _ribbonsMpb.SetFloat(PropFlowPhase, _ribbonFlowPhase);
        _ribbonsMpb.SetFloat(PropSpinPhase, _ribbonSpinPhase);
        spiralRibbonsRenderer.SetPropertyBlock(_ribbonsMpb);
    }

    private void UpdateCondenserCoronaVfx(float safeRadius, Color flowColor, float tMult, float effNorm, bool hideCorona, bool isCruising)
    {
        if (condenserCoronaRenderer == null) return;

        if (hideCorona || condenserCoronaRenderer.sharedMaterial == null)
        {
            if (condenserCoronaRenderer.enabled) condenserCoronaRenderer.enabled = false;
            return;
        }

        if (_cachedMainCamera == null || !_cachedMainCamera.isActiveAndEnabled)
        {
            _cachedMainCamera = Camera.main;
        }

        condenserCoronaRenderer.enabled = true;

        Transform coronaTf = condenserCoronaRenderer.transform;
        coronaTf.localPosition = Vector3.zero;
        if (_cachedMainCamera != null)
        {
            coronaTf.rotation = _cachedMainCamera.transform.rotation;
        }

        float effectiveBoost = isCruising ? 0f : tMult;
        float progress01 = _currentGlobalProgress01;
        float pulse = 0.90f + 0.065f * Mathf.Sin(Time.time * (2.0f + effectiveBoost * 6.8f))
                    + 0.035f * Mathf.Sin(Time.time * (4.7f + effectiveBoost * 10.5f) + 1.1f);
        float radiusScale = Mathf.Clamp(safeRadius / 1.65f, 0.85f, 1.35f);

        // La scala della corona (quad additivo attorno al condensatore) cresce con l'energia globale,
        // garantendo comunque che avvolga almeno il guscio fisico anche a livello 1.
        float minWrapScale = Mathf.Max(0.55f, _currentWorldRadius * 3.1f);
        float rawScale = Mathf.Lerp(coronaEarlyScale, coronaEndgameScale, progress01) + coronaBoostScaleAdd * effectiveBoost * effNorm;
        float scale = Mathf.Max(minWrapScale, rawScale * radiusScale);
        scale *= (0.94f + 0.06f * pulse) * Mathf.Lerp(0.68f, 1.0f, effNorm) * (1f + Mathf.Clamp01(_absorptionPulse) * 0.12f);
        coronaTf.localScale = new Vector3(scale, scale, 1f);

        Color baseCorona = flowColor;
        baseCorona.a = Mathf.Lerp(0.22f, 0.82f, Mathf.Max(progress01, effectiveBoost * 0.7f)) * Mathf.Lerp(0.32f, 1.0f, effNorm);

        float cruiseAtten = isCruising ? 0.55f : 1.0f;
        float intensity = (Mathf.Lerp(0.20f, 2.15f, progress01) + 1.15f * effectiveBoost * effNorm)
                        * pulse
                        * Mathf.Lerp(0.35f, 1.0f, effNorm)
                        * cruiseAtten
                        * (QualityManager.IsLowQuality ? 0.85f : 1.0f);

        condenserCoronaRenderer.GetPropertyBlock(_coronaMpb);
        _coronaMpb.SetColor(PropBaseColor, baseCorona);
        _coronaMpb.SetColor(PropCoreColor, Color.Lerp(flowColor * 1.4f, new Color(2.2f, 2.4f, 2.8f, 1f), effNorm * 0.65f));
        _coronaMpb.SetFloat(PropIntensity, intensity);
        _coronaMpb.SetFloat(PropCoreSize, Mathf.Lerp(0.18f, 0.36f, progress01));
        _coronaMpb.SetFloat(PropCoreIntensity, Mathf.Lerp(0.75f, 2.2f, progress01) * Mathf.Lerp(0.30f, 1.0f, effNorm));
        _coronaMpb.SetFloat(PropHaloFalloff, Mathf.Lerp(2.4f, 1.45f, progress01));
        condenserCoronaRenderer.SetPropertyBlock(_coronaMpb);
    }

    private float ComputeGlobalProgress01()
    {
        if (GameManager.Instance == null) return 0f;

        BigDouble nominal = GameManager.Instance.NominalStableIncomePerSec;
        if (nominal <= 0) return 0f;

        double log10Val = BigDouble.Log10(nominal);
        if (double.IsNaN(log10Val) || double.IsInfinity(log10Val)) return 0f;

        return Mathf.Clamp01(Mathf.InverseLerp(minLog10Income, maxLog10Income, (float)log10Val));
    }

    private void ComputeResearchScaling(out float rateMultiplier, out float visualProgress01)
    {
        rateMultiplier = 1f;
        visualProgress01 = 0f;
        if (GameManager.Instance == null) return;

        int count = Mathf.Max(1, GameManager.Instance.EmitterCount);
        BreakInfinity.BigDouble baseline = GameManager.Instance.BaseEmissionPerUnit * count;
        BreakInfinity.BigDouble rawProd = GameManager.Instance.RawPassiveProduction;
        if (baseline <= 0 || rawProd <= baseline) return;

        BreakInfinity.BigDouble perEmitterMult = rawProd / baseline;
        double decades = System.Math.Max(0.0, BreakInfinity.BigDouble.Log10(perEmitterMult));
        rateMultiplier = 1f + (float)decades * researchRateLogWeight;
        visualProgress01 = Mathf.Clamp01((float)(decades / 12.0));
    }

    private float ComputeBottleneckRejectRatio()
    {
        if (GameManager.Instance == null) return 0f;

        BigDouble rawProd = GameManager.Instance.RawPassiveProduction;
        BigDouble logCap = GameManager.Instance.LogisticsCap;
        if (logCap <= 0 || rawProd <= logCap) return 0f;

        double passRatio = (logCap / rawProd).ToDouble();
        return Mathf.Clamp01((float)(1.0 - passRatio));
    }
}
