// --- File: _Scripts\PlanetStatusButtonController.cs ---
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.Sprites;

public class PlanetStatusButtonController : MonoBehaviour
{
    private const string VORTEX_CHILD_NAME = "ChargedVortex_Back";
    private const string LEGACY_GLOW_CHILD_NAME = "ChargedIcon_Glow";
    private const string VORTEX_MATERIAL_RESOURCE_PATH = "Mat_UI_IridescentVortex";
    private const string VORTEX_SHADER_NAME = "UI/IridescentVortexIcon";
    private const float READY_EVAL_INTERVAL = 0.20f;
    private const float INITIAL_ARM_OFFSET_DEGREES = 45f;

    private static readonly int PropVortexTime = Shader.PropertyToID("_VortexTime");
    private static readonly int PropIridescenceSpeed = Shader.PropertyToID("_IridescenceSpeed");
    private static readonly int PropIridescenceIntensity = Shader.PropertyToID("_IridescenceIntensity");
    private static readonly int PropSheenStrength = Shader.PropertyToID("_SheenStrength");
    private static readonly int PropHaloStrength = Shader.PropertyToID("_HaloStrength");
    private static readonly int PropHaloSpread = Shader.PropertyToID("_HaloSpread");
    private static readonly int PropSpriteUVRect = Shader.PropertyToID("_SpriteUVRect");

    [Header("Riferimenti UI")]
    [Tooltip("Il testo all'interno del bottone che mostrava lo stato.")]
    [SerializeField] private TextMeshProUGUI statusLabel;

    [Tooltip("Se VERO, nasconde e disattiva il testo di stato dinamico per una visualizzazione pulita basata solo sull'icona.")]
    [SerializeField] private bool hideStatusText = true;

    [Tooltip("Testo di default quando non succede nulla (usato solo se hideStatusText è falso).")]
    [SerializeField] private string defaultText = "SYSTEM";

    [Header("Icone Vortice Spazio-Temporale (2 Livelli Sovrapposti)")]
    [Tooltip("Icona frontale (es. 'Icon_Img'). Resta ferma quando il varco è inattivo e ruota leggermente in senso opposto quando il vortice parte.")]
    [SerializeField] private Image baseIconImage;

    [Tooltip("Icona posteriore del vortice attivo. Se non assegnata, viene creata automaticamente DIETRO all'icona frontale.")]
    [SerializeField] private Image chargedIconImage;

    [Tooltip("Sprite opzionale per forzare l'icona frontale. Se nullo, mantiene lo sprite già presente su Icon_Img.")]
    [SerializeField] private Sprite normalWarpSprite;

    [Tooltip("Sprite opzionale per l'icona posteriore rotante. Se nullo, usa automaticamente lo stesso sprite dell'icona frontale.")]
    [SerializeField] private Sprite chargedWarpSprite;

    [Header("Animazione Vortice Attivato")]
    [Tooltip("Durata della dissolvenza in secondi quando il varco diventa attivabile.")]
    [SerializeField] private float fadeDuration = 0.85f;

    [Tooltip("Velocità di rotazione in SENSO ANTIORARIO (gradi al secondo) dell'icona posteriore.")]
    [Range(10f, 360f)]
    [SerializeField] private float vortexRotationSpeed = 60f;

    [Tooltip("Velocità della leggera rotazione in SENSO CONTRARIO (orario, gradi al secondo) dell'icona sopra quando il vortice è attivo.")]
    [Range(0f, 180f)]
    [SerializeField] private float frontIconCounterRotationSpeed = 15f;

    [Tooltip("Scala relativa dell'icona posteriore rispetto a quella frontale (1 = identica dimensione).")]
    [Range(0.85f, 1.25f)]
    [SerializeField] private float vortexScaleMultiplier = 1.0f;

    [Tooltip("Tinta base dell'icona posteriore (bianco puro di default, arricchito dallo shader iridescente).")]
    [SerializeField] private Color vortexBaseTint = Color.white;

    [Header("Effetto Bianco Cangiante Iridescente")]
    [Tooltip("Materiale opzionale con lo shader UI/IridescentVortexIcon. Se nullo, viene caricato automaticamente da Resources.")]
    [SerializeField] private Material vortexMaterialTemplate = null;

    [Tooltip("Velocità con cui i riflessi madreperla/iridescenti scorrono lungo i bracci del vortice.")]
    [Range(0.2f, 6.0f)]
    [SerializeField] private float iridescenceSpeed = 2.2f;

