using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Modello stellare leggero per la Mappa Olografica 3D:
/// combina un nucleo sferico luminoso 3D e una croce di bagliore a 4 punte sempre rivolta alla camera.
/// Permette di regolare il colore da gigante rossa/arancione fino a nana bianca azzurro-ciano.
/// </summary>
[ExecuteAlways]
public class HoloMapStarVisual : MonoBehaviour
{
    public enum SpectralColorMode
    {
        TemperatureSlider = 0,     // Gradiente continuo da Arancione (0) a Azzurro-Ciano (1)
        CustomColor = 1,           // Colore manuale libero
        RedGiant_Orange = 2,       // Gigante Rossa / Arancione intenso
        YellowDwarf_Gold = 3,      // Stella Gialla tipo Solare
        WhiteStar = 4,             // Stella Bianca calda
        WhiteDwarf_CyanBlue = 5    // Nana Bianca / Azzurro Ciano
    }

    [Header("Colore & Classe Spettrale")]
    public SpectralColorMode colorMode = SpectralColorMode.TemperatureSlider;

    [Tooltip("0.0 = Gigante Rossa/Arancione, 0.5 = Bianca/Gialla, 1.0 = Nana Bianca Azzurro-Ciano.")]
    [Range(0f, 1f)]
    public float spectralTemperature = 0.25f;

    [Tooltip("Colore personalizzato usato quando Color Mode è CustomColor.")]
    public Color customColor = new Color(1.0f, 0.55f, 0.18f, 1.0f);

    [Tooltip("Se true, permette a SectorTargetSO.customOrbitColor di sovrascrivere il colore della stella.")]
    public bool allowSectorColorOverride = false;

    [Header("Bagliore & Croce a 4 Punte")]
    [Range(0.2f, 6.0f)] public float glowIntensity = 2.1f;
    [Range(0.02f, 0.35f)] public float coreRadius = 0.085f;
    [Range(1.5f, 12.0f)] public float haloFalloff = 4.6f;
    [Range(0.0f, 2.0f)] public float haloStrength = 0.55f;
    [Range(8.0f, 120.0f)] public float crossThickness = 44.0f;
    [Range(1.5f, 10.0f)] public float crossLengthFalloff = 3.2f;
    [Range(0.0f, 3.0f)] public float crossStrength = 1.35f;
    [Range(-45f, 45f)] public float crossTiltDegrees = 0f;

    [Header("Dimensioni & Scintillio")]
    [Tooltip("Scala della sferetta 3D centrale (in unità normalizzate, con raggio flare = 1).")]
    [Range(0.04f, 0.45f)] public float coreSphereDiameter = 0.18f;
    [Tooltip("Scala complessiva del quad con la croce a 4 punte.")]
    [Range(0.5f, 3.0f)] public float flareQuadScale = 2.0f;
    [Tooltip("Leggero scintillio continuo dei raggi della croce.")]
    public bool enableTwinkle = true;
    [Range(0f, 0.35f)] public float twinkleAmplitude = 0.08f;
    [Range(0.2f, 5.0f)] public float twinkleSpeed = 1.8f;

    [Header("Riferimenti Interni")]
    [SerializeField] private MeshRenderer coreSphereRenderer;
    [SerializeField] private MeshRenderer flareQuadRenderer;
    [SerializeField] private Transform flareBillboardTransform;

    [HideInInspector] public Camera overrideCamera;

    public Transform FlareBillboardTransform => flareBillboardTransform;

    private MaterialPropertyBlock _flarePropBlock;
    private MaterialPropertyBlock _corePropBlock;
    private Color _runtimeOverrideColor = Color.clear;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int CoreSizeId = Shader.PropertyToID("_CoreSize");
    private static readonly int HaloFalloffId = Shader.PropertyToID("_HaloFalloff");
    private static readonly int HaloStrengthId = Shader.PropertyToID("_HaloStrength");
    private static readonly int SpikeThicknessId = Shader.PropertyToID("_SpikeThickness");
    private static readonly int SpikeReachId = Shader.PropertyToID("_SpikeReach");
    private static readonly int SpikeStrengthId = Shader.PropertyToID("_SpikeStrength");
    private static readonly int CrossRotationId = Shader.PropertyToID("_CrossRotation");

