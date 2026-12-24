// --- File: _Scripts/VFX/EnergyConvergenceVFXController.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestisce le scariche periodiche di energia convergente sulla rete degli emitter:
/// 1. Oltre una soglia di produzione (e numero minimo di emitter connessi), seleziona
///    un emitter focale preferendo l'emisfero visibile dalla camera e i nodi più connessi.
/// 2. Propaga un'onda di plasma liscia e fluida dalle foglie esterne verso il nodo focale
///    lungo gli archi esatti delle connessioni esistenti (1 sola draw call via mesh dinamica).
/// 3. Alla convergenza, lancia dal nodo focale un fascio denso di particelle/scintille
///    concatenate lungo la stessa identica curva elicoidale di Aetheris/EnergySpiralFlow
///    fino al SuperCondensatore (pool dedicato, zero contesa con EnergyFlowVFX).
/// </summary>
public class EnergyConvergenceVFXController : MonoBehaviour
{
    [Header("Attivazione & Soglia")]
    [Tooltip("Abilita le scariche di convergenza lungo le connessioni e il flusso vorticoso concentrato.")]
    [SerializeField] private bool enableConvergenceVFX = true;

    [Tooltip("Soglia di globalProgress01 oltre cui si attivano le scariche di convergenza.")]
    [Range(0.0f, 0.9f)] [SerializeField] private float activationProgress = 0.30f;

    [Tooltip("Numero minimo di emitter connessi sul pianeta necessario per generare una scarica.")]
    [Range(2, 20)] [SerializeField] private int minConnectedEmitters = 4;

    [Header("Cadenza & Concorrenza Scariche")]
    [Tooltip("Intervallo base in secondi tra una scarica e l'altra subito dopo la soglia.")]
    [SerializeField] private float baseInterval = 5.2f;

    [Tooltip("Intervallo minimo in secondi tra scariche ad alta produzione (endgame).")]
    [SerializeField] private float endgameInterval = 1.6f;

    [Tooltip("Numero massimo di scariche simultanee (High / Low Quality).")]
    [Range(1, 5)] [SerializeField] private int maxConcurrentBurstsHigh = 3;
    [Range(1, 3)] [SerializeField] private int maxConcurrentBurstsLow = 1;

    [Header("Topologia & Onda Superficiale")]
    [Tooltip("Profondità minima (numero di salti BFS) del gruppo di emitter attorno al nodo focale.")]
    [Range(1, 4)] [SerializeField] private int minHops = 2;

    [Tooltip("Profondità massima (numero di salti BFS) raggiunta ad alta produzione.")]
    [Range(2, 5)] [SerializeField] private int maxHops = 4;

    [Tooltip("Numero massimo di segmenti/archi per singola scarica (High / Low Quality).")]
    [Range(4, 48)] [SerializeField] private int maxSegmentsHigh = 24;
    [Range(3, 24)] [SerializeField] private int maxSegmentsLow = 10;

    [Tooltip("Durata del viaggio dell'onda fluida su un singolo arco di connessione (secondi).")]
    [SerializeField] private float hopDuration = 0.36f;

    [Tooltip("Durata della dissolvenza post-passaggio su ciascun arco (secondi).")]
    [SerializeField] private float segmentFadeDuration = 0.42f;

    [Tooltip("Semilarghezza base della scia di plasma sulle connessioni (in spazio locale del pianeta).")]
    [SerializeField] private float waveHalfWidth = 0.014f;

    [Tooltip("Suddivisioni per arco per seguire fedelmente la curvatura della connessione.")]
    [Range(4, 16)] [SerializeField] private int arcSubdivisions = 10;

    [Header("Fascio Vorticoso Concentrato (Comete Concatenate)")]
    [Tooltip("Numero di particelle concatenate lanciate per scarica (inizio soglia -> endgame).")]
    [SerializeField] private int streamParticlesMin = 14;
    [SerializeField] private int streamParticlesMax = 30;

    [Tooltip("Finestra temporale di emissione della scia concatenata (secondi).")]
    [SerializeField] private float streamEmitWindowMin = 0.24f;
    [SerializeField] private float streamEmitWindowMax = 0.46f;

    [Tooltip("Moltiplicatore durata viaggio del fascio concentrato rispetto al flusso base (valori < 1 = più veloce).")]
    [Range(0.25f, 1.0f)] [SerializeField] private float streamTravelDurationMultiplier = 0.62f;

    [Tooltip("Moltiplicatore dimensione testa del fascio rispetto al flusso base.")]
    [Range(1.0f, 3.5f)] [SerializeField] private float streamHeadSizeMultiplier = 1.95f;

    [Tooltip("Moltiplicatore luminosità del nucleo rispetto al flusso base.")]
    [Range(1.0f, 2.5f)] [SerializeField] private float streamBrightnessMultiplier = 1.45f;

    [Tooltip("Budget massimo particelle nel pool dedicato EnergySurgeVFX (High / Low Quality).")]
    [SerializeField] private int surgeMaxParticlesHigh = 160;
    [SerializeField] private int surgeMaxParticlesLow = 48;

