using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Indicatore HUD minimale per le sonde in viaggio, posizionato nel container in basso a sinistra.
/// Identico nello stile e nelle animazioni a StationConstructionHUDItemUI:
/// - Da chiuso è un bottone 80x80 con sfondo scuro, anello base e icona sonda in #0087FF,
///   più un anello radiale dinamico (#CA41FF) che si riempie con il tempo di viaggio.
/// - Al click si espande verso destra mostrando il timer (#0087FF) e, all'estrema destra,
///   un tasto circolare 60x60 (#0087FF) con icona pin di posizione nera che porta alla
///   destinazione della sonda nella Mappa 3D e apre il pannello del settore.
/// - Quando la sonda arriva a destinazione la pillola si chiude e la notifica di arrivo
///   apre direttamente DroneResultPopup.
/// </summary>
[RequireComponent(typeof(LayoutElement))]
public class ProbeMissionHUDItemUI : MonoBehaviour
{
    public static readonly Color DefaultAccentColor = new Color(0f, 135f / 255f, 1f, 1f);          // #0087FF
    public static readonly Color DefaultProgressColor = new Color(202f / 255f, 65f / 255f, 1f, 1f); // #CA41FF

    [Header("UI References")]
    public Image borderImage;
    public Image backgroundImage;
    public Image iconImage;
    public Image progressRingImage;
    public TextMeshProUGUI timerText;
    public Button toggleButton;
    public Button destinationButton;
    public Image destinationButtonImage;
    public Image destinationPinIcon;

    [Header("Colors")]
    public Color accentColor = new Color(0f, 135f / 255f, 1f, 1f);          // #0087FF
    public Color progressRingColor = new Color(202f / 255f, 65f / 255f, 1f, 1f); // #CA41FF
    public Color backgroundColor = Color.black;

    [Header("Dimensions")]
    public float collapsedWidth = 80f;
    public float expandedWidth = 264f;
    public float itemHeight = 80f;
    public float destinationButtonSize = 60f;
    public float destinationButtonRightPadding = 10f;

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
    public float slideDistance = 32f;
    public UIButtonEntranceAnimator.SlideDirection slideDirection = UIButtonEntranceAnimator.SlideDirection.Auto;
    public float startScale = 0.94f;

    private static Sprite _cachedPinSprite;

    private DroneManager.ActiveDrone _drone;
    private LayoutElement _layoutElement;
    private RectTransform _rectTransform;
    private CanvasGroup _rootCanvasGroup;
    private CanvasGroup _timerCanvasGroup;
    private CanvasGroup _destinationBtnCanvasGroup;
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

    public int SlotIndex => _drone != null ? _drone.slotIndex : -1;
    public DroneManager.ActiveDrone ActiveDrone => _drone;
    public bool IsExiting => _isExiting;
    public bool IsExpanded => _isExpanded;

    public void Setup(DroneManager.ActiveDrone drone)
    {
        _drone = drone;
        _isExiting = false;
        _isExpanded = false;
        _autoCollapseTimer = 0f;

        EnsureReferences();

        _currentWidth = collapsedWidth;
        ApplyLayoutSize(collapsedWidth, itemHeight);

        SetupVisuals();

        // Stato iniziale: bottone 80x80 chiuso, timer e tasto destinazione nascosti, anello dinamico visibile
        if (_timerCanvasGroup != null) _timerCanvasGroup.alpha = 0f;
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (_destinationBtnCanvasGroup != null)
        {
            _destinationBtnCanvasGroup.alpha = 0f;
            _destinationBtnCanvasGroup.interactable = false;
            _destinationBtnCanvasGroup.blocksRaycasts = false;
        }
        if (destinationButton != null) destinationButton.gameObject.SetActive(false);

        if (_progressRingCanvasGroup != null) _progressRingCanvasGroup.alpha = 1f;
        if (progressRingImage != null)
        {
            _currentFill = GetProgressNormalized(DateTime.UtcNow);
            progressRingImage.fillAmount = _currentFill;
        }

        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveAllListeners();
            toggleButton.onClick.AddListener(OnToggleClicked);
            toggleButton.interactable = true;
        }

