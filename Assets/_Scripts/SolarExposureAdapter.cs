using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Controlla in tempo reale l'esposizione della volta celeste (SkySphere) e la corona/alone solare (Sun_Corona & Lens Flare).
/// Calcola la percentuale geometrica e ottica esatta di superficie del disco solare visibile alla telecamera:
/// 1. Eclissi planetaria: modula proporzionalmente quando il Sole passa dietro al pianeta (ingresso, eclissi parziale, totalita').
/// 2. Bordo schermo: attenua dolcemente quando il Sole esce dall'inquadratura (Viewport).
/// 3. Ridimensionamento dinamico: scala le dimensioni (localScale) e l'intensita' luminosa dell'alone fino allo spegnimento
///    completo a costo zero per GPU e batteria mobile.
/// 4. Permette la regolazione diretta di dimensioni e luminosita' (Overall, Corona, Raggi, Fascio) in tempo reale.
/// </summary>
[ExecuteAlways]
public class SolarExposureAdapter : MonoBehaviour
{
    public static SolarExposureAdapter Instance { get; private set; }

    [Header("--- REGOLAZIONE ALONE SOLARE (DIMENSIONI E LUMINOSITA') ---")]
    [Tooltip("Dimensione (diametro) base dell'alone quando il Sole e' pienamente visibile (100%). Modificabile in tempo reale!")]
    [Range(1f, 50f)]
    [SerializeField] private float haloSize = 14f;

    [Tooltip("Luminosita' complessiva dell'alone (Overall Intensity - amplificatore primario di luce).")]
    [Range(0.1f, 10f)]
    [SerializeField] private float haloOverallIntensity = 0.93f;

    [Tooltip("Intensita' dell'alone circolare diffuso interno (Corona Halo Intensity).")]
    [Range(0f, 10f)]
    [SerializeField] private float haloCoronaIntensity = 0.7f;

    [Tooltip("Luminosita' dei raggi stellari a 360 gradi (Ray Intensity).")]
    [Range(0f, 10f)]
    [SerializeField] private float haloRayIntensity = 1.3f;

    [Tooltip("Luminosita' dell'iconico effetto visivo a croce ottica (Diffraction Cross Spikes).")]
    [Range(0f, 10f)]
    [SerializeField] private float haloCrossIntensity = 3.6f;

    [Tooltip("Luminosita' del fascio luminoso orizzontale anamorfico (Streak Intensity).")]
    [Range(0f, 10f)]
    [SerializeField] private float haloStreakIntensity = 2.0f;

    [Tooltip("Tetto massimo di luminanza di sicurezza anti-abbaglio totale (Max Output Luma Clamp).")]
    [Range(1f, 20f)]
    [SerializeField] private float haloMaxLumaClamp = 10.0f;

    [Header("--- DINAMICA RAGGI ORBITA CAMERA ---")]
    [Tooltip("Sensibilita' di rotazione dei raggi rispetto alla posizione angolare orbitale della camera (1.0 = rotazione 1:1, 0.6 = morbida).")]
    [Range(0f, 3f)]
    [SerializeField] private float cameraRayTrackRatio = 0.6f;

    [Tooltip("Ampiezza di allungamento e accorciamento dei raggi obliqui durante il moto orbitale (0 = fissi, 0.20 = escursione naturale).")]
    [Range(0f, 0.5f)]
    [SerializeField] private float rayLengthDynamics = 0.20f;

    [Tooltip("Velocita' di rotazione automatica continua a camera ferma (0 = completamente fermi per realismo ottico).")]
    [Range(0f, 0.1f)]
    [SerializeField] private float idleRotationSpeed = 0.0f;

    [Header("--- RIFERIMENTI PRINCIPALI ---")]
    [Tooltip("Telecamera principale. Se vuota, viene assegnata automaticamente Camera.main.")]
    [SerializeField] private Camera targetCamera;

    [Tooltip("Transform del Sole (es. Sun_Mesh o Sun_Light). Se vuoto, viene cercato automaticamente nella scena.")]
    [SerializeField] private Transform sunTransform;

    [Tooltip("Transform del pianeta centrale (usato per l'occlusione/eclissi). Se vuoto, viene cercato automaticamente.")]
    [SerializeField] private Transform planetTransform;

    [Tooltip("MeshRenderer della SkySphere. Se vuoto, viene cercato l'oggetto 'SkySphere'.")]
    [SerializeField] private MeshRenderer skyRenderer;

    [Tooltip("Controller del layer di stelle maggiori ad alta luminosita'. Se vuoto, cercato automaticamente.")]
    [SerializeField] private BrightStarsLayerController brightStarsLayer;

    [Tooltip("Resistenza di contrasto delle stelle maggiori all'abbaglio solare (0.75 = rimangono visibili piu' a lungo del fondo).")]
    [Range(0.2f, 1.5f)]
    [SerializeField] private float brightStarSolarResistance = 0.75f;

    [Tooltip("Transform dell'alone/corona solare (Sun_Corona). Se vuoto, cercato automaticamente come figlio di Sun_Mesh.")]
    [SerializeField] private Transform sunCoronaTransform;

    [Tooltip("MeshRenderer dell'alone/corona solare. Se vuoto, recuperato da sunCoronaTransform.")]
    [SerializeField] private MeshRenderer sunCoronaRenderer;

    [Tooltip("Componente LensFlare del Sole per occlusione analitica a costo 0.")]
    [SerializeField] private LensFlareComponentSRP sunLensFlare;

    [Header("--- COMPORTAMENTO IN ECLISSI (CURVE DINAMICHE) ---")]
    [Tooltip("Raggio geometrico 3D del disco solare (Sun_Mesh). Se <= 0, calcolato automaticamente dalla scala del Sole (tipicamente 1.5).")]
    [SerializeField] private float sunDiskRadius = 1.5f;

    [Tooltip("Intensita' base del Lens Flare quando il Sole e' visibile al 100%.")]
    [SerializeField] private float baseFlareIntensity = 1.2f;

    [Tooltip("Esponente di scala dimensionale dell'alone in base alla superficie visibile (0.5 = radice quadrata / ottica naturale, 1.0 = lineare).")]
    [Range(0.2f, 2.0f)]
    [SerializeField] private float coronaSizePower = 0.5f;

    [Tooltip("Esponente di intensita' luminosa dell'alone in base alla superficie visibile (1.0 = lineare, 1.5 = contrasto cinematografico morbido).")]
    [Range(0.5f, 3.0f)]
    [SerializeField] private float coronaIntensityPower = 1.0f;

