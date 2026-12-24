// --- File: _Scripts\UI\HolographicCelestialDot.cs ---
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using TMPro;
using System;
using System.Collections.Generic;

/// <summary>
/// Rappresenta un corpo celeste / destinazione di esplorazione spaziale sulla Mappa Olografica 3D.
/// Mostra in modo chiaro e immediato l'icona ufficiale del settore (Sprite), il cerchietto HUD di mira,
/// il nome della destinazione e lo stato/progresso delle scansioni (es. 1/3, COLONIZZATO, IN ARRIVO),
/// garantendo dimensioni costanti e leggibili a qualsiasi livello di zoom e fascia (Tier 1..4).
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public class HolographicCelestialDot : MonoBehaviour
{
    [Header("Dati Settore")]
    public SectorTargetSO sectorData;
    public SectorProgressSaveData progressData;
    public int currentScans;
    public bool isCompleted;

    [Header("Parametri Visivi & Colore Individuale")]
    [Header("Stile Tattico Olografico")]
    [Tooltip("Se true, adotta la palette Monocromatica Tattica Olografica (Ciano / Blu Elettrico) concordata.")]
    public bool useTacticalMonochrome = true;

    [Tooltip("Colore individuale della sfera celeste e del suo anello. Modificabile in tempo reale nell'Inspector!")]
    public Color sphereColor = new Color(0f, 0.92f, 1f, 1f);
    [SerializeField] private MeshRenderer dotRenderer;
    [SerializeField] private SphereCollider touchCollider;
    [SerializeField] private LineRenderer orbitCircleRing; // Piccolo anello circolare attorno all'astro

    [Header("1. Pallino Orbitale (Simile al Pianeta Centrale)")]
    [Tooltip("Sprite per il pallino sul piano dell'orbita (se null carica il cerchio pieno standard del pianeta centrale).")]
    public Sprite dotSprite;
    [Tooltip("Scala base del pallino sulla mappa orbitale.")]
    public float dotScale = 0.08f;
    [SerializeField] private SpriteRenderer dotSpriteRenderer;

    [Header("2. Segmento Verticale (Stelo)")]
    [Tooltip("Altezza base dello stelo verticale che sale dall'orbita verso l'icona.")]
    public float stemHeight = 0.90f;
    [Tooltip("Spessore del segmento verticale.")]
    public float stemWidth = 0.012f;
    [Tooltip("Colore del segmento verticale (se alpha > 0 usa questo colore, altrimenti eredita il colore della destinazione).")]
    public Color stemColor = new Color(0f, 0.88f, 1f, 0.65f);
    [SerializeField] private LineRenderer verticalStemLine;

    [Header("2b. Proiezione Verticale sul Piano Equatoriale")]
    [Tooltip("Se true, disegna una linea sottile di quota e un anellino sul piano y = 0 quando il corpo ha un offset verticale (mapHeightOffset).")]
    public bool showPlaneProjection = true;
    [Tooltip("Colore della linea di proiezione sul piano.")]
    public Color planeProjectionColor = new Color(0.28f, 0.82f, 0.96f, 0.30f);
    private LineRenderer _planeProjectionLine;
    private LineRenderer _planeProjectionRing;

    [Header("3. Icona Sospesa & Prefab")]
    [Tooltip("Prefab personalizzato dell'icona da istanziare in cima al segmento verticale (se null, usa lo SpriteRenderer standard).")]
    public GameObject customIconPrefab;
    [SerializeField] private Transform iconRootTransform;
    [SerializeField] private GameObject instantiatedCustomIcon;
    [SerializeField] private SpriteRenderer iconSpriteRenderer;
    [SerializeField] private SphereCollider iconTouchCollider;

    [Header("4. Targhetta Informativa HUD")]
    [Tooltip("Mostra la targhetta con nome e stato sempre visibile in idle (se false, compare solo alla selezione/click).")]
    public bool showIdleNameplate = false;
    [Tooltip("Prefab personalizzato per la targhetta informativa HUD (se null, usa la grafica procedurale).")]
    public GameObject customLabelPrefab;
    [SerializeField] private GameObject hudRootGo;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI statusBadgeText;
    [SerializeField] private Image badgeBgImage;

    [Header("Anello Indicatore HUD (Idle & Selezione)")]
    [Tooltip("Colore del cerchietto quando non è selezionato (ciano/grigio tenue olografico).")]
    public Color idleRingColor = new Color(0.70f, 0.85f, 0.95f, 0.60f);
    [Tooltip("Raggio del cerchietto attorno al corpo celeste.")]
    public float ringRadius = 0.16f;
    [Tooltip("Spessore ultra-fine del cerchietto di riconoscimento.")]
    public float ringWidth = 0.010f;
    [Tooltip("Moltiplicatore di scala per l'icona sprite interna.")]
    public float iconScaleMultiplier = 1.0f;
    [Tooltip("Moltiplicatore di scala per l'etichetta testuale HUD.")]
    public float labelScaleMultiplier = 1.0f;
    [Tooltip("Indica se una sonda è attualmente in viaggio verso questo corpo celeste.")]
    public bool hasActiveFlightIncoming = false;

    [Header("Cerchio Progresso Esplorazione & Colonizzazione")]
    [Tooltip("Colore del cerchio quando la destinazione è ignota (0 viaggi completati).")]
    public Color unknownRingColor = new Color(0.45f, 0.48f, 0.52f, 0.85f);
    [Tooltip("Colore dell'arco di progresso durante e al completamento dell'esplorazione.")]
    public Color explorationRingColor = new Color(0.12f, 0.95f, 0.45f, 1.0f);
    [Tooltip("Colore dell'arco di progresso durante e al completamento della colonizzazione.")]
    public Color colonizationRingColor = new Color(0.784f, 0.314f, 1.0f, 1.0f);
    [Tooltip("Durata (in secondi) dell'animazione fluida del riempimento quando il progresso avanza.")]
    public float ringProgressAnimDuration = 0.4f;

    [Header("Dimensione Costante su Schermo (Indipendente da Zoom)")]
    [Tooltip("Se true, l'anello, l'icona, il testo e l'area di tocco mantengono sempre la stessa dimensione a schermo indipendentemente dal livello di zoom.")]
    public bool keepConstantScreenSize = true;
    [Tooltip("Distanza focale di riferimento della telecamera (Tier 1 = 18).")]
    public float referenceDistance = 18f;

    [Header("Rotazione Spaziale sul Posto (Tier 5 & Anomalie)")]
    [Tooltip("Se abilitato, l'oggetto compie una rotazione continua sul posto nello spazio (senza traslazione orbitale).")]
    public bool enableSelfRotation = false;
    [Tooltip("Velocità di rotazione in gradi al secondo.")]
    public float selfRotationSpeed = 22f;
    [Tooltip("Asse 3D di rotazione per oggetti e prefab.")]
    public Vector3 selfRotationAxis = new Vector3(0.2f, 1f, 0.15f);

    [Header("Stato Animazione Selezione")]
    [HideInInspector] public float animStemLift = 0f;
    [HideInInspector] public float animHorizontalShift = 0f;

    public Color dotColor { get; private set; }
    public string astronomicalDistance { get; private set; }
    public HolographicOrbitRenderer parentOrbit { get; set; }
    public LineRenderer OrbitCircleRing => orbitCircleRing;

    public Vector3 IconWorldPosition => iconRootTransform != null 
        ? iconRootTransform.position 
        : (transform.position + (Vector3.up * (CurrentStemHeight + animStemLift)) + ((_targetCamera != null ? _targetCamera.transform.right : Vector3.right) * animHorizontalShift));
    public Vector3 DotWorldPosition => transform.position;
    public float CurrentStemHeight => stemHeight * _lastScaleFactor;

    private float _lastScaleFactor = 1f;
    private const float BASE_DOT_SCALE = 0.18f;
    private const float BASE_TOUCH_RADIUS = 1.4f;

    private SpriteRenderer _glowHaloRenderer;
    private Material _glowHaloMaterial;
    private GameObject _model3DRoot;
    private GameObject _instantiated3DModel;
    private GameObject _last3DPrefabRef;
    private SectorTargetSO.Holo3DFallbackKind _builtFallbackKind = SectorTargetSO.Holo3DFallbackKind.Auto;
    private SectorTargetSO.HoloMapVisualStyle _activeVisualStyle = SectorTargetSO.HoloMapVisualStyle.ReflectiveDot;
    private Color _resolvedBodyColor = Color.white;
    private int _cachedTier = 1;
    private int _cachedTierIndex = 0;
    private float _model3DRotationAngle = 0f;
    private float _lastAppliedGlowIntensity = -1f;
    private Color _lastAppliedCustomColor = Color.clear;
    private readonly List<Transform> _billboard3DChildren = new List<Transform>();

    public float CurrentScaledRadius => (keepConstantScreenSize && _lastScaleFactor > 0f) ? (ringRadius * _lastScaleFactor) : ringRadius;

    private MaterialPropertyBlock _propBlock;
    private static readonly int ColorPropId = Shader.PropertyToID("_TintColor");
    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

    private Camera _targetCamera;
    private bool _isSelected = false;
    private const int RING_SEGMENTS = 32;
    private readonly Vector3[] _ringPoints = new Vector3[RING_SEGMENTS];

    private Image _ringBaseImage;
    private Image _ringProgressImage;
    private int _displayStage = 0; // 0 = Esplorazione (Grigio->Verde), 1 = Colonizzazione (Verde->Viola), 2 = Colonia 100% (Viola)
    private int _targetStage = 0;
    private float _displayFill = 0f;
    private float _targetFill = 0f;
    private float _animStartFill = 0f;
    private float _animEndFill = 0f;
    private float _ringAnimTimer = 0f;
    private bool _isAnimatingRing = false;
    private bool _hasInitializedRingState = false;

    public void SyncProgress(SectorProgressSaveData progress, int scans, bool animate = true)
    {
        progressData = progress;
        currentScans = scans;
        isCompleted = (progress != null && progress.isCompleted) || (sectorData != null && scans >= sectorData.requiredScans);
        UpdateHUDLabels();
        UpdateRingProgressState(animate);
    }

    private void ComputeRingTargetState(out int stage, out float fill)
    {
        int reqScans = sectorData != null ? Mathf.Max(1, sectorData.requiredScans) : 1;
        int scans = Mathf.Max(0, currentScans);
        bool explored = (progressData != null && progressData.isCompleted) || scans >= reqScans;

        int reqColProbes = sectorData != null ? Mathf.Max(1, sectorData.GetEffectiveRequiredColonizationProbes()) : 1;
        int colProbes = progressData != null ? Mathf.Max(0, progressData.currentColonizationProbes) : 0;
        bool colonized = (progressData != null && progressData.isColonized) || (explored && colProbes >= reqColProbes);

        if (colonized)
        {
            stage = 2;
            fill = 1f;
        }
        else if (explored)
        {
            stage = 1;
            fill = Mathf.Clamp01((float)colProbes / reqColProbes);
        }
        else
        {
            stage = 0;
            fill = Mathf.Clamp01((float)scans / reqScans);
        }
    }

    private void GetStageColors(int stage, out Color baseCol, out Color progressCol)
    {
        if (stage >= 2)
        {
            baseCol = colonizationRingColor;
            progressCol = colonizationRingColor;
        }
        else if (stage == 1)
        {
            baseCol = explorationRingColor;
            progressCol = colonizationRingColor;
        }
        else
        {
            baseCol = unknownRingColor;
            progressCol = explorationRingColor;
        }
    }

    private void UpdateRingProgressState(bool animate)
    {
        ComputeRingTargetState(out int newStage, out float newFill);
        _targetStage = newStage;
        _targetFill = newFill;

        if (!animate || !_hasInitializedRingState || ringProgressAnimDuration <= 0.01f)
        {
            _displayStage = newStage;
            _displayFill = newFill;
            _isAnimatingRing = false;
            _hasInitializedRingState = true;
            ApplyRingVisuals();
            return;
        }

        if (newStage == _displayStage && Mathf.Approximately(newFill, _displayFill))
        {
            _isAnimatingRing = false;
            ApplyRingVisuals();
            return;
        }

        if (newStage < _displayStage || (newStage == _displayStage && newFill < _displayFill))
        {
            _displayStage = newStage;
            _displayFill = newFill;
            _isAnimatingRing = false;
            ApplyRingVisuals();
            return;
        }

        _animStartFill = _displayFill;
        _animEndFill = (newStage > _displayStage) ? 1f : newFill;
        _ringAnimTimer = 0f;
        _isAnimatingRing = true;
        ApplyRingVisuals();
    }

    private void ApplyRingVisuals()
    {
        if (_ringBaseImage == null && _ringProgressImage == null) return;

        GetStageColors(_displayStage, out Color baseCol, out Color progressCol);

        float pulse = 0f;
        bool pulseActive = hasActiveFlightIncoming;
        if (pulseActive)
        {
            pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.0f);
        }

        bool pulseProgressLayer = pulseActive && _displayFill > 0.001f;
        bool pulseBaseLayer = pulseActive && !pulseProgressLayer;

        if (_ringBaseImage != null)
        {
            Color effectiveBase = baseCol;
            if (pulseBaseLayer)
            {
                effectiveBase = Color.Lerp(baseCol * 0.65f, Color.Lerp(baseCol, Color.white, 0.45f), pulse);
                effectiveBase.a = Mathf.Lerp(0.55f, 1.0f, pulse);
            }
            _ringBaseImage.color = effectiveBase;
        }

        if (_ringProgressImage != null)
        {
            _ringProgressImage.fillAmount = Mathf.Clamp01(_displayFill);
            Color effectiveProg = progressCol;
            if (pulseProgressLayer)
            {
                effectiveProg = Color.Lerp(progressCol * 0.65f, Color.Lerp(progressCol, Color.white, 0.45f), pulse);
                effectiveProg.a = Mathf.Lerp(0.55f, 1.0f, pulse);
            }
            _ringProgressImage.color = effectiveProg;
            _ringProgressImage.enabled = _displayFill > 0.001f;
        }
    }

    // Palette neon astronomica ispirata a Space Engine per differenziare nettamente le orbite e i corpi celesti
    public static readonly Color[] SpaceEnginePalette = new Color[]
    {
        new Color(0.12f, 0.95f, 0.48f, 1.0f), // Verde Smeraldo / Lime Neon (#1FF27A) - prima orbita
        new Color(1.00f, 0.28f, 0.38f, 1.0f), // Rosso Corallo / Crimson Neon (#FF4761) - seconda orbita
        new Color(0.00f, 0.88f, 1.00f, 1.0f), // Ciano Elettrico / Turchese (#00E0FF) - terza orbita
        new Color(1.00f, 0.72f, 0.16f, 1.0f), // Oro Solare / Ambra Caldo (#FFB829)
        new Color(0.85f, 0.28f, 1.00f, 1.0f), // Magenta Cosmico / Viola Neon (#D947FF)
        new Color(0.25f, 0.60f, 1.00f, 1.0f), // Zaffiro Profondo (#4099FF)
        new Color(1.00f, 0.48f, 0.12f, 1.0f), // Arancio Fuoco (#FF7A1F)
        new Color(0.10f, 1.00f, 0.82f, 1.0f)  // Acquamarina Brillante (#1AFFD1)
    };

    public void Setup(SectorTargetSO data, SectorProgressSaveData progress, int scans, Material dotMaterial)
    {
        Setup(data, progress, scans, data != null ? data.tierDistanceLevel : 1, 0, 1, dotMaterial);
    }

    public void Setup(SectorTargetSO data, SectorProgressSaveData progress, int scans, int tier, int tierIndex, int totalInTier, Material dotMaterial)
    {
        sectorData = data;
        progressData = progress;
        currentScans = scans;
        isCompleted = (progress != null && progress.isCompleted) || (data != null && scans >= data.requiredScans);

        _cachedTier = tier;
        _cachedTierIndex = tierIndex;

        // Calcola il colore neon identificativo del corpo celeste
        sphereColor = DetermineColor(data, isCompleted, tier, tierIndex);
        dotColor = sphereColor;

        // Calcola la distanza astronomica scientifica reale formattata per la telemetria HUD
        astronomicalDistance = CalculateAstronomicalDistanceString(data, tier, tierIndex, totalInTier);

        // Configurazione rotazione assiale nello spazio profondo (attiva su tutti i Tier statici o se richiesta nel SO)
        bool shouldSelfRotate = (data == null)
            || data.enableSelfRotation
            || data.kinematicType == SectorTargetSO.OrbitKinematicType.Auto
            || data.kinematicType == SectorTargetSO.OrbitKinematicType.StationarySpaceObject;
        if (shouldSelfRotate)
        {
            enableSelfRotation = true;
            if (data != null && data.selfRotationSpeed > 0f)
            {
                selfRotationSpeed = data.selfRotationSpeed;
            }
            else
            {
                selfRotationSpeed = 14f + (tierIndex * 6f);
            }
        }

        // Configura il Collider per il tocco tattile sul pallino (hitbox generosa per Android/mobile)
        if (touchCollider == null) touchCollider = GetComponent<SphereCollider>();
        if (touchCollider != null)
        {
            touchCollider.isTrigger = true;
            touchCollider.center = Vector3.zero;
            touchCollider.radius = BASE_TOUCH_RADIUS;
        }

        // Rimuove qualsiasi mesh 3D residua per evitare sfere piene indesiderate
        var mf = GetComponent<MeshFilter>();
        if (mf != null) Destroy(mf);
        var mr = GetComponent<MeshRenderer>();
        if (mr != null) Destroy(mr);

        // 1. Configura il pallino pieno sulla mappa orbitale (simile al pianeta centrale)
        SetupMapDot();

        // 2. Configura il segmento verticale (stelo di connessione) e la proiezione sul piano equatoriale
        SetupVerticalStem();
        SetupPlaneProjection();

        // 3. Configura l'icona grafica (Sprite o Prefab) in cima allo stelo e l'eventuale targhetta
        SetupDestinationVisuals();

        // 4. Configura l'anello circolare di mira attorno all'icona
        SetupOrbitCircleRing();

        // Applica colore e stato idle, poi applica lo stile del punto orbitale (Emissivo / Riflettente / Modello 3D / Puntino Scuro)
        SetColor(sphereColor);
        ApplyOrbitalBodyStyle();
        ResetRingToIdle();
    }

    private void SetupMapDot()
    {
        if (dotSpriteRenderer == null)
        {
            Transform existing = transform.Find("MapDot");
            if (existing != null) dotSpriteRenderer = existing.GetComponent<SpriteRenderer>();

            if (dotSpriteRenderer == null)
            {
                GameObject dotGo = new GameObject("MapDot");
                dotGo.transform.SetParent(transform, false);
                dotSpriteRenderer = dotGo.AddComponent<SpriteRenderer>();
            }
        }

        if (dotSpriteRenderer != null)
        {
            dotSpriteRenderer.sprite = dotSprite != null ? dotSprite : HolographicMap3DController.CreateProceduralCircleSprite();

            Shader sShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sShader == null) sShader = Shader.Find("Sprites/Default");
            if (sShader != null && (dotSpriteRenderer.sharedMaterial == null || dotSpriteRenderer.sharedMaterial.shader != sShader))
            {
                dotSpriteRenderer.material = new Material(sShader);
            }
        }

        EnsureGlowHaloRenderer();
        EnsureModel3DRoot();
    }

    private void EnsureGlowHaloRenderer()
    {
        if (_glowHaloRenderer == null)
        {
            Transform existing = transform.Find("MapDotGlowHalo");
            if (existing != null) _glowHaloRenderer = existing.GetComponent<SpriteRenderer>();

            if (_glowHaloRenderer == null)
            {
                GameObject haloGo = new GameObject("MapDotGlowHalo");
                haloGo.transform.SetParent(transform, false);
                haloGo.transform.localPosition = Vector3.zero;
                _glowHaloRenderer = haloGo.AddComponent<SpriteRenderer>();
            }
        }

        if (_glowHaloRenderer != null)
        {
            _glowHaloRenderer.sprite = HolographicMap3DController.GetOrCreateSoftDotSprite();
            if (_glowHaloMaterial == null)
            {
                _glowHaloMaterial = CreateAdditiveMaterial(Color.white, 1.6f, HolographicMap3DController.GetOrCreateSoftDotTexture());
            }
            if (_glowHaloMaterial != null)
            {
                _glowHaloRenderer.sharedMaterial = _glowHaloMaterial;
            }
        }
    }

    private void EnsureModel3DRoot()
    {
        if (_model3DRoot == null)
        {
            Transform existing = transform.Find("Model3DRoot");
            if (existing != null) _model3DRoot = existing.gameObject;

            if (_model3DRoot == null)
            {
                _model3DRoot = new GameObject("Model3DRoot");
                _model3DRoot.transform.SetParent(transform, false);
                _model3DRoot.transform.localPosition = Vector3.zero;
            }
        }
    }

    private void ApplyOrbitalBodyStyle()
    {
        _activeVisualStyle = sectorData != null
            ? sectorData.ResolveMapVisualStyle()
            : SectorTargetSO.HoloMapVisualStyle.ReflectiveDot;

        _resolvedBodyColor = ResolveOrbitalBodyColor(sectorData, _activeVisualStyle, _cachedTier, _cachedTierIndex);

        if (dotSpriteRenderer != null)
        {
            Sprite defaultCircle = dotSprite != null ? dotSprite : HolographicMap3DController.CreateProceduralCircleSprite();

            if (_activeVisualStyle == SectorTargetSO.HoloMapVisualStyle.Model3D)
            {
                dotSpriteRenderer.enabled = false;
            }
            else if (_activeVisualStyle == SectorTargetSO.HoloMapVisualStyle.DarkMicroDot)
            {
                dotSpriteRenderer.enabled = true;
                dotSpriteRenderer.sprite = HolographicMap3DController.GetOrCreateSoftDotSprite();
                dotSpriteRenderer.color = _resolvedBodyColor;
            }
            else if (_activeVisualStyle == SectorTargetSO.HoloMapVisualStyle.EmissiveGlowDot)
            {
                dotSpriteRenderer.enabled = true;
                dotSpriteRenderer.sprite = defaultCircle;
                // Nucleo luminoso brillante dell'astro emittente
                dotSpriteRenderer.color = Color.Lerp(_resolvedBodyColor, Color.white, 0.35f);
            }
            else // ReflectiveDot
            {
                dotSpriteRenderer.enabled = true;
                dotSpriteRenderer.sprite = defaultCircle;
                // Colore nitido non-HDR (sotto la soglia Bloom)
                dotSpriteRenderer.color = new Color(
                    Mathf.Min(_resolvedBodyColor.r, 0.90f),
                    Mathf.Min(_resolvedBodyColor.g, 0.90f),
                    Mathf.Min(_resolvedBodyColor.b, 0.90f),
                    1.0f);
            }
        }

        if (_glowHaloRenderer != null)
        {
            bool showGlow = _activeVisualStyle == SectorTargetSO.HoloMapVisualStyle.EmissiveGlowDot;
            _glowHaloRenderer.gameObject.SetActive(showGlow);
            if (showGlow)
            {
                float glowMult = sectorData != null ? Mathf.Clamp(sectorData.emissiveGlowIntensity, 0.5f, 4.0f) : 1.6f;
                _lastAppliedGlowIntensity = glowMult;
                Color baseTint = new Color(_resolvedBodyColor.r, _resolvedBodyColor.g, _resolvedBodyColor.b, 0.95f);
                Color hdrTint = new Color(_resolvedBodyColor.r * glowMult, _resolvedBodyColor.g * glowMult, _resolvedBodyColor.b * glowMult, 0.95f);
                _glowHaloRenderer.color = Color.white;
                if (_glowHaloMaterial != null)
                {
                    bool isHoloAdditive = _glowHaloMaterial.shader != null && _glowHaloMaterial.shader.name == "Aetheris/HologramAdditive";
                    if (_glowHaloMaterial.HasProperty("_TintColor"))
                        _glowHaloMaterial.SetColor("_TintColor", isHoloAdditive ? baseTint : hdrTint);
                    if (_glowHaloMaterial.HasProperty("_Intensity"))
                        _glowHaloMaterial.SetFloat("_Intensity", glowMult);
                    if (_glowHaloMaterial.HasProperty("_BaseColor"))
                        _glowHaloMaterial.SetColor("_BaseColor", hdrTint);
                }
            }
        }

        _lastAppliedCustomColor = sectorData != null ? sectorData.customOrbitColor : Color.clear;

        EnsureModel3DRoot();
        if (_model3DRoot != null)
        {
            bool show3D = _activeVisualStyle == SectorTargetSO.HoloMapVisualStyle.Model3D;
            _model3DRoot.SetActive(show3D);
            if (show3D)
            {
                Rebuild3DModelIfNeeded();
            }
        }
    }

    private void Rebuild3DModelIfNeeded()
    {
        if (_model3DRoot == null) return;

        GameObject prefab = sectorData != null ? sectorData.custom3DModelPrefab : null;
        SectorTargetSO.Holo3DFallbackKind fallbackKind = sectorData != null
            ? sectorData.Resolve3DFallbackKind()
            : SectorTargetSO.Holo3DFallbackKind.Nebula;

        bool needsRebuild = _instantiated3DModel == null
            || _last3DPrefabRef != prefab
            || (prefab == null && _builtFallbackKind != fallbackKind);

        if (!needsRebuild) return;

        _billboard3DChildren.Clear();
        for (int i = _model3DRoot.transform.childCount - 1; i >= 0; i--)
        {
            Destroy(_model3DRoot.transform.GetChild(i).gameObject);
        }
        _instantiated3DModel = null;

        _last3DPrefabRef = prefab;
        _builtFallbackKind = fallbackKind;

        if (prefab != null)
        {
            // Istanzia mentre Model3DRoot è temporaneamente inattivo così eventuali script (es. PhotorealisticStar)
            // non modificano i sharedMaterial prima della clonazione e normalizzazione della scala
            bool rootWasActive = _model3DRoot.activeSelf;
            if (rootWasActive) _model3DRoot.SetActive(false);

            _instantiated3DModel = Instantiate(prefab, _model3DRoot.transform, false);
            _instantiated3DModel.transform.localPosition = Vector3.zero;

            // Evita che collider interni del prefab interferiscano col tocco del dot
            Collider[] cols = _instantiated3DModel.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++)
            {
                Destroy(cols[c]);
            }

            NormalizeInstantiatedPrefabScale(_instantiated3DModel);
            if (rootWasActive) _model3DRoot.SetActive(true);
        }
        else
        {
            _instantiated3DModel = BuildProcedural3DModel(fallbackKind, _resolvedBodyColor);
        }
    }

    private void NormalizeInstantiatedPrefabScale(GameObject modelInstance)
    {
        if (modelInstance == null || _model3DRoot == null) return;

        // Disattiva eventuali luci puntiformi interne ai prefab per non alterare l'illuminazione della mappa 3D
        Light[] internalLights = modelInstance.GetComponentsInChildren<Light>(true);
        for (int l = 0; l < internalLights.Length; l++)
        {
            if (internalLights[l] != null) internalLights[l].enabled = false;
        }

        BlackHoleVisualController bh = modelInstance.GetComponentInChildren<BlackHoleVisualController>(true);
        if (bh != null)
        {
            bh.overrideCamera = _targetCamera;
            bh.EnsureProceduralMeshes();
            bh.SyncMaterialProperties();

            Vector3 s = modelInstance.transform.localScale;
            float maxAxis = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
            float rawRadius = bh.GetBoundingRadius() * Mathf.Max(0.001f, maxAxis);
            if (rawRadius > 0.001f)
            {
                modelInstance.transform.localScale = s / rawRadius;
            }
            return;
        }

        PhotorealisticStar star = modelInstance.GetComponentInChildren<PhotorealisticStar>(true);
        if (star != null)
        {
            // Clona i materiali per evitare di sovrascrivere gli asset condivisi con il sole della scena principale
            Renderer[] starRenderers = modelInstance.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < starRenderers.Length; r++)
            {
                if (starRenderers[r] == null || starRenderers[r].sharedMaterial == null) continue;
                Material clonedMat = new Material(starRenderers[r].sharedMaterial);
                if (clonedMat.HasProperty("_PlanetOcclusionEnabled"))
                {
                    clonedMat.SetFloat("_PlanetOcclusionEnabled", 0f);
                }
                starRenderers[r].sharedMaterial = clonedMat;
            }

            Vector3 s = modelInstance.transform.localScale;
            float maxAxis = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
            float rawRadius = Mathf.Max(0.05f, star.StarRadius) * Mathf.Max(0.001f, maxAxis);
            modelInstance.transform.localScale = s / rawRadius;
            star.ApplyAllMaterialProperties();
            return;
        }

        HoloMapStarVisual holoStar = modelInstance.GetComponentInChildren<HoloMapStarVisual>(true);
        if (holoStar != null)
        {
            holoStar.overrideCamera = _targetCamera;
            holoStar.EnsureHierarchy();
            if (sectorData != null && sectorData.customOrbitColor.a > 0.05f)
            {
                holoStar.SetOverrideColor(sectorData.customOrbitColor);
            }
            else
            {
                holoStar.ApplyProperties();
            }

            if (holoStar.FlareBillboardTransform != null && !_billboard3DChildren.Contains(holoStar.FlareBillboardTransform))
            {
                _billboard3DChildren.Add(holoStar.FlareBillboardTransform);
            }

            Vector3 s = modelInstance.transform.localScale;
            float maxAxis = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
            float rawRadius = Mathf.Max(0.1f, holoStar.GetBoundingRadius()) * Mathf.Max(0.001f, maxAxis);
            modelInstance.transform.localScale = s / rawRadius;
            return;
        }

        // Normalizzazione generica basata sui MeshFilter attivi così ogni prefab parte da raggio ~1
        Vector3 prevRootScale = _model3DRoot.transform.localScale;
        _model3DRoot.transform.localScale = Vector3.one;
        MeshFilter[] mfs = modelInstance.GetComponentsInChildren<MeshFilter>(false);
        float maxExtent = 0f;
        Matrix4x4 rootInv = _model3DRoot.transform.worldToLocalMatrix;
        for (int i = 0; i < mfs.Length; i++)
        {
            if (mfs[i] == null || mfs[i].sharedMesh == null) continue;
            Bounds b = mfs[i].sharedMesh.bounds;
            Matrix4x4 localToRoot = rootInv * mfs[i].transform.localToWorldMatrix;
            Vector3 c = localToRoot.MultiplyPoint3x4(b.center);
            Vector3 ext = b.extents;
            Vector3 axisX = localToRoot.MultiplyVector(new Vector3(ext.x, 0f, 0f));
            Vector3 axisY = localToRoot.MultiplyVector(new Vector3(0f, ext.y, 0f));
            Vector3 axisZ = localToRoot.MultiplyVector(new Vector3(0f, 0f, ext.z));
            Vector3 worldExt = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z));
            float r = Mathf.Max((c + worldExt).magnitude, (c - worldExt).magnitude);
            if (r > maxExtent) maxExtent = r;
        }
        _model3DRoot.transform.localScale = prevRootScale;

        if (maxExtent > 0.001f)
        {
            modelInstance.transform.localScale /= maxExtent;
        }
    }

    private Color ResolveOrbitalBodyColor(SectorTargetSO data, SectorTargetSO.HoloMapVisualStyle style, int tier, int tierIndex)
    {
        if (style == SectorTargetSO.HoloMapVisualStyle.DarkMicroDot)
        {
            return new Color(0.48f, 0.50f, 0.54f, 0.85f);
        }

        if (data != null && data.customOrbitColor.a > 0.05f)
        {
            return data.customOrbitColor;
        }

        if (style == SectorTargetSO.HoloMapVisualStyle.EmissiveGlowDot)
        {
            if (data != null && data.celestialType == SectorCelestialType.RemoteStar)
            {
                Color[] starTints =
                {
                    new Color(1.00f, 0.88f, 0.56f, 1f), // Stella giallo-bianca calda
                    new Color(0.75f, 0.90f, 1.00f, 1f), // Stella bianco-azzurra
                    new Color(1.00f, 0.68f, 0.35f, 1f)  // Gigante arancio-ambra
                };
                return starTints[Mathf.Abs(tierIndex) % starTints.Length];
            }
            return new Color(0.82f, 0.96f, 1.00f, 1f);
        }

        if (style == SectorTargetSO.HoloMapVisualStyle.ReflectiveDot)
        {
            if (data != null && data.celestialType == SectorCelestialType.GasGiant)
            {
                return (tierIndex % 2 == 0)
                    ? new Color(0.86f, 0.72f, 0.48f, 1f) // Ocra gioviana
                    : new Color(0.48f, 0.78f, 0.90f, 1f); // Azzurro nettuniano
            }

            Color[] planetTints =
            {
                new Color(0.45f, 0.76f, 0.90f, 1f), // Azzurro oceanico/ghiacciato
                new Color(0.84f, 0.64f, 0.44f, 1f), // Ocra desertica
                new Color(0.76f, 0.80f, 0.86f, 1f), // Grigio-argento roccioso
                new Color(0.82f, 0.48f, 0.38f, 1f)  // Terracotta marziana
            };
            return planetTints[Mathf.Abs(tierIndex + tier) % planetTints.Length];
        }

        // Model3D fallback tints
        var kind = data != null ? data.Resolve3DFallbackKind() : SectorTargetSO.Holo3DFallbackKind.Nebula;
        switch (kind)
        {
            case SectorTargetSO.Holo3DFallbackKind.BlackHole:
                return new Color(1.00f, 0.56f, 0.20f, 1f);
            case SectorTargetSO.Holo3DFallbackKind.Star:
                return new Color(1.00f, 0.86f, 0.52f, 1f);
            case SectorTargetSO.Holo3DFallbackKind.RingedPlanet:
                return new Color(0.84f, 0.74f, 0.54f, 1f);
            case SectorTargetSO.Holo3DFallbackKind.SpiralGalaxy:
                return new Color(0.70f, 0.84f, 1.00f, 1f);
            case SectorTargetSO.Holo3DFallbackKind.GalaxyCluster:
                return new Color(0.84f, 0.88f, 1.00f, 1f);
            default: // Nebula
                return new Color(0.46f, 0.82f, 1.00f, 1f);
        }
    }

    private void SetupVerticalStem()
    {
        if (verticalStemLine == null)
        {
            Transform existing = transform.Find("VerticalStem");
            if (existing != null) verticalStemLine = existing.GetComponent<LineRenderer>();

            if (verticalStemLine == null)
            {
                GameObject stemGo = new GameObject("VerticalStem");
                stemGo.transform.SetParent(transform, false);
                verticalStemLine = stemGo.AddComponent<LineRenderer>();
            }
        }

        if (verticalStemLine != null)
        {
            verticalStemLine.useWorldSpace = true;
            verticalStemLine.positionCount = 2;
            verticalStemLine.startWidth = stemWidth;
            verticalStemLine.endWidth = stemWidth * 2f;
            verticalStemLine.alignment = LineAlignment.View;

            Shader sShader = Shader.Find("Aetheris/HologramAdditive");
            if (sShader == null) sShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (sShader == null) sShader = Shader.Find("Sprites/Default");
            if (sShader != null)
            {
                verticalStemLine.material = new Material(sShader);
            }

            ApplyVerticalStemColors(sphereColor);
        }
    }

    private void ApplyVerticalStemColors(Color fallbackColor)
    {
        if (verticalStemLine == null) return;
        Color baseCol = stemColor.a > 0.05f ? stemColor : fallbackColor;
        // Evita RGB tutti a 0 (che in HologramAdditive attiverebbero il fallback bianco) e sfuma alpha 0 -> 1 dal basso verso l'alto
        float r = Mathf.Max(0.02f, baseCol.r);
        float g = Mathf.Max(0.02f, baseCol.g);
        float b = Mathf.Max(0.02f, baseCol.b);
        verticalStemLine.startColor = new Color(r, g, b, 0f);
        verticalStemLine.endColor = new Color(r, g, b, 1f);
    }

    private void SetupPlaneProjection()
    {
        Shader sShader = Shader.Find("Aetheris/HologramAdditive");
        if (sShader == null) sShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (sShader == null) sShader = Shader.Find("Sprites/Default");

        if (_planeProjectionLine == null)
        {
            Transform existing = transform.Find("PlaneProjectionLine");
            if (existing != null) _planeProjectionLine = existing.GetComponent<LineRenderer>();
            if (_planeProjectionLine == null)
            {
                GameObject lineGo = new GameObject("PlaneProjectionLine");
                lineGo.transform.SetParent(transform, false);
                _planeProjectionLine = lineGo.AddComponent<LineRenderer>();
            }
        }

        if (_planeProjectionLine != null)
        {
            _planeProjectionLine.useWorldSpace = true;
            _planeProjectionLine.positionCount = 2;
            _planeProjectionLine.alignment = LineAlignment.View;
            if (sShader != null) _planeProjectionLine.material = new Material(sShader);
            _planeProjectionLine.enabled = false;
        }

        if (_planeProjectionRing == null)
        {
            Transform existingRing = transform.Find("PlaneProjectionRing");
            if (existingRing != null) _planeProjectionRing = existingRing.GetComponent<LineRenderer>();
            if (_planeProjectionRing == null)
            {
                GameObject ringGo = new GameObject("PlaneProjectionRing");
                ringGo.transform.SetParent(transform, false);
                _planeProjectionRing = ringGo.AddComponent<LineRenderer>();
            }
        }

        if (_planeProjectionRing != null)
        {
            const int SEGS = 24;
            _planeProjectionRing.useWorldSpace = false;
            _planeProjectionRing.loop = true;
            _planeProjectionRing.positionCount = SEGS;
            _planeProjectionRing.alignment = LineAlignment.View;
            if (sShader != null) _planeProjectionRing.material = new Material(sShader);
            Vector3[] pts = new Vector3[SEGS];
            for (int i = 0; i < SEGS; i++)
            {
                float a = (i / (float)SEGS) * Mathf.PI * 2f;
                pts[i] = new Vector3(Mathf.Cos(a) * 0.11f, 0f, Mathf.Sin(a) * 0.11f);
            }
            _planeProjectionRing.SetPositions(pts);
            _planeProjectionRing.enabled = false;
        }
    }

    private void SetupDestinationVisuals()
    {
        // 1. Contenitore dell'icona in cima allo stelo (creato direttamente con tutti i componenti UI per evitare conversioni/distruzioni)
        Transform existing = transform.Find("DestinationIconRoot");
        if (existing == null)
        {
            GameObject rootGo = new GameObject("DestinationIconRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
            rootGo.transform.SetParent(transform, false);
            iconRootTransform = rootGo.transform;
        }
        else
        {
            iconRootTransform = existing;
            if (iconRootTransform.GetComponent<Canvas>() == null)
            {
                iconRootTransform.gameObject.AddComponent<Canvas>();
            }
            if (iconRootTransform.GetComponent<CanvasGroup>() == null)
            {
                iconRootTransform.gameObject.AddComponent<CanvasGroup>();
            }
            if (iconRootTransform.GetComponent<GraphicRaycaster>() == null)
            {
                iconRootTransform.gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        // Hitbox dedicata per l'icona in cima allo stelo direttamente sul gameObject per invarianza di scala
        if (iconTouchCollider == null)
        {
            SphereCollider[] colliders = GetComponents<SphereCollider>();
            if (colliders.Length > 1) iconTouchCollider = colliders[1];
            else iconTouchCollider = gameObject.AddComponent<SphereCollider>();
            iconTouchCollider.isTrigger = true;
        }

        Sprite destSprite = GetDestinationSprite();

        // 2. Se è configurato un Prefab personalizzato per l'icona
        if (customIconPrefab != null)
        {
            try
            {
                if (iconSpriteRenderer != null && iconSpriteRenderer.gameObject != null)
                {
                    iconSpriteRenderer.gameObject.SetActive(false);
                }
            }
            catch (Exception)
            {
                iconSpriteRenderer = null;
            }

            // Se il prefab è un componente UI (contiene RectTransform / CanvasRenderer):
            // è FONDAMENTALE che DestinationIconRoot possieda un Canvas WorldSpace configurato
            bool isUIPrefab = customIconPrefab.GetComponent<RectTransform>() != null;
            Canvas iconCanvas = iconRootTransform.GetComponent<Canvas>();
            if (iconCanvas != null)
            {
                iconCanvas.enabled = isUIPrefab;
                if (isUIPrefab)
                {
                    iconCanvas.renderMode = RenderMode.WorldSpace;
                    iconCanvas.overrideSorting = true;
                    iconCanvas.sortingOrder = 50;
                    if (_targetCamera != null) iconCanvas.worldCamera = _targetCamera;
                }
            }

            CanvasGroup cg = iconRootTransform.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
            }

            if (instantiatedCustomIcon == null || instantiatedCustomIcon.name != customIconPrefab.name)
            {
                if (instantiatedCustomIcon != null) Destroy(instantiatedCustomIcon);
                instantiatedCustomIcon = Instantiate(customIconPrefab, iconRootTransform, false);
                instantiatedCustomIcon.name = customIconPrefab.name;
            }

            if (instantiatedCustomIcon != null)
            {
                instantiatedCustomIcon.SetActive(true);

                // Ripristina coordinate locali centrate (azzerando eventuali offset del prefab originale)
                RectTransform childRt = instantiatedCustomIcon.GetComponent<RectTransform>();
                RectTransform rootRt = iconRootTransform.GetComponent<RectTransform>();
                if (childRt != null)
                {
                    childRt.anchoredPosition = Vector2.zero;
                    childRt.localPosition = Vector3.zero;
                    childRt.localRotation = Quaternion.identity;
                    float pw = childRt.sizeDelta.x > 10f ? childRt.sizeDelta.x : 130f;
                    float ph = childRt.sizeDelta.y > 10f ? childRt.sizeDelta.y : 130f;
                    if (rootRt != null)
                    {
                        rootRt.sizeDelta = new Vector2(pw, ph);
                    }
                }

                // Cerca in modo mirato l'Image dell'icona (es. 'Icon_Img', 'Icon', 'Symbol') evitando di sovrascrivere lo sfondo
                Image[] allImages = instantiatedCustomIcon.GetComponentsInChildren<Image>(true);
                Image targetIconImg = null;
                Image ringImg = null;
                Image progressRingImg = null;
                for (int j = 0; j < allImages.Length; j++)
                {
                    string n = allImages[j].gameObject.name.ToLowerInvariant();
                    if (n.Contains("ringprogress"))
                    {
                        progressRingImg = allImages[j];
                    }
                    else if (n.Contains("icon") || n.Contains("symbol") || n.Contains("dest") || n.Contains("target") || n.Contains("astro"))
                    {
                        targetIconImg = allImages[j];
                    }
                    else if (n.Contains("ring") || n.Contains("border") || n.Contains("circle") || n.Contains("cerchio"))
                    {
                        ringImg = allImages[j];
                    }
                }

                // Fallback di sicurezza: se non trova un GameObject chiamato "Icon", prende il primo che non sia Background o Root trasparente
                if (targetIconImg == null && allImages.Length > 1)
                {
                    for (int j = 0; j < allImages.Length; j++)
                    {
                        string n = allImages[j].gameObject.name.ToLowerInvariant();
                        if (!n.Contains("back") && !n.Contains("ring") && allImages[j].gameObject != instantiatedCustomIcon)
                        {
                            targetIconImg = allImages[j];
                            break;
                        }
                    }
                }
                if (targetIconImg == null && allImages.Length > 0)
                {
                    targetIconImg = allImages[0];
                }

                if (targetIconImg != null)
                {
                    if (destSprite != null) targetIconImg.sprite = destSprite;
                    Color cCol = targetIconImg.color;
                    if (cCol.a < 0.1f) cCol.a = 1f;
                    targetIconImg.color = isCompleted ? new Color(0.20f, 1f, 0.70f, 1f) : cCol;
                    targetIconImg.gameObject.SetActive(true);
                }

                if (ringImg != null)
                {
                    ThemedUIElement ringTheme = ringImg.GetComponent<ThemedUIElement>();
                    if (ringTheme != null)
                    {
                        Destroy(ringTheme);
                    }

                    ringImg.type = Image.Type.Simple;
                    _ringBaseImage = ringImg;

                    if (progressRingImg == null && ringImg.transform.parent != null)
                    {
                        Transform existingProg = ringImg.transform.parent.Find("RingProgress");
                        if (existingProg != null) progressRingImg = existingProg.GetComponent<Image>();
                    }

                    if (progressRingImg == null)
                    {
                        GameObject progGo = Instantiate(ringImg.gameObject, ringImg.transform.parent, false);
                        progGo.name = "RingProgress";
                        progGo.transform.SetSiblingIndex(ringImg.transform.GetSiblingIndex() + 1);
                        ThemedUIElement progTheme = progGo.GetComponent<ThemedUIElement>();
                        if (progTheme != null) Destroy(progTheme);
                        progressRingImg = progGo.GetComponent<Image>();
                    }

                    if (progressRingImg != null)
                    {
                        progressRingImg.raycastTarget = false;
                        progressRingImg.type = Image.Type.Filled;
                        progressRingImg.fillMethod = Image.FillMethod.Radial360;
                        progressRingImg.fillOrigin = (int)Image.Origin360.Bottom;
                        progressRingImg.fillClockwise = false;
                        _ringProgressImage = progressRingImg;
                    }

                    UpdateRingProgressState(animate: false);
                }
                else
                {
                    _ringBaseImage = null;
                    _ringProgressImage = null;
                }

                var sr = instantiatedCustomIcon.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null) sr.sprite = destSprite;

                var tmp = instantiatedCustomIcon.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null && sectorData != null) tmp.text = sectorData.targetName;

                Button[] btns = instantiatedCustomIcon.GetComponentsInChildren<Button>(true);
                for (int b = 0; b < btns.Length; b++)
                {
                    Button btn = btns[b];
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(() =>
                        {
                            if (HolographicMap3DController.Instance != null)
                            {
                                HolographicMap3DController.Instance.HandleDotTapped(this);
                            }
                        });
                    }
                }
            }
        }
        else
        {
            _ringBaseImage = null;
            _ringProgressImage = null;
            if (instantiatedCustomIcon != null)
            {
                Destroy(instantiatedCustomIcon);
                instantiatedCustomIcon = null;
            }

            Canvas c = iconRootTransform != null ? iconRootTransform.GetComponent<Canvas>() : null;
            if (c != null) c.enabled = false;

            try
            {
                if (iconSpriteRenderer == null && iconRootTransform != null)
                {
                    Transform existingIcon = iconRootTransform.Find("DestinationIcon");
                    if (existingIcon != null) iconSpriteRenderer = existingIcon.GetComponent<SpriteRenderer>();

                    if (iconSpriteRenderer == null)
                    {
                        GameObject iconGo = new GameObject("DestinationIcon");
                        iconGo.transform.SetParent(iconRootTransform, false);
                        iconSpriteRenderer = iconGo.AddComponent<SpriteRenderer>();
                    }
                }

                if (iconSpriteRenderer != null)
                {
                    iconSpriteRenderer.gameObject.SetActive(true);
                    iconSpriteRenderer.sprite = destSprite;
                    iconSpriteRenderer.color = isCompleted 
                        ? new Color(0.20f, 1f, 0.70f, 1f) 
                        : new Color(0.85f, 0.96f, 1f, 0.95f);

                    Shader sShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    if (sShader == null) sShader = Shader.Find("Sprites/Default");
                    if (sShader != null)
                    {
                        iconSpriteRenderer.material = new Material(sShader);
                    }
                }
            }
            catch (Exception)
            {
                iconSpriteRenderer = null;
            }
        }

        // 3. Badge/targhetta informativa HUD (Custom Prefab o Procedurale)
        if (customLabelPrefab != null)
        {
            if (hudRootGo == null || hudRootGo.name != customLabelPrefab.name)
            {
                if (hudRootGo != null) Destroy(hudRootGo);
                hudRootGo = Instantiate(customLabelPrefab, transform, false);
                hudRootGo.name = customLabelPrefab.name;
            }

            Canvas c = hudRootGo.GetComponent<Canvas>();
            if (c == null) c = hudRootGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.overrideSorting = true;
            c.sortingOrder = 200; // Superiore alle icone (50) per visibilità garantita in primo piano assoluto
            if (_targetCamera != null) c.worldCamera = _targetCamera;

            CanvasGroup cg = hudRootGo.GetComponent<CanvasGroup>();
            if (cg != null) cg.blocksRaycasts = false;

            var texts = hudRootGo.GetComponentsInChildren<TextMeshProUGUI>(true);
            titleText = null;
            statusBadgeText = null;
            for (int i = 0; i < texts.Length; i++)
            {
                string n = texts[i].gameObject.name.ToLowerInvariant();
                if (n.Contains("name") || n.Contains("title") || n.Contains("nome"))
                {
                    titleText = texts[i];
                }
                else if (n.Contains("sub") || n.Contains("badge") || n.Contains("desc") || n.Contains("stato"))
                {
                    statusBadgeText = texts[i];
                }
            }
            if (titleText == null && texts.Length > 0) titleText = texts[0];
            if (statusBadgeText == null && texts.Length > 1) statusBadgeText = texts[1];

            badgeBgImage = hudRootGo.GetComponentInChildren<Image>(true);

            Image[] allImgs = hudRootGo.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < allImgs.Length; i++)
            {
                string n = allImgs[i].gameObject.name.ToLowerInvariant();
                if (n.Contains("type") || n.Contains("icon") || n.Contains("tipo"))
                {
                    if (destSprite != null) allImgs[i].sprite = destSprite;
                }
            }

            Button[] lblBtns = hudRootGo.GetComponentsInChildren<Button>(true);
            for (int b = 0; b < lblBtns.Length; b++)
            {
                Button btn = lblBtns[b];
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        if (HolographicMap3DController.Instance != null)
                        {
                            HolographicMap3DController.Instance.HandleDotTapped(this);
                        }
                    });
                }
            }
        }
        else if (hudRootGo == null)
        {
            Transform existingHud = transform.Find("DestinationHUD");
            if (existingHud != null) hudRootGo = existingHud.gameObject;

            if (hudRootGo == null)
            {
                hudRootGo = new GameObject("DestinationHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
                hudRootGo.transform.SetParent(transform, false);
                Canvas c = hudRootGo.GetComponent<Canvas>();
                c.renderMode = RenderMode.WorldSpace;
                c.sortingOrder = 200; // Superiore alle icone (50) per visibilità garantita in primo piano assoluto

                // Non blocca i Physics Raycast
                CanvasGroup cg = hudRootGo.GetComponent<CanvasGroup>();
                if (cg != null) cg.blocksRaycasts = false;

                RectTransform hudRt = hudRootGo.GetComponent<RectTransform>();
                hudRt.sizeDelta = new Vector2(104f, 22f);
                hudRt.pivot = new Vector2(0.5f, 1f);

                // Sfondo pill semitrasparente scuro per leggibilità garantita su qualsiasi sfondo
                GameObject bgGo = new GameObject("PillBackground", typeof(RectTransform), typeof(Image));
                bgGo.transform.SetParent(hudRootGo.transform, false);
                RectTransform bgRt = bgGo.GetComponent<RectTransform>();
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.sizeDelta = Vector2.zero;
                badgeBgImage = bgGo.GetComponent<Image>();
                badgeBgImage.color = new Color(0.015f, 0.05f, 0.12f, 0.88f);
                badgeBgImage.raycastTarget = false;

                // Titolo (Nome Destinazione)
                GameObject titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
                titleGo.transform.SetParent(hudRootGo.transform, false);
                RectTransform tRt = titleGo.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0.46f);
                tRt.anchorMax = new Vector2(1f, 0.96f);
                tRt.offsetMin = new Vector2(3f, 0f);
                tRt.offsetMax = new Vector2(-3f, 0f);
                titleText = titleGo.GetComponent<TextMeshProUGUI>();
                titleText.fontSize = 7.2f;
                titleText.fontStyle = FontStyles.Bold;
                titleText.alignment = TextAlignmentOptions.Center;
                titleText.color = Color.white;
                titleText.textWrappingMode = TextWrappingModes.NoWrap;
                titleText.overflowMode = TextOverflowModes.Ellipsis;
                titleText.raycastTarget = false;

                // Badge Progresso Scansione / Stato
                GameObject badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(TextMeshProUGUI));
                badgeGo.transform.SetParent(hudRootGo.transform, false);
                RectTransform bRt = badgeGo.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0f, 0.04f);
                bRt.anchorMax = new Vector2(1f, 0.46f);
                bRt.offsetMin = new Vector2(3f, 0f);
                bRt.offsetMax = new Vector2(-3f, 0f);
                statusBadgeText = badgeGo.GetComponent<TextMeshProUGUI>();
                statusBadgeText.fontSize = 5.8f;
                statusBadgeText.fontStyle = FontStyles.Bold;
                statusBadgeText.alignment = TextAlignmentOptions.Center;
                statusBadgeText.raycastTarget = false;
            }
            else
            {
                var texts = hudRootGo.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (texts.Length > 0) titleText = texts[0];
                if (texts.Length > 1) statusBadgeText = texts[1];
                badgeBgImage = hudRootGo.GetComponentInChildren<Image>(true);
            }
        }

        if (hudRootGo != null)
        {
            hudRootGo.SetActive(showIdleNameplate);
        }

        UpdateHUDLabels();
    }

    private Sprite GetDestinationSprite()
    {
        if (sectorData != null && sectorData.icon != null)
        {
            return sectorData.icon;
        }

        // Fallback di riserva
        Sprite s = Resources.Load<Sprite>("Icons/satellite")
                ?? Resources.Load<Sprite>("Icons/geology")
                ?? Resources.Load<Sprite>("Icons/atomic")
                ?? Resources.Load<Sprite>("satellite");

        if (s == null)
        {
            s = HolographicMap3DController.CreateProceduralCircleSprite();
        }
        return s;
    }

    private string CalculateAstronomicalDistanceString(SectorTargetSO data, int tier, int tierIndex, int totalInTier)
    {
        if (data != null && data.distanceLightYears > 0.005f)
        {
            return $"{data.distanceLightYears:F2} A.L.";
        }

        float normalizedStep = totalInTier > 1 ? (float)tierIndex / (totalInTier - 1) : 0.5f;
        float fallbackLy;
        switch (tier)
        {
            case 1: fallbackLy = Mathf.Lerp(0.50f, 1.00f, normalizedStep); break;
            case 2: fallbackLy = Mathf.Lerp(2.00f, 4.00f, normalizedStep); break;
            case 3: fallbackLy = Mathf.Lerp(5.00f, 8.00f, normalizedStep); break;
            case 4: fallbackLy = Mathf.Lerp(9.00f, 11.20f, normalizedStep); break;
            default: fallbackLy = Mathf.Lerp(12.50f, 35.00f, normalizedStep); break;
        }
        return $"{fallbackLy:F2} A.L.";
    }

    public void UpdateHUDLabels()
    {
        if (sectorData == null) return;

        if (titleText != null)
        {
            titleText.text = sectorData.targetName;
        }

        if (statusBadgeText != null)
        {
            string distPrefix = !string.IsNullOrEmpty(astronomicalDistance)
                ? $"<color=#00E5FF>{astronomicalDistance}</color>  "
                : "";

            if (hasActiveFlightIncoming)
            {
                statusBadgeText.text = $"{distPrefix}<color=#FFB829>▲ IN VOLO</color>";
            }
            else if (isCompleted)
            {
                statusBadgeText.text = $"{distPrefix}<color=#20FF9D>● 100%</color>";
            }
            else if (currentScans > 0)
            {
                statusBadgeText.text = $"{distPrefix}<color=#00FFB8>● {currentScans}/{sectorData.requiredScans}</color>";
            }
            else
            {
                statusBadgeText.text = $"{distPrefix}<color=#84A4BD>○ INESPLORATO</color>";
            }
        }
    }

    /// <summary>
    /// Imposta il colore del mirino e dell'orbita kepleriana.
    /// Invocabile a runtime per cambiare il colore individualmente di ciascuna destinazione.
    /// </summary>
    public void SetColor(Color col)
    {
        sphereColor = col;
        dotColor = col;

        if (dotSpriteRenderer != null && _activeVisualStyle != SectorTargetSO.HoloMapVisualStyle.DarkMicroDot && _activeVisualStyle != SectorTargetSO.HoloMapVisualStyle.Model3D)
        {
            dotSpriteRenderer.color = _resolvedBodyColor.a > 0.05f ? _resolvedBodyColor : col;
        }

        if (verticalStemLine != null && stemColor.a <= 0.05f)
        {
            ApplyVerticalStemColors(col);
        }

        if (parentOrbit != null && !parentOrbit.lockOrbitColor)
        {
            parentOrbit.SetOrbitColor(col);
        }

        if (_isSelected)
        {
            SetRingColor(col);
        }
        else
        {
            ResetRingToIdle();
        }
    }

    /// <summary>
    /// Assegna dinamicamente un prefab personalizzato per l'icona e aggiorna la grafica.
    /// </summary>
    public void SetCustomIconPrefab(GameObject prefab)
    {
        if (customIconPrefab != prefab || instantiatedCustomIcon == null)
        {
            customIconPrefab = prefab;
            if (instantiatedCustomIcon != null)
            {
                Destroy(instantiatedCustomIcon);
                instantiatedCustomIcon = null;
            }
            SetupDestinationVisuals();
        }
    }

    /// <summary>
    /// Riapplica i parametri visivi correnti (scala pallino, stelo, icona).
    /// </summary>
    public void RefreshVisuals()
    {
        if (dotSpriteRenderer != null)
        {
            if (dotSprite != null) dotSpriteRenderer.sprite = dotSprite;
            dotSpriteRenderer.color = sphereColor;
        }

        if (verticalStemLine != null)
        {
            ApplyVerticalStemColors(sphereColor);
            verticalStemLine.startWidth = stemWidth;
            verticalStemLine.endWidth = stemWidth * 2f;
        }

        if (hudRootGo != null)
        {
            hudRootGo.SetActive(showIdleNameplate);
        }

        SetupMapDot();
        ApplyOrbitalBodyStyle();
        SetupDestinationVisuals();
        UpdateRingBillboard();
    }

    private void SetupOrbitCircleRing()
    {
        Transform parentT = iconRootTransform != null ? iconRootTransform : transform;
        if (orbitCircleRing == null)
        {
            Transform existing = parentT.Find("DotRing");
            if (existing != null) orbitCircleRing = existing.GetComponent<LineRenderer>();

            if (orbitCircleRing == null)
            {
                GameObject ringGo = new GameObject("DotRing");
                ringGo.transform.SetParent(parentT, false);
                orbitCircleRing = ringGo.AddComponent<LineRenderer>();
            }
        }
        else if (orbitCircleRing.transform.parent != parentT)
        {
            orbitCircleRing.transform.SetParent(parentT, false);
        }

        orbitCircleRing.useWorldSpace = false;
        orbitCircleRing.loop = true;
        orbitCircleRing.positionCount = RING_SEGMENTS;
        orbitCircleRing.startWidth = ringWidth;
        orbitCircleRing.endWidth = ringWidth;

        Shader lineShader = Shader.Find("Aetheris/HologramAdditive");
        if (lineShader == null) lineShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (lineShader == null) lineShader = Shader.Find("Sprites/Default");
        if (lineShader != null)
        {
            orbitCircleRing.material = new Material(lineShader);
            orbitCircleRing.material.SetColor("_TintColor", Color.white);
        }

        // Calcola una sola volta i vertici del cerchio in coordinate locali (zero floating-point jitter)
        for (int i = 0; i < RING_SEGMENTS; i++)
        {
            float rad = (i / (float)RING_SEGMENTS) * Mathf.PI * 2f;
            _ringPoints[i] = new Vector3(Mathf.Cos(rad) * ringRadius, Mathf.Sin(rad) * ringRadius, 0f);
        }
        orbitCircleRing.SetPositions(_ringPoints);

        ResetRingToIdle();
        UpdateRingBillboard();
    }

    public void SetCamera(Camera cam)
    {
        _targetCamera = cam;
        if (hudRootGo != null)
        {
            var c = hudRootGo.GetComponent<Canvas>();
            if (c != null) c.worldCamera = cam;
        }
        if (iconRootTransform != null)
        {
            var c = iconRootTransform.GetComponent<Canvas>();
            if (c != null) c.worldCamera = cam;
        }
        if (_instantiated3DModel != null)
        {
            var bh = _instantiated3DModel.GetComponentInChildren<BlackHoleVisualController>(true);
            if (bh != null) bh.overrideCamera = cam;
        }
    }

    public void SetSelected(bool selected)
    {
        _isSelected = selected;
        if (orbitCircleRing != null)
        {
            orbitCircleRing.enabled = selected;
        }
    }

    public void SetRingColor(Color col)
    {
        if (orbitCircleRing != null)
        {
            orbitCircleRing.startColor = col;
            orbitCircleRing.endColor = col;
        }
    }

    public void ResetRingToIdle()
    {
        _isSelected = false;
        animStemLift = 0f;
        animHorizontalShift = 0f;
        SetRingColor(idleRingColor);
        if (orbitCircleRing != null)
        {
            orbitCircleRing.enabled = false;
        }
        ApplyRingVisuals();
    }

    private void LateUpdate()
    {
        UpdateRingBillboard();

        bool needsRingUpdate = false;
        if (_isAnimatingRing)
        {
            _ringAnimTimer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_ringAnimTimer / Mathf.Max(0.01f, ringProgressAnimDuration));
            float smoothT = t * t * (3f - 2f * t);
            _displayFill = Mathf.Lerp(_animStartFill, _animEndFill, smoothT);
            if (t >= 1f)
            {
                _displayFill = _animEndFill;
                if (_displayStage < _targetStage)
                {
                    _displayStage++;
                    _displayFill = 0f;
                    _animStartFill = 0f;
                    _animEndFill = (_displayStage < _targetStage) ? 1f : _targetFill;
                    _ringAnimTimer = 0f;
                }
                else
                {
                    _isAnimatingRing = false;
                }
            }
            needsRingUpdate = true;
        }

        // Effetto beacon pulsante se c'è una sonda in volo verso questa destinazione
        if (hasActiveFlightIncoming)
        {
            if (_ringBaseImage != null || _ringProgressImage != null)
            {
                if (orbitCircleRing != null && !_isSelected) orbitCircleRing.enabled = false;
                needsRingUpdate = true;
            }
            else if (!_isSelected)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.0f);
                Color beaconCol = Color.Lerp(idleRingColor, new Color(0f, 1f, 0.95f, 1f), pulse);
                SetRingColor(beaconCol);
                if (orbitCircleRing != null) orbitCircleRing.enabled = true;
            }
        }

        if (needsRingUpdate)
        {
            ApplyRingVisuals();
        }

        if (showIdleNameplate)
        {
            UpdateHUDLabels();
        }
    }

    public void UpdateRingBillboard()
    {
        if (_targetCamera == null)
        {
            if (HolographicMap3DController.Instance != null)
                _targetCamera = HolographicMap3DController.Instance.HoloCamera;
            if (_targetCamera == null) _targetCamera = Camera.main;
        }
        if (_targetCamera == null) return;

        Vector3 camUp = _targetCamera.transform.up;
        Vector3 center = transform.position;

        float dist = Vector3.Distance(_targetCamera.transform.position, center);
        float linearRatio = dist / Mathf.Max(0.1f, referenceDistance);

        // Scala lineare rigorosa per mantenere l'icona (e lo stelo) alle STESSE IDENTICHE DIMENSIONI a schermo indipendentemente dalla distanza
        float iconScaleFactor = keepConstantScreenSize ? linearRatio : 1f;
        _lastScaleFactor = iconScaleFactor;

        // Calcolo scala del cerchietto/pallino 3D sull'orbita:
        // Quando la destinazione si allontana nello spazio profondo / lato opposto dell'orbita,
        // il cerchietto appare visibilmente più piccolo rispetto a quando si trova vicino al pianeta del giocatore
        int dotTier = parentOrbit != null ? parentOrbit.tierLevel : 1;
        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(dotTier);
        float baseTierDist = referenceDistance * tierMultiplier;
        float distRatioFromTierBase = dist / Mathf.Max(0.1f, baseTierDist);
        float dotScaleFactor = tierMultiplier * Mathf.Pow(Mathf.Max(0.01f, distRatioFromTierBase), 0.35f);

        if (sectorData != null)
        {
            var resolvedStyle = sectorData.ResolveMapVisualStyle();
            bool styleChanged = resolvedStyle != _activeVisualStyle;
            bool colorChanged = sectorData.customOrbitColor != _lastAppliedCustomColor;
            bool glowChanged = resolvedStyle == SectorTargetSO.HoloMapVisualStyle.EmissiveGlowDot
                && !Mathf.Approximately(sectorData.emissiveGlowIntensity, _lastAppliedGlowIntensity);
            bool modelChanged = resolvedStyle == SectorTargetSO.HoloMapVisualStyle.Model3D
                && (_last3DPrefabRef != sectorData.custom3DModelPrefab
                    || (sectorData.custom3DModelPrefab == null && _builtFallbackKind != sectorData.Resolve3DFallbackKind()));

            if (styleChanged || colorChanged || glowChanged || modelChanged)
            {
                ApplyOrbitalBodyStyle();
            }
        }

        // 1. Punto orbitale / Bagliore HDR / Modello 3D / Puntino Scuro
        if (dotSpriteRenderer != null)
        {
            if (_activeVisualStyle == SectorTargetSO.HoloMapVisualStyle.Model3D)
            {
                dotSpriteRenderer.enabled = false;
            }
            else if (_activeVisualStyle == SectorTargetSO.HoloMapVisualStyle.DarkMicroDot)
            {
                dotSpriteRenderer.enabled = true;
                dotSpriteRenderer.transform.rotation = _targetCamera.transform.rotation;
                dotSpriteRenderer.transform.localScale = Vector3.one * (dotScale * 0.55f * dotScaleFactor);
            }
            else
            {
                dotSpriteRenderer.enabled = true;
                dotSpriteRenderer.transform.rotation = _targetCamera.transform.rotation;
                dotSpriteRenderer.transform.localScale = Vector3.one * (dotScale * dotScaleFactor);
            }
        }

        if (_glowHaloRenderer != null && _glowHaloRenderer.gameObject.activeSelf)
        {
            _glowHaloRenderer.transform.rotation = _targetCamera.transform.rotation;
            float glowPulse = 1.0f + 0.06f * Mathf.Sin(Time.unscaledTime * 2.4f);
            _glowHaloRenderer.transform.localScale = Vector3.one * (dotScale * 3.5f * dotScaleFactor * glowPulse);
        }

        if (_model3DRoot != null && _model3DRoot.activeSelf)
        {
            float userScale = sectorData != null ? Mathf.Clamp(sectorData.model3DScale, 0.2f, 5.0f) : 1.0f;
            float modelScale = (dotScale * 2.4f) * userScale * dotScaleFactor;
            _model3DRoot.transform.localScale = Vector3.one * modelScale;

            if (enableSelfRotation)
            {
                float rotSpeed = selfRotationSpeed > 0.1f ? selfRotationSpeed : 14f;
                _model3DRotationAngle = (_model3DRotationAngle + rotSpeed * Time.unscaledDeltaTime) % 360f;
                Vector3 rotAxis = selfRotationAxis.sqrMagnitude > 0.001f ? selfRotationAxis.normalized : Vector3.up;
                _model3DRoot.transform.localRotation = Quaternion.AngleAxis(_model3DRotationAngle, rotAxis);
            }
            else
            {
                _model3DRoot.transform.localRotation = Quaternion.identity;
            }

            for (int b = 0; b < _billboard3DChildren.Count; b++)
            {
                if (_billboard3DChildren[b] != null)
                {
                    _billboard3DChildren[b].rotation = _targetCamera.transform.rotation;
                }
            }
        }

        // Hitbox del pallino sulla mappa (rende cliccabile il pallino!)
        if (touchCollider != null)
        {
            touchCollider.radius = BASE_TOUCH_RADIUS * dotScaleFactor;
            touchCollider.center = Vector3.zero;
        }

        Vector3 camRight = _targetCamera != null ? _targetCamera.transform.right : Vector3.right;

        // 2. Segmento verticale (stelo dinamico collegato all'icona)
        float currentStemHeight = stemHeight * iconScaleFactor;
        Vector3 basePos = center;
        Vector3 topPos = basePos + (Vector3.up * (currentStemHeight + animStemLift)) + (camRight * animHorizontalShift);

        if (verticalStemLine != null && verticalStemLine.enabled)
        {
            verticalStemLine.startWidth = stemWidth * iconScaleFactor;
            verticalStemLine.endWidth = stemWidth * 2f * iconScaleFactor;
            verticalStemLine.SetPosition(0, basePos);
            verticalStemLine.SetPosition(1, topPos);
        }

        // 2b. Proiezione verticale sul piano equatoriale (y = 0 relativo alla mappa) per bersagli con quota != 0
        float planeWorldY = transform.parent != null ? transform.parent.position.y : center.y;
        float heightDelta = Mathf.Abs(center.y - planeWorldY);
        bool showProj = showPlaneProjection && heightDelta > (0.025f * tierMultiplier);

        if (_planeProjectionLine != null)
        {
            _planeProjectionLine.enabled = showProj;
            if (showProj)
            {
                Vector3 planePos = new Vector3(center.x, planeWorldY, center.z);
                float projWidth = Mathf.Max(0.008f, stemWidth * 0.8f) * tierMultiplier;
                _planeProjectionLine.startWidth = projWidth;
                _planeProjectionLine.endWidth = projWidth;
                _planeProjectionLine.startColor = new Color(planeProjectionColor.r, planeProjectionColor.g, planeProjectionColor.b, planeProjectionColor.a);
                _planeProjectionLine.endColor = new Color(planeProjectionColor.r, planeProjectionColor.g, planeProjectionColor.b, planeProjectionColor.a * 0.45f);
                _planeProjectionLine.SetPosition(0, center);
                _planeProjectionLine.SetPosition(1, planePos);
            }
        }

        if (_planeProjectionRing != null)
        {
            _planeProjectionRing.enabled = showProj;
            if (showProj)
            {
                _planeProjectionRing.transform.position = new Vector3(center.x, planeWorldY, center.z);
                _planeProjectionRing.transform.rotation = Quaternion.identity;
                _planeProjectionRing.transform.localScale = Vector3.one * tierMultiplier;
                float ringW = Mathf.Max(0.008f, stemWidth * 0.8f) * tierMultiplier;
                _planeProjectionRing.startWidth = ringW;
                _planeProjectionRing.endWidth = ringW;
                _planeProjectionRing.startColor = planeProjectionColor;
                _planeProjectionRing.endColor = planeProjectionColor;
            }
        }

        // 3. Icona grafica della destinazione in cima allo stelo
        if (iconRootTransform == null)
        {
            Transform existing = transform.Find("DestinationIconRoot");
            if (existing != null) iconRootTransform = existing;
        }

        if (iconRootTransform != null)
        {
            iconRootTransform.position = topPos;
            // Le icone delle destinazioni restano sempre rivolte verso la telecamera (nessuna rotazione)
            iconRootTransform.rotation = _targetCamera.transform.rotation;
            if (instantiatedCustomIcon != null)
            {
                instantiatedCustomIcon.transform.localRotation = Quaternion.identity;
            }
            bool isUIPrefab = customIconPrefab != null && customIconPrefab.GetComponent<RectTransform>() != null;
            if (isUIPrefab)
            {
                Canvas iconCanvas = iconRootTransform.GetComponent<Canvas>();
                if (iconCanvas != null)
                {
                    if (!iconCanvas.enabled) iconCanvas.enabled = true;
                    if (iconCanvas.worldCamera == null && _targetCamera != null)
                    {
                        iconCanvas.worldCamera = _targetCamera;
                    }
                }

                RectTransform iconRt = instantiatedCustomIcon != null ? instantiatedCustomIcon.GetComponent<RectTransform>() : null;
                float pixelWidth = 130f;
                if (iconRt != null)
                {
                    if (iconRt.rect.width > 5f) pixelWidth = iconRt.rect.width;
                    else if (iconRt.sizeDelta.x > 5f) pixelWidth = iconRt.sizeDelta.x;
                }

                RectTransform rootRt = iconRootTransform.GetComponent<RectTransform>();
                if (rootRt != null)
                {
                    rootRt.sizeDelta = new Vector2(pixelWidth, pixelWidth);
                }

                float targetWorldDiameter = (ringRadius * 2.2f * iconScaleMultiplier) * iconScaleFactor;
                float uiScale = targetWorldDiameter / pixelWidth;
                iconRootTransform.localScale = Vector3.one * uiScale;
            }
            else
            {
                try
                {
                    if (iconSpriteRenderer != null && iconSpriteRenderer.gameObject != null && !iconSpriteRenderer.enabled)
                    {
                        iconSpriteRenderer.enabled = true;
                        iconSpriteRenderer.gameObject.SetActive(true);
                    }
                }
                catch (Exception)
                {
                    iconSpriteRenderer = null;
                }
                float effectiveIconScale = (ringRadius * 0.72f * iconScaleMultiplier) * iconScaleFactor;
                iconRootTransform.localScale = Vector3.one * effectiveIconScale;
            }
        }

        // Hitbox dell'icona (rende cliccabile anche l'icona in cima allo stelo!)
        if (iconTouchCollider != null)
        {
            iconTouchCollider.isTrigger = true;
            iconTouchCollider.center = (topPos - center);
            iconTouchCollider.radius = BASE_TOUCH_RADIUS * iconScaleFactor;
        }

        // 4. Cerchietto di mira HUD (attivo quando selezionato con delicato impulso tattico)
        if (orbitCircleRing != null)
        {
            if (_isSelected)
            {
                orbitCircleRing.enabled = true;
                float pulse = 1.0f + 0.08f * Mathf.Sin(Time.unscaledTime * 5.5f);
                orbitCircleRing.transform.localScale = Vector3.one * (iconScaleFactor * pulse);
                orbitCircleRing.startWidth = ringWidth * 1.2f * iconScaleFactor;
                orbitCircleRing.endWidth = ringWidth * 1.2f * iconScaleFactor;
            }
            else if (!hasActiveFlightIncoming || _ringBaseImage != null || _ringProgressImage != null)
            {
                orbitCircleRing.enabled = false;
            }
        }

        // 5. Targhetta informativa HUD (se showIdleNameplate è abilitata)
        if (hudRootGo != null && hudRootGo.activeSelf)
        {
            var c = hudRootGo.GetComponent<Canvas>();
            if (c != null && c.worldCamera == null) c.worldCamera = _targetCamera;

            hudRootGo.transform.rotation = _targetCamera.transform.rotation;
            Vector3 toCam = _targetCamera != null ? (_targetCamera.transform.position - topPos).normalized : Vector3.back;
            // Bias leggero verso la telecamera per garantire che l'etichetta sia sempre in primo piano rispetto all'icona
            hudRootGo.transform.position = topPos - (camUp * ((ringRadius * iconScaleFactor) + 0.05f * iconScaleFactor)) + (toCam * 0.15f * iconScaleFactor);
            float hudScale = (0.0028f * labelScaleMultiplier) * iconScaleFactor;
            hudRootGo.transform.localScale = Vector3.one * hudScale;
        }
    }

    /// <summary>
    /// Attiva o disattiva la visibilità e cliccabilità del corpo celeste in base al Tier attivo.
    /// Requisito utente: le destinazioni del tier precedente o successivo NON devono essere visibili.
    /// </summary>
    public void SetTierVisibility(bool isVisible)
    {
        gameObject.SetActive(isVisible);
    }

    private Color DetermineColor(SectorTargetSO data, bool completed, int tier, int tierIndex)
    {
        // 1. Override manuale personalizzato nel SectorTargetSO
        if (data != null && data.customOrbitColor.a > 0.05f)
        {
            return data.customOrbitColor;
        }

        // 2. Palette Monocromatica Tattica Olografica (Ciano / Blu Elettrico)
        if (useTacticalMonochrome)
        {
            if (completed)
            {
                return new Color(0.18f, 0.98f, 1.0f, 1.0f); // Ciano elettrico vivo colonizzato/completato
            }
            if (data != null)
            {
                switch (data.celestialType)
                {
                    case SectorCelestialType.RemoteStar:
                        return new Color(0.88f, 0.96f, 1.0f, 1.0f); // Bianco-ciano stellare
                    case SectorCelestialType.Singularity:
                        return new Color(0.20f, 0.70f, 1.0f, 1.0f); // Ciano profondo
                    default:
                        return new Color(0.00f, 0.92f, 1.0f, 1.0f); // Ciano tattico olografico standard
                }
            }
            return new Color(0.00f, 0.92f, 1.0f, 1.0f);
        }

        if (data == null) return SpaceEnginePalette[tierIndex % SpaceEnginePalette.Length];

        // 3. Fallback colorazione tematica per corpi speciali
        switch (data.celestialType)
        {
            case SectorCelestialType.RemoteStar:
                return new Color(1f, 0.65f, 0.15f, 1f);
            case SectorCelestialType.Singularity:
                return new Color(0.85f, 0.25f, 1f, 1f);
            case SectorCelestialType.GasGiant:
                return new Color(0.15f, 0.85f, 1f, 1f);
            default:
                if (completed)
                {
                    return new Color(0.08f, 1f, 0.60f, 1f);
                }
                else
                {
                    int paletteIndex = (tierIndex + (tier - 1) * 2) % SpaceEnginePalette.Length;
                    return SpaceEnginePalette[paletteIndex];
                }
        }
    }

    private GameObject BuildProcedural3DModel(SectorTargetSO.Holo3DFallbackKind kind, Color baseColor)
    {
        GameObject root = new GameObject($"Procedural_{kind}");
        root.transform.SetParent(_model3DRoot.transform, false);
        root.transform.localPosition = Vector3.zero;

        switch (kind)
        {
            case SectorTargetSO.Holo3DFallbackKind.BlackHole:
                BuildBlackHoleModel(root.transform, baseColor);
                break;
            case SectorTargetSO.Holo3DFallbackKind.Star:
                BuildStarModel(root.transform, baseColor);
                break;
            case SectorTargetSO.Holo3DFallbackKind.RingedPlanet:
                BuildRingedPlanetModel(root.transform, baseColor);
                break;
            case SectorTargetSO.Holo3DFallbackKind.SpiralGalaxy:
                BuildSpiralGalaxyModel(root.transform, baseColor);
                break;
            case SectorTargetSO.Holo3DFallbackKind.GalaxyCluster:
                BuildGalaxyClusterModel(root.transform, baseColor);
                break;
            default:
                BuildNebulaModel(root.transform, baseColor);
                break;
        }

        return root;
    }

    private void BuildBlackHoleModel(Transform parent, Color baseColor)
    {
        // Nucleo nero (orizzonte degli eventi)
        CreateSphereChild("EventHorizon", parent, Vector3.zero, 0.44f, Color.black, additive: false, intensity: 1f);

        // Disco di accrescimento inclinato
        Color diskColor = new Color(baseColor.r, baseColor.g, baseColor.b, 0.92f);
        CreateRingChild("AccretionDisk", parent, new Vector3(18f, 0f, -12f), 0.56f, 1.32f, 44, diskColor, additive: true, intensity: 1.75f);

        // Sottile anello di lente gravitazionale ortogonale
        Color lensColor = new Color(Mathf.Lerp(baseColor.r, 1f, 0.35f), Mathf.Lerp(baseColor.g, 0.9f, 0.35f), Mathf.Lerp(baseColor.b, 0.8f, 0.35f), 0.50f);
        CreateRingChild("LensedHalo", parent, new Vector3(82f, 10f, 0f), 0.48f, 0.72f, 36, lensColor, additive: true, intensity: 1.25f);
    }

    private void BuildStarModel(Transform parent, Color baseColor)
    {
        CreateSphereChild("StarCore", parent, Vector3.zero, 0.64f, baseColor, additive: true, intensity: 1.45f);
        SpawnSoftGlowBillboard("StarCorona", parent, Vector3.zero, 2.2f, baseColor, intensity: 1.85f);
    }

    private void BuildRingedPlanetModel(Transform parent, Color baseColor)
    {
        Color nonHdr = new Color(Mathf.Min(baseColor.r, 0.88f), Mathf.Min(baseColor.g, 0.88f), Mathf.Min(baseColor.b, 0.88f), 1f);
        CreateSphereChild("PlanetBody", parent, Vector3.zero, 0.56f, nonHdr, additive: false, intensity: 1f);

        Color ringCol = new Color(Mathf.Lerp(nonHdr.r, 1f, 0.2f), Mathf.Lerp(nonHdr.g, 0.95f, 0.2f), Mathf.Lerp(nonHdr.b, 0.85f, 0.2f), 0.72f);
        CreateRingChild("PlanetaryRing", parent, new Vector3(24f, 0f, 15f), 0.72f, 1.22f, 40, ringCol, additive: true, intensity: 0.9f);
    }

    private void BuildSpiralGalaxyModel(Transform parent, Color baseColor)
    {
        Transform tiltRoot = new GameObject("GalaxyTilt").transform;
        tiltRoot.SetParent(parent, false);
        tiltRoot.localRotation = Quaternion.Euler(26f, 12f, -14f);

        // Nucleo galattico caldo
        Color coreCol = new Color(1.0f, 0.92f, 0.76f, 0.95f);
        SpawnSoftGlowBillboard("GalacticCore", tiltRoot, Vector3.zero, 0.85f, coreCol, intensity: 1.7f);

        // Bracci a spirale logaritmica
        GameObject armsGo = new GameObject("SpiralArms", typeof(MeshFilter), typeof(MeshRenderer));
        armsGo.transform.SetParent(tiltRoot, false);
        armsGo.GetComponent<MeshFilter>().sharedMesh = CreateProceduralSpiralMesh(1.18f, 2, 26, 0.17f);
        MeshRenderer mr = armsGo.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sharedMaterial = CreateAdditiveMaterial(baseColor, 1.4f, Texture2D.whiteTexture);

        // Stelle brillanti lungo i bracci
        for (int arm = 0; arm < 2; arm++)
        {
            float baseAngle = arm * Mathf.PI;
            for (int k = 1; k <= 6; k++)
            {
                float t = k / 6.5f;
                float r = Mathf.Lerp(0.24f, 1.05f, t);
                float theta = baseAngle + (t * Mathf.PI * 1.45f);
                Vector3 pos = new Vector3(Mathf.Cos(theta) * r, ((k % 2 == 0) ? 0.03f : -0.03f), Mathf.Sin(theta) * r);
                Color nodeCol = Color.Lerp(coreCol, baseColor, t);
                SpawnSoftGlowBillboard($"ArmNode_{arm}_{k}", tiltRoot, pos, Mathf.Lerp(0.24f, 0.14f, t), nodeCol, intensity: 1.5f);
            }
        }
    }

    private void BuildNebulaModel(Transform parent, Color baseColor)
    {
        Color secondary = new Color(
            Mathf.Clamp01(baseColor.b * 0.9f + 0.25f),
            Mathf.Clamp01(baseColor.r * 0.55f + 0.2f),
            Mathf.Clamp01(baseColor.g * 0.85f + 0.35f),
            0.85f);

        Vector3[] offsets =
        {
            Vector3.zero,
            new Vector3(0.32f, 0.14f, 0.18f),
            new Vector3(-0.34f, -0.10f, 0.22f),
            new Vector3(0.18f, -0.20f, -0.28f),
            new Vector3(-0.22f, 0.24f, -0.20f),
            new Vector3(0.45f, -0.05f, -0.10f),
            new Vector3(-0.42f, 0.08f, 0.05f)
        };
        float[] scales = { 1.15f, 0.88f, 0.92f, 0.80f, 0.85f, 0.65f, 0.68f };

        for (int i = 0; i < offsets.Length; i++)
        {
            Color tint = (i % 2 == 0) ? baseColor : secondary;
            SpawnSoftGlowBillboard($"NebulaCloud_{i}", parent, offsets[i], scales[i], tint, intensity: i == 0 ? 1.35f : 1.05f);
        }

        // Stelle giovani immerse nella nebulosa
        Vector3[] starOffsets =
        {
            new Vector3(0.08f, 0.06f, -0.05f),
            new Vector3(-0.18f, 0.12f, 0.14f),
            new Vector3(0.22f, -0.11f, 0.10f)
        };
        for (int i = 0; i < starOffsets.Length; i++)
        {
            SpawnSoftGlowBillboard($"NebulaStar_{i}", parent, starOffsets[i], 0.22f, Color.white, intensity: 1.9f);
        }
    }

    private void BuildGalaxyClusterModel(Transform parent, Color baseColor)
    {
        const int memberCount = 12;
        const float goldenAngle = 2.39996323f;

        for (int i = 0; i < memberCount; i++)
        {
            float t = (i + 0.5f) / memberCount;
            float y = 1f - 2f * t;
            float rPlane = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float theta = i * goldenAngle;
            float dist = 0.25f + ((i % 4) * 0.21f);
            Vector3 pos = new Vector3(Mathf.Cos(theta) * rPlane, y * 0.72f, Mathf.Sin(theta) * rPlane) * dist;

            Color memberCol = Color.Lerp(baseColor, new Color(1f, 0.90f, 0.68f, 1f), (i % 3) * 0.35f);
            float size = i < 3 ? 0.42f : 0.26f;
            SpawnSoftGlowBillboard($"ClusterCore_{i}", parent, pos, size, memberCol, intensity: 1.55f);

            if (i < 3)
            {
                GameObject miniDisk = new GameObject($"ClusterDisk_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                miniDisk.transform.SetParent(parent, false);
                miniDisk.transform.localPosition = pos;
                miniDisk.transform.localRotation = Quaternion.Euler(25f * (i + 1), 40f * i, -18f * i);
                miniDisk.GetComponent<MeshFilter>().sharedMesh = CreateProceduralRingMesh(0.05f, 0.24f, 20);
                MeshRenderer mr = miniDisk.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sharedMaterial = CreateAdditiveMaterial(memberCol, 1.25f, Texture2D.whiteTexture);
            }
        }
    }

    private GameObject CreateSphereChild(string childName, Transform parent, Vector3 localPos, float scale, Color col, bool additive, float intensity)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = childName;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * scale;

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sharedMaterial = additive
                ? CreateAdditiveMaterial(col, intensity, Texture2D.whiteTexture)
                : CreateUnlitMaterial(col);
        }
        return go;
    }

    private GameObject CreateRingChild(string childName, Transform parent, Vector3 eulerAngles, float innerR, float outerR, int segments, Color col, bool additive, float intensity)
    {
        GameObject go = new GameObject(childName, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.Euler(eulerAngles);
        go.GetComponent<MeshFilter>().sharedMesh = CreateProceduralRingMesh(innerR, outerR, segments);

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sharedMaterial = additive
            ? CreateAdditiveMaterial(col, intensity, Texture2D.whiteTexture)
            : CreateUnlitMaterial(col);
        return go;
    }

    private void SpawnSoftGlowBillboard(string childName, Transform parent, Vector3 localPos, float scale, Color col, float intensity)
    {
        GameObject go = new GameObject(childName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * scale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = HolographicMap3DController.GetOrCreateSoftDotSprite();
        sr.color = Color.white;
        sr.sharedMaterial = CreateAdditiveMaterial(col, intensity, HolographicMap3DController.GetOrCreateSoftDotTexture());

        _billboard3DChildren.Add(go.transform);
    }

    private static Material CreateAdditiveMaterial(Color tint, float intensity, Texture2D mainTex)
    {
        Shader s = Shader.Find("Aetheris/HologramAdditive");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");

        Material mat = new Material(s);
        mat.mainTexture = mainTex != null ? mainTex : Texture2D.whiteTexture;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mat.mainTexture);

        bool isHoloAdditive = s != null && s.name == "Aetheris/HologramAdditive";
        Color hdr = new Color(tint.r * intensity, tint.g * intensity, tint.b * intensity, tint.a);
        mat.color = isHoloAdditive ? tint : hdr;
        if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", isHoloAdditive ? tint : hdr);
        if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);

        if (s != null && s.name.StartsWith("Universal Render Pipeline/"))
        {
            mat.SetFloat("_Surface", 1.0f);
            mat.SetFloat("_Blend", 1.0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)RenderQueue.Transparent + 10;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        return mat;
    }

    private static Material CreateUnlitMaterial(Color col)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");

        Material mat = new Material(s);
        mat.color = col;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        return mat;
    }

    private static Mesh CreateProceduralRingMesh(float innerRadius, float outerRadius, int segments)
    {
        int segs = Mathf.Max(12, segments);
        Mesh mesh = new Mesh { name = "ProceduralHoloRing" };

        // 3 anelli radiali (bordo interno morbido -> fascia centrale brillante -> bordo esterno morbido)
        float midRadius = Mathf.Lerp(innerRadius, outerRadius, 0.45f);
        int vertCount = (segs + 1) * 3;
        Vector3[] verts = new Vector3[vertCount];
        Color[] cols = new Color[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] tris = new int[segs * 12];

        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs;
            float rad = u * Mathf.PI * 2f;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            int idx = i * 3;
            verts[idx] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
            verts[idx + 1] = new Vector3(cos * midRadius, 0f, sin * midRadius);
            verts[idx + 2] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);

            uvs[idx] = new Vector2(u, 0f);
            uvs[idx + 1] = new Vector2(u, 0.5f);
            uvs[idx + 2] = new Vector2(u, 1f);

            cols[idx] = new Color(1f, 1f, 1f, 0.08f);
            cols[idx + 1] = new Color(1f, 1f, 1f, 0.95f);
            cols[idx + 2] = new Color(1f, 1f, 1f, 0.04f);

            if (i < segs)
            {
                int t = i * 12;
                int next = idx + 3;

                // Fascia interna (inner -> mid)
                tris[t] = idx;
                tris[t + 1] = idx + 1;
                tris[t + 2] = next;
                tris[t + 3] = idx + 1;
                tris[t + 4] = next + 1;
                tris[t + 5] = next;

                // Fascia esterna (mid -> outer)
                tris[t + 6] = idx + 1;
                tris[t + 7] = idx + 2;
                tris[t + 8] = next + 1;
                tris[t + 9] = idx + 2;
                tris[t + 10] = next + 2;
                tris[t + 11] = next + 1;
            }
        }

        mesh.vertices = verts;
        mesh.colors = cols;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh CreateProceduralSpiralMesh(float maxRadius, int armCount, int stepsPerArm, float baseWidth)
    {
        Mesh mesh = new Mesh { name = "ProceduralSpiralArms" };
        int arms = Mathf.Max(1, armCount);
        int steps = Mathf.Max(8, stepsPerArm);

        int vertsPerArm = (steps + 1) * 2;
        Vector3[] verts = new Vector3[arms * vertsPerArm];
        Color[] cols = new Color[arms * vertsPerArm];
        Vector2[] uvs = new Vector2[arms * vertsPerArm];
        int[] tris = new int[arms * steps * 6];

        int vCursor = 0;
        int tCursor = 0;

        for (int a = 0; a < arms; a++)
        {
            float baseAngle = a * (Mathf.PI * 2f / arms);
            int armStartVert = vCursor;

            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                float r = Mathf.Lerp(0.14f * maxRadius, maxRadius, t);
                float theta = baseAngle + (t * Mathf.PI * 1.55f);

                Vector3 center = new Vector3(Mathf.Cos(theta) * r, 0f, Mathf.Sin(theta) * r);
                Vector3 radialDir = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                float halfW = baseWidth * (1f - t * 0.65f);

                verts[vCursor] = center - radialDir * halfW;
                verts[vCursor + 1] = center + radialDir * halfW;

                float alpha = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.3f);
                Color c = new Color(1f, 1f, 1f, Mathf.Max(0.05f, alpha));
                cols[vCursor] = c;
                cols[vCursor + 1] = c;

                uvs[vCursor] = new Vector2(t, 0f);
                uvs[vCursor + 1] = new Vector2(t, 1f);

                if (s < steps)
                {
                    int b = armStartVert + s * 2;
                    tris[tCursor] = b;
                    tris[tCursor + 1] = b + 1;
                    tris[tCursor + 2] = b + 2;

                    tris[tCursor + 3] = b + 1;
                    tris[tCursor + 4] = b + 3;
                    tris[tCursor + 5] = b + 2;
                    tCursor += 6;
                }

                vCursor += 2;
            }
        }

        mesh.vertices = verts;
        mesh.colors = cols;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDestroy()
    {
        if (_glowHaloMaterial != null)
        {
            Destroy(_glowHaloMaterial);
            _glowHaloMaterial = null;
        }
    }
}
