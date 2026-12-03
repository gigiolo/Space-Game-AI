using UnityEngine;
using System.Collections;

/// <summary>
/// Controlla la transizione visiva dello sfondo e degli effetti di crociera sub-luce
/// durante la fase di Trasferimento Orbitale tra pianeti in "Space Inc."
/// 
/// Rispetta la coerenza hard sci-fi:
/// 1. Le stelle all'infinito ottico rimangono stabili senza distorsioni irreali.
/// 2. Introduce lo Space Dust (pulviscolo interplanetario a bassa opacita') orientato verso la telecamera.
/// 3. Pilota l'offset UV/velocita' (_VelocityOffset) e la parallasse morbida (Mathf.Lerp).
/// </summary>
public class SpaceTransitBackgroundController : MonoBehaviour
{
    public static SpaceTransitBackgroundController Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<SpaceTransitBackgroundController>();
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static SpaceTransitBackgroundController _instance;
    private static bool _isApplicationQuitting = false;

    [Header("--- PARAMETRI CROCIERA & VELOCITA' ---")]
    [Tooltip("Velocita' di crociera a regime durante il trasferimento interplanetario.")]
    [SerializeField] private float cruiseSpeed = 5.0f;

    [Tooltip("Durata standard della transizione (interpolazione) in secondi.")]
    [SerializeField] private float defaultTransitionDuration = 3.0f;

    [Tooltip("Direzione normalizzata dello scorrimento UV / offset nel materiale.")]
    [SerializeField] private Vector2 velocityDirection = new Vector2(0f, 1f);

    [Header("--- RIFERIMENTI SFONDO ---")]
    [Tooltip("MeshRenderer della SkySphere o dello sfondo. Se nullo, viene rilevato automaticamente.")]
    [SerializeField] private MeshRenderer skyRenderer;

    [Tooltip("Transform della SkySphere. Se nullo, viene cercato automaticamente.")]
    [SerializeField] private Transform skySphereTransform;

    [Tooltip("Script Rotator associato alla SkySphere (se presente).")]
    [SerializeField] private Rotator skyRotator;

    [Header("--- PARALLASSE ROTAZIONALE (Hard Sci-Fi) ---")]
    [Tooltip("Velocita' di rotazione in orbita stazionaria (gradi/sec).")]
    [SerializeField] private Vector3 orbitRotationSpeed = new Vector3(0f, 0.5f, 0f);

    [Tooltip("Velocita' di rotazione/deriva durante la crociera interplanetaria (gradi/sec). Impostata a (0,0,0) per arrestare la rotazione durante il viaggio.")]
    [SerializeField] private Vector3 cruiseRotationSpeed = Vector3.zero;

    [Tooltip("Tempo di deriva/arresto della rotazione orbitale di fondo (in secondi, massimo 2 secondi come da specifica).")]
    [SerializeField] private float rotationDriftDuration = 2.0f;

    [Header("--- SPACE DUST (Pulviscolo Interplanetario) ---")]
    [Tooltip("ParticleSystem per il pulviscolo. Se non assegnato, puo' essere generato automaticamente.")]
    [SerializeField] private ParticleSystem spaceDustParticleSystem;

    [Tooltip("Crea automaticamente il ParticleSystem di polvere all'avvio se non assegnato.")]
    [SerializeField] private bool autoCreateDustIfMissing = true;

    [Tooltip("Dimensione delle particelle di polvere cosmica (visibilita' nello spazio profondo).")]
    [Range(0.02f, 1.0f)]
    [SerializeField] private float dustStartSize = 0.18f;

    [Tooltip("Colore ed intensita'/alpha della polvere cosmica.")]
    [SerializeField] private Color dustColor = new Color(0.85f, 0.95f, 1f, 0.85f);

    [Tooltip("Tasso di emissione massimo di particelle al secondo a velocita' di crociera.")]
    [SerializeField] private float maxDustEmissionRate = 300f;

    [Tooltip("Velocita' di scorrimento del pulviscolo cosmico (m/s).")]
    [SerializeField] private float dustStreamSpeed = 16f;

    [Tooltip("Distanza di spawn a monte della stazione verso il punto di arrivo (in metri).")]
    [SerializeField] private float dustForwardOffset = 15f;