    [Tooltip("Intensità delle sfumature pastello iridescenti sopra la base bianca (valori moderati = bianco cangiante elegante).")]
    [Range(0.0f, 0.85f)]
    [SerializeField] private float iridescenceIntensity = 0.36f;

    [Tooltip("Intensità dei riflessi speculari bianco diamante lungo la spirale.")]
    [Range(0.0f, 1.0f)]
    [SerializeField] private float whiteSheenStrength = 0.55f;

    [Tooltip("Intensità del morbido alone luminoso attorno ai tratti dell'icona posteriore.")]
    [Range(0.0f, 1.0f)]
    [SerializeField] private float haloStrength = 0.38f;

    [Tooltip("Ampiezza in texel dell'alone luminoso attorno ai tratti dell'icona posteriore.")]
    [Range(0.0f, 4.0f)]
    [SerializeField] private float haloSpread = 1.6f;

    [Tooltip("Abilita una lieve respirazione luminosa sull'icona posteriore quando il vortice è attivo.")]
    [SerializeField] private bool pulseWhenCharged = true;

    [Tooltip("Velocità della respirazione luminosa.")]
    [SerializeField] private float pulseSpeed = 2.5f;

    [Tooltip("Alpha minima dell'icona posteriore durante la respirazione (mantenuta alta per massima leggibilità del vortice).")]
    [Range(0.5f, 1.0f)]
    [SerializeField] private float vortexMinPulseAlpha = 0.88f;

    [Tooltip("Se VERO, disattiva il lampeggio periodico d'inversione colore del bottone (AttentionPulseEffect) mentre il vortice è pronto, così l'icona frontale resta davvero statica.")]
    [SerializeField] private bool suppressButtonFlashWhenReady = true;

    [Header("Colori Stato Legacy (usati solo se hideStatusText = false)")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color prepColor = new Color(0f, 1f, 1f);
    [SerializeField] private Color travelColor = new Color(1f, 0.8f, 0f);

    // Cache e stato runtime
    private PlanetManager _pm;
    private Material _runtimeVortexMaterial;
    private Sprite _lastAssignedVortexSprite;
    private float _currentFade = 0f;
    private float _currentVortexAngle = 0f;
    private float _currentFrontAngle = 0f;
    private float _initialFrontAngle = 0f;
    private float _vortexAnimTime = 0f;
    private bool _wasVortexVisible = false;
    private bool _isInitialized = false;

    private float _readyEvalTimer = READY_EVAL_INTERVAL;
    private bool _cachedInTransit = false;
    private bool _cachedIsReady = false;

    /// <summary>
    /// Ritorna true se il varco è pronto e la dissolvenza di attivazione del vortice è completata.
    /// </summary>
    public bool IsFullyCharged => _currentFade >= 0.99f;

    /// <summary>
    /// Progresso attuale della dissolvenza (0..1).
    /// </summary>
    public float FadeProgress => _currentFade;

    /// <summary>
    /// Indica a MenuNotificationController se evitare il lampeggio d'inversione colore del bottone
    /// lasciando spazio all'animazione dedicata del vortice a due livelli.
    /// </summary>
    public bool SuppressButtonFlashWhenReady => suppressButtonFlashWhenReady;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Start()
    {
        EnsureInitialized();
        _pm = PlanetManager.Instance;
    }

    private void OnDisable()
    {
        if (_isInitialized && baseIconImage != null)
        {
            _currentFrontAngle = _initialFrontAngle;
            baseIconImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _initialFrontAngle);
        }
    }

    private void OnDestroy()
    {
        if (_runtimeVortexMaterial != null)
        {
            Destroy(_runtimeVortexMaterial);
            _runtimeVortexMaterial = null;
        }
    }

