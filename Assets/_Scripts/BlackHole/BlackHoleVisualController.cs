using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controller visivo principale per il Buco Nero fotorealistico (Gargantua - stile Interstellar).
/// Gestisce la sincronizzazione in tempo reale di materiali, parametri fisici e relativistici,
/// shader raymarched e architettura ibrida modulare ottimizzata per smartphone e PC.
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public class BlackHoleVisualController : MonoBehaviour
{
    public enum RenderPreset
    {
        [Tooltip("Raymarching volumetrico relativistico completo (64 passi, lenti Einstein, Doppler, qualità cinema)")]
        Cinematic_Ultra,

        [Tooltip("Raymarching mobile ottimizzato (36 passi, bilanciato per smartphone 60 FPS)")]
        Balanced_Mobile,

        [Tooltip("Geometria modulare ibrida (Disco geometrico + Alone lensed + Orizzonte + Quad Einstein). Ultraleggero per dispositivi low-end.")]
        Hybrid_Modular
    }

    [Header("Preset di Rendering")]
    [SerializeField] private RenderPreset preset = RenderPreset.Cinematic_Ultra;

    [Tooltip("Se vero, garantisce e genera automaticamente le mesh procedurali ad alta risoluzione se non ancora presenti")]
    [SerializeField] private bool autoEnsureMeshes = true;

    [Header("Riferimenti Componenti Interni")]
    [Tooltip("Volume di contenimento per lo shader raymarched volumetrico")]
    [SerializeField] private GameObject raymarchedVolume;

    [Tooltip("Gruppo modulare geometrico (per modalità ibrida/mobile)")]
    [SerializeField] private GameObject modularGroup;

    [Tooltip("Sfera dell'orizzonte degli eventi")]
    [SerializeField] private MeshRenderer eventHorizonRenderer;

    [Tooltip("MeshRenderer del disco di accrescimento equatoriale")]
    [SerializeField] private MeshRenderer accretionDiskRenderer;

    [Tooltip("MeshRenderer dell'arco lensed superiore")]
    [SerializeField] private MeshRenderer upperHaloRenderer;

    [Tooltip("MeshRenderer dell'arco lensed inferiore")]
    [SerializeField] private MeshRenderer lowerHaloRenderer;

    [Tooltip("MeshRenderer del quad di lente gravitazionale di Einstein")]
    [SerializeField] private MeshRenderer einsteinLensRenderer;

    [Header("Parametri Fisici e Relativistici")]
    [Tooltip("Raggio dell'Orizzonte degli Eventi (Rs)")]
    [Range(0.5f, 3.0f)]
    [SerializeField] private float eventHorizonRadius = 1.0f;

    [Tooltip("Raggio interno del disco di accrescimento (ISCO: Innermost Stable Circular Orbit)")]
    [Range(1.1f, 5.0f)]
    [SerializeField] private float diskInnerRadius = 1.55f;

    [Tooltip("Raggio esterno del disco di accrescimento")]
    [Range(3.0f, 25.0f)]
    [SerializeField] private float diskOuterRadius = 12.0f;

    [Tooltip("Forza della deflessione gravitazionale dei fotoni")]
    [Range(0.5f, 3.5f)]
    [SerializeField] private float gravityDeflection = 1.5f;

    [Header("Dinamica del Plasma & Effetto Doppler")]
    [Tooltip("Velocità di rotazione differenziale Kepleriana del plasma")]
    [Range(-5.0f, 5.0f)]
    [SerializeField] private float rotationSpeed = 1.25f;

    [Tooltip("Fattore di Relativistic Doppler Beaming (rende il lato in avvicinamento molto più luminoso e caldo)")]
    [Range(0.0f, 2.5f)]
    [SerializeField] private float dopplerStrength = 1.35f;

    [Tooltip("Densità e complessità dei filamenti di plasma turbolento")]
    [Range(0.5f, 10.0f)]
    [SerializeField] private float turbulenceScale = 2.5f;

    [Header("Cromatica e Intensità Luminosa (HDR / Bloom)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color coreColor = new Color(3.0f, 2.7f, 2.2f, 1.0f);

    [ColorUsage(true, true)]
    [SerializeField] private Color midGoldenColor = new Color(2.2f, 1.15f, 0.25f, 1.0f);

    [ColorUsage(true, true)]
    [SerializeField] private Color outerOrangeColor = new Color(1.5f, 0.42f, 0.05f, 1.0f);

    [SerializeField] private Color dustLaneColor = new Color(0.05f, 0.02f, 0.01f, 1.0f);

    [Tooltip("Moltiplicatore globale di emissione HDR (innesca il bloom cinematografico URP)")]
    [Range(0.1f, 8.0f)]
    [SerializeField] private float emissionIntensity = 2.2f;

    [Tooltip("Luminosità dell'anello di fotoni estremo al bordo della silhouette")]
    [Range(0.0f, 10.0f)]
    [SerializeField] private float photonRingIntensity = 4.5f;

    [Tooltip("Intensità della distorsione dello spazio e delle stelle di sfondo")]
    [Range(0.0f, 3.0f)]
    [SerializeField] private float backgroundDistortion = 1.0f;

    [Tooltip("Sfumatura morbida al bordo del volume di contenimento sferico")]
    [Range(0.01f, 0.5f)]
    [SerializeField] private float edgeFeather = 0.12f;

    [HideInInspector] public Camera overrideCamera;

    // Shader Property IDs per prestazioni ottimali
    private static readonly int PropEventHorizonRadius = Shader.PropertyToID("_EventHorizonRadius");
    private static readonly int PropDiskInnerRadius = Shader.PropertyToID("_DiskInnerRadius");
    private static readonly int PropDiskOuterRadius = Shader.PropertyToID("_DiskOuterRadius");
    private static readonly int PropGravityDeflection = Shader.PropertyToID("_GravityDeflection");
    private static readonly int PropMaxRaySteps = Shader.PropertyToID("_MaxRaySteps");
    private static readonly int PropRotationSpeed = Shader.PropertyToID("_RotationSpeed");
    private static readonly int PropDopplerStrength = Shader.PropertyToID("_DopplerStrength");
    private static readonly int PropTurbulenceScale = Shader.PropertyToID("_TurbulenceScale");
    private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
    private static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
    private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
    private static readonly int PropDustColor = Shader.PropertyToID("_DustColor");
    private static readonly int PropEmissionIntensity = Shader.PropertyToID("_EmissionIntensity");
    private static readonly int PropEmissionBoost = Shader.PropertyToID("_EmissionBoost");
    private static readonly int PropPhotonRingIntensity = Shader.PropertyToID("_PhotonRingIntensity");
    private static readonly int PropBackgroundDistortion = Shader.PropertyToID("_BackgroundDistortion");
    private static readonly int PropEdgeFeather = Shader.PropertyToID("_EdgeFeather");
    private static readonly int PropVolumeScale = Shader.PropertyToID("_VolumeScale");
    private static readonly int PropCullMode = Shader.PropertyToID("_CullMode");
    private static readonly int PropInnerRadius = Shader.PropertyToID("_InnerRadius");
    private static readonly int PropOuterRadius = Shader.PropertyToID("_OuterRadius");

    private MaterialPropertyBlock _propBlock;
    private bool _countedActive = false;
    private bool _modularMeshesDirty = false;

    private static int _activeBlackHoleCount = 0;
    private static bool _hasSavedPipelineFlags = false;
    private static bool _savedDepthTex = false;
    private static bool _savedOpaqueTex = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticTracking()
    {
        _activeBlackHoleCount = 0;
        _hasSavedPipelineFlags = false;
        _savedDepthTex = false;
        _savedOpaqueTex = false;
    }

    public RenderPreset CurrentPreset => preset;

    /// <summary>
    /// Raggio del volume sferico virtuale che contiene comodamente l'intero disco di accrescimento e la lente gravitazionale.
    /// </summary>
    public float GetBoundingRadius() => Mathf.Max(diskOuterRadius + 2.5f, diskOuterRadius * 1.25f);

    private void OnEnable()
    {
        if (Application.isPlaying && !_countedActive)
        {
            _countedActive = true;
            _activeBlackHoleCount++;
            UpdatePipelineSceneTexturesForActiveBlackHoles();
        }
        EnsureComponentReferences();
        SyncMaterialProperties();
    }

    private void OnDisable()
    {
        if (Application.isPlaying && _countedActive)
        {
            _countedActive = false;
            _activeBlackHoleCount = Mathf.Max(0, _activeBlackHoleCount - 1);
            UpdatePipelineSceneTexturesForActiveBlackHoles();
        }
    }

    private static void UpdatePipelineSceneTexturesForActiveBlackHoles()
    {
        var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urpAsset == null) return;

        if (_activeBlackHoleCount > 0)
        {
            if (!_hasSavedPipelineFlags)
            {
                _savedDepthTex = urpAsset.supportsCameraDepthTexture;
                _savedOpaqueTex = urpAsset.supportsCameraOpaqueTexture;
                _hasSavedPipelineFlags = true;
            }
            urpAsset.supportsCameraDepthTexture = true;
            urpAsset.supportsCameraOpaqueTexture = true;
        }
        else if (_hasSavedPipelineFlags)
        {
            urpAsset.supportsCameraDepthTexture = _savedDepthTex;
            urpAsset.supportsCameraOpaqueTexture = _savedOpaqueTex;
            _hasSavedPipelineFlags = false;
        }
    }

    private void Awake()
    {
        if (Application.isPlaying && Application.isMobilePlatform && preset == RenderPreset.Cinematic_Ultra)
        {
            preset = RenderPreset.Balanced_Mobile;
        }
        EnsureComponentReferences();
        if (autoEnsureMeshes) EnsureProceduralMeshes();
        ApplyPreset(preset);
        SyncMaterialProperties();
    }

    private void Start()
    {
        if (Application.isPlaying && Application.isMobilePlatform && preset == RenderPreset.Cinematic_Ultra)
        {
            preset = RenderPreset.Balanced_Mobile;
        }
        EnsureComponentReferences();
        if (autoEnsureMeshes) EnsureProceduralMeshes();
        ApplyPreset(preset);
        SyncMaterialProperties();
    }

    private void Update()
    {
        // Nella modalità ibrida, allinea dinamicamente gli archi lensed alla telecamera e aggiorna le mesh se necessario
        if (preset == RenderPreset.Hybrid_Modular)
        {
            if (_modularMeshesDirty && autoEnsureMeshes)
            {
                _modularMeshesDirty = false;
                EnsureProceduralMeshes();
            }
            UpdateHybridHaloOrientation();
        }
    }

    private void OnValidate()
    {
        EnsureComponentReferences();
        if (preset == RenderPreset.Hybrid_Modular)
        {
            _modularMeshesDirty = true;
        }
        ApplyPreset(preset);
        SyncMaterialProperties();
    }

    /// <summary>
    /// Rileva e associa automaticamente la gerarchia interna del prefab.
    /// </summary>
    public void EnsureComponentReferences()
    {
        if (raymarchedVolume == null)
        {
            Transform t = transform.Find("BlackHole_Raymarched_Volume");
            if (t != null) raymarchedVolume = t.gameObject;
        }

        if (modularGroup == null)
        {
            Transform t = transform.Find("BlackHole_Modular_Group");
            if (t != null) modularGroup = t.gameObject;
        }

        if (modularGroup != null)
        {
            if (eventHorizonRenderer == null)
            {
                Transform t = modularGroup.transform.Find("EventHorizon_Core");
                if (t != null) eventHorizonRenderer = t.GetComponent<MeshRenderer>();
            }

            if (accretionDiskRenderer == null)
            {
                Transform t = modularGroup.transform.Find("AccretionDisk_Equatorial");
                if (t != null) accretionDiskRenderer = t.GetComponent<MeshRenderer>();
            }

            if (upperHaloRenderer == null)
            {
                Transform t = modularGroup.transform.Find("AccretionDisk_UpperHalo");
                if (t != null) upperHaloRenderer = t.GetComponent<MeshRenderer>();
            }

            if (lowerHaloRenderer == null)
            {
                Transform t = modularGroup.transform.Find("AccretionDisk_LowerHalo");
                if (t != null) lowerHaloRenderer = t.GetComponent<MeshRenderer>();
            }

            if (einsteinLensRenderer == null)
            {
                Transform t = modularGroup.transform.Find("Einstein_GravitationalLens");
                if (t != null) einsteinLensRenderer = t.GetComponent<MeshRenderer>();
            }
        }
    }

    /// <summary>
    /// Genera o ripristina al volo le mesh procedurali se risultano assenti o vuote.
    /// </summary>
    public void EnsureProceduralMeshes(bool forceRegenerate = false)
    {
        EnsureComponentReferences();

        // 1. Mesh Volume Raymarched (Icosphere Subdiv 3, Raggio 6.0)
        if (raymarchedVolume != null)
        {
            MeshFilter mf = raymarchedVolume.GetComponent<MeshFilter>();
            bool isPrimitive = mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Sphere") && !mf.sharedMesh.name.Contains("Subdiv");
            if (mf != null && (mf.sharedMesh == null || forceRegenerate || isPrimitive))
            {
                mf.sharedMesh = ProceduralSphereBuilder.CreateIcosphere(3, 6.0f, "BlackHole_BoundingVolume_Mesh");
            }
        }

        // 2. Mesh Orizzonte degli Eventi (Icosphere Subdiv 4, Raggio 1.0)
        if (eventHorizonRenderer != null)
        {
            MeshFilter mf = eventHorizonRenderer.GetComponent<MeshFilter>();
            if (mf != null && (mf.sharedMesh == null || forceRegenerate))
            {
                mf.sharedMesh = ProceduralSphereBuilder.CreateIcosphere(4, 1.0f, "BlackHole_Horizon_Mesh");
            }
        }

        // 3. Disco Equatoriale Anulare
        if (accretionDiskRenderer != null)
        {
            MeshFilter mf = accretionDiskRenderer.GetComponent<MeshFilter>();
            bool sizeMismatch = (preset == RenderPreset.Hybrid_Modular && mf != null && mf.sharedMesh != null && Mathf.Abs(mf.sharedMesh.bounds.extents.x - diskOuterRadius) > 0.25f);
            if (mf != null && (mf.sharedMesh == null || forceRegenerate || sizeMismatch))
            {
                mf.sharedMesh = ProceduralDiskBuilder.CreateAnnularDisk(diskInnerRadius, diskOuterRadius, 128, 16, "BlackHole_Disk_Mesh");
            }
        }

        // 4. Archi Lensed Superiore e Inferiore
        if (upperHaloRenderer != null)
        {
            MeshFilter mf = upperHaloRenderer.GetComponent<MeshFilter>();
            bool sizeMismatch = (preset == RenderPreset.Hybrid_Modular && mf != null && mf.sharedMesh != null && Mathf.Abs(mf.sharedMesh.bounds.extents.x - diskOuterRadius * 0.95f) > 0.25f);
            if (mf != null && (mf.sharedMesh == null || forceRegenerate || sizeMismatch))
            {
                mf.sharedMesh = ProceduralDiskBuilder.CreateCurvedLensedHalo(diskInnerRadius * 0.9f, diskOuterRadius * 0.95f, 96, 12, true, "BlackHole_UpperHalo_Mesh");
            }
        }

        if (lowerHaloRenderer != null)
        {
            MeshFilter mf = lowerHaloRenderer.GetComponent<MeshFilter>();
            bool sizeMismatch = (preset == RenderPreset.Hybrid_Modular && mf != null && mf.sharedMesh != null && Mathf.Abs(mf.sharedMesh.bounds.extents.x - diskOuterRadius * 0.95f) > 0.25f);
            if (mf != null && (mf.sharedMesh == null || forceRegenerate || sizeMismatch))
            {
                mf.sharedMesh = ProceduralDiskBuilder.CreateCurvedLensedHalo(diskInnerRadius * 0.9f, diskOuterRadius * 0.95f, 96, 12, false, "BlackHole_LowerHalo_Mesh");
            }
        }
    }

    /// <summary>
    /// Imposta e attiva il preset di rendering selezionato.
    /// </summary>
    public void ApplyPreset(RenderPreset newPreset)
    {
        preset = newPreset;
        EnsureComponentReferences();

        bool isRaymarched = (preset == RenderPreset.Cinematic_Ultra || preset == RenderPreset.Balanced_Mobile);

        if (raymarchedVolume != null)
        {
            raymarchedVolume.SetActive(isRaymarched);
        }

        if (modularGroup != null)
        {
            modularGroup.SetActive(!isRaymarched);
        }

        SyncMaterialProperties();
    }

    [ContextMenu("Passa a Cinematic Raymarched (Interstellar)")]
    public void SwitchToCinematicUltra()
    {
        ApplyPreset(RenderPreset.Cinematic_Ultra);
    }

    [ContextMenu("Passa a Balanced Mobile")]
    public void SwitchToBalancedMobile()
    {
        ApplyPreset(RenderPreset.Balanced_Mobile);
    }

    [ContextMenu("Passa a Hybrid Modular")]
    public void SwitchToHybridModular()
    {
        ApplyPreset(RenderPreset.Hybrid_Modular);
    }

    /// <summary>
    /// Sincronizza tutti i parametri fisici e cromatici sugli shader attivi.
    /// </summary>
    [ContextMenu("Sincronizza Proprietà Materiali")]
    public void SyncMaterialProperties()
    {
        EnsureComponentReferences();
        if (_propBlock == null) _propBlock = new MaterialPropertyBlock();

        float steps = (preset == RenderPreset.Cinematic_Ultra) ? 64f : 36f;
        float boundingRadius = GetBoundingRadius();

        // 1. Sincronizzazione Volume Raymarched (scala dinamicamente il bounding volume per evitare ogni taglio del disco)
        if (raymarchedVolume != null)
        {
            float meshBaseRadius = 6.0f;
            MeshFilter volMf = raymarchedVolume.GetComponent<MeshFilter>();
            if (volMf != null && volMf.sharedMesh != null)
            {
                Vector3 ext = volMf.sharedMesh.bounds.extents;
                float maxExt = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
                if (maxExt > 0.1f) meshBaseRadius = maxExt;
            }

            float volumeScale = (boundingRadius * 1.08f) / meshBaseRadius;
            raymarchedVolume.transform.localScale = Vector3.one * volumeScale;

            Vector3 lossy = raymarchedVolume.transform.lossyScale;
            bool isNegativelyScaled = (lossy.x * lossy.y * lossy.z) < 0f;
            float cullMode = isNegativelyScaled ? (float)CullMode.Back : (float)CullMode.Front;

            MeshRenderer mr = raymarchedVolume.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.GetPropertyBlock(_propBlock);
                _propBlock.SetFloat(PropEventHorizonRadius, eventHorizonRadius);
                _propBlock.SetFloat(PropDiskInnerRadius, diskInnerRadius);
                _propBlock.SetFloat(PropDiskOuterRadius, diskOuterRadius);
                _propBlock.SetFloat(PropGravityDeflection, gravityDeflection);
                _propBlock.SetFloat(PropMaxRaySteps, steps);
                _propBlock.SetFloat(PropVolumeScale, volumeScale);
                _propBlock.SetFloat(PropCullMode, cullMode);
                _propBlock.SetFloat(PropRotationSpeed, rotationSpeed);
                _propBlock.SetFloat(PropDopplerStrength, dopplerStrength);
                _propBlock.SetFloat(PropTurbulenceScale, turbulenceScale);
                _propBlock.SetColor(PropCoreColor, coreColor);
                _propBlock.SetColor(PropMidColor, midGoldenColor);
                _propBlock.SetColor(PropOuterColor, outerOrangeColor);
                _propBlock.SetColor(PropDustColor, dustLaneColor);
                _propBlock.SetFloat(PropEmissionIntensity, emissionIntensity);
                _propBlock.SetFloat(PropPhotonRingIntensity, photonRingIntensity);
                _propBlock.SetFloat(PropBackgroundDistortion, backgroundDistortion);
                _propBlock.SetFloat(PropEdgeFeather, edgeFeather);
                mr.SetPropertyBlock(_propBlock);
            }
        }

        // 2. Sincronizzazione Mesh Disco Equatoriale Modulare
        if (accretionDiskRenderer != null)
        {
            accretionDiskRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetFloat(PropInnerRadius, diskInnerRadius);
            _propBlock.SetFloat(PropOuterRadius, diskOuterRadius);
            _propBlock.SetFloat(PropDiskInnerRadius, diskInnerRadius);
            _propBlock.SetFloat(PropDiskOuterRadius, diskOuterRadius);
            _propBlock.SetFloat(PropRotationSpeed, rotationSpeed);
            _propBlock.SetFloat(PropDopplerStrength, dopplerStrength);
            _propBlock.SetFloat(PropTurbulenceScale, turbulenceScale);
            _propBlock.SetColor(PropCoreColor, coreColor);
            _propBlock.SetColor(PropMidColor, midGoldenColor);
            _propBlock.SetColor(PropOuterColor, outerOrangeColor);
            _propBlock.SetColor(PropDustColor, dustLaneColor);
            _propBlock.SetFloat(PropEmissionBoost, emissionIntensity);
            accretionDiskRenderer.SetPropertyBlock(_propBlock);
        }

        // 3. Sincronizzazione Archi Lensed Modulari
        UpdateHaloProperties(upperHaloRenderer);
        UpdateHaloProperties(lowerHaloRenderer);

        // 4. Sincronizzazione Orizzonte degli Eventi e Lente Einstein
        if (eventHorizonRenderer != null)
        {
            eventHorizonRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(Shader.PropertyToID("_PhotonRingColor"), coreColor);
            _propBlock.SetFloat(PropPhotonRingIntensity, photonRingIntensity);
            eventHorizonRenderer.SetPropertyBlock(_propBlock);
        }

        if (einsteinLensRenderer != null)
        {
            float lensDiameter = boundingRadius * 2.2f;
            einsteinLensRenderer.transform.localScale = new Vector3(lensDiameter, lensDiameter, 1f);
        }
    }

    private void UpdateHaloProperties(MeshRenderer haloRenderer)
    {
        if (haloRenderer == null) return;
        haloRenderer.GetPropertyBlock(_propBlock);
        _propBlock.SetFloat(PropInnerRadius, diskInnerRadius * 0.95f);
        _propBlock.SetFloat(PropOuterRadius, diskOuterRadius * 0.95f);
        _propBlock.SetFloat(PropDiskInnerRadius, diskInnerRadius * 0.95f);
        _propBlock.SetFloat(PropDiskOuterRadius, diskOuterRadius * 0.95f);
        _propBlock.SetFloat(PropRotationSpeed, rotationSpeed);
        _propBlock.SetFloat(PropDopplerStrength, dopplerStrength);
        _propBlock.SetFloat(PropTurbulenceScale, turbulenceScale);
        _propBlock.SetColor(PropCoreColor, coreColor);
        _propBlock.SetColor(PropMidColor, midGoldenColor);
        _propBlock.SetColor(PropOuterColor, outerOrangeColor);
        _propBlock.SetColor(PropDustColor, dustLaneColor);
        _propBlock.SetFloat(PropEmissionBoost, emissionIntensity);
        haloRenderer.SetPropertyBlock(_propBlock);
    }

    private void UpdateHybridHaloOrientation()
    {
        Camera cam = overrideCamera != null ? overrideCamera : Camera.main;
#if UNITY_EDITOR
        if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
        {
            cam = UnityEditor.SceneView.lastActiveSceneView.camera;
        }
#endif
        if (cam == null) cam = Camera.current;
        if (cam == null) return;

        Vector3 toCam = cam.transform.position - transform.position;
        if (toCam.sqrMagnitude < 0.001f) return;

        // Proietta la direzione della camera sul piano equatoriale locale XZ
        Vector3 localToCam = transform.InverseTransformDirection(toCam.normalized);
        Vector3 planarDir = new Vector3(localToCam.x, 0f, localToCam.z);
        if (planarDir.sqrMagnitude > 0.0001f)
        {
            planarDir.Normalize();
            float targetAngle = Mathf.Atan2(planarDir.x, planarDir.z) * Mathf.Rad2Deg;

            if (upperHaloRenderer != null)
            {
                upperHaloRenderer.transform.localRotation = Quaternion.Euler(0f, targetAngle, 0f);
            }
            if (lowerHaloRenderer != null)
            {
                lowerHaloRenderer.transform.localRotation = Quaternion.Euler(0f, targetAngle, 0f);
            }
        }
    }

    /// <summary>
    /// API di animazione/interazione per attivare un'onda gravitazionale o impulso di accrescimento.
    /// </summary>
    public void TriggerAccretionPulse(float intensityMultiplier = 2.0f)
    {
        emissionIntensity *= intensityMultiplier;
        SyncMaterialProperties();
    }
}
