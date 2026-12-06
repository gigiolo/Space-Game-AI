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
public class SuperCondenserController : MonoBehaviour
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

    [Header("Posizionamento Orbitale")]
    [Tooltip("Quota extra sopra il raggio superficiale al Polo Nord del pianeta.")]
    [SerializeField] private float northPoleClearance = 0.72f;

    [Tooltip("Offset locale rispetto alla stazione durante la crociera interplanetaria.")]
    [SerializeField] private Vector3 cruiseStationLocalOffset = new Vector3(0f, 0.55f, 0f);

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

    [Tooltip("Emissioni al secondo massime in High Quality.")]
    [SerializeField] private float maxEmitRateHigh = 22f;

    [Tooltip("Emissioni al secondo massime in Low Quality (mobile medio-basso).")]
    [SerializeField] private float maxEmitRateLow = 6.5f;

    [Tooltip("Numero massimo di particelle vive nel pool Shuriken (High / Low).")]
    [SerializeField] private int maxParticlesHigh = 240;
    [SerializeField] private int maxParticlesLow = 72;

    [Header("Scalabilità Flusso con Emitter & Ricerche")]
    [Tooltip("Intervallo base in secondi tra un'emissione e la successiva per singolo emitter a inizio partita (es. 4.0 = 1 particella ogni 4s per emitter).")]
    [Range(0.2f, 15.0f)] [SerializeField] private float baseSecondsPerEmitter = 4.0f;

    [Tooltip("Fattore di accelerazione per decade (x10) di produzione per emitter data dalle ricerche (es. 0.6 = +60% frequenza ogni x10).")]
    [Range(0.0f, 3.0f)] [SerializeField] private float researchRateLogWeight = 0.6f;

    [Tooltip("Tetto massimo emissioni/sec a riposo in High Quality (tarato su maxParticlesHigh / baseTravelDuration).")]
    [SerializeField] private float maxIdleEmitRateHigh = 12.0f;

    [Tooltip("Tetto massimo emissioni/sec a riposo in Low Quality (mobile medio-basso).")]
    [SerializeField] private float maxIdleEmitRateLow = 3.5f;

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

    private OrbitalStructure _orbitalStructure;
    private PlanetPopulationVisuals _populationVisuals;
    private ParticleSystemRenderer _flowRenderer;
    private Material _runtimeFlowMaterial;
    private MaterialPropertyBlock _condenserMpb;

    private Vector3 _baseVisualScale = Vector3.one;
    private bool _capturedBaseScale = false;
    private bool _isBuilt = false;
    private bool _isVisible = false;
    private float _emitAccumulator = 0f;
    private float _boundsAnchorTimer = 0f;
    private float _populationLookupCooldown = 0f;
    private bool _renderersChecked = false;
    private int _roundRobinIndex = 0;

    private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropPowerProgress = Shader.PropertyToID("_PowerProgress");
    private static readonly int PropHologramBlend = Shader.PropertyToID("_HologramBlend");
    private static readonly int PropFadeAlpha = Shader.PropertyToID("_FadeAlpha");
    private static readonly int PropPlanetCenter = Shader.PropertyToID("_PlanetCenter");
    private static readonly int PropTargetPos = Shader.PropertyToID("_TargetPos");
    private static readonly int PropPlanetSafeRadius = Shader.PropertyToID("_PlanetSafeRadius");
    private static readonly int PropMasterBrightness = Shader.PropertyToID("_MasterBrightness");
    private static readonly int PropNoBloomBoost = Shader.PropertyToID("_NoBloomBoost");
    private static readonly int PropBottleneckRejectRatio = Shader.PropertyToID("_BottleneckRejectRatio");
    private static readonly int PropRejectSplitMin = Shader.PropertyToID("_RejectSplitMin");
    private static readonly int PropRejectSplitMax = Shader.PropertyToID("_RejectSplitMax");
    private static readonly int PropRejectTangentSpeed = Shader.PropertyToID("_RejectTangentSpeed");
    private static readonly int PropRejectOutwardSpeed = Shader.PropertyToID("_RejectOutwardSpeed");
    private static readonly int PropRejectDriftDrag = Shader.PropertyToID("_RejectDriftDrag");
    private static readonly int PropRejectFadeSpeed = Shader.PropertyToID("_RejectFadeSpeed");
    private static readonly int PropEfficiencyFactor = Shader.PropertyToID("_EfficiencyFactor");

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;

        _condenserMpb = new MaterialPropertyBlock();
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

        EnsureRendererListPopulated();
        InitializeFlowParticleSystem();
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
    }

    private void EnsureRendererListPopulated()
    {
        if (condenserRenderers == null) condenserRenderers = new List<Renderer>();
        if (_renderersChecked || condenserRenderers.Count > 0) return;
        _renderersChecked = true;
        if (visualRoot != null)
        {
            Renderer[] found = visualRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null && !(found[i] is ParticleSystemRenderer))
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

        if (condenserLight != null)
        {
            condenserLight.enabled = visible && isBuilt;
        }

        if ((!visible || !isBuilt) && energyFlowPS != null)
        {
            energyFlowPS.Clear(true);
            _emitAccumulator = 0f;
        }
    }

    private void LateUpdate()
    {
        if (!_isVisible) return;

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
                _populationVisuals = FindFirstObjectByType<PlanetPopulationVisuals>();
            }
        }

        bool isCruising = _orbitalStructure != null && _orbitalStructure.IsCruising;
        UpdateAdaptiveTransform(isCruising, out Vector3 planetCenter, out float safeRadius);

        ComputeLiveEnergyVisualState(
            out Color flowColor,
            out float tMult,
            out float incomeFactor,
            out float glowIntensity,
            out float thermalEfficiency,
            out float effNorm);

        bool isUnderConstruction = OrbitalStationManager.Instance != null &&
                                   OrbitalStationManager.Instance.IsPieceUnderConstruction("mod_condenser");

        if (_isBuilt && !isUnderConstruction)
        {
            ApplyCondenserPlaceholderGlow(flowColor, tMult, incomeFactor, glowIntensity, effNorm);
        }

        UpdateFlowVfx(planetCenter, safeRadius, flowColor, tMult, incomeFactor, thermalEfficiency, effNorm, isCruising || !_isBuilt || isUnderConstruction);
    }

    private void UpdateAdaptiveTransform(bool isCruising, out Vector3 planetCenter, out float safeRadius)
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

        if (isCruising)
        {
            transform.localPosition = cruiseStationLocalOffset;
            if (visualRoot != null && visualRoot != gameObject)
            {
                visualRoot.transform.localScale = _baseVisualScale;
            }
            return;
        }

        // Sempre centrato sopra il Polo Nord del pianeta
        float radiusScale = Mathf.Max(0.85f, surfaceRadius / 1.6f);
        float polarDistance = surfaceRadius + (northPoleClearance * radiusScale);
        transform.position = planetCenter + Vector3.up * polarDistance;

        if (visualRoot != null && visualRoot != gameObject)
        {
            visualRoot.transform.localScale = _baseVisualScale * Mathf.Clamp(radiusScale, 0.85f, 1.35f);
        }

        float multSpinBoost = GameManager.Instance != null && GameManager.Instance.EffectiveMaxMultiplier > 1f
            ? Mathf.Clamp01((GameManager.Instance.CurrentEnergyMultiplier - 1f) / (GameManager.Instance.EffectiveMaxMultiplier - 1f))
            : 0f;
        Transform spinTarget = (visualRoot != null && visualRoot != gameObject) ? visualRoot.transform : transform;
        spinTarget.Rotate(Vector3.up, idleSpinSpeed * (1f + multSpinBoost * 2.5f) * Time.deltaTime, Space.Self);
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

            int emitters = Mathf.Max(0, GameManager.Instance.EmitterCount);
            ComputeResearchScaling(out _, out float researchVisual01);
            float emitterFactor = Mathf.Clamp01(Mathf.Log10(1f + emitters) / 3.3f);
            incomeFactor = Mathf.Clamp01(emitterFactor * 0.7f + researchVisual01 * 0.3f);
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

        float pulse = 0.92f + 0.08f * Mathf.Sin(Time.time * (2.6f + tMult * 8.0f));
        float levelBoost = OrbitalStationManager.Instance != null
            ? 1f + 0.12f * Mathf.Max(0, OrbitalStationManager.Instance.GetPieceLevel("mod_condenser") - 1)
            : 1f;

        float effGlowScale = Mathf.Lerp(0.32f, 1.0f, effNorm);
        glowIntensity = Mathf.Lerp(minCondenserEmissionIntensity, maxCondenserEmissionIntensity, Mathf.Max(tMult, incomeFactor * 0.45f)) * pulse * levelBoost * effGlowScale;
    }

    private void ApplyCondenserPlaceholderGlow(Color flowColor, float tMult, float incomeFactor, float glowIntensity, float effNorm)
    {
        EnsureRendererListPopulated();
        if (condenserRenderers == null || condenserRenderers.Count == 0) return;

        float powerProgress = Mathf.Lerp(0.38f, 1.0f, Mathf.Max(tMult, incomeFactor * 0.65f));
        Color hdrEmission = flowColor * glowIntensity;
        Color baseTint = Color.Lerp(new Color(0.18f, 0.22f, 0.28f, 1f), flowColor * 0.6f, 0.35f + 0.45f * tMult);

        for (int i = 0; i < condenserRenderers.Count; i++)
        {
            Renderer r = condenserRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(_condenserMpb);
            _condenserMpb.SetColor(PropEmissionColor, hdrEmission);
            _condenserMpb.SetColor(PropBaseColor, baseTint);
            _condenserMpb.SetFloat(PropPowerProgress, powerProgress);
            _condenserMpb.SetFloat(PropHologramBlend, 0f);
            _condenserMpb.SetFloat(PropFadeAlpha, 1f);
            r.SetPropertyBlock(_condenserMpb);
        }

        if (condenserLight != null)
        {
            condenserLight.enabled = true;
            condenserLight.color = flowColor;
            condenserLight.intensity = Mathf.Lerp(0.6f, maxLightIntensity, Mathf.Max(tMult, incomeFactor * 0.4f)) * Mathf.Lerp(0.30f, 1.0f, effNorm);
        }
    }

    private void UpdateFlowVfx(Vector3 planetCenter, float safeRadius, Color flowColor, float tMult, float incomeFactor, float thermalEfficiency, float effNorm, bool pauseEmission)
    {
        if (energyFlowPS == null) return;

        bool isLow = QualityManager.IsLowQuality;
        var main = energyFlowPS.main;
        int desiredCap = isLow ? maxParticlesLow : maxParticlesHigh;
        if (main.maxParticles != desiredCap)
        {
            main.maxParticles = desiredCap;
        }

        ComputeResearchScaling(out float researchRateMult, out float researchVisual01);

        Vector3 targetWorldPos = transform.position;
        if (_runtimeFlowMaterial != null)
        {
            float rejectRatio = ComputeBottleneckRejectRatio();
            float splitMin = Mathf.Min(rejectSplitMinT, rejectSplitMaxT);
            float splitMax = Mathf.Max(rejectSplitMinT, rejectSplitMaxT);
            float effBrightnessScale = Mathf.Lerp(0.75f, 1.0f, effNorm);
            float researchBrightMult = 1f + researchVisual01 * researchBrightnessBonusMax;

            _runtimeFlowMaterial.SetVector(PropPlanetCenter, planetCenter);
            _runtimeFlowMaterial.SetVector(PropTargetPos, targetWorldPos);
            _runtimeFlowMaterial.SetFloat(PropPlanetSafeRadius, safeRadius);
            _runtimeFlowMaterial.SetFloat(PropMasterBrightness, Mathf.Lerp(1.25f, 2.45f, tMult) * effBrightnessScale * researchBrightMult);
            _runtimeFlowMaterial.SetFloat(PropNoBloomBoost, isLow ? Mathf.Lerp(0.9f, 2.0f, tMult) : Mathf.Lerp(0.25f, 0.75f, tMult));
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

        float maxRate = isLow ? maxEmitRateLow : maxEmitRateHigh;
        float idleCap = isLow ? maxIdleEmitRateLow : maxIdleEmitRateHigh;
        float baseRatePerEmitter = 1f / Mathf.Max(0.2f, baseSecondsPerEmitter);
        float lowQualityEmitterScale = isLow ? 0.55f : 1.0f;

        // Crescita lineare con il numero di emitter e logaritmica con le ricerche (produzione per emitter),
        // cappata entro il budget sicuro del pool particellare per preservare le prestazioni.
        float uncappedIdleRate = emitterCount * baseRatePerEmitter * researchRateMult * lowQualityEmitterScale;
        float naturalIdleRate = Mathf.Min(uncappedIdleRate, idleCap);
        float effectiveMaxRate = Mathf.Max(maxRate, idleCap);
        float effRateScale = Mathf.Lerp(0.22f, 1.0f, effNorm);
        float targetRate = Mathf.Lerp(naturalIdleRate, effectiveMaxRate, tMult) * effRateScale;

        _emitAccumulator += targetRate * Time.deltaTime;
        int toEmit = Mathf.FloorToInt(_emitAccumulator);
        if (toEmit > 0)
        {
            _emitAccumulator -= toEmit;
            int clampedEmit = Mathf.Min(toEmit, 12);

            float travelLife = Mathf.Lerp(baseTravelDuration, boostTravelDuration, tMult);
            float boostSizeGrowthScale = Mathf.Lerp(0.22f, 1.0f, effNorm);
            float inefficientSizeScale = Mathf.Lerp(1.22f, 1.0f, effNorm);
            float researchSizeMult = 1f + researchVisual01 * researchSizeBonusMax;
            float baseScaledSize = baseParticleSize * researchSizeMult * inefficientSizeScale;
            float pSize = baseScaledSize + (boostParticleSize - baseScaledSize) * boostSizeGrowthScale * tMult;
            if (isLow) pSize *= 1.15f;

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