    public void EnsureInitialized()
    {
        if (_isInitialized) return;

        // 1. Gestione etichetta di testo opzionale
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

        // 2. Associazione icona frontale statica (Icon_Img)
        if (baseIconImage == null)
        {
            Transform iconTr = transform.Find("Icon_Img");
            if (iconTr != null)
                baseIconImage = iconTr.GetComponent<Image>();

            if (baseIconImage == null)
            {
                Image[] childImages = GetComponentsInChildren<Image>(true);
                for (int i = 0; i < childImages.Length; i++)
                {
                    Image img = childImages[i];
                    if (img.gameObject != gameObject &&
                        !img.name.Contains("Background") &&
                        !img.name.Contains("Ring") &&
                        !img.name.Contains("Glow") &&
                        !img.name.Contains("Vortex"))
                    {
                        baseIconImage = img;
                        break;
                    }
                }
            }
        }

        if (baseIconImage != null)
        {
            _initialFrontAngle = baseIconImage.rectTransform.localEulerAngles.z;
            _currentFrontAngle = _initialFrontAngle;

            if (normalWarpSprite != null)
            {
                baseIconImage.sprite = normalWarpSprite;
            }
        }

        // 3. Creazione o recupero dell'icona posteriore del vortice (posizionata DIETRO a baseIconImage)
        if (chargedIconImage == null && baseIconImage != null && baseIconImage.transform.parent != null)
        {
            Transform parentTr = baseIconImage.transform.parent;
            Transform existingVortex = parentTr.Find(VORTEX_CHILD_NAME);
            if (existingVortex == null)
                existingVortex = parentTr.Find(LEGACY_GLOW_CHILD_NAME);
            if (existingVortex == null)
                existingVortex = baseIconImage.transform.Find(LEGACY_GLOW_CHILD_NAME);

            if (existingVortex != null)
            {
                existingVortex.name = VORTEX_CHILD_NAME;
                chargedIconImage = existingVortex.GetComponent<Image>();

                // Assicura che non abbia ThemedUIElement per restare sempre bianco iridescente
                ThemedUIElement accidentalTheme = existingVortex.GetComponent<ThemedUIElement>();
                if (accidentalTheme != null)
                    accidentalTheme.enabled = false;
            }
            else
            {
                GameObject vortexObj = new GameObject(VORTEX_CHILD_NAME, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                vortexObj.layer = baseIconImage.gameObject.layer;
                vortexObj.transform.SetParent(parentTr, false);
                chargedIconImage = vortexObj.GetComponent<Image>();
            }
        }

        if (chargedIconImage != null && baseIconImage != null)
        {
            EnsureVortexBehindBaseIcon();
            SyncVortexRectWithBaseIcon();

            chargedIconImage.raycastTarget = false;
            chargedIconImage.maskable = baseIconImage.maskable;
            chargedIconImage.preserveAspect = baseIconImage.preserveAspect;

            SetupIridescentMaterial();

            Sprite desiredSprite = GetDesiredVortexSprite();
            ApplyVortexSprite(desiredSprite);

            _currentVortexAngle = baseIconImage.rectTransform.localEulerAngles.z + INITIAL_ARM_OFFSET_DEGREES;
            chargedIconImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _currentVortexAngle);

            Color initCol = vortexBaseTint;
            initCol.a = 0f;
            chargedIconImage.color = initCol;
            chargedIconImage.gameObject.SetActive(false);
        }

        _isInitialized = true;
    }

    private void SetupIridescentMaterial()
    {
        if (chargedIconImage == null || _runtimeVortexMaterial != null) return;

        Material sourceMat = vortexMaterialTemplate;
        if (sourceMat == null)
        {
            sourceMat = Resources.Load<Material>(VORTEX_MATERIAL_RESOURCE_PATH);
        }

        if (sourceMat != null)
        {
            _runtimeVortexMaterial = new Material(sourceMat);
        }
        else
        {
            Shader iridescentShader = Shader.Find(VORTEX_SHADER_NAME);
            if (iridescentShader != null)
            {
                _runtimeVortexMaterial = new Material(iridescentShader);
            }
        }

        if (_runtimeVortexMaterial != null)
        {
            _runtimeVortexMaterial.name = "Mat_UI_IridescentVortex_Runtime";
            _runtimeVortexMaterial.hideFlags = HideFlags.DontSave;
            chargedIconImage.material = _runtimeVortexMaterial;
            PushStaticShaderParameters();
        }
    }

    private void PushStaticShaderParameters()
    {
        if (_runtimeVortexMaterial == null) return;

        _runtimeVortexMaterial.SetFloat(PropIridescenceSpeed, iridescenceSpeed);
        _runtimeVortexMaterial.SetFloat(PropIridescenceIntensity, iridescenceIntensity);
        _runtimeVortexMaterial.SetFloat(PropSheenStrength, whiteSheenStrength);
        _runtimeVortexMaterial.SetFloat(PropHaloStrength, haloStrength);
        _runtimeVortexMaterial.SetFloat(PropHaloSpread, haloSpread);
    }

