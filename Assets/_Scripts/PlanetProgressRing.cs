using UnityEngine;
using UnityEngine.UI;
using BreakInfinity;

[RequireComponent(typeof(Image))]
public class PlanetProgressRing : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Colore della barra mentre carica.")]
    [SerializeField] private Color progressColor = new Color(0f, 1f, 1f, 1f); // Ciano
    
    [Tooltip("Colore della barra quando il pianeta è pronto per il viaggio.")]
    [SerializeField] private Color readyColor = new Color(0f, 1f, 0f, 1f); // Verde

    [Tooltip("Velocità di riempimento visivo (smoothing).")]
    [SerializeField] private float smoothSpeed = 5.0f;

    [Header("Optional Feedback")]
    [Tooltip("Un oggetto opzionale (es. icona lucchetto aperto o particelle) da attivare quando pronto.")]
    [SerializeField] private GameObject readyIndicatorObj;

    // Riferimenti interni
    private Image _ringImage;
    private float _currentFill = 0f;
    private float _targetFill = 0f;
    private bool _isReady = false;
    private float _evalTimer = 0f;
    private const float EVAL_INTERVAL = 0.15f;

    private void Awake()
    {
        _ringImage = GetComponent<Image>();
        _ringImage.type = Image.Type.Filled; // Forza il tipo Filled per sicurezza
        _ringImage.fillMethod = Image.FillMethod.Radial360;
        _ringImage.fillOrigin = (int)Image.Origin360.Top;
        
        // Reset iniziale
        _ringImage.fillAmount = 0f;
        if (readyIndicatorObj) readyIndicatorObj.SetActive(false);
        _evalTimer = EVAL_INTERVAL; // Forza valutazione al primo frame
    }

    private void Update()
    {
        if (PlanetManager.Instance == null) return;

        _evalTimer += Time.deltaTime;
        if (_evalTimer >= EVAL_INTERVAL)
        {
            _evalTimer = 0f;

            PlanetData currentPlanet = PlanetManager.Instance.GetCurrentPlanetData();
            PlanetData nextPlanet = PlanetManager.Instance.GetNextPlanetData();

            if (currentPlanet == null || nextPlanet == null)
            {
                float fallbackFill = (currentPlanet != null) ? 1f : 0f;
                _ringImage.fillAmount = fallbackFill;
                _currentFill = fallbackFill;
                _targetFill = fallbackFill;
                _ringImage.color = (currentPlanet != null) ? readyColor : progressColor;
                if (readyIndicatorObj && readyIndicatorObj.activeSelf) readyIndicatorObj.SetActive(false);
                return;
            }

            BigDouble currentValue = PlanetManager.Instance.CalculatePlanetValue();
            BigDouble requiredValue = currentPlanet.GetRequiredPlanetValue();

            float targetFill = 0f;
            if (requiredValue > 0)
            {
                double ratio = (currentValue / requiredValue).ToDouble();
                targetFill = Mathf.Clamp01((float)ratio);
            }

            _targetFill = targetFill;
            _isReady = PlanetManager.Instance.IsPreparationComplete();

            Color targetColor = _isReady ? readyColor : progressColor;
            if (_ringImage.color != targetColor)
            {
                _ringImage.color = targetColor;
            }

            if (readyIndicatorObj && readyIndicatorObj.activeSelf != _isReady)
            {
                readyIndicatorObj.SetActive(_isReady);
            }
        }

        if (Mathf.Abs(_currentFill - _targetFill) > 0.0005f)
        {
            _currentFill = Mathf.Lerp(_currentFill, _targetFill, Time.deltaTime * smoothSpeed);
            _ringImage.fillAmount = _currentFill;
        }
    }
}