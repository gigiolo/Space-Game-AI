using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dock sonde integrato nella Mappa Olografica 3D.
/// Supporta animazione bidimensionale di espansione dal bottone al pannello
/// (con comparsa di bordo e contenuto in stile UIPopupEffect) e contrazione inversa alla chiusura.
/// </summary>
public class HoloProbeDockUI : MonoBehaviour
{
    private const float DEFAULT_CARD_SIZE = 172f;
    private const float DEFAULT_CARD_SPACING = 16f;
    private const float DEFAULT_CAROUSEL_HEIGHT = 196f;
    private const float DEFAULT_COLLAPSED_SIZE = 92f;
    private const float DOCK_BOTTOM_MARGIN_ABOVE_TIER = 18f;

    [Header("Modalita' Collassata (Bottone Rotondo)")]
    [SerializeField] private GameObject collapsedRoot;
    [SerializeField] private Button expandButton;
    [SerializeField] private Image collapsedRingImage;
    [SerializeField] private TextMeshProUGUI collapsedStatusText;
    [SerializeField] private TextMeshProUGUI collapsedCountText;
    [SerializeField] private GameObject collapsedReadyDot;

    [Header("Modalita' Espansa (Carosello Orizzontale)")]
    [SerializeField] private GameObject expandedRoot;
    [SerializeField] private ScrollRect carouselScrollRect;
    [SerializeField] private Transform cardsContainer;
    [SerializeField] private Button collapseButton;

