// --- File: _Scripts\PlanetStatusPopup.cs ---
using UnityEngine;
using TMPro;
using BreakInfinity;
using UnityEngine.UI;
using System;

public class PlanetStatusPopup : MonoBehaviour
{
    [Header("--- UI References (Base) ---")]
    public GameObject contentPanel;
    public Animator popupAnimator;

    [Header("--- 1. Carousel Zone ---")]
    public Button prevButton;
    public Button nextButton;
    public Image planetIcon;
    [SerializeField] private Color unlockedPlanetIconColor = Color.white;
    [SerializeField] private Color lockedPlanetIconColor = new Color(0.32f, 0.35f, 0.42f, 0.90f);
    public TextMeshProUGUI planetNameText;
    public TextMeshProUGUI descriptionText;

    [Header("--- 2. Intel Zone ---")]
    public TextMeshProUGUI planetValueText;
    public TextMeshProUGUI multiplierText;
    public TextMeshProUGUI distanceText;

    [Header("--- 3. Fleet Zone ---")]
    public Image bestShipIcon;
    public TextMeshProUGUI fleetSpeedText;
    public TextMeshProUGUI fleetEtaText;

    [Header("--- 4. Action Zone ---")]
    public Button mainActionButton; 
    public TextMeshProUGUI mainActionText; 
    public Slider launchProgressBar;
    public TextMeshProUGUI progressText;

    [Header("--- 5. Quantum Reset Zone ---")]
    [Tooltip("Il bottone che apre il menu del Prestigio da questo pannello")]
    public Button openQuantumResetButton;

    // STATO INTERNO
    private bool _isOpenedByClick = false;
    private int _viewedPlanetIndex = 0;
    private Vector2 _basePlanetIconSize;
    private bool _hasCachedBaseIconSize = false;
    private const float ReferencePlanetIconPixels = 512f;