    private void EnsureVortexBehindBaseIcon()
    {
        if (baseIconImage == null || chargedIconImage == null) return;

        Transform parentTr = baseIconImage.transform.parent;
        if (parentTr == null) return;

        if (chargedIconImage.transform.parent != parentTr)
        {
            chargedIconImage.transform.SetParent(parentTr, false);
        }

        // In Unity uGUI un fratello con SiblingIndex inferiore viene disegnato DIETRO a quello successivo.
        // Posizionandolo subito prima di baseIconImage resta sopra Background ma dietro Icon_Img.
        int baseIdx = baseIconImage.transform.GetSiblingIndex();
        int vortexIdx = chargedIconImage.transform.GetSiblingIndex();
        int desiredIdx = (vortexIdx < baseIdx) ? (baseIdx - 1) : baseIdx;
        desiredIdx = Mathf.Max(0, desiredIdx);

        if (vortexIdx != desiredIdx)
        {
            chargedIconImage.transform.SetSiblingIndex(desiredIdx);
        }
    }

    private void SyncVortexRectWithBaseIcon()
    {
        if (baseIconImage == null || chargedIconImage == null) return;

        RectTransform vortexRt = chargedIconImage.rectTransform;
        RectTransform baseRt = baseIconImage.rectTransform;

        vortexRt.anchorMin = baseRt.anchorMin;
        vortexRt.anchorMax = baseRt.anchorMax;
        vortexRt.pivot = baseRt.pivot;
        vortexRt.anchoredPosition = baseRt.anchoredPosition;
        vortexRt.sizeDelta = baseRt.sizeDelta;
        vortexRt.localScale = baseRt.localScale * vortexScaleMultiplier;
    }

    private Sprite GetDesiredVortexSprite()
    {
        if (chargedWarpSprite != null) return chargedWarpSprite;
        return baseIconImage != null ? baseIconImage.sprite : null;
    }

    private void ApplyVortexSprite(Sprite sprite)
    {
        if (chargedIconImage == null || sprite == null) return;

        if (chargedIconImage.sprite != sprite)
        {
            chargedIconImage.sprite = sprite;
        }

        if (_lastAssignedVortexSprite != sprite)
        {
            _lastAssignedVortexSprite = sprite;
            if (_runtimeVortexMaterial != null)
            {
                Vector4 outerUV = DataUtility.GetOuterUV(sprite);
                _runtimeVortexMaterial.SetVector(PropSpriteUVRect, outerUV);
            }
        }
    }