        if (destinationButton != null)
        {
            destinationButton.onClick.RemoveAllListeners();
            destinationButton.onClick.AddListener(OnDestinationClicked);
            destinationButton.interactable = true;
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

    public void UpdateDroneReference(DroneManager.ActiveDrone drone)
    {
        _drone = drone;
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
                GameObject prObj = new GameObject("ProgressRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                prObj.transform.SetParent(transform, false);
                progressRingImage = prObj.GetComponent<Image>();
                Sprite ringSprite = Resources.Load<Sprite>("Button_circle");
                if (ringSprite != null) progressRingImage.sprite = ringSprite;
                progressRingImage.raycastTarget = false;
            }
        }

        if (progressRingImage != null)
        {
            progressRingImage.type = Image.Type.Filled;
            progressRingImage.fillMethod = Image.FillMethod.Radial360;
            progressRingImage.fillOrigin = (int)Image.Origin360.Top;
            progressRingImage.fillClockwise = true;
            progressRingImage.raycastTarget = false;
            _progressRingCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(progressRingImage.gameObject);
        }

        if (destinationButton == null)
        {
            Transform destTr = transform.Find("DestinationButton");
            if (destTr != null)
            {
                destinationButton = destTr.GetComponent<Button>();
                destinationButtonImage = destTr.GetComponent<Image>();
                Transform pinTr = destTr.Find("PinIcon");
                if (pinTr != null) destinationPinIcon = pinTr.GetComponent<Image>();
            }
            else
            {
                GameObject destObj = new GameObject("DestinationButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                destObj.transform.SetParent(transform, false);
                destinationButtonImage = destObj.GetComponent<Image>();
                Sprite circleSprite = Resources.Load<Sprite>("FilledCircle");
                if (circleSprite != null) destinationButtonImage.sprite = circleSprite;
                destinationButtonImage.preserveAspect = true;
                destinationButtonImage.raycastTarget = true;

                destinationButton = destObj.GetComponent<Button>();
                destinationButton.transition = Selectable.Transition.None;
                destinationButton.targetGraphic = destinationButtonImage;

                GameObject pinObj = new GameObject("PinIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                pinObj.transform.SetParent(destObj.transform, false);
                RectTransform pinRt = pinObj.GetComponent<RectTransform>();
                pinRt.anchorMin = new Vector2(0.5f, 0.5f);
                pinRt.anchorMax = new Vector2(0.5f, 0.5f);
                pinRt.pivot = new Vector2(0.5f, 0.5f);
                pinRt.anchoredPosition = Vector2.zero;
                pinRt.sizeDelta = new Vector2(32f, 32f);

                destinationPinIcon = pinObj.GetComponent<Image>();
                destinationPinIcon.preserveAspect = true;
                destinationPinIcon.raycastTarget = false;
            }
        }

        if (destinationButton != null)
        {
            _destinationBtnCanvasGroup = UIButtonEntranceAnimator.GetOrAddCanvasGroup(destinationButton.gameObject);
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

    private void ConfigureGeometryForPillExpansion()
    {
        if (backgroundImage != null)
        {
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
            float rightReserve = destinationButtonSize + destinationButtonRightPadding + 8f;
            timerRt.anchoredPosition = new Vector2(leftOffset, 0f);
            timerRt.sizeDelta = new Vector2(Mathf.Max(60f, expandedWidth - leftOffset - rightReserve), 40f);
            timerText.alignment = TextAlignmentOptions.Left;
            timerText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        if (destinationButton != null)
        {
            RectTransform destRt = destinationButton.GetComponent<RectTransform>();
            destRt.anchorMin = new Vector2(1f, 0.5f);
            destRt.anchorMax = new Vector2(1f, 0.5f);
            destRt.pivot = new Vector2(1f, 0.5f);
            destRt.anchoredPosition = new Vector2(-destinationButtonRightPadding, 0f);
            destRt.sizeDelta = new Vector2(destinationButtonSize, destinationButtonSize);
        }
    }

    private void SetupVisuals()
    {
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

            if (iconImage.sprite == null)
            {
                Sprite loadedSprite = Resources.Load<Sprite>("Icons/satellite");
                if (loadedSprite == null) loadedSprite = Resources.Load<Sprite>("satellite");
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

        if (destinationButtonImage != null)
        {
            RemoveThemedElement(destinationButtonImage.gameObject);
            destinationButtonImage.color = accentColor;
            if (destinationButtonImage.sprite == null)
            {
                Sprite circleSprite = Resources.Load<Sprite>("FilledCircle");
                if (circleSprite != null) destinationButtonImage.sprite = circleSprite;
            }
        }

        if (destinationPinIcon != null)
        {
            RemoveThemedElement(destinationPinIcon.gameObject);
            if (destinationPinIcon.sprite == null)
            {
                destinationPinIcon.sprite = GetOrCreateLocationPinSprite();
            }
            destinationPinIcon.color = Color.black;
            destinationPinIcon.preserveAspect = true;
            destinationPinIcon.raycastTarget = false;
        }

        UpdateTimerDisplay(DateTime.UtcNow);
    }

    /// <summary>
    /// Genera uno sprite anti-aliased di un pin di posizione a goccia (stile Google Maps) con punta verso il basso.
    /// </summary>
    private static Sprite GetOrCreateLocationPinSprite()
    {
        if (_cachedPinSprite != null) return _cachedPinSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];

        // Geometria normalizzata in [-1, 1] x [-1, 1]
        // Testa circolare in alto + triangolo/goccia che scende verso la punta in basso
        Vector2 center = new Vector2(0f, 0.24f);
        float headRadius = 0.50f;
        float tipY = -0.82f;
        float holeRadius = 0.19f;

        // Punti di tangenza tra il cerchio superiore e la punta (0, tipY)
        float dy = center.y - tipY;
        float sinA = Mathf.Clamp(headRadius / dy, -1f, 1f);
        float cosA = Mathf.Sqrt(Mathf.Max(0f, 1f - sinA * sinA));
        float tangX = headRadius * cosA;
        float tangY = center.y - headRadius * sinA;

        Vector2 tip = new Vector2(0f, tipY);
        Vector2 leftTang = new Vector2(-tangX, tangY);
        Vector2 rightTang = new Vector2(tangX, tangY);

        for (int y = 0; y < size; y++)
        {
            float py = ((y + 0.5f) / size) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float px = ((x + 0.5f) / size) * 2f - 1f;
                Vector2 p = new Vector2(px, py);

                // Distanza dal cerchio della testa
                float dCircle = Vector2.Distance(p, center) - headRadius;

                // Distanza dal triangolo inferiore (tip, leftTang, rightTang)
                float dTri = SignedDistanceTriangle(p, tip, rightTang, leftTang);

                // Unione fluida di testa e coda
                float dShape = Mathf.Min(dCircle, dTri);

                // Foro circolare interno al pin
                float dHole = Vector2.Distance(p, center) - holeRadius;
                float dFinal = Mathf.Max(dShape, -dHole);

                // Anti-aliasing ~1.5px
                float aa = 3.0f / size;
                float alpha = Mathf.Clamp01(0.5f - dFinal / aa);
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        _cachedPinSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        _cachedPinSprite.name = "ProceduralLocationPin";
        return _cachedPinSprite;
    }

    private static float SignedDistanceTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
    {
        Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
        Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;

        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));

        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        Vector2 d0 = new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x));
        Vector2 d1 = new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x));
        Vector2 d2 = new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x));

        Vector2 d = new Vector2(
            Mathf.Min(d0.x, Mathf.Min(d1.x, d2.x)),
            Mathf.Min(d0.y, Mathf.Min(d1.y, d2.y))
        );
        return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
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
        if (_isExiting || _drone == null) return;

        DateTime nowUtc = DateTime.UtcNow;
        UpdateTimerDisplay(nowUtc);
        UpdateProgressRing(nowUtc);

        if (_isExpanded && _toggleRoutine == null && autoCollapseDelaySeconds > 0f)
        {
            _autoCollapseTimer += Time.unscaledDeltaTime;
            if (_autoCollapseTimer >= autoCollapseDelaySeconds)
            {
                Collapse();
            }
        }
    }

    private float GetProgressNormalized(DateTime nowUtc)
    {
        if (_drone == null) return 0f;
        double totalSec = Math.Max(1.0, (_drone.returnTime - _drone.launchTime).TotalSeconds);
        double elapsedSec = Math.Max(0.0, (nowUtc - _drone.launchTime).TotalSeconds);
        return Mathf.Clamp01((float)(elapsedSec / totalSec));
    }

    private void UpdateProgressRing(DateTime nowUtc)
    {
        if (progressRingImage == null || _drone == null) return;

        float targetFill = GetProgressNormalized(nowUtc);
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

    private void UpdateTimerDisplay(DateTime nowUtc)
    {
        if (timerText == null || _drone == null) return;

        TimeSpan remaining = _drone.returnTime - nowUtc;
        if (remaining.TotalSeconds <= 0.0)
        {
            timerText.text = "00:00";
        }
        else if (remaining.TotalHours >= 1.0)
        {
            timerText.text = $"{(int)remaining.TotalHours:D2}:{remaining.Minutes:D2}:{remaining.Seconds:D2}";
        }
        else
        {
            timerText.text = $"{remaining.Minutes:D2}:{remaining.Seconds:D2}";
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

    private void OnDestinationClicked()
    {
        if (_isExiting || _drone == null || _drone.targetData == null) return;

        _autoCollapseTimer = 0f;
        SectorTargetSO target = _drone.targetData;

        bool alreadyInMap = (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen)
                         || (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsInHoloMapMode);

        if (alreadyInMap)
        {
            if (HolographicMap3DController.Instance != null)
            {
                HolographicMap3DController.Instance.FocusOnSector(target);
            }
            return;
        }

        // Se la mappa non è aperta, la apriamo e al completamento facciamo focus sul settore destinazione
        if (ProbeMissionHUDManager.Instance != null)
        {
            ProbeMissionHUDManager.Instance.OpenMapAndFocusSector(target);
        }
        else if (HolographicMap3DController.Instance != null)
        {
            HolographicMap3DController.Instance.EnterFullscreenMapMode(fadeHUD: true, prepareForEntryZoom: false);
            HolographicMap3DController.Instance.FocusOnSector(target);
        }
    }

    public void Expand()
    {
        if (_isExiting || _isExpanded) return;

        if (ProbeMissionHUDManager.Instance != null)
        {
            ProbeMissionHUDManager.Instance.CollapseAllExcept(this);
        }

        _isExpanded = true;
        _autoCollapseTimer = 0f;

        if (timerText != null)
        {
            timerText.gameObject.SetActive(true);
            UpdateTimerDisplay(DateTime.UtcNow);
        }

        if (destinationButton != null)
        {
            destinationButton.gameObject.SetActive(true);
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

        float startDestAlpha = _destinationBtnCanvasGroup != null ? _destinationBtnCanvasGroup.alpha : (expand ? 0f : 1f);
        float targetDestAlpha = expand ? 1f : 0f;

        float startRingAlpha = _progressRingCanvasGroup != null ? _progressRingCanvasGroup.alpha : (expand ? 1f : 0f);
        float targetRingAlpha = expand ? 0f : 1f;

        if (!expand && _destinationBtnCanvasGroup != null)
        {
            _destinationBtnCanvasGroup.interactable = false;
            _destinationBtnCanvasGroup.blocksRaycasts = false;
        }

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
                float ringT = Mathf.Clamp01(t / 0.45f);
                if (_progressRingCanvasGroup != null)
                {
                    _progressRingCanvasGroup.alpha = Mathf.Lerp(startRingAlpha, targetRingAlpha, ringT);
                }

                float contentDenom = Mathf.Max(0.05f, 1f - contentFadeStartNormalized);
                float contentT = Mathf.Clamp01((t - contentFadeStartNormalized) / contentDenom);
                if (_timerCanvasGroup != null)
                {
                    _timerCanvasGroup.alpha = Mathf.Lerp(startTimerAlpha, targetTimerAlpha, contentT);
                }
                if (_destinationBtnCanvasGroup != null)
                {
                    _destinationBtnCanvasGroup.alpha = Mathf.Lerp(startDestAlpha, targetDestAlpha, contentT);
                }
            }
            else
            {
                float contentT = Mathf.Clamp01(t / 0.45f);
                if (_timerCanvasGroup != null)
                {
                    _timerCanvasGroup.alpha = Mathf.Lerp(startTimerAlpha, targetTimerAlpha, contentT);
                }
                if (_destinationBtnCanvasGroup != null)
                {
                    _destinationBtnCanvasGroup.alpha = Mathf.Lerp(startDestAlpha, targetDestAlpha, contentT);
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
        if (_destinationBtnCanvasGroup != null)
        {
            _destinationBtnCanvasGroup.alpha = targetDestAlpha;
            _destinationBtnCanvasGroup.interactable = expand;
            _destinationBtnCanvasGroup.blocksRaycasts = expand;
        }
        if (_progressRingCanvasGroup != null) _progressRingCanvasGroup.alpha = targetRingAlpha;

        if (!expand)
        {
            if (timerText != null) timerText.gameObject.SetActive(false);
            if (destinationButton != null) destinationButton.gameObject.SetActive(false);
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
        if (destinationButton != null) destinationButton.interactable = false;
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
