using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Controllore adattabile e professionale per l'anello di bagliore ottico periferico (Shader: Aetheris/OpticalGlowRing).
/// Riutilizzabile su qualsiasi sorgente luminosa (stelle, pulsar, buchi neri, wormhole, propulsori, beacon UI):
/// supporta preset spettrali, sincronizzazione automatica con una Light, fade progressivo a distanza,
/// occlusione analitica di corpi sferici e instanziazione per-oggetto tramite MaterialPropertyBlock.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class OpticalGlowRingController : MonoBehaviour
{
    public enum ColorPreset
    {
        ReferenceBlue,      // Blu elettrico / cobalto striato (riferimento visivo)
        AutoFromLight,      // Deriva automaticamente colori e intensita' dalla Light associata
        YellowDwarf_G,      // Stella tipo Sole: oro / ambra
        BlueSupergiant_O,   // Supergigante blu: ciano ghiaccio / zaffiro
        RedGiant_M,         // Gigante rossa: ambra / cremisi profondo
        WhiteDwarf_A,       // Nana bianca: bianco diamante / indaco tenue
        NeutronPulsar,      // Pulsar / Magnetar: ciano-blu / violetto elettrico
        EmeraldAnomaly,     // Anomalia / portale smeraldo-ciano
        Custom              // Colori personalizzati liberamente dall'Inspector
    }

    public enum OrientationMode
    {
        CameraBillboard = 0,
        WorldPlane = 1,
        ScreenSpaceOptics = 2
    }

    public enum DepthTestMode
    {
        Always = CompareFunction.Always,
        LessEqual = CompareFunction.LessEqual
    }

    [Header("--- PRESET E SORGENTE LUMINOSA ---")]
    [SerializeField] private ColorPreset colorPreset = ColorPreset.ReferenceBlue;
    [Tooltip("Luce opzionale da cui adattare colore, intensita' e stato attivo (usata in AutoFromLight o con sync).")]
    [SerializeField] private Light targetLight;
    [Tooltip("Scala automaticamente l'intensita' dell'anello rispetto all'intensita' della Light in modalita' AutoFromLight.")]
    [SerializeField] private bool scaleIntensityWithLight = true;
    [Tooltip("Intensita' di riferimento della Light corrispondente al moltiplicatore 1.0.")]
    [Min(0.05f)]
    [SerializeField] private float referenceLightIntensity = 1.5f;
    [Tooltip("Spegne dolcemente l'anello quando la Light associata e' disattivata.")]
    [SerializeField] private bool fadeWithLightEnabled = true;

    [Header("--- COLORI HDR E DISPERSIONE ---")]
    [ColorUsage(true, true)]
    [SerializeField] private Color innerColor = new Color(0.14f, 0.32f, 1.25f, 1.0f);
    [ColorUsage(true, true)]
    [SerializeField] private Color coreColor = new Color(0.20f, 0.40f, 1.40f, 1.0f);
    [ColorUsage(true, true)]
    [SerializeField] private Color outerColor = new Color(0.06f, 0.14f, 0.90f, 1.0f);
    [Range(0.0f, 1.0f)]
    [SerializeField] private float chromaticShift = 0.16f;

    [Header("--- GEOMETRIA ANELLO ---")]
    [Tooltip("Diametro locale del quad dell'anello (pari al diametro in unita' mondo quando la scala del parent e' 1).")]
    [Range(0.5f, 150.0f)]
    [SerializeField] private float ringWorldDiameter = 12.0f;
    [Range(0.15f, 0.90f)]
    [SerializeField] private float ringRadius = 0.76f;
    [Range(0.01f, 0.25f)]
    [SerializeField] private float ringThickness = 0.056f;
    [Range(0.5f, 2.0f)]
    [SerializeField] private float aspectRatio = 1.0f;
    [Range(1.2f, 5.0f)]
    [SerializeField] private float edgeSharpness = 2.45f;
    [Range(0.0f, 1.0f)]
    [SerializeField] private float apronStrength = 0.18f;
    [Range(0.0f, 0.5f)]
    [SerializeField] private float innerAmbientGlow = 0.0f;

    [Header("--- STRIATURE RADIALI ---")]
    [Range(24.0f, 540.0f)]
    [SerializeField] private float striationDensity = 300.0f;
    [Range(0.0f, 1.0f)]
    [SerializeField] private float striationStrength = 0.52f;
    [Range(0.0f, 1.0f)]
    [SerializeField] private float striationLengthVar = 0.25f;
    [Range(0.0f, 0.5f)]
    [SerializeField] private float microRingStrength = 0.0f;
    [SerializeField] private float angleOffset = 0.0f;

    [Header("--- INTENSITA' E MODULAZIONE ---")]
    [Range(0.0f, 8.0f)]
    [SerializeField] private float overallIntensity = 1.05f;
    [Range(0.0f, 1.0f)]
    [SerializeField] private float directionalBias = 0.15f;
    [Range(0.0f, 180.0f)]
    [SerializeField] private float directionalAngle = 0.0f;
    [Range(0.0f, 1.0f)]
    [SerializeField] private float visibility = 1.0f;
    [Range(0.0f, 0.9f)]
    [SerializeField] private float framingDamping = 0.18f;
    [Range(0.5f, 20.0f)]
    [SerializeField] private float maxOutputLuma = 8.0f;

    [Header("--- ANIMAZIONE SOTTILE ---")]
    [Range(-1.0f, 1.0f)]
    [SerializeField] private float rotationSpeed = 0.02f;
    [Range(0.0f, 3.0f)]
    [SerializeField] private float shimmerSpeed = 0.35f;
    [Range(0.0f, 5.0f)]
    [SerializeField] private float pulseSpeed = 0.6f;
    [Range(0.0f, 0.5f)]
    [SerializeField] private float pulseStrength = 0.04f;

    [Header("--- ORIENTAMENTO E PROFONDITA' ---")]
    [SerializeField] private OrientationMode orientationMode = OrientationMode.ScreenSpaceOptics;
    [SerializeField] private DepthTestMode depthTestMode = DepthTestMode.Always;
    [Range(0.0f, 1.0f)]
    [SerializeField] private float maintainAngularSize = 0.0f;
    [Min(0.1f)]
    [SerializeField] private float referenceDistance = 20.0f;

    [Header("--- OTTICA FUORI ASSE (SPACEENGINE) ---")]
    [Tooltip("Scala dell'anello in modalita' ScreenSpaceOptics rispetto alla mezza altezza dello schermo.")]
    [Range(0.1f, 1.2f)]
    [SerializeField] private float screenHaloScale = 0.42f;
    [Tooltip("Distanza radiale off-axis (aspect-corrected) a cui la rampa d raggiunge 1.0.")]
    [Range(0.15f, 1.5f)]
    [SerializeField] private float offAxisRampEnd = 0.72f;
    [Tooltip("Fattore di traslazione parallasse del centro dell'anello lungo axisDir fuori asse.")]
    [Range(-1.0f, 1.0f)]
    [SerializeField] private float offAxisParallax = 0.24f;
    [Tooltip("Forza dello schiacciamento/allungamento ellittico (tilt prospettico) fuori asse.")]
    [Range(0.0f, 1.0f)]
    [SerializeField] private float ellipseDeformStrength = 0.34f;
    [Tooltip("Intensita' dell'aberrazione cromatica radiale R/G/B lungo axisDir fuori asse.")]
    [Range(0.0f, 1.5f)]
    [SerializeField] private float radialChromaticAberration = 0.35f;
    [Tooltip("Variazione relativa del raggio dell'anello all'aumentare della distanza fuori asse.")]
    [Range(-0.3f, 0.5f)]
    [SerializeField] private float offAxisRadiusVar = 0.08f;
    [Tooltip("Aumento relativo della morbidezza/spessore del bordo fuori asse.")]
    [Range(0.0f, 1.0f)]
    [SerializeField] private float offAxisSoftnessVar = 0.30f;
    [Tooltip("Soglia di inizio falloff ai bordi dello schermo (1.0 = bordo esatto).")]
    [Range(0.4f, 1.2f)]
    [SerializeField] private float edgeFadeStart = 0.85f;
    [Tooltip("Soglia oltre il bordo schermo a cui l'intensita' raggiunge 0.0.")]
    [Range(0.6f, 2.0f)]
    [SerializeField] private float edgeFadeEnd = 1.25f;

    [Header("--- ARC CLIPPING E PUPILLA OTTICA ---")]
    [Tooltip("Inverti il lato visibile dell'arco (+1 = lato esterno verso il bordo, -1 = lato verso il centro schermo).")]
    [SerializeField] private float arcSign = 1.0f;
    [Tooltip("Distanza radiale off-axis a cui inizia il taglio selettivo dell'arco.")]
    [Range(0.0f, 0.5f)]
    [SerializeField] private float arcStartDist = 0.04f;
    [Tooltip("Distanza radiale off-axis a cui il taglio dell'arco raggiunge il massimo.")]
    [Range(0.05f, 1.2f)]
    [SerializeField] private float arcEndDist = 0.35f;
    [Tooltip("Soglia massima di taglio (0.0 = mezzo anello, 0.3-0.5 = falce stretta).")]
    [Range(-0.8f, 0.9f)]
    [SerializeField] private float arcMaxCutoff = 0.25f;
    [Tooltip("Morbidezza della transizione alle due estremita' della falce.")]
    [Range(0.01f, 0.6f)]
    [SerializeField] private float arcFeather = 0.20f;
    [Tooltip("Forza della maschera di pupilla circolare centrata sullo schermo (0 = off, 1 = taglio pieno).")]
    [Range(0.0f, 1.0f)]
    [SerializeField] private float apertureClipStrength = 0.50f;
    [Tooltip("Raggio della pupilla ottica (in coordinate aspect-corrected, leggermente > raggio halo).")]
    [Range(0.15f, 1.5f)]
    [SerializeField] private float apertureRadius = 0.42f;
    [Tooltip("Morbidezza del bordo della maschera di pupilla.")]
    [Range(0.01f, 0.5f)]
    [SerializeField] private float apertureFeather = 0.12f;

    [Header("--- GHOST OTTICI SECONDARI ---")]
    [Tooltip("Intensita' dei ghost secondari (attivi in modalita' ScreenSpaceOptics).")]
    [Range(0.0f, 2.0f)]
    [SerializeField] private float ghostIntensity = 0.22f;
    [Tooltip("Scala globale dei ghost secondari.")]
    [Range(0.1f, 3.0f)]
    [SerializeField] private float ghostScale = 1.0f;
    [Tooltip("Fattori k_0..k_3 lungo l'asse opposto: center - offset * k_i.")]
    [SerializeField] private Vector4 ghostFactors = new Vector4(0.35f, 0.72f, 1.18f, 1.65f);

    [Header("--- ADATTAMENTO DISTANZA ---")]
    [SerializeField] private bool distanceFadeEnabled = false;
    [Min(0.0f)]
    [SerializeField] private float nearFadeEnd = 1.5f;
    [Min(0.05f)]
    [SerializeField] private float nearFadeStart = 6.0f;
    [Min(0.0f)]
    [SerializeField] private float farFadeStart = 150.0f;
    [Min(0.0f)]
    [SerializeField] private float farFadeEnd = 400.0f;
    [Range(0.1f, 1.0f)]
    [SerializeField] private float proximityScaleMin = 0.25f;

    [Header("--- OCCLUSIONE SFERICA ANALITICA ---")]
    [SerializeField] private bool occluderEnabled = false;
    [SerializeField] private Transform occluderTransform;
    [Min(0.01f)]
    [SerializeField] private float occluderRadius = 1.0f;

    [Header("--- RIFERIMENTI INTERNI ---")]
    [SerializeField] private MeshRenderer ringRenderer;

    // Cache ID proprieta' shader (zero allocazioni stringa a runtime)
    private static readonly int PropInnerColor = Shader.PropertyToID("_InnerColor");
    private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
    private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
    private static readonly int PropChromaticShift = Shader.PropertyToID("_ChromaticShift");

    private static readonly int PropRingRadius = Shader.PropertyToID("_RingRadius");
    private static readonly int PropRingThickness = Shader.PropertyToID("_RingThickness");
    private static readonly int PropAspectRatio = Shader.PropertyToID("_AspectRatio");
    private static readonly int PropEdgeSharpness = Shader.PropertyToID("_EdgeSharpness");
    private static readonly int PropApronStrength = Shader.PropertyToID("_ApronStrength");
    private static readonly int PropInnerAmbientGlow = Shader.PropertyToID("_InnerAmbientGlow");

    private static readonly int PropStriationDensity = Shader.PropertyToID("_StriationDensity");
    private static readonly int PropStriationStrength = Shader.PropertyToID("_StriationStrength");
    private static readonly int PropStriationLengthVar = Shader.PropertyToID("_StriationLengthVar");
    private static readonly int PropMicroRingStrength = Shader.PropertyToID("_MicroRingStrength");
    private static readonly int PropAngleOffset = Shader.PropertyToID("_AngleOffset");

    private static readonly int PropOverallIntensity = Shader.PropertyToID("_OverallIntensity");
    private static readonly int PropDirectionalBias = Shader.PropertyToID("_DirectionalBias");
    private static readonly int PropDirectionalAngle = Shader.PropertyToID("_DirectionalAngle");
    private static readonly int PropVisibility = Shader.PropertyToID("_Visibility");

    private static readonly int PropRotationSpeed = Shader.PropertyToID("_RotationSpeed");
    private static readonly int PropShimmerSpeed = Shader.PropertyToID("_ShimmerSpeed");
    private static readonly int PropPulseSpeed = Shader.PropertyToID("_PulseSpeed");
    private static readonly int PropPulseStrength = Shader.PropertyToID("_PulseStrength");

    private static readonly int PropBillboardMode = Shader.PropertyToID("_BillboardMode");
    private static readonly int PropZTest = Shader.PropertyToID("_ZTest");
    private static readonly int PropMaintainAngularSize = Shader.PropertyToID("_MaintainAngularSize");
    private static readonly int PropReferenceDistance = Shader.PropertyToID("_ReferenceDistance");

    private static readonly int PropScreenHaloScale = Shader.PropertyToID("_ScreenHaloScale");
    private static readonly int PropOffAxisRampEnd = Shader.PropertyToID("_OffAxisRampEnd");
    private static readonly int PropOffAxisParallax = Shader.PropertyToID("_OffAxisParallax");
    private static readonly int PropEllipseDeformStrength = Shader.PropertyToID("_EllipseDeformStrength");
    private static readonly int PropRadialChromaticAberration = Shader.PropertyToID("_RadialChromaticAberration");
    private static readonly int PropOffAxisRadiusVar = Shader.PropertyToID("_OffAxisRadiusVar");
    private static readonly int PropOffAxisSoftnessVar = Shader.PropertyToID("_OffAxisSoftnessVar");
    private static readonly int PropEdgeFadeStart = Shader.PropertyToID("_EdgeFadeStart");
    private static readonly int PropEdgeFadeEnd = Shader.PropertyToID("_EdgeFadeEnd");

    private static readonly int PropArcSign = Shader.PropertyToID("_ArcSign");
    private static readonly int PropArcStartDist = Shader.PropertyToID("_ArcStartDist");
    private static readonly int PropArcEndDist = Shader.PropertyToID("_ArcEndDist");
    private static readonly int PropArcMaxCutoff = Shader.PropertyToID("_ArcMaxCutoff");
    private static readonly int PropArcFeather = Shader.PropertyToID("_ArcFeather");
    private static readonly int PropApertureClipStrength = Shader.PropertyToID("_ApertureClipStrength");
    private static readonly int PropApertureRadius = Shader.PropertyToID("_ApertureRadius");
    private static readonly int PropApertureFeather = Shader.PropertyToID("_ApertureFeather");

    private static readonly int PropGhostIntensity = Shader.PropertyToID("_GhostIntensity");
    private static readonly int PropGhostScale = Shader.PropertyToID("_GhostScale");
    private static readonly int PropGhostFactors = Shader.PropertyToID("_GhostFactors");

    private static readonly int PropDistanceFadeEnabled = Shader.PropertyToID("_DistanceFadeEnabled");
    private static readonly int PropNearFadeEnd = Shader.PropertyToID("_NearFadeEnd");
    private static readonly int PropNearFadeStart = Shader.PropertyToID("_NearFadeStart");
    private static readonly int PropFarFadeStart = Shader.PropertyToID("_FarFadeStart");
    private static readonly int PropFarFadeEnd = Shader.PropertyToID("_FarFadeEnd");
    private static readonly int PropProximityScaleMin = Shader.PropertyToID("_ProximityScaleMin");
    private static readonly int PropFramingDamping = Shader.PropertyToID("_FramingDamping");
    private static readonly int PropMaxOutputLuma = Shader.PropertyToID("_MaxOutputLuma");

    private static readonly int PropOccluderEnabled = Shader.PropertyToID("_OccluderEnabled");
    private static readonly int PropOccluderCenterWS = Shader.PropertyToID("_OccluderCenterWS");
    private static readonly int PropOccluderRadius = Shader.PropertyToID("_OccluderRadius");

    private MaterialPropertyBlock _mpb;
    private float _externalIntensityMultiplier = 1.0f;
    private Material _baseSharedMaterial;
    private Material _appliedZTestVariant;
    private MeshFilter _meshFilter;
    private Mesh _baseSharedMesh;
    private static Mesh s_ExpandedBoundsQuad;

    private static bool SameMaterialObject(Material a, Material b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (ReferenceEquals(a, null) || ReferenceEquals(b, null)) return false;
        return a.GetInstanceID() == b.GetInstanceID();
    }

    private static int GetMaterialIdentityHash(Material obj)
    {
        return !ReferenceEquals(obj, null) ? obj.GetInstanceID() : 0;
    }

    private sealed class MaterialInstanceIdComparer : IEqualityComparer<Material>
    {
        public static readonly MaterialInstanceIdComparer Instance = new MaterialInstanceIdComparer();
        public bool Equals(Material x, Material y) => SameMaterialObject(x, y);
        public int GetHashCode(Material obj) => GetMaterialIdentityHash(obj);
    }

    private readonly struct VariantKey : IEquatable<VariantKey>
    {
        public readonly Material BaseMaterial;
        public readonly int BaseMaterialInstanceId;
        public readonly DepthTestMode Mode;

        public VariantKey(Material baseMaterial, DepthTestMode mode)
        {
            BaseMaterial = baseMaterial;
            // Usare GetInstanceID() (non ReferenceEquals/RuntimeHelpers ne' operator != di Unity):
            // stabile anche se Unity crea wrapper C# distinti per lo stesso asset nativo o dopo Destroy().
            BaseMaterialInstanceId = GetMaterialIdentityHash(baseMaterial);
            Mode = mode;
        }

        public bool Equals(VariantKey other) => BaseMaterialInstanceId == other.BaseMaterialInstanceId && Mode == other.Mode;

        public override bool Equals(object obj) => obj is VariantKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (BaseMaterialInstanceId * 397) ^ (int)Mode;
            }
        }
    }

    // Cache condivisa di varianti Material per (baseMaterial, DepthTestMode):
    // ShaderLab ZTest viene letto dal Material e ignorato da MaterialPropertyBlock.
    private static readonly Dictionary<VariantKey, Material> s_ZTestVariants = new Dictionary<VariantKey, Material>();
    private static readonly Dictionary<Material, Material> s_VariantToBase = new Dictionary<Material, Material>(MaterialInstanceIdComparer.Instance);

    // Stato memorizzato per aggiornare MPB solo quando cambiano i parametri dinamici
    private Color _lastLightColor;
    private float _lastLightIntensity = -1f;
    private bool _lastLightActive = true;
    private bool _lastHadTargetLight;
    private bool _lastFadeWithLightEnabled;
    private bool _lastScaleIntensityWithLight;
    private bool _lastOccluderActive;
    private Vector3 _lastOccluderPos;
    private float _lastOccluderRadius = -1f;
    private bool _hasSyncedDynamicState;

