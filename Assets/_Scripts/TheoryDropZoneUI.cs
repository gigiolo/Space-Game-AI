// --- File: _Scripts\TheoryDropZoneUI.cs ---
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TheoryDropZoneUI : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Tooltip("L'indice di questo slot (0..4)")]
    public int slotIndex;
    public ArtifactsMenuUI menuManager;

    private Image _slotBackground;
    private Color _baseBackgroundColor = new Color(0.27f, 0.27f, 0.27f, 1f);
    private bool _hasCachedBaseColor = false;

    private GameObject _runtimeOverlayRoot;
    private TextMeshProUGUI _runtimePromptText;
    private Image _runtimeHighlightFrame;

    private bool _isSlotActive = true;
    private bool _isOccupied = false;
    private string _occupiedTheoryId = null;
    private bool _isDragActive = false;
    private bool _isPointerOver = false;
    private bool _isSameSlotDrag = false;
    private bool _isAlreadyEquippedElsewhere = false;

    private static readonly Color EmptyNormalTextColor = new Color(0.65f, 0.78f, 0.90f, 0.85f);
    private static readonly Color CyanHighlightColor = new Color(0.15f, 0.85f, 1.0f, 0.35f);
    private static readonly Color AmberReplaceColor = new Color(1.0f, 0.72f, 0.15f, 0.35f);
    private static readonly Color SameSlotTintColor = new Color(0.55f, 0.55f, 0.55f, 0.25f);

    private void Awake()
    {
        CacheBaseBackground();
    }

    private void CacheBaseBackground()
    {
        if (_hasCachedBaseColor) return;
        _slotBackground = GetComponent<Image>();
        if (_slotBackground != null)
        {
            _baseBackgroundColor = _slotBackground.color;
            _hasCachedBaseColor = true;
        }
    }

    /// <summary>
    /// Aggiorna lo stato visivo dello slot della Matrice (vuoto vs occupato) senza modificare il layout del prefab.
    /// </summary>
    public void SetSlotVisualState(bool isActive, bool isOccupied, string occupiedTheoryId, TMP_FontAsset font)
    {
        CacheBaseBackground();
        _isSlotActive = isActive;
        _isOccupied = isOccupied;
        _occupiedTheoryId = occupiedTheoryId;

        if (!_isDragActive)
        {
            _isPointerOver = false;
            RestoreBaseColor();
        }

        EnsureRuntimeOverlay(font);
        if (_runtimeOverlayRoot == null) return;

        // Lo slot vuoto mostra sempre il placeholder discreto; durante il drag l'overlay guida l'azione
        RefreshOverlayVisuals();
    }

    /// <summary>
    /// Attiva o disattiva l'evidenziazione durante un drag in corso.
    /// </summary>
    public void SetDragHighlight(bool isDragActive, PhysicalTheorySO draggedTheory, bool isFromMatrix)
    {
        CacheBaseBackground();
        _isDragActive = isDragActive;

        if (!isDragActive || draggedTheory == null || !_isSlotActive)
        {
            _isPointerOver = false;
            _isSameSlotDrag = false;
            _isAlreadyEquippedElsewhere = false;
            RestoreBaseColor();
            RefreshOverlayVisuals();
            return;
        }

        _isSameSlotDrag = _isOccupied && _occupiedTheoryId == draggedTheory.id;
        _isAlreadyEquippedElsewhere = !isFromMatrix
            && DroneManager.Instance != null
            && DroneManager.Instance.activeTheoryIDs != null
            && DroneManager.Instance.activeTheoryIDs.Contains(draggedTheory.id);

        ApplyDragColor(hovered: _isPointerOver);
        RefreshOverlayVisuals();
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (eventData == null || eventData.pointerDrag == null || menuManager == null) return;

        DraggableTheoryUI draggedTheory = eventData.pointerDrag.GetComponent<DraggableTheoryUI>();
        if (draggedTheory != null && draggedTheory.theory != null && draggedTheory.IsDraggingTheory)
        {
            menuManager.TryEquipTheory(draggedTheory.theory, slotIndex);
            menuManager.NotifyDragEnded();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!_isDragActive || !_isSlotActive) return;
        _isPointerOver = true;
        ApplyDragColor(hovered: true);
        RefreshOverlayVisuals();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!_isDragActive) return;
        _isPointerOver = false;
        ApplyDragColor(hovered: false);
        RefreshOverlayVisuals();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.dragging) return;
        if (!_isSlotActive || _isOccupied) return;

        if (menuManager != null)
        {
            menuManager.OnEmptyMatrixSlotClicked(slotIndex);
        }
    }

    private void ApplyDragColor(bool hovered)
    {
        if (_slotBackground == null) return;

        Color accent;
        if (_isSameSlotDrag)
        {
            accent = SameSlotTintColor;
        }
        else if (_isOccupied)
        {
            accent = AmberReplaceColor;
        }
        else
        {
            accent = CyanHighlightColor;
        }

        float blend = hovered ? 0.65f : 0.35f;
        _slotBackground.color = Color.Lerp(_baseBackgroundColor, new Color(accent.r, accent.g, accent.b, _baseBackgroundColor.a), blend);
    }

    private void RestoreBaseColor()
    {
        if (_slotBackground != null && _hasCachedBaseColor)
        {
            _slotBackground.color = _baseBackgroundColor;
        }
    }

    private void EnsureRuntimeOverlay(TMP_FontAsset font)
    {
        if (_runtimeOverlayRoot == null)
        {
            Transform existing = transform.Find("RuntimeMatrixOverlay");
            if (existing != null)
            {
                _runtimeOverlayRoot = existing.gameObject;
                _runtimeHighlightFrame = _runtimeOverlayRoot.GetComponent<Image>();
                _runtimePromptText = _runtimeOverlayRoot.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }

        if (_runtimeOverlayRoot == null)
        {
            _runtimeOverlayRoot = new GameObject("RuntimeMatrixOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _runtimeOverlayRoot.transform.SetParent(transform, false);
            _runtimeOverlayRoot.transform.localScale = Vector3.one;

            RectTransform rt = _runtimeOverlayRoot.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _runtimeHighlightFrame = _runtimeOverlayRoot.GetComponent<Image>();
            _runtimeHighlightFrame.color = Color.clear;
            _runtimeHighlightFrame.raycastTarget = false;

            GameObject textGo = new GameObject("PromptText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(_runtimeOverlayRoot.transform, false);
            textGo.transform.localScale = Vector3.one;

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(8f, 8f);
            textRt.offsetMax = new Vector2(-8f, -8f);

            _runtimePromptText = textGo.GetComponent<TextMeshProUGUI>();
            _runtimePromptText.alignment = TextAlignmentOptions.Center;
            _runtimePromptText.textWrappingMode = TextWrappingModes.Normal;
            _runtimePromptText.raycastTarget = false;
        }

        if (_runtimePromptText != null && font != null && _runtimePromptText.font != font)
        {
            _runtimePromptText.font = font;
        }

        // Mantieni sempre l'overlay sopra eventuali figli creati nello slot per mostrare il feedback di drop
        _runtimeOverlayRoot.transform.SetAsLastSibling();
    }

    private void RefreshOverlayVisuals()
    {
        if (_runtimeOverlayRoot == null) return;

        if (!_isSlotActive)
        {
            _runtimeOverlayRoot.SetActive(false);
            return;
        }

        if (_isDragActive)
        {
            _runtimeOverlayRoot.SetActive(true);

            if (_runtimeHighlightFrame != null)
            {
                Color frameColor = _isSameSlotDrag
                    ? new Color(0.7f, 0.7f, 0.7f, _isPointerOver ? 0.22f : 0.10f)
                    : (_isOccupied
                        ? new Color(1f, 0.75f, 0.2f, _isPointerOver ? 0.36f : 0.16f)
                        : new Color(0.2f, 0.9f, 1f, _isPointerOver ? 0.36f : 0.16f));
                _runtimeHighlightFrame.color = frameColor;
            }

            if (_runtimePromptText != null)
            {
                _runtimePromptText.fontSize = 20f;
                _runtimePromptText.fontStyle = FontStyles.Bold;

                if (_isSameSlotDrag)
                {
                    _runtimePromptText.text = "Attuale";
                    _runtimePromptText.color = new Color(0.9f, 0.9f, 0.9f, 0.85f);
                }
                else if (_isOccupied)
                {
                    _runtimePromptText.text = _isAlreadyEquippedElsewhere ? "Scambia" : "Sostituisci";
                    _runtimePromptText.color = new Color(1f, 0.92f, 0.65f, 1f);
                }
                else
                {
                    _runtimePromptText.text = _isAlreadyEquippedElsewhere ? "Sposta qui" : "Inserisci";
                    _runtimePromptText.color = new Color(0.8f, 0.98f, 1f, 1f);
                }
            }
            return;
        }

        if (!_isOccupied)
        {
            _runtimeOverlayRoot.SetActive(true);
            if (_runtimeHighlightFrame != null)
            {
                _runtimeHighlightFrame.color = Color.clear;
            }
            if (_runtimePromptText != null)
            {
                _runtimePromptText.fontSize = 18f;
                _runtimePromptText.fontStyle = FontStyles.Normal;
                _runtimePromptText.color = EmptyNormalTextColor;
                _runtimePromptText.text = $"<size=28>+</size>\nSlot {slotIndex + 1}";
            }
        }
        else
        {
            _runtimeOverlayRoot.SetActive(false);
        }
    }
}
