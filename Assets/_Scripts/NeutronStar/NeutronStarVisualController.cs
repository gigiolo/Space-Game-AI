using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controller principale per la Stella di Neutroni / Pulsar 3D (ispirata alla simulazione Pulsar di Stargaze / Space Engine).
/// Coordina rotazione siderale rapida, inclinazione dell'asse magnetico (effetto faro cosmico),
/// getti relativistici bipolari, linee di campo magnetico dipolari 3D, disco di accrescimento troncato (Alfvén)
/// con Doppler Beaming, archi gravitazionali lensed e bagliore coronale adattivo.
/// </summary>
[ExecuteAlways]
[SelectionBase]
[DisallowMultipleComponent]
public class NeutronStarVisualController : MonoBehaviour
{
    public enum PulsarPreset
    {
        [Tooltip("Pulsar millisecondo iper-energetica blu-bianca con getti relativistici rapidi e disco sottile (stile video Stargaze)")]
        MillisecondPulsar,

        [Tooltip("Pulsar classica con rotazione più lenta, fasci ben definiti e disco di accrescimento discreto")]
        ClassicPulsar,

        [Tooltip("Magnetar estrema con campo magnetico iper-luminoso violetto/magenta e forti flicker crostali")]
        Magnetar,

        [Tooltip("Pulsar binaria in accrescimento X-ray con disco luminoso denso e forti archi gravitazionali")]
        AccretingXRayPulsar,

        [Tooltip("Parametri personalizzati manualmente dall'utente")]
        Custom
    }

    public enum QualityPreset
    {
        Cinematic_Ultra,
        Balanced_Mobile,
        Lightweight
    }

    [Header("=== PRESET ===")]
    [SerializeField] private PulsarPreset pulsarPreset = PulsarPreset.MillisecondPulsar;
    [SerializeField] private QualityPreset qualityPreset = QualityPreset.Cinematic_Ultra;

    [Header("=== ROTAZIONE E ASSE MAGNETICO ===")]
    [Tooltip("Velocità di rotazione attorno all'asse di spin (gradi/secondo)")]
    [Range(-720f, 720f)]
    [SerializeField] private float spinSpeed = 140f;

    [Tooltip("Angolo di obliquità tra l'asse di rotazione (Y) e l'asse magnetico (gradi)")]
    [Range(0f, 80f)]
    [SerializeField] private float magneticObliquity = 28f;

    [Tooltip("Attiva rotazione continua anche in Edit Mode durante la preview")]
    [SerializeField] private bool animateInEditMode = false;

    [Header("=== GETTI RELATIVISTICI BIPOLARI ===")]
    [SerializeField] private bool enableJets = true;
    [Range(0.2f, 2.5f)]
    [SerializeField] private float jetLengthScale = 1.0f;
    [Range(0.3f, 2.5f)]
    [SerializeField] private float jetWidthScale = 1.0f;
    [Range(0f, 6f)]
    [SerializeField] private float jetIntensity = 2.65f;
    [Range(0f, 12f)]
    [SerializeField] private float jetFlowSpeed = 4.2f;

    [Header("=== CAMPO MAGNETICO DIPOLARE ===")]
    [SerializeField] private bool enableMagneticFieldLines = true;
    [Range(0f, 3.5f)]
    [SerializeField] private float fieldLineIntensity = 1.05f;
    [Range(-8f, 8f)]
    [SerializeField] private float fieldPulseSpeed = 1.75f;

    [Header("=== DISCO DI ACCRESCIMENTO & LENSING ===")]
    [SerializeField] private bool enableAccretionDisk = true;
    [Range(0.5f, 2.5f)]
    [SerializeField] private float diskScale = 1.0f;
    [Range(0f, 5f)]
    [SerializeField] private float diskIntensity = 1.85f;
    [Range(-5f, 5f)]
    [SerializeField] private float diskRotationSpeed = 1.9f;
    [Range(0f, 2.5f)]
    [SerializeField] private float diskDopplerStrength = 1.15f;
    [SerializeField] private bool enableLensedHalos = true;
    [SerializeField] private bool enableGravitationalLens = true;
    [Range(0f, 5f)]
    [SerializeField] private float lensDistortionStrength = 1.8f;

    [Header("=== SUPERFICIE, CORONA & LUCE ===")]
    [Range(0.3f, 6f)]
    [SerializeField] private float surfaceEmissionMultiplier = 1.65f;
    [Range(0f, 4f)]
    [SerializeField] private float polarHotspotIntensity = 3.2f;
    [SerializeField] private bool enableAtmosphere = true;
    [SerializeField] private bool enableCoronaFlare = true;
    [Range(0f, 3f)]
    [SerializeField] private float coronaIntensity = 0.85f;
    [SerializeField] private bool enablePointLight = true;
    [SerializeField] private bool enableLighthousePulse = true;
    [Range(0.5f, 20f)]
    [SerializeField] private float baseLightIntensity = 4.5f;

