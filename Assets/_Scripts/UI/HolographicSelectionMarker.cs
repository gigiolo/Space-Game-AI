// --- File: _Scripts\UI\HolographicSelectionMarker.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

/// <summary>
/// Gestisce il mirino di selezione olografico e l'animazione sequenziale unificata a stadi:
/// 1. Tocco: l'icona esistente sopra il pianeta si sposta verso l'alto (lo stelo verticale si allunga rimanendo
///    collegato al pianeta sul piano orbitale) e il cerchietto assume il colore attivo (es. Rosso Neon).
/// 2. Terminato l'allungamento: l'icona si sposta a sinistra (o a destra se a ridosso del margine destro dello schermo),
///    rivelando alla sua destra il pannello informativo con sfondo nero e i due testi (Nome + Sottotitolo / Distanza ed ETA).
///    L'icona non viene duplicata all'interno dell'etichetta, fungendo da badge visivo unico.
/// 3. Selezione di un astro diverso o deselezione: la sequenza si riavvolge sul vecchio astro
///    (ritrazione etichetta, ritorno orizzontale al centro, discesa dell'icona alla quota base dello stelo)
///    e riparte fluidamente sul nuovo punto selezionato.
/// 4. Protezione margini dello schermo: calcola la posizione in Viewport e inverte automaticamente
///    la direzione di apertura dell'etichetta oltre a bloccare/clampare i bordi entro i limiti di sicurezza.
/// </summary>
public class HolographicSelectionMarker : MonoBehaviour
{
    public enum MarkerState
    {
        Hidden,
        Phase1_ExtendingSegment,
        Phase2_RevealingLabel,
        Active,
        Rewinding
    }

    public enum MarkerColorMode
    {
        AlwaysRed,           // Sempre rosso (#FF3850)
        DestinationColor,   // Colore individuale specifico del corpo celeste
        CustomColor          // Colore personalizzato dall'Inspector
    }

    public enum LabelRevealMode
    {
        ExpandFromSegmentTip, // Nasce dall'icona e si espande orizzontalmente (Consigliato, stile ologramma)
        UnrollFromSegmentTip, // Si srotola con maschera RectMask2D
        SlideFromSegmentTip,  // Scivola dall'icona verso l'esterno
        FadeFromSegmentTip    // Dissolvenza morbida sul posto ancorata all'icona
    }

    [Header("Visualizzazione Etichetta 3D")]
    [Tooltip("Se true, mostra l'etichetta 3D fluttuante. Se false (Opzione 1 consigliata), disattiva completamente la targhetta 3D fluttuante lasciando solo il mirino/anello di evidenziazione sull'astro e aprendo direttamente la scheda dettagli.")]
    public bool showFloatingLabel = false;

    [Header("Modalità Colore Selezione")]
    [Tooltip("Scegli se il cerchietto diventa sempre Rosso o se prende il colore della destinazione.")]
    public MarkerColorMode colorMode = MarkerColorMode.AlwaysRed;
    [Tooltip("Colore rosso usato se colorMode è AlwaysRed.")]
    public Color redSelectionColor = new Color(1.00f, 0.22f, 0.32f, 1.0f);
    [Tooltip("Colore personalizzato usato se colorMode è CustomColor.")]
    public Color customSelectionColor = Color.white;

    [Header("Modalità Comparsa Etichetta")]
    [Tooltip("Scegli la cinematica con cui il pannello compare a partire dall'icona elevata.")]
    public LabelRevealMode revealMode = LabelRevealMode.ExpandFromSegmentTip;

    [Header("Parametri Animazione Sequenza")]
    [Tooltip("Fase 1: Durata del sollevamento verticale dell'icona e dello stelo (secondi).")]
    public float segmentExtendDuration = 0.20f;
    [Tooltip("Fase 2: Durata dello spostamento orizzontale e della comparsa dell'etichetta (secondi).")]
    public float labelRevealDuration = 0.18f;
    [Tooltip("Durata del riavvolgimento quando si seleziona un altro corpo celeste (secondi).")]
    public float rewindDuration = 0.16f;
    [Tooltip("Offset di scivolamento (in pixel UI) se la modalità scelta è SlideFromSegmentTip.")]
    public float slideOffsetPixels = 48f;

    [Header("Cinematica Icona & Targhetta Unificata")]
    [Tooltip("Distanza di sollevamento verticale dell'icona (in unità mondo alla distanza di riferimento).")]
    public float iconLiftDistance = 0.32f;
    [Tooltip("Distanza di spostamento orizzontale dell'icona (in unità mondo alla distanza di riferimento).")]
    public float iconShiftDistance = 0.46f;
    [Tooltip("Distanza/padding tra l'icona elevata e il bordo dell'etichetta informativa.")]
    public float iconLabelSpacing = 0.04f;
    [Tooltip("Se true, inverte automaticamente la direzione dell'etichetta e dell'icona se la destinazione si trova nella metà destra dello schermo.")]
    public bool autoFlipAtScreenEdge = true;
    [Tooltip("Soglia viewport orizzontale (0..1) oltre la quale l'etichetta si apre verso sinistra anziché verso destra.")]
    [Range(0.4f, 0.8f)] public float horizontalFlipThreshold = 0.55f;
    [Tooltip("Margine minimo di sicurezza dai bordi dello schermo (in percentuale normalizzata 0..1 del Viewport).")]
    [Range(0.01f, 0.15f)] public float screenSafeMargin = 0.05f;

