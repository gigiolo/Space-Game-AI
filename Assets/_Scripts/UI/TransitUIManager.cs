using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using TMPro;
using BreakInfinity;

/// <summary>
/// Gestisce la transizione e lo switch visuale tra l'HUD Planetario di superficie/orbita
/// e l'HUD di Navigazione interplanetaria durante la fase di Trasferimento Orbitale.
/// Nasconde i contatori di energia locale, i pulsanti di terra e il pulsante di viaggio in alto,
/// mantenendo attivi solo il menu opzioni in basso e il saldo dell'Iridio Puro,
/// mentre mostra il pannello di telemetria di rotta con destinazione, countdown T- e barra di avanzamento.
/// </summary>
public class TransitUIManager : MonoBehaviour
{
    public static TransitUIManager Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<TransitUIManager>(FindObjectsInactive.Include);
                if (_instance == null && Application.isPlaying)
                {
                    Canvas canvas = FindFirstObjectByType<Canvas>();
                    GameObject go = new GameObject("[TransitUIManager]");
                    if (canvas != null)
                    {
                        go.transform.SetParent(canvas.transform, false);
                    }
                    _instance = go.AddComponent<TransitUIManager>();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static TransitUIManager _instance;
    private static bool _isApplicationQuitting = false;

    [Header("--- ELEMENTI BOTTOM DECK DA NASCONDERE ---")]
    [FormerlySerializedAs("spaceshipButton")]
    [SerializeField] private GameObject artifactsButton;
    [SerializeField] private GameObject hangarButton;
    [SerializeField] private GameObject placeholderPlanetButton;
    [SerializeField] private GameObject buyResearchButton;

    [Tooltip("Pulsante opzioni/storia/artefatti: deve rimanere SEMPRE attivo durante il viaggio.")]
    [SerializeField] private GameObject optionButton;

    [Header("--- PULSANTE TOP PANEL DA NASCONDERE ---")]
    [Tooltip("Pulsante circolare in alto a destra per i viaggi planetari (BTN_PlanetInfo).")]
    [SerializeField] private GameObject btnPlanetInfo;

    [Header("--- CONTENITORI STATISTICHE TOP-LEFT ---")]
    [SerializeField] private GameObject energyContainer;
    [SerializeField] private GameObject productionContainer;
    [SerializeField] private GameObject energyMultiplierContainer;
    [SerializeField] private GameObject thermalContainer;
    [SerializeField] private GameObject emitterContainer;

    [Tooltip("Contenitore dell'Iridio Puro nel pannello in alto a sinistra: deve rimanere SEMPRE visibile.")]
    [SerializeField] private GameObject pureIridiumContainer;

    [Header("--- PANNELLO DI NAVIGAZIONE CROCIERA ---")]
    [Tooltip("Pannello contenitore della telemetria di crociera e del timer di arrivo.")]
    [SerializeField] private GameObject transitHUD;
    [SerializeField] private CanvasGroup transitCanvasGroup;

    [Header("--- TELEMETRIA DI ROTTA E TIMER ---")]
    [Tooltip("Testo indicante il nome del pianeta target di destinazione.")]
    [SerializeField] private TextMeshProUGUI textDestination;

    [Tooltip("Conto alla rovescia del transito nel formato 'T- HH:MM:SS'.")]
    [SerializeField] private TextMeshProUGUI textTransitCountdown;

    [Tooltip("Slider di avanzamento del viaggio da 0 a 1.")]
    [SerializeField] private Slider progressRoute;

    [Tooltip("Immagine di avanzamento rotta (se si usa Image con ImageType Filled da 0 a 1).")]
    [SerializeField] private Image progressRouteImage;

    [Header("--- MATRICE TEORIE ---")]
    [Tooltip("Pulsante opzionale per accedere alla Matrice Teorie Fisiche durante il volo di crociera.")]
    [SerializeField] private Button theoriesMatrixButton;

    // Stato runtime
    private bool _isInTransitView = false;
    public bool IsInTransitView => _isInTransitView;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        _isApplicationQuitting = false;

        AutoDetectHUDReferences();
        EnsureTransitHUDCreated();
        SetupTheoriesMatrixButton();
    }

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void OnEnable()
    {
        // Con la transizione Wormhole diretta non si entra più nell'HUD di crociera bloccante.
    }

