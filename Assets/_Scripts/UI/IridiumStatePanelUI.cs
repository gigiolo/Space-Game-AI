// --- File: _Scripts\UI\IridiumStatePanelUI.cs ---
using System;
using System.Collections.Generic;
using BreakInfinity;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Controller essenziale del pannello "Iridium_state_panel".
/// Mostra:
/// 1. Livello di riempimento del serbatoio (valore attuale / capacità e barra percentuale).
/// 2. Flusso orario di Iridio proveniente dalle colonie attive (+X / h).
/// 3. Elenco dinamico dei prossimi 3-4 convogli in arrivo (le righe scalano man mano che i convogli arrivano).
/// </summary>
public class IridiumStatePanelUI : MonoBehaviour, IPointerClickHandler
{
    [Serializable]
    public class ConvoyRowUI
    {
        public GameObject root;
        public TextMeshProUGUI colonyNameText;
        public TextMeshProUGUI amountText;
        public TextMeshProUGUI etaText;
    }

    private struct ConvoyEntry
    {
        public string colonyName;
        public int amount;
        public float remainingSeconds;
        public bool isArrivingNow;
        public bool isQueued;
    }

    private static IridiumStatePanelUI _instance;
    public static IridiumStatePanelUI Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<IridiumStatePanelUI>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [Header("--- RIFERIMENTI PANNELLO ---")]
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private RectTransform windowRect;
    [SerializeField] private RectTransform contentAreaRect;
    [SerializeField] private Button closeButton;

    [Header("--- 1. SERBATOIO IRIDIO ---")]
    [SerializeField] private TextMeshProUGUI tankValueText;
    [SerializeField] private Slider tankFillSlider;
    [SerializeField] private TextMeshProUGUI tankPercentText;

    [Header("--- 2. FLUSSO ORARIO COLONIE ---")]
    [SerializeField] private GameObject flowCard;
    [SerializeField] private TextMeshProUGUI hourlyFlowValueText;

    [Header("--- 3. PROSSIMI CONVOGLI ---")]
    [SerializeField] private GameObject convoysCard;
    [SerializeField] private ConvoyRowUI[] convoyRows = new ConvoyRowUI[4];
    [SerializeField] private TextMeshProUGUI emptyConvoysText;
    [SerializeField] private float defaultApproachDuration = 25f;

    [Header("--- COLORI & AGGIORNAMENTO ---")]
    [SerializeField] private Color arrivingStatusColor = new Color(0.25f, 1f, 0.55f, 1f);
    [SerializeField] private Color queuedStatusColor = new Color(1f, 0.82f, 0.3f, 1f);
    [SerializeField] private Color countdownStatusColor = new Color(0.78f, 0.88f, 1f, 1f);
    [Range(0.05f, 1f)]
    [SerializeField] private float refreshInterval = 0.2f;

    private float _refreshTimer = 0f;
    private float _lastToggleTime = -1f;
    private bool _isOpenedByClick = false;

    private readonly List<CargoShipManager.ActiveOrQueuedConvoyInfo> _activeBuffer =
        new List<CargoShipManager.ActiveOrQueuedConvoyInfo>(8);
    private readonly List<DroneManager.ScheduledColonyShipmentInfo> _scheduledBuffer =
        new List<DroneManager.ScheduledColonyShipmentInfo>(16);
    private readonly List<ConvoyEntry> _mergedConvoys = new List<ConvoyEntry>(24);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        var inst = Instance;
        if (inst != null)
        {
            inst.EnsureReferences();
            inst.SetupButtons();
        }
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        var inst = Instance;
        if (inst != null)
        {
            inst.EnsureReferences();
            inst.SetupButtons();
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
            Destroy(gameObject);
            return;
        }

        if (menuPanel == null)
        {
            menuPanel = gameObject;
        }

