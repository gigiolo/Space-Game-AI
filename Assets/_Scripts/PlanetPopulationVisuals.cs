using UnityEngine;
using System.Collections.Generic;
using System.Globalization;

public enum BiomeZoneType
{
    Land = 0,
    Ocean = 1,
    Forbidden = 2
}

public struct EmitterConnectionEdge
{
    public int nodeA;
    public int nodeB;
    public float arcHeight;
    public bool isPrimary;
}

[RequireComponent(typeof(ParticleSystem))]
[ExecuteAlways]
public class PlanetPopulationVisuals : MonoBehaviour
{
    public IReadOnlyList<Vector3> GetOccupiedPositions() => _occupiedPositions;
    public IReadOnlyList<EmitterConnectionEdge> GetConnectionEdges() => _connectionEdges;
    public int TopologyVersion => _topologyVersion;

    public int GetNeighborCount(int emitterIndex)
    {
        if (emitterIndex < 0 || emitterIndex >= _nodeAdjacencyEdges.Count) return 0;
        return _nodeAdjacencyEdges[emitterIndex].Count;
    }

    public IReadOnlyList<int> GetConnectedEdgeIndices(int emitterIndex)
    {
        if (emitterIndex < 0 || emitterIndex >= _nodeAdjacencyEdges.Count) return System.Array.Empty<int>();
        return _nodeAdjacencyEdges[emitterIndex];
    }

    [Header("--- URBANIZZAZIONE & RETE SUPERFICIALE ---")]
    [Tooltip("Se attivo, genera le basi cittadine al suolo oltre ai punti luce ed alle connessioni.")]
    public bool enableCityDecals = true;

    [Header("--- MASCHERA BIOMI & ZONE ---")]
    [Tooltip("Maschera in scala di grigi: Bianco (>= LandThreshold) = Terraferma (Città + Emitter + Connessioni); Grigio (>= OceanThreshold) = Oceano (Solo Emitter + Connessioni, NESSUNA decal città al suolo); Nero (< OceanThreshold) = Inibito/Lava (Nessun emitter).")]
    public Texture2D biomeMask;
    [Range(0f, 1f)] public float landThreshold = 0.55f;
    [Range(0f, 1f)] public float oceanThreshold = 0.20f;
    [Tooltip("Margine radiale di sicurezza dalla costa per la decal urbana (0 = nessun controllo perimetrale, 0.85 = l'ingombro deve stare interamente su terraferma).")]
    [Range(0f, 1f)] public float cityCoastlineSafetyMargin = 0.85f;
    [Tooltip("Se VERO, se una città è vicina alla costa ma non ha spazio per l'ingombro massimo, viene ridimensionata automaticamente per adattarsi alla terraferma disponibile. Se FALSO, la decal viene direttamente soppressa.")]
    public bool adaptCitySizeNearCoast = true;

    [Header("CONFIGURAZIONE STANDARD")]
    public float surfaceRadius = 1.60f; 
    [Tooltip("Dimensione base dei punti luce degli emitter. Modificando questo valore, tutti gli emitter si ridimensionano istantaneamente in tempo reale.")]
    public float baseLightSize = 0.05f;
    public int maxLights = 2000;

    [Header("--- MODALITÀ COLORI ---")]
    [Tooltip("Se TRUE (comportamento standard di gioco), i colori cambiano dinamicamente in base alla temperatura di GameManager (Cryogenic/Nominal/Overheat) e al boost del tap.\nSe FALSE, il colore degli emitter è FISSO su 'idleColor' e le connessioni su 'connectionNightColor'.")]
    public bool useThermodynamicSpectrum = true;

    [Header("--- GERARCHIA & ORGANICITÀ RETE ---")]
    [Tooltip("Moltiplicatore di dimensione per l'hub centrale (primo sbarco / capitale). Aggiornato in tempo reale.")]
    public float centralHubScale = 2.6f;
    [Tooltip("Moltiplicatore di dimensione per gli hub regionali periodici. Aggiornato in tempo reale.")]
    public float regionalHubScale = 1.7f;
    [Tooltip("Angolo minimo (in gradi) tra due connessioni sullo stesso nodo per eliminare i triangoli rigidi tipo wireframe CAD")]
    [Range(40f, 90f)] public float minBranchAngle = 60f;
    [Tooltip("Probabilità che un nodo ordinario crei un secondo collegamento a circuito")]
    [Range(0f, 1f)] public float networkLoopChance = 0.30f;

    [Header("--- URBANIZZAZIONE (City Base - Adesa alla superficie) ---")]
    [Tooltip("Sistema particellare per la texture del terreno urbanizzato")]
    public ParticleSystem cityBasePS;
    [Tooltip("Dimensione base della chiazza di città. Aggiornata in tempo reale.")]
    public float cityBaseSize = 0.15f; 
    [Tooltip("Colore base tenue per le strutture al suolo")]
    public Color cityBaseColor = new Color(0.8f, 0.8f, 0.8f, 1.0f);
    [Tooltip("Quanto ogni base assorbe il colore locale del pianeta sotto di sé (0 = grigio neutro, 1 = colore locale pieno).")]
    [Range(0f, 1f)]
    public float cityPlanetColorBlend = 0.60f;
    [Tooltip("Luminosità minima garantita per la tinta campionata dal pianeta, così le zone scure restano comunque un tenue grigio e non diventano nere.")]
    [Range(0.2f, 0.8f)]
    public float cityAlbedoMinBrightness = 0.55f;
    
    [Tooltip("Probabilità standard che compaia una base cittadina (0.3 = 30%).")]
    [Range(0f, 1f)]
    public float citySpawnChance = 0.3f; 

    [Tooltip("Quanti dei primi emitter avranno SEMPRE una base cittadina (Chance 100%) per feedback iniziale.")]
    public int guaranteedCityCount = 5; 

    [Tooltip("Moltiplicatore di dimensione delle chiazze di città. Aggiornato in tempo reale.")]
    public float citySizeMultiplier = 1.7f;

    [Header("ENERGY FEEDBACK")]
    [ColorUsage(true, true)] public Color idleColor = new Color(1f, 0.6f, 0.2f, 1f); 
    public float idleIntensity = 1.0f;
    [ColorUsage(true, true)] public Color maxPowerColor = new Color(0.4f, 0.8f, 1f, 1f); 
    [Tooltip("Intensità del bagliore emesso quando si tiene premuto l'Energy Button. Aumenta (es. 2.5 - 4.5) per un boost accecante in HDR, o riduci per un effetto più tenue.")]
    public float maxPowerIntensity = 2.5f;
    [Range(1.0f, 2.5f), Tooltip("Fattore di ingrandimento dinamico degli emitter al culmine dell'Energy Button.")]
    public float energyBoostSizeMultiplier = 1.25f;
    [Range(0.1f, 3.0f), Tooltip("Durata in secondi del ritorno graduale al colore base dopo l'impulso di emissione particelle.")]
    public float emissionPulseDuration = 0.9f;

    [Header("THERMAL SPECTRUM COLORS")]
    [ColorUsage(true, true)] public Color cryogenicColor = new Color(0.15f, 0.65f, 1f, 1f); 
    [ColorUsage(true, true)] public Color nominalColor = new Color(1f, 0.95f, 0.8f, 1f); 
    [ColorUsage(true, true)] public Color overheatColor = new Color(1f, 0.35f, 0.05f, 1f); 
    [ColorUsage(true, true)] public Color meltdownColor = new Color(0.95f, 0.05f, 0.05f, 1f);

    [Header("Vincoli di Generazione")]
    [Range(0f, 90f)] public float firstNodeMaxLatitude = 50f;
    [Range(0f, 90f)] public float generalMaxLatitude = 70f;
    public float minDistance = 0.05f;
    public int maxSpawnAttempts = 20;

    [Header("Animazione")] 
    [Range(0.1f, 5.0f)] public float fadeDuration = 1.5f; 

    [Header("Algoritmo Colonizzazione")]
    public float clusterSpread = 0.2f; 
    [Tooltip("Probabilità di generare un nuovo punto isolato invece di espandere un cluster esistente.")]
    public float newHubChance = 0.05f;
    [Tooltip("Numero di emitter iniziali che DEVONO essere vicini al primo prima di permettere nuovi Hub.")]
    public int safeStartCount = 6; 

    [Header("Rendering")]
    public Transform sunLight; 

