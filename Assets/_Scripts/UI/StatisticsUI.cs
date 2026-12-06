// --- File: _Scripts\UI\StatisticsUI.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Controller per il pannello "Statistiche".
/// Espone i collegamenti per visualizzare:
/// 1. Energia complessiva prodotta nell'attuale pianeta (si azzera con il cambio pianeta o reset quantico)
/// 2. Energia totale prodotta dall'inizio del gioco (permanente attraverso rinascite e viaggi)
/// 3. Numero totale di asteroidi abbattuti
/// 4. Numero totale di sonde inviate
/// 5. Quantità di guadagno di Iridio Puro all'ora (dalla rete di avamposti colonizzati)
/// 6. Destinazioni delle sonde Esplorate (scansione completata al 100%)
/// 7. Destinazioni delle sonde Colonizzate (avamposti insediati)
/// </summary>
public class StatisticsUI : MonoBehaviour
{
    private static StatisticsUI _instance;
    public static StatisticsUI Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<StatisticsUI>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [Header("--- RIFERIMENTI PANNELLO ---")]
    [Tooltip("Il GameObject radice del pannello statistiche (se non assegnato, usa questo GameObject).")]
    [SerializeField] private GameObject menuPanel;

    [Header("--- TESTI NUMERICI STATISTICHE ---")]
    [Tooltip("Testo per l'energia totale prodotta sull'attuale corpo celeste.")]
    [SerializeField] private TextMeshProUGUI currentPlanetEnergyText;

    [Tooltip("Testo per l'energia complessiva prodotta dall'inizio del gioco.")]
    [SerializeField] private TextMeshProUGUI totalEnergyText;

    [Tooltip("Testo per il totale degli asteroidi distrutti / abbattuti.")]
    [SerializeField] private TextMeshProUGUI asteroidsDestroyedText;

    [Tooltip("Testo per il numero totale di sonde spaziali lanciate.")]
    [SerializeField] private TextMeshProUGUI probesSentText;

    [Tooltip("Testo per la quantita' di guadagno di Iridio Puro all'ora.")]
    [SerializeField] private TextMeshProUGUI iridiumPerHourText;

    [Tooltip("Testo per il numero di destinazioni delle sonde esplorate/cartografate al 100%.")]
    [SerializeField] private TextMeshProUGUI exploredDestinationsText;

    [Tooltip("Testo per il numero di destinazioni delle sonde colonizzate con successo.")]
    [SerializeField] private TextMeshProUGUI colonizedDestinationsText;

    [Header("--- PULSANTI (Opzionali) ---")]
    [Tooltip("Pulsante opzionale per chiudere il pannello.")]
    [SerializeField] private Button closeButton;

    [Tooltip("Pulsante opzionale per aprire il pannello (se presente in scena).")]
    [SerializeField] private Button openButton;

    [Header("--- FORMATTAZIONE & OPZIONI ---")]
    [Tooltip("Prefisso opzionale per l'energia pianeta attuale (es. '' oppure 'Pianeta: ').")]
    [SerializeField] private string currentPlanetEnergyPrefix = "";

    [Tooltip("Prefisso opzionale per l'energia totale di gioco.")]
    [SerializeField] private string totalEnergyPrefix = "";

    [Tooltip("Prefisso opzionale per gli asteroidi abbattuti.")]
    [SerializeField] private string asteroidsPrefix = "";

    [Tooltip("Prefisso opzionale per le sonde inviate.")]
    [SerializeField] private string probesPrefix = "";

    [Tooltip("Prefisso opzionale per l'Iridio all'ora (es. '+' o '').")]
    [SerializeField] private string iridiumPerHourPrefix = "";

    [Tooltip("Suffisso opzionale per l'Iridio all'ora (es. '/h' o ' Iridio/h').")]
    [SerializeField] private string iridiumPerHourSuffix = "/h";

    [Tooltip("Prefisso opzionale per le destinazioni esplorate.")]
    [SerializeField] private string exploredPrefix = "";

    [Tooltip("Prefisso opzionale per le destinazioni colonizzate.")]
    [SerializeField] private string colonizedPrefix = "";

    [Tooltip("Se true, mostra il formato 'X / Totale' (es. '3 / 12'). Se false, mostra solo il valore numerico.")]
    [SerializeField] private bool showDestinationsRatio = false;

    [Tooltip("Decimali da mostrare per i valori di energia formattati (default 2).")]
    [Range(0, 4)]
    [SerializeField] private int energyDecimals = 2;

    [Tooltip("Frequenza di aggiornamento a schermo mentre il pannello e' visibile (in secondi).")]
    [Range(0.05f, 1f)]
    [SerializeField] private float refreshInterval = 0.1f;

