using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Controllore avanzato per la Stella 3D Fotorealistica, ottimizzato per dispositivi Mobile.
/// Gestisce la granulazione fotosferica multi-scala (macro, primaria, micro, ultra grain e filigrana magnetica),
/// l'oscuramento al bordo (Limb Darkening di Eddington), le protuberanze magnetiche e la corona ad ogni distanza della camera.
/// </summary>
[ExecuteAlways]
[SelectionBase]
[DisallowMultipleComponent]
public class PhotorealisticStar : MonoBehaviour
{
    public enum StarSpectralType
    {
        YellowDwarf_G,     // Tipo Sole (G2V - 5778K): giallo dorato, nucleo bianco caldo, bordo ambra
        RedGiant_M,        // Gigante Rossa (M - 3500K): cremisi profondo, grandi celle lente, macchie estese
        BlueSupergiant_O,  // Supergigante Blu (O/B - 30000K): ciano/blu accecante, ebollizione iper-energetica
        WhiteDwarf_A,      // Nana Bianca (A - 10000K): bianco puro diamante, sottile alone violetto
        NeutronStar_Pulsar,// Stella di Neutroni / Magnetar: plasma viola/magenta ad alta energia
        Custom             // Parametri liberi personalizzati dall'utente
    }

    public enum MobilePerformancePreset
    {
        MobileLow,       // Ottimizzato per dispositivi di fascia bassa (1-2 ottave, niente rilievo dinamico)
        MobileBalanced,  // Bilanciamento ottimale qualita/batteria (3-4 ottave dinamiche, filigrana magnetica)
        MobileHigh       // Massima fedelta visiva (4 ottave complete, ultra plasma grain, rilievo 3D e protuberanze)
    }

    [Header("--- CLASSIFICAZIONE STELLARE ---")]
    [SerializeField] private StarSpectralType spectralType = StarSpectralType.YellowDwarf_G;
    [SerializeField] private MobilePerformancePreset performancePreset = MobilePerformancePreset.MobileBalanced;

    [Header("--- DIMENSIONI E ROTAZIONE ---")]
    [Tooltip("Raggio nominale della superficie fotosferica")]
    [Range(0.1f, 100f)]
    [SerializeField] private float starRadius = 0.5f;

    [Tooltip("Velocita di rotazione siderale sull'asse locale (gradi al secondo)")]
    [Range(-20f, 20f)]
    [SerializeField] private float rotationSpeed = 1.2f;

    [Header("--- DINAMICA DEL PLASMA ---")]
    [Tooltip("Velocita del moto convettivo e dell'ebollizione asincrona dei granuli")]
    [Range(0.05f, 2.5f)]
    [SerializeField] private float boilingSpeed = 0.45f;

    [Tooltip("Velocita del taglio da rotazione differenziale (equatore piu veloce dei poli)")]
    [Range(0.0f, 0.4f)]
    [SerializeField] private float differentialRotationShear = 0.08f;

    [Tooltip("Scala base dei granuli fotosferici (1.000 km solari)")]
    [Range(10f, 80f)]
    [SerializeField] private float granulationScale = 36.0f;

    [Tooltip("Intensita dell'attivita magnetica e comparsa delle macchie solari")]
    [Range(0f, 1f)]
    [SerializeField] private float sunspotActivity = 0.70f;

    [Header("--- LUMINANZA ED EMISSIONE ---")]
    [Tooltip("Moltiplicatore globale di emissione HDR")]
    [Range(0.5f, 10.0f)]
    [SerializeField] private float emissionMultiplier = 2.6f;

    [Tooltip("Attenuazione esposizione automatica anti-whiteout in primo piano ravvicinato")]
    [Range(0.0f, 0.9f)]
    [SerializeField] private float proximityExposureDamping = 0.60f;

    [Header("--- COMPONENTI OPZIONALI ---")]
    [SerializeField] private bool enableProminences = true;
    [SerializeField] private bool enableCoronaBillboard = true;
    [SerializeField] private bool enableLightSource = true;

    [Header("--- RIFERIMENTI INTERNI ---")]
    [SerializeField] private Renderer[] photosphereRenderers;
    [SerializeField] private Renderer prominenceRenderer;
    [SerializeField] private Renderer coronaRenderer;
    [SerializeField] private Light starLight;
    [SerializeField] private LODGroup lodGroup;