    private void Awake()
    {
        EnsureHierarchy();
        ApplyProperties();
    }

    private void OnEnable()
    {
        EnsureHierarchy();
        ApplyProperties();
    }

    private void OnValidate()
    {
        EnsureHierarchy();
        ApplyProperties();
    }

    private void LateUpdate()
    {
        UpdateBillboardOrientation();

        if (Application.isPlaying && enableTwinkle && flareQuadRenderer != null)
        {
            ApplyFlarePropertyBlock(ComputeTwinkleMultiplier());
        }
    }

    public void SetOverrideColor(Color col)
    {
        _runtimeOverrideColor = col;
        ApplyProperties();
    }

    public float GetBoundingRadius()
    {
        return Mathf.Max(0.5f, flareQuadScale * 0.5f);
    }

    public Color ResolveStarColor()
    {
        if (allowSectorColorOverride && _runtimeOverrideColor.a > 0.05f)
        {
            return _runtimeOverrideColor;
        }

        switch (colorMode)
        {
            case SpectralColorMode.CustomColor:
                return customColor;
            case SpectralColorMode.RedGiant_Orange:
                return new Color(1.00f, 0.38f, 0.10f, 1f);
            case SpectralColorMode.YellowDwarf_Gold:
                return new Color(1.00f, 0.78f, 0.32f, 1f);
            case SpectralColorMode.WhiteStar:
                return new Color(0.96f, 0.97f, 1.00f, 1f);
            case SpectralColorMode.WhiteDwarf_CyanBlue:
                return new Color(0.28f, 0.86f, 1.00f, 1f);
            default:
                return EvaluateTemperatureColor(spectralTemperature);
        }
    }

    /// <summary>
    /// Gradiente fisico semplificato: 0 = Arancione Gigante Rossa -> 0.45 = Giallo/Oro -> 0.70 = Bianco -> 1.0 = Azzurro Ciano.
    /// </summary>
    public static Color EvaluateTemperatureColor(float t)
    {
        t = Mathf.Clamp01(t);
        Color redOrange = new Color(1.00f, 0.38f, 0.10f, 1f);
        Color gold = new Color(1.00f, 0.78f, 0.34f, 1f);
        Color white = new Color(0.96f, 0.97f, 1.00f, 1f);
        Color cyanBlue = new Color(0.26f, 0.86f, 1.00f, 1f);

        if (t < 0.40f)
            return Color.Lerp(redOrange, gold, t / 0.40f);
        if (t < 0.70f)
            return Color.Lerp(gold, white, (t - 0.40f) / 0.30f);
        return Color.Lerp(white, cyanBlue, (t - 0.70f) / 0.30f);
    }

    public void EnsureHierarchy()
    {
        if (coreSphereRenderer == null)
        {
            Transform coreT = transform.Find("StarCore_Sphere");
            if (coreT == null)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = "StarCore_Sphere";
                Collider col = sphere.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                sphere.transform.SetParent(transform, false);
                sphere.transform.localPosition = Vector3.zero;
                coreT = sphere.transform;
            }
            coreSphereRenderer = coreT.GetComponent<MeshRenderer>();
        }

