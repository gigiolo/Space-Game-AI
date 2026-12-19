using UnityEngine;

/// <summary>
/// Adatta dinamicamente il Field of View verticale della Camera 3D in base all'aspect ratio:
/// su schermi stretti/tall (19.5:9, 21:9) preserva il FOV orizzontale minimo per non tagliare
/// pianeti, anelli o stazioni ai bordi; su schermi più larghi (4:3, foldable 1:1) mantiene
/// il FOV verticale di riferimento per preservare lo spazio tra Top HUD e Bottom HUD.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraAspectFitter : MonoBehaviour
{
    [Header("Riferimento Inquadratura")]
    [Tooltip("Aspect ratio di riferimento (default 9:16 = 0.5625). Se <= 0 usa 9:16.")]
    [SerializeField] private float referenceAspect = 9f / 16f;

    [Tooltip("FOV verticale di riferimento sull'aspect 9:16 (se <= 0 acquisisce quello iniziale della Camera).")]
    [SerializeField] private float referenceVerticalFov = 0f;

    [Tooltip("FOV verticale massimo consentito su schermi ultra-tall per evitare distorsione prospettica.")]
    [Range(60f, 95f)]
    [SerializeField] private float maxVerticalFov = 82f;

    private Camera _camera;
    private int _lastWidth = -1;
    private int _lastHeight = -1;
    private float _lastAspect = -1f;

    private void Awake()
    {
        _camera = GetComponent<Camera>();
        if (_camera != null && referenceVerticalFov <= 0f)
        {
            referenceVerticalFov = _camera.fieldOfView;
        }
        ApplyIfNeeded(force: true);
    }

    private void OnEnable()
    {
        if (_camera == null)
            _camera = GetComponent<Camera>();

        ApplyIfNeeded(force: true);
    }

    private void LateUpdate()
    {
        ApplyIfNeeded(force: false);
    }

    /// <summary>
    /// Aggiorna il FOV solo quando cambiano dimensioni schermo o aspect ratio della Camera.
    /// </summary>
    public void ApplyIfNeeded(bool force = false)
    {
        if (_camera == null || _camera.orthographic)
            return;

        int w = Screen.width;
        int h = Screen.height;
        float aspect = _camera.aspect;

        if (!force && w == _lastWidth && h == _lastHeight && Mathf.Approximately(aspect, _lastAspect))
            return;

        _lastWidth = w;
        _lastHeight = h;
        _lastAspect = aspect;

        if (referenceVerticalFov <= 0f)
            referenceVerticalFov = _camera.fieldOfView;

        float targetFov = ComputeAdaptiveVerticalFov(aspect, referenceAspect, referenceVerticalFov, maxVerticalFov);
        if (!Mathf.Approximately(_camera.fieldOfView, targetFov))
        {
            _camera.fieldOfView = targetFov;
        }
    }

    /// <summary>
    /// Calcola il Vertical FOV necessario a garantire almeno il FOV orizzontale di riferimento
    /// su schermi più stretti di referenceAspect, mantenendo invariato referenceVerticalFov su schermi più larghi.
    /// </summary>
    public static float ComputeAdaptiveVerticalFov(
        float currentAspect,
        float refAspect = 9f / 16f,
        float refVerticalFovDeg = 60f,
        float maxVerticalFovDeg = 82f)
    {
        if (currentAspect <= 0.001f || refAspect <= 0.001f || refVerticalFovDeg <= 0.001f)
            return refVerticalFovDeg;

        if (currentAspect >= refAspect)
            return refVerticalFovDeg;

        float halfRefVertRad = refVerticalFovDeg * 0.5f * Mathf.Deg2Rad;
        float tanHalfHoriz = Mathf.Tan(halfRefVertRad) * refAspect;
        float halfNewVertRad = Mathf.Atan(tanHalfHoriz / currentAspect);
        float newVertDeg = halfNewVertRad * 2f * Mathf.Rad2Deg;

        return Mathf.Clamp(newVertDeg, refVerticalFovDeg, Mathf.Max(refVerticalFovDeg, maxVerticalFovDeg));
    }
}