    [Header("=== PALETTE HDR ===")]
    [ColorUsage(true, true)] [SerializeField] private Color coreColor = new Color(4.2f, 4.8f, 5.8f, 1f);
    [ColorUsage(true, true)] [SerializeField] private Color primaryColor = new Color(1.3f, 2.5f, 4.8f, 1f);
    [ColorUsage(true, true)] [SerializeField] private Color secondaryColor = new Color(1.5f, 0.55f, 4.0f, 1f);
    [ColorUsage(true, true)] [SerializeField] private Color darkCrustColor = new Color(0.08f, 0.14f, 0.42f, 1f);
    [ColorUsage(true, true)] [SerializeField] private Color polarHotspotColor = new Color(5.5f, 6.2f, 7.5f, 1f);

    [Header("=== RIFERIMENTI GERARCHIA INTERNA ===")]
    [SerializeField] private Transform spinPivot;
    [SerializeField] private Transform magneticAxisPivot;
    [SerializeField] private Renderer[] coreRenderers;
    [SerializeField] private Renderer atmosphereRenderer;
    [SerializeField] private Renderer jetNorthCoreRenderer;
    [SerializeField] private Renderer jetNorthSheathRenderer;
    [SerializeField] private Renderer jetSouthCoreRenderer;
    [SerializeField] private Renderer jetSouthSheathRenderer;
    [SerializeField] private Renderer magneticFieldInnerRenderer;
    [SerializeField] private Renderer magneticFieldOuterRenderer;
    [SerializeField] private Renderer accretionDiskRenderer;
    [SerializeField] private Renderer lensedHaloUpperRenderer;
    [SerializeField] private Renderer lensedHaloLowerRenderer;
    [SerializeField] private Renderer gravitationalLensRenderer;
    [SerializeField] private Renderer coronaRenderer;
    [SerializeField] private Light starLight;
    [SerializeField] private LODGroup lodGroup;

    // Shader Property IDs
    private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
    private static readonly int PropPhotosphereColor = Shader.PropertyToID("_PhotosphereColor");
    private static readonly int PropCrustDarkColor = Shader.PropertyToID("_CrustDarkColor");
    private static readonly int PropFissureColor = Shader.PropertyToID("_FissureColor");
    private static readonly int PropLimbColor = Shader.PropertyToID("_LimbColor");
    private static readonly int PropMagneticAxisOS = Shader.PropertyToID("_MagneticAxisOS");
    private static readonly int PropPolarHotspotColor = Shader.PropertyToID("_PolarHotspotColor");
    private static readonly int PropAuroraColor = Shader.PropertyToID("_AuroraColor");
    private static readonly int PropPolarSpotIntensity = Shader.PropertyToID("_PolarSpotIntensity");
    private static readonly int PropEmissionMultiplier = Shader.PropertyToID("_EmissionMultiplier");
    private static readonly int PropStarRadius = Shader.PropertyToID("_StarRadius");

    private static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
    private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
    private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
    private static readonly int PropFlowSpeed = Shader.PropertyToID("_FlowSpeed");
    private static readonly int PropPulseSpeed = Shader.PropertyToID("_PulseSpeed");
    private static readonly int PropPoleColor = Shader.PropertyToID("_PoleColor");
    private static readonly int PropArcColor = Shader.PropertyToID("_ArcColor");
    private static readonly int PropOuterArcColor = Shader.PropertyToID("_OuterArcColor");

    private static readonly int PropInnerRimColor = Shader.PropertyToID("_InnerRimColor");
    private static readonly int PropOuterHaloColor = Shader.PropertyToID("_OuterHaloColor");

    private static readonly int PropRotationSpeed = Shader.PropertyToID("_RotationSpeed");
    private static readonly int PropDopplerStrength = Shader.PropertyToID("_DopplerStrength");
    private static readonly int PropEmissionBoost = Shader.PropertyToID("_EmissionBoost");
    private static readonly int PropMagneticSweepPhase = Shader.PropertyToID("_MagneticSweepPhase");

    private static readonly int PropDistortionStrength = Shader.PropertyToID("_DistortionStrength");
    private static readonly int PropOverallIntensity = Shader.PropertyToID("_OverallIntensity");
    private static readonly int PropCoronaColor = Shader.PropertyToID("_CoronaColor");
    private static readonly int PropStreakColor = Shader.PropertyToID("_StreakColor");

    private float _spinAngleDeg;
    private MaterialPropertyBlock _mpb;
    private Camera _cachedCamera;
    private bool _hasInstancedPlayMaterials;
#if UNITY_EDITOR
    private bool _deferredValidateQueued;
#endif

    public PulsarPreset CurrentPreset => pulsarPreset;
    public QualityPreset CurrentQualityPreset => qualityPreset;
    public float SpinSpeed => spinSpeed;
    public float MagneticObliquity => magneticObliquity;
    public float CurrentSpinAngleDeg => _spinAngleDeg;
    public bool JetsEnabled => enableJets;
    public bool MagneticFieldLinesEnabled => enableMagneticFieldLines;
    public bool AccretionDiskEnabled => enableAccretionDisk;