    [Header("Dimensione Costante su Schermo (Indipendente da Zoom)")]
    [Tooltip("Se true, l'etichetta, il testo e l'icona mantengono sempre la stessa dimensione a schermo indipendentemente dal livello di zoom.")]
    public bool keepConstantScreenSize = true;
    [Tooltip("Distanza focale di riferimento della telecamera (Tier 1 = 18).")]
    public float referenceDistance = 18f;

    [Header("Personalizzazione Layout Etichetta (Inspector)")]
    [Tooltip("Dimensioni (larghezza, altezza) della targhetta informativa.")]
    public Vector2 labelSize = new Vector2(240f, 54f);
    [Tooltip("Offset di posizionamento legacy (mantenuto per retrocompatibilità).")]
    public Vector2 labelWorldOffset = new Vector2(1.8f, 1.2f);
    [Tooltip("Scala nel mondo 3D del Canvas dell'etichetta.")]
    public float labelWorldScale = 0.012f;
    [Tooltip("Colore di sfondo nero della targhetta informativa.")]
    public Color labelBackgroundColor = new Color(0.012f, 0.035f, 0.075f, 0.94f);
    [Tooltip("Mostra il bordo neon attorno alla targhetta.")]
    public bool showNeonBorder = true;
    [Tooltip("Colore del bordo neon della targhetta (se syncBorderWithSelectionColor è false).")]
    public Color labelBorderColor = new Color(0f, 0.95f, 1f, 0.45f);
    [Tooltip("Se true, il bordo della targhetta assume lo stesso colore del cerchietto di selezione.")]
    public bool syncBorderWithSelectionColor = true;
    [Tooltip("Dimensione massima del font del nome del settore.")]
    public float nameFontSize = 18f;
    [Tooltip("Stile del font (Bold, Normal, Italic).")]
    public FontStyles nameFontStyle = FontStyles.Bold;
    [Tooltip("Colore del testo del nome del settore.")]
    public Color nameTextColor = Color.white;
    [Tooltip("Se true, il testo assume lo stesso colore del cerchietto di selezione.")]
    public bool syncTextColorWithRing = false;

    [Header("Prefab Etichetta Personalizzato (Opzionale)")]
    [Tooltip("Se assegni un tuo Prefab UI (contenente TextMeshProUGUI e Image), l'etichetta userà direttamente il tuo layout grafico personalizzato!")]
    public GameObject customTooltipPrefab;

    [Header("Riferimenti Linee (Legacy / Opzionali)")]
    [SerializeField] private LineRenderer circleLine;
    [SerializeField] private LineRenderer connectingLine;
    [Tooltip("Spessore del segmento lineare.")]
    public float markerLineWidth = 0.09f;

    [Header("Riferimenti UI Targhetta")]
    [SerializeField] private RectTransform tooltipPanel;
    [SerializeField] private Canvas tooltipCanvas;
    [SerializeField] private CanvasGroup tooltipCanvasGroup;
    [SerializeField] private RectMask2D tooltipMask;
    [SerializeField] private Image typeIconImage;
    [SerializeField] private TextMeshProUGUI targetNameText;
    [SerializeField] private Button nameplateButton;

    public HolographicCelestialDot currentTarget { get; private set; }
    public MarkerState State => _state;
    public bool IsActiveOrRevealing => _state != MarkerState.Hidden && _state != MarkerState.Rewinding;
    public Action<SectorTargetSO> OnConfirmSelection;

    private Camera _holoCamera;
    private Color _activeColor;
    private Image _borderImg;
    private Image _bgImg;
    private TextMeshProUGUI _subTitleText;
    private Text _legacyTargetNameText;
    private Material _lineMaterial;
    private bool _hasCustomFitter = false;
    private bool _isCustomPrefab = false;
    private Vector2 _customPrefabOriginalSize = Vector2.zero;
    private GameObject _instantiatedPrefabRef;

    private MarkerState _state = MarkerState.Hidden;
    private float _animTimer = 0f;
    private HolographicCelestialDot _previousDot;
    private HolographicCelestialDot _nextTarget;

    private void Awake()
    {
        EnsureComponents();
    }

    private void EnsureComponents()
    {
        if (connectingLine != null)
        {
            connectingLine.enabled = false;
        }

        if (circleLine != null)
        {
            circleLine.enabled = false;
        }

        // Setup Canvas targhetta
        if (tooltipCanvas == null)
        {
            tooltipCanvas = GetComponentInChildren<Canvas>(true);
            if (tooltipCanvas == null)
            {
                CreateTooltipCanvas();
            }
        }
        if (tooltipCanvas != null)
        {
            tooltipCanvas.overrideSorting = true;
            tooltipCanvas.sortingOrder = 200;
        }

        if (nameplateButton != null)
        {
            nameplateButton.onClick.RemoveAllListeners();
            nameplateButton.onClick.AddListener(HandleNameplateClick);
        }

        HideImmediate();
    }