    private void OnDisable()
    {
        if (InterplanetaryTransitManager.Instance != null)
        {
            InterplanetaryTransitManager.Instance.OnTransitStarted -= HandleTransitStarted;
            InterplanetaryTransitManager.Instance.OnTransitCompleted -= HandleTransitCompleted;
        }
    }

    private void Start()
    {
        ShowPlanetaryHUD();
    }

    private void Update()
    {
        // Aggiorna telemetria ogni frame se siamo nella vista di transito
        if (_isInTransitView)
        {
            UpdateTransitTelemetry();
        }
    }

    /// <summary>
    /// Mostra l'HUD di navigazione, nasconde i bottoni planetari e i contatori di energia,
    /// lasciando visibili solo il menu opzioni e il valore dell'iridio puro.
    /// </summary>
    public void ShowTransitHUD()
    {
        _isInTransitView = true;

        AutoDetectHUDReferences();
        EnsureTransitHUDCreated();

        // 1. Nascondi i 4 bottoni planetari in basso (artefatti, sonde, pianeta, ricerche), mantieni visibile OptionButton
        if (artifactsButton != null) artifactsButton.SetActive(false);
        if (hangarButton != null) hangarButton.SetActive(false);
        if (placeholderPlanetButton != null) placeholderPlanetButton.SetActive(false);
        if (buyResearchButton != null) buyResearchButton.SetActive(false);
        if (optionButton != null) optionButton.SetActive(true);

        // 2. Nascondi il bottone del pianeta in alto a destra
        if (btnPlanetInfo != null) btnPlanetInfo.SetActive(false);

        // 3. Nel pannello in alto a sinistra nascondi tutto tranne il valore dell'Iridio
        if (energyContainer != null) energyContainer.SetActive(false);
        if (productionContainer != null) productionContainer.SetActive(false);
        if (energyMultiplierContainer != null) energyMultiplierContainer.SetActive(false);
        if (thermalContainer != null) thermalContainer.SetActive(false);
        if (emitterContainer != null) emitterContainer.SetActive(false);
        if (pureIridiumContainer != null) pureIridiumContainer.SetActive(true);

        // 4. Attiva il pannello apposito con destinazione, tempo residuo e avanzamento
        if (transitHUD != null)
        {
            transitHUD.SetActive(true);
            if (transitCanvasGroup != null)
            {
                transitCanvasGroup.alpha = 1f;
                transitCanvasGroup.interactable = true;
                transitCanvasGroup.blocksRaycasts = true;
            }
        }

        UpdateDestinationDisplay();
        UpdateTransitTelemetry();

        Debug.Log("[TransitUIManager] Passaggio a HUD di Navigazione completato: bottoni e contatori planetari nascosti, telemetria attiva.");
    }

    /// <summary>
    /// Ripristina l'HUD planetario completo una volta terminato il viaggio.
    /// </summary>
    public void ShowPlanetaryHUD()
    {
        _isInTransitView = false;

        AutoDetectHUDReferences();

        // 1. Disattiva il pannello di navigazione di crociera
        if (transitHUD != null)
        {
            transitHUD.SetActive(false);
            if (transitCanvasGroup != null)
            {
                transitCanvasGroup.alpha = 0f;
                transitCanvasGroup.interactable = false;
                transitCanvasGroup.blocksRaycasts = false;
            }
        }

        // 2. Ripristina tutti i bottoni in basso
        if (artifactsButton != null) artifactsButton.SetActive(true);
        if (hangarButton != null) hangarButton.SetActive(true);
        if (placeholderPlanetButton != null) placeholderPlanetButton.SetActive(true);
        if (buyResearchButton != null) buyResearchButton.SetActive(true);
        if (optionButton != null) optionButton.SetActive(true);

        // 3. Ripristina il bottone del pianeta in alto
        if (btnPlanetInfo != null) btnPlanetInfo.SetActive(true);

        // 4. Ripristina tutti i contatori numerici a terra nel pannello in alto a sinistra
        if (energyContainer != null) energyContainer.SetActive(true);
        if (productionContainer != null) productionContainer.SetActive(true);
        if (energyMultiplierContainer != null)
        {
            bool multActive = GameManager.Instance != null && GameManager.Instance.CurrentEnergyMultiplier > 1.001f;
            energyMultiplierContainer.SetActive(multActive);
        }
        if (thermalContainer != null)
        {
            var thermalUI = thermalContainer.GetComponent<ThermalBarUI>();
            if (thermalUI != null)
            {
                thermalUI.RefreshThermalRow(GameManager.Instance != null ? GameManager.Instance.CurrentTemperature : 0f, force: true);
            }
        }
        if (emitterContainer != null) emitterContainer.SetActive(true);
        if (pureIridiumContainer != null) pureIridiumContainer.SetActive(true);

        Debug.Log("[TransitUIManager] Ripristino HUD Planetario completato.");
    }

