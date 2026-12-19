// --- File: _Scripts/VFX/TheoryDataTransferVFXController.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestisce il flusso visivo 3D dei dati dal Dock delle Sonde all'Astrolabio delle Teorie:
/// 1. Un fascio olografico tratteggiato (Aetheris/DataTransferBeam) lungo una curva di Bézier cubica
///    che si aggiorna in LateUpdate per seguire l'orbita della stazione.
/// 2. Pacchetti di dati colorati per rarità che corrono lungo la stessa curva, calibrati per
///    dimensione e luminosità HDR sui frammenti d'Iridio (IridiumShard).
/// 3. Pooling completo di canali e pacchetti (zero Instantiate in gameplay) + TriggerDataPulse all'arrivo.
/// </summary>
public class TheoryDataTransferVFXController : MonoBehaviour
{
    public static TheoryDataTransferVFXController Instance
    {
        get
        {
            if (_instance == null && !_isQuitting)
            {
                _instance = FindFirstObjectByType<TheoryDataTransferVFXController>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set => _instance = value;
    }

    private static TheoryDataTransferVFXController _instance;
    private static bool _isQuitting;

    [Header("Curva di Bézier (Orbita Sicura)")]
    [Tooltip("Numero di vertici del LineRenderer lungo la curva di Bézier.")]
    [Range(12, 48)]
    [SerializeField] private int curveSegments = 26;

    [Tooltip("Estensione del punto di controllo P1 lungo la normale del pad del Dock.")]
    [Range(0.1f, 0.7f)]
    [SerializeField] private float controlOutRatio = 0.34f;

    [Tooltip("Estensione del punto di controllo P2 in ingresso verso il nucleo dell'Astrolabio.")]
    [Range(0.1f, 0.7f)]
    [SerializeField] private float controlInRatio = 0.30f;

    [Tooltip("Sollevamento orbitale verso l'esterno del pianeta per evitare compenetrazioni.")]
    [Range(0.0f, 0.6f)]
    [SerializeField] private float orbitalArcLift = 0.22f;

    [Header("Fascio Olografico Tratteggiato")]
    [Tooltip("Larghezza del fascio olografico lungo la curva.")]
    [SerializeField] private float beamWidth = 0.013f;

    [Tooltip("Durata di apertura direzionale del fascio dal Dock all'Astrolabio (secondi).")]
    [SerializeField] private float beamRevealDuration = 0.26f;

    [Tooltip("Durata di chiusura 'tail-chase' del fascio dopo l'arrivo dell'ultimo pacchetto (secondi).")]
    [SerializeField] private float beamCloseDuration = 0.36f;

    [Tooltip("Colore base HDR del fascio olografico.")]
    [SerializeField] private Color beamBaseColor = new Color(0.12f, 0.85f, 1.40f, 1.0f);

    [Tooltip("Colore HDR dei trattini di telemetria sul fascio.")]
    [SerializeField] private Color beamHighlightColor = new Color(0.75f, 2.00f, 2.60f, 1.0f);

    [Range(0.1f, 1.0f)]
    [SerializeField] private float beamAlpha = 0.62f;

    [Header("Pacchetti Dati (Dimensione & Luminosità stile IridiumShard)")]
    [Tooltip("Scala base del singolo pacchetto (allineata a IridiumShard = 0.009).")]
    [SerializeField] private float packetBaseScale = 0.009f;

    [Tooltip("Emissione base HDR durante il viaggio (allineata a IridiumShard = 1.8).")]
    [SerializeField] private float packetBaseEmission = 1.8f;

    [Tooltip("Picco di emissione HDR durante il luccichio/arrivo (allineata a IridiumShard = 3.6).")]
    [SerializeField] private float packetPeakEmission = 3.6f;

    [Tooltip("Durata del volo di ciascun pacchetto lungo la curva (secondi).")]
    [SerializeField] private float packetFlightDuration = 1.15f;

    [Tooltip("Intervallo temporale tra la partenza di un pacchetto e il successivo (secondi).")]
    [SerializeField] private float packetStaggerInterval = 0.11f;

    [Tooltip("Numero massimo di pacchetti visivi generati per singolo trasferimento.")]
    [Range(1, 16)]
    [SerializeField] private int maxPacketsPerTransfer = 10;

    [Tooltip("Micro-oscillazione elicoidale attorno al fascio guida (si azzera a inizio e fine curva).")]
    [SerializeField] private float microHelixAmplitude = 0.018f;

    [SerializeField] private float microHelixTurns = 1.5f;

    [Header("Scia Micro-Luminosa Pacchetti")]
    [SerializeField] private bool enablePacketTrail = true;
    [SerializeField] private float packetTrailTime = 0.14f;
    [SerializeField] private float packetTrailStartWidth = 0.0075f;
    [SerializeField] private float packetTrailEndWidth = 0.0005f;

    [Header("Materiali Opzionali (Fallback Automatico)")]
    [SerializeField] private Material beamMaterialAsset;
    [SerializeField] private Material packetMaterialAsset;

    [Header("Pool Pre-Allocato")]
    [SerializeField] private int initialChannelPoolSize = 3;
    [SerializeField] private int initialPacketPoolSize = 24;

    private class ChannelSlot
    {
        public GameObject root;
        public LineRenderer line;
        public MaterialPropertyBlock mpb;
        public Vector3[] points;
        public Transform sourcePad;
        public Vector3 p0;
        public Vector3 p1;
        public Vector3 p2;
        public Vector3 p3;
        public float elapsed;
        public float lastPacketArrivalTime;
        public float closeStartTime;
        public bool isClosing;
        public bool isActive;
        public int pendingPackets;
    }

    private class DataPacket
    {
        public GameObject go;
        public Transform tf;
        public MeshRenderer renderer;
        public TrailRenderer trail;
        public MaterialPropertyBlock mpb;
        public ChannelSlot channel;
        public Color rarityColor;
        public float delay;
        public float duration;
        public float elapsed;
        public float seed;
        public float helixSign;
        public float pulseStrength;
        public bool hasStarted;
        public bool isActive;
    }

    private static readonly int PropBeamColor = Shader.PropertyToID("_BeamColor");
    private static readonly int PropHighlightColor = Shader.PropertyToID("_HighlightColor");
    private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
    private static readonly int PropHeadProgress = Shader.PropertyToID("_HeadProgress");
    private static readonly int PropTailProgress = Shader.PropertyToID("_TailProgress");

    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropColor = Shader.PropertyToID("_Color");
    private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

    private readonly List<ChannelSlot> _channels = new List<ChannelSlot>();
    private readonly List<DataPacket> _packets = new List<DataPacket>();
    private readonly List<TheoryRarity> _sampledBuffer = new List<TheoryRarity>();

    private Transform _poolRoot;
    private Material _beamMaterial;
    private Material _packetMaterial;
    private Material _trailMaterial;
    private bool _ownsBeamMaterial;
    private bool _ownsPacketMaterial;
    private bool _ownsTrailMaterial;
    private Camera _cachedMainCamera;
    private bool _isSubscribed;
    private int _lastTransferFrame = -1;
    private bool _lastTransferSucceeded;

    public bool LastTransferSucceeded => _lastTransferFrame == Time.frameCount && _lastTransferSucceeded;

    public bool HasActiveTransfer
    {
        get
        {
            for (int i = 0; i < _channels.Count; i++)
            {
                if (_channels[i].isActive) return true;
            }
            return false;
        }
    }

    public static TheoryDataTransferVFXController EnsureExists(Transform preferredParent = null)
    {
        if (_isQuitting) return null;
        if (Instance != null) return Instance;

        GameObject host = preferredParent != null ? preferredParent.gameObject : new GameObject("TheoryDataTransferVFXController");
        TheoryDataTransferVFXController ctrl = host.GetComponent<TheoryDataTransferVFXController>();
        if (ctrl == null)
        {
            ctrl = host.AddComponent<TheoryDataTransferVFXController>();
        }
        return ctrl;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }
        _instance = this;
        _isQuitting = false;

        EnsurePoolInitialized();
    }

    private void OnEnable()
    {
        if (!_isSubscribed)
        {
            DroneManager.OnTheoryDataTransfer += HandleTheoryDataTransfer;
            _isSubscribed = true;
        }
    }

    private void OnDisable()
    {
        if (_isSubscribed)
        {
            DroneManager.OnTheoryDataTransfer -= HandleTheoryDataTransfer;
            _isSubscribed = false;
        }
        StopAllTransfersImmediate();
    }

    private void OnApplicationQuit()
    {
        _isQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        if (_poolRoot != null)
        {
            Destroy(_poolRoot.gameObject);
        }
        if (_ownsBeamMaterial && _beamMaterial != null) Destroy(_beamMaterial);
        if (_ownsPacketMaterial && _packetMaterial != null) Destroy(_packetMaterial);
        if (_ownsTrailMaterial && _trailMaterial != null) Destroy(_trailMaterial);
    }

    private void LateUpdate()
    {
        bool anyChannelActive = false;
        for (int i = 0; i < _channels.Count; i++)
        {
            if (_channels[i].isActive)
            {
                anyChannelActive = true;
                UpdateChannel(_channels[i], Time.deltaTime);
            }
        }

        if (!anyChannelActive && !HasActivePackets()) return;

        UpdatePackets(Time.deltaTime);
    }

    [ContextMenu("Test Trasferimento Dati (Tutte le Rarità)")]
    public void DebugTestTransfer()
    {
        var sample = new List<TheoryRarity>
        {
            TheoryRarity.Base,
            TheoryRarity.Avanzata,
            TheoryRarity.Rivoluzionaria,
            TheoryRarity.Unificata,
            TheoryRarity.Avanzata,
            TheoryRarity.Unificata
        };
        PlayTransfer(0, sample);
    }

    private void HandleTheoryDataTransfer(int slotIndex, List<TheoryRarity> packetRarities)
    {
        _lastTransferFrame = Time.frameCount;
        _lastTransferSucceeded = PlayTransfer(slotIndex, packetRarities);
    }

    /// <summary>
    /// Avvia un flusso visivo dal pad del Dock (slotIndex) verso l'Astrolabio 3D.
    /// </summary>
    public bool PlayTransfer(int slotIndex, IReadOnlyList<TheoryRarity> rarities)
    {
        if (rarities == null || rarities.Count == 0) return false;

        TheoryAstrolabeController astrolabe = TheoryAstrolabeController.Instance;
        if (astrolabe == null || !astrolabe.IsVisible) return false;

        Transform sourcePad = ResolveDockPad(slotIndex);
        if (sourcePad == null) return false;

        EnsurePoolInitialized();

        ChannelSlot channel = AcquireChannel();
        if (channel == null) return false;

        SampleRarities(rarities, _sampledBuffer);
        int packetCount = _sampledBuffer.Count;
        if (packetCount == 0) return false;

        channel.sourcePad = sourcePad;
        channel.elapsed = 0f;
        channel.isClosing = false;
        channel.isActive = true;
        channel.pendingPackets = packetCount;

        // Forza il calcolo iniziale della curva prima del primo render frame
        RecomputeBezierCurve(channel, astrolabe.GetCoreWorldPosition());
        channel.line.positionCount = curveSegments;
        channel.line.SetPositions(channel.points);
        channel.root.SetActive(true);
        ApplyBeamProperties(channel, headProgress: 0f, tailProgress: 0f);

        float revealLead = beamRevealDuration * 0.65f;
        float maxArrivalTime = revealLead;

        for (int i = 0; i < packetCount; i++)
        {
            DataPacket packet = AcquirePacket();
            if (packet == null) break;

            TheoryRarity rarity = _sampledBuffer[i];
            Color col = astrolabe.GetRarityColor(rarity);

            float delay = revealLead + (i * packetStaggerInterval);
            float duration = packetFlightDuration * Random.Range(0.94f, 1.06f);
            float arrivalTime = delay + duration;
            if (arrivalTime > maxArrivalTime) maxArrivalTime = arrivalTime;

            packet.channel = channel;
            packet.rarityColor = col;
            packet.delay = delay;
            packet.duration = duration;
            packet.elapsed = 0f;
            packet.seed = Random.Range(0f, 10f);
            packet.helixSign = (i % 2 == 0) ? 1f : -1f;
            packet.pulseStrength = (i == packetCount - 1)
                ? Mathf.Clamp(0.65f + packetCount * 0.04f, 0.70f, 1.0f)
                : 0.42f;
            packet.hasStarted = false;
            packet.isActive = true;

            packet.tf.position = channel.p0;
            packet.tf.localScale = Vector3.one * packetBaseScale;
            packet.renderer.enabled = false;
            if (packet.trail != null)
            {
                packet.trail.Clear();
                packet.trail.emitting = false;
                ConfigureTrailColor(packet.trail, col);
            }
            packet.go.SetActive(true);
        }

        channel.lastPacketArrivalTime = maxArrivalTime;
        channel.closeStartTime = maxArrivalTime + 0.06f;
        return true;
    }

    private void UpdateChannel(ChannelSlot channel, float dt)
    {
        TheoryAstrolabeController astrolabe = TheoryAstrolabeController.Instance;
        if (astrolabe == null || !astrolabe.IsVisible || channel.sourcePad == null)
        {
            DeactivateChannel(channel);
            return;
        }

        channel.elapsed += dt;

        RecomputeBezierCurve(channel, astrolabe.GetCoreWorldPosition());
        channel.line.SetPositions(channel.points);

        float headProgress = beamRevealDuration > 0.001f
            ? Mathf.Clamp01(channel.elapsed / beamRevealDuration)
            : 1f;
        headProgress = Mathf.SmoothStep(0f, 1f, headProgress);

        float tailProgress = 0f;
        if (channel.pendingPackets <= 0 && channel.elapsed >= channel.closeStartTime)
        {
            channel.isClosing = true;
            float closeT = beamCloseDuration > 0.001f
                ? Mathf.Clamp01((channel.elapsed - channel.closeStartTime) / beamCloseDuration)
                : 1f;
            tailProgress = Mathf.SmoothStep(0f, 1f, closeT);

            if (closeT >= 1f)
            {
                DeactivateChannel(channel);
                return;
            }
        }

        ApplyBeamProperties(channel, headProgress, tailProgress);
    }

    private void UpdatePackets(float dt)
    {
        TheoryAstrolabeController astrolabe = TheoryAstrolabeController.Instance;
        if (_cachedMainCamera == null) _cachedMainCamera = Camera.main;

        for (int i = 0; i < _packets.Count; i++)
        {
            DataPacket p = _packets[i];
            if (!p.isActive) continue;

            if (p.channel == null || !p.channel.isActive)
            {
                DeactivatePacket(p);
                continue;
            }

            p.elapsed += dt;
            if (p.elapsed < p.delay) continue;

            if (!p.hasStarted)
            {
                p.hasStarted = true;
                p.tf.position = p.channel.p0;
                p.renderer.enabled = true;
                if (p.trail != null && enablePacketTrail)
                {
                    p.trail.Clear();
                    p.trail.emitting = true;
                }
            }

            float rawT = p.duration > 0.001f ? Mathf.Clamp01((p.elapsed - p.delay) / p.duration) : 1f;
            float smoothT = rawT * rawT * (3f - 2f * rawT);
            float accelT = Mathf.Pow(rawT, 1.35f);
            float easedT = Mathf.Lerp(smoothT, accelT, 0.55f);

            Vector3 basePos = EvaluateCubicBezier(p.channel.p0, p.channel.p1, p.channel.p2, p.channel.p3, easedT);
            Vector3 tangent = EvaluateCubicBezierTangent(p.channel.p0, p.channel.p1, p.channel.p2, p.channel.p3, easedT);

            Vector3 finalPos = basePos;
            if (microHelixAmplitude > 0.0001f && tangent.sqrMagnitude > 0.00001f)
            {
                Vector3 dir = tangent.normalized;
                Vector3 refUp = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
                Vector3 sideA = Vector3.Cross(dir, refUp).normalized;
                Vector3 sideB = Vector3.Cross(dir, sideA).normalized;

                float envelope = Mathf.Sin(easedT * Mathf.PI);
                float angle = easedT * microHelixTurns * Mathf.PI * 2f + p.seed;
                Vector3 offset = (sideA * Mathf.Cos(angle) + sideB * Mathf.Sin(angle) * p.helixSign)
                                 * (microHelixAmplitude * envelope);
                finalPos += offset;
            }

            p.tf.position = finalPos;

            // Luccichio & luminosità HDR calibrati su IridiumShard.cs (birth flash + arrivo + glint periodico)
            float birthGlint = Mathf.Pow(Mathf.Clamp01(1f - (p.elapsed - p.delay) / 0.35f), 2f);
            float arrivalFlash = Mathf.SmoothStep(0.82f, 1.0f, rawT);
            float shimmer = 0.5f + 0.5f * Mathf.Sin((Time.time + p.seed) * 7.5f);
            float effectiveGlint = Mathf.Max(Mathf.Max(birthGlint, arrivalFlash), shimmer * 0.45f);

            // Scala base 0.009 + espansione ottica + compensazione distanza camera + risucchio finale nel nucleo
            float coreAbsorbScale = rawT > 0.90f ? Mathf.Lerp(1f, 0.25f, (rawT - 0.90f) / 0.10f) : 1f;
            float scaleMultiplier = (1f + effectiveGlint * 0.35f) * coreAbsorbScale;
            if (_cachedMainCamera != null)
            {
                float distToCam = Vector3.Distance(finalPos, _cachedMainCamera.transform.position);
                scaleMultiplier *= Mathf.Clamp(distToCam / 5.5f, 1.0f, 1.4f);
            }
            p.tf.localScale = Vector3.one * (packetBaseScale * scaleMultiplier);

            ApplyPacketVisuals(p, effectiveGlint);

            if (rawT >= 1f)
            {
                if (astrolabe != null && astrolabe.IsVisible)
                {
                    astrolabe.TriggerDataPulse(p.pulseStrength);
                }
                p.channel.pendingPackets = Mathf.Max(0, p.channel.pendingPackets - 1);
                DeactivatePacket(p);
            }
        }
    }

    private void RecomputeBezierCurve(ChannelSlot channel, Vector3 targetCorePos)
    {
        Vector3 p0 = channel.sourcePad != null ? channel.sourcePad.position : channel.p0;
        Vector3 p3 = targetCorePos;
        Vector3 delta = p3 - p0;
        float dist = Mathf.Max(delta.magnitude, 0.25f);
        Vector3 toTargetDir = delta.sqrMagnitude > 0.00001f ? delta.normalized : Vector3.forward;

        Vector3 planetCenter = ResolvePlanetCenter();
        Vector3 midPoint = (p0 + p3) * 0.5f;
        Vector3 radialOut = (midPoint - planetCenter).sqrMagnitude > 0.0001f
            ? (midPoint - planetCenter).normalized
            : Vector3.up;

        Vector3 padNormal = ResolveOutwardPadNormal(channel.sourcePad, p0, p3, radialOut);

        Vector3 p1 = p0 + padNormal * (dist * controlOutRatio) + radialOut * (dist * orbitalArcLift * 0.45f);
        Vector3 p2 = p3 - toTargetDir * (dist * controlInRatio) + radialOut * (dist * orbitalArcLift);

        channel.p0 = p0;
        channel.p1 = p1;
        channel.p2 = p2;
        channel.p3 = p3;

        int count = Mathf.Max(2, curveSegments);
        if (channel.points == null || channel.points.Length != count)
        {
            channel.points = new Vector3[count];
            channel.line.positionCount = count;
        }

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            channel.points[i] = EvaluateCubicBezier(p0, p1, p2, p3, t);
        }
    }

