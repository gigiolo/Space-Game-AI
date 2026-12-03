using System;
using UnityEngine;

public enum PlanetaryRingPreset
{
    Saturn_GoldenRing,
    Uranus_IcyRing,
    RockyAsteroid_Belt,
    CrystallineIce_Ring,
    DenseDebris_Ring,
    Custom
}

public enum RingQualityTier
{
    MobileLow,
    MobileHigh,
    DesktopHigh,
    CinematicUltra
}

/// <summary>
/// Controller universale per anelli planetari fotorealistici composti da polvere e frammenti di asteroidi.
/// Ottimizzato specificamente per mobile (zero GC in Update, SRP Batcher, mesh efficienti) con scalabilità per PC.
/// Supporta ombre planetarie in tempo reale, scattering ottico Mie (backlighting), preset fisici astronomici (Saturno, Urano)
/// e uno sciame particellare 3D di veri asteroidi che orbitano nel disco dell'anello.
/// </summary>
[ExecuteAlways]
[SelectionBase]
[DisallowMultipleComponent]
public class PlanetaryRingController : MonoBehaviour
{
    [Header("Preset Astronomico")]
    [Tooltip("Seleziona uno stile predefinito (Saturno, Urano, Fascia di asteroidi rocciosi, Anello di ghiaccio puro).")]
    [SerializeField] private PlanetaryRingPreset currentPreset = PlanetaryRingPreset.Saturn_GoldenRing;

    [Header("Collegamento al Pianeta")]
    [Tooltip("Pianeta di riferimento attorno a cui orbitano gli anelli. Se vuoto, cerca automaticamente nel genitore o nella scena.")]
    public Transform planetTarget;
    [Tooltip("Adatta automaticamente il raggio degli anelli in base alle dimensioni del pianeta bersaglio.")]
    public bool autoMatchPlanetRadius = true;
    [Tooltip("Raggio fisico del pianeta usato per il calcolo dell'ombra sferica e del dimensionamento.")]
    public float planetRadius = 1.0f;
    [Tooltip("Moltiplicatore del raggio planetario per il bordo interno (es. 1.35x per Saturno).")]
    [Range(1.05f, 3.0f)] public float innerRadiusMultiplier = 1.40f;
    [Tooltip("Moltiplicatore del raggio planetario per il bordo esterno (es. 2.45x per Saturno).")]
    [Range(1.20f, 6.0f)] public float outerRadiusMultiplier = 2.50f;

    [Header("Geometria & Mesh")]
    [Tooltip("Raggio interno assoluto del disco dell'anello.")]
    public float innerRadius = 1.40f;
    [Tooltip("Raggio esterno assoluto del disco dell'anello.")]
    public float outerRadius = 2.50f;
    [Tooltip("Numero di segmenti radiali per la circonferenza della mesh. 96-128 e perfetto per mobile.")]
    [Range(32, 256)] public int meshSegments = 96;
    [Tooltip("Sfumatura morbida sui margini interno ed esterno per evitare bordi taglienti.")]
    [Range(0.005f, 0.15f)] public float edgeFeather = 0.035f;

    [Header("Inclinazione & Dinamica Orbitale")]
    [Tooltip("Inclinazione assiale dell'anello (es. Saturno ~26.7 gradi, Urano ~97.8 gradi verticale).")]
    public Vector3 ringTilt = new Vector3(26.7f, 0.0f, 0.0f);
    [Tooltip("Velocita di rivoluzione orbitale dell'anello in gradi al secondo (rotazione lenta e realistica).")]
    public float orbitRotationSpeed = 0.5f;
    [Tooltip("Se vero, orienta automaticamente il tilt dell'anello sulla rotazione locale del pianeta.")]
    public bool inheritPlanetRotation = false;

    [Header("Bande & Divisioni Astronomiche (Cassini & Encke)")]
    [Tooltip("Abilita il profilo procedurale delle bande e scanalature dell'anello.")]
    public bool useProceduralBands = true;
    [Range(5f, 120f)] public float bandFrequency = 34.0f;
    [Range(0f, 2f)] public float bandContrast = 0.65f;
    [Range(0.1f, 0.95f)] public float cassiniPosition = 0.68f;
    [Range(0.005f, 0.15f)] public float cassiniWidth = 0.038f;
    [Range(0f, 1f)] public float cassiniDepth = 0.04f;
    [Range(0.7f, 0.98f)] public float enckePosition = 0.865f;
    [Range(0.002f, 0.05f)] public float enckeWidth = 0.012f;

    [Header("Colori & Trasparenza")]
    public Color mainTint = new Color(0.92f, 0.86f, 0.74f, 0.95f);
    public Color innerTint = new Color(0.75f, 0.68f, 0.58f, 0.65f);
    public Color outerTint = new Color(0.84f, 0.78f, 0.68f, 0.80f);
    public Color shadowSpaceTint = new Color(0.015f, 0.015f, 0.025f, 1.0f);
    public Color forwardScatterGlow = new Color(1.0f, 0.95f, 0.85f, 1.0f);
    [Range(0.1f, 3.0f)] public float overallDensity = 1.0f;
    [Range(0f, 1f)] public float particulateNoise = 0.35f;

