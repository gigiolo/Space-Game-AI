// --- File: _Scripts\DraggableTheoryUI.cs ---
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(ArtifactSlotUI))]
public class DraggableTheoryUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IPointerDownHandler
{
    public PhysicalTheorySO theory;

    private ArtifactsMenuUI _menuManager;
    private GameObject _ghostIcon;
    private Canvas _mainCanvas;
    private ArtifactSlotUI _slotUI;
    private Color _originalIconColor = Color.white;
    private bool _dimmedSourceIcon;

    // --- GESTIONE SCROLL VS DRAG ---
    private ScrollRect _scrollRect;
    private bool _isScrolling;
    private bool _isMatrixSlot;
    private bool _isDraggingTheory;
    private float _pointerDownTime;
    private const float HOLD_TO_DRAG_TIME = 0.2f; // Tempo in secondi da attendere per "staccare" una carta dentro la ScrollView

    public bool IsDraggingTheory => _isDraggingTheory;

    public void Setup(PhysicalTheorySO t, ArtifactsMenuUI manager, Canvas canvas)
    {
        Setup(t, manager, canvas, isMatrixSlot: false);
    }

    public void Setup(PhysicalTheorySO t, ArtifactsMenuUI manager, Canvas canvas, bool isMatrixSlot)
    {
        theory = t;
        _menuManager = manager;
        _mainCanvas = canvas;
        _isMatrixSlot = isMatrixSlot;
        _slotUI = GetComponent<ArtifactSlotUI>();

        // Se siamo in Matrice non c'è ScrollRect: il drag può iniziare subito senza conflitto con lo scroll
        _scrollRect = _isMatrixSlot ? null : GetComponentInParent<ScrollRect>();
    }

    // Registra il momento in cui il dito tocca lo schermo
    public void OnPointerDown(PointerEventData eventData)
    {
        _pointerDownTime = Time.unscaledTime;
    }

    // GESTIONE TAP: Apre il popup dei dettagli (sia dall'Archivio che dalla Matrice Attiva)
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.dragging) return;
        if (theory == null || _menuManager == null || _isScrolling || _isDraggingTheory) return;

        _menuManager.OpenDetailsPopup(theory);
    }

    // GESTIONE TRASCINAMENTO
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (theory == null) return;

        if (!_isMatrixSlot && _scrollRect == null)
        {
            _scrollRect = GetComponentInParent<ScrollRect>();
        }

        // 1. CONTROLLO INTENZIONE DELL'UTENTE (solo dentro una ScrollRect)
        if (_scrollRect != null && Time.unscaledTime - _pointerDownTime < HOLD_TO_DRAG_TIME)
        {
            _isScrolling = true;
            _isDraggingTheory = false;
            _scrollRect.OnBeginDrag(eventData);
            return;
        }

        _isScrolling = false;

        // 2. VERIFICA SBLOCCO TEORIA
        if (DroneManager.Instance == null || !DroneManager.Instance.theoryDatabase.TryGetValue(theory.id, out var state))
            return;

        if (state.level == 0)
        {
            _menuManager?.NotifyLockedTheoryDragAttempt(theory);
            return;
        }

        if (_mainCanvas == null && _menuManager != null)
        {
            _mainCanvas = _menuManager.mainCanvas;
        }
        if (_mainCanvas == null) return;

        _isDraggingTheory = true;
        DimSourceIcon(true);
        _menuManager?.NotifyDragStarted(theory, _isMatrixSlot);

        // Crea un'icona "Fantasma" che vola sopra tutta la UI
        _ghostIcon = new GameObject("GhostIcon");
        _ghostIcon.transform.SetParent(_mainCanvas.transform, false);
        _ghostIcon.transform.SetAsLastSibling();

        Image img = _ghostIcon.AddComponent<Image>();
        img.sprite = theory.icon;
        img.preserveAspect = true;
        img.color = new Color(1f, 1f, 1f, 0.92f);
        img.raycastTarget = false; // FONDAMENTALE: Se è true blocca i drop!

        RectTransform rect = _ghostIcon.GetComponent<RectTransform>();
        rect.sizeDelta = GetComponent<RectTransform>().sizeDelta * 1.15f;

        UpdateGhostPosition(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_isScrolling)
        {
            if (_scrollRect != null) _scrollRect.OnDrag(eventData);
            return;
        }

        if (_ghostIcon != null) UpdateGhostPosition(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (_isScrolling)
        {
            if (_scrollRect != null) _scrollRect.OnEndDrag(eventData);
            _isScrolling = false;
            return;
        }

        FinishDragVisuals();
    }

    private void OnDisable()
    {
        FinishDragVisuals();
    }

    private void OnDestroy()
    {
        FinishDragVisuals();
    }

    private void FinishDragVisuals()
    {
        if (_ghostIcon != null)
        {
            Destroy(_ghostIcon);
            _ghostIcon = null;
        }

        DimSourceIcon(false);

        if (_isDraggingTheory)
        {
            _isDraggingTheory = false;
            _menuManager?.NotifyDragEnded();
        }
    }

    private void DimSourceIcon(bool dim)
    {
        if (_slotUI == null) _slotUI = GetComponent<ArtifactSlotUI>();
        if (_slotUI == null || _slotUI.artifactIcon == null) return;

        if (dim)
        {
            if (!_dimmedSourceIcon)
            {
                _originalIconColor = _slotUI.artifactIcon.color;
                _dimmedSourceIcon = true;
            }
            _slotUI.artifactIcon.color = new Color(_originalIconColor.r, _originalIconColor.g, _originalIconColor.b, _originalIconColor.a * 0.4f);
        }
        else if (_dimmedSourceIcon)
        {
            _slotUI.artifactIcon.color = _originalIconColor;
            _dimmedSourceIcon = false;
        }
    }

    private void UpdateGhostPosition(PointerEventData eventData)
    {
        if (_mainCanvas == null || _ghostIcon == null) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _mainCanvas.transform as RectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPoint);

        _ghostIcon.transform.localPosition = localPoint;
    }
}
