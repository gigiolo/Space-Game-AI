using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Elemento visivo compatto per la notifica del prossimo cargo di iridio in arrivo.
/// Si inserisce nel LeftNotificationContainer utilizzando il prefab Side_Notification.
/// Mostra l'icona dell'iridio e visualizza nel campo di testo il conto alla rovescia (MM:SS o HH:MM:SS)
/// fino all'arrivo e attracco della nave cargo al deposito.
/// Se useVisibleThreshold è attivo (default: true), la capsula rimane nascosta se il tempo
/// di arrivo è superiore a 5 minuti (300s) e compare solo quando il timer raggiunge 05:00.
/// </summary>
[RequireComponent(typeof(LayoutElement))]
public class IridiumCargoHUDItemUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("Immagine dell'icona (Icon_Img nel prefab Side_Notification)")]
    public Image iconImage;

    [Tooltip("Campo di testo per il conto alla rovescia (Timer nel prefab Side_Notification)")]
    public TextMeshProUGUI timerText;

    [Header("Icon Settings")]
    [Tooltip("Sprite dell'Iridio (se non assegnato, caricato da Resources/Icons/iridium)")]
    public Sprite iridiumSprite;

    [Header("Visibility Threshold Settings")]
    [Tooltip("Soglia massima in secondi per visualizzare la notifica (300s = 5 minuti). Se il tempo rimanente è superiore o non ci sono cargo in arrivo, la capsula non viene visualizzata.")]
    public float maxVisibleThresholdSeconds = 300f; // 5 minuti (05:00)

    [Tooltip("Se true, applica la regola dei 5 minuti: la capsula compare solo quando il timer scende a 05:00 o meno.")]
    public bool useVisibleThreshold = true;

    [Header("Animation & Styling")]
    public float popInDuration = 0.35f;
    public float popOutDuration = 0.25f;
    public float peakScale = 1.15f;

    [Tooltip("Se true e useVisibleThreshold è false, nasconde l'indicatore se non ci sono colonie attive e nessun cargo in arrivo.")]
    public bool hideWhenNoCargo = false;

    [Tooltip("Colore del testo quando il cargo è arrivato e sta scaricando")]
    public Color arrivedTextColor = new Color(0.2f, 1f, 0.45f, 1f); // Verde neon brillante

    private LayoutElement _layoutElement;
    private Color _originalTextColor = Color.white;
    private bool _hasOriginalTextColor = false;
    private float _originalHeight = 70f;
    private float _originalWidth = 185f;
    private bool _isInitialized = false;

    private bool _isCurrentlyVisible = false;
    private bool _isExiting = false;
    private Coroutine _animationRoutine = null;

    private void Awake()
    {
        SetupComponents();
    }

    private void Start()
    {
        SetupComponents();
        ApplyIridiumVisuals();

        float remaining = GetNextCargoArrivalTime();
        bool shouldBeVisible = ShouldBeVisible(remaining);

        if (shouldBeVisible)
        {
            _isCurrentlyVisible = true;
            gameObject.SetActive(true);
            EnsureLayoutDimensions();
            UpdateCountdownDisplay();

            if (gameObject.activeInHierarchy)
            {
                transform.localScale = Vector3.zero;
                if (_animationRoutine != null) StopCoroutine(_animationRoutine);
                _animationRoutine = StartCoroutine(PopInRoutine());
            }
        }
        else
        {
            _isCurrentlyVisible = false;
            gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        SetupComponents();
        ApplyIridiumVisuals();
        EnsureLayoutDimensions();
    }

    public void SetupComponents()
    {
        if (_isInitialized) return;

        _layoutElement = GetComponent<LayoutElement>();
        if (_layoutElement == null)
        {
            _layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        _layoutElement.flexibleHeight = 0;
        _layoutElement.flexibleWidth = 0;

        RectTransform rt = GetComponent<RectTransform>();
        if (rt != null && rt.rect.height > 0) _originalHeight = rt.rect.height;
        if (rt != null && rt.rect.width > 0) _originalWidth = rt.rect.width;

        EnsureLayoutDimensions();

        // Disabilita eventuale StationConstructionHUDItemUI presente sul prefab base
        var stationScript = GetComponent<StationConstructionHUDItemUI>();
        if (stationScript != null)
        {
            stationScript.enabled = false;
        }

        // Recupera i riferimenti ai figli se non assegnati
        if (iconImage == null)
        {
            Transform iconTr = transform.Find("Content/Icon_Img");
            if (iconTr != null) iconImage = iconTr.GetComponent<Image>();
        }

        if (timerText == null)
        {
            Transform timerTr = transform.Find("Content/Timer");
            if (timerTr != null) timerText = timerTr.GetComponent<TextMeshProUGUI>();
        }

        if (timerText != null && !_hasOriginalTextColor)
        {
            _originalTextColor = timerText.color;
            _hasOriginalTextColor = true;
        }

        _isInitialized = true;
    }

    private void EnsureLayoutDimensions()
    {
        if (_layoutElement != null)
        {
            _layoutElement.preferredHeight = _originalHeight;
            _layoutElement.minHeight = _originalHeight;
            _layoutElement.preferredWidth = _originalWidth;
            _layoutElement.minWidth = _originalWidth;
        }
    }

    /// <summary>
    /// Configura l'icona dell'Iridio e la sua formattazione estetica.
    /// </summary>
    public void ApplyIridiumVisuals()
    {
        if (iridiumSprite == null)
        {
            iridiumSprite = Resources.Load<Sprite>("Icons/iridium");
            if (iridiumSprite == null)
            {
#if UNITY_EDITOR
                iridiumSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/iridium.png");
#endif
            }
        }

        if (iconImage != null && iridiumSprite != null)
        {
            iconImage.sprite = iridiumSprite;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            // Se è presente ThemedUIElement sull'icona, disabilitiamolo per preservare i colori dell'iridio
            var themed = iconImage.GetComponent<ThemedUIElement>();
            if (themed != null)
            {
                themed.enabled = false;
            }
            iconImage.color = Color.white;
        }

        if (timerText != null)
        {
            timerText.raycastTarget = false;
        }
    }

    private void Update()
    {
        UpdateCountdownDisplay();
    }

    /// <summary>
    /// Determina se l'indicatore deve essere visibile in base al tempo rimanente e alla soglia dei 5 minuti.
    /// </summary>
    public bool ShouldBeVisible(float remaining)
    {
        if (remaining < 0f)
        {
            // Nessun cargo in arrivo / nessuna colonia
            return !useVisibleThreshold && !hideWhenNoCargo;
        }

        if (useVisibleThreshold)
        {
            // Visibile solo se arriva tra 5 minuti o meno (<= 300s)
            return remaining <= maxVisibleThresholdSeconds;
        }

        return true;
    }

    /// <summary>
    /// Calcola e aggiorna la visibilità e il testo del countdown per il prossimo cargo di iridio.
    /// </summary>
    public void UpdateCountdownDisplay()
    {
        if (timerText == null) return;

        float remaining = GetNextCargoArrivalTime();
        bool shouldBeVisible = ShouldBeVisible(remaining);

        // --- CASO 1: LA CAPSULA NON DEVE ESSERE VISIBILE (> 5 minuti o nessun cargo) ---
        if (!shouldBeVisible)
        {
            if (_isCurrentlyVisible && gameObject.activeSelf && !_isExiting)
            {
                // Avvia animazione di uscita morbida se è attualmente attiva a video
                if (gameObject.activeInHierarchy)
                {
                    if (_animationRoutine != null) StopCoroutine(_animationRoutine);
                    _animationRoutine = StartCoroutine(PopOutRoutine());
                }
                else
                {
                    _isCurrentlyVisible = false;
                    gameObject.SetActive(false);
                }
            }
            else if (!_isExiting && gameObject.activeSelf)
            {
                _isCurrentlyVisible = false;
                gameObject.SetActive(false);
            }
            return;
        }

        // --- CASO 2: LA CAPSULA DEVE ESSERE VISIBILE (<= 5 minuti / 05:00) ---
        if (_isExiting)
        {
            if (_animationRoutine != null) StopCoroutine(_animationRoutine);
            _isExiting = false;
        }

        if (!_isCurrentlyVisible || !gameObject.activeSelf)
        {
            gameObject.SetActive(true);
            _isCurrentlyVisible = true;
            EnsureLayoutDimensions();

            if (gameObject.activeInHierarchy)
            {
                transform.localScale = Vector3.zero;
                if (_animationRoutine != null) StopCoroutine(_animationRoutine);
                _animationRoutine = StartCoroutine(PopInRoutine());
            }
            else
            {
                transform.localScale = Vector3.one;
            }
        }

        // Mantiene sempre il colore originale (viola standard)
        if (_hasOriginalTextColor && timerText.color != _originalTextColor)
        {
            timerText.color = _originalTextColor;
        }

        // Aggiornamento del testo del timer
        if (remaining <= 0.05f)
        {
            timerText.text = "00:00";
        }
        else
        {
            TimeSpan ts = TimeSpan.FromSeconds(remaining);
            if (ts.TotalHours >= 1)
            {
                timerText.text = $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
            }
            else
            {
                timerText.text = $"{ts.Minutes:D2}:{ts.Seconds:D2}";
            }
        }
    }

    /// <summary>
    /// Ritorna i secondi residui fino all'arrivo del prossimo cargo di iridio al deposito.
    /// Ritorna -1 se nessuna colonia è attiva e nessun cargo è in volo o in coda.
    /// </summary>
    public float GetNextCargoArrivalTime()
    {
        // 1. Cargo già in volo o in consegna
        if (CargoShipManager.Instance != null && CargoShipManager.Instance.IsDelivering)
        {
            var activeShip = CargoShipManager.Instance.ActiveCargoShip;
            if (activeShip != null)
            {
                if (activeShip.CurrentState == CargoShipFlight.CargoState.Approaching)
                {
                    return activeShip.RemainingApproachTime;
                }
                else if (activeShip.CurrentState == CargoShipFlight.CargoState.Hovering ||
                         activeShip.CurrentState == CargoShipFlight.CargoState.Discharging)
                {
                    return 0f;
                }
            }
            return 0f;
        }

        // 2. Cargo in coda (in attesa del decollo successivo)
        if (CargoShipManager.Instance != null && CargoShipManager.Instance.QueuedDeliveriesCount > 0)
        {
            return 1f;
        }

        // 3. Spedizioni pianificate dalle colonie
        if (DroneManager.Instance != null)
        {
            float colonyTime = DroneManager.Instance.GetNextColonyShipmentRemainingTime();
            if (colonyTime >= 0f)
            {
                float flightApproach = 25f;
                if (CargoShipManager.Instance != null && CargoShipManager.Instance.ActiveCargoShip != null)
                {
                    flightApproach = CargoShipManager.Instance.ActiveCargoShip.ApproachDuration;
                }
                return colonyTime + flightApproach;
            }
        }

        return -1f;
    }

    private IEnumerator PopInRoutine()
    {
        float timer = 0f;
        float expandDuration = popInDuration * 0.6f;

        while (timer < expandDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, timer / expandDuration);
            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, Vector3.one * peakScale, t);
            yield return null;
        }

        timer = 0f;
        float shrinkDuration = popInDuration * 0.4f;
        while (timer < shrinkDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, timer / shrinkDuration);
            transform.localScale = Vector3.Lerp(Vector3.one * peakScale, Vector3.one, t);
            yield return null;
        }

        transform.localScale = Vector3.one;
        _animationRoutine = null;
    }

    private IEnumerator PopOutRoutine()
    {
        _isExiting = true;
        float timer = 0f;
        Vector3 startScale = transform.localScale;

        while (timer < popOutDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = timer / popOutDuration;
            float smoothT = Mathf.SmoothStep(0, 1, t);

            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, smoothT);

            if (_layoutElement != null)
            {
                float currentHeight = Mathf.Lerp(_originalHeight, 0f, smoothT);
                _layoutElement.preferredHeight = currentHeight;
                _layoutElement.minHeight = currentHeight;

                float currentWidth = Mathf.Lerp(_originalWidth, 0f, smoothT);
                _layoutElement.preferredWidth = currentWidth;
                _layoutElement.minWidth = currentWidth;
            }

            yield return null;
        }

        transform.localScale = Vector3.zero;
        EnsureLayoutDimensions();

        _isExiting = false;
        _isCurrentlyVisible = false;
        _animationRoutine = null;
        gameObject.SetActive(false);
    }
}
