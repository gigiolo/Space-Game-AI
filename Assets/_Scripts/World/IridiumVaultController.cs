// --- File: _Scripts/World/IridiumVaultController.cs ---
using System;
using System.Collections;
using System.Collections.Generic;
using BreakInfinity;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

/// <summary>
/// Megastruttura o terminale orbitale di stoccaggio per l'Iridio puro.
/// Gestisce:
/// 1. Il foro di apertura circolare procedurale sulla superficie della sfera (Apertura dinamica tramite shader).
/// 2. Il nucleo centrale viola abbagliante (HDR Plasma Bloom) situato al centro della cavità interna.
/// 3. Il fascio/alone luminoso viola che fuoriesce nello spazio quando il foro è aperto.
/// 4. Fino a 2 aperture indipendenti simultanee se giungono sciami da direzioni opposte.
/// 5. Grace period per mantenere aperta la bocca finché tutti i frammenti vicini non sono entrati.
/// 6. Risucchio ed assorbimento con micro-flash nel nucleo centrale.
/// 7. VINCOLI: Nessun rimbalzo di scala (punch-scale) e nessun suono (spazio profondo silenzioso).
/// </summary>
public class IridiumVaultController : MonoBehaviour, IOrbitalSphereStageTarget
{
    public static IridiumVaultController Instance
    {
        get
        {
            if (_instance == null)
            {
                #if UNITY_2023_1_OR_NEWER
                _instance = FindFirstObjectByType<IridiumVaultController>(FindObjectsInactive.Include);
                #else
                _instance = FindObjectOfType<IridiumVaultController>(true);
                #endif

                if (_instance == null)
                {
                    GameObject placeholder = new GameObject("IridiumVault (Placeholder)");
                    placeholder.transform.position = new Vector3(0f, 1.67f, 0f);
                    _instance = placeholder.AddComponent<IridiumVaultController>();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static IridiumVaultController _instance;

    [Header("Riferimenti Bocca Deposito (Opzionale / Legacy)")]
    [Tooltip("Punto opzionale di risucchio legacy (se nullo, usa il nucleo centrale al centro della sfera)")]
    [SerializeField] private Transform intakePoint;

    [Header("Stoccaggio & Capacità")]
    [Tooltip("Quantità attuale di Iridio stoccata nel deposito (fallback se GameManager non è presente)")]
    [SerializeField] private int currentStoredIridium = 0;

    [Tooltip("Capacità massima di riferimento dell'Iridio (usata come IridiumCap per la % di riempimento)")]
    [SerializeField] private int maxCapacity = 1000;

    [Tooltip("Se attivo, calcola il riempimento usando GameManager.Instance.PureIridium rispetto a GetEffectiveMaxCapacity().")]
    [SerializeField] private bool useGlobalPureIridiumForFill = true;

    [Header("UI & Visuals Opzionali (No scale punch / No audio)")]
    [Tooltip("Testo UI TMP opzionale per mostrare la quantità stoccata")]
    [SerializeField] private TMP_Text capacityText;

    [Tooltip("Renderer della sfera esterna del deposito")]
    [SerializeField] private Renderer vaultRenderer;

    [Tooltip("Nome proprietà shader opzionale per livello riempimento (es. _FillAmount)")]
    [SerializeField] private string shaderFillProperty = "_FillAmount";

    [Header("Nucleo Centrale Iridio (HDR Plasma)")]
    [Tooltip("Transform del nucleo viola centrale interno")]
    [SerializeField] private Transform coreTransform;

    [Tooltip("Renderer del nucleo interno")]
    [SerializeField] private Renderer coreRenderer;

    [Tooltip("Rapporto di scala base del nucleo rispetto al raggio della sfera esterna (usato se scaleCoreByStorageFill è disattivo)")]
    [Range(0.15f, 0.65f)]
    [SerializeField] private float coreScaleRatio = 0.38f;

    [Tooltip("Se attivo, il nucleo viola cresce progressivamente in base alla percentuale di riempimento del magazzino.")]
    [SerializeField] private bool scaleCoreByStorageFill = true;

    [Tooltip("Rapporto di scala del nucleo a magazzino vuoto (0%).")]
    [Range(0.08f, 0.50f)]
    [SerializeField] private float coreMinScaleRatio = 0.20f;

    [Tooltip("Rapporto di scala del nucleo a magazzino pieno (100%).")]
    [Range(0.15f, 0.65f)]
    [SerializeField] private float coreMaxScaleRatio = 0.45f;

    [Header("Guscio Interno di Occlusione (Blocca Stelle/Sfondo)")]
    [Tooltip("Abilita una parete interna opaca a Cull Front che impedisce alle stelle/luci dietro la sfera di filtrare tra le tessere.")]
    [SerializeField] private bool enableInnerOcclusionShell = true;

    [Tooltip("Rapporto del raggio della parete interna di occlusione rispetto alla sfera esterna.")]
    [Range(0.50f, 0.99f)]
    [SerializeField] private float occlusionShellRadiusRatio = 0.77f;

    [Tooltip("Materiale opzionale con shader Aetheris/IridiumInnerOcclusion.")]
    [SerializeField] private Material occlusionMaterial;

    [Header("Parametri Apertura Circolare & Plasma")]
    [Tooltip("Ampiezza massima di ciascuna iride in gradi (20° ideale per 4 aperture simultanee)")]
    [Range(10f, 75f)]
    [SerializeField] private float maxApertureAngleDeg = 20f;

    [Tooltip("Separazione angolare minima in gradi tra un'iride e l'altra prima di aprirne una nuova")]
    [Range(30f, 140f)]
    [SerializeField] private float minAngularSeparationDeg = 70f;

    [Tooltip("Tempo di transizione apertura completa (in secondi)")]
    [SerializeField] private float openDuration = 0.30f;

    [Tooltip("Tempo di transizione chiusura completa (in secondi)")]
    [SerializeField] private float closeDuration = 0.40f;

    [Tooltip("Finestra di grazia (in secondi): tempo di attesa dopo l'ultimo frammento prima di iniziare a chiudere")]
    [SerializeField] private float gracePeriod = 1.25f;

    [Tooltip("Distanza di rilevamento per aprire il foro in anticipo rispetto all'impatto")]
    [SerializeField] private float proximityTriggerDistance = 1.6f;

    [Header("Materiali e Shader")]
    [Tooltip("Materiale della sfera esterna con shader Aetheris/IridiumVaultSphere")]
    [SerializeField] private Material sphereMaterial;

    [Tooltip("Materiale del nucleo interno con shader Aetheris/IridiumCorePlasma")]
    [SerializeField] private Material coreMaterial;

    [Tooltip("Raggio mondiale della sfera (se 0, calcolato automaticamente dai bounds del mesh)")]
    [SerializeField] private float customSphereRadius = 0f;

    [Header("Animazione Idle & Alone Bocca")]
    [Tooltip("Mantiene i poli della sfera allineati verticalmente (Polo Nord in alto, Polo Sud in basso, paralleli orizzontali).")]
    [SerializeField] private bool alignPolesVertically = true;

    [Tooltip("Abilita una rotazione lenta e silenziosa della sfera in idle.")]
    [SerializeField] private bool enableIdleRotation = true;

    [Tooltip("Mette in pausa dolcemente la rotazione della sfera mentre almeno un varco è aperto per evitare disallineamenti in ingresso.")]
    [SerializeField] private bool pauseRotationWhileOpen = true;

    [Tooltip("Velocità di rotazione della sfera in idle (gradi/sec).")]
    [SerializeField] private float idleSpinSpeed = 5.5f;

    [Tooltip("Asse locale di rotazione lenta della sfera (usato solo se alignPolesVertically è disattivo).")]
    [SerializeField] private Vector3 idleSpinAxis = Vector3.up;

    [Header("Tassellatura a Tessere Quadrate (CubeSphere)")]
    [Tooltip("Sostituisce la mesh della sfera con una CubeSphere a tessere quadrate indipendenti (6 = 6x6 per faccia, 216 tessere; 8 per end-stage).")]
    [SerializeField] private bool useTiledCubeSphere = true;

    [Range(2, 32)]
    [SerializeField] private int tileSubdivisions = 6;

    [Range(1, 4)]
    [SerializeField] private int tileMeshCurveResolution = 2;

    [Header("Progressione Dimensioni Standard (Livelli 1..5)")]
    [Tooltip("Se attivo, sincronizza raggio esterno e densità delle tessere ai livelli tramite OrbitalSphereScaleProfile.")]
    [SerializeField] private bool useStandardStageScale = true;

    [Header("Interazione Click 3D (Pannello Stato Iridio)")]
    [Tooltip("Distanza massima in pixel tra pressione e rilascio per considerare l'azione un click (e non un drag camera).")]
    [SerializeField] private float clickMaxDragPixels = 18f;

    public const int MaxApertures = 4;

    // Struttura dati per gestire ciascuna apertura circolare indipendente
    [System.Serializable]
    public class ApertureChannel
    {
        public int id;
        public Vector3 worldDirection = Vector3.forward;
        public Vector3 localDirection = Vector3.forward;
        public float currentRadius = 0f;   // in radianti (0 = chiuso, maxApertureRad = completamente aperto)
        public float targetRadius = 0f;
        public float velocity = 0f;
        public float graceTimer = 0f;
        public float flashIntensity = 0f;
        public bool isActive = false;
    }

    private readonly ApertureChannel[] _apertures = new ApertureChannel[MaxApertures];
    private MaterialPropertyBlock _vaultMpb;
    private MaterialPropertyBlock _coreMpb;
    private Mesh _generatedTiledMesh;
    private Transform _occlusionTransform;
    private Material _runtimeOcclusionMaterial;
    private bool _capturedOriginalLocalBounds = false;
    private Vector3 _capturedBaseCenterOS = Vector3.zero;
    private float _capturedBaseLocalRadius = 0.5f;
    private float _coreFlashIntensity = 0f;
    private float _currentCoreScaleRatio = 0.20f;
    private float _appliedCoreScaleRatio = -1f;
    private float _idleSpinAngleDeg = 0f;
    private float _currentIdleSpinSpeed = 0f;
    private float _cachedSphereRadius = 0.1f;
    private Vector3 _cachedSphereCenterOS = Vector3.zero;
    private bool _isVaultVisible = true;
    private bool _isVaultBuilt = true;
    private bool _pointerDownOnVault = false;
    private Vector2 _pointerDownPos;

    private int _currentStageLevel = 1;
    private float _currentWorldRadius = 0.20f;
    private float _startWorldRadius = 0.20f;
    private float _targetWorldRadius = 0.20f;
    private float _growthElapsed = 0f;
    private float _growthDuration = 0.75f;
    private bool _isGrowing = false;
    private bool _stageScaleInitialized = false;
    private float _baseTileFloatAmplitude = -1f;
    private float _baseTileLiftAmount = -1f;

    public string StationPieceId => "mod_vault";
    public float CurrentWorldRadius => _currentWorldRadius;
    public Vector3 GetSphereWorldCenter() => transform.TransformPoint(_cachedSphereCenterOS);

    // IDs delle proprietà shader
    private static readonly int SphereCenterOSProp = Shader.PropertyToID("_SphereCenterOS");
    private static readonly int[] ApertureProps =
    {
        Shader.PropertyToID("_Aperture1_DirRadius"),
        Shader.PropertyToID("_Aperture2_DirRadius"),
        Shader.PropertyToID("_Aperture3_DirRadius"),
        Shader.PropertyToID("_Aperture4_DirRadius")
    };
    private static readonly int ApertureFlashWeightsProp = Shader.PropertyToID("_ApertureFlashWeights");
    private static readonly int AbsorptionFlashProp = Shader.PropertyToID("_AbsorptionFlash");
    private static readonly int PropTileFloatAmplitude = Shader.PropertyToID("_TileFloatAmplitude");
    private static readonly int PropTileLiftAmount = Shader.PropertyToID("_TileLiftAmount");

    // Evento per ascoltatori esterni quando l'Iridio viene depositato
    public event Action<int, int> OnIridiumDeposited;

    public int CurrentStoredIridium => currentStoredIridium;
    public int MaxCapacity => GetEffectiveMaxCapacity();

    /// <summary>
    /// Restituisce la capacità massima effettiva dell'Iridio (pronta per eventuale IridiumCap globale).
    /// </summary>
    public int GetEffectiveMaxCapacity()
    {
        return Mathf.Max(0, maxCapacity);
    }

    public float FillRatio
    {
        get
        {
            int effCap = GetEffectiveMaxCapacity();
            if (effCap <= 0) return 0f;

            if (useGlobalPureIridiumForFill && GameManager.Instance != null)
            {
                BigDouble pure = GameManager.Instance.PureIridium;
                if (pure <= 0) return 0f;
                if (pure >= effCap) return 1f;
                return Mathf.Clamp01((float)(pure / new BigDouble(effCap)).ToDouble());
            }

            return Mathf.Clamp01((float)currentStoredIridium / effCap);
        }
    }

    public Transform IntakeTransform => intakePoint;
    public Vector3 CorePosition => coreTransform != null ? coreTransform.position : transform.position;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            if (_instance.gameObject.name.Contains("Placeholder"))
            {
                Destroy(_instance.gameObject);
                _instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }
        }
        _instance = this;

        InitializeSystem();
        UpdateVisuals();
    }

    private void Start()
    {
        InitializeSystem();

        if (OrbitalStationManager.Instance != null)
        {
            if (useStandardStageScale)
            {
                int currentLevel = OrbitalStationManager.Instance.GetPieceLevel("mod_vault");
                ApplyStageLevel(Mathf.Max(1, currentLevel), instant: true);
            }

            bool isBuilt = OrbitalStationManager.Instance.IsIridiumVaultBuilt();
            bool isBuilding = OrbitalStationManager.Instance.IsPieceUnderConstruction("mod_vault");
            SetVaultVisible(isBuilt || isBuilding, isBuilt);
        }
    }

    /// <summary>
    /// Restituisce la radice visiva del magazzino (il container padre se presente, altrimenti questo GameObject).
    /// </summary>
    public GameObject GetVaultVisualRoot()
    {
        if (transform.parent != null && transform.parent.name.Equals("Iridium_Container", StringComparison.OrdinalIgnoreCase))
        {
            return transform.parent.gameObject;
        }
        return gameObject;
    }

    /// <summary>
    /// Mostra o nasconde il magazzino orbitale nello spazio e gestisce la visibilità del nucleo interno
    /// (il nucleo viola rimane spento finché la costruzione del magazzino non è completata).
    /// </summary>
    public void SetVaultVisible(bool visible, bool isBuilt)
    {
        _isVaultVisible = visible;
        _isVaultBuilt = isBuilt;
        if (!visible || !isBuilt)
        {
            _pointerDownOnVault = false;
        }

        GameObject visualRoot = GetVaultVisualRoot();
        if (visualRoot != null && visualRoot.activeSelf != visible)
        {
            visualRoot.SetActive(visible);
        }

        if (visible)
        {
            if (coreTransform == null || (enableInnerOcclusionShell && _occlusionTransform == null))
            {
                InitializeSystem();
            }

            if (coreTransform != null && coreTransform.gameObject.activeSelf != isBuilt)
            {
                coreTransform.gameObject.SetActive(isBuilt);
            }

            if (_occlusionTransform != null)
            {
                bool showOcclusion = isBuilt && enableInnerOcclusionShell;
                if (_occlusionTransform.gameObject.activeSelf != showOcclusion)
                {
                    _occlusionTransform.gameObject.SetActive(showOcclusion);
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;

        if (_generatedTiledMesh != null)
        {
            Destroy(_generatedTiledMesh);
            _generatedTiledMesh = null;
        }
        if (_runtimeOcclusionMaterial != null)
        {
            Destroy(_runtimeOcclusionMaterial);
            _runtimeOcclusionMaterial = null;
        }
    }

    /// <summary>
    /// Configura la mesh a tessere quadrate, il renderer esterno, il guscio interno di occlusione, il nucleo e i 4 canali.
    /// </summary>
    private void InitializeSystem()
    {
        if (_vaultMpb == null) _vaultMpb = new MaterialPropertyBlock();
        if (_coreMpb == null) _coreMpb = new MaterialPropertyBlock();

        EnsureRendererAndMaterials();
        ApplyUprightOrientation();
        EnsureTiledSphereMesh();
        CalculateSphereGeometry();
        EnsureClickCollider();
        EnsureOcclusionShell();
        EnsureCentralCore();
        EnsureApertureChannels();

        if (useStandardStageScale && !_stageScaleInitialized)
        {
            int initLevel = OrbitalStationManager.ActiveInstance != null
                ? Mathf.Max(1, OrbitalStationManager.ActiveInstance.GetPieceLevel("mod_vault"))
                : 1;
            ApplyStageLevel(initLevel, instant: true);
        }
    }

    private void ApplyUprightOrientation()
    {
        if (alignPolesVertically)
        {
            transform.rotation = Quaternion.AngleAxis(_idleSpinAngleDeg, Vector3.up);
        }
    }

    /// <summary>
    /// Genera o aggiorna la mesh CubeSphere a tessere quadrate mantenendo centro e raggio originali.
    /// </summary>
    private void EnsureTiledSphereMesh()
    {
        if (!useTiledCubeSphere) return;

        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null) return;

        // Disabilita eventuale ProBuilderMesh per evitare che sovrascriva la mesh procedurale a tessere
        var pbComp = GetComponent("ProBuilderMesh") as Behaviour;
        if (pbComp != null && pbComp.enabled)
        {
            pbComp.enabled = false;
        }

        if (!_capturedOriginalLocalBounds)
        {
            if (mf.sharedMesh != null && mf.sharedMesh != _generatedTiledMesh)
            {
                Bounds b = mf.sharedMesh.bounds;
                _capturedBaseCenterOS = b.center;
                Vector3 ext = b.extents;
                float maxExt = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
                _capturedBaseLocalRadius = maxExt > 0.001f ? maxExt : 0.5f;
            }
            _capturedOriginalLocalBounds = true;
        }

        if (_generatedTiledMesh == null)
        {
            _generatedTiledMesh = TiledCubeSphereBuilder.CreateAdaptiveParallelSphere(
                tileSubdivisions,
                _capturedBaseLocalRadius,
                _capturedBaseCenterOS,
                tileMeshCurveResolution);
        }

        if (mf.sharedMesh != _generatedTiledMesh)
        {
            mf.sharedMesh = _generatedTiledMesh;
        }
    }

    /// <summary>
    /// Permette di aggiornare dinamicamente la densità delle tessere (es. 6x6 -> 8x8 negli stadi evolutivi successivi).
    /// </summary>
    public void SetTileSubdivisions(int subdivisions)
    {
        int clamped = Mathf.Clamp(subdivisions, 2, 32);
        if (clamped == tileSubdivisions && _generatedTiledMesh != null) return;

        tileSubdivisions = clamped;
        if (_generatedTiledMesh != null)
        {
            DestroyObjectSafe(_generatedTiledMesh);
            _generatedTiledMesh = null;
        }
        EnsureTiledSphereMesh();
        CalculateSphereGeometry();
        EnsureClickCollider();
    }

    /// <summary>
    /// Aggiorna il livello visivo standard del Magazzino Iridio (raggio condiviso + numero tessere proporzionale).
    /// </summary>
    public void ApplyStageLevel(int level, bool instant = false)
    {
        if (!useStandardStageScale) return;

        if (_vaultMpb == null)
        {
            _stageScaleInitialized = true; // evita ricorsione da InitializeSystem
            InitializeSystem();
            _stageScaleInitialized = false;
        }

        OrbitalSphereScaleProfile profile = OrbitalSphereScaleProfile.Instance;
        int clampedLevel = Mathf.Max(1, level);
        _currentStageLevel = clampedLevel;

        float targetRadius = profile.GetRadiusForLevel(clampedLevel);
        int targetSubdivisions = profile.GetVaultTileSubdivisions(clampedLevel);

        if (tileSubdivisions != targetSubdivisions || _generatedTiledMesh == null)
        {
            SetTileSubdivisions(targetSubdivisions);
        }

        if (instant || !_stageScaleInitialized)
        {
            _currentWorldRadius = targetRadius;
            _startWorldRadius = targetRadius;
            _targetWorldRadius = targetRadius;
            _growthElapsed = 0f;
            _isGrowing = false;
            _stageScaleInitialized = true;
            ApplyWorldRadiusToTransform(_currentWorldRadius);
            ApplyVaultScaleMaterialProperties();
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

    private static void DestroyObjectSafe(UnityEngine.Object obj)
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

    private void ApplyWorldRadiusToTransform(float worldRadius)
    {
        if (!useStandardStageScale) return;

        float parentScale = 1f;
        if (transform.parent != null)
        {
            Vector3 ps = transform.parent.lossyScale;
            parentScale = Mathf.Max(0.001f, Mathf.Max(ps.x, Mathf.Max(ps.y, ps.z)));
        }

        float localMeshRadius = _capturedBaseLocalRadius > 0.001f ? _capturedBaseLocalRadius : 0.5f;
        float desiredLocalScale = Mathf.Max(0.01f, worldRadius) / (localMeshRadius * parentScale);
        transform.localScale = Vector3.one * desiredLocalScale;

        CalculateSphereGeometry();
        ApplyCoreScale(_currentCoreScaleRatio, force: true);

        if (_occlusionTransform != null)
        {
            float localSphereRadius = _cachedSphereRadius / Mathf.Max(0.001f, transform.lossyScale.x);
            float shellDiameter = localSphereRadius * 2f * occlusionShellRadiusRatio;
            _occlusionTransform.localPosition = _cachedSphereCenterOS;
            _occlusionTransform.localScale = Vector3.one * shellDiameter;
        }
    }

    private void CacheBaseVaultMaterialValues()
    {
        if (vaultRenderer == null || vaultRenderer.sharedMaterial == null) return;
        Material mat = vaultRenderer.sharedMaterial;
        if (_baseTileFloatAmplitude < 0f && mat.HasProperty(PropTileFloatAmplitude))
        {
            _baseTileFloatAmplitude = mat.GetFloat(PropTileFloatAmplitude);
        }
        if (_baseTileLiftAmount < 0f && mat.HasProperty(PropTileLiftAmount))
        {
            _baseTileLiftAmount = mat.GetFloat(PropTileLiftAmount);
        }
    }

    private void ApplyVaultScaleMaterialProperties()
    {
        if (!useStandardStageScale || vaultRenderer == null) return;
        if (_vaultMpb == null) _vaultMpb = new MaterialPropertyBlock();

        vaultRenderer.GetPropertyBlock(_vaultMpb);
        ApplyVaultTileCompensation(_vaultMpb);
        vaultRenderer.SetPropertyBlock(_vaultMpb);
    }

    private void ApplyVaultTileCompensation(MaterialPropertyBlock mpb)
    {
        if (!useStandardStageScale || mpb == null) return;
        CacheBaseVaultMaterialValues();

        float baseR = Mathf.Max(0.05f, OrbitalSphereScaleProfile.Instance.baseRadiusLevel1);
        float scaleFactor = Mathf.Max(0.1f, _currentWorldRadius / baseR);

        if (_baseTileFloatAmplitude >= 0f)
        {
            mpb.SetFloat(PropTileFloatAmplitude, _baseTileFloatAmplitude / scaleFactor);
        }
        if (_baseTileLiftAmount >= 0f)
        {
            mpb.SetFloat(PropTileLiftAmount, Mathf.Max(0.025f, _baseTileLiftAmount / scaleFactor));
        }
    }

    private void EnsureRendererAndMaterials()
    {
        if (vaultRenderer == null)
        {
            vaultRenderer = GetComponent<Renderer>();
        }

        #if UNITY_EDITOR
        if (sphereMaterial == null)
            sphereMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_IridiumVaultSphere.mat");
        if (coreMaterial == null)
            coreMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_IridiumCorePlasma.mat");
        #endif

        if (vaultRenderer != null)
        {
            if (sphereMaterial != null && vaultRenderer.sharedMaterial != sphereMaterial)
            {
                vaultRenderer.sharedMaterial = sphereMaterial;
            }
            else if (vaultRenderer.sharedMaterial == null || !vaultRenderer.sharedMaterial.shader.name.Contains("IridiumVaultSphere"))
            {
                Shader customShader = Shader.Find("Aetheris/IridiumVaultSphere");
                if (customShader != null)
                {
                    Material upgradedMat = new Material(customShader);
                    upgradedMat.name = "Mat_IridiumVaultSphere_Runtime";
                    if (vaultRenderer.sharedMaterial != null)
                    {
                        if (vaultRenderer.sharedMaterial.HasProperty("_BaseMap"))
                            upgradedMat.SetTexture("_BaseMap", vaultRenderer.sharedMaterial.GetTexture("_BaseMap"));
                        if (vaultRenderer.sharedMaterial.HasProperty("_BumpMap"))
                            upgradedMat.SetTexture("_BumpMap", vaultRenderer.sharedMaterial.GetTexture("_BumpMap"));
                        if (vaultRenderer.sharedMaterial.HasProperty("_MaskMap"))
                            upgradedMat.SetTexture("_MaskMap", vaultRenderer.sharedMaterial.GetTexture("_MaskMap"));
                    }

                    vaultRenderer.material = upgradedMat;
                }
                else
                {
                    Debug.LogError("[IridiumVaultController] Shader 'Aetheris/IridiumVaultSphere' non trovato nel build.");
                }
            }
        }
    }

    private void CalculateSphereGeometry()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            _cachedSphereCenterOS = b.center;
            Vector3 ext = b.extents;
            float maxLocalExt = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
            float maxLossy = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
            _cachedSphereRadius = maxLocalExt * maxLossy;
        }
        else if (vaultRenderer != null)
        {
            Vector3 ext = vaultRenderer.bounds.extents;
            _cachedSphereRadius = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
            _cachedSphereCenterOS = Vector3.zero;
        }
        else
        {
            _cachedSphereRadius = 0.1f;
            _cachedSphereCenterOS = Vector3.zero;
        }

        if (customSphereRadius > 0.001f)
        {
            _cachedSphereRadius = customSphereRadius;
        }

        if (_cachedSphereRadius < 0.01f)
        {
            _cachedSphereRadius = 0.1f;
        }
    }

    public float GetSphereWorldRadius()
    {
        if (_cachedSphereRadius < 0.01f)
        {
            CalculateSphereGeometry();
        }
        return _cachedSphereRadius;
    }

    /// <summary>
    /// Crea o collega il nucleo centrale viola ad alta emissione HDR all'interno della cavità.
    /// </summary>
    private void EnsureCentralCore()
    {
        if (coreTransform == null)
        {
            Transform existing = transform.Find("Iridium_Core");
            if (existing != null)
            {
                coreTransform = existing;
                coreRenderer = existing.GetComponent<Renderer>();
            }
        }

        if (coreTransform == null)
        {
            GameObject coreObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coreObj.name = "Iridium_Core";
            coreObj.transform.SetParent(transform, false);
            coreObj.transform.localPosition = _cachedSphereCenterOS;

            // Rimuovi collider per non interferire con altre fisiche
            Collider col = coreObj.GetComponent<Collider>();
            if (col != null) DestroyObjectSafe(col);

            // Materiale HDR plasma
            Renderer mrCore = coreObj.GetComponent<Renderer>();
            if (coreMaterial != null)
            {
                mrCore.sharedMaterial = coreMaterial;
            }
            else
            {
                Shader plasmaShader = Shader.Find("Aetheris/IridiumCorePlasma");
                if (plasmaShader != null)
                {
                    Material coreMat = new Material(plasmaShader);
                    coreMat.name = "Mat_IridiumCore_Runtime";
                    mrCore.sharedMaterial = coreMat;
                }
                else
                {
                    // Non lasciare mai il Default-Material Built-in (rosa su URP/Android)
                    mrCore.enabled = false;
                    Debug.LogError("[IridiumVaultController] Shader 'Aetheris/IridiumCorePlasma' non trovato nel build.");
                }
            }

            coreTransform = coreObj.transform;
            coreRenderer = coreObj.GetComponent<Renderer>();
        }

        // Inizializza la scala del nucleo in base alla percentuale di riempimento attuale
        _currentCoreScaleRatio = GetTargetCoreScaleRatio();
        ApplyCoreScale(_currentCoreScaleRatio, force: true);

        // Assicura che il renderer usi sempre il materiale aggiornato del nucleo viola
        if (coreRenderer != null && coreMaterial != null && coreRenderer.sharedMaterial != coreMaterial)
        {
            coreRenderer.sharedMaterial = coreMaterial;
        }
    }

    /// <summary>
    /// Crea o collega la parete interna opaca a Cull Front che blocca qualsiasi luce/stella proveniente da dietro la sfera.
    /// </summary>
    private void EnsureOcclusionShell()
    {
        if (!enableInnerOcclusionShell)
        {
            if (_occlusionTransform != null) _occlusionTransform.gameObject.SetActive(false);
            return;
        }

        if (_occlusionTransform == null)
        {
            Transform existing = transform.Find("Iridium_OcclusionShell");
            if (existing != null)
            {
                _occlusionTransform = existing;
            }
        }

        if (_occlusionTransform == null)
        {
            GameObject shellObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shellObj.name = "Iridium_OcclusionShell";
            shellObj.transform.SetParent(transform, false);
            shellObj.transform.localPosition = _cachedSphereCenterOS;

            Collider col = shellObj.GetComponent<Collider>();
            if (col != null) DestroyObjectSafe(col);

            MeshRenderer mr = shellObj.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

                #if UNITY_EDITOR
                if (occlusionMaterial == null)
                {
                    occlusionMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_IridiumInnerOcclusion.mat");
                }
                #endif

                if (occlusionMaterial != null)
                {
                    mr.sharedMaterial = occlusionMaterial;
                }
                else
                {
                    Shader occShader = Shader.Find("Aetheris/IridiumInnerOcclusion");
                    if (occShader != null)
                    {
                        _runtimeOcclusionMaterial = new Material(occShader);
                        _runtimeOcclusionMaterial.name = "Mat_IridiumInnerOcclusion_Runtime";
                        mr.sharedMaterial = _runtimeOcclusionMaterial;
                    }
                    else
                    {
                        // Non lasciare mai il Default-Material Built-in (rosa su URP/Android)
                        mr.enabled = false;
                        Debug.LogError("[IridiumVaultController] Shader 'Aetheris/IridiumInnerOcclusion' non trovato nel build.");
                    }
                }
            }

            _occlusionTransform = shellObj.transform;
        }

        if (_occlusionTransform != null)
        {
            float localSphereRadius = _cachedSphereRadius / Mathf.Max(0.001f, transform.lossyScale.x);
            float shellDiameter = localSphereRadius * 2f * occlusionShellRadiusRatio;
            _occlusionTransform.localPosition = _cachedSphereCenterOS;
            _occlusionTransform.localScale = Vector3.one * shellDiameter;
        }
    }

    private float GetTargetCoreScaleRatio()
    {
        if (!scaleCoreByStorageFill) return coreScaleRatio;
        float minR = Mathf.Min(coreMinScaleRatio, coreMaxScaleRatio);
        float maxR = Mathf.Max(coreMinScaleRatio, coreMaxScaleRatio);
        return Mathf.Lerp(minR, maxR, FillRatio);
    }

    private void ApplyCoreScale(float ratio, bool force = false)
    {
        if (coreTransform == null) return;
        if (!force && Mathf.Abs(ratio - _appliedCoreScaleRatio) < 0.0005f) return;

        float localSphereRadius = _cachedSphereRadius / Mathf.Max(0.001f, transform.lossyScale.x);
        float coreDiameter = localSphereRadius * 2f * ratio;
        coreTransform.localPosition = _cachedSphereCenterOS;
        coreTransform.localScale = Vector3.one * coreDiameter;
        _appliedCoreScaleRatio = ratio;
    }

    private void UpdateCoreScaleByFill()
    {
        if (coreTransform == null) return;
        float target = GetTargetCoreScaleRatio();
        _currentCoreScaleRatio = Mathf.Lerp(_currentCoreScaleRatio, target, 1f - Mathf.Exp(-Time.deltaTime * 6f));
        ApplyCoreScale(_currentCoreScaleRatio);
    }

    /// <summary>
    /// Configura i 4 canali di apertura e rimuove eventuali oggetti legacy.
    /// </summary>
    private void EnsureApertureChannels()
    {
        RemoveLegacyBeams();

        for (int i = 0; i < MaxApertures; i++)
        {
            if (_apertures[i] == null)
            {
                _apertures[i] = new ApertureChannel
                {
                    id = i,
                    worldDirection = i == 0 ? transform.forward : -transform.forward,
                    localDirection = i == 0 ? Vector3.forward : -Vector3.forward,
                    currentRadius = 0f,
                    targetRadius = 0f,
                    velocity = 0f,
                    graceTimer = 0f,
                    flashIntensity = 0f,
                    isActive = false
                };
            }
        }
    }

    /// <summary>
    /// Rimuove qualsiasi oggetto beam/halo legacy per mantenere puliti i varchi sulle tessere.
    /// </summary>
    private void RemoveLegacyBeams()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child != null && (child.name.StartsWith("ApertureBeam") || child.name.StartsWith("ApertureMouthHalo")))
            {
                #if UNITY_EDITOR
                if (!Application.isPlaying) DestroyImmediate(child.gameObject);
                else Destroy(child.gameObject);
                #else
                Destroy(child.gameObject);
                #endif
            }
        }
    }

