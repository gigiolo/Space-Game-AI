// --- File: _Scripts\PlanetStatusPopup.cs ---
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using TMPro;
using BreakInfinity;

public class PlanetStatusPopup : MonoBehaviour
{
    [Header("--- UI References (Base) ---")]
    public GameObject contentPanel;
    public Animator popupAnimator;
    public RectTransform windowRect;
    public RectTransform contentAreaRect;
    public UIBorderSyncer borderSyncer;

    [Header("--- 1. Carousel Zone ---")]
    public RectTransform carouselAreaRect;
    public Button prevButton;
    public Button nextButton;
    public Image planetIcon;
    [SerializeField] private Color unlockedPlanetIconColor = Color.white;
    [SerializeField] private Color lockedPlanetIconColor = new Color(0.32f, 0.35f, 0.42f, 0.90f);
    public TextMeshProUGUI planetNameText;
    [FormerlySerializedAs("descriptionText")]
    public TextMeshProUGUI statusBadgeText;

    [Header("--- Carousel Animation & Swipe ---")]
    [SerializeField] private float slideTransitionDuration = 0.18f;
    [SerializeField] private float slideOffsetPixels = 85f;
    [SerializeField] private float swipeThresholdPixels = 45f;

    [Header("--- 2. Planet Intel Card ---")]
    public RectTransform intelCardRect;
    public TextMeshProUGUI intelHeaderText;
    public TextMeshProUGUI multiplierText;
    public TextMeshProUGUI intelContextText;

    [Header("--- 3. Wormhole Gate Card ---")]
    public RectTransform wormholeCardRect;
    public TextMeshProUGUI wormholeHeaderText;
    public TextMeshProUGUI planetValueText;
    public Slider launchProgressBar;
    public Image launchBarFillImage;
    public TextMeshProUGUI progressText;
    public TextMeshProUGUI wormholeFormulaText;
    [SerializeField] private Color barChargingColor = new Color(0f, 0.78f, 1f, 1f);
    [SerializeField] private Color barReadyColor = new Color(0.15f, 0.92f, 0.48f, 1f);

    [Header("--- 4. Action Zone ---")]
    public Button mainActionButton;
    public TextMeshProUGUI mainActionText;
    public TextMeshProUGUI persistenceNoteText;

    // STATO INTERNO
    private bool _isOpenedByClick = false;
    private bool _listenersBound = false;
    private int _viewedPlanetIndex = 0;
    private Vector2 _basePlanetIconSize = new Vector2(190f, 190f);
    private Vector2 _basePlanetIconAnchoredPos = Vector2.zero;
    private bool _hasCachedBaseIconMetrics = false;
    private float _refreshTimer = 0f;
    private int _lastLayoutStateHash = -1;

    // Animazione scorrimento carosello
    private bool _isSliding = false;
    private float _slideTimer = 0f;
    private float _slideStartOffsetX = 0f;
    private float _dragOffsetX = 0f;
    private Color _currentTargetIconColor = Color.white;

    private const float ReferencePlanetIconPixels = 512f;
    private const float RefreshIntervalSeconds = 0.15f;

    private void Awake()
    {
        EnsureUIReferences();
        BindInteractiveControls();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;

        EnsureUIReferences();
        BindInteractiveControls();

        if (!_isOpenedByClick && Time.frameCount > 2)
        {
            InitializeViewedPlanetToTarget();
            _isSliding = false;
            _dragOffsetX = 0f;
            ResetPlanetIconOffset();
            _refreshTimer = 0f;
            RefreshAllUI(forceLayoutRebuild: true);
        }
    }