    [Header("Visual Connections")]
    public ParticleSystem connectionPS; 
    [ColorUsage(true, true)] public Color connectionNightColor = new Color(1f, 0.8f, 0f, 1f);
    public Color connectionDayColor = new Color(0.1f, 0.1f, 0.1f, 0.8f);
    [Range(0f, 3f), Tooltip("Luminosità notturna generale delle linee di connessione. Abbassalo per rendere le linee soffuse ed eleganti.")]
    public float connectionNightIntensity = 0.8f;
    [Range(0f, 3f), Tooltip("Intensità del nucleo centrale bianco/incandescente. Portalo a 0 o riducilo per togliere la luce bianca.")]
    public float connectionCoreIntensity = 1.0f;
    [Range(0f, 2f), Tooltip("Intensità delle onde/impulsi di energia in viaggio. Portalo a 0 se non vuoi onde bianche/impulsi.")]
    public float connectionPulseIntensity = 0.4f;
    public float maxConnectionDistance = 0.5f; 
    [Tooltip("Spessore delle connessioni. Modificando questo valore, tutte le linee esistenti si aggiornano istantaneamente in tempo reale.")]
    public float lineThickness = 0.00125f;
    public float arcHeight = 0.0025f;
    public float randomHeightVariance = 0.01f;
    [Range(1, 5)] public int maxConnectionsPerNode = 2;

    // INTERNE
    private Mesh _arcMesh; 
    private Mesh _cityQuadMesh;
    private ParticleSystemRenderer _psRenderer;
    private ParticleSystemRenderer _connectionRenderer;
    private ParticleSystemRenderer _cityBaseRenderer;
    private ParticleSystem _ps; 
    
    private ParticleSystem.Particle[] _particlesBuffer; 
    private ParticleSystem.Particle[] _connectionsBuffer; 
    private ParticleSystem.Particle[] _cityBuffer; 

    private List<float> _nodeScaleMultipliers = new List<float>();
    private List<bool> _connectionIsPrimary = new List<bool>();
    private List<EmitterConnectionEdge> _connectionEdges = new List<EmitterConnectionEdge>();
    private List<List<int>> _nodeAdjacencyEdges = new List<List<int>>();
    private int _topologyVersion = 0;
    private List<float> _cityScaleMultipliers = new List<float>();
    private List<Vector3> _cityLocalPositions = new List<Vector3>();
    private List<Color32> _cityTargetColors = new List<Color32>();
    private ParticleSystem _emitterPulsePS;
    private Material _emitterPulseMaterial;
    private Material _cachedPsMat;
    private Material _cachedConnMat;
    private Material _cachedCityMat;
    private MaterialPropertyBlock _cityMpb;
    private PlanetVisualData _activeVisualData;
    private int _lastVisualDataCityTintHash = 0;

    // Cache anti-upload per evitare SetParticles/SetColor continui a ogni frame
    private bool _lightsSteady = false;
    private bool _connectionsSteady = false;
    private bool _citiesSteady = false;
    private Color32 _lastAppliedLightColor32;
    private float _lastAppliedEnergyButtonT = -1f;
    private float _lastAppliedParentScale = -1f;
    private float _lastAppliedBaseLightSize = -1f;
    private float _lastAppliedLineThickness = -1f;
    private Color32 _lastAppliedCityColor32;
    private float _lastAppliedCityPlanetBlend = -1f;
    private float _lastAppliedCityAlbedoMin = -1f;
    private float _lastAppliedCitySizeMul = -1f;
    private float _lastAppliedCityBaseSize = -1f;
    private Vector3 _lastSentSunDir = new Vector3(float.NaN, 0f, 0f);
    private Vector3 _lastSentPlanetPos = new Vector3(float.NaN, 0f, 0f);
    private Color _lastSentLightNightColor = new Color(-1f, 0f, 0f, 0f);
    private Color _lastSentConnNightColor = new Color(-1f, 0f, 0f, 0f);
    private Color _lastSentDayColor = new Color(-1f, 0f, 0f, 0f);
    private float _lastSentConnNightInt = -1f;
    private float _lastSentConnCoreInt = -1f;
    private float _lastSentConnPulseInt = -1f;

    // Cache rapida della maschera di bioma e della albedo locale del pianeta
    private Color[] _cachedMaskPixels;
    private int _maskWidth;
    private int _maskHeight;
    private Color[] _cachedAlbedoPixels;
    private int _albedoWidth;
    private int _albedoHeight;
    private Color _planetTintColor = Color.white;
    private Color _planetFallbackColor = new Color(0.8f, 0.8f, 0.8f, 1.0f);
    private bool _hasPlanetColorData = false;

    public int SpawnedCount { get; private set; } = 0;
    private List<Vector3> _occupiedPositions = new List<Vector3>();
    private float _currentEnergyButtonT = 0f;
    
    private static readonly int SunDirID = Shader.PropertyToID("_SunDirection");
    private static readonly int DayColorID = Shader.PropertyToID("_DayColor");
    private static readonly int NightColorID = Shader.PropertyToID("_NightColor");
    private static readonly int PlanetPosID = Shader.PropertyToID("_PlanetPosition");
    private static readonly int NightIntensityPropID = Shader.PropertyToID("_NightIntensity");
    private static readonly int CoreIntensityPropID = Shader.PropertyToID("_CoreIntensity");
    private static readonly int PulseIntensityPropID = Shader.PropertyToID("_PulseIntensity");
    private static readonly int CityDayColorID = Shader.PropertyToID("_CityDayColor");
    private static readonly int CityPlanetColorBlendID = Shader.PropertyToID("_PlanetColorBlend");
    private static readonly int CityNightColorID = Shader.PropertyToID("_CityNightColor");
    private static readonly int CityCoreColorID = Shader.PropertyToID("_CityCoreColor");
    private static readonly int CityPlanetNightTintID = Shader.PropertyToID("_PlanetNightTint");
    
    private struct NeighborCandidate { public int index; public Vector3 position; public float distance; }

    void Awake()
    {
        if (Application.isPlaying)
        {
            _ps = GetComponent<ParticleSystem>();
            _psRenderer = _ps.GetComponent<ParticleSystemRenderer>();

            _particlesBuffer = new ParticleSystem.Particle[maxLights];
            InitializeEmitterPulseSystem();
            var emission = _ps.emission; emission.enabled = false;
            var main = _ps.main; main.loop = false; main.playOnAwake = true; main.maxParticles = maxLights; main.simulationSpace = ParticleSystemSimulationSpace.Local; 
            if (!_ps.isPlaying) _ps.Play();
            
            if (connectionPS != null)
            {
                var connMain = connectionPS.main;
                connMain.loop = false; connMain.playOnAwake = true; connMain.simulationSpace = ParticleSystemSimulationSpace.Local;
                connMain.maxParticles = maxLights * maxConnectionsPerNode; 
                _connectionRenderer = connectionPS.GetComponent<ParticleSystemRenderer>();

                _connectionsBuffer = new ParticleSystem.Particle[connMain.maxParticles];
                GenerateArcMesh();
                if (_connectionRenderer != null && _arcMesh != null)
                {
                    _connectionRenderer.renderMode = ParticleSystemRenderMode.Mesh;
                    _connectionRenderer.mesh = _arcMesh;
                    _connectionRenderer.alignment = ParticleSystemRenderSpace.Local;
                }
                connectionPS.Stop(); connectionPS.Clear(); connectionPS.Play();
            }

            if (cityBasePS != null)
            {
                var cityMain = cityBasePS.main;
                cityMain.loop = false; cityMain.playOnAwake = true; cityMain.simulationSpace = ParticleSystemSimulationSpace.Local;
                cityMain.maxParticles = maxLights;
                cityMain.startRotation3D = true; 

                _cityBaseRenderer = cityBasePS.GetComponent<ParticleSystemRenderer>();
                if (_cityBaseRenderer != null)
                {
                    _cityBaseRenderer.renderMode = ParticleSystemRenderMode.Mesh;
                    GenerateCityQuadMesh();
                    _cityBaseRenderer.mesh = _cityQuadMesh;
                    _cityBaseRenderer.alignment = ParticleSystemRenderSpace.Local;
                }

                _cityBuffer = new ParticleSystem.Particle[maxLights];
                cityBasePS.Stop(); cityBasePS.Clear(); cityBasePS.Play();
            }
            
            UpdateSortingOrdersAndVisibility();
            InitBiomeMask();
            ResetInternalData();
            if (sunLight == null)
            {
                sunLight = FindDirectionalSunLight();
            }
        }
    }

    void Start()
    {
        if (Application.isPlaying && GameManager.Instance != null)
            GameManager.Instance.OnEconomyUpdated += RefreshLights;
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.OnEconomyUpdated -= RefreshLights;
        if (_emitterPulseMaterial != null)
        {
            Destroy(_emitterPulseMaterial);
            _emitterPulseMaterial = null;
        }
    }