    [Header("Asset Opzionali")]
    [SerializeField] private Material waveMaterialAsset = null;
    [SerializeField] private Material surgeFlowMaterialAsset = null;

    // Runtime objects
    private MeshRenderer _waveRenderer;
    private MeshFilter _waveFilter;
    private Mesh _waveMesh;
    private Material _runtimeWaveMaterial;
    private MaterialPropertyBlock _waveMpb;

    private ParticleSystem _surgePS;
    private ParticleSystemRenderer _surgeRenderer;
    private Material _runtimeSurgeMaterial;

    private Camera _cachedMainCamera;
    private float _spawnTimer = 1.0f;
    private float _boundsAnchorTimer = 0f;

    // Dynamic mesh buffers (zero-alloc per frame)
    private readonly List<Vector3> _verts = new List<Vector3>(1024);
    private readonly List<Vector2> _uvs = new List<Vector2>(1024);
    private readonly List<Vector3> _waveDatas = new List<Vector3>(1024);
    private readonly List<Color32> _colors = new List<Color32>(1024);
    private readonly List<int> _indices = new List<int>(2048);

    // Scratch buffers for BFS & candidate selection
    private readonly List<int> _candidateNodes = new List<int>(128);
    private readonly List<float> _candidateWeights = new List<float>(128);
    private readonly Queue<int> _bfsQueue = new Queue<int>(64);
    private readonly Dictionary<int, int> _bfsDepth = new Dictionary<int, int>(64);

    // Active bursts
    private readonly List<ConvergenceBurst> _activeBursts = new List<ConvergenceBurst>(6);

    private class WaveSegment
    {
        public Vector3 localFrom;
        public Vector3 localTo;
        public int fromNodeIndex;
        public int toNodeIndex;
        public float arcHeight;
        public float startDelay;
        public float duration;
        public float fadeDuration;
        public float energyWeight;
        public bool startPulseFired;
    }

    private class ConvergenceBurst
    {
        public PlanetPopulationVisuals population;
        public int focalNodeIndex;
        public Vector3 focalLocalPos;
        public Vector3 launchWorldPos;
        public bool hasConverged;
        public bool impactNotified;
        public float elapsed;
        public float convergeTime;
        public uint sharedSeed;
        public int totalStreamParticles;
        public int emittedStreamParticles;
        public float streamEmitWindow;
        public float streamEmitTimer;
        public float streamTravelLife;
        public float baseStreamSize;
        public Color burstColor;
        public Color32 waveColor32;
        public float burstStrength;
        public int maxDepth;
        public readonly List<WaveSegment> segments = new List<WaveSegment>(24);
    }

    // Shader property IDs
    private static readonly int PropWaveColor = Shader.PropertyToID("_WaveColor");
    private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
    private static readonly int PropMasterBrightness = Shader.PropertyToID("_MasterBrightness");
    private static readonly int PropNoBloomBoost = Shader.PropertyToID("_NoBloomBoost");
    private static readonly int PropPlanetCenter = Shader.PropertyToID("_PlanetCenter");
    private static readonly int PropTargetPos = Shader.PropertyToID("_TargetPos");
    private static readonly int PropPlanetSafeRadius = Shader.PropertyToID("_PlanetSafeRadius");
    private static readonly int PropCoreSize = Shader.PropertyToID("_CoreSize");
    private static readonly int PropCoreIntensity = Shader.PropertyToID("_CoreIntensity");
    private static readonly int PropHaloFalloff = Shader.PropertyToID("_HaloFalloff");
    private static readonly int PropCometStretch = Shader.PropertyToID("_CometStretch");
    private static readonly int PropSwirlTurns = Shader.PropertyToID("_SwirlTurns");
    private static readonly int PropEfficiencyFactor = Shader.PropertyToID("_EfficiencyFactor");
    private static readonly int PropBottleneckRejectRatio = Shader.PropertyToID("_BottleneckRejectRatio");

    public bool IsEnabled => enableConvergenceVFX;
    public float ActivationProgress => activationProgress;

    public void Initialize(Material sharedSpiralFlowAsset = null)
    {
        if (surgeFlowMaterialAsset == null && sharedSpiralFlowAsset != null)
        {
            surgeFlowMaterialAsset = sharedSpiralFlowAsset;
        }

        if (_waveMpb == null) _waveMpb = new MaterialPropertyBlock();

        EnsureWaveMeshRenderer();
        EnsureSurgeParticleSystem();
    }

    private void OnDestroy()
    {
        if (_waveMesh != null)
        {
            Destroy(_waveMesh);
            _waveMesh = null;
        }
        if (_runtimeWaveMaterial != null)
        {
            Destroy(_runtimeWaveMaterial);
            _runtimeWaveMaterial = null;
        }
        if (_runtimeSurgeMaterial != null)
        {
            Destroy(_runtimeSurgeMaterial);
            _runtimeSurgeMaterial = null;
        }
    }

