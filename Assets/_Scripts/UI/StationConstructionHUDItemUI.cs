using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Indicatore HUD minimale per i cantieri della Stazione Spaziale.
/// - Da chiuso è un bottone 80x80 con sfondo scuro, anello base e icona in #0087FF,
///   più un secondo anello radiale dinamico (#CA41FF) che si riempie con il tempo trascorso.
/// - Al click si espande verso destra formando la pillola col solo timer (#0087FF),
///   mentre l'anello dinamico viola sfuma in uscita.
/// - Si richiude al riclick, dopo autoCollapseDelaySeconds, o quando si apre un'altra costruzione (fisarmonica).
/// </summary>
[RequireComponent(typeof(LayoutElement))]
public class StationConstructionHUDItemUI : MonoBehaviour
{
    public static readonly Color DefaultAccentColor = new Color(0f, 135f / 255f, 1f, 1f);        // #0087FF
    public static readonly Color DefaultProgressColor = new Color(202f / 255f, 65f / 255f, 1f, 1f); // #CA41FF

    [Header("UI References")]
    public Image borderImage;
    public Image backgroundImage;
    public Image iconImage;
    public Image progressRingImage;
    public TextMeshProUGUI timerText;
    public Button toggleButton;

    [Header("Colors")]
    public Color accentColor = new Color(0f, 135f / 255f, 1f, 1f);       // #0087FF
    public Color progressRingColor = new Color(202f / 255f, 65f / 255f, 1f, 1f); // #CA41FF
    public Color backgroundColor = Color.black;

    [Header("Dimensions")]
    public float collapsedWidth = 80f;
    public float expandedWidth = 190f;
    public float itemHeight = 80f;