    private static bool IsChannelOpenOrOpening(ApertureChannel ch)
    {
        return ch != null && (ch.isActive || ch.currentRadius > 0.005f);
    }

    /// <summary>
    /// Restituisce true se almeno uno dei 4 varchi del deposito è attualmente aperto o in fase di apertura.
    /// </summary>
    public bool HasActiveAperture
    {
        get
        {
            for (int i = 0; i < MaxApertures; i++)
            {
                if (IsChannelOpenOrOpening(_apertures[i])) return true;
            }
            return false;
        }
    }

    private int GetFirstActiveChannelIndex()
    {
        for (int i = 0; i < MaxApertures; i++)
        {
            if (IsChannelOpenOrOpening(_apertures[i])) return i;
        }
        return -1;
    }

    /// <summary>
    /// Restituisce la posizione esatta 3D sulla superficie della sfera del primo varco aperto (compatibilità legacy).
    /// </summary>
    public Vector3 GetApertureSurfacePosition()
    {
        return GetApertureSurfacePosition(GetFirstActiveChannelIndex());
    }

    /// <summary>
    /// Restituisce la posizione esatta 3D sulla superficie della sfera per uno specifico canale di apertura.
    /// </summary>
    public Vector3 GetApertureSurfacePosition(int channelIndex)
    {
        if (channelIndex >= 0 && channelIndex < MaxApertures && IsChannelOpenOrOpening(_apertures[channelIndex]))
        {
            return CorePosition + (_apertures[channelIndex].worldDirection * GetSphereWorldRadius());
        }

        int fallbackIdx = GetFirstActiveChannelIndex();
        if (fallbackIdx >= 0)
        {
            return CorePosition + (_apertures[fallbackIdx].worldDirection * GetSphereWorldRadius());
        }
        return CorePosition;
    }

