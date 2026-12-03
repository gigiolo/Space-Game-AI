using UnityEngine;
using TMPro;
using UnityEngine.UI;
using BreakInfinity;
using System;

public class PlanetStatusButtonController : MonoBehaviour
{
    [Header("Riferimenti UI")]
    [Tooltip("Il testo all'interno del bottone che mostrava lo stato.")]
    [SerializeField] private TextMeshProUGUI statusLabel;

    [Tooltip("Se VERO, nasconde e disattiva il testo di stato dinamico per una visualizzazione pulita basata solo sull'icona.")]
    [SerializeField] private bool hideStatusText = true;

    [Tooltip("Testo di default quando non succede nulla (usato solo se hideStatusText è falso).")]
    [SerializeField] private string defaultText = "SYSTEM";

    [Header("Icone Warp Jump")]
    [Tooltip("Immagine principale dell'icona (es. 'Icon_Img'). Se non assegnata, viene cercata automaticamente nei figli.")]
    [SerializeField] private Image baseIconImage;

    [Tooltip("Immagine overlay con i dettagli luminosi. Se non assegnata, viene creata o trovata automaticamente a runtime.")]
    [SerializeField] private Image chargedIconImage;

    [Tooltip("Sprite per l'icona normale di Warp Jump.")]
    [SerializeField] private Sprite normalWarpSprite;

    [Tooltip("Sprite con dettagli luminosi quando la preparazione è al 100%. Se nullo, viene applicato un effetto luminoso brillante sullo sprite base.")]
    [SerializeField] private Sprite chargedWarpSprite;

    [Header("Dissolvenza di Carica (1 secondo)")]
    [Tooltip("Durata della dissolvenza in secondi quando si raggiunge il 100% di preparazione.")]
    [SerializeField] private float fadeDuration = 1.0f;

    [Tooltip("Colore/tinta dei dettagli luminosi a sistema carico.")]
    [SerializeField] private Color chargedGlowColor = new Color(0f, 0.9f, 1f, 1f); // Ciano elettrico / neon

    [Tooltip("Abilita una respirazione/pulsazione luminosa dolce quando il sistema è carico al 100%.")]
    [SerializeField] private bool pulseWhenCharged = true;

    [Tooltip("Velocità dell'effetto di respirazione luminosa.")]
    [SerializeField] private float pulseSpeed = 2.5f;

    [Tooltip("Valore minimo di intensità alpha durante la pulsazione (es. 0.75 - 1.0).")]
    [SerializeField] private float minPulseAlpha = 0.75f;