    /// <summary>
    /// Calcola il tempo trascorso, il tempo residuo, formatta il countdown "T- HH:MM:SS"
    /// e aggiorna il riempimento della barra di avanzamento della rotta.
    /// </summary>
    public void UpdateTransitTelemetry()
    {
        if (InterplanetaryTransitManager.Instance == null) return;

        long startUTC = InterplanetaryTransitManager.Instance.TransitStartTimestampUTC;
        float duration = InterplanetaryTransitManager.Instance.TransitDurationSeconds;

        if (startUTC > 0 && duration > 0f)
        {
            long nowUTC = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            double elapsed = Math.Max(0.0, (double)(nowUTC - startUTC));
            double remaining = Math.Max(0.0, (double)duration - elapsed);

            // Barra di avanzamento da 0 a 1
            float progress = Mathf.Clamp01((float)(elapsed / duration));

            if (progressRoute != null)
            {
                progressRoute.value = progress;
            }

            if (progressRouteImage != null)
            {
                progressRouteImage.fillAmount = progress;
            }

            // Conto alla rovescia formattato "T- HH:MM:SS"
            if (textTransitCountdown != null)
            {
                int hours = (int)(remaining / 3600.0);
                int minutes = (int)((remaining % 3600.0) / 60.0);
                int seconds = (int)(remaining % 60.0);

                textTransitCountdown.text = $"T- {hours:D2}:{minutes:D2}:{seconds:D2}";
            }
        }
    }

    /// <summary>
    /// Aggiorna il testo del nome pianeta target.
    /// </summary>
    private void UpdateDestinationDisplay()
    {
        if (textDestination == null) return;

        string destName = "MARTE";

        if (InterplanetaryTransitManager.Instance != null && !string.IsNullOrEmpty(InterplanetaryTransitManager.Instance.TargetPlanetId))
        {
            destName = InterplanetaryTransitManager.Instance.TargetPlanetId.ToUpperInvariant();
        }
        else if (PlanetManager.Instance != null)
        {
            PlanetData nextPlanet = PlanetManager.Instance.GetNextPlanetData();
            if (nextPlanet != null && !string.IsNullOrEmpty(nextPlanet.planetName))
            {
                destName = nextPlanet.planetName.ToUpperInvariant();
            }
        }

        textDestination.text = $"ROTTA VERSO {destName}";
    }

    private void SetupTheoriesMatrixButton()
    {
        if (theoriesMatrixButton != null)
        {
            theoriesMatrixButton.onClick.RemoveAllListeners();
            theoriesMatrixButton.onClick.AddListener(HandleTheoriesMatrixClicked);
        }
    }

    private void HandleTheoriesMatrixClicked()
    {
        ArtifactsMenuUI artifactsMenu = FindFirstObjectByType<ArtifactsMenuUI>(FindObjectsInactive.Include);
        if (artifactsMenu != null)
        {
            artifactsMenu.ToggleMenu();
        }
        else
        {
            Debug.LogWarning("[TransitUIManager] ArtifactsMenuUI non trovato nella scena per l'accesso alla Matrice Teorie.");
        }
    }

    /// <summary>
    /// Ricerca automatica dei riferimenti nella scena e nel Canvas principale.
    /// </summary>
    public void AutoDetectHUDReferences()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        // 1. Individua i pulsanti nella barra inferiore (Bottom_Panel)
        Transform bottomPanel = canvas.transform.Find("Bottom_Panel");
        if (bottomPanel == null) bottomPanel = FindChildRecursive(canvas.transform, "Bottom_Panel");
        if (bottomPanel != null)
        {
            if (artifactsButton == null)
            {
                artifactsButton = (bottomPanel.Find("ArtifactsButton")
                    ?? bottomPanel.Find("BTN_OpenArtifacts")
                    ?? bottomPanel.Find("SpaceshipButton"))?.gameObject;
            }
            if (hangarButton == null) hangarButton = bottomPanel.Find("HangarButton")?.gameObject;
            if (placeholderPlanetButton == null) placeholderPlanetButton = bottomPanel.Find("Placeholder")?.gameObject;
            if (buyResearchButton == null) buyResearchButton = bottomPanel.Find("BuyResearchButton")?.gameObject;
            if (optionButton == null) optionButton = bottomPanel.Find("OptionButton")?.gameObject;
        }

