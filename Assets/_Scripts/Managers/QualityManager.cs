using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Gestore centralizzato dei livelli di qualità grafica (High / Low Quality) per ottimizzare
/// le prestazioni sia su dispositivi top di gamma sia su dispositivi medio-bassi (es. tablet).
/// </summary>
public class QualityManager : MonoBehaviour
{
    public static QualityManager Instance { get; private set; }

    public const string PREF_LOW_QUALITY = "Setting_LowQuality";

    public static event System.Action<bool> OnQualityChanged;

    [Header("Profili URP (Opzionali)")]
    [Tooltip("Se assegnati, il manager scambierà direttamente gli asset di rendering URP.")]
    [SerializeField] private RenderPipelineAsset highQualityRPAsset;
    [SerializeField] private RenderPipelineAsset lowQualityRPAsset;

    [Header("Framerate Target & 120Hz Dinamico")]
    [Tooltip("Target framerate base per modalità Alta fedeltà (60 fps a scena ferma per preservare batteria e temperature).")]
    public int targetFPSHigh = 60;
    [Tooltip("Target framerate per modalità Bassa qualità (30 fps per evitare thermal throttling e scatti sui tablet).")]
    public int targetFPSLow = 30;
    [Tooltip("Se attivo su mobile (>= 90Hz), sale automaticamente a 90/120 Hz durante input, movimento camera e transizioni, tornando a 60 Hz a riposo.")]
    public bool enableDynamicHighRefresh = true;
    [Tooltip("Framerate massimo consentito durante i picchi interattivi sui pannelli ad alta frequenza (90/120 Hz).")]
    public int maxDynamicFPSHigh = 120;
    [Tooltip("Secondi di mantenimento a 120 Hz dopo l'ultimo tocco o movimento camera prima di tornare a 60 Hz.")]
    public float dynamicBoostHoldSeconds = 1.5f;
    [Tooltip("Disattiva MSAA in HDR sui dispositivi >60Hz per evitare surriscaldamento durante i picchi a 120 Hz.")]
    public bool disableMsaaOnDynamicHighRefresh = true;

    [Header("Risoluzione 3D (Render Scale)")]
    [Tooltip("Scala di rendering a piena qualità (1.0 = massima nitidezza nativa).")]
    public float renderScaleHigh = 1.0f;
    [Tooltip("Scala di rendering ridotta in Low Quality (0.55 = dimezza i pixel calcolati, visibilmente più morbido per la GPU).")]
    public float renderScaleLow = 0.55f;

    [Header("Post-Processing & Bloom")]
    [Tooltip("In Low Quality disattiva il Bloom e gli effetti di post-processing pesanti.")]
    public bool disablePostProcessingOnLow = true;

    [Header("Ombre & Anti-Aliasing")]
    public float shadowDistanceHigh = 6.0f;
    public float shadowDistanceLow = 0f;
    public int msaaHigh = 2;
    public int msaaLow = 1;

    [Header("Dettaglio Texture (Mipmap Limit)")]
    [Tooltip("0 = Piena risoluzione, 1 = Risoluzione dimezzata per risparmiare memoria GPU e banda.")]
    public int textureMipmapHigh = 0;
    public int textureMipmapLow = 1;

    [Header("Refresh Economia UI")]
    public float uiRefreshRateHigh = 0.10f;
    public float uiRefreshRateLow = 0.18f;