    [Header("Colori Stato Legacy (usati solo se hideStatusText = false)")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color prepColor = new Color(0f, 1f, 1f); // Ciano
    [SerializeField] private Color travelColor = new Color(1f, 0.8f, 0f); // Giallo/Arancio

    // Cache e stato runtime
    private PlanetManager _pm;
    private float _currentFade = 0f;
    private bool _isInitialized = false;

    /// <summary>
    /// Ritorna true se il sistema è completamente carico (preparazione al 100% e dissolvenza completata).
    /// </summary>
    public bool IsFullyCharged => _currentFade >= 0.99f;

    /// <summary>
    /// Progresso attuale della dissolvenza (0..1).
    /// </summary>
    public float FadeProgress => _currentFade;

    private float _readyEvalTimer = 0.20f;
    private bool _cachedInTransit = false;
    private bool _cachedIsReady = false;
    private const float READY_EVAL_INTERVAL = 0.20f;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Start()
    {
        EnsureInitialized();
        _pm = PlanetManager.Instance;
    }

    public void EnsureInitialized()
    {
        if (_isInitialized) return;

        // 1. Gestione etichetta di testo
        if (statusLabel == null)
            statusLabel = GetComponentInChildren<TextMeshProUGUI>();

        if (hideStatusText)
        {
            if (statusLabel != null)
                statusLabel.gameObject.SetActive(false);

            Transform stTr = transform.Find("StatusText");
            if (stTr != null)
                stTr.gameObject.SetActive(false);
        }

        // 2. Associazione immagine base
        if (baseIconImage == null)
        {
            Transform iconTr = transform.Find("Icon_Img");
            if (iconTr != null)
                baseIconImage = iconTr.GetComponent<Image>();

            if (baseIconImage == null)
            {
                // Prendi la prima Image figlia che non sia Background o Ring
                foreach (var img in GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject != gameObject && 
                        !img.name.Contains("Background") && 
                        !img.name.Contains("Ring") && 
                        !img.name.Contains("Glow"))
                    {
                        baseIconImage = img;
                        break;
                    }
                }
            }
        }

        if (baseIconImage != null && normalWarpSprite != null)
        {
            baseIconImage.sprite = normalWarpSprite;
        }

        // 3. Creazione o recupero dell'immagine overlay per i dettagli luminosi
        if (chargedIconImage == null && baseIconImage != null)
        {
            // Controlla se esiste già un figlio Glow
            Transform existingGlow = baseIconImage.transform.parent.Find("ChargedIcon_Glow");
            if (existingGlow == null)
                existingGlow = baseIconImage.transform.Find("ChargedIcon_Glow");

            if (existingGlow != null)
            {
                chargedIconImage = existingGlow.GetComponent<Image>();
            }
            else
            {
                // Crea l'oggetto overlay perfettamente sovrapposto a baseIconImage
                GameObject glowObj = new GameObject("ChargedIcon_Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                glowObj.transform.SetParent(baseIconImage.transform.parent, false);
                glowObj.transform.SetSiblingIndex(baseIconImage.transform.GetSiblingIndex() + 1);

                RectTransform glowRt = glowObj.GetComponent<RectTransform>();
                RectTransform baseRt = baseIconImage.rectTransform;

                glowRt.anchorMin = baseRt.anchorMin;
                glowRt.anchorMax = baseRt.anchorMax;
                glowRt.pivot = baseRt.pivot;
                glowRt.anchoredPosition = baseRt.anchoredPosition;
                glowRt.sizeDelta = baseRt.sizeDelta;
                glowRt.localScale = baseRt.localScale;
                glowRt.localRotation = baseRt.localRotation;

                chargedIconImage = glowObj.GetComponent<Image>();
                chargedIconImage.raycastTarget = false;
                chargedIconImage.preserveAspect = baseIconImage.preserveAspect;
            }
        }

        if (chargedIconImage != null)
        {
            Sprite desiredSprite = (chargedWarpSprite != null) ? chargedWarpSprite : (baseIconImage != null ? baseIconImage.sprite : null);
            if (desiredSprite != null) chargedIconImage.sprite = desiredSprite;

            Color c = chargedGlowColor;
            c.a = 0f;
            chargedIconImage.color = c;
            chargedIconImage.gameObject.SetActive(false);
        }

        _isInitialized = true;
    }

    private void Update()
    {
        if (_pm == null)
        {
            _pm = PlanetManager.Instance;
            if (_pm == null) return;
        }

        // Se hideStatusText è attivo, assicuriamoci che il testo rimanga disattivato
        if (hideStatusText)
        {
            if (statusLabel != null && statusLabel.gameObject.activeSelf)
                statusLabel.gameObject.SetActive(false);
        }

        // Verifica stato di viaggio e preparazione al 100% con throttling
        _readyEvalTimer += Time.deltaTime;
        if (_readyEvalTimer >= READY_EVAL_INTERVAL)
        {
            _readyEvalTimer = 0f;
            _cachedInTransit = InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit;
            _cachedIsReady = !_cachedInTransit && _pm.GetCurrentPlanetData() != null && _pm.IsPreparationComplete();
        }
        bool inTransit = _cachedInTransit;
        bool isReady = _cachedIsReady;

        // Aggiorna sprite base se assegnato da inspector
        if (baseIconImage != null && normalWarpSprite != null && baseIconImage.sprite != normalWarpSprite)
        {
            baseIconImage.sprite = normalWarpSprite;
        }

        // Calcola target di dissolvenza (1.0 = carico al 100%, 0.0 = non pronto)
        float targetFade = isReady ? 1.0f : 0.0f;
        float speed = Mathf.Max(0.01f, fadeDuration);
        _currentFade = Mathf.MoveTowards(_currentFade, targetFade, Time.deltaTime / speed);

        // Applica dissolvenza e dettagli luminosi all'overlay
        if (chargedIconImage != null)
        {
            if (_currentFade > 0.001f)
            {
                if (!chargedIconImage.gameObject.activeSelf)
                    chargedIconImage.gameObject.SetActive(true);

                Sprite targetGlowSprite = (chargedWarpSprite != null) ? chargedWarpSprite : (baseIconImage != null ? baseIconImage.sprite : null);
                if (chargedIconImage.sprite != targetGlowSprite && targetGlowSprite != null)
                {
                    chargedIconImage.sprite = targetGlowSprite;
                }

                float alpha = _currentFade;

                // Pulsazione energetica quando è al 100% (sistema carico)
                if (pulseWhenCharged && _currentFade >= 0.99f)
                {
                    float wave = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
                    alpha *= Mathf.Lerp(minPulseAlpha, 1.0f, wave);
                }

                Color c = chargedGlowColor;
                c.a = chargedGlowColor.a * alpha;
                chargedIconImage.color = c;
            }
            else
            {
                if (chargedIconImage.gameObject.activeSelf)
                    chargedIconImage.gameObject.SetActive(false);
            }
        }

        // Aggiornamento testo legacy (solo se hideStatusText è stato volutamente disattivato dall'utente)
        if (!hideStatusText && statusLabel != null)
        {
            if (inTransit)
            {
                statusLabel.text = "WARP";
                statusLabel.color = travelColor;
            }
            else if (isReady)
            {
                statusLabel.text = "READY";
                statusLabel.color = Color.green;
            }
            else
            {
                statusLabel.text = defaultText;
                statusLabel.color = normalColor;
            }
        }
    }

    /// <summary>
    /// Consente di impostare o cambiare dinamicamente lo sprite normale di Warp Jump.
    /// </summary>
    public void SetNormalWarpSprite(Sprite sprite)
    {
        normalWarpSprite = sprite;
        if (baseIconImage != null && sprite != null)
        {
            baseIconImage.sprite = sprite;
        }
    }

    /// <summary>
    /// Consente di impostare o cambiare dinamicamente lo sprite arricchito con dettagli luminosi.
    /// </summary>
    public void SetChargedWarpSprite(Sprite sprite)
    {
        chargedWarpSprite = sprite;
        if (chargedIconImage != null && sprite != null)
        {
            chargedIconImage.sprite = sprite;
        }
    }
}
