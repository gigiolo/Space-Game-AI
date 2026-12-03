using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Controller UI discreto per avviare o invertire la transizione tra Vista Pianeta e Mappa Olografica 3D.
/// Puo' essere agganciato a qualsiasi Button della HUD del pianeta o della mappa.
/// </summary>
public class HoloMapToggleButtonUI : MonoBehaviour
{
    [Header("Riferimenti UI")]
    [Tooltip("Il pulsante per alternare la vista (se vuoto, cerca Button su questo GameObject).")]
    [SerializeField] private Button toggleButton;

    [Tooltip("Etichetta di testo opzionale all'interno del pulsante.")]
    [SerializeField] private TextMeshProUGUI modeLabel;

    [Tooltip("Icona o immagine del pulsante per feedback visivo opzionale.")]
    [SerializeField] private Image modeIcon;

    [Header("Testi e Icone")]
    [Tooltip("Testo mostrato quando si e' sul Pianeta (indica l'azione di aprire la Mappa 3D).")]
    [SerializeField] private string toMapText = "MAPPA 3D";

    [Tooltip("Testo mostrato quando si e' nella Mappa 3D (indica l'azione di tornare al Pianeta).")]
    [SerializeField] private string toPlanetText = "PIANETA";

    [Tooltip("Icona mostrata quando si e' sul Pianeta (opzionale).")]
    [SerializeField] private Sprite mapIcon;

    [Tooltip("Icona mostrata quando si e' nella Mappa 3D (opzionale).")]
    [SerializeField] private Sprite planetIcon;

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
            PlanetOrbitCamera.Instance.OnHoloMapModeChanged += OnHoloMapModeChanged;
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
            PlanetOrbitCamera.Instance.OnHoloMapModeChanged -= OnHoloMapModeChanged;
        }
    }

    private void Update()
    {
        // Se si e' in viaggio spaziale (transit), nasconde temporaneamente il pulsante
        bool shouldBeVisible = PlanetOrbitCamera.Instance != null 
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
        if (PlanetOrbitCamera.Instance != null)
        {
            PlanetOrbitCamera.Instance.ToggleHoloMap();
        }
    }

    private void OnHoloMapModeChanged(bool isInMap)
    {
        RefreshVisualLabels(isInMap);
    }

    private void RefreshState(bool immediate = false)
    {
        if (PlanetOrbitCamera.Instance == null) return;

        bool isInMap = PlanetOrbitCamera.Instance.IsInHoloMapMode;
        RefreshVisualLabels(isInMap);
    }

    private void RefreshVisualLabels(bool isInMap)
    {
        if (!isInMap)
        {
            if (modeLabel != null) modeLabel.text = toMapText;
            if (modeIcon != null && mapIcon != null) modeIcon.sprite = mapIcon;
        }
        else
        {
            if (modeLabel != null) modeLabel.text = toPlanetText;
            if (modeIcon != null && planetIcon != null) modeIcon.sprite = planetIcon;
        }
    }
}
