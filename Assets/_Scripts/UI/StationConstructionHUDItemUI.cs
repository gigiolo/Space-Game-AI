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
    public float popInDuration = 0.35f;
    public float popOutDuration = 0.25f;
    public float peakScale = 1.15f;

    private StationConstructionJob _job;
    private StationPieceItem _piece;
    private LayoutElement _layoutElement;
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

        transform.localScale = Vector3.zero;
        StopAllCoroutines();
        StartCoroutine(PopInRoutine());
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

    private IEnumerator PopInRoutine()
    {
        float timer = 0f;
        float expandDuration = popInDuration * 0.6f;

        while (timer < expandDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, timer / expandDuration);
            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, Vector3.one * peakScale, t);
            yield return null;
        }

        timer = 0f;
        float shrinkDuration = popInDuration * 0.4f;
        while (timer < shrinkDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, timer / shrinkDuration);
            transform.localScale = Vector3.Lerp(Vector3.one * peakScale, Vector3.one, t);
            yield return null;
        }

        transform.localScale = Vector3.one;
    }

    private IEnumerator PopOutAndDestroyRoutine()
    {
        float timer = 0f;
        Vector3 startScale = transform.localScale;

        while (timer < popOutDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = timer / popOutDuration;
            float smoothT = Mathf.SmoothStep(0, 1, t);

            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, smoothT);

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

        transform.localScale = Vector3.zero;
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
