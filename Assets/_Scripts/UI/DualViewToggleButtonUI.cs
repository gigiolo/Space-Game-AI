using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Controller UI discreto per alternare tra Vista Stazione (StationView) e Vista Pianeta (PlanetView)
/// sui corpi celesti a satellite distaccato (Pianeti Giganti / Approccio B).
/// Si attiva e rende visibile automaticamente solo quando la modalita' Dual-View e' attiva.
/// </summary>
public class DualViewToggleButtonUI : MonoBehaviour
{
    [Header("Riferimenti UI")]
    [Tooltip("Il pulsante per alternare la vista (se vuoto, cerca Button su questo GameObject).")]
    [SerializeField] private Button toggleButton;

    [Tooltip("Etichetta di testo opzionale all'interno del pulsante.")]
    [SerializeField] private TextMeshProUGUI modeLabel;

    [Tooltip("Icona o immagine del pulsante per feedback visivo opzionale.")]
    [SerializeField] private Image modeIcon;

    [Header("Testi e Icone")]
    [Tooltip("Testo mostrato quando si e' in StationView (indica l'azione di passare al pianeta).")]
    [SerializeField] private string toPlanetText = "PIANETA";

    [Tooltip("Testo mostrato quando si e' in PlanetView (indica l'azione di tornare alla stazione).")]
    [SerializeField] private string toStationText = "STAZIONE";

    [Tooltip("Icona mostrata quando si e' in StationView (opzionale).")]
    [SerializeField] private Sprite planetIcon;

    [Tooltip("Icona mostrata quando si e' in PlanetView (opzionale).")]
    [SerializeField] private Sprite stationIcon;

    [Header("Animazione Visibilita'")]
    [Tooltip("CanvasGroup opzionale per fade fluido di comparsa/scomparsa.")]
    [SerializeField] private CanvasGroup canvasGroup;

    private void Awake()
    {
        if (toggleButton == null) toggleButton = GetComponent<Button>();
        if (modeLabel == null) modeLabel = GetComponentInChildren<TextMeshProUGUI>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
    }

    private void Start()
    {
        if (toggleButton != null)
        {
            toggleButton.onClick.AddListener(OnButtonClicked);
        }

        if (PlanetOrbitCamera.Instance != null)
        {
            PlanetOrbitCamera.Instance.OnDualViewModeChanged += OnViewModeChanged;
        }

        RefreshState(true);
    }

    private void OnDestroy()
    {
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(OnButtonClicked);
        }

        if (PlanetOrbitCamera.Instance != null)
        {
            PlanetOrbitCamera.Instance.OnDualViewModeChanged -= OnViewModeChanged;
        }
    }

    private void Update()
    {
        // Se lo stato di attivazione cambia (es. cambio pianeta o avvio transito), sincronizza visibilita'
        bool shouldBeVisible = PlanetOrbitCamera.Instance != null 
            && PlanetOrbitCamera.Instance.IsDualViewActive 
            && !PlanetOrbitCamera.Instance.IsInTransitMode;

        if (canvasGroup != null)
        {
            float targetAlpha = shouldBeVisible ? 1f : 0f;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, Time.deltaTime * 6f);
            canvasGroup.interactable = shouldBeVisible;
            canvasGroup.blocksRaycasts = shouldBeVisible;
        }
        else
        {
            if (gameObject.activeSelf != shouldBeVisible)
            {
                gameObject.SetActive(shouldBeVisible);
            }
        }
    }

    private void OnButtonClicked()
    {
        if (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsDualViewActive)
        {
            PlanetOrbitCamera.Instance.ToggleDualView();
        }
    }

    private void OnViewModeChanged(CameraDualViewMode newMode)
    {
        RefreshVisualLabels(newMode);
    }

    private void RefreshState(bool immediate = false)
    {
        if (PlanetOrbitCamera.Instance == null) return;

        bool active = PlanetOrbitCamera.Instance.IsDualViewActive && !PlanetOrbitCamera.Instance.IsInTransitMode;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = active ? 1f : 0f;
            canvasGroup.interactable = active;
            canvasGroup.blocksRaycasts = active;
        }

        RefreshVisualLabels(PlanetOrbitCamera.Instance.CurrentDualViewMode);
    }

    private void RefreshVisualLabels(CameraDualViewMode mode)
    {
        if (mode == CameraDualViewMode.StationView)
        {
            if (modeLabel != null) modeLabel.text = toPlanetText;
            if (modeIcon != null && planetIcon != null) modeIcon.sprite = planetIcon;
        }
        else
        {
            if (modeLabel != null) modeLabel.text = toStationText;
            if (modeIcon != null && stationIcon != null) modeIcon.sprite = stationIcon;
        }
    }
}