#if UNITY_EDITOR
    private bool _hasEditorPresetState;
    private ColorPreset _lastEditorPreset;
#endif

    public ColorPreset CurrentPreset => colorPreset;
    public Color InnerColor => innerColor;
    public Color CoreColor => coreColor;
    public Color OuterColor => outerColor;
    public float OverallIntensity => overallIntensity;
    public float RingWorldDiameter => ringWorldDiameter;
    public float Visibility => visibility;
    public Light TargetLight => targetLight;
    public Transform OccluderTransform => occluderTransform;
    public float OccluderRadius => occluderRadius;
    public DepthTestMode CurrentDepthTestMode => depthTestMode;
    public MeshRenderer RingRenderer => ringRenderer;
    public Material SharedBaseMaterial => ringRenderer != null ? ResolveBaseSharedMaterial(ringRenderer.sharedMaterial) : null;

    private void Awake()
    {
        EnsureReferences();
        if (colorPreset == ColorPreset.AutoFromLight && targetLight != null)
        {
            DeriveOpticalPaletteFromLight(targetLight.color, out innerColor, out coreColor, out outerColor);
        }
#if UNITY_EDITOR
        _lastEditorPreset = colorPreset;
        _hasEditorPresetState = true;
#endif
        ApplyProperties();
    }

    private void OnEnable()
    {
        EnsureReferences();
        if (colorPreset == ColorPreset.AutoFromLight && targetLight != null)
        {
            DeriveOpticalPaletteFromLight(targetLight.color, out innerColor, out coreColor, out outerColor);
        }
#if UNITY_EDITOR
        _lastEditorPreset = colorPreset;
        _hasEditorPresetState = true;
#endif
        ApplyProperties();
    }

    private void LateUpdate()
    {
        bool needsApply = false;
        bool hasLightNow = targetLight != null;

        if (!_hasSyncedDynamicState ||
            hasLightNow != _lastHadTargetLight ||
            fadeWithLightEnabled != _lastFadeWithLightEnabled ||
            scaleIntensityWithLight != _lastScaleIntensityWithLight)
        {
            needsApply = true;
        }

        if (hasLightNow)
        {
            bool activeNow = targetLight.enabled && targetLight.gameObject.activeInHierarchy;
            if (!_hasSyncedDynamicState ||
                activeNow != _lastLightActive ||
                (colorPreset == ColorPreset.AutoFromLight &&
                 (targetLight.color != _lastLightColor || !Mathf.Approximately(targetLight.intensity, _lastLightIntensity))))
            {
                if (colorPreset == ColorPreset.AutoFromLight)
                {
                    DeriveOpticalPaletteFromLight(targetLight.color, out innerColor, out coreColor, out outerColor);
                }
                needsApply = true;
            }
        }

        bool occluderActiveNow = occluderEnabled && occluderTransform != null;
        if (!_hasSyncedDynamicState || occluderActiveNow != _lastOccluderActive)
        {
            needsApply = true;
        }
        else if (occluderActiveNow)
        {
            Vector3 occPos = occluderTransform.position;
            if ((occPos - _lastOccluderPos).sqrMagnitude > 0.0001f ||
                !Mathf.Approximately(occluderRadius, _lastOccluderRadius))
            {
                needsApply = true;
            }
        }

        if (needsApply)
        {
            ApplyProperties();
        }
    }

    /// <summary>
    /// Deriva una palette ottica coerente a 3 stop (interno, cresta, esterno) dal colore di una qualsiasi Light.
    /// </summary>
    public static void DeriveOpticalPaletteFromLight(Color lightColor, out Color inner, out Color core, out Color outer)
    {
        float r = Mathf.Max(0f, lightColor.r);
        float g = Mathf.Max(0f, lightColor.g);
        float b = Mathf.Max(0f, lightColor.b);
        float maxC = Mathf.Max(r, Mathf.Max(g, b));

        if (maxC <= 0.0001f)
        {
            inner = Color.black;
            core = Color.black;
            outer = Color.black;
            return;
        }

        Color normalized = new Color(r / maxC, g / maxC, b / maxC, 1f);
        Color.RGBToHSV(normalized, out float h, out float s, out _);

        inner = Color.HSVToRGB(h, Mathf.Clamp01(s * 0.60f), 1.0f);
        inner.r *= 1.50f;
        inner.g *= 1.50f;
        inner.b *= 1.50f;
        inner.a = 1.0f;

        core = Color.HSVToRGB(h, Mathf.Clamp01(s * 0.92f), 1.0f);
        core.r *= 1.30f;
        core.g *= 1.30f;
        core.b *= 1.30f;
        core.a = 1.0f;

        // Evita di introdurre una tinta rossa su luci bianche/acromatiche (RGBToHSV restituisce hue=0 quando s=0)
        float outerSat = (s < 0.01f) ? s : Mathf.Clamp01(s * 1.18f + 0.08f);
        outer = Color.HSVToRGB(h, outerSat, 1.0f);
        outer.r *= 0.85f;
        outer.g *= 0.85f;
        outer.b *= 0.85f;
        outer.a = 1.0f;
    }

    /// <summary>
    /// Applica un preset cromatico e aggiorna immediatamente il MaterialPropertyBlock.
    /// </summary>
    public void ApplyPreset(ColorPreset preset)
    {
        colorPreset = preset;
        if (preset != ColorPreset.Custom)
        {
            ApplyPresetColors(preset);
        }
#if UNITY_EDITOR
        _lastEditorPreset = colorPreset;
        _hasEditorPresetState = true;
#endif
        ApplyProperties();
    }

    /// <summary>
    /// Collega dinamicamente una sorgente luminosa Light.
    /// </summary>
    public void SetLightSource(Light lightSource, bool switchToAutoPreset = true)
    {
        targetLight = lightSource;
        _hasSyncedDynamicState = false;
        if (switchToAutoPreset)
        {
            colorPreset = ColorPreset.AutoFromLight;
            if (targetLight != null)
            {
                DeriveOpticalPaletteFromLight(targetLight.color, out innerColor, out coreColor, out outerColor);
            }
#if UNITY_EDITOR
            _lastEditorPreset = colorPreset;
            _hasEditorPresetState = true;
#endif
        }
        ApplyProperties();
    }

    /// <summary>
    /// Imposta colori HDR personalizzati (imposta automaticamente il preset su Custom).
    /// </summary>
    public void SetCustomColors(Color inner, Color core, Color outer)
    {
        colorPreset = ColorPreset.Custom;
        innerColor = inner;
        coreColor = core;
        outerColor = outer;
#if UNITY_EDITOR
        _lastEditorPreset = colorPreset;
        _hasEditorPresetState = true;
#endif
        ApplyProperties();
    }

    /// <summary>
    /// Imposta la visibilita' runtime (0 = spento, 1 = pieno) senza mutare il materiale condiviso.
    /// </summary>
    public void SetVisibility(float visibility01)
    {
        visibility = Mathf.Clamp01(visibility01);
        ApplyProperties();
    }

    /// <summary>
    /// Imposta un moltiplicatore runtime esterno dell'intensita' (es. eclissi, warp, pulse di gioco).
    /// </summary>
    public void SetIntensityMultiplier(float multiplier)
    {
        _externalIntensityMultiplier = Mathf.Max(0f, multiplier);
        ApplyProperties();
    }

    /// <summary>
    /// Imposta il diametro del quad dell'anello in unita' mondo.
    /// </summary>
    public void SetRingWorldDiameter(float diameter)
    {
        ringWorldDiameter = Mathf.Max(0.1f, diameter);
        ApplyProperties();
    }

    /// <summary>
    /// Imposta la modalita' di depth test (ZTest) dell'istanza tramite variante Material in cache,
    /// senza mutare il materiale asset condiviso.
    /// </summary>
    public void SetDepthTestMode(DepthTestMode mode)
    {
        depthTestMode = mode;
        ApplyProperties();
    }

    /// <summary>
    /// Imposta la modalita' di orientamento/proiezione (CameraBillboard, WorldPlane, ScreenSpaceOptics).
    /// </summary>
    public void SetOrientationMode(OrientationMode mode)
    {
        orientationMode = mode;
        ApplyProperties();
    }

    public OrientationMode CurrentOrientationMode => orientationMode;
    public float OffAxisParallax => offAxisParallax;
    public float EllipseDeformStrength => ellipseDeformStrength;
    public float ArcSign => arcSign;
    public float ArcStartDist => arcStartDist;
    public float ArcEndDist => arcEndDist;
    public float ArcMaxCutoff => arcMaxCutoff;
    public float ArcFeather => arcFeather;
    public float ApertureClipStrength => apertureClipStrength;
    public float ApertureRadius => apertureRadius;
    public float ApertureFeather => apertureFeather;
    public float RadialChromaticAberration => radialChromaticAberration;
    public float GhostIntensity => ghostIntensity;
    public float GhostScale => ghostScale;
    public Vector4 GhostFactors => ghostFactors;
    public float EdgeFadeStart => edgeFadeStart;
    public float EdgeFadeEnd => edgeFadeEnd;

    /// <summary>
    /// Configura l'occlusore sferico analitico (es. pianeta davanti alla stella). Passare null per disattivare.
    /// </summary>
    public void SetOccluder(Transform occluder, float radius)
    {
        occluderTransform = occluder;
        occluderRadius = Mathf.Max(0.01f, radius);
        occluderEnabled = occluder != null;
        _hasSyncedDynamicState = false;
        ApplyProperties();
    }

    public void EnsureReferences()
    {
        if (ringRenderer == null)
        {
            ringRenderer = GetComponent<MeshRenderer>();
        }
        if (_meshFilter == null)
        {
            _meshFilter = GetComponent<MeshFilter>();
        }

        if (targetLight == null && colorPreset == ColorPreset.AutoFromLight)
        {
            targetLight = GetComponentInParent<Light>();
            if (targetLight == null)
            {
                targetLight = GetComponentInChildren<Light>();
            }
        }
    }

    /// <summary>
    /// Sincronizza tutti i parametri sul Transform e sul MaterialPropertyBlock dell'istanza.
    /// Consente a piu' fonti luminose di condividere un unico materiale asset con stili diversi.
    /// </summary>
    public void ApplyProperties()
    {
        EnsureReferences();

        float safeDiameter = Mathf.Max(0.1f, ringWorldDiameter);
        transform.localScale = new Vector3(safeDiameter, safeDiameter, 1.0f);

        if (ringRenderer == null) return;

        if (_mpb == null)
        {
            _mpb = new MaterialPropertyBlock();
        }

        float effectiveIntensity = Mathf.Max(0f, overallIntensity) * _externalIntensityMultiplier;
        float effectiveVisibility = Mathf.Clamp01(visibility);

        bool hasLightNow = targetLight != null;
        _lastHadTargetLight = hasLightNow;
        _lastFadeWithLightEnabled = fadeWithLightEnabled;
        _lastScaleIntensityWithLight = scaleIntensityWithLight;

        if (hasLightNow)
        {
            bool lightActive = targetLight.enabled && targetLight.gameObject.activeInHierarchy;
            if (fadeWithLightEnabled && !lightActive)
            {
                effectiveVisibility = 0f;
            }
            if (colorPreset == ColorPreset.AutoFromLight && scaleIntensityWithLight)
            {
                float refInt = Mathf.Max(0.05f, referenceLightIntensity);
                float lightScale = Mathf.Clamp(targetLight.intensity / refInt, 0f, 4.0f);
                effectiveIntensity *= lightScale;
            }
            _lastLightActive = lightActive;
            _lastLightColor = targetLight.color;
            _lastLightIntensity = targetLight.intensity;
        }
        else
        {
            _lastLightActive = true;
            _lastLightIntensity = -1f;
        }

        bool activeOccluder = occluderEnabled && occluderTransform != null;
        Vector3 occPos = activeOccluder ? occluderTransform.position : Vector3.zero;
        float safeOccluderRadius = Mathf.Max(0.01f, occluderRadius);
        _lastOccluderActive = activeOccluder;
        _lastOccluderPos = occPos;
        _lastOccluderRadius = safeOccluderRadius;
        _hasSyncedDynamicState = true;

        float safeNearEnd = Mathf.Max(0f, nearFadeEnd);
        float safeNearStart = Mathf.Max(safeNearEnd + 0.05f, nearFadeStart);
        float safeFarStart = Mathf.Max(0f, farFadeStart);
        float safeFarEnd = (farFadeEnd > 0.001f) ? Mathf.Max(safeFarStart + 0.05f, farFadeEnd) : 0f;

        ringRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor(PropInnerColor, innerColor);
        _mpb.SetColor(PropCoreColor, coreColor);
        _mpb.SetColor(PropOuterColor, outerColor);
        _mpb.SetFloat(PropChromaticShift, chromaticShift);

        _mpb.SetFloat(PropRingRadius, ringRadius);
        _mpb.SetFloat(PropRingThickness, ringThickness);
        _mpb.SetFloat(PropAspectRatio, aspectRatio);
        _mpb.SetFloat(PropEdgeSharpness, edgeSharpness);
        _mpb.SetFloat(PropApronStrength, apronStrength);
        _mpb.SetFloat(PropInnerAmbientGlow, innerAmbientGlow);

        _mpb.SetFloat(PropStriationDensity, striationDensity);
        _mpb.SetFloat(PropStriationStrength, striationStrength);
        _mpb.SetFloat(PropStriationLengthVar, striationLengthVar);
        _mpb.SetFloat(PropMicroRingStrength, microRingStrength);
        _mpb.SetFloat(PropAngleOffset, angleOffset);

        _mpb.SetFloat(PropOverallIntensity, effectiveIntensity);
        _mpb.SetFloat(PropDirectionalBias, directionalBias);
        _mpb.SetFloat(PropDirectionalAngle, directionalAngle);
        _mpb.SetFloat(PropVisibility, effectiveVisibility);

        _mpb.SetFloat(PropRotationSpeed, rotationSpeed);
        _mpb.SetFloat(PropShimmerSpeed, shimmerSpeed);
        _mpb.SetFloat(PropPulseSpeed, pulseSpeed);
        _mpb.SetFloat(PropPulseStrength, pulseStrength);

        _mpb.SetFloat(PropBillboardMode, (float)orientationMode);
        _mpb.SetFloat(PropMaintainAngularSize, maintainAngularSize);
        _mpb.SetFloat(PropReferenceDistance, Mathf.Max(0.1f, referenceDistance));

        float safeEdgeStart = Mathf.Max(0.1f, edgeFadeStart);
        float safeEdgeEnd = Mathf.Max(safeEdgeStart + 0.05f, edgeFadeEnd);
        float safeArcStart = Mathf.Max(0f, arcStartDist);
        float safeArcEnd = Mathf.Max(safeArcStart + 0.01f, arcEndDist);

        _mpb.SetFloat(PropScreenHaloScale, Mathf.Clamp(screenHaloScale, 0.05f, 1.5f));
        _mpb.SetFloat(PropOffAxisRampEnd, Mathf.Max(0.05f, offAxisRampEnd));
        _mpb.SetFloat(PropOffAxisParallax, offAxisParallax);
        _mpb.SetFloat(PropEllipseDeformStrength, Mathf.Clamp01(ellipseDeformStrength));
        _mpb.SetFloat(PropRadialChromaticAberration, Mathf.Max(0f, radialChromaticAberration));
        _mpb.SetFloat(PropOffAxisRadiusVar, offAxisRadiusVar);
        _mpb.SetFloat(PropOffAxisSoftnessVar, Mathf.Clamp01(offAxisSoftnessVar));
        _mpb.SetFloat(PropEdgeFadeStart, safeEdgeStart);
        _mpb.SetFloat(PropEdgeFadeEnd, safeEdgeEnd);

        _mpb.SetFloat(PropArcSign, arcSign >= 0f ? 1.0f : -1.0f);
        _mpb.SetFloat(PropArcStartDist, safeArcStart);
        _mpb.SetFloat(PropArcEndDist, safeArcEnd);
        _mpb.SetFloat(PropArcMaxCutoff, Mathf.Clamp(arcMaxCutoff, -0.8f, 0.9f));
        _mpb.SetFloat(PropArcFeather, Mathf.Max(0.005f, arcFeather));
        _mpb.SetFloat(PropApertureClipStrength, Mathf.Clamp01(apertureClipStrength));
        _mpb.SetFloat(PropApertureRadius, Mathf.Max(0.05f, apertureRadius));
        _mpb.SetFloat(PropApertureFeather, Mathf.Max(0.005f, apertureFeather));

        _mpb.SetFloat(PropGhostIntensity, Mathf.Max(0f, ghostIntensity));
        _mpb.SetFloat(PropGhostScale, Mathf.Max(0.1f, ghostScale));
        _mpb.SetVector(PropGhostFactors, ghostFactors);

        _mpb.SetFloat(PropDistanceFadeEnabled, distanceFadeEnabled ? 1.0f : 0.0f);
        _mpb.SetFloat(PropNearFadeEnd, safeNearEnd);
        _mpb.SetFloat(PropNearFadeStart, safeNearStart);
        _mpb.SetFloat(PropFarFadeStart, safeFarStart);
        _mpb.SetFloat(PropFarFadeEnd, safeFarEnd);
        _mpb.SetFloat(PropProximityScaleMin, proximityScaleMin);
        _mpb.SetFloat(PropFramingDamping, framingDamping);
        _mpb.SetFloat(PropMaxOutputLuma, Mathf.Max(0.5f, maxOutputLuma));

        _mpb.SetFloat(PropOccluderEnabled, activeOccluder ? 1.0f : 0.0f);
        _mpb.SetVector(PropOccluderCenterWS, new Vector4(occPos.x, occPos.y, occPos.z, 0.0f));
        _mpb.SetFloat(PropOccluderRadius, safeOccluderRadius);

        ringRenderer.SetPropertyBlock(_mpb);
        ApplyDepthTestMaterial();
        ApplyScreenOpticsMeshBounds();
    }

    private void ApplyScreenOpticsMeshBounds()
    {
        if (_meshFilter == null) return;

#if UNITY_EDITOR
        // Non sostituire il mesh slot di un prefab asset persistente su disco
        if (UnityEditor.EditorUtility.IsPersistent(this)) return;
#endif

        Mesh current = _meshFilter.sharedMesh;
        if (orientationMode == OrientationMode.ScreenSpaceOptics)
        {
            if (current != null && !ReferenceEquals(current, s_ExpandedBoundsQuad))
            {
                _baseSharedMesh = current;
            }
            Mesh expanded = GetOrCreateExpandedBoundsQuad(_baseSharedMesh != null ? _baseSharedMesh : current);
            if (expanded != null && !ReferenceEquals(current, expanded))
            {
                _meshFilter.sharedMesh = expanded;
            }
        }
        else if (ReferenceEquals(current, s_ExpandedBoundsQuad) && _baseSharedMesh != null)
        {
            _meshFilter.sharedMesh = _baseSharedMesh;
        }
    }

    private static Mesh GetOrCreateExpandedBoundsQuad(Mesh sourceQuad)
    {
        if (s_ExpandedBoundsQuad != null) return s_ExpandedBoundsQuad;
        if (sourceQuad == null) return null;

        s_ExpandedBoundsQuad = Instantiate(sourceQuad);
        s_ExpandedBoundsQuad.name = "OpticalGlowRing_ScreenOpticsQuad";
        s_ExpandedBoundsQuad.hideFlags = HideFlags.DontSave;
        // Bounds ampi per evitare frustum culling mentre il flare sfuma oltre i bordi [0, 1]
        s_ExpandedBoundsQuad.bounds = new Bounds(Vector3.zero, new Vector3(20000f, 20000f, 20000f));
        return s_ExpandedBoundsQuad;
    }

    private Material ResolveBaseSharedMaterial(Material current)
    {
        if (current == null)
        {
            _baseSharedMaterial = null;
            _appliedZTestVariant = null;
            return null;
        }

        if (s_VariantToBase.TryGetValue(current, out Material origin))
        {
            if (origin != null)
            {
                _baseSharedMaterial = origin;
                _appliedZTestVariant = current;
                return origin;
            }
            s_VariantToBase.Remove(current);
        }

        _baseSharedMaterial = current;
        _appliedZTestVariant = null;
        return current;
    }

    private void ApplyDepthTestMaterial()
    {
        if (ringRenderer == null) return;

#if UNITY_EDITOR
        // Non sostituire lo slot materiale di un prefab asset persistente su disco
        if (UnityEditor.EditorUtility.IsPersistent(this)) return;
#endif

        Material current = ringRenderer.sharedMaterial;
        Material baseMat = ResolveBaseSharedMaterial(current);
        if (baseMat == null || !baseMat.HasProperty(PropZTest)) return;

        float desiredZTest = (float)depthTestMode;
        if (Mathf.Approximately(baseMat.GetFloat(PropZTest), desiredZTest))
        {
            if (!SameMaterialObject(current, baseMat))
            {
                ringRenderer.sharedMaterial = baseMat;
            }
            _appliedZTestVariant = null;
            return;
        }

        Material variant = GetOrCreateZTestVariant(baseMat, depthTestMode);
        if (variant != null)
        {
            _appliedZTestVariant = variant;
            if (!SameMaterialObject(current, variant))
            {
                ringRenderer.sharedMaterial = variant;
            }
        }
    }

    private static Material GetOrCreateZTestVariant(Material baseMat, DepthTestMode mode)
    {
        if (baseMat == null) return null;

        float targetZ = (float)mode;
        VariantKey key = new VariantKey(baseMat, mode);
        if (s_ZTestVariants.TryGetValue(key, out Material cached) && cached != null)
        {
            if (cached.shader != baseMat.shader)
            {
                // Aggiorna la variante esistente in-place cosi' eventuali altri renderer collegati non perdono il mapping
                cached.shader = baseMat.shader;
                cached.CopyPropertiesFromMaterial(baseMat);
            }
            if (cached.renderQueue != baseMat.renderQueue)
            {
                cached.renderQueue = baseMat.renderQueue;
            }
            if (cached.HasProperty(PropZTest) && !Mathf.Approximately(cached.GetFloat(PropZTest), targetZ))
            {
                cached.SetFloat(PropZTest, targetZ);
            }
            return cached;
        }

        PruneInvalidVariants();

        Material variant = new Material(baseMat)
        {
            name = baseMat.name + " (ZTest " + mode + ")",
            hideFlags = HideFlags.DontSave
        };
        variant.renderQueue = baseMat.renderQueue;
        variant.SetFloat(PropZTest, targetZ);

        s_ZTestVariants[key] = variant;
        s_VariantToBase[variant] = baseMat;
        return variant;
    }

    private static void SyncVariantsFromBase(Material baseMat)
    {
        if (baseMat == null) return;

        int baseId = GetMaterialIdentityHash(baseMat);
        foreach (var kvp in s_ZTestVariants)
        {
            if (kvp.Key.BaseMaterialInstanceId == baseId && kvp.Value != null)
            {
                kvp.Value.shader = baseMat.shader;
                kvp.Value.CopyPropertiesFromMaterial(baseMat);
                kvp.Value.renderQueue = baseMat.renderQueue;
                if (kvp.Value.HasProperty(PropZTest))
                {
                    kvp.Value.SetFloat(PropZTest, (float)kvp.Key.Mode);
                }
            }
        }
    }

    private static void PruneInvalidVariants()
    {
        List<VariantKey> deadKeys = null;
        foreach (var kvp in s_ZTestVariants)
        {
            if (kvp.Key.BaseMaterial == null || kvp.Value == null)
            {
                if (deadKeys == null) deadKeys = new List<VariantKey>();
                deadKeys.Add(kvp.Key);
            }
        }
        if (deadKeys != null)
        {
            for (int i = 0; i < deadKeys.Count; i++)
            {
                if (s_ZTestVariants.TryGetValue(deadKeys[i], out Material deadVariant) && deadVariant != null)
                {
                    s_VariantToBase.Remove(deadVariant);
                }
                s_ZTestVariants.Remove(deadKeys[i]);
            }
        }

        List<Material> deadVariants = null;
        foreach (var kvp in s_VariantToBase)
        {
            if (kvp.Key == null || kvp.Value == null)
            {
                if (deadVariants == null) deadVariants = new List<Material>();
                deadVariants.Add(kvp.Key);
            }
        }
        if (deadVariants != null)
        {
            for (int i = 0; i < deadVariants.Count; i++)
            {
                s_VariantToBase.Remove(deadVariants[i]);
            }
        }
    }

    /// <summary>
    /// Scrive i parametri correnti direttamente nel material asset condiviso (utile per salvare default nell'Editor).
    /// </summary>
    public void BakeToSharedMaterial()
    {
        EnsureReferences();
        if (ringRenderer == null) return;

        Material mat = ResolveBaseSharedMaterial(ringRenderer.sharedMaterial);
        if (mat == null) return;
        mat.SetColor(PropInnerColor, innerColor);
        mat.SetColor(PropCoreColor, coreColor);
        mat.SetColor(PropOuterColor, outerColor);
        mat.SetFloat(PropChromaticShift, chromaticShift);

        mat.SetFloat(PropRingRadius, ringRadius);
        mat.SetFloat(PropRingThickness, ringThickness);
        mat.SetFloat(PropAspectRatio, aspectRatio);
        mat.SetFloat(PropEdgeSharpness, edgeSharpness);
        mat.SetFloat(PropApronStrength, apronStrength);
        mat.SetFloat(PropInnerAmbientGlow, innerAmbientGlow);

        mat.SetFloat(PropStriationDensity, striationDensity);
        mat.SetFloat(PropStriationStrength, striationStrength);
        mat.SetFloat(PropStriationLengthVar, striationLengthVar);
        mat.SetFloat(PropMicroRingStrength, microRingStrength);
        mat.SetFloat(PropAngleOffset, angleOffset);

        float safeNearEnd = Mathf.Max(0f, nearFadeEnd);
        float safeNearStart = Mathf.Max(safeNearEnd + 0.05f, nearFadeStart);
        float safeFarStart = Mathf.Max(0f, farFadeStart);
        float safeFarEnd = (farFadeEnd > 0.001f) ? Mathf.Max(safeFarStart + 0.05f, farFadeEnd) : 0f;

        mat.SetFloat(PropOverallIntensity, Mathf.Max(0f, overallIntensity));
        mat.SetFloat(PropDirectionalBias, directionalBias);
        mat.SetFloat(PropDirectionalAngle, directionalAngle);
        mat.SetFloat(PropVisibility, Mathf.Clamp01(visibility));

        mat.SetFloat(PropRotationSpeed, rotationSpeed);
        mat.SetFloat(PropShimmerSpeed, shimmerSpeed);
        mat.SetFloat(PropPulseSpeed, pulseSpeed);
        mat.SetFloat(PropPulseStrength, pulseStrength);

        mat.SetFloat(PropBillboardMode, (float)orientationMode);
        mat.SetFloat(PropZTest, (float)depthTestMode);
        mat.SetFloat(PropMaintainAngularSize, maintainAngularSize);
        mat.SetFloat(PropReferenceDistance, Mathf.Max(0.1f, referenceDistance));

        float safeEdgeStart = Mathf.Max(0.1f, edgeFadeStart);
        float safeEdgeEnd = Mathf.Max(safeEdgeStart + 0.05f, edgeFadeEnd);
        float safeArcStart = Mathf.Max(0f, arcStartDist);
        float safeArcEnd = Mathf.Max(safeArcStart + 0.01f, arcEndDist);

        mat.SetFloat(PropScreenHaloScale, Mathf.Clamp(screenHaloScale, 0.05f, 1.5f));
        mat.SetFloat(PropOffAxisRampEnd, Mathf.Max(0.05f, offAxisRampEnd));
        mat.SetFloat(PropOffAxisParallax, offAxisParallax);
        mat.SetFloat(PropEllipseDeformStrength, Mathf.Clamp01(ellipseDeformStrength));
        mat.SetFloat(PropRadialChromaticAberration, Mathf.Max(0f, radialChromaticAberration));
        mat.SetFloat(PropOffAxisRadiusVar, offAxisRadiusVar);
        mat.SetFloat(PropOffAxisSoftnessVar, Mathf.Clamp01(offAxisSoftnessVar));
        mat.SetFloat(PropEdgeFadeStart, safeEdgeStart);
        mat.SetFloat(PropEdgeFadeEnd, safeEdgeEnd);

        mat.SetFloat(PropArcSign, arcSign >= 0f ? 1.0f : -1.0f);
        mat.SetFloat(PropArcStartDist, safeArcStart);
        mat.SetFloat(PropArcEndDist, safeArcEnd);
        mat.SetFloat(PropArcMaxCutoff, Mathf.Clamp(arcMaxCutoff, -0.8f, 0.9f));
        mat.SetFloat(PropArcFeather, Mathf.Max(0.005f, arcFeather));
        mat.SetFloat(PropApertureClipStrength, Mathf.Clamp01(apertureClipStrength));
        mat.SetFloat(PropApertureRadius, Mathf.Max(0.05f, apertureRadius));
        mat.SetFloat(PropApertureFeather, Mathf.Max(0.005f, apertureFeather));

        mat.SetFloat(PropGhostIntensity, Mathf.Max(0f, ghostIntensity));
        mat.SetFloat(PropGhostScale, Mathf.Max(0.1f, ghostScale));
        mat.SetVector(PropGhostFactors, ghostFactors);

        mat.SetFloat(PropDistanceFadeEnabled, distanceFadeEnabled ? 1.0f : 0.0f);
        mat.SetFloat(PropNearFadeEnd, safeNearEnd);
        mat.SetFloat(PropNearFadeStart, safeNearStart);
        mat.SetFloat(PropFarFadeStart, safeFarStart);
        mat.SetFloat(PropFarFadeEnd, safeFarEnd);
        mat.SetFloat(PropProximityScaleMin, proximityScaleMin);
        mat.SetFloat(PropFramingDamping, framingDamping);
        mat.SetFloat(PropMaxOutputLuma, Mathf.Max(0.5f, maxOutputLuma));

        // Non propagare mai uno stato di occlusione per-istanza sul materiale condiviso
        mat.SetFloat(PropOccluderEnabled, 0.0f);
        mat.SetVector(PropOccluderCenterWS, Vector4.zero);
        mat.SetFloat(PropOccluderRadius, Mathf.Max(0.01f, occluderRadius));

        SyncVariantsFromBase(mat);
        ApplyDepthTestMaterial();

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(mat);
#endif
    }

    private void ApplyPresetColors(ColorPreset preset)
    {
        switch (preset)
        {
            case ColorPreset.ReferenceBlue:
                innerColor = new Color(0.14f, 0.32f, 1.25f, 1.0f);
                coreColor = new Color(0.20f, 0.40f, 1.40f, 1.0f);
                outerColor = new Color(0.06f, 0.14f, 0.90f, 1.0f);
                chromaticShift = 0.16f;
                break;

            case ColorPreset.AutoFromLight:
                if (targetLight != null)
                {
                    DeriveOpticalPaletteFromLight(targetLight.color, out innerColor, out coreColor, out outerColor);
                }
                break;

            case ColorPreset.YellowDwarf_G:
                innerColor = new Color(1.55f, 1.38f, 0.92f, 1.0f);
                coreColor = new Color(1.38f, 0.98f, 0.36f, 1.0f);
                outerColor = new Color(0.92f, 0.42f, 0.08f, 1.0f);
                chromaticShift = 0.16f;
                break;

            case ColorPreset.BlueSupergiant_O:
                innerColor = new Color(0.95f, 1.35f, 1.65f, 1.0f);
                coreColor = new Color(0.38f, 0.88f, 1.55f, 1.0f);
                outerColor = new Color(0.08f, 0.36f, 1.05f, 1.0f);
                chromaticShift = 0.20f;
                break;

            case ColorPreset.RedGiant_M:
                innerColor = new Color(1.50f, 0.85f, 0.48f, 1.0f);
                coreColor = new Color(1.30f, 0.40f, 0.14f, 1.0f);
                outerColor = new Color(0.78f, 0.08f, 0.06f, 1.0f);
                chromaticShift = 0.18f;
                break;

            case ColorPreset.WhiteDwarf_A:
                innerColor = new Color(1.50f, 1.55f, 1.65f, 1.0f);
                coreColor = new Color(1.15f, 1.25f, 1.48f, 1.0f);
                outerColor = new Color(0.45f, 0.56f, 1.05f, 1.0f);
                chromaticShift = 0.22f;
                break;

            case ColorPreset.NeutronPulsar:
                innerColor = new Color(0.85f, 1.25f, 1.65f, 1.0f);
                coreColor = new Color(0.62f, 0.45f, 1.50f, 1.0f);
                outerColor = new Color(0.42f, 0.12f, 0.98f, 1.0f);
                chromaticShift = 0.25f;
                break;

            case ColorPreset.EmeraldAnomaly:
                innerColor = new Color(0.78f, 1.55f, 1.32f, 1.0f);
                coreColor = new Color(0.24f, 1.25f, 0.88f, 1.0f);
                outerColor = new Color(0.05f, 0.58f, 0.52f, 1.0f);
                chromaticShift = 0.16f;
                break;

            case ColorPreset.Custom:
            default:
                break;
        }
    }