    private void Start()
    {
        EnsureUIReferences();
        BindInteractiveControls();

        if (contentPanel != null)
        {
            if (!_isOpenedByClick && Time.frameCount <= 2) contentPanel.SetActive(false);
            if (UIManager.Instance != null) UIManager.Instance.RegisterMenu(contentPanel);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureUIReferences();
    }
#endif

    /// <summary>
    /// Auto-risolve tutti i riferimenti UI dalla gerarchia del popup qualora uno slot risultasse mancante nell'Inspector.
    /// </summary>
    public void EnsureUIReferences()
    {
        if (contentPanel == null) contentPanel = gameObject;
        Transform root = contentPanel != null ? contentPanel.transform : transform;

        if (windowRect == null) windowRect = FindComponentByName<RectTransform>(root, "Window");
        if (contentAreaRect == null) contentAreaRect = FindComponentByName<RectTransform>(root, "Content_Area");
        if (borderSyncer == null) borderSyncer = root.GetComponentInChildren<UIBorderSyncer>(true);

        // 1. Carousel Zone
        if (carouselAreaRect == null) carouselAreaRect = FindComponentByName<RectTransform>(root, "Carousel_Area");
        if (prevButton == null) prevButton = FindComponentByName<Button>(root, "Btn_PrevPlanet");
        if (nextButton == null) nextButton = FindComponentByName<Button>(root, "Btn_NextPlanet");
        if (planetIcon == null) planetIcon = FindComponentByName<Image>(root, "Img_PlanetCenter");
        if (planetNameText == null) planetNameText = FindComponentByName<TextMeshProUGUI>(root, "Txt_PlanetName");
        if (statusBadgeText == null)
        {
            statusBadgeText = FindComponentByName<TextMeshProUGUI>(root, "Txt_PlanetStatusBadge");
            if (statusBadgeText == null) statusBadgeText = FindComponentByName<TextMeshProUGUI>(root, "PlanetDescription");
        }

        // 2. Planet Intel Card
        if (intelCardRect == null) intelCardRect = FindComponentByName<RectTransform>(root, "Intel_Card_Obj");
        if (intelHeaderText == null) intelHeaderText = FindComponentByName<TextMeshProUGUI>(root, "IntelHeaderText");
        if (multiplierText == null) multiplierText = FindComponentByName<TextMeshProUGUI>(root, "PlanetEnergyBonus");
        if (intelContextText == null) intelContextText = FindComponentByName<TextMeshProUGUI>(root, "IntelContextText");

        // 3. Wormhole Gate Card
        if (wormholeCardRect == null) wormholeCardRect = FindComponentByName<RectTransform>(root, "Wormhole_Card_Obj");
        if (wormholeHeaderText == null) wormholeHeaderText = FindComponentByName<TextMeshProUGUI>(root, "WormholeHeaderText");
        if (planetValueText == null) planetValueText = FindComponentByName<TextMeshProUGUI>(root, "PlanetValueText");
        if (launchProgressBar == null) launchProgressBar = FindComponentByName<Slider>(root, "LaunchProgressBar");
        if (wormholeFormulaText == null) wormholeFormulaText = FindComponentByName<TextMeshProUGUI>(root, "WormholeFormulaText");

        // 4. Action Zone
        if (mainActionButton == null)
        {
            mainActionButton = FindComponentByName<Button>(root, "Wormhole_Action_Btn");
            if (mainActionButton == null) mainActionButton = FindComponentByName<Button>(root, "Spaceship_Action_Btn");
        }
        if (mainActionText == null && mainActionButton != null)
        {
            mainActionText = mainActionButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }
        if (persistenceNoteText == null) persistenceNoteText = FindComponentByName<TextMeshProUGUI>(root, "PersistenceNoteText");

        EnsureProgressBarReferences();
    }

    private static T FindComponentByName<T>(Transform root, string targetName) where T : Component
    {
        if (root == null) return null;
        T[] all = root.GetComponentsInChildren<T>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].gameObject.name == targetName)
            {
                return all[i];
            }
        }
        return null;
    }

    private void BindInteractiveControls()
    {
        if (!_listenersBound)
        {
            if (prevButton != null && !HasPersistentTarget(prevButton, nameof(ShowPreviousPlanet)))
            {
                prevButton.onClick.RemoveListener(ShowPreviousPlanet);
                prevButton.onClick.AddListener(ShowPreviousPlanet);
            }

            if (nextButton != null && !HasPersistentTarget(nextButton, nameof(ShowNextPlanet)))
            {
                nextButton.onClick.RemoveListener(ShowNextPlanet);
                nextButton.onClick.AddListener(ShowNextPlanet);
            }

            if (mainActionButton != null && !HasPersistentTarget(mainActionButton, nameof(OnMainActionClicked)))
            {
                mainActionButton.onClick.RemoveListener(OnMainActionClicked);
                mainActionButton.onClick.AddListener(OnMainActionClicked);
            }

            _listenersBound = true;
        }

        // Assicura che le frecce stiano sempre sopra l'icona del pianeta e che lo swipe orizzontale sia attivo
        if (prevButton != null) prevButton.transform.SetAsLastSibling();
        if (nextButton != null) nextButton.transform.SetAsLastSibling();

        if (carouselAreaRect != null)
        {
            CarouselSwipeRelay relay = carouselAreaRect.GetComponent<CarouselSwipeRelay>();
            if (relay == null)
            {
                relay = carouselAreaRect.gameObject.AddComponent<CarouselSwipeRelay>();
            }
            relay.Bind(this);
        }
    }

    private bool HasPersistentTarget(Button button, string methodName)
    {
        if (button == null) return false;
        int count = button.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            if (button.onClick.GetPersistentTarget(i) == this &&
                button.onClick.GetPersistentMethodName(i) == methodName)
            {
                return true;
            }
        }
        return false;
    }

    private void EnsureProgressBarReferences()
    {
        if (launchProgressBar == null) return;

        launchProgressBar.interactable = false;

        if (launchBarFillImage == null && launchProgressBar.fillRect != null)
        {
            launchBarFillImage = launchProgressBar.fillRect.GetComponent<Image>();
        }

        if (progressText == null)
        {
            progressText = launchProgressBar.GetComponentInChildren<TextMeshProUGUI>(true);
            if (progressText == null && Application.isPlaying)
            {
                GameObject labelObj = new GameObject("ProgressText", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObj.transform.SetParent(launchProgressBar.transform, false);
                RectTransform rt = labelObj.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.sizeDelta = Vector2.zero;
                rt.anchoredPosition = Vector2.zero;

                progressText = labelObj.GetComponent<TextMeshProUGUI>();
                if (mainActionText != null && mainActionText.font != null)
                {
                    progressText.font = mainActionText.font;
                }
                progressText.fontSize = 22;
                progressText.fontStyle = FontStyles.Bold;
                progressText.alignment = TextAlignmentOptions.Center;
                progressText.color = Color.white;
                progressText.raycastTarget = false;
            }
        }
    }

    public void OnMainActionClicked()
    {
        if (PlanetManager.Instance == null) return;

        bool isWormholeActive = InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit;
        bool isFinished = PlanetManager.Instance.IsPreparationComplete();

        if (!isWormholeActive && isFinished)
        {
            ClosePopup();
            PlanetManager.Instance.StartInterplanetaryTravel();
        }
    }

    private void Update()
    {
        if (contentPanel == null || !contentPanel.activeSelf) return;

        UpdateCarouselSlideAnimation(Time.unscaledDeltaTime);

        _refreshTimer += Time.unscaledDeltaTime;
        if (_refreshTimer >= RefreshIntervalSeconds)
        {
            _refreshTimer = 0f;
            RefreshAllUI(forceLayoutRebuild: false);
        }
    }

    public void ToggleMenu()
    {
        EnsureUIReferences();
        BindInteractiveControls();

        if (contentPanel == null) return;

        _isOpenedByClick = true;
        bool opening = !contentPanel.activeSelf;

        if (!opening)
        {
            UIPopupEffect effect = contentPanel.GetComponent<UIPopupEffect>();
            if (effect != null) effect.Close();
            else contentPanel.SetActive(false);
        }
        else
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.RegisterMenu(contentPanel);
                UIManager.Instance.CloseAllMenusExcept(contentPanel);
            }

            InitializeViewedPlanetToTarget();
            contentPanel.SetActive(true);

            if (TutorialManager.Instance != null)
            {
                TutorialManager.Instance.NotifyPlanetOpened();
            }

            _isSliding = false;
            _dragOffsetX = 0f;
            ResetPlanetIconOffset();

            _refreshTimer = 0f;
            RefreshAllUI(forceLayoutRebuild: true);

            if (popupAnimator != null && contentPanel.GetComponent<UIPopupEffect>() == null)
            {
                popupAnimator.Play("PopupOpen");
            }
        }
    }

    private void InitializeViewedPlanetToTarget()
    {
        if (PlanetManager.Instance == null) return;

        PlanetManager.Instance.SanitizePlanetList();
        int validCount = PlanetManager.Instance.planets != null ? PlanetManager.Instance.planets.Count : 0;
        if (validCount > 0)
        {
            _viewedPlanetIndex = Mathf.Clamp(PlanetManager.Instance.currentPlanetIndex + 1, 0, validCount - 1);
        }
    }

    public void OpenPopup()
    {
        if (contentPanel != null && !contentPanel.activeSelf) ToggleMenu();
    }

    public void ClosePopup()
    {
        if (contentPanel != null && contentPanel.activeSelf) ToggleMenu();
    }

    public void ShowPreviousPlanet()
    {
        ChangeViewedPlanet(-1);
    }

    public void ShowNextPlanet()
    {
        ChangeViewedPlanet(1);
    }

    public void ChangeViewedPlanet(int direction)
    {
        if (PlanetManager.Instance == null || PlanetManager.Instance.planets == null) return;

        PlanetManager.Instance.SanitizePlanetList();
        int count = PlanetManager.Instance.planets.Count;
        if (count == 0) return;

        int nextIndex = Mathf.Clamp(_viewedPlanetIndex + direction, 0, count - 1);
        if (nextIndex == _viewedPlanetIndex)
        {
            // Rimbalzo morbido al centro se eravamo gia' a un estremo durante uno swipe
            if (Mathf.Abs(_dragOffsetX) > 0.5f)
            {
                StartSlideFromOffset(_dragOffsetX);
                _dragOffsetX = 0f;
            }
            return;
        }

        int stepDir = nextIndex > _viewedPlanetIndex ? 1 : -1;
        _viewedPlanetIndex = nextIndex;
        _dragOffsetX = 0f;
        _refreshTimer = 0f;

        RefreshAllUI(forceLayoutRebuild: true);
        StartSlideFromOffset(stepDir * slideOffsetPixels);
    }

    internal void OnCarouselDragDelta(float deltaX)
    {
        if (planetIcon == null || PlanetManager.Instance == null || PlanetManager.Instance.planets == null) return;

        int count = PlanetManager.Instance.planets.Count;
        bool atEdge = (_viewedPlanetIndex <= 0 && deltaX > 0f) || (_viewedPlanetIndex >= count - 1 && deltaX < 0f);
        float damping = atEdge ? 0.25f : 0.65f;

        _isSliding = false;
        _dragOffsetX = Mathf.Clamp(_dragOffsetX + deltaX * damping, -slideOffsetPixels * 1.35f, slideOffsetPixels * 1.35f);
        planetIcon.rectTransform.anchoredPosition = _basePlanetIconAnchoredPos + new Vector2(_dragOffsetX, 0f);
    }

    internal void OnCarouselDragEnd(float totalDragX)
    {
        if (Mathf.Abs(totalDragX) >= swipeThresholdPixels)
        {
            // Swipe verso sinistra (totalDragX < 0) -> pianeta successivo (+1)
            // Swipe verso destra (totalDragX > 0) -> pianeta precedente (-1)
            ChangeViewedPlanet(totalDragX < 0f ? 1 : -1);
        }
        else
        {
            StartSlideFromOffset(_dragOffsetX);
            _dragOffsetX = 0f;
        }
    }

    private void StartSlideFromOffset(float startOffsetX)
    {
        if (planetIcon == null || slideTransitionDuration <= 0.01f)
        {
            ResetPlanetIconOffset();
            return;
        }

        _isSliding = true;
        _slideTimer = 0f;
        _slideStartOffsetX = startOffsetX;
        planetIcon.rectTransform.anchoredPosition = _basePlanetIconAnchoredPos + new Vector2(_slideStartOffsetX, 0f);
    }

    private void UpdateCarouselSlideAnimation(float unscaledDt)
    {
        if (!_isSliding || planetIcon == null) return;

        _slideTimer += unscaledDt;
        float t = Mathf.Clamp01(_slideTimer / Mathf.Max(0.01f, slideTransitionDuration));
        float easeOut = 1f - Mathf.Pow(1f - t, 3f);

        float offsetX = Mathf.Lerp(_slideStartOffsetX, 0f, easeOut);
        planetIcon.rectTransform.anchoredPosition = _basePlanetIconAnchoredPos + new Vector2(offsetX, 0f);

        Color c = _currentTargetIconColor;
        c.a = _currentTargetIconColor.a * Mathf.Lerp(0.45f, 1f, easeOut);
        planetIcon.color = c;

        if (t >= 1f)
        {
            _isSliding = false;
            ResetPlanetIconOffset();
        }
    }

    private void ResetPlanetIconOffset()
    {
        if (planetIcon == null) return;
        if (_hasCachedBaseIconMetrics)
        {
            planetIcon.rectTransform.anchoredPosition = _basePlanetIconAnchoredPos;
        }
        planetIcon.color = _currentTargetIconColor;
    }

    private void RefreshAllUI(bool forceLayoutRebuild)
    {
        EnsureUIReferences();

        if (PlanetManager.Instance == null || PlanetManager.Instance.planets == null)
            return;

        PlanetManager.Instance.SanitizePlanetList();
        int planetCount = PlanetManager.Instance.planets.Count;
        if (planetCount == 0) return;

        _viewedPlanetIndex = Mathf.Clamp(_viewedPlanetIndex, 0, planetCount - 1);
        int actualCurrentPlanet = Mathf.Clamp(PlanetManager.Instance.currentPlanetIndex, 0, planetCount - 1);

        PlanetData viewedData = PlanetManager.Instance.planets[_viewedPlanetIndex];
        PlanetData currentData = PlanetManager.Instance.planets[actualCurrentPlanet];
        if (viewedData == null) return;

        bool isWormholeActive = InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit;
        bool isFinished = PlanetManager.Instance.IsPreparationComplete();

        UpdateCarousel(viewedData, actualCurrentPlanet, planetCount, isFinished, isWormholeActive);
        UpdateIntelCard(viewedData, currentData, actualCurrentPlanet);
        UpdateWormholeCard(actualCurrentPlanet, planetCount, isFinished);
        UpdateActionZone(actualCurrentPlanet, isFinished, isWormholeActive);

        int currentLayoutHash = ComputeActiveVisibilityHash();
        if (forceLayoutRebuild || currentLayoutHash != _lastLayoutStateHash)
        {
            _lastLayoutStateHash = currentLayoutHash;
            RebuildPopupLayout();
        }
    }

    private Sprite ResolvePlanetSprite(PlanetData data, int planetIndex)
    {
        if (data != null && data.planetIcon != null)
        {
            return data.planetIcon;
        }

        Sprite loaded = null;
        if (data != null && !string.IsNullOrEmpty(data.name))
        {
            loaded = Resources.Load<Sprite>($"Icons/Planet_Icon/{data.name}");
        }

        if (loaded == null)
        {
            loaded = Resources.Load<Sprite>($"Icons/Planet_Icon/Planet_{planetIndex + 1}");
        }

        if (loaded != null && data != null)
        {
            data.planetIcon = loaded;
        }

        return loaded;
    }

    private void UpdateCarousel(PlanetData data, int actualCurrentPlanet, int planetCount, bool isFinished, bool isWormholeActive)
    {
        if (planetNameText != null)
        {
            string displayName = !string.IsNullOrEmpty(data.planetName) ? data.planetName : $"Pianeta {_viewedPlanetIndex + 1}";
            planetNameText.text = $"{displayName} ({_viewedPlanetIndex + 1}/{planetCount})";
        }

        if (statusBadgeText != null)
        {
            if (_viewedPlanetIndex < actualCurrentPlanet)
            {
                statusBadgeText.text = "<color=#4CFF88>● PIANETA COLONIZZATO</color>";
            }
            else if (_viewedPlanetIndex == actualCurrentPlanet)
            {
                statusBadgeText.text = "<color=#00E5FF>● BASE ATTUALE</color>";
            }
            else if (_viewedPlanetIndex == actualCurrentPlanet + 1)
            {
                bool valueReady = PlanetManager.Instance.IsPlanetValueRequirementMet();
                int reqTier = PlanetManager.Instance.GetRequiredSectorTierForCurrentPlanet();
                bool sectorReady = PlanetManager.Instance.IsSectorRequirementMet();
                bool stationReady = PlanetManager.Instance.IsStationLaunchPrerequisiteMet();

                if (isWormholeActive)
                    statusBadgeText.text = "<color=#00E5FF>● VARCO IN TRANSITO</color>";
                else if (isFinished)
                    statusBadgeText.text = "<color=#4CFF88>● VARCO PRONTO</color>";
                else if (valueReady && !stationReady)
                    statusBadgeText.text = "<color=#FFB84D>● RICHIEDE ANELLO LV.1</color>";
                else if (valueReady && !sectorReady && reqTier > 0)
                    statusBadgeText.text = $"<color=#FFB84D>● RICHIEDE SETTORE T{reqTier}</color>";
                else
                    statusBadgeText.text = "<color=#FFB84D>● PROSSIMO OBIETTIVO</color>";
            }
            else
            {
                statusBadgeText.text = "<color=#8E99A8>● SETTORE BLOCCATO</color>";
            }
        }

        if (planetIcon != null)
        {
            if (!_hasCachedBaseIconMetrics)
            {
                Vector2 initialSize = planetIcon.rectTransform.sizeDelta;
                _basePlanetIconSize = (initialSize.x > 10f && initialSize.y > 10f)
                    ? initialSize
                    : new Vector2(190f, 190f);
                _basePlanetIconAnchoredPos = Vector2.zero;
                _hasCachedBaseIconMetrics = true;
            }

            planetIcon.raycastTarget = false;
            planetIcon.preserveAspect = true;

            if (unlockedPlanetIconColor.a <= 0.01f) unlockedPlanetIconColor = Color.white;
            if (lockedPlanetIconColor.a <= 0.01f) lockedPlanetIconColor = new Color(0.32f, 0.35f, 0.42f, 0.90f);

            Sprite resolvedSprite = ResolvePlanetSprite(data, _viewedPlanetIndex);
            bool isLocked = _viewedPlanetIndex > actualCurrentPlanet + 1;
            _currentTargetIconColor = isLocked ? lockedPlanetIconColor : unlockedPlanetIconColor;

            if (resolvedSprite != null)
            {
                if (!planetIcon.gameObject.activeSelf) planetIcon.gameObject.SetActive(true);
                planetIcon.sprite = resolvedSprite;
                planetIcon.enabled = true;

                float maxDim = Mathf.Max(resolvedSprite.rect.width, resolvedSprite.rect.height);
                float scaleFactor = maxDim > 0f ? (maxDim / ReferencePlanetIconPixels) : 1f;
                planetIcon.rectTransform.sizeDelta = _basePlanetIconSize * scaleFactor;

                if (!_isSliding)
                {
                    planetIcon.color = _currentTargetIconColor;
                }
            }
            else
            {
                planetIcon.sprite = null;
                planetIcon.enabled = false;
                planetIcon.rectTransform.sizeDelta = _basePlanetIconSize;
            }
        }

        if (prevButton != null) prevButton.interactable = _viewedPlanetIndex > 0;
        if (nextButton != null) nextButton.interactable = _viewedPlanetIndex < planetCount - 1;
    }

    private void UpdateIntelCard(PlanetData viewedData, PlanetData currentData, int actualCurrentPlanet)
    {
        if (intelHeaderText != null)
        {
            intelHeaderText.text = "PARAMETRI PIANETA";
        }

        if (multiplierText != null)
        {
            BigDouble viewedMult = viewedData.productionMultiplier;
            BigDouble currentMult = currentData != null && currentData.productionMultiplier > 0
                ? currentData.productionMultiplier
                : 1;

            if (_viewedPlanetIndex == actualCurrentPlanet)
            {
                multiplierText.text = $"Produzione & Logistica: <color=#FFFFFF><b>x{FormatNumber(viewedMult)}</b></color> <color=#00E5FF>(Attivo)</color>";
            }
            else if (_viewedPlanetIndex > actualCurrentPlanet)
            {
                BigDouble relativeGain = viewedMult / currentMult;
                multiplierText.text = $"Produzione & Logistica: <color=#FFFFFF><b>x{FormatNumber(viewedMult)}</b></color>  <color=#4CFF88><b>(▲ x{FormatNumber(relativeGain)})</b></color>";
            }
            else
            {
                multiplierText.text = $"Produzione & Logistica: <color=#B0BEC5><b>x{FormatNumber(viewedMult)}</b></color>";
            }
        }

        if (intelContextText != null)
        {
            bool showCurrentStats = (_viewedPlanetIndex == actualCurrentPlanet) && GameManager.Instance != null;
            if (intelContextText.gameObject.activeSelf != showCurrentStats)
            {
                intelContextText.gameObject.SetActive(showCurrentStats);
            }

            if (showCurrentStats)
            {
                string totalHere = GameManager.Instance.GetFormattedCurrentPlanetEnergy();
                string stableFlow = FormatNumber(GameManager.Instance.EffectiveStableIncomePerSec);
                intelContextText.text = $"Energia prodotta qui: <color=#FFFFFF>{totalHere}</color>  •  Flusso: <color=#00E5FF>{stableFlow}/s</color>";
            }
        }
    }

    private void UpdateWormholeCard(int actualCurrentPlanet, int planetCount, bool isFinished)
    {
        bool isPastPlanet = _viewedPlanetIndex < actualCurrentPlanet;
        bool isCurrentPlanet = _viewedPlanetIndex == actualCurrentPlanet;
        bool isNextPlanet = _viewedPlanetIndex == actualCurrentPlanet + 1;
        bool isFutureLocked = _viewedPlanetIndex > actualCurrentPlanet + 1;

        BigDouble currentVal = PlanetManager.Instance.CalculatePlanetValue();

        if (wormholeHeaderText != null)
        {
            if (isPastPlanet)
            {
                wormholeHeaderText.text = "REGISTRO VARCO";
            }
            else if (isCurrentPlanet && actualCurrentPlanet + 1 < planetCount && PlanetManager.Instance.planets[actualCurrentPlanet + 1] != null)
            {
                string nextName = PlanetManager.Instance.planets[actualCurrentPlanet + 1].planetName;
                wormholeHeaderText.text = $"VARCO IN USCITA → {nextName.ToUpperInvariant()}";
            }
            else
            {
                wormholeHeaderText.text = "VARCO SPAZIOTEMPORALE";
            }
        }

        BigDouble nextLaunchReq = (actualCurrentPlanet < planetCount - 1 && PlanetManager.Instance.planets[actualCurrentPlanet] != null)
            ? PlanetManager.Instance.planets[actualCurrentPlanet].GetRequiredPlanetValue()
            : 0;
        bool valueReady = PlanetManager.Instance.IsPlanetValueRequirementMet();
        int reqTier = PlanetManager.Instance.GetRequiredSectorTierForCurrentPlanet();
        int exploredInTier = reqTier > 0 ? PlanetManager.Instance.GetExploredSectorsCountInTier(reqTier) : 0;
        bool sectorReady = PlanetManager.Instance.IsSectorRequirementMet();
        bool stationReady = PlanetManager.Instance.IsStationLaunchPrerequisiteMet();

        bool showProgressBar = isNextPlanet && nextLaunchReq > 0;
        if (launchProgressBar != null)
        {
            if (launchProgressBar.gameObject.activeSelf != showProgressBar)
            {
                launchProgressBar.gameObject.SetActive(showProgressBar);
            }

            if (showProgressBar)
            {
                double ratio = (currentVal / nextLaunchReq).ToDouble();
                float progress = Mathf.Clamp01((float)ratio);
                launchProgressBar.value = progress;

                if (launchBarFillImage != null)
                {
                    launchBarFillImage.color = isFinished ? barReadyColor : barChargingColor;
                }

                if (progressText != null)
                {
                    if (isFinished)
                        progressText.text = "100% — VARCO PRONTO";
                    else if (valueReady && !stationReady)
                        progressText.text = "100% Energia — Costruisci 1° Segmento Anello (0/1)";
                    else if (valueReady && !sectorReady && reqTier > 0)
                        progressText.text = $"100% Energia — Esplora Settore Tier {reqTier} ({exploredInTier}/1)";
                    else
                        progressText.text = $"{progress * 100f:F0}%  ({FormatNumber(currentVal)} / {FormatNumber(nextLaunchReq)})";
                }
            }
        }

        if (planetValueText != null)
        {
            bool showValueLine = !showProgressBar;
            if (planetValueText.gameObject.activeSelf != showValueLine)
            {
                planetValueText.gameObject.SetActive(showValueLine);
            }

            if (showValueLine)
            {
                if (isPastPlanet)
                {
                    if (_viewedPlanetIndex == 0)
                    {
                        planetValueText.text = "<color=#4CFF88>Mondo d'Origine — Settore completato</color>";
                    }
                    else
                    {
                        PlanetData prevP = PlanetManager.Instance.planets[_viewedPlanetIndex - 1];
                        BigDouble pastReq = prevP != null ? prevP.GetRequiredPlanetValue() : 0;
                        planetValueText.text = $"<color=#4CFF88>Varco superato</color>  <color=#B0BEC5>(Soglia: {FormatNumber(pastReq)})</color>";
                    }
                }
                else if (isCurrentPlanet)
                {
                    if (actualCurrentPlanet + 1 < planetCount && nextLaunchReq > 0)
                    {
                        float pct = Mathf.Clamp01((float)(currentVal / nextLaunchReq).ToDouble()) * 100f;
                        planetValueText.text = $"Carica Varco: <color=#FFFFFF><b>{FormatNumber(currentVal)} / {FormatNumber(nextLaunchReq)}</b></color> <color=#00E5FF>({pct:F0}%)</color>";
                    }
                    else
                    {
                        planetValueText.text = "<color=#00E5FF>Frontiera finale attualmente disponibile raggiunta</color>";
                    }
                }
                else if (isFutureLocked)
                {
                    PlanetData prevP = PlanetManager.Instance.planets[_viewedPlanetIndex - 1];
                    BigDouble lockedReq = prevP != null ? prevP.GetRequiredPlanetValue() : 0;
                    planetValueText.text = $"Soglia Varco Richiesta: <color=#FFFFFF><b>{FormatNumber(lockedReq)}</b></color>";
                }
            }
        }

        if (wormholeFormulaText != null)
        {
            bool showFormula = isNextPlanet || isFutureLocked || (isCurrentPlanet && actualCurrentPlanet + 1 < planetCount);
            if (wormholeFormulaText.gameObject.activeSelf != showFormula)
            {
                wormholeFormulaText.gameObject.SetActive(showFormula);
            }

            if (showFormula)
            {
                if (isFutureLocked)
                {
                    PlanetData prevP = PlanetManager.Instance.planets[_viewedPlanetIndex - 1];
                    string prevName = prevP != null ? prevP.planetName : $"Pianeta {_viewedPlanetIndex}";
                    string line = $"Richiede prima la colonizzazione di <color=#FFB84D>{prevName}</color>";
                    int futureReqTier = PlanetManager.Instance.GetRequiredSectorTierForPlanet(_viewedPlanetIndex - 1);
                    if (futureReqTier > 0)
                    {
                        line += $"\n<color=#B0BEC5>Richiede anche almeno 1 Settore Sonda Tier {futureReqTier} esplorato</color>";
                    }
                    wormholeFormulaText.text = line;
                }
                else if (isCurrentPlanet && isFinished && actualCurrentPlanet + 1 < planetCount)
                {
                    PlanetData nextP = PlanetManager.Instance.planets[actualCurrentPlanet + 1];
                    string nextName = nextP != null ? nextP.planetName : "Prossimo Pianeta";
                    wormholeFormulaText.text = $"<color=#4CFF88>Varco carico al 100% — Scorri su <b>{nextName}</b> (>) per attivarlo</color>";
                }
                else if (isCurrentPlanet && valueReady && !sectorReady && reqTier > 0 && actualCurrentPlanet + 1 < planetCount)
                {
                    wormholeFormulaText.text = $"<color=#FFB84D>Energia al 100% — Esplora almeno 1 Settore Sonda Tier {reqTier} ({exploredInTier}/1) per aprire il varco</color>";
                }
                else
                {
                    BigDouble stableFlow = GameManager.Instance != null ? GameManager.Instance.NominalStableIncomePerSec : 0;
                    int emitterCap = GameManager.Instance != null ? Mathf.Max(1, GameManager.Instance.EmitterCap) : 1;
                    string formulaLine = $"Calcolato su: Flusso Stabile (<color=#00E5FF>{FormatNumber(stableFlow)}/s</color>) × Cap Emettitori (<color=#00E5FF>{emitterCap}</color>)";

                    if (reqTier > 0)
                    {
                        string sectorStatus = sectorReady
                            ? $"<color=#4CFF88>✔ Settore Sonda Tier {reqTier} esplorato ({exploredInTier}/1)</color>"
                            : $"<color=#FFB84D>○ Requisito Viaggio: esplora 1 Settore Sonda Tier {reqTier} ({exploredInTier}/1)</color>";
                        formulaLine += $"\n{sectorStatus}";
                    }

                    double discountBonus = DroneManager.Instance != null
                        ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.SpacecraftAndTravelDiscount)
                        : 0.0;

                    if (discountBonus > 0.001)
                    {
                        double reductionPct = (1.0 - (1.0 / (1.0 + discountBonus))) * 100.0;
                        formulaLine += $"\n<color=#4CFF88>Sconto Teorie Spaziali attivo: -{reductionPct:F0}% sulla soglia</color>";
                    }

                    wormholeFormulaText.text = formulaLine;
                }
            }
        }
    }

    private void UpdateActionZone(int actualCurrentPlanet, bool isFinished, bool isWormholeActive)
    {
        bool isNextPlanet = (_viewedPlanetIndex == actualCurrentPlanet + 1);

        if (mainActionButton != null && !mainActionButton.gameObject.activeSelf)
        {
            mainActionButton.gameObject.SetActive(true);
        }

        if (mainActionButton != null && mainActionText != null)
        {
            if (_viewedPlanetIndex < actualCurrentPlanet)
            {
                mainActionButton.interactable = false;
                mainActionText.text = "Pianeta Superato";
                mainActionText.color = Color.gray;
            }
            else if (_viewedPlanetIndex == actualCurrentPlanet)
            {
                mainActionButton.interactable = false;
                mainActionText.text = "Base Attuale";
                mainActionText.color = Color.cyan;
            }
            else if (_viewedPlanetIndex > actualCurrentPlanet + 1)
            {
                mainActionButton.interactable = false;
                mainActionText.text = "Settore Bloccato";
                mainActionText.color = Color.gray;
            }
            else if (isNextPlanet)
            {
                if (isWormholeActive)
                {
                    mainActionButton.interactable = false;
                    mainActionText.text = "Varco Attivo...";
                    mainActionText.color = Color.cyan;
                }
                else if (isFinished)
                {
                    mainActionButton.interactable = true;
                    mainActionText.text = "ATTIVA VARCO";
                    mainActionText.color = Color.white;
                }
                else
                {
                    bool valueReady = PlanetManager.Instance.IsPlanetValueRequirementMet();
                    int reqTier = PlanetManager.Instance.GetRequiredSectorTierForCurrentPlanet();
                    int exploredInTier = reqTier > 0 ? PlanetManager.Instance.GetExploredSectorsCountInTier(reqTier) : 0;
                    bool stationReady = PlanetManager.Instance.IsStationLaunchPrerequisiteMet();

                    mainActionButton.interactable = false;
                    if (valueReady && !stationReady)
                    {
                        mainActionText.text = "Costruisci 1° Segmento Anello (0/1)";
                        mainActionText.color = new Color(1f, 0.72f, 0.30f, 1f);
                    }
                    else if (valueReady && reqTier > 0 && exploredInTier < 1)
                    {
                        mainActionText.text = $"Esplora Settore Tier {reqTier} ({exploredInTier}/1)";
                        mainActionText.color = new Color(1f, 0.72f, 0.30f, 1f);
                    }
                    else
                    {
                        mainActionText.text = "Valore Energetico Insufficiente";
                        mainActionText.color = new Color(0.72f, 0.76f, 0.82f, 1f);
                    }
                }
            }
        }

        if (persistenceNoteText != null)
        {
            if (persistenceNoteText.gameObject.activeSelf != isNextPlanet)
            {
                persistenceNoteText.gameObject.SetActive(isNextPlanet);
            }
        }
    }

    private int ComputeActiveVisibilityHash()
    {
        int h = _viewedPlanetIndex * 31;
        if (intelContextText != null && intelContextText.gameObject.activeSelf) h |= (1 << 1);
        if (launchProgressBar != null && launchProgressBar.gameObject.activeSelf) h |= (1 << 2);
        if (planetValueText != null && planetValueText.gameObject.activeSelf) h |= (1 << 3);
        if (wormholeFormulaText != null && wormholeFormulaText.gameObject.activeSelf) h |= (1 << 4);
        if (persistenceNoteText != null && persistenceNoteText.gameObject.activeSelf) h |= (1 << 5);
        return h;
    }

    private void RebuildPopupLayout()
    {
        if (intelCardRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(intelCardRect);
        if (wormholeCardRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(wormholeCardRect);
        if (contentAreaRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentAreaRect);
        if (windowRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(windowRect);
        if (borderSyncer != null) borderSyncer.SyncBorder();
    }

    private string FormatNumber(BigDouble number)
    {
        return NumberFormatter.Format(number);
    }

    /// <summary>
    /// Componente ausiliario leggero agganciato a Carousel_Area per abilitare lo swipe/drag orizzontale tra i pianeti.
    /// </summary>
    private sealed class CarouselSwipeRelay : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private PlanetStatusPopup _owner;
        private float _accumulatedDragX = 0f;

        public void Bind(PlanetStatusPopup owner)
        {
            _owner = owner;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _accumulatedDragX = 0f;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_owner == null) return;
            _accumulatedDragX += eventData.delta.x;
            _owner.OnCarouselDragDelta(eventData.delta.x);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_owner == null) return;
            _owner.OnCarouselDragEnd(_accumulatedDragX);
            _accumulatedDragX = 0f;
        }
    }
}
