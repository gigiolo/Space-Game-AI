using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Popup di conferma per il Trasferimento Orbitale / Prestigio in "Space Inc."
/// Mostra il pianeta di destinazione, il tempo stimato di percorrenza e
/// un avviso dinamico nel caso in cui vi siano sonde ancora in volo che verrebbero abbandonate.
/// </summary>
public class TransitConfirmationModalUI : MonoBehaviour
{
    public static TransitConfirmationModalUI Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<TransitConfirmationModalUI>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static TransitConfirmationModalUI _instance;
    private static bool _isApplicationQuitting = false;

    [Header("--- ELEMENTI DI ROOT ---")]
    [Tooltip("Pannello root o GameObject contenitore della modale.")]
    [SerializeField] private GameObject modalRoot;

    [Header("--- TESTI INFORMATIVI ---")]
    [Tooltip("Titolo della modale (Default: TRASFERIMENTO ORBITALE).")]
    [SerializeField] private TextMeshProUGUI titleText;

    [Tooltip("Testo descrittivo del viaggio e tempo stimato.")]
    [SerializeField] private TextMeshProUGUI messageText;

    [Header("--- AVVISO SONDE IN VOLO ---")]
    [Tooltip("Contenitore o riga dell'avviso sonde (visibile solo se vi sono sonde in volo).")]
    [SerializeField] private GameObject probeWarningGroup;

    [Tooltip("Testo dell'avviso di abbandono sonde.")]
    [SerializeField] private TextMeshProUGUI probeWarningText;

    [Header("--- PULSANTI DI CONTROLLO ---")]
    [Tooltip("Pulsante ANNULLA per chiudere il popup.")]
    [SerializeField] private Button cancelButton;

    [Tooltip("Pulsante CONFERMA per avviare il viaggio.")]
    [SerializeField] private Button confirmButton;

    [Tooltip("Pulsante opzionale di chiusura 'X'.")]
    [SerializeField] private Button closeButton;

    // Callbacks runtime
    private Action _onConfirmCallback;
    private Action _onCancelCallback;

    /// <summary>
    /// Indica se la modale e' attualmente visualizzata a schermo.
    /// </summary>
    public bool IsOpen => modalRoot != null && modalRoot.activeSelf;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        _isApplicationQuitting = false;

        EnsureUIElements();
        SetupButtons();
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

    private void Start()
    {
        // Se all'avvio la modale non e' stata esplicitamente richiesta, assicuriamoci sia chiusa
        if (_onConfirmCallback == null && modalRoot != null)
        {
            modalRoot.SetActive(false);
        }
    }