    private void CreateTooltipCanvas()
    {
        GameObject canvasGo = new GameObject("HoloTooltipCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(BoxCollider));
        canvasGo.transform.SetParent(transform, false);
        tooltipCanvas = canvasGo.GetComponent<Canvas>();
        tooltipCanvas.renderMode = RenderMode.WorldSpace;
        tooltipCanvas.overrideSorting = true;
        tooltipCanvas.sortingOrder = 200;
        if (_holoCamera != null) tooltipCanvas.worldCamera = _holoCamera;

        BoxCollider boxCol = canvasGo.GetComponent<BoxCollider>();
        if (boxCol != null) boxCol.isTrigger = true;

        RectTransform cRect = canvasGo.GetComponent<RectTransform>();
        cRect.sizeDelta = labelSize;
        cRect.localScale = Vector3.one * labelWorldScale;

        _instantiatedPrefabRef = customTooltipPrefab;

        if (customTooltipPrefab != null)
        {
            // Usa il Prefab UI personalizzato scelto dall'utente
            _isCustomPrefab = true;
            GameObject customInst = Instantiate(customTooltipPrefab, canvasGo.transform, false);
            customInst.name = customTooltipPrefab.name;
            customInst.SetActive(true);

            RectTransform instRt = customInst.GetComponent<RectTransform>();
            if (instRt != null)
            {
                _customPrefabOriginalSize = instRt.sizeDelta;
                if (_customPrefabOriginalSize.x < 10f || _customPrefabOriginalSize.y < 10f)
                {
                    _customPrefabOriginalSize = labelSize;
                }
                cRect.sizeDelta = _customPrefabOriginalSize;
                instRt.anchoredPosition = Vector2.zero;
                instRt.localPosition = Vector3.zero;
            }
            else
            {
                _customPrefabOriginalSize = labelSize;
            }

            var customUI = customInst.GetComponent<HolographicTooltipUI>();
            if (customUI != null)
            {
                tooltipPanel = customUI.panelRect != null ? customUI.panelRect : customInst.GetComponent<RectTransform>();
                tooltipCanvasGroup = customUI.canvasGroup != null ? customUI.canvasGroup : customInst.GetComponent<CanvasGroup>();
                tooltipMask = customUI.mask != null ? customUI.mask : customInst.GetComponent<RectMask2D>();
                targetNameText = customUI.targetNameText;
                _subTitleText = customUI.subTitleText;
                typeIconImage = customUI.typeIconImage;
                _borderImg = customUI.neonBorderImage;
                _bgImg = customUI.backgroundImage;
                nameplateButton = customUI.actionButton != null ? customUI.actionButton : customInst.GetComponent<Button>();
            }
            else
            {
                tooltipPanel = customInst.GetComponent<RectTransform>();
                tooltipCanvasGroup = customInst.GetComponent<CanvasGroup>();
                if (tooltipCanvasGroup == null) tooltipCanvasGroup = customInst.AddComponent<CanvasGroup>();

                tooltipMask = customInst.GetComponent<RectMask2D>();

                var texts = customInst.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (texts.Length > 0) targetNameText = texts[0];
                if (texts.Length > 1) _subTitleText = texts[1];

                if (targetNameText == null)
                {
                    _legacyTargetNameText = customInst.GetComponentInChildren<Text>(true);
                }

                Image[] imgs = customInst.GetComponentsInChildren<Image>(true);
                foreach (var img in imgs)
                {
                    string n = img.gameObject.name.ToLowerInvariant();
                    if (n.Contains("icon") || n.Contains("symbol") || n.Contains("dest") || n.Contains("target"))
                    {
                        typeIconImage = img;
                        break;
                    }
                }
                if (typeIconImage == null && imgs.Length > 1) typeIconImage = imgs[1];

                nameplateButton = customInst.GetComponentInChildren<Button>(true);
            }

            // Nascondi l'icona interna duplicata: l'icona sul pianeta fa da icona unica
            if (typeIconImage != null)
            {
                typeIconImage.gameObject.SetActive(false);
            }

            if (tooltipCanvasGroup == null) tooltipCanvasGroup = customInst.AddComponent<CanvasGroup>();
            _hasCustomFitter = customInst.GetComponent<ContentSizeFitter>() != null || customInst.GetComponentInChildren<ContentSizeFitter>() != null;

            Button[] allButtons = customInst.GetComponentsInChildren<Button>(true);
            for (int b = 0; b < allButtons.Length; b++)
            {
                allButtons[b].onClick.RemoveAllListeners();
                allButtons[b].onClick.AddListener(HandleNameplateClick);
            }
            if (nameplateButton != null)
            {
                nameplateButton.onClick.RemoveAllListeners();
                nameplateButton.onClick.AddListener(HandleNameplateClick);
            }
            return;
        }

        _isCustomPrefab = false;
        // Creazione procedurale pannello olografico nero compatto (se customTooltipPrefab è null)
        GameObject bgGo = new GameObject("Panel_BG", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button), typeof(RectMask2D));
        bgGo.transform.SetParent(canvasGo.transform, false);
        tooltipPanel = bgGo.GetComponent<RectTransform>();
        tooltipPanel.anchorMin = Vector2.zero;
        tooltipPanel.anchorMax = Vector2.one;
        tooltipPanel.sizeDelta = Vector2.zero;

        tooltipCanvasGroup = bgGo.GetComponent<CanvasGroup>();
        tooltipMask = bgGo.GetComponent<RectMask2D>();

        _bgImg = bgGo.GetComponent<Image>();
        _bgImg.color = labelBackgroundColor;

        nameplateButton = bgGo.GetComponent<Button>();

        // Bordo neon olografico attorno alla targhetta
        GameObject borderGo = new GameObject("Border_Neon", typeof(RectTransform), typeof(Image));
        borderGo.transform.SetParent(tooltipPanel, false);
        RectTransform borderRt = borderGo.GetComponent<RectTransform>();
        borderRt.anchorMin = Vector2.zero;
        borderRt.anchorMax = Vector2.one;
        borderRt.sizeDelta = Vector2.zero;
        _borderImg = borderGo.GetComponent<Image>();
        _borderImg.color = labelBorderColor;
        _borderImg.raycastTarget = false;
        borderGo.SetActive(showNeonBorder);

        // Testo Nome con auto-sizing elegante
        GameObject textGo = new GameObject("Text_Name", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(tooltipPanel, false);
        RectTransform textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0.42f);
        textRect.anchorMax = new Vector2(1f, 0.95f);
        textRect.offsetMin = new Vector2(12f, 0f);
        textRect.offsetMax = new Vector2(-12f, 0f);

        targetNameText = textGo.GetComponent<TextMeshProUGUI>();
        targetNameText.text = "SETTORE";
        targetNameText.fontSize = nameFontSize;
        targetNameText.fontStyle = nameFontStyle;
        targetNameText.enableAutoSizing = true;
        targetNameText.fontSizeMin = 11f;
        targetNameText.fontSizeMax = nameFontSize;
        targetNameText.textWrappingMode = TextWrappingModes.NoWrap;
        targetNameText.alignment = TextAlignmentOptions.MidlineLeft;
        targetNameText.color = nameTextColor;

        // Testo Sottotitolo (Distanza ed ETA)
        GameObject subGo = new GameObject("Text_SubTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        subGo.transform.SetParent(tooltipPanel, false);
        RectTransform subRect = subGo.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0f, 0.05f);
        subRect.anchorMax = new Vector2(1f, 0.45f);
        subRect.offsetMin = new Vector2(12f, 0f);
        subRect.offsetMax = new Vector2(-12f, 0f);

        _subTitleText = subGo.GetComponent<TextMeshProUGUI>();
        _subTitleText.text = "TELEMETRIA";
        _subTitleText.fontSize = nameFontSize * 0.70f;
        _subTitleText.fontStyle = FontStyles.Normal;
        _subTitleText.enableAutoSizing = true;
        _subTitleText.fontSizeMin = 8f;
        _subTitleText.fontSizeMax = nameFontSize * 0.75f;
        _subTitleText.textWrappingMode = TextWrappingModes.NoWrap;
        _subTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        _subTitleText.color = new Color(0.65f, 0.85f, 1f, 0.85f);
    }