    [Tooltip("Velocita' di transizione per la visibilita' dell'alone (25 = molto reattivo e fluido senza scatti).")]
    [Range(1f, 50f)]
    [SerializeField] private float coronaTransitionSpeed = 25f;

    [Tooltip("Se attivo, riduce proporzionalmente l'alone e il flare anche quando il disco solare esce dai bordi dello schermo.")]
    [SerializeField] private bool enableScreenFrustumOcclusion = true;

    [Tooltip("Margine morbido di dissolvenza ai bordi del viewport (0 = raggio netto disco solare, 0.03 = bordo cinematografico morbido).")]
    [Range(0f, 0.2f)]
    [SerializeField] private float screenEdgeMargin = 0.03f;

    [Tooltip("Permette di visualizzare l'anteprima dell'eclissi anche nell'editor a gioco fermo. Se disattivato, il Sole rimane sempre visibile in Edit Mode.")]
    [SerializeField] private bool previewInEditMode = false;

    [Header("--- OCCLUSIONE ED ECLISSI PLANETARIA ---")]
    [Tooltip("Se attivo, calcola geometricamente l'eclissi quando il Sole transita dietro al pianeta.")]
    [SerializeField] private bool enablePlanetOcclusion = true;

    [Tooltip("Raggio geometrico del corpo solido del pianeta (ignora l'atmosfera trasparente per consentire alla corona e ai raggi di risplendere fin dal limbo solido).")]
    [SerializeField] private float planetRadius = 1.0f;

    [Tooltip("Verifica aggiuntiva con Physics Linecast (utile per stazioni spaziali o collisori complessi).")]
    [SerializeField] private bool usePhysicsRaycast = false;

    [Tooltip("LayerMask per il raycast di fisica opzionale.")]
    [SerializeField] private LayerMask occlusionLayers = ~0;

    [Header("--- INQUADRATURA SOLE (VIEWPORT FRAMING PER STELLE) ---")]
    [Tooltip("Raggio normalizzato dal centro dello schermo entro cui il Sole provoca l'abbaglio totale (100% stelle spente).")]
    [Range(0.05f, 0.6f)]
    [SerializeField] private float fullFramingRadius = 0.22f;

    [Tooltip("Raggio normalizzato oltre il quale il Sole non influisce piu' sulla volta stellare (100% stelle visibili).")]
    [Range(0.2f, 1.2f)]
    [SerializeField] private float maxFramingRadius = 0.60f;

    [Tooltip("Corregge la distanza per l'Aspect Ratio dello schermo (consigliato su mobile verticale/portrait).")]
    [SerializeField] private bool correctAspectRatio = true;

    [Header("--- DINAMICA DI ADATTAMENTO DELLA VOLTA CELESTE ---")]
    [Tooltip("Velocita' di dissolvenza delle stelle quando si inquadra il Sole (abbagliamento rapido).")]
    [Range(0.5f, 10f)]
    [SerializeField] private float enterAdaptationSpeed = 2.8f;

    [Tooltip("Velocita' di riemersione delle stelle quando si torna a guardare lo spazio profondo.")]
    [Range(0.2f, 5f)]
    [SerializeField] private float exitAdaptationSpeed = 1.1f;

    [Tooltip("Luminosita' minima residua delle stelle quando il Sole e' pienamente inquadrato.")]
    [Range(0f, 0.2f)]
    [SerializeField] private float minStarBrightness = 0.0f;

    [Header("--- MONITORAGGIO STATO IN TEMPO REALE ---")]
    [Tooltip("Percentuale totale di superficie del disco solare visibile [0..1] (prodotto di eclissi e schermo).")]
    [Range(0f, 1f)]
    [SerializeField] private float currentSunDiskVisibility = 1f;

    [Tooltip("Percentuale di disco solare non coperto dal pianeta [0..1].")]
    [Range(0f, 1f)]
    [SerializeField] private float currentPlanetVisibility = 1f;

    [Tooltip("Percentuale di disco solare visibile a schermo [0..1].")]
    [Range(0f, 1f)]
    [SerializeField] private float currentScreenVisibility = 1f;

    [Tooltip("Grado di abbagliamento solare per la volta celeste (0 = buio profondo, 1 = sole pienamente inquadrato).")]
    [Range(0f, 1f)]
    [SerializeField] private float currentSunBlinding = 0f;

    [Tooltip("Percentuale di visibilita' attuale delle stelle.")]
    [Range(0f, 1f)]
    [SerializeField] private float currentStarVisibility = 1f;

    [Tooltip("Indica se il sole e' attualmente in eclissi (coperto dal pianeta).")]
    [SerializeField] private bool isSunOccluded = false;

    // ID delle proprieta' shader
    private static readonly int BaseColorPropID = Shader.PropertyToID("_BaseColor");
    private static readonly int NebulaColorPropID = Shader.PropertyToID("_NebulaColor");
    private static readonly int SunDiskVisibilityPropID = Shader.PropertyToID("_SunDiskVisibility");
    private static readonly int OverallIntensityPropID = Shader.PropertyToID("_OverallIntensity");
    private static readonly int CoronaIntensityPropID = Shader.PropertyToID("_CoronaIntensity");
    private static readonly int RayIntensityPropID = Shader.PropertyToID("_RayIntensity");
    private static readonly int CrossIntensityPropID = Shader.PropertyToID("_CrossIntensity");
    private static readonly int StreakIntensityPropID = Shader.PropertyToID("_StreakIntensity");
    private static readonly int MaxOutputLumaPropID = Shader.PropertyToID("_MaxOutputLuma");
    private static readonly int RayAngleOffsetPropID = Shader.PropertyToID("_RayAngleOffset");
    private static readonly int RayLengthDynamicsPropID = Shader.PropertyToID("_RayLengthDynamics");
    private static readonly int RotationSpeedPropID = Shader.PropertyToID("_RotationSpeed");
    private static readonly int PlanetCenterWSPropID = Shader.PropertyToID("_PlanetCenterWS");
    private static readonly int PlanetRadiusPropID = Shader.PropertyToID("_PlanetRadius");
    private static readonly int PlanetOcclusionEnabledPropID = Shader.PropertyToID("_PlanetOcclusionEnabled");

    private Material _skyMaterialInstance;
    private Color _originalBaseColor = new Color(2.433572f, 2.433572f, 2.433572f, 1f);
    private Color _originalNebulaColor = Color.white;
    private bool _hasOriginalColors = false;
    private bool _isExternallySuppressed = false;
    private MaterialPropertyBlock _coronaPropertyBlock;
    private PlanetGenerator _cachedPlanetGenerator;
    private bool _hasInitializedVisibility = false;

