// --- File: _Scripts\UI\BootHandshakeScreen.cs ---
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Maschera l'assestamento visivo iniziale (caricamento SaveData, CanvasScaler e LayoutGroup)
/// all'avvio o riapertura del gioco con una sequenza a 2 fasi in stile hard sci-fi:
/// - FASE 1: Dissolvenza morbida da nero a trasparente che svela lo sfondo GIÀ SFOCATO.
/// - FASE 2: Cerchio di messa a fuoco che si espande dal centro alla periferia:
///           l'immagine dentro il cerchio è perfettamente a fuoco, mentre fuori è sfocata con blur ottico multi-tap.
/// Supporta la sovrapposizione temporale (overlap) configurabile tra le due fasi per una transizione fluida e organica.
/// Se si tratta del primissimo avvio assoluto (tutorial cinematico non ancora completato),
/// la schermata viene bypassata immediatamente per non interferire con la sequenza di benvenuto.
/// </summary>
[DisallowMultipleComponent]
public class BootHandshakeScreen : MonoBehaviour
{
    [Header("--- RIFERIMENTI UI ---")]
    [Tooltip("CanvasGroup responsabile dell'opacità e del blocco input durante la transizione (schermo nero)")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Tooltip("Testo TMP centrale per i messaggi di stato/telemetria terminale")]
    [SerializeField] private TextMeshProUGUI telemetryText;

    [Tooltip("GameObject root da disattivare al termine del fade out (se nullo disattiva questo GameObject)")]
    [SerializeField] private GameObject rootToDisable;

    [Header("--- FASE 1: DISSOLVENZA NERO ---")]
    [Tooltip("Tempo di permanenza a schermo della telemetria/nero prima di iniziare la dissolvenza (in secondi)")]
    [SerializeField] private float holdDuration = 0.25f;

    [Tooltip("Durata della dissolvenza da schermo nero a sfondo sfocato (in secondi)")]
    [SerializeField] private float fadeDuration = 0.35f;

    [Header("--- FASE 2: CERCHIO DI MESSA A FUOCO (SNAPSHOT BLUR) ---")]
    [Tooltip("Se abilitato, esegue la Fase 2 con il cerchio che si espande dal centro mettendo a fuoco l'immagine")]
    [SerializeField] private bool enablePhase2FocusCircle = true;

    [Tooltip("RawImage a tutto schermo per visualizzare lo snapshot sfocato")]
    [SerializeField] private RawImage blurOverlayRawImage;

    [Tooltip("Materiale con shader UI/CircularFocusMask")]
    [SerializeField] private Material focusMaskMaterial;

    [Tooltip("Durata dell'espansione del cerchio di messa a fuoco (in secondi)")]
    [SerializeField] private float circleExpandDuration = 0.45f;

    [Header("--- SOVRAPPOSIZIONE TEMPORALE (OVERLAP) ---")]
    [Tooltip("Ritardo di avvio del cerchio rispetto all'inizio del fade del nero (in secondi).\n" +
             "- Se impostato a 0: il cerchio inizia a espandersi subito mentre il nero si dissolve.\n" +
             "- Se inferiore a Fade Duration (es. 0.15s con fade 0.35s): i due effetti si sovrappongono fluidamente.\n" +
             "- Se uguale o superiore a Fade Duration: i due effetti si susseguono in sequenza netta.")]
    [SerializeField] private float circleStartDelay = 0.15f;

    [Header("--- PARAMETRI BLUR E OTTICA ---")]
    [Tooltip("Intensità del blur ottico multi-tap (consigliato tra 2.0 e 4.0)")]
    [Range(1f, 8f)]
    [SerializeField] private float blurIntensity = 2.5f;

    [Tooltip("Fattore di sottocampionamento per il blur naturale (4 = 1/4 della risoluzione nativa, leggerissimo su mobile)")]
    [Range(2, 8)]
    [SerializeField] private int downsampleFactor = 4;

    [Tooltip("Morbidezza della sfumatura di messa a fuoco sul bordo del cerchio")]
    [Range(0.005f, 0.15f)]
    [SerializeField] private float feather = 0.04f;

    [Tooltip("Colore dell'anello ottico HUD di messa a fuoco sul bordo del cerchio")]
    [SerializeField] private Color focusRingColor = new Color(0.39f, 0.88f, 1f, 0.85f);