    private float _refreshTimer = 0f;
    private bool _isOpenedByClick = false;
    private bool _returnToOptionsOnClose = false;
    private float _lastToggleTime = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        RebindAndHook();
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        RebindAndHook();
    }

    public static void RebindAndHook()
    {
        var stats = Instance;
        if (stats != null)
        {
            stats.SetupButtonListeners();
        }
    }

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Debug.LogWarning("[StatisticsUI] Rilevata istanza duplicata di StatisticsUI. Distruzione del duplicato.");
            Destroy(gameObject);
            return;
        }

        if (menuPanel == null)
        {
            menuPanel = gameObject;
        }

        HookPopupClosedEvent();
        SetupButtonListeners();
    }

    private void Start()
    {
        if (menuPanel == null)
        {
            menuPanel = gameObject;
        }

        if (menuPanel != null)
        {
            if (!_isOpenedByClick)
            {
                menuPanel.SetActive(false);
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.RegisterMenu(menuPanel);
            }
        }

        HookPopupClosedEvent();
        SetupButtonListeners();
        RefreshStats();
    }

    private void HookPopupClosedEvent()
    {
        GameObject target = menuPanel != null ? menuPanel : gameObject;
        UIPopupEffect popup = target.GetComponent<UIPopupEffect>();
        if (popup != null)
        {
            popup.onMenuClosed.RemoveListener(OnFullyClosed);
            popup.onMenuClosed.AddListener(OnFullyClosed);
        }
    }

    public void SetupButtonListeners()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(ClosePanel);
            closeButton.onClick.RemoveListener(CloseMenu);
            closeButton.onClick.AddListener(ClosePanel);
        }

        if (openButton != null)
        {
            openButton.onClick.RemoveListener(ToggleMenu);
            openButton.onClick.RemoveListener(TogglePanel);
            openButton.onClick.RemoveListener(OpenPanel);
            openButton.onClick.RemoveListener(OpenMenu);
            // Il pulsante di apertura deve invocare specificamente OpenPanel per evitare toggling accidentale nello stesso frame
            openButton.onClick.AddListener(OpenPanel);
        }
    }

    private void OnEnable()
    {
        HookPopupClosedEvent();
        SetupButtonListeners();
        SubscribeEvents();
        RefreshStats();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
        UnsubscribeEvents();
    }

    private void Update()
    {
        // Aggiorna periodicamente i valori in tempo reale mentre il pannello e' aperto
        if (menuPanel != null && menuPanel.activeSelf)
        {
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= refreshInterval)
            {
                _refreshTimer = 0f;
                RefreshStats();
            }
        }
    }

    private void SubscribeEvents()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated -= RefreshStats;
            GameManager.Instance.OnEconomyUpdated += RefreshStats;

            GameManager.Instance.OnStatisticsUpdated -= RefreshStats;
            GameManager.Instance.OnStatisticsUpdated += RefreshStats;
        }

        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.OnSectorColonized -= OnSectorStateChanged;
            DroneManager.Instance.OnSectorColonized += OnSectorStateChanged;
        }
    }

    private void UnsubscribeEvents()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated -= RefreshStats;
            GameManager.Instance.OnStatisticsUpdated -= RefreshStats;
        }

        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.OnSectorColonized -= OnSectorStateChanged;
        }
    }

    private void OnSectorStateChanged(SectorTargetSO target)
    {
        RefreshStats();
    }

    /// <summary>
    /// Aggiorna tutti i testi dell'interfaccia con i dati numerici correnti.
    /// </summary>
    public void RefreshStats()
    {
        if (GameManager.Instance == null) return;

        // 1. Energia prodotta nell'attuale pianeta
        if (currentPlanetEnergyText != null)
        {
            string formattedPlanetEnergy = GameManager.Instance.GetFormattedCurrentPlanetEnergy(energyDecimals);
            currentPlanetEnergyText.text = $"{currentPlanetEnergyPrefix}{formattedPlanetEnergy}";
        }

        // 2. Energia totale prodotta dall'inizio del gioco
        if (totalEnergyText != null)
        {
            string formattedTotalEnergy = GameManager.Instance.GetFormattedTotalEnergy(energyDecimals);
            totalEnergyText.text = $"{totalEnergyPrefix}{formattedTotalEnergy}";
        }

        // 3. Numero di asteroidi abbattuti
        if (asteroidsDestroyedText != null)
        {
            string formattedAsteroids = GameManager.Instance.GetFormattedAsteroidsDestroyed();
            asteroidsDestroyedText.text = $"{asteroidsPrefix}{formattedAsteroids}";
        }

        // 4. Sonde inviate
        if (probesSentText != null)
        {
            string formattedProbes = GameManager.Instance.GetFormattedProbesSent();
            probesSentText.text = $"{probesPrefix}{formattedProbes}";
        }

        // 5. Quantità di guadagno di Iridio all'ora
        if (iridiumPerHourText != null)
        {
            string formattedIridium = GameManager.Instance.GetFormattedIridiumPerHour();
            iridiumPerHourText.text = $"{iridiumPerHourPrefix}{formattedIridium}{iridiumPerHourSuffix}";
        }

        // 6. Destinazioni delle sonde Esplorate (100% scansionate)
        if (exploredDestinationsText != null)
        {
            string formattedExplored = GameManager.Instance.GetFormattedExploredDestinations(showDestinationsRatio);
            exploredDestinationsText.text = $"{exploredPrefix}{formattedExplored}";
        }

        // 7. Destinazioni delle sonde Colonizzate (avamposti insediati)
        if (colonizedDestinationsText != null)
        {
            string formattedColonized = GameManager.Instance.GetFormattedColonizedDestinations(showDestinationsRatio);
            colonizedDestinationsText.text = $"{colonizedPrefix}{formattedColonized}";
        }
    }

    /// <summary>
    /// Apre il pannello delle statistiche, chiudendo eventuali altri menu aperti.
    /// </summary>
    public void OpenPanel()
    {
        _isOpenedByClick = true;
        _lastToggleTime = Time.unscaledTime;

        if (menuPanel == null)
        {
            menuPanel = gameObject;
        }

        if (menuPanel != null)
        {
            // Se le Opzioni sono aperte, memorizziamo per riaprirle quando l'utente chiuderà questo pannello
            OptionsMenu optionsMenu = FindFirstObjectByType<OptionsMenu>(FindObjectsInactive.Include);
            if (optionsMenu != null && optionsMenu.panelVisuals != null && optionsMenu.panelVisuals.activeSelf)
            {
                _returnToOptionsOnClose = true;
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseAllMenusExcept(menuPanel);
            }

            menuPanel.SetActive(true);

            // Porta il pannello in primissimo piano visivo nel Canvas
            menuPanel.transform.SetAsLastSibling();
            if (UIManager.Instance != null)
            {
                UIManager.Instance.EnsureBottomPanelOnTop();
            }

            // Assicura che CanvasGroup abiliti l'interattività
            CanvasGroup cg = menuPanel.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
        }

        RefreshStats();
    }

    /// <summary>
    /// Metodo specifico per l'apertura dalle Opzioni (memorizza il ritorno su chiusura).
    /// </summary>
    public void OpenFromOptions()
    {
        _returnToOptionsOnClose = true;
        OpenPanel();
    }

    /// <summary>
    /// Chiude il pannello delle statistiche.
    /// </summary>
    public void ClosePanel()
    {
        _lastToggleTime = Time.unscaledTime;

        if (menuPanel == null)
        {
            menuPanel = gameObject;
        }

        if (menuPanel != null)
        {
            UIPopupEffect popup = menuPanel.GetComponent<UIPopupEffect>();
            if (popup != null)
            {
                popup.Close();
            }
            else
            {
                menuPanel.SetActive(false);
                OnFullyClosed();
            }
        }
    }

    /// <summary>
    /// Invocato quando l'animazione di chiusura del popup si conclude completamente.
    /// </summary>
    public void OnFullyClosed()
    {
        if (_returnToOptionsOnClose)
        {
            _returnToOptionsOnClose = false;
            OptionsMenu optionsMenu = FindFirstObjectByType<OptionsMenu>(FindObjectsInactive.Include);
            if (optionsMenu != null)
            {
                optionsMenu.ToggleMenu();
            }
        }
    }

    /// <summary>
    /// Alterna lo stato di apertura/chiusura del pannello.
    /// Include un controllo di debounce per impedire doppi click istantanei nello stesso frame.
    /// </summary>
    public void TogglePanel()
    {
        if (Time.unscaledTime - _lastToggleTime < 0.25f)
        {
            return;
        }
        _lastToggleTime = Time.unscaledTime;

        if (menuPanel == null)
        {
            menuPanel = gameObject;
        }

        if (menuPanel == null) return;

        UIPopupEffect popup = menuPanel.GetComponent<UIPopupEffect>();
        bool isPanelOpen = menuPanel.activeSelf && (popup == null || !popup.IsClosing);

        if (isPanelOpen)
        {
            ClosePanel();
        }
        else
        {
            OpenPanel();
        }
    }

    // --- Alias per la massima compatibilità con l'Inspector di Unity e gli altri sistemi ---

    public void ToggleMenu() => TogglePanel();
    public void OpenMenu() => OpenPanel();
    public void CloseMenu() => ClosePanel();

    public void Toggle() => TogglePanel();
    public void Open() => OpenPanel();
    public void Close() => ClosePanel();

    public static void OpenStats()
    {
        if (Instance != null) Instance.OpenPanel();
    }

    public static void CloseStats()
    {
        if (Instance != null) Instance.ClosePanel();
    }

    public static void ToggleStats()
    {
        if (Instance != null) Instance.TogglePanel();
    }
}