    private static Vector3 EvaluateCubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float u = 1f - t;
        float uu = u * u;
        float tt = t * t;
        return (uu * u) * p0
             + (3f * uu * t) * p1
             + (3f * u * tt) * p2
             + (tt * t) * p3;
    }

    private static Vector3 EvaluateCubicBezierTangent(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float u = 1f - t;
        return 3f * (u * u) * (p1 - p0)
             + 6f * u * t * (p2 - p1)
             + 3f * (t * t) * (p3 - p2);
    }

    private Vector3 ResolveOutwardPadNormal(Transform pad, Vector3 p0, Vector3 p3, Vector3 fallbackOutward)
    {
        if (pad == null) return fallbackOutward;

        DockAxis axis = DroneManager.Instance != null ? DroneManager.Instance.dockAxis : DockAxis.Up_Y;
        Vector3 dir = SpaceshipLanding.GetAxisDirection(pad, axis, false);
        // Scegliamo il verso dell'asse del pad che punta verso lo spazio esterno / lato Astrolabio
        Vector3 targetBias = ((p3 - p0).normalized * 0.35f + fallbackOutward * 0.65f).normalized;
        if (Vector3.Dot(dir, targetBias) < 0f)
        {
            dir = -dir;
        }
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : fallbackOutward;
    }

    private Vector3 ResolvePlanetCenter()
    {
        OrbitalStructure orbit = OrbitalDockManager.Instance != null
            ? OrbitalDockManager.Instance.GetComponentInParent<OrbitalStructure>()
            : null;
        if (orbit == null) orbit = GetComponentInParent<OrbitalStructure>();
        if (orbit != null && orbit.planetTarget != null)
        {
            return orbit.planetTarget.position;
        }
        return Vector3.zero;
    }

    private Transform ResolveDockPad(int slotIndex)
    {
        if (OrbitalDockManager.Instance != null && OrbitalDockManager.Instance.HasActiveDock)
        {
            Transform pad = OrbitalDockManager.Instance.GetPadForSlot(slotIndex);
            if (pad != null) return pad;
            return OrbitalDockManager.Instance.transform;
        }

        SpaceportHub spaceport = FindFirstObjectByType<SpaceportHub>();
        if (spaceport != null)
        {
            Transform pad = spaceport.GetRandomPad();
            return pad != null ? pad : spaceport.transform;
        }

        return null;
    }

    private void SampleRarities(IReadOnlyList<TheoryRarity> source, List<TheoryRarity> dest)
    {
        dest.Clear();
        int count = source.Count;
        if (count <= maxPacketsPerTransfer)
        {
            for (int i = 0; i < count; i++) dest.Add(source[i]);
            return;
        }

        // Campionamento uniforme per preservare la proporzione di tutte le rarità droppate
        for (int i = 0; i < maxPacketsPerTransfer; i++)
        {
            int idx = Mathf.Min(count - 1, Mathf.FloorToInt(i * (count / (float)maxPacketsPerTransfer)));
            dest.Add(source[idx]);
        }
    }

    private void EnsurePoolInitialized()
    {
        if (_poolRoot == null)
        {
            GameObject rootGo = new GameObject("TheoryDataTransferVFX_Pool");
            rootGo.transform.SetParent(null);
            rootGo.transform.position = Vector3.zero;
            rootGo.transform.rotation = Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;
            _poolRoot = rootGo.transform;
        }

        EnsureMaterials();

        while (_channels.Count < initialChannelPoolSize)
        {
            _channels.Add(CreateChannelSlot(_channels.Count));
        }

        while (_packets.Count < initialPacketPoolSize)
        {
            _packets.Add(CreatePacket(_packets.Count));
        }
    }

    private void EnsureMaterials()
    {
        if (_beamMaterial == null)
        {
            if (beamMaterialAsset != null)
            {
                _beamMaterial = beamMaterialAsset;
            }
            else
            {
                _beamMaterial = Resources.Load<Material>("Mat_DataTransferBeam");
                #if UNITY_EDITOR
                if (_beamMaterial == null)
                {
                    _beamMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_DataTransferBeam.mat");
                }
                #endif
            }

            if (_beamMaterial == null)
            {
                Shader beamShader = Shader.Find("Aetheris/DataTransferBeam");
                if (beamShader == null) beamShader = Shader.Find("Aetheris/HologramAdditive");
                if (beamShader == null) beamShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (beamShader != null)
                {
                    _beamMaterial = new Material(beamShader)
                    {
                        name = "Mat_DataTransferBeam_Runtime"
                    };
                    _ownsBeamMaterial = true;
                }
            }
        }

        if (_packetMaterial == null)
        {
            Material iridiumMat = packetMaterialAsset != null ? packetMaterialAsset : Resources.Load<Material>("Mat_IridiumShard");
            #if UNITY_EDITOR
            if (iridiumMat == null)
            {
                iridiumMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_IridiumShard.mat");
            }
            #endif
            if (iridiumMat != null)
            {
                _packetMaterial = iridiumMat;
            }
            else
            {
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
                if (s == null) s = Shader.Find("Sprites/Default");
                _packetMaterial = new Material(s)
                {
                    name = "Mat_DataPacket_Runtime"
                };
                _packetMaterial.SetFloat("_Surface", 1f);
                _packetMaterial.SetFloat("_Blend", 1f);
                _packetMaterial.SetFloat("_SrcBlend", 1f);
                _packetMaterial.SetFloat("_DstBlend", 10f);
                _packetMaterial.SetFloat("_ZWrite", 0f);
                _packetMaterial.renderQueue = 3000;
                _packetMaterial.EnableKeyword("_EMISSION");
                _packetMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _packetMaterial.EnableKeyword("_BLENDMODE_ADD");
                _ownsPacketMaterial = true;
            }
        }

        if (_trailMaterial == null)
        {
            Shader holoShader = Shader.Find("Aetheris/HologramAdditive");
            if (holoShader == null) holoShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (holoShader != null)
            {
                _trailMaterial = new Material(holoShader)
                {
                    name = "Mat_DataPacketTrail_Runtime"
                };
                _ownsTrailMaterial = true;
            }
        }
    }

    private ChannelSlot CreateChannelSlot(int index)
    {
        GameObject go = new GameObject($"DataTransferBeam_{index}");
        go.transform.SetParent(_poolRoot, false);
        go.SetActive(false);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = false;
        lr.alignment = LineAlignment.View;
        lr.textureMode = LineTextureMode.Stretch;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.startWidth = beamWidth;
        lr.endWidth = beamWidth * 0.72f;
        lr.positionCount = curveSegments;
        lr.startColor = Color.white;
        lr.endColor = Color.white;
        if (_beamMaterial != null) lr.sharedMaterial = _beamMaterial;

        return new ChannelSlot
        {
            root = go,
            line = lr,
            mpb = new MaterialPropertyBlock(),
            points = new Vector3[curveSegments],
            isActive = false
        };
    }

    private DataPacket CreatePacket(int index)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = $"TheoryDataPacket_{index}";
        go.transform.SetParent(_poolRoot, false);
        go.transform.localScale = Vector3.one * packetBaseScale;

        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (_packetMaterial != null) mr.sharedMaterial = _packetMaterial;
        }

        TrailRenderer tr = go.AddComponent<TrailRenderer>();
        tr.enabled = enablePacketTrail;
        tr.emitting = false;
        tr.time = packetTrailTime;
        tr.startWidth = packetTrailStartWidth;
        tr.endWidth = packetTrailEndWidth;
        tr.minVertexDistance = 0.002f;
        tr.autodestruct = false;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        if (_trailMaterial != null) tr.sharedMaterial = _trailMaterial;

        go.SetActive(false);

        return new DataPacket
        {
            go = go,
            tf = go.transform,
            renderer = mr,
            trail = tr,
            mpb = new MaterialPropertyBlock(),
            isActive = false
        };
    }

    private ChannelSlot AcquireChannel()
    {
        for (int i = 0; i < _channels.Count; i++)
        {
            if (!_channels[i].isActive) return _channels[i];
        }

        ChannelSlot extra = CreateChannelSlot(_channels.Count);
        _channels.Add(extra);
        return extra;
    }

    private DataPacket AcquirePacket()
    {
        for (int i = 0; i < _packets.Count; i++)
        {
            if (!_packets[i].isActive) return _packets[i];
        }

        DataPacket extra = CreatePacket(_packets.Count);
        _packets.Add(extra);
        return extra;
    }

    private void ApplyBeamProperties(ChannelSlot channel, float headProgress, float tailProgress)
    {
        if (channel.line == null) return;
        channel.line.GetPropertyBlock(channel.mpb);
        channel.mpb.SetColor(PropBeamColor, beamBaseColor);
        channel.mpb.SetColor(PropHighlightColor, beamHighlightColor);
        channel.mpb.SetFloat(PropAlpha, beamAlpha);
        channel.mpb.SetFloat(PropHeadProgress, headProgress);
        channel.mpb.SetFloat(PropTailProgress, tailProgress);
        channel.line.SetPropertyBlock(channel.mpb);
    }

    private void ApplyPacketVisuals(DataPacket packet, float glint)
    {
        if (packet.renderer == null) return;

        // Nucleo più bianco al picco di scintillio, proprio come IridiumShard.cs
        Color hotCore = Color.Lerp(packet.rarityColor, Color.white, 0.55f);
        Color dynamicColor = Color.Lerp(packet.rarityColor, hotCore, glint);
        float emissionMult = Mathf.Lerp(packetBaseEmission, packetPeakEmission, glint);

        packet.renderer.GetPropertyBlock(packet.mpb);
        packet.mpb.SetColor(PropBaseColor, dynamicColor);
        packet.mpb.SetColor(PropColor, dynamicColor);
        packet.mpb.SetColor(PropEmissionColor, dynamicColor * emissionMult);
        packet.renderer.SetPropertyBlock(packet.mpb);
    }

    private static void ConfigureTrailColor(TrailRenderer trail, Color rarityColor)
    {
        Color head = Color.Lerp(rarityColor, Color.white, 0.4f);
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(head, 0f),
                new GradientColorKey(rarityColor, 0.45f),
                new GradientColorKey(rarityColor * 0.5f, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.9f, 0f),
                new GradientAlphaKey(0.45f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        trail.colorGradient = grad;
    }

    private bool HasActivePackets()
    {
        for (int i = 0; i < _packets.Count; i++)
        {
            if (_packets[i].isActive) return true;
        }
        return false;
    }

    private void DeactivateChannel(ChannelSlot channel)
    {
        channel.isActive = false;
        channel.sourcePad = null;
        if (channel.root != null) channel.root.SetActive(false);
    }

    private void DeactivatePacket(DataPacket packet)
    {
        packet.isActive = false;
        packet.hasStarted = false;
        packet.channel = null;
        if (packet.trail != null)
        {
            packet.trail.Clear();
            packet.trail.emitting = false;
        }
        if (packet.go != null) packet.go.SetActive(false);
    }

    private void StopAllTransfersImmediate()
    {
        for (int i = 0; i < _packets.Count; i++)
        {
            if (_packets[i].isActive) DeactivatePacket(_packets[i]);
        }
        for (int i = 0; i < _channels.Count; i++)
        {
            if (_channels[i].isActive) DeactivateChannel(_channels[i]);
        }
    }
}