    [Header("Illuminazione & Ombra Planetaria")]
    [Tooltip("Riferimento alla stella/sole nella scena (es. Sun_Mesh, PhotorealisticStar, Sun_Light). Se vuoto, cerca automaticamente.")]
    public Transform starTarget;
    [Tooltip("Luce solare (direzionale o punto). Se vuota, cerca automaticamente nella scena.")]
    public Light sunLight;
    public bool enablePlanetShadow = true;
    [Range(0.005f, 0.3f)] public float shadowSoftness = 0.04f;
    [Range(0.2f, 5.0f)] public float sunIntensity = 2.2f;
    [Range(0.0f, 0.5f)] public float ambientIntensity = 0.06f;
    [Range(0.0f, 3.5f)] public float forwardScatterStrength = 1.35f;
    [Range(1.0f, 16.0f)] public float forwardScatterExponent = 4.5f;

    [Header("Sciame 3D Asteroidi (Micro Layer)")]
    [Tooltip("Attiva particelle 3D di veri asteroidi che volteggiano nel disco per un realismo tattico ravvicinato.")]
    public bool enableAsteroidParticles = true;
    [Tooltip("Numero di asteroidi fisici 3D in orbita (120-200 ideale per mobile, fino a 1000 per PC).")]
    [Range(20, 1000)] public int asteroidCount = 160;
    [Range(0.01f, 0.3f)] public float minAsteroidSize = 0.035f;
    [Range(0.02f, 0.6f)] public float maxAsteroidSize = 0.095f;
    [Tooltip("Spessore verticale del disco di asteroidi.")]
    [Range(0.005f, 0.25f)] public float verticalSpread = 0.04f;
    [Tooltip("Velocita di rotazione degli asteroidi lungo l'orbita.")]
    public float asteroidOrbitSpeed = 0.8f;

    [Header("Ottimizzazione Mobile & Qualita")]
    public RingQualityTier qualityTier = RingQualityTier.MobileHigh;
    public bool autoOptimizeForMobile = true;

    [Header("Rendering & Sorting Order")]
    [Tooltip("Sorting Order per il MeshRenderer dell'anello e il ParticleSystem degli asteroidi. Con valore >= 30, l'anello si disegna correttamente SOPRA l'atmosfera (20), le nuvole (12) e la rete di emitter (10/25) quando è in primo piano.")]
    [SerializeField] private int ringSortingOrder = 30;

    [Header("Riferimenti Interni")]
    [SerializeField] private MeshFilter ringMeshFilter;
    [SerializeField] private MeshRenderer ringMeshRenderer;
    [SerializeField] private ParticleSystem asteroidParticles;
    [SerializeField] private Transform ringDiskTransform;

    public int RingSortingOrder
    {
        get => ringSortingOrder;
        set
        {
            ringSortingOrder = value;
            ApplySortingOrder();
        }
    }

    public MeshRenderer RingMeshRenderer => ringMeshRenderer;
    public ParticleSystem AsteroidParticles => asteroidParticles;

    // Cache PropertyBlock riutilizzabile per azzerare totalmente il Garbage Collector in Update()
    private MaterialPropertyBlock _mpb;
    private Mesh _generatedMesh;
    private float _cachedInnerRadius = -1f;
    private float _cachedOuterRadius = -1f;
    private int _cachedSegments = -1;
    private float _currentOrbitAngle = 0f;

    // Shader Property IDs pre-hashing
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropInnerColor = Shader.PropertyToID("_InnerColor");
    private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
    private static readonly int PropShadowColor = Shader.PropertyToID("_ShadowColor");
    private static readonly int PropForwardScatterTint = Shader.PropertyToID("_ForwardScatterTint");
    private static readonly int PropSunDirection = Shader.PropertyToID("_SunDirection");
    private static readonly int PropStarPosition = Shader.PropertyToID("_StarPosition");
    private static readonly int PropPlanetPosition = Shader.PropertyToID("_PlanetPosition");
    private static readonly int PropInnerRadius = Shader.PropertyToID("_InnerRadius");
    private static readonly int PropOuterRadius = Shader.PropertyToID("_OuterRadius");
    private static readonly int PropEdgeFeather = Shader.PropertyToID("_EdgeFeather");
    private static readonly int PropRingDensity = Shader.PropertyToID("_RingDensity");
    private static readonly int PropUseProceduralBands = Shader.PropertyToID("_UseProceduralBands");
    private static readonly int PropBandFrequency = Shader.PropertyToID("_BandFrequency");
    private static readonly int PropBandContrast = Shader.PropertyToID("_BandContrast");
    private static readonly int PropCassiniPosition = Shader.PropertyToID("_CassiniPosition");
    private static readonly int PropCassiniWidth = Shader.PropertyToID("_CassiniWidth");
    private static readonly int PropCassiniDepth = Shader.PropertyToID("_CassiniDepth");
    private static readonly int PropEnckePosition = Shader.PropertyToID("_EnckePosition");
    private static readonly int PropEnckeWidth = Shader.PropertyToID("_EnckeWidth");
    private static readonly int PropParticulateNoise = Shader.PropertyToID("_ParticulateNoise");
    private static readonly int PropSunIntensity = Shader.PropertyToID("_SunIntensity");
    private static readonly int PropAmbientIntensity = Shader.PropertyToID("_AmbientIntensity");
    private static readonly int PropForwardScatterStrength = Shader.PropertyToID("_ForwardScatterStrength");
    private static readonly int PropForwardScatterExponent = Shader.PropertyToID("_ForwardScatterExponent");
    private static readonly int PropShadowEnabled = Shader.PropertyToID("_ShadowEnabled");
    private static readonly int PropPlanetRadius = Shader.PropertyToID("_PlanetRadius");
    private static readonly int PropShadowSoftness = Shader.PropertyToID("_ShadowSoftness");