    /// <summary>
    /// Restituisce la direzione normale uscente nello spazio del primo varco aperto.
    /// </summary>
    public Vector3 GetApertureWorldDirection()
    {
        return GetApertureWorldDirection(GetFirstActiveChannelIndex());
    }

    /// <summary>
    /// Restituisce la direzione normale uscente nello spazio per uno specifico canale di apertura.
    /// </summary>
    public Vector3 GetApertureWorldDirection(int channelIndex)
    {
        if (channelIndex >= 0 && channelIndex < MaxApertures && IsChannelOpenOrOpening(_apertures[channelIndex]))
        {
            return _apertures[channelIndex].worldDirection;
        }

        int fallbackIdx = GetFirstActiveChannelIndex();
        if (fallbackIdx >= 0)
        {
            return _apertures[fallbackIdx].worldDirection;
        }

        Vector3 corePos = CorePosition;
        Vector3 planetPos = Vector3.zero;
        if (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.planetTarget != null)
        {
            planetPos = PlanetOrbitCamera.Instance.planetTarget.position;
        }
        Vector3 outward = (corePos - planetPos).normalized;
        return outward != Vector3.zero ? outward : transform.forward;
    }

    private void Update()
    {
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
            ApplyWorldRadiusToTransform(_currentWorldRadius);
        }

