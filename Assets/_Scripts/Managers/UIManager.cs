// --- File: _Scripts\UIManager.cs ---
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;                                        
using BreakInfinity; 
using System; 
using System.Collections; 
using System.Collections.Generic; 

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("--- INTRO & VISIBILITY ---")]
    public CanvasGroup mainHUDGroup; 

    [Header("Formattazione Testo")]
    [Tooltip("Spaziatura fissa per i numeri. Se i numeri sono troppo larghi, abbassa a 0.55 o 0.5. Se si sovrappongono, alza a 0.65.")]
    [Range(0.4f, 1.0f)]
    public float monospaceSize = 0.6f;

    [Header("Top HUD - Standard")]
    public TextMeshProUGUI scoreText;                                        
    public TextMeshProUGUI incomeText;
    public Image incomeIcon; 
    public TextMeshProUGUI logisticsStatusText; 

    [Header("Top HUD - Logistics Capacity (Hybrid/Reactive)")]
    [Tooltip("Contenitore dello slot del Limite Logistico (riga separata in Text_Container)")]
    public GameObject logisticsCapContainer;
    [Tooltip("Testo numerico per il Limite Logistico")]
    public TextMeshProUGUI logisticsCapText;
    [Tooltip("Icona opzionale per il Limite Logistico")]
    public Image logisticsCapIcon;
    [Tooltip("Soglia relativa di visualizzazione del limite logistico (default 0.85 = compare all'85% del cap o in bottleneck)")]
    [Range(0.5f, 1.0f)]
    public float logisticsCapWarningThreshold = 0.85f;
    [Tooltip("Colore quando la logistica è vicina alla saturazione (es. 85%-99%)")]
    public Color logisticsNearCapColor = new Color(1f, 0.75f, 0.2f, 1f);
    [Tooltip("Durata in secondi della visualizzazione su tocco manuale dell'income")]
    public float logisticsManualRevealDuration = 4.0f; 

    [Header("Bottleneck / Logistics Warning")]
    public GameObject bottleneckIndicator;
    public TextMeshProUGUI bottleneckText;
    public Image bottleneckIcon;
    public float bottleneckBlinkSpeed = 3.0f;
    public Color bottleneckWarningColor = new Color(1f, 0.2f, 0.2f, 1f); 
    [Tooltip("Tempo in secondi di permanenza nel limite logistico prima che venga inviata la notifica in-app.")]
    public float bottleneckNotificationDelay = 60f; 
    
    [Header("Multiplier UI")]
    public GameObject multiplierContainer; 
    public TextMeshProUGUI energyMultiplierText;
    public Color multiplierTextColor = new Color(0f, 1f, 1f, 1f);

    [Header("Top-Left Stats Panel")]
    [Tooltip("Pannello principale in alto a sinistra (Text_Container con VerticalLayoutGroup e ContentSizeFitter)")]
    public RectTransform textContainer;

    public TextMeshProUGUI emitterCountText; 
    public Image emitterIcon; 

    [Header("--- Colonization Warning HUD ---")]
    [Tooltip("GameObject avviso saturazione colonizzazione pianeta (attivo solo tra 90% e 100%)")]
    public GameObject planetSaturationIndicator;
    public TextMeshProUGUI planetSaturationText;
    public Color colonizationWarningColor = new Color(1f, 0.65f, 0.1f, 1f);
    public Color colonizationFullColor = new Color(1f, 0.25f, 0.25f, 1f);

    public TextMeshProUGUI storageText; 

    [Header("Top HUD - Special Currencies")]
    public TextMeshProUGUI pureIridiumText;
    public Image pureIridiumIcon; 
    public Color pureIridiumColor = Color.magenta; 
    [Tooltip("Testo UI indicatore dell'iridio accumulato di recente (posizionato a destra del valore)")]
    public TextMeshProUGUI pureIridiumRewardText;
    [Tooltip("Tempo in secondi di persistenza del testo indicatore dell'iridio accumulato dopo l'ultimo arrivo al serbatoio")]
    public float pureIridiumFeedbackDuration = 1.5f;
    [Tooltip("Durata in secondi della dissolvenza in entrata (fade in)")]
    public float pureIridiumFadeInDuration = 0.25f;
    [Tooltip("Durata in secondi della dissolvenza in uscita (fade out)")]
    public float pureIridiumFadeOutDuration = 0.4f;

    [Header("--- Nanobot Growth ---")]
    public TextMeshProUGUI emitterGrowthText;
    public Image emitterProgressPie; 

    [Header("Bottom Deck")]
    public GameObject mainEnergyButtonObj; 
    
    [Header("RESET QUANTISTICO")]
    public Button prestigeButton;
    public TextMeshProUGUI prestigeInfoText;

    [Header("PLANET TRAVEL")]
    public GameObject planetTravelPanel;
    public Button startPreparationButton;
    public Button startTravelButton;
    public TextMeshProUGUI planetValueText;
    public Slider launchProgressBar;
    public TextMeshProUGUI travelStatusText; 
    public TextMeshProUGUI travelInfoText; 

    [Header("Visual Feedback")]
    public Color normalColor = Color.white;        
    public Color warningColor = new Color(1f, 0.3f, 0.3f); 
    
    private GameManager gm;
    private PlanetManager pm;
    
    private Coroutine _iridiumFeedbackRoutine;
    private bool _isShowingIridiumFeedback = false; 
    private int _accumulatedIridiumGain = 0; 
    private CanvasGroup _iridiumRewardCanvasGroup;
    private bool _isFadingOutIridiumReward = false; 

    private CanvasGroup _multCanvasGroup;
    private RectTransform _multiplierRect;
    private RectTransform _multiplierParentRect;
    private HorizontalOrVerticalLayoutGroup _multiplierParentLayout;
    private bool _isMultiplierInHorizontalRow = false;
    private ContentSizeFitter _multiplierCsf;
    private HorizontalLayoutGroup _multiplierHlg;
    private RectTransform _textContainerRect;
    private VerticalLayoutGroup _textContainerLayout;
    private float _naturalMultiplierHeight = 37.63f;
    private bool _isMultVisible = false;

    // Cache anti-GC e anti-ricostruzione mesh TMP per RefreshUI / Update
    private float _uiPeriodicTimer = 0f;
    private const float UI_PERIODIC_INTERVAL = 0.20f;
    private string _lastScoreRaw = null;
    private string _lastIncomeRaw = null;
    private double _lastMaxOfflineSec = -1.0;
    private BigDouble _lastPureIridium = -1;
    private int _lastEmitterCount = -1;
    private int _lastEmitterCap = -1;
    private int _lastMultCents = -1;
    private bool _lastGrowthPaused = false;
    private bool _hasGrowthCache = false;
    private int _lastGrowthSpeedCents = -1;
    private BigDouble _lastPrestigeLifetime = -1;
    private BigDouble _lastScientificNodes = -1;
    private bool _lastQuantumResetUnlocked = false;
    private bool _hasInitializedPrestigeCache = false;
    private int _lastSaturationPercent = -1;
    private BlinkingUIEffect _cachedSaturationBlink = null;
    private float _monoTagSizeCache = -1f;
    private string _monoTagOpenCache = null;
    private readonly System.Text.StringBuilder _monoSb = new System.Text.StringBuilder(64);
    private int _lastLogUnitCount = -1;
    private int _lastLogUnitCap = -1;
    private bool _lastLogOc = false;
    private string _lastLogProdStr = null;
    private string _lastLogCapStr = null;
    private Coroutine _multAnimRoutine;

    private CanvasGroup _logisticsCanvasGroup;
    private RectTransform _logisticsRect;
    private RectTransform _logisticsParentRect;
    private HorizontalOrVerticalLayoutGroup _logisticsParentLayout;
    private bool _isLogisticsInHorizontalRow = false;
    private ContentSizeFitter _logisticsCsf;
    private HorizontalLayoutGroup _logisticsHlg;
    private float _naturalLogisticsHeight = 35f;
    private bool _isLogisticsVisible = false;
    private Coroutine _logisticsAnimRoutine;
    private float _logisticsManualRevealTimer = 0f;
    private bool _isLogisticsManuallyOpen = false;
    private bool _isLogisticsCapInitialized = false;
    private float _lastIncomeClickTime = -1f;
    private float _lastIridiumClickTime = -1f;

    private CanvasGroup _pieCanvasGroup;
    private bool _isPieVisible = false;
    private Coroutine _pieAnimRoutine;

    private List<GameObject> _registeredMenus = new List<GameObject>();
    private float _closingEndTime = 0f; 

    private NumberDigitAnimator _scoreAnimator;
    private NumberDigitAnimator _incomeAnimator;
    private bool _hasTriggeredBottleneckNotification = false;
    private float _bottleneckTimer = 0f;
    private BigDouble _lastLogisticsCap = 0;
    private string _lastLogisticsPercentText = null;
    private Color _lastLogisticsColor = Color.clear;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject); 
            return;
        }
        Instance = this;

        if (multiplierContainer != null)
        {
            // Se multiplierContainer puntava al testo figlio anziché al contenitore slot, risolvi al contenitore padre
            if (multiplierContainer.name == "EnergyMultiplierText" && multiplierContainer.transform.parent != null && multiplierContainer.transform.parent.name.Contains("Multiplier"))
            {
                multiplierContainer = multiplierContainer.transform.parent.gameObject;
            }

            _multiplierRect = multiplierContainer.GetComponent<RectTransform>();
            _multiplierParentRect = multiplierContainer.transform.parent as RectTransform;
            if (_multiplierParentRect != null)
            {
                _multiplierParentLayout = _multiplierParentRect.GetComponent<HorizontalOrVerticalLayoutGroup>();
                _isMultiplierInHorizontalRow = _multiplierParentLayout is HorizontalLayoutGroup;
            }
            _multiplierHlg = multiplierContainer.GetComponent<HorizontalLayoutGroup>();
            _multiplierCsf = multiplierContainer.GetComponent<ContentSizeFitter>();

            if (textContainer != null)
            {
                _textContainerRect = textContainer;
                _textContainerLayout = _textContainerRect.GetComponent<VerticalLayoutGroup>();
            }
            else if (_multiplierParentRect != null)
            {
                VerticalLayoutGroup vlg = _multiplierParentRect.GetComponent<VerticalLayoutGroup>();
                if (vlg != null)
                {
                    _textContainerRect = _multiplierParentRect;
                    _textContainerLayout = vlg;
                }
                else if (_multiplierParentRect.parent is RectTransform gpRect)
                {
                    _textContainerRect = gpRect;
                    _textContainerLayout = gpRect.GetComponent<VerticalLayoutGroup>();
                }
            }

            _multCanvasGroup = multiplierContainer.GetComponent<CanvasGroup>();
            if (_multCanvasGroup == null) _multCanvasGroup = multiplierContainer.AddComponent<CanvasGroup>();

            if (multiplierContainer.GetComponent<RectMask2D>() == null)
            {
                multiplierContainer.AddComponent<RectMask2D>();
            }

            if (_multiplierCsf != null)
            {
                if (_isMultiplierInHorizontalRow)
                {
                    _multiplierCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                    _multiplierCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                }
                else
                {
                    _multiplierCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
                }
            }

            float naturalH = _multiplierRect != null ? _multiplierRect.sizeDelta.y : 0f;
            if (naturalH <= 0f && _multiplierRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_multiplierRect);
                naturalH = LayoutUtility.GetPreferredHeight(_multiplierRect);
            }
            if (naturalH <= 0f) naturalH = 37.63f;
            _naturalMultiplierHeight = naturalH;

            float spacing = _multiplierParentLayout != null ? _multiplierParentLayout.spacing : 10f;
            _multCanvasGroup.alpha = 0f;
            _isMultVisible = false;
            if (_multiplierRect != null)
            {
                if (_isMultiplierInHorizontalRow)
                {
                    _multiplierRect.sizeDelta = new Vector2(-spacing, _multiplierRect.sizeDelta.y);
                }
                else
                {
                    _multiplierRect.sizeDelta = new Vector2(_multiplierRect.sizeDelta.x, -spacing);
                }
            }
            multiplierContainer.SetActive(false);

            if (_multiplierParentRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_multiplierParentRect);
            }
        }

        if (emitterProgressPie != null)
        {
            _pieCanvasGroup = emitterProgressPie.GetComponent<CanvasGroup>();
            if (_pieCanvasGroup == null) _pieCanvasGroup = emitterProgressPie.gameObject.AddComponent<CanvasGroup>();

            _pieCanvasGroup.alpha = 0f;
            _isPieVisible = false;
            emitterProgressPie.gameObject.SetActive(true); 
        }

        EnsurePureIridiumRewardText();
        if (_iridiumRewardCanvasGroup != null)
        {
            _iridiumRewardCanvasGroup.alpha = 0f;
        }
        if (pureIridiumRewardText != null)
        {
            pureIridiumRewardText.text = "";
            pureIridiumRewardText.gameObject.SetActive(false);
        }

        Input.multiTouchEnabled = true;
        EnsureEnergyButtonIntegrated();
        EnsureLogisticsCapUI();
    }

    void Start()
    {
        Input.multiTouchEnabled = true;
        EnsureEnergyButtonIntegrated();
        EnsureLogisticsCapUI();
        SetupIncomeClickTrigger();
        SetupPureIridiumClickTrigger();
        gm = GameManager.Instance;
        pm = PlanetManager.Instance;
        
        if (scoreText != null) _scoreAnimator = scoreText.GetComponent<NumberDigitAnimator>();
        if (incomeText != null) _incomeAnimator = incomeText.GetComponent<NumberDigitAnimator>();

        SetupTopLeftPanelLayout();
        SetupBottleneckIndicator();
        EnsurePlanetSaturationIndicator();
        if (planetSaturationIndicator != null) planetSaturationIndicator.SetActive(false);
        DisableLegacyIridiumCargoHUDIndicator();

        if (gm != null)
        {
            _lastLogisticsCap = gm.LogisticsCap;
            gm.OnEconomyUpdated -= RefreshUI; 
            gm.OnEconomyUpdated += RefreshUI;
            
            if(prestigeButton) 
            {
                prestigeButton.onClick.RemoveAllListeners();
                prestigeButton.onClick.AddListener(gm.PerformQuantumReset);
            }

            SetupPlanetButtons(); 
            SetupHoldButton();
            RefreshUI();
        }
    }

    #region Income Research Delta (badge + tween visivo)
    [Header("Income Research Feedback")]
    public float incomeTweenDuration = 0.5f;
    public float incomeDeltaHoldTime = 1.5f;
    public float incomeDeltaFadeTime = 0.5f;
    public Color incomeDeltaColor = new Color(0.3f, 1f, 0.4f, 1f);

    private BigDouble _incomeTweenFrom = 0;   // scarto visivo iniziale (display = live - scarto residuo)
    private float _incomeTweenT = 1f;         // 0..1, >=1 = tween finito
    private BigDouble _incomeDeltaAccum = 0;
    private float _incomeDeltaTimer = 0f;
    private TextMeshProUGUI _incomeDeltaText;

    /// <summary>Chiamato da ResearchManager dopo l'acquisto: i valori reali sono già aggiornati, qui cambia solo la visualizzazione.</summary>
    public void OnResearchIncomeChanged(BigDouble before, BigDouble after)
    {
        BigDouble delta = after - before;
        if (delta <= 0) return;

        _incomeTweenFrom = CurrentIncomeTweenOffset() + delta;
        _incomeTweenT = 0f;

        _incomeDeltaAccum = (_incomeDeltaTimer > 0f ? _incomeDeltaAccum : (BigDouble)0) + delta;
        _incomeDeltaTimer = incomeDeltaHoldTime + incomeDeltaFadeTime;
        EnsureIncomeDeltaText();
        if (_incomeDeltaText != null)
        {
            SyncIncomeDeltaStyle();
            _incomeDeltaText.text = $"+{FormatNumber(_incomeDeltaAccum)}/s";
            _incomeDeltaText.gameObject.SetActive(true);
        }
        UpdateIncomeText();
    }

    private BigDouble CurrentIncomeTweenOffset()
    {
        if (_incomeTweenT >= 1f) return 0;
        return _incomeTweenFrom * (double)(1f - _incomeTweenT);
    }

    private void UpdateIncomeText()
    {
        if (incomeText == null || gm == null) return;
        BigDouble shown = gm.EffectiveIncomePerSec - CurrentIncomeTweenOffset();
        if (shown < 0) shown = 0;
        string rawIncome = FormatNumber(shown);
        if (rawIncome != _lastIncomeRaw)
        {
            _lastIncomeRaw = rawIncome;
            string val = $"{ApplyMonospaceFix(rawIncome)}/s";
            if (_incomeAnimator != null) _incomeAnimator.SetText(val);
            else incomeText.text = val;
        }
    }

    private void EnsureIncomeDeltaText()
    {
        if (_incomeDeltaText != null || incomeText == null) return;
        GameObject obj = new GameObject("IncomeDeltaText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        obj.transform.SetParent(incomeText.transform, false); // figlio del testo: non altera i layout group
        RectTransform rt = obj.GetComponent<RectTransform>();
        Vector2 pivot = incomeText.rectTransform.pivot;
        rt.anchorMin = rt.anchorMax = pivot;
        rt.pivot = new Vector2(0f, 0.5f);
        rt.sizeDelta = new Vector2(300f, incomeText.fontSize * 1.2f);

        _incomeDeltaText = obj.GetComponent<TextMeshProUGUI>();
        SyncIncomeDeltaStyle();
        _incomeDeltaText.alignment = TextAlignmentOptions.Left;
        _incomeDeltaText.enableWordWrapping = false;
        _incomeDeltaText.overflowMode = TextOverflowModes.Overflow;
        _incomeDeltaText.raycastTarget = false;
        obj.SetActive(false);
    }

    private void SyncIncomeDeltaStyle()
    {
        if (_incomeDeltaText == null || incomeText == null) return;
        if (incomeText.font != null) _incomeDeltaText.font = incomeText.font;
        if (incomeText.fontSharedMaterial != null) _incomeDeltaText.fontSharedMaterial = incomeText.fontSharedMaterial;
        _incomeDeltaText.fontStyle = incomeText.fontStyle;
        _incomeDeltaText.fontWeight = incomeText.fontWeight;
        _incomeDeltaText.characterSpacing = incomeText.characterSpacing;
        _incomeDeltaText.fontSize = incomeText.fontSize;
        _incomeDeltaText.color = incomeText.color;
        _incomeDeltaText.rectTransform.sizeDelta = new Vector2(300f, incomeText.fontSize * 1.2f);
    }

    private void TickIncomeFeedback(float dt)
    {
        if (_incomeTweenT < 1f)
        {
            _incomeTweenT = Mathf.Min(1f, _incomeTweenT + dt / Mathf.Max(0.01f, incomeTweenDuration));
            UpdateIncomeText();
        }

        if (_incomeDeltaTimer > 0f && _incomeDeltaText != null)
        {
            _incomeDeltaTimer -= dt;
            if (_incomeDeltaTimer <= 0f)
            {
                _incomeDeltaTimer = 0f;
                _incomeDeltaAccum = 0;
                _incomeDeltaText.gameObject.SetActive(false);
                return;
            }
            float alpha = Mathf.Clamp01(_incomeDeltaTimer / Mathf.Max(0.01f, incomeDeltaFadeTime));
            Color c = incomeText != null ? incomeText.color : incomeDeltaColor;
            c.a *= alpha;
            _incomeDeltaText.color = c;

            Bounds b = incomeText.textBounds;
            RectTransform rt = _incomeDeltaText.rectTransform;
            rt.anchoredPosition = new Vector2(b.max.x + 12f, b.center.y);
        }
    }
    #endregion

    private void Update()
    {
        float dt = Time.deltaTime;
        TickIncomeFeedback(Time.unscaledDeltaTime);
        if (_logisticsManualRevealTimer > 0f)
        {
            _logisticsManualRevealTimer -= Time.unscaledDeltaTime;
            if (_logisticsManualRevealTimer <= 0f)
            {
                _logisticsManualRevealTimer = 0f;
                _isLogisticsManuallyOpen = false;
                UpdateLogisticsCapUI();
            }
        }

        _uiPeriodicTimer += dt;
        if (_uiPeriodicTimer >= UI_PERIODIC_INTERVAL)
        {
            float elapsed = _uiPeriodicTimer;
            _uiPeriodicTimer = 0f;
            CheckBottleneck();
            UpdateBottleneckNotificationTimer(elapsed);
            UpdateLogisticsCapUI();
        }
    }

    /// <summary>
    /// Assicura che il tasto di produzione energia (ClickButton) sia stabilmente integrato
    /// all'interno del MainHUD (e precisamente nel Bottom_Panel dove risiede il Placeholder),
    /// comportandosi esattamente all'unisono con tutto il resto della Canvas senza ritardi o desincronizzazioni.
    /// </summary>
    public void EnsureEnergyButtonIntegrated()
    {
        if (mainEnergyButtonObj == null) return;

        // Se il bottone si trova ancora orfano dentro un pannello esterno o "Fake" (es. Intro_BottomPanel_Fake),
        // lo integriamo nel Bottom_Panel reale al posto del Placeholder.
        if (mainHUDGroup != null && !mainEnergyButtonObj.transform.IsChildOf(mainHUDGroup.transform))
        {
            Transform bottomPanel = mainHUDGroup.transform.Find("Bottom_Panel");
            if (bottomPanel == null)
            {
                Transform[] allChildren = mainHUDGroup.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allChildren.Length; i++)
                {
                    if (allChildren[i].name == "Bottom_Panel")
                    {
                        bottomPanel = allChildren[i];
                        break;
                    }
                }
            }

            if (bottomPanel != null)
            {
                Transform placeholder = bottomPanel.Find("Placeholder");
                int targetIndex = placeholder != null ? placeholder.GetSiblingIndex() : -1;
                Transform oldParent = mainEnergyButtonObj.transform.parent;

                mainEnergyButtonObj.transform.SetParent(bottomPanel, false);
                if (targetIndex >= 0)
                {
                    mainEnergyButtonObj.transform.SetSiblingIndex(targetIndex);
                    if (placeholder != null)
                    {
                        Destroy(placeholder.gameObject);
                    }
                }

                if (oldParent != null && oldParent.name.Contains("Fake"))
                {
                    oldParent.gameObject.SetActive(false);
                }

                if (bottomPanel is RectTransform rt)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
                }
            }
        }

        // Assicura che il CanvasGroup interno al tasto abbia alpha 1f in modo da
        // ereditare la trasparenza uniforme del MainHUD senza attenuazioni secondarie o sfasature.
        CanvasGroup cg = mainEnergyButtonObj.GetComponent<CanvasGroup>();
        if (cg != null)
        {
            cg.alpha = 1f;
            cg.blocksRaycasts = true;
            cg.interactable = true;
        }

        EnsureBottomPanelOnTop();
    }

    /// <summary>
    /// Mantiene il Bottom_Panel (e quindi EnergyButton) sopra i pannelli di navigazione dell'HUD
    /// così che il giocatore possa continuare a premere o tenere premuto EnergyButton mentre naviga nei menu.
    /// </summary>
    public void EnsureBottomPanelOnTop()
    {
        if (mainHUDGroup == null || mainEnergyButtonObj == null) return;
        if (!mainEnergyButtonObj.transform.IsChildOf(mainHUDGroup.transform)) return;

        Transform bottomPanel = mainEnergyButtonObj.transform.parent;
        if (bottomPanel != null && bottomPanel.parent == mainHUDGroup.transform)
        {
            bottomPanel.SetAsLastSibling();
        }
    }

    public void SetHUDVisibility(bool visible, float duration = 0.5f)
    {
        if (mainHUDGroup == null) return;
        StartCoroutine(FadeCanvasGroup(mainHUDGroup, visible ? 1f : 0f, duration));

        // Se l'energy button non è figlio di mainHUDGroup, sfumalo all'unisono
        if (mainEnergyButtonObj != null && !mainEnergyButtonObj.transform.IsChildOf(mainHUDGroup.transform))
        {
            CanvasGroup cg = mainEnergyButtonObj.GetComponent<CanvasGroup>();
            if (cg != null) StartCoroutine(FadeCanvasGroup(cg, visible ? 1f : 0f, duration));
        }
    }

    [Header("Zen Minimal Map HUD")]
    [Tooltip("CanvasGroup opzionale per il contenitore dei comandi inferiori (Tap/Upgrade) da nascondere in mappa 3D.")]
    public CanvasGroup bottomDeckGroup;

    /// <summary>
    /// Attiva o disattiva la modalita' HUD Zen Minimal per la Mappa 3D:
    /// Nasconde i comandi inferiori di produzione/tap per dare risalto al cosmo,
    /// mantenendo intatta la barra superiore con le valute.
    /// </summary>
    public void SetZenMapHUD(bool inMapMode)
    {
        if (bottomDeckGroup != null)
        {
            StartCoroutine(FadeCanvasGroup(bottomDeckGroup, inMapMode ? 0f : 1f, 0.25f));
        }
        else if (mainEnergyButtonObj != null)
        {
            // Se la mappa 3D o la scena mantengono il tasto energia attivo, non lo sfumiamo con coroutine sfasate:
            // il bottone segue l'alpha uniforme del MainHUD.
            if (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.keepEnergyTapButton)
            {
                CanvasGroup ecg = mainEnergyButtonObj.GetComponent<CanvasGroup>();
                if (ecg != null)
                {
                    ecg.alpha = 1f;
                    ecg.blocksRaycasts = true;
                    ecg.interactable = true;
                }
                return;
            }

            Transform parent = mainEnergyButtonObj.transform.parent;
            CanvasGroup cg = parent != null ? parent.GetComponent<CanvasGroup>() : null;
            if (cg == null)
            {
                cg = mainEnergyButtonObj.GetComponent<CanvasGroup>();
                if (cg == null) cg = mainEnergyButtonObj.AddComponent<CanvasGroup>();
            }
            StartCoroutine(FadeCanvasGroup(cg, inMapMode ? 0f : 1f, 0.25f));
        }
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup cg, float targetAlpha, float duration)
    {
        float startAlpha = cg.alpha;
        float timer = 0f;
        if (targetAlpha == 0f) cg.blocksRaycasts = false;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            cg.alpha = Mathf.Lerp(startAlpha, targetAlpha, timer / duration);
            yield return null;
        }
        cg.alpha = targetAlpha;
        if (targetAlpha == 1f) cg.blocksRaycasts = true;
    }

    public void RegisterMenu(GameObject menuPanel)
    {
        if (menuPanel != null && !_registeredMenus.Contains(menuPanel))
        {
            _registeredMenus.Add(menuPanel);
        }
    }

    public void RegisterClosingMenu(float duration)
    {
        float newEndTime = Time.unscaledTime + duration;
        if (newEndTime > _closingEndTime)
        {
            _closingEndTime = newEndTime;
        }
    }

    public float GetClosingDelay()
    {
        if (Time.unscaledTime < _closingEndTime)
        {
            return _closingEndTime - Time.unscaledTime;
        }
        return 0f;
    }

    public void CloseAllMenusExcept(GameObject menuToKeepOpen)
    {
        _registeredMenus.RemoveAll(x => x == null);
        foreach (var menu in _registeredMenus)
        {
            if (menu == menuToKeepOpen) continue;
            
            if (menu.activeSelf)
            {
                UIPopupEffect effect = menu.GetComponent<UIPopupEffect>();
                if (effect != null) 
                {
                    effect.Close(false); 
                }
                else 
                {
                    menu.SetActive(false);
                }
            }
        }
        EnsureBottomPanelOnTop();
    }

    public bool IsAnyMenuOpen()
    {
        _registeredMenus.RemoveAll(x => x == null);
        for (int i = 0; i < _registeredMenus.Count; i++)
        {
            GameObject menu = _registeredMenus[i];
            if (menu != null && menu.activeInHierarchy)
            {
                return true;
            }
        }
        return HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen;
    }

    private void SetupPlanetButtons()
    {
        if (pm == null) return;
        if (startPreparationButton) 
        {
            startPreparationButton.gameObject.SetActive(false);
            startPreparationButton.onClick.RemoveAllListeners();
        }
        if (startTravelButton) 
        {
            startTravelButton.onClick.RemoveAllListeners();
            startTravelButton.onClick.AddListener(() =>
            {
                if (pm != null)
                {
                    pm.StartInterplanetaryTravel();
                }
                else if (InterplanetaryTransitManager.Instance != null)
                {
                    InterplanetaryTransitManager.Instance.RequestTransitLaunch();
                }
            });
        }
    }
    
    void SetupHoldButton()
    {
        if (mainEnergyButtonObj == null) return;

        EventTrigger oldTrigger = mainEnergyButtonObj.GetComponent<EventTrigger>();
        if (oldTrigger != null)
        {
            Destroy(oldTrigger);
        }

        if (mainEnergyButtonObj.GetComponent<EnergyHoldButtonHandler>() == null)
        {
            mainEnergyButtonObj.AddComponent<EnergyHoldButtonHandler>();
        }
    }

    void OnDestroy()
    {
        if (gm != null) gm.OnEconomyUpdated -= RefreshUI;
    }

    void OnEnable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_iridiumFeedbackRoutine != null)
        {
            StopCoroutine(_iridiumFeedbackRoutine);
            _iridiumFeedbackRoutine = null;
        }
        _accumulatedIridiumGain = 0;
        _isShowingIridiumFeedback = false;
        _isFadingOutIridiumReward = false;
        if (_iridiumRewardCanvasGroup != null)
        {
            _iridiumRewardCanvasGroup.alpha = 0f;
        }
        if (pureIridiumRewardText != null)
        {
            pureIridiumRewardText.text = "";
            pureIridiumRewardText.gameObject.SetActive(false);
        }
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        gm = GameManager.Instance;
        pm = PlanetManager.Instance;
        _registeredMenus.RemoveAll(x => x == null);
        
        if (multiplierContainer != null) 
        {
            RectTransform multParent = _multiplierParentRect != null ? _multiplierParentRect : _textContainerRect;
            HorizontalOrVerticalLayoutGroup multLayout = _multiplierParentLayout != null ? _multiplierParentLayout : _textContainerLayout;
            float spacing = multLayout != null ? multLayout.spacing : 10f;
            if (_isMultiplierInHorizontalRow)
            {
                if (_multiplierCsf != null) _multiplierCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                if (_multiplierRect != null) _multiplierRect.sizeDelta = new Vector2(-spacing, _multiplierRect.sizeDelta.y);
            }
            else if (_multiplierRect != null)
            {
                _multiplierRect.sizeDelta = new Vector2(_multiplierRect.sizeDelta.x, -spacing);
            }
            multiplierContainer.SetActive(false);
            _isMultVisible = false;
            if (multParent != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(multParent);
            }
        }

        EnsureLogisticsCapUI();
        SetupIncomeClickTrigger();
        SetupPureIridiumClickTrigger();
        if (logisticsCapContainer != null) 
        {
            RectTransform logParent = _logisticsParentRect != null ? _logisticsParentRect : _textContainerRect;
            HorizontalOrVerticalLayoutGroup logLayout = _logisticsParentLayout != null ? _logisticsParentLayout : _textContainerLayout;
            float spacing = logLayout != null ? logLayout.spacing : 10f;
            if (_isLogisticsInHorizontalRow)
            {
                if (_logisticsCsf != null) _logisticsCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                if (_logisticsRect != null) _logisticsRect.sizeDelta = new Vector2(-spacing, _logisticsRect.sizeDelta.y);
            }
            else if (_logisticsRect != null)
            {
                _logisticsRect.sizeDelta = new Vector2(_logisticsRect.sizeDelta.x, -spacing);
            }
            logisticsCapContainer.SetActive(false);
            _isLogisticsVisible = false;
            _logisticsManualRevealTimer = 0f;
            _isLogisticsManuallyOpen = false;
            _lastLogisticsPercentText = null;
            _lastLogisticsColor = Color.clear;
            if (logParent != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(logParent);
            }
        }
        
        if (scoreText != null) _scoreAnimator = scoreText.GetComponent<NumberDigitAnimator>();
        if (incomeText != null) _incomeAnimator = incomeText.GetComponent<NumberDigitAnimator>();

        SetupTopLeftPanelLayout();
        SetupBottleneckIndicator();
        EnsurePlanetSaturationIndicator();
        if (planetSaturationIndicator != null) planetSaturationIndicator.SetActive(false);
        DisableLegacyIridiumCargoHUDIndicator();
        if (gm != null) _lastLogisticsCap = gm.LogisticsCap;
        _bottleneckTimer = 0f;

        if (_iridiumFeedbackRoutine != null)
        {
            StopCoroutine(_iridiumFeedbackRoutine);
            _iridiumFeedbackRoutine = null;
        }
        _accumulatedIridiumGain = 0;
        _isShowingIridiumFeedback = false;
        _isFadingOutIridiumReward = false;
        EnsurePureIridiumRewardText();
        if (_iridiumRewardCanvasGroup != null)
        {
            _iridiumRewardCanvasGroup.alpha = 0f;
        }
        if (pureIridiumRewardText != null)
        {
            pureIridiumRewardText.text = "";
            pureIridiumRewardText.gameObject.SetActive(false);
        }

        RefreshUI();
    }

    private void EnsurePureIridiumRewardText()
    {
        if (pureIridiumRewardText == null && pureIridiumText != null)
        {
            Transform parent = pureIridiumText.transform.parent;
            if (parent != null)
            {
                Transform rt = parent.Find("RewardText");
                if (rt != null)
                {
                    pureIridiumRewardText = rt.GetComponent<TextMeshProUGUI>();
                }
            }
        }

        if (pureIridiumRewardText != null && _iridiumRewardCanvasGroup == null)
        {
            _iridiumRewardCanvasGroup = pureIridiumRewardText.GetComponent<CanvasGroup>();
            if (_iridiumRewardCanvasGroup == null)
            {
                _iridiumRewardCanvasGroup = pureIridiumRewardText.gameObject.AddComponent<CanvasGroup>();
            }
        }
    }

    public void ShowPureIridiumFeedback(BigDouble gainAmount)
    {
        if (gainAmount <= 0) return;
        double d = gainAmount.ToDouble();
        int intGain = d > int.MaxValue ? int.MaxValue : (int)d;
        ShowPureIridiumFeedback(intGain);
    }

    public void ShowPureIridiumFeedback(int gainAmount)
    {
        if (gainAmount <= 0) return;

        EnsurePureIridiumRewardText();

        if (pureIridiumRewardText != null)
        {
            if (_isFadingOutIridiumReward)
            {
                // Se la dissolvenza in uscita era già iniziata (i 1.5s erano scaduti),
                // il nuovo arrivo inizia un nuovo conteggio (es. "+1")
                _accumulatedIridiumGain = gainAmount;
                _isFadingOutIridiumReward = false;
            }
            else
            {
                _accumulatedIridiumGain += gainAmount;
            }

            _isShowingIridiumFeedback = true;
            pureIridiumRewardText.gameObject.SetActive(true);

            string gainFormatted = _accumulatedIridiumGain < 1000 
                ? _accumulatedIridiumGain.ToString() 
                : FormatNumber(_accumulatedIridiumGain, 0);
            pureIridiumRewardText.text = $"+{gainFormatted}";

            if (pureIridiumRewardText.color != pureIridiumColor)
            {
                pureIridiumRewardText.color = pureIridiumColor;
            }

            if (_iridiumFeedbackRoutine != null)
            {
                StopCoroutine(_iridiumFeedbackRoutine);
            }
            _iridiumFeedbackRoutine = StartCoroutine(IridiumFeedbackRoutine());
        }
        else if (pureIridiumText != null)
        {
            _accumulatedIridiumGain += gainAmount;
            _isShowingIridiumFeedback = true;
            string currentTotal = FormatNumber(GameManager.Instance.PureIridium, 0);
            pureIridiumText.text = $"{currentTotal} <color=#FF00FF>(+{_accumulatedIridiumGain})</color>";

            if (_iridiumFeedbackRoutine != null)
            {
                StopCoroutine(_iridiumFeedbackRoutine);
            }
            _iridiumFeedbackRoutine = StartCoroutine(IridiumFeedbackFallbackRoutine());
        }
    }

    private IEnumerator IridiumFeedbackRoutine()
    {
        _isFadingOutIridiumReward = false;

        // 1. DISSOLVENZA IN ENTRATA (Fade In)
        float startAlpha = _iridiumRewardCanvasGroup != null ? _iridiumRewardCanvasGroup.alpha : 0f;
        float targetAlpha = 1f;

        if (startAlpha < 1f && pureIridiumFadeInDuration > 0f)
        {
            float fadeInTimer = 0f;
            while (fadeInTimer < pureIridiumFadeInDuration)
            {
                fadeInTimer += Time.deltaTime;
                float t = Mathf.Clamp01(fadeInTimer / pureIridiumFadeInDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                if (_iridiumRewardCanvasGroup != null)
                {
                    _iridiumRewardCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, smoothT);
                }
                yield return null;
            }
        }

        if (_iridiumRewardCanvasGroup != null)
        {
            _iridiumRewardCanvasGroup.alpha = 1f;
        }

        // 2. PERMANENZA ATTIVA (Hold)
        yield return new WaitForSeconds(pureIridiumFeedbackDuration);

        // 3. DISSOLVENZA IN USCITA (Fade Out)
        _isFadingOutIridiumReward = true;
        float currentAlpha = _iridiumRewardCanvasGroup != null ? _iridiumRewardCanvasGroup.alpha : 1f;

        if (pureIridiumFadeOutDuration > 0f)
        {
            float fadeOutTimer = 0f;
            while (fadeOutTimer < pureIridiumFadeOutDuration)
            {
                fadeOutTimer += Time.deltaTime;
                float t = Mathf.Clamp01(fadeOutTimer / pureIridiumFadeOutDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                if (_iridiumRewardCanvasGroup != null)
                {
                    _iridiumRewardCanvasGroup.alpha = Mathf.Lerp(currentAlpha, 0f, smoothT);
                }
                yield return null;
            }
        }

        if (_iridiumRewardCanvasGroup != null)
        {
            _iridiumRewardCanvasGroup.alpha = 0f;
        }

        // 4. RESET E DISATTIVAZIONE
        _accumulatedIridiumGain = 0;
        _isShowingIridiumFeedback = false;
        _isFadingOutIridiumReward = false;

        if (pureIridiumRewardText != null)
        {
            pureIridiumRewardText.text = "";
            pureIridiumRewardText.gameObject.SetActive(false);
        }

        _iridiumFeedbackRoutine = null;
        RefreshUI();
    }

    private IEnumerator IridiumFeedbackFallbackRoutine()
    {
        yield return new WaitForSeconds(pureIridiumFeedbackDuration);

        _accumulatedIridiumGain = 0;
        _isShowingIridiumFeedback = false;
        _iridiumFeedbackRoutine = null;
        RefreshUI();
    }

    // =========================================================================
    // NUOVA FUNZIONE: Applica il monospazio ma esclude punti e virgole
    // =========================================================================
    private string ApplyMonospaceFix(string rawText)
    {
        if (string.IsNullOrEmpty(rawText)) return rawText;

        if (_monoTagOpenCache == null || !Mathf.Approximately(_monoTagSizeCache, monospaceSize))
        {
            _monoTagSizeCache = monospaceSize;
            _monoTagOpenCache = $"<mspace={monospaceSize.ToString(System.Globalization.CultureInfo.InvariantCulture)}em>";
        }

        const string mEnd = "</mspace>";
        if (rawText.IndexOf('.') < 0 && rawText.IndexOf(',') < 0)
        {
            return _monoTagOpenCache + rawText + mEnd;
        }

        _monoSb.Clear();
        _monoSb.Append(_monoTagOpenCache);
        for (int i = 0; i < rawText.Length; i++)
        {
            char ch = rawText[i];
            if (ch == '.' || ch == ',')
            {
                _monoSb.Append(mEnd).Append(ch).Append(_monoTagOpenCache);
            }
            else
            {
                _monoSb.Append(ch);
            }
        }
        _monoSb.Append(mEnd);
        return _monoSb.ToString();
    }
    // =========================================================================

    public void RefreshUI()
    {
        if (gm == null) return;

        // SCORE
        if (scoreText != null) 
        {
            string rawScore = FormatNumber(gm.CurrentEnergy);
            if (rawScore != _lastScoreRaw)
            {
                _lastScoreRaw = rawScore;
                string orderName = NumberFormatter.GetOrderNameIT(gm.CurrentEnergy);
                string val = string.IsNullOrEmpty(orderName)
                    ? ApplyMonospaceFix(rawScore)
                    : $"{ApplyMonospaceFix(rawScore)} {orderName}";
                if (_scoreAnimator != null) _scoreAnimator.SetText(val);
                else scoreText.text = val;
            }
        }
        
        if (storageText != null) 
        {
            double maxOff = gm.MaxOfflineSeconds;
            if (System.Math.Abs(maxOff - _lastMaxOfflineSec) > 0.5)
            {
                _lastMaxOfflineSec = maxOff;
                TimeSpan ts = TimeSpan.FromSeconds(maxOff);
                storageText.text = string.Format("Offline: {0}h {1:D2}m", (int)ts.TotalHours, ts.Minutes);
            }
        }

        // INCOME
        UpdateIncomeText();

        if (pureIridiumText != null)
        {
            if (pureIridiumRewardText != null || !_isShowingIridiumFeedback) 
            {
                if (gm.PureIridium != _lastPureIridium)
                {
                    _lastPureIridium = gm.PureIridium;
                    pureIridiumText.text = FormatNumber(gm.PureIridium, 0);
                }
            }

            if (pureIridiumText.color != pureIridiumColor) 
                pureIridiumText.color = pureIridiumColor;
            
            if (pureIridiumIcon != null && pureIridiumIcon.color != pureIridiumColor)
            {
                pureIridiumIcon.color = pureIridiumColor;
            }

            if (pureIridiumRewardText != null && pureIridiumRewardText.color != pureIridiumColor)
            {
                pureIridiumRewardText.color = pureIridiumColor;
            }
        }

        if (emitterCountText != null)
        {
            if (gm.EmitterCount != _lastEmitterCount || gm.EmitterCap != _lastEmitterCap)
            {
                _lastEmitterCount = gm.EmitterCount;
                _lastEmitterCap = gm.EmitterCap;
                string currentStr = (gm.EmitterCount < 1000) 
                    ? gm.EmitterCount.ToString("F0") 
                    : FormatNumber(gm.EmitterCount);

                string capStr = (gm.EmitterCap < 1000) 
                    ? gm.EmitterCap.ToString("F0") 
                    : FormatNumber(gm.EmitterCap);
                
                emitterCountText.text = $"{currentStr} / {capStr}";
            }

            Color baseColor = normalColor;
            if (gm.activeTheme != null) baseColor = gm.activeTheme.textHighlight; 

            if (emitterCountText.color != baseColor) emitterCountText.color = baseColor;
            if (emitterIcon != null && emitterIcon.color != baseColor) emitterIcon.color = baseColor;
        }

        // MULTIPLIER
        if (multiplierContainer != null)
        {
            float currentMult = gm.CurrentEnergyMultiplier;
            bool shouldBeVisible = currentMult > 1.001f; 

            if (energyMultiplierText != null)
            {
                int multCents = Mathf.RoundToInt(currentMult * 100f);
                if (multCents != _lastMultCents)
                {
                    _lastMultCents = multCents;
                    string formattedMult = currentMult.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                    energyMultiplierText.text = $"< {ApplyMonospaceFix(formattedMult)} x";
                }
                
                if (energyMultiplierText.color != multiplierTextColor)
                    energyMultiplierText.color = multiplierTextColor;
            }

            if (shouldBeVisible != _isMultVisible)
            {
                _isMultVisible = shouldBeVisible;
                if (_multAnimRoutine != null) StopCoroutine(_multAnimRoutine);
                _multAnimRoutine = StartCoroutine(ToggleMultiplierRoutine(shouldBeVisible));
            }
            else if (!shouldBeVisible && multiplierContainer.activeSelf && _multAnimRoutine == null && _multCanvasGroup != null && _multCanvasGroup.alpha <= 0.001f)
            {
                _isMultVisible = false;
                if (_multAnimRoutine != null) StopCoroutine(_multAnimRoutine);
                _multAnimRoutine = StartCoroutine(ToggleMultiplierRoutine(false));
            }
        }

        if (logisticsStatusText != null)
        {
            bool isOc = gm.CurrentEnergyMultiplier > 1.05f;
            string prodStr = FormatNumber(gm.RawProductionRate);
            string capStr = isOc ? FormatNumber(gm.EffectiveLogisticsCap) : FormatNumber(gm.LogisticsCap);
            if (gm.EmitterCount != _lastLogUnitCount || gm.EmitterCap != _lastLogUnitCap ||
                isOc != _lastLogOc || prodStr != _lastLogProdStr || capStr != _lastLogCapStr)
            {
                _lastLogUnitCount = gm.EmitterCount;
                _lastLogUnitCap = gm.EmitterCap;
                _lastLogOc = isOc;
                _lastLogProdStr = prodStr;
                _lastLogCapStr = capStr;
                string emitterString = $"Unità: {gm.EmitterCount} / {gm.EmitterCap}";
                if (gm.EmitterCount >= gm.EmitterCap) emitterString = $"<color=red>{emitterString} (MAX)</color>";
                string capDisplay = isOc ? $"{capStr} <color=#00FFFF>(OC)</color>" : capStr;
                logisticsStatusText.text = $"{emitterString}\nProd: {prodStr} | Lim. Log: {capDisplay}";
            }
        }

        UpdateLogisticsCapUI();

        if (emitterGrowthText != null)
        {
            bool isPaused = gm.EmitterCount >= gm.EmitterCap;
            double speed = isPaused ? 0.0 : gm.EmitterAutoGrowthSpeed;
            int speedCents = Mathf.RoundToInt((float)(speed * 100.0));
            if (!_hasGrowthCache || isPaused != _lastGrowthPaused || speedCents != _lastGrowthSpeedCents)
            {
                _hasGrowthCache = true;
                _lastGrowthPaused = isPaused;
                _lastGrowthSpeedCents = speedCents;
                if (isPaused)
                    emitterGrowthText.text = "Crescita: <color=red>IN PAUSA (Limite Max)</color>";
                else
                    emitterGrowthText.text = $"Crescita: <color=#00FF00>+{speed:F2}/s</color>";
            }
        }

        if (emitterProgressPie != null && _pieCanvasGroup != null)
        {
            bool shouldShowPie = gm.EmitterCount < gm.EmitterCap;

            if (shouldShowPie != _isPieVisible)
            {
                _isPieVisible = shouldShowPie;
                if (_pieAnimRoutine != null) StopCoroutine(_pieAnimRoutine);
                _pieAnimRoutine = StartCoroutine(TogglePieRoutine(shouldShowPie));
            }

            if (_isPieVisible || _pieCanvasGroup.alpha > 0.01f)
            {
                emitterProgressPie.fillAmount = gm.GetEmitterGrowthProgress();
            }
        }

        if (prestigeInfoText != null || prestigeButton != null)
        {
            bool isResetUnlocked = gm.IsQuantumResetUnlocked();
            if (!_hasInitializedPrestigeCache || gm.LifetimeEarnings != _lastPrestigeLifetime || gm.ScientificNodes != _lastScientificNodes || isResetUnlocked != _lastQuantumResetUnlocked)
            {
                _hasInitializedPrestigeCache = true;
                _lastPrestigeLifetime = gm.LifetimeEarnings;
                _lastScientificNodes = gm.ScientificNodes;
                _lastQuantumResetUnlocked = isResetUnlocked;
                if (!isResetUnlocked)
                {
                    if (prestigeInfoText != null)
                        prestigeInfoText.text = $"RESET (Attuali: {FormatNumber(gm.ScientificNodes)})\n<color=#FFAA00>Bloccato fino all'Endgame (P6)</color>";
                    if (prestigeButton) prestigeButton.interactable = false;
                }
                else
                {
                    BigDouble potentialNodes = gm.CalculatePotentialNodes();
                    if (prestigeInfoText != null)
                        prestigeInfoText.text = $"RESET (Attuali: {FormatNumber(gm.ScientificNodes)})\nGuadagno: <color=#00FFFF>+{FormatNumber(potentialNodes)} Nodi</color>";
                    if (prestigeButton) prestigeButton.interactable = potentialNodes > 0;
                }
            }
        }

        CheckBottleneck();
        RefreshPlanetUI();
        UpdatePlanetColonizationWarning();
    }

    private static float ComputeHorizontalContentWidth(RectTransform container, HorizontalLayoutGroup hlg)
    {
        if (container == null || hlg == null) return 0f;
        float total = hlg.padding.horizontal;
        int activeCount = 0;
        for (int i = 0; i < container.childCount; i++)
        {
            RectTransform child = container.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf) continue;
            LayoutElement le = child.GetComponent<LayoutElement>();
            if (le != null && le.ignoreLayout) continue;
            LayoutRebuilder.ForceRebuildLayoutImmediate(child);
            float w = LayoutUtility.GetPreferredWidth(child);
            if (w <= 0f) w = child.rect.width > 0f ? child.rect.width : child.sizeDelta.x;
            total += Mathf.Max(0f, w);
            activeCount++;
        }
        if (activeCount > 1) total += hlg.spacing * (activeCount - 1);
        return total;
    }

    private IEnumerator ToggleIndicatorHorizontalRoutine(
        GameObject container,
        RectTransform rect,
        CanvasGroup cg,
        HorizontalLayoutGroup hlg,
        ContentSizeFitter csf,
        RectTransform parentRow,
        HorizontalOrVerticalLayoutGroup parentLayout,
        bool show)
    {
        if (container == null || rect == null || cg == null) yield break;

        float spacing = parentLayout != null ? parentLayout.spacing : 16f;
        float closedWidth = -spacing;

        if (show)
        {
            if (csf != null) csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            if (!container.activeSelf)
            {
                container.SetActive(true);
                rect.sizeDelta = new Vector2(closedWidth, rect.sizeDelta.y);
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                cg.interactable = false;
                if (parentRow != null) LayoutRebuilder.ForceRebuildLayoutImmediate(parentRow);
            }

            float startWidth = Mathf.Max(closedWidth, rect.sizeDelta.x);
            float startAlpha = cg.alpha;

            float expandDuration = 0.28f;
            float timer = 0f;
            while (timer < expandDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / expandDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float targetWidth = Mathf.Max(10f, ComputeHorizontalContentWidth(rect, hlg));
                float currentW = Mathf.Lerp(startWidth, targetWidth, smoothT);
                rect.sizeDelta = new Vector2(currentW, rect.sizeDelta.y);
                if (parentRow != null) LayoutRebuilder.ForceRebuildLayoutImmediate(parentRow);
                yield return null;
            }

            float finalWidth = Mathf.Max(10f, ComputeHorizontalContentWidth(rect, hlg));
            rect.sizeDelta = new Vector2(finalWidth, rect.sizeDelta.y);
            if (csf != null) csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (parentRow != null) LayoutRebuilder.ForceRebuildLayoutImmediate(parentRow);

            float fadeDuration = 0.18f;
            timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / fadeDuration);
                cg.alpha = Mathf.Lerp(startAlpha, 1f, t);
                yield return null;
            }
            cg.alpha = 1f;
            cg.blocksRaycasts = true;
            cg.interactable = true;
        }
        else
        {
            float startAlpha = cg.alpha;
            float fadeDuration = 0.18f;
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / fadeDuration);
                cg.alpha = Mathf.Lerp(startAlpha, 0f, t);
                yield return null;
            }
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;

            float startWidth = rect.rect.width > 0f ? rect.rect.width : rect.sizeDelta.x;
            if (csf != null) csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            rect.sizeDelta = new Vector2(startWidth, rect.sizeDelta.y);

            float collapseDuration = 0.28f;
            timer = 0f;
            while (timer < collapseDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / collapseDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float currentW = Mathf.Lerp(startWidth, closedWidth, smoothT);
                rect.sizeDelta = new Vector2(currentW, rect.sizeDelta.y);
                if (parentRow != null) LayoutRebuilder.ForceRebuildLayoutImmediate(parentRow);
                yield return null;
            }

            rect.sizeDelta = new Vector2(closedWidth, rect.sizeDelta.y);
            container.SetActive(false);
            if (parentRow != null) LayoutRebuilder.ForceRebuildLayoutImmediate(parentRow);
        }
    }

    private IEnumerator ToggleMultiplierRoutine(bool show)
    {
        if (multiplierContainer == null || _multiplierRect == null) yield break;

        if (_isMultiplierInHorizontalRow)
        {
            yield return ToggleIndicatorHorizontalRoutine(
                multiplierContainer,
                _multiplierRect,
                _multCanvasGroup,
                _multiplierHlg,
                _multiplierCsf,
                _multiplierParentRect,
                _multiplierParentLayout,
                show);
            _multAnimRoutine = null;
            yield break;
        }

        RectTransform multParent = _multiplierParentRect != null ? _multiplierParentRect : _textContainerRect;
        HorizontalOrVerticalLayoutGroup multLayout = _multiplierParentLayout != null ? _multiplierParentLayout : _textContainerLayout;
        float spacing = multLayout != null ? multLayout.spacing : 10f;
        float closedHeight = -spacing;
        float targetHeight = _naturalMultiplierHeight > 0f ? _naturalMultiplierHeight : 37.63f;

        if (show)
        {
            // === MOSTRA LO SLOT DEL MOLTIPLICATORE ===
            if (!multiplierContainer.activeSelf)
            {
                multiplierContainer.SetActive(true);
                _multiplierRect.sizeDelta = new Vector2(_multiplierRect.sizeDelta.x, closedHeight);
                _multCanvasGroup.alpha = 0f;
                _multCanvasGroup.blocksRaycasts = false;
                _multCanvasGroup.interactable = false;
                if (multParent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(multParent);
            }

            float startHeight = _multiplierRect.sizeDelta.y;
            if (startHeight < closedHeight) startHeight = closedHeight;
            float startAlpha = _multCanvasGroup.alpha;

            // 1. ESPANSIONE DELLO SPAZIO: Le informazioni sottostanti si spostano gradualmente verso il basso
            // e l'intero pannello si ridimensiona in tempo reale (ContentSizeFitter)
            float expandDuration = 0.35f;
            float timer = 0f;
            while (timer < expandDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / expandDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float currentH = Mathf.Lerp(startHeight, targetHeight, smoothT);
                _multiplierRect.sizeDelta = new Vector2(_multiplierRect.sizeDelta.x, currentH);
                if (multParent != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(multParent);
                }
                yield return null;
            }

            _multiplierRect.sizeDelta = new Vector2(_multiplierRect.sizeDelta.x, targetHeight);
            if (multParent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(multParent);

            // 2. DISSOLVENZA IN ENTRATA: Una volta aperto lo spazio, il contenuto compare gradualmente
            float fadeDuration = 0.2f;
            timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / fadeDuration);
                _multCanvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, t);
                yield return null;
            }
            _multCanvasGroup.alpha = 1f;
            _multCanvasGroup.blocksRaycasts = true;
            _multCanvasGroup.interactable = true;
        }
        else
        {
            // === NASCONDI LO SLOT DEL MOLTIPLICATORE ===
            // 1. DISSOLVENZA IN USCITA: Lo slot scompare completamente in dissolvenza prima del collasso
            float startAlpha = _multCanvasGroup.alpha;
            float fadeDuration = 0.2f;
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / fadeDuration);
                _multCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                yield return null;
            }
            _multCanvasGroup.alpha = 0f;
            _multCanvasGroup.blocksRaycasts = false;
            _multCanvasGroup.interactable = false;

            // 2. COLLASSO DELLO SPAZIO: Le informazioni sottostanti (emitter e iridio) si spostano
            // gradualmente riempiendo lo spazio vuoto, e l'intero pannello si ridimensiona in tempo reale (ContentSizeFitter)
            float startHeight = _multiplierRect.sizeDelta.y;
            float collapseDuration = 0.35f;
            timer = 0f;
            while (timer < collapseDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / collapseDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float currentH = Mathf.Lerp(startHeight, closedHeight, smoothT);
                _multiplierRect.sizeDelta = new Vector2(_multiplierRect.sizeDelta.x, currentH);
                if (multParent != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(multParent);
                }
                yield return null;
            }

            _multiplierRect.sizeDelta = new Vector2(_multiplierRect.sizeDelta.x, closedHeight);
            multiplierContainer.SetActive(false);
            if (multParent != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(multParent);
            }
        }

        _multAnimRoutine = null;
    }

    private IEnumerator ToggleLogisticsCapRoutine(bool show)
    {
        if (logisticsCapContainer == null || _logisticsRect == null) yield break;

        if (_isLogisticsInHorizontalRow)
        {
            yield return ToggleIndicatorHorizontalRoutine(
                logisticsCapContainer,
                _logisticsRect,
                _logisticsCanvasGroup,
                _logisticsHlg,
                _logisticsCsf,
                _logisticsParentRect,
                _logisticsParentLayout,
                show);
            _logisticsAnimRoutine = null;
            yield break;
        }

        RectTransform logParent = _logisticsParentRect != null ? _logisticsParentRect : _textContainerRect;
        HorizontalOrVerticalLayoutGroup logLayout = _logisticsParentLayout != null ? _logisticsParentLayout : _textContainerLayout;
        float spacing = logLayout != null ? logLayout.spacing : 10f;
        float closedHeight = -spacing;
        float targetHeight = _naturalLogisticsHeight > 0f ? _naturalLogisticsHeight : 30f;

        if (show)
        {
            // === MOSTRA LO SLOT DEL LIMITE LOGISTICO ===
            if (!logisticsCapContainer.activeSelf)
            {
                logisticsCapContainer.SetActive(true);
                _logisticsRect.sizeDelta = new Vector2(_logisticsRect.sizeDelta.x, closedHeight);
                _logisticsCanvasGroup.alpha = 0f;
                _logisticsCanvasGroup.blocksRaycasts = false;
                _logisticsCanvasGroup.interactable = false;
                if (logParent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(logParent);
            }

            float startHeight = _logisticsRect.sizeDelta.y;
            if (startHeight < closedHeight) startHeight = closedHeight;
            float startAlpha = _logisticsCanvasGroup.alpha;

            // 1. ESPANSIONE DELLO SPAZIO: Le informazioni sottostanti si spostano gradualmente verso il basso
            float expandDuration = 0.35f;
            float timer = 0f;
            while (timer < expandDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / expandDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float currentH = Mathf.Lerp(startHeight, targetHeight, smoothT);
                _logisticsRect.sizeDelta = new Vector2(_logisticsRect.sizeDelta.x, currentH);
                if (logParent != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(logParent);
                }
                yield return null;
            }

            _logisticsRect.sizeDelta = new Vector2(_logisticsRect.sizeDelta.x, targetHeight);
            if (logParent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(logParent);

            // 2. DISSOLVENZA IN ENTRATA: Una volta aperto lo spazio, il contenuto compare gradualmente
            float fadeDuration = 0.2f;
            timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / fadeDuration);
                _logisticsCanvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, t);
                yield return null;
            }
            _logisticsCanvasGroup.alpha = 1f;
            _logisticsCanvasGroup.blocksRaycasts = true;
            _logisticsCanvasGroup.interactable = true;
        }
        else
        {
            // === NASCONDI LO SLOT DEL LIMITE LOGISTICO ===
            // 1. DISSOLVENZA IN USCITA: Lo slot scompare completamente in dissolvenza prima del collasso
            float startAlpha = _logisticsCanvasGroup.alpha;
            float fadeDuration = 0.2f;
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / fadeDuration);
                _logisticsCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                yield return null;
            }
            _logisticsCanvasGroup.alpha = 0f;
            _logisticsCanvasGroup.blocksRaycasts = false;
            _logisticsCanvasGroup.interactable = false;

            // 2. COLLASSO DELLO SPAZIO: Le informazioni sottostanti si spostano gradualmente verso l'alto
            float startHeight = _logisticsRect.sizeDelta.y;
            float collapseDuration = 0.35f;
            timer = 0f;
            while (timer < collapseDuration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / collapseDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float currentH = Mathf.Lerp(startHeight, closedHeight, smoothT);
                _logisticsRect.sizeDelta = new Vector2(_logisticsRect.sizeDelta.x, currentH);
                if (logParent != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(logParent);
                }
                yield return null;
            }

            _logisticsRect.sizeDelta = new Vector2(_logisticsRect.sizeDelta.x, closedHeight);
            logisticsCapContainer.SetActive(false);
            if (logParent != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(logParent);
            }
        }

        _logisticsAnimRoutine = null;
    }

    private IEnumerator TogglePieRoutine(bool show)
    {
        float timer = 0f;
        float duration = 0.5f;

        float startAlpha = _pieCanvasGroup.alpha;
        float targetAlpha = show ? 1f : 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = timer / duration;
            _pieCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }
        _pieCanvasGroup.alpha = targetAlpha;
    }

    void RefreshPlanetUI()
    {
        if (pm == null) return;
        PlanetData currentPlanet = pm.GetCurrentPlanetData();
        PlanetData nextPlanet = pm.GetNextPlanetData();
        
        if (currentPlanet == null || nextPlanet == null || planetTravelPanel == null)
        {
            if (planetTravelPanel != null) planetTravelPanel.SetActive(false);
            return;
        }

        BigDouble currentEnergyValue = pm.CalculatePlanetValue();
        BigDouble requiredEnergyValue = currentPlanet.GetRequiredPlanetValue();
        bool isWormholeActive = InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit;
        bool isReady = pm.IsPreparationComplete();
        bool valueReady = pm.IsPlanetValueRequirementMet();
        int reqTier = pm.GetRequiredSectorTierForCurrentPlanet();
        int exploredInTier = reqTier > 0 ? pm.GetExploredSectorsCountInTier(reqTier) : 0;
        bool sectorBlocked = valueReady && reqTier > 0 && exploredInTier < 1;

        bool canShowPanel = isReady || isWormholeActive || sectorBlocked;
        planetTravelPanel.SetActive(canShowPanel);
        if (!canShowPanel) return;

        if (planetValueText != null)
        {
            planetValueText.text = reqTier > 0
                ? $"Valore di Produzione Energetica: {FormatNumber(currentEnergyValue)} / {FormatNumber(requiredEnergyValue)} | Settore Tier {reqTier}: {exploredInTier}/1"
                : $"Valore di Produzione Energetica: {FormatNumber(currentEnergyValue)} / {FormatNumber(requiredEnergyValue)}";
        }

        if (startPreparationButton) startPreparationButton.gameObject.SetActive(false);
        if (launchProgressBar) launchProgressBar.gameObject.SetActive(false);
        if (travelInfoText) travelInfoText.gameObject.SetActive(false);

        if (isWormholeActive)
        {
            if (startTravelButton) startTravelButton.gameObject.SetActive(false);
            if (travelStatusText)
            {
                travelStatusText.gameObject.SetActive(true);
                travelStatusText.text = "Varco Attivo...";
            }
        }
        else if (sectorBlocked)
        {
            if (startTravelButton) startTravelButton.gameObject.SetActive(false);
            if (travelStatusText)
            {
                travelStatusText.gameObject.SetActive(true);
                travelStatusText.text = $"Esplora almeno 1 Settore Sonda Tier {reqTier} ({exploredInTier}/1)";
            }
        }
        else
        {
            if (travelStatusText) travelStatusText.gameObject.SetActive(false);
            if (startTravelButton)
            {
                startTravelButton.gameObject.SetActive(isReady);
                startTravelButton.interactable = isReady;
            }
        }
    }

    private void UpdateTravelInfoText(BigDouble speed, double duration)
    {
        if (travelInfoText != null)
        {
            travelInfoText.gameObject.SetActive(true);
            string timeStr = FormatTimeSpan(TimeSpan.FromSeconds(duration));
            travelInfoText.text = $"Velocità Flotta: <color=#00FFFF>{FormatNumber(speed)} km/s</color>\nDurata Stimata: <color=yellow>{timeStr}</color>";
        }
    }

    private string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalHours >= 1) return string.Format("{0:D2}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
        else return string.Format("{0:D2}:{1:D2}", ts.Minutes, ts.Seconds);
    }

    private void SetupBottleneckIndicator()
    {
        if (bottleneckIndicator != null)
        {
            if (bottleneckIndicator.GetComponent<BlinkingUIEffect>() == null)
            {
                var blink = bottleneckIndicator.AddComponent<BlinkingUIEffect>();
                blink.warningColor = bottleneckWarningColor;
                blink.blinkFrequency = bottleneckBlinkSpeed;
                blink.sharpBlink = true;
            }

            Button existingBtn = bottleneckIndicator.GetComponent<Button>();
            if (existingBtn != null)
            {
                existingBtn.onClick.RemoveListener(OnBottleneckIndicatorClicked);
                existingBtn.onClick.AddListener(OnBottleneckIndicatorClicked);
            }
            return;
        }

        if (incomeText != null && incomeText.transform.parent != null)
        {
            Transform parent = incomeText.transform.parent;
            Transform existing = parent.Find("BottleneckWarning");
            if (existing != null)
            {
                bottleneckIndicator = existing.gameObject;
                bottleneckText = existing.GetComponent<TextMeshProUGUI>();
                bottleneckIcon = existing.GetComponent<Image>();

                if (bottleneckIndicator.GetComponent<BlinkingUIEffect>() == null)
                {
                    var blink = bottleneckIndicator.AddComponent<BlinkingUIEffect>();
                    blink.warningColor = bottleneckWarningColor;
                    blink.blinkFrequency = bottleneckBlinkSpeed;
                    blink.sharpBlink = true;
                }

                Button b = bottleneckIndicator.GetComponent<Button>();
                if (b != null)
                {
                    b.onClick.RemoveListener(OnBottleneckIndicatorClicked);
                    b.onClick.AddListener(OnBottleneckIndicatorClicked);
                }
                return;
            }

            // Creazione dinamica del punto esclamativo a destra del valore di produzione al secondo
            GameObject obj = new GameObject("BottleneckWarning", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(BlinkingUIEffect));
            obj.transform.SetParent(parent, false);
            obj.transform.SetSiblingIndex(incomeText.transform.GetSiblingIndex() + 1);

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(25f, 35f);

            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>!</b>";
            if (incomeText.font != null) tmp.font = incomeText.font;
            tmp.fontSize = incomeText.fontSize > 0 ? incomeText.fontSize * 1.15f : 32f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = bottleneckWarningColor;
            tmp.raycastTarget = true;

            BlinkingUIEffect blinkEffect = obj.GetComponent<BlinkingUIEffect>();
            blinkEffect.warningColor = bottleneckWarningColor;
            blinkEffect.blinkFrequency = bottleneckBlinkSpeed;
            blinkEffect.sharpBlink = true;

            Button btn = obj.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OnBottleneckIndicatorClicked);

            bottleneckIndicator = obj;
            bottleneckText = tmp;
            bottleneckIndicator.SetActive(false);
        }
    }

    private void OnBottleneckIndicatorClicked()
    {
        if (ResearchManager.Instance != null)
        {
            ResearchManager.Instance.OpenMenu();
        }
    }

    public void EnsureLogisticsCapUI()
    {
        if (_isLogisticsCapInitialized && logisticsCapContainer != null && logisticsCapText != null) return;

        // 1. Risolvi textContainer se non assegnato
        if (textContainer == null)
        {
            if (multiplierContainer != null && multiplierContainer.transform.parent != null)
            {
                textContainer = multiplierContainer.transform.parent as RectTransform;
            }
            else if (incomeText != null && incomeText.transform.parent != null)
            {
                textContainer = (incomeText.transform.parent.parent is RectTransform pprt) ? pprt : incomeText.transform.parent as RectTransform;
            }
        }

        if (textContainer != null)
        {
            _textContainerRect = textContainer;
            if (_textContainerLayout == null)
            {
                _textContainerLayout = _textContainerRect.GetComponent<VerticalLayoutGroup>();
            }
        }

        // 2. Se logisticsCapContainer è null, cercalo sotto textContainer prima di crearne uno nuovo
        if (logisticsCapContainer == null && textContainer != null)
        {
            Transform existing = textContainer.Find("LogisticCapContainer");
            if (existing == null) existing = textContainer.Find("LogisticsCapContainer");
            if (existing == null) existing = textContainer.Find("LogisticsContainer");
            if (existing == null) existing = textContainer.Find("LogisticContainer");
            if (existing == null)
            {
                foreach (Transform t in textContainer.GetComponentsInChildren<Transform>(true))
                {
                    if (t != textContainer && t.name.IndexOf("Logistic", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        existing = t;
                        break;
                    }
                }
            }

            if (existing != null)
            {
                logisticsCapContainer = existing.gameObject;
            }
        }

        // 3. Se ancora non esiste (né da Inspector né da gerarchia), crealo dinamicamente
        if (logisticsCapContainer == null)
        {
            if (textContainer == null) return;

            GameObject obj = new GameObject("LogisticCapContainer", typeof(RectTransform), typeof(CanvasRenderer), typeof(CanvasGroup), typeof(RectMask2D), typeof(HorizontalLayoutGroup));
            obj.transform.SetParent(textContainer, false);

            int targetIndex = -1;
            Transform prodContainer = null;
            if (incomeText != null && incomeText.transform.parent != null)
            {
                if (incomeText.transform.parent == textContainer)
                {
                    prodContainer = incomeText.transform;
                }
                else if (incomeText.transform.parent.parent == textContainer)
                {
                    prodContainer = incomeText.transform.parent;
                }
            }

            if (prodContainer != null)
            {
                targetIndex = prodContainer.GetSiblingIndex() + 1;
            }
            else if (scoreText != null)
            {
                targetIndex = scoreText.transform.GetSiblingIndex() + 1;
            }

            if (targetIndex >= 0 && targetIndex <= textContainer.childCount)
            {
                obj.transform.SetSiblingIndex(targetIndex);
            }

            HorizontalLayoutGroup hlg = obj.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 0, 0, 0);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            // Icona
            GameObject iconObj = new GameObject("LogisticCapIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.transform.SetParent(obj.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.sizeDelta = new Vector2(35f, 35f);
            Image iconImg = iconObj.GetComponent<Image>();
            Sprite logSprite = Resources.Load<Sprite>("Icons/Research_Icons/06_res_t2_log");
            if (logSprite == null) logSprite = Resources.Load<Sprite>("Icons/Research_Icons/electric-factory");
            if (logSprite == null && incomeIcon != null) logSprite = incomeIcon.sprite;
            iconImg.sprite = logSprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            logisticsCapIcon = iconImg;

            // Testo
            GameObject textObj = new GameObject("LogisticCapText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(obj.transform, false);
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.sizeDelta = new Vector2(280f, 40f);
            TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
            if (incomeText != null && incomeText.font != null)
            {
                tmp.font = incomeText.font;
            }
            tmp.fontSize = incomeText != null && incomeText.fontSize > 0 ? incomeText.fontSize : 32f;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            logisticsCapText = tmp;

            logisticsCapContainer = obj;
        }

        // 4. Risolvi riferimenti a testo e icona all'interno di logisticsCapContainer
        if (logisticsCapText == null)
        {
            var tmps = logisticsCapContainer.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var t in tmps)
            {
                if (t.name.Contains("Cap") || t.name.Contains("Logistic") || t.name.Contains("Text"))
                {
                    logisticsCapText = t;
                    break;
                }
            }
            if (logisticsCapText == null && tmps.Length > 0) logisticsCapText = tmps[0];
        }

        if (logisticsCapIcon == null)
        {
            var imgs = logisticsCapContainer.GetComponentsInChildren<Image>(true);
            foreach (var img in imgs)
            {
                if (img.name.Contains("Icon") || img.name.Contains("Logistic"))
                {
                    logisticsCapIcon = img;
                    break;
                }
            }
            if (logisticsCapIcon == null && imgs.Length > 0) logisticsCapIcon = imgs[0];
        }

        // Se è stato clonato da ProductionConteiner, nascondi componenti duplicati o non desiderati
        Transform extraThermal = logisticsCapContainer.transform.Find("ThermalStatusText");
        if (extraThermal != null)
        {
            extraThermal.gameObject.SetActive(false);
        }

        NumberDigitAnimator nda = logisticsCapContainer.GetComponentInChildren<NumberDigitAnimator>(true);
        if (nda != null) nda.enabled = false;

        ThemedUIElement themed = logisticsCapContainer.GetComponentInChildren<ThemedUIElement>(true);
        if (themed != null) themed.enabled = false;

        if (logisticsCapText != null)
        {
            logisticsCapText.textWrappingMode = TextWrappingModes.NoWrap;
        }
        _lastLogisticsPercentText = null;
        _lastLogisticsColor = Color.clear;

        // Rispetta pivot, allineamento e dimensioni di logisticsCapText configurati manualmente in Inspector

        // 5. Configura componenti per l'animazione: CanvasGroup, RectMask2D, ContentSizeFitter
        _logisticsRect = logisticsCapContainer.GetComponent<RectTransform>();
        _logisticsParentRect = logisticsCapContainer.transform.parent as RectTransform;
        if (_logisticsParentRect != null)
        {
            _logisticsParentLayout = _logisticsParentRect.GetComponent<HorizontalOrVerticalLayoutGroup>();
            _isLogisticsInHorizontalRow = _logisticsParentLayout is HorizontalLayoutGroup;
        }
        _logisticsHlg = logisticsCapContainer.GetComponent<HorizontalLayoutGroup>();
        _logisticsCsf = logisticsCapContainer.GetComponent<ContentSizeFitter>();

        _logisticsCanvasGroup = logisticsCapContainer.GetComponent<CanvasGroup>();
        if (_logisticsCanvasGroup == null)
        {
            _logisticsCanvasGroup = logisticsCapContainer.AddComponent<CanvasGroup>();
        }

        if (logisticsCapContainer.GetComponent<RectMask2D>() == null)
        {
            logisticsCapContainer.AddComponent<RectMask2D>();
        }

        if (_logisticsCsf != null)
        {
            if (_isLogisticsInHorizontalRow)
            {
                _logisticsCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                _logisticsCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            }
            else
            {
                _logisticsCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            }
        }

        // Click sul container della logistica per aprire le ricerche
        Button btn = logisticsCapContainer.GetComponent<Button>();
        if (btn == null)
        {
            btn = logisticsCapContainer.AddComponent<Button>();
        }
        btn.transition = Selectable.Transition.None;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        if (logisticsCapIcon != null) btn.targetGraphic = logisticsCapIcon;
        btn.onClick.RemoveListener(OnLogisticsCapClicked);
        btn.onClick.AddListener(OnLogisticsCapClicked);

        // 6. Calcola l'altezza naturale (targetHeight per l'animazione)
        float naturalH = 0f;
        if (logisticsCapIcon != null && logisticsCapIcon.rectTransform != null)
        {
            naturalH = Mathf.Max(naturalH, logisticsCapIcon.rectTransform.sizeDelta.y);
        }
        if (logisticsCapText != null && logisticsCapText.fontSize > 0)
        {
            naturalH = Mathf.Max(naturalH, logisticsCapText.fontSize * 1.15f);
        }
        if (_logisticsRect != null)
        {
            float currentH = _logisticsRect.sizeDelta.y;
            if (currentH > naturalH) naturalH = currentH;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_logisticsRect);
            float prefH = LayoutUtility.GetPreferredHeight(_logisticsRect);
            if (prefH > naturalH) naturalH = prefH;
        }
        if (naturalH < 35f) naturalH = 37.63f;
        _naturalLogisticsHeight = naturalH;

        RectTransform logParentInit = _logisticsParentRect != null ? _logisticsParentRect : _textContainerRect;
        HorizontalOrVerticalLayoutGroup logLayoutInit = _logisticsParentLayout != null ? _logisticsParentLayout : _textContainerLayout;
        float spacing = logLayoutInit != null ? logLayoutInit.spacing : 10f;
        float closedHeight = -spacing;

        // Se alla prima inizializzazione non deve essere visibile, collassalo e nascondilo immediatamente
        if (!_isLogisticsVisible && _logisticsAnimRoutine == null)
        {
            _logisticsCanvasGroup.alpha = 0f;
            _logisticsCanvasGroup.blocksRaycasts = false;
            _logisticsCanvasGroup.interactable = false;
            if (_logisticsRect != null)
            {
                if (_isLogisticsInHorizontalRow)
                {
                    _logisticsRect.sizeDelta = new Vector2(-spacing, _logisticsRect.sizeDelta.y);
                }
                else
                {
                    _logisticsRect.sizeDelta = new Vector2(_logisticsRect.sizeDelta.x, closedHeight);
                }
            }
            logisticsCapContainer.SetActive(false);

            if (logParentInit != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(logParentInit);
            }
        }

        _isLogisticsCapInitialized = true;
    }

    private void SetupIncomeClickTrigger()
    {
        Transform prodContainer = null;
        if (incomeText != null && incomeText.transform.parent != null)
        {
            prodContainer = incomeText.transform.parent;
        }

        // 1. Pulizia completa da eventuali Button o EventTrigger residui che potrebbero causare doppie invocazioni
        if (incomeText != null)
        {
            EventTrigger et = incomeText.GetComponent<EventTrigger>();
            if (et != null) Destroy(et);
            Button b = incomeText.GetComponent<Button>();
            if (b != null) Destroy(b);
            incomeText.raycastTarget = true;
        }

        if (incomeIcon != null)
        {
            EventTrigger et = incomeIcon.GetComponent<EventTrigger>();
            if (et != null) Destroy(et);
            Button b = incomeIcon.GetComponent<Button>();
            if (b != null) Destroy(b);
            incomeIcon.raycastTarget = true;
        }

        if (prodContainer != null)
        {
            EventTrigger et = prodContainer.GetComponent<EventTrigger>();
            if (et != null) Destroy(et);
            Button b = prodContainer.GetComponent<Button>();
            if (b != null) Destroy(b);

            Image bg = prodContainer.GetComponent<Image>();
            if (bg == null)
            {
                bg = prodContainer.gameObject.AddComponent<Image>();
            }
            bg.color = Color.clear;
            bg.raycastTarget = true;
        }

        // 2. Aggiungi il trigger dedicato su incomeText, incomeIcon e prodContainer
        AddLogisticsClickTrigger(incomeText != null ? incomeText.gameObject : null);
        AddLogisticsClickTrigger(incomeIcon != null ? incomeIcon.gameObject : null);
        AddLogisticsClickTrigger(prodContainer != null ? prodContainer.gameObject : null);
    }

    private void AddLogisticsClickTrigger(GameObject target)
    {
        if (target == null) return;
        UILogisticsToggleTrigger trigger = target.GetComponent<UILogisticsToggleTrigger>();
        if (trigger == null)
        {
            trigger = target.AddComponent<UILogisticsToggleTrigger>();
        }
        trigger.manager = this;
    }

    private void SetupPureIridiumClickTrigger()
    {
        Transform iridiumContainer = null;
        if (pureIridiumText != null && pureIridiumText.transform.parent != null)
        {
            iridiumContainer = pureIridiumText.transform.parent;
        }
        else if (pureIridiumIcon != null && pureIridiumIcon.transform.parent != null)
        {
            iridiumContainer = pureIridiumIcon.transform.parent;
        }

        if (pureIridiumText != null)
        {
            EventTrigger et = pureIridiumText.GetComponent<EventTrigger>();
            if (et != null) Destroy(et);
            Button b = pureIridiumText.GetComponent<Button>();
            if (b != null) Destroy(b);
            pureIridiumText.raycastTarget = true;
        }

        if (pureIridiumIcon != null)
        {
            EventTrigger et = pureIridiumIcon.GetComponent<EventTrigger>();
            if (et != null) Destroy(et);
            Button b = pureIridiumIcon.GetComponent<Button>();
            if (b != null) Destroy(b);
            pureIridiumIcon.raycastTarget = true;
        }

        if (iridiumContainer != null)
        {
            EventTrigger et = iridiumContainer.GetComponent<EventTrigger>();
            if (et != null) Destroy(et);
            Button b = iridiumContainer.GetComponent<Button>();
            if (b != null) Destroy(b);

            Image bg = iridiumContainer.GetComponent<Image>();
            if (bg == null)
            {
                bg = iridiumContainer.gameObject.AddComponent<Image>();
            }
            bg.color = Color.clear;
            bg.raycastTarget = true;
        }

        AddPureIridiumClickTrigger(pureIridiumText != null ? pureIridiumText.gameObject : null);
        AddPureIridiumClickTrigger(pureIridiumIcon != null ? pureIridiumIcon.gameObject : null);
        AddPureIridiumClickTrigger(iridiumContainer != null ? iridiumContainer.gameObject : null);
    }

    private void AddPureIridiumClickTrigger(GameObject target)
    {
        if (target == null) return;
        UIIridiumStateToggleTrigger trigger = target.GetComponent<UIIridiumStateToggleTrigger>();
        if (trigger == null)
        {
            trigger = target.AddComponent<UIIridiumStateToggleTrigger>();
        }
        trigger.manager = this;
    }

    public void OnPureIridiumClicked()
    {
        if (Time.unscaledTime - _lastIridiumClickTime < 0.25f) return;
        _lastIridiumClickTime = Time.unscaledTime;

        IridiumStatePanelUI.ToggleIridiumPanel();
    }

    private void DisableLegacyIridiumCargoHUDIndicator()
    {
        if (IridiumCargoHUDManager.Instance != null)
        {
            IridiumCargoHUDManager.Instance.HideOrRemoveIndicator();
        }

        GameObject leftObj = GameObject.Find("UpLeftNotificationContainer") ?? GameObject.Find("LeftNotificationContainer");
        if (leftObj != null)
        {
            Transform legacy = leftObj.transform.Find("IridiumCargo_Notification") ?? leftObj.transform.Find("Cargo_Notification");
            if (legacy != null)
            {
                legacy.gameObject.SetActive(false);
            }
        }
    }

    public void OnIncomeClicked()
    {
        // Debounce di sicurezza (minimo 0.25s tra click consecutivi per evitare doppie chiamate nello stesso frame)
        if (Time.unscaledTime - _lastIncomeClickTime < 0.25f) return;
        _lastIncomeClickTime = Time.unscaledTime;

        // Toggle stato apertura manuale
        if (_isLogisticsManuallyOpen)
        {
            _isLogisticsManuallyOpen = false;
            _logisticsManualRevealTimer = 0f;
        }
        else
        {
            _isLogisticsManuallyOpen = true;
            _logisticsManualRevealTimer = logisticsManualRevealDuration > 0f ? logisticsManualRevealDuration : 4f;
        }

        UpdateLogisticsCapUI();
    }

    private void OnLogisticsCapClicked()
    {
        if (ResearchManager.Instance != null)
        {
            ResearchManager.Instance.OpenMenu();
        }
    }

    public static string FormatLogisticsSaturationPercent(BigDouble production, BigDouble cap)
    {
        if (cap <= 0 || production <= 0 || BigDouble.IsNaN(production) || BigDouble.IsNaN(cap))
        {
            return "0%";
        }

        BigDouble saturationPercent = (production / cap) * 100.0;
        if (BigDouble.IsNaN(saturationPercent) || BigDouble.IsInfinity(saturationPercent) || saturationPercent <= 0)
        {
            return "0%";
        }

        if (saturationPercent < 9999.5)
        {
            int percent = Mathf.Max(0, (int)Math.Round(saturationPercent.ToDouble(), MidpointRounding.AwayFromZero));
            return $"{percent}%";
        }

        return $"{FormatNumber(saturationPercent)}%";
    }

    private void UpdateLogisticsCapUI()
    {
        if (gm == null) return;
        EnsureLogisticsCapUI();
        if (logisticsCapContainer == null) return;

        bool isBottleneck = gm.RawPassiveProduction > gm.LogisticsCap && gm.RawPassiveProduction > 0;
        bool isNearCap = gm.LogisticsCap > 0 && (gm.RawPassiveProduction >= gm.LogisticsCap * logisticsCapWarningThreshold);
        bool isButtonOverclocked = gm.CurrentEnergyMultiplier > 1.05f;
        bool isButtonBottleneck = isButtonOverclocked && (gm.PotentialProductionWithButton >= gm.EffectiveLogisticsCap * logisticsCapWarningThreshold);

        // Calcolo della percentuale reale di saturazione della rete logistica (anche oltre il 100% in caso di superamento del cap)
        BigDouble activeProd = (isButtonOverclocked && gm.EffectiveLogisticsCap > 0) ? gm.PotentialProductionWithButton : gm.RawPassiveProduction;
        BigDouble activeCap = (isButtonOverclocked && gm.EffectiveLogisticsCap > 0) ? gm.EffectiveLogisticsCap : gm.LogisticsCap;

        BigDouble saturationPercent = (activeCap > 0 && activeProd > 0) ? (activeProd / activeCap) * 100.0 : 0;
        if (BigDouble.IsNaN(saturationPercent) || BigDouble.IsInfinity(saturationPercent) || saturationPercent < 0)
        {
            saturationPercent = 0;
        }

        bool isAtOrAboveCap = saturationPercent >= 99.5 || isBottleneck;
        string percentText = FormatLogisticsSaturationPercent(activeProd, activeCap);

        bool shouldBeVisible = isAtOrAboveCap || isNearCap || isButtonBottleneck || (_logisticsManualRevealTimer > 0f && _isLogisticsManuallyOpen);

        if (logisticsCapText != null)
        {
            Color targetNormal = normalColor;
            if (gm.activeTheme != null) targetNormal = gm.activeTheme.textHighlight;

            Color targetColor = targetNormal;

            Color redColor = (bottleneckWarningColor.a > 0.01f) ? bottleneckWarningColor : new Color(1f, 0.2f, 0.2f, 1f);
            Color amberColor = (logisticsNearCapColor.a > 0.01f) ? logisticsNearCapColor : new Color(1f, 0.75f, 0.2f, 1f);

            if (isAtOrAboveCap)
            {
                targetColor = redColor;
            }
            else if (isNearCap || isButtonBottleneck)
            {
                targetColor = amberColor;
            }

            // Ottimizzazione Mobile: aggiorna la mesh di TextMeshPro solo se la stringa percentuale è cambiata
            if (percentText != _lastLogisticsPercentText)
            {
                _lastLogisticsPercentText = percentText;
                logisticsCapText.text = ApplyMonospaceFix(percentText);
            }

            if (_lastLogisticsColor != targetColor || logisticsCapText.color != targetColor)
            {
                _lastLogisticsColor = targetColor;
                logisticsCapText.color = targetColor;
                if (logisticsCapIcon != null) logisticsCapIcon.color = targetColor;
            }
        }

        if (shouldBeVisible != _isLogisticsVisible)
        {
            _isLogisticsVisible = shouldBeVisible;
            if (_logisticsAnimRoutine != null) StopCoroutine(_logisticsAnimRoutine);
            _logisticsAnimRoutine = StartCoroutine(ToggleLogisticsCapRoutine(shouldBeVisible));
        }
        else if (!shouldBeVisible && logisticsCapContainer.activeSelf && _logisticsAnimRoutine == null && _logisticsCanvasGroup != null && _logisticsCanvasGroup.alpha <= 0.001f)
        {
            _isLogisticsVisible = false;
            if (_logisticsAnimRoutine != null) StopCoroutine(_logisticsAnimRoutine);
            _logisticsAnimRoutine = StartCoroutine(ToggleLogisticsCapRoutine(false));
        }
    }

    public void EnsurePlanetSaturationIndicator()
    {
        if (planetSaturationIndicator != null && planetSaturationText != null) return;

        Transform parentTransform = null;
        int targetSiblingIndex = -1;

        if (textContainer != null)
        {
            parentTransform = textContainer;
            if (emitterCountText != null)
            {
                if (emitterCountText.transform.parent == textContainer)
                {
                    targetSiblingIndex = emitterCountText.transform.GetSiblingIndex() + 1;
                }
                else if (emitterCountText.transform.parent != null && emitterCountText.transform.parent.parent == textContainer)
                {
                    targetSiblingIndex = emitterCountText.transform.parent.GetSiblingIndex() + 1;
                }
            }
        }
        else if (emitterCountText != null && emitterCountText.transform.parent != null)
        {
            parentTransform = emitterCountText.transform.parent;
            targetSiblingIndex = emitterCountText.transform.GetSiblingIndex() + 1;
        }

        if (parentTransform == null) return;

        Transform existing = parentTransform.Find("PlanetSaturationWarning");
        if (existing != null)
        {
            planetSaturationIndicator = existing.gameObject;
            planetSaturationText = existing.GetComponent<TextMeshProUGUI>();
            return;
        }

        GameObject obj = new GameObject("PlanetSaturationWarning", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(BlinkingUIEffect));
        obj.transform.SetParent(parentTransform, false);
        if (targetSiblingIndex >= 0 && targetSiblingIndex <= parentTransform.childCount)
        {
            obj.transform.SetSiblingIndex(targetSiblingIndex);
        }

        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(380f, 26f);

        TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
        if (emitterCountText != null && emitterCountText.font != null)
        {
            tmp.font = emitterCountText.font;
        }
        tmp.fontSize = emitterCountText != null && emitterCountText.fontSize > 0 ? emitterCountText.fontSize * 0.82f : 18f;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;

        BlinkingUIEffect blink = obj.GetComponent<BlinkingUIEffect>();
        blink.warningColor = colonizationWarningColor;
        blink.blinkFrequency = 1.8f;
        blink.minAlpha = 0.25f;
        blink.maxAlpha = 1.0f;
        blink.sharpBlink = false;

        planetSaturationIndicator = obj;
        planetSaturationText = tmp;
        planetSaturationIndicator.SetActive(false);
    }

    private void UpdatePlanetColonizationWarning()
    {
        if (gm == null) return;

        int planetCap = gm.GetCurrentPlanetMaxCapacity();
        if (planetCap <= 0)
        {
            if (planetSaturationIndicator != null && planetSaturationIndicator.activeSelf)
                planetSaturationIndicator.SetActive(false);
            return;
        }

        float ratio = (float)gm.EmitterCount / planetCap;

        // Sotto il 90% il messaggio non viene del tutto visualizzato
        if (ratio < 0.90f)
        {
            _lastSaturationPercent = -1;
            if (planetSaturationIndicator != null && planetSaturationIndicator.activeSelf)
                planetSaturationIndicator.SetActive(false);
            return;
        }

        EnsurePlanetSaturationIndicator();
        if (planetSaturationIndicator == null || planetSaturationText == null) return;

        if (!planetSaturationIndicator.activeSelf)
            planetSaturationIndicator.SetActive(true);

        int percent = Mathf.Clamp(Mathf.FloorToInt(ratio * 100f), 90, 100);
        if (percent == _lastSaturationPercent) return;
        _lastSaturationPercent = percent;

        if (_cachedSaturationBlink == null)
        {
            _cachedSaturationBlink = planetSaturationIndicator.GetComponent<BlinkingUIEffect>();
        }
        BlinkingUIEffect blink = _cachedSaturationBlink;

        if (ratio >= 1.0f)
        {
            planetSaturationText.color = colonizationFullColor;
            planetSaturationText.text = "<b>! ALLERTA:</b> 100% del pianeta colonizzato (Spazio Esaurito)";
            if (blink != null)
            {
                blink.warningColor = colonizationFullColor;
                blink.sharpBlink = true;
                blink.blinkFrequency = 3.0f;
            }
        }
        else
        {
            planetSaturationText.color = colonizationWarningColor;
            planetSaturationText.text = $"<b>! AVVISO:</b> Colonizzato il {percent}% del pianeta";
            if (blink != null)
            {
                blink.warningColor = colonizationWarningColor;
                blink.sharpBlink = false;
                blink.blinkFrequency = 1.8f;
            }
        }
    }

    void CheckBottleneck()
    {
        if (gm == null || incomeText == null) return;
        
        bool isBottleneck = gm.RawPassiveProduction > gm.LogisticsCap && gm.RawPassiveProduction > 0;
        Color targetNormal = normalColor;
        if (gm.activeTheme != null) targetNormal = gm.activeTheme.textHighlight; 
        Color finalColor = isBottleneck ? warningColor : targetNormal;
        
        if (incomeText.color != finalColor) incomeText.color = finalColor;
        
        if (incomeIcon != null && incomeIcon.color != finalColor) 
        {
            incomeIcon.color = finalColor;
        }

        // --- PUNTO ESCLAMATIVO LAMPEGGIANTE (in tempo reale a destra del valore di produzione) ---
        if (bottleneckIndicator != null)
        {
            if (bottleneckIndicator.activeSelf != isBottleneck)
            {
                bottleneckIndicator.SetActive(isBottleneck);
            }
        }
    }

    private void UpdateBottleneckNotificationTimer(float elapsedSeconds)
    {
        if (gm == null) return;

        bool isBottleneck = gm.RawPassiveProduction > gm.LogisticsCap && gm.RawPassiveProduction > 0;

        // Se la capacità logistica è cambiata (es. ampliata con ricerche o reset), resettiamo il timer
        if (gm.LogisticsCap != _lastLogisticsCap)
        {
            _lastLogisticsCap = gm.LogisticsCap;
            _bottleneckTimer = 0f;
            if (_hasTriggeredBottleneckNotification)
            {
                _hasTriggeredBottleneckNotification = false;
                if (NotificationManager.Instance != null)
                {
                    NotificationManager.Instance.DismissLogisticsBottleneckNotification();
                }
            }
        }

        if (isBottleneck)
        {
            if (TutorialManager.Instance != null)
            {
                TutorialManager.Instance.NotifyBottleneckReached();
            }

            // Il prerequisito è attivo: accumula tempo fino alla soglia (es. 60 secondi)
            if (!_hasTriggeredBottleneckNotification)
            {
                _bottleneckTimer += elapsedSeconds;
                if (_bottleneckTimer >= bottleneckNotificationDelay)
                {
                    _hasTriggeredBottleneckNotification = true;
                    if (NotificationManager.Instance != null)
                    {
                        NotificationManager.Instance.SpawnLogisticsBottleneckNotification();
                    }
                }
            }
        }
        else
        {
            // Il prerequisito viene a mancare:
            // 1. Il timer viene sospeso (non accumula tempo mentre non c'è il collo di bottiglia).
            // 2. Se la capacità supera la produzione ed era già attiva una notifica, viene chiusa/rimossa automaticamente.
            if (_hasTriggeredBottleneckNotification)
            {
                _hasTriggeredBottleneckNotification = false;
                _bottleneckTimer = 0f;
                if (NotificationManager.Instance != null)
                {
                    NotificationManager.Instance.DismissLogisticsBottleneckNotification();
                }
            }
        }
    }

    public static string FormatNumber(BigDouble number, int decimals = 2)
    {
        return NumberFormatter.Format(number, decimals);
    }

    private void SetupTopLeftPanelLayout()
    {
        // Rispetta interamente dimensioni, pivot, allineamenti e font impostati manualmente nell'Inspector.
    }

    #region Statistics Panel Proxies
    public void OpenStatisticsPanel() => StatisticsUI.OpenStats();
    public void CloseStatisticsPanel() => StatisticsUI.CloseStats();
    public void ToggleStatisticsPanel() => StatisticsUI.ToggleStats();
    public void ToggleStatisticsMenu() => StatisticsUI.ToggleStats();
    #endregion

    #region Iridium State Panel Proxies
    public void OpenIridiumStatePanel() => IridiumStatePanelUI.OpenIridiumPanel();
    public void CloseIridiumStatePanel() => IridiumStatePanelUI.CloseIridiumPanel();
    public void ToggleIridiumStatePanel() => IridiumStatePanelUI.ToggleIridiumPanel();
    #endregion
}

public class UILogisticsToggleTrigger : MonoBehaviour, IPointerClickHandler
{
    public UIManager manager;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (manager != null)
        {
            manager.OnIncomeClicked();
        }
        else if (UIManager.Instance != null)
        {
            UIManager.Instance.OnIncomeClicked();
        }
    }
}

public class UIIridiumStateToggleTrigger : MonoBehaviour, IPointerClickHandler
{
    public UIManager manager;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (manager != null)
        {
            manager.OnPureIridiumClicked();
        }
        else if (UIManager.Instance != null)
        {
            UIManager.Instance.OnPureIridiumClicked();
        }
    }
}