    public void Setup(Camera holoCamera, Material lineMaterial)
    {
        _holoCamera = holoCamera;
        _lineMaterial = lineMaterial;
        EnsureComponents();

        if (tooltipCanvas != null)
        {
            tooltipCanvas.worldCamera = holoCamera;
        }
    }

    public void SetCustomTooltipPrefab(GameObject newPrefab)
    {
        if (customTooltipPrefab == newPrefab && _instantiatedPrefabRef == newPrefab && tooltipCanvas != null)
        {
            return;
        }

        customTooltipPrefab = newPrefab;
        RebuildTooltipCanvas();
    }

    public void RebuildTooltipCanvas()
    {
        if (tooltipCanvas != null)
        {
            Destroy(tooltipCanvas.gameObject);
            tooltipCanvas = null;
            tooltipPanel = null;
            tooltipCanvasGroup = null;
            tooltipMask = null;
            targetNameText = null;
            _subTitleText = null;
            _legacyTargetNameText = null;
            typeIconImage = null;
            _borderImg = null;
            _bgImg = null;
            nameplateButton = null;
        }

        CreateTooltipCanvas();

        if (nameplateButton != null)
        {
            nameplateButton.onClick.RemoveAllListeners();
            nameplateButton.onClick.AddListener(HandleNameplateClick);
        }

        if (currentTarget != null)
        {
            ApplyLabelContent(currentTarget, _activeColor);
        }
        else
        {
            HideImmediate();
        }
    }

    public Color GetActiveSelectionColor(HolographicCelestialDot dot)
    {
        switch (colorMode)
        {
            case MarkerColorMode.AlwaysRed:
                return redSelectionColor;
            case MarkerColorMode.DestinationColor:
                return dot != null ? dot.dotColor : redSelectionColor;
            case MarkerColorMode.CustomColor:
                return customSelectionColor;
            default:
                return redSelectionColor;
        }
    }

    public void AttachTo(HolographicCelestialDot dot)
    {
        if (dot == null || dot.sectorData == null)
        {
            HideAnimated();
            return;
        }

        EnsureComponents();

        // Se l'etichetta 3D è disattivata (Opzione 1): attiva istantaneamente l'evidenziazione sull'astro senza animazione
        if (!showFloatingLabel)
        {
            if (currentTarget != null && currentTarget != dot)
            {
                currentTarget.ResetRingToIdle();
            }
            currentTarget = dot;
            _previousDot = null;
            _nextTarget = null;
            _animTimer = 0f;
            _activeColor = GetActiveSelectionColor(dot);
            dot.SetSelected(true);
            dot.SetRingColor(_activeColor);
            dot.animStemLift = 0f;
            dot.animHorizontalShift = 0f;
            if (tooltipCanvas != null) tooltipCanvas.gameObject.SetActive(false);
            _state = MarkerState.Active;
            return;
        }

        // Se un altro corpo è già selezionato o in corso di animazione, avvia prima il riavvolgimento
        if (currentTarget != null && currentTarget != dot)
        {
            _nextTarget = dot;
            _previousDot = currentTarget;
            _animTimer = 0f;
            _state = MarkerState.Rewinding;
            return;
        }

        if (currentTarget == dot && _state != MarkerState.Hidden && _state != MarkerState.Rewinding)
        {
            return;
        }

        StartForwardSequence(dot);
    }