    public PlanetaryRingPreset CurrentPreset => currentPreset;

    private void Awake()
    {
        EnsureComponents();
    }

    private void OnEnable()
    {
        EnsureComponents();
        FindReferences();
        SyncPlanetDimensions();
        CheckRebuildMesh();
        ApplyQualitySettings();
        UpdateShaderProperties();
        ApplySortingOrder();
    }

    private void Start()
    {
        EnsureComponents();
        FindReferences();
        SyncPlanetDimensions();
        CheckRebuildMesh();
        ApplyQualitySettings();
        UpdateShaderProperties();
        ConfigureAsteroidParticleSystem();
        ApplySortingOrder();
    }

    private float _nextFindReferencesTime = 0f;

    private void Update()
    {
        // 0. Auto-rilevamento controllato dei riferimenti se non ancora assegnati (con intervallo per evitare GC in Update)
        if (starTarget == null || sunLight == null || planetTarget == null)
        {
            if (Time.time >= _nextFindReferencesTime)
            {
                _nextFindReferencesTime = Time.time + 1.0f;
                FindReferences();
            }
        }

        // 1. Dinamica orbitale (rotazione fluida nel tempo attorno all'asse polare inclinato)
        if (Application.isPlaying && orbitRotationSpeed != 0f)
        {
            _currentOrbitAngle = (_currentOrbitAngle + orbitRotationSpeed * Time.deltaTime) % 360f;
        }

        // 2. Allineamento rigoroso della posizione al centro del pianeta (evita qualsiasi deviazione laterale dell'anello)
        if (planetTarget != null)
        {
            if (transform.parent == planetTarget)
            {
                if (transform.localPosition != Vector3.zero) transform.localPosition = Vector3.zero;
            }
            else if (transform.position != planetTarget.position)
            {
                transform.position = planetTarget.position;
            }
        }

        // 3. Inclinazione e rotazione dell'anello (supporta inheritPlanetRotation)
        Quaternion baseTilt = Quaternion.Euler(ringTilt);
        if (inheritPlanetRotation && planetTarget != null)
        {
            baseTilt = planetTarget.rotation * baseTilt;
        }

        Quaternion targetRingRotation = baseTilt * Quaternion.Euler(0f, _currentOrbitAngle, 0f);

        if (ringDiskTransform != null)
        {
            if (ringDiskTransform != transform)
            {
                ringDiskTransform.localPosition = Vector3.zero;
                ringDiskTransform.rotation = targetRingRotation;
            }
            else
            {
                transform.rotation = targetRingRotation;
            }
        }

        if (asteroidParticles != null)
        {
            asteroidParticles.transform.localPosition = Vector3.zero;
            asteroidParticles.transform.rotation = baseTilt;
        }

        // 4. Sincronizzazione con il pianeta (se abilitata)
        if (autoMatchPlanetRadius)
        {
            SyncPlanetDimensions();
        }

        // 5. Rigenerazione mesh e particelle se i raggi o i segmenti sono variati
        CheckRebuildMesh();

        // 6. Aggiornamento shader a ZERO allocazioni GC
        UpdateShaderProperties();
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        // Evita che la validazione di un Prefab Asset su disco sovrascriva la mesh salvata con _generatedMesh (DontSaveInEditor)
        if (UnityEditor.EditorUtility.IsPersistent(this))
        {
            EnsureComponents();
            ApplySortingOrder();
            return;
        }
#endif
        EnsureComponents();
        FindReferences();
        SyncPlanetDimensions();
        CheckRebuildMesh();
        ApplyQualitySettings();
        UpdateShaderProperties();
        ConfigureAsteroidParticleSystem(false);
        ApplySortingOrder();
    }

    /// <summary>
    /// Riconosce e aggancia automaticamente i componenti necessari nella gerarchia del prefab.
    /// </summary>
    public void EnsureComponents()
    {
        if (_mpb == null)
        {
            _mpb = new MaterialPropertyBlock();
        }

        var diskChild = transform.Find("RingDisk");
        if (diskChild != null)
        {
            ringDiskTransform = diskChild;

            // Se per errore storico il root ha un MeshFilter/MeshRenderer duplicato, puliscilo
            var rootMf = GetComponent<MeshFilter>();
            if (rootMf != null)
            {
                if (Application.isPlaying) Destroy(rootMf);
                else DestroyImmediate(rootMf);
            }
            var rootMr = GetComponent<MeshRenderer>();
            if (rootMr != null)
            {
                if (Application.isPlaying) Destroy(rootMr);
                else DestroyImmediate(rootMr);
            }
        }
        else if (ringDiskTransform == null)
        {
            ringDiskTransform = transform;
        }

        if (ringDiskTransform != null)
        {
            ringMeshFilter = ringDiskTransform.GetComponent<MeshFilter>();
            if (ringMeshFilter == null)
            {
                ringMeshFilter = ringDiskTransform.gameObject.AddComponent<MeshFilter>();
            }

            ringMeshRenderer = ringDiskTransform.GetComponent<MeshRenderer>();
            if (ringMeshRenderer == null)
            {
                ringMeshRenderer = ringDiskTransform.gameObject.AddComponent<MeshRenderer>();
            }
        }

        if (asteroidParticles == null)
        {
            var pChild = transform.Find("AsteroidParticles");
            if (pChild != null) asteroidParticles = pChild.GetComponent<ParticleSystem>();
        }

        ApplySortingOrder();
    }

