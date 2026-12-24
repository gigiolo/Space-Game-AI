// --- File: _Scripts/UI/ObjectiveHUDWidget.cs ---
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Widget HUD compatto e unificato per Fase 1 (Calibrazione FTUE) e Fase 2 (Obiettivi).
/// Il bottone circolare a sinistra resta sempre visibile e funge da toggle: aprendo il pannello,
/// lo sfondo scuro si espande verso destra e verso il basso mostrando titolo, hint sempre visibile
/// e cerchietto di progresso (visibile solo tra 0% e 100% esclusi).
/// </summary>
public class ObjectiveHUDWidget : MonoBehaviour
{
    [Header("Contenitori Visibilità")]
    [SerializeField] private CanvasGroup widgetCanvasGroup;
    [SerializeField] private GameObject contentRoot;
    [SerializeField] private GameObject expandedContainer;
    [SerializeField] private GameObject collapsedContainer;

    [Header("Testi HUD")]
    [SerializeField] private TextMeshProUGUI stepCounterText;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI progressText;
    [SerializeField] private TextMeshProUGUI rewardText;

    [Header("Indicatori & Azioni")]
    [SerializeField] private Image progressFillImage;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private Button mainActionButton;
    [SerializeField] private Button hintButton;
    [SerializeField] private Button collapseToggleButton;
    [SerializeField] private Button expandButton;
    [SerializeField] private AttentionPulseEffect claimPulseEffect;

    [Header("Hint Integrato (Sempre Visibile)")]
    [SerializeField] private RectTransform hintDrawerRoot;
    [SerializeField] private CanvasGroup hintDrawerCanvasGroup;
    [SerializeField] private Image hintDividerImage;
    [SerializeField] private TextMeshProUGUI hintDrawerText;
    [SerializeField] private float hintDrawerTopOffset = 42f;
    [SerializeField] private float hintDrawerMinHeight = 52f;
    [SerializeField] private float hintDrawerMaxHeight = 140f;
    [SerializeField] private float hintDrawerVerticalPadding = 16f;
    [SerializeField] private float hintTypingDelay = 0.014f;
    [SerializeField] private string hintCursorSymbol = "_";
    [SerializeField] private float hintHeightSmoothDuration = 0.18f;
    [SerializeField] private Color hintTextColor = new Color(0.78f, 0.94f, 1f, 0.96f);

    [Header("Dimensioni & Margini Pannello Espanso")]
    [Tooltip("Se attivo, espande dinamicamente l'altezza del pannello verso il basso quando l'hint va su più righe.")]
    [SerializeField] private bool autoExpandHeightForLongHints = true;
    [SerializeField] private float minExpandedHeight = 80f;
    [SerializeField] private float maxExpandedHeight = 260f;
    [SerializeField] private float inlineHintLeftPadding = 105f;
    [SerializeField] private float inlineHintRightPadding = 16f;
    [SerializeField] private float inlineHintTopOffset = 42f;
    [SerializeField] private float inlineHintBottomPadding = 14f;
    [SerializeField] private float inlineHintFontSize = 15f;
    [Tooltip("Colore delle icone inline inserite tramite {icon:...} nel testo hint.")]
    [SerializeField] private Color inlineIconTint = new Color(0.35f, 0.85f, 1f, 1f);

    [Header("Ridimensionamento Riduci a Icona (Opzionale)")]
    [SerializeField] private LayoutElement layoutElement;
    [SerializeField] private Vector2 expandedSize = new Vector2(1030f, 96f);
    [SerializeField] private Vector2 collapsedSize = new Vector2(80f, 80f);

    [Header("Posizionamento Dinamico Notification Containers")]
    [Tooltip("Se attivo, mantiene LeftNotificationContainer ancorato sotto l'altezza attuale della barra/icona obiettivi (e allineato a RightNotificationContainer quando gli obiettivi sono nascosti).")]
    [SerializeField] private bool syncLeftContainerBelowObjectives = true;
    [Tooltip("Se attivo, fa scendere dinamicamente RightNotificationContainer sotto la barra obiettivi quando il pannello è aperto e lo riporta in alto alla chiusura.")]
    [SerializeField] private bool syncRightContainerWhenExpanded = true;
    [SerializeField] private RectTransform leftNotificationContainer;
    [SerializeField] private RectTransform rightNotificationContainer;
    [SerializeField] private float leftContainerGapBelowObjectives = 16f;
    [SerializeField] private float rightContainerGapBelowObjectives = 16f;
    [SerializeField] private float leftContainerFallbackBaseTopY = -212f;