        if (_pointerDownOnVault && (Input.touchCount > 1 || Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f))
        {
            _pointerDownOnVault = false;
        }

        // Rotazione lenta della sfera in idle, con pausa dolce mentre un varco è aperto
        // per evitare qualsiasi disallineamento durante l'ingresso dei frammenti.
        bool anyApertureOpen = HasActiveAperture;
        float targetSpin = (enableIdleRotation && !(pauseRotationWhileOpen && anyApertureOpen))
            ? idleSpinSpeed
            : 0f;
        _currentIdleSpinSpeed = Mathf.MoveTowards(_currentIdleSpinSpeed, targetSpin, Time.deltaTime * 25f);

        if (alignPolesVertically)
        {
            _idleSpinAngleDeg = Mathf.Repeat(_idleSpinAngleDeg + _currentIdleSpinSpeed * Time.deltaTime, 360f);
            transform.rotation = Quaternion.AngleAxis(_idleSpinAngleDeg, Vector3.up);
        }
        else if (Mathf.Abs(_currentIdleSpinSpeed) > 0.001f)
        {
            Vector3 spinAxis = idleSpinAxis.sqrMagnitude > 0.0001f ? idleSpinAxis.normalized : Vector3.up;
            transform.Rotate(spinAxis, _currentIdleSpinSpeed * Time.deltaTime, Space.Self);
        }