    [Tooltip("Dimensioni della scatola di emissione (Box) per la polvere cosmica.")]
    [SerializeField] private Vector3 dustBoxDimensions = new Vector3(30f, 25f, 40f);

    [Tooltip("Direzione mondiale verso cui la stazione viaggia se non definita da InterplanetaryTransitManager.")]
    [SerializeField] private Vector3 fallbackFlightDirection = Vector3.forward;

    [Tooltip("Transform della stazione spaziale (punto focale). Se nullo, viene rilevato automaticamente.")]
    [SerializeField] private Transform stationFocusTransform;

    [Tooltip("Telecamera di riferimento opzionale. Se nulla, usa Camera.main.")]
    [SerializeField] private Camera targetCamera;

    [Header("--- INTEGRAZIONE PLANET MANAGER ---")]
    [Tooltip("Se attivo, sincronizza automaticamente la modalita' crociera con lo stato di viaggio di PlanetManager.")]
    [SerializeField] private bool autoSyncPlanetManager = true;

    [Header("--- STATO RUNTIME (Ispezione Debug) ---")]
    [SerializeField] private bool inTransit = false;
    [SerializeField] private float currentSpeed = 0f;
    [SerializeField] private float targetSpeed = 0f;
    [SerializeField] private Vector2 accumulatedVelocityOffset = Vector2.zero;

    // Shader Property IDs per ottimizzazione
    private static readonly int VelocityOffsetID = Shader.PropertyToID("_VelocityOffset");
    private static readonly int TransitStreakID = Shader.PropertyToID("_TransitStreak");
    private static readonly int BaseMapID = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexID = Shader.PropertyToID("_MainTex");
    private static readonly int NebulaColorID = Shader.PropertyToID("_NebulaColor");

    private static readonly string[] FallbackSkyTexturePaths =
    {
        "Textures/Skybox/scr00008"
    };

    private static readonly Color[] DefaultUniverseTints =
    {
        Color.white,
        new Color(0.82f, 0.93f, 1.0f, 1.0f),
        new Color(1.0f, 0.88f, 0.78f, 1.0f),
        new Color(0.86f, 0.82f, 1.0f, 1.0f),
        new Color(0.78f, 1.0f, 0.92f, 1.0f),
        new Color(1.0f, 0.82f, 0.90f, 1.0f)
    };

    // Riferimenti interni materiale e particelle
    private Material _skyMatInstance;
    private Quaternion _initialSceneSkyRotation = Quaternion.identity;
    private bool _hasCapturedInitialSkyRotation = false;
    private bool _hasVelocityOffsetProp = false;
    private bool _hasTransitStreakProp = false;
    private bool _hasBaseMapProp = false;
    private bool _hasMainTexProp = false;

    private Coroutine _transitionCoroutine;
    private Coroutine _rotationDriftCoroutine;
    private Vector3 _currentRotationSpeed;
    private Transform _dustTransform;

    #region Proprieta' Pubbliche
    public bool InTransit => inTransit;
    public float CurrentSpeed => currentSpeed;
    public MeshRenderer SkyRenderer => skyRenderer;
    public Transform SkySphereTransform => skySphereTransform;
    public float CruiseSpeed
    {
        get => cruiseSpeed;
        set => cruiseSpeed = Mathf.Max(0f, value);
    }
    public Vector2 AccumulatedOffset => accumulatedVelocityOffset;
    public ParticleSystem SpaceDustParticles => spaceDustParticleSystem;
    public Vector3 FlightDirection
    {
        get
        {
            if (InterplanetaryTransitManager.Instance != null)
            {
                return InterplanetaryTransitManager.Instance.TransitFlightDirection;
            }
            return fallbackFlightDirection.sqrMagnitude > 0.001f ? fallbackFlightDirection.normalized : Vector3.forward;
        }
    }

    public Transform GetStationFocus()
    {
        if (stationFocusTransform != null) return stationFocusTransform;
        OrbitalStructure station = FindFirstObjectByType<OrbitalStructure>();
        if (station != null)
        {
            stationFocusTransform = station.transform;
            return stationFocusTransform;
        }
        return null;
    }