    // Cache proprietà Shader
    private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
    private static readonly int PropPhotosphereColor = Shader.PropertyToID("_PhotosphereColor");
    private static readonly int PropLimbColor = Shader.PropertyToID("_LimbColor");
    private static readonly int PropIntergranularColor = Shader.PropertyToID("_IntergranularColor");
    private static readonly int PropChromosphereColor = Shader.PropertyToID("_ChromosphereColor");
    private static readonly int PropGranulationScale = Shader.PropertyToID("_GranulationScale");
    private static readonly int PropBoilingSpeed = Shader.PropertyToID("_BoilingSpeed");
    private static readonly int PropDiffRotSpeed = Shader.PropertyToID("_DifferentialRotationSpeed");
    private static readonly int PropSunspotIntensity = Shader.PropertyToID("_SunspotIntensity");
    private static readonly int PropEmissionMultiplier = Shader.PropertyToID("_EmissionMultiplier");
    private static readonly int PropProximityDamping = Shader.PropertyToID("_ProximityExposureDamping");
    private static readonly int PropStarRadius = Shader.PropertyToID("_StarRadius");
    private static readonly int PropCloseUpDistance = Shader.PropertyToID("_CloseUpDistance");
    private static readonly int PropFarDistance = Shader.PropertyToID("_FarDistance");

    private static readonly int PropProminenceColor = Shader.PropertyToID("_ProminenceColor");
    private static readonly int PropCoreFlareColor = Shader.PropertyToID("_CoreFlareColor");
    private static readonly int PropProminenceIntensity = Shader.PropertyToID("_ProminenceIntensity");
    private static readonly int PropCameraFadeDistance = Shader.PropertyToID("_CameraFadeDistance");
    private static readonly int PropFarFadeDistance = Shader.PropertyToID("_FarFadeDistance");

    private static readonly int PropOverallIntensity = Shader.PropertyToID("_OverallIntensity");

    private float _initialCoronaIntensity = 1.0f;
    private SunHaloController _cachedHaloController;
    private Camera _cachedCamera;
    private float _lastAppliedScaleX = -1f;

    public StarSpectralType SpectralType
    {
        get => spectralType;
        set { spectralType = value; ApplySpectralType(spectralType); }
    }

    public MobilePerformancePreset PerformancePreset
    {
        get => performancePreset;
        set { performancePreset = value; ApplyPerformancePreset(performancePreset); }
    }

    public float StarRadius
    {
        get => starRadius;
        set { starRadius = value; ApplyAllMaterialProperties(); }
    }

    public float RotationSpeed { get => rotationSpeed; set => rotationSpeed = value; }

    public float BoilingSpeed
    {
        get => boilingSpeed;
        set { boilingSpeed = value; ApplyAllMaterialProperties(); }
    }

    public float SunspotActivity
    {
        get => sunspotActivity;
        set { sunspotActivity = value; ApplyAllMaterialProperties(); }
    }

    public float EmissionMultiplier
    {
        get => emissionMultiplier;
        set { emissionMultiplier = value; ApplyAllMaterialProperties(); }
    }

    private void Awake()
    {
        AutoFindReferences();
        CacheInitialSettings();
        ApplySpectralType(spectralType);
        ApplyPerformancePreset(performancePreset);
        ApplyAllMaterialProperties();
    }

    private void OnEnable()
    {
        AutoFindReferences();
        CacheInitialSettings();
        ApplySpectralType(spectralType);
        ApplyPerformancePreset(performancePreset);
        ApplyAllMaterialProperties();
    }

    private void CacheInitialSettings()
    {
        if (coronaRenderer != null)
        {
            _cachedHaloController = coronaRenderer.GetComponent<SunHaloController>();
            if (_cachedHaloController != null)
            {
                _initialCoronaIntensity = _cachedHaloController.overallIntensity;
            }
            else if (coronaRenderer.sharedMaterial != null && coronaRenderer.sharedMaterial.HasProperty(PropOverallIntensity))
            {
                _initialCoronaIntensity = coronaRenderer.sharedMaterial.GetFloat(PropOverallIntensity);
            }
        }
    }