        if (coreSphereRenderer != null)
        {
            coreSphereRenderer.shadowCastingMode = ShadowCastingMode.Off;
            coreSphereRenderer.receiveShadows = false;
            if (coreSphereRenderer.sharedMaterial == null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlit == null) unlit = Shader.Find("Sprites/Default");
                if (unlit != null) coreSphereRenderer.sharedMaterial = new Material(unlit) { name = "Runtime_StarCore" };
            }
        }

        if (flareBillboardTransform == null)
        {
            Transform flareT = transform.Find("StarFlare_Billboard");
            if (flareT == null)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "StarFlare_Billboard";
                Collider col = quad.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                quad.transform.SetParent(transform, false);
                quad.transform.localPosition = Vector3.zero;
                flareT = quad.transform;
            }
            flareBillboardTransform = flareT;
        }

        if (flareQuadRenderer == null && flareBillboardTransform != null)
        {
            flareQuadRenderer = flareBillboardTransform.GetComponent<MeshRenderer>();
        }

        if (flareQuadRenderer != null)
        {
            flareQuadRenderer.shadowCastingMode = ShadowCastingMode.Off;
            flareQuadRenderer.receiveShadows = false;
            if (flareQuadRenderer.sharedMaterial == null)
            {
                Shader flareShader = Shader.Find("Aetheris/HoloMapStarFlare");
                if (flareShader == null) flareShader = Shader.Find("Aetheris/HologramAdditive");
                if (flareShader != null)
                {
                    flareQuadRenderer.sharedMaterial = new Material(flareShader) { name = "Runtime_StarFlare" };
                }
            }
        }
    }

    public void ApplyProperties()
    {
        if (coreSphereRenderer != null)
        {
            coreSphereRenderer.transform.localScale = Vector3.one * coreSphereDiameter;
            if (_corePropBlock == null) _corePropBlock = new MaterialPropertyBlock();

            Color starCol = ResolveStarColor();
            Color hotCore = Color.Lerp(starCol, Color.white, 0.72f);
            Color hdrCore = new Color(hotCore.r * 1.6f, hotCore.g * 1.6f, hotCore.b * 1.6f, 1f);
            _corePropBlock.SetColor(ColorId, hdrCore);
            _corePropBlock.SetColor(BaseColorId, hdrCore);
            coreSphereRenderer.SetPropertyBlock(_corePropBlock);
        }

        if (flareBillboardTransform != null)
        {
            flareBillboardTransform.localScale = Vector3.one * flareQuadScale;
        }

        ApplyFlarePropertyBlock(1f);
    }

    private float ComputeTwinkleMultiplier()
    {
        float phase = (transform.GetInstanceID() * 0.137f);
        return 1f + Mathf.Sin((Time.unscaledTime * twinkleSpeed) + phase) * twinkleAmplitude;
    }

    private void ApplyFlarePropertyBlock(float twinkleMult)
    {
        if (flareQuadRenderer == null) return;
        if (_flarePropBlock == null) _flarePropBlock = new MaterialPropertyBlock();

        Color starCol = ResolveStarColor();
        Color coreCol = Color.Lerp(starCol, Color.white, 0.85f);

        _flarePropBlock.SetColor(ColorId, starCol);
        _flarePropBlock.SetColor(CoreColorId, coreCol);
        _flarePropBlock.SetFloat(IntensityId, glowIntensity * twinkleMult);
        _flarePropBlock.SetFloat(CoreSizeId, coreRadius);
        _flarePropBlock.SetFloat(HaloFalloffId, haloFalloff);
        _flarePropBlock.SetFloat(HaloStrengthId, haloStrength);
        _flarePropBlock.SetFloat(SpikeThicknessId, crossThickness);
        _flarePropBlock.SetFloat(SpikeReachId, crossLengthFalloff);
        _flarePropBlock.SetFloat(SpikeStrengthId, crossStrength * twinkleMult);
        _flarePropBlock.SetFloat(CrossRotationId, crossTiltDegrees * Mathf.Deg2Rad);
        flareQuadRenderer.SetPropertyBlock(_flarePropBlock);
    }

    private void UpdateBillboardOrientation()
    {
        if (flareBillboardTransform == null) return;
        Camera cam = overrideCamera;
        if (cam == null && HolographicMap3DController.Instance != null)
            cam = HolographicMap3DController.Instance.HoloCamera;
        if (cam == null) cam = Camera.main;

        if (cam != null)
        {
            flareBillboardTransform.rotation = cam.transform.rotation;
        }
    }
}