    private void Start()
    {
        if(contentPanel != null) 
        {
            if (!_isOpenedByClick) contentPanel.SetActive(false);
            if (UIManager.Instance != null) UIManager.Instance.RegisterMenu(contentPanel);
        }

        if (prevButton) prevButton.onClick.AddListener(() => ChangeViewedPlanet(-1));
        if (nextButton) nextButton.onClick.AddListener(() => ChangeViewedPlanet(1));

        if (mainActionButton != null)
        {
            mainActionButton.onClick.RemoveAllListeners();
            mainActionButton.onClick.AddListener(OnMainActionClicked);
        }

        // --- Prestigio Quantistico temporaneamente disattivato da design ---
        if (openQuantumResetButton != null)
        {
            openQuantumResetButton.gameObject.SetActive(false);
            openQuantumResetButton.onClick.RemoveAllListeners();
        }

        // Assicura testo percentuale/energia sulla barra di lancio
        if (progressText == null && launchProgressBar != null)
        {
            progressText = launchProgressBar.GetComponentInChildren<TextMeshProUGUI>();
            if (progressText == null)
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
                progressText.fontSize = 20;
                progressText.alignment = TextAlignmentOptions.Center;
                progressText.color = Color.white;
                progressText.raycastTarget = false;
            }
        }
    }

    private void OnOpenQuantumResetClicked()
    {
        // Cerchiamo la UI del reset quantistico (anche se è disattivata)
        QuantumResetUI quantumUI = FindFirstObjectByType<QuantumResetUI>(FindObjectsInactive.Include);
        if (quantumUI != null)
        {
            ClosePopup(); // Prima chiudiamo questo pannello
            quantumUI.OpenFromPlanetStatus(); // Diciamo all'altro pannello di aprirsi e di ricordarsi di noi!
        }
        else
        {
            Debug.LogWarning("[PlanetStatusPopup] Impossibile trovare la QuantumResetUI nella scena!");
        }
    }

    private void OnMainActionClicked()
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
        if (contentPanel != null && contentPanel.activeSelf)
        {
            RefreshAllUI();
        }
    }

    public void ToggleMenu()
    {
        if (contentPanel)
        {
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
                if (UIManager.Instance != null) UIManager.Instance.CloseAllMenusExcept(contentPanel);
                contentPanel.SetActive(true);

                if (TutorialManager.Instance != null)
                {
                    TutorialManager.Instance.NotifyPlanetOpened();
                }

                if (PlanetManager.Instance != null)
                {
                    _viewedPlanetIndex = Mathf.Min(PlanetManager.Instance.currentPlanetIndex + 1, PlanetManager.Instance.planets.Count - 1);
                }
                
                RefreshAllUI(); 
                
                if (popupAnimator != null && contentPanel.GetComponent<UIPopupEffect>() == null) 
                    popupAnimator.Play("PopupOpen");
            }
        }
    }

    public void OpenPopup() { if (contentPanel != null && !contentPanel.activeSelf) ToggleMenu(); }
    public void ClosePopup() { if (contentPanel != null && contentPanel.activeSelf) ToggleMenu(); }

    private void ChangeViewedPlanet(int direction)
    {
        if (PlanetManager.Instance == null) return;
        
        _viewedPlanetIndex += direction;
        _viewedPlanetIndex = Mathf.Clamp(_viewedPlanetIndex, 0, PlanetManager.Instance.planets.Count - 1);
        
        RefreshAllUI();
    }

    private void RefreshAllUI()
    {
        if (PlanetManager.Instance == null || PlanetManager.Instance.planets.Count == 0) return;

        PlanetData viewedData = PlanetManager.Instance.planets[_viewedPlanetIndex];
        int actualCurrentPlanet = PlanetManager.Instance.currentPlanetIndex;

        UpdateCarousel(viewedData, actualCurrentPlanet);
        UpdateIntel(viewedData, actualCurrentPlanet);
        UpdateFleet(viewedData);
        UpdateActionZone(viewedData, actualCurrentPlanet);
    }

    private void UpdateCarousel(PlanetData data, int actualCurrentPlanet)
    {
        if (planetNameText) planetNameText.text = $"{data.planetName} ({_viewedPlanetIndex + 1}/{PlanetManager.Instance.planets.Count})";

        if (planetIcon)
        {
            if (!_hasCachedBaseIconSize)
            {
                _basePlanetIconSize = planetIcon.rectTransform.sizeDelta;
                _hasCachedBaseIconSize = true;
                planetIcon.raycastTarget = false;
            }

            planetIcon.preserveAspect = true;
            if (data.planetIcon != null)
            {
                planetIcon.sprite = data.planetIcon;
                planetIcon.enabled = true;

                // Scala il RectTransform in modo che il disco centrale del pianeta mantenga
                // dimensioni visive omogenee anche su sprite piu' grandi (es. pianeti con anelli).
                float maxDim = Mathf.Max(data.planetIcon.rect.width, data.planetIcon.rect.height);
                float scaleFactor = maxDim > 0f ? (maxDim / ReferencePlanetIconPixels) : 1f;
                planetIcon.rectTransform.sizeDelta = _basePlanetIconSize * scaleFactor;

                bool isLocked = _viewedPlanetIndex > actualCurrentPlanet + 1;
                planetIcon.color = isLocked ? lockedPlanetIconColor : unlockedPlanetIconColor;
            }
            else
            {
                planetIcon.sprite = null;
                planetIcon.enabled = false;
                planetIcon.rectTransform.sizeDelta = _basePlanetIconSize;
            }
        }

        if (prevButton) prevButton.interactable = _viewedPlanetIndex > 0;
        if (nextButton) nextButton.interactable = _viewedPlanetIndex < PlanetManager.Instance.planets.Count - 1;
    }

    private void UpdateIntel(PlanetData data, int actualCurrentPlanet)
    {
        if (descriptionText)
        {
            if (_viewedPlanetIndex < actualCurrentPlanet) descriptionText.text = "<color=#00FF00>Status: Pre-colonized planet</color>";
            else if (_viewedPlanetIndex == actualCurrentPlanet) descriptionText.text = "<color=#00FFFF>STATUS: Actual Planet</color>";
            else descriptionText.text = "<color=orange>Status: Unexplored</color>";
        }

        if (multiplierText) multiplierText.text = $"Gravity bonus: x{FormatMultiplier(data.productionMultiplier)}";

        if (distanceText) distanceText.text = $"Distance: {FormatNumber(data.travelDistance)} km";

        if (planetValueText)
        {
            if (_viewedPlanetIndex == 0)
            {
                planetValueText.text = "Actual Planet";
            }
            else
            {
                BigDouble costToReach = PlanetManager.Instance.planets[_viewedPlanetIndex - 1].GetRequiredPlanetValue();

                if (_viewedPlanetIndex <= actualCurrentPlanet)
                {
                    planetValueText.text = $"Discovered ({FormatNumber(costToReach)})";
                }
                else if (_viewedPlanetIndex == actualCurrentPlanet + 1)
                {
                    BigDouble currentVal = PlanetManager.Instance.CalculatePlanetValue();
                    planetValueText.text = $"Energy Production Value: {FormatNumber(currentVal)} / {FormatNumber(costToReach)}";
                }
                else
                {
                    planetValueText.text = $"Energy Production Value: {FormatNumber(costToReach)}";
                }
            }
        }
    }

    private void UpdateFleet(PlanetData targetPlanetData)
    {
        // Flotta navi e tempi di viaggio rimossi: il trasferimento avviene tramite Wormhole istantaneo.
        if (bestShipIcon != null) bestShipIcon.gameObject.SetActive(false);
        if (fleetSpeedText != null) fleetSpeedText.gameObject.SetActive(false);
        if (fleetEtaText != null) fleetEtaText.gameObject.SetActive(false);
    }

    private void UpdateActionZone(PlanetData data, int actualCurrentPlanet)
    {
        bool isNextPlanet = (_viewedPlanetIndex == actualCurrentPlanet + 1);
        bool isWormholeActive = InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit;
        bool isFinished = PlanetManager.Instance.IsPreparationComplete();

        BigDouble currentVal = PlanetManager.Instance.CalculatePlanetValue();
        BigDouble costToLaunch = (actualCurrentPlanet < PlanetManager.Instance.planets.Count)
            ? PlanetManager.Instance.planets[actualCurrentPlanet].GetRequiredPlanetValue()
            : 0;

        if (mainActionButton) mainActionButton.gameObject.SetActive(true);

        if (launchProgressBar != null)
        {
            bool showBar = isNextPlanet && costToLaunch > 0;
            launchProgressBar.gameObject.SetActive(showBar);

            if (showBar)
            {
                double ratio = (currentVal / costToLaunch).ToDouble();
                float progress = Mathf.Clamp01((float)ratio);
                launchProgressBar.value = progress;

                if (progressText != null)
                {
                    if (isFinished)
                    {
                        progressText.text = "100% WORMHOLE READY";
                    }
                    else
                    {
                        progressText.text = $"{progress * 100f:F0}% ({FormatNumber(currentVal)} / {FormatNumber(costToLaunch)})";
                    }
                }
            }
        }

        if (mainActionButton && mainActionText)
        {
            if (_viewedPlanetIndex < actualCurrentPlanet)
            {
                mainActionButton.interactable = false;
                mainActionText.text = "Colonized";
                mainActionText.color = Color.gray;
            }
            else if (_viewedPlanetIndex == actualCurrentPlanet)
            {
                mainActionButton.interactable = false;
                mainActionText.text = "Current Base";
                mainActionText.color = Color.cyan;
            }
            else if (_viewedPlanetIndex > actualCurrentPlanet + 1)
            {
                mainActionButton.interactable = false;
                mainActionText.text = "Sector Locked";
                mainActionText.color = Color.gray;
            }
            else if (isNextPlanet)
            {
                if (isWormholeActive)
                {
                    mainActionButton.interactable = false;
                    mainActionText.text = "Wormhole Active...";
                    mainActionText.color = Color.cyan;
                }
                else if (isFinished)
                {
                    mainActionButton.interactable = true;
                    mainActionText.text = "Attiva Wormhole";
                    mainActionText.color = Color.white;
                }
                else
                {
                    mainActionButton.interactable = false;
                    mainActionText.text = "Insufficient Energy Value";
                    mainActionText.color = Color.gray;
                }
            }
        }
    }

    private string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalHours >= 1) return string.Format("{0:D2}h {1:D2}m", (int)ts.TotalHours, ts.Minutes);
        return string.Format("{0:D2}m {1:D2}s", ts.Minutes, ts.Seconds);
    }

    private string FormatMultiplier(BigDouble number) => number < 1000 ? number.ToString("F2") : number.ToString("F0");

    private string FormatNumber(BigDouble number)
    {
        if (number < 1000) return number.ToString("F2");
        long exponent = (long)BigDouble.Log10(number);
        if (exponent < 6) return (number / 1000).ToString("F2") + "k";
        if (exponent < 9) return (number / 1e6).ToString("F2") + "M";
        if (exponent < 12) return (number / 1e9).ToString("F2") + "B";
        if (exponent < 15) return (number / 1e12).ToString("F2") + "T";
        return $"{number.Mantissa:F2}e{number.Exponent}";
    }
}