    /// <summary>
    /// Sincronizza il Sorting Order sia sul MeshRenderer dell'anello che sul ParticleSystem degli asteroidi.
    /// Con valore >= 30 garantisce il corretto ordine di disegno in primo piano rispetto a superficie (0),
    /// città (2), connessioni (5/24), luci emitter (10/25), nuvole (12) ed atmosfera (20).
    /// </summary>
    public void ApplySortingOrder()
    {
        if (ringMeshRenderer != null && ringMeshRenderer.sortingOrder != ringSortingOrder)
        {
            ringMeshRenderer.sortingOrder = ringSortingOrder;
        }
        if (asteroidParticles != null)
        {
            var psr = asteroidParticles.GetComponent<ParticleSystemRenderer>();
            if (psr != null && psr.sortingOrder != ringSortingOrder)
            {
                psr.sortingOrder = ringSortingOrder;
            }
        }
    }

    /// <summary>
    /// Trova riferimenti automatici a Pianeta e Sole nella scena.
    /// </summary>
    public void FindReferences()
    {
        // 1. Collegamento al Pianeta
        if (planetTarget == null)
        {
            if (transform.parent != null)
            {
                planetTarget = transform.parent;
            }
            else
            {
                var pg = FindFirstObjectByType<PlanetGenerator>();
                if (pg != null)
                {
                    planetTarget = (pg.transform.parent != null && pg.transform.parent.name.Contains("Planet"))
                        ? pg.transform.parent
                        : pg.transform;
                }
                else
                {
                    var pRoot = GameObject.Find("Planet");
                    if (pRoot != null) planetTarget = pRoot.transform;
                }
            }
        }

        // 2. Collegamento alla Stella (PhotorealisticStar, Sun_Mesh, o PlanetSunRotator)
        if (starTarget == null)
        {
            var photoStar = FindFirstObjectByType<PhotorealisticStar>();
            if (photoStar != null)
            {
                starTarget = photoStar.transform;
            }
            else
            {
                var sunMesh = GameObject.Find("Sun_Mesh");
                if (sunMesh != null)
                {
                    starTarget = sunMesh.transform;
                }
                else
                {
                    var rot = PlanetSunRotator.Instance;
                    if (rot != null)
                    {
                        starTarget = rot.transform;
                    }
                }
            }
        }

        // 3. Collegamento alla Luce (se starTarget ha una luce, agganciala)
        if (sunLight == null)
        {
            if (starTarget != null)
            {
                sunLight = starTarget.GetComponentInChildren<Light>();
            }

            if (sunLight == null)
            {
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (var l in lights)
                {
                    if (l.isActiveAndEnabled && l.type == LightType.Directional)
                    {
                        sunLight = l;
                        break;
                    }
                }
                if (sunLight == null && lights.Length > 0)
                {
                    foreach (var l in lights)
                    {
                        if (l.isActiveAndEnabled)
                        {
                            sunLight = l;
                            break;
                        }
                    }
                }
            }
        }

        // 4. Se starTarget non è ancora assegnato ma sunLight lo è:
        // Colleghiamo a starTarget solo se sunLight ha un genitore visivo reale del Sole (es. Sun_Mesh)
        // o se sunLight è una Point Light (es. stella fisica puntiforme).
        // Se sunLight è una Directional Light nuda, NON assegniamo sunLight.transform a starTarget:
        // le Directional Light non hanno una posizione 3D valida nello spazio e corromperebbero il cono d'ombra!
        if (starTarget == null && sunLight != null)
        {
            if (sunLight.transform.parent != null &&
                (sunLight.transform.parent.name.Contains("Sun") || sunLight.transform.parent.name.Contains("Star")))
            {
                starTarget = sunLight.transform.parent;
            }
            else if (sunLight.type == LightType.Point)
            {
                starTarget = sunLight.transform;
            }
        }
    }

    /// <summary>
    /// Calcola le dimensioni degli anelli in funzione del raggio del pianeta target.
    /// </summary>
    public void SyncPlanetDimensions()
    {
        if (planetTarget != null)
        {
            // Determina il raggio fisico del pianeta
            // 1. Cerca PlanetGenerator sul target o nei suoi figli
            var planetData = planetTarget.GetComponentInChildren<PlanetGenerator>();
            if (planetData != null && planetData.editorPreviewData != null)
            {
                planetRadius = planetData.editorPreviewData.radius;
            }
            else
            {
                // 2. Controllo Collider
                var sphereCol = planetTarget.GetComponentInChildren<SphereCollider>();
                if (sphereCol != null)
                {
                    planetRadius = sphereCol.radius * planetTarget.lossyScale.x;
                }
                else
                {
                    // 3. Fallback sulla scala: nelle sfere procedurali del progetto il raggio standard e 1.0 (non 0.5)
                    float detectedRadius = Mathf.Max(planetTarget.lossyScale.x, planetTarget.localScale.x);
                    if (detectedRadius > 0.05f)
                    {
                        planetRadius = detectedRadius;
                    }
                }
            }
        }

        if (autoMatchPlanetRadius && planetRadius > 0.05f)
        {
            innerRadius = planetRadius * innerRadiusMultiplier;
            outerRadius = planetRadius * outerRadiusMultiplier;
        }
    }

    /// <summary>
    /// Verifica se la geometria della mesh necessita di rigenerazione.
    /// </summary>
    public void CheckRebuildMesh()
    {
        if (Mathf.Abs(_cachedInnerRadius - innerRadius) > 0.001f ||
            Mathf.Abs(_cachedOuterRadius - outerRadius) > 0.001f ||
            _cachedSegments != meshSegments ||
            (ringMeshFilter != null && ringMeshFilter.sharedMesh == null))
        {
            RebuildRingMesh();
            ConfigureAsteroidParticleSystem();
        }
    }