    [Tooltip("Spessore dell'anello ottico sul bordo del cerchio (0 = disabilitato)")]
    [Range(0f, 0.03f)]
    [SerializeField] private float focusRingWidth = 0.008f;

    [Header("--- TESTO TELEMETRIA HARD SCI-FI ---")]
    [Tooltip("Se abilitato, mostra il messaggio di telemetria. Se disabilitato, mantiene la schermata pulita per sole animazioni grafiche di boot")]
    [SerializeField] private bool showTelemetryText = false;

    [TextArea(2, 5)]
    [SerializeField] private string telemetryMessage = "[COLLEGAMENTO // RISTABILITO]\nCALIBRAZIONE TELEMETRIA ORBITALE...";

    [Header("--- OPZIONI SVILUPPO / DEBUG ---")]
    [Tooltip("Forza l'esecuzione dell'handshake nell'Editor anche se è la primissima sessione")]
    [SerializeField] private bool forceShowInEditor = false;

    // Property ID per ottimizzare le chiamate allo shader
    private static readonly int PropRadius = Shader.PropertyToID("_Radius");
    private static readonly int PropAspectRatio = Shader.PropertyToID("_AspectRatio");
    private static readonly int PropFeather = Shader.PropertyToID("_Feather");
    private static readonly int PropBlurIntensity = Shader.PropertyToID("_BlurIntensity");
    private static readonly int PropRingColor = Shader.PropertyToID("_RingColor");
    private static readonly int PropRingWidth = Shader.PropertyToID("_RingWidth");
    private static readonly int PropCenter = Shader.PropertyToID("_Center");

    private RenderTexture _blurredRT;
    private Material _instancedMaterial;

    private void Awake()
    {
        // Se esistono più istanze (es. una residua in DontDestroyOnLoad e una nella nuova scena caricata),
        // disattiviamo quella ereditata da DontDestroyOnLoad per dare precedenza assoluta alla schermata della scena.
        BootHandshakeScreen[] allScreens = FindObjectsByType<BootHandshakeScreen>(FindObjectsSortMode.None);
        if (allScreens.Length > 1)
        {
            if (transform.root != transform && transform.root.GetComponentInChildren<GameManager>() != null)
            {
                gameObject.SetActive(false);
                return;
            }
        }

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        if (rootToDisable == null)
        {
            rootToDisable = gameObject;
        }

        // Assicura che la schermata sia fin dal primo istante opaca e blocchi l'interazione
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }

        if (focusMaskMaterial != null && blurOverlayRawImage != null)
        {
            _instancedMaterial = new Material(focusMaskMaterial);
            blurOverlayRawImage.material = _instancedMaterial;
            _instancedMaterial.SetFloat(PropRadius, 0f);
            _instancedMaterial.SetFloat(PropBlurIntensity, blurIntensity);
        }
    }

    private void OnEnable()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }
    }

    private void Start()
    {
        // 0. Controllo offline del transito interplanetario al boot
        SaveData saveCheck = SaveManager.Load();
        if (saveCheck != null)
        {
            InterplanetaryTransitManager.PerformBootCheck(saveCheck);
        }

        // 1. Controllo se è il primissimo avvio assoluto
        if (IsFirstAbsoluteLaunch())
        {
            BypassHandshakeImmediate();
            return;
        }

        // 2. Imposta o nasconde il testo di telemetria tecnica (mantenuto nel codice per usi futuri)
        if (telemetryText != null)
        {
            if (showTelemetryText && !string.IsNullOrEmpty(telemetryMessage))
            {
                telemetryText.gameObject.SetActive(true);
                telemetryText.text = telemetryMessage;
            }
            else
            {
                telemetryText.gameObject.SetActive(false);
            }
        }

        // 3. Avvia la sequenza controllata di handshake a 2 fasi con sovrapposizione
        StartCoroutine(ExecuteHandshake());
    }

    /// <summary>
    /// Verifica se il gioco si trova nel suo primissimo avvio assoluto prima del completamento del tutorial/intro.
    /// </summary>
    private bool IsFirstAbsoluteLaunch()
    {
#if UNITY_EDITOR
        if (forceShowInEditor)
        {
            return false;
        }
#endif

        // Se non siamo nella prima scena (Terra / Scena 1), non è mai il tutorial iniziale introspettivo!
        string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (!string.IsNullOrEmpty(activeSceneName) && activeSceneName != "Scene_planet1")
        {
            return false;
        }

        // A. Controllo flag esplicito da PlayerPrefs se presente
        if (PlayerPrefs.HasKey("HasCompletedIntro") && PlayerPrefs.GetInt("HasCompletedIntro", 0) == 0)
        {
            return true;
        }

        // B. Controllo runtime GameManager (se già caricato)
        if (GameManager.Instance != null)
        {
            if (!GameManager.Instance.IsFirstSession || GameManager.Instance.IsIntroCompleted || GameManager.Instance.EmitterCount > 0)
            {
                return false;
            }
        }

        // C. Controllo persistente dal file di salvataggio (savegame.json)
        SaveData data = SaveManager.Load();
        if (data == null)
        {
            // Nessun dato salvato presente: primissimo avvio assoluto
            return true;
        }

        // Se il save ha il flag di prima sessione superato o progressi accumulati
        if (!data.isFirstSession || data.isIntroCompleted || data.isTutorialCompleted || data.emitterCount > 0 || (!string.IsNullOrEmpty(data.lifetimeEarnings) && data.lifetimeEarnings != "0"))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Bypassa la schermata disattivandola immediatamente quando deve partire la sequenza cinematica / tutorial.
    /// </summary>
    private void BypassHandshakeImmediate()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }

        CleanupResources();

        if (rootToDisable != null)
        {
            rootToDisable.SetActive(false);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Sequenza a 2 fasi anti-glitch con supporto alla sovrapposizione temporale:
    /// 1. Attende 2 frame tecnici per l'assestamento di SaveData, CanvasScaler e LayoutGroup.
    /// 2. CATTURA PREVENTIVA: cattura la telecamera 3D in RenderTexture a bassa risoluzione
    ///    mentre lo schermo nero è ancora al 100% opaco.
    /// 3. FASE 1 & FASE 2 SINCRONIZZATE: la dissolvenza del nero svela lo sfondo sfocato,
    ///    e dopo 'circleStartDelay' il cerchio di messa a fuoco inizia a espandersi contemporaneamente!
    /// 4. Rilascio completo di memoria e disattivazione GameObject per azzerare le draw call.
    /// </summary>
    private IEnumerator ExecuteHandshake()
    {
        // 1. Attesa tecnica anti-glitch di due frame
        yield return null;
        yield return new WaitForEndOfFrame();

        // 2. Cattura preventiva dello snapshot sfocato (lo schermo è ancora coperto dal nero, zero pop)
        if (enablePhase2FocusCircle && blurOverlayRawImage != null && focusMaskMaterial != null)
        {
            yield return StartCoroutine(CaptureInitialSnapshotRoutine());
        }

        // 3. Tempo di lettura telemetria / pausa opaco prima dell'avvio transizioni
        if (holdDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdDuration);
        }

        // 4. PREPARAZIONE PARAMETRI DI RENDERING
        float aspect = (float)Screen.height / Mathf.Max(1f, (float)Screen.width);
        float maxRadius = Mathf.Sqrt(0.25f + 0.25f * (aspect * aspect)) + 0.15f;

        if (enablePhase2FocusCircle && _instancedMaterial != null)
        {
            _instancedMaterial.SetFloat(PropAspectRatio, aspect);
            _instancedMaterial.SetFloat(PropFeather, feather);
            _instancedMaterial.SetFloat(PropBlurIntensity, blurIntensity);
            _instancedMaterial.SetColor(PropRingColor, focusRingColor);
            _instancedMaterial.SetFloat(PropRingWidth, focusRingWidth);
            _instancedMaterial.SetVector(PropCenter, new Vector4(0.5f, 0.5f, 0f, 0f));
            _instancedMaterial.SetFloat(PropRadius, 0f);
        }

        // 5. ESECUZIONE SINCRONIZZATA CON SOVRAPPOSIZIONE (OVERLAP)
        float totalDuration = enablePhase2FocusCircle
            ? Mathf.Max(fadeDuration, circleStartDelay + circleExpandDuration)
            : fadeDuration;

        float elapsed = 0f;

        while (elapsed < totalDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            // --- FASE 1: Dissolvenza del nero verso trasparente ---
            if (canvasGroup != null && fadeDuration > 0f)
            {
                float tFade = Mathf.Clamp01(elapsed / fadeDuration);
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, tFade);
            }

            // --- FASE 2: Espansione del cerchio di messa a fuoco ---
            if (enablePhase2FocusCircle && _instancedMaterial != null && elapsed >= circleStartDelay)
            {
                float circleElapsed = elapsed - circleStartDelay;
                float tCircle = Mathf.Clamp01(circleElapsed / circleExpandDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, tCircle);
                float currentRadius = Mathf.Lerp(0f, maxRadius, smoothT);

                _instancedMaterial.SetFloat(PropRadius, currentRadius);
            }

            yield return null;
        }

        // Assicura lo stato finale a prova di bomba
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }

        if (enablePhase2FocusCircle && _instancedMaterial != null)
        {
            _instancedMaterial.SetFloat(PropRadius, maxRadius);
        }

        // 6. Finalizzazione e rilascio risorse
        CleanupResources();

        if (rootToDisable != null)
        {
            rootToDisable.SetActive(false);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Cattura lo snapshot della scena 3D renderizzando la telecamera direttamente in una RenderTexture
    /// sottocampionata a 1/4 mentre lo schermo nero è ancora al 100% coprente.
    /// In questo modo lo sfondo sfocato è già pronto e attivo fin dal primissimo frame di fade del nero.
    /// </summary>
    private IEnumerator CaptureInitialSnapshotRoutine()
    {
        int factor = Mathf.Clamp(downsampleFactor, 2, 8);
        int w = Mathf.Max(128, Screen.width / factor);
        int h = Mathf.Max(128, Screen.height / factor);

        Camera cam = Camera.main;
        if (cam == null) cam = FindFirstObjectByType<Camera>();

        if (cam != null)
        {
            if (_blurredRT != null)
            {
                RenderTexture.ReleaseTemporary(_blurredRT);
                _blurredRT = null;
            }

            _blurredRT = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            _blurredRT.filterMode = FilterMode.Bilinear;
            _blurredRT.wrapMode = TextureWrapMode.Clamp;

            RenderTexture prevTarget = cam.targetTexture;
            cam.targetTexture = _blurredRT;

            // Attendiamo la fine del frame di rendering:
            // URP renderizza la scena 3D direttamente in _blurredRT mentre a video c'è lo schermo nero
            yield return new WaitForEndOfFrame();

            cam.targetTexture = prevTarget;
        }
        else
        {
            // Fallback se la telecamera non è ancora accessibile
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot != null)
            {
                _blurredRT = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                _blurredRT.filterMode = FilterMode.Bilinear;
                _blurredRT.wrapMode = TextureWrapMode.Clamp;
                Graphics.Blit(shot, _blurredRT);
                Destroy(shot);
            }
        }

        if (_blurredRT != null && blurOverlayRawImage != null)
        {
            blurOverlayRawImage.texture = _blurredRT;
            blurOverlayRawImage.color = Color.white;
            blurOverlayRawImage.gameObject.SetActive(true);

            if (_instancedMaterial != null)
            {
                // Inizializza con raggio = 0: tutta la scena è sfocata al 100%!
                _instancedMaterial.SetFloat(PropRadius, 0f);
                _instancedMaterial.SetFloat(PropBlurIntensity, blurIntensity);
                float aspect = (float)Screen.height / Mathf.Max(1f, (float)Screen.width);
                _instancedMaterial.SetFloat(PropAspectRatio, aspect);
                _instancedMaterial.SetFloat(PropFeather, feather);
                _instancedMaterial.SetColor(PropRingColor, focusRingColor);
                _instancedMaterial.SetFloat(PropRingWidth, focusRingWidth);
                _instancedMaterial.SetVector(PropCenter, new Vector4(0.5f, 0.5f, 0f, 0f));
            }
        }
    }

    private void CleanupResources()
    {
        if (blurOverlayRawImage != null)
        {
            blurOverlayRawImage.texture = null;
            blurOverlayRawImage.gameObject.SetActive(false);
        }

        if (_blurredRT != null)
        {
            RenderTexture.ReleaseTemporary(_blurredRT);
            _blurredRT = null;
        }
    }

    private void OnDestroy()
    {
        CleanupResources();

        if (_instancedMaterial != null)
        {
            Destroy(_instancedMaterial);
            _instancedMaterial = null;
        }
    }
}