    void Update()
    {
        if (this == null || gameObject == null) return;

        Color currentTargetColor;
        Color dynamicConnectionNightColor;

        float tButton = 0f;
        if (Application.isPlaying && GameManager.Instance != null && GameManager.Instance.EffectiveMaxMultiplier > 1.0f)
        {
            tButton = Mathf.Clamp01((GameManager.Instance.CurrentEnergyMultiplier - 1.0f) / (GameManager.Instance.EffectiveMaxMultiplier - 1.0f));
        }
        _currentEnergyButtonT = tButton;

        if (!useThermodynamicSpectrum || !Application.isPlaying || GameManager.Instance == null)
        {
            // Modalità Colori Diretti: controllati direttamente dall'Inspector
            float boostIntensity = Mathf.Lerp(idleIntensity, maxPowerIntensity, tButton);
            currentTargetColor = Color.Lerp(idleColor, maxPowerColor, tButton) * boostIntensity;
            dynamicConnectionNightColor = Color.Lerp(connectionNightColor, maxPowerColor, tButton * 0.4f);
        }
        else
        {
            // Modalità Termodinamica di gioco: calcolata in base allo stato del reattore/pianeta (0.0 .. 1.0)
            float temp = Mathf.Clamp01(GameManager.Instance.CurrentTemperature);

            Color thermalBaseColor = Color.Lerp(nominalColor, overheatColor, temp);
            if (temp > 0.70f)
            {
                float tMeltdown = (temp - 0.70f) / 0.30f;
                thermalBaseColor = Color.Lerp(overheatColor, meltdownColor, tMeltdown);
            }
            float thermalIntensity = Mathf.Lerp(1.2f, 0.35f, temp);
            dynamicConnectionNightColor = Color.Lerp(connectionNightColor, overheatColor, temp * 0.9f);

            if (temp >= 0.95f && UnityEngine.Random.value < 0.30f)
            {
                thermalIntensity *= 0.1f;
            }

            // Transizione fluida durante l'energy boost verso maxPowerColor e maxPowerIntensity
            Color baseWithIntensity = thermalBaseColor * thermalIntensity;
            Color boostWithIntensity = maxPowerColor * maxPowerIntensity;
            currentTargetColor = Color.Lerp(baseWithIntensity, boostWithIntensity, tButton);
            dynamicConnectionNightColor = Color.Lerp(dynamicConnectionNightColor, maxPowerColor, tButton * 0.4f);
        }

        if (Application.isPlaying && sunLight == null)
        {
            sunLight = FindDirectionalSunLight();
        }

        if (Application.isPlaying && sunLight != null)
        {
            Vector3 sunDir = -sunLight.forward;
            Vector3 planetPos = transform.position;
            bool sunChanged = (sunDir - _lastSentSunDir).sqrMagnitude > 1e-6f;
            bool posChanged = (planetPos - _lastSentPlanetPos).sqrMagnitude > 1e-6f;
            bool dayChanged = _lastSentDayColor != connectionDayColor;

            if (_psRenderer != null)
            {
                bool matCreated = _cachedPsMat == null;
                if (matCreated) _cachedPsMat = _psRenderer.material;
                if (matCreated || sunChanged) _cachedPsMat.SetVector(SunDirID, sunDir);
                if (matCreated || posChanged) _cachedPsMat.SetVector(PlanetPosID, planetPos);
                if (matCreated || dayChanged) _cachedPsMat.SetColor(DayColorID, connectionDayColor);
                if (matCreated || _lastSentLightNightColor != currentTargetColor)
                {
                    _cachedPsMat.SetColor(NightColorID, currentTargetColor);
                    _lastSentLightNightColor = currentTargetColor;
                }
            }
            if (_connectionRenderer != null)
            {
                bool matCreated = _cachedConnMat == null;
                if (matCreated) _cachedConnMat = _connectionRenderer.material;
                if (matCreated || sunChanged) _cachedConnMat.SetVector(SunDirID, sunDir);
                if (matCreated || dayChanged) _cachedConnMat.SetColor(DayColorID, connectionDayColor);
                if (matCreated || _lastSentConnNightColor != dynamicConnectionNightColor)
                {
                    _cachedConnMat.SetColor(NightColorID, dynamicConnectionNightColor);
                    _lastSentConnNightColor = dynamicConnectionNightColor;
                }
                if (matCreated || !Mathf.Approximately(_lastSentConnNightInt, connectionNightIntensity))
                {
                    _cachedConnMat.SetFloat(NightIntensityPropID, connectionNightIntensity);
                    _lastSentConnNightInt = connectionNightIntensity;
                }
                if (matCreated || !Mathf.Approximately(_lastSentConnCoreInt, connectionCoreIntensity))
                {
                    _cachedConnMat.SetFloat(CoreIntensityPropID, connectionCoreIntensity);
                    _lastSentConnCoreInt = connectionCoreIntensity;
                }
                if (matCreated || !Mathf.Approximately(_lastSentConnPulseInt, connectionPulseIntensity))
                {
                    _cachedConnMat.SetFloat(PulseIntensityPropID, connectionPulseIntensity);
                    _lastSentConnPulseInt = connectionPulseIntensity;
                }
                if (matCreated || posChanged) _cachedConnMat.SetVector(PlanetPosID, planetPos);
            }
            if (_cityBaseRenderer != null)
            {
                bool matCreated = _cachedCityMat == null;
                if (matCreated) _cachedCityMat = _cityBaseRenderer.material;
                if (matCreated || sunChanged) _cachedCityMat.SetVector(SunDirID, sunDir);
                if (matCreated || posChanged) _cachedCityMat.SetVector(PlanetPosID, planetPos);
            }

            if (sunChanged) _lastSentSunDir = sunDir;
            if (posChanged) _lastSentPlanetPos = planetPos;
            if (dayChanged) _lastSentDayColor = connectionDayColor;
        }

        if (Application.isPlaying) 
        {
            SyncActiveVisualDataCityTintIfChanged();

            // In Low Quality (dispositivi medio-bassi), aggiorna i buffer particellari a frame alterni per dimezzare il carico CPU
            if (!QualityManager.IsLowQuality || (Time.frameCount % 2 == 0))
            {
                AnimateLights(currentTargetColor);
                AnimateConnections();
                AnimateCityBases();
            }
        }
    }

    private void InitializeEmitterPulseSystem()
    {
        Transform existing = transform.Find("EmitterPulseVFX");
        GameObject pulseGo = existing != null ? existing.gameObject : new GameObject("EmitterPulseVFX");
        if (existing == null)
        {
            pulseGo.transform.SetParent(transform, false);
        }

        _emitterPulsePS = pulseGo.GetComponent<ParticleSystem>();
        if (_emitterPulsePS == null) _emitterPulsePS = pulseGo.AddComponent<ParticleSystem>();

        var main = _emitterPulsePS.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 64;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;

        var emission = _emitterPulsePS.emission;
        emission.enabled = false;

        var shape = _emitterPulsePS.shape;
        shape.enabled = false;

        var colLife = _emitterPulsePS.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.45f, 0.35f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var renderer = _emitterPulsePS.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = _psRenderer != null ? _psRenderer.sortingOrder + 1 : 11;

            Shader glowShader = Shader.Find("Aetheris/ProbeGlowParticle");
            if (glowShader != null)
            {
                _emitterPulseMaterial = new Material(glowShader);
                _emitterPulseMaterial.SetColor("_BaseColor", Color.white);
                float peakScale = Mathf.Clamp(maxPowerIntensity * 0.65f, 5.0f, 10.0f);
                float maxComp = Mathf.Max(0.001f, Mathf.Max(maxPowerColor.r, Mathf.Max(maxPowerColor.g, maxPowerColor.b)));
                Color hdrCore = new Color(maxPowerColor.r / maxComp, maxPowerColor.g / maxComp, maxPowerColor.b / maxComp, 1f) * 3.2f;
                _emitterPulseMaterial.SetColor("_CoreColor", hdrCore);
                _emitterPulseMaterial.SetFloat("_Intensity", peakScale);
                _emitterPulseMaterial.SetFloat("_CoreIntensity", 4.5f);
                _emitterPulseMaterial.SetFloat("_CoreSize", 0.36f);
                _emitterPulseMaterial.SetFloat("_HaloFalloff", 1.45f);
                renderer.sharedMaterial = _emitterPulseMaterial;
            }
        }