    private void StartForwardSequence(HolographicCelestialDot dot)
    {
        currentTarget = dot;
        _previousDot = null;
        _nextTarget = null;
        _animTimer = 0f;
        _state = MarkerState.Phase1_ExtendingSegment;

        _activeColor = GetActiveSelectionColor(dot);
        dot.SetSelected(true);

        ApplyLabelContent(dot, _activeColor);

        if (tooltipCanvas != null)
        {
            tooltipCanvas.gameObject.SetActive(true);
            if (_holoCamera != null) tooltipCanvas.worldCamera = _holoCamera;
        }

        if (tooltipCanvasGroup != null)
        {
            tooltipCanvasGroup.alpha = 0f;
        }

        ApplyRevealTransform(0f, false);
        UpdatePositions(0f, false);
    }

    private void ApplyLabelContent(HolographicCelestialDot dot, Color actColor)
    {
        if (dot == null || dot.sectorData == null) return;

        if (targetNameText != null)
        {
            targetNameText.text = !string.IsNullOrEmpty(dot.sectorData.targetName)
                ? dot.sectorData.targetName.ToUpperInvariant()
                : dot.sectorData.id;
            targetNameText.color = syncTextColorWithRing ? actColor : nameTextColor;
        }
        else if (_legacyTargetNameText != null)
        {
            _legacyTargetNameText.text = !string.IsNullOrEmpty(dot.sectorData.targetName)
                ? dot.sectorData.targetName.ToUpperInvariant()
                : dot.sectorData.id;
            _legacyTargetNameText.color = syncTextColorWithRing ? actColor : nameTextColor;
        }

        if (_subTitleText != null)
        {
            string distStr = !string.IsNullOrEmpty(dot.astronomicalDistance)
                ? dot.astronomicalDistance
                : (dot.sectorData.distanceLightYears > 0 ? $"{dot.sectorData.distanceLightYears:0.00} AL" : "ORBITA LOCALE");
            string typeStr = dot.sectorData.celestialType.ToString().ToUpperInvariant();
            _subTitleText.text = $"{distStr} • {typeStr}";
        }

        if (_borderImg != null)
        {
            _borderImg.color = syncBorderWithSelectionColor
                ? new Color(actColor.r, actColor.g, actColor.b, 0.65f)
                : labelBorderColor;
        }

        if (_bgImg != null)
        {
            _bgImg.color = labelBackgroundColor;
        }

        // L'icona dell'etichetta è sempre nascosta per evitare duplicazioni con l'icona sul pianeta
        if (typeIconImage != null)
        {
            typeIconImage.gameObject.SetActive(false);
        }

        if (_hasCustomFitter && tooltipPanel != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(tooltipPanel);
        }
    }

    public void HideAnimated()
    {
        if (currentTarget == null || _state == MarkerState.Hidden) return;

        if (!showFloatingLabel)
        {
            HideImmediate();
            return;
        }

        _nextTarget = null;
        _previousDot = currentTarget;
        _animTimer = 0f;
        _state = MarkerState.Rewinding;
    }

    public void HideImmediate()
    {
        if (currentTarget != null)
        {
            currentTarget.animStemLift = 0f;
            currentTarget.animHorizontalShift = 0f;
            currentTarget.ResetRingToIdle();
            currentTarget = null;
        }
        if (_previousDot != null)
        {
            _previousDot.animStemLift = 0f;
            _previousDot.animHorizontalShift = 0f;
            _previousDot.ResetRingToIdle();
            _previousDot = null;
        }
        _nextTarget = null;
        _state = MarkerState.Hidden;

        if (tooltipCanvas != null) tooltipCanvas.gameObject.SetActive(false);

        SetPanelFullyActive();
    }

    public void Hide()
    {
        HideAnimated();
    }

    private void LateUpdate()
    {
        if (_state == MarkerState.Hidden) return;

        // Se l'etichetta fluttuante è disattivata (Opzione 1), assicurati che il canvas resti spento e gestisci la validità del target
        if (!showFloatingLabel)
        {
            if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
            {
                HideImmediate();
                return;
            }

            if (tooltipCanvas != null && tooltipCanvas.gameObject.activeSelf)
            {
                tooltipCanvas.gameObject.SetActive(false);
            }
            return;
        }

        switch (_state)
        {
            case MarkerState.Phase1_ExtendingSegment:
                UpdatePhase1();
                break;

            case MarkerState.Phase2_RevealingLabel:
                UpdatePhase2();
                break;

            case MarkerState.Active:
                UpdateActive();
                break;

            case MarkerState.Rewinding:
                UpdateRewind();
                break;
        }
    }

    /// <summary>
    /// Fase 1: Al click, l'icona si sposta verso l'alto (lo stelo verticale si allunga rimanendo
    /// collegato al corpo celeste sul piano orbitale) e il cerchietto assume il colore attivo.
    /// </summary>
    private void UpdatePhase1()
    {
        if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
        {
            HideImmediate();
            return;
        }

        _animTimer += Time.unscaledDeltaTime;
        float progress = segmentExtendDuration > 0.001f ? Mathf.Clamp01(_animTimer / segmentExtendDuration) : 1f;
        float ease = EaseOutCubic(progress);

        // 1. Il cerchietto dell'astro passa gradualmente al colore attivo
        Color ringCol = Color.Lerp(currentTarget.idleRingColor, _activeColor, ease);
        currentTarget.SetRingColor(ringCol);

        // 2. L'icona si solleva verso l'alto (lo stelo verticale si allunga)
        float scaleFactor = GetScaleFactor(currentTarget);
        float safeLiftFactor = GetTopSafeMarginFactor(currentTarget);
        float currentLift = Mathf.Lerp(0f, iconLiftDistance * scaleFactor * safeLiftFactor, ease);
        currentTarget.animStemLift = currentLift;
        currentTarget.animHorizontalShift = 0f;

        // L'etichetta rimane invisibile durante il sollevamento verticale
        if (tooltipCanvasGroup != null) tooltipCanvasGroup.alpha = 0f;

        if (progress >= 1f)
        {
            currentTarget.SetRingColor(_activeColor);
            _state = MarkerState.Phase2_RevealingLabel;
            _animTimer = 0f;
        }
    }

