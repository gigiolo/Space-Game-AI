using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestisce la generazione, il moto relativo di crociera e il pooling a zero garbage collection
/// degli asteroidi durante la fase di Trasferimento Orbitale in "Space Inc."
/// 
/// Supporta una gerarchia di fratturazione a due stadi:
/// - Tier 1: Macro-Asteroide (20% probabilita', scala maggiorata, si frattura in 2-3 frammenti).
/// - Tier 2: Asteroide Intermedio/Standard (80% probabilita', rilascia Iridio Puro al click).
/// </summary>
public class TransitAsteroidSpawner : MonoBehaviour
{
    public static TransitAsteroidSpawner Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<TransitAsteroidSpawner>();
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static TransitAsteroidSpawner _instance;
    private static bool _isApplicationQuitting = false;

    [Header("--- PREFAB ASTEROIDI (Opzionali - Fallback Automatico) ---")]
    [Tooltip("Prefab del Macro-Asteroide Tier 1 (se nullo, generato dal modello base).")]
    [SerializeField] private MacroAsteroidController macroAsteroidPrefab;

    [Tooltip("Prefab dell'Asteroide Standard Tier 2 (se nullo, caricato da Asteroid_Final).")]
    [SerializeField] private TransitAsteroid tier2AsteroidPrefab;

    [Header("--- AUDIO & PARTICELLE ---")]
    [Tooltip("Effetto particellare micro-burst per la frattura del Macro-Asteroide.")]
    [SerializeField] private ParticleSystem fractureVFXPrefab;

    [Tooltip("Effetto particellare per l'esplosione dell'asteroide Tier 2.")]
    [SerializeField] private ParticleSystem explosionVFXPrefab;

    [Tooltip("Suono d'impatto/frattura del Tier 1.")]
    [SerializeField] private AudioClip fractureSFX;

    [Tooltip("Suono di estrazione/esplosione del Tier 2.")]
    [SerializeField] private AudioClip explosionSFX;

    [Header("--- PROBABILITA' E SPWNING ---")]
    [Tooltip("Probabilita' di generare un Macro-Asteroide Tier 1 (es. 0.20 = 20%).")]
    [Range(0f, 1f)]
    [SerializeField] private float macroAsteroidWeight = 0.20f;

    [Tooltip("Intervallo minimo tra spawn consecutivi in secondi.")]
    [SerializeField] private float minSpawnInterval = 2.0f;

    [Tooltip("Intervallo massimo tra spawn consecutivi in secondi.")]
    [SerializeField] private float maxSpawnInterval = 4.5f;

    [Header("--- MOTO RELATIVO CROCIERA ---")]
    [Tooltip("Velocita' base di scorrimento degli asteroidi lungo la rotta.")]
    [SerializeField] private float baseCruiseSpeed = 10.0f;

    [Tooltip("Direzione del moto relativo nello spazio locale della telecamera (X: laterale, Y: verso il basso, Z: verso retrovia).")]
    [SerializeField] private Vector3 streamDirectionCameraSpace = new Vector3(0f, -0.3f, -1.0f);

    [Header("--- FRUSTUM SPAWN & CULLING ---")]
    [Tooltip("Distanza di spawn a monte della telecamera (in profondita').")]
    [SerializeField] private float spawnDistanceAhead = 35.0f;

    [Tooltip("Larghezza orizzontale del volume di generazione.")]
    [SerializeField] private float horizontalSpread = 16.0f;

    [Tooltip("Altezza verticale del volume di generazione.")]
    [SerializeField] private float verticalSpread = 10.0f;

    [Tooltip("Distanza dietro alla telecamera oltre la quale l'asteroide viene riciclato (culling).")]
    [SerializeField] private float despawnDistanceBehind = -8.0f;

    [Header("--- DISPERSIONE RADIALE TIER 1 ---")]
    [Tooltip("Numero minimo di frammenti Tier 2 generati alla rottura del Tier 1.")]
    [SerializeField] private int minFragments = 2;

    [Tooltip("Numero massimo di frammenti Tier 2 generati alla rottura del Tier 1.")]
    [SerializeField] private int maxFragments = 3;

    [Tooltip("Forza minima di dispersione radiale dei frammenti.")]
    [SerializeField] private float minDispersalForce = 3.5f;

    [Tooltip("Forza massima di dispersione radiale dei frammenti.")]
    [SerializeField] private float maxDispersalForce = 6.0f;