    /// <summary>
    /// Genera proceduralmente la mesh a disco anulare (annulus washer) con mappatura UV sia polare radiale che planare.
    /// Estremamente leggera e compatibile con mobile (~200 triangoli per 96 segmenti).
    /// </summary>
    [ContextMenu("Rebuild Ring Mesh")]
    public void RebuildRingMesh()
    {
        if (ringMeshFilter == null)
        {
            _cachedInnerRadius = innerRadius;
            _cachedOuterRadius = outerRadius;
            _cachedSegments = meshSegments;
            return;
        }

        meshSegments = Mathf.Clamp(meshSegments, 32, 256);
        int segments = meshSegments;
        float inRad = Mathf.Max(0.1f, innerRadius);
        float outRad = Mathf.Max(inRad + 0.1f, outerRadius);

        int vertCount = (segments + 1) * 2;
        int triCount = segments * 6;

        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector4[] tangents = new Vector4[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] triangles = new int[triCount];

        float angleStep = (2f * Mathf.PI) / segments;
        int vertIndex = 0;
        int triIndex = 0;

        for (int i = 0; i <= segments; i++)
        {
            float angle = i * angleStep;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            float uAngle = (float)i / segments;

            // Vertice interno
            vertices[vertIndex] = new Vector3(cos * inRad, 0f, sin * inRad);
            normals[vertIndex] = Vector3.up;
            tangents[vertIndex] = new Vector4(-sin, 0f, cos, 1f);
            uvs[vertIndex] = new Vector2(0f, uAngle);

            // Vertice esterno
            vertices[vertIndex + 1] = new Vector3(cos * outRad, 0f, sin * outRad);
            normals[vertIndex + 1] = Vector3.up;
            tangents[vertIndex + 1] = new Vector4(-sin, 0f, cos, 1f);
            uvs[vertIndex + 1] = new Vector2(1f, uAngle);

            if (i < segments)
            {
                int currentInner = vertIndex;
                int currentOuter = vertIndex + 1;
                int nextInner = vertIndex + 2;
                int nextOuter = vertIndex + 3;

                // Primo triangolo
                triangles[triIndex++] = currentInner;
                triangles[triIndex++] = nextInner;
                triangles[triIndex++] = currentOuter;

                // Secondo triangolo
                triangles[triIndex++] = currentOuter;
                triangles[triIndex++] = nextInner;
                triangles[triIndex++] = nextOuter;
            }

            vertIndex += 2;
        }

        if (_generatedMesh == null)
        {
            _generatedMesh = new Mesh();
            _generatedMesh.name = "PlanetaryRing_ProceduralMesh";
#if UNITY_EDITOR
            _generatedMesh.hideFlags = HideFlags.DontSaveInEditor;
#endif
        }
        else
        {
            _generatedMesh.Clear();
        }

        _generatedMesh.vertices = vertices;
        _generatedMesh.normals = normals;
        _generatedMesh.tangents = tangents;
        _generatedMesh.uv = uvs;
        _generatedMesh.triangles = triangles;
        _generatedMesh.RecalculateBounds();

        ringMeshFilter.sharedMesh = _generatedMesh;

        _cachedInnerRadius = innerRadius;
        _cachedOuterRadius = outerRadius;
        _cachedSegments = meshSegments;
    }

    /// <summary>
    /// Configura il ParticleSystem per simulare asteroidi 3D reali in orbita nel disco.
    /// </summary>
    public void ConfigureAsteroidParticleSystem(bool allowPlay = true)
    {
        if (asteroidParticles == null) return;

        if (!enableAsteroidParticles)
        {
            if (asteroidParticles.isPlaying || !asteroidParticles.isStopped)
            {
                asteroidParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (asteroidParticles.gameObject.activeSelf) asteroidParticles.gameObject.SetActive(false);
            return;
        }

        if (!asteroidParticles.gameObject.activeSelf) asteroidParticles.gameObject.SetActive(true);

        // Se il ParticleSystem è attualmente in esecuzione, fermalo e pulisci le particelle prima di modificare duration / shape
        bool wasPlaying = asteroidParticles.isPlaying;
        if (asteroidParticles.isPlaying || !asteroidParticles.isStopped)
        {
            asteroidParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        var main = asteroidParticles.main;
        if (!main.loop) main.loop = true;
        if (!main.playOnAwake) main.playOnAwake = true;
        if (!main.prewarm) main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = Mathf.Max(20, asteroidCount);
        main.startLifetime = 1000f;
        if (!Mathf.Approximately(main.duration, 1000f))
        {
            main.duration = 1000f;
        }
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(minAsteroidSize, maxAsteroidSize);
        main.startRotation3D = true;

        var shape = asteroidParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Donut;
        
        float midRadius = (innerRadius + outerRadius) * 0.5f;
        float donutRad = (outerRadius - innerRadius) * 0.5f;
        shape.radius = midRadius;
        shape.donutRadius = donutRad;
        shape.arc = 360f;
        shape.radiusThickness = 1.0f;
        // Orienta il donut nel piano orizzontale XZ in perfetta conformita con il disco geometrico dell'anello
        shape.rotation = new Vector3(90f, 0f, 0f);
        // Schiaccia lo spessore verticale del toro per rispettare verticalSpread evitando un volume sferico
        float verticalScale = donutRad > 0.001f ? Mathf.Clamp(verticalSpread / donutRad, 0.005f, 1.0f) : 0.05f;
        shape.scale = new Vector3(1f, 1f, verticalScale);

        var rotBySpeed = asteroidParticles.rotationBySpeed;
        rotBySpeed.enabled = true;
        rotBySpeed.separateAxes = true;
        rotBySpeed.x = new ParticleSystem.MinMaxCurve(-15f, 15f);
        rotBySpeed.y = new ParticleSystem.MinMaxCurve(-35f, 35f);
        rotBySpeed.z = new ParticleSystem.MinMaxCurve(-15f, 15f);

        var velocity = asteroidParticles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        // Orbita fluida attorno all'asse polare Y nel piano XZ dell'anello
        velocity.orbitalY = new ParticleSystem.MinMaxCurve(asteroidOrbitSpeed * 0.15f);

        var emission = asteroidParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        // Emette l'intero sciame in un unico burst iniziale prewarmed
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0.0f, (short)asteroidCount) });

