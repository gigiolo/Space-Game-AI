using UnityEngine;

/// <summary>
/// Controller intuitivo posizionato direttamente sull'oggetto Sun_Corona (o Sun_Mesh).
/// Permette di regolare in tempo reale nell'Inspector (sia in Play Mode che in Edit Mode)
/// le dimensioni fisiche e l'intensita' luminosa dell'alone solare, dei raggi a 360°,
/// del fascio anamorfico orizzontale e dell'iconico effetto visivo a croce (Diffraction Cross Spikes).
/// Si sincronizza automaticamente con SolarExposureAdapter (se presente sulla SkySphere).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class SunHaloController : MonoBehaviour
{
    [Header("--- REGOLAZIONE DIMENSIONI ALONE ---")]
    [Tooltip("Dimensione (diametro) base dell'alone luminoso quando il Sole e' pienamente visibile. Regolabile in tempo reale!")]
    [Range(1f, 50f)]
    public float haloSize = 14f;

    [Header("--- REGOLAZIONE LUMINOSITA' E RAGGI ---")]
    [Tooltip("Luminosita' complessiva dell'alone (Overall Intensity - amplificatore principale di luce).")]
    [Range(0.1f, 10f)]
    public float overallIntensity = 0.93f;

    [Tooltip("Intensita' dell'alone circolare diffuso interno (Corona Halo Intensity).")]
    [Range(0f, 10f)]
    public float coronaIntensity = 0.7f;

    [Tooltip("Luminosita' dei raggi stellari a 360 gradi (Ray Intensity).")]
    [Range(0f, 10f)]
    public float rayIntensity = 1.3f;

    [Tooltip("Luminosita' dell'iconico effetto visivo a croce ottica (Diffraction Cross Spikes).")]
    [Range(0f, 10f)]
    public float crossIntensity = 3.6f;

    [Tooltip("Luminosita' del fascio luminoso orizzontale anamorfico (Streak Intensity).")]
    [Range(0f, 10f)]
    public float streakIntensity = 2.0f;

    [Tooltip("Tetto massimo di luminanza di sicurezza anti-whiteout (Max Output Luma Clamp).")]
    [Range(1f, 20f)]
    public float maxLumaClamp = 10.0f;

    [Header("--- FORMA CROCE DI DIFFRAZIONE ---")]
    [Tooltip("Angolo di rotazione della croce in gradi (0 = croce +, 45 = croce a X).")]
    [Range(0f, 90f)]
    public float crossAngle = 0f;

    [Tooltip("Sottigliezza e nitidezza dei bracci della croce (valori alti = raggi piu' sottili e affilati).")]
    [Range(10f, 80f)]
    public float crossSharpness = 21f;

    [Header("--- DINAMICA RAGGI ORBITA CAMERA ---")]
    [Tooltip("Sensibilita' di rotazione dei raggi rispetto alla posizione angolare orbitale della camera.")]
    [Range(0f, 3f)]
    public float cameraRayTrackRatio = 0.6f;

    [Tooltip("Dinamica di allungamento e accorciamento dei raggi obliqui durante il moto orbitale.")]
    [Range(0f, 0.5f)]
    public float rayLengthDynamics = 0.20f;

    [Tooltip("Velocita' di rotazione automatica continua a camera ferma (0 = completamente fermi per realismo ottico).")]
    [Range(0f, 0.1f)]
    public float idleRotationSpeed = 0.0f;

    [Header("--- RIFERIMENTO ADAPTER (OPZIONALE) ---")]
    [Tooltip("Riferimento a SolarExposureAdapter. Se vuoto, viene cercato automaticamente.")]
    [SerializeField] private SolarExposureAdapter exposureAdapter;

    private MeshRenderer _meshRenderer;
    private MaterialPropertyBlock _propBlock;
    private float _nextAdapterSearchTime = 0f;
    private bool _hasAppliedRuntime = false;

    private static readonly int OverallIntensityPropID = Shader.PropertyToID("_OverallIntensity");
    private static readonly int CoronaIntensityPropID = Shader.PropertyToID("_CoronaIntensity");
    private static readonly int RayIntensityPropID = Shader.PropertyToID("_RayIntensity");
    private static readonly int CrossIntensityPropID = Shader.PropertyToID("_CrossIntensity");
    private static readonly int StreakIntensityPropID = Shader.PropertyToID("_StreakIntensity");
    private static readonly int MaxOutputLumaPropID = Shader.PropertyToID("_MaxOutputLuma");
    private static readonly int CrossAnglePropID = Shader.PropertyToID("_CrossAngle");
    private static readonly int CrossSharpnessPropID = Shader.PropertyToID("_CrossSharpness");
    private static readonly int RayAngleOffsetPropID = Shader.PropertyToID("_RayAngleOffset");
    private static readonly int RayLengthDynamicsPropID = Shader.PropertyToID("_RayLengthDynamics");
    private static readonly int RotationSpeedPropID = Shader.PropertyToID("_RotationSpeed");

    private void Awake()
    {
        FindReferences();
        ApplyToAdapter();
        ApplyDirectly();
    }

    private void OnEnable()
    {
        FindReferences();
        ApplyToAdapter();
        ApplyDirectly();
    }

    private void Update()
    {
        // Se non c'e' l'adapter, evita ricerche e riapplicazioni inutili a ogni frame in Play Mode
        if (exposureAdapter == null)
        {
            if (Application.isPlaying)
            {
                if (Time.unscaledTime >= _nextAdapterSearchTime)
                {
                    _nextAdapterSearchTime = Time.unscaledTime + 1.0f;
                    FindReferences();
                }

                if (exposureAdapter == null && !_hasAppliedRuntime)
                {
                    ApplyDirectly();
                    _hasAppliedRuntime = true;
                }
            }
            else
            {
                FindReferences();
                if (exposureAdapter == null)
                {
                    ApplyDirectly();
                }
            }
        }
    }

    private void OnValidate()
    {
        haloSize = Mathf.Clamp(haloSize, 1f, 50f);
        overallIntensity = Mathf.Max(0f, overallIntensity);
        coronaIntensity = Mathf.Max(0f, coronaIntensity);
        rayIntensity = Mathf.Max(0f, rayIntensity);
        crossIntensity = Mathf.Max(0f, crossIntensity);
        streakIntensity = Mathf.Max(0f, streakIntensity);
        maxLumaClamp = Mathf.Clamp(maxLumaClamp, 1f, 20f);
        crossAngle = Mathf.Clamp(crossAngle, 0f, 90f);
        crossSharpness = Mathf.Clamp(crossSharpness, 10f, 80f);
        cameraRayTrackRatio = Mathf.Clamp(cameraRayTrackRatio, 0f, 3f);
        rayLengthDynamics = Mathf.Clamp(rayLengthDynamics, 0f, 0.5f);
        idleRotationSpeed = Mathf.Clamp(idleRotationSpeed, 0f, 0.1f);

        ApplyToAdapter();
        ApplyDirectly();
    }

    public void FindReferences()
    {
        if (_meshRenderer == null)
            _meshRenderer = GetComponent<MeshRenderer>();

        if (exposureAdapter == null)
        {
            var found = SolarExposureAdapter.Instance != null ? SolarExposureAdapter.Instance : Object.FindFirstObjectByType<SolarExposureAdapter>();
            if (found != null && (found.transform == transform || (found.transform != null && transform.IsChildOf(found.transform))))
            {
                exposureAdapter = found;
            }
        }
    }

    /// <summary>
    /// Sincronizza i parametri con SolarExposureAdapter in modo che la visibilita'
    /// in eclissi utilizzi le dimensioni e l'intensita' scelte.
    /// </summary>
    public void ApplyToAdapter()
    {
        if (exposureAdapter != null)
        {
            exposureAdapter.SyncFromHaloController(haloSize, overallIntensity, coronaIntensity, rayIntensity, crossIntensity, streakIntensity, maxLumaClamp, cameraRayTrackRatio, rayLengthDynamics, idleRotationSpeed);
        }
    }

    /// <summary>
    /// Sincronizza i campi di questo controller partendo da SolarExposureAdapter.
    /// </summary>
    public void SyncFromAdapter(float size, float overall, float corona, float rays, float cross, float streak, float maxLuma, float trackRatio = 0.6f, float lengthDyn = 0.2f, float idleSpeed = 0f)
    {
        haloSize = size;
        overallIntensity = overall;
        coronaIntensity = corona;
        rayIntensity = rays;
        crossIntensity = cross;
        streakIntensity = streak;
        maxLumaClamp = maxLuma;
        cameraRayTrackRatio = trackRatio;
        rayLengthDynamics = lengthDyn;
        idleRotationSpeed = idleSpeed;
    }

    /// <summary>
    /// Applica i valori direttamente al Transform e al Materiale/PropertyBlock.
    /// </summary>
    public void ApplyDirectly()
    {
        // Se c'e' l'adapter attivo a runtime, l'adapter gestisce la scala e il block tenendo conto dell'eclissi.
        if (exposureAdapter != null && Application.isPlaying)
            return;

        transform.localScale = new Vector3(haloSize, haloSize, haloSize);

        if (_meshRenderer == null)
            _meshRenderer = GetComponent<MeshRenderer>();

        if (_meshRenderer != null)
        {
            if (!_meshRenderer.enabled) _meshRenderer.enabled = true;

            float orbitAngle = 0f;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - transform.position;
                if (toCam.sqrMagnitude > 0.001f)
                {
                    orbitAngle = Mathf.Atan2(toCam.x, toCam.z) + Mathf.Asin(Mathf.Clamp(toCam.y / toCam.magnitude, -1f, 1f)) * 0.5f;
                }
            }
            float rayOffset = orbitAngle * cameraRayTrackRatio;

            if (Application.isPlaying)
            {
                if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
                _meshRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetFloat(OverallIntensityPropID, overallIntensity);
                _propBlock.SetFloat(CoronaIntensityPropID, coronaIntensity);
                _propBlock.SetFloat(RayIntensityPropID, rayIntensity);
                _propBlock.SetFloat(CrossIntensityPropID, crossIntensity);
                _propBlock.SetFloat(StreakIntensityPropID, streakIntensity);
                _propBlock.SetFloat(MaxOutputLumaPropID, maxLumaClamp);
                _propBlock.SetFloat(CrossAnglePropID, crossAngle);
                _propBlock.SetFloat(CrossSharpnessPropID, crossSharpness);
                _propBlock.SetFloat(RayAngleOffsetPropID, rayOffset);
                _propBlock.SetFloat(RayLengthDynamicsPropID, rayLengthDynamics);
                _propBlock.SetFloat(RotationSpeedPropID, idleRotationSpeed);
                _meshRenderer.SetPropertyBlock(_propBlock);
            }
            else
            {
                // In Edit Mode aggiorna direttamente il material asset per salvataggio permanente
                Material mat = _meshRenderer.sharedMaterial;
                if (mat != null)
                {
                    if (mat.HasProperty(OverallIntensityPropID)) mat.SetFloat(OverallIntensityPropID, overallIntensity);
                    if (mat.HasProperty(CoronaIntensityPropID)) mat.SetFloat(CoronaIntensityPropID, coronaIntensity);
                    if (mat.HasProperty(RayIntensityPropID)) mat.SetFloat(RayIntensityPropID, rayIntensity);
                    if (mat.HasProperty(CrossIntensityPropID)) mat.SetFloat(CrossIntensityPropID, crossIntensity);
                    if (mat.HasProperty(StreakIntensityPropID)) mat.SetFloat(StreakIntensityPropID, streakIntensity);
                    if (mat.HasProperty(MaxOutputLumaPropID)) mat.SetFloat(MaxOutputLumaPropID, maxLumaClamp);
                    if (mat.HasProperty(CrossAnglePropID)) mat.SetFloat(CrossAnglePropID, crossAngle);
                    if (mat.HasProperty(CrossSharpnessPropID)) mat.SetFloat(CrossSharpnessPropID, crossSharpness);
                    if (mat.HasProperty(RayAngleOffsetPropID)) mat.SetFloat(RayAngleOffsetPropID, rayOffset);
                    if (mat.HasProperty(RayLengthDynamicsPropID)) mat.SetFloat(RayLengthDynamicsPropID, rayLengthDynamics);
                    if (mat.HasProperty(RotationSpeedPropID)) mat.SetFloat(RotationSpeedPropID, idleRotationSpeed);
#if UNITY_EDITOR
                    UnityEditor.EditorUtility.SetDirty(mat);
#endif
                }
            }
        }
    }
}