    [Header("--- DIMENSIONI OBJECT POOL (Zero GC) ---")]
    [SerializeField] private int tier1PoolSize = 6;
    [SerializeField] private int tier2PoolSize = 24;
    [SerializeField] private int fractureVFXPoolSize = 6;
    [SerializeField] private int explosionVFXPoolSize = 12;

    [Header("--- STATO & DEBUG ---")]
    [Tooltip("Telecamera principale per il calcolo del frustum visivo.")]
    [SerializeField] private Camera targetCamera;

    [Tooltip("Forza l'attivazione continua dello spawner per test in editor/play mode.")]
    [SerializeField] private bool forceActive = false;

    // Code di pooling (Zero Allocazioni durante la crociera)
    private readonly Queue<MacroAsteroidController> _tier1Pool = new Queue<MacroAsteroidController>();
    private readonly Queue<TransitAsteroid> _tier2Pool = new Queue<TransitAsteroid>();
    private readonly Queue<ParticleSystem> _fractureVFXPool = new Queue<ParticleSystem>();
    private readonly Queue<ParticleSystem> _explosionVFXPool = new Queue<ParticleSystem>();

    // Contenitori della gerarchia per ordine nella scena
    private Transform _poolRootTier1;
    private Transform _poolRootTier2;
    private Transform _poolRootVFX;

    private float _spawnTimer = 0f;

    // Disattivato: con il Wormhole diretto non esiste più la fase di crociera interplanetaria.
    public bool IsActive => false;

    private void OnEnable() { }

    private void OnDisable() { }

    public void StartSpawning() { }

    /// <summary>
    /// Arresta lo spawner e ripulisce gli asteroidi correnti.
    /// </summary>
    public void StopSpawning()
    {
        forceActive = false;
        DespawnAllActiveAsteroids();
        Debug.Log("[TransitAsteroidSpawner] Spawner asteroidi di crociera arrestato.");
    }

    /// <summary>
    /// Imposta lo stato di attivita' dello spawner per la fase di transito.
    /// </summary>
    public void SetTransitActive(bool active)
    {
        if (active) StartSpawning();
        else StopSpawning();
    }

