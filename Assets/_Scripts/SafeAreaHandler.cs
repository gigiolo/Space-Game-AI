using UnityEngine;

/// <summary>
/// Adatta il RectTransform alla Safe Area del dispositivo (notch, Dynamic Island,
/// punch-hole, gesture bar e transizioni foldable) senza allocazioni in Update.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class SafeAreaHandler : MonoBehaviour
{
    [Header("Lati Safe Area")]
    [SerializeField] private bool applyLeft = true;
    [SerializeField] private bool applyRight = true;
    [SerializeField] private bool applyBottom = true;
    [SerializeField] private bool applyTop = true;

    [Header("Opzioni")]
    [Tooltip("Azzera offsetMin/offsetMax dopo aver applicato gli anchor della Safe Area.")]
    [SerializeField] private bool resetOffsetsOnRefresh = true;
    [SerializeField] private bool verboseLog = false;

    private RectTransform _rectTransform;
    private Rect _lastSafeArea = Rect.zero;
    private Vector2Int _lastScreenSize = Vector2Int.zero;
    private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;
    private bool _isRefreshing;

    private static readonly Vector3[] s_CornersBuffer = new Vector3[4];

    private void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();
        Refresh();
    }

    private void OnEnable()
    {
        if (_rectTransform == null)
            _rectTransform = GetComponent<RectTransform>();

        RefreshIfNeeded();
    }

    private void Update()
    {
        RefreshIfNeeded();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (!_isRefreshing && isActiveAndEnabled)
            RefreshIfNeeded();
    }

    private void RefreshIfNeeded()
    {
        if (_lastSafeArea != Screen.safeArea ||
            _lastScreenSize.x != Screen.width ||
            _lastScreenSize.y != Screen.height ||
            _lastOrientation != Screen.orientation)
        {
            Refresh();
        }
    }

    /// <summary>
    /// Ricalcola e applica subito gli anchor della Safe Area al RectTransform corrente.
    /// </summary>
    public void Refresh()
    {
        if (_rectTransform == null)
            _rectTransform = GetComponent<RectTransform>();

        if (_rectTransform == null || Screen.width <= 0 || Screen.height <= 0)
            return;

        Rect safeArea = Screen.safeArea;
        if (safeArea.width <= 0f || safeArea.height <= 0f)
            safeArea = new Rect(0f, 0f, Screen.width, Screen.height);

        _lastSafeArea = safeArea;
        _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
        _lastOrientation = Screen.orientation;

        ComputeNormalizedSafeAnchors(
            safeArea,
            Screen.width,
            Screen.height,
            applyLeft,
            applyRight,
            applyBottom,
            applyTop,
            out Vector2 anchorMin,
            out Vector2 anchorMax);

        _isRefreshing = true;
        try
        {
            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;

            if (resetOffsetsOnRefresh)
            {
                _rectTransform.offsetMin = Vector2.zero;
                _rectTransform.offsetMax = Vector2.zero;
            }
        }
        finally
        {
            _isRefreshing = false;
        }

        if (verboseLog)
        {
            Debug.Log($"[SafeAreaHandler] SafeArea={safeArea} Screen={Screen.width}x{Screen.height} Anchors=({anchorMin}, {anchorMax})");
        }
    }

    /// <summary>
    /// Converte una Safe Area in pixel negli anchor normalizzati [0..1] in base ai lati abilitati.
    /// </summary>
    public static void ComputeNormalizedSafeAnchors(
        Rect safeArea,
        int screenWidth,
        int screenHeight,
        bool clampLeft,
        bool clampRight,
        bool clampBottom,
        bool clampTop,
        out Vector2 anchorMin,
        out Vector2 anchorMax)
    {
        if (screenWidth <= 0 || screenHeight <= 0 || safeArea.width <= 0f || safeArea.height <= 0f)
        {
            anchorMin = Vector2.zero;
            anchorMax = Vector2.one;
            return;
        }

        float invW = 1f / screenWidth;
        float invH = 1f / screenHeight;

        float minX = clampLeft ? Mathf.Clamp01(safeArea.xMin * invW) : 0f;
        float minY = clampBottom ? Mathf.Clamp01(safeArea.yMin * invH) : 0f;
        float maxX = clampRight ? Mathf.Clamp01(safeArea.xMax * invW) : 1f;
        float maxY = clampTop ? Mathf.Clamp01(safeArea.yMax * invH) : 1f;

        if (maxX < minX) maxX = minX;
        if (maxY < minY) maxY = minY;

        anchorMin = new Vector2(minX, minY);
        anchorMax = new Vector2(maxX, maxY);
    }

    /// <summary>
    /// Mantiene un RectTransform in ScreenSpaceOverlay interamente dentro la Safe Area corrente.
    /// </summary>
    public static void ClampRectToSafeArea(RectTransform rect, float paddingPx = 8f)
    {
        if (rect == null || Screen.width <= 0 || Screen.height <= 0)
            return;

        Rect safe = Screen.safeArea;
        if (safe.width <= 0f || safe.height <= 0f)
            safe = new Rect(0f, 0f, Screen.width, Screen.height);

        rect.GetWorldCorners(s_CornersBuffer);

        float minX = s_CornersBuffer[0].x;
        float maxX = s_CornersBuffer[0].x;
        float minY = s_CornersBuffer[0].y;
        float maxY = s_CornersBuffer[0].y;

        for (int i = 1; i < 4; i++)
        {
            Vector3 c = s_CornersBuffer[i];
            if (c.x < minX) minX = c.x;
            if (c.x > maxX) maxX = c.x;
            if (c.y < minY) minY = c.y;
            if (c.y > maxY) maxY = c.y;
        }

        float allowedMinX = safe.xMin + paddingPx;
        float allowedMaxX = safe.xMax - paddingPx;
        float allowedMinY = safe.yMin + paddingPx;
        float allowedMaxY = safe.yMax - paddingPx;

        float dx = 0f;
        float dy = 0f;

        float width = maxX - minX;
        if (allowedMaxX - allowedMinX < width)
        {
            dx = ((allowedMinX + allowedMaxX) * 0.5f) - ((minX + maxX) * 0.5f);
        }
        else if (minX < allowedMinX)
        {
            dx = allowedMinX - minX;
        }
        else if (maxX > allowedMaxX)
        {
            dx = allowedMaxX - maxX;
        }

        float height = maxY - minY;
        if (allowedMaxY - allowedMinY < height)
        {
            dy = ((allowedMinY + allowedMaxY) * 0.5f) - ((minY + maxY) * 0.5f);
        }
        else if (minY < allowedMinY)
        {
            dy = allowedMinY - minY;
        }
        else if (maxY > allowedMaxY)
        {
            dy = allowedMaxY - maxY;
        }

        if (dx != 0f || dy != 0f)
        {
            Vector3 pos = rect.position;
            pos.x += dx;
            pos.y += dy;
            rect.position = pos;
        }
    }
}