    private void EnsureWaveMeshRenderer()
    {
        if (_waveRenderer == null)
        {
            Transform existing = transform.Find("EnergyConvergenceWavesVFX");
            GameObject go = existing != null ? existing.gameObject : new GameObject("EnergyConvergenceWavesVFX");
            if (existing == null)
            {
                go.transform.SetParent(transform, false);
            }

            _waveFilter = go.GetComponent<MeshFilter>();
            if (_waveFilter == null) _waveFilter = go.AddComponent<MeshFilter>();

            _waveRenderer = go.GetComponent<MeshRenderer>();
            if (_waveRenderer == null) _waveRenderer = go.AddComponent<MeshRenderer>();
        }

        if (_waveMesh == null)
        {
            _waveMesh = new Mesh { name = "ProceduralEnergyConvergenceWaves" };
            _waveMesh.MarkDynamic();
        }
        if (_waveFilter != null) _waveFilter.sharedMesh = _waveMesh;

        _waveRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _waveRenderer.receiveShadows = false;
        _waveRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        _waveRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        _waveRenderer.sortingOrder = 12;

        if (_runtimeWaveMaterial == null)
        {
            if (waveMaterialAsset != null)
            {
                _runtimeWaveMaterial = new Material(waveMaterialAsset);
            }
            else
            {
                Shader waveShader = Shader.Find("Aetheris/EnergyConvergenceWave");
                if (waveShader != null)
                {
                    _runtimeWaveMaterial = new Material(waveShader);
                }
            }
        }
        if (_runtimeWaveMaterial != null)
        {
            _waveRenderer.sharedMaterial = _runtimeWaveMaterial;
        }

        _waveRenderer.enabled = false;
    }