    private void Awake()
    {
        EnsureComponentReferences();
        if (Application.isPlaying)
        {
            InitializePlayModeMaterialInstances();
        }
        ApplyMagneticObliquity(magneticObliquity);
        ApplyQualityPreset(qualityPreset);
        SyncAllVisualProperties();
    }

    private void OnEnable()
    {
        EnsureComponentReferences();
        ApplyMagneticObliquity(magneticObliquity);
        ApplyQualityPreset(qualityPreset);
        SyncAllVisualProperties();
    }

    private void OnValidate()
    {
        magneticObliquity = Mathf.Clamp(magneticObliquity, 0f, 80f);
#if UNITY_EDITOR
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this) || UnityEditor.EditorUtility.IsPersistent(this))
        {
            return;
        }

        if (Application.isPlaying)
        {
            EnsureComponentReferences();
            ApplyMagneticObliquity(magneticObliquity);
            SyncAllVisualProperties();
            return;
        }

        if (_deferredValidateQueued) return;
        _deferredValidateQueued = true;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            _deferredValidateQueued = false;
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this) || UnityEditor.EditorUtility.IsPersistent(this)) return;
            EnsureComponentReferences();
            ApplyMagneticObliquity(magneticObliquity);
            SyncAllVisualProperties();
        };
#else
        EnsureComponentReferences();
        ApplyMagneticObliquity(magneticObliquity);
        SyncAllVisualProperties();