    // Cache per evitare aggiornamenti continui di MaterialPropertyBlock e SkyMaterial a camera ferma
    private float _lastAppliedCoronaVis = -1f;
    private float _lastAppliedRayOffset = float.NaN;
    private Vector3 _lastAppliedPlanetCenter = new Vector3(float.NaN, 0f, 0f);
    private float _lastAppliedPlanetRadius = -1f;
    private float _lastAppliedStarVis = -1f;

    public Color OriginalBaseColor => _originalBaseColor;
    public Color OriginalNebulaColor => _originalNebulaColor;

    public void SetOriginalNebulaColor(Color nebulaTint)
    {
        _originalNebulaColor = nebulaTint;
        _hasOriginalColors = true;
    }

    public void SetExternalSuppression(bool suppressed)
    {
        _isExternallySuppressed = suppressed;
    }

    public float HaloSize { get => haloSize; set => haloSize = Mathf.Clamp(value, 1f, 50f); }
    public float HaloOverallIntensity { get => haloOverallIntensity; set => haloOverallIntensity = Mathf.Max(0.1f, value); }
    public float HaloCoronaIntensity { get => haloCoronaIntensity; set => haloCoronaIntensity = Mathf.Max(0f, value); }
    public float HaloRayIntensity { get => haloRayIntensity; set => haloRayIntensity = Mathf.Max(0f, value); }
    public float HaloCrossIntensity { get => haloCrossIntensity; set => haloCrossIntensity = Mathf.Max(0f, value); }
    public float HaloStreakIntensity { get => haloStreakIntensity; set => haloStreakIntensity = Mathf.Max(0f, value); }
    public float HaloMaxLumaClamp { get => haloMaxLumaClamp; set => haloMaxLumaClamp = Mathf.Clamp(value, 1f, 20f); }
    public float CameraRayTrackRatio { get => cameraRayTrackRatio; set => cameraRayTrackRatio = Mathf.Clamp(value, 0f, 3f); }
    public float RayLengthDynamics { get => rayLengthDynamics; set => rayLengthDynamics = Mathf.Clamp(value, 0f, 0.5f); }
    public float IdleRotationSpeed { get => idleRotationSpeed; set => idleRotationSpeed = Mathf.Clamp(value, 0f, 0.1f); }
    public bool PreviewInEditMode { get => previewInEditMode; set => previewInEditMode = value; }

