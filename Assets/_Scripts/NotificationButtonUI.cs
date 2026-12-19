using UnityEngine;
using UnityEngine.UI;
using System.Collections;

[RequireComponent(typeof(LayoutElement))]
public class NotificationButtonUI : MonoBehaviour
{
    [Header("UI References")]
    public Image iconImage;
    public Image ringImage;
    public Button myButton;
    public GameObject adsBadge;

    [Header("Animation Settings")]
    public float popInDuration = 0.4f;
    public float popOutDuration = 0.34f;
    public float peakScale = 1.2f; // Legacy (mantenuto per compatibilità Inspector)

    [Header("Glide & Fade + Ring-First")]
    [Tooltip("Distanza in px dello scorrimento corto dal bordo più vicino.")]
    public float slideDistance = 30f;
    [Tooltip("Direzione di entrata/uscita. Auto rileva il container (Left/Right) o il bordo più vicino.")]
    public UIButtonEntranceAnimator.SlideDirection slideDirection = UIButtonEntranceAnimator.SlideDirection.Auto;
    [Tooltip("Scala iniziale del bottone durante la materializzazione (nessun rimbalzo).")]
    public float rootStartScale = 0.92f;
    [Tooltip("Attiva l'apertura scaglionata Ring-First (prima l'anello, poi l'icona interna).")]
    public bool useRingFirstEffect = true;
    [Tooltip("Scala iniziale dell'anello esterno.")]
    public float ringStartScale = 0.74f;
    [Tooltip("Ritardo dell'icona interna rispetto all'anello (in secondi).")]
    public float iconRevealDelay = 0.06f;
    [Tooltip("Scala iniziale dell'icona interna (effetto aggancio olografico).")]
    public float iconStartScale = 1.14f;

    private NotificationData _data;
    private bool _isExiting = false;
    private bool _isSetupComplete = false;
    private bool _isDestroyed = false;
    private bool _isApplicationQuitting = false;
    private LayoutElement _layoutElement;
    private float _originalHeight;

    private RectTransform _rectTransform;
    private CanvasGroup _rootCanvasGroup;
    private CanvasGroup _ringCanvasGroup;
    private CanvasGroup _iconCanvasGroup;
    private CanvasGroup _adsBadgeCanvasGroup;
    private Vector3 _baseRootScale = Vector3.one;
    private Vector3 _baseRingScale = Vector3.one;
    private Vector3 _baseIconScale = Vector3.one;
    private bool _scalesCaptured = false;
    private UIButtonEntranceAnimator.SlideState _slideState;

    public NotificationData Data => _data;
    public bool IsExiting => _isExiting;