    /// <summary>
    /// Fase 2: L'icona si sposta a sinistra (o a destra se vicino al bordo destro),
    /// lasciando comparire i due testi dell'etichetta e lo sfondo nero alla sua destra (o sinistra).
    /// </summary>
    private void UpdatePhase2()
    {
        if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
        {
            HideImmediate();
            return;
        }

        _animTimer += Time.unscaledDeltaTime;
        float progress = labelRevealDuration > 0.001f ? Mathf.Clamp01(_animTimer / labelRevealDuration) : 1f;
        float ease = EaseOutCubic(progress);

        float scaleFactor = GetScaleFactor(currentTarget);
        float safeLiftFactor = GetTopSafeMarginFactor(currentTarget);
        currentTarget.animStemLift = iconLiftDistance * scaleFactor * safeLiftFactor;

        // Calcola direzione orizzontale in base alla posizione a schermo (Smart Flip)
        float dir = GetHorizontalDirection(currentTarget);
        float currentShift = Mathf.Lerp(0f, iconShiftDistance * scaleFactor * dir, ease);
        currentTarget.animHorizontalShift = currentShift;

        // Rivelazione graduale dell'etichetta
        UpdatePositions(ease, false);
        ApplyRevealTransform(ease, false);

        if (progress >= 1f)
        {
            SetPanelFullyActive();
            _state = MarkerState.Active;
        }
    }

    private void UpdateActive()
    {
        if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
        {
            HideImmediate();
            return;
        }

        float scaleFactor = GetScaleFactor(currentTarget);
        float safeLiftFactor = GetTopSafeMarginFactor(currentTarget);
        currentTarget.animStemLift = iconLiftDistance * scaleFactor * safeLiftFactor;

        float dir = GetHorizontalDirection(currentTarget);
        currentTarget.animHorizontalShift = iconShiftDistance * scaleFactor * dir;

        UpdatePositions(1f, false);
        SetPanelFullyActive();
    }

    /// <summary>
    /// Riavvolgimento fluido:
    /// - Primo stadio: l'etichetta si ritrae e l'icona torna orizzontalmente in asse.
    /// - Secondo stadio: l'icona scende verso il basso fino allo stelo normale e il cerchio torna a riposo.
    /// </summary>
    private void UpdateRewind()
    {
        HolographicCelestialDot dotToRewind = _previousDot != null ? _previousDot : currentTarget;
        if (dotToRewind == null)
        {
            FinishRewind();
            return;
        }

        _animTimer += Time.unscaledDeltaTime;
        float progress = rewindDuration > 0.001f ? Mathf.Clamp01(_animTimer / rewindDuration) : 1f;

        float scaleFactor = GetScaleFactor(dotToRewind);
        float safeLiftFactor = GetTopSafeMarginFactor(dotToRewind);
        float targetLift = iconLiftDistance * scaleFactor * safeLiftFactor;
        float dir = GetHorizontalDirection(dotToRewind);
        float targetShift = iconShiftDistance * scaleFactor * dir;

        if (progress < 0.5f)
        {
            // Stadio A: Etichetta scompare e icona ritorna orizzontalmente in asse
            float pSub = progress / 0.5f;
            float easeSub = EaseInCubic(1f - pSub);

            ApplyRevealTransform(easeSub, true);
            dotToRewind.animHorizontalShift = Mathf.Lerp(0f, targetShift, easeSub);
            dotToRewind.animStemLift = targetLift;
            UpdatePositions(easeSub, true);
        }
        else
        {
            // Stadio B: Icona scende verso il basso fino alla quota base, anello torna al colore idle
            if (tooltipCanvasGroup != null) tooltipCanvasGroup.alpha = 0f;
            dotToRewind.animHorizontalShift = 0f;

            float pSub = (progress - 0.5f) / 0.5f;
            float easeSub = EaseInCubic(1f - pSub);

            dotToRewind.animStemLift = Mathf.Lerp(0f, targetLift, easeSub);

            Color ringCol = Color.Lerp(dotToRewind.idleRingColor, _activeColor, easeSub);
            dotToRewind.SetRingColor(ringCol);
        }

        if (progress >= 1f)
        {
            dotToRewind.animStemLift = 0f;
            dotToRewind.animHorizontalShift = 0f;
            dotToRewind.ResetRingToIdle();
            FinishRewind();
        }
    }

    private void FinishRewind()
    {
        if (_previousDot != null)
        {
            _previousDot.animStemLift = 0f;
            _previousDot.animHorizontalShift = 0f;
            _previousDot.ResetRingToIdle();
            _previousDot = null;
        }

        if (_nextTarget != null)
        {
            HolographicCelestialDot next = _nextTarget;
            _nextTarget = null;
            StartForwardSequence(next);
        }
        else
        {
            HideImmediate();
        }
    }

