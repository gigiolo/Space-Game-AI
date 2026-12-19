// --- File: _Scripts\UI\CreditsUI.cs ---
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controller per il pannello "Crediti", analogo a StatisticsUI.
/// Gestisce apertura, chiusura, registrazione in UIManager e ritorno al menu Opzioni.
/// </summary>
public class CreditsUI : MonoBehaviour
{
    private static CreditsUI _instance;
    public static CreditsUI Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<CreditsUI>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [Header("--- RIFERIMENTI PANNELLO ---")]
    [Tooltip("Il GameObject radice del pannello crediti (se non assegnato, usa questo GameObject).")]
    [SerializeField] private GameObject menuPanel;

    [Header("--- PULSANTI (Opzionali) ---")]
    [Tooltip("Pulsante per chiudere il pannello.")]
    [SerializeField] private Button closeButton;

    [Tooltip("Pulsante opzionale per aprire il pannello (se presente in scena).")]
    [SerializeField] private Button openButton;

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
        var credits = Instance;
        if (credits != null)
        {
            credits.EnsureMenuRegistered();
            credits.SetupButtonListeners();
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
            Debug.LogWarning("[CreditsUI] Rilevata istanza duplicata di CreditsUI. Distruzione del duplicato.");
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

            EnsureMenuRegistered();
        }

        HookPopupClosedEvent();
        SetupButtonListeners();
    }

    private void EnsureMenuRegistered()
    {
        GameObject target = menuPanel != null ? menuPanel : gameObject;
        if (target != null && UIManager.Instance != null)
        {
            UIManager.Instance.RegisterMenu(target);
        }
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
            openButton.onClick.AddListener(OpenPanel);
        }
    }

    private void OnEnable()
    {
        HookPopupClosedEvent();
        SetupButtonListeners();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    /// <summary>
    /// Apre il pannello dei crediti, chiudendo eventuali altri menu aperti.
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
            menuPanel.transform.SetAsLastSibling();

            if (UIManager.Instance != null)
            {
                UIManager.Instance.EnsureBottomPanelOnTop();
            }

            CanvasGroup cg = menuPanel.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
        }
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
    /// Chiude il pannello dei crediti.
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

    // --- Alias per compatibilita' con Inspector di Unity ---

    public void ToggleMenu() => TogglePanel();
    public void OpenMenu() => OpenPanel();
    public void CloseMenu() => ClosePanel();

    public void Toggle() => TogglePanel();
    public void Open() => OpenPanel();
    public void Close() => ClosePanel();

    public static void OpenCredits()
    {
        if (Instance != null) Instance.OpenPanel();
    }

    public static void CloseCredits()
    {
        if (Instance != null) Instance.ClosePanel();
    }

    public static void ToggleCredits()
    {
        if (Instance != null) Instance.TogglePanel();
    }
}