        EnsureReferences();
        SetupButtons();
    }

    private void Start()
    {
        if (menuPanel == null)
        {
            menuPanel = gameObject;
        }

        EnsureReferences();
        SetupButtons();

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

        RefreshAll();
    }

    private void OnEnable()
    {
        EnsureReferences();
        SetupButtons();
        SubscribeEvents();
        _refreshTimer = 0f;
        RefreshAll();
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
        if (menuPanel == null || !menuPanel.activeSelf) return;

        _refreshTimer += Time.unscaledDeltaTime;
        if (_refreshTimer >= refreshInterval)
        {
            _refreshTimer = 0f;
            RefreshAll();
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || menuPanel == null) return;

        // Chiude il pannello quando si clicca sullo sfondo esterno alla Window
        if (eventData.pointerCurrentRaycast.gameObject == menuPanel)
        {
            ClosePanel();
        }
    }

    private void EnsureReferences()
    {
        if (menuPanel == null) menuPanel = gameObject;

        if (windowRect == null)
        {
            Transform win = transform.Find("Window");
            if (win != null) windowRect = win.GetComponent<RectTransform>();
        }

        if (contentAreaRect == null && windowRect != null)
        {
            Transform ca = windowRect.Find("Content_Area");
            if (ca != null) contentAreaRect = ca.GetComponent<RectTransform>();
        }

        if (flowCard == null)
        {
            if (contentAreaRect != null)
            {
                Transform fc = contentAreaRect.Find("Flow_Card");
                if (fc != null) flowCard = fc.gameObject;
            }
            if (flowCard == null && hourlyFlowValueText != null && hourlyFlowValueText.transform.parent != null)
            {
                flowCard = hourlyFlowValueText.transform.parent.gameObject;
            }
        }

        if (convoysCard == null)
        {
            if (contentAreaRect != null)
            {
                Transform cc = contentAreaRect.Find("Convoys_Card");
                if (cc != null) convoysCard = cc.gameObject;
            }
            if (convoysCard == null && emptyConvoysText != null && emptyConvoysText.transform.parent != null)
            {
                convoysCard = emptyConvoysText.transform.parent.gameObject;
            }
        }

        if (closeButton == null && windowRect != null)
        {
            Transform btn = windowRect.Find("BTN_Collect") ?? windowRect.Find("BTN_Close");
            if (btn != null) closeButton = btn.GetComponent<Button>();
        }
    }

    private void SetupButtons()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(ClosePanel);
            closeButton.onClick.AddListener(ClosePanel);
        }
    }

    private void SubscribeEvents()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated -= RefreshAll;
            GameManager.Instance.OnEconomyUpdated += RefreshAll;
            GameManager.Instance.OnStatisticsUpdated -= RefreshAll;
            GameManager.Instance.OnStatisticsUpdated += RefreshAll;
        }

        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.OnSectorColonized -= OnSectorChanged;
            DroneManager.Instance.OnSectorColonized += OnSectorChanged;
            DroneManager.Instance.OnColonyShipmentDelivered -= OnShipmentDelivered;
            DroneManager.Instance.OnColonyShipmentDelivered += OnShipmentDelivered;
        }
    }

    private void UnsubscribeEvents()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated -= RefreshAll;
            GameManager.Instance.OnStatisticsUpdated -= RefreshAll;
        }

        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.OnSectorColonized -= OnSectorChanged;
            DroneManager.Instance.OnColonyShipmentDelivered -= OnShipmentDelivered;
        }
    }

    private void OnSectorChanged(SectorTargetSO _) => RefreshAll();
    private void OnShipmentDelivered(SectorTargetSO _, int __) => RefreshAll();

    public void RefreshAll()
    {
        RefreshTankFill();
        int perHour = RefreshHourlyFlow();
        int convoyCount = RefreshUpcomingConvoys();
        UpdateColonySectionsVisibility(convoyCount > 0 || perHour > 0);
    }

    private void UpdateColonySectionsVisibility(bool showColonySections)
    {
        bool layoutChanged = false;

        if (flowCard != null && flowCard.activeSelf != showColonySections)
        {
            flowCard.SetActive(showColonySections);
            layoutChanged = true;
        }

        if (convoysCard != null && convoysCard.activeSelf != showColonySections)
        {
            convoysCard.SetActive(showColonySections);
            layoutChanged = true;
        }

        if (layoutChanged)
        {
            if (contentAreaRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentAreaRect);
            if (windowRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(windowRect);
            UIBorderSyncer borderSyncer = GetComponentInChildren<UIBorderSyncer>(true);
            if (borderSyncer != null) borderSyncer.SyncBorder();
        }
    }

    private void RefreshTankFill()
    {
        BigDouble current = 0;
        if (GameManager.Instance != null)
        {
            current = GameManager.Instance.PureIridium;
        }
        else if (IridiumVaultController.Instance != null)
        {
            current = IridiumVaultController.Instance.CurrentStoredIridium;
        }

        int maxCap = IridiumVaultController.Instance != null
            ? Mathf.Max(1, IridiumVaultController.Instance.MaxCapacity)
            : 1000;

        float ratio = 0f;
        if (IridiumVaultController.Instance != null)
        {
            ratio = IridiumVaultController.Instance.FillRatio;
        }
        else if (current > 0)
        {
            ratio = current >= maxCap ? 1f : Mathf.Clamp01((float)(current / new BigDouble(maxCap)).ToDouble());
        }

        if (tankFillSlider != null)
        {
            tankFillSlider.minValue = 0f;
            tankFillSlider.maxValue = 1f;
            tankFillSlider.value = ratio;
        }

        if (tankValueText != null)
        {
            string currentStr = FormatIridiumAmount(current);
            string capStr = maxCap.ToString("N0");
            tankValueText.text = $"{currentStr} / {capStr}";
        }

        if (tankPercentText != null)
        {
            tankPercentText.text = $"{Mathf.RoundToInt(ratio * 100f)}%";
        }
    }

    private int RefreshHourlyFlow()
    {
        int perHour = DroneManager.Instance != null
            ? DroneManager.Instance.GetTotalPassiveIridiumPerHour()
            : 0;

        if (hourlyFlowValueText != null)
        {
            hourlyFlowValueText.text = perHour > 0 ? $"+{perHour:N0} / h" : "0 / h";
        }

        return perHour;
    }

    private int RefreshUpcomingConvoys()
    {
        _mergedConvoys.Clear();
        _activeBuffer.Clear();
        _scheduledBuffer.Clear();

        float approachDuration = defaultApproachDuration;
        if (CargoShipManager.Instance != null)
        {
            if (CargoShipManager.Instance.ActiveCargoShip != null)
            {
                approachDuration = CargoShipManager.Instance.ActiveCargoShip.ApproachDuration;
            }
            CargoShipManager.Instance.GetActiveAndQueuedConvoys(_activeBuffer);
        }

        for (int i = 0; i < _activeBuffer.Count; i++)
        {
            var c = _activeBuffer[i];
            bool arrivingNow = !c.isQueued &&
                               (c.state == CargoShipFlight.CargoState.Hovering ||
                                c.state == CargoShipFlight.CargoState.Discharging);

            _mergedConvoys.Add(new ConvoyEntry
            {
                colonyName = c.colonyName,
                amount = c.iridiumAmount,
                remainingSeconds = arrivingNow ? 0f : Mathf.Max(0f, c.remainingSeconds),
                isArrivingNow = arrivingNow,
                isQueued = c.isQueued
            });
        }

        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.GetScheduledColonyShipments(_scheduledBuffer, approachDuration);
            for (int i = 0; i < _scheduledBuffer.Count; i++)
            {
                var s = _scheduledBuffer[i];
                _mergedConvoys.Add(new ConvoyEntry
                {
                    colonyName = s.colonyName,
                    amount = s.iridiumAmount,
                    remainingSeconds = Mathf.Max(0f, s.remainingSeconds),
                    isArrivingNow = false,
                    isQueued = false
                });
            }
        }

        _mergedConvoys.Sort((a, b) =>
        {
            if (a.isArrivingNow != b.isArrivingNow) return a.isArrivingNow ? -1 : 1;
            return a.remainingSeconds.CompareTo(b.remainingSeconds);
        });

        int visibleCount = convoyRows != null ? Mathf.Min(convoyRows.Length, _mergedConvoys.Count) : 0;

        if (convoyRows != null)
        {
            for (int i = 0; i < convoyRows.Length; i++)
            {
                ConvoyRowUI row = convoyRows[i];
                if (row == null || row.root == null) continue;

                if (i < visibleCount)
                {
                    if (!row.root.activeSelf) row.root.SetActive(true);
                    ApplyRow(row, _mergedConvoys[i]);
                }
                else
                {
                    if (row.root.activeSelf) row.root.SetActive(false);
                }
            }
        }

        if (emptyConvoysText != null)
        {
            bool showEmpty = visibleCount == 0;
            if (emptyConvoysText.gameObject.activeSelf != showEmpty)
            {
                emptyConvoysText.gameObject.SetActive(showEmpty);
            }
        }

        return visibleCount;
    }

    private void ApplyRow(ConvoyRowUI row, ConvoyEntry entry)
    {
        if (row.colonyNameText != null)
        {
            row.colonyNameText.text = entry.colonyName;
        }

        if (row.amountText != null)
        {
            row.amountText.text = $"+{entry.amount:N0}";
        }

        if (row.etaText != null)
        {
            if (entry.isArrivingNow)
            {
                row.etaText.text = "In scarico";
                row.etaText.color = arrivingStatusColor;
            }
            else if (entry.isQueued)
            {
                row.etaText.text = $"~{FormatCountdown(entry.remainingSeconds)}";
                row.etaText.color = queuedStatusColor;
            }
            else
            {
                row.etaText.text = FormatCountdown(entry.remainingSeconds);
                row.etaText.color = countdownStatusColor;
            }
        }
    }

    private static string FormatIridiumAmount(BigDouble value)
    {
        if (value < 1000)
        {
            return value.ToDouble().ToString("N0");
        }
        if (value < 100000)
        {
            return value.ToDouble().ToString("N0");
        }
        return NumberFormatter.Format(value, 1);
    }

    private static string FormatCountdown(float seconds)
    {
        if (seconds <= 0.5f) return "00:00";
        TimeSpan ts = TimeSpan.FromSeconds(Mathf.CeilToInt(seconds));
        if (ts.TotalHours >= 1)
        {
            return $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
        }
        return $"{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    public void OpenPanel()
    {
        _isOpenedByClick = true;
        _lastToggleTime = Time.unscaledTime;

        if (menuPanel == null) menuPanel = gameObject;
        if (menuPanel == null) return;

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

        RefreshAll();
    }

    public void ClosePanel()
    {
        _lastToggleTime = Time.unscaledTime;

        if (menuPanel == null) menuPanel = gameObject;
        if (menuPanel == null) return;

        UIPopupEffect popup = menuPanel.GetComponent<UIPopupEffect>();
        if (popup != null)
        {
            popup.Close();
        }
        else
        {
            menuPanel.SetActive(false);
        }
    }

    public void TogglePanel()
    {
        if (Time.unscaledTime - _lastToggleTime < 0.25f) return;
        _lastToggleTime = Time.unscaledTime;

        if (menuPanel == null) menuPanel = gameObject;
        if (menuPanel == null) return;

        UIPopupEffect popup = menuPanel.GetComponent<UIPopupEffect>();
        bool isOpen = menuPanel.activeSelf && (popup == null || !popup.IsClosing);

        if (isOpen)
        {
            ClosePanel();
        }
        else
        {
            OpenPanel();
        }
    }

    public void Open() => OpenPanel();
    public void Close() => ClosePanel();
    public void Toggle() => TogglePanel();

    public static void OpenIridiumPanel()
    {
        if (Instance != null) Instance.OpenPanel();
    }

    public static void CloseIridiumPanel()
    {
        if (Instance != null) Instance.ClosePanel();
    }

    public static void ToggleIridiumPanel()
    {
        if (Instance != null) Instance.TogglePanel();
    }
}