    private static int _dynamicBaseFPS = 60;
    private static int _dynamicBoostFPS = 60;
    private static int _currentAppliedFPS = -1;
    private static float _boostUntilTime = 0f;
    private static bool _isDynamicModeActive = false;

#if !(UNITY_STANDALONE || UNITY_EDITOR)
    private Camera _cachedMainCamera;
    private Vector3 _lastMainCamPos;
    private Quaternion _lastMainCamRot;
    private bool _hasMainCamSample = false;
    private Vector3 _lastHoloCamPos;
    private Quaternion _lastHoloCamRot;
    private bool _hasHoloCamSample = false;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
        _dynamicBaseFPS = 60;
        _dynamicBoostFPS = 60;
        _currentAppliedFPS = -1;
        _boostUntilTime = 0f;
        _isDynamicModeActive = false;
    }

    public static bool IsLowQuality => PlayerPrefs.GetInt(PREF_LOW_QUALITY, 0) == 1;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent == null)
        {
            DontDestroyOnLoad(gameObject);
        }

        SceneManager.sceneLoaded -= OnStaticSceneLoaded;
        SceneManager.sceneLoaded += OnStaticSceneLoaded;

        // Applica le impostazioni salvate all'avvio
        ApplyQuality(IsLowQuality);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private static void OnStaticSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null)
        {
#if !(UNITY_STANDALONE || UNITY_EDITOR)
            Instance._cachedMainCamera = null;
            Instance._hasMainCamSample = false;
            Instance._hasHoloCamSample = false;
#endif
            Instance.ApplyQuality(IsLowQuality);
        }
        else
        {
            ApplyQualitySettings(IsLowQuality);
        }

        RequestHighRefreshBoost(1.5f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitializeQualityOnBoot()
    {
        SceneManager.sceneLoaded -= OnStaticSceneLoaded;
        SceneManager.sceneLoaded += OnStaticSceneLoaded;
        ApplyQualitySettings(IsLowQuality);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureRuntimeInstance()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("QualityManager_Runtime");
            DontDestroyOnLoad(go);
            go.AddComponent<QualityManager>();
        }
    }

    /// <summary>
    /// Richiede un boost temporaneo al refresh massimo (es. 120 Hz) durante animazioni o transizioni.
    /// </summary>
    public static void RequestHighRefreshBoost(float durationSeconds = 1.5f)
    {
        if (!_isDynamicModeActive || _dynamicBoostFPS <= _dynamicBaseFPS) return;

        float targetUntil = Time.unscaledTime + Mathf.Max(0.1f, durationSeconds);
        if (targetUntil > _boostUntilTime)
        {
            _boostUntilTime = targetUntil;
        }

        if (_currentAppliedFPS != _dynamicBoostFPS)
        {
            _currentAppliedFPS = _dynamicBoostFPS;
            Application.targetFrameRate = _dynamicBoostFPS;
        }
    }

    private void Update()
    {
        if (!_isDynamicModeActive || IsLowQuality || _dynamicBoostFPS <= _dynamicBaseFPS)
        {
            return;
        }

#if UNITY_STANDALONE || UNITY_EDITOR
        return;
#else
        float now = Time.unscaledTime;
        float dt = Mathf.Max(0.001f, Time.unscaledDeltaTime);
        bool shouldBoost = false;

        // 1. Input attivo touch / mouse / rotellina
        if (Input.touchCount > 0 || Input.GetMouseButton(0) || Input.GetMouseButton(1) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.001f)
        {
            shouldBoost = true;
        }

        // 2. Movimento o inerzia della camera orbitale planetaria
        if (!shouldBoost && PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsMovingOrAnimating)
        {
            shouldBoost = true;
        }

        // 3. Movimento attivo sulla Mappa Olografica 3D (esclude la rotazione zen lentissima a riposo)
        if (!shouldBoost && HolographicMap3DController.Instance != null)
        {
            Camera holoCam = HolographicMap3DController.Instance.HoloCamera;
            if (holoCam != null && holoCam.enabled)
            {
                Transform ht = holoCam.transform;
                Vector3 pos = ht.position;
                Quaternion rot = ht.rotation;
                if (_hasHoloCamSample)
                {
                    float angularSpeed = Quaternion.Angle(_lastHoloCamRot, rot) / dt;
                    float linearSpeedSq = (pos - _lastHoloCamPos).sqrMagnitude / (dt * dt);
                    if (angularSpeed > 3.5f || linearSpeedSq > 0.01f)
                    {
                        shouldBoost = true;
                    }
                }
                _lastHoloCamPos = pos;
                _lastHoloCamRot = rot;
                _hasHoloCamSample = true;
            }
            else
            {
                _hasHoloCamSample = false;
            }
        }

        // 4. Fallback generico su movimenti della Main Camera (cinematiche, zoom o landing)
        if (!shouldBoost)
        {
            if (_cachedMainCamera == null || !_cachedMainCamera.isActiveAndEnabled)
            {
                _cachedMainCamera = Camera.main;
                _hasMainCamSample = false;
            }

            if (_cachedMainCamera != null)
            {
                Transform mt = _cachedMainCamera.transform;
                Vector3 pos = mt.position;
                Quaternion rot = mt.rotation;
                if (_hasMainCamSample)
                {
                    float angularSpeed = Quaternion.Angle(_lastMainCamRot, rot) / dt;
                    float linearSpeedSq = (pos - _lastMainCamPos).sqrMagnitude / (dt * dt);
                    if (angularSpeed > 2.0f || linearSpeedSq > 0.002f)
                    {
                        shouldBoost = true;
                    }
                }
                _lastMainCamPos = pos;
                _lastMainCamRot = rot;
                _hasMainCamSample = true;
            }
        }

        if (shouldBoost)
        {
            float holdUntil = now + Mathf.Max(0.25f, dynamicBoostHoldSeconds);
            if (holdUntil > _boostUntilTime)
            {
                _boostUntilTime = holdUntil;
            }
        }

        int desiredFPS = (now < _boostUntilTime) ? _dynamicBoostFPS : _dynamicBaseFPS;
        if (desiredFPS != _currentAppliedFPS)
        {
            _currentAppliedFPS = desiredFPS;
            Application.targetFrameRate = desiredFPS;
        }
#endif
    }

    /// <summary>
    /// Attiva o disattiva il profilo Low Quality e persiste la scelta in PlayerPrefs.
    /// </summary>
    public void SetLowQuality(bool isLow)
    {
        PlayerPrefs.SetInt(PREF_LOW_QUALITY, isLow ? 1 : 0);
        PlayerPrefs.Save();
        ApplyQuality(isLow);
    }

    /// <summary>
    /// Metodo statico richiamabile da qualunque script senza richiedere il riferimento a Instance.
    /// </summary>
    public static void ApplyQualitySettings(bool isLow)
    {
        PlayerPrefs.SetInt(PREF_LOW_QUALITY, isLow ? 1 : 0);
        PlayerPrefs.Save();

        if (Instance != null)
        {
            Instance.ApplyQuality(isLow);
        }
        else
        {
            PerformDirectQualityTuning(
                isLow, 
                60, 30, 
                true, 120, 1.5f, true,
                1.0f, 0.55f, 
                6.0f, 0f, 
                2, 1, 
                0, 1, 
                true, 
                0.10f, 0.18f, 
                null, null
            );
        }
    }

    /// <summary>
    /// Ricarica e applica lo stato di qualità attuale memorizzato nelle preferenze.
    /// </summary>
    public static void ApplyCurrentSettings()
    {
        ApplyQualitySettings(IsLowQuality);
    }

    private void ApplyQuality(bool isLow)
    {
        PerformDirectQualityTuning(
            isLow, 
            targetFPSHigh, targetFPSLow, 
            enableDynamicHighRefresh, maxDynamicFPSHigh, dynamicBoostHoldSeconds, disableMsaaOnDynamicHighRefresh,
            renderScaleHigh, renderScaleLow, 
            shadowDistanceHigh, shadowDistanceLow, 
            msaaHigh, msaaLow, 
            textureMipmapHigh, textureMipmapLow, 
            disablePostProcessingOnLow, 
            uiRefreshRateHigh, uiRefreshRateLow, 
            highQualityRPAsset, lowQualityRPAsset
        );

        OnQualityChanged?.Invoke(isLow);
    }

    private static void PerformDirectQualityTuning(
        bool isLow,
        int fpsHigh, int fpsLow,
        bool dynamicHighRefresh, int maxDynamicFPS, float boostHoldSeconds, bool disableMsaaOnDynamic,
        float scaleHigh, float scaleLow,
        float shadowHigh, float shadowLow,
        int msaaH, int msaaL,
        int mipmapH, int mipmapL,
        bool disablePostProcess,
        float uiRateHigh, float uiRateLow,
        RenderPipelineAsset highAsset, RenderPipelineAsset lowAsset)
    {
        // 1. VSync e Framerate Target (con 120Hz Dinamico su dispositivi >= 90Hz)
        int targetFPS;
        bool isDynamic120Capable = false;

        if (isLow)
        {
            _isDynamicModeActive = false;
            _dynamicBaseFPS = fpsLow;
            _dynamicBoostFPS = fpsLow;
            QualitySettings.vSyncCount = 0;
            targetFPS = fpsLow; // 30 FPS fisso per risparmiare batteria e alleggerire CPU/GPU
            _currentAppliedFPS = targetFPS;
            Application.targetFrameRate = targetFPS;
        }
        else
        {
#if UNITY_STANDALONE || UNITY_EDITOR
            // Su PC/Editor abilitiamo il V-Sync hardware nativo (agganciato a 60Hz, 120Hz, 144Hz, ecc.)
            // per azzerare micro-scatti e tearing causati dai timer software a bassa risoluzione di Windows
            _isDynamicModeActive = false;
            QualitySettings.vSyncCount = 1;
            targetFPS = -1; // Delega la cadenza dei frame direttamente al clock hardware del display
            _currentAppliedFPS = targetFPS;
            Application.targetFrameRate = targetFPS;
#else
            // Su Mobile (Android/iOS) rileviamo il refresh rate nativo del display (60Hz, 90Hz, 120Hz)
            QualitySettings.vSyncCount = 0;
            double detectedRefresh = 60.0;
            if (Screen.currentResolution.refreshRateRatio.value > 0)
            {
                detectedRefresh = Screen.currentResolution.refreshRateRatio.value;
            }
            int nativeRefresh = Mathf.RoundToInt((float)detectedRefresh);

            _dynamicBaseFPS = Mathf.Clamp(fpsHigh, 30, 60);
            int maxCap = Mathf.Clamp(maxDynamicFPS, _dynamicBaseFPS, 120);
            int detectedBoostFPS = Mathf.Clamp(nativeRefresh, _dynamicBaseFPS, maxCap);

            isDynamic120Capable = dynamicHighRefresh && (detectedBoostFPS >= 85);
            _isDynamicModeActive = isDynamic120Capable;
            _dynamicBoostFPS = isDynamic120Capable ? detectedBoostFPS : _dynamicBaseFPS;

            // Parte con boost breve all'avvio/cambio scena se 120Hz dinamico e' disponibile, poi scende a 60 FPS a riposo
            if (isDynamic120Capable)
            {
                float initialUntil = Time.unscaledTime + Mathf.Max(0.25f, boostHoldSeconds);
                if (initialUntil > _boostUntilTime) _boostUntilTime = initialUntil;
                targetFPS = (Time.unscaledTime < _boostUntilTime) ? _dynamicBoostFPS : _dynamicBaseFPS;
            }
            else
            {
                targetFPS = _dynamicBaseFPS;
            }

            _currentAppliedFPS = targetFPS;
            Application.targetFrameRate = targetFPS;
#endif
        }

        // 2. Texture Mipmap Limit (dimezza la risoluzione delle texture in memoria su Low)
        QualitySettings.globalTextureMipmapLimit = isLow ? mipmapL : mipmapH;

        // 3. Eventuale scambio del Render Pipeline Asset URP
        if (isLow && lowAsset != null)
        {
            QualitySettings.renderPipeline = lowAsset;
        }
        else if (!isLow && highAsset != null)
        {
            QualitySettings.renderPipeline = highAsset;
        }

        // 4. Modifica a runtime dell'asset URP corrente (Render Scale, MSAA, Ombre)
        float effectiveRenderScale = ResolveEffectiveRenderScale(isLow, scaleHigh, scaleLow);
        int effectiveMsaa = isLow ? msaaL : ((isDynamic120Capable && disableMsaaOnDynamic) ? 1 : msaaH);
        UniversalRenderPipelineAsset urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urpAsset != null)
        {
            urpAsset.renderScale = effectiveRenderScale;
            urpAsset.msaaSampleCount = effectiveMsaa;
            urpAsset.shadowDistance = isLow ? shadowLow : shadowHigh;
        }

        // 5. Gestione Post-Processing & Bloom sulle Camera e sui Volume di scena
        TuneCamerasAndPostProcessing(isLow, disablePostProcess);

        // 6. Risoluzione massima schermo su dispositivi Android per evitare 2K/2.5K sui tablet