    private void Awake()
    {
        EnsureReferences();
    }

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    private void OnEnable()
    {
        if (_isExiting)
        {
            CompleteDismissImmediate();
            return;
        }

        if (_isSetupComplete)
        {
            RestoreVisualState();
            if (_layoutElement != null && _originalHeight > 0f)
            {
                _layoutElement.preferredHeight = _originalHeight;
                _layoutElement.minHeight = _originalHeight;
            }
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();

        if (_isExiting && !_isDestroyed && !_isApplicationQuitting && gameObject.scene.isLoaded)
        {
            CompleteDismissImmediate();
        }
        else if (!_isDestroyed)
        {
            _slideState?.Restore();
        }
    }

    private void OnDestroy()
    {
        _isDestroyed = true;
    }

    public void EnsureReferences()
    {
        if (iconImage == null)
        {
            Transform t = transform.Find("Icon_Img");
            if (t != null) iconImage = t.GetComponent<Image>();
            if (iconImage == null)
            {
                foreach (var img in GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject != gameObject && !img.name.ToLower().Contains("ring") && !img.name.ToLower().Contains("bg") && !img.name.ToLower().Contains("background"))
                    {
                        iconImage = img;
                        break;
                    }
                }
            }
        }

        if (ringImage == null)
        {
            Transform t = transform.Find("Ring");
            if (t != null) ringImage = t.GetComponent<Image>();
            if (ringImage == null)
            {
                foreach (var img in GetComponentsInChildren<Image>(true))
                {
                    if (img.name.ToLower().Contains("ring"))
                    {
                        ringImage = img;
                        break;
                    }
                }
            }
        }

        if (myButton == null)
        {
            myButton = GetComponent<Button>();
        }

        if (adsBadge == null)
        {
            Transform t = transform.Find("AdsBadge");
            if (t != null) adsBadge = t.gameObject;
        }

        if (_rectTransform == null)
        {
            _rectTransform = GetComponent<RectTransform>();
        }

        if (_rootCanvasGroup == null)
        {
            _rootCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(gameObject);
        }

        if (ringImage != null && _ringCanvasGroup == null)
        {
            _ringCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(ringImage.gameObject);
        }

        if (iconImage != null && _iconCanvasGroup == null)
        {
            _iconCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(iconImage.gameObject);
        }

        if (adsBadge != null && _adsBadgeCanvasGroup == null)
        {
            _adsBadgeCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(adsBadge);
        }

        if (!_scalesCaptured)
        {
            _baseRootScale = transform.localScale.sqrMagnitude > 0.001f ? transform.localScale : Vector3.one;
            _baseRingScale = (ringImage != null && ringImage.transform.localScale.sqrMagnitude > 0.001f) ? ringImage.transform.localScale : Vector3.one;
            _baseIconScale = (iconImage != null && iconImage.transform.localScale.sqrMagnitude > 0.001f) ? iconImage.transform.localScale : Vector3.one;
            _scalesCaptured = true;
        }

        if (_slideState == null && _rectTransform != null)
        {
            _slideState = new UIButtonEntranceAnimator.SlideState(_rectTransform);
        }
    }

    public void Dismiss()
    {
        if (_isExiting || _isDestroyed) return;
        _isExiting = true;
        if (myButton != null) myButton.interactable = false;
        StopAllCoroutines();

        if (!gameObject.activeInHierarchy)
        {
            CompleteDismissImmediate();
            return;
        }

        StartCoroutine(PopOutAndDestroyRoutine());
    }

    private void CompleteDismissImmediate()
    {
        if (_isDestroyed) return;
        _isDestroyed = true;

        transform.localScale = Vector3.zero;
        if (_layoutElement == null) _layoutElement = GetComponent<LayoutElement>();
        if (_layoutElement != null)
        {
            _layoutElement.preferredHeight = 0f;
            _layoutElement.minHeight = 0f;
        }

        Destroy(gameObject);
    }

    public void Setup(NotificationData data)
    {
        _data = data;
        EnsureReferences();

        NotificationCategoryStyle style = NotificationManager.Instance != null 
            ? NotificationManager.Instance.GetCategoryStyle(data.category) 
            : null;

        // 1. Icona specifica della notifica / categoria
        Sprite finalIcon = data.icon;
        if (finalIcon == null && style != null)
        {
            finalIcon = style.defaultIcon;
        }
        if (finalIcon == null && NotificationManager.Instance != null)
        {
            finalIcon = NotificationManager.Instance.GetCategoryIcon(data.category);
        }

        if (iconImage != null && finalIcon != null)
        {
            iconImage.sprite = finalIcon;
            data.icon = finalIcon;
        }

        if (adsBadge != null) adsBadge.SetActive(false);

        // 2. Colori dell'anello e dell'icona per categoria (default viola attuale #BC13FE)
        Color targetRingColor = data.customRingColor ?? (style != null ? style.ringColor : NotificationManager.DEFAULT_PURPLE);
        Color targetIconColor = data.customIconColor ?? (style != null ? style.iconColor : NotificationManager.DEFAULT_PURPLE);

        if (ringImage != null)
        {
            ringImage.color = targetRingColor;
            var themed = ringImage.GetComponent<ThemedUIElement>();
            if (themed != null) Destroy(themed);
        }

        if (iconImage != null)
        {
            iconImage.color = targetIconColor;
            var themed = iconImage.GetComponent<ThemedUIElement>();
            if (themed != null) Destroy(themed);
        }

        // 3. Aggiorna effetti dinamici al click e pulse con i nuovi colori
        var invertEffect = GetComponent<ColorInvertEffect>();
        if (invertEffect != null)
        {
            invertEffect.RefreshBaseColors();
        }

        var pulseEffect = GetComponent<AttentionPulseEffect>();
        if (pulseEffect != null)
        {
            pulseEffect.RefreshBaseColors();
        }

        myButton.onClick.RemoveAllListeners();
        myButton.onClick.AddListener(OnClick);

        // --- SETUP LAYOUT ---
        _layoutElement = GetComponent<LayoutElement>();
        
        // Disabilitiamo l'espansione flessibile per evitare comportamenti strani
        _layoutElement.flexibleHeight = 0;
        _layoutElement.flexibleWidth = 0;

        // Recuperiamo l'altezza dal RectTransform (es. 80px) con fallback sicuro
        RectTransform rectTransform = GetComponent<RectTransform>();
        float rectHeight = rectTransform != null ? rectTransform.rect.height : 0f;
        if (rectHeight <= 0.01f && rectTransform != null)
        {
            rectHeight = rectTransform.sizeDelta.y;
        }
        _originalHeight = rectHeight > 0.01f ? rectHeight : 80f;
        
        // Impostiamo l'altezza fissa iniziale
        _layoutElement.preferredHeight = _originalHeight;
        _layoutElement.minHeight = _originalHeight;

        // Reset stato
        _isExiting = false;
        _isSetupComplete = true;
        if (myButton != null) myButton.interactable = true;
        StopAllCoroutines();
        
        if (gameObject.activeInHierarchy)
        {
            PrepareHiddenForEntrance();
            StartCoroutine(RingFirstGlideInRoutine());
        }
        else
        {
            RestoreVisualState();
        }
    }

