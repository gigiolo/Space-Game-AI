// --- File: _Scripts\EnergyButtonVisualUI.cs ---
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class EnergyButtonVisualUI : MonoBehaviour
{
    [Header("Riferimenti UI")]
    [Tooltip("L'immagine ad anello impostata su Filled -> Radial 360 (gira in senso antiorario)")]
    public Image progressRing;
    
    [Tooltip("L'immagine di sfondo rosso (rivelata man mano che il blu sparisce)")]
    public Image backRing;

    [Header("Impostazioni Colori")]
    [Tooltip("Colore iniziale del dischetto (Blu Elettrico nominale)")]
    public Color colorBlue = new Color(0f, 0.65f, 1f, 1f);

    [Tooltip("Colore quando la SafeZone è completata e durante l'overdrive (Rosso Fuoco)")]
    public Color colorRed = new Color(1f, 0.15f, 0.08f, 1f);

    [Tooltip("Colore del picco di lampeggio d'allarme")]
    public Color colorFlash = new Color(1f, 0.85f, 0.70f, 1f);

    [Tooltip("Colore quando rilasci il tasto e il dischetto si sta ricaricando")]
    public Color colorCoolingDown = new Color(0.2f, 0.6f, 0.85f, 0.9f);

    [Header("Animazione")]
    [Tooltip("Quanto velocemente compare/scompare il cerchio in dissolvenza (Fade)")]
    public float fadeSpeed = 5.0f;

    private CanvasGroup _canvasGroup;

    private void Awake()
    {
        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        _canvasGroup.alpha = 0f; // Nasconde all'avvio

        SetupRings();
    }

    private void SetupRings()
    {
        Image myImage = GetComponent<Image>();

        Transform blueChild = transform.Find("Pie_RadialBlue");
        if (blueChild != null)
        {
            progressRing = blueChild.GetComponent<Image>();
        }
        else if (myImage != null)
        {
            // Creiamo un GameObject figlio che gestirà il riempimento radiale blu in senso antiorario,
            // lasciando l'immagine del genitore come sfondo rosso rivelato sotto.
            GameObject childObj = new GameObject("Pie_RadialBlue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            childObj.transform.SetParent(transform, false);

            RectTransform childRt = childObj.GetComponent<RectTransform>();
            childRt.anchorMin = Vector2.zero;
            childRt.anchorMax = Vector2.one;
            childRt.sizeDelta = Vector2.zero;
            childRt.anchoredPosition = Vector2.zero;
            childRt.localRotation = Quaternion.identity;
            childRt.localScale = Vector3.one;

            progressRing = childObj.GetComponent<Image>();
            progressRing.sprite = myImage.sprite;
            progressRing.raycastTarget = false;
        }

        if (progressRing != null)
        {
            progressRing.type = Image.Type.Filled;
            progressRing.fillMethod = Image.FillMethod.Radial360;
            progressRing.fillOrigin = (int)Image.Origin360.Top;
            progressRing.fillClockwise = false; // Antiorario!
            progressRing.color = colorBlue;
        }

        if (backRing == null && myImage != null)
        {
            backRing = myImage;
            backRing.color = colorRed;
        }
    }

    private void Update()
    {
        if (GameManager.Instance == null || progressRing == null) return;

        float fillAmount = GameManager.Instance.EnergyButtonFillAmount;
        GameManager.EnergyButtonState state = GameManager.Instance.CurrentEnergyButtonState;
        bool isPressed = state == GameManager.EnergyButtonState.RampingUp || state == GameManager.EnergyButtonState.HoldingMax;
        bool isOverdrive = GameManager.Instance.IsInOverdrivePhase;
        bool isThermal = GameManager.Instance.IsInThermalHazardPhase;

        // 1. Gestione Trasparenza / Fade
        if (isPressed)
        {
            // Appena si inizia la pressione, compare immediatamente tutto visibile
            _canvasGroup.alpha = 1f;
        }
        else
        {
            // Se siamo in Idle ed è completamente ricaricato, sfuma dolcemente fino a scomparire
            float targetAlpha = (state == GameManager.EnergyButtonState.Idle && fillAmount >= 0.99f) ? 0f : 1f;
            _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, targetAlpha, Time.deltaTime * fadeSpeed);
        }

        if (_canvasGroup.alpha <= 0.01f) return;

        // 2. Animazione Grafica SafeZone & Overdrive
        if (isPressed)
        {
            if (!isOverdrive)
            {
                // FASE 1: SafeZone (1.0x -> SafeZoneMax)
                // Il disco si svuota progressivamente del blu in senso antiorario rivelando il rosso sotto.
                // Colori statici tipo torta a due spicchi netti (nessuna dissolvenza cromatica).
                progressRing.fillAmount = fillAmount;
                progressRing.color = colorBlue;

                if (backRing != null)
                {
                    backRing.color = colorRed;
                }
            }
            else
            {
                // FASE 2 (+15%) e FASE 3 (Calore):
                // Il blu è completamente esaurito (fill = 0) -> il dischetto è tutto rosso e LAMPEGGIA
                progressRing.fillAmount = 0f;

                if (backRing != null)
                {
                    float flashFreq = isThermal ? 16f : 9f; // Lampeggio ancora più rapido nella fase di calore critico
                    float flash = Mathf.PingPong(Time.time * flashFreq, 1f);
                    backRing.color = Color.Lerp(colorRed, colorFlash, flash);
                }
            }
        }
        else
        {
            // FASE DI RILASCIO / RICARICA
            // Il dischetto si ricarica tornando progressivamente a chiudere lo spicchio blu
            progressRing.fillAmount = fillAmount;
            progressRing.color = colorBlue;

            if (backRing != null)
            {
                backRing.color = colorRed;
            }
        }
    }
}