    [Header("Animazione Pannello (Stile UIPopupEffect)")]
    [Tooltip("Pannello principale che si espande/contrae (es. Window). Se vuoto viene rilevato automaticamente.")]
    [SerializeField] private RectTransform mainPanel;
    [Tooltip("Cornice/bordo esterno (es. Image (1)). Se vuoto viene rilevato automaticamente.")]
    [SerializeField] private RectTransform borderPanel;
    [Tooltip("Gruppo contenuto (Header + Carosello) da sfumare in fase 2. Se vuoto anima tutti i figli di mainPanel.")]
    [SerializeField] private CanvasGroup contentGroup;
    [SerializeField] private float openDuration = 0.25f;
    [SerializeField] private AnimationCurve openCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.8f, 1.05f), new Keyframe(1f, 1f));
    [SerializeField] private float borderDuration = 0.15f;
    [SerializeField] private float contentFadeDuration = 0.15f;
    [SerializeField] private float closeDuration = 0.20f;
    [SerializeField] private AnimationCurve closeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Prefab Scheda Quadrata Sonda")]
    [Tooltip("Trascina qui il Prefab della scheda quadrata (con componente HoloProbeCardUI).")]
    [SerializeField] private HoloProbeCardUI cardPrefab;

    [Header("Posizionamento")]
    [Tooltip("Se false (consigliato per Prefab personalizzati), preserva posizione, anchor e dimensioni impostate nell'Inspector.")]
    [SerializeField] private bool autoPositionAboveTierBar = false;

    private HolographicMap3DController _mapController;
    private RectTransform _rootRt;
    private RectTransform _expandedRt;
    private RectTransform _contentRt;
    private RectTransform _collapsedRt;
    private CanvasGroup _canvasGroup;

    private bool _isExpanded = false;
    private bool _isInitialized = false;
    private bool _toggleButtonsBound = false;

    private Coroutine _animRoutine;
    private bool _targetRestCaptured = false;
    private Vector3 _targetPanelLocalPos;
    private Vector2 _targetPanelSize;
    private Vector3 _borderDefaultScale = Vector3.one;
    private readonly List<CanvasGroup> _autoContentGroups = new List<CanvasGroup>();
    private readonly Vector3[] _worldCornersBuffer = new Vector3[4];

    private TMP_FontAsset _uiFont;
    private Sprite _roundedSprite;
    private Sprite _circleSprite;

    private readonly List<HoloProbeCardUI> _cards = new List<HoloProbeCardUI>();
    private int _lastSlotCount = -1;
    private float _refreshTimer = 0f;

    private int _hintSlotIndex = -1;
    private float _hintTimer = 0f;

    public bool IsExpanded => _isExpanded;
    public bool UsesCustomLayout => expandedRoot != null && cardsContainer != null;

    private void Awake()
    {
        _rootRt = GetComponent<RectTransform>();
        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (_contentRt == null && cardsContainer != null)
        {
            _contentRt = cardsContainer as RectTransform;
        }
        if (_expandedRt == null && expandedRoot != null)
        {
            _expandedRt = expandedRoot.GetComponent<RectTransform>();
        }
    }

    private void OnDisable()
    {
        if (_animRoutine != null)
        {
            StopCoroutine(_animRoutine);
            _animRoutine = null;
        }
        RestoreRestingPanelGeometry();
    }

    public void Initialize(HolographicMap3DController controller, TMP_FontAsset preferredFont = null)
    {
        _mapController = controller;
        if (preferredFont != null) _uiFont = preferredFont;
        EnsureInitialized();
    }

    public void OnMapOpened(bool smartExpand = true)
    {
        EnsureInitialized();

        if (smartExpand)
        {
            bool hasBusyOrReady = DroneManager.Instance != null
                && DroneManager.Instance.activeDrones != null
                && DroneManager.Instance.activeDrones.Count > 0;

            if (hasBusyOrReady)
            {
                // Parte visualmente dal bottone collassato e avvia subito l'espansione animata
                SetExpandedImmediate(false, rebuildImmediate: false);
                SetExpanded(true, rebuildImmediate: true, animate: true);
            }
            else
            {
                SetExpandedImmediate(false, rebuildImmediate: true);
            }
        }
        else
        {
            RefreshData(forceRebuild: true);
        }

        UpdateDockPosition();
    }

    public void SetExpanded(bool expanded, bool rebuildImmediate = false)
    {
        SetExpanded(expanded, rebuildImmediate, animate: true);
    }

    public void SetExpanded(bool expanded, bool rebuildImmediate, bool animate)
    {
        EnsureInitialized();

        if (!animate || !gameObject.activeInHierarchy || mainPanel == null || _collapsedRt == null)
        {
            SetExpandedImmediate(expanded, rebuildImmediate);
            return;
        }

        if (_animRoutine != null)
        {
            StopCoroutine(_animRoutine);
            _animRoutine = null;
            RestoreRestingPanelGeometry();
        }

        _isExpanded = expanded;

        if (rebuildImmediate)
        {
            RefreshData(forceRebuild: true);
        }
        else
        {
            RefreshData(forceRebuild: false);
        }

        _animRoutine = StartCoroutine(expanded ? OpenSequenceRoutine() : CloseSequenceRoutine());
    }

    private void SetExpandedImmediate(bool expanded, bool rebuildImmediate)
    {
        if (_animRoutine != null)
        {
            StopCoroutine(_animRoutine);
            _animRoutine = null;
        }

        _isExpanded = expanded;
        RestoreRestingPanelGeometry();

        if (collapsedRoot != null) collapsedRoot.SetActive(!_isExpanded);
        if (expandedRoot != null) expandedRoot.SetActive(_isExpanded);

        if (_isExpanded)
        {
            if (borderPanel != null)
            {
                borderPanel.gameObject.SetActive(true);
                borderPanel.localScale = _borderDefaultScale;
            }
            SetContentAlpha(1f);
        }

        if (rebuildImmediate)
        {
            RefreshData(forceRebuild: true);
        }
        else
        {
            RefreshData(forceRebuild: false);
        }
    }

    public void SetDockVisible(bool visible)
    {
        gameObject.SetActive(visible);
        if (!visible && collapsedRoot != null && !collapsedRoot.transform.IsChildOf(transform))
        {
            collapsedRoot.SetActive(false);
        }
    }

    public void SetAlpha(float alpha, bool interactable)
    {
        if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = alpha;
            _canvasGroup.interactable = interactable;
            _canvasGroup.blocksRaycasts = interactable;
        }

        if (collapsedRoot != null && !collapsedRoot.transform.IsChildOf(transform))
        {
            CanvasGroup colCg = collapsedRoot.GetComponent<CanvasGroup>();
            if (colCg == null) colCg = collapsedRoot.AddComponent<CanvasGroup>();
            colCg.alpha = alpha;
            colCg.interactable = interactable;
            colCg.blocksRaycasts = interactable;
        }
    }

    public void UpdateDockPosition(RectTransform tierBarRt = null)
    {
        if (!autoPositionAboveTierBar || _rootRt == null) return;

        float bottomY = 324f;
        if (tierBarRt != null && _rootRt.parent != null)
        {
            Vector3[] corners = new Vector3[4];
            tierBarRt.GetWorldCorners(corners);
            Vector3 localTop = _rootRt.parent.InverseTransformPoint(corners[1]);
            RectTransform parentRt = _rootRt.parent as RectTransform;
            if (parentRt != null)
            {
                float parentBottom = parentRt.rect.yMin;
                float topFromBottom = localTop.y - parentBottom;
                if (topFromBottom > 60f && topFromBottom < 900f)
                {
                    bottomY = topFromBottom + DOCK_BOTTOM_MARGIN_ABOVE_TIER;
                }
            }
        }
        else if (_mapController != null && !_mapController.keepMainSceneHUD)
        {
            bottomY = 122f;
        }

        _rootRt.anchorMin = new Vector2(0.5f, 0f);
        _rootRt.anchorMax = new Vector2(0.5f, 0f);
        _rootRt.pivot = new Vector2(0.5f, 0f);
        _rootRt.anchoredPosition = new Vector2(0f, bottomY);

        if (_expandedRt != null && _rootRt.parent is RectTransform pRt)
        {
            float maxW = Mathf.Clamp(pRt.rect.width - 48f, 360f, 880f);
            _expandedRt.sizeDelta = new Vector2(maxW, DEFAULT_CAROUSEL_HEIGHT);
            _rootRt.sizeDelta = new Vector2(maxW, DEFAULT_CAROUSEL_HEIGHT);
        }
    }

    public void RefreshData(bool forceRebuild = false)
    {
        if (!_isInitialized) return;

        if (DroneManager.Instance == null)
        {
            UpdateCollapsedVisuals(0, 0, false);
            return;
        }

        int totalSlots = Mathf.Max(1, DroneManager.Instance.unlockedSlots);
        var activeDrones = DroneManager.Instance.activeDrones;

        if (forceRebuild || totalSlots != _lastSlotCount || _cards.Count != totalSlots)
        {
            RebuildCards(totalSlots);
        }

        int busyCount = 0;
        int readyCount = 0;
        DateTime now = DateTime.UtcNow;

        for (int i = 0; i < _cards.Count; i++)
        {
            HoloProbeCardUI card = _cards[i];
            if (card == null) continue;

            DroneManager.ActiveDrone drone = activeDrones != null
                ? activeDrones.Find(d => d != null && d.slotIndex == i)
                : null;

            bool isArrived = false;
            if (drone != null)
            {
                busyCount++;
                isArrived = drone.isCompleted || (!drone.isPreLaunch && (drone.returnTime - now).TotalSeconds <= 0.0);
                if (isArrived) readyCount++;
            }

            bool isHintActive = (_hintSlotIndex == i && _hintTimer > 0f);
            card.Bind(i, drone, isArrived, isHintActive, now, OnCardClicked, OnOpenLogClicked);
        }

        UpdateCollapsedVisuals(busyCount, totalSlots, readyCount > 0);
    }

    private void Update()
    {
        if (!gameObject.activeInHierarchy || !_isInitialized) return;

        if (_hintTimer > 0f)
        {
            _hintTimer -= Time.unscaledDeltaTime;
            if (_hintTimer <= 0f)
            {
                _hintSlotIndex = -1;
                RefreshData(false);
            }
        }

        if (!_isExpanded && collapsedRingImage != null && collapsedReadyDot != null && collapsedReadyDot.activeSelf)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4.5f);
            collapsedRingImage.color = new Color(0.15f, 1f, 0.58f, pulse);
        }

        _refreshTimer += Time.unscaledDeltaTime;
        if (_refreshTimer >= 0.25f)
        {
            _refreshTimer = 0f;
            RefreshData(false);
        }
    }

    private void EnsureInitialized()
    {
        if (_isInitialized)
        {
            BindToggleButtons();
            return;
        }

        _rootRt = GetComponent<RectTransform>();
        if (_rootRt == null) _rootRt = gameObject.AddComponent<RectTransform>();
        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (UsesCustomLayout)
        {
            _expandedRt = expandedRoot.GetComponent<RectTransform>();
            _contentRt = cardsContainer as RectTransform;
            if (carouselScrollRect == null && expandedRoot != null)
            {
                carouselScrollRect = expandedRoot.GetComponentInChildren<ScrollRect>(true);
            }
            if (expandButton == null && collapsedRoot != null)
            {
                expandButton = collapsedRoot.GetComponentInChildren<Button>(true);
            }
            if (collapseButton == null && expandedRoot != null)
            {
                Transform closeT = FindChildRecursive(expandedRoot.transform, "BTN_Close")
                                ?? FindChildRecursive(expandedRoot.transform, "CloseButton");
                if (closeT != null) collapseButton = closeT.GetComponent<Button>();
            }
        }
        else
        {
            autoPositionAboveTierBar = true;
            ResolveFont();
            CreateSprites();

            _rootRt.anchorMin = new Vector2(0.5f, 0f);
            _rootRt.anchorMax = new Vector2(0.5f, 0f);
            _rootRt.pivot = new Vector2(0.5f, 0f);
            _rootRt.sizeDelta = new Vector2(860f, DEFAULT_CAROUSEL_HEIGHT);
            _rootRt.anchoredPosition = new Vector2(0f, 324f);

            BuildProceduralCollapsedButton();
            BuildProceduralExpandedCarousel();
        }

        // Protezione: se il bottone collassato era stato messo dentro expandedRoot (es. Header),
        // lo sposta sul root mantenendo la posizione visiva esatta, cosi' non sparisce quando si chiude Visuals.
        if (collapsedRoot != null && expandedRoot != null && collapsedRoot.transform.IsChildOf(expandedRoot.transform))
        {
            collapsedRoot.transform.SetParent(transform, worldPositionStays: true);
        }

        if (collapsedRoot != null)
        {
            _collapsedRt = collapsedRoot.GetComponent<RectTransform>();
            if (_collapsedRt != null && (_collapsedRt.localScale.x < 0.01f || _collapsedRt.localScale.y < 0.01f))
            {
                _collapsedRt.localScale = Vector3.one;
            }
        }

        ResolveAnimationReferences();
        CaptureRestingPanelGeometry();
        BindToggleButtons();

        _isInitialized = true;
        SetExpandedImmediate(_isExpanded, rebuildImmediate: true);
    }

    private void ResolveAnimationReferences()
    {
        if (expandedRoot == null) return;

        if (mainPanel == null)
        {
            Transform win = expandedRoot.transform.Find("Window");
            if (win != null) mainPanel = win.GetComponent<RectTransform>();
            else mainPanel = expandedRoot.GetComponent<RectTransform>();
        }

        if (borderPanel == null)
        {
            Transform border = expandedRoot.transform.Find("Image (1)") ?? expandedRoot.transform.Find("Border");
            if (border != null && border != mainPanel.transform)
            {
                borderPanel = border.GetComponent<RectTransform>();
            }
        }

        if (borderPanel != null && borderPanel.localScale.x > 0.1f)
        {
            _borderDefaultScale = borderPanel.localScale;
        }

        _autoContentGroups.Clear();
        if (contentGroup == null && mainPanel != null)
        {
            for (int i = 0; i < mainPanel.childCount; i++)
            {
                Transform child = mainPanel.GetChild(i);
                CanvasGroup cg = child.GetComponent<CanvasGroup>();
                if (cg == null) cg = child.gameObject.AddComponent<CanvasGroup>();
                _autoContentGroups.Add(cg);
            }
        }
    }

    private void CaptureRestingPanelGeometry()
    {
        if (_targetRestCaptured || mainPanel == null) return;
        _targetPanelLocalPos = mainPanel.localPosition;
        _targetPanelSize = mainPanel.sizeDelta;
        _targetRestCaptured = true;
    }

    private void RestoreRestingPanelGeometry()
    {
        if (!_targetRestCaptured || mainPanel == null) return;
        mainPanel.sizeDelta = _targetPanelSize;
        mainPanel.localPosition = _targetPanelLocalPos;
    }

    private void SetContentAlpha(float alpha)
    {
        if (contentGroup != null)
        {
            contentGroup.alpha = alpha;
            return;
        }

        for (int i = 0; i < _autoContentGroups.Count; i++)
        {
            if (_autoContentGroups[i] != null)
            {
                _autoContentGroups[i].alpha = alpha;
            }
        }
    }

    private void GetPanelMorphTargets(out Vector3 collapsedCenter, out Vector2 collapsedSize, out Vector3 expandedCenter, out Vector2 expandedSize)
    {
        CaptureRestingPanelGeometry();
        expandedSize = _targetPanelSize;
        expandedCenter = _targetPanelLocalPos + new Vector3(
            (0.5f - mainPanel.pivot.x) * expandedSize.x,
            (0.5f - mainPanel.pivot.y) * expandedSize.y,
            0f);

        Transform refSpace = mainPanel.parent != null ? mainPanel.parent : transform;
        if (_collapsedRt != null)
        {
            _collapsedRt.GetWorldCorners(_worldCornersBuffer);
            Vector3 localMin = refSpace.InverseTransformPoint(_worldCornersBuffer[0]);
            Vector3 localMax = refSpace.InverseTransformPoint(_worldCornersBuffer[2]);
            collapsedCenter = (localMin + localMax) * 0.5f;
            collapsedSize = new Vector2(
                Mathf.Max(20f, Mathf.Abs(localMax.x - localMin.x)),
                Mathf.Max(20f, Mathf.Abs(localMax.y - localMin.y)));
        }
        else
        {
            collapsedCenter = expandedCenter;
            collapsedSize = new Vector2(80f, 80f);
        }
    }

    private void ApplyPanelRect(Vector3 centerInParent, Vector2 size)
    {
        if (mainPanel == null) return;
        Vector2 safeSize = new Vector2(Mathf.Max(1f, size.x), Mathf.Max(1f, size.y));
        mainPanel.sizeDelta = safeSize;
        mainPanel.localPosition = centerInParent - new Vector3(
            (0.5f - mainPanel.pivot.x) * safeSize.x,
            (0.5f - mainPanel.pivot.y) * safeSize.y,
            0f);
    }

    private IEnumerator OpenSequenceRoutine()
    {
        // Legge la geometria di partenza dal bottone mentre e' attivo
        if (collapsedRoot != null && !collapsedRoot.activeSelf) collapsedRoot.SetActive(true);
        Canvas.ForceUpdateCanvases();
        GetPanelMorphTargets(out Vector3 startCenter, out Vector2 startSize, out Vector3 endCenter, out Vector2 endSize);

        // Passaggio immediato dal bottone al pannello iniziale delle stesse dimensioni
        if (collapsedRoot != null) collapsedRoot.SetActive(false);
        if (expandedRoot != null) expandedRoot.SetActive(true);
        if (borderPanel != null) borderPanel.gameObject.SetActive(false);
        SetContentAlpha(0f);
        ApplyPanelRect(startCenter, startSize);

        // Fase 1: espansione bidimensionale (X e Y) dal rettangolo del bottone al pannello
        float dur1 = Mathf.Max(0.05f, openDuration);
        float timer = 0f;
        while (timer < dur1)
        {
            timer += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(timer / dur1);
            float eval = openCurve != null ? openCurve.Evaluate(p) : p;
            Vector2 currSize = Vector2.LerpUnclamped(startSize, endSize, eval);
            Vector3 currCenter = Vector3.LerpUnclamped(startCenter, endCenter, eval);
            ApplyPanelRect(currCenter, currSize);
            yield return null;
        }

        RestoreRestingPanelGeometry();
        LayoutRebuilder.ForceRebuildLayoutImmediate(mainPanel);
        if (_contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);

        // Fase 2: comparsa del bordo e fade-in del contenuto come UIPopupEffect
        if (borderPanel != null)
        {
            borderPanel.gameObject.SetActive(true);
            borderPanel.localScale = Vector3.zero;
        }

        float phase2Duration = Mathf.Max(borderDuration, contentFadeDuration);
        if (phase2Duration > 0.001f)
        {
            timer = 0f;
            while (timer < phase2Duration)
            {
                timer += Time.unscaledDeltaTime;

                if (borderPanel != null && borderDuration > 0.001f && timer <= borderDuration)
                {
                    float borderProgress = Mathf.Clamp01(timer / borderDuration);
                    float easeOut = 1f - Mathf.Pow(1f - borderProgress, 3f);
                    borderPanel.localScale = Vector3.LerpUnclamped(Vector3.zero, _borderDefaultScale, easeOut);
                }

                if (contentFadeDuration > 0.001f && timer <= contentFadeDuration)
                {
                    float contentProgress = Mathf.Clamp01(timer / contentFadeDuration);
                    SetContentAlpha(Mathf.Lerp(0f, 1f, contentProgress));
                }

                yield return null;
            }
        }

        if (borderPanel != null) borderPanel.localScale = _borderDefaultScale;
        SetContentAlpha(1f);
        _animRoutine = null;
    }

    private IEnumerator CloseSequenceRoutine()
    {
        if (expandedRoot != null && !expandedRoot.activeSelf) expandedRoot.SetActive(true);

        // Calcola la destinazione esatta sul bottone collassato (attivandolo momentaneamente invisibile se serve)
        bool wasCollapsedActive = collapsedRoot != null && collapsedRoot.activeSelf;
        if (collapsedRoot != null && !wasCollapsedActive) collapsedRoot.SetActive(true);
        Canvas.ForceUpdateCanvases();
        GetPanelMorphTargets(out Vector3 endCenter, out Vector2 endSize, out Vector3 startCenter, out Vector2 startSize);
        if (collapsedRoot != null && !wasCollapsedActive) collapsedRoot.SetActive(false);

        // Fase 1 inversa: sparisce il bordo e sfuma via il contenuto a dimensioni piene
        float phase1Duration = Mathf.Max(borderDuration, contentFadeDuration);
        Vector3 currentBorderScale = borderPanel != null ? borderPanel.localScale : Vector3.zero;
        if (phase1Duration > 0.001f)
        {
            float timer = 0f;
            while (timer < phase1Duration)
            {
                timer += Time.unscaledDeltaTime;

                if (borderPanel != null && borderPanel.gameObject.activeSelf && borderDuration > 0.001f && timer <= borderDuration)
                {
                    float borderProgress = Mathf.Clamp01(timer / borderDuration);
                    float easeIn = Mathf.Pow(borderProgress, 3f);
                    borderPanel.localScale = Vector3.LerpUnclamped(currentBorderScale, Vector3.zero, easeIn);
                }

                if (contentFadeDuration > 0.001f && timer <= contentFadeDuration)
                {
                    float contentProgress = Mathf.Clamp01(timer / contentFadeDuration);
                    SetContentAlpha(Mathf.Lerp(1f, 0f, contentProgress));
                }

                yield return null;
            }
        }

        if (borderPanel != null)
        {
            borderPanel.localScale = Vector3.zero;
            borderPanel.gameObject.SetActive(false);
        }
        SetContentAlpha(0f);

        // Fase 2 inversa: il pannello si contrae orizzontalmente e verticalmente fino al bottone di apertura
        float dur2 = Mathf.Max(0.05f, closeDuration);
        float closeTimer = 0f;
        while (closeTimer < dur2)
        {
            closeTimer += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(closeTimer / dur2);
            float eval = closeCurve != null ? closeCurve.Evaluate(p) : p;
            Vector2 currSize = Vector2.LerpUnclamped(startSize, endSize, eval);
            Vector3 currCenter = Vector3.LerpUnclamped(startCenter, endCenter, eval);
            ApplyPanelRect(currCenter, currSize);
            yield return null;
        }

        if (expandedRoot != null) expandedRoot.SetActive(false);
        RestoreRestingPanelGeometry();
        if (borderPanel != null) borderPanel.localScale = _borderDefaultScale;
        SetContentAlpha(1f);

        if (collapsedRoot != null) collapsedRoot.SetActive(true);
        _animRoutine = null;
    }

    private void BindToggleButtons()
    {
        if (_toggleButtonsBound) return;
        _toggleButtonsBound = true;

        if (expandButton != null)
        {
            expandButton.onClick.AddListener(() => SetExpanded(true, rebuildImmediate: false, animate: true));
        }

        if (collapseButton != null)
        {
            collapseButton.onClick.AddListener(() => SetExpanded(false, rebuildImmediate: false, animate: true));
        }
    }

    private void RebuildCards(int totalSlots)
    {
        if (cardsContainer == null) return;

        for (int i = cardsContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(cardsContainer.GetChild(i).gameObject);
        }
        _cards.Clear();

        for (int i = 0; i < totalSlots; i++)
        {
            HoloProbeCardUI cardInstance;
            if (cardPrefab != null)
            {
                cardInstance = Instantiate(cardPrefab, cardsContainer, false);
                cardInstance.name = $"ProbeCard_{i + 1:D2}";
                cardInstance.transform.localScale = Vector3.one;
            }
            else
            {
                cardInstance = CreateProceduralCard(i);
            }
            _cards.Add(cardInstance);
        }

        _lastSlotCount = totalSlots;
        Canvas.ForceUpdateCanvases();
        if (_contentRt != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
        }
        if (carouselScrollRect != null)
        {
            carouselScrollRect.horizontalNormalizedPosition = 0f;
        }
    }

    private void UpdateCollapsedVisuals(int busyCount, int totalSlots, bool anyReady)
    {
        if (collapsedCountText != null)
        {
            collapsedCountText.text = $"{busyCount}/{totalSlots}";
        }

        if (collapsedReadyDot != null)
        {
            collapsedReadyDot.SetActive(anyReady);
        }

        if (collapsedStatusText != null)
        {
            collapsedStatusText.text = anyReady ? "PRONTA" : "SONDE";
            if (!UsesCustomLayout)
            {
                collapsedStatusText.color = anyReady
                    ? new Color(0.25f, 1f, 0.62f, 1f)
                    : new Color(0.55f, 0.92f, 1f, 0.95f);
            }
        }

        if (collapsedRingImage != null && !anyReady && !UsesCustomLayout)
        {
            collapsedRingImage.color = new Color(0f, 0.88f, 1f, 0.55f);
        }
    }

    private void OnCardClicked(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _cards.Count) return;
        HoloProbeCardUI card = _cards[slotIndex];
        if (card == null) return;

        if (card.IsBusy && card.ActiveDrone != null)
        {
            if (card.IsReady)
            {
                ClaimSlot(slotIndex);
            }
            else if (_mapController != null && card.ActiveDrone.targetData != null)
            {
                _mapController.FocusOnSector(card.ActiveDrone.targetData);
            }
            return;
        }

        _hintSlotIndex = slotIndex;
        _hintTimer = 1.6f;
        RefreshData(false);
    }

    private void OnOpenLogClicked(int slotIndex)
    {
        ClaimSlot(slotIndex);
    }

    private void ClaimSlot(int slotIndex)
    {
        if (DroneManager.Instance == null) return;

        DroneManager.ActiveDrone droneData = DroneManager.Instance.activeDrones.Find(d => d != null && d.slotIndex == slotIndex);
        if (droneData == null) return;

        if (ShipTerminalController.Instance != null)
        {
            ShipTerminalController.Instance.CloseTerminal();
        }

        DroneResultPopup popup = FindFirstObjectByType<DroneResultPopup>(FindObjectsInactive.Include);
        if (popup != null)
        {
            if (!DroneManager.Instance.PrepareDroneClaim(droneData, out DroneManager.DroneTripResult previewResult))
            {
                return;
            }

            popup.Show(previewResult, () =>
            {
                DroneManager.Instance.CommitDroneClaim(droneData);
                RefreshData(forceRebuild: false);
                if (_mapController != null) _mapController.RefreshFlightsImmediate();
            });
        }
        else
        {
            DroneManager.Instance.ClaimDrone(droneData, (result) =>
            {
                if (ShipTerminalController.Instance != null)
                {
                    string sectorName = droneData.targetData != null ? droneData.targetData.targetName : "Settore";
                    ShipTerminalController.Instance.ShowLog($"SONDA RIENTRATA DA {sectorName.ToUpper()}.", LogCategory.Logistics, true);
                }

                RefreshData(forceRebuild: false);
                if (_mapController != null) _mapController.RefreshFlightsImmediate();
            });
        }
    }

    // =========================================================================
    // FALLBACK PROCEDURALE (usato solo se nessun Prefab e' assegnato)
    // =========================================================================

    private void BuildProceduralCollapsedButton()
    {
        collapsedRoot = new GameObject("CollapsedProbeButton", typeof(RectTransform), typeof(Image), typeof(Button));
        collapsedRoot.transform.SetParent(transform, false);

        RectTransform rt = collapsedRoot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(DEFAULT_COLLAPSED_SIZE, DEFAULT_COLLAPSED_SIZE);

        Image bgImg = collapsedRoot.GetComponent<Image>();
        bgImg.sprite = _circleSprite;
        bgImg.color = new Color(0.04f, 0.12f, 0.22f, 0.94f);

        expandButton = collapsedRoot.GetComponent<Button>();

        GameObject ringGo = new GameObject("Ring", typeof(RectTransform), typeof(Image));
        ringGo.transform.SetParent(collapsedRoot.transform, false);
        RectTransform ringRt = ringGo.GetComponent<RectTransform>();
        ringRt.anchorMin = Vector2.zero;
        ringRt.anchorMax = Vector2.one;
        ringRt.offsetMin = new Vector2(-4f, -4f);
        ringRt.offsetMax = new Vector2(4f, 4f);
        collapsedRingImage = ringGo.GetComponent<Image>();
        collapsedRingImage.sprite = _circleSprite;
        collapsedRingImage.color = new Color(0f, 0.88f, 1f, 0.55f);
        collapsedRingImage.raycastTarget = false;
        ringGo.transform.SetAsFirstSibling();

        collapsedStatusText = CreateText("Title", collapsedRoot.transform, "SONDE", 14f, FontStyles.Bold, new Color(0.55f, 0.92f, 1f, 0.95f));
        RectTransform stRt = collapsedStatusText.rectTransform;
        stRt.anchorMin = new Vector2(0.08f, 0.50f);
        stRt.anchorMax = new Vector2(0.92f, 0.84f);
        stRt.offsetMin = Vector2.zero;
        stRt.offsetMax = Vector2.zero;
        collapsedStatusText.alignment = TextAlignmentOptions.Center;

        collapsedCountText = CreateText("Count", collapsedRoot.transform, "0/1", 22f, FontStyles.Bold, Color.white);
        RectTransform cntRt = collapsedCountText.rectTransform;
        cntRt.anchorMin = new Vector2(0.08f, 0.14f);
        cntRt.anchorMax = new Vector2(0.92f, 0.54f);
        cntRt.offsetMin = Vector2.zero;
        cntRt.offsetMax = Vector2.zero;
        collapsedCountText.alignment = TextAlignmentOptions.Center;

        collapsedReadyDot = new GameObject("ReadyDot", typeof(RectTransform), typeof(Image));
        collapsedReadyDot.transform.SetParent(collapsedRoot.transform, false);
        RectTransform dotRt = collapsedReadyDot.GetComponent<RectTransform>();
        dotRt.anchorMin = new Vector2(1f, 1f);
        dotRt.anchorMax = new Vector2(1f, 1f);
        dotRt.pivot = new Vector2(0.5f, 0.5f);
        dotRt.anchoredPosition = new Vector2(-10f, -10f);
        dotRt.sizeDelta = new Vector2(22f, 22f);
        Image dotImg = collapsedReadyDot.GetComponent<Image>();
        dotImg.sprite = _circleSprite;
        dotImg.color = new Color(0.15f, 1f, 0.55f, 1f);
        dotImg.raycastTarget = false;
        collapsedReadyDot.SetActive(false);
    }

    private void BuildProceduralExpandedCarousel()
    {
        expandedRoot = new GameObject("ExpandedProbeCarousel", typeof(RectTransform), typeof(Image), typeof(Outline));
        expandedRoot.transform.SetParent(transform, false);

        _expandedRt = expandedRoot.GetComponent<RectTransform>();
        _expandedRt.anchorMin = new Vector2(0.5f, 0f);
        _expandedRt.anchorMax = new Vector2(0.5f, 0f);
        _expandedRt.pivot = new Vector2(0.5f, 0f);
        _expandedRt.anchoredPosition = Vector2.zero;
        _expandedRt.sizeDelta = new Vector2(860f, DEFAULT_CAROUSEL_HEIGHT);
        mainPanel = _expandedRt;

        Image bg = expandedRoot.GetComponent<Image>();
        bg.sprite = _roundedSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.03f, 0.09f, 0.17f, 0.88f);

        Outline outline = expandedRoot.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0.85f, 1f, 0.42f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject scrollGo = new GameObject("CarouselScroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
        scrollGo.transform.SetParent(expandedRoot.transform, false);
        RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.offsetMin = new Vector2(14f, 8f);
        scrollRt.offsetMax = new Vector2(-56f, -8f);

        carouselScrollRect = scrollGo.GetComponent<ScrollRect>();
        carouselScrollRect.horizontal = true;
        carouselScrollRect.vertical = false;
        carouselScrollRect.movementType = ScrollRect.MovementType.Elastic;
        carouselScrollRect.elasticity = 0.12f;
        carouselScrollRect.inertia = true;
        carouselScrollRect.decelerationRate = 0.135f;

        GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollGo.transform, false);
        cardsContainer = contentGo.transform;
        _contentRt = contentGo.GetComponent<RectTransform>();
        _contentRt.anchorMin = new Vector2(0f, 0.5f);
        _contentRt.anchorMax = new Vector2(0f, 0.5f);
        _contentRt.pivot = new Vector2(0f, 0.5f);
        _contentRt.anchoredPosition = Vector2.zero;
        _contentRt.sizeDelta = new Vector2(0f, DEFAULT_CARD_SIZE);

        HorizontalLayoutGroup layout = contentGo.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = DEFAULT_CARD_SPACING;
        layout.padding = new RectOffset(6, 6, 0, 0);
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        carouselScrollRect.viewport = scrollRt;
        carouselScrollRect.content = _contentRt;

        GameObject closeBtnGo = new GameObject("BTN_CollapseDock", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        closeBtnGo.transform.SetParent(expandedRoot.transform, false);
        RectTransform cRt = closeBtnGo.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(1f, 0.5f);
        cRt.anchorMax = new Vector2(1f, 0.5f);
        cRt.pivot = new Vector2(1f, 0.5f);
        cRt.anchoredPosition = new Vector2(-8f, 0f);
        cRt.sizeDelta = new Vector2(42f, 42f);

        Image cImg = closeBtnGo.GetComponent<Image>();
        cImg.sprite = _circleSprite;
        cImg.color = new Color(0.06f, 0.18f, 0.30f, 0.96f);

        Outline cOutline = closeBtnGo.GetComponent<Outline>();
        cOutline.effectColor = new Color(0f, 0.85f, 1f, 0.55f);
        cOutline.effectDistance = new Vector2(1f, -1f);

        collapseButton = closeBtnGo.GetComponent<Button>();

        TextMeshProUGUI cTmp = CreateText("Label", closeBtnGo.transform, "▼", 18f, FontStyles.Bold, new Color(0f, 0.92f, 1f, 1f));
        cTmp.alignment = TextAlignmentOptions.Center;
        StretchFull(cTmp.rectTransform);
    }

    private HoloProbeCardUI CreateProceduralCard(int slotIndex)
    {
        ResolveFont();
        CreateSprites();

        GameObject cardGo = new GameObject($"ProbeCard_{slotIndex + 1:D2}", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
        cardGo.transform.SetParent(cardsContainer, false);

        RectTransform rt = cardGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(DEFAULT_CARD_SIZE, DEFAULT_CARD_SIZE);

        LayoutElement le = cardGo.GetComponent<LayoutElement>();
        le.preferredWidth = DEFAULT_CARD_SIZE;
        le.preferredHeight = DEFAULT_CARD_SIZE;
        le.minWidth = DEFAULT_CARD_SIZE;
        le.minHeight = DEFAULT_CARD_SIZE;

        Image bg = cardGo.GetComponent<Image>();
        bg.sprite = _roundedSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.06f, 0.15f, 0.26f, 0.95f);

        Outline outline = cardGo.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0.85f, 1f, 0.45f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        TextMeshProUGUI stateTxt = CreateText("StateText", cardGo.transform, "LIBERA", 12.5f, FontStyles.Bold, new Color(0.6f, 0.85f, 1f, 1f));
        RectTransform stateRt = stateTxt.rectTransform;
        stateRt.anchorMin = new Vector2(0.07f, 0.78f);
        stateRt.anchorMax = new Vector2(0.68f, 0.94f);
        stateRt.offsetMin = Vector2.zero;
        stateRt.offsetMax = Vector2.zero;
        stateTxt.alignment = TextAlignmentOptions.MidlineLeft;

        GameObject tierGo = new GameObject("TierBadge", typeof(RectTransform), typeof(Image));
        tierGo.transform.SetParent(cardGo.transform, false);
        RectTransform tierRt = tierGo.GetComponent<RectTransform>();
        tierRt.anchorMin = new Vector2(0.68f, 0.77f);
        tierRt.anchorMax = new Vector2(0.93f, 0.94f);
        tierRt.offsetMin = Vector2.zero;
        tierRt.offsetMax = Vector2.zero;
        Image tierBg = tierGo.GetComponent<Image>();
        tierBg.sprite = _roundedSprite;
        tierBg.type = Image.Type.Sliced;
        tierBg.color = new Color(0f, 0.45f, 0.65f, 0.85f);

        TextMeshProUGUI tierTxt = CreateText("TierText", tierGo.transform, "T1", 12f, FontStyles.Bold, Color.white);
        tierTxt.alignment = TextAlignmentOptions.Center;
        StretchFull(tierTxt.rectTransform);

        TextMeshProUGUI targetTxt = CreateText("TargetName", cardGo.transform, "BAIA 01", 17f, FontStyles.Bold, Color.white);
        RectTransform nameRt = targetTxt.rectTransform;
        nameRt.anchorMin = new Vector2(0.07f, 0.36f);
        nameRt.anchorMax = new Vector2(0.93f, 0.75f);
        nameRt.offsetMin = Vector2.zero;
        nameRt.offsetMax = Vector2.zero;
        targetTxt.alignment = TextAlignmentOptions.Center;
        targetTxt.enableAutoSizing = true;
        targetTxt.fontSizeMin = 12f;
        targetTxt.fontSizeMax = 18f;
        targetTxt.textWrappingMode = TextWrappingModes.Normal;
        targetTxt.overflowMode = TextOverflowModes.Ellipsis;

        GameObject flightFooter = new GameObject("FlightFooter", typeof(RectTransform));
        flightFooter.transform.SetParent(cardGo.transform, false);
        RectTransform ffRt = flightFooter.GetComponent<RectTransform>();
        ffRt.anchorMin = new Vector2(0.07f, 0.07f);
        ffRt.anchorMax = new Vector2(0.93f, 0.34f);
        ffRt.offsetMin = Vector2.zero;
        ffRt.offsetMax = Vector2.zero;

        GameObject barBgGo = new GameObject("ProgressBg", typeof(RectTransform), typeof(Image));
        barBgGo.transform.SetParent(flightFooter.transform, false);
        RectTransform barBgRt = barBgGo.GetComponent<RectTransform>();
        barBgRt.anchorMin = new Vector2(0f, 0.72f);
        barBgRt.anchorMax = new Vector2(1f, 0.94f);
        barBgRt.offsetMin = Vector2.zero;
        barBgRt.offsetMax = Vector2.zero;
        Image barBgImg = barBgGo.GetComponent<Image>();
        barBgImg.color = new Color(0.02f, 0.06f, 0.12f, 0.95f);

        GameObject barFillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        barFillGo.transform.SetParent(barBgGo.transform, false);
        StretchFull(barFillGo.GetComponent<RectTransform>());
        Image progressFill = barFillGo.GetComponent<Image>();
        progressFill.sprite = _roundedSprite;
        progressFill.type = Image.Type.Filled;
        progressFill.fillMethod = Image.FillMethod.Horizontal;
        progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        progressFill.color = new Color(0f, 0.90f, 1f, 1f);

        TextMeshProUGUI timerTxt = CreateText("TimerText", flightFooter.transform, "00:00", 16f, FontStyles.Bold, new Color(1f, 0.76f, 0.22f, 1f));
        RectTransform tmRt = timerTxt.rectTransform;
        tmRt.anchorMin = new Vector2(0f, 0f);
        tmRt.anchorMax = new Vector2(1f, 0.68f);
        tmRt.offsetMin = Vector2.zero;
        tmRt.offsetMax = Vector2.zero;
        timerTxt.alignment = TextAlignmentOptions.Center;

        GameObject readyFooter = new GameObject("ReadyFooter", typeof(RectTransform));
        readyFooter.transform.SetParent(cardGo.transform, false);
        RectTransform rfRt = readyFooter.GetComponent<RectTransform>();
        rfRt.anchorMin = new Vector2(0.07f, 0.07f);
        rfRt.anchorMax = new Vector2(0.93f, 0.34f);
        rfRt.offsetMin = Vector2.zero;
        rfRt.offsetMax = Vector2.zero;

        GameObject logBtnGo = new GameObject("BTN_OpenLog", typeof(RectTransform), typeof(Image), typeof(Button));
        logBtnGo.transform.SetParent(readyFooter.transform, false);
        StretchFull(logBtnGo.GetComponent<RectTransform>());
        Image logBg = logBtnGo.GetComponent<Image>();
        logBg.sprite = _roundedSprite;
        logBg.type = Image.Type.Sliced;
        logBg.color = new Color(0.10f, 0.75f, 0.42f, 1f);

        Button logBtn = logBtnGo.GetComponent<Button>();
        TextMeshProUGUI logBtnTxt = CreateText("Label", logBtnGo.transform, "APRI LOG", 14f, FontStyles.Bold, new Color(0.02f, 0.08f, 0.05f, 1f));
        logBtnTxt.alignment = TextAlignmentOptions.Center;
        StretchFull(logBtnTxt.rectTransform);

        GameObject freeFooter = new GameObject("FreeFooter", typeof(RectTransform));
        freeFooter.transform.SetParent(cardGo.transform, false);
        RectTransform frRt = freeFooter.GetComponent<RectTransform>();
        frRt.anchorMin = new Vector2(0.07f, 0.07f);
        frRt.anchorMax = new Vector2(0.93f, 0.34f);
        frRt.offsetMin = Vector2.zero;
        frRt.offsetMax = Vector2.zero;

        TextMeshProUGUI freeTxt = CreateText("Hint", freeFooter.transform, "Scegli settore", 12f, FontStyles.Normal, new Color(0.58f, 0.80f, 0.95f, 0.82f));
        freeTxt.alignment = TextAlignmentOptions.Center;
        StretchFull(freeTxt.rectTransform);

        HoloProbeCardUI card = cardGo.AddComponent<HoloProbeCardUI>();
        SetPrivateCardFields(card, cardGo.GetComponent<Button>(), bg, outline, stateTxt, tierGo, tierBg, tierTxt, targetTxt,
            flightFooter, progressFill, timerTxt, readyFooter, logBtn, logBtnTxt, freeFooter, freeTxt);
        return card;
    }

    private static void SetPrivateCardFields(
        HoloProbeCardUI card,
        Button cardBtn,
        Image bg,
        Outline outline,
        TextMeshProUGUI stateTxt,
        GameObject tierRoot,
        Image tierBg,
        TextMeshProUGUI tierTxt,
        TextMeshProUGUI targetTxt,
        GameObject flightGroup,
        Image progressFill,
        TextMeshProUGUI timerTxt,
        GameObject readyGroup,
        Button openLogBtn,
        TextMeshProUGUI openLogTxt,
        GameObject freeGroup,
        TextMeshProUGUI freeHintTxt)
    {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var t = typeof(HoloProbeCardUI);
        t.GetField("cardButton", flags)?.SetValue(card, cardBtn);
        t.GetField("cardBackground", flags)?.SetValue(card, bg);
        t.GetField("cardOutline", flags)?.SetValue(card, outline);
        t.GetField("stateText", flags)?.SetValue(card, stateTxt);
        t.GetField("tierBadgeRoot", flags)?.SetValue(card, tierRoot);
        t.GetField("tierBadgeBackground", flags)?.SetValue(card, tierBg);
        t.GetField("tierText", flags)?.SetValue(card, tierTxt);
        t.GetField("targetNameText", flags)?.SetValue(card, targetTxt);
        t.GetField("flightGroup", flags)?.SetValue(card, flightGroup);
        t.GetField("progressFillImage", flags)?.SetValue(card, progressFill);
        t.GetField("timerText", flags)?.SetValue(card, timerTxt);
        t.GetField("readyGroup", flags)?.SetValue(card, readyGroup);
        t.GetField("openLogButton", flags)?.SetValue(card, openLogBtn);
        t.GetField("openLogButtonText", flags)?.SetValue(card, openLogTxt);
        t.GetField("freeGroup", flags)?.SetValue(card, freeGroup);
        t.GetField("freeHintText", flags)?.SetValue(card, freeHintTxt);
    }

    private void ResolveFont()
    {
        if (_uiFont != null) return;

        if (_mapController != null && _mapController.customTierBarUI != null)
        {
            TextMeshProUGUI existingTmp = _mapController.customTierBarUI.GetComponentInChildren<TextMeshProUGUI>(true);
            if (existingTmp != null && existingTmp.font != null)
            {
                _uiFont = existingTmp.font;
                return;
            }
        }

        TextMeshProUGUI anyTmp = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        if (anyTmp != null && anyTmp.font != null)
        {
            _uiFont = anyTmp.font;
            return;
        }

        _uiFont = TMP_Settings.defaultFontAsset;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, FontStyles style, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (_uiFont != null) tmp.font = _uiFont;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Transform FindChildRecursive(Transform parent, string targetName)
    {
        if (parent == null) return null;
        if (parent.name == targetName) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChildRecursive(parent.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void CreateSprites()
    {
        if (_roundedSprite == null)
        {
            const int size = 32;
            const int radius = 8;
            Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        if (_circleSprite == null)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float center = size * 0.5f;
            float maxR = center - 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(center, center));
                    float alpha = Mathf.Clamp01(maxR - dist + 0.75f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