    public void AutoFindReferences()
    {
        if (lodGroup == null) lodGroup = GetComponent<LODGroup>();

        // Cerca renderers della fotosfera
        var renderersList = new System.Collections.Generic.List<Renderer>();
        foreach (Transform child in transform)
        {
            if (child.name.StartsWith("Star_Photosphere", StringComparison.OrdinalIgnoreCase))
            {
                var r = child.GetComponent<Renderer>();
                if (r != null) renderersList.Add(r);
            }
            else if (child.name.Equals("Star_Prominences", StringComparison.OrdinalIgnoreCase))
            {
                prominenceRenderer = child.GetComponent<Renderer>();
            }
            else if (child.name.Equals("Star_Corona", StringComparison.OrdinalIgnoreCase) || child.name.Equals("Sun_Corona", StringComparison.OrdinalIgnoreCase))
            {
                coronaRenderer = child.GetComponent<Renderer>();
                _cachedHaloController = coronaRenderer != null ? coronaRenderer.GetComponent<SunHaloController>() : null;
            }
            else if (child.name.Contains("Light"))
            {
                starLight = child.GetComponent<Light>();
            }
        }

        if (renderersList.Count > 0)
        {
            photosphereRenderers = renderersList.ToArray();
        }
        else if (photosphereRenderers == null || photosphereRenderers.Length == 0)
        {
            var r = GetComponent<Renderer>();
            if (r != null) photosphereRenderers = new Renderer[] { r };
        }

        if (starLight == null)
        {
            starLight = GetComponentInChildren<Light>();
        }
    }

    private void Update()
    {
        // 1. Rotazione continua del corpo celeste
        if (Mathf.Abs(rotationSpeed) > 0.001f)
        {
            float dt = Application.isPlaying ? Time.deltaTime : 0.016f;
            transform.Rotate(Vector3.up, rotationSpeed * dt, Space.Self);
        }

        // 2. Sincronizzazione dinamica raggio e distanze solo se la scala effettiva e' variata
        // (evita che la sola rotazione faccia scattare ApplyAllMaterialProperties() a ogni frame)
        if (transform.hasChanged)
        {
            float currentScaleX = transform.lossyScale.x;
            if (!Mathf.Approximately(_lastAppliedScaleX, currentScaleX))
            {
                _lastAppliedScaleX = currentScaleX;
                ApplyAllMaterialProperties();
            }
            transform.hasChanged = false;
        }

        // 3. Adattamento dinamico distanza camera (fading corona e protuberanze)
        UpdateCameraProximity();
    }

    private void UpdateCameraProximity()
    {
        // Gli shader (Fotosfera, Corona e Protuberanze) gestiscono autonomamente
        // il fading continuo e graduale a ogni distanza tramite formule matematiche C1.
        // Qui gestiamo unicamente l'attivazione/disattivazione esplicita via Inspector.
        if (coronaRenderer != null)
        {
            if (!enableCoronaBillboard && coronaRenderer.gameObject.activeSelf)
            {
                coronaRenderer.gameObject.SetActive(false);
            }
            else if (enableCoronaBillboard && !coronaRenderer.gameObject.activeSelf)
            {
                coronaRenderer.gameObject.SetActive(true);
            }
        }

        if (prominenceRenderer != null)
        {
            if (!enableProminences && prominenceRenderer.gameObject.activeSelf)
            {
                prominenceRenderer.gameObject.SetActive(false);
            }
            else if (enableProminences && !prominenceRenderer.gameObject.activeSelf)
            {
                prominenceRenderer.gameObject.SetActive(true);
            }
        }
    }

    /// <summary>
    /// Sincronizza tutti i parametri fisici e dimensionali direttamente sui materiali URP
    /// preservando la piena compatibilità con URP SRP Batcher senza rotture da MaterialPropertyBlock.
    /// </summary>
    public void ApplyAllMaterialProperties()
    {
        float worldRadius = starRadius * transform.lossyScale.x;
        _lastAppliedScaleX = transform.lossyScale.x;

        if (photosphereRenderers != null)
        {
            for (int i = 0; i < photosphereRenderers.Length; i++)
            {
                var r = photosphereRenderers[i];
                if (r == null || r.sharedMaterial == null) continue;

                Material mat = r.sharedMaterial;
                mat.SetFloat(PropStarRadius, worldRadius);
                mat.SetFloat(PropCloseUpDistance, worldRadius * 8.0f);
                mat.SetFloat(PropFarDistance, worldRadius * 35.0f);
                mat.SetFloat(PropBoilingSpeed, boilingSpeed);
                mat.SetFloat(PropDiffRotSpeed, differentialRotationShear);
                mat.SetFloat(PropGranulationScale, granulationScale);
                mat.SetFloat(PropSunspotIntensity, sunspotActivity);
                mat.SetFloat(PropEmissionMultiplier, emissionMultiplier);
                mat.SetFloat(PropProximityDamping, proximityExposureDamping);
            }
        }

        if (prominenceRenderer != null && prominenceRenderer.sharedMaterial != null)
        {
            Material mat = prominenceRenderer.sharedMaterial;
            mat.SetFloat(PropStarRadius, worldRadius);
            mat.SetFloat(PropCameraFadeDistance, worldRadius * 0.08f);
            mat.SetFloat(PropFarFadeDistance, worldRadius * 60.0f);
        }

        if (coronaRenderer != null)
        {
            if (coronaRenderer.sharedMaterial != null)
            {
                Material mat = coronaRenderer.sharedMaterial;
                mat.SetFloat(PropStarRadius, worldRadius);
            }

            var haloCtrl = coronaRenderer.GetComponent<SunHaloController>();
            if (haloCtrl != null)
            {
                haloCtrl.haloSize = worldRadius * 28.0f;
                haloCtrl.ApplyDirectly();
            }
        }
    }