    private void ApplyRevealTransform(float progress, bool isRewind)
    {
        if (tooltipPanel == null) return;

        float ease = isRewind ? EaseInCubic(progress) : EaseOutCubic(progress);

        switch (revealMode)
        {
            case LabelRevealMode.ExpandFromSegmentTip:
                float scaleX = Mathf.Lerp(0.01f, 1f, ease);
                float scaleY = Mathf.Lerp(0.20f, 1f, ease);
                tooltipPanel.localScale = new Vector3(scaleX, scaleY, 1f);
                tooltipPanel.anchoredPosition = Vector2.zero;
                if (!_isCustomPrefab && !_hasCustomFitter) tooltipPanel.sizeDelta = Vector2.zero;
                else if (_isCustomPrefab) tooltipPanel.sizeDelta = _customPrefabOriginalSize;
                if (tooltipCanvasGroup != null) tooltipCanvasGroup.alpha = ease;
                break;

            case LabelRevealMode.UnrollFromSegmentTip:
                tooltipPanel.localScale = Vector3.one;
                float targetW = _isCustomPrefab ? _customPrefabOriginalSize.x : ((_hasCustomFitter && tooltipPanel.rect.width > 10f) ? tooltipPanel.rect.width : labelSize.x);
                float widthOffset = Mathf.Lerp(-targetW, 0f, ease);
                tooltipPanel.sizeDelta = _isCustomPrefab ? new Vector2(_customPrefabOriginalSize.x + widthOffset, _customPrefabOriginalSize.y) : new Vector2(widthOffset, 0f);
                tooltipPanel.anchoredPosition = Vector2.zero;
                if (tooltipCanvasGroup != null) tooltipCanvasGroup.alpha = Mathf.Clamp01(ease * 1.5f);
                break;

            case LabelRevealMode.SlideFromSegmentTip:
                tooltipPanel.localScale = Vector3.one;
                if (!_isCustomPrefab && !_hasCustomFitter) tooltipPanel.sizeDelta = Vector2.zero;
                else if (_isCustomPrefab) tooltipPanel.sizeDelta = _customPrefabOriginalSize;
                bool isFlipped = currentTarget != null && GetHorizontalDirection(currentTarget) > 0f;
                float slideDir = isFlipped ? 1f : -1f;
                float curX = Mathf.Lerp(slideDir * slideOffsetPixels, 0f, ease);
                tooltipPanel.anchoredPosition = new Vector2(curX, 0f);
                if (tooltipCanvasGroup != null) tooltipCanvasGroup.alpha = ease;
                break;

            case LabelRevealMode.FadeFromSegmentTip:
                tooltipPanel.localScale = Vector3.one;
                if (!_isCustomPrefab && !_hasCustomFitter) tooltipPanel.sizeDelta = Vector2.zero;
                else if (_isCustomPrefab) tooltipPanel.sizeDelta = _customPrefabOriginalSize;
                tooltipPanel.anchoredPosition = Vector2.zero;
                if (tooltipCanvasGroup != null) tooltipCanvasGroup.alpha = ease;
                break;
        }
    }

    private void SetPanelFullyActive()
    {
        if (tooltipPanel != null)
        {
            tooltipPanel.localScale = Vector3.one;
            if (!_isCustomPrefab && !_hasCustomFitter) tooltipPanel.sizeDelta = Vector2.zero;
            else if (_isCustomPrefab) tooltipPanel.sizeDelta = _customPrefabOriginalSize;
            tooltipPanel.anchoredPosition = Vector2.zero;
        }
        if (tooltipCanvasGroup != null)
        {
            tooltipCanvasGroup.alpha = 1f;
        }
    }