    private void Update()
    {
        if (_pm == null)
        {
            _pm = PlanetManager.Instance;
            if (_pm == null) return;
        }

        if (hideStatusText && statusLabel != null && statusLabel.gameObject.activeSelf)
        {
            statusLabel.gameObject.SetActive(false);
        }

        // Verifica periodica dello stato del varco spazio-temporale per ridurre il carico CPU
        float dt = Time.unscaledDeltaTime;
        _readyEvalTimer += dt;
        if (_readyEvalTimer >= READY_EVAL_INTERVAL)
        {
            _readyEvalTimer = 0f;
            _cachedInTransit = InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit;
            _cachedIsReady = !_cachedInTransit && _pm.GetCurrentPlanetData() != null && _pm.IsPreparationComplete();
        }

        bool inTransit = _cachedInTransit;
        bool isReady = _cachedIsReady;

        // Mantiene aggiornato lo sprite dell'icona frontale statica solo se forzato da Inspector
        if (baseIconImage != null && normalWarpSprite != null && baseIconImage.sprite != normalWarpSprite)
        {
            baseIconImage.sprite = normalWarpSprite;
        }

        // Calcola dissolvenza di attivazione del vortice posteriore (1 = attivo, 0 = spento)
        float targetFade = isReady ? 1.0f : 0.0f;
        float fadeTime = Mathf.Max(0.01f, fadeDuration);
        _currentFade = Mathf.MoveTowards(_currentFade, targetFade, dt / fadeTime);

        if (chargedIconImage != null)
        {
            if (_currentFade > 0.001f)
            {
                if (!chargedIconImage.gameObject.activeSelf)
                {
                    EnsureVortexBehindBaseIcon();
                    SyncVortexRectWithBaseIcon();
                    chargedIconImage.gameObject.SetActive(true);
                }

                // All'avvio dell'animazione sfasa l'angolo di 45° così i 4 bracci compaiono subito negli spazi vuoti
                if (!_wasVortexVisible)
                {
                    _wasVortexVisible = true;
                    _vortexAnimTime = 0f;
                    if (baseIconImage != null)
                    {
                        _currentFrontAngle = baseIconImage.rectTransform.localEulerAngles.z;
                    }
                    _currentVortexAngle = Mathf.Repeat(_currentFrontAngle + INITIAL_ARM_OFFSET_DEGREES, 360f);
                }

                ApplyVortexSprite(GetDesiredVortexSprite());

                // Mantieni allineata la scala e applica la leggera contro-rotazione (senso orario, -Z) all'icona sopra
                if (baseIconImage != null)
                {
                    Vector3 desiredScale = baseIconImage.rectTransform.localScale * vortexScaleMultiplier;
                    if (chargedIconImage.rectTransform.localScale != desiredScale)
                    {
                        chargedIconImage.rectTransform.localScale = desiredScale;
                    }

                    if (frontIconCounterRotationSpeed > 0.001f)
                    {
                        // Moltiplicato per _currentFade così accelera e decelera dolcemente insieme all'attivazione del vortice
                        _currentFrontAngle = Mathf.Repeat(_currentFrontAngle - (frontIconCounterRotationSpeed * _currentFade * dt), 360f);
                        baseIconImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _currentFrontAngle);
                    }
                }

                // Rotazione continua in SENSO ANTIORARIO (+Z in coordinate UI Canvas di Unity) dell'icona sotto
                _currentVortexAngle = Mathf.Repeat(_currentVortexAngle + vortexRotationSpeed * dt, 360f);
                chargedIconImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _currentVortexAngle);

                // Avanzamento tempo iridescenza
                _vortexAnimTime += dt;
                float alpha = _currentFade;

                if (pulseWhenCharged && _currentFade >= 0.99f)
                {
                    float wave = (Mathf.Sin(_vortexAnimTime * pulseSpeed) + 1f) * 0.5f;
                    alpha *= Mathf.Lerp(vortexMinPulseAlpha, 1.0f, wave);
                }

                if (_runtimeVortexMaterial != null)
                {
                    _runtimeVortexMaterial.SetFloat(PropVortexTime, _vortexAnimTime);
                    _runtimeVortexMaterial.SetFloat(PropIridescenceSpeed, iridescenceSpeed);
                    _runtimeVortexMaterial.SetFloat(PropIridescenceIntensity, iridescenceIntensity);
                    _runtimeVortexMaterial.SetFloat(PropSheenStrength, whiteSheenStrength);
                    _runtimeVortexMaterial.SetFloat(PropHaloStrength, haloStrength);
                    _runtimeVortexMaterial.SetFloat(PropHaloSpread, haloSpread);

                    Color c = vortexBaseTint;
                    c.a = vortexBaseTint.a * alpha;
                    chargedIconImage.color = c;
                }
                else
                {
                    // Fallback C# nel caso estremo in cui lo shader non sia disponibile
                    float hue = Mathf.Repeat(_vortexAnimTime * iridescenceSpeed * 0.18f, 1.0f);
                    Color pastel = Color.HSVToRGB(hue, Mathf.Clamp01(iridescenceIntensity * 0.75f), 1.0f);
                    Color fallbackCol = Color.Lerp(Color.white, pastel, 0.65f) * vortexBaseTint;
                    fallbackCol.a = vortexBaseTint.a * alpha;
                    chargedIconImage.color = fallbackCol;
                }
            }
            else
            {
                _wasVortexVisible = false;
                if (chargedIconImage.gameObject.activeSelf)
                {
                    chargedIconImage.gameObject.SetActive(false);
                }
            }
        }

        // Aggiornamento testo legacy (solo se hideStatusText è disattivato)
        if (!hideStatusText && statusLabel != null)
        {
            if (inTransit)
            {
                statusLabel.text = "VARCO";
                statusLabel.color = travelColor;
            }
            else if (isReady)
            {
                statusLabel.text = "PRONTO";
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
    /// Consente di impostare dinamicamente lo sprite dell'icona frontale statica.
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
    /// Consente di impostare dinamicamente lo sprite dell'icona posteriore del vortice.
    /// </summary>
    public void SetChargedWarpSprite(Sprite sprite)
    {
        chargedWarpSprite = sprite;
        ApplyVortexSprite(GetDesiredVortexSprite());
    }
}