        float maxRad = maxApertureAngleDeg * Mathf.Deg2Rad;

        // -------------------------------------------------------------
        // Gestione fino a 4 Varchi Indipendenti
        // -------------------------------------------------------------
        for (int i = 0; i < MaxApertures; i++)
        {
            ApertureChannel ch = _apertures[i];
            if (ch == null) continue;

            if (ch.graceTimer > 0f)
            {
                ch.graceTimer -= Time.deltaTime;
                if (ch.graceTimer <= 0f)
                {
                    ch.targetRadius = 0f;
                }
            }

            float smoothTime = ch.targetRadius > ch.currentRadius ? openDuration : closeDuration;
            ch.currentRadius = Mathf.SmoothDamp(ch.currentRadius, ch.targetRadius, ref ch.velocity, Mathf.Max(0.05f, smoothTime));

            if (ch.targetRadius <= 0.0001f && ch.currentRadius < 0.002f)
            {
                ch.currentRadius = 0f;
                ch.velocity = 0f;
                ch.isActive = false;
            }

            if (ch.flashIntensity > 0.001f)
            {
                ch.flashIntensity = Mathf.MoveTowards(ch.flashIntensity, 0f, Time.deltaTime * 6f);
            }
            else
            {
                ch.flashIntensity = 0f;
            }

            // Mantiene la direzione orientata solidalmente con la sfera
            ch.worldDirection = transform.TransformDirection(ch.localDirection).normalized;
        }

