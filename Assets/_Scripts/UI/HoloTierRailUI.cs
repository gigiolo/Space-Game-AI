// --- File: _Scripts\UI\HoloTierRailUI.cs ---
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Indicatore verticale minimale per la navigazione tra i Tier in basso a destra (Opzione C - Ibrida).
/// - Fino a 10 Tier popolati: mostra tutti i pallini/tacche reali (1:1, tap diretto su ciascuno).
/// - Oltre 10 Tier (fino a 40+): finestra scorrevole da 7 tacche con dissolve ai bordi + filo scrollbar
///   di profondità globale sul bordo destro.
/// Supporta sia tap diretto sui pallini sia trascinamento verticale (scrub) su tutto il range.
/// </summary>
public class HoloTierRailUI : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public const int DIRECT_MODE_MAX_TIERS = 10;
    public const int WINDOW_MAX_SLOTS = 7;

    private const float STRIP_WIDTH = 58f;
    private const float DIRECT_SLOT_STEP = 28f;
    private const float DIRECT_MIN_HEIGHT = 120f;
    private const float DIRECT_MAX_HEIGHT = 290f;
    private const float WINDOW_RAIL_HEIGHT = 236f;
    private const float DRAG_THRESHOLD_PX = 10f;
    private const float DETAIL_HIDE_DELAY = 2.2f;
    private const float FEEDBACK_DURATION = 1.85f;

    private static readonly Color ColorActive = new Color(0.10f, 0.96f, 1.0f, 1.0f);
    private static readonly Color ColorUnlocked = new Color(0.26f, 0.80f, 0.95f, 0.62f);
    private static readonly Color ColorLocked = new Color(0.45f, 0.52f, 0.62f, 0.28f);
    private static readonly Color ColorBlocked = new Color(1.0f, 0.66f, 0.20f, 0.95f);
    private static readonly Color ColorTrackBg = new Color(0.22f, 0.72f, 0.88f, 0.16f);
    private static readonly Color ColorTrackUnlocked = new Color(0.22f, 0.84f, 0.98f, 0.36f);
    private static readonly Color ColorTrackThumb = new Color(0.12f, 0.96f, 1.0f, 0.95f);
    private static readonly Color ColorLabelBg = new Color(0.02f, 0.08f, 0.16f, 0.62f);
    private static readonly Color ColorLabelText = new Color(0.88f, 0.97f, 1.0f, 0.95f);

    private class PipSlot
    {
        public GameObject root;
        public RectTransform rt;
        public Image image;
        public int assignedTier = -1;
        public float currentY;
        public float targetY;
        public float currentW;
        public float targetW;
        public float currentH;
        public float targetH;
        public Color currentColor;
        public Color targetColor;
        public float currentAlpha;
        public float targetAlpha;
    }

    private RectTransform _rootRt;
    private CanvasGroup _canvasGroup;
    private RectTransform _dotsContainer;
    private RectTransform _trackRoot;
    private Image _trackBg;
    private RectTransform _trackUnlockedRt;
    private RectTransform _trackThumbRt;
    private RectTransform _labelRoot;
    private CanvasGroup _labelCg;
    private Image _labelBg;
    private Outline _labelOutline;
    private TextMeshProUGUI _labelText;

    private readonly List<PipSlot> _slots = new List<PipSlot>();
    private static Sprite _cachedPillSprite;

    // Stato e callback
    private int _currentTier = 1;
    private int _maxPopulatedTier = 1;
    private int _highestUnlockedTier = 1;
    private Func<int, bool> _canNavigateCheck;
    private Func<int, string> _scaleLabelProvider;
    private Action<int> _onTierSelected;
    private Action<int> _onTierBlocked;

    // Stato interazione
    private bool _isPointerDown;
    private bool _isScrubbing;
    private Vector2 _pointerDownScreenPos;
    private int _scrubPreviewTier = 1;
    private int _pointerDownPipTier = -1;

    // Stato visuale/temporizzatori
    private float _detailTimer;
    private float _feedbackTimer;
    private string _feedbackMessage;
    private int _feedbackTier = -1;
    private float _labelCurrentY;
    private float _labelTargetY;
    private float _thumbNormalized = 0f;
    private float _thumbTargetNormalized = 0f;
    private bool _isWindowedMode;
    private bool _initialized;
    private bool _hasLayoutSnapped;

    public RectTransform RectTransform => _rootRt;
    public CanvasGroup CanvasGroup => _canvasGroup;

    public void Initialize(
        Func<int, bool> canNavigateCheck,
        Func<int, string> scaleLabelProvider,
        Action<int> onTierSelected,
        Action<int> onTierBlocked)
    {
        _canNavigateCheck = canNavigateCheck;
        _scaleLabelProvider = scaleLabelProvider;
        _onTierSelected = onTierSelected;
        _onTierBlocked = onTierBlocked;

        if (!_initialized)
        {
            BuildHierarchy();
            _initialized = true;
        }
    }

    public void SetPositionBottomRight(float rightOffset, float bottomOffset)
    {
        if (_rootRt == null) _rootRt = GetComponent<RectTransform>();
        if (_rootRt == null) return;
        _rootRt.anchorMin = new Vector2(1f, 0f);
        _rootRt.anchorMax = new Vector2(1f, 0f);
        _rootRt.pivot = new Vector2(1f, 0f);
        _rootRt.anchoredPosition = new Vector2(-rightOffset, bottomOffset);
    }

    public void Refresh(int currentTier, int maxPopulatedTier, bool showDetailBriefly = false)
    {
        if (!_initialized) return;

        bool tierChanged = (_currentTier != currentTier);
        _currentTier = Mathf.Max(1, currentTier);
        _maxPopulatedTier = Mathf.Max(1, maxPopulatedTier);
        _highestUnlockedTier = ComputeHighestUnlockedTier();

        if (showDetailBriefly || tierChanged)
        {
            _detailTimer = DETAIL_HIDE_DELAY;
        }

        if (!_isScrubbing)
        {
            _scrubPreviewTier = Mathf.Clamp(_currentTier, 1, _maxPopulatedTier);
        }

        RecalculateTargets(snapImmediate: !_hasLayoutSnapped);
        _hasLayoutSnapped = true;
        UpdateLabelContent();
    }

    public void ShowBlockedFeedback(int attemptedTier, bool isMaxLimit)
    {
        if (!_initialized) return;
        _feedbackTier = attemptedTier;
        _feedbackMessage = isMaxLimit ? "LIMITE MAX" : $"T{attemptedTier} BLOCCATO";
        _feedbackTimer = FEEDBACK_DURATION;
        _detailTimer = FEEDBACK_DURATION;
        UpdateLabelContent();
    }

    public void ClearFeedback()
    {
        _feedbackTimer = 0f;
        _feedbackMessage = null;
        _feedbackTier = -1;
        if (_initialized) UpdateLabelContent();
    }

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
        if (!visible)
        {
            _isPointerDown = false;
            _isScrubbing = false;
            _pointerDownPipTier = -1;
        }
    }

    public void SetAlpha(float alpha, bool interactable)
    {
        if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null) return;
        _canvasGroup.alpha = alpha;
        _canvasGroup.blocksRaycasts = interactable;
        _canvasGroup.interactable = interactable;
    }

    private void BuildHierarchy()
    {
        _rootRt = GetComponent<RectTransform>();
        if (_rootRt == null) _rootRt = gameObject.AddComponent<RectTransform>();
        _rootRt.anchorMin = new Vector2(1f, 0f);
        _rootRt.anchorMax = new Vector2(1f, 0f);
        _rootRt.pivot = new Vector2(1f, 0f);
        _rootRt.sizeDelta = new Vector2(STRIP_WIDTH, DIRECT_MIN_HEIGHT);

        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();

        // Hitbox trasparente solo lungo la stretta fascia verticale destra
        Image hitImg = GetComponent<Image>();
        if (hitImg == null) hitImg = gameObject.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        hitImg.raycastTarget = true;

        Sprite pillSprite = GetOrCreatePillSprite();
        TMP_FontAsset sharedFont = ResolveSharedFont();

        // Contenitore delle tacche/pallini
        GameObject dotsGo = new GameObject("DotsContainer", typeof(RectTransform));
        dotsGo.transform.SetParent(transform, false);
        _dotsContainer = dotsGo.GetComponent<RectTransform>();
        _dotsContainer.anchorMin = new Vector2(1f, 0f);
        _dotsContainer.anchorMax = new Vector2(1f, 1f);
        _dotsContainer.pivot = new Vector2(1f, 0.5f);
        _dotsContainer.offsetMin = new Vector2(-42f, 10f);
        _dotsContainer.offsetMax = new Vector2(-14f, -10f);

        int poolSize = DIRECT_MODE_MAX_TIERS;
        _slots.Clear();
        for (int i = 0; i < poolSize; i++)
        {
            GameObject slotGo = new GameObject($"TierPip_{i + 1}", typeof(RectTransform), typeof(Image));
            slotGo.transform.SetParent(_dotsContainer, false);
            RectTransform rt = slotGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(8f, 4f);

            Image img = slotGo.GetComponent<Image>();
            img.sprite = pillSprite;
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            img.color = ColorUnlocked;

            PipSlot slot = new PipSlot
            {
                root = slotGo,
                rt = rt,
                image = img,
                currentColor = ColorUnlocked,
                targetColor = ColorUnlocked,
                currentW = 8f,
                targetW = 8f,
                currentH = 4f,
                targetH = 4f
            };
            slotGo.SetActive(false);
            _slots.Add(slot);
        }

        // Filo di profondità globale sul bordo destro (visibile solo in modalità finestra > 10 Tier)
        GameObject trackGo = new GameObject("DepthTrack", typeof(RectTransform), typeof(Image));
        trackGo.transform.SetParent(transform, false);
        _trackRoot = trackGo.GetComponent<RectTransform>();
        _trackRoot.anchorMin = new Vector2(1f, 0f);
        _trackRoot.anchorMax = new Vector2(1f, 1f);
        _trackRoot.pivot = new Vector2(1f, 0.5f);
        _trackRoot.offsetMin = new Vector2(-6f, 14f);
        _trackRoot.offsetMax = new Vector2(-3.5f, -14f);

        _trackBg = trackGo.GetComponent<Image>();
        _trackBg.color = ColorTrackBg;
        _trackBg.raycastTarget = false;

        GameObject unlockedGo = new GameObject("UnlockedRange", typeof(RectTransform), typeof(Image));
        unlockedGo.transform.SetParent(_trackRoot, false);
        _trackUnlockedRt = unlockedGo.GetComponent<RectTransform>();
        _trackUnlockedRt.anchorMin = new Vector2(0f, 0f);
        _trackUnlockedRt.anchorMax = new Vector2(1f, 0f);
        _trackUnlockedRt.offsetMin = Vector2.zero;
        _trackUnlockedRt.offsetMax = Vector2.zero;
        Image unlockedImg = unlockedGo.GetComponent<Image>();
        unlockedImg.color = ColorTrackUnlocked;
        unlockedImg.raycastTarget = false;

        GameObject thumbGo = new GameObject("DepthThumb", typeof(RectTransform), typeof(Image));
        thumbGo.transform.SetParent(_trackRoot, false);
        _trackThumbRt = thumbGo.GetComponent<RectTransform>();
        _trackThumbRt.anchorMin = new Vector2(0.5f, 0f);
        _trackThumbRt.anchorMax = new Vector2(0.5f, 0f);
        _trackThumbRt.pivot = new Vector2(0.5f, 0.5f);
        _trackThumbRt.sizeDelta = new Vector2(3.5f, 16f);
        Image thumbImg = thumbGo.GetComponent<Image>();
        thumbImg.sprite = pillSprite;
        thumbImg.type = Image.Type.Sliced;
        thumbImg.color = ColorTrackThumb;
        thumbImg.raycastTarget = false;

        trackGo.SetActive(false);

        // Micro-etichetta flottante a sinistra del pallino attivo (non intercetta mai i tocchi)
        GameObject labelGo = new GameObject("FloatingTierLabel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Outline));
        labelGo.transform.SetParent(transform, false);
        _labelRoot = labelGo.GetComponent<RectTransform>();
        _labelRoot.anchorMin = new Vector2(1f, 0.5f);
        _labelRoot.anchorMax = new Vector2(1f, 0.5f);
        _labelRoot.pivot = new Vector2(1f, 0.5f);
        _labelRoot.anchoredPosition = new Vector2(-48f, 0f);
        _labelRoot.sizeDelta = new Vector2(66f, 24f);

        _labelCg = labelGo.GetComponent<CanvasGroup>();
        _labelCg.blocksRaycasts = false;
        _labelCg.interactable = false;
        _labelCg.alpha = 0.82f;

        _labelBg = labelGo.GetComponent<Image>();
        _labelBg.sprite = pillSprite;
        _labelBg.type = Image.Type.Sliced;
        _labelBg.color = ColorLabelBg;
        _labelBg.raycastTarget = false;

        _labelOutline = labelGo.GetComponent<Outline>();
        _labelOutline.effectColor = new Color(0.10f, 0.85f, 1.0f, 0.28f);
        _labelOutline.effectDistance = new Vector2(1f, -1f);

        GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(_labelRoot, false);
        RectTransform txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(8f, 0f);
        txtRt.offsetMax = new Vector2(-8f, 0f);

        _labelText = txtGo.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) _labelText.font = sharedFont;
        _labelText.text = "T1";
        _labelText.fontSize = 11.5f;
        _labelText.fontStyle = FontStyles.Bold;
        _labelText.alignment = TextAlignmentOptions.Center;
        _labelText.color = ColorLabelText;
        _labelText.textWrappingMode = TextWrappingModes.NoWrap;
        _labelText.overflowMode = TextOverflowModes.Overflow;
        _labelText.raycastTarget = false;
    }

    private void Update()
    {
        if (!_initialized) return;
        float dt = Time.unscaledDeltaTime;

        if (_detailTimer > 0f && !_isScrubbing)
        {
            _detailTimer -= dt;
            if (_detailTimer <= 0f)
            {
                _detailTimer = 0f;
                UpdateLabelContent();
            }
        }

        if (_feedbackTimer > 0f)
        {
            _feedbackTimer -= dt;
            if (_feedbackTimer <= 0f)
            {
                _feedbackTimer = 0f;
                _feedbackMessage = null;
                _feedbackTier = -1;
                RecalculateTargets(snapImmediate: false);
                UpdateLabelContent();
            }
        }

        float lerpRate = 1f - Mathf.Exp(-14f * dt);

        // Anima morbida posizione, dimensione e colore di ogni tacca/pallino
        for (int i = 0; i < _slots.Count; i++)
        {
            PipSlot slot = _slots[i];
            if (!slot.root.activeSelf) continue;

            slot.currentY = Mathf.Lerp(slot.currentY, slot.targetY, lerpRate);
            slot.currentW = Mathf.Lerp(slot.currentW, slot.targetW, lerpRate);
            slot.currentH = Mathf.Lerp(slot.currentH, slot.targetH, lerpRate);
            slot.currentAlpha = Mathf.Lerp(slot.currentAlpha, slot.targetAlpha, lerpRate);
            slot.currentColor = Color.Lerp(slot.currentColor, slot.targetColor, lerpRate);

            slot.rt.anchoredPosition = new Vector2(0f, slot.currentY);
            slot.rt.sizeDelta = new Vector2(slot.currentW, slot.currentH);
            Color c = slot.currentColor;
            c.a *= slot.currentAlpha;
            slot.image.color = c;
        }

        // Anima il cursore sulla track di profondità (modalità finestra > 10 Tier)
        if (_isWindowedMode && _trackRoot != null && _trackRoot.gameObject.activeSelf && _trackThumbRt != null)
        {
            _thumbNormalized = Mathf.Lerp(_thumbNormalized, _thumbTargetNormalized, lerpRate);
            float trackHeight = _trackRoot.rect.height;
            float thumbY = Mathf.Clamp(_thumbNormalized, 0f, 1f) * trackHeight;
            _trackThumbRt.anchoredPosition = new Vector2(0f, thumbY);
        }

        // Anima la micro-etichetta flottante vicino al pallino attivo
        if (_labelRoot != null)
        {
            _labelCurrentY = Mathf.Lerp(_labelCurrentY, _labelTargetY, lerpRate);
            _labelRoot.anchoredPosition = new Vector2(-48f, _labelCurrentY);

            float targetAlpha = (_isScrubbing || _detailTimer > 0f || _feedbackTimer > 0f) ? 1f : 0.72f;
            _labelCg.alpha = Mathf.Lerp(_labelCg.alpha, targetAlpha, lerpRate);

            if (_feedbackTimer > 0f)
            {
                float pulse = Mathf.Clamp01(_feedbackTimer / 0.35f);
                _labelOutline.effectColor = Color.Lerp(new Color(0.10f, 0.85f, 1.0f, 0.28f), ColorBlocked, pulse);
                _labelText.color = Color.Lerp(ColorLabelText, ColorBlocked, pulse);
            }
            else
            {
                _labelOutline.effectColor = Color.Lerp(_labelOutline.effectColor, new Color(0.10f, 0.85f, 1.0f, 0.28f), lerpRate);
                _labelText.color = Color.Lerp(_labelText.color, ColorLabelText, lerpRate);
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!_initialized || _maxPopulatedTier <= 0) return;
        _isPointerDown = true;
        _isScrubbing = false;
        _pointerDownScreenPos = eventData.position;
        _pointerDownPipTier = FindNearestVisibleTier(eventData.position, eventData.pressEventCamera);
        _detailTimer = DETAIL_HIDE_DELAY;
        UpdateLabelContent();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_initialized || !_isPointerDown || _maxPopulatedTier <= 1) return;

        if (!_isScrubbing)
        {
            if (Mathf.Abs(eventData.position.y - _pointerDownScreenPos.y) >= DRAG_THRESHOLD_PX)
            {
                _isScrubbing = true;
            }
            else
            {
                return;
            }
        }

        int mappedTier = MapScreenYToTier(eventData.position, eventData.pressEventCamera);
        if (mappedTier != _scrubPreviewTier)
        {
            _scrubPreviewTier = mappedTier;
            _detailTimer = DETAIL_HIDE_DELAY;
            RecalculateTargets(snapImmediate: false);
            UpdateLabelContent();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!_initialized || !_isPointerDown) return;

        bool wasScrubbing = _isScrubbing;
        int targetTier = wasScrubbing
            ? _scrubPreviewTier
            : (_pointerDownPipTier > 0 ? _pointerDownPipTier : FindNearestVisibleTier(eventData.position, eventData.pressEventCamera));

        _isPointerDown = false;
        _isScrubbing = false;
        _pointerDownPipTier = -1;

        if (targetTier > 0)
        {
            CommitTierSelection(targetTier);
        }
        else
        {
            _scrubPreviewTier = _currentTier;
            RecalculateTargets(snapImmediate: false);
            UpdateLabelContent();
        }
    }

    private void CommitTierSelection(int targetTier)
    {
        targetTier = Mathf.Clamp(targetTier, 1, _maxPopulatedTier);
        bool canGo = CanNavigateTo(targetTier);
        if (canGo)
        {
            _scrubPreviewTier = targetTier;
            _detailTimer = DETAIL_HIDE_DELAY;
            if (targetTier != _currentTier)
            {
                _onTierSelected?.Invoke(targetTier);
            }
        }
        else
        {
            _scrubPreviewTier = _currentTier;
            _onTierBlocked?.Invoke(targetTier);
        }

        RecalculateTargets(snapImmediate: false);
        UpdateLabelContent();
    }

    private void RecalculateTargets(bool snapImmediate)
    {
        int focusTier = _isScrubbing
            ? Mathf.Clamp(_scrubPreviewTier, 1, _maxPopulatedTier)
            : Mathf.Clamp(_currentTier, 1, _maxPopulatedTier);

        _isWindowedMode = (_maxPopulatedTier > DIRECT_MODE_MAX_TIERS);

        if (!_isWindowedMode)
        {
            int count = Mathf.Clamp(_maxPopulatedTier, 1, DIRECT_MODE_MAX_TIERS);
            float railH = Mathf.Clamp(count * DIRECT_SLOT_STEP + 24f, DIRECT_MIN_HEIGHT, DIRECT_MAX_HEIGHT);
            _rootRt.sizeDelta = new Vector2(STRIP_WIDTH, railH);
            if (_trackRoot != null) _trackRoot.gameObject.SetActive(false);

            float usableH = Mathf.Max(20f, railH - 36f);
            float step = count > 1 ? usableH / (count - 1) : 0f;
            float startY = count > 1 ? -usableH * 0.5f : 0f;

            for (int i = 0; i < _slots.Count; i++)
            {
                PipSlot slot = _slots[i];
                if (i >= count)
                {
                    slot.assignedTier = -1;
                    slot.root.SetActive(false);
                    continue;
                }

                // Basso = Tier 1 (vicino al pianeta), Alto = Tier più profondo (stile altimetro)
                int tier = i + 1;
                slot.assignedTier = tier;
                slot.root.SetActive(true);

                float y = startY + i * step;
                bool isFocus = (tier == focusTier);
                bool isCurrent = (tier == _currentTier);
                bool unlocked = CanNavigateTo(tier);
                bool isBlockedFlash = (_feedbackTimer > 0f && tier == _feedbackTier);

                slot.targetY = y;
                slot.targetAlpha = 1f;

                if (isFocus)
                {
                    slot.targetW = 24f;
                    slot.targetH = 5f;
                    slot.targetColor = (!unlocked && _isScrubbing) ? ColorBlocked : ColorActive;
                    _labelTargetY = y;
                }
                else if (isBlockedFlash)
                {
                    slot.targetW = 16f;
                    slot.targetH = 4.5f;
                    slot.targetColor = ColorBlocked;
                }
                else if (isCurrent && _isScrubbing)
                {
                    slot.targetW = 15f;
                    slot.targetH = 4f;
                    slot.targetColor = ColorUnlocked;
                }
                else if (unlocked)
                {
                    slot.targetW = 11f;
                    slot.targetH = 3.5f;
                    slot.targetColor = ColorUnlocked;
                }
                else
                {
                    slot.targetW = 7f;
                    slot.targetH = 3f;
                    slot.targetColor = ColorLocked;
                }

                if (snapImmediate) ApplySlotImmediate(slot);
            }
        }
        else
        {
            // Modalità finestra scorrevole (30-40+ Tier supportati con ingombro costante)
            _rootRt.sizeDelta = new Vector2(STRIP_WIDTH, WINDOW_RAIL_HEIGHT);
            if (_trackRoot != null) _trackRoot.gameObject.SetActive(true);

            int visibleCount = Mathf.Min(WINDOW_MAX_SLOTS, _maxPopulatedTier);
            int halfWindow = visibleCount / 2;
            int winStart = Mathf.Clamp(focusTier - halfWindow, 1, _maxPopulatedTier - visibleCount + 1);
            int winEnd = winStart + visibleCount - 1;

            float usableH = WINDOW_RAIL_HEIGHT - 44f;
            float step = visibleCount > 1 ? usableH / (visibleCount - 1) : 0f;
            float startY = -usableH * 0.5f;

            for (int i = 0; i < _slots.Count; i++)
            {
                PipSlot slot = _slots[i];
                if (i >= visibleCount)
                {
                    slot.assignedTier = -1;
                    slot.root.SetActive(false);
                    continue;
                }

                int tier = winStart + i;
                slot.assignedTier = tier;
                slot.root.SetActive(true);

                float y = startY + i * step;
                int dist = Mathf.Abs(tier - focusTier);
                bool isFocus = (tier == focusTier);
                bool unlocked = CanNavigateTo(tier);
                bool isBlockedFlash = (_feedbackTimer > 0f && tier == _feedbackTier);
                bool hasMoreBelow = (i == 0 && winStart > 1);
                bool hasMoreAbove = (i == visibleCount - 1 && winEnd < _maxPopulatedTier);

                slot.targetY = y;

                if (isFocus)
                {
                    slot.targetW = 24f;
                    slot.targetH = 5f;
                    slot.targetAlpha = 1f;
                    slot.targetColor = (!unlocked && _isScrubbing) ? ColorBlocked : ColorActive;
                    _labelTargetY = y;
                }
                else if (isBlockedFlash)
                {
                    slot.targetW = 16f;
                    slot.targetH = 4.5f;
                    slot.targetAlpha = 1f;
                    slot.targetColor = ColorBlocked;
                }
                else
                {
                    float edgeFade = (hasMoreBelow || hasMoreAbove) ? 0.52f : (dist >= 3 ? 0.65f : (dist == 2 ? 0.80f : 1f));
                    slot.targetAlpha = edgeFade;
                    if (unlocked)
                    {
                        slot.targetW = (dist == 1) ? 12f : (dist == 2 ? 8.5f : 5.5f);
                        slot.targetH = (dist == 1) ? 4f : (dist == 2 ? 3.5f : 2.8f);
                        slot.targetColor = ColorUnlocked;
                    }
                    else
                    {
                        slot.targetW = (dist == 1) ? 8f : (dist == 2 ? 6f : 4.5f);
                        slot.targetH = 2.8f;
                        slot.targetColor = ColorLocked;
                    }
                }

                if (snapImmediate) ApplySlotImmediate(slot);
            }

            // Aggiorna la track verticale di profondità globale
            float denom = Mathf.Max(1, _maxPopulatedTier - 1);
            _thumbTargetNormalized = Mathf.Clamp01((focusTier - 1) / denom);
            float unlockedFrac = Mathf.Clamp01((_highestUnlockedTier - 1) / denom);
            if (_trackUnlockedRt != null)
            {
                _trackUnlockedRt.anchorMin = new Vector2(0f, 0f);
                _trackUnlockedRt.anchorMax = new Vector2(1f, Mathf.Max(0.02f, unlockedFrac));
                _trackUnlockedRt.offsetMin = Vector2.zero;
                _trackUnlockedRt.offsetMax = Vector2.zero;
            }
            if (snapImmediate)
            {
                _thumbNormalized = _thumbTargetNormalized;
            }
        }

        if (snapImmediate && _labelRoot != null)
        {
            _labelCurrentY = _labelTargetY;
            _labelRoot.anchoredPosition = new Vector2(-48f, _labelCurrentY);
        }
    }

    private void ApplySlotImmediate(PipSlot slot)
    {
        slot.currentY = slot.targetY;
        slot.currentW = slot.targetW;
        slot.currentH = slot.targetH;
        slot.currentAlpha = slot.targetAlpha;
        slot.currentColor = slot.targetColor;
        slot.rt.anchoredPosition = new Vector2(0f, slot.currentY);
        slot.rt.sizeDelta = new Vector2(slot.currentW, slot.currentH);
        Color c = slot.currentColor;
        c.a *= slot.currentAlpha;
        slot.image.color = c;
    }

    private void UpdateLabelContent()
    {
        if (_labelText == null || _labelRoot == null) return;

        string text;
        bool showWide;
        if (_feedbackTimer > 0f && !string.IsNullOrEmpty(_feedbackMessage))
        {
            text = _feedbackMessage;
            showWide = true;
        }
        else
        {
            int shownTier = _isScrubbing ? _scrubPreviewTier : _currentTier;
            bool expanded = (_isScrubbing || _detailTimer > 0f);
            string baseTag = _isWindowedMode ? $"T{shownTier}/{_maxPopulatedTier}" : $"T{shownTier}";

            if (_isScrubbing && !CanNavigateTo(shownTier))
            {
                text = $"{baseTag} BLOCCATO";
                showWide = true;
            }
            else if (expanded)
            {
                string scale = _scaleLabelProvider != null ? _scaleLabelProvider(shownTier) : null;
                text = !string.IsNullOrEmpty(scale) ? $"{baseTag}  ·  {scale}" : baseTag;
                showWide = !string.IsNullOrEmpty(scale);
            }
            else
            {
                text = baseTag;
                showWide = false;
            }
        }

        _labelText.text = text;
        float preferredW = _labelText.GetPreferredValues(text).x + 18f;
        float minW = showWide ? 72f : (_isWindowedMode ? 54f : 38f);
        _labelRoot.sizeDelta = new Vector2(Mathf.Clamp(preferredW, minW, 190f), 24f);
    }

    private int FindNearestVisibleTier(Vector2 screenPos, Camera eventCamera)
    {
        if (_dotsContainer == null) return -1;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_dotsContainer, screenPos, eventCamera, out Vector2 localPt))
        {
            return -1;
        }

        int bestTier = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < _slots.Count; i++)
        {
            PipSlot slot = _slots[i];
            if (!slot.root.activeSelf || slot.assignedTier <= 0) continue;
            float dist = Mathf.Abs(localPt.y - slot.targetY);
            if (dist < bestDist)
            {
                bestDist = dist;
                bestTier = slot.assignedTier;
            }
        }
        return bestTier;
    }

    private int MapScreenYToTier(Vector2 screenPos, Camera eventCamera)
    {
        if (_dotsContainer == null || _maxPopulatedTier <= 1) return 1;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_dotsContainer, screenPos, eventCamera, out Vector2 localPt))
        {
            return _currentTier;
        }

        Rect rect = _dotsContainer.rect;
        float t = Mathf.InverseLerp(rect.yMin + 10f, rect.yMax - 10f, localPt.y);
        int tier = Mathf.RoundToInt(Mathf.Lerp(1f, _maxPopulatedTier, t));
        return Mathf.Clamp(tier, 1, _maxPopulatedTier);
    }

    private bool CanNavigateTo(int tier)
    {
        if (_canNavigateCheck == null) return tier >= 1 && tier <= _maxPopulatedTier;
        return _canNavigateCheck(tier);
    }

    private int ComputeHighestUnlockedTier()
    {
        int highest = 1;
        for (int t = 1; t <= _maxPopulatedTier; t++)
        {
            if (CanNavigateTo(t)) highest = t;
            else if (t > 1) break;
        }
        return highest;
    }

    private static TMP_FontAsset ResolveSharedFont()
    {
        TextMeshProUGUI anyTmp = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        if (anyTmp != null && anyTmp.font != null) return anyTmp.font;
        return TMP_Settings.defaultFontAsset;
    }

    private static Sprite GetOrCreatePillSprite()
    {
        if (_cachedPillSprite != null) return _cachedPillSprite;

        int size = 16;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        float radius = size * 0.5f - 0.5f;
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float alpha = Mathf.Clamp01(radius + 0.5f - dist);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        _cachedPillSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(7f, 7f, 7f, 7f));
        return _cachedPillSprite;
    }
}