#if UNITY_EDITOR
    private static readonly List<OpticalGlowRingController> s_PendingRestoreAfterSceneSave = new List<OpticalGlowRingController>();
    private static readonly Dictionary<GameObject, List<OpticalGlowRingController>> s_PendingRestoreAfterPrefabSave =
        new Dictionary<GameObject, List<OpticalGlowRingController>>();

    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterEditorSerializationHooks()
    {
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= OnSceneSaving;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += OnSceneSaving;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaved -= OnSceneSaved;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaved += OnSceneSaved;
        UnityEditor.SceneManagement.PrefabStage.prefabSaving -= OnPrefabSaving;
        UnityEditor.SceneManagement.PrefabStage.prefabSaving += OnPrefabSaving;
        UnityEditor.SceneManagement.PrefabStage.prefabSaved -= OnPrefabSaved;
        UnityEditor.SceneManagement.PrefabStage.prefabSaved += OnPrefabSaved;
    }

    private static void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path)
    {
        for (int i = s_PendingRestoreAfterSceneSave.Count - 1; i >= 0; i--)
        {
            OpticalGlowRingController existing = s_PendingRestoreAfterSceneSave[i];
            if (existing == null || existing.gameObject.scene == scene)
            {
                s_PendingRestoreAfterSceneSave.RemoveAt(i);
            }
        }

        OpticalGlowRingController[] controllers = FindObjectsByType<OpticalGlowRingController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            OpticalGlowRingController ctrl = controllers[i];
            if (ctrl == null || ctrl.gameObject.scene != scene) continue;
            if (ctrl.RestoreBaseSharedMaterialForSave())
            {
                s_PendingRestoreAfterSceneSave.Add(ctrl);
            }
        }
    }

    private static void OnSceneSaved(UnityEngine.SceneManagement.Scene scene)
    {
        for (int i = s_PendingRestoreAfterSceneSave.Count - 1; i >= 0; i--)
        {
            OpticalGlowRingController ctrl = s_PendingRestoreAfterSceneSave[i];
            if (ctrl != null && ctrl.gameObject.scene == scene)
            {
                ctrl.ApplyDepthTestMaterial();
                ctrl.ApplyScreenOpticsMeshBounds();
                s_PendingRestoreAfterSceneSave.RemoveAt(i);
            }
            else if (ctrl == null)
            {
                s_PendingRestoreAfterSceneSave.RemoveAt(i);
            }
        }
    }

    private static void OnPrefabSaving(GameObject prefabRoot)
    {
        if (prefabRoot == null) return;

        List<OpticalGlowRingController> restored = new List<OpticalGlowRingController>();
        OpticalGlowRingController[] controllers = prefabRoot.GetComponentsInChildren<OpticalGlowRingController>(true);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != null && controllers[i].RestoreBaseSharedMaterialForSave())
            {
                restored.Add(controllers[i]);
            }
        }

        if (restored.Count > 0)
        {
            s_PendingRestoreAfterPrefabSave[prefabRoot] = restored;
        }
        else
        {
            s_PendingRestoreAfterPrefabSave.Remove(prefabRoot);
        }
    }

    private static void OnPrefabSaved(GameObject prefabRoot)
    {
        if (prefabRoot == null) return;

        if (s_PendingRestoreAfterPrefabSave.TryGetValue(prefabRoot, out List<OpticalGlowRingController> restored))
        {
            for (int i = 0; i < restored.Count; i++)
            {
                if (restored[i] != null)
                {
                    restored[i].ApplyDepthTestMaterial();
                    restored[i].ApplyScreenOpticsMeshBounds();
                }
            }
            s_PendingRestoreAfterPrefabSave.Remove(prefabRoot);
        }
    }

    private bool RestoreBaseSharedMaterialForSave()
    {
        bool restored = false;

        if (_meshFilter == null)
        {
            _meshFilter = GetComponent<MeshFilter>();
        }
        if (_meshFilter != null && ReferenceEquals(_meshFilter.sharedMesh, s_ExpandedBoundsQuad))
        {
            Mesh fallbackQuad = _baseSharedMesh != null ? _baseSharedMesh : Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (fallbackQuad != null)
            {
                _meshFilter.sharedMesh = fallbackQuad;
                restored = true;
            }
        }

        if (ringRenderer == null)
        {
            ringRenderer = GetComponent<MeshRenderer>();
        }
        if (ringRenderer == null) return restored;

        Material current = ringRenderer.sharedMaterial;
        if (current == null) return restored;

        // Risolve sempre dalla mappa globale cosi' anche istanze inattive/duplicate non serializzano varianti DontSave
        if (s_VariantToBase.TryGetValue(current, out Material mappedBase))
        {
            if (mappedBase != null)
            {
                _baseSharedMaterial = mappedBase;
                _appliedZTestVariant = null;
                ringRenderer.sharedMaterial = mappedBase;
                return true;
            }
            s_VariantToBase.Remove(current);
        }

        if (_appliedZTestVariant != null && _baseSharedMaterial != null && SameMaterialObject(current, _appliedZTestVariant))
        {
            ringRenderer.sharedMaterial = _baseSharedMaterial;
            _appliedZTestVariant = null;
            return true;
        }

        return restored;
    }

    private void OnValidate()
    {
        ringWorldDiameter = Mathf.Max(0.1f, ringWorldDiameter);
        referenceLightIntensity = Mathf.Max(0.05f, referenceLightIntensity);
        referenceDistance = Mathf.Max(0.1f, referenceDistance);
        screenHaloScale = Mathf.Clamp(screenHaloScale, 0.05f, 1.5f);
        offAxisRampEnd = Mathf.Max(0.05f, offAxisRampEnd);
        arcSign = arcSign >= 0f ? 1.0f : -1.0f;
        arcStartDist = Mathf.Max(0f, arcStartDist);
        arcEndDist = Mathf.Max(arcStartDist + 0.01f, arcEndDist);
        arcFeather = Mathf.Max(0.005f, arcFeather);
        apertureRadius = Mathf.Max(0.05f, apertureRadius);
        apertureFeather = Mathf.Max(0.005f, apertureFeather);
        edgeFadeStart = Mathf.Max(0.1f, edgeFadeStart);
        edgeFadeEnd = Mathf.Max(edgeFadeStart + 0.05f, edgeFadeEnd);
        ghostScale = Mathf.Max(0.1f, ghostScale);
        nearFadeEnd = Mathf.Max(0f, nearFadeEnd);
        nearFadeStart = Mathf.Max(nearFadeEnd + 0.05f, nearFadeStart);
        farFadeStart = Mathf.Max(0f, farFadeStart);
        if (farFadeEnd > 0.001f)
        {
            farFadeEnd = Mathf.Max(farFadeStart + 0.05f, farFadeEnd);
        }
        occluderRadius = Mathf.Max(0.01f, occluderRadius);

        EnsureReferences();
        // Applica i colori di preset solo quando l'utente cambia effettivamente il preset (non sovrascrive modifiche manuali ai colori)
        bool presetChanged = _hasEditorPresetState && colorPreset != _lastEditorPreset;
        if (presetChanged && colorPreset != ColorPreset.Custom)
        {
            ApplyPresetColors(colorPreset);
        }
        else if (colorPreset == ColorPreset.AutoFromLight && targetLight != null)
        {
            DeriveOpticalPaletteFromLight(targetLight.color, out innerColor, out coreColor, out outerColor);
        }
        _lastEditorPreset = colorPreset;
        _hasEditorPresetState = true;
        ApplyProperties();
    }
#endif
}