    [Header("Animazione Apertura/Chiusura")]
    [SerializeField] private float openDuration = 0.28f;
    [SerializeField] private AnimationCurve openCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.78f, 1.045f), new Keyframe(1f, 1f));
    [SerializeField] private float closeDuration = 0.22f;
    [SerializeField] private AnimationCurve closeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Frazione iniziale (0-1) in cui i contenuti interni restano nascosti prima di iniziare il fade-in durante l'apertura.")]
    [Range(0f, 0.6f)]
    [SerializeField] private float contentFadeStartNormalized = 0.18f;

    [Header("Feedback Completamento Automatico")]
    [SerializeField] private float autoCompleteDisplayDuration = 1.15f;

    [Header("Accento Visivo (Opzionale)")]
    [SerializeField] private Graphic statusAccentGraphic;
    [Tooltip("Se attivo, sovrascrive in Play il colore di statusAccentGraphic (Border) con inProgressColor / readyToClaimColor.")]
    [SerializeField] private bool overrideBorderColor = false;
    [SerializeField] private Graphic rowDividerGraphic;
    [SerializeField] private Color inProgressColor = new Color(0.20f, 0.80f, 1.0f, 1.0f);
    [SerializeField] private Color readyToClaimColor = new Color(0.30f, 1.0f, 0.55f, 1.0f);

    [Header("Comportamento")]
    [Tooltip("Se attivo, nasconde il widget durante il volo di transito interplanetario.")]
    [SerializeField] private bool hideDuringTransit = true;
    [Tooltip("Nasconde etichetta 'OBIETTIVO X/Y' e divisore.")]
    [SerializeField] private bool hideStepCounterAndDivider = true;
    [Tooltip("Nasconde il testo delle ricompense e non mostra premi al completamento.")]
    [SerializeField] private bool hideRewardDisplay = true;
    [Tooltip("Nasconde il tasto '?' dedicato e il tasto '-' (la chiusura è gestita dal bottone circolare a sinistra).")]
    [SerializeField] private bool hideHintButton = true;
    [Tooltip("Nasconde il testo numerico del progresso (es. 0/1) lasciando solo il cerchietto radiale.")]
    [SerializeField] private bool hideProgressText = true;

    [Header("Auto-Chiusura Ibrida")]
    [Tooltip("Se attivo, richiude automaticamente il pannello nell'icona a sinistra dopo autoCollapseDelaySeconds dall'arrivo di un nuovo obiettivo.")]
    [SerializeField] private bool autoCollapseOnNewObjective = true;
    [Tooltip("Esclude i primi step di calibrazione (FTUE) dall'auto-chiusura per non nascondere la guida iniziale.")]
    [SerializeField] private bool excludeFTUEFromAutoCollapse = true;
    [Tooltip("Secondi di visibilità effettiva sulla plancia (dopo la scrittura del testo) prima di richiamare l'icona.")]
    [SerializeField] private float autoCollapseDelaySeconds = 7f;
    [Tooltip("Sospende il countdown finché è aperto un altro menu/pannello (es. Ricerche, Hangar, Mappa 3D).")]
    [SerializeField] private bool pauseAutoCollapseWhileMenuOpen = true;
    [Tooltip("Se il pannello era chiuso e arriva un nuovo obiettivo (Fase 2), lo riapre brevemente per mostrarlo.")]
    [SerializeField] private bool reopenOnNewObjective = true;
    [Tooltip("Esegue un lieve impulso sull'icona a sinistra quando arriva o avanza un obiettivo a pannello chiuso.")]
    [SerializeField] private bool pulseCollapsedIconOnChange = true;

    private TutorialManager _boundTutorialManager;
    private bool _isCollapsed = false;
    private bool _wasInTransit = false;
    private bool _isCelebrating = false;
    private bool _wasVisible = false;
    private string _lastStepKey = "";
    private string _currentHintText = "";
    private string _lastFormattedHint = "";
    private float _currentExpandedHeight = 80f;
    private float _targetExpandedHeight = 80f;
    private bool _isAutoCollapseArmed = false;
    private float _autoCollapseTimer = 0f;
    private bool _isTypingCharacters = false;
    private bool _currentIsPendingClaim = false;
    private Coroutine _animRoutine;
    private Coroutine _celebrationRoutine;
    private Coroutine _heightRoutine;
    private Coroutine _hintTypingRoutine;
    private Coroutine _fadeVisibilityRoutine;
    private Coroutine _iconPulseRoutine;
    private readonly List<CanvasGroup> _autoContentGroups = new List<CanvasGroup>();
    private Vector3 _borderDefaultScale = Vector3.one;
    private bool _borderScaleCaptured = false;
    private RectTransform _expandedRt;
    private RectTransform _collapsedRt;
    private CanvasGroup _expandedCanvasGroup;
    private CanvasGroup _collapsedCanvasGroup;
    private RectMask2D _expandedRectMask;
    private bool _expandedGeometryCaptured = false;
    private Vector2 _expandedBaseTopLeft;
    private float _expandedBaseWidth = 959.38f;
    private float _expandedBaseMinHeight = 103.7f;
    private Vector2 _origAnchorMin;
    private Vector2 _origAnchorMax;
    private Vector2 _origPivot;
    private Vector2 _origAnchoredPosition;
    private Vector2 _origSizeDelta;
    private bool _inlineHintMetricsCaptured = false;
    private float _effectiveHintLeft = 105f;
    private float _effectiveHintRight = 16f;
    private float _effectiveHintTop = 42f;
    private float _effectiveHintBottom = 14f;
    private float _effectiveHintFontSize = 15f;
    private Vector3 _collapsedDefaultScale = Vector3.one;
    private bool _collapsedScaleCaptured = false;
    private bool _isAnimating = false;
    private Vector2 _currentExpandedSize;
    private float _currentExpandedAlpha = 1f;
    private float _currentContentAlpha = 1f;
    private bool _rightBaseTopYCaptured = false;
    private float _rightBaseTopY = -212f;
    private float _rightExpandedInfluence = 0f;
    private readonly Vector3[] _worldCornersBuffer = new Vector3[4];

    private void Awake()
    {
        EnsureSafeWidgetCanvasGroup();
        ApplyMinimalVisibilitySettings();
        EnsureInlineHintBuilt();
        EnsureContainersPrepared();
        CaptureExpandedRestingGeometry();
    }

    private void OnEnable()
    {
        EnsureSafeWidgetCanvasGroup();
        ApplyMinimalVisibilitySettings();
        EnsureInlineHintBuilt();
        EnsureContainersPrepared();
        CaptureExpandedRestingGeometry();
        BindButtons();
        TryBindTutorialManager();
        RefreshUI();
    }

    private void ApplyMinimalVisibilitySettings()
    {
        if (hideStepCounterAndDivider)
        {
            if (stepCounterText != null && stepCounterText.gameObject.activeSelf)
                stepCounterText.gameObject.SetActive(false);
            if (rowDividerGraphic != null && rowDividerGraphic.gameObject.activeSelf)
                rowDividerGraphic.gameObject.SetActive(false);
        }

        if (hideRewardDisplay && rewardText != null && rewardText.gameObject.activeSelf)
        {
            rewardText.gameObject.SetActive(false);
        }

        if (hideHintButton)
        {
            if (hintButton != null && hintButton.gameObject.activeSelf)
                hintButton.gameObject.SetActive(false);
            if (collapseToggleButton != null && collapseToggleButton.gameObject.activeSelf)
                collapseToggleButton.gameObject.SetActive(false);
        }

        if (hideProgressText && progressText != null && progressText.gameObject.activeSelf)
        {
            progressText.gameObject.SetActive(false);
        }
    }

    private void EnsureSafeWidgetCanvasGroup()
    {
        if (widgetCanvasGroup != null &&
            (widgetCanvasGroup.GetComponent<Canvas>() != null ||
             widgetCanvasGroup.GetComponent<UIManager>() != null ||
             (UIManager.Instance != null && widgetCanvasGroup == UIManager.Instance.mainHUDGroup)))
        {
            Debug.LogWarning($"[ObjectiveHUDWidget] '{name}': widgetCanvasGroup puntava al Canvas principale e avrebbe nascosto l'Intro/HUD. Uso un CanvasGroup locale sul widget.");
            widgetCanvasGroup = null;
        }

        if (widgetCanvasGroup == null)
        {
            widgetCanvasGroup = GetComponent<CanvasGroup>();
            if (widgetCanvasGroup == null)
            {
                widgetCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }
    }

    private void Start()
    {
        BindButtons();
        TryBindTutorialManager();
        RefreshUI();
    }

    private void OnDisable()
    {
        if (_animRoutine != null) { StopCoroutine(_animRoutine); _animRoutine = null; }
        if (_celebrationRoutine != null) { StopCoroutine(_celebrationRoutine); _celebrationRoutine = null; }
        if (_heightRoutine != null) { StopCoroutine(_heightRoutine); _heightRoutine = null; }
        if (_hintTypingRoutine != null) { StopCoroutine(_hintTypingRoutine); _hintTypingRoutine = null; }
        if (_fadeVisibilityRoutine != null) { StopCoroutine(_fadeVisibilityRoutine); _fadeVisibilityRoutine = null; }
        if (_iconPulseRoutine != null) { StopCoroutine(_iconPulseRoutine); _iconPulseRoutine = null; }
        _isAnimating = false;
        _isTypingCharacters = false;
        _isAutoCollapseArmed = false;
        if (_collapsedRt != null && _collapsedScaleCaptured) _collapsedRt.localScale = _collapsedDefaultScale;
        if (_expandedRectMask != null) _expandedRectMask.enabled = false;
        _currentExpandedHeight = _targetExpandedHeight;
        _isCelebrating = false;
        _wasVisible = false;
        _lastFormattedHint = "";
        UnbindButtons();
        UnbindTutorialManager();
    }

    private void Update()
    {
        if (_boundTutorialManager == null && TutorialManager.Instance != null)
        {
            TryBindTutorialManager();
            RefreshUI();
        }

        if (hideDuringTransit)
        {
            bool inTransit = PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsInTransitMode;
            if (inTransit != _wasInTransit)
            {
                _wasInTransit = inTransit;
                RefreshUI();
            }
        }

        if (_isAutoCollapseArmed && autoCollapseOnNewObjective && !_isCollapsed && !_isAnimating && !_isCelebrating && _wasVisible)
        {
            if (_currentIsPendingClaim || _isTypingCharacters)
            {
                return;
            }

            if (pauseAutoCollapseWhileMenuOpen && UIManager.Instance != null && UIManager.Instance.IsAnyMenuOpen())
            {
                return;
            }

            _autoCollapseTimer -= Time.unscaledDeltaTime;
            if (_autoCollapseTimer <= 0f)
            {
                _isAutoCollapseArmed = false;
                _isCollapsed = true;
                ApplyCollapsedState(animate: true);
            }
        }
    }

    private void LateUpdate()
    {
        UpdateLeftNotificationContainerPosition();
    }

    private void BindButtons()
    {
        if (mainActionButton != null)
        {
            mainActionButton.onClick.RemoveListener(OnMainActionClicked);
            mainActionButton.onClick.AddListener(OnMainActionClicked);
        }

        if (hintButton != null && hintButton != mainActionButton)
        {
            hintButton.onClick.RemoveListener(OnHintClicked);
            hintButton.onClick.AddListener(OnHintClicked);
        }

        if (collapseToggleButton != null)
        {
            collapseToggleButton.onClick.RemoveListener(OnCollapseToggleClicked);
            collapseToggleButton.onClick.AddListener(OnCollapseToggleClicked);
        }

        if (expandButton != null && expandButton != collapseToggleButton)
        {
            expandButton.onClick.RemoveListener(OnCollapseToggleClicked);
            expandButton.onClick.AddListener(OnCollapseToggleClicked);
        }
    }

    private void UnbindButtons()
    {
        if (mainActionButton != null) mainActionButton.onClick.RemoveListener(OnMainActionClicked);
        if (hintButton != null) hintButton.onClick.RemoveListener(OnHintClicked);
        if (collapseToggleButton != null) collapseToggleButton.onClick.RemoveListener(OnCollapseToggleClicked);
        if (expandButton != null) expandButton.onClick.RemoveListener(OnCollapseToggleClicked);
    }

    private void TryBindTutorialManager()
    {
        if (_boundTutorialManager == TutorialManager.Instance && _boundTutorialManager != null) return;
        UnbindTutorialManager();

        if (TutorialManager.Instance != null)
        {
            _boundTutorialManager = TutorialManager.Instance;
            _boundTutorialManager.OnObjectiveStateChanged += RefreshUI;
            _boundTutorialManager.OnObjectiveProgressUpdated += HandleObjectiveProgressUpdated;
            _boundTutorialManager.OnHintDrawerRequested += HandleHintDrawerRequested;
            _boundTutorialManager.OnObjectiveAutoCompleted += HandleObjectiveAutoCompleted;
        }
    }

    private void UnbindTutorialManager()
    {
        if (_boundTutorialManager != null)
        {
            _boundTutorialManager.OnObjectiveStateChanged -= RefreshUI;
            _boundTutorialManager.OnObjectiveProgressUpdated -= HandleObjectiveProgressUpdated;
            _boundTutorialManager.OnHintDrawerRequested -= HandleHintDrawerRequested;
            _boundTutorialManager.OnObjectiveAutoCompleted -= HandleObjectiveAutoCompleted;
            _boundTutorialManager = null;
        }
    }

    private void OnMainActionClicked()
    {
        if (TutorialManager.Instance == null) return;

        TutorialObjectiveSnapshot snap = TutorialManager.Instance.GetCurrentObjectiveSnapshot();
        if (!snap.isVisible) return;

        if (snap.isCompletedPendingClaim)
        {
            TutorialManager.Instance.ClaimCurrentObjectiveReward();
        }
    }

    private void OnHintClicked()
    {
        if (_isCollapsed)
        {
            _isCollapsed = false;
            ApplyCollapsedState(animate: true);
        }
    }

    private void HandleHintDrawerRequested()
    {
        if (TutorialManager.Instance == null) return;
        TutorialObjectiveSnapshot snap = TutorialManager.Instance.GetCurrentObjectiveSnapshot();
        if (!snap.isVisible) return;

        if (_isCollapsed)
        {
            _isCollapsed = false;
            ApplyCollapsedState(animate: true);
        }
    }

    private void HandleObjectiveProgressUpdated()
    {
        if (_isCelebrating || TutorialManager.Instance == null) return;
        TutorialObjectiveSnapshot snap = TutorialManager.Instance.GetCurrentObjectiveSnapshot();
        if (!snap.isVisible) return;

        _currentIsPendingClaim = snap.isCompletedPendingClaim;
        if (_currentIsPendingClaim)
        {
            _isAutoCollapseArmed = false;
        }
        ApplyProgressVisuals(snap);

        if (_isCollapsed && pulseCollapsedIconOnChange)
        {
            TriggerCollapsedIconPulse();
        }
    }

    private void OnCollapseToggleClicked()
    {
        // Qualsiasi click manuale sull'icona disattiva il timer automatico:
        // se l'utente lo apre a mano, resta aperto finché non decide lui di chiuderlo.
        _isAutoCollapseArmed = false;
        _isCollapsed = !_isCollapsed;
        ApplyCollapsedState(animate: true);
    }

    private void TriggerCollapsedIconPulse()
    {
        if (collapsedContainer == null || !collapsedContainer.activeInHierarchy) return;
        EnsureContainersPrepared();
        if (_collapsedRt == null) return;

        if (_iconPulseRoutine != null) StopCoroutine(_iconPulseRoutine);
        _iconPulseRoutine = StartCoroutine(CollapsedIconPulseRoutine());
    }

    private IEnumerator CollapsedIconPulseRoutine()
    {
        Vector3 baseScale = _collapsedScaleCaptured ? _collapsedDefaultScale : Vector3.one;
        Vector3 peakScale = baseScale * 1.15f;
        float upDur = 0.11f;
        float downDur = 0.15f;

        float t = 0f;
        while (t < upDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / upDur);
            if (_collapsedRt != null) _collapsedRt.localScale = Vector3.Lerp(baseScale, peakScale, p);
            yield return null;
        }

        t = 0f;
        while (t < downDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / downDur);
            if (_collapsedRt != null) _collapsedRt.localScale = Vector3.Lerp(peakScale, baseScale, p);
            yield return null;
        }

        if (_collapsedRt != null) _collapsedRt.localScale = baseScale;
        _iconPulseRoutine = null;
    }

    private float GetMinimumExpandedHeight()
    {
        if (_expandedGeometryCaptured && !autoExpandHeightForLongHints)
        {
            return _expandedBaseMinHeight;
        }
        float baseMin = Mathf.Max(minExpandedHeight, collapsedSize.y);
        return _expandedGeometryCaptured ? Mathf.Max(baseMin, _expandedBaseMinHeight) : baseMin;
    }

    private float GetRestingExpandedWidth()
    {
        if (_expandedGeometryCaptured && _expandedRt != null && _expandedRt.parent is RectTransform parentRt && Mathf.Abs(_origAnchorMax.x - _origAnchorMin.x) > 0.01f)
        {
            float stretchedW = (_origAnchorMax.x - _origAnchorMin.x) * parentRt.rect.width + _origSizeDelta.x;
            if (stretchedW > 1f) return Mathf.Max(collapsedSize.x, stretchedW);
        }
        return _expandedGeometryCaptured ? _expandedBaseWidth : Mathf.Max(collapsedSize.x, expandedSize.x);
    }

    private Vector2 GetTargetExpandedSize()
    {
        float width = GetRestingExpandedWidth();
        float height = Mathf.Max(GetMinimumExpandedHeight(), _currentExpandedHeight);
        return new Vector2(width, height);
    }

    private Vector2 GetTargetExpandedTopLeft()
    {
        if (_expandedGeometryCaptured)
        {
            if (_expandedRt != null && _expandedRt.parent is RectTransform parentRt && Mathf.Abs(_origAnchorMax.x - _origAnchorMin.x) > 0.01f)
            {
                float parentW = parentRt.rect.width;
                float width = GetRestingExpandedWidth();
                float pivotXInParent = Mathf.Lerp(_origAnchorMin.x, _origAnchorMax.x, _origPivot.x) * parentW + _origAnchoredPosition.x;
                return new Vector2(pivotXInParent - _origPivot.x * width, _expandedBaseTopLeft.y);
            }
            return _expandedBaseTopLeft;
        }

        if (GetCollapsedTopLeftAndSize(out Vector2 colTopLeft, out _))
        {
            return colTopLeft;
        }

        return Vector2.zero;
    }

    private void EnsureContainersPrepared()
    {
        if (layoutElement == null)
        {
            layoutElement = GetComponent<LayoutElement>();
        }

        if (expandedContainer != null)
        {
            _expandedRt = expandedContainer.transform as RectTransform;
            _expandedCanvasGroup = expandedContainer.GetComponent<CanvasGroup>();
            if (_expandedCanvasGroup == null) _expandedCanvasGroup = expandedContainer.AddComponent<CanvasGroup>();
            _expandedRectMask = expandedContainer.GetComponent<RectMask2D>();
            if (_expandedRectMask == null) _expandedRectMask = expandedContainer.AddComponent<RectMask2D>();
            if (!_isAnimating) _expandedRectMask.enabled = false;
        }

        if (collapsedContainer != null)
        {
            _collapsedRt = collapsedContainer.transform as RectTransform;
            _collapsedCanvasGroup = collapsedContainer.GetComponent<CanvasGroup>();
            if (_collapsedCanvasGroup == null) _collapsedCanvasGroup = collapsedContainer.AddComponent<CanvasGroup>();
            if (!_collapsedScaleCaptured && _collapsedRt != null)
            {
                if (_collapsedRt.localScale.x > 0.1f)
                {
                    _collapsedDefaultScale = _collapsedRt.localScale;
                }
                _collapsedScaleCaptured = true;
            }
        }

        Transform searchRoot = expandedContainer != null && expandedContainer.transform.parent != null
            ? expandedContainer.transform.parent
            : (collapsedContainer != null && collapsedContainer.transform.parent != null
                ? collapsedContainer.transform.parent
                : transform.parent);

        if (leftNotificationContainer == null)
        {
            if (searchRoot != null)
            {
                Transform foundLeft = searchRoot.Find("UpLeftNotificationContainer") ?? searchRoot.Find("LeftNotificationContainer");
                if (foundLeft == null && transform.parent != null &&
                    (transform.parent.name == "UpLeftNotificationContainer" || transform.parent.name == "LeftNotificationContainer"))
                {
                    foundLeft = transform.parent;
                }
                if (foundLeft != null && foundLeft != transform)
                {
                    leftNotificationContainer = foundLeft as RectTransform;
                }
            }
        }

        if (rightNotificationContainer == null)
        {
            Transform rightSearchRoot = (leftNotificationContainer != null && leftNotificationContainer.parent != null)
                ? leftNotificationContainer.parent
                : searchRoot;
            if (rightSearchRoot != null)
            {
                Transform foundRight = rightSearchRoot.Find("RightNotificationContainer");
                if (foundRight == null && searchRoot != null && searchRoot != rightSearchRoot)
                {
                    foundRight = searchRoot.Find("RightNotificationContainer");
                }
                if (foundRight != null)
                {
                    rightNotificationContainer = foundRight as RectTransform;
                }
            }
        }

        if (!_rightBaseTopYCaptured &&
            rightNotificationContainer != null &&
            rightNotificationContainer.parent is RectTransform rightParent &&
            rightParent.gameObject.activeInHierarchy &&
            rightNotificationContainer.rect.height > 1f)
        {
            _rightBaseTopY = GetRectTopFromParentTop(rightNotificationContainer, rightParent);
            _rightBaseTopYCaptured = true;
        }
    }

    private float GetRectTopFromParentTop(RectTransform targetRt, RectTransform parentRt)
    {
        targetRt.GetWorldCorners(_worldCornersBuffer);
        float maxLocalY = Mathf.Max(
            parentRt.InverseTransformPoint(_worldCornersBuffer[0]).y,
            parentRt.InverseTransformPoint(_worldCornersBuffer[2]).y);
        return maxLocalY - parentRt.rect.yMax;
    }

    private float GetRectBottomFromParentTop(RectTransform targetRt, RectTransform parentRt, bool ignoreScale)
    {
        Vector3 prevScale = targetRt.localScale;
        if (ignoreScale && _collapsedScaleCaptured)
        {
            targetRt.localScale = _collapsedDefaultScale;
        }
        targetRt.GetWorldCorners(_worldCornersBuffer);
        if (ignoreScale && _collapsedScaleCaptured)
        {
            targetRt.localScale = prevScale;
        }

        float minLocalY = Mathf.Min(
            parentRt.InverseTransformPoint(_worldCornersBuffer[0]).y,
            parentRt.InverseTransformPoint(_worldCornersBuffer[2]).y);
        return minLocalY - parentRt.rect.yMax;
    }

    private void SetContainerTopFromParentTop(RectTransform containerRt, RectTransform parentRt, float targetTopY)
    {
        if (containerRt == null || parentRt == null) return;
        float desiredTopLocalY = parentRt.rect.yMax + targetTopY;
        float currentTopLocalY = containerRt.localPosition.y +
                                 (1f - containerRt.pivot.y) * containerRt.rect.height;
        float deltaY = desiredTopLocalY - currentTopLocalY;
        if (Mathf.Abs(deltaY) > 0.05f)
        {
            containerRt.anchoredPosition += new Vector2(0f, deltaY);
        }
    }

    private void UpdateLeftNotificationContainerPosition()
    {
        if (!AreContainersDetachedFromPanel()) return;

        RectTransform parentRt = leftNotificationContainer != null
            ? leftNotificationContainer.parent as RectTransform
            : (rightNotificationContainer != null ? rightNotificationContainer.parent as RectTransform : null);
        if (parentRt == null || !parentRt.gameObject.activeInHierarchy) return;

        if (!_rightBaseTopYCaptured &&
            rightNotificationContainer != null &&
            rightNotificationContainer.parent == parentRt &&
            rightNotificationContainer.rect.height > 1f)
        {
            _rightBaseTopY = GetRectTopFromParentTop(rightNotificationContainer, parentRt);
            _rightBaseTopYCaptured = true;
        }

        float baseTopY = _rightBaseTopYCaptured ? _rightBaseTopY : leftContainerFallbackBaseTopY;

        if (!_isAnimating)
        {
            _rightExpandedInfluence = (_wasVisible && !_isCollapsed && expandedContainer != null && expandedContainer.activeInHierarchy) ? 1f : 0f;
        }

        bool hasCol = _collapsedRt != null && collapsedContainer != null && collapsedContainer.activeInHierarchy;
        bool hasExp = _expandedRt != null && expandedContainer != null && expandedContainer.activeInHierarchy &&
                      (_expandedCanvasGroup == null || _expandedCanvasGroup.alpha > 0.01f);

        float colBottom = hasCol ? GetRectBottomFromParentTop(_collapsedRt, parentRt, ignoreScale: true) : baseTopY;
        float expBottom = hasExp ? GetRectBottomFromParentTop(_expandedRt, parentRt, ignoreScale: false) : colBottom;

        if (syncLeftContainerBelowObjectives && leftNotificationContainer != null)
        {
            float leftTargetTopY = baseTopY;
            if (_wasVisible && (hasCol || hasExp))
            {
                float lowestBottom = hasCol && hasExp ? Mathf.Min(colBottom, expBottom) : (hasExp ? expBottom : colBottom);
                leftTargetTopY = lowestBottom - leftContainerGapBelowObjectives;
            }
            SetContainerTopFromParentTop(leftNotificationContainer, parentRt, leftTargetTopY);
        }

        if (syncRightContainerWhenExpanded && rightNotificationContainer != null)
        {
            float rightExpandedTopY = (hasExp ? expBottom : colBottom) - rightContainerGapBelowObjectives;
            float rightTargetTopY = _wasVisible
                ? Mathf.Lerp(baseTopY, rightExpandedTopY, Mathf.Clamp01(_rightExpandedInfluence))
                : baseTopY;
            SetContainerTopFromParentTop(rightNotificationContainer, parentRt, rightTargetTopY);
        }
    }

    private bool AreContainersDetachedFromPanel()
    {
        return expandedContainer != null && !expandedContainer.transform.IsChildOf(transform);
    }

    private void CaptureExpandedRestingGeometry()
    {
        if (_expandedGeometryCaptured) return;
        EnsureContainersPrepared();
        if (_expandedRt == null) return;

        RectTransform parentRt = _expandedRt.parent as RectTransform;
        if (parentRt == null || !parentRt.gameObject.activeInHierarchy) return;

        bool detached = AreContainersDetachedFromPanel();
        if (!detached)
        {
            ApplySlotSize(expandedSize);
        }
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(parentRt);

        Vector2 capturedSize = _expandedRt.rect.size;
        if (capturedSize.x <= 1f || capturedSize.y <= 1f) return;

        _expandedBaseWidth = Mathf.Max(collapsedSize.x, capturedSize.x);
        _expandedBaseMinHeight = Mathf.Max(1f, capturedSize.y);

        _origAnchorMin = _expandedRt.anchorMin;
        _origAnchorMax = _expandedRt.anchorMax;
        _origPivot = _expandedRt.pivot;
        _origAnchoredPosition = _expandedRt.anchoredPosition;
        _origSizeDelta = _expandedRt.sizeDelta;

        // Calcola lo spigolo top-left rispetto al genitore per l'animazione, senza alterare il layout a riposo
        Vector2 topLeftInParent = (Vector2)_expandedRt.localPosition + new Vector2(
            -_expandedRt.pivot.x * capturedSize.x,
            (1f - _expandedRt.pivot.y) * capturedSize.y);
        Vector2 parentTopLeft = new Vector2(parentRt.rect.xMin, parentRt.rect.yMax);
        _expandedBaseTopLeft = topLeftInParent - parentTopLeft;

        _expandedGeometryCaptured = true;
        _targetExpandedHeight = ComputeTargetExpandedHeight(_currentHintText);
        _currentExpandedHeight = _targetExpandedHeight;
        _currentExpandedSize = new Vector2(_expandedBaseWidth, _currentExpandedHeight);

        if (!detached)
        {
            ApplySlotSize(collapsedSize);
        }
    }

    private bool GetCollapsedTopLeftAndSize(out Vector2 topLeftFromParentTopLeft, out Vector2 size)
    {
        EnsureContainersPrepared();
        if (_expandedRt != null && _expandedRt.parent is RectTransform parentRt && _collapsedRt != null)
        {
            Vector3 prevScale = _collapsedRt.localScale;
            _collapsedRt.localScale = _collapsedDefaultScale;
            _collapsedRt.GetWorldCorners(_worldCornersBuffer);
            _collapsedRt.localScale = prevScale;

            // WorldCorners: [0]=bottom-left, [1]=top-left, [2]=top-right, [3]=bottom-right
            Vector3 localBottomLeft = parentRt.InverseTransformPoint(_worldCornersBuffer[0]);
            Vector3 localTopRight = parentRt.InverseTransformPoint(_worldCornersBuffer[2]);
            float w = Mathf.Abs(localTopRight.x - localBottomLeft.x);
            float h = Mathf.Abs(localTopRight.y - localBottomLeft.y);
            if (w > 1f && h > 1f)
            {
                float minX = Mathf.Min(localBottomLeft.x, localTopRight.x);
                float maxY = Mathf.Max(localBottomLeft.y, localTopRight.y);
                Vector2 parentTopLeft = new Vector2(parentRt.rect.xMin, parentRt.rect.yMax);
                topLeftFromParentTopLeft = new Vector2(minX, maxY) - parentTopLeft;
                size = new Vector2(Mathf.Max(20f, w), Mathf.Max(20f, h));
                return true;
            }
        }

        size = collapsedSize;
        topLeftFromParentTopLeft = Vector2.zero;
        return false;
    }

    private void ApplyExpandedRect(Vector2 topLeft, Vector2 size)
    {
        if (_expandedRt == null) return;
        Vector2 safeSize = new Vector2(Mathf.Max(1f, size.x), Mathf.Max(1f, size.y));
        _expandedRt.anchorMin = new Vector2(0f, 1f);
        _expandedRt.anchorMax = new Vector2(0f, 1f);
        _expandedRt.pivot = new Vector2(0f, 1f);
        _expandedRt.anchoredPosition = topLeft;
        _expandedRt.sizeDelta = safeSize;
        _currentExpandedSize = safeSize;
    }

    private void RestoreExpandedRestingRect()
    {
        if (_expandedRt == null || !_expandedGeometryCaptured) return;
        _expandedRt.anchorMin = _origAnchorMin;
        _expandedRt.anchorMax = _origAnchorMax;
        _expandedRt.pivot = _origPivot;
        _expandedRt.anchoredPosition = _origAnchoredPosition;
        if (autoExpandHeightForLongHints)
        {
            float extraH = Mathf.Max(0f, _currentExpandedHeight - _expandedBaseMinHeight);
            _expandedRt.sizeDelta = new Vector2(_origSizeDelta.x, _origSizeDelta.y + extraH);
            if (_origAnchorMin.y == 1f && _origAnchorMax.y == 1f && Mathf.Abs(_origPivot.y - 1f) > 0.01f)
            {
                _expandedRt.anchoredPosition = _origAnchoredPosition - new Vector2(0f, extraH * (1f - _origPivot.y));
            }
        }
        else
        {
            _expandedRt.sizeDelta = _origSizeDelta;
        }
        float liveWidth = _expandedRt.rect.width > 1f ? _expandedRt.rect.width : GetRestingExpandedWidth();
        _expandedBaseWidth = Mathf.Max(collapsedSize.x, liveWidth);
        _currentExpandedSize = new Vector2(_expandedBaseWidth, _currentExpandedHeight);
    }

    private void ApplyExpandedContainerGeometry()
    {
        if (_isAnimating || _isCollapsed) return;
        CaptureExpandedRestingGeometry();
        RestoreExpandedRestingRect();
    }

    private void EnsureCollapsedIconActiveAndVisible()
    {
        if (collapsedContainer == null) return;
        if (!collapsedContainer.activeSelf) collapsedContainer.SetActive(true);
        if (_collapsedCanvasGroup != null)
        {
            _collapsedCanvasGroup.alpha = 1f;
            _collapsedCanvasGroup.interactable = true;
            _collapsedCanvasGroup.blocksRaycasts = true;
        }
        if (_collapsedRt != null)
        {
            _collapsedRt.localScale = _collapsedDefaultScale;
        }
    }

    private void ApplyCollapsedState(bool animate)
    {
        EnsureContainersPrepared();
        CaptureExpandedRestingGeometry();
        if (!AreContainersDetachedFromPanel())
        {
            ApplySlotSize(collapsedSize);
        }

        if (!animate || !gameObject.activeInHierarchy || _expandedRt == null)
        {
            if (_animRoutine != null) { StopCoroutine(_animRoutine); _animRoutine = null; }
            _isAnimating = false;
            if (_expandedRectMask != null) _expandedRectMask.enabled = false;

            Transform borderT = GetBorderTransform();
            Transform bgT = GetBackgroundTransform();
            CaptureBorderScale(borderT);
            EnsureContentGroupsCached(borderT, bgT);

            if (borderT != null)
            {
                borderT.gameObject.SetActive(true);
                borderT.localScale = _borderDefaultScale;
            }

            EnsureCollapsedIconActiveAndVisible();

            if (_isCollapsed)
            {
                if (expandedContainer != null) expandedContainer.SetActive(false);
                if (_expandedCanvasGroup != null)
                {
                    _expandedCanvasGroup.alpha = 0f;
                    _expandedCanvasGroup.interactable = false;
                    _expandedCanvasGroup.blocksRaycasts = false;
                }

                GetCollapsedTopLeftAndSize(out Vector2 colTopLeft, out Vector2 colSize);
                ApplyExpandedRect(colTopLeft, colSize);
                _currentExpandedAlpha = 0f;
                _currentContentAlpha = 0f;
            }
            else
            {
                if (expandedContainer != null) expandedContainer.SetActive(true);
                if (_expandedCanvasGroup != null)
                {
                    _expandedCanvasGroup.alpha = 1f;
                    _expandedCanvasGroup.interactable = true;
                    _expandedCanvasGroup.blocksRaycasts = true;
                }
                RestoreExpandedRestingRect();
                SetExpandedContentAlpha(1f);
                _currentExpandedAlpha = 1f;
                _currentContentAlpha = 1f;
            }
            UpdateLeftNotificationContainerPosition();
            return;
        }

        if (_animRoutine != null) StopCoroutine(_animRoutine);
        _animRoutine = StartCoroutine(_isCollapsed ? CloseSequenceRoutine() : OpenSequenceRoutine());
    }

    private Transform GetBorderTransform()
    {
        if (statusAccentGraphic != null && statusAccentGraphic.gameObject != gameObject)
        {
            return statusAccentGraphic.transform;
        }
        return expandedContainer != null ? expandedContainer.transform.Find("Border") : null;
    }

    private Transform GetBackgroundTransform()
    {
        return expandedContainer != null ? expandedContainer.transform.Find("Background") : null;
    }

    private void CaptureBorderScale(Transform borderT)
    {
        if (_borderScaleCaptured || borderT == null) return;
        if (borderT.localScale.x > 0.1f)
        {
            _borderDefaultScale = borderT.localScale;
        }
        _borderScaleCaptured = true;
    }

    private void EnsureContentGroupsCached(Transform borderT, Transform backgroundT)
    {
        _autoContentGroups.Clear();
        if (expandedContainer == null) return;

        for (int i = 0; i < expandedContainer.transform.childCount; i++)
        {
            Transform child = expandedContainer.transform.GetChild(i);
            if (child == borderT || child == backgroundT) continue;
            CanvasGroup cg = child.GetComponent<CanvasGroup>();
            if (cg == null) cg = child.gameObject.AddComponent<CanvasGroup>();
            _autoContentGroups.Add(cg);
        }
    }

    private void SetExpandedContentAlpha(float alpha)
    {
        _currentContentAlpha = alpha;
        for (int i = 0; i < _autoContentGroups.Count; i++)
        {
            if (_autoContentGroups[i] != null)
            {
                _autoContentGroups[i].alpha = alpha;
            }
        }
    }

    private void ApplySlotSize(Vector2 size)
    {
        if (AreContainersDetachedFromPanel()) return;
        Vector2 safe = new Vector2(Mathf.Max(1f, size.x), Mathf.Max(1f, size.y));
        if (layoutElement != null)
        {
            layoutElement.preferredWidth = safe.x;
            layoutElement.preferredHeight = safe.y;
            layoutElement.minWidth = safe.x;
            layoutElement.minHeight = safe.y;
        }

        if (transform is RectTransform rt)
        {
            rt.sizeDelta = safe;
        }

        if (transform.parent is RectTransform parentRt)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(parentRt);
        }
    }

    private IEnumerator OpenSequenceRoutine()
    {
        EnsureContainersPrepared();
        CaptureExpandedRestingGeometry();
        ApplySlotSize(collapsedSize);

        Transform borderT = GetBorderTransform();
        Transform bgT = GetBackgroundTransform();
        CaptureBorderScale(borderT);
        EnsureContentGroupsCached(borderT, bgT);

        bool wasMidAnimation = _isAnimating;
        _isAnimating = true;

        if (borderT != null)
        {
            borderT.gameObject.SetActive(true);
            borderT.localScale = _borderDefaultScale;
        }
        if (bgT != null)
        {
            bgT.gameObject.SetActive(true);
        }

        EnsureCollapsedIconActiveAndVisible();
        Canvas.ForceUpdateCanvases();
        GetCollapsedTopLeftAndSize(out Vector2 colTopLeft, out Vector2 colSize);

        Vector2 startTopLeft = wasMidAnimation ? _expandedRt.anchoredPosition : colTopLeft;
        Vector2 startSize = wasMidAnimation ? _currentExpandedSize : colSize;
        float startExpandedAlpha = wasMidAnimation ? _currentExpandedAlpha : 0f;
        float startContentAlpha = wasMidAnimation ? _currentContentAlpha : 0f;
        float startRightInfluence = wasMidAnimation ? _rightExpandedInfluence : 0f;

        if (expandedContainer != null) expandedContainer.SetActive(true);
        if (_expandedRectMask != null) _expandedRectMask.enabled = true;
        if (_expandedCanvasGroup != null)
        {
            _expandedCanvasGroup.alpha = startExpandedAlpha;
            _expandedCanvasGroup.interactable = true;
            _expandedCanvasGroup.blocksRaycasts = true;
        }
        SetExpandedContentAlpha(startContentAlpha);
        ApplyExpandedRect(startTopLeft, startSize);

        Vector2 initialTargetSize = GetTargetExpandedSize();
        float totalDist = Mathf.Max(1f, Vector2.Distance(colSize, initialTargetSize));
        float remainingDist = Vector2.Distance(startSize, initialTargetSize);
        float durationScale = wasMidAnimation ? Mathf.Clamp(remainingDist / totalDist, 0.35f, 1f) : 1f;
        float dur = Mathf.Max(0.06f, openDuration * durationScale);

        float fadeStart = Mathf.Clamp(contentFadeStartNormalized, 0f, 0.85f);
        float fadeRange = Mathf.Max(0.05f, 0.96f - fadeStart);

        float timer = 0f;
        while (timer < dur)
        {
            timer += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(timer / dur);
            float geoEval = openCurve != null ? openCurve.Evaluate(p) : p;

            Vector2 targetTopLeft = GetTargetExpandedTopLeft();
            Vector2 targetSize = GetTargetExpandedSize();
            Vector2 currTopLeft = Vector2.LerpUnclamped(startTopLeft, targetTopLeft, geoEval);
            Vector2 currSize = Vector2.LerpUnclamped(startSize, targetSize, geoEval);
            ApplyExpandedRect(currTopLeft, currSize);

            // Il contenitore nero appare subito da dietro il bottone mentre si allarga verso destra e verso il basso
            float panelFadeP = Mathf.Clamp01(p / 0.16f);
            _currentExpandedAlpha = Mathf.Lerp(startExpandedAlpha, 1f, panelFadeP);
            if (_expandedCanvasGroup != null) _expandedCanvasGroup.alpha = _currentExpandedAlpha;

            float cp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - fadeStart) / fadeRange));
            SetExpandedContentAlpha(Mathf.Lerp(startContentAlpha, 1f, cp));

            float rp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.55f));
            _rightExpandedInfluence = Mathf.Lerp(startRightInfluence, 1f, rp);

            yield return null;
        }

        _rightExpandedInfluence = 1f;
        RestoreExpandedRestingRect();
        if (_expandedCanvasGroup != null) _expandedCanvasGroup.alpha = 1f;
        _currentExpandedAlpha = 1f;
        SetExpandedContentAlpha(1f);

        if (_expandedRectMask != null) _expandedRectMask.enabled = false;
        _isAnimating = false;
        _animRoutine = null;
    }

    private IEnumerator CloseSequenceRoutine()
    {
        EnsureContainersPrepared();
        CaptureExpandedRestingGeometry();
        ApplySlotSize(collapsedSize);

        Transform borderT = GetBorderTransform();
        Transform bgT = GetBackgroundTransform();
        CaptureBorderScale(borderT);
        EnsureContentGroupsCached(borderT, bgT);

        bool wasMidAnimation = _isAnimating;
        _isAnimating = true;

        EnsureCollapsedIconActiveAndVisible();

        if (expandedContainer != null && !expandedContainer.activeSelf) expandedContainer.SetActive(true);
        if (_expandedRectMask != null) _expandedRectMask.enabled = true;
        if (_expandedCanvasGroup != null)
        {
            _expandedCanvasGroup.interactable = false;
            _expandedCanvasGroup.blocksRaycasts = false;
        }

        Canvas.ForceUpdateCanvases();
        GetCollapsedTopLeftAndSize(out Vector2 targetTopLeft, out Vector2 targetSize);

        Vector2 startTopLeft = wasMidAnimation ? _expandedRt.anchoredPosition : GetTargetExpandedTopLeft();
        Vector2 startSize = wasMidAnimation ? _currentExpandedSize : GetTargetExpandedSize();
        float startExpandedAlpha = wasMidAnimation ? _currentExpandedAlpha : 1f;
        float startContentAlpha = wasMidAnimation ? _currentContentAlpha : 1f;
        float startRightInfluence = wasMidAnimation ? _rightExpandedInfluence : 1f;

        Vector2 fullExpandedSize = GetTargetExpandedSize();
        float totalDist = Mathf.Max(1f, Vector2.Distance(fullExpandedSize, targetSize));
        float remainingDist = Vector2.Distance(startSize, targetSize);
        float durationScale = wasMidAnimation ? Mathf.Clamp(remainingDist / totalDist, 0.35f, 1f) : 1f;
        float dur = Mathf.Max(0.06f, closeDuration * durationScale);

        float timer = 0f;
        while (timer < dur)
        {
            timer += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(timer / dur);
            float geoEval = closeCurve != null ? closeCurve.Evaluate(p) : p;

            Vector2 currTopLeft = Vector2.LerpUnclamped(startTopLeft, targetTopLeft, geoEval);
            Vector2 currSize = Vector2.LerpUnclamped(startSize, targetSize, geoEval);
            ApplyExpandedRect(currTopLeft, currSize);

            // I contenuti interni sfumano nella prima metà mentre lo sfondo rientra dietro all'icona
            float cp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.50f));
            SetExpandedContentAlpha(Mathf.Lerp(startContentAlpha, 0f, cp));

            // Negli ultimi istanti sfuma lo sfondo rettangolare per evitare che gli angoli sbuchino da dietro il cerchio
            if (p >= 0.78f)
            {
                float ep = Mathf.Clamp01((p - 0.78f) / 0.22f);
                _currentExpandedAlpha = Mathf.Lerp(startExpandedAlpha, 0f, ep);
                if (_expandedCanvasGroup != null) _expandedCanvasGroup.alpha = _currentExpandedAlpha;
            }

            float rp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.25f) / 0.70f));
            _rightExpandedInfluence = Mathf.Lerp(startRightInfluence, 0f, rp);

            yield return null;
        }

        _rightExpandedInfluence = 0f;
        if (_expandedRectMask != null) _expandedRectMask.enabled = false;
        if (expandedContainer != null) expandedContainer.SetActive(false);
        ApplyExpandedRect(targetTopLeft, targetSize);
        if (_expandedCanvasGroup != null) _expandedCanvasGroup.alpha = 0f;
        SetExpandedContentAlpha(0f);
        _currentExpandedAlpha = 0f;
        _currentContentAlpha = 0f;

        _isAnimating = false;
        _animRoutine = null;
    }

    private void HandleObjectiveAutoCompleted(TutorialObjectiveDefinition completedDef, string rewardDisplay)
    {
        if (!gameObject.activeInHierarchy || completedDef == null)
        {
            RefreshUI();
            return;
        }

        if (_celebrationRoutine != null) StopCoroutine(_celebrationRoutine);
        _celebrationRoutine = StartCoroutine(AutoCompleteCelebrationRoutine(completedDef, rewardDisplay));
    }

    private IEnumerator AutoCompleteCelebrationRoutine(TutorialObjectiveDefinition completedDef, string rewardDisplay)
    {
        _isCelebrating = true;
        ApplyMinimalVisibilitySettings();
        SetWidgetVisible(true);

        if (titleText != null) titleText.text = completedDef.hudTitle;
        if (progressText != null && !hideProgressText) progressText.text = "COMPLETATO!";
        if (progressFillImage != null)
        {
            progressFillImage.fillAmount = 1f;
            progressFillImage.color = readyToClaimColor;
        }
        SetProgressCircleVisible(false);
        if (progressSlider != null) progressSlider.value = 1f;
        if (rewardText != null)
        {
            bool showReward = !hideRewardDisplay && !string.IsNullOrEmpty(rewardDisplay);
            if (rewardText.gameObject.activeSelf != showReward)
            {
                rewardText.gameObject.SetActive(showReward);
            }
            if (showReward)
            {
                rewardText.text = rewardDisplay;
            }
        }
        if (overrideBorderColor && statusAccentGraphic != null) statusAccentGraphic.color = readyToClaimColor;
        ApplyDividerColors(readyToClaimColor);
        if (claimPulseEffect != null) claimPulseEffect.SetActive(true);

        float timer = 0f;
        while (timer < autoCompleteDisplayDuration)
        {
            timer += Time.unscaledDeltaTime;
            yield return null;
        }

        _isCelebrating = false;
        _celebrationRoutine = null;
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (_isCelebrating) return;

        if (TutorialManager.Instance == null)
        {
            SetWidgetVisible(false);
            return;
        }

        bool inTransit = hideDuringTransit && PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsInTransitMode;
        TutorialObjectiveSnapshot snap = TutorialManager.Instance.GetCurrentObjectiveSnapshot();

        if (!snap.isVisible || snap.isTrackCompleted || snap.currentObjective == null || inTransit)
        {
            _isAutoCollapseArmed = false;
            SetWidgetVisible(false);
            if (claimPulseEffect != null) claimPulseEffect.SetActive(false);
            return;
        }

        ApplyMinimalVisibilitySettings();
        SetWidgetVisible(true);

        _currentIsPendingClaim = snap.isCompletedPendingClaim;

        string stepKey = snap.isFTUEPhase
            ? $"ftue_{snap.stepIndex}"
            : $"obj_{snap.currentObjective.id}";

        bool stepChanged = stepKey != _lastStepKey;
        if (stepChanged)
        {
            _lastStepKey = stepKey;
        }

        bool shouldAutoCollapseThisStep = autoCollapseOnNewObjective && (!excludeFTUEFromAutoCollapse || !snap.isFTUEPhase);
        bool willReopenOnStepChange = stepChanged && _isCollapsed && reopenOnNewObjective && !snap.isFTUEPhase;

        _currentHintText = snap.hintText ?? "";
        UpdateInlineHint(
            _currentHintText,
            restartTyping: stepChanged && (!_isCollapsed || willReopenOnStepChange),
            animateHeight: !_isCollapsed && !willReopenOnStepChange && _animRoutine == null && gameObject.activeInHierarchy);

        if (stepChanged)
        {
            if (willReopenOnStepChange)
            {
                _isCollapsed = false;
                ApplyCollapsedState(animate: true);
            }
            else if (_isCollapsed && pulseCollapsedIconOnChange)
            {
                TriggerCollapsedIconPulse();
            }

            if (shouldAutoCollapseThisStep && !_isCollapsed && !_currentIsPendingClaim)
            {
                _isAutoCollapseArmed = true;
                _autoCollapseTimer = Mathf.Max(1f, autoCollapseDelaySeconds);
            }
            else
            {
                _isAutoCollapseArmed = false;
            }
        }
        else if (_currentIsPendingClaim)
        {
            _isAutoCollapseArmed = false;
        }

        if (_animRoutine == null && _heightRoutine == null)
        {
            ApplyCollapsedState(animate: false);
        }

        if (stepCounterText != null && !hideStepCounterAndDivider)
        {
            stepCounterText.text = string.IsNullOrEmpty(snap.stepCategoryLabel)
                ? $"OBIETTIVO {snap.stepIndex + 1}/{snap.totalSteps}"
                : snap.stepCategoryLabel;
        }

        if (titleText != null)
        {
            titleText.text = snap.currentObjective.hudTitle;
        }

        ApplyProgressVisuals(snap);

        if (rewardText != null)
        {
            if (hideRewardDisplay)
            {
                if (rewardText.gameObject.activeSelf) rewardText.gameObject.SetActive(false);
            }
            else if (snap.isCompletedPendingClaim)
            {
                rewardText.text = string.IsNullOrEmpty(snap.formattedReward)
                    ? "RISCUOTI"
                    : $"RISCUOTI: {snap.formattedReward}";
            }
            else
            {
                rewardText.text = snap.formattedReward;
            }
        }

        Color accent = snap.isCompletedPendingClaim ? readyToClaimColor : inProgressColor;
        if (overrideBorderColor && statusAccentGraphic != null)
        {
            statusAccentGraphic.color = accent;
        }
        if (progressFillImage != null)
        {
            progressFillImage.color = accent;
        }
        ApplyDividerColors(accent);

        if (claimPulseEffect != null)
        {
            claimPulseEffect.SetActive(snap.isCompletedPendingClaim);
        }
    }

    private void ApplyProgressVisuals(TutorialObjectiveSnapshot snap)
    {
        if (progressText != null && !hideProgressText)
        {
            if (!string.IsNullOrEmpty(snap.progressLabel))
            {
                progressText.text = snap.progressLabel;
            }
            else if (snap.isCompletedPendingClaim)
            {
                progressText.text = "COMPLETATO";
            }
            else if (snap.isUnderConstruction)
            {
                progressText.text = "IN COSTRUZIONE...";
            }
            else
            {
                progressText.text = $"{snap.currentProgress}/{snap.targetProgress}";
            }
        }

        float ratio = snap.isCompletedPendingClaim ? 1f : Mathf.Clamp01(snap.progressRatio);
        bool showCircle = !snap.isCompletedPendingClaim && ratio > 0.001f && ratio < 0.999f;
        SetProgressCircleVisible(showCircle);

        if (progressFillImage != null)
        {
            progressFillImage.fillAmount = ratio;
        }

        if (progressSlider != null)
        {
            progressSlider.value = ratio;
        }
    }

    private void SetProgressCircleVisible(bool visible)
    {
        if (progressFillImage == null) return;

        Transform parentT = progressFillImage.transform.parent;
        GameObject targetGo = (parentT != null && expandedContainer != null && parentT != expandedContainer.transform)
            ? parentT.gameObject
            : progressFillImage.gameObject;

        if (targetGo.activeSelf != visible)
        {
            targetGo.SetActive(visible);
        }
    }

    private void SetWidgetVisible(bool visible)
    {
        if (contentRoot != null && contentRoot != gameObject && contentRoot.activeSelf != visible)
        {
            contentRoot.SetActive(visible);
        }

        if (!visible)
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
                _isAnimating = false;
                if (_expandedRectMask != null) _expandedRectMask.enabled = false;
            }
            if (_iconPulseRoutine != null)
            {
                StopCoroutine(_iconPulseRoutine);
                _iconPulseRoutine = null;
                if (_collapsedRt != null && _collapsedScaleCaptured) _collapsedRt.localScale = _collapsedDefaultScale;
            }
            _isTypingCharacters = false;
        }

        if (AreContainersDetachedFromPanel())
        {
            if (!visible)
            {
                if (expandedContainer != null && expandedContainer.activeSelf) expandedContainer.SetActive(false);
                if (collapsedContainer != null && collapsedContainer.activeSelf) collapsedContainer.SetActive(false);
            }
            else
            {
                if (collapsedContainer != null && !collapsedContainer.activeSelf) collapsedContainer.SetActive(true);
                if (expandedContainer != null && !_isCollapsed && !expandedContainer.activeSelf) expandedContainer.SetActive(true);
            }
        }

        if (widgetCanvasGroup == null)
        {
            _wasVisible = visible;
            return;
        }

        if (visible && !_wasVisible && gameObject.activeInHierarchy)
        {
            _wasVisible = true;
            widgetCanvasGroup.interactable = true;
            widgetCanvasGroup.blocksRaycasts = true;
            if (_fadeVisibilityRoutine != null) StopCoroutine(_fadeVisibilityRoutine);
            _fadeVisibilityRoutine = StartCoroutine(FadeWidgetInRoutine());
            return;
        }

        if (!visible && _fadeVisibilityRoutine != null)
        {
            StopCoroutine(_fadeVisibilityRoutine);
            _fadeVisibilityRoutine = null;
        }

        _wasVisible = visible;
        widgetCanvasGroup.alpha = visible ? 1f : 0f;
        widgetCanvasGroup.interactable = visible;
        widgetCanvasGroup.blocksRaycasts = visible;
        UpdateLeftNotificationContainerPosition();
    }

    private IEnumerator FadeWidgetInRoutine()
    {
        if (widgetCanvasGroup == null) yield break;
        bool detached = AreContainersDetachedFromPanel();
        float timer = 0f;
        float duration = 0.3f;
        widgetCanvasGroup.alpha = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(timer / duration);
            widgetCanvasGroup.alpha = a;
            if (detached && !_isAnimating)
            {
                if (_collapsedCanvasGroup != null) _collapsedCanvasGroup.alpha = a;
                if (!_isCollapsed && _expandedCanvasGroup != null) _expandedCanvasGroup.alpha = a;
            }
            yield return null;
        }
        widgetCanvasGroup.alpha = 1f;
        if (detached && !_isAnimating)
        {
            if (_collapsedCanvasGroup != null) _collapsedCanvasGroup.alpha = 1f;
            if (!_isCollapsed && _expandedCanvasGroup != null) _expandedCanvasGroup.alpha = 1f;
        }
        _fadeVisibilityRoutine = null;
    }

    // ==========================================
    // HINT INLINE SEMPRE VISIBILE
    // ==========================================

    private void EnsureInlineHintBuilt()
    {
        if (expandedContainer == null) return;

        // Rimuovi eventuale vecchio cassetto HintDrawer se presente
        Transform legacyDrawer = expandedContainer.transform.Find("HintDrawer");
        if (legacyDrawer != null && (hintDrawerRoot == null || legacyDrawer == hintDrawerRoot))
        {
            if (hintDrawerText != null && hintDrawerText.transform.IsChildOf(legacyDrawer))
            {
                hintDrawerText.transform.SetParent(expandedContainer.transform, false);
                hintDrawerText.name = "InlineHintText";
            }
            legacyDrawer.gameObject.SetActive(false);
            hintDrawerRoot = null;
        }

        if (hintDrawerText == null)
        {
            Transform existingInline = expandedContainer.transform.Find("InlineHintText");
            if (existingInline != null)
            {
                hintDrawerText = existingInline.GetComponent<TextMeshProUGUI>();
            }
        }

        bool createdNow = false;
        if (hintDrawerText == null)
        {
            GameObject textGo = new GameObject("InlineHintText", typeof(RectTransform));
            textGo.layer = expandedContainer.layer;
            textGo.transform.SetParent(expandedContainer.transform, false);
            hintDrawerText = textGo.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset sharedFont = titleText != null ? titleText.font : (stepCounterText != null ? stepCounterText.font : null);
            if (sharedFont != null) hintDrawerText.font = sharedFont;
            hintDrawerText.text = "";
            createdNow = true;
        }

        RectTransform textRt = hintDrawerText.rectTransform;
        if (createdNow)
        {
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.pivot = new Vector2(0.5f, 0.5f);
            textRt.offsetMin = new Vector2(inlineHintLeftPadding, inlineHintBottomPadding);
            textRt.offsetMax = new Vector2(-inlineHintRightPadding, -inlineHintTopOffset);

            hintDrawerText.fontSize = inlineHintFontSize;
            hintDrawerText.enableAutoSizing = true;
            hintDrawerText.fontSizeMin = 12f;
            hintDrawerText.fontSizeMax = inlineHintFontSize;
            hintDrawerText.textWrappingMode = TextWrappingModes.Normal;
            hintDrawerText.overflowMode = TextOverflowModes.Ellipsis;
            hintDrawerText.alignment = TextAlignmentOptions.TopLeft;
            hintDrawerText.color = hintTextColor;
            hintDrawerText.raycastTarget = false;
        }

        if (!_inlineHintMetricsCaptured)
        {
            _effectiveHintLeft = Mathf.Max(0f, textRt.offsetMin.x);
            _effectiveHintRight = Mathf.Max(0f, -textRt.offsetMax.x);
            _effectiveHintTop = Mathf.Max(0f, -textRt.offsetMax.y);
            _effectiveHintBottom = Mathf.Max(0f, textRt.offsetMin.y);
            _effectiveHintFontSize = hintDrawerText.enableAutoSizing
                ? Mathf.Max(10f, hintDrawerText.fontSizeMax)
                : Mathf.Max(10f, hintDrawerText.fontSize);
            _inlineHintMetricsCaptured = true;
        }

        TMP_SpriteAsset iconAsset = HUDInlineIconLibrary.GetOrBuildSpriteAsset();
        if (iconAsset != null && hintDrawerText.spriteAsset != iconAsset)
        {
            hintDrawerText.spriteAsset = iconAsset;
        }

        if (rowDividerGraphic == null)
        {
            Transform rowDivT = expandedContainer.transform.Find("RowDivider");
            if (rowDivT != null) rowDividerGraphic = rowDivT.GetComponent<Graphic>();
        }
    }

    private void ApplyDividerColors(Color accent)
    {
        if (hintDividerImage != null)
        {
            hintDividerImage.color = new Color(accent.r, accent.g, accent.b, 0.35f);
        }

        if (rowDividerGraphic == null && expandedContainer != null)
        {
            Transform rowDivT = expandedContainer.transform.Find("RowDivider");
            if (rowDivT != null) rowDividerGraphic = rowDivT.GetComponent<Graphic>();
        }

        if (rowDividerGraphic != null && !hideStepCounterAndDivider)
        {
            rowDividerGraphic.color = new Color(accent.r, accent.g, accent.b, 0.22f);
        }
    }

    private float ComputeTargetExpandedHeight(string hint)
    {
        float minH = GetMinimumExpandedHeight();
        if (!autoExpandHeightForLongHints || hintDrawerText == null || string.IsNullOrEmpty(hint))
        {
            return minH;
        }

        TMP_SpriteAsset iconAsset = HUDInlineIconLibrary.GetOrBuildSpriteAsset();
        if (iconAsset != null && hintDrawerText.spriteAsset != iconAsset)
        {
            hintDrawerText.spriteAsset = iconAsset;
        }

        string formatted = HUDInlineIconLibrary.FormatInlineIcons(hint, inlineIconTint);
        string measureText = string.IsNullOrEmpty(hintCursorSymbol) ? formatted : formatted + hintCursorSymbol;

        float totalWidth = GetRestingExpandedWidth();
        if (!_expandedGeometryCaptured && expandedContainer != null && expandedContainer.transform is RectTransform expandedRt && expandedRt.rect.width > 80f)
        {
            totalWidth = expandedRt.rect.width;
        }

        float availableWidth = Mathf.Max(180f, totalWidth - _effectiveHintLeft - _effectiveHintRight);
        bool prevAutoSize = hintDrawerText.enableAutoSizing;
        float prevFontSize = hintDrawerText.fontSize;
        hintDrawerText.enableAutoSizing = false;
        hintDrawerText.fontSize = _effectiveHintFontSize;
        float preferredY = hintDrawerText.GetPreferredValues(measureText, availableWidth, float.PositiveInfinity).y;
        hintDrawerText.enableAutoSizing = prevAutoSize;
        hintDrawerText.fontSize = prevFontSize;

        float totalH = _effectiveHintTop + preferredY + _effectiveHintBottom + 6f;
        return Mathf.Clamp(totalH, minH, Mathf.Max(minH, maxExpandedHeight));
    }

    private void UpdateInlineHint(string text, bool restartTyping, bool animateHeight)
    {
        EnsureInlineHintBuilt();
        if (hintDrawerText == null) return;

        bool hasHint = !string.IsNullOrEmpty(text);
        if (hintDrawerText.gameObject.activeSelf != hasHint)
        {
            hintDrawerText.gameObject.SetActive(hasHint);
        }

        string formattedText = hasHint ? HUDInlineIconLibrary.FormatInlineIcons(text, inlineIconTint) : "";
        bool hintContentChanged = formattedText != _lastFormattedHint;
        _lastFormattedHint = formattedText;
        _targetExpandedHeight = ComputeTargetExpandedHeight(text);

        if (autoExpandHeightForLongHints)
        {
            hintDrawerText.textWrappingMode = TextWrappingModes.Normal;
            if (_targetExpandedHeight < Mathf.Max(GetMinimumExpandedHeight(), maxExpandedHeight) - 1f)
            {
                hintDrawerText.overflowMode = TextOverflowModes.Overflow;
            }
            else
            {
                hintDrawerText.overflowMode = TextOverflowModes.Ellipsis;
            }
        }

        if (!hintContentChanged && !restartTyping && _hintTypingRoutine != null)
        {
            // Mantieni attiva l'animazione typewriter in corso se il testo non è cambiato
        }
        else
        {
            if (_hintTypingRoutine != null)
            {
                StopCoroutine(_hintTypingRoutine);
                _hintTypingRoutine = null;
            }
            _isTypingCharacters = false;

            if (hasHint)
            {
                if (restartTyping && gameObject.activeInHierarchy)
                {
                    _hintTypingRoutine = StartCoroutine(HintTypingRoutine(formattedText));
                }
                else
                {
                    hintDrawerText.text = formattedText;
                    hintDrawerText.maxVisibleCharacters = int.MaxValue;
                }
            }
            else
            {
                hintDrawerText.text = "";
            }
        }

        if (!animateHeight || !gameObject.activeInHierarchy)
        {
            _currentExpandedHeight = _targetExpandedHeight;
            if (!_isCollapsed && _animRoutine == null)
            {
                ApplyExpandedContainerGeometry();
            }
            return;
        }

        if (Mathf.Abs(_currentExpandedHeight - _targetExpandedHeight) < 0.5f)
        {
            _currentExpandedHeight = _targetExpandedHeight;
            if (!_isCollapsed && _animRoutine == null)
            {
                ApplyExpandedContainerGeometry();
            }
            return;
        }

        if (_heightRoutine != null) StopCoroutine(_heightRoutine);
        _heightRoutine = StartCoroutine(AnimateExpandedHeightRoutine());
    }

    private IEnumerator AnimateExpandedHeightRoutine()
    {
        float startH = _currentExpandedHeight;
        float endH = _targetExpandedHeight;
        float dur = Mathf.Max(0.05f, hintHeightSmoothDuration);
        float timer = 0f;

        while (timer < dur)
        {
            timer += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(timer / dur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);

            _currentExpandedHeight = Mathf.Lerp(startH, endH, ease);
            if (!_isCollapsed && _animRoutine == null)
            {
                ApplyExpandedContainerGeometry();
            }
            yield return null;
        }

        _currentExpandedHeight = endH;
        if (!_isCollapsed && _animRoutine == null)
        {
            ApplyExpandedContainerGeometry();
        }
        _heightRoutine = null;
    }

    private IEnumerator HintTypingRoutine(string content)
    {
        if (hintDrawerText == null) yield break;

        TMP_SpriteAsset iconAsset = HUDInlineIconLibrary.GetOrBuildSpriteAsset();
        if (iconAsset != null && hintDrawerText.spriteAsset != iconAsset)
        {
            hintDrawerText.spriteAsset = iconAsset;
        }

        _isTypingCharacters = true;
        hintDrawerText.text = content;
        hintDrawerText.maxVisibleCharacters = 99999;
        hintDrawerText.ForceMeshUpdate();
        int totalChars = hintDrawerText.textInfo.characterCount;
        hintDrawerText.maxVisibleCharacters = 0;

        for (int i = 0; i <= totalChars; i++)
        {
            hintDrawerText.maxVisibleCharacters = i;
            float delay = hintTypingDelay;
            if (i > 0 && i <= totalChars && i - 1 < hintDrawerText.textInfo.characterInfo.Length)
            {
                char c = hintDrawerText.textInfo.characterInfo[i - 1].character;
                if (c == '.' || c == '?' || c == '!') delay *= 4f;
                else if (c == ',') delay *= 2f;
            }
            yield return new WaitForSecondsRealtime(delay);
        }

        _isTypingCharacters = false;

        if (string.IsNullOrEmpty(hintCursorSymbol))
        {
            hintDrawerText.maxVisibleCharacters = int.MaxValue;
            _hintTypingRoutine = null;
            yield break;
        }

        hintDrawerText.text = content + hintCursorSymbol;
        hintDrawerText.ForceMeshUpdate();
        int totalWithCursor = hintDrawerText.textInfo.characterCount;
        bool cursorOn = true;
        while (!_isCollapsed && gameObject.activeInHierarchy)
        {
            hintDrawerText.maxVisibleCharacters = cursorOn ? totalWithCursor : totalChars;
            cursorOn = !cursorOn;
            yield return new WaitForSecondsRealtime(0.42f);
        }

        _isTypingCharacters = false;
        _hintTypingRoutine = null;
    }
}
