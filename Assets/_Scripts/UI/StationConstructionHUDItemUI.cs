using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Singolo elemento visivo compatto dell'indicatore di cantiere nella HUD.
/// Mostra l'icona della parte di stazione in costruzione e il timer rimanente (MM:SS).
/// Non interattivo: puramente informativo.
/// </summary>
[RequireComponent(typeof(LayoutElement))]
public class StationConstructionHUDItemUI : MonoBehaviour
{
    [Header("UI References")]
    public Image iconImage;
    public TextMeshProUGUI timerText;

    [Header("Animation Settings")]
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
    private Vector3 _baseScale = Vector3.one;
    private bool _scaleCaptured = false;
    private UIButtonEntranceAnimator.SlideState _slideState;
    private float _originalHeight = 70f;
    private float _originalWidth = 190f;
    private bool _isExiting = false;

    public string PieceId => _job != null ? _job.pieceId : string.Empty;
    public bool IsExiting => _isExiting;

    public void Setup(StationConstructionJob job, StationPieceItem piece)
    {
        _job = job;
        _piece = piece;
        _isExiting = false;

        _layoutElement = GetComponent<LayoutElement>();
        if (_layoutElement == null)
        {
            _layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        _layoutElement.flexibleHeight = 0;
        _layoutElement.flexibleWidth = 0;

        RectTransform rt = GetComponent<RectTransform>();
        if (rt != null && rt.rect.height > 0)
        {
            _originalHeight = rt.rect.height;
        }
        else
        {
            _originalHeight = 70f;
        }

        if (rt != null && rt.rect.width > 0)
        {
            _originalWidth = rt.rect.width;
        }
        else
        {
            _originalWidth = 190f;
        }

        _layoutElement.preferredHeight = _originalHeight;
        _layoutElement.minHeight = _originalHeight;
        _layoutElement.preferredWidth = _originalWidth;
        _layoutElement.minWidth = _originalWidth;

        SetupVisuals();

        _rectTransform = rt;
        _rootCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(gameObject);
        if (timerText != null)
        {
            _timerCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(timerText.gameObject);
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
        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(GlideInRoutine());
        }
        else
        {
            transform.localScale = _baseScale;
            if (_rootCanvasGroup != null) _rootCanvasGroup.alpha = 1f;
            if (_timerCanvasGroup != null) _timerCanvasGroup.alpha = 1f;
        }
    }

    private void SetupVisuals()
    {
        if (iconImage != null)
        {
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
            timerText.raycastTarget = false;
        }

        UpdateTimerDisplay();
    }

    private void Update()
    {
        if (_isExiting || _job == null) return;
        UpdateTimerDisplay();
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

    public void Dismiss()
    {
        if (_isExiting) return;
        _isExiting = true;
        StopAllCoroutines();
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
            secondaryFadeGroup: _timerCanvasGroup,
            secondaryFadeDelay: timerRevealDelay,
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
        float collapseDuration = Mathf.Max(0.06f, popOutDuration * 0.38f);
        while (timer < collapseDuration)
        {
            timer += Time.unscaledDeltaTime;
            float smoothT = UIButtonEntranceAnimator.EaseOutCubic(Mathf.Clamp01(timer / collapseDuration));

            if (_layoutElement != null)
            {
                float currentHeight = Mathf.Lerp(_originalHeight, 0f, smoothT);
                _layoutElement.preferredHeight = currentHeight;
                _layoutElement.minHeight = currentHeight;

                float currentWidth = Mathf.Lerp(_originalWidth, 0f, smoothT);
                _layoutElement.preferredWidth = currentWidth;
                _layoutElement.minWidth = currentWidth;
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