    private Camera GetActiveCamera()
    {
        if (_cachedCamera != null && _cachedCamera.isActiveAndEnabled) return _cachedCamera;

        if (Camera.main != null)
        {
            _cachedCamera = Camera.main;
            return _cachedCamera;
        }

        var cams = Camera.allCameras;
        if (cams.Length > 0)
        {
            _cachedCamera = cams[0];
            return _cachedCamera;
        }

        return null;
    }

    /// <summary>
    /// Applica i profili di colore e temperatura astrofisici corrispondenti alla classe spettrale.
    /// </summary>
    public void ApplySpectralType(StarSpectralType type)
    {
        spectralType = type;

        Color coreCol;
        Color photoCol;
        Color limbCol;
        Color intergranularCol;
        Color chromoCol;
        Color prominenceCol;
        Color lightCol;

        switch (type)
        {
            case StarSpectralType.YellowDwarf_G: // Tipo Sole (G2V - 5778K)
                coreCol = new Color(3.8f, 3.8f, 3.5f, 1f);
                photoCol = new Color(2.8f, 2.1f, 0.65f, 1f);
                limbCol = new Color(1.9f, 0.85f, 0.15f, 1f);
                intergranularCol = new Color(0.65f, 0.22f, 0.05f, 1f);
                chromoCol = new Color(3.5f, 1.1f, 0.35f, 1f);
                prominenceCol = new Color(3.6f, 0.75f, 0.25f, 1f);
                lightCol = new Color(1.0f, 0.96f, 0.88f, 1f);
                granulationScale = 36.0f;
                boilingSpeed = 0.45f;
                break;

            case StarSpectralType.RedGiant_M: // Gigante Rossa (M - 3500K)
                coreCol = new Color(3.2f, 1.4f, 0.5f, 1f);
                photoCol = new Color(2.4f, 0.65f, 0.12f, 1f);
                limbCol = new Color(1.5f, 0.25f, 0.05f, 1f);
                intergranularCol = new Color(0.40f, 0.05f, 0.02f, 1f);
                chromoCol = new Color(2.8f, 0.40f, 0.10f, 1f);
                prominenceCol = new Color(3.0f, 0.30f, 0.08f, 1f);
                lightCol = new Color(1.0f, 0.55f, 0.28f, 1f);
                granulationScale = 22.0f; // Celle convettive gigantesche
                boilingSpeed = 0.25f;    // Moto piu lento
                break;

            case StarSpectralType.BlueSupergiant_O: // Supergigante Blu (O/B - 30000K)
                coreCol = new Color(3.5f, 4.2f, 5.0f, 1f);
                photoCol = new Color(1.5f, 2.6f, 4.5f, 1f);
                limbCol = new Color(0.6f, 1.2f, 3.2f, 1f);
                intergranularCol = new Color(0.15f, 0.35f, 1.2f, 1f);
                chromoCol = new Color(2.2f, 3.2f, 4.8f, 1f);
                prominenceCol = new Color(1.8f, 2.8f, 4.5f, 1f);
                lightCol = new Color(0.82f, 0.90f, 1.0f, 1f);
                granulationScale = 45.0f;
                boilingSpeed = 0.75f;
                break;

            case StarSpectralType.WhiteDwarf_A: // Nana Bianca (A - 10000K)
                coreCol = new Color(4.2f, 4.2f, 4.5f, 1f);
                photoCol = new Color(3.0f, 3.2f, 3.6f, 1f);
                limbCol = new Color(1.6f, 1.8f, 2.4f, 1f);
                intergranularCol = new Color(0.5f, 0.6f, 0.9f, 1f);
                chromoCol = new Color(3.0f, 3.4f, 4.2f, 1f);
                prominenceCol = new Color(2.5f, 3.0f, 4.0f, 1f);
                lightCol = new Color(0.95f, 0.98f, 1.0f, 1f);
                granulationScale = 50.0f;
                boilingSpeed = 0.55f;
                break;

            case StarSpectralType.NeutronStar_Pulsar: // Magnetar / Pulsar (Ultra Relativistico)
                coreCol = new Color(4.5f, 2.5f, 4.8f, 1f);
                photoCol = new Color(2.8f, 1.2f, 3.8f, 1f);
                limbCol = new Color(1.6f, 0.5f, 2.8f, 1f);
                intergranularCol = new Color(0.4f, 0.1f, 0.8f, 1f);
                chromoCol = new Color(3.5f, 1.5f, 4.5f, 1f);
                prominenceCol = new Color(3.2f, 1.2f, 4.2f, 1f);
                lightCol = new Color(0.88f, 0.65f, 1.0f, 1f);
                granulationScale = 60.0f;
                boilingSpeed = 0.90f;
                break;

            case StarSpectralType.Custom:
            default:
                return;
        }

        // Applica alle istanze dei materiali
        if (photosphereRenderers != null)
        {
            for (int i = 0; i < photosphereRenderers.Length; i++)
            {
                var r = photosphereRenderers[i];
                if (r == null || r.sharedMaterial == null) continue;

                r.sharedMaterial.SetColor(PropCoreColor, coreCol);
                r.sharedMaterial.SetColor(PropPhotosphereColor, photoCol);
                r.sharedMaterial.SetColor(PropLimbColor, limbCol);
                r.sharedMaterial.SetColor(PropIntergranularColor, intergranularCol);
                r.sharedMaterial.SetColor(PropChromosphereColor, chromoCol);
                r.sharedMaterial.SetFloat(PropGranulationScale, granulationScale);
                r.sharedMaterial.SetFloat(PropBoilingSpeed, boilingSpeed);
            }
        }

        if (prominenceRenderer != null && prominenceRenderer.sharedMaterial != null)
        {
            prominenceRenderer.sharedMaterial.SetColor(PropProminenceColor, prominenceCol);
            prominenceRenderer.sharedMaterial.SetColor(PropCoreFlareColor, coreCol);
        }

        if (starLight != null && enableLightSource)
        {
            starLight.color = lightCol;
        }
    }