#endif
    }

    private void OnDestroy()
    {
        if (_hasInstancedPlayMaterials && Application.isPlaying)
        {
            DestroyInstancedMaterial(atmosphereRenderer);
            DestroyInstancedMaterial(jetNorthCoreRenderer);
            DestroyInstancedMaterial(jetNorthSheathRenderer);
            DestroyInstancedMaterial(jetSouthCoreRenderer);
            DestroyInstancedMaterial(jetSouthSheathRenderer);
            DestroyInstancedMaterial(magneticFieldInnerRenderer);
            DestroyInstancedMaterial(magneticFieldOuterRenderer);
            DestroyInstancedMaterial(accretionDiskRenderer);
            DestroyInstancedMaterial(lensedHaloUpperRenderer);
            DestroyInstancedMaterial(lensedHaloLowerRenderer);
            DestroyInstancedMaterial(gravitationalLensRenderer);
            DestroyInstancedMaterial(coronaRenderer);
            if (coreRenderers != null)
            {
                foreach (var r in coreRenderers) DestroyInstancedMaterial(r);
            }
            _hasInstancedPlayMaterials = false;
        }
    }

    private void Update()
    {
        bool shouldAnimate = Application.isPlaying || animateInEditMode;
        if (shouldAnimate)
        {
            float dt = Application.isPlaying ? Time.deltaTime : 0.016f;
            SimulateSpinStep(dt);
        }

        UpdateLighthouseEffects();

        if (enableGravitationalLens && qualityPreset == QualityPreset.Cinematic_Ultra)
        {
            SetRendererActive(gravitationalLensRenderer, ActivePipelineSupportsLensTextures());
        }
    }

    /// <summary>
    /// Avanza la rotazione della pulsar attorno all'asse Y di spin di dt secondi e sincronizza
    /// la fase magnetica sul disco di accrescimento.
    /// </summary>
    public void SimulateSpinStep(float dt)
    {
        if (spinPivot == null) return;
        _spinAngleDeg = Mathf.Repeat(_spinAngleDeg + spinSpeed * dt, 360f);
        spinPivot.localRotation = Quaternion.Euler(0f, _spinAngleDeg, 0f);
        UpdateMagneticSweepPhase();
    }

    /// <summary>
    /// Imposta l'angolo di inclinazione dell'asse magnetico rispetto all'asse di spin e aggiorna
    /// istantaneamente le calotte polari sulla superficie della stella.
    /// </summary>
    public void SetMagneticObliquity(float angleDegrees)
    {
        magneticObliquity = Mathf.Clamp(angleDegrees, 0f, 80f);
        ApplyMagneticObliquity(magneticObliquity);
        SyncSurfaceMagneticAxis();
    }

    private void ApplyMagneticObliquity(float angleDegrees)
    {
        if (magneticAxisPivot != null)
        {
            magneticAxisPivot.localRotation = Quaternion.Euler(0f, 0f, angleDegrees);
        }
    }

    /// <summary>
    /// Rileva automaticamente tutti i riferimenti interni nella gerarchia del prefab.
    /// </summary>
    public void EnsureComponentReferences()
    {
        if (spinPivot == null) spinPivot = transform.Find("Spin_Pivot");
        if (spinPivot != null && magneticAxisPivot == null)
        {
            magneticAxisPivot = spinPivot.Find("Magnetic_Axis_Pivot");
        }

        if (spinPivot != null && (coreRenderers == null || coreRenderers.Length == 0))
        {
            var r0 = FindRenderer(spinPivot, "NeutronStar_Core_LOD0");
            var r1 = FindRenderer(spinPivot, "NeutronStar_Core_LOD1");
            var r2 = FindRenderer(spinPivot, "NeutronStar_Core_LOD2");
            var list = new System.Collections.Generic.List<Renderer>();
            if (r0 != null) list.Add(r0);
            if (r1 != null) list.Add(r1);
            if (r2 != null) list.Add(r2);
            coreRenderers = list.ToArray();
        }

        if (atmosphereRenderer == null && spinPivot != null) atmosphereRenderer = FindRenderer(spinPivot, "NeutronStar_Atmosphere");

        if (magneticAxisPivot != null)
        {
            if (jetNorthCoreRenderer == null) jetNorthCoreRenderer = FindRenderer(magneticAxisPivot, "PulsarJet_North_Core");
            if (jetNorthSheathRenderer == null) jetNorthSheathRenderer = FindRenderer(magneticAxisPivot, "PulsarJet_North_Sheath");
            if (jetSouthCoreRenderer == null) jetSouthCoreRenderer = FindRenderer(magneticAxisPivot, "PulsarJet_South_Core");
            if (jetSouthSheathRenderer == null) jetSouthSheathRenderer = FindRenderer(magneticAxisPivot, "PulsarJet_South_Sheath");
            if (magneticFieldInnerRenderer == null) magneticFieldInnerRenderer = FindRenderer(magneticAxisPivot, "MagneticField_Inner");
            if (magneticFieldOuterRenderer == null) magneticFieldOuterRenderer = FindRenderer(magneticAxisPivot, "MagneticField_Outer");
        }

        if (accretionDiskRenderer == null) accretionDiskRenderer = FindRenderer(transform, "NeutronStar_AccretionDisk");
        if (lensedHaloUpperRenderer == null) lensedHaloUpperRenderer = FindRenderer(transform, "NeutronStar_LensedHalo_Upper");
        if (lensedHaloLowerRenderer == null) lensedHaloLowerRenderer = FindRenderer(transform, "NeutronStar_LensedHalo_Lower");
        if (gravitationalLensRenderer == null) gravitationalLensRenderer = FindRenderer(transform, "NeutronStar_GravitationalLens");
        if (coronaRenderer == null) coronaRenderer = FindRenderer(transform, "NeutronStar_Corona");
        if (starLight == null)
        {
            Transform lt = transform.Find("NeutronStar_Light");
            if (lt != null) starLight = lt.GetComponent<Light>();
        }
        if (lodGroup == null) lodGroup = GetComponent<LODGroup>();
    }

    private static Renderer FindRenderer(Transform parent, string childName)
    {
        if (parent == null) return null;
        Transform t = parent.Find(childName);
        return t != null ? t.GetComponent<Renderer>() : null;
    }

    private void InitializePlayModeMaterialInstances()
    {
        if (_hasInstancedPlayMaterials) return;
        // Forza la creazione di istanze uniche solo in Play Mode così più pulsar in scena possono differire
        // e pulisce eventuali MaterialPropertyBlock residui dall'Edit Mode che altrimenti coprirebbero
        // tutte le modifiche runtime sui materiali istanziati.
        if (coreRenderers != null)
        {
            for (int i = 0; i < coreRenderers.Length; i++)
            {
                InstantiateAndClearMpb(coreRenderers[i]);
            }
        }
        InstantiateAndClearMpb(atmosphereRenderer);
        InstantiateAndClearMpb(jetNorthCoreRenderer);
        InstantiateAndClearMpb(jetNorthSheathRenderer);
        InstantiateAndClearMpb(jetSouthCoreRenderer);
        InstantiateAndClearMpb(jetSouthSheathRenderer);
        InstantiateAndClearMpb(magneticFieldInnerRenderer);
        InstantiateAndClearMpb(magneticFieldOuterRenderer);
        InstantiateAndClearMpb(accretionDiskRenderer);
        InstantiateAndClearMpb(lensedHaloUpperRenderer);
        InstantiateAndClearMpb(lensedHaloLowerRenderer);
        InstantiateAndClearMpb(gravitationalLensRenderer);
        InstantiateAndClearMpb(coronaRenderer);
        _hasInstancedPlayMaterials = true;
    }

    private static void InstantiateAndClearMpb(Renderer r)
    {
        if (r == null) return;
#if UNITY_EDITOR
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(r) || UnityEditor.EditorUtility.IsPersistent(r)) return;
#endif
        r.SetPropertyBlock(null);
        _ = r.material;
    }

    private static void DestroyInstancedMaterial(Renderer r)
    {
        if (r == null) return;
        Material mat = r.sharedMaterial;
        if (mat != null && mat.name.EndsWith("(Instance)"))
        {
            Destroy(mat);
        }
    }

    /// <summary>
    /// Applica uno dei preset astrofisici della stella di neutroni.
    /// </summary>
    public void ApplyPulsarPreset(PulsarPreset newPreset)
    {
        pulsarPreset = newPreset;

        switch (newPreset)
        {
            case PulsarPreset.MillisecondPulsar:
                spinSpeed = 140f;
                magneticObliquity = 28f;
                enableJets = true;
                jetLengthScale = 1.0f;
                jetWidthScale = 1.0f;
                jetIntensity = 2.65f;
                jetFlowSpeed = 4.2f;
                enableMagneticFieldLines = true;
                fieldLineIntensity = 1.05f;
                fieldPulseSpeed = 1.75f;
                enableAccretionDisk = true;
                diskScale = 1.0f;
                diskIntensity = 1.85f;
                diskRotationSpeed = 1.9f;
                diskDopplerStrength = 1.15f;
                enableLensedHalos = true;
                enableGravitationalLens = true;
                lensDistortionStrength = 1.8f;
                surfaceEmissionMultiplier = 1.65f;
                polarHotspotIntensity = 3.2f;
                coronaIntensity = 0.85f;
                baseLightIntensity = 4.5f;
                coreColor = new Color(4.2f, 4.8f, 5.8f, 1f);
                primaryColor = new Color(1.3f, 2.5f, 4.8f, 1f);
                secondaryColor = new Color(1.5f, 0.55f, 4.0f, 1f);
                darkCrustColor = new Color(0.08f, 0.14f, 0.42f, 1f);
                polarHotspotColor = new Color(5.5f, 6.2f, 7.5f, 1f);
                break;

            case PulsarPreset.ClassicPulsar:
                spinSpeed = 48f;
                magneticObliquity = 35f;
                enableJets = true;
                jetLengthScale = 0.88f;
                jetWidthScale = 0.82f;
                jetIntensity = 2.0f;
                jetFlowSpeed = 2.6f;
                enableMagneticFieldLines = true;
                fieldLineIntensity = 0.72f;
                fieldPulseSpeed = 1.15f;
                enableAccretionDisk = false;
                diskScale = 0.9f;
                diskIntensity = 0.8f;
                diskRotationSpeed = 1.1f;
                diskDopplerStrength = 0.9f;
                enableLensedHalos = false;
                enableGravitationalLens = true;
                lensDistortionStrength = 1.5f;
                surfaceEmissionMultiplier = 1.5f;
                polarHotspotIntensity = 2.8f;
                coronaIntensity = 0.75f;
                baseLightIntensity = 3.8f;
                coreColor = new Color(3.8f, 4.4f, 5.6f, 1f);
                primaryColor = new Color(0.95f, 2.1f, 4.6f, 1f);
                secondaryColor = new Color(0.85f, 0.48f, 3.2f, 1f);
                darkCrustColor = new Color(0.05f, 0.10f, 0.34f, 1f);
                polarHotspotColor = new Color(4.8f, 5.5f, 7.0f, 1f);
                break;

            case PulsarPreset.Magnetar:
                spinSpeed = 28f;
                magneticObliquity = 42f;
                enableJets = true;
                jetLengthScale = 1.12f;
                jetWidthScale = 1.25f;
                jetIntensity = 3.1f;
                jetFlowSpeed = 5.4f;
                enableMagneticFieldLines = true;
                fieldLineIntensity = 2.15f;
                fieldPulseSpeed = 2.85f;
                enableAccretionDisk = true;
                diskScale = 0.95f;
                diskIntensity = 1.25f;
                diskRotationSpeed = 1.45f;
                diskDopplerStrength = 1.0f;
                enableLensedHalos = true;
                enableGravitationalLens = true;
                lensDistortionStrength = 2.2f;
                surfaceEmissionMultiplier = 1.95f;
                polarHotspotIntensity = 3.8f;
                coronaIntensity = 1.15f;
                baseLightIntensity = 5.6f;
                coreColor = new Color(4.5f, 3.8f, 6.2f, 1f);
                primaryColor = new Color(1.9f, 0.95f, 5.2f, 1f);
                secondaryColor = new Color(3.2f, 0.45f, 3.8f, 1f);
                darkCrustColor = new Color(0.14f, 0.04f, 0.32f, 1f);
                polarHotspotColor = new Color(6.0f, 5.0f, 7.8f, 1f);
                break;

            case PulsarPreset.AccretingXRayPulsar:
                spinSpeed = 210f;
                magneticObliquity = 22f;
                enableJets = true;
                jetLengthScale = 1.35f;
                jetWidthScale = 1.15f;
                jetIntensity = 3.35f;
                jetFlowSpeed = 6.2f;
                enableMagneticFieldLines = true;
                fieldLineIntensity = 1.25f;
                fieldPulseSpeed = 2.4f;
                enableAccretionDisk = true;
                diskScale = 1.35f;
                diskIntensity = 2.85f;
                diskRotationSpeed = 2.65f;
                diskDopplerStrength = 1.45f;
                enableLensedHalos = true;
                enableGravitationalLens = true;
                lensDistortionStrength = 2.5f;
                surfaceEmissionMultiplier = 1.8f;
                polarHotspotIntensity = 3.9f;
                coronaIntensity = 1.05f;
                baseLightIntensity = 6.2f;
                coreColor = new Color(4.8f, 5.4f, 6.4f, 1f);
                primaryColor = new Color(1.1f, 3.0f, 5.6f, 1f);
                secondaryColor = new Color(1.4f, 0.72f, 4.4f, 1f);
                darkCrustColor = new Color(0.05f, 0.16f, 0.44f, 1f);
                polarHotspotColor = new Color(6.2f, 6.8f, 8.2f, 1f);
                break;

            case PulsarPreset.Custom:
            default:
                break;
        }

        ApplyMagneticObliquity(magneticObliquity);
        ApplyQualityPreset(qualityPreset);
        SyncAllVisualProperties();
    }

    /// <summary>
    /// Configura il livello di qualità grafica abilitando/disabilitando i layer secondari più pesanti.
    /// </summary>
    public void ApplyQualityPreset(QualityPreset newQuality)
    {
        qualityPreset = newQuality;
        EnsureComponentReferences();

        bool allowOuterField = newQuality != QualityPreset.Lightweight;
        bool allowLensedHalos = enableLensedHalos && newQuality == QualityPreset.Cinematic_Ultra;
        // Shader_GravitationalLensInward richiede Opaque/Depth texture (abilitate su PC_RPAsset, disabilitate su Mobile_RPAsset).
        bool allowGravLens = enableGravitationalLens
            && newQuality == QualityPreset.Cinematic_Ultra
            && ActivePipelineSupportsLensTextures();
        bool allowSheath = enableJets && newQuality != QualityPreset.Lightweight;

        SetRendererActive(jetNorthCoreRenderer, enableJets);
        SetRendererActive(jetSouthCoreRenderer, enableJets);
        SetRendererActive(jetNorthSheathRenderer, allowSheath);
        SetRendererActive(jetSouthSheathRenderer, allowSheath);

        SetRendererActive(magneticFieldInnerRenderer, enableMagneticFieldLines);
        SetRendererActive(magneticFieldOuterRenderer, enableMagneticFieldLines && allowOuterField);

        SetRendererActive(accretionDiskRenderer, enableAccretionDisk);
        SetRendererActive(lensedHaloUpperRenderer, enableAccretionDisk && allowLensedHalos);
        SetRendererActive(lensedHaloLowerRenderer, enableAccretionDisk && allowLensedHalos);
        SetRendererActive(gravitationalLensRenderer, allowGravLens);

        SetRendererActive(atmosphereRenderer, enableAtmosphere);
        SetRendererActive(coronaRenderer, enableCoronaFlare);

        if (starLight != null)
        {
            starLight.enabled = enablePointLight;
        }
    }

    /// <summary>
    /// Verifica se la pipeline URP attiva supporta sia Opaque Texture sia Depth Texture,
    /// richieste da Shader_GravitationalLensInward per evitare rifrazioni nere o corrotte.
    /// </summary>
    public static bool ActivePipelineSupportsLensTextures()
    {
        var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        return urpAsset != null
            && urpAsset.supportsCameraOpaqueTexture
            && urpAsset.supportsCameraDepthTexture;
    }

    private static void SetRendererActive(Renderer r, bool active)
    {
        if (r != null && r.gameObject.activeSelf != active)
        {
            r.gameObject.SetActive(active);
        }
    }

    /// <summary>
    /// Sincronizza tutti i parametri fisici, scale locali e proprietà shader su tutti i sotto-componenti.
    /// In Edit Mode usa MaterialPropertyBlock per non sporcare gli asset .mat su disco.
    /// In Play Mode aggiorna direttamente le istanze di materiale per mantenere compatibilità completa col batching.
    /// </summary>
    public void SyncAllVisualProperties()
    {
        EnsureComponentReferences();
        ApplyQualityPreset(qualityPreset);

        // 1. Scala getti relativistici
        Vector3 jetScaleVec = new Vector3(jetWidthScale, jetLengthScale, jetWidthScale);
        ApplyTransformScale(jetNorthCoreRenderer, jetScaleVec);
        ApplyTransformScale(jetNorthSheathRenderer, jetScaleVec);
        ApplyTransformScale(jetSouthCoreRenderer, jetScaleVec);
        ApplyTransformScale(jetSouthSheathRenderer, jetScaleVec);

        // 2. Scala disco di accrescimento e aloni lensed
        Vector3 diskScaleVec = new Vector3(diskScale, 1f, diskScale);
        ApplyTransformScale(accretionDiskRenderer, diskScaleVec);
        ApplyTransformScale(lensedHaloUpperRenderer, Vector3.one * diskScale);
        ApplyTransformScale(lensedHaloLowerRenderer, Vector3.one * diskScale);

        // 3. Superficie della stella di neutroni
        Vector3 magAxisOS = GetMagneticAxisInCoreSpace();
        if (coreRenderers != null)
        {
            foreach (var r in coreRenderers)
            {
                if (r == null) continue;
                EditMaterialBlock(r, (mat, mpb) =>
                {
                    SetColor(mat, mpb, PropCoreColor, coreColor);
                    SetColor(mat, mpb, PropPhotosphereColor, primaryColor);
                    SetColor(mat, mpb, PropCrustDarkColor, darkCrustColor);
                    SetColor(mat, mpb, PropFissureColor, Color.Lerp(primaryColor, coreColor, 0.45f));
                    SetColor(mat, mpb, PropLimbColor, primaryColor * 1.25f);
                    SetVector(mat, mpb, PropMagneticAxisOS, new Vector4(magAxisOS.x, magAxisOS.y, magAxisOS.z, 0f));
                    SetColor(mat, mpb, PropPolarHotspotColor, polarHotspotColor);
                    SetColor(mat, mpb, PropAuroraColor, secondaryColor);
                    SetFloat(mat, mpb, PropPolarSpotIntensity, polarHotspotIntensity);
                    SetFloat(mat, mpb, PropEmissionMultiplier, surfaceEmissionMultiplier);
                    SetFloat(mat, mpb, PropStarRadius, 0.5f * transform.lossyScale.x);
                });
            }
        }

        // 4. Atmosfera magnetosferica
        if (atmosphereRenderer != null)
        {
            EditMaterialBlock(atmosphereRenderer, (mat, mpb) =>
            {
                SetColor(mat, mpb, PropInnerRimColor, Color.Lerp(primaryColor, coreColor, 0.55f));
                SetColor(mat, mpb, PropOuterHaloColor, secondaryColor);
                SetVector(mat, mpb, PropMagneticAxisOS, new Vector4(magAxisOS.x, magAxisOS.y, magAxisOS.z, 0f));
            });
        }

        // 5. Getti relativistici bipolari (core stretto + guaina esterna svasata)
        ConfigureJetRenderer(jetNorthCoreRenderer, jetIntensity, jetFlowSpeed);
        ConfigureJetRenderer(jetSouthCoreRenderer, jetIntensity, jetFlowSpeed);
        ConfigureJetRenderer(jetNorthSheathRenderer, jetIntensity * 0.48f, jetFlowSpeed * 0.85f);
        ConfigureJetRenderer(jetSouthSheathRenderer, jetIntensity * 0.48f, jetFlowSpeed * 0.85f);

        // 6. Linee di campo magnetico dipolari
        ConfigureFieldLineRenderer(magneticFieldInnerRenderer, fieldLineIntensity, fieldPulseSpeed);
        ConfigureFieldLineRenderer(magneticFieldOuterRenderer, fieldLineIntensity * 0.68f, fieldPulseSpeed * 0.78f);

        // 7. Disco di accrescimento
        if (accretionDiskRenderer != null)
        {
            EditMaterialBlock(accretionDiskRenderer, (mat, mpb) =>
            {
                SetColor(mat, mpb, PropCoreColor, coreColor);
                SetColor(mat, mpb, PropMidColor, primaryColor);
                SetColor(mat, mpb, PropOuterColor, secondaryColor);
                SetFloat(mat, mpb, PropRotationSpeed, diskRotationSpeed);
                SetFloat(mat, mpb, PropDopplerStrength, diskDopplerStrength);
                SetFloat(mat, mpb, PropEmissionBoost, diskIntensity);
            });
            UpdateMagneticSweepPhase();
        }

        // 8. Archi lensed gravitazionali
        ConfigureLensedHalo(lensedHaloUpperRenderer);
        ConfigureLensedHalo(lensedHaloLowerRenderer);

        // 9. Lente gravitazionale di sfondo
        if (gravitationalLensRenderer != null)
        {
            EditMaterialBlock(gravitationalLensRenderer, (mat, mpb) =>
            {
                SetFloat(mat, mpb, PropDistortionStrength, lensDistortionStrength);
            });
        }

        // 10. Corona ottica
        if (coronaRenderer != null)
        {
            EditMaterialBlock(coronaRenderer, (mat, mpb) =>
            {
                SetColor(mat, mpb, PropCoreColor, coreColor * 0.85f);
                SetColor(mat, mpb, PropCoronaColor, primaryColor * 0.7f);
                SetColor(mat, mpb, PropStreakColor, Color.Lerp(primaryColor, coreColor, 0.5f) * 0.8f);
                SetFloat(mat, mpb, PropOverallIntensity, coronaIntensity);
                SetFloat(mat, mpb, PropStarRadius, 0.5f * Mathf.Max(0.1f, transform.lossyScale.x));
            });
        }

        // 11. Luce puntiforme
        if (starLight != null)
        {
            starLight.color = new Color(0.62f, 0.80f, 1.0f, 1f);
            starLight.intensity = baseLightIntensity;
        }
    }

    private void SyncSurfaceMagneticAxis()
    {
        Vector3 magAxisOS = GetMagneticAxisInCoreSpace();
        Vector4 vec = new Vector4(magAxisOS.x, magAxisOS.y, magAxisOS.z, 0f);
        if (coreRenderers != null)
        {
            foreach (var r in coreRenderers)
            {
                if (r == null) continue;
                EditMaterialBlock(r, (mat, mpb) => SetVector(mat, mpb, PropMagneticAxisOS, vec));
            }
        }
        if (atmosphereRenderer != null)
        {
            EditMaterialBlock(atmosphereRenderer, (mat, mpb) => SetVector(mat, mpb, PropMagneticAxisOS, vec));
        }
    }

    private void UpdateMagneticSweepPhase()
    {
        if (accretionDiskRenderer == null || spinPivot == null || magneticAxisPivot == null) return;
        Vector3 poleInRoot = spinPivot.localRotation * (magneticAxisPivot.localRotation * Vector3.up);
        float phase = Mathf.Atan2(poleInRoot.z, poleInRoot.x);
        EditMaterialBlock(accretionDiskRenderer, (mat, mpb) => SetFloat(mat, mpb, PropMagneticSweepPhase, phase));
    }

    private void UpdateLighthouseEffects()
    {
        if (!enablePointLight || starLight == null || !enableLighthousePulse || magneticAxisPivot == null)
        {
            if (starLight != null) starLight.intensity = baseLightIntensity;
            return;
        }

        if (_cachedCamera == null) _cachedCamera = Camera.main;
        if (_cachedCamera == null)
        {
            starLight.intensity = baseLightIntensity;
            return;
        }

        Vector3 toCam = _cachedCamera.transform.position - transform.position;
        if (toCam.sqrMagnitude < 1e-4f)
        {
            starLight.intensity = baseLightIntensity;
            return;
        }

        Vector3 dirToCam = toCam.normalized;
        float align = Mathf.Abs(Vector3.Dot(magneticAxisPivot.up.normalized, dirToCam));
        float pulse = Mathf.Pow(align, 8f);
        starLight.intensity = baseLightIntensity * (1.0f + pulse * 1.4f);
    }

    private Vector3 GetMagneticAxisInCoreSpace()
    {
        if (magneticAxisPivot != null)
        {
            return (magneticAxisPivot.localRotation * Vector3.up).normalized;
        }
        return (Quaternion.Euler(0f, 0f, magneticObliquity) * Vector3.up).normalized;
    }

    private void ConfigureJetRenderer(Renderer r, float intensity, float flowSpeed)
    {
        if (r == null) return;
        EditMaterialBlock(r, (mat, mpb) =>
        {
            SetColor(mat, mpb, PropCoreColor, coreColor * 1.15f);
            SetColor(mat, mpb, PropMidColor, primaryColor * 1.1f);
            SetColor(mat, mpb, PropOuterColor, secondaryColor * 0.95f);
            SetFloat(mat, mpb, PropIntensity, intensity);
            SetFloat(mat, mpb, PropFlowSpeed, flowSpeed);
        });
    }

    private void ConfigureFieldLineRenderer(Renderer r, float intensity, float pulseSpeed)
    {
        if (r == null) return;
        EditMaterialBlock(r, (mat, mpb) =>
        {
            SetColor(mat, mpb, PropPoleColor, Color.Lerp(primaryColor, coreColor, 0.7f));
            SetColor(mat, mpb, PropArcColor, primaryColor);
            SetColor(mat, mpb, PropOuterArcColor, secondaryColor);
            SetFloat(mat, mpb, PropIntensity, intensity);
            SetFloat(mat, mpb, PropPulseSpeed, pulseSpeed);
        });
    }

    private void ConfigureLensedHalo(Renderer r)
    {
        if (r == null) return;
        EditMaterialBlock(r, (mat, mpb) =>
        {
            SetColor(mat, mpb, PropCoreColor, coreColor * 0.85f);
            SetColor(mat, mpb, PropMidColor, primaryColor * 0.85f);
            SetColor(mat, mpb, PropOuterColor, secondaryColor * 0.85f);
            SetFloat(mat, mpb, PropRotationSpeed, diskRotationSpeed * 0.95f);
            SetFloat(mat, mpb, PropDopplerStrength, diskDopplerStrength * 0.85f);
            SetFloat(mat, mpb, PropEmissionBoost, diskIntensity * 0.58f);
        });
    }

    private static void ApplyTransformScale(Renderer r, Vector3 scale)
    {
        if (r != null) r.transform.localScale = scale;
    }

    private void EditMaterialBlock(Renderer r, Action<Material, MaterialPropertyBlock> apply)
    {
        if (r == null) return;

        bool isPrefabAsset = false;
#if UNITY_EDITOR
        isPrefabAsset = UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this) || UnityEditor.EditorUtility.IsPersistent(r);
#endif
        if (Application.isPlaying && !isPrefabAsset)
        {
            if (!_hasInstancedPlayMaterials)
            {
                InitializePlayModeMaterialInstances();
            }
            Material mat = r.material;
            if (mat != null) apply(mat, null);
        }
        else
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            apply(null, _mpb);
            r.SetPropertyBlock(_mpb);
        }
    }

    private static void SetFloat(Material mat, MaterialPropertyBlock mpb, int id, float val)
    {
        if (mat != null) mat.SetFloat(id, val);
        else mpb.SetFloat(id, val);
    }

    private static void SetColor(Material mat, MaterialPropertyBlock mpb, int id, Color val)
    {
        if (mat != null) mat.SetColor(id, val);
        else mpb.SetColor(id, val);
    }

    private static void SetVector(Material mat, MaterialPropertyBlock mpb, int id, Vector4 val)
    {
        if (mat != null) mat.SetVector(id, val);
        else mpb.SetVector(id, val);
    }
}
