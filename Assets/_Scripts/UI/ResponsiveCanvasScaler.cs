using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adatta automaticamente CanvasScaler tra smartphone 16:9, schermi tall (19.5:9 / 21:9),
/// tablet 4:3 (3:4 portrait) e foldable (~1:1) garantendo che l'area logica del Canvas
/// non scenda mai sotto la ReferenceResolution né in larghezza né in altezza.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasScaler))]
public class ResponsiveCanvasScaler : MonoBehaviour
{
    [Header("Soglia Aspect Ratio")]
    [Tooltip("Aspect ratio di riferimento opzionale (<= 0 usa automaticamente referenceResolution.x / referenceResolution.y).")]
    [SerializeField] private float overrideReferenceAspect = 0f;

    [Tooltip("MatchWidthOrHeight applicato quando lo schermo è più stretto del riferimento (es. 19.5:9, 21:9).")]
    [Range(0f, 1f)]
    [SerializeField] private float narrowMatch = 0f;

    [Tooltip("MatchWidthOrHeight applicato quando lo schermo è più largo del riferimento (es. tablet 4:3, foldable 1:1).")]
    [Range(0f, 1f)]
    [SerializeField] private float wideMatch = 1f;

    private CanvasScaler _scaler;
    private int _lastWidth = -1;
    private int _lastHeight = -1;
    private Vector2 _lastRefResolution = Vector2.zero;

    private void Awake()
    {
        _scaler = GetComponent<CanvasScaler>();
        RefreshIfNeeded(force: true);
    }

    private void OnEnable()
    {
        if (_scaler == null)
            _scaler = GetComponent<CanvasScaler>();

        RefreshIfNeeded(force: true);
    }

    private void Update()
    {
        RefreshIfNeeded(force: false);
    }

    /// <summary>
    /// Ricalcola il matchWidthOrHeight solo quando cambiano dimensioni schermo o risoluzione di riferimento.
    /// </summary>
    public void RefreshIfNeeded(bool force = false)
    {
        if (_scaler == null || _scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            return;

        int w = Screen.width;
        int h = Screen.height;
        if (w <= 0 || h <= 0)
            return;

        Vector2 refRes = _scaler.referenceResolution;
        if (!force && w == _lastWidth && h == _lastHeight && refRes == _lastRefResolution)
            return;

        _lastWidth = w;
        _lastHeight = h;
        _lastRefResolution = refRes;

        float refAspect = overrideReferenceAspect > 0f
            ? overrideReferenceAspect
            : (refRes.y > 0f ? refRes.x / refRes.y : 9f / 16f);

        float currentAspect = (float)w / h;
        float match = ComputeAdaptiveMatch(currentAspect, refAspect, narrowMatch, wideMatch);

        _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        if (!Mathf.Approximately(_scaler.matchWidthOrHeight, match))
        {
            _scaler.matchWidthOrHeight = match;
        }
    }

    /// <summary>
    /// Restituisce narrowMatch (default 0 = Match Width) se lo schermo è stretto/tall,
    /// oppure wideMatch (default 1 = Match Height) se lo schermo è più largo del riferimento.
    /// In questo modo la risoluzione logica del Canvas è sempre >= ReferenceResolution su entrambi gli assi.
    /// </summary>
    public static float ComputeAdaptiveMatch(
        float currentAspect,
        float referenceAspect = 9f / 16f,
        float narrowScreenMatch = 0f,
        float wideScreenMatch = 1f)
    {
        if (currentAspect <= 0f || referenceAspect <= 0f)
            return narrowScreenMatch;

        return currentAspect <= referenceAspect + 0.001f
            ? narrowScreenMatch
            : wideScreenMatch;
    }
}