    private void PrepareHiddenForEntrance()
    {
        if (_rootCanvasGroup != null) _rootCanvasGroup.alpha = 0f;
        transform.localScale = _baseRootScale * rootStartScale;

        if (useRingFirstEffect && _ringCanvasGroup != null && ringImage != null)
        {
            _ringCanvasGroup.alpha = 0f;
            ringImage.transform.localScale = _baseRingScale * ringStartScale;
        }

        if (useRingFirstEffect && _iconCanvasGroup != null && iconImage != null)
        {
            _iconCanvasGroup.alpha = 0f;
            iconImage.transform.localScale = _baseIconScale * iconStartScale;
        }

        if (_adsBadgeCanvasGroup != null && adsBadge != null && adsBadge.activeSelf)
        {
            _adsBadgeCanvasGroup.alpha = 0f;
        }
    }

    private void RestoreVisualState()
    {
        _slideState?.Restore();
        transform.localScale = _baseRootScale;
        if (_rootCanvasGroup != null) _rootCanvasGroup.alpha = 1f;
        if (ringImage != null) ringImage.transform.localScale = _baseRingScale;
        if (_ringCanvasGroup != null) _ringCanvasGroup.alpha = 1f;
        if (iconImage != null) iconImage.transform.localScale = _baseIconScale;
        if (_iconCanvasGroup != null) _iconCanvasGroup.alpha = 1f;
        if (_adsBadgeCanvasGroup != null) _adsBadgeCanvasGroup.alpha = 1f;
    }

