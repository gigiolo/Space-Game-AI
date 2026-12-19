// --- File: _Scripts\UI\ScreenFadeOverlay.cs ---
using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System;

/// <summary>
/// Gestore della dissolvenza a schermo intero (Fade to Black / Fade from Black).
/// Crea un overlay nero puro a priorità assoluta di rendering per transizioni cinematiche
/// fluide e prive di stacchi visivi tra scene e modalità di gioco.
/// </summary>
public class ScreenFadeOverlay : MonoBehaviour
{
    private static bool _isApplicationQuitting = false;
    private static ScreenFadeOverlay _instance;
    public static ScreenFadeOverlay Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<ScreenFadeOverlay>();
                if (_instance == null && Application.isPlaying)
                {
                    GameObject go = new GameObject("ScreenFadeOverlay");
                    _instance = go.AddComponent<ScreenFadeOverlay>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
        private set { _instance = value; }
    }

    [Header("Componenti Overlay")]
    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private Image _fadeImage;
    private Coroutine _activeFadeRoutine;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        _isApplicationQuitting = false;
        DontDestroyOnLoad(gameObject);
        EnsureInitialized();
    }

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void EnsureInitialized()
    {
        if (_canvas != null)
        {
            if (!_canvas.enabled) _canvas.enabled = true;
            return;
        }

        // Configura il Canvas a schermo intero con sorting order massimo
        _canvas = gameObject.GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.enabled = true;
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 32760; // Davanti a qualsiasi UI o elemento 3D

        var scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        if (gameObject.GetComponent<ResponsiveCanvasScaler>() == null)
        {
            gameObject.AddComponent<ResponsiveCanvasScaler>();
        }

        var raycaster = gameObject.GetComponent<GraphicRaycaster>();
        if (raycaster == null) gameObject.AddComponent<GraphicRaycaster>();

        _canvasGroup = gameObject.GetComponent<CanvasGroup>();
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;

        // Immagine nera pura a tutto schermo
        Transform imgTrans = transform.Find("BlackScreenImage");
        if (imgTrans != null)
        {
            _fadeImage = imgTrans.GetComponent<Image>();
        }
        else
        {
            GameObject imgGo = new GameObject("BlackScreenImage", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(transform, false);
            RectTransform rt = imgGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _fadeImage = imgGo.GetComponent<Image>();
            _fadeImage.color = Color.black;
            _fadeImage.raycastTarget = false;
        }
    }

    public void SetAlpha(float alpha)
    {
        EnsureInitialized();
        if (_canvas != null) _canvas.enabled = (alpha > 0.001f);
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = alpha;
            _canvasGroup.blocksRaycasts = (alpha > 0.01f);
        }
    }

    /// <summary>
    /// Esegue una dissolvenza rapida verso il nero.
    /// </summary>
    public void FadeToBlack(float duration = 0.22f, Action onComplete = null)
    {
        EnsureInitialized();
        if (_activeFadeRoutine != null) StopCoroutine(_activeFadeRoutine);
        _activeFadeRoutine = StartCoroutine(FadeRoutine(1f, duration, onComplete));
    }

    /// <summary>
    /// Esegue una dissolvenza dal nero verso la trasparenza (rivelando la nuova visuale).
    /// </summary>
    public void FadeFromBlack(float duration = 0.25f, Action onComplete = null)
    {
        EnsureInitialized();
        if (_activeFadeRoutine != null) StopCoroutine(_activeFadeRoutine);
        _activeFadeRoutine = StartCoroutine(FadeRoutine(0f, duration, onComplete));
    }

    public IEnumerator FadeToBlackRoutine(float duration = 0.22f)
    {
        EnsureInitialized();
        if (_activeFadeRoutine != null) StopCoroutine(_activeFadeRoutine);
        yield return StartCoroutine(FadeRoutine(1f, duration, null));
    }

    public IEnumerator FadeFromBlackRoutine(float duration = 0.25f)
    {
        EnsureInitialized();
        if (_activeFadeRoutine != null) StopCoroutine(_activeFadeRoutine);
        yield return StartCoroutine(FadeRoutine(0f, duration, null));
    }

    private IEnumerator FadeRoutine(float targetAlpha, float duration, Action onComplete)
    {
        EnsureInitialized();
        if (_canvas != null && !_canvas.enabled) _canvas.enabled = true;
        if (_canvasGroup == null) yield break;

        float startAlpha = _canvasGroup.alpha;
        if (targetAlpha > 0.01f) _canvasGroup.blocksRaycasts = true;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            _canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        _canvasGroup.alpha = targetAlpha;
        _canvasGroup.blocksRaycasts = (targetAlpha > 0.01f);
        if (_canvas != null) _canvas.enabled = (targetAlpha > 0.001f);
        _activeFadeRoutine = null;
        onComplete?.Invoke();
    }
}
