// --- File: _Scripts\UI\ThermalBarUI.cs ---
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Gestore visuale dell'interfaccia termodinamica in Space Inc.
/// - Riga Produzione (ProductionConteiner): Mostra il valore al secondo affiancato dalla percentuale di inefficienza termica con decimale (es. "⚡ 12.07/sec  -8.3% ▲").
/// - Riga Termica (Thermal_Bar_Container): Mostra la barra termica analogica compatta ed elegante [Icona Termometro (35x35)] [Barra Slider (200x18)].
/// Regole fondamentali:
/// - A T = 0 (nominale): L'indicatore percentuale e la riga termica sono completamente invisibili e occupano 0 spazio.
/// - A T > 0: La barra termica e l'icona compaiono con transizione fluida identica a quella del moltiplicatore (espansione spazio verticale + dissolvenza in entrata),
///   e scompaiono in modo speculare (dissolvenza in uscita + collasso dello spazio verticale verso lo spazio zero).
/// - Il GameObject Thermal_Bar_Container resta sempre attivo con altezza collassata e alpha 0, per permettere l'aggiornamento costante e l'avvio delle coroutine.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class ThermalBarUI : MonoBehaviour
{
    [Header("--- COMPONENTI DI VISIBILITÀ E LAYOUT ---")]
    [SerializeField] private CanvasGroup rowCanvasGroup;
    [Tooltip("Se attivo, integra la barra lungo il bordo inferiore di Top_Bar_Wrapper con LayoutElement.ignoreLayout, evitando qualsiasi cambio di altezza della top bar.")]
    [SerializeField] private bool overlayEdgeBarMode = true;

    [Header("--- COMPONENTI BARRA TERMICA ---")]
    [Tooltip("Icona del termometro che precede la barra termica.")]
    [SerializeField] private Image thermometerIcon;

    [Tooltip("Slider o barra di riempimento da 0.0 a 1.0.")]
    [SerializeField] private Slider thermalSlider;

    [Tooltip("Immagine di riempimento della barra per colorazione dinamica (Nominale <-> Arancio <-> Rosso).")]
    [SerializeField] private Image fillImage;

    [Header("--- INDICATORE PERCENTUALE MALUS (Affiancato alla produzione) ---")]
    [Tooltip("Testo che riporta la percentuale di inefficienza e la freccia di tendenza (es. '-8% ▲') a destra della produzione al secondo.")]
    [SerializeField] private TextMeshProUGUI thermalStatusText;

    [Tooltip("Immagine della freccia di tendenza (▲ salita / ▼ discesa) posizionata a destra della percentuale.")]
    [SerializeField] private Image trendArrowImage;

    [Tooltip("Sprite triangolo verso l'alto per riscaldamento (opzionale, caricato automaticamente se nullo).")]
    [SerializeField] private Sprite triangleUpSprite;

    [Tooltip("Sprite triangolo verso il basso per raffreddamento (opzionale, caricato automaticamente se nullo).")]
    [SerializeField] private Sprite triangleDownSprite;

    [Tooltip("Dimensione personalizzata della freccia (se {0,0}, mantiene la dimensione impostata nel RectTransform dell'Inspector).")]
    [SerializeField] private Vector2 arrowCustomSize = Vector2.zero;

    [Tooltip("Distanza orizzontale minima dal bordo destro del testo percentuale (default: 6px).")]
    [SerializeField] private float arrowMarginFromText = 6f;

    [Header("--- COLORAZIONI GRADIENTE ---")]
    public Color nominalColor = new Color(0.15f, 0.8f, 1f, 1f);       // Ciano / Nominale Freddo
    public Color overheatColor = new Color(1f, 0.45f, 0.1f, 1f);      // Arancio
    public Color meltdownColor = new Color(1f, 0.15f, 0.15f, 1f);     // Rosso Allarme Malus
    public Color heatingArrowColor = new Color(1f, 0.25f, 0.25f, 1f);  // Freccia Su: Rosso
    public Color coolingArrowColor = new Color(0.2f, 0.85f, 1f, 1f);   // Freccia Giù: Azzurro Freddo

    // Layout e animazione speculari a UIManager.ToggleMultiplierRoutine
    private RectTransform _containerRect;
    private RectTransform _parentRect;
    private VerticalLayoutGroup _parentLayout;
    private CanvasGroup _statusTextCanvasGroup;
    private Coroutine _animRoutine;
    private bool _isRowVisible = false;
    private float _naturalHeight = 35f;
    private float _lastDisplayedTemp = -1f;

    private void Awake()
    {
        _containerRect = GetComponent<RectTransform>();
        _parentRect = transform.parent as RectTransform;
        if (_parentRect != null)
        {
            _parentLayout = _parentRect.GetComponent<VerticalLayoutGroup>();
        }

        // Rimuovi qualsiasi LayoutElement residuo sul contenitore principale per evitare che ignoreLayout blocchi il layout
        var le = GetComponent<LayoutElement>();
        if (overlayEdgeBarMode)
        {
            if (le == null) le = gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }
        else if (le != null)
        {
            Destroy(le);
        }

        // 1. Assicura CanvasGroup e RectMask2D per clipping ed animazioni di dissolvenza
        if (rowCanvasGroup == null)
        {
            if (!TryGetComponent<CanvasGroup>(out rowCanvasGroup))
            {
                rowCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }

        if (!TryGetComponent<RectMask2D>(out _))
        {
            gameObject.AddComponent<RectMask2D>();
        }

        // 2. Disabilita verticalFit di ContentSizeFitter se presente, per consentire l'animazione libera di sizeDelta.y
        var csf = GetComponent<ContentSizeFitter>();
        if (csf != null)
        {
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            if (overlayEdgeBarMode)
            {
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.enabled = false;
            }
        }

        // 3. Calcolo dell'altezza naturale della riga termica (solo in modalità riga espandibile)
        if (!overlayEdgeBarMode)
        {
            float naturalH = _containerRect != null ? _containerRect.sizeDelta.y : 0f;
            if (naturalH < 35f)
            {
                naturalH = 35f;
            }
            _naturalHeight = naturalH;
        }

        float spacing = _parentLayout != null ? _parentLayout.spacing : 10f;
        float closedHeight = -spacing;

        // 4. Inizializza lo stato a invisibile / collassato a spazio zero
        // NOTA FONDAMENTALE: Il GameObject rimane ATTIVO così da poter eseguire Update() e le coroutine
        if (rowCanvasGroup != null)
        {
            rowCanvasGroup.alpha = 0f;
            rowCanvasGroup.blocksRaycasts = false;
            rowCanvasGroup.interactable = false;
        }
        _isRowVisible = false;

        if (!overlayEdgeBarMode && _containerRect != null)
        {
            _containerRect.sizeDelta = new Vector2(_containerRect.sizeDelta.x, closedHeight);
        }

        // 5. Mantiene le impostazioni dell'HorizontalLayoutGroup o lo disattiva in edge-bar mode
        var hlg = GetComponent<HorizontalLayoutGroup>();
        if (hlg != null)
        {
            if (overlayEdgeBarMode)
            {
                hlg.enabled = false;
            }
            else
            {
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
            }
        }

        // 6. Risoluzione icona termometro (mantenuta attiva come figlia per rendering sincronizzato con il CanvasGroup)
        if (thermometerIcon == null)
        {
            var iconTr = transform.Find("Thermal Icon");
            if (iconTr != null)
                thermometerIcon = iconTr.GetComponent<Image>();
        }

        if (thermometerIcon != null)
        {
            if (thermometerIcon.sprite == null || thermometerIcon.sprite.name != "thermometer")
            {
                var loadedSprite = Resources.Load<Sprite>("Icons/thermometer");
                if (loadedSprite != null)
                {
                    thermometerIcon.sprite = loadedSprite;
                }
            }
            thermometerIcon.gameObject.SetActive(!overlayEdgeBarMode);
        }

        // 7. Risoluzione slider e dimensioni controllate (mantenuto attivo come figlio)
        if (thermalSlider == null)
        {
            var sliderTr = transform.Find("ThermalSlider");
            if (sliderTr != null)
                thermalSlider = sliderTr.GetComponent<Slider>();
        }

        if (thermalSlider != null)
        {
            if (thermalSlider.transform.parent != transform)
            {
                thermalSlider.transform.SetParent(transform, false);
                thermalSlider.transform.SetSiblingIndex(1);
            }

            if (overlayEdgeBarMode && thermalSlider.transform is RectTransform sliderRt)
            {
                sliderRt.anchorMin = Vector2.zero;
                sliderRt.anchorMax = Vector2.one;
                sliderRt.pivot = new Vector2(0.5f, 0.5f);
                sliderRt.anchoredPosition = Vector2.zero;
                sliderRt.sizeDelta = Vector2.zero;
            }

            thermalSlider.minValue = 0f;
            thermalSlider.maxValue = 1f;
            thermalSlider.value = 0f;

            if (fillImage == null && thermalSlider.fillRect != null)
            {
                fillImage = thermalSlider.fillRect.GetComponent<Image>();
            }

            thermalSlider.gameObject.SetActive(true);
        }

        // 8. Risoluzione testo di stato percentuale (posizionato a fianco di ProductionText)
        if (thermalStatusText == null)
        {
            if (transform.parent != null)
            {
                var prodContainer = transform.parent.Find("ProductionConteiner");
                if (prodContainer == null)
                {
                    foreach (Transform t in transform.parent.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "ProductionConteiner")
                        {
                            prodContainer = t;
                            break;
                        }
                    }
                }
                if (prodContainer != null)
                {
                    var textTr = prodContainer.Find("ThermalStatusText");
                    if (textTr == null)
                    {
                        textTr = prodContainer.Find("EfficiencyText");
                    }
                    if (textTr != null)
                        thermalStatusText = textTr.GetComponent<TextMeshProUGUI>();
                }
            }

            if (thermalStatusText == null)
            {
                var localTr = transform.Find("ThermalStatusText");
                if (localTr != null)
                    thermalStatusText = localTr.GetComponent<TextMeshProUGUI>();
                else
                    thermalStatusText = GetComponentInChildren<TextMeshProUGUI>();
            }
        }

        if (thermalStatusText != null)
        {
            if (thermalStatusText.transform.parent != null && thermalStatusText.transform.parent.name.Contains("Production"))
            {
                var prodText = thermalStatusText.transform.parent.Find("ProductionText");
                if (prodText != null)
                {
                    thermalStatusText.transform.SetSiblingIndex(prodText.GetSiblingIndex() + 1);
                }
            }

            if (!thermalStatusText.TryGetComponent<LayoutElement>(out var textLayout))
                textLayout = thermalStatusText.gameObject.AddComponent<LayoutElement>();

            textLayout.preferredWidth = -1f; // auto-sizing con ContentSizeFitter
            textLayout.preferredHeight = 30f;
            textLayout.flexibleWidth = 0;
            textLayout.flexibleHeight = 0;

            if (!thermalStatusText.TryGetComponent<CanvasGroup>(out _statusTextCanvasGroup))
                _statusTextCanvasGroup = thermalStatusText.gameObject.AddComponent<CanvasGroup>();
            _statusTextCanvasGroup.alpha = 0f;

            thermalStatusText.gameObject.SetActive(false);
            thermalStatusText.text = "";
        }

        EnsureTrendArrow();

        _lastDisplayedTemp = 0f;

        if (_parentRect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_parentRect);
        }

        if (thermalStatusText != null && thermalStatusText.transform.parent is RectTransform prodRect && prodRect != transform)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(prodRect);
        }
    }

    private void OnEnable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnTemperatureChanged += HandleTemperatureChanged;
        }
    }

    private void Start()
    {
        float currentTemp = GameManager.Instance != null ? GameManager.Instance.CurrentTemperature : 0f;
        RefreshThermalRow(currentTemp, force: true);
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnTemperatureChanged -= HandleTemperatureChanged;
        }

        if (_animRoutine != null)
        {
            StopCoroutine(_animRoutine);
            _animRoutine = null;
        }
    }

    private void Update()
    {
        float currentTemp = GameManager.Instance != null ? GameManager.Instance.CurrentTemperature : 0f;
        RefreshThermalRow(currentTemp);
    }

    private void HandleTemperatureChanged(float temp)
    {
        RefreshThermalRow(temp);
    }

    public void RefreshThermalRow(float temp, bool force = false)
    {
        float clampedTemp = Mathf.Clamp01(temp);
        bool shouldBeVisible = clampedTemp > 0.001f;

        // 1. Gestione transizione di visibilità (animazione fluida identica a UIManager.ToggleMultiplierRoutine)
        if (force)
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }

            _isRowVisible = shouldBeVisible;
            float spacing = _parentLayout != null ? _parentLayout.spacing : 10f;
            float closedHeight = -spacing;
            float targetHeight = _naturalHeight > 0f ? _naturalHeight : 35f;

            if (shouldBeVisible)
            {
                if (!overlayEdgeBarMode && _containerRect != null)
                {
                    _containerRect.sizeDelta = new Vector2(_containerRect.sizeDelta.x, targetHeight);
                }
                if (rowCanvasGroup != null)
                {
                    rowCanvasGroup.alpha = 1f;
                    rowCanvasGroup.blocksRaycasts = true;
                    rowCanvasGroup.interactable = true;
                }
                if (thermalStatusText != null)
                {
                    thermalStatusText.gameObject.SetActive(true);
                    if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = 1f;
                }
            }
            else
            {
                if (rowCanvasGroup != null)
                {
                    rowCanvasGroup.alpha = 0f;
                    rowCanvasGroup.blocksRaycasts = false;
                    rowCanvasGroup.interactable = false;
                }
                if (!overlayEdgeBarMode && _containerRect != null)
                {
                    _containerRect.sizeDelta = new Vector2(_containerRect.sizeDelta.x, closedHeight);
                }
                if (thermalStatusText != null)
                {
                    if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = 0f;
                    thermalStatusText.gameObject.SetActive(false);
                    thermalStatusText.text = "";
                }
            }

            if (!overlayEdgeBarMode && _parentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_parentRect);
        }
        else if (shouldBeVisible != _isRowVisible)
        {
            _isRowVisible = shouldBeVisible;
            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(ToggleThermalRowRoutine(shouldBeVisible));
        }

        // Se la temperatura è nominale (zero) e non stiamo animando la comparsa/scomparsa
        if (!shouldBeVisible && _animRoutine == null && !_isRowVisible)
        {
            _lastDisplayedTemp = 0f;
            if (trendArrowImage != null && trendArrowImage.gameObject.activeSelf)
            {
                trendArrowImage.gameObject.SetActive(false);
            }
            if (thermalStatusText != null && thermalStatusText.text != "")
            {
                thermalStatusText.text = "";
            }
            return;
        }

        _lastDisplayedTemp = clampedTemp;

        // Assicura la presenza della freccia di tendenza se non ancora risolta
        if (trendArrowImage == null)
        {
            EnsureTrendArrow();
        }

        // 2. Aggiornamento Slider (intervallo 0.0 .. 1.0)
        if (thermalSlider != null)
        {
            thermalSlider.minValue = 0f;
            thermalSlider.maxValue = 1f;
            thermalSlider.value = clampedTemp;
        }

        // 3. Calcolo Colore Dinamico: Ciano Nominale -> Arancio -> Rosso Allarme
        Color stateColor;
        if (clampedTemp <= 0.70f)
        {
            float t = clampedTemp / 0.70f;
            stateColor = Color.Lerp(nominalColor, overheatColor, t);
        }
        else
        {
            float t = (clampedTemp - 0.70f) / 0.30f;
            stateColor = Color.Lerp(overheatColor, meltdownColor, t);
        }

        if (fillImage != null)
        {
            fillImage.color = stateColor;
        }

        if (thermometerIcon != null)
        {
            thermometerIcon.color = stateColor;
        }

        // 4. Calcolo Inefficienza di Sistema (Malus con precisione decimale)
        float efficiency = GameManager.Instance != null ? GameManager.Instance.ThermalEfficiency : 1.0f;
        float malusPercent = (1.0f - efficiency) * 100f;

        // 5. Calcolo Freccia di Tendenza Visiva (NetThermalRate: Q_in - Q_out)
        float netRate = GameManager.Instance != null ? GameManager.Instance.NetThermalRate : 0f;

        if (trendArrowImage != null)
        {
            if (netRate > 0.0001f)
            {
                // Salita / Riscaldamento in corso -> Triangolo Su Pieno Rosso
                if (!trendArrowImage.gameObject.activeSelf)
                    trendArrowImage.gameObject.SetActive(true);

                if (triangleUpSprite != null && trendArrowImage.sprite != triangleUpSprite)
                    trendArrowImage.sprite = triangleUpSprite;

                trendArrowImage.rectTransform.localEulerAngles = Vector3.zero;
                trendArrowImage.color = heatingArrowColor;
            }
            else if (netRate < -0.0001f)
            {
                // Discesa / Raffreddamento in corso -> Triangolo Giù Pieno Azzurro Freddo
                if (!trendArrowImage.gameObject.activeSelf)
                    trendArrowImage.gameObject.SetActive(true);

                if (triangleDownSprite != null)
                {
                    if (trendArrowImage.sprite != triangleDownSprite)
                        trendArrowImage.sprite = triangleDownSprite;
                    trendArrowImage.rectTransform.localEulerAngles = Vector3.zero;
                }
                else
                {
                    trendArrowImage.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
                }

                trendArrowImage.color = coolingArrowColor;
            }
            else
            {
                // Equilibrio termico o tasso trascurabile
                if (trendArrowImage.gameObject.activeSelf)
                    trendArrowImage.gameObject.SetActive(false);
            }
        }

        // 6. Formattazione Testo Malus Percentuale a fianco della produzione (con 1 decimale per mostrare la dinamica del trend)
        // Il colore segue esattamente lo stesso identico gradiente dinamico della barra (Ciano/Blu -> Arancio -> Rosso)
        if (thermalStatusText != null)
        {
            thermalStatusText.color = stateColor;

            string formattedMalus = malusPercent.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
            string newText = (clampedTemp >= 0.99f && netRate >= -0.0001f)
                ? $"-{formattedMalus}% (MIN)"
                : $"-{formattedMalus}%";

            if (thermalStatusText.text != newText)
            {
                thermalStatusText.text = newText;
                if (thermalStatusText.rectTransform != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(thermalStatusText.rectTransform);
                }
            }
        }
    }

    /// <summary>
    /// Routine di animazione fluida in 2 fasi:
    /// - IN ENTRATA: Espansione dell'altezza (0.35s) spingendo verso il basso gli elementi sottostanti, seguita da Dissolvenza in entrata (0.2s).
    /// - IN USCITA: Dissolvenza in uscita (0.2s) seguita da Collasso dell'altezza (0.35s) che richiama gli elementi verso l'alto a spazio zero.
    /// </summary>
    private IEnumerator ToggleThermalRowRoutine(bool show)
    {
        if (_containerRect == null) yield break;

        if (overlayEdgeBarMode)
        {
            if (show && thermalStatusText != null)
            {
                thermalStatusText.gameObject.SetActive(true);
                if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = 0f;
                if (thermalStatusText.transform.parent is RectTransform prodRect && prodRect != transform)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(prodRect);
                }
            }

            float startAlpha = rowCanvasGroup != null ? rowCanvasGroup.alpha : (show ? 0f : 1f);
            float startTextAlpha = _statusTextCanvasGroup != null ? _statusTextCanvasGroup.alpha : (show ? 0f : 1f);
            float targetAlpha = show ? 1f : 0f;
            float fadeDuration = 0.25f;
            float timer = 0f;

            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(timer / fadeDuration));
                if (rowCanvasGroup != null) rowCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = Mathf.Lerp(startTextAlpha, targetAlpha, t);
                yield return null;
            }

            if (rowCanvasGroup != null)
            {
                rowCanvasGroup.alpha = targetAlpha;
                rowCanvasGroup.blocksRaycasts = show;
                rowCanvasGroup.interactable = show;
            }
            if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = targetAlpha;

            if (!show && thermalStatusText != null)
            {
                thermalStatusText.gameObject.SetActive(false);
                thermalStatusText.text = "";
                if (thermalStatusText.transform.parent is RectTransform prodRect && prodRect != transform)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(prodRect);
                }
            }

            _animRoutine = null;
            yield break;
        }

        float spacing = _parentLayout != null ? _parentLayout.spacing : 10f;
        float closedHeight = -spacing;
        float targetHeight = _naturalHeight > 0f ? _naturalHeight : 35f;

        if (show)
        {
            // === MOSTRA LA BARRA TERMICA & ICONA (Espansione Spazio -> Dissolvenza Entrata) ===
            if (thermalStatusText != null)
            {
                thermalStatusText.gameObject.SetActive(true);
                if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = 0f;
                if (thermalStatusText.transform.parent is RectTransform prodRect && prodRect != transform)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(prodRect);
                }
            }

            float startHeight = _containerRect.sizeDelta.y;
            if (startHeight < closedHeight) startHeight = closedHeight;
            if (startHeight > targetHeight) startHeight = closedHeight;

            float startAlpha = rowCanvasGroup != null ? rowCanvasGroup.alpha : 0f;
            float startTextAlpha = _statusTextCanvasGroup != null ? _statusTextCanvasGroup.alpha : 0f;

            // 1. ESPANSIONE DELLO SPAZIO: Le informazioni sottostanti si spostano gradualmente verso il basso
            float expandDuration = 0.35f;
            float timer = 0f;
            while (timer < expandDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / expandDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float currentH = Mathf.Lerp(startHeight, targetHeight, smoothT);
                _containerRect.sizeDelta = new Vector2(_containerRect.sizeDelta.x, currentH);
                if (_parentRect != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_parentRect);
                }
                yield return null;
            }

            _containerRect.sizeDelta = new Vector2(_containerRect.sizeDelta.x, targetHeight);
            if (_parentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_parentRect);

            // 2. DISSOLVENZA IN ENTRATA: Una volta aperto lo spazio, il contenuto compare gradualmente
            float fadeDuration = 0.2f;
            timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / fadeDuration);
                if (rowCanvasGroup != null) rowCanvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, t);
                if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = Mathf.Lerp(startTextAlpha, 1f, t);
                yield return null;
            }

            if (rowCanvasGroup != null)
            {
                rowCanvasGroup.alpha = 1f;
                rowCanvasGroup.blocksRaycasts = true;
                rowCanvasGroup.interactable = true;
            }
            if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = 1f;
        }
        else
        {
            // === NASCONDI LA BARRA TERMICA & ICONA (Dissolvenza Uscita -> Collasso Spazio) ===
            // 1. DISSOLVENZA IN USCITA: Gli elementi scompaiono in dissolvenza prima del collasso
            float startAlpha = rowCanvasGroup != null ? rowCanvasGroup.alpha : 1f;
            float startTextAlpha = _statusTextCanvasGroup != null ? _statusTextCanvasGroup.alpha : 1f;
            float fadeDuration = 0.2f;
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / fadeDuration);
                if (rowCanvasGroup != null) rowCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = Mathf.Lerp(startTextAlpha, 0f, t);
                yield return null;
            }

            if (rowCanvasGroup != null)
            {
                rowCanvasGroup.alpha = 0f;
                rowCanvasGroup.blocksRaycasts = false;
                rowCanvasGroup.interactable = false;
            }
            if (_statusTextCanvasGroup != null) _statusTextCanvasGroup.alpha = 0f;

            // 2. COLLASSO DELLO SPAZIO: Le informazioni sottostanti si spostano gradualmente verso l'alto
            float startHeight = _containerRect.sizeDelta.y;
            if (startHeight < closedHeight) startHeight = closedHeight;
            float collapseDuration = 0.35f;
            timer = 0f;
            while (timer < collapseDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / collapseDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float currentH = Mathf.Lerp(startHeight, closedHeight, smoothT);
                _containerRect.sizeDelta = new Vector2(_containerRect.sizeDelta.x, currentH);
                if (_parentRect != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_parentRect);
                }
                yield return null;
            }

            _containerRect.sizeDelta = new Vector2(_containerRect.sizeDelta.x, closedHeight);

            if (thermalStatusText != null)
            {
                thermalStatusText.gameObject.SetActive(false);
                thermalStatusText.text = "";
                if (thermalStatusText.transform.parent is RectTransform prodRect && prodRect != transform)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(prodRect);
                }
            }

            if (_parentRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_parentRect);
            }
        }

        _animRoutine = null;
    }

    /// <summary>
    /// Risolve o crea dinamicamente il componente Image dedicato per la freccia di tendenza,
    /// ancorandolo con precisione a destra del testo percentuale e rispettando le dimensioni impostate nell'Inspector.
    /// </summary>
    private void EnsureTrendArrow()
    {
        if (triangleUpSprite == null)
            triangleUpSprite = Resources.Load<Sprite>("Icons/triangle_up");
        if (triangleDownSprite == null)
            triangleDownSprite = Resources.Load<Sprite>("Icons/triangle_down");

        if (trendArrowImage == null && thermalStatusText != null)
        {
            var arrowTr = thermalStatusText.transform.Find("ThermalTrendArrow");
            if (arrowTr != null)
            {
                trendArrowImage = arrowTr.GetComponent<Image>();
            }
            else
            {
                var arrowGo = new GameObject("ThermalTrendArrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                arrowGo.transform.SetParent(thermalStatusText.transform, false);
                trendArrowImage = arrowGo.GetComponent<Image>();

                RectTransform newRt = arrowGo.GetComponent<RectTransform>();
                newRt.anchorMin = new Vector2(1f, 0.5f);
                newRt.anchorMax = new Vector2(1f, 0.5f);
                newRt.pivot = new Vector2(0.5f, 0.5f);
                newRt.sizeDelta = new Vector2(24f, 24f);
                newRt.anchoredPosition = new Vector2(18f, 0f);
            }
        }

        if (trendArrowImage != null)
        {
            if (trendArrowImage.sprite == null || trendArrowImage.sprite.name.Contains("arrow"))
            {
                trendArrowImage.sprite = triangleUpSprite;
            }

            trendArrowImage.raycastTarget = false;
            trendArrowImage.preserveAspect = true;

            RectTransform arrowRect = trendArrowImage.rectTransform;
            arrowRect.anchorMin = new Vector2(1f, 0.5f);
            arrowRect.anchorMax = new Vector2(1f, 0.5f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);

            // RISPETTO DELLE DIMENSIONI IMPOSTATE DALL'UTENTE NELL'INSPECTOR:
            if (arrowCustomSize != Vector2.zero)
            {
                arrowRect.sizeDelta = arrowCustomSize;
            }
            else if (arrowRect.sizeDelta == Vector2.zero)
            {
                arrowRect.sizeDelta = new Vector2(24f, 24f);
            }

            float margin = arrowMarginFromText > 0.001f ? arrowMarginFromText : 6f;
            float requiredX = (arrowRect.sizeDelta.x * 0.5f) + margin;
            if (arrowRect.anchoredPosition.x < requiredX)
            {
                arrowRect.anchoredPosition = new Vector2(requiredX, arrowRect.anchoredPosition.y);
            }

            var le = trendArrowImage.GetComponent<LayoutElement>();
            if (le == null)
                le = trendArrowImage.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            trendArrowImage.gameObject.SetActive(false);
        }
    }
}
