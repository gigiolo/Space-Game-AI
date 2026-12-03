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

    [Header("Framerate Target")]
    [Tooltip("Target framerate per modalità Alta fedeltà (60 fps per massima fluidità).")]
    public int targetFPSHigh = 60;
    [Tooltip("Target framerate per modalità Bassa qualità (30 fps per evitare thermal throttling e scatti sui tablet).")]
    public int targetFPSLow = 30;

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
    public float uiRefreshRateHigh = 0.05f;
    public float uiRefreshRateLow = 0.15f;

    public static bool IsLowQuality => PlayerPrefs.GetInt(PREF_LOW_QUALITY, 0) == 1;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;

        // Applica le impostazioni salvate all'avvio
        ApplyQuality(IsLowQuality);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyQuality(IsLowQuality);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitializeQualityOnBoot()
    {
        ApplyQualitySettings(IsLowQuality);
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
                1.0f, 0.55f, 
                6.0f, 0f, 
                2, 1, 
                0, 1, 
                true, 
                0.05f, 0.15f, 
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
        float scaleHigh, float scaleLow,
        float shadowHigh, float shadowLow,
        int msaaH, int msaaL,
        int mipmapH, int mipmapL,
        bool disablePostProcess,
        float uiRateHigh, float uiRateLow,
        RenderPipelineAsset highAsset, RenderPipelineAsset lowAsset)
    {
        // 1. VSync e Framerate Target (Riconoscimento automatico 60Hz / 90Hz / 120Hz)
        int targetFPS;
        if (isLow)
        {
            QualitySettings.vSyncCount = 0;
            targetFPS = fpsLow; // 30 FPS fisso per risparmiare batteria e alleggerire CPU/GPU
            Application.targetFrameRate = targetFPS;
        }
        else
        {
#if UNITY_STANDALONE || UNITY_EDITOR
            // Su PC/Editor abilitiamo il V-Sync hardware nativo (agganciato a 60Hz, 120Hz, 144Hz, ecc.)
            // per azzerare micro-scatti e tearing causati dai timer software a bassa risoluzione di Windows
            QualitySettings.vSyncCount = 1;
            targetFPS = -1; // Delega la cadenza dei frame direttamente al clock hardware del display
            Application.targetFrameRate = targetFPS;
#else
            // Su Mobile (Android/iOS) rileviamo il refresh rate effettivo del display (60Hz, 90Hz, 120Hz)
            QualitySettings.vSyncCount = 0;
            double detectedRefresh = 60.0;
            if (Screen.currentResolution.refreshRateRatio.value > 0)
            {
                detectedRefresh = Screen.currentResolution.refreshRateRatio.value;
            }
            int nativeRefresh = Mathf.RoundToInt((float)detectedRefresh);

            // Sblocchiamo 90 FPS o 120 FPS se il dispositivo monta uno schermo ad alta frequenza
            // eliminando matematicamente il judder da asincronia (es. 60 FPS su schermo a 120 Hz)
            targetFPS = Mathf.Clamp(Mathf.Max(fpsHigh, nativeRefresh), 60, 120);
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
        UniversalRenderPipelineAsset urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urpAsset != null)
        {
            urpAsset.renderScale = isLow ? scaleLow : scaleHigh;
            urpAsset.msaaSampleCount = isLow ? msaaL : msaaH;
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

        Debug.Log($"[QualityManager] Profilo applicato: {(isLow ? "LOW QUALITY (30 FPS, RenderScale 0.55, Bloom OFF/Ridotto, Mipmap 1)" : $"HIGH QUALITY (Target: {targetFPS} FPS, VSync: {QualitySettings.vSyncCount}, RenderScale 1.0, Bloom ON, Mipmap 0)")}");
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