    /// <summary>
    /// Configura i preset prestazionali per il target hardware Mobile.
    /// </summary>
    public void ApplyPerformancePreset(MobilePerformancePreset preset)
    {
        performancePreset = preset;

        if (photosphereRenderers == null) return;

        for (int i = 0; i < photosphereRenderers.Length; i++)
        {
            var r = photosphereRenderers[i];
            if (r == null || r.sharedMaterial == null) continue;

            Material mat = r.sharedMaterial;

            switch (preset)
            {
                case MobilePerformancePreset.MobileLow:
                    mat.EnableKeyword("_MOBILE_LOW");
                    mat.DisableKeyword("_MOBILE_BALANCED");
                    mat.DisableKeyword("_MOBILE_HIGH");
                    mat.DisableKeyword("_SUNSPOTS_ON");
                    break;

                case MobilePerformancePreset.MobileBalanced:
                    mat.DisableKeyword("_MOBILE_LOW");
                    mat.EnableKeyword("_MOBILE_BALANCED");
                    mat.DisableKeyword("_MOBILE_HIGH");
                    mat.EnableKeyword("_SUNSPOTS_ON");
                    break;

                case MobilePerformancePreset.MobileHigh:
                    mat.DisableKeyword("_MOBILE_LOW");
                    mat.DisableKeyword("_MOBILE_BALANCED");
                    mat.EnableKeyword("_MOBILE_HIGH");
                    mat.EnableKeyword("_SUNSPOTS_ON");
                    break;
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoFindReferences();
        ApplySpectralType(spectralType);
        ApplyPerformancePreset(performancePreset);
        ApplyAllMaterialProperties();
    }
#endif
}