    /// <summary>
    /// Ripristina e restituisce tutti gli asteroidi attivi nei rispettivi pool.
    /// </summary>
    public void DespawnAllActiveAsteroids()
    {
        if (_poolRootTier1 != null)
        {
            foreach (Transform child in _poolRootTier1)
            {
                if (child.gameObject.activeSelf)
                {
                    var macro = child.GetComponent<MacroAsteroidController>();
                    if (macro != null) ReturnTier1ToPool(macro);
                    else child.gameObject.SetActive(false);
                }
            }
        }

        if (_poolRootTier2 != null)
        {
            foreach (Transform child in _poolRootTier2)
            {
                if (child.gameObject.activeSelf)
                {
                    var asteroid = child.GetComponent<TransitAsteroid>();
                    if (asteroid != null) ReturnTier2ToPool(asteroid);
                    else child.gameObject.SetActive(false);
                }
            }
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        _isApplicationQuitting = false;

        if (targetCamera == null) targetCamera = Camera.main;

        CreatePoolContainers();
        EnsureFallbackPrefabs();
        InitializePools();
        ResetSpawnTimer();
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
    }

    private void Start()
    {
        if (targetCamera == null) targetCamera = Camera.main;
    }

    private void Update()
    {
        // 1. Gestione click e tocco tramite raycast
        HandleInput();

        // 2. Controllo attivazione dello spawner
        if (!IsActive) return;

        // Se la velocita' di crociera e' prossima allo zero (stazionario), non generiamo nuovi asteroidi
        float currentSpeedFactor = GetCurrentSpeedFactor();
        if (currentSpeedFactor < 0.05f) return;

        // 3. Timer di generazione
        _spawnTimer -= Time.deltaTime;
        if (_spawnTimer <= 0f)
        {
            SpawnNextAsteroid();
            ResetSpawnTimer();
        }
    }

    #region Inizializzazione Pool (Zero GC)
    private void CreatePoolContainers()
    {
        GameObject rootT1 = new GameObject("Pool_Tier1_Macro");
        rootT1.transform.SetParent(transform);
        _poolRootTier1 = rootT1.transform;

        GameObject rootT2 = new GameObject("Pool_Tier2_Standard");
        rootT2.transform.SetParent(transform);
        _poolRootTier2 = rootT2.transform;

        GameObject rootVFX = new GameObject("Pool_VFX");
        rootVFX.transform.SetParent(transform);
        _poolRootVFX = rootVFX.transform;
    }

    private void EnsureFallbackPrefabs()
    {
        // 1. Carica Asteroid_Final da Resources o cartella Prefab
        GameObject baseAsteroidGO = Resources.Load<GameObject>("Prefabs_UI/Asteroid_Final");
        if (baseAsteroidGO == null)
        {
            #if UNITY_EDITOR
            baseAsteroidGO = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs_UI/Asteroid_Final.prefab");
            #endif
        }

        // 2. Fallback per Tier 2
        if (tier2AsteroidPrefab == null && baseAsteroidGO != null)
        {
            tier2AsteroidPrefab = baseAsteroidGO.GetComponent<TransitAsteroid>();
        }

        // 3. Fallback per suoni da Resources
        if (fractureSFX == null)
        {
            fractureSFX = Resources.Load<AudioClip>("Audio/SFX/click_003");
            if (fractureSFX == null) fractureSFX = Resources.Load<AudioClip>("Audio/SFX/select_001");
        }

        if (explosionSFX == null)
        {
            explosionSFX = Resources.Load<AudioClip>("Audio/SFX/confirmation_001");
            if (explosionSFX == null) explosionSFX = Resources.Load<AudioClip>("Audio/SFX/confirmation_002");
        }
    }

    private void InitializePools()
    {
        // Pre-allocazione Tier 1
        for (int i = 0; i < tier1PoolSize; i++)
        {
            MacroAsteroidController macro = CreateNewTier1Instance();
            if (macro != null)
            {
                macro.gameObject.SetActive(false);
                _tier1Pool.Enqueue(macro);
            }
        }

        // Pre-allocazione Tier 2
        for (int i = 0; i < tier2PoolSize; i++)
        {
            TransitAsteroid t2 = CreateNewTier2Instance();
            if (t2 != null)
            {
                t2.gameObject.SetActive(false);
                _tier2Pool.Enqueue(t2);
            }
        }

        // Pre-allocazione VFX Frattura
        for (int i = 0; i < fractureVFXPoolSize; i++)
        {
            ParticleSystem ps = CreateNewFractureVFX();
            if (ps != null)
            {
                ps.gameObject.SetActive(false);
                _fractureVFXPool.Enqueue(ps);
            }
        }

        // Pre-allocazione VFX Esplosione
        for (int i = 0; i < explosionVFXPoolSize; i++)
        {
            ParticleSystem ps = CreateNewExplosionVFX();
            if (ps != null)
            {
                ps.gameObject.SetActive(false);
                _explosionVFXPool.Enqueue(ps);
            }
        }
    }

    private MacroAsteroidController CreateNewTier1Instance()
    {
        GameObject go;
        if (macroAsteroidPrefab != null)
        {
            go = Instantiate(macroAsteroidPrefab.gameObject, _poolRootTier1);
        }
        else
        {
            // Clona la geometria da Asteroid_Final o crea un clone procedurale
            go = CreateAsteroidGameObject("MacroAsteroid_Tier1", 2.7f);
            go.transform.SetParent(_poolRootTier1);
        }

        MacroAsteroidController controller = go.GetComponent<MacroAsteroidController>();
        if (controller == null) controller = go.AddComponent<MacroAsteroidController>();

        // Assicura collider e rimozione di vecchi script incompatibili
        EnsureAsteroidCollider(go, 1.5f);
        RemoveConflictingScripts(go);

        return controller;
    }

    private TransitAsteroid CreateNewTier2Instance()
    {
        GameObject go;
        if (tier2AsteroidPrefab != null)
        {
            go = Instantiate(tier2AsteroidPrefab.gameObject, _poolRootTier2);
        }
        else
        {
            go = CreateAsteroidGameObject("TransitAsteroid_Tier2", 1.0f);
            go.transform.SetParent(_poolRootTier2);
        }

        TransitAsteroid asteroid = go.GetComponent<TransitAsteroid>();
        if (asteroid == null) asteroid = go.AddComponent<TransitAsteroid>();

        EnsureAsteroidCollider(go, 1.5f);
        RemoveConflictingScripts(go);

        return asteroid;
    }

    private GameObject CreateAsteroidGameObject(string name, float scale)
    {
        GameObject basePrefab = null;
        #if UNITY_EDITOR
        basePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs_UI/Asteroid_Final.prefab");
        #endif

        GameObject go;
        if (basePrefab != null)
        {
            go = Instantiate(basePrefab);
            go.name = name;
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Material mat = Resources.Load<Material>("Planets of the Solar System 3D/Materials/URP_Asteroid");
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    private void EnsureAsteroidCollider(GameObject go, float radius)
    {
        SphereCollider col = go.GetComponent<SphereCollider>();
        if (col == null) col = go.AddComponent<SphereCollider>();
        col.radius = radius;
        col.isTrigger = false;
    }

    private void RemoveConflictingScripts(GameObject go)
    {
        // Rimuove AsteroidEvent originale per evitare doppi premi o movimenti su curve bezier orbitali
        AsteroidEvent oldEvent = go.GetComponent<AsteroidEvent>();
        if (oldEvent != null) Destroy(oldEvent);
    }

    private ParticleSystem CreateNewFractureVFX()
    {
        if (fractureVFXPrefab != null)
        {
            ParticleSystem ps = Instantiate(fractureVFXPrefab, _poolRootVFX);
            return ps;
        }

        // Generazione procedurale di un micro-burst di schegge e roccia
        GameObject go = new GameObject("VFX_Fracture_Burst");
        go.transform.SetParent(_poolRootVFX);

        ParticleSystem psProcedural = go.AddComponent<ParticleSystem>();
        var main = psProcedural.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6.0f, 12.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.6f, 0.55f, 0.5f, 0.9f),
            new Color(0.85f, 0.8f, 0.75f, 0.7f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        var emission = psProcedural.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 25, 40) });

        var shape = psProcedural.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.5f;

        ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.material = FindParticleMaterial();

        return psProcedural;
    }