    // --- ENTRATA (Glide & Fade corto + Ring-First senza rimbalzo) ---
    private IEnumerator RingFirstGlideInRoutine()
    {
        if (_rectTransform == null)
        {
            RestoreVisualState();
            yield break;
        }

        bool ringFirstActive = useRingFirstEffect && _ringCanvasGroup != null && ringImage != null;

        // Attende 1 frame invisibile così il VerticalLayoutGroup stabilizza la posizione finale
        yield return null;

        if (_slideState == null)
        {
            _slideState = new UIButtonEntranceAnimator.SlideState(_rectTransform);
        }
        _slideState.Capture();

        Vector2 startOffset = UIButtonEntranceAnimator.ResolveSlideOffset(_rectTransform, slideDirection, slideDistance);
        _slideState.ApplyOffset(startOffset);

        float totalDuration = Mathf.Max(0.12f, popInDuration);
        float rootFadeDuration = Mathf.Max(0.05f, totalDuration * 0.45f);
        float ringDuration = Mathf.Max(0.08f, totalDuration * 0.58f);
        float safeIconDelay = Mathf.Clamp(iconRevealDelay, 0f, totalDuration * 0.5f);
        float iconDuration = Mathf.Max(0.08f, totalDuration - safeIconDelay);

        float elapsed = 0f;
        while (elapsed < totalDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float rootT = Mathf.Clamp01(elapsed / totalDuration);
            float rootEased = UIButtonEntranceAnimator.EaseOutCubic(rootT);
            _slideState.ApplyOffset(Vector2.LerpUnclamped(startOffset, Vector2.zero, rootEased));
            transform.localScale = Vector3.LerpUnclamped(_baseRootScale * rootStartScale, _baseRootScale, rootEased);

            if (_rootCanvasGroup != null)
            {
                float rootFadeT = Mathf.Clamp01(elapsed / rootFadeDuration);
                _rootCanvasGroup.alpha = UIButtonEntranceAnimator.EaseOutCubic(rootFadeT);
            }

            if (ringFirstActive)
            {
                float ringT = Mathf.Clamp01(elapsed / ringDuration);
                float ringEased = UIButtonEntranceAnimator.EaseOutCubic(ringT);
                _ringCanvasGroup.alpha = ringEased;
                ringImage.transform.localScale = Vector3.LerpUnclamped(_baseRingScale * ringStartScale, _baseRingScale, ringEased);

                if (_iconCanvasGroup != null && iconImage != null)
                {
                    float iconT = Mathf.Clamp01((elapsed - safeIconDelay) / iconDuration);
                    float iconEased = UIButtonEntranceAnimator.EaseOutCubic(iconT);
                    _iconCanvasGroup.alpha = iconEased;
                    iconImage.transform.localScale = Vector3.LerpUnclamped(_baseIconScale * iconStartScale, _baseIconScale, iconEased);
                }

                if (_adsBadgeCanvasGroup != null && adsBadge != null && adsBadge.activeSelf)
                {
                    float badgeT = Mathf.Clamp01((elapsed - safeIconDelay) / iconDuration);
                    _adsBadgeCanvasGroup.alpha = UIButtonEntranceAnimator.EaseOutCubic(badgeT);
                }
            }

            yield return null;
        }

        RestoreVisualState();
    }

    // --- USCITA (Glide & Fade verso il bordo + Collasso morbido dell'altezza nel Layout) ---
    private IEnumerator PopOutAndDestroyRoutine()
    {
        float exitDuration = Mathf.Max(0.08f, popOutDuration * 0.62f);
        yield return UIButtonEntranceAnimator.GlideAndFadeOutRoutine(
            _rectTransform,
            _rootCanvasGroup,
            _baseRootScale,
            slideDirection,
            slideDistance: Mathf.Max(16f, slideDistance * 0.8f),
            duration: exitDuration,
            endScale: 0.90f,
            restorePositionOnComplete: false,
            externalState: _slideState);

        // A icona ormai invisibile, riduciamo lo spazio fisico occupato nel container
        // così le altre notifiche scivolano su dolcemente
        float timer = 0f;
        float collapseDuration = Mathf.Max(0.06f, popOutDuration * 0.38f);
        while (timer < collapseDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = UIButtonEntranceAnimator.EaseOutCubic(Mathf.Clamp01(timer / collapseDuration));
            float currentHeight = Mathf.Lerp(_originalHeight, 0f, t);
            if (_layoutElement != null)
            {
                _layoutElement.preferredHeight = currentHeight;
                _layoutElement.minHeight = currentHeight;
            }
            yield return null;
        }

        CompleteDismissImmediate();
    }

    void OnClick()
    {
        if (_isExiting || _isDestroyed) return;
        _isExiting = true;
        if (myButton != null) myButton.interactable = false;

        if (NotificationManager.Instance != null)
        {
            NotificationManager.Instance.OpenPopup(_data);
        }
        StopAllCoroutines();

        if (!gameObject.activeInHierarchy)
        {
            CompleteDismissImmediate();
            return;
        }

        StartCoroutine(PopOutAndDestroyRoutine());
    }
}