    [Header("Expand / Collapse Animation")]
    public float expandDuration = 0.28f;
    public float collapseDuration = 0.22f;
    public AnimationCurve expandCurve = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.78f, 1.045f),
        new Keyframe(1f, 1f)
    );
    public AnimationCurve collapseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Range(0f, 0.6f)]
    public float contentFadeStartNormalized = 0.18f;
    public float autoCollapseDelaySeconds = 5f;
    public float progressSmoothSpeed = 6f;

    [Header("Entrance / Exit Animation")]
    public float popInDuration = 0.38f;
    public float popOutDuration = 0.32f;
    public float peakScale = 1.15f; // Legacy (mantenuto per compatibilità Inspector)

    [Header("Glide & Fade")]
    public float slideDistance = 32f;
    public UIButtonEntranceAnimator.SlideDirection slideDirection = UIButtonEntranceAnimator.SlideDirection.Auto;
    public float startScale = 0.94f;
    public float timerRevealDelay = 0.08f;

    private StationConstructionJob _job;
    private StationPieceItem _piece;
    private LayoutElement _layoutElement;
    private RectTransform _rectTransform;
    private CanvasGroup _rootCanvasGroup;
    private CanvasGroup _timerCanvasGroup;
    private CanvasGroup _progressRingCanvasGroup;
    private Vector3 _baseScale = Vector3.one;
    private bool _scaleCaptured = false;
    private UIButtonEntranceAnimator.SlideState _slideState;
    private float _currentWidth = 80f;
    private float _currentFill = 0f;
    private float _autoCollapseTimer = 0f;
    private bool _isExpanded = false;
    private bool _isExiting = false;
    private Coroutine _toggleRoutine;

    public string PieceId => _job != null ? _job.pieceId : string.Empty;
    public bool IsExiting => _isExiting;
    public bool IsExpanded => _isExpanded;

    public void Setup(StationConstructionJob job, StationPieceItem piece)
    {
        _job = job;
        _piece = piece;
        _isExiting = false;
        _isExpanded = false;
        _autoCollapseTimer = 0f;

        EnsureReferences();

        _currentWidth = collapsedWidth;
        ApplyLayoutSize(collapsedWidth, itemHeight);

        SetupVisuals();

        // Stato iniziale: bottone 80x80 chiuso, timer nascosto, anello dinamico visibile
        if (_timerCanvasGroup != null) _timerCanvasGroup.alpha = 0f;
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (_progressRingCanvasGroup != null) _progressRingCanvasGroup.alpha = 1f;
        if (progressRingImage != null)
        {
            _currentFill = _job != null ? _job.GetProgressNormalized() : 0f;
            progressRingImage.fillAmount = _currentFill;
        }

        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveAllListeners();
            toggleButton.onClick.AddListener(OnToggleClicked);
            toggleButton.interactable = true;
        }

        if (!_scaleCaptured)
        {
            _baseScale = transform.localScale.sqrMagnitude > 0.001f ? transform.localScale : Vector3.one;
            _scaleCaptured = true;
        }

        if (_rectTransform != null)
        {
            _slideState = new UIButtonEntranceAnimator.SlideState(_rectTransform);
        }

        StopAllCoroutines();
        _toggleRoutine = null;
        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(GlideInRoutine());
        }
        else
        {
            transform.localScale = _baseScale;
            if (_rootCanvasGroup != null) _rootCanvasGroup.alpha = 1f;
        }
    }

    private void EnsureReferences()
    {
        _rectTransform = GetComponent<RectTransform>();

        _layoutElement = GetComponent<LayoutElement>();
        if (_layoutElement == null)
        {
            _layoutElement = gameObject.AddComponent<LayoutElement>();
        }
        _layoutElement.flexibleHeight = 0f;
        _layoutElement.flexibleWidth = 0f;

        if (borderImage == null)
        {
            borderImage = GetComponent<Image>();
        }

        if (backgroundImage == null)
        {
            Transform contentTr = transform.Find("Content");
            if (contentTr != null) backgroundImage = contentTr.GetComponent<Image>();
        }

        if (iconImage == null)
        {
            Transform iconTr = transform.Find("Icon_Img");
            if (iconTr == null) iconTr = transform.Find("Content/Icon_Img");
            if (iconTr == null) iconTr = transform.Find("Icon");
            if (iconTr != null) iconImage = iconTr.GetComponent<Image>();
        }

        if (timerText == null)
        {
            Transform timerTr = transform.Find("Timer");
            if (timerTr == null) timerTr = transform.Find("Content/Timer");
            if (timerTr == null) timerTr = transform.Find("TimerText");
            if (timerTr != null) timerText = timerTr.GetComponent<TextMeshProUGUI>();
        }

        if (progressRingImage == null)
        {
            Transform prTr = transform.Find("ProgressRing");
            if (prTr != null)
            {
                progressRingImage = prTr.GetComponent<Image>();
            }
            else
            {
                // Crea automaticamente il secondo anello dinamico sopra l'anello base
                GameObject prObj = new GameObject("ProgressRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                prObj.transform.SetParent(transform, false);
                RectTransform prRt = prObj.GetComponent<RectTransform>();
                prRt.anchorMin = new Vector2(0f, 0.5f);
                prRt.anchorMax = new Vector2(0f, 0.5f);
                prRt.pivot = new Vector2(0.5f, 0.5f);
                prRt.anchoredPosition = new Vector2(collapsedWidth * 0.5f, 0f);
                prRt.sizeDelta = new Vector2(collapsedWidth, itemHeight);

                progressRingImage = prObj.GetComponent<Image>();
                Sprite ringSprite = Resources.Load<Sprite>("Button_circle");
                if (ringSprite != null) progressRingImage.sprite = ringSprite;
                progressRingImage.raycastTarget = false;
            }
        }

        // Assicura configurazione Radial360 (come PlanetProgressRing)
        if (progressRingImage != null)
        {
            progressRingImage.type = Image.Type.Filled;
            progressRingImage.fillMethod = Image.FillMethod.Radial360;
            progressRingImage.fillOrigin = (int)Image.Origin360.Top;
            progressRingImage.fillClockwise = true;
            progressRingImage.raycastTarget = false;
            _progressRingCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(progressRingImage.gameObject);
        }

        if (toggleButton == null)
        {
            toggleButton = GetComponent<Button>();
            if (toggleButton == null)
            {
                toggleButton = gameObject.AddComponent<Button>();
                toggleButton.transition = Selectable.Transition.None;
                if (borderImage != null) toggleButton.targetGraphic = borderImage;
            }
        }

        _rootCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(gameObject);
        if (timerText != null)
        {
            _timerCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(timerText.gameObject);
        }

        ConfigureGeometryForPillExpansion();
    }

    /// <summary>
    /// Posiziona icona, anello di progresso e timer in modo che,
    /// quando il root passa da 80x80 a expandedWidth x 80, l'icona e il cerchio
    /// restino ancorati a sinistra mentre sfondo e bordo si allargano verso destra.
    /// </summary>
    private void ConfigureGeometryForPillExpansion()
    {
        if (backgroundImage != null)
        {
            // Se Content aveva un HorizontalLayoutGroup, lo disabilitiamo per gestire il posizionamento pulito
            HorizontalLayoutGroup hlg = backgroundImage.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null) hlg.enabled = false;

            RectTransform bgRt = backgroundImage.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.pivot = new Vector2(0.5f, 0.5f);
            bgRt.offsetMin = new Vector2(3f, 3f);
            bgRt.offsetMax = new Vector2(-3f, -3f);
        }

        if (iconImage != null)
        {
            RectTransform iconRt = iconImage.rectTransform;
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(collapsedWidth * 0.5f - (iconRt.parent == transform ? 0f : 3f), 0f);
            iconRt.sizeDelta = new Vector2(40f, 40f);
        }

        if (progressRingImage != null)
        {
            RectTransform prRt = progressRingImage.rectTransform;
            prRt.anchorMin = new Vector2(0f, 0.5f);
            prRt.anchorMax = new Vector2(0f, 0.5f);
            prRt.pivot = new Vector2(0.5f, 0.5f);
            prRt.anchoredPosition = new Vector2(collapsedWidth * 0.5f, 0f);
            prRt.sizeDelta = new Vector2(collapsedWidth, itemHeight);
        }

        if (timerText != null)
        {
            ContentSizeFitter csf = timerText.GetComponent<ContentSizeFitter>();
            if (csf != null) csf.enabled = false;

            RectTransform timerRt = timerText.rectTransform;
            timerRt.anchorMin = new Vector2(0f, 0.5f);
            timerRt.anchorMax = new Vector2(0f, 0.5f);
            timerRt.pivot = new Vector2(0f, 0.5f);
            float parentInset = timerRt.parent == transform ? 0f : 3f;
            float leftOffset = collapsedWidth - 8f - parentInset;
            timerRt.anchoredPosition = new Vector2(leftOffset, 0f);
            timerRt.sizeDelta = new Vector2(Mathf.Max(60f, expandedWidth - collapsedWidth - 6f), 40f);
            timerText.alignment = TextAlignmentOptions.Left;
            timerText.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }

    private void SetupVisuals()
    {
        // Rimuove eventuali ThemedUIElement per garantire che #0087FF e #CA41FF restino fedeli
        RemoveThemedElement(gameObject);

        if (borderImage != null)
        {
            RemoveThemedElement(borderImage.gameObject);
            borderImage.color = accentColor;
            borderImage.raycastTarget = true;
            Sprite ringSprite = Resources.Load<Sprite>("Button_circle");
            if (ringSprite != null) borderImage.sprite = ringSprite;
            ApplyPillSlicedScale(borderImage, itemHeight);
        }

        if (backgroundImage != null)
        {
            RemoveThemedElement(backgroundImage.gameObject);
            backgroundImage.color = backgroundColor;
            Sprite bgSprite = Resources.Load<Sprite>("FilledCircle");
            if (bgSprite != null) backgroundImage.sprite = bgSprite;
            ApplyPillSlicedScale(backgroundImage, Mathf.Max(1f, itemHeight - 6f));
        }

        if (progressRingImage != null)
        {
            RemoveThemedElement(progressRingImage.gameObject);
            progressRingImage.color = progressRingColor;
        }

        if (iconImage != null)
        {
            RemoveThemedElement(iconImage.gameObject);
            iconImage.color = accentColor;
            iconImage.raycastTarget = false;

            if (_piece != null)
            {
                string iconToLoad = _piece.GetCurrentIconName();
                if (_piece.category == StationPieceCategory.OrbitalRing && (string.IsNullOrEmpty(iconToLoad) || iconToLoad == "saturn" || iconToLoad == "iridium"))
                {
                    iconToLoad = "orbital_ring";
                }
                else if (_piece.category == StationPieceCategory.ProbeDock && (string.IsNullOrEmpty(iconToLoad) || iconToLoad == "spaceship" || iconToLoad == "iridium"))
                {
                    iconToLoad = "probe_dock";
                }
                else if (_piece.category == StationPieceCategory.StationEngines && (string.IsNullOrEmpty(iconToLoad) || iconToLoad == "saturn" || iconToLoad == "iridium"))
                {
                    iconToLoad = "Engine_Icons/engine_ring_t1";
                }
                else if (string.IsNullOrEmpty(iconToLoad))
                {
                    iconToLoad = "satellite";
                }

                Sprite loadedSprite = Resources.Load<Sprite>($"Icons/{iconToLoad}");
                if (loadedSprite == null)
                {
                    loadedSprite = Resources.Load<Sprite>($"Icons/Engine_Icons/{iconToLoad}");
                }
                if (loadedSprite == null)
                {
                    Texture2D tex = Resources.Load<Texture2D>($"Icons/{iconToLoad}");
                    if (tex == null) tex = Resources.Load<Texture2D>($"Icons/Engine_Icons/{iconToLoad}");
                    if (tex != null)
                    {
                        loadedSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    }
                }

                if (loadedSprite != null)
                {
                    iconImage.sprite = loadedSprite;
                    iconImage.type = Image.Type.Simple;
                    iconImage.preserveAspect = true;
                }
            }
        }

        if (timerText != null)
        {
            RemoveThemedElement(timerText.gameObject);
            timerText.color = accentColor;
            timerText.raycastTarget = false;
        }

        UpdateTimerDisplay();
    }

    private static void ApplyPillSlicedScale(Image img, float targetHeight)
    {
        if (img == null || img.sprite == null) return;
        img.type = Image.Type.Sliced;
        img.fillCenter = true;

        float spriteH = img.sprite.rect.height;
        float spritePPU = img.sprite.pixelsPerUnit;
        float refPPU = (img.canvas != null && img.canvas.referencePixelsPerUnit > 0f) ? img.canvas.referencePixelsPerUnit : 100f;
        float h = Mathf.Max(1f, targetHeight);
        if (spriteH > 0f && spritePPU > 0f)
        {
            img.pixelsPerUnitMultiplier = (spriteH * refPPU) / (spritePPU * h);
        }
    }

    private void RemoveThemedElement(GameObject target)
    {
        if (target == null) return;
        ThemedUIElement themed = target.GetComponent<ThemedUIElement>();
        if (themed != null)
        {
            Destroy(themed);
        }
    }

    private void Update()
    {
        if (_isExiting || _job == null) return;

        UpdateTimerDisplay();
        UpdateProgressRing();

        if (_isExpanded && _toggleRoutine == null && autoCollapseDelaySeconds > 0f)
        {
            _autoCollapseTimer += Time.unscaledDeltaTime;
            if (_autoCollapseTimer >= autoCollapseDelaySeconds)
            {
                Collapse();
            }
        }
    }

    private void UpdateProgressRing()
    {
        if (progressRingImage == null || _job == null) return;

        float targetFill = _job.GetProgressNormalized();
        if (Mathf.Abs(_currentFill - targetFill) > 0.0005f)
        {
            _currentFill = Mathf.Lerp(_currentFill, targetFill, Time.unscaledDeltaTime * progressSmoothSpeed);
            progressRingImage.fillAmount = _currentFill;
        }
        else if (_currentFill != targetFill)
        {
            _currentFill = targetFill;
            progressRingImage.fillAmount = _currentFill;
        }
    }

    private void UpdateTimerDisplay()
    {
        if (timerText == null || _job == null) return;

        float remaining = _job.GetRemainingSeconds();
        if (remaining <= 0f)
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

    private void OnToggleClicked()
    {
        if (_isExiting) return;

        if (_isExpanded)
        {
            Collapse();
        }
        else
        {
            Expand();
        }
    }

    public void Expand()
    {
        if (_isExiting || _isExpanded) return;

        // Comportamento a fisarmonica: chiude qualsiasi altra costruzione aperta
        if (StationConstructionHUDManager.Instance != null)
        {
            StationConstructionHUDManager.Instance.CollapseAllExcept(this);
        }

        _isExpanded = true;
        _autoCollapseTimer = 0f;

        if (timerText != null)
        {
            timerText.gameObject.SetActive(true);
            UpdateTimerDisplay();
        }

        if (_toggleRoutine != null) StopCoroutine(_toggleRoutine);
        _toggleRoutine = StartCoroutine(AnimateExpansionRoutine(true));
    }

    public void Collapse()
    {
        if (_isExiting || !_isExpanded) return;

        _isExpanded = false;
        _autoCollapseTimer = 0f;

        if (_toggleRoutine != null) StopCoroutine(_toggleRoutine);
        _toggleRoutine = StartCoroutine(AnimateExpansionRoutine(false));
    }

    private IEnumerator AnimateExpansionRoutine(bool expand)
    {
        float startW = _currentWidth;
        float targetW = expand ? expandedWidth : collapsedWidth;
        float duration = Mathf.Max(0.08f, expand ? expandDuration : collapseDuration);

        float startTimerAlpha = _timerCanvasGroup != null ? _timerCanvasGroup.alpha : (expand ? 0f : 1f);
        float targetTimerAlpha = expand ? 1f : 0f;

        float startRingAlpha = _progressRingCanvasGroup != null ? _progressRingCanvasGroup.alpha : (expand ? 1f : 0f);
        float targetRingAlpha = expand ? 0f : 1f;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = expand
                ? (expandCurve != null ? expandCurve.Evaluate(t) : t)
                : (collapseCurve != null ? collapseCurve.Evaluate(t) : t);

            _currentWidth = Mathf.LerpUnclamped(startW, targetW, eased);
            ApplyLayoutSize(Mathf.Max(collapsedWidth, _currentWidth), itemHeight);

            if (expand)
            {
                // L'anello viola sfuma subito mentre la pillola si allarga
                float ringT = Mathf.Clamp01(t / 0.45f);
                if (_progressRingCanvasGroup != null)
                {
                    _progressRingCanvasGroup.alpha = Mathf.Lerp(startRingAlpha, targetRingAlpha, ringT);
                }

                // Il timer appare leggermente dopo l'inizio dell'espansione
                float contentDenom = Mathf.Max(0.05f, 1f - contentFadeStartNormalized);
                float contentT = Mathf.Clamp01((t - contentFadeStartNormalized) / contentDenom);
                if (_timerCanvasGroup != null)
                {
                    _timerCanvasGroup.alpha = Mathf.Lerp(startTimerAlpha, targetTimerAlpha, contentT);
                }
            }
            else
            {
                // In chiusura: il timer sfuma subito, l'anello viola riappare nell'ultima parte
                float timerT = Mathf.Clamp01(t / 0.45f);
                if (_timerCanvasGroup != null)
                {
                    _timerCanvasGroup.alpha = Mathf.Lerp(startTimerAlpha, targetTimerAlpha, timerT);
                }

                float ringT = Mathf.Clamp01((t - 0.35f) / 0.65f);
                if (_progressRingCanvasGroup != null)
                {
                    _progressRingCanvasGroup.alpha = Mathf.Lerp(startRingAlpha, targetRingAlpha, ringT);
                }
            }

            yield return null;
        }

        _currentWidth = targetW;
        ApplyLayoutSize(targetW, itemHeight);

        if (_timerCanvasGroup != null) _timerCanvasGroup.alpha = targetTimerAlpha;
        if (_progressRingCanvasGroup != null) _progressRingCanvasGroup.alpha = targetRingAlpha;

        if (!expand && timerText != null)
        {
            timerText.gameObject.SetActive(false);
        }

        _toggleRoutine = null;
    }

    private void ApplyLayoutSize(float width, float height)
    {
        if (_layoutElement != null)
        {
            _layoutElement.preferredWidth = width;
            _layoutElement.minWidth = width;
            _layoutElement.preferredHeight = height;
            _layoutElement.minHeight = height;
        }

        if (_rectTransform != null)
        {
            _rectTransform.sizeDelta = new Vector2(width, height);
        }
    }

    public void Dismiss()
    {
        if (_isExiting) return;
        _isExiting = true;
        _isExpanded = false;
        if (toggleButton != null) toggleButton.interactable = false;
        StopAllCoroutines();
        _toggleRoutine = null;
        StartCoroutine(PopOutAndDestroyRoutine());
    }

    private IEnumerator GlideInRoutine()
    {
        yield return UIButtonEntranceAnimator.GlideAndFadeInRoutine(
            _rectTransform,
            _rootCanvasGroup,
            _baseScale,
            slideDirection,
            slideDistance: slideDistance,
            duration: popInDuration,
            fadePortion: 0.6f,
            startScale: startScale,
            delay: 0f,
            waitOneFrameForLayout: true,
            secondaryFadeGroup: null,
            secondaryFadeDelay: 0f,
            manageInteractable: false,
            externalState: _slideState);
    }

    private IEnumerator PopOutAndDestroyRoutine()
    {
        float exitDuration = Mathf.Max(0.08f, popOutDuration * 0.62f);
        yield return UIButtonEntranceAnimator.GlideAndFadeOutRoutine(
            _rectTransform,
            _rootCanvasGroup,
            _baseScale,
            slideDirection,
            slideDistance: Mathf.Max(16f, slideDistance * 0.8f),
            duration: exitDuration,
            endScale: startScale,
            restorePositionOnComplete: false,
            externalState: _slideState);

        float timer = 0f;
        float collapseDur = Mathf.Max(0.06f, popOutDuration * 0.38f);
        float startW = _currentWidth;
        while (timer < collapseDur)
        {
            timer += Time.unscaledDeltaTime;
            float smoothT = UIButtonEntranceAnimator.EaseOutCubic(Mathf.Clamp01(timer / collapseDur));

            if (_layoutElement != null)
            {
                float currentHeight = Mathf.Lerp(itemHeight, 0f, smoothT);
                _layoutElement.preferredHeight = currentHeight;
                _layoutElement.minHeight = currentHeight;

                float currentW = Mathf.Lerp(startW, 0f, smoothT);
                _layoutElement.preferredWidth = currentW;
                _layoutElement.minWidth = currentW;
            }

            yield return null;
        }

        if (_layoutElement != null)
        {
            _layoutElement.preferredHeight = 0f;
            _layoutElement.minHeight = 0f;
            _layoutElement.preferredWidth = 0f;
            _layoutElement.minWidth = 0f;
        }

        Destroy(gameObject);
    }
}
