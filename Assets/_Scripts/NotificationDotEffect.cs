// --- File: _Scripts\NotificationDotEffect.cs ---
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Indicatore di notifica minimalista a pallino (dot) per i tasti del menu.
/// Esegue un pop-in morbido quando diventa attivo e poi resta fermo fino alla disattivazione.
/// Non modifica layout, ancoraggi, pivot o dimensioni del RectTransform.
/// </summary>
public class NotificationDotEffect : MonoBehaviour
{
    [Header("Riferimenti Grafici")]
    [Tooltip("Immagine del pallino di notifica. Se vuota, usa l'Image su questo GameObject.")]
    public Image dotImage;

    [Header("Stile")]
    [Tooltip("Se vero, applica automaticamente dotColor all'immagine del pallino.")]
    public bool overrideImageColor = true;

    [Tooltip("Colore unico ad alto contrasto del pallino di notifica.")]
    public Color dotColor = new Color(1f, 0.38f, 0.22f, 1f);

    [Header("Animazione Pop-In / Pop-Out")]
    [Tooltip("Durata in secondi dell'animazione di comparsa.")]
    [Min(0f)]
    public float popInDuration = 0.22f;

    [Tooltip("Durata in secondi dell'animazione di scomparsa.")]
    [Min(0f)]
    public float popOutDuration = 0.12f;

    [Tooltip("Fattore di scala massimo durante il rimbalzo iniziale del pop-in (1 = nessun rimbalzo).")]
    [Range(1f, 1.5f)]
    public float popInOvershoot = 1.18f;

    [Tooltip("Se vero, l'animazione usa unscaledDeltaTime (funziona anche in pausa o rallenty).")]
    public bool useUnscaledTime = true;

    public bool IsActive => _isActive;

    private bool _isInitialized = false;
    private bool _isActive = false;
    private Vector3 _baseScale = Vector3.one;
    private Coroutine _transitionRoutine;

    private void Awake()
    {
        EnsureInitialized();
        ApplyVisualStateImmediate(false);
    }

    private void OnEnable()
    {
        EnsureInitialized();
        ApplyVisualStateImmediate(_isActive);
    }

    private void OnDisable()
    {
        if (_transitionRoutine != null)
        {
            StopCoroutine(_transitionRoutine);
            _transitionRoutine = null;
        }
    }

    public void EnsureInitialized()
    {
        if (_isInitialized) return;

        if (dotImage == null)
        {
            dotImage = GetComponent<Image>();
        }

        if (dotImage != null)
        {
            _baseScale = dotImage.rectTransform.localScale;
            if (_baseScale.sqrMagnitude < 0.0001f)
            {
                _baseScale = Vector3.one;
            }

            // Il pallino non deve intercettare i click destinati al bottone sottostante.
            dotImage.raycastTarget = false;

            if (overrideImageColor)
            {
                dotImage.color = dotColor;
            }
        }

        _isInitialized = true;
    }

    /// <summary>
    /// Mostra o nasconde il pallino di notifica con un pop-in morbido alla comparsa.
    /// </summary>
    public void SetActive(bool active)
    {
        EnsureInitialized();

        if (_isActive == active) return;
        _isActive = active;

        if (dotImage == null) return;

        if (_transitionRoutine != null)
        {
            StopCoroutine(_transitionRoutine);
            _transitionRoutine = null;
        }

        if (!isActiveAndEnabled)
        {
            ApplyVisualStateImmediate(active);
            return;
        }

        if (overrideImageColor)
        {
            dotImage.color = dotColor;
        }

        if (active)
        {
            if (popInDuration <= 0f)
            {
                ApplyVisualStateImmediate(true);
            }
            else
            {
                _transitionRoutine = StartCoroutine(PopInRoutine());
            }
        }
        else
        {
            if (popOutDuration <= 0f)
            {
                ApplyVisualStateImmediate(false);
            }
            else
            {
                _transitionRoutine = StartCoroutine(PopOutRoutine());
            }
        }
    }

    /// <summary>
    /// Aggiorna il colore del pallino a runtime.
    /// </summary>
    public void SetColor(Color color)
    {
        EnsureInitialized();
        dotColor = color;
        overrideImageColor = true;
        if (dotImage != null)
        {
            dotImage.color = dotColor;
        }
    }

    private void ApplyVisualStateImmediate(bool visible)
    {
        if (dotImage == null) return;

        if (overrideImageColor)
        {
            dotImage.color = dotColor;
        }

        dotImage.rectTransform.localScale = visible ? _baseScale : Vector3.zero;
        dotImage.enabled = visible;
    }

    private IEnumerator PopInRoutine()
    {
        dotImage.enabled = true;
        Transform target = dotImage.rectTransform;
        target.localScale = Vector3.zero;

        float elapsed = 0f;
        float split = 0.65f;

        while (elapsed < popInDuration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / popInDuration);

            float scaleFactor;
            if (popInOvershoot <= 1.001f)
            {
                // Ease-out cubico semplice senza rimbalzo.
                float inv = 1f - t;
                scaleFactor = 1f - inv * inv * inv;
            }
            else if (t < split)
            {
                // Salita rapida da 0 fino all'overshoot.
                float subT = t / split;
                float inv = 1f - subT;
                scaleFactor = Mathf.LerpUnclamped(0f, popInOvershoot, 1f - inv * inv * inv);
            }
            else
            {
                // Assestamento morbido dall'overshoot a 1.
                float subT = (t - split) / (1f - split);
                float smooth = subT * subT * (3f - 2f * subT);
                scaleFactor = Mathf.LerpUnclamped(popInOvershoot, 1f, smooth);
            }

            target.localScale = _baseScale * scaleFactor;
            yield return null;
        }

        target.localScale = _baseScale;
        _transitionRoutine = null;
    }

    private IEnumerator PopOutRoutine()
    {
        Transform target = dotImage.rectTransform;
        Vector3 startScale = target.localScale;
        float elapsed = 0f;

        while (elapsed < popOutDuration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / popOutDuration);
            float eased = t * t;
            target.localScale = Vector3.LerpUnclamped(startScale, Vector3.zero, eased);
            yield return null;
        }

        target.localScale = Vector3.zero;
        dotImage.enabled = false;
        _transitionRoutine = null;
    }
}