    public float CurrentSunDiskVisibility => currentSunDiskVisibility;
    public float CurrentPlanetVisibility => currentPlanetVisibility;
    public float CurrentScreenVisibility => currentScreenVisibility;
    public float CurrentSunBlinding => currentSunBlinding;
    public float CurrentStarVisibility => currentStarVisibility;
    public bool IsSunOccluded => isSunOccluded;
    public BrightStarsLayerController BrightStarsLayer { get => brightStarsLayer; set => brightStarsLayer = value; }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        AutoDetectReferences();
        CacheOriginalSkyColors();
    }

    private void OnEnable()
    {
        AutoDetectReferences();
        CacheOriginalSkyColors();
        ResetVisualUpdateCaches();
    }

    private void OnDisable()
    {
        RestoreSkyColors();
        RestoreCoronaState();
        ResetVisualUpdateCaches();
    }

    private void ResetVisualUpdateCaches()
    {
        _lastAppliedCoronaVis = -1f;
        _lastAppliedRayOffset = float.NaN;
        _lastAppliedPlanetCenter = new Vector3(float.NaN, 0f, 0f);
        _lastAppliedPlanetRadius = -1f;
        _lastAppliedStarVis = -1f;
    }

    private void OnDestroy()
    {
        RestoreSkyColors();
        RestoreCoronaState();
    }

    private void Update()
    {
        if (targetCamera == null || sunTransform == null || skyRenderer == null || sunCoronaTransform == null)
        {
            AutoDetectReferences();
            if (targetCamera == null || sunTransform == null || skyRenderer == null) return;
        }

        if (_isExternallySuppressed)
        {
            return;
        }

        // In Edit Mode, a meno che non sia attiva l'anteprima esplicita,
        // garantiamo che tutti gli effetti solari siano sempre visibili al 100% e mai azzerati!
        if (!Application.isPlaying && !previewInEditMode)
        {
            RestoreCoronaState();
            RestoreSkyColors();
            return;
        }

        float dt = Application.isPlaying ? Time.deltaTime : 0.033f;

        // 1. Calcolo geometrico della percentuale esatta di superficie del disco solare visibile
        float targetSunDiskVis = CalculateSunDiskVisibility(out currentPlanetVisibility, out currentScreenVisibility);
        isSunOccluded = (currentPlanetVisibility < 0.01f);

        // Interpolazione morbida della visibilita' (snap immediato al primo frame per evitare flash iniziali)
        if (!_hasInitializedVisibility && Application.isPlaying)
        {
            currentSunDiskVisibility = targetSunDiskVis;
            _hasInitializedVisibility = true;
        }
        else
        {
            currentSunDiskVisibility = Mathf.MoveTowards(currentSunDiskVisibility, targetSunDiskVis, coronaTransitionSpeed * dt);
        }

        // 2. Modulazione delle dimensioni (scale) e dell'intensita' luminosa dell'alone e del Lens Flare
        ApplyCoronaModulation(currentSunDiskVisibility);

        // 3. Adattamento dell'esposizione della volta stellare (SkySphere)
        float targetBlinding = CalculateTargetBlinding(currentSunDiskVisibility);
        float speed = (targetBlinding > currentSunBlinding) ? enterAdaptationSpeed : exitAdaptationSpeed;
        currentSunBlinding = Mathf.MoveTowards(currentSunBlinding, targetBlinding, speed * dt);
        currentStarVisibility = 1.0f - currentSunBlinding;

        ApplySkyExposure(currentStarVisibility);
    }

    private void OnValidate()
    {
        haloSize = Mathf.Clamp(haloSize, 1f, 50f);
        haloOverallIntensity = Mathf.Max(0.1f, haloOverallIntensity);
        haloCoronaIntensity = Mathf.Max(0f, haloCoronaIntensity);
        haloRayIntensity = Mathf.Max(0f, haloRayIntensity);
        haloCrossIntensity = Mathf.Max(0f, haloCrossIntensity);
        haloStreakIntensity = Mathf.Max(0f, haloStreakIntensity);
        haloMaxLumaClamp = Mathf.Clamp(haloMaxLumaClamp, 1f, 20f);
        cameraRayTrackRatio = Mathf.Clamp(cameraRayTrackRatio, 0f, 3f);
        rayLengthDynamics = Mathf.Clamp(rayLengthDynamics, 0f, 0.5f);
        idleRotationSpeed = Mathf.Clamp(idleRotationSpeed, 0f, 0.1f);

        // In Edit Mode, aggiorna direttamente il materiale e il transform per salvare su disco
        if (!Application.isPlaying && sunCoronaRenderer != null && sunCoronaRenderer.sharedMaterial != null)
        {
            Material mat = sunCoronaRenderer.sharedMaterial;
            if (mat.HasProperty(OverallIntensityPropID)) mat.SetFloat(OverallIntensityPropID, haloOverallIntensity);
            if (mat.HasProperty(CoronaIntensityPropID)) mat.SetFloat(CoronaIntensityPropID, haloCoronaIntensity);
            if (mat.HasProperty(RayIntensityPropID)) mat.SetFloat(RayIntensityPropID, haloRayIntensity);
            if (mat.HasProperty(CrossIntensityPropID)) mat.SetFloat(CrossIntensityPropID, haloCrossIntensity);
            if (mat.HasProperty(StreakIntensityPropID)) mat.SetFloat(StreakIntensityPropID, haloStreakIntensity);
            if (mat.HasProperty(MaxOutputLumaPropID)) mat.SetFloat(MaxOutputLumaPropID, haloMaxLumaClamp);
            if (mat.HasProperty(RayAngleOffsetPropID)) mat.SetFloat(RayAngleOffsetPropID, CalculateCameraOrbitAngle() * cameraRayTrackRatio);
            if (mat.HasProperty(RayLengthDynamicsPropID)) mat.SetFloat(RayLengthDynamicsPropID, rayLengthDynamics);
            if (mat.HasProperty(RotationSpeedPropID)) mat.SetFloat(RotationSpeedPropID, idleRotationSpeed);
            if (mat.HasProperty(PlanetCenterWSPropID) && planetTransform != null)
            {
                ResolveEffectivePlanetMetrics(out Vector3 effCenter, out float effRadius);
                mat.SetVector(PlanetCenterWSPropID, effCenter);
                mat.SetFloat(PlanetRadiusPropID, effRadius);
                mat.SetFloat(PlanetOcclusionEnabledPropID, enablePlanetOcclusion ? 1.0f : 0.0f);
            }
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(mat);
#endif
            if (sunCoronaTransform != null)
            {
                sunCoronaTransform.localScale = new Vector3(haloSize, haloSize, haloSize);
            }
        }

        // Sincronizza con SunHaloController se presente
        if (sunCoronaTransform != null)
        {
            var haloCtrl = sunCoronaTransform.GetComponent<SunHaloController>();
            if (haloCtrl != null)
            {
                haloCtrl.SyncFromAdapter(haloSize, haloOverallIntensity, haloCoronaIntensity, haloRayIntensity, haloCrossIntensity, haloStreakIntensity, haloMaxLumaClamp, cameraRayTrackRatio, rayLengthDynamics, idleRotationSpeed);
            }
        }
    }

    /// <summary>
    /// Sincronizzazione invocata da SunHaloController quando l'utente modifica i controlli su Sun_Corona.
    /// </summary>
    public void SyncFromHaloController(float size, float overall, float corona, float rays, float cross, float streak, float maxLuma, float trackRatio = 0.6f, float lengthDyn = 0.2f, float idleSpeed = 0f)
    {
        haloSize = size;
        haloOverallIntensity = overall;
        haloCoronaIntensity = corona;
        haloRayIntensity = rays;
        haloCrossIntensity = cross;
        haloStreakIntensity = streak;
        haloMaxLumaClamp = maxLuma;
        cameraRayTrackRatio = trackRatio;
        rayLengthDynamics = lengthDyn;
        idleRotationSpeed = idleSpeed;
    }

    /// <summary>
    /// Calcola la percentuale esatta [0..1] di superficie del disco solare visibile alla telecamera.
    /// Utilizza la formula geometrica rigorosa del segmento circolare per l'occlusione del bordo planetario
    /// e la proiezione prospettica a schermo per i margini del viewport.
    /// </summary>
    public float CalculateSunDiskVisibility(out float planetVis, out float screenVis)
    {
        planetVis = 1.0f;
        screenVis = 1.0f;

        if (targetCamera == null || sunTransform == null)
            return 0.0f;

        Vector3 camPos = targetCamera.transform.position;
        Vector3 sunPos = sunTransform.position;
        Vector3 toSun = sunPos - camPos;
        float sunDist = toSun.magnitude;

        if (sunDist < 0.001f) return 0f;
        Vector3 sunDir = toSun / sunDist;

        // Raggio reale in world space del disco solare
        float actualSunRadius = sunDiskRadius;
        if (actualSunRadius <= 0f)
        {
            actualSunRadius = sunTransform.lossyScale.x * 0.5f;
        }
        if (actualSunRadius <= 0.001f) actualSunRadius = 1.5f;

        // 1. CALCOLO OCCLUSIONE PLANETARIA (Eclissi analitica a costo zero)
        if (enablePlanetOcclusion && planetTransform != null)
        {
            ResolveEffectivePlanetMetrics(out Vector3 planetPos, out float effectivePlanetRadius);
            Vector3 toPlanet = planetPos - camPos;
            float projDistance = Vector3.Dot(toPlanet, sunDir);

            // Il pianeta deve trovarsi tra la telecamera e il Sole
            if (projDistance > 0f && projDistance < sunDist)
            {
                Vector3 closestPointOnRay = camPos + (sunDir * projDistance);
                float distFromPlanetCenter = Vector3.Distance(closestPointOnRay, planetPos);

                // Raggio apparente proiettato del disco solare alla distanza del pianeta
                float sunProjectedRadius = actualSunRadius * (projDistance / sunDist);
                sunProjectedRadius = Mathf.Max(sunProjectedRadius, 0.0001f);

                if (distFromPlanetCenter <= effectivePlanetRadius - sunProjectedRadius)
                {
                    // Eclissi totale: il disco solare e' interamente dietro al pianeta
                    planetVis = 0.0f;
                }
                else if (distFromPlanetCenter >= effectivePlanetRadius + sunProjectedRadius)
                {
                    // Sole completamente libero e visibile
                    planetVis = 1.0f;
                }
                else
                {
                    // Eclissi parziale: calcolo analitico dell'area del segmento circolare visibile.
                    // x = distanza del centro solare dal limbo del pianeta in unita' di raggio solare [-1..1]
                    float x = Mathf.Clamp((distFromPlanetCenter - effectivePlanetRadius) / sunProjectedRadius, -1f, 1f);
                    // Formula esatta dell'area del segmento circolare: Area = 1/PI * (acos(-x) + x * sqrt(1 - x^2))
                    planetVis = (Mathf.Acos(-x) + x * Mathf.Sqrt(1f - (x * x))) / Mathf.PI;
                    planetVis = Mathf.Clamp01(planetVis);
                }
            }

            // Controllo opzionale con Linecast per ostacoli collisori generici
            if (planetVis > 0f && usePhysicsRaycast)
            {
                if (Physics.Linecast(camPos, sunPos, out RaycastHit hit, occlusionLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform != sunTransform && (sunCoronaTransform == null || hit.transform != sunCoronaTransform))
                    {
                        planetVis = 0.0f;
                    }
                }
            }
        }

        // 2. CALCOLO VISIBILITA' A SCHERMO (Screen Frustum / Viewport)
        if (enableScreenFrustumOcclusion)
        {
            Vector3 vp = targetCamera.WorldToViewportPoint(sunPos);

            // Se il Sole e' dietro la camera, non e' a schermo
            if (vp.z <= 0f)
            {
                screenVis = 0.0f;
            }
            else
            {
                // Calcola il raggio apparente del disco solare in coordinate normalizzate [0..1]
                float rVpY;
                if (targetCamera.orthographic)
                {
                    rVpY = actualSunRadius / (2.0f * targetCamera.orthographicSize);
                }
                else
                {
                    float halfFovRad = targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
                    float frustumHeightAtSun = 2.0f * vp.z * Mathf.Tan(halfFovRad);
                    rVpY = actualSunRadius / frustumHeightAtSun;
                }
                float rVpX = rVpY / Mathf.Max(0.001f, targetCamera.aspect);

                // Margine morbido opzionale per bordi cinematografici
                float totalRX = rVpX + screenEdgeMargin;
                float totalRY = rVpY + screenEdgeMargin;

                // Calcolo frazione visibile rispetto a ciascuno dei 4 bordi dello schermo
                float visLeft = ComputeEdgeAreaVisibility(vp.x, totalRX);
                float visRight = ComputeEdgeAreaVisibility(1.0f - vp.x, totalRX);
                float visBottom = ComputeEdgeAreaVisibility(vp.y, totalRY);
                float visTop = ComputeEdgeAreaVisibility(1.0f - vp.y, totalRY);

                screenVis = Mathf.Clamp01(visLeft * visRight * visBottom * visTop);
            }
        }

        return Mathf.Clamp01(planetVis * screenVis);
    }

    private static float ComputeEdgeAreaVisibility(float centerDistFromEdge, float radius)
    {
        if (radius <= 0.00001f)
            return centerDistFromEdge >= 0f ? 1.0f : 0.0f;

        if (centerDistFromEdge >= radius)
            return 1.0f;
        if (centerDistFromEdge <= -radius)
            return 0.0f;

        float x = Mathf.Clamp(centerDistFromEdge / radius, -1f, 1f);
        return (Mathf.Acos(-x) + x * Mathf.Sqrt(1f - (x * x))) / Mathf.PI;
    }

    /// <summary>
    /// Calcola la posizione angolare (in radianti) della telecamera attorno al baricentro (pianeta o stella)
    /// combinando l'azimuth orizzontale orbitale e l'inclinazione verticale (elevazione).
    /// </summary>
    public float CalculateCameraOrbitAngle()
    {
        if (targetCamera == null) return 0f;

        Transform pivot = (planetTransform != null) ? planetTransform : sunTransform;
        Vector3 pivotPos = (pivot != null) ? pivot.position : Vector3.zero;
        Vector3 toCam = targetCamera.transform.position - pivotPos;
        float distSq = toCam.sqrMagnitude;

        if (distSq < 0.001f)
        {
            return (targetCamera.transform.eulerAngles.y + targetCamera.transform.eulerAngles.x * 0.5f) * Mathf.Deg2Rad;
        }

        float toCamDist = Mathf.Sqrt(distSq);
        float azimuth = Mathf.Atan2(toCam.x, toCam.z);
        float elevation = Mathf.Asin(Mathf.Clamp(toCam.y / toCamDist, -1f, 1f));

        return (azimuth + elevation * 0.5f);
    }

    /// <summary>
    /// Modula dinamicamente le dimensioni (localScale) e l'intensita' luminosa del GameObject Sun_Corona e del LensFlare.
    /// </summary>
    private void ApplyCoronaModulation(float visFraction)
    {
        bool isVisible = visFraction > 0.0001f;

        float orbitAngle = isVisible ? CalculateCameraOrbitAngle() : 0f;
        float rayOffset = orbitAngle * cameraRayTrackRatio;

        Vector3 effCenter = Vector3.zero;
        float effRadius = 0f;
        if (isVisible && enablePlanetOcclusion && planetTransform != null)
        {
            ResolveEffectivePlanetMetrics(out effCenter, out effRadius);
        }

        if (Application.isPlaying &&
            Mathf.Abs(visFraction - _lastAppliedCoronaVis) < 0.0002f &&
            (!isVisible || (Mathf.Abs(rayOffset - _lastAppliedRayOffset) < 0.0002f &&
                            (effCenter - _lastAppliedPlanetCenter).sqrMagnitude < 1e-6f &&
                            Mathf.Abs(effRadius - _lastAppliedPlanetRadius) < 0.0002f)))
        {
            return;
        }

        _lastAppliedCoronaVis = visFraction;
        _lastAppliedRayOffset = rayOffset;
        _lastAppliedPlanetCenter = effCenter;
        _lastAppliedPlanetRadius = effRadius;

        float sizeFactor = isVisible ? Mathf.Pow(visFraction, coronaSizePower) : 0f;
        float intensityFactor = isVisible ? Mathf.Pow(visFraction, coronaIntensityPower) : 0f;

        // 1. Modula le dimensioni fisiche del billboard Sun_Corona
        if (sunCoronaTransform != null)
        {
            sunCoronaTransform.localScale = new Vector3(haloSize, haloSize, haloSize) * sizeFactor;
        }

        // 2. Modula la luminosita' del materiale via MaterialPropertyBlock (senza modificare l'asset su disco a runtime)
        if (sunCoronaRenderer != null)
        {
            if (isVisible)
            {
                if (!sunCoronaRenderer.enabled) sunCoronaRenderer.enabled = true;

                if (_coronaPropertyBlock == null)
                    _coronaPropertyBlock = new MaterialPropertyBlock();

                sunCoronaRenderer.GetPropertyBlock(_coronaPropertyBlock);
                _coronaPropertyBlock.SetFloat(OverallIntensityPropID, haloOverallIntensity);
                _coronaPropertyBlock.SetFloat(CoronaIntensityPropID, haloCoronaIntensity);
                _coronaPropertyBlock.SetFloat(RayIntensityPropID, haloRayIntensity);
                _coronaPropertyBlock.SetFloat(CrossIntensityPropID, haloCrossIntensity);
                _coronaPropertyBlock.SetFloat(StreakIntensityPropID, haloStreakIntensity);
                _coronaPropertyBlock.SetFloat(MaxOutputLumaPropID, haloMaxLumaClamp);
                _coronaPropertyBlock.SetFloat(SunDiskVisibilityPropID, intensityFactor);
                _coronaPropertyBlock.SetFloat(RayAngleOffsetPropID, rayOffset);
                _coronaPropertyBlock.SetFloat(RayLengthDynamicsPropID, rayLengthDynamics);
                _coronaPropertyBlock.SetFloat(RotationSpeedPropID, idleRotationSpeed);

                // Occlusione analitica del corpo planetario per il billboard della corona
                if (enablePlanetOcclusion && planetTransform != null)
                {
                    _coronaPropertyBlock.SetVector(PlanetCenterWSPropID, effCenter);
                    _coronaPropertyBlock.SetFloat(PlanetRadiusPropID, effRadius);
                    _coronaPropertyBlock.SetFloat(PlanetOcclusionEnabledPropID, 1.0f);
                }
                else
                {
                    _coronaPropertyBlock.SetFloat(PlanetOcclusionEnabledPropID, 0.0f);
                }

                sunCoronaRenderer.SetPropertyBlock(_coronaPropertyBlock);
            }
            else
            {
                // Disattiva il renderer durante l'eclissi totale ESCLUSIVAMENTE in Play Mode per azzerare overdraw e draw call su mobile!
                if (Application.isPlaying && sunCoronaRenderer.enabled) sunCoronaRenderer.enabled = false;
            }
        }

        // 3. Modula il Lens Flare SRP
        if (sunLensFlare != null)
        {
            float targetFlare = isVisible ? (baseFlareIntensity * intensityFactor) : 0f;
            sunLensFlare.intensity = targetFlare;
            if (Application.isPlaying)
            {
                sunLensFlare.enabled = (targetFlare > 0.001f);
            }
        }
    }

    /// <summary>
    /// Calcola il fattore di abbagliamento [0..1] per l'attenuazione delle stelle.
    /// </summary>
    private float CalculateTargetBlinding(float visibleSunFraction)
    {
        if (visibleSunFraction < 0.001f)
            return 0f;

        Vector3 sunPos = sunTransform.position;
        Vector3 vp = targetCamera.WorldToViewportPoint(sunPos);

        if (vp.z <= 0f)
            return 0f;

        Vector2 screenOffset = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
        if (correctAspectRatio && Screen.height > 0)
        {
            screenOffset.x *= (float)Screen.width / Screen.height;
        }

        float distFromCenter = screenOffset.magnitude;

        float framingIntensity = 0f;
        if (distFromCenter <= fullFramingRadius)
        {
            framingIntensity = 1.0f;
        }
        else if (distFromCenter < maxFramingRadius)
        {
            float t = (maxFramingRadius - distFromCenter) / (maxFramingRadius - fullFramingRadius);
            framingIntensity = Mathf.SmoothStep(0f, 1f, t);
        }

        return Mathf.Clamp01(framingIntensity * visibleSunFraction);
    }

    private void ApplySkyExposure(float starVisibility)
    {
        if (Application.isPlaying && Mathf.Abs(starVisibility - _lastAppliedStarVis) < 0.0002f)
        {
            return;
        }
        _lastAppliedStarVis = starVisibility;

        Material mat = GetSkyMaterial();
        if (mat == null) return;

        float factor = Mathf.Lerp(minStarBrightness, 1.0f, starVisibility);
        Color dimmedBase = _originalBaseColor * factor;
        dimmedBase.a = _originalBaseColor.a;

        if (mat.HasProperty(BaseColorPropID))
        {
            mat.SetColor(BaseColorPropID, dimmedBase);
        }

        if (mat.HasProperty(NebulaColorPropID))
        {
            Color dimmedNebula = _originalNebulaColor * factor;
            dimmedNebula.a = _originalNebulaColor.a;
            mat.SetColor(NebulaColorPropID, dimmedNebula);
        }

        if (brightStarsLayer != null)
        {
            // Le stelle maggiori di 1ª magnitudine rimangono percepibili più a lungo 
            // rispetto al pulviscolo di fondo quando la pupilla/sensore si adatta al Sole
            float brightFactor = Mathf.Pow(starVisibility, brightStarSolarResistance);
            brightStarsLayer.SetExposure(brightFactor);
        }
    }

    private Material GetSkyMaterial()
    {
        if (skyRenderer == null) return null;

        if (Application.isPlaying)
        {
            if (_skyMaterialInstance == null)
            {
                _skyMaterialInstance = skyRenderer.material;
            }
            return _skyMaterialInstance;
        }
        else
        {
            return skyRenderer.sharedMaterial;
        }
    }

    private void CacheOriginalSkyColors()
    {
        Material mat = (skyRenderer != null) ? (Application.isPlaying ? skyRenderer.material : skyRenderer.sharedMaterial) : null;
        if (mat != null && !_hasOriginalColors)
        {
            if (mat.HasProperty(BaseColorPropID))
            {
                Color col = mat.GetColor(BaseColorPropID);
                if (col.r > 0.01f || col.g > 0.01f || col.b > 0.01f)
                {
                    _originalBaseColor = col;
                }
            }
            if (mat.HasProperty(NebulaColorPropID))
            {
                Color neb = mat.GetColor(NebulaColorPropID);
                if (neb.r > 0.01f || neb.g > 0.01f || neb.b > 0.01f)
                {
                    _originalNebulaColor = neb;
                }
            }
            _hasOriginalColors = true;
        }
    }

    private void RestoreSkyColors()
    {
        if (_hasOriginalColors && skyRenderer != null)
        {
            Material mat = Application.isPlaying ? _skyMaterialInstance : skyRenderer.sharedMaterial;
            if (mat != null)
            {
                if (mat.HasProperty(BaseColorPropID))
                {
                    mat.SetColor(BaseColorPropID, _originalBaseColor);
                }
                if (mat.HasProperty(NebulaColorPropID))
                {
                    mat.SetColor(NebulaColorPropID, _originalNebulaColor);
                }
            }
        }
        if (brightStarsLayer != null)
        {
            brightStarsLayer.SetExposure(1f);
        }

        currentSunBlinding = 0f;
        currentStarVisibility = 1f;
    }

    private void RestoreCoronaState()
    {
        if (sunCoronaTransform != null)
        {
            sunCoronaTransform.localScale = new Vector3(haloSize, haloSize, haloSize);
        }

        if (sunCoronaRenderer != null)
        {
            sunCoronaRenderer.enabled = true;
            if (_coronaPropertyBlock != null)
            {
                _coronaPropertyBlock.SetFloat(SunDiskVisibilityPropID, 1.0f);
                if (planetTransform != null && enablePlanetOcclusion)
                {
                    ResolveEffectivePlanetMetrics(out Vector3 effCenter, out float effRadius);
                    _coronaPropertyBlock.SetVector(PlanetCenterWSPropID, effCenter);
                    _coronaPropertyBlock.SetFloat(PlanetRadiusPropID, effRadius);
                    _coronaPropertyBlock.SetFloat(PlanetOcclusionEnabledPropID, 1.0f);
                }
                sunCoronaRenderer.SetPropertyBlock(_coronaPropertyBlock);
            }
        }

        if (sunLensFlare != null)
        {
            sunLensFlare.enabled = true;
            sunLensFlare.intensity = baseFlareIntensity;
        }

        currentSunDiskVisibility = 1f;
        currentPlanetVisibility = 1f;
        currentScreenVisibility = 1f;
        isSunOccluded = false;
    }

    /// <summary>
    /// Trova e collega automaticamente tutti i componenti e oggetti necessari nella scena.
    /// </summary>
    public void AutoDetectReferences()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null) targetCamera = FindFirstObjectByType<Camera>();
        }

        if (sunTransform == null)
        {
            GameObject sunMesh = GameObject.Find("Sun_Mesh");
            if (sunMesh != null)
            {
                sunTransform = sunMesh.transform;
            }
            else
            {
                GameObject sunLight = GameObject.Find("Sun_Light");
                if (sunLight != null) sunTransform = sunLight.transform;
            }
        }

        if (sunCoronaTransform == null && sunTransform != null)
        {
            Transform coronaChild = sunTransform.Find("Sun_Corona");
            if (coronaChild != null)
            {
                sunCoronaTransform = coronaChild;
            }
            else
            {
                GameObject coronaGO = GameObject.Find("Sun_Corona");
                if (coronaGO != null) sunCoronaTransform = coronaGO.transform;
            }
        }

        if (sunCoronaRenderer == null && sunCoronaTransform != null)
        {
            sunCoronaRenderer = sunCoronaTransform.GetComponent<MeshRenderer>();
        }

        // Sincronizzazione prioritaria:
        // 1. Se SunHaloController e' presente su Sun_Corona, adottiamo i suoi valori impostati dall'utente!
        if (sunCoronaTransform != null)
        {
            var haloCtrl = sunCoronaTransform.GetComponent<SunHaloController>();
            if (haloCtrl != null)
            {
                haloSize = haloCtrl.haloSize;
                haloOverallIntensity = haloCtrl.overallIntensity;
                haloCoronaIntensity = haloCtrl.coronaIntensity;
                haloRayIntensity = haloCtrl.rayIntensity;
                haloCrossIntensity = haloCtrl.crossIntensity;
                haloStreakIntensity = haloCtrl.streakIntensity;
                haloMaxLumaClamp = haloCtrl.maxLumaClamp;
                cameraRayTrackRatio = haloCtrl.cameraRayTrackRatio;
                rayLengthDynamics = haloCtrl.rayLengthDynamics;
                idleRotationSpeed = haloCtrl.idleRotationSpeed;
            }
            else if (sunCoronaRenderer != null && sunCoronaRenderer.sharedMaterial != null)
            {
                Material mat = sunCoronaRenderer.sharedMaterial;
                if (mat.HasProperty(OverallIntensityPropID)) haloOverallIntensity = mat.GetFloat(OverallIntensityPropID);
                if (mat.HasProperty(CoronaIntensityPropID)) haloCoronaIntensity = mat.GetFloat(CoronaIntensityPropID);
                if (mat.HasProperty(RayIntensityPropID)) haloRayIntensity = mat.GetFloat(RayIntensityPropID);
                if (mat.HasProperty(CrossIntensityPropID)) haloCrossIntensity = mat.GetFloat(CrossIntensityPropID);
                if (mat.HasProperty(StreakIntensityPropID)) haloStreakIntensity = mat.GetFloat(StreakIntensityPropID);
                if (mat.HasProperty(MaxOutputLumaPropID)) haloMaxLumaClamp = mat.GetFloat(MaxOutputLumaPropID);
                if (mat.HasProperty(RayLengthDynamicsPropID)) rayLengthDynamics = mat.GetFloat(RayLengthDynamicsPropID);
                if (mat.HasProperty(RotationSpeedPropID)) idleRotationSpeed = mat.GetFloat(RotationSpeedPropID);

                if (haloSize <= 1.0f && sunCoronaTransform.localScale.x > 1.0f)
                {
                    haloSize = sunCoronaTransform.localScale.x;
                }
            }
        }

        if (sunLensFlare == null && sunTransform != null)
        {
            sunLensFlare = sunTransform.GetComponent<LensFlareComponentSRP>();
            if (sunLensFlare != null && baseFlareIntensity <= 0f)
            {
                baseFlareIntensity = sunLensFlare.intensity > 0f ? sunLensFlare.intensity : 1.2f;
            }
        }

        if (planetTransform != null && planetTransform.GetComponent<OrbitalStructure>() != null)
        {
            planetTransform = null;
        }

        if (planetTransform == null)
        {
            if (_cachedPlanetGenerator == null)
            {
                _cachedPlanetGenerator = FindFirstObjectByType<PlanetGenerator>(FindObjectsInactive.Include);
            }

            if (_cachedPlanetGenerator != null)
            {
                planetTransform = (_cachedPlanetGenerator.transform.parent != null && _cachedPlanetGenerator.transform.parent.name.Contains("Planet"))
                    ? _cachedPlanetGenerator.transform.parent
                    : _cachedPlanetGenerator.transform;
            }
            else
            {
                GameObject planet = GameObject.Find("Planet");
                if (planet == null) planet = GameObject.FindWithTag("Planet");
                if (planet == null && PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.planetTarget != null &&
                    PlanetOrbitCamera.Instance.planetTarget.GetComponent<OrbitalStructure>() == null)
                {
                    planet = PlanetOrbitCamera.Instance.planetTarget.gameObject;
                }
                if (planet != null) planetTransform = planet.transform;
            }
        }

        SyncPlanetRadiusFromScene();

        if (skyRenderer == null)
        {
            GameObject skySphere = GameObject.Find("SkySphere");
            if (skySphere != null)
            {
                skyRenderer = skySphere.GetComponent<MeshRenderer>();
            }
        }

        if (brightStarsLayer == null)
        {
            brightStarsLayer = GetComponentInChildren<BrightStarsLayerController>();
            if (brightStarsLayer == null)
            {
                #if UNITY_2023_1_OR_NEWER
                brightStarsLayer = FindFirstObjectByType<BrightStarsLayerController>();
                #else
                brightStarsLayer = FindObjectOfType<BrightStarsLayerController>();
                #endif
            }
        }

        // Se non trovato in scena, crea automaticamente il child BrightStars_Layer sotto SkySphere
        if (brightStarsLayer == null)
        {
            Transform existingChild = transform.Find("BrightStars_Layer");
            GameObject starsObj = existingChild != null ? existingChild.gameObject : new GameObject("BrightStars_Layer");
            starsObj.transform.SetParent(transform, false);
            starsObj.transform.localPosition = Vector3.zero;
            starsObj.transform.localRotation = Quaternion.identity;
            starsObj.transform.localScale = Vector3.one;

            brightStarsLayer = starsObj.GetComponent<BrightStarsLayerController>();
            if (brightStarsLayer == null)
            {
                brightStarsLayer = starsObj.AddComponent<BrightStarsLayerController>();
            }
        }

        if (brightStarsLayer != null)
        {
            brightStarsLayer.EnsureInitialized();
        }
    }

    public void SyncPlanetRadiusFromScene()
    {
        if (planetTransform != null && planetTransform.GetComponent<OrbitalStructure>() != null)
        {
            planetTransform = null;
        }

        if (_cachedPlanetGenerator == null)
        {
            if (planetTransform != null)
            {
                _cachedPlanetGenerator = planetTransform.GetComponentInChildren<PlanetGenerator>(true);
            }
            if (_cachedPlanetGenerator == null)
            {
                _cachedPlanetGenerator = FindFirstObjectByType<PlanetGenerator>(FindObjectsInactive.Include);
            }
        }

        ResolveEffectivePlanetMetrics(out _, out float effectiveRadius);
        if (effectiveRadius > 0.05f)
        {
            float parentScale = planetTransform != null
                ? Mathf.Max(0.001f, Mathf.Max(planetTransform.lossyScale.x, Mathf.Max(planetTransform.lossyScale.y, planetTransform.lossyScale.z)))
                : 1.0f;
            planetRadius = effectiveRadius / parentScale;
        }
    }

    private void ResolveEffectivePlanetMetrics(out Vector3 effectiveCenter, out float effectiveRadius)
    {
        if (planetTransform != null && planetTransform.GetComponent<OrbitalStructure>() != null)
        {
            planetTransform = null;
        }

        if (_cachedPlanetGenerator == null)
        {
            if (planetTransform != null)
            {
                _cachedPlanetGenerator = planetTransform.GetComponentInChildren<PlanetGenerator>(true);
            }
            if (_cachedPlanetGenerator == null)
            {
                _cachedPlanetGenerator = FindFirstObjectByType<PlanetGenerator>(FindObjectsInactive.Include);
            }
        }

        if (_cachedPlanetGenerator != null)
        {
            Transform surf = _cachedPlanetGenerator.SurfaceTransform;
            if (surf != null)
            {
                effectiveCenter = surf.position;
                Vector3 lossy = surf.lossyScale;
                effectiveRadius = Mathf.Max(0.05f, Mathf.Max(lossy.x, Mathf.Max(lossy.y, lossy.z)));
                return;
            }

            effectiveCenter = planetTransform != null ? planetTransform.position : _cachedPlanetGenerator.transform.position;
            float genParentScale = planetTransform != null
                ? Mathf.Max(0.001f, Mathf.Max(planetTransform.lossyScale.x, Mathf.Max(planetTransform.lossyScale.y, planetTransform.lossyScale.z)))
                : 1.0f;
            effectiveRadius = Mathf.Max(0.05f, _cachedPlanetGenerator.CurrentRadius) * genParentScale;
            return;
        }

        effectiveCenter = planetTransform != null ? planetTransform.position : Vector3.zero;
        float maxScale = planetTransform != null
            ? Mathf.Max(0.001f, Mathf.Max(planetTransform.lossyScale.x, Mathf.Max(planetTransform.lossyScale.y, planetTransform.lossyScale.z)))
            : 1.0f;

        if (PlanetManager.Instance != null)
        {
            PlanetData pData = PlanetManager.Instance.GetCurrentPlanetData();
            if (pData != null && pData.visualData != null && pData.visualData.radius > 0.05f)
            {
                effectiveRadius = pData.visualData.radius * maxScale;
                return;
            }
        }

        if (planetTransform != null)
        {
            var sphereCol = planetTransform.GetComponent<SphereCollider>();
            if (sphereCol != null && sphereCol.radius > 0.05f)
            {
                effectiveRadius = sphereCol.radius * maxScale;
                return;
            }
        }

        effectiveRadius = Mathf.Max(0.05f, planetRadius) * maxScale;
    }

    /// <summary>
    /// Configurazione programmatica dei parametri per setup runtime o script.
    /// </summary>
    public void Configure(float fullRadius, float maxRadius, float enterSpeed, float exitSpeed, float minBrightness = 0.0f)
    {
        fullFramingRadius = Mathf.Clamp(fullRadius, 0.01f, 1f);
        maxFramingRadius = Mathf.Clamp(maxRadius, fullRadius, 2f);
        enterAdaptationSpeed = Mathf.Max(0.1f, enterSpeed);
        exitAdaptationSpeed = Mathf.Max(0.1f, exitSpeed);
        minStarBrightness = Mathf.Clamp01(minBrightness);
    }
}