        // 2. Individua il pulsante del pianeta in alto (BTN_PlanetInfo)
        Transform topPanel = canvas.transform.Find("Top_Panel");
        if (topPanel == null) topPanel = FindChildRecursive(canvas.transform, "Top_Panel");
        if (topPanel != null)
        {
            if (btnPlanetInfo == null) btnPlanetInfo = FindChildRecursive(topPanel, "BTN_PlanetInfo")?.gameObject;
        }

        // 3. Individua i contatori numerici nella barra superiore (Text_Container / Right_Column / Top_Bar_Wrapper)
        Transform hudSearchRoot = topPanel != null ? topPanel : canvas.transform;
        if (hudSearchRoot != null)
        {
            if (energyContainer == null) energyContainer = FindChildRecursive(hudSearchRoot, "EnergyContainer")?.gameObject;
            if (productionContainer == null) productionContainer = FindChildRecursive(hudSearchRoot, "ProductionConteiner")?.gameObject;
            if (energyMultiplierContainer == null) energyMultiplierContainer = FindChildRecursive(hudSearchRoot, "EnergyMultiplierConteiner")?.gameObject;
            if (thermalContainer == null) thermalContainer = FindChildRecursive(hudSearchRoot, "Thermal_Bar_Container")?.gameObject;
            if (emitterContainer == null) emitterContainer = FindChildRecursive(hudSearchRoot, "EmitterContainer")?.gameObject;
            if (pureIridiumContainer == null) pureIridiumContainer = FindChildRecursive(hudSearchRoot, "PureIridiumContainer")?.gameObject;
        }