#if UNITY_ANDROID && !UNITY_EDITOR
        if (isLow)
        {
            int maxScreenHeight = 720;
            if (Screen.currentResolution.height > maxScreenHeight)
            {
                float aspect = (float)Screen.currentResolution.width / Screen.currentResolution.height;
                int targetWidth = Mathf.RoundToInt(maxScreenHeight * aspect);
                Screen.SetResolution(targetWidth, maxScreenHeight, true);
            }
        }
#endif

        // 7. Adattamento frequenza refresh UI in GameManager per ridurre GC e CPU load
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetUIRefreshRate(isLow ? uiRateLow : uiRateHigh);
        }

        Debug.Log($"[QualityManager] Profilo applicato: {(isLow ? $"LOW QUALITY ({targetFPS} FPS, RenderScale {effectiveRenderScale:F2}, MSAA {effectiveMsaa}, Bloom OFF/Ridotto, Mipmap 1)" : $"HIGH QUALITY ({(isDynamic120Capable ? $"DYNAMIC {_dynamicBaseFPS}<->{_dynamicBoostFPS} FPS" : $"Target: {targetFPS} FPS")}, VSync: {QualitySettings.vSyncCount}, RenderScale {effectiveRenderScale:F2}, MSAA {effectiveMsaa}, Bloom ON, Mipmap 0)")}");
    }

    private static float ResolveEffectiveRenderScale(bool isLow, float scaleHigh, float scaleLow)
    {
        if (isLow) return scaleLow;

#if !UNITY_STANDALONE && !UNITY_EDITOR
        int minScreenDim = Mathf.Min(Screen.width, Screen.height);
        int maxScreenDim = Mathf.Max(Screen.width, Screen.height);

        // Su schermi WQHD+ (es. Galaxy S23 Ultra 3088x1440) scala la sola scena 3D a ~1080p
        // mantenendo la UI alla risoluzione nativa nitida.
        if (minScreenDim > 1200 || maxScreenDim > 2600)
        {
            return Mathf.Min(scaleHigh, 0.75f);
        }

        // Su schermi FHD+ (es. 2316x1080) riduce leggermente il fill-rate 3D con impatto visivo minimo.
        if (minScreenDim > 900)
        {
            return Mathf.Min(scaleHigh, 0.85f);
        }
#endif
        return scaleHigh;
    }

    private static void TuneCamerasAndPostProcessing(bool isLow, bool disablePostProcess)
    {
        // Regola tutte le telecamere attive
        Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        foreach (var cam in cameras)
        {
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                // Se disattivato, spegne completamente il pass di post-processing sulla camera
                camData.renderPostProcessing = !(isLow && disablePostProcess);
            }
        }

        // Regola i Volume per spegnere o ridurre il Bloom
        Volume[] volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
        foreach (var vol in volumes)
        {
            if (vol != null && vol.profile != null)
            {
                if (vol.profile.TryGet<Bloom>(out var bloom))
                {
                    bloom.active = !isLow;
                }
            }
        }
    }
}