    /// <summary>
    /// Posiziona il Canvas dell'etichetta agganciato direttamente al fianco dell'icona elevata,
    /// con calcolo automatico dell'inversione destra/sinistra e clamping rigoroso entro i margini del frustum dello schermo.
    /// </summary>
    private void UpdatePositions(float progress, bool isRewinding)
    {
        HolographicCelestialDot activeDot = (isRewinding && _previousDot != null) ? _previousDot : currentTarget;
        if (activeDot == null || tooltipCanvas == null) return;

        Vector3 iconPos = activeDot.IconWorldPosition;
        Vector3 camRight = _holoCamera != null ? _holoCamera.transform.right : Vector3.right;
        Vector3 camUp = _holoCamera != null ? _holoCamera.transform.up : Vector3.up;

        float scaleFactor = GetScaleFactor(activeDot);
        float iconRadius = activeDot.CurrentScaledRadius;

        // Determina se aprire a sinistra (flipped) o a destra
        bool isFlipped = GetHorizontalDirection(activeDot) > 0f;

        float currentPanelWidth = _isCustomPrefab ? _customPrefabOriginalSize.x : labelSize.x;
        if (_hasCustomFitter && tooltipPanel != null && tooltipPanel.rect.width > 20f)
        {
            currentPanelWidth = tooltipPanel.rect.width;
        }
        float currentPanelHeight = _isCustomPrefab ? _customPrefabOriginalSize.y : labelSize.y;
        if (_hasCustomFitter && tooltipPanel != null && tooltipPanel.rect.height > 10f)
        {
            currentPanelHeight = tooltipPanel.rect.height;
        }

        Vector2 panelPivot = isFlipped ? new Vector2(1f, 0.5f) : new Vector2(0f, 0.5f);

        // Punto di ancoraggio: immediatamente a destra dell'icona (o a sinistra se flipped)
        float attachOffset = (iconRadius * 0.95f) + (iconLabelSpacing * scaleFactor);
        Vector3 attachPoint = isFlipped
            ? iconPos - (camRight * attachOffset)
            : iconPos + (camRight * attachOffset);

        // Clamping rigoroso ai margini del Viewport (Risolve il problema del taglio ai bordi dello schermo)
        if (_holoCamera != null)
        {
            float panelWorldW = currentPanelWidth * (labelWorldScale * scaleFactor);
            float panelWorldH = currentPanelHeight * (labelWorldScale * scaleFactor);

            float distToCam = Vector3.Distance(_holoCamera.transform.position, attachPoint);
            float frustumHeight = 2.0f * distToCam * Mathf.Tan(_holoCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float frustumWidth = frustumHeight * _holoCamera.aspect;

            Vector3 outerX = isFlipped ? (attachPoint - camRight * panelWorldW) : (attachPoint + camRight * panelWorldW);
            Vector3 vpOuter = _holoCamera.WorldToViewportPoint(outerX);

            if (vpOuter.x > (1f - screenSafeMargin))
            {
                float excess = vpOuter.x - (1f - screenSafeMargin);
                attachPoint -= camRight * (excess * frustumWidth);
            }
            else if (vpOuter.x < screenSafeMargin)
            {
                float excess = screenSafeMargin - vpOuter.x;
                attachPoint += camRight * (excess * frustumWidth);
            }

            Vector3 topY = attachPoint + camUp * (panelWorldH * 0.5f);
            Vector3 vpTop = _holoCamera.WorldToViewportPoint(topY);
            if (vpTop.y > (1f - screenSafeMargin))
            {
                float excess = vpTop.y - (1f - screenSafeMargin);
                attachPoint -= camUp * (excess * frustumHeight);
            }

            Vector3 botY = attachPoint - camUp * (panelWorldH * 0.5f);
            Vector3 vpBot = _holoCamera.WorldToViewportPoint(botY);
            if (vpBot.y < screenSafeMargin)
            {
                float excess = screenSafeMargin - vpBot.y;
                attachPoint += camUp * (excess * frustumHeight);
            }
        }

        RectTransform cRect = tooltipCanvas.GetComponent<RectTransform>();
        if (cRect != null)
        {
            cRect.pivot = panelPivot;
            cRect.sizeDelta = new Vector2(currentPanelWidth, currentPanelHeight);
            cRect.localScale = Vector3.one * (labelWorldScale * scaleFactor);
        }

        if (tooltipPanel != null)
        {
            tooltipPanel.pivot = panelPivot;
        }

        BoxCollider boxCol = tooltipCanvas.GetComponent<BoxCollider>();
        if (boxCol == null) boxCol = tooltipCanvas.gameObject.AddComponent<BoxCollider>();
        boxCol.isTrigger = true;
        boxCol.size = new Vector3(currentPanelWidth, currentPanelHeight, 20f);
        float centerX = isFlipped ? (-currentPanelWidth * 0.5f) : (currentPanelWidth * 0.5f);
        boxCol.center = new Vector3(centerX, 0f, 0f);

        Vector3 toCam = _holoCamera != null ? (_holoCamera.transform.position - attachPoint).normalized : -Vector3.forward;
        tooltipCanvas.transform.position = attachPoint + (toCam * 0.25f * scaleFactor);

        if (_holoCamera != null)
        {
            tooltipCanvas.transform.rotation = _holoCamera.transform.rotation;
        }
    }

    /// <summary>
    /// Calcola la direzione orizzontale in coordinate Viewport:
    /// - Se la destinazione è nella metà destra dello schermo (x > threshold): restituisce +1 (icona a destra, etichetta a sinistra)
    /// - Se è nella metà sinistra: restituisce -1 (icona a sinistra, etichetta a destra)
    /// </summary>
    private float GetHorizontalDirection(HolographicCelestialDot dot)
    {
        if (dot == null || _holoCamera == null || !autoFlipAtScreenEdge) return -1f;

        Vector3 vp = _holoCamera.WorldToViewportPoint(dot.DotWorldPosition);
        return vp.x > horizontalFlipThreshold ? 1f : -1f;
    }

    /// <summary>
    /// Smorza progressivamente il sollevamento verticale se il corpo celeste si trova troppo vicino al bordo superiore dello schermo.
    /// </summary>
    private float GetTopSafeMarginFactor(HolographicCelestialDot dot)
    {
        if (dot == null || _holoCamera == null) return 1f;

        Vector3 vp = _holoCamera.WorldToViewportPoint(dot.DotWorldPosition);
        if (vp.y > 0.76f)
        {
            return Mathf.Clamp01((0.92f - vp.y) / 0.16f);
        }
        return 1f;
    }

    private float GetScaleFactor(HolographicCelestialDot dot)
    {
        if (!keepConstantScreenSize || _holoCamera == null || dot == null) return 1f;
        float dist = Vector3.Distance(_holoCamera.transform.position, dot.DotWorldPosition);
        return dist / Mathf.Max(0.1f, referenceDistance);
    }

    private void HandleNameplateClick()
    {
        if (currentTarget != null && currentTarget.sectorData != null)
        {
            OnConfirmSelection?.Invoke(currentTarget.sectorData);
        }
    }

    private static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float f = 1f - t;
        return 1f - f * f * f;
    }

    private static float EaseInCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t;
    }
}