        if (!_emitterPulsePS.isPlaying) _emitterPulsePS.Play();
    }

    /// <summary>
    /// Attiva un impulso luminoso HDR singolo sull'emitter specificato al rilascio della particella.
    /// </summary>
    public void TriggerEmitterPulse(int emitterIndex)
    {
        float maxComp = Mathf.Max(0.001f, Mathf.Max(maxPowerColor.r, Mathf.Max(maxPowerColor.g, maxPowerColor.b)));
        Color normalizedHue = new Color(maxPowerColor.r / maxComp, maxPowerColor.g / maxComp, maxPowerColor.b / maxComp, 1f);
        EmitEmitterPulse(emitterIndex, normalizedHue);
    }

    public void TriggerEmitterPulse(int emitterIndex, Color pulseColor)
    {
        float maxComp = Mathf.Max(pulseColor.r, Mathf.Max(pulseColor.g, pulseColor.b));
        Color clamped = maxComp > 1f
            ? new Color(pulseColor.r / maxComp, pulseColor.g / maxComp, pulseColor.b / maxComp, pulseColor.a)
            : pulseColor;
        EmitEmitterPulse(emitterIndex, clamped);
    }

    private void EmitEmitterPulse(int emitterIndex, Color pulseColor)
    {
        if (_emitterPulsePS == null || _occupiedPositions == null) return;
        if (emitterIndex < 0 || emitterIndex >= _occupiedPositions.Count) return;
        if (_currentEnergyButtonT >= 0.98f) return;

        Vector3 localPos = _occupiedPositions[emitterIndex];
        float dayAttenuation = 1f;
        if (sunLight != null)
        {
            Vector3 worldNormal = transform.TransformDirection(localPos).normalized;
            float nDotL = Vector3.Dot(worldNormal, -sunLight.forward);
            if (nDotL > 0f)
            {
                dayAttenuation = Mathf.Lerp(1f, 0.72f, Mathf.Clamp01(nDotL / 0.5f));
            }
        }

        float scaleMul = (emitterIndex < _nodeScaleMultipliers.Count) ? _nodeScaleMultipliers[emitterIndex] : 1.0f;
        float parentScale = GetParentScale();
        Color finalPulseColor = pulseColor;
        finalPulseColor.a = Mathf.Clamp01(pulseColor.a) * (1f - _currentEnergyButtonT) * dayAttenuation;

        float emitterWorldSize = (baseLightSize * scaleMul) / parentScale;
        float pulseSize = Mathf.Max(0.09f / parentScale, emitterWorldSize * 3.5f);
        Vector3 radialNormal = localPos.sqrMagnitude > 0.0001f ? localPos.normalized : Vector3.up;

        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
        {
            position = localPos + radialNormal * (0.018f / parentScale),
            velocity = Vector3.zero,
            startLifetime = Mathf.Max(0.15f, emissionPulseDuration),
            startSize = pulseSize,
            startColor = finalPulseColor
        };
        if (!_emitterPulsePS.isPlaying) _emitterPulsePS.Play();
        _emitterPulsePS.Emit(ep, 1);
    }

    private static bool Colors32Differ(Color32 a, Color32 b)
    {
        return a.r != b.r || a.g != b.g || a.b != b.b || a.a != b.a;
    }

    private void AnimateLights(Color targetRGB)
    {
        if (_ps == null || _particlesBuffer == null) return;

        float parentScale = GetParentScale();
        Color32 targetRGB32 = targetRGB;
        bool stateChanged =
            Colors32Differ(_lastAppliedLightColor32, targetRGB32) ||
            !Mathf.Approximately(_lastAppliedEnergyButtonT, _currentEnergyButtonT) ||
            !Mathf.Approximately(_lastAppliedParentScale, parentScale) ||
            !Mathf.Approximately(_lastAppliedBaseLightSize, baseLightSize);

        if (_lightsSteady && !stateChanged) return;

        int count = _ps.GetParticles(_particlesBuffer);
        bool hasChanges = false;
        bool anyFading = false;
        float fadeStep = (1f / Mathf.Max(fadeDuration, 0.01f)) * Time.deltaTime;
        float boostScale = Mathf.Lerp(1.0f, energyBoostSizeMultiplier, _currentEnergyButtonT);

        for (int i = 0; i < count; i++)
        {
            Color32 currentC32 = _particlesBuffer[i].startColor;
            byte targetAlphaByte = currentC32.a;
            if (currentC32.a < 255)
            {
                float nextAlpha = Mathf.MoveTowards(currentC32.a / 255f, 1f, fadeStep);
                byte nextAlphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(nextAlpha * 255f), 0, 255);
                if (nextAlphaByte != currentC32.a)
                {
                    targetAlphaByte = nextAlphaByte;
                    hasChanges = true;
                }
                if (targetAlphaByte < 255) anyFading = true;
            }

            Color32 desiredC32 = targetRGB32;
            desiredC32.a = targetAlphaByte;
            if (Colors32Differ(currentC32, desiredC32))
            {
                _particlesBuffer[i].startColor = desiredC32;
                hasChanges = true;
            }

            float scaleMul = (i < _nodeScaleMultipliers.Count) ? _nodeScaleMultipliers[i] : 1.0f;
            float desiredSize = (baseLightSize * scaleMul * boostScale) / parentScale;
            if (Mathf.Abs(_particlesBuffer[i].startSize - desiredSize) > 0.00002f)
            {
                _particlesBuffer[i].startSize = desiredSize;
                hasChanges = true;
            }
        }
        if (hasChanges) _ps.SetParticles(_particlesBuffer, count);

        _lastAppliedLightColor32 = targetRGB32;
        _lastAppliedEnergyButtonT = _currentEnergyButtonT;
        _lastAppliedParentScale = parentScale;
        _lastAppliedBaseLightSize = baseLightSize;
        _lightsSteady = !anyFading;
    }

    private void AnimateConnections()
    {
        if (connectionPS == null || _connectionsBuffer == null) return;

        bool stateChanged = !Mathf.Approximately(_lastAppliedLineThickness, lineThickness);
        if (_connectionsSteady && !stateChanged) return;

        int count = connectionPS.GetParticles(_connectionsBuffer);
        bool hasChanges = false;
        bool anyFading = false;
        float fadeStep = (1f / Mathf.Max(fadeDuration, 0.01f)) * Time.deltaTime;

        for (int i = 0; i < count; i++)
        {
            Color32 currentC32 = _connectionsBuffer[i].startColor;
            byte targetAlphaByte = currentC32.a;
            if (currentC32.a < 255)
            {
                float nextAlpha = Mathf.MoveTowards(currentC32.a / 255f, 1f, fadeStep);
                byte nextAlphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(nextAlpha * 255f), 0, 255);
                if (nextAlphaByte != currentC32.a)
                {
                    targetAlphaByte = nextAlphaByte;
                    hasChanges = true;
                }
                if (targetAlphaByte < 255) anyFading = true;
            }

            Color32 desiredC32 = new Color32(255, 255, 255, targetAlphaByte);
            if (Colors32Differ(currentC32, desiredC32))
            {
                _connectionsBuffer[i].startColor = desiredC32;
                hasChanges = true;
            }

            bool isPrimary = (i < _connectionIsPrimary.Count) && _connectionIsPrimary[i];
            float desiredThickness = isPrimary ? (lineThickness * 1.35f) : (lineThickness * 0.85f);
            Vector3 currentSize3D = _connectionsBuffer[i].startSize3D;
            if (Mathf.Abs(currentSize3D.x - desiredThickness) > 0.00002f)
            {
                currentSize3D.x = desiredThickness;
                _connectionsBuffer[i].startSize3D = currentSize3D;
                hasChanges = true;
            }
        }
        if (hasChanges) connectionPS.SetParticles(_connectionsBuffer, count);

        _lastAppliedLineThickness = lineThickness;
        _connectionsSteady = !anyFading;
    }

    private void AnimateCityBases()
    {
        if (cityBasePS == null || _cityBuffer == null) return;

        float parentScale = GetParentScale();
        Color32 baseCityC32 = cityBaseColor;
        bool colorParamsChanged =
            Colors32Differ(_lastAppliedCityColor32, baseCityC32) ||
            !Mathf.Approximately(_lastAppliedCityPlanetBlend, cityPlanetColorBlend) ||
            !Mathf.Approximately(_lastAppliedCityAlbedoMin, cityAlbedoMinBrightness);

        if (colorParamsChanged)
        {
            RefreshAllCityTargetColors();
        }

        bool stateChanged =
            colorParamsChanged ||
            !Mathf.Approximately(_lastAppliedCitySizeMul, citySizeMultiplier) ||
            !Mathf.Approximately(_lastAppliedCityBaseSize, cityBaseSize) ||
            !Mathf.Approximately(_lastAppliedParentScale, parentScale);

        if (_citiesSteady && !stateChanged) return;

        int count = cityBasePS.GetParticles(_cityBuffer);
        bool hasChanges = false;
        bool anyFading = false;
        float fadeStep = (1f / Mathf.Max(fadeDuration, 0.01f)) * Time.deltaTime;

        for (int i = 0; i < count; i++)
        {
            Color32 currentC32 = _cityBuffer[i].startColor;
            Color32 targetCityC32 = (i < _cityTargetColors.Count) ? _cityTargetColors[i] : baseCityC32;
            byte fullAlphaByte = targetCityC32.a;
            byte targetAlphaByte = currentC32.a;
            if (currentC32.a < fullAlphaByte)
            {
                float nextAlpha = Mathf.MoveTowards(currentC32.a / (float)Mathf.Max(1, (int)fullAlphaByte), 1f, fadeStep);
                byte nextAlphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(nextAlpha * fullAlphaByte), 0, fullAlphaByte);
                if (nextAlphaByte != currentC32.a)
                {
                    targetAlphaByte = nextAlphaByte;
                    hasChanges = true;
                }
                if (targetAlphaByte < fullAlphaByte) anyFading = true;
            }
            else if (currentC32.a > fullAlphaByte)
            {
                targetAlphaByte = fullAlphaByte;
                hasChanges = true;
            }

            Color32 desiredC32 = targetCityC32;
            desiredC32.a = targetAlphaByte;
            if (Colors32Differ(currentC32, desiredC32))
            {
                _cityBuffer[i].startColor = desiredC32;
                hasChanges = true;
            }

            // Live update per la dimensione della città al suolo
            float hubBonus = (i < _cityScaleMultipliers.Count) ? _cityScaleMultipliers[i] : 1.0f;
            float desiredSize = (cityBaseSize / parentScale) * citySizeMultiplier * hubBonus;
            if (Mathf.Abs(_cityBuffer[i].startSize - desiredSize) > 0.00005f)
            {
                _cityBuffer[i].startSize = desiredSize;
                hasChanges = true;
            }
        }
        if (hasChanges) cityBasePS.SetParticles(_cityBuffer, count);

        _lastAppliedCityColor32 = baseCityC32;
        _lastAppliedCityPlanetBlend = cityPlanetColorBlend;
        _lastAppliedCityAlbedoMin = cityAlbedoMinBrightness;
        _lastAppliedCitySizeMul = citySizeMultiplier;
        _lastAppliedCityBaseSize = cityBaseSize;
        _citiesSteady = !anyFading;
    }

    private float _lastAppliedSurfaceRadius = -1f;

    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            _lightsSteady = false;
            _connectionsSteady = false;
            _citiesSteady = false;
            UpdateSortingOrdersAndVisibility();
            InitBiomeMask();
            if (_lastAppliedSurfaceRadius > 0f && !Mathf.Approximately(_lastAppliedSurfaceRadius, surfaceRadius))
            {
                _lastAppliedSurfaceRadius = surfaceRadius;
                ResetVisuals();
            }
            UpdateVisualPropertiesLive();
        }
    }

    public void UpdateSortingOrdersAndVisibility()
    {
        if (_psRenderer != null) _psRenderer.sortingOrder = 10;
        if (_connectionRenderer != null) _connectionRenderer.sortingOrder = 5;
        if (cityBasePS != null)
        {
            cityBasePS.gameObject.SetActive(enableCityDecals);
            if (_cityBaseRenderer != null) _cityBaseRenderer.sortingOrder = 2;
        }
    }

    public void ApplyPlanetVisualData(PlanetVisualData data)
    {
        if (data == null) return;
        _activeVisualData = data;
        surfaceRadius = data.radius;
        _lastAppliedSurfaceRadius = surfaceRadius;
        enableCityDecals = data.enableCityDecals;

        biomeMask = data.biomeMask;
        landThreshold = data.landThreshold;
        oceanThreshold = data.oceanThreshold;
        cityCoastlineSafetyMargin = data.cityCoastlineSafetyMargin;
        adaptCitySizeNearCoast = data.adaptCitySizeNearCoast;

        ApplyPerPlanetCityTint(data);
        CachePlanetAlbedoColors(data);
        UpdateSortingOrdersAndVisibility();
        InitBiomeMask();

        if (_cityLocalPositions.Count > 0)
        {
            RefreshAllCityTargetColors();
            _citiesSteady = false;
        }
    }

    private int ComputeVisualDataCityTintHash(PlanetVisualData data)
    {
        if (data == null) return 0;
        unchecked
        {
            int h = 17;
            h = h * 31 + data.overrideCityLocalTint.GetHashCode();
            h = h * 31 + data.cityBaseColor.GetHashCode();
            h = h * 31 + data.cityPlanetColorBlend.GetHashCode();
            h = h * 31 + data.cityAlbedoMinBrightness.GetHashCode();
            h = h * 31 + data.cityDayTint.GetHashCode();
            h = h * 31 + data.cityDayPlanetBlend.GetHashCode();
            h = h * 31 + data.cityNightTint.GetHashCode();
            h = h * 31 + data.cityNightCoreTint.GetHashCode();
            h = h * 31 + data.cityNightPlanetBlend.GetHashCode();
            return h;
        }
    }

    private void SyncActiveVisualDataCityTintIfChanged()
    {
        if (_activeVisualData == null) return;
        int currentHash = ComputeVisualDataCityTintHash(_activeVisualData);
        if (currentHash != _lastVisualDataCityTintHash)
        {
            ApplyPerPlanetCityTint(_activeVisualData);
            if (_cityLocalPositions.Count > 0)
            {
                RefreshAllCityTargetColors();
                _citiesSteady = false;
            }
        }
    }

    private void ApplyPerPlanetCityTint(PlanetVisualData data)
    {
        if (data == null) return;
        _lastVisualDataCityTintHash = ComputeVisualDataCityTintHash(data);

        if (!data.overrideCityLocalTint) return;

        cityBaseColor = data.cityBaseColor;
        cityPlanetColorBlend = data.cityPlanetColorBlend;
        cityAlbedoMinBrightness = data.cityAlbedoMinBrightness;

        if (_cityBaseRenderer == null && cityBasePS != null)
        {
            _cityBaseRenderer = cityBasePS.GetComponent<ParticleSystemRenderer>();
        }
        if (_cityBaseRenderer == null) return;

        if (Application.isPlaying)
        {
            if (_cachedCityMat == null) _cachedCityMat = _cityBaseRenderer.material;
            if (_cachedCityMat != null)
            {
                _cachedCityMat.SetColor(CityDayColorID, data.cityDayTint);
                _cachedCityMat.SetFloat(CityPlanetColorBlendID, data.cityDayPlanetBlend);
                _cachedCityMat.SetColor(CityNightColorID, data.cityNightTint);
                _cachedCityMat.SetColor(CityCoreColorID, data.cityNightCoreTint);
                _cachedCityMat.SetFloat(CityPlanetNightTintID, data.cityNightPlanetBlend);
            }
        }
        else
        {
            if (_cityMpb == null) _cityMpb = new MaterialPropertyBlock();
            _cityBaseRenderer.GetPropertyBlock(_cityMpb);
            _cityMpb.SetColor(CityDayColorID, data.cityDayTint);
            _cityMpb.SetFloat(CityPlanetColorBlendID, data.cityDayPlanetBlend);
            _cityMpb.SetColor(CityNightColorID, data.cityNightTint);
            _cityMpb.SetColor(CityCoreColorID, data.cityNightCoreTint);
            _cityMpb.SetFloat(CityPlanetNightTintID, data.cityNightPlanetBlend);
            _cityBaseRenderer.SetPropertyBlock(_cityMpb);
        }
    }

    private void CachePlanetAlbedoColors(PlanetVisualData data)
    {
        if (data == null)
        {
            _cachedAlbedoPixels = null;
            _albedoWidth = 0;
            _albedoHeight = 0;
            _hasPlanetColorData = false;
            return;
        }

        _planetTintColor = data.tintColor;
        _planetFallbackColor = data.hasAtmosphere
            ? Color.Lerp(data.tintColor, data.atmosphereColor, 0.35f)
            : data.tintColor;
        _hasPlanetColorData = true;

        if (data.albedoMap == null)
        {
            _cachedAlbedoPixels = null;
            _albedoWidth = 0;
            _albedoHeight = 0;
            return;
        }

        try
        {
            _cachedAlbedoPixels = ExtractDownsampledPixels(data.albedoMap, 256, 128, out _albedoWidth, out _albedoHeight);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[PlanetPopulationVisuals] Impossibile campionare albedo da {data.albedoMap.name}: {ex.Message}");
            _cachedAlbedoPixels = null;
            _albedoWidth = 0;
            _albedoHeight = 0;
        }
    }

    private static Color[] ExtractDownsampledPixels(Texture2D sourceTex, int maxWidth, int maxHeight, out int width, out int height)
    {
        if (sourceTex == null) { width = 0; height = 0; return null; }
        width = Mathf.Min(sourceTex.width, maxWidth);
        height = Mathf.Min(sourceTex.height, maxHeight);

        RenderTexture tmp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(sourceTex, tmp);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = tmp;
        Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        copy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(tmp);

        Color[] pixels = copy.GetPixels();
        if (Application.isPlaying) Destroy(copy);
        else DestroyImmediate(copy);
        return pixels;
    }

    private Color32 ComputeLocalCityColor(Vector3 localPos)
    {
        if (!_hasPlanetColorData || cityPlanetColorBlend <= 0.001f)
        {
            return cityBaseColor;
        }

        Color sampled = _planetFallbackColor;
        if (_cachedAlbedoPixels != null && _albedoWidth > 0 && _albedoHeight > 0 && localPos.sqrMagnitude > 1e-6f)
        {
            Vector3 dir = localPos.normalized;
            float u = (Mathf.Atan2(dir.x, dir.z) / Mathf.PI + 1f) * 0.5f;
            float vCoord = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) / Mathf.PI + 0.5f;

            int px = Mathf.Clamp(Mathf.FloorToInt(u * (_albedoWidth - 1)), 0, _albedoWidth - 1);
            int py = Mathf.Clamp(Mathf.FloorToInt(vCoord * (_albedoHeight - 1)), 0, _albedoHeight - 1);
            sampled = _cachedAlbedoPixels[py * _albedoWidth + px] * _planetTintColor;
        }

        // Evita che regioni molto scure (es. roccia basaltica o ombre nella albedo) scuriscano la base urbana
        float maxComp = Mathf.Max(sampled.r, Mathf.Max(sampled.g, sampled.b));
        if (maxComp < cityAlbedoMinBrightness)
        {
            float lift = cityAlbedoMinBrightness - maxComp;
            sampled = new Color(
                Mathf.Clamp01(sampled.r + lift),
                Mathf.Clamp01(sampled.g + lift),
                Mathf.Clamp01(sampled.b + lift),
                1f
            );
        }

        Color blended = Color.Lerp(cityBaseColor, sampled, cityPlanetColorBlend);
        blended.a = cityBaseColor.a;
        return blended;
    }

    private void RefreshAllCityTargetColors()
    {
        _cityTargetColors.Clear();
        for (int i = 0; i < _cityLocalPositions.Count; i++)
        {
            _cityTargetColors.Add(ComputeLocalCityColor(_cityLocalPositions[i]));
        }
    }

    public void InitBiomeMask()
    {
        if (biomeMask == null)
        {
            _cachedMaskPixels = null;
            _maskWidth = 0;
            _maskHeight = 0;
            return;
        }

        try
        {
            _cachedMaskPixels = ExtractPixelsSafely(biomeMask, out _maskWidth, out _maskHeight);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[PlanetPopulationVisuals] Impossibile estrarre pixel da {biomeMask.name}: {ex.Message}. Verrà trattato come tutta terraferma.");
            _cachedMaskPixels = null;
            _maskWidth = 0;
            _maskHeight = 0;
        }
    }

    public static Color[] ExtractPixelsSafely(Texture2D sourceTex, out int width, out int height)
    {
        if (sourceTex == null) { width = 0; height = 0; return null; }
        width = sourceTex.width;
        height = sourceTex.height;

        if (sourceTex.isReadable)
        {
            return sourceTex.GetPixels();
        }

        RenderTexture tmp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(sourceTex, tmp);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = tmp;
        Texture2D readableCopy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        readableCopy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        readableCopy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(tmp);

        Color[] pixels = readableCopy.GetPixels();
        if (Application.isPlaying) Destroy(readableCopy);
        else DestroyImmediate(readableCopy);
        return pixels;
    }

    public BiomeZoneType GetBiomeZone(Vector3 normalizedLocalDir)
    {
        if (_cachedMaskPixels == null || _maskWidth == 0 || _maskHeight == 0) return BiomeZoneType.Land;

        float u = (Mathf.Atan2(normalizedLocalDir.x, normalizedLocalDir.z) / Mathf.PI + 1f) * 0.5f;
        float vCoord = Mathf.Asin(Mathf.Clamp(normalizedLocalDir.y, -1f, 1f)) / Mathf.PI + 0.5f;

        int px = Mathf.Clamp(Mathf.FloorToInt(u * (_maskWidth - 1)), 0, _maskWidth - 1);
        int py = Mathf.Clamp(Mathf.FloorToInt(vCoord * (_maskHeight - 1)), 0, _maskHeight - 1);

        Color c = _cachedMaskPixels[py * _maskWidth + px];
        float val = c.grayscale;

        if (val >= landThreshold) return BiomeZoneType.Land;
        if (val >= oceanThreshold) return BiomeZoneType.Ocean;
        return BiomeZoneType.Forbidden;
    }

    public bool TryGetCitySpawnScale(Vector3 localPos, bool isHub, out float finalScale)
    {
        finalScale = 0f;
        if (!enableCityDecals) return false;
        if (_cachedMaskPixels == null)
        {
            finalScale = isHub ? 1.6f : 1.0f;
            return true;
        }

        Vector3 centerDir = localPos.normalized;
        if (GetBiomeZone(centerDir) != BiomeZoneType.Land) return false;

        float baseHubScale = isHub ? 1.6f : 1.0f;
        if (cityCoastlineSafetyMargin <= 0.001f)
        {
            finalScale = baseHubScale;
            return true;
        }

        float parentScale = GetParentScale();
        float fullRadius = (cityBaseSize / parentScale) * citySizeMultiplier * baseHubScale * 0.5f * cityCoastlineSafetyMargin;

        // 1. Verifica ingombro massimo (100% raggio)
        if (CheckPerimeterOnLand(centerDir, fullRadius))
        {
            finalScale = baseHubScale;
            return true;
        }

        // 2. Se non entra per intero e l'adattamento è attivo, proviamo riduzioni progressive
        if (adaptCitySizeNearCoast)
        {
            if (CheckPerimeterOnLand(centerDir, fullRadius * 0.60f))
            {
                finalScale = baseHubScale * 0.60f;
                return true;
            }
            if (CheckPerimeterOnLand(centerDir, fullRadius * 0.35f))
            {
                finalScale = baseHubScale * 0.35f;
                return true;
            }
        }

        // Spazio insufficiente su terraferma: la decal al suolo viene soppressa per non sbordare in mare
        return false;
    }

    private bool CheckPerimeterOnLand(Vector3 centerDir, float footprintRadius)
    {
        float angularDistance = footprintRadius / Mathf.Max(0.1f, surfaceRadius);

        Vector3 up = Mathf.Abs(centerDir.y) > 0.9f ? Vector3.forward : Vector3.up;
        Vector3 tangent = Vector3.Cross(centerDir, up).normalized;
        Vector3 bitangent = Vector3.Cross(centerDir, tangent).normalized;

        float sinDist = Mathf.Sin(angularDistance);
        float cosDist = Mathf.Cos(angularDistance);

        // Campiona 8 punti sul perimetro (cardinali e diagonali)
        for (int i = 0; i < 8; i++)
        {
            float angle = i * (Mathf.PI * 0.25f);
            Vector3 offset = (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * sinDist;
            Vector3 sampleDir = (centerDir * cosDist + offset).normalized;

            if (GetBiomeZone(sampleDir) != BiomeZoneType.Land)
            {
                return false;
            }
        }
        return true;
    }

    public bool CanSpawnCityAt(Vector3 localPos)
    {
        return TryGetCitySpawnScale(localPos, false, out _);
    }

    public Vector3 GetIdealLandingPosition(Vector3 preferredWorldDir)
    {
        Vector3 normPreferred = preferredWorldDir.normalized;
        if (normPreferred == Vector3.zero) normPreferred = Vector3.forward;

        if (_cachedMaskPixels == null)
        {
            return transform.position + normPreferred * surfaceRadius;
        }

        Vector3 localDir = transform.InverseTransformDirection(normPreferred).normalized;
        if (GetBiomeZone(localDir) == BiomeZoneType.Land)
        {
            return transform.position + normPreferred * surfaceRadius;
        }

        Quaternion baseRot = Quaternion.LookRotation(localDir);
        float[] ringAngles = new float[] { 3f, 6f, 10f, 15f, 20f, 25f, 30f, 40f, 50f };
        int samplesPerRing = 12;

        for (int r = 0; r < ringAngles.Length; r++)
        {
            float angle = ringAngles[r];
            for (int s = 0; s < samplesPerRing; s++)
            {
                float phi = (s / (float)samplesPerRing) * 360f;
                Quaternion offsetRot = Quaternion.Euler(
                    Mathf.Sin(phi * Mathf.Deg2Rad) * angle,
                    Mathf.Cos(phi * Mathf.Deg2Rad) * angle,
                    0f
                );
                Vector3 candidateLocalDir = (baseRot * offsetRot * Vector3.forward).normalized;
                if (GetBiomeZone(candidateLocalDir) == BiomeZoneType.Land)
                {
                    Vector3 worldCandidateDir = transform.TransformDirection(candidateLocalDir).normalized;
                    return transform.position + worldCandidateDir * surfaceRadius;
                }
            }
        }

        return transform.position + normPreferred * surfaceRadius;
    }

    public void UpdateVisualPropertiesLive()
    {
        if (this == null || gameObject == null) return;
        
        float tButton = (Application.isPlaying && GameManager.Instance != null && GameManager.Instance.EffectiveMaxMultiplier > 1.0f)
            ? Mathf.Clamp01((GameManager.Instance.CurrentEnergyMultiplier - 1.0f) / (GameManager.Instance.EffectiveMaxMultiplier - 1.0f))
            : 0f;
        _currentEnergyButtonT = tButton;

        Color currentTargetColor;
        if (!useThermodynamicSpectrum || GameManager.Instance == null)
        {
            float boostIntensity = Mathf.Lerp(idleIntensity, maxPowerIntensity, tButton);
            currentTargetColor = Color.Lerp(idleColor, maxPowerColor, tButton) * boostIntensity;
        }
        else
        {
            currentTargetColor = Color.Lerp(nominalColor, maxPowerColor * maxPowerIntensity, tButton);
        }
        Color dynamicConnectionNightColor = connectionNightColor;

        if (Application.isPlaying)
        {
            if (_psRenderer != null)
            {
                if (_cachedPsMat == null) _cachedPsMat = _psRenderer.material;
                if (_cachedPsMat != null)
                {
                    _cachedPsMat.SetColor(NightColorID, currentTargetColor);
                    _cachedPsMat.SetColor(DayColorID, connectionDayColor);
                }
            }
            if (_connectionRenderer != null)
            {
                if (_cachedConnMat == null) _cachedConnMat = _connectionRenderer.material;
                if (_cachedConnMat != null)
                {
                    _cachedConnMat.SetColor(NightColorID, dynamicConnectionNightColor);
                    _cachedConnMat.SetColor(DayColorID, connectionDayColor);
                    _cachedConnMat.SetFloat(NightIntensityPropID, connectionNightIntensity);
                    _cachedConnMat.SetFloat(CoreIntensityPropID, connectionCoreIntensity);
                    _cachedConnMat.SetFloat(PulseIntensityPropID, connectionPulseIntensity);
                }
            }
        }

        AnimateLights(currentTargetColor);
        AnimateConnections();
        AnimateCityBases();
    }

    public void SpawnSpecificEmitter(Vector3 exactPosition)
    {
        int newNodeIndex = _occupiedPositions.Count;
        _lightsSteady = false;
        _nodeScaleMultipliers.Add(centralHubScale);
        _occupiedPositions.Add(exactPosition);
        EnsureAdjacencySize(newNodeIndex);
        SpawnedCount++;

        float parentScale = GetParentScale();
        
        ParticleSystem.EmitParams lightParams = new ParticleSystem.EmitParams();
        lightParams.startColor = new Color(1, 1, 1, 0f); 
        lightParams.startLifetime = float.MaxValue;
        lightParams.startSize = (baseLightSize * centralHubScale) / parentScale; 
        lightParams.position = exactPosition * 1.002f; 
        _ps.Emit(lightParams, 1);

        TryConnectToNeighbors(exactPosition, newNodeIndex, true);

        if (cityBasePS != null && TryGetCitySpawnScale(exactPosition, true, out float cityScale))
        {
            EmitCityBase(exactPosition, parentScale, cityScale);
        }
    }

    private void SpawnParticles(int count)
    {
        if (count > 0) _lightsSteady = false;
        float parentScale = GetParentScale();
        
        ParticleSystem.EmitParams lightParams = new ParticleSystem.EmitParams();
        lightParams.startColor = new Color(1, 1, 1, 0f); 
        lightParams.startLifetime = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Vector3 newPos = GetSmartPosition();
            if (newPos == Vector3.zero) continue;
            
            bool isRegionalHub = (_occupiedPositions.Count % 7 == 0) || (Random.value < newHubChance * 1.8f);
            float scaleMultiplier = isRegionalHub ? regionalHubScale : Random.Range(0.85f, 1.25f);

            int newNodeIndex = _occupiedPositions.Count;
            _nodeScaleMultipliers.Add(scaleMultiplier);
            lightParams.startSize = (baseLightSize * scaleMultiplier) / parentScale;
            lightParams.position = newPos * 1.002f; 
            _ps.Emit(lightParams, 1);

            EnsureAdjacencySize(newNodeIndex);
            TryConnectToNeighbors(newPos, newNodeIndex, isRegionalHub);
            _occupiedPositions.Add(newPos);

            if (cityBasePS != null)
            {
                bool forceCity = _occupiedPositions.Count <= guaranteedCityCount || isRegionalHub;
                if (forceCity || Random.value < citySpawnChance)
                {
                    if (TryGetCitySpawnScale(newPos, isRegionalHub, out float cityScale))
                    {
                        EmitCityBase(newPos, parentScale, cityScale);
                    }
                }
            }
        }
    }

    private void EmitCityBase(Vector3 pos, float parentScale, float scaleMultiplier)
    {
        _citiesSteady = false;
        Color32 targetColor = ComputeLocalCityColor(pos);
        _cityLocalPositions.Add(pos);
        _cityTargetColors.Add(targetColor);

        ParticleSystem.EmitParams cityParams = new ParticleSystem.EmitParams();
        cityParams.startColor = new Color32(targetColor.r, targetColor.g, targetColor.b, 0);
        cityParams.startLifetime = float.MaxValue;
        
        _cityScaleMultipliers.Add(scaleMultiplier);

        cityParams.startSize = (cityBaseSize / parentScale) * citySizeMultiplier * scaleMultiplier;
        cityParams.position = pos * 1.001f;

        Quaternion lookRot = Quaternion.LookRotation(pos.normalized);
        Vector3 euler = lookRot.eulerAngles;
        euler.z = Random.Range(0, 360f);
        cityParams.rotation3D = euler;

        cityBasePS.Emit(cityParams, 1);
    }

    public Vector3 GetLastAddedWorldPosition()
    {
        if (_occupiedPositions.Count > 0)
        {
            Vector3 localPos = _occupiedPositions[_occupiedPositions.Count - 1];
            return transform.TransformPoint(localPos);
        }
        return Vector3.zero;
    }

    public void LoadEncodedPositions(List<string> savedPositions)
    {
        if (savedPositions == null || savedPositions.Count == 0) return;
        ResetInternalData();
        float parentScale = GetParentScale();
        
        ParticleSystem.EmitParams lightParams = new ParticleSystem.EmitParams();
        lightParams.startColor = Color.white; 
        lightParams.startLifetime = float.MaxValue;

        int loadedCounter = 0;
        foreach (string posStr in savedPositions)
        {
            Vector3 pos = StringToVector3(posStr);
            bool isFirst = loadedCounter == 0;
            bool isRegional = (loadedCounter % 7 == 0);
            float scaleMul = isFirst ? centralHubScale : (isRegional ? regionalHubScale : Random.Range(0.85f, 1.25f));

            int newNodeIndex = _occupiedPositions.Count;
            _nodeScaleMultipliers.Add(scaleMul);
            EnsureAdjacencySize(newNodeIndex);
            TryConnectToNeighbors(pos, newNodeIndex, isFirst || isRegional);
            _occupiedPositions.Add(pos);
            loadedCounter++;
            
            lightParams.startSize = (baseLightSize * scaleMul) / parentScale;
            lightParams.position = pos * 1.002f;
            _ps.Emit(lightParams, 1);

            if (cityBasePS != null)
            {
                bool forceCity = loadedCounter <= guaranteedCityCount || isRegional;
                if (forceCity || Random.value < citySpawnChance)
                {
                    if (TryGetCitySpawnScale(pos, isFirst || isRegional, out float cityScale))
                    {
                        EmitCityBase(pos, parentScale, cityScale);
                    }
                }
            }
        }
        SpawnedCount = _occupiedPositions.Count;
    }

    public void RefreshLights() 
    { 
        if (this == null || gameObject == null) return;
        if (GameManager.Instance == null) return; 
        
        int effectiveCap = QualityManager.IsLowQuality ? (maxLights / 2) : maxLights;
        int target = Mathf.Min(GameManager.Instance.EmitterCount, effectiveCap); 
        if (target > SpawnedCount) { SpawnParticles(target - SpawnedCount); SpawnedCount = target; } 
    }

    private Transform FindDirectionalSunLight()
    {
        Light fallback = null;
        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l == null || !l.enabled || l.type != LightType.Directional) continue;
            if (l.gameObject.name == "Sun_Light") return l.transform;
            if (fallback == null) fallback = l;
        }
        return fallback != null ? fallback.transform : null;
    }

    private float GetParentScale() 
    { 
        if (this == null || transform == null) return 1f;
        float s = transform.parent != null ? transform.parent.localScale.x : 1f; 
        return (s == 0) ? 1f : s; 
    }

    private void GenerateArcMesh() {
        if (_arcMesh != null) return;
        _arcMesh = new Mesh(); _arcMesh.name = "Arc_Procedural";
        int segments = 16; float width = 1f; float length = 1f; 
        List<Vector3> vertices = new List<Vector3>(); List<int> triangles = new List<int>(); List<Vector2> uvs = new List<Vector2>();
        for (int i = 0; i <= segments; i++) {
            float t = (float)i / segments; float zPos = t * length; float yPos = Mathf.Sin(t * Mathf.PI); 
            vertices.Add(new Vector3(-width/2, yPos, zPos)); vertices.Add(new Vector3(width/2, yPos, zPos));
            uvs.Add(new Vector2(t, 0)); uvs.Add(new Vector2(t, 1));
            if (i > 0) {
                int cb = i * 2; int pb = (i - 1) * 2;
                triangles.Add(pb + 0); triangles.Add(cb + 0); triangles.Add(pb + 1);
                triangles.Add(pb + 1); triangles.Add(cb + 0); triangles.Add(cb + 1);
                triangles.Add(pb + 0); triangles.Add(pb + 1); triangles.Add(cb + 0);
                triangles.Add(pb + 1); triangles.Add(cb + 1); triangles.Add(cb + 0);
            }
        }
        _arcMesh.SetVertices(vertices); _arcMesh.SetTriangles(triangles, 0); _arcMesh.SetUVs(0, uvs); _arcMesh.RecalculateNormals();
        _arcMesh.RecalculateBounds();
    }

    private void GenerateCityQuadMesh()
    {
        if (_cityQuadMesh != null) return;
        _cityQuadMesh = new Mesh();
        _cityQuadMesh.name = "CityQuad_Tangent";

        Vector3[] vertices = new Vector3[4]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f)
        };

        Vector2[] uvs = new Vector2[4]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };

        int[] triangles = new int[12]
        {
            0, 2, 1,
            2, 3, 1,
            1, 2, 0,
            1, 3, 2
        };

        Vector3[] normals = new Vector3[4]
        {
            Vector3.forward,
            Vector3.forward,
            Vector3.forward,
            Vector3.forward
        };

        _cityQuadMesh.vertices = vertices;
        _cityQuadMesh.uv = uvs;
        _cityQuadMesh.normals = normals;
        _cityQuadMesh.triangles = triangles;
        _cityQuadMesh.RecalculateBounds();
        _cityQuadMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10f);
    }

    private void EnsureAdjacencySize(int nodeIndex)
    {
        while (_nodeAdjacencyEdges.Count <= nodeIndex)
        {
            _nodeAdjacencyEdges.Add(new List<int>(2));
        }
    }

    private void CreateVisualConnection(Vector3 posA, Vector3 posB, int indexA, int indexB, float distance, bool isPrimary = false) {
        _connectionsSteady = false;
        _connectionIsPrimary.Add(isPrimary);

        ParticleSystem.EmitParams lineParams = new ParticleSystem.EmitParams();
        lineParams.position = posA; lineParams.startColor = new Color(1, 1, 1, 0); lineParams.startLifetime = float.MaxValue;
        Vector3 direction = (posB - posA).normalized; Vector3 chordCenter = (posA + posB).normalized; 
        Quaternion rotation = Quaternion.LookRotation(direction, chordCenter);
        lineParams.rotation3D = rotation.eulerAngles;
        float preciseDistance = Vector3.Distance(posA, posB); Vector3 midPoint = (posA + posB) * 0.5f;
        float sag = surfaceRadius - midPoint.magnitude;
        float totalHeight = sag + arcHeight + Random.Range(0f, randomHeightVariance);

        if (indexA >= 0 && indexB >= 0 && indexA != indexB)
        {
            EnsureAdjacencySize(Mathf.Max(indexA, indexB));
            int edgeIndex = _connectionEdges.Count;
            _connectionEdges.Add(new EmitterConnectionEdge
            {
                nodeA = indexA,
                nodeB = indexB,
                arcHeight = totalHeight,
                isPrimary = isPrimary
            });
            _nodeAdjacencyEdges[indexA].Add(edgeIndex);
            _nodeAdjacencyEdges[indexB].Add(edgeIndex);
            _topologyVersion++;
        }

        float finalThickness = isPrimary ? (lineThickness * 1.35f) : (lineThickness * 0.85f);
        lineParams.startSize3D = new Vector3(finalThickness, totalHeight, preciseDistance);
        connectionPS.Emit(lineParams, 1);
    }

    public List<string> GetEncodedPositions() { List<string> list = new List<string>(); foreach (Vector3 pos in _occupiedPositions) list.Add(Vector3ToString(pos)); return list; }
    public void ResetVisuals() { ResetInternalData(); RefreshLights(); }
    
    private void ResetInternalData() { 
        if(_ps) _ps.Clear(); 
        if (connectionPS != null) connectionPS.Clear(); 
        if (cityBasePS != null) cityBasePS.Clear(); 
        _occupiedPositions.Clear(); 
        _nodeScaleMultipliers.Clear();
        _connectionIsPrimary.Clear();
        _connectionEdges.Clear();
        _nodeAdjacencyEdges.Clear();
        _topologyVersion++;
        _cityScaleMultipliers.Clear();
        _cityLocalPositions.Clear();
        _cityTargetColors.Clear();
        if (_emitterPulsePS != null)
        {
            _emitterPulsePS.Clear();
        }
        SpawnedCount = 0; 
        _lightsSteady = false;
        _connectionsSteady = false;
        _citiesSteady = false;
    }
    
    private void TryConnectToNeighbors(Vector3 newPos, int newNodeIndex, bool isHub = false) {
        if (connectionPS == null || _occupiedPositions.Count == 0) return;
        int scanLimit = 50; 
        int startIndex = Mathf.Max(0, _occupiedPositions.Count - scanLimit);
        List<NeighborCandidate> candidates = new List<NeighborCandidate>();

        // Scala la distanza massima per raggio orbitale (es. giganti gassosi)
        float effectiveMaxDist = maxConnectionDistance * Mathf.Max(1f, surfaceRadius / 1.6f);

        for (int i = _occupiedPositions.Count - 1; i >= startIndex; i--) {
            if (i == newNodeIndex) continue;
            float dist = Vector3.Distance(newPos, _occupiedPositions[i]);
            if (dist < effectiveMaxDist) 
                candidates.Add(new NeighborCandidate { index = i, position = _occupiedPositions[i], distance = dist });
        }

        if (candidates.Count == 0) return;

        candidates.Sort((a, b) => a.distance.CompareTo(b.distance));

        Vector3 primaryNeighbor = candidates[0].position;
        bool isPrimaryLine = isHub || (_occupiedPositions.Count < safeStartCount);
        CreateVisualConnection(newPos, primaryNeighbor, newNodeIndex, candidates[0].index, candidates[0].distance, isPrimaryLine);

        if (maxConnectionsPerNode > 1 && candidates.Count > 1) {
            bool allowLoop = isHub || (Random.value < networkLoopChance);
            if (allowLoop) {
                Vector3 dirPrimary = (primaryNeighbor - newPos).normalized;
                for (int k = 1; k < candidates.Count; k++) {
                    Vector3 dirCandidate = (candidates[k].position - newPos).normalized;
                    float angle = Vector3.Angle(dirPrimary, dirCandidate);
                    if (angle >= minBranchAngle) {
                        CreateVisualConnection(newPos, candidates[k].position, newNodeIndex, candidates[k].index, candidates[k].distance, false);
                        break; 
                    }
                }
            }
        }
    }

    private Vector3 GetSmartPosition() {
        int attempts = 0; 
        float limitDegrees = (_occupiedPositions.Count == 0) ? firstNodeMaxLatitude : generalMaxLatitude; 
        float maxY = Mathf.Sin(limitDegrees * Mathf.Deg2Rad);
        
        while (attempts < maxSpawnAttempts) {
            Vector3 candidatePos = Vector3.zero;
            float currentHubChance = (_occupiedPositions.Count > 0 && _occupiedPositions.Count < safeStartCount) ? 0f : newHubChance;

            if (_occupiedPositions.Count == 0 || Random.value < currentHubChance) 
                candidatePos = Random.onUnitSphere * surfaceRadius;
            else 
            { 
                int randomIndex = Random.Range(0, _occupiedPositions.Count); 
                Vector3 randomNeighbor = _occupiedPositions[randomIndex]; 
                Vector3 randomOffset = Random.insideUnitSphere * clusterSpread; 
                candidatePos = (randomNeighbor + randomOffset).normalized * surfaceRadius; 
            }

            float normalizedY = candidatePos.y / surfaceRadius;
            if (Mathf.Abs(normalizedY) > maxY) { attempts++; continue; }
            bool isTooClose = false;
            foreach (var pos in _occupiedPositions) if (Vector3.SqrMagnitude(candidatePos - pos) < minDistance * minDistance) { isTooClose = true; break; }
            if (isTooClose) { attempts++; continue; }

            // Controllo Maschera Biomi (Terraferma vs Oceano vs Zona Proibita)
            if (_cachedMaskPixels != null)
            {
                BiomeZoneType zone = GetBiomeZone(candidatePos.normalized);
                if (zone == BiomeZoneType.Forbidden)
                {
                    attempts++;
                    continue;
                }
                // Il primo nodo (la capitale originaria) deve nascere sempre su terraferma
                if (_occupiedPositions.Count == 0 && zone != BiomeZoneType.Land)
                {
                    attempts++;
                    continue;
                }
            }

            return candidatePos;
        }
        return Vector3.zero;
    }
    private string Vector3ToString(Vector3 v) { return $"{v.x.ToString(CultureInfo.InvariantCulture)}|{v.y.ToString(CultureInfo.InvariantCulture)}|{v.z.ToString(CultureInfo.InvariantCulture)}"; }
    private Vector3 StringToVector3(string s) {
        string[] parts = s.Split('|'); if (parts.Length < 3) return Vector3.zero;
        float x = float.Parse(parts[0], CultureInfo.InvariantCulture); float y = float.Parse(parts[1], CultureInfo.InvariantCulture); float z = float.Parse(parts[2], CultureInfo.InvariantCulture);
        return new Vector3(x, y, z);
    }
}