        // 4. Se transitHUD non assegnato, cerca un child o GameObject "TransitHUD"
        if (transitHUD == null)
        {
            Transform foundTransit = canvas.transform.Find("TransitHUD");
            if (foundTransit == null) foundTransit = FindChildRecursive(canvas.transform, "TransitHUD");
            if (foundTransit != null)
            {
                transitHUD = foundTransit.gameObject;
                transitCanvasGroup = transitHUD.GetComponent<CanvasGroup>();
            }
        }
    }

    private Transform FindChildRecursive(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.Equals(name, StringComparison.OrdinalIgnoreCase)) return child;
            Transform found = FindChildRecursive(child, name);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>
    /// Genera a runtime il pannello di navigazione se non precedentemente istanziato dall'editor.
    /// </summary>
    private void EnsureTransitHUDCreated()
    {
        if (transitHUD != null && textDestination != null && textTransitCountdown != null && progressRouteImage != null) return;

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        TMP_FontAsset baseFont = FindFirstObjectByType<TextMeshProUGUI>()?.font;

        if (transitHUD == null)
        {
            transitHUD = new GameObject("TransitHUD", typeof(RectTransform), typeof(CanvasGroup));
            transitHUD.transform.SetParent(canvas.transform, false);
            RectTransform hudRect = transitHUD.GetComponent<RectTransform>();
            hudRect.anchorMin = Vector2.zero;
            hudRect.anchorMax = Vector2.one;
            hudRect.sizeDelta = Vector2.zero;
            transitCanvasGroup = transitHUD.GetComponent<CanvasGroup>();

            // Top Center Telemetry Panel
            GameObject topPanel = new GameObject("TelemetryTopPanel", typeof(RectTransform), typeof(Image));
            topPanel.transform.SetParent(transitHUD.transform, false);
            RectTransform topRect = topPanel.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0.5f, 1f);
            topRect.anchorMax = new Vector2(0.5f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = new Vector2(0f, -65f); // Posizionato elegantemente sotto l'eventuale notch mobile
            topRect.sizeDelta = new Vector2(380f, 105f);
            Image topImg = topPanel.GetComponent<Image>();
            topImg.color = new Color(0.03f, 0.06f, 0.12f, 0.92f); // Dark translucent sci-fi navy

            // Subtitle
            GameObject subObj = new GameObject("SubTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(topPanel.transform, false);
            RectTransform subRect = subObj.GetComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0f, 1f);
            subRect.anchorMax = new Vector2(1f, 1f);
            subRect.pivot = new Vector2(0.5f, 1f);
            subRect.anchoredPosition = new Vector2(0f, -8f);
            subRect.sizeDelta = new Vector2(-20f, 16f);
            var subText = subObj.GetComponent<TextMeshProUGUI>();
            if (baseFont != null) subText.font = baseFont;
            subText.text = "TELEMETRIA DI TRASFERIMENTO";
            subText.fontSize = 11;
            subText.fontStyle = FontStyles.Bold;
            subText.alignment = TextAlignmentOptions.Center;
            subText.color = new Color(0f, 0.85f, 1f, 0.85f);

            // Destination
            GameObject destObj = new GameObject("TextDestination", typeof(RectTransform), typeof(TextMeshProUGUI));
            destObj.transform.SetParent(topPanel.transform, false);
            RectTransform destRect = destObj.GetComponent<RectTransform>();
            destRect.anchorMin = new Vector2(0f, 1f);
            destRect.anchorMax = new Vector2(1f, 1f);
            destRect.pivot = new Vector2(0.5f, 1f);
            destRect.anchoredPosition = new Vector2(0f, -26f);
            destRect.sizeDelta = new Vector2(-20f, 22f);
            textDestination = destObj.GetComponent<TextMeshProUGUI>();
            if (baseFont != null) textDestination.font = baseFont;
            textDestination.fontSize = 15;
            textDestination.fontStyle = FontStyles.Bold;
            textDestination.alignment = TextAlignmentOptions.Center;
            textDestination.color = Color.white;
            textDestination.text = "ROTTA VERSO PYROS-K4";

            // Countdown T- HH:MM:SS
            GameObject countObj = new GameObject("TextTransitCountdown", typeof(RectTransform), typeof(TextMeshProUGUI));
            countObj.transform.SetParent(topPanel.transform, false);
            RectTransform countRect = countObj.GetComponent<RectTransform>();
            countRect.anchorMin = new Vector2(0f, 1f);
            countRect.anchorMax = new Vector2(1f, 1f);
            countRect.pivot = new Vector2(0.5f, 1f);
            countRect.anchoredPosition = new Vector2(0f, -48f);
            countRect.sizeDelta = new Vector2(-20f, 32f);
            textTransitCountdown = countObj.GetComponent<TextMeshProUGUI>();
            if (baseFont != null) textTransitCountdown.font = baseFont;
            textTransitCountdown.fontSize = 24;
            textTransitCountdown.fontStyle = FontStyles.Bold;
            textTransitCountdown.alignment = TextAlignmentOptions.Center;
            textTransitCountdown.color = new Color(1f, 0.82f, 0.1f); // Vibrant Gold
            textTransitCountdown.text = "T- 00:00:00";

            // Progress Bar Background
            GameObject barBg = new GameObject("ProgressBar_BG", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(topPanel.transform, false);
            RectTransform barBgRect = barBg.GetComponent<RectTransform>();
            barBgRect.anchorMin = new Vector2(0.5f, 0f);
            barBgRect.anchorMax = new Vector2(0.5f, 0f);
            barBgRect.pivot = new Vector2(0.5f, 0f);
            barBgRect.anchoredPosition = new Vector2(0f, 10f);
            barBgRect.sizeDelta = new Vector2(340f, 8f);
            barBg.GetComponent<Image>().color = new Color(0.10f, 0.15f, 0.22f);

            // Progress Bar Fill Image
            GameObject barFill = new GameObject("ProgressBar_Fill", typeof(RectTransform), typeof(Image));
            barFill.transform.SetParent(barBg.transform, false);
            RectTransform fillRect = barFill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.sizeDelta = Vector2.zero;
            progressRouteImage = barFill.GetComponent<Image>();
            progressRouteImage.type = Image.Type.Filled;
            progressRouteImage.fillMethod = Image.FillMethod.Horizontal;
            progressRouteImage.fillOrigin = 0;
            progressRouteImage.fillAmount = 0f;
            progressRouteImage.color = new Color(0f, 0.9f, 1f); // Glowing Cyan
        }
    }

    private void HandleTransitStarted()
    {
        ShowTransitHUD();
    }

    private void HandleTransitCompleted()
    {
        ShowPlanetaryHUD();
    }
}
