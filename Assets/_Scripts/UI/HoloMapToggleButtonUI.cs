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

    [Tooltip("Se false, lascia il controllo dell'alpha di base al TutorialManager e nasconde il pulsante solo durante il transito planetario.")]
    [SerializeField] private bool manageFullVisibility = false;

    private bool _wasInTransit = false;
    private float _alphaBeforeTransit = 1f;
    private bool _interactableBeforeTransit = true;
    private bool _blocksRaycastsBeforeTransit = true;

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
        bool isInTransit = PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsInTransitMode;
        bool shouldBeVisible = PlanetOrbitCamera.Instance != null && !isInTransit;

        if (manageFullVisibility)
        {
            if (canvasGroup != null)
            {
                float targetAlpha = shouldBeVisible ? 1f : 0f;
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, Time.deltaTime * 6f);
                canvasGroup.interactable = shouldBeVisible;
                canvasGroup.blocksRaycasts = shouldBeVisible;
            }
            else if (gameObject.activeSelf != shouldBeVisible)
            {
                gameObject.SetActive(shouldBeVisible);
            }
            return;
        }

        // Gestione non distruttiva: preserva gli stati alpha impostati da TutorialManager
        if (isInTransit && !_wasInTransit)
        {
            _wasInTransit = true;
            if (canvasGroup != null)
            {
                _alphaBeforeTransit = canvasGroup.alpha;
                _interactableBeforeTransit = canvasGroup.interactable;
                _blocksRaycastsBeforeTransit = canvasGroup.blocksRaycasts;
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
        }
        else if (!isInTransit && _wasInTransit)
        {
            _wasInTransit = false;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = _alphaBeforeTransit;
                canvasGroup.interactable = _interactableBeforeTransit;
                canvasGroup.blocksRaycasts = _blocksRaycastsBeforeTransit;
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