    private void EnsureUIElements()
    {
        if (modalRoot != null && confirmButton != null) return;

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            canvas = FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                transform.SetParent(canvas.transform, false);
            }
        }

        if (modalRoot == null)
        {
            // Crea overlay a schermo intero
            modalRoot = new GameObject("TransitModal_Overlay", typeof(RectTransform), typeof(Image));
            modalRoot.transform.SetParent(transform, false);
            RectTransform overlayRect = modalRoot.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.sizeDelta = Vector2.zero;
            Image overlayImg = modalRoot.GetComponent<Image>();
            overlayImg.color = new Color(0.01f, 0.02f, 0.05f, 0.85f);

            // Trova font
            TMP_FontAsset baseFont = FindFirstObjectByType<TextMeshProUGUI>()?.font;

            // Box finestra centrale
            GameObject boxObj = new GameObject("DialogBox", typeof(RectTransform), typeof(Image));
            boxObj.transform.SetParent(modalRoot.transform, false);
            RectTransform boxRect = boxObj.GetComponent<RectTransform>();
            boxRect.anchorMin = new Vector2(0.5f, 0.5f);
            boxRect.anchorMax = new Vector2(0.5f, 0.5f);
            boxRect.pivot = new Vector2(0.5f, 0.5f);
            boxRect.sizeDelta = new Vector2(620f, 380f);
            Image boxImg = boxObj.GetComponent<Image>();
            boxImg.color = new Color(0.06f, 0.10f, 0.16f, 0.98f);

            // Titolo
            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(boxObj.transform, false);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -25f);
            titleRect.sizeDelta = new Vector2(-40f, 40f);
            titleText = titleObj.GetComponent<TextMeshProUGUI>();
            if (baseFont != null) titleText.font = baseFont;
            titleText.text = "TRASFERIMENTO ORBITALE";
            titleText.fontSize = 24;
            titleText.fontStyle = FontStyles.Bold;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.color = new Color(0f, 0.85f, 1f);

            // Messaggio principale
            GameObject msgObj = new GameObject("MessageText", typeof(RectTransform), typeof(TextMeshProUGUI));
            msgObj.transform.SetParent(boxObj.transform, false);
            RectTransform msgRect = msgObj.GetComponent<RectTransform>();
            msgRect.anchorMin = new Vector2(0f, 0.5f);
            msgRect.anchorMax = new Vector2(1f, 0.5f);
            msgRect.pivot = new Vector2(0.5f, 0.5f);
            msgRect.anchoredPosition = new Vector2(0f, 45f);
            msgRect.sizeDelta = new Vector2(-60f, 70f);
            messageText = msgObj.GetComponent<TextMeshProUGUI>();
            if (baseFont != null) messageText.font = baseFont;
            messageText.fontSize = 17;
            messageText.alignment = TextAlignmentOptions.Center;
            messageText.color = Color.white;

            // Avviso sonde
            probeWarningGroup = new GameObject("ProbeWarningGroup", typeof(RectTransform));
            probeWarningGroup.transform.SetParent(boxObj.transform, false);
            RectTransform warnRect = probeWarningGroup.GetComponent<RectTransform>();
            warnRect.anchorMin = new Vector2(0f, 0.5f);
            warnRect.anchorMax = new Vector2(1f, 0.5f);
            warnRect.pivot = new Vector2(0.5f, 0.5f);
            warnRect.anchoredPosition = new Vector2(0f, -25f);
            warnRect.sizeDelta = new Vector2(-60f, 55f);

            GameObject warnTextObj = new GameObject("ProbeWarningText", typeof(RectTransform), typeof(TextMeshProUGUI));
            warnTextObj.transform.SetParent(probeWarningGroup.transform, false);
            RectTransform wtRect = warnTextObj.GetComponent<RectTransform>();
            wtRect.anchorMin = Vector2.zero;
            wtRect.anchorMax = Vector2.one;
            wtRect.sizeDelta = Vector2.zero;
            probeWarningText = warnTextObj.GetComponent<TextMeshProUGUI>();
            if (baseFont != null) probeWarningText.font = baseFont;
            probeWarningText.fontSize = 15;
            probeWarningText.fontStyle = FontStyles.Bold;
            probeWarningText.alignment = TextAlignmentOptions.Center;
            probeWarningText.color = new Color(1f, 0.65f, 0.15f);

            // Pulsanti container
            GameObject btnRow = new GameObject("ButtonRow", typeof(RectTransform));
            btnRow.transform.SetParent(boxObj.transform, false);
            RectTransform rowRect = btnRow.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 0f);
            rowRect.anchorMax = new Vector2(1f, 0f);
            rowRect.pivot = new Vector2(0.5f, 0f);
            rowRect.anchoredPosition = new Vector2(0f, 30f);
            rowRect.sizeDelta = new Vector2(-60f, 50f);

            // Pulsante ANNULLA
            GameObject cancelObj = new GameObject("CancelButton", typeof(RectTransform), typeof(Image), typeof(Button));
            cancelObj.transform.SetParent(btnRow.transform, false);
            RectTransform cRect = cancelObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.1f, 0f);
            cRect.anchorMax = new Vector2(0.45f, 1f);
            cRect.sizeDelta = Vector2.zero;
            cancelObj.GetComponent<Image>().color = new Color(0.22f, 0.28f, 0.35f);
            cancelButton = cancelObj.GetComponent<Button>();

            GameObject cancelTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            cancelTxtObj.transform.SetParent(cancelObj.transform, false);
            RectTransform ctRect = cancelTxtObj.GetComponent<RectTransform>();
            ctRect.anchorMin = Vector2.zero;
            ctRect.anchorMax = Vector2.one;
            ctRect.sizeDelta = Vector2.zero;
            var ct = cancelTxtObj.GetComponent<TextMeshProUGUI>();
            if (baseFont != null) ct.font = baseFont;
            ct.text = "ANNULLA";
            ct.fontSize = 16;
            ct.fontStyle = FontStyles.Bold;
            ct.alignment = TextAlignmentOptions.Center;
            ct.color = Color.white;

            // Pulsante CONFERMA
            GameObject confirmObj = new GameObject("ConfirmButton", typeof(RectTransform), typeof(Image), typeof(Button));
            confirmObj.transform.SetParent(btnRow.transform, false);
            RectTransform cfRect = confirmObj.GetComponent<RectTransform>();
            cfRect.anchorMin = new Vector2(0.55f, 0f);
            cfRect.anchorMax = new Vector2(0.9f, 1f);
            cfRect.sizeDelta = Vector2.zero;
            confirmObj.GetComponent<Image>().color = new Color(0f, 0.6f, 0.75f);
            confirmButton = confirmObj.GetComponent<Button>();

            GameObject confirmTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            confirmTxtObj.transform.SetParent(confirmObj.transform, false);
            RectTransform cftRect = confirmTxtObj.GetComponent<RectTransform>();
            cftRect.anchorMin = Vector2.zero;
            cftRect.anchorMax = Vector2.one;
            cftRect.sizeDelta = Vector2.zero;
            var cft = confirmTxtObj.GetComponent<TextMeshProUGUI>();
            if (baseFont != null) cft.font = baseFont;
            cft.text = "CONFERMA";
            cft.fontSize = 16;
            cft.fontStyle = FontStyles.Bold;
            cft.alignment = TextAlignmentOptions.Center;
            cft.color = Color.white;
        }
    }

    private void SetupButtons()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(HandleConfirmClicked);
        }

        if (cancelButton != null)
        {
            cancelButton.onClick.RemoveAllListeners();
            cancelButton.onClick.AddListener(HandleCancelClicked);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(HandleCancelClicked);
        }
    }

    /// <summary>
    /// Apre la modale di conferma con i dati di volo e lo stato delle sonde.
    /// </summary>
    /// <param name="targetPlanetName">Nome del pianeta di destinazione (es. "Marte").</param>
    /// <param name="durationSeconds">Durata prevista del viaggio in secondi.</param>
    /// <param name="activeProbesCount">Numero di sonde attualmente attive in volo.</param>
    /// <param name="onConfirm">Callback eseguito se il giocatore conferma.</param>
    /// <param name="onCancel">Callback facoltativo eseguito se il giocatore annulla.</param>
    public void Show(string targetPlanetName, float durationSeconds, int activeProbesCount, Action onConfirm, Action onCancel = null)
    {
        EnsureUIElements();
        SetupButtons();

        _onConfirmCallback = onConfirm;
        _onCancelCallback = onCancel;

        // 1. Titolo
        if (titleText != null)
        {
            titleText.text = "ATTIVAZIONE VARCO SPAZIOTEMPORALE";
        }

        // 2. Testo principale formattato (salto diretto senza tempi d'attesa; le sonde in volo proseguono)
        string planetDisplayName = string.IsNullOrEmpty(targetPlanetName) ? "Nuovo Pianeta" : targetPlanetName;
        if (messageText != null)
        {
            messageText.text = $"Attivare il Varco Spaziotemporale verso {planetDisplayName}?\nEnergia locale, Emettitori e Ricerche di superficie verranno azzerati (Stazione Orbitale, Iridio Puro, Teorie e Sonde in volo restano attivi).";
        }

        // 3. Nascondi eventuale avviso abbandono sonde (non vengono più interrotte)
        if (probeWarningGroup != null)
        {
            probeWarningGroup.SetActive(false);
        }

        if (probeWarningText != null)
        {
            probeWarningText.gameObject.SetActive(false);
        }

        // 5. Apertura pannello visivo
        if (modalRoot != null)
        {
            modalRoot.SetActive(true);
        }
    }

    /// <summary>
    /// Chiude la modale di conferma.
    /// </summary>
    public void CloseModal()
    {
        if (modalRoot != null)
        {
            modalRoot.SetActive(false);
        }

        _onConfirmCallback = null;
        _onCancelCallback = null;
    }

    private void HandleConfirmClicked()
    {
        Action confirmAction = _onConfirmCallback;
        CloseModal();

        if (confirmAction != null)
        {
            confirmAction.Invoke();
        }
        else if (InterplanetaryTransitManager.Instance != null)
        {
            InterplanetaryTransitManager.Instance.ExecuteTransitLaunch();
        }
    }

    private void HandleCancelClicked()
    {
        Action cancelAction = _onCancelCallback;
        CloseModal();
        cancelAction?.Invoke();
    }
}
