using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Effetto di lampeggio per elementi grafici UI (TextMeshProUGUI o Image).
/// Utilizzato per attirare l'attenzione su avvisi di gioco (es. limite logistico).
/// </summary>
public class BlinkingUIEffect : MonoBehaviour
{
    [Tooltip("Frequenza del lampeggio al secondo (es. 3 = 3 lampeggi al secondo).")]
    public float blinkFrequency = 3.0f;

    [Tooltip("Colore base del lampeggio (es. rosso vivo per allerta).")]
    public Color warningColor = new Color(1f, 0.2f, 0.2f, 1f);

    [Tooltip("Alpha minimo durante il lampeggio.")]
    [Range(0f, 1f)]
    public float minAlpha = 0.15f;

    [Tooltip("Alpha massimo durante il lampeggio.")]
    [Range(0f, 1f)]
    public float maxAlpha = 1.0f;

    [Tooltip("Se true, usa un lampeggio intermittente netto On/Off; se false, una pulsazione morbida.")]
    public bool sharpBlink = true;

    private Graphic _graphic;

    private void Awake()
    {
        _graphic = GetComponent<Graphic>();
        if (_graphic == null)
        {
            _graphic = GetComponentInChildren<Graphic>();
        }
    }

    private void OnEnable()
    {
        ApplyColor(maxAlpha);
    }

    private void Update()
    {
        if (_graphic == null) return;

        float alpha;
        if (sharpBlink)
        {
            // Intermittenza netta: visibile nella prima metà del ciclo, attenuato nella seconda
            alpha = (Mathf.Repeat(Time.unscaledTime * blinkFrequency, 1f) < 0.5f) ? maxAlpha : minAlpha;
        }
        else
        {
            // Transizione morbida sinusoidale
            float t = (Mathf.Sin(Time.unscaledTime * blinkFrequency * Mathf.PI * 2f) + 1f) * 0.5f;
            alpha = Mathf.Lerp(minAlpha, maxAlpha, t);
        }

        ApplyColor(alpha);
    }

    public void ApplyColor(float alpha)
    {
        if (_graphic == null) return;
        Color c = warningColor;
        c.a = alpha;
        _graphic.color = c;
    }

    private void OnDisable()
    {
        ApplyColor(maxAlpha);
    }
}