    private ParticleSystem CreateNewExplosionVFX()
    {
        if (explosionVFXPrefab != null)
        {
            return Instantiate(explosionVFXPrefab, _poolRootVFX);
        }

        // Cerca ExplosionVFX in Asteroid_Final
        #if UNITY_EDITOR
        GameObject basePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs_UI/Asteroid_Final.prefab");
        if (basePrefab != null)
        {
            Transform vfxChild = basePrefab.transform.Find("ExplosionVFX");
            if (vfxChild != null)
            {
                GameObject clone = Instantiate(vfxChild.gameObject, _poolRootVFX);
                clone.name = "VFX_Explosion";
                return clone.GetComponent<ParticleSystem>();
            }
        }
        #endif

        // Fallback procedurale per l'esplosione
        GameObject go = new GameObject("VFX_Explosion");
        go.transform.SetParent(_poolRootVFX);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.7f, 0.2f, 1f),
            new Color(0.9f, 0.3f, 0.1f, 0.8f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 40, 60) });

        ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
        rend.material = FindParticleMaterial();

        return ps;
    }

    private Material FindParticleMaterial()
    {
        Material mat = Resources.Load<Material>("Mat_SpaceDust");
        if (mat == null) mat = Resources.Load<Material>("Mat_EngineLight");
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            mat = new Material(shader);
        }
        return mat;
    }
    #endregion

    #region Gestione Spawning e Flusso di Rotta
    private float GetCurrentSpeedFactor()
    {
        if (forceActive) return 1.0f;

        if (SpaceTransitBackgroundController.Instance != null)
        {
            float maxSpeed = Mathf.Max(0.001f, SpaceTransitBackgroundController.Instance.CruiseSpeed);
            return Mathf.Clamp01(SpaceTransitBackgroundController.Instance.CurrentSpeed / maxSpeed);
        }

        return 1.0f;
    }

    private void ResetSpawnTimer()
    {
        _spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
    }

    private void SpawnNextAsteroid()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null) return;
        }

        Transform camT = targetCamera.transform;

        // Calcolo posizione a monte del frustum visivo
        Vector3 spawnPos = camT.position
            + (camT.forward * spawnDistanceAhead)
            + (camT.right * Random.Range(-horizontalSpread, horizontalSpread))
            + (camT.up * Random.Range(-verticalSpread * 0.2f, verticalSpread));

        // Vettore di scorrimento relativo nello spazio del mondo
        Vector3 worldStreamDir = camT.TransformDirection(streamDirectionCameraSpace.normalized);
        float currentSpeed = baseCruiseSpeed * GetCurrentSpeedFactor();
        Vector3 streamVelocity = worldStreamDir * currentSpeed;

        // Scelta probabilistica tra Tier 1 (Macro) e Tier 2 (Standard)
        bool spawnMacro = (Random.value < macroAsteroidWeight);

        if (spawnMacro)
        {
            MacroAsteroidController macro = GetTier1FromPool();
            if (macro != null)
            {
                macro.Setup(spawnPos, streamVelocity, ReturnTier1ToPool);
            }
        }
        else
        {
            TransitAsteroid t2 = GetTier2FromPool();
            if (t2 != null)
            {
                bool isGolden = (Random.value < 0.10f); // 10% probabilita' asteroide dorato
                t2.Setup(spawnPos, streamVelocity, Vector3.zero, ReturnTier2ToPool, isGolden);
            }
        }
    }

    /// <summary>
    /// Frattura un Macro-Asteroide Tier 1 generando da 2 a 3 asteroidi Tier 2 con dispersione radiale a ventaglio.
    /// </summary>
    public void FractureMacroAsteroid(MacroAsteroidController macro, Vector3 streamVelocity)
    {
        Vector3 fractureOrigin = macro.transform.position;

        // 1. Riproduce micro-burst di rottura ed audio
        PlayFractureVFX(fractureOrigin);
        if (fractureSFX != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(fractureSFX, 1.0f, 0.15f);
        }

        // 2. Determina numero frammenti da generare (2 o 3 come da specifica)
        int fragmentCount = Random.Range(minFragments, maxFragments + 1);

        // 3. Calcolo assi ortogonali per dispersione radiale a ventaglio
        Vector3 streamDir = streamVelocity.normalized;
        if (streamDir == Vector3.zero) streamDir = Vector3.back;

        Vector3 rightAxis = Vector3.Cross(streamDir, Vector3.up).normalized;
        if (rightAxis == Vector3.zero) rightAxis = Vector3.Cross(streamDir, Vector3.forward).normalized;
        Vector3 upAxis = Vector3.Cross(streamDir, rightAxis).normalized;

        float baseAngle = Random.Range(0f, 360f);
        float angleStep = 360f / fragmentCount;

        for (int i = 0; i < fragmentCount; i++)
        {
            float angleDeg = baseAngle + (i * angleStep) + Random.Range(-15f, 15f);
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector3 radialDir = (rightAxis * Mathf.Cos(rad) + upAxis * Mathf.Sin(rad)).normalized;

            float force = Random.Range(minDispersalForce, maxDispersalForce);
            Vector3 dispersalVelocity = radialDir * force;

            // Piccolo offset per evitare compenetrazione iniziale tra i frammenti
            Vector3 spawnPos = fractureOrigin + (radialDir * 0.9f);

            TransitAsteroid fragment = GetTier2FromPool();
            if (fragment != null)
            {
                bool isGolden = (Random.value < 0.12f);
                fragment.Setup(spawnPos, streamVelocity, dispersalVelocity, ReturnTier2ToPool, isGolden);
            }
        }
    }
    #endregion

    #region Input Raycasting (Mouse & Touch)
    private void HandleInput()
    {
        bool isPointerDown = false;
        Vector3 screenPos = Vector3.zero;

        if (Input.GetMouseButtonDown(0))
        {
            isPointerDown = true;
            screenPos = Input.mousePosition;
        }
        else if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase == TouchPhase.Began)
            {
                isPointerDown = true;
                screenPos = touch.position;
            }
        }

        if (!isPointerDown) return;

        // Se il cursore si trova sopra elementi UI, blocchiamo l'input di gioco
        if (UnityEngine.EventSystems.EventSystem.current != null && 
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera == null) return;

        Ray ray = targetCamera.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit, 200f) || Physics.SphereCast(ray, 0.35f, out hit, 200f))
        {
            // Verifica Tier 1
            MacroAsteroidController macro = hit.collider.GetComponentInParent<MacroAsteroidController>();
            if (macro != null && macro.IsAlive)
            {
                macro.OnHit();
                return;
            }

            // Verifica Tier 2
            TransitAsteroid tier2 = hit.collider.GetComponentInParent<TransitAsteroid>();
            if (tier2 != null && tier2.IsAlive)
            {
                tier2.OnHit();
                return;
            }
        }
    }
    #endregion

    #region Metodi di Pooling e Culling (Zero GC)
    public MacroAsteroidController GetTier1FromPool()
    {
        if (_tier1Pool.Count > 0)
        {
            return _tier1Pool.Dequeue();
        }
        return CreateNewTier1Instance();
    }

    public void ReturnTier1ToPool(MacroAsteroidController macro)
    {
        if (macro == null) return;
        macro.gameObject.SetActive(false);
        _tier1Pool.Enqueue(macro);
    }

    public TransitAsteroid GetTier2FromPool()
    {
        if (_tier2Pool.Count > 0)
        {
            return _tier2Pool.Dequeue();
        }
        return CreateNewTier2Instance();
    }

    public void ReturnTier2ToPool(TransitAsteroid asteroid)
    {
        if (asteroid == null) return;
        asteroid.gameObject.SetActive(false);
        _tier2Pool.Enqueue(asteroid);
    }

    public void PlayFractureVFX(Vector3 position)
    {
        ParticleSystem ps = GetVFXFromQueue(_fractureVFXPool, CreateNewFractureVFX);
        if (ps != null)
        {
            ps.transform.position = position;
            ps.gameObject.SetActive(true);
            ps.Play();
            StartCoroutine(ReturnVFXAfterDelay(ps, _fractureVFXPool, 1.0f));
        }
    }

    public void PlayExplosionVFX(Vector3 position)
    {
        ParticleSystem ps = GetVFXFromQueue(_explosionVFXPool, CreateNewExplosionVFX);
        if (ps != null)
        {
            ps.transform.position = position;
            ps.gameObject.SetActive(true);
            ps.Play();
            StartCoroutine(ReturnVFXAfterDelay(ps, _explosionVFXPool, 1.2f));
        }

        if (explosionSFX != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(explosionSFX, 1.0f, 0.15f);
        }
    }

    private ParticleSystem GetVFXFromQueue(Queue<ParticleSystem> pool, System.Func<ParticleSystem> factory)
    {
        if (pool.Count > 0)
        {
            return pool.Dequeue();
        }
        return factory.Invoke();
    }

    private System.Collections.IEnumerator ReturnVFXAfterDelay(ParticleSystem ps, Queue<ParticleSystem> pool, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (ps != null)
        {
            ps.Stop();
            ps.gameObject.SetActive(false);
            pool.Enqueue(ps);
        }
    }

    /// <summary>
    /// Verifica se l'asteroide ha superato la nave / telecamera ed e' uscito dal campo visivo.
    /// </summary>
    public bool IsBeyondDespawnBoundary(Vector3 worldPosition)
    {
        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera == null) return false;

        Vector3 toAsteroid = worldPosition - targetCamera.transform.position;
        float distanceAlongForward = Vector3.Dot(toAsteroid, targetCamera.transform.forward);

        // Superato il piano di despawn alle spalle della telecamera
        return distanceAlongForward < despawnDistanceBehind;
    }
    #endregion

    #region Editor Debug Context Menu
    [ContextMenu("Debug: Genera Macro (Tier 1)")]
    public void DebugSpawnTier1()
    {
        SpawnDebugAsteroid(true);
    }

    [ContextMenu("Debug: Genera Standard (Tier 2)")]
    public void DebugSpawnTier2()
    {
        SpawnDebugAsteroid(false);
    }

    private void SpawnDebugAsteroid(bool isMacro)
    {
        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera == null) return;

        Transform camT = targetCamera.transform;
        Vector3 spawnPos = camT.position + (camT.forward * spawnDistanceAhead);
        Vector3 worldStreamDir = camT.TransformDirection(streamDirectionCameraSpace.normalized);
        Vector3 streamVelocity = worldStreamDir * baseCruiseSpeed;

        if (isMacro)
        {
            MacroAsteroidController macro = GetTier1FromPool();
            if (macro != null) macro.Setup(spawnPos, streamVelocity, ReturnTier1ToPool);
        }
        else
        {
            TransitAsteroid t2 = GetTier2FromPool();
            if (t2 != null) t2.Setup(spawnPos, streamVelocity, Vector3.zero, ReturnTier2ToPool, false);
        }
    }
    #endregion
}