    private void EnsureSurgeParticleSystem()
    {
        if (_surgePS == null)
        {
            Transform existing = transform.Find("EnergySurgeVFX");
            GameObject go = existing != null ? existing.gameObject : new GameObject("EnergySurgeVFX");
            if (existing == null)
            {
                go.transform.SetParent(transform, false);
            }
            _surgePS = go.GetComponent<ParticleSystem>();
            if (_surgePS == null) _surgePS = go.AddComponent<ParticleSystem>();
        }

        var main = _surgePS.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.maxParticles = QualityManager.IsLowQuality ? surgeMaxParticlesLow : surgeMaxParticlesHigh;

        var emission = _surgePS.emission;
        emission.enabled = false;

        var shape = _surgePS.shape;
        shape.enabled = false;

        _surgeRenderer = _surgePS.GetComponent<ParticleSystemRenderer>();
        if (_surgeRenderer != null)
        {
            _surgeRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            _surgeRenderer.alignment = ParticleSystemRenderSpace.View;
            _surgeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _surgeRenderer.receiveShadows = false;
            _surgeRenderer.sortingOrder = 14;

            if (_runtimeSurgeMaterial == null)
            {
                if (surgeFlowMaterialAsset != null)
                {
                    _runtimeSurgeMaterial = new Material(surgeFlowMaterialAsset);
                }
                else
                {
                    Shader spiralShader = Shader.Find("Aetheris/EnergySpiralFlow");
                    if (spiralShader != null)
                    {
                        _runtimeSurgeMaterial = new Material(spiralShader);
                    }
                }
            }
            if (_runtimeSurgeMaterial != null)
            {
                _surgeRenderer.sharedMaterial = _runtimeSurgeMaterial;
            }

            _surgeRenderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.AgePercent,
                ParticleSystemVertexStream.StableRandomX,
                ParticleSystemVertexStream.Center
            });
        }

        if (!_surgePS.isPlaying) _surgePS.Play();
    }

    public void ClearAll()
    {
        _activeBursts.Clear();
        _spawnTimer = 0.75f;
        if (_waveRenderer != null) _waveRenderer.enabled = false;
        if (_waveMesh != null) _waveMesh.Clear();
        if (_surgePS != null) _surgePS.Clear(true);
    }

    public struct ConvergenceUpdateParams
    {
        public PlanetPopulationVisuals population;
        public Vector3 planetCenter;
        public Vector3 targetWorldPos;
        public float safeRadius;
        public Color flowColor;
        public float globalProgress01;
        public float tMult;
        public float effNorm;
        public float rejectRatio;
        public float swirlTurns;
        public float baseTravelLife;
        public float baseParticleSize;
        public float masterBrightness;
        public float coreSize;
        public float coreIntensity;
        public float haloFalloff;
        public float cometStretch;
        public bool paused;
        public System.Action<float> onCondenserImpact;
    }

    public void Tick(in ConvergenceUpdateParams p)
    {
        bool isLow = QualityManager.IsLowQuality;

        if (_surgePS != null)
        {
            var main = _surgePS.main;
            int desiredCap = isLow ? surgeMaxParticlesLow : surgeMaxParticlesHigh;
            if (main.maxParticles != desiredCap) main.maxParticles = desiredCap;
        }

        if (_cachedMainCamera == null || !_cachedMainCamera.isActiveAndEnabled)
        {
            _cachedMainCamera = Camera.main;
        }

        bool canRun = enableConvergenceVFX &&
                      !p.paused &&
                      p.population != null &&
                      p.globalProgress01 >= activationProgress;

        if (!canRun)
        {
            // Permette alle scariche già avviate di concludersi dolcemente se si mette in pausa solo il trigger
            if (p.paused)
            {
                ClearAll();
                return;
            }
        }

        float intensity01 = Mathf.Clamp01(Mathf.InverseLerp(activationProgress, 1.0f, p.globalProgress01));
        float smoothIntensity = Mathf.SmoothStep(0f, 1f, intensity01);

        // Sincronizza i parametri dello shader EnergySpiralFlow sul pool dedicato
        SyncSurgeShaderParams(in p, isLow);

        // Gestione timer di spawn nuove scariche
        if (canRun)
        {
            int maxConcurrent = isLow
                ? maxConcurrentBurstsLow
                : Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1f, maxConcurrentBurstsHigh, smoothIntensity)), 1, maxConcurrentBurstsHigh);
            if (p.tMult > 0.35f && !isLow)
            {
                maxConcurrent = Mathf.Min(maxConcurrentBurstsHigh, maxConcurrent + 1);
            }

            float dynamicInterval = Mathf.Lerp(baseInterval, endgameInterval, smoothIntensity);
            dynamicInterval *= Mathf.Lerp(1.0f, 0.58f, p.tMult);
            dynamicInterval *= Mathf.Lerp(1.45f, 1.0f, p.effNorm);
            if (isLow) dynamicInterval *= 1.35f;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f && _activeBursts.Count < maxConcurrent)
            {
                if (TrySpawnBurst(in p, smoothIntensity, isLow))
                {
                    _spawnTimer = dynamicInterval * Random.Range(0.82f, 1.18f);
                }
                else
                {
                    _spawnTimer = 0.75f;
                }
            }
        }

        if (_activeBursts.Count == 0)
        {
            if (_waveRenderer != null && _waveRenderer.enabled) _waveRenderer.enabled = false;
            return;
        }

        UpdateActiveBursts(in p, isLow);
        RebuildWaveMesh(in p, isLow);
        EmitBoundsAnchorIfNeeded(p.targetWorldPos);
    }

    private void SyncSurgeShaderParams(in ConvergenceUpdateParams p, bool isLow)
    {
        if (_runtimeSurgeMaterial == null) return;

        float effBright = Mathf.Min(6.8f, p.masterBrightness * streamBrightnessMultiplier);
        float effCoreInt = p.coreIntensity * 1.32f;
        float effCoreSize = Mathf.Clamp(p.coreSize * 1.15f, 0.14f, 0.65f);
        float effHalo = Mathf.Max(0.75f, p.haloFalloff * 0.88f);
        float effComet = Mathf.Max(2.2f, p.cometStretch * 1.28f);

        _runtimeSurgeMaterial.SetVector(PropPlanetCenter, p.planetCenter);
        _runtimeSurgeMaterial.SetVector(PropTargetPos, p.targetWorldPos);
        _runtimeSurgeMaterial.SetFloat(PropPlanetSafeRadius, p.safeRadius);
        _runtimeSurgeMaterial.SetFloat(PropMasterBrightness, effBright);
        _runtimeSurgeMaterial.SetFloat(PropNoBloomBoost, isLow ? Mathf.Lerp(1.2f, 2.5f, p.tMult) : Mathf.Lerp(0.45f, 1.05f, p.tMult));
        _runtimeSurgeMaterial.SetFloat(PropCoreSize, effCoreSize);
        _runtimeSurgeMaterial.SetFloat(PropCoreIntensity, effCoreInt);
        _runtimeSurgeMaterial.SetFloat(PropHaloFalloff, effHalo);
        _runtimeSurgeMaterial.SetFloat(PropCometStretch, effComet);
        _runtimeSurgeMaterial.SetFloat(PropSwirlTurns, p.swirlTurns);
        _runtimeSurgeMaterial.SetFloat(PropEfficiencyFactor, p.effNorm);
        // Il flusso concentrato viaggia compatto fino al condensatore (leggerissimo scarto opzionale solo in forte collo di bottiglia)
        _runtimeSurgeMaterial.SetFloat(PropBottleneckRejectRatio, p.rejectRatio * 0.25f);
    }

    private bool TrySpawnBurst(in ConvergenceUpdateParams p, float smoothIntensity, bool isLow)
    {
        PlanetPopulationVisuals pop = p.population;
        IReadOnlyList<Vector3> positions = pop.GetOccupiedPositions();
        IReadOnlyList<EmitterConnectionEdge> edges = pop.GetConnectionEdges();

        if (positions == null || edges == null) return false;
        if (positions.Count < minConnectedEmitters || edges.Count < 2) return false;

        int focalIdx = SelectFocalEmitter(pop, positions);
        if (focalIdx < 0) return false;

        int targetHops = Mathf.RoundToInt(Mathf.Lerp(minHops, maxHops, smoothIntensity));
        if (isLow) targetHops = Mathf.Min(targetHops, 2);
        int maxSegments = isLow ? maxSegmentsLow : maxSegmentsHigh;

        // Costruisce albero BFS attorno a focalIdx
        _bfsQueue.Clear();
        _bfsDepth.Clear();
        _bfsQueue.Enqueue(focalIdx);
        _bfsDepth[focalIdx] = 0;

        ConvergenceBurst burst = new ConvergenceBurst
        {
            population = pop,
            focalNodeIndex = focalIdx,
            focalLocalPos = positions[focalIdx],
            sharedSeed = (uint)Random.Range(1, int.MaxValue),
            burstStrength = Mathf.Lerp(0.55f, 1.0f, smoothIntensity) * Mathf.Lerp(0.6f, 1.0f, p.tMult * 0.5f + 0.5f)
        };

        int maxDepthFound = 0;

        while (_bfsQueue.Count > 0 && burst.segments.Count < maxSegments)
        {
            int curr = _bfsQueue.Dequeue();
            int currDepth = _bfsDepth[curr];
            if (currDepth >= targetHops) continue;

            IReadOnlyList<int> incident = pop.GetConnectedEdgeIndices(curr);
            if (incident == null) continue;

            for (int i = 0; i < incident.Count && burst.segments.Count < maxSegments; i++)
            {
                int eIdx = incident[i];
                if (eIdx < 0 || eIdx >= edges.Count) continue;

                EmitterConnectionEdge edge = edges[eIdx];
                int neighbor = edge.nodeA == curr ? edge.nodeB : edge.nodeA;
                if (neighbor < 0 || neighbor >= positions.Count) continue;
                if (_bfsDepth.ContainsKey(neighbor)) continue;

                int nextDepth = currDepth + 1;
                _bfsDepth[neighbor] = nextDepth;
                if (nextDepth > maxDepthFound) maxDepthFound = nextDepth;

                // Il flusso viaggia da neighbor (figlio esterno) verso curr (genitore interno / nodo focale)
                burst.segments.Add(new WaveSegment
                {
                    localFrom = positions[neighbor],
                    localTo = positions[curr],
                    fromNodeIndex = neighbor,
                    toNodeIndex = curr,
                    arcHeight = edge.arcHeight,
                    duration = hopDuration * Mathf.Lerp(1.0f, 0.78f, p.tMult),
                    fadeDuration = segmentFadeDuration,
                    // startDelay sarà assegnato sotto una volta noto maxDepthFound
                });

                _bfsQueue.Enqueue(neighbor);
            }
        }

        if (burst.segments.Count < 2) return false;

        // Assegna ritardi così che tutte le foglie esterne partano insieme e convergano nello stesso istante sul nodo focale
        float effectiveHopDur = hopDuration * Mathf.Lerp(1.0f, 0.78f, p.tMult);
        burst.maxDepth = Mathf.Max(1, maxDepthFound);
        burst.convergeTime = burst.maxDepth * effectiveHopDur;

        for (int i = 0; i < burst.segments.Count; i++)
        {
            WaveSegment seg = burst.segments[i];
            int depthFromFocal = _bfsDepth[seg.fromNodeIndex];
            seg.startDelay = (burst.maxDepth - depthFromFocal) * effectiveHopDur;
            float depthNorm = burst.maxDepth > 1 ? (float)(depthFromFocal - 1) / (burst.maxDepth - 1) : 0f;
            // Più vicino al nodo focale => onda più spessa e intensa (fiume energetico che raccoglie gli affluenti)
            seg.energyWeight = Mathf.Lerp(1.35f, 0.78f, depthNorm);
        }

        // Normalizza la tinta per non bruciare il canale Color32 della particella (l'intensità HDR sta nello shader)
        float maxComp = Mathf.Max(0.001f, Mathf.Max(p.flowColor.r, Mathf.Max(p.flowColor.g, p.flowColor.b)));
        Color normalizedHue = new Color(
            Mathf.Clamp01(p.flowColor.r / maxComp),
            Mathf.Clamp01(p.flowColor.g / maxComp),
            Mathf.Clamp01(p.flowColor.b / maxComp),
            1f
        );
        burst.burstColor = normalizedHue;
        burst.waveColor32 = new Color32(
            (byte)Mathf.RoundToInt(normalizedHue.r * 255f),
            (byte)Mathf.RoundToInt(normalizedHue.g * 255f),
            (byte)Mathf.RoundToInt(normalizedHue.b * 255f),
            255
        );

        int countMin = isLow ? Mathf.Max(6, streamParticlesMin / 2) : streamParticlesMin;
        int countMax = isLow ? Mathf.Max(10, streamParticlesMax / 2) : streamParticlesMax;
        burst.totalStreamParticles = Mathf.RoundToInt(Mathf.Lerp(countMin, countMax, smoothIntensity));
        burst.streamEmitWindow = Mathf.Lerp(streamEmitWindowMin, streamEmitWindowMax, smoothIntensity);
        burst.streamTravelLife = Mathf.Max(0.65f, p.baseTravelLife * streamTravelDurationMultiplier);
        burst.baseStreamSize = Mathf.Max(0.032f, p.baseParticleSize * streamHeadSizeMultiplier);

        _activeBursts.Add(burst);
        return true;
    }

    private int SelectFocalEmitter(PlanetPopulationVisuals pop, IReadOnlyList<Vector3> positions)
    {
        _candidateNodes.Clear();
        _candidateWeights.Clear();

        Transform planetTf = pop.transform;
        bool hasCam = _cachedMainCamera != null;
        Vector3 camPos = hasCam ? _cachedMainCamera.transform.position : Vector3.zero;
        Vector3 planetPos = planetTf.position;

        float totalVisibleWeight = 0f;
        float totalFallbackWeight = 0f;
        int bestFallbackIdx = -1;

        for (int i = 0; i < positions.Count; i++)
        {
            int deg = pop.GetNeighborCount(i);
            if (deg < 1) continue;

            // Evita di ri-selezionare un nodo focale già impegnato in un burst attivo
            bool alreadyActive = false;
            for (int b = 0; b < _activeBursts.Count; b++)
            {
                if (_activeBursts[b].focalNodeIndex == i)
                {
                    alreadyActive = true;
                    break;
                }
            }
            if (alreadyActive) continue;

            // Peso basato sul grado di connessione (privilegia gli hub con più rami)
            float hubWeight = deg * deg;
            totalFallbackWeight += hubWeight;
            if (bestFallbackIdx < 0) bestFallbackIdx = i;

            if (hasCam)
            {
                Vector3 worldNormal = planetTf.TransformDirection(positions[i]).normalized;
                Vector3 toCam = (camPos - (planetPos + worldNormal * pop.surfaceRadius)).normalized;
                float facing = Vector3.Dot(worldNormal, toCam);
                if (facing > 0.05f)
                {
                    float visWeight = hubWeight * (0.4f + facing * 1.4f);
                    _candidateNodes.Add(i);
                    _candidateWeights.Add(visWeight);
                    totalVisibleWeight += visWeight;
                }
            }
        }

        if (_candidateNodes.Count > 0 && totalVisibleWeight > 0.001f)
        {
            float pick = Random.value * totalVisibleWeight;
            float acc = 0f;
            for (int i = 0; i < _candidateNodes.Count; i++)
            {
                acc += _candidateWeights[i];
                if (pick <= acc) return _candidateNodes[i];
            }
            return _candidateNodes[_candidateNodes.Count - 1];
        }

        // Fallback se la camera non vede emisferi con hub: sceglie casualmente tra tutti gli emitter connessi
        if (totalFallbackWeight > 0.001f)
        {
            float pick = Random.value * totalFallbackWeight;
            float acc = 0f;
            for (int i = 0; i < positions.Count; i++)
            {
                int deg = pop.GetNeighborCount(i);
                if (deg < 1) continue;
                acc += deg * deg;
                if (pick <= acc) return i;
            }
        }

        return bestFallbackIdx;
    }

    private void UpdateActiveBursts(in ConvergenceUpdateParams p, bool isLow)
    {
        float dt = Time.deltaTime;

        for (int b = _activeBursts.Count - 1; b >= 0; b--)
        {
            ConvergenceBurst burst = _activeBursts[b];
            burst.elapsed += dt;

            PlanetPopulationVisuals pop = burst.population;
            if (pop == null)
            {
                _activeBursts.RemoveAt(b);
                continue;
            }

            // 1. Impulsi sugli emitter attraversati dalle onde convergenti
            for (int s = 0; s < burst.segments.Count; s++)
            {
                WaveSegment seg = burst.segments[s];
                if (!seg.startPulseFired && burst.elapsed >= seg.startDelay)
                {
                    seg.startPulseFired = true;
                    Color pulseCol = burst.burstColor;
                    pulseCol.a = Mathf.Lerp(0.45f, 0.90f, seg.energyWeight * 0.65f);
                    pop.TriggerEmitterPulse(seg.fromNodeIndex, pulseCol);
                }
            }

            // 2. Momento della convergenza sul nodo focale: cattura posizione e prepara lancio comete
            if (!burst.hasConverged && burst.elapsed >= burst.convergeTime)
            {
                burst.hasConverged = true;
                burst.launchWorldPos = pop.transform.TransformPoint(burst.focalLocalPos);

                Color focalFlash = Color.Lerp(burst.burstColor, Color.white, 0.35f);
                focalFlash.a = 1f;
                pop.TriggerEmitterPulse(burst.focalNodeIndex, focalFlash);
                burst.streamEmitTimer = 0f;
            }

            // 3. Emissione a treno concatenato lungo la stessa curva elicoidale (identico randomSeed!)
            if (burst.hasConverged && burst.emittedStreamParticles < burst.totalStreamParticles && _surgePS != null)
            {
                float stepInterval = burst.totalStreamParticles > 1
                    ? burst.streamEmitWindow / (burst.totalStreamParticles - 1)
                    : 0f;

                burst.streamEmitTimer -= dt;
                while (burst.emittedStreamParticles < burst.totalStreamParticles && burst.streamEmitTimer <= 0f)
                {
                    EmitChainedStreamParticle(burst, in p, isLow);
                    burst.emittedStreamParticles++;
                    burst.streamEmitTimer += stepInterval;
                    if (stepInterval <= 0.0001f) break;
                }
            }

            // 4. Notifica impatto sul SuperCondensatore all'arrivo della testa della cometa
            if (burst.hasConverged && !burst.impactNotified && burst.elapsed >= burst.convergeTime + burst.streamTravelLife)
            {
                burst.impactNotified = true;
                p.onCondenserImpact?.Invoke(burst.burstStrength);
            }

            // 5. Pulizia quando sia le onde che la sequenza di lancio sono terminate
            float waveEndTime = burst.convergeTime + segmentFadeDuration;
            float streamEndTime = burst.convergeTime + burst.streamTravelLife + burst.streamEmitWindow + 0.1f;
            if (burst.elapsed >= Mathf.Max(waveEndTime, streamEndTime))
            {
                _activeBursts.RemoveAt(b);
            }
        }
    }

    private void EmitChainedStreamParticle(ConvergenceBurst burst, in ConvergenceUpdateParams p, bool isLow)
    {
        if (_surgePS == null) return;

        int idx = burst.emittedStreamParticles;
        int total = Mathf.Max(1, burst.totalStreamParticles);
        float chainT = total > 1 ? (float)idx / (total - 1) : 0f;

        // Testa brillante più grande, poi corpo denso che si assottiglia dolcemente verso la coda
        float headBoost = idx == 0 ? 1.28f : (idx == 1 ? 1.12f : 1.0f);
        float taper = Mathf.Lerp(1.0f, 0.36f, Mathf.Pow(chainT, 0.85f));
        float sizeJitter = Random.Range(0.92f, 1.08f);
        float size = burst.baseStreamSize * headBoost * taper * sizeJitter;
        if (isLow) size *= 1.15f;

        // Lieve variazione di alpha per dare profondità alla scia di scintille
        Color col = idx <= 1
            ? Color.Lerp(burst.burstColor, Color.white, 0.28f)
            : burst.burstColor;
        col.a = Mathf.Lerp(1.0f, 0.55f, chainT) * Mathf.Lerp(0.75f, 1.0f, p.effNorm);

        // Micro-durata costante per mantenere serrate le particelle sulla stessa spirale
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
        {
            position = burst.launchWorldPos,
            velocity = Vector3.zero,
            startLifetime = burst.streamTravelLife,
            startSize = size,
            startColor = col,
            randomSeed = burst.sharedSeed
        };
        _surgePS.Emit(ep, 1);
    }

    private void RebuildWaveMesh(in ConvergenceUpdateParams p, bool isLow)
    {
        if (_waveRenderer == null || _waveMesh == null || _runtimeWaveMaterial == null) return;

        _verts.Clear();
        _uvs.Clear();
        _waveDatas.Clear();
        _colors.Clear();
        _indices.Clear();

        // Sincronizza colore/luminosità materiale onda
        float waveBright = Mathf.Lerp(1.45f, 3.15f, Mathf.Max(p.globalProgress01, p.tMult * 0.85f)) * Mathf.Lerp(0.48f, 1.0f, p.effNorm);
        _runtimeWaveMaterial.SetColor(PropWaveColor, Color.white);
        _runtimeWaveMaterial.SetColor(PropCoreColor, Color.Lerp(p.flowColor * 1.4f, new Color(2.4f, 2.7f, 3.0f, 1f), p.effNorm * 0.75f));
        _runtimeWaveMaterial.SetFloat(PropMasterBrightness, waveBright);
        _runtimeWaveMaterial.SetFloat(PropNoBloomBoost, isLow ? Mathf.Lerp(0.95f, 2.0f, p.tMult) : Mathf.Lerp(0.35f, 0.90f, p.tMult));

        Transform waveTf = _waveRenderer.transform;
        bool hasCam = _cachedMainCamera != null;
        Vector3 camWorldPos = hasCam ? _cachedMainCamera.transform.position : (p.planetCenter + Vector3.back * 6f);
        int subdivisions = isLow ? Mathf.Min(arcSubdivisions, 6) : arcSubdivisions;

        float radiusScale = Mathf.Clamp(p.safeRadius / 1.65f, 0.75f, 2.2f);
        float dynamicBaseHalfWidth = waveHalfWidth * radiusScale * (1f + 0.35f * p.tMult);

        // Posizioniamo i vertici direttamente in world space relative al transform del WaveRenderer (identità di scala/rotazione rispetto al condensatore)
        Matrix4x4 worldToLocal = waveTf.worldToLocalMatrix;

        for (int b = 0; b < _activeBursts.Count; b++)
        {
            ConvergenceBurst burst = _activeBursts[b];
            if (burst.population == null) continue;
            Transform planetTf = burst.population.transform;

            for (int s = 0; s < burst.segments.Count; s++)
            {
                WaveSegment seg = burst.segments[s];
                float localTime = burst.elapsed - seg.startDelay;
                if (localTime < 0f) continue;

                float totalSegTime = seg.duration + seg.fadeDuration;
                if (localTime >= totalSegTime) continue;

                float headPos;
                float segAlpha;
                if (localTime <= seg.duration)
                {
                    float normT = Mathf.Clamp01(localTime / Mathf.Max(0.01f, seg.duration));
                    // Leggera accelerazione fluida verso l'arrivo sul nodo interno
                    headPos = Mathf.Lerp(0f, 1.05f, normT * (0.65f + 0.35f * normT));
                    segAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(normT * 6f));
                }
                else
                {
                    float fadeT = Mathf.Clamp01((localTime - seg.duration) / Mathf.Max(0.01f, seg.fadeDuration));
                    headPos = 1.05f + fadeT * 0.45f;
                    segAlpha = 1f - Mathf.SmoothStep(0f, 1f, fadeT);
                }

                if (segAlpha <= 0.005f) continue;

                Vector3 localMid = (seg.localFrom + seg.localTo) * 0.5f;
                Vector3 localUp = localMid.sqrMagnitude > 1e-6f ? localMid.normalized : Vector3.up;
                Vector3 worldUp = planetTf.TransformDirection(localUp).normalized;
                Vector3 worldA = planetTf.TransformPoint(seg.localFrom);
                Vector3 worldB = planetTf.TransformPoint(seg.localTo);

                float halfW = dynamicBaseHalfWidth * Mathf.Lerp(0.85f, 1.30f, (seg.energyWeight - 0.78f) / 0.57f);
                Vector3 waveData = new Vector3(headPos, segAlpha, seg.energyWeight);

                int baseVert = _verts.Count;

                for (int k = 0; k <= subdivisions; k++)
                {
                    float t = (float)k / subdivisions;
                    float arch = Mathf.Sin(t * Mathf.PI) * seg.arcHeight;
                    Vector3 currLocal = Vector3.Lerp(seg.localFrom, seg.localTo, t) + localUp * arch;
                    Vector3 currWorld = planetTf.TransformPoint(currLocal);

                    float tPrev = Mathf.Max(0f, t - 0.05f);
                    float tNext = Mathf.Min(1f, t + 0.05f);
                    Vector3 pPrev = planetTf.TransformPoint(Vector3.Lerp(seg.localFrom, seg.localTo, tPrev) + localUp * (Mathf.Sin(tPrev * Mathf.PI) * seg.arcHeight));
                    Vector3 pNext = planetTf.TransformPoint(Vector3.Lerp(seg.localFrom, seg.localTo, tNext) + localUp * (Mathf.Sin(tNext * Mathf.PI) * seg.arcHeight));
                    Vector3 tangent = pNext - pPrev;
                    if (tangent.sqrMagnitude < 1e-8f) tangent = worldB - worldA;
                    tangent.Normalize();

                    Vector3 toCam = camWorldPos - currWorld;
                    if (toCam.sqrMagnitude < 1e-6f) toCam = Vector3.back;
                    toCam.Normalize();

                    Vector3 side = Vector3.Cross(tangent, toCam);
                    if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(tangent, worldUp);
                    side.Normalize();

                    Vector3 vLeft = worldToLocal.MultiplyPoint3x4(currWorld - side * halfW);
                    Vector3 vRight = worldToLocal.MultiplyPoint3x4(currWorld + side * halfW);

                    _verts.Add(vLeft);
                    _verts.Add(vRight);
                    _uvs.Add(new Vector2(t, 0f));
                    _uvs.Add(new Vector2(t, 1f));
                    _waveDatas.Add(waveData);
                    _waveDatas.Add(waveData);
                    _colors.Add(burst.waveColor32);
                    _colors.Add(burst.waveColor32);

                    if (k > 0)
                    {
                        int r0 = baseVert + (k - 1) * 2;
                        int r1 = baseVert + k * 2;
                        _indices.Add(r0);
                        _indices.Add(r1);
                        _indices.Add(r0 + 1);

                        _indices.Add(r0 + 1);
                        _indices.Add(r1);
                        _indices.Add(r1 + 1);
                    }
                }
            }
        }

        if (_verts.Count == 0)
        {
            _waveRenderer.enabled = false;
            return;
        }

        _waveMesh.Clear();
        _waveMesh.SetVertices(_verts);
        _waveMesh.SetUVs(0, _uvs);
        _waveMesh.SetUVs(1, _waveDatas);
        _waveMesh.SetColors(_colors);
        _waveMesh.SetTriangles(_indices, 0);
        // Bounds ampi per evitare frustum culling sugli archi in rotazione attorno al pianeta
        _waveMesh.bounds = new Bounds(worldToLocal.MultiplyPoint3x4(p.planetCenter), Vector3.one * (p.safeRadius * 3.5f));
        _waveRenderer.enabled = true;
    }

    private void EmitBoundsAnchorIfNeeded(Vector3 targetWorldPos)
    {
        if (_surgePS == null) return;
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
            _surgePS.Emit(anchor, 1);
        }
    }
}