        asteroidParticles.transform.localPosition = Vector3.zero;
        asteroidParticles.transform.localRotation = Quaternion.Euler(ringTilt);
        asteroidParticles.transform.localScale = Vector3.one;

        if (Application.isPlaying && (wasPlaying || main.playOnAwake))
        {
            if (allowPlay)
            {
                asteroidParticles.Play();
            }
#if UNITY_EDITOR
            else
            {
                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (this != null && asteroidParticles != null && Application.isPlaying && !asteroidParticles.isPlaying)
                    {
                        asteroidParticles.Play();
                    }
                };
            }
#endif
        }
    }

    /// <summary>
    /// Invia tutti i parametri fisici e di illuminazione allo shader mediante MaterialPropertyBlock a ZERO GC.
    /// </summary>
    public void UpdateShaderProperties()
    {
        if (ringMeshRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        ringMeshRenderer.GetPropertyBlock(_mpb);

        // Geometria e densita
        _mpb.SetFloat(PropInnerRadius, innerRadius);
        _mpb.SetFloat(PropOuterRadius, outerRadius);
        _mpb.SetFloat(PropEdgeFeather, edgeFeather);
        _mpb.SetFloat(PropRingDensity, overallDensity);

        // Bande e divisioni
        _mpb.SetFloat(PropUseProceduralBands, useProceduralBands ? 1.0f : 0.0f);
        _mpb.SetFloat(PropBandFrequency, bandFrequency);
        _mpb.SetFloat(PropBandContrast, bandContrast);
        _mpb.SetFloat(PropCassiniPosition, cassiniPosition);
        _mpb.SetFloat(PropCassiniWidth, cassiniWidth);
        _mpb.SetFloat(PropCassiniDepth, cassiniDepth);
        _mpb.SetFloat(PropEnckePosition, enckePosition);
        _mpb.SetFloat(PropEnckeWidth, enckeWidth);
        _mpb.SetFloat(PropParticulateNoise, particulateNoise);

        // Colori
        _mpb.SetColor(PropBaseColor, mainTint);
        _mpb.SetColor(PropInnerColor, innerTint);
        _mpb.SetColor(PropOuterColor, outerTint);
        _mpb.SetColor(PropShadowColor, shadowSpaceTint);
        _mpb.SetColor(PropForwardScatterTint, forwardScatterGlow);

        // Ombra sferica del pianeta
        Vector3 pPos = planetTarget != null ? planetTarget.position : transform.position;
        _mpb.SetVector(PropPlanetPosition, pPos);
        _mpb.SetFloat(PropPlanetRadius, planetRadius);
        _mpb.SetFloat(PropShadowSoftness, shadowSoftness);
        _mpb.SetFloat(PropShadowEnabled, enablePlanetShadow ? 1.0f : 0.0f);

        // Calcolo rigoroso della direzione della luce e posizione stella
        Vector3 sunDir = Vector3.zero;
        Vector4 starPosParam = Vector4.zero;
        bool hasFinitePointStar = false;

        // Se starTarget è assegnato, verifichiamo se è una stella 3D reale a distanza finita
        // o se incapsula una Directional Light
        if (starTarget != null)
        {
            Light targetLight = starTarget.GetComponent<Light>();
            if (targetLight == null)
            {
                targetLight = starTarget.GetComponentInChildren<Light>();
            }

            if (targetLight != null && targetLight.type == LightType.Directional)
            {
                sunDir = -targetLight.transform.forward;
                starPosParam = Vector4.zero; // Luce direzionale pura ad infinita distanza
            }
            else
            {
                Vector3 toStar = starTarget.position - pPos;
                if (toStar.sqrMagnitude > 0.001f)
                {
                    sunDir = toStar.normalized;
                    starPosParam = new Vector4(starTarget.position.x, starTarget.position.y, starTarget.position.z, 1.0f);
                    hasFinitePointStar = true;
                }
            }
        }

        // Fallback/risoluzione con sunLight se non è attiva una stella 3D finita
        if (!hasFinitePointStar && sunLight != null)
        {
            if (sunLight.type == LightType.Directional)
            {
                sunDir = -sunLight.transform.forward;
                starPosParam = Vector4.zero; // Luce direzionale pura ad infinita distanza (cilindro parallelo)
            }
            else
            {
                Vector3 toLight = sunLight.transform.position - pPos;
                if (toLight.sqrMagnitude > 0.001f)
                {
                    sunDir = toLight.normalized;
                    starPosParam = new Vector4(sunLight.transform.position.x, sunLight.transform.position.y, sunLight.transform.position.z, 1.0f);
                }
            }
        }

        _mpb.SetVector(PropSunDirection, sunDir);
        _mpb.SetVector(PropStarPosition, starPosParam);
        _mpb.SetFloat(PropSunIntensity, sunIntensity);
        _mpb.SetFloat(PropAmbientIntensity, ambientIntensity);
        _mpb.SetFloat(PropForwardScatterStrength, forwardScatterStrength);
        _mpb.SetFloat(PropForwardScatterExponent, forwardScatterExponent);

        ringMeshRenderer.SetPropertyBlock(_mpb);
    }

    /// <summary>
    /// Applica le impostazioni di qualita e ottimizzazione per il target hardware mobile o PC.
    /// </summary>
    public void ApplyQualitySettings()
    {
        if (autoOptimizeForMobile && Application.isMobilePlatform)
        {
            qualityTier = RingQualityTier.MobileHigh;
        }

        switch (qualityTier)
        {
            case RingQualityTier.MobileLow:
                meshSegments = 64;
                asteroidCount = 80;
                enableAsteroidParticles = false; // Disattiva 3D rocks su dispositivi low-end
                break;
            case RingQualityTier.MobileHigh:
                meshSegments = 96;
                asteroidCount = 140;
                enableAsteroidParticles = true;
                break;
            case RingQualityTier.DesktopHigh:
                meshSegments = 144;
                asteroidCount = 350;
                enableAsteroidParticles = true;
                break;
            case RingQualityTier.CinematicUltra:
                meshSegments = 192;
                asteroidCount = 650;
                enableAsteroidParticles = true;
                break;
        }

        ApplySortingOrder();
    }

    /// <summary>
    /// Applica un preset astronomico completo con parametri fisici calibrati.
    /// </summary>
    public void ApplyPreset(PlanetaryRingPreset preset)
    {
        currentPreset = preset;

        switch (preset)
        {
            case PlanetaryRingPreset.Saturn_GoldenRing:
                // Anelli maestosi di Saturno: ampi, dorati/ambra, densi, divisione di Cassini netta, inclinazione 26.7 gradi
                innerRadiusMultiplier = 1.35f;
                outerRadiusMultiplier = 2.45f;
                ringTilt = new Vector3(26.7f, 0.0f, 0.0f);
                mainTint = new Color(0.92f, 0.86f, 0.74f, 0.95f);
                innerTint = new Color(0.72f, 0.65f, 0.55f, 0.60f);
                outerTint = new Color(0.85f, 0.80f, 0.70f, 0.82f);
                shadowSpaceTint = new Color(0.015f, 0.015f, 0.025f, 1.0f);
                forwardScatterGlow = new Color(1.0f, 0.95f, 0.85f, 1.0f);
                overallDensity = 1.0f;
                bandFrequency = 34.0f;
                bandContrast = 0.65f;
                cassiniPosition = 0.68f;
                cassiniWidth = 0.038f;
                cassiniDepth = 0.03f;
                enckePosition = 0.865f;
                enckeWidth = 0.012f;
                forwardScatterStrength = 1.35f;
                orbitRotationSpeed = 0.5f;
                minAsteroidSize = 0.03f;
                maxAsteroidSize = 0.08f;
                break;

            case PlanetaryRingPreset.Uranus_IcyRing:
                // Anelli di Urano: inclinazione estrema 97.8 gradi, stretti, eterei, azzurro ghiaccio/argento
                innerRadiusMultiplier = 1.55f;
                outerRadiusMultiplier = 1.95f;
                ringTilt = new Vector3(97.8f, 0.0f, 0.0f);
                mainTint = new Color(0.65f, 0.82f, 0.92f, 0.75f);
                innerTint = new Color(0.50f, 0.70f, 0.85f, 0.50f);
                outerTint = new Color(0.68f, 0.85f, 0.95f, 0.70f);
                shadowSpaceTint = new Color(0.01f, 0.015f, 0.03f, 1.0f);
                forwardScatterGlow = new Color(0.80f, 0.92f, 1.0f, 1.0f);
                overallDensity = 0.85f;
                bandFrequency = 52.0f;
                bandContrast = 0.85f;
                cassiniPosition = 0.72f;
                cassiniWidth = 0.025f;
                cassiniDepth = 0.02f;
                enckePosition = 0.88f;
                enckeWidth = 0.008f;
                forwardScatterStrength = 1.70f;
                orbitRotationSpeed = 0.75f;
                minAsteroidSize = 0.025f;
                maxAsteroidSize = 0.065f;
                break;

            case PlanetaryRingPreset.RockyAsteroid_Belt:
                // Anello di asteroidi rocciosi / basaltici (per pianeti terrestri/vulcanici): polvere scura, rocce piu spesse
                innerRadiusMultiplier = 1.60f;
                outerRadiusMultiplier = 2.80f;
                ringTilt = new Vector3(12.5f, 0.0f, 0.0f);
                mainTint = new Color(0.62f, 0.56f, 0.50f, 0.88f);
                innerTint = new Color(0.48f, 0.42f, 0.38f, 0.55f);
                outerTint = new Color(0.58f, 0.52f, 0.46f, 0.75f);
                shadowSpaceTint = new Color(0.01f, 0.01f, 0.015f, 1.0f);
                forwardScatterGlow = new Color(0.90f, 0.85f, 0.78f, 1.0f);
                overallDensity = 0.90f;
                bandFrequency = 24.0f;
                bandContrast = 0.50f;
                cassiniPosition = 0.60f;
                cassiniWidth = 0.050f;
                cassiniDepth = 0.08f;
                forwardScatterStrength = 0.85f;
                orbitRotationSpeed = 0.4f;
                minAsteroidSize = 0.045f;
                maxAsteroidSize = 0.12f;
                verticalSpread = 0.06f;
                break;

            case PlanetaryRingPreset.CrystallineIce_Ring:
                // Anello di ghiaccio puro brillante: bianco perla / ciano con elevatissimo forward scattering
                innerRadiusMultiplier = 1.45f;
                outerRadiusMultiplier = 2.30f;
                ringTilt = new Vector3(18.0f, 0.0f, 0.0f);
                mainTint = new Color(0.92f, 0.96f, 1.0f, 0.92f);
                innerTint = new Color(0.80f, 0.90f, 0.98f, 0.65f);
                outerTint = new Color(0.85f, 0.93f, 1.0f, 0.85f);
                shadowSpaceTint = new Color(0.01f, 0.02f, 0.04f, 1.0f);
                forwardScatterGlow = new Color(1.0f, 1.0f, 1.0f, 1.0f);
                overallDensity = 1.10f;
                bandFrequency = 42.0f;
                bandContrast = 0.70f;
                cassiniPosition = 0.65f;
                cassiniWidth = 0.030f;
                cassiniDepth = 0.02f;
                forwardScatterStrength = 2.20f;
                orbitRotationSpeed = 0.6f;
                minAsteroidSize = 0.03f;
                maxAsteroidSize = 0.075f;
                break;

            case PlanetaryRingPreset.DenseDebris_Ring:
                // Anello denso ad alta densita di detriti (ideale per pianeti industriali o distrutti)
                innerRadiusMultiplier = 1.30f;
                outerRadiusMultiplier = 2.65f;
                ringTilt = new Vector3(32.0f, 0.0f, 0.0f);
                mainTint = new Color(0.70f, 0.68f, 0.65f, 1.0f);
                innerTint = new Color(0.55f, 0.52f, 0.50f, 0.75f);
                outerTint = new Color(0.65f, 0.62f, 0.60f, 0.90f);
                shadowSpaceTint = new Color(0.015f, 0.015f, 0.02f, 1.0f);
                forwardScatterGlow = new Color(0.95f, 0.92f, 0.88f, 1.0f);
                overallDensity = 1.25f;
                bandFrequency = 28.0f;
                bandContrast = 0.60f;
                cassiniPosition = 0.66f;
                cassiniWidth = 0.042f;
                cassiniDepth = 0.05f;
                forwardScatterStrength = 1.10f;
                orbitRotationSpeed = 0.45f;
                minAsteroidSize = 0.05f;
                maxAsteroidSize = 0.14f;
                verticalSpread = 0.07f;
                break;

            case PlanetaryRingPreset.Custom:
                break;
        }

        SyncPlanetDimensions();
        RebuildRingMesh();
        ConfigureAsteroidParticleSystem();
        UpdateShaderProperties();
        ApplySortingOrder();
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // Visualizza i confini dell'anello nel Scene view
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.4f);
        Matrix4x4 oldMatrix = Gizmos.matrix;
        Transform t = ringDiskTransform != null ? ringDiskTransform : transform;
        Gizmos.matrix = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);

        // Disegna circonferenze interna ed esterna
        int gizmoSegments = 48;
        float step = 360f / gizmoSegments;

        Vector3 prevIn = new Vector3(innerRadius, 0f, 0f);
        Vector3 prevOut = new Vector3(outerRadius, 0f, 0f);

        for (int i = 1; i <= gizmoSegments; i++)
        {
            float rad = i * step * Mathf.Deg2Rad;
            Vector3 nextIn = new Vector3(Mathf.Cos(rad) * innerRadius, 0f, Mathf.Sin(rad) * innerRadius);
            Vector3 nextOut = new Vector3(Mathf.Cos(rad) * outerRadius, 0f, Mathf.Sin(rad) * outerRadius);

            Gizmos.color = new Color(0.9f, 0.7f, 0.3f, 0.6f);
            Gizmos.DrawLine(prevIn, nextIn);

            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
            Gizmos.DrawLine(prevOut, nextOut);

            prevIn = nextIn;
            prevOut = nextOut;
        }

        Gizmos.matrix = oldMatrix;

        // Visualizza l'asse del cono d'ombra planetario in Scene View per verifica immediata
        if (enablePlanetShadow)
        {
            Vector3 pPos = planetTarget != null ? planetTarget.position : transform.position;
            Vector3 shadowDir = Vector3.zero;

            if (starTarget != null)
            {
                Light targetLight = starTarget.GetComponent<Light>();
                if (targetLight != null && targetLight.type == LightType.Directional)
                {
                    shadowDir = targetLight.transform.forward;
                }
                else
                {
                    shadowDir = (pPos - starTarget.position).normalized;
                }
            }

            if (shadowDir.sqrMagnitude < 0.001f && sunLight != null)
            {
                shadowDir = (sunLight.type == LightType.Directional) ? sunLight.transform.forward : (pPos - sunLight.transform.position).normalized;
            }

            if (shadowDir.sqrMagnitude > 0.001f)
            {
                Gizmos.color = new Color(0.2f, 0.6f, 1.0f, 0.85f);
                Gizmos.DrawRay(pPos, shadowDir * (outerRadius * 1.35f));
                Gizmos.DrawWireSphere(pPos + shadowDir * outerRadius, planetRadius * 0.25f);
            }
        }
    }
#endif
}