        // Aggiorna la dimensione della sfera centrale viola in funzione del riempimento del magazzino
        UpdateCoreScaleByFill();

        // Dissolvenza del micro-flash sul nucleo dopo l'assorbimento di un frammento
        if (_coreFlashIntensity > 0.001f)
        {
            _coreFlashIntensity = Mathf.MoveTowards(_coreFlashIntensity, 0f, Time.deltaTime * 6f);
            if (coreRenderer != null && _coreMpb != null)
            {
                coreRenderer.GetPropertyBlock(_coreMpb);
                _coreMpb.SetFloat(AbsorptionFlashProp, _coreFlashIntensity);
                coreRenderer.SetPropertyBlock(_coreMpb);
            }
        }

        // Applica i 4 varchi e i rispettivi flash mirati allo shader della sfera esterna
        if (vaultRenderer != null && _vaultMpb != null)
        {
            vaultRenderer.GetPropertyBlock(_vaultMpb);
            _vaultMpb.SetVector(SphereCenterOSProp, _cachedSphereCenterOS);

            for (int i = 0; i < MaxApertures; i++)
            {
                ApertureChannel ch = _apertures[i];
                Vector4 apVec = ch != null
                    ? new Vector4(ch.localDirection.x, ch.localDirection.y, ch.localDirection.z, ch.currentRadius)
                    : Vector4.zero;
                _vaultMpb.SetVector(ApertureProps[i], apVec);
            }

            Vector4 flashWeights = new Vector4(
                _apertures[0] != null ? _apertures[0].flashIntensity : 0f,
                _apertures[1] != null ? _apertures[1].flashIntensity : 0f,
                _apertures[2] != null ? _apertures[2].flashIntensity : 0f,
                _apertures[3] != null ? _apertures[3].flashIntensity : 0f
            );
            _vaultMpb.SetVector(ApertureFlashWeightsProp, flashWeights);
            ApplyVaultTileCompensation(_vaultMpb);

            vaultRenderer.SetPropertyBlock(_vaultMpb);
        }
    }

    private void LateUpdate()
    {
        // Garantisce che, anche dopo l'eventuale rotazione orbitale del genitore (OrbitalStructure.Update),
        // i poli della sfera restino verticali e direzioni/aloni delle iridi siano perfettamente allineati.
        if (!alignPolesVertically) return;

        transform.rotation = Quaternion.AngleAxis(_idleSpinAngleDeg, Vector3.up);

        for (int i = 0; i < MaxApertures; i++)
        {
            ApertureChannel ch = _apertures[i];
            if (ch == null) continue;
            ch.worldDirection = transform.TransformDirection(ch.localDirection).normalized;
        }
    }

    /// <summary>
    /// Assegna un varco già aperto (se entro minAngularSeparationDeg o se tutti e 4 sono occupati)
    /// oppure apre una nuova iride verso la direzione di provenienza. Restituisce l'indice del canale [0..3].
    /// </summary>
    public int AssignOrReuseApertureChannel(Vector3 incomingWorldPos)
    {
        Vector3 corePos = CorePosition;
        float maxRad = maxApertureAngleDeg * Mathf.Deg2Rad;
        float minCos = Mathf.Cos(minAngularSeparationDeg * Mathf.Deg2Rad);

        Vector3 toIncoming = incomingWorldPos - corePos;
        Vector3 approachDir = toIncoming.sqrMagnitude > 0.0001f ? toIncoming.normalized : transform.forward;

        int closestActiveIndex = -1;
        float bestActiveDot = -2f;
        int firstFreeIndex = -1;

        for (int i = 0; i < MaxApertures; i++)
        {
            ApertureChannel ch = _apertures[i];
            if (ch == null) continue;

            if (IsChannelOpenOrOpening(ch))
            {
                float d = Vector3.Dot(approachDir, ch.worldDirection);
                if (d > bestActiveDot)
                {
                    bestActiveDot = d;
                    closestActiveIndex = i;
                }
            }
            else if (firstFreeIndex < 0)
            {
                firstFreeIndex = i;
            }
        }

        // 1. Se esiste già un varco entro la separazione minima (~70°), lo riutilizza
        if (closestActiveIndex >= 0 && bestActiveDot >= minCos)
        {
            KeepApertureAlive(closestActiveIndex);
            return closestActiveIndex;
        }

        // 2. Altrimenti, se c'è uno slot libero (< 4 varchi), apre una nuova iride in questa direzione
        if (firstFreeIndex >= 0)
        {
            ApertureChannel freeCh = _apertures[firstFreeIndex];
            freeCh.localDirection = transform.InverseTransformDirection(approachDir).normalized;
            freeCh.worldDirection = transform.TransformDirection(freeCh.localDirection).normalized;
            freeCh.targetRadius = maxRad;
            freeCh.graceTimer = gracePeriod;
            freeCh.isActive = true;
            return firstFreeIndex;
        }

        // 3. Se tutti e 4 i varchi sono già occupati, instrada verso il varco attivo angolarmente più vicino
        if (closestActiveIndex >= 0)
        {
            KeepApertureAlive(closestActiveIndex);
            return closestActiveIndex;
        }

        return -1;
    }

    /// <summary>
    /// Mantiene aperto e rinnova il grace timer per uno specifico canale [0..3].
    /// </summary>
    public void KeepApertureAlive(int channelIndex)
    {
        if (channelIndex < 0 || channelIndex >= MaxApertures) return;
        ApertureChannel ch = _apertures[channelIndex];
        if (ch == null) return;

        ch.graceTimer = gracePeriod;
        ch.targetRadius = maxApertureAngleDeg * Mathf.Deg2Rad;
        ch.isActive = true;
    }

    /// <summary>
    /// Calcola posizione e direzione di approccio per un frammento che non ha ancora raggiunto il raggio di apertura:
    /// se esiste un varco aperto entro minAngularSeparationDeg lungo la direzione di arrivo, punta lì;
    /// altrimenti punta al lato della sfera rivolto verso il frammento per un ingresso naturale senza curve a S.
    /// </summary>
    public void GetApproachIntakePose(Vector3 approachReferencePos, out Vector3 intakePos, out Vector3 intakeForward)
    {
        Vector3 corePos = CorePosition;
        float worldRadius = GetSphereWorldRadius();
        float minCos = Mathf.Cos(minAngularSeparationDeg * Mathf.Deg2Rad);

        Vector3 toApproach = approachReferencePos - corePos;
        Vector3 approachDir = toApproach.sqrMagnitude > 0.0001f ? toApproach.normalized : GetIntakeForward();

        int bestIdx = -1;
        float bestDot = -2f;
        for (int i = 0; i < MaxApertures; i++)
        {
            ApertureChannel ch = _apertures[i];
            if (!IsChannelOpenOrOpening(ch)) continue;

            float d = Vector3.Dot(approachDir, ch.worldDirection);
            if (d > bestDot)
            {
                bestDot = d;
                bestIdx = i;
            }
        }

        if (bestIdx >= 0 && bestDot >= minCos)
        {
            intakeForward = _apertures[bestIdx].worldDirection;
            intakePos = corePos + (intakeForward * worldRadius);
            return;
        }

        intakeForward = approachDir;
        intakePos = corePos + (approachDir * worldRadius);
    }

    /// <summary>
    /// Compatibilità legacy: assegna/riusa un canale per la posizione indicata e restituisce il punto sulla superficie.
    /// </summary>
    public Vector3 NotifyShardApproaching(IridiumShard shard, Vector3 shardPos)
    {
        int channelIndex = AssignOrReuseApertureChannel(shardPos);
        return GetApertureSurfacePosition(channelIndex);
    }

    /// <summary>
    /// Notifica che un frammento ha varcato uno specifico foro ed è entrato nel nucleo.
    /// </summary>
    public void NotifyShardEntered(int channelIndex)
    {
        if (channelIndex >= 0 && channelIndex < MaxApertures)
        {
            KeepApertureAlive(channelIndex);
        }
        else
        {
            int fallbackIdx = GetFirstActiveChannelIndex();
            if (fallbackIdx >= 0) KeepApertureAlive(fallbackIdx);
        }
    }

    /// <summary>
    /// Compatibilità legacy: rinnova il grace timer sul primo varco attivo.
    /// </summary>
    public void NotifyShardEntered(IridiumShard shard, Vector3 entryPoint)
    {
        NotifyShardEntered(-1);
    }

    /// <summary>
    /// Attiva un micro-lampo sul nucleo centrale viola e, in modo mirato, sulla sola iride d'ingresso.
    /// </summary>
    public void TriggerCoreAbsorptionFlash(int channelIndex = -1)
    {
        _coreFlashIntensity = 1.0f;
        if (coreRenderer != null && _coreMpb != null)
        {
            coreRenderer.GetPropertyBlock(_coreMpb);
            _coreMpb.SetFloat(AbsorptionFlashProp, _coreFlashIntensity);
            coreRenderer.SetPropertyBlock(_coreMpb);
        }

        int targetIdx = channelIndex;
        if (targetIdx < 0 || targetIdx >= MaxApertures)
        {
            targetIdx = GetFirstActiveChannelIndex();
        }
        if (targetIdx >= 0 && _apertures[targetIdx] != null)
        {
            _apertures[targetIdx].flashIntensity = 1.0f;
        }
    }

    /// <summary>
    /// Restituisce la posizione globale del punto d'ingresso dei frammenti:
    /// - Se il varco è aperto, restituisce esattamente la posizione del varco sulla superficie.
    /// - Altrimenti restituisce il punto di intake/nucleo.
    /// </summary>
    public Vector3 GetIntakePosition()
    {
        if (HasActiveAperture)
        {
            return GetApertureSurfacePosition();
        }
        if (intakePoint != null && intakePoint != transform)
        {
            return intakePoint.position;
        }
        return CorePosition;
    }

    /// <summary>
    /// Restituisce la direzione frontale o radiale verso lo spazio della bocca del deposito:
    /// - Se il varco è aperto, restituisce la normale uscente del varco.
    /// - Altrimenti restituisce la direzione radiale uscente dal centro del pianeta.
    /// </summary>
    public Vector3 GetIntakeForward()
    {
        if (HasActiveAperture)
        {
            return GetApertureWorldDirection();
        }
        if (intakePoint != null && intakePoint != transform)
        {
            return intakePoint.forward;
        }

        Vector3 intakePos = CorePosition;
        Vector3 planetPos = Vector3.zero;
        if (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.planetTarget != null)
        {
            planetPos = PlanetOrbitCamera.Instance.planetTarget.position;
        }

        Vector3 radialOutward = (intakePos - planetPos).normalized;
        return radialOutward != Vector3.zero ? radialOutward : transform.forward;
    }

    /// <summary>
    /// Riceve un frammento d'iridio nel deposito:
    /// - Incrementa lo stoccaggio locale (senza superare maxCapacity).
    /// - Trasferisce la risorsa al bilancio permanente tramite GameManager.Instance.AddPureIridium(amount).
    /// - Aggiorna testi o proprietà shader connesse.
    /// - VINCOLO: Nessun rimbalzo di scala (punch-scale) e nessun suono metallico/click.
    /// </summary>
    public void Deposit(int amount)
    {
        Deposit(amount, true);
    }

    /// <summary>
    /// Deposita iridio con opzione per silenziare il feedback a schermo (utile per flussi continui di frammenti).
    /// </summary>
    public void Deposit(int amount, bool showFeedback)
    {
        if (amount <= 0) return;

        currentStoredIridium = Mathf.Min(maxCapacity, currentStoredIridium + amount);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddPureIridium(amount);
        }

        UpdateVisuals();

        if (showFeedback && UIManager.Instance != null)
        {
            UIManager.Instance.ShowPureIridiumFeedback(amount);
        }

        OnIridiumDeposited?.Invoke(currentStoredIridium, maxCapacity);
    }

    /// <summary>
    /// Aggiorna il testo a video o il parametro shader del serbatoio se collegati.
    /// </summary>
    public void UpdateVisuals()
    {
        if (capacityText != null)
        {
            int effCap = GetEffectiveMaxCapacity();
            int displayStored = useGlobalPureIridiumForFill && GameManager.Instance != null
                ? Mathf.Min(effCap, (int)System.Math.Min(effCap, GameManager.Instance.PureIridium.ToDouble()))
                : currentStoredIridium;
            capacityText.text = $"{displayStored} / {effCap}";
        }

        if (vaultRenderer != null && !string.IsNullOrEmpty(shaderFillProperty))
        {
            if (vaultRenderer.material.HasProperty(shaderFillProperty))
            {
                vaultRenderer.material.SetFloat(shaderFillProperty, FillRatio);
            }
        }
    }

    private void EnsureClickCollider()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        MeshCollider mc = GetComponent<MeshCollider>();

        if (mc != null)
        {
            Mesh meshToAssign = _generatedTiledMesh != null ? _generatedTiledMesh : (mf != null ? mf.sharedMesh : null);
            if (meshToAssign != null && mc.sharedMesh != meshToAssign)
            {
                mc.sharedMesh = meshToAssign;
            }

            if (mc.sharedMesh != null)
            {
                mc.enabled = true;
                return;
            }
        }

        Collider existingCol = GetComponent<Collider>();
        if (existingCol != null && !(existingCol is MeshCollider))
        {
            existingCol.enabled = true;
            return;
        }

        SphereCollider sc = GetComponent<SphereCollider>();
        if (sc == null)
        {
            sc = gameObject.AddComponent<SphereCollider>();
        }
        sc.center = _cachedSphereCenterOS;
        sc.radius = _capturedBaseLocalRadius > 0.001f ? _capturedBaseLocalRadius : 0.5f;
        sc.enabled = true;
    }

    private void OnMouseDown()
    {
        _pointerDownOnVault = false;
        if (!_isVaultVisible || !_isVaultBuilt) return;
        if (Input.touchCount > 1 || IsPointerOverUI()) return;

        _pointerDownOnVault = true;
        _pointerDownPos = GetCurrentPointerPosition();
    }

    private void OnMouseUpAsButton()
    {
        if (!_pointerDownOnVault) return;
        _pointerDownOnVault = false;

        if (!_isVaultVisible || !_isVaultBuilt) return;
        if (Input.touchCount > 1 || IsPointerOverUI()) return;

        if (Vector2.Distance(_pointerDownPos, GetCurrentPointerPosition()) > clickMaxDragPixels) return;

        IridiumStatePanelUI.OpenIridiumPanel();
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.85f, 0.2f, 1f, 0.85f);
        Vector3 core = CorePosition;
        float r = GetSphereWorldRadius();
        Gizmos.DrawWireSphere(core, r);

        Gizmos.color = new Color(0.2f, 1f, 0.6f, 0.35f);
        Gizmos.DrawWireSphere(core, proximityTriggerDistance);

        if (Application.isPlaying)
        {
            Color[] gizmoCols = { Color.cyan, Color.magenta, Color.yellow, Color.green };
            for (int i = 0; i < MaxApertures; i++)
            {
                if (_apertures[i] != null && _apertures[i].currentRadius > 0.001f)
                {
                    Gizmos.color = gizmoCols[i % gizmoCols.Length];
                    Vector3 apCenter = core + (_apertures[i].worldDirection * r);
                    Gizmos.DrawSphere(apCenter, r * 0.25f);
                    Gizmos.DrawRay(apCenter, _apertures[i].worldDirection * (r * 2f));
                }
            }
        }
    }
}