    public Vector3 GetDestinationPoint(float distance = 80f)
    {
        if (InterplanetaryTransitManager.Instance != null)
        {
            return InterplanetaryTransitManager.Instance.GetDestinationPoint(distance);
        }
        Transform station = GetStationFocus();
        Vector3 origin = station != null ? station.position : Vector3.zero;
        return origin + (FlightDirection * distance);
    }
    #endregion

#if UNITY_EDITOR
    /// <summary>
    /// Metodo helper per generare e configurare il GameObject e ParticleSystem di Space Dust direttamente dall'editor.
    /// </summary>
    public void SetupDustInEditor()
    {
        if (spaceDustParticleSystem == null)
        {
            CreateDefaultSpaceDustSystem();
            UnityEditor.EditorUtility.SetDirty(this);
            if (!Application.isPlaying && gameObject.scene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
        }
    }
#endif

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        _isApplicationQuitting = false;
        cruiseRotationSpeed = Vector3.zero;

        InitializeReferences();
        InitializeMaterialProperties();
        InitializeSpaceDust();
    }

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }

        if (spaceDustParticleSystem != null && spaceDustParticleSystem.gameObject != null)
        {
            Destroy(spaceDustParticleSystem.gameObject);
        }
    }

    private void OnEnable()
    {
        if (autoSyncPlanetManager && PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnTravelStarted += HandleTravelStarted;
        }

        if (InterplanetaryTransitManager.Instance != null)
        {
            InterplanetaryTransitManager.Instance.OnTransitStarted -= HandleTransitStarted;
            InterplanetaryTransitManager.Instance.OnTransitStarted += HandleTransitStarted;

            InterplanetaryTransitManager.Instance.OnTransitCompleted -= HandleTransitCompleted;
            InterplanetaryTransitManager.Instance.OnTransitCompleted += HandleTransitCompleted;
        }
    }

    private void OnDisable()
    {
        if (autoSyncPlanetManager && PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnTravelStarted -= HandleTravelStarted;
        }

        if (InterplanetaryTransitManager.Instance != null)
        {
            InterplanetaryTransitManager.Instance.OnTransitStarted -= HandleTransitStarted;
            InterplanetaryTransitManager.Instance.OnTransitCompleted -= HandleTransitCompleted;
        }

        if (_transitionCoroutine != null)
        {
            StopCoroutine(_transitionCoroutine);
            _transitionCoroutine = null;
        }

        if (_rotationDriftCoroutine != null)
        {
            StopCoroutine(_rotationDriftCoroutine);
            _rotationDriftCoroutine = null;
        }
    }

    private void HandleTransitStarted()
    {
        SetTransitMode(true, defaultTransitionDuration);
    }

    private void HandleTransitCompleted()
    {
        SetTransitMode(false, defaultTransitionDuration);
    }

    private void Start()
    {
        // Se all'avvio il gioco si trova gia' in viaggio (es. caricamento da savegame), entriamo subito in crociera
        if (autoSyncPlanetManager && PlanetManager.Instance != null && PlanetManager.Instance.isTraveling)
        {
            SetTransitMode(true, 0f);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // 1. Monitoraggio fine transito Wormhole
        bool transitActive = (InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit)
            || (PlanetManager.Instance != null && PlanetManager.Instance.isTraveling);
        if (autoSyncPlanetManager && inTransit && !transitActive)
        {
            SetTransitMode(false, defaultTransitionDuration);
        }

        // 2. Applicazione moto continuo offset e parallasse
        if (currentSpeed > 0.0001f || inTransit)
        {
            UpdateOffsetAndParallax(dt);
        }

        // 3. Fallback rotazione se Rotator non presente
        if (skyRotator == null && skySphereTransform != null && _currentRotationSpeed != Vector3.zero)
        {
            skySphereTransform.Rotate(_currentRotationSpeed * dt, Space.World);
        }

        // 4. Posizionamento e allineamento Space Dust (solo quando attivo/in transito)
        if (inTransit || currentSpeed > 0.0001f || (spaceDustParticleSystem != null && spaceDustParticleSystem.isPlaying))
        {
            UpdateSpaceDustTransform();
        }
    }

    #region Inizializzazione
    private void InitializeReferences()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null)
            {
                targetCamera = FindFirstObjectByType<Camera>();
            }
        }

        // Cerca SkySphere se non assegnata
        if (skySphereTransform == null)
        {
            GameObject skyObj = GameObject.Find("SkySphere");
            if (skyObj != null)
            {
                skySphereTransform = skyObj.transform;
            }
        }

        // Cerca Renderer
        if (skyRenderer == null && skySphereTransform != null)
        {
            skyRenderer = skySphereTransform.GetComponent<MeshRenderer>();
        }

        // Cerca Rotator
        if (skyRotator == null && skySphereTransform != null)
        {
            skyRotator = skySphereTransform.GetComponent<Rotator>();
        }

        if (skySphereTransform != null && !_hasCapturedInitialSkyRotation)
        {
            _initialSceneSkyRotation = skySphereTransform.rotation;
            _hasCapturedInitialSkyRotation = true;
        }

        // Se il rotator e' presente, salva la velocita' iniziale come orbitale
        if (skyRotator != null && orbitRotationSpeed == Vector3.zero)
        {
            orbitRotationSpeed = skyRotator.rotationSpeed;
        }

        _currentRotationSpeed = inTransit ? cruiseRotationSpeed : orbitRotationSpeed;
        ApplyRotationSpeed(_currentRotationSpeed);
    }

    private void InitializeMaterialProperties()
    {
        if (skyRenderer != null)
        {
            _skyMatInstance = skyRenderer.material;
            if (_skyMatInstance != null)
            {
                _hasVelocityOffsetProp = _skyMatInstance.HasProperty(VelocityOffsetID);
                _hasTransitStreakProp = _skyMatInstance.HasProperty(TransitStreakID);
                _hasBaseMapProp = _skyMatInstance.HasProperty(BaseMapID);
                _hasMainTexProp = _skyMatInstance.HasProperty(MainTexID);

                if (!inTransit)
                {
                    if (_hasVelocityOffsetProp) _skyMatInstance.SetVector(VelocityOffsetID, Vector4.zero);
                    if (_hasTransitStreakProp) _skyMatInstance.SetFloat(TransitStreakID, 0f);
                }
            }
        }
    }

    private void InitializeSpaceDust()
    {
        if (spaceDustParticleSystem == null && autoCreateDustIfMissing)
        {
            CreateDefaultSpaceDustSystem();
        }

        if (spaceDustParticleSystem != null)
        {
            // Se spaceDustParticleSystem era stato creato come figlio di un oggetto a scala enorme (es. SkySphere 2000), unparentalo
            if (spaceDustParticleSystem.transform.parent != null && spaceDustParticleSystem.transform.parent.lossyScale.sqrMagnitude > 10f)
            {
                spaceDustParticleSystem.transform.SetParent(null, true);
                spaceDustParticleSystem.transform.localScale = Vector3.one;
            }

            _dustTransform = spaceDustParticleSystem.transform;
            var dustEmission = spaceDustParticleSystem.emission;
            var dustMain = spaceDustParticleSystem.main;

            // Assicuriamoci che lo spazio di simulazione sia World come da specifica
            dustMain.simulationSpace = ParticleSystemSimulationSpace.World;

            // Inizialmente emissione a 0 se siamo in orbita
            dustEmission.rateOverTime = (currentSpeed > 0f) ? maxDustEmissionRate * (currentSpeed / cruiseSpeed) : 0f;

            if (currentSpeed > 0f && !spaceDustParticleSystem.isPlaying)
            {
                spaceDustParticleSystem.Play();
            }

            UpdateSpaceDustTransform();
        }
    }

    private void CreateDefaultSpaceDustSystem()
    {
        GameObject dustObj = new GameObject("SpaceDust_Layer");
        // Non parenterizzare a SkySphere per evitare che erediti lo scale 2000 o la rotazione del rotator
        dustObj.transform.SetParent(null, false);
        dustObj.transform.localScale = Vector3.one;

        ParticleSystem ps = dustObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psRenderer = dustObj.GetComponent<ParticleSystemRenderer>();

        // Renderer configuration
        psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        psRenderer.minParticleSize = 0.001f;
        psRenderer.maxParticleSize = 0.5f;

        // Materiale particellare
        Material particleMat = FindBestParticleMaterial();
        if (particleMat != null)
        {
            psRenderer.material = particleMat;
        }

        // Main Module
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(dustStartSize * 0.75f, dustStartSize * 1.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(dustColor.r * 0.85f, dustColor.g * 0.95f, dustColor.b, dustColor.a * 0.75f),
            new Color(dustColor.r, dustColor.g, dustColor.b, dustColor.a)
        );
        main.maxParticles = 1200;
        main.loop = true;
        main.playOnAwake = false;
        main.startSpeed = new ParticleSystem.MinMaxCurve(dustStreamSpeed * 0.8f, dustStreamSpeed * 1.2f);

        // Shape Module (Box orientato lungo la rotta di volo)
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = dustBoxDimensions;
        shape.alignToDirection = false;
        shape.randomDirectionAmount = 0f;
        shape.sphericalDirectionAmount = 0f;

        // Color Over Lifetime (Morbida dissolvenza all'ingresso e all'uscita per evitare pop improvvisi)
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0.0f),
                new GradientAlphaKey(1f, 0.2f),
                new GradientAlphaKey(1f, 0.8f),
                new GradientAlphaKey(0f, 1.0f)
            }
        );
        col.color = grad;

        // Emission Module
        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        spaceDustParticleSystem = ps;
    }

    private Material FindBestParticleMaterial()
    {
        // 1. Cerca il materiale dedicato se presente nel progetto
        Material existing = Resources.Load<Material>("Mat_EngineLight");
        if (existing != null) return existing;

        // 2. Prova a creare materiale a runtime con shader URP Particles Unlit
        Shader urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (urpParticleShader == null) urpParticleShader = Shader.Find("Particles/Standard Unlit");
        if (urpParticleShader == null) urpParticleShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpParticleShader == null) urpParticleShader = Shader.Find("Sprites/Default");

        if (urpParticleShader != null)
        {
            Material mat = new Material(urpParticleShader);
            mat.name = "Mat_SpaceDust_Procedural";
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0);     // Alpha Blend
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            return mat;
        }

        return null;
    }
    #endregion

    #region Logica di Transizione
    /// <summary>
    /// Attiva o disattiva la modalita' di crociera interplanetaria con interpolazione morbida.
    /// </summary>
    /// <param name="transit">True per crociera sub-luce, False per sosta in orbita.</param>
    /// <param name="transitionDuration">Durata in secondi della transizione (default 3f).</param>
    public void SetTransitMode(bool transit, float transitionDuration = 3f)
    {
        inTransit = transit;
        targetSpeed = inTransit ? cruiseSpeed : 0f;

        if (inTransit)
        {
            // La rotazione orbitale di fondo si arresta con una dolce deriva di al massimo 2 secondi
            StopOrbitRotation(Mathf.Min(rotationDriftDuration, transitionDuration > 0f ? transitionDuration : rotationDriftDuration));
        }
        else if (transitionDuration <= 0f)
        {
            ResumeOrbitRotation(0f);
        }

        if (transitionDuration <= 0f)
        {
            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }
            currentSpeed = targetSpeed;
            ApplySpeedToEffects(currentSpeed);
        }
        else
        {
            if (_transitionCoroutine != null) StopCoroutine(_transitionCoroutine);
            _transitionCoroutine = StartCoroutine(TransitTransitionRoutine(targetSpeed, transitionDuration));
        }
    }

    /// <summary>
    /// Arresta la rotazione dello sfondo stellare con una deriva morbida (massimo 2 secondi).
    /// </summary>
    public void StopOrbitRotation(float duration = 2.0f)
    {
        if (_rotationDriftCoroutine != null) StopCoroutine(_rotationDriftCoroutine);
        _rotationDriftCoroutine = StartCoroutine(RotationDriftRoutine(cruiseRotationSpeed, duration));
    }

    /// <summary>
    /// Ripristina la rotazione orbitale di fondo dello sfondo stellare (impiega 2 secondi).
    /// </summary>
    public void ResumeOrbitRotation(float duration = 2.0f)
    {
        if (_rotationDriftCoroutine != null) StopCoroutine(_rotationDriftCoroutine);
        _rotationDriftCoroutine = StartCoroutine(RotationDriftRoutine(orbitRotationSpeed, duration));
    }

    private IEnumerator RotationDriftRoutine(Vector3 targetRotation, float duration)
    {
        if (duration <= 0f)
        {
            _currentRotationSpeed = targetRotation;
            ApplyRotationSpeed(_currentRotationSpeed);
            _rotationDriftCoroutine = null;
            yield break;
        }

        Vector3 startRotation = _currentRotationSpeed;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // SmoothStep per una decelerazione/accelerazione naturale priva di scatti
            float smoothT = t * t * (3f - 2f * t);

            _currentRotationSpeed = Vector3.Lerp(startRotation, targetRotation, smoothT);
            ApplyRotationSpeed(_currentRotationSpeed);
            yield return null;
        }

        _currentRotationSpeed = targetRotation;
        ApplyRotationSpeed(_currentRotationSpeed);
        _rotationDriftCoroutine = null;
    }

    private void ApplyRotationSpeed(Vector3 rotSpeed)
    {
        if (skyRotator != null)
        {
            skyRotator.rotationSpeed = rotSpeed;
        }
    }

    private IEnumerator TransitTransitionRoutine(float target, float duration)
    {
        float start = currentSpeed;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Interpolazione progressiva:
            // - Accelerazione (target > start): curva cubica EaseIn (t^3) per partenza lentissima e progressiva
            // - Decelerazione (target < start): curva EaseOut per un arresto fluido e morbido al pianeta
            float curveT;
            if (target > start)
            {
                curveT = t * t * t; // Cubic EaseIn
            }
            else
            {
                float inv = 1f - t;
                curveT = 1f - (inv * inv); // Quadratic EaseOut
            }

            currentSpeed = Mathf.Lerp(start, target, curveT);

            ApplySpeedToEffects(currentSpeed);
            yield return null;
        }

        currentSpeed = target;
        ApplySpeedToEffects(currentSpeed);
        _transitionCoroutine = null;
    }

    /// <summary>
    /// Aggiorna i parametri visivi del sistema di polvere cosmica in tempo reale.
    /// </summary>
    public void ApplyDustConfig()
    {
        if (spaceDustParticleSystem == null) return;

        var main = spaceDustParticleSystem.main;
        main.startSize = new ParticleSystem.MinMaxCurve(dustStartSize * 0.75f, dustStartSize * 1.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(dustColor.r * 0.85f, dustColor.g * 0.95f, dustColor.b, dustColor.a * 0.75f),
            new Color(dustColor.r, dustColor.g, dustColor.b, dustColor.a)
        );
        main.startSpeed = new ParticleSystem.MinMaxCurve(dustStreamSpeed * 0.8f, dustStreamSpeed * 1.2f);

        var shape = spaceDustParticleSystem.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = dustBoxDimensions;
        shape.alignToDirection = false;
        shape.randomDirectionAmount = 0f;
        shape.sphericalDirectionAmount = 0f;

        var psRenderer = spaceDustParticleSystem.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.minParticleSize = 0.001f;
            psRenderer.maxParticleSize = 0.5f;
        }

        ApplySpeedToEffects(currentSpeed);
    }

    private void OnValidate()
    {
        if (dustStartSize < 0.01f) dustStartSize = 0.01f;
        if (maxDustEmissionRate < 0f) maxDustEmissionRate = 0f;
        if (dustStreamSpeed < 0.1f) dustStreamSpeed = 0.1f;
        if (spaceDustParticleSystem != null)
        {
            ApplyDustConfig();
        }
    }

    public void SetDustSize(float size) { dustStartSize = Mathf.Max(0.01f, size); ApplyDustConfig(); }
    public void SetDustColor(Color col) { dustColor = col; ApplyDustConfig(); }
    public void SetDustEmissionRate(float rate) { maxDustEmissionRate = Mathf.Max(0f, rate); ApplyDustConfig(); }
    public void SetDustSpeed(float speed) { dustStreamSpeed = Mathf.Max(0.1f, speed); ApplyDustConfig(); }

    private void ApplySpeedToEffects(float speed)
    {
        float speedRatio = (cruiseSpeed > 0.0001f) ? Mathf.Clamp01(speed / cruiseSpeed) : 0f;

        // Modulazione Space Dust
        if (spaceDustParticleSystem != null)
        {
            var emission = spaceDustParticleSystem.emission;
            emission.rateOverTime = maxDustEmissionRate * speedRatio;

            if (speedRatio > 0.001f)
            {
                if (!spaceDustParticleSystem.isPlaying) spaceDustParticleSystem.Play();
                var main = spaceDustParticleSystem.main;
                main.simulationSpeed = Mathf.Lerp(0.3f, 1.4f, speedRatio);
            }
            else
            {
                if (spaceDustParticleSystem.isPlaying)
                {
                    // Non cancelliamo di colpo per evitare scatti: smettiamo di emettere lasciando svanire le rimanenti
                    spaceDustParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }
    }
    #endregion

    #region Aggiornamento Moto & Effetti
    private void UpdateOffsetAndParallax(float dt)
    {
        // 1. Incremento continuo basato su Time.deltaTime * currentSpeed come da specifica tecnica
        Vector2 normalizedDir = (velocityDirection != Vector2.zero) ? velocityDirection.normalized : Vector2.up;
        accumulatedVelocityOffset += normalizedDir * (currentSpeed * dt);

        // 2. Pilota il parametro float/Vector2 _VelocityOffset o offset texture
        if (_skyMatInstance != null)
        {
            if (_hasVelocityOffsetProp)
            {
                // Imposta Vector4/Vector2 su _VelocityOffset
                _skyMatInstance.SetVector(VelocityOffsetID, new Vector4(accumulatedVelocityOffset.x, accumulatedVelocityOffset.y, 0f, 0f));
            }

            if (_hasTransitStreakProp)
            {
                float streak = Mathf.Clamp01(currentSpeed / Mathf.Max(cruiseSpeed, 0.1f));
                _skyMatInstance.SetFloat(TransitStreakID, streak);
            }

            if (_hasBaseMapProp)
            {
                _skyMatInstance.SetTextureOffset(BaseMapID, accumulatedVelocityOffset);
            }
            else if (_hasMainTexProp)
            {
                _skyMatInstance.SetTextureOffset(MainTexID, accumulatedVelocityOffset);
            }
        }

        // 3. Parallasse rotazionale sulla sfera celeste:
        // Gestita in modo asincrono con drifting di massimo 2 secondi tramite _currentRotationSpeed
        ApplyRotationSpeed(_currentRotationSpeed);
    }

    private void UpdateSpaceDustTransform()
    {
        if (spaceDustParticleSystem == null || _dustTransform == null) return;

        // 1. Direzione verso cui la stazione è diretta
        Vector3 flightDir = FlightDirection;

        Transform station = GetStationFocus();
        Vector3 focusPos = station != null ? station.position : Vector3.zero;

        if (InterplanetaryTransitManager.Instance != null)
        {
            Vector3 destPoint = InterplanetaryTransitManager.Instance.GetDestinationPoint();
            Vector3 toDest = (destPoint - focusPos).normalized;
            if (toDest.sqrMagnitude > 0.001f)
            {
                flightDir = toDest;
            }
        }

        // 2. La polvere cosmica deve ARRIVARE DAL punto a cui la stazione spaziale è diretta:
        // Poiché la nave viaggia in avanti (+flightDir), il pulviscolo arriva dalla destinazione e scorre verso poppa (-flightDir)
        Vector3 dustStreamDirection = -flightDir;

        // 3. Orientiamo l'emettitore ParticleSystem lungo la direzione di scorrimento del pulviscolo:
        // Le particelle con startSpeed vengono emesse lungo l'asse locale forward (+Z) del Box
        _dustTransform.rotation = Quaternion.LookRotation(dustStreamDirection, Vector3.up);

        // 4. Posizionamento del volume di emissione (Box):
        // Centrato sulla stazione spaziale (focus) e traslato a monte verso il punto di arrivo (+flightDir * dustForwardOffset)
        // in modo che il volume circondi l'orbita e scorra realisticamente oltre la stazione
        _dustTransform.position = focusPos + (flightDir * dustForwardOffset);
    }
    #endregion

    #region Varietà Universo / Skybox Planetaria (Wormhole)
    public static Texture2D ResolveSkyTextureForPlanet(PlanetVisualData visualData, int planetIndex)
    {
        if (visualData != null && visualData.skyboxTexture != null)
        {
            return visualData.skyboxTexture;
        }

        int safeIdx = Mathf.Abs(planetIndex);
        for (int attempt = 0; attempt < FallbackSkyTexturePaths.Length; attempt++)
        {
            string path = FallbackSkyTexturePaths[(safeIdx + attempt) % FallbackSkyTexturePaths.Length];
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex != null) return tex;
        }
        return null;
    }

    public static Color ResolveSkyTintForPlanet(PlanetVisualData visualData, int planetIndex)
    {
        if (visualData != null)
        {
            Color explicitTint = visualData.GetEffectiveSkyTint();
            bool isDefaultWhite =
                Mathf.Abs(explicitTint.r - 1f) < 0.02f &&
                Mathf.Abs(explicitTint.g - 1f) < 0.02f &&
                Mathf.Abs(explicitTint.b - 1f) < 0.02f;
            if (!isDefaultWhite)
            {
                return explicitTint;
            }
        }

        if (planetIndex <= 0) return Color.white;
        return DefaultUniverseTints[Mathf.Abs(planetIndex) % DefaultUniverseTints.Length];
    }

    public static Quaternion ResolveSkyRotationForPlanet(PlanetVisualData visualData, int planetIndex)
    {
        return ResolveSkyRotationForPlanet(visualData, planetIndex, null);
    }

    public static Quaternion ResolveSkyRotationForPlanet(PlanetVisualData visualData, int planetIndex, Quaternion? baseSceneRotation)
    {
        if (visualData != null && visualData.skyRotationEuler.sqrMagnitude > 0.001f)
        {
            return Quaternion.Euler(visualData.skyRotationEuler);
        }

        Quaternion baseRot = baseSceneRotation ?? Quaternion.identity;
        if (planetIndex <= 0) return baseRot;

        // Ruota soltanto lungo l'asse longitudinale locale (equirettangolare 2:1)
        // per cambiare costellazioni senza portare i poli UV distorti nell'inquadratura.
        float yawDegrees = (Mathf.Abs(planetIndex) * 115f) % 360f;
        return baseRot * Quaternion.AngleAxis(yawDegrees, Vector3.up);
    }

    public void ApplyPlanetSkyVisuals(PlanetVisualData visualData, int planetIndex)
    {
        if (skySphereTransform == null || skyRenderer == null)
        {
            InitializeReferences();
        }
        if (_skyMatInstance == null && skyRenderer != null)
        {
            InitializeMaterialProperties();
        }

        Texture2D tex = ResolveSkyTextureForPlanet(visualData, planetIndex);
        if (_skyMatInstance != null && tex != null)
        {
            if (_hasBaseMapProp) _skyMatInstance.SetTexture(BaseMapID, tex);
            if (_hasMainTexProp) _skyMatInstance.SetTexture(MainTexID, tex);
        }

        if (_skyMatInstance != null && _skyMatInstance.HasProperty(NebulaColorID))
        {
            Color tint = ResolveSkyTintForPlanet(visualData, planetIndex);
            _skyMatInstance.SetColor(NebulaColorID, tint);
            if (SolarExposureAdapter.Instance != null)
            {
                SolarExposureAdapter.Instance.SetOriginalNebulaColor(tint);
            }
        }

        if (skySphereTransform != null)
        {
            Quaternion? baseRot = _hasCapturedInitialSkyRotation ? _initialSceneSkyRotation : skySphereTransform.rotation;
            skySphereTransform.rotation = ResolveSkyRotationForPlanet(visualData, planetIndex, baseRot);
        }
    }
    #endregion

    #region Event Handlers & Debug Context Menu
    private void HandleTravelStarted()
    {
        SetTransitMode(true, defaultTransitionDuration);
    }

    [ContextMenu("Debug: Inizia Crociera (Transit ON)")]
    public void DebugStartCruise()
    {
        SetTransitMode(true, defaultTransitionDuration);
    }

    [ContextMenu("Debug: Ritorno Orbita (Transit OFF)")]
    public void DebugStopCruise()
    {
        SetTransitMode(false, defaultTransitionDuration);
    }

    [ContextMenu("Debug: Alterna Crociera/Orbita")]
    public void DebugToggleTransit()
    {
        SetTransitMode(!inTransit, defaultTransitionDuration);
    }
    #endregion
}
