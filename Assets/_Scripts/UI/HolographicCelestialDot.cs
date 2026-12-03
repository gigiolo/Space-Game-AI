// --- File: _Scripts\UI\HolographicCelestialDot.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

/// <summary>
/// Rappresenta un corpo celeste / destinazione di esplorazione spaziale sulla Mappa Olografica 3D.
/// Mostra in modo chiaro e immediato l'icona ufficiale del settore (Sprite), il cerchietto HUD di mira,
/// il nome della destinazione e lo stato/progresso delle scansioni (es. 1/3, COLONIZZATO, IN ARRIVO),
/// garantendo dimensioni costanti e leggibili a qualsiasi livello di zoom e fascia (Tier 1..4).
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public class HolographicCelestialDot : MonoBehaviour
{
    [Header("Dati Settore")]
    public SectorTargetSO sectorData;
    public SectorProgressSaveData progressData;
    public int currentScans;
    public bool isCompleted;

    [Header("Parametri Visivi & Colore Individuale")]
    [Header("Stile Tattico Olografico")]
    [Tooltip("Se true, adotta la palette Monocromatica Tattica Olografica (Ciano / Blu Elettrico) concordata.")]
    public bool useTacticalMonochrome = true;

    [Tooltip("Colore individuale della sfera celeste e del suo anello. Modificabile in tempo reale nell'Inspector!")]
    public Color sphereColor = new Color(0f, 0.92f, 1f, 1f);
    [SerializeField] private MeshRenderer dotRenderer;
    [SerializeField] private SphereCollider touchCollider;
    [SerializeField] private LineRenderer orbitCircleRing; // Piccolo anello circolare attorno all'astro

    [Header("1. Pallino Orbitale (Simile al Pianeta Centrale)")]
    [Tooltip("Sprite per il pallino sul piano dell'orbita (se null carica il cerchio pieno standard del pianeta centrale).")]
    public Sprite dotSprite;
    [Tooltip("Scala base del pallino sulla mappa orbitale.")]
    public float dotScale = 0.08f;
    [SerializeField] private SpriteRenderer dotSpriteRenderer;

    [Header("2. Segmento Verticale (Stelo)")]
    [Tooltip("Altezza base dello stelo verticale che sale dall'orbita verso l'icona.")]
    public float stemHeight = 0.45f;
    [Tooltip("Spessore del segmento verticale.")]
    public float stemWidth = 0.012f;
    [Tooltip("Colore del segmento verticale (se alpha > 0 usa questo colore, altrimenti eredita il colore della destinazione).")]
    public Color stemColor = new Color(0f, 0.88f, 1f, 0.65f);
    [SerializeField] private LineRenderer verticalStemLine;

    [Header("3. Icona Sospesa & Prefab")]
    [Tooltip("Prefab personalizzato dell'icona da istanziare in cima al segmento verticale (se null, usa lo SpriteRenderer standard).")]
    public GameObject customIconPrefab;
    [SerializeField] private Transform iconRootTransform;
    [SerializeField] private GameObject instantiatedCustomIcon;
    [SerializeField] private SpriteRenderer iconSpriteRenderer;
    [SerializeField] private SphereCollider iconTouchCollider;

    [Header("4. Targhetta Informativa HUD")]
    [Tooltip("Mostra la targhetta con nome e stato sempre visibile in idle (se false, compare solo alla selezione/click).")]
    public bool showIdleNameplate = false;
    [Tooltip("Prefab personalizzato per la targhetta informativa HUD (se null, usa la grafica procedurale).")]
    public GameObject customLabelPrefab;
    [SerializeField] private GameObject hudRootGo;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI statusBadgeText;
    [SerializeField] private Image badgeBgImage;

    [Header("Anello Indicatore HUD (Idle & Selezione)")]
    [Tooltip("Colore del cerchietto quando non è selezionato (ciano/grigio tenue olografico).")]
    public Color idleRingColor = new Color(0.70f, 0.85f, 0.95f, 0.60f);
    [Tooltip("Raggio del cerchietto attorno al corpo celeste.")]
    public float ringRadius = 0.16f;
    [Tooltip("Spessore ultra-fine del cerchietto di riconoscimento.")]
    public float ringWidth = 0.010f;
    [Tooltip("Moltiplicatore di scala per l'icona sprite interna.")]
    public float iconScaleMultiplier = 1.0f;
    [Tooltip("Moltiplicatore di scala per l'etichetta testuale HUD.")]
    public float labelScaleMultiplier = 1.0f;
    [Tooltip("Indica se una sonda è attualmente in viaggio verso questo corpo celeste.")]
    public bool hasActiveFlightIncoming = false;

    [Header("Cerchio Progresso Esplorazione & Colonizzazione")]
    [Tooltip("Colore del cerchio quando la destinazione è ignota (0 viaggi completati).")]
    public Color unknownRingColor = new Color(0.45f, 0.48f, 0.52f, 0.85f);
    [Tooltip("Colore dell'arco di progresso durante e al completamento dell'esplorazione.")]
    public Color explorationRingColor = new Color(0.12f, 0.95f, 0.45f, 1.0f);
    [Tooltip("Colore dell'arco di progresso durante e al completamento della colonizzazione.")]
    public Color colonizationRingColor = new Color(0.784f, 0.314f, 1.0f, 1.0f);
    [Tooltip("Durata (in secondi) dell'animazione fluida del riempimento quando il progresso avanza.")]
    public float ringProgressAnimDuration = 0.4f;

    [Header("Dimensione Costante su Schermo (Indipendente da Zoom)")]
    [Tooltip("Se true, l'anello, l'icona, il testo e l'area di tocco mantengono sempre la stessa dimensione a schermo indipendentemente dal livello di zoom.")]
    public bool keepConstantScreenSize = true;
    [Tooltip("Distanza focale di riferimento della telecamera (Tier 1 = 18).")]
    public float referenceDistance = 18f;

    [Header("Rotazione Spaziale sul Posto (Tier 5 & Anomalie)")]
    [Tooltip("Se abilitato, l'oggetto compie una rotazione continua sul posto nello spazio (senza traslazione orbitale).")]
    public bool enableSelfRotation = false;
    [Tooltip("Velocità di rotazione in gradi al secondo.")]
    public float selfRotationSpeed = 22f;
    [Tooltip("Asse 3D di rotazione per oggetti e prefab.")]
    public Vector3 selfRotationAxis = new Vector3(0.2f, 1f, 0.15f);
    private float _selfRotationAngle = 0f;

    [Header("Stato Animazione Selezione")]
    [HideInInspector] public float animStemLift = 0f;
    [HideInInspector] public float animHorizontalShift = 0f;

    public Color dotColor { get; private set; }
    public string astronomicalDistance { get; private set; }
    public HolographicOrbitRenderer parentOrbit { get; set; }
    public LineRenderer OrbitCircleRing => orbitCircleRing;

    public Vector3 IconWorldPosition => iconRootTransform != null 
        ? iconRootTransform.position 
        : (transform.position + (Vector3.up * (CurrentStemHeight + animStemLift)) + ((_targetCamera != null ? _targetCamera.transform.right : Vector3.right) * animHorizontalShift));
    public Vector3 DotWorldPosition => transform.position;
    public float CurrentStemHeight => stemHeight * _lastScaleFactor;

    private float _lastScaleFactor = 1f;
    private const float BASE_DOT_SCALE = 0.18f;
    private const float BASE_TOUCH_RADIUS = 1.4f;

    public float CurrentScaledRadius => (keepConstantScreenSize && _lastScaleFactor > 0f) ? (ringRadius * _lastScaleFactor) : ringRadius;

    private MaterialPropertyBlock _propBlock;
    private static readonly int ColorPropId = Shader.PropertyToID("_TintColor");
    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

    private Camera _targetCamera;
    private bool _isSelected = false;
    private const int RING_SEGMENTS = 32;
    private readonly Vector3[] _ringPoints = new Vector3[RING_SEGMENTS];

    private Image _ringBaseImage;
    private Image _ringProgressImage;
    private int _displayStage = 0; // 0 = Esplorazione (Grigio->Verde), 1 = Colonizzazione (Verde->Viola), 2 = Colonia 100% (Viola)
    private int _targetStage = 0;
    private float _displayFill = 0f;
    private float _targetFill = 0f;
    private float _animStartFill = 0f;
    private float _animEndFill = 0f;
    private float _ringAnimTimer = 0f;
    private bool _isAnimatingRing = false;
    private bool _hasInitializedRingState = false;

    public void SyncProgress(SectorProgressSaveData progress, int scans, bool animate = true)
    {
        progressData = progress;
        currentScans = scans;
        isCompleted = (progress != null && progress.isCompleted) || (sectorData != null && scans >= sectorData.requiredScans);
        UpdateHUDLabels();
        UpdateRingProgressState(animate);
    }

    private void ComputeRingTargetState(out int stage, out float fill)
    {
        int reqScans = sectorData != null ? Mathf.Max(1, sectorData.requiredScans) : 1;
        int scans = Mathf.Max(0, currentScans);
        bool explored = (progressData != null && progressData.isCompleted) || scans >= reqScans;

        int reqColProbes = sectorData != null ? Mathf.Max(1, sectorData.GetEffectiveRequiredColonizationProbes()) : 1;
        int colProbes = progressData != null ? Mathf.Max(0, progressData.currentColonizationProbes) : 0;
        bool colonized = (progressData != null && progressData.isColonized) || (explored && colProbes >= reqColProbes);

        if (colonized)
        {
            stage = 2;
            fill = 1f;
        }
        else if (explored)
        {
            stage = 1;
            fill = Mathf.Clamp01((float)colProbes / reqColProbes);
        }
        else
        {
            stage = 0;
            fill = Mathf.Clamp01((float)scans / reqScans);
        }
    }

    private void GetStageColors(int stage, out Color baseCol, out Color progressCol)
    {
        if (stage >= 2)
        {
            baseCol = colonizationRingColor;
            progressCol = colonizationRingColor;
        }
        else if (stage == 1)
        {
            baseCol = explorationRingColor;
            progressCol = colonizationRingColor;
        }
        else
        {
            baseCol = unknownRingColor;
            progressCol = explorationRingColor;
        }
    }

    private void UpdateRingProgressState(bool animate)
    {
        ComputeRingTargetState(out int newStage, out float newFill);
        _targetStage = newStage;
        _targetFill = newFill;

        if (!animate || !_hasInitializedRingState || ringProgressAnimDuration <= 0.01f)
        {
            _displayStage = newStage;
            _displayFill = newFill;
            _isAnimatingRing = false;
            _hasInitializedRingState = true;
            ApplyRingVisuals();
            return;
        }

        if (newStage == _displayStage && Mathf.Approximately(newFill, _displayFill))
        {
            _isAnimatingRing = false;
            ApplyRingVisuals();
            return;
        }

        if (newStage < _displayStage || (newStage == _displayStage && newFill < _displayFill))
        {
            _displayStage = newStage;
            _displayFill = newFill;
            _isAnimatingRing = false;
            ApplyRingVisuals();
            return;
        }

        _animStartFill = _displayFill;
        _animEndFill = (newStage > _displayStage) ? 1f : newFill;
        _ringAnimTimer = 0f;
        _isAnimatingRing = true;
        ApplyRingVisuals();
    }

    private void ApplyRingVisuals()
    {
        if (_ringBaseImage == null && _ringProgressImage == null) return;

        GetStageColors(_displayStage, out Color baseCol, out Color progressCol);

        float pulse = 0f;
        bool pulseActive = hasActiveFlightIncoming;
        if (pulseActive)
        {
            pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.0f);
        }

        bool pulseProgressLayer = pulseActive && _displayFill > 0.001f;
        bool pulseBaseLayer = pulseActive && !pulseProgressLayer;

        if (_ringBaseImage != null)
        {
            Color effectiveBase = baseCol;
            if (pulseBaseLayer)
            {
                effectiveBase = Color.Lerp(baseCol * 0.65f, Color.Lerp(baseCol, Color.white, 0.45f), pulse);
                effectiveBase.a = Mathf.Lerp(0.55f, 1.0f, pulse);
            }
            _ringBaseImage.color = effectiveBase;
        }

        if (_ringProgressImage != null)
        {
            _ringProgressImage.fillAmount = Mathf.Clamp01(_displayFill);
            Color effectiveProg = progressCol;
            if (pulseProgressLayer)
            {
                effectiveProg = Color.Lerp(progressCol * 0.65f, Color.Lerp(progressCol, Color.white, 0.45f), pulse);
                effectiveProg.a = Mathf.Lerp(0.55f, 1.0f, pulse);
            }
            _ringProgressImage.color = effectiveProg;
            _ringProgressImage.enabled = _displayFill > 0.001f;
        }
    }

    // Palette neon astronomica ispirata a Space Engine per differenziare nettamente le orbite e i corpi celesti
    public static readonly Color[] SpaceEnginePalette = new Color[]
    {
        new Color(0.12f, 0.95f, 0.48f, 1.0f), // Verde Smeraldo / Lime Neon (#1FF27A) - prima orbita
        new Color(1.00f, 0.28f, 0.38f, 1.0f), // Rosso Corallo / Crimson Neon (#FF4761) - seconda orbita
        new Color(0.00f, 0.88f, 1.00f, 1.0f), // Ciano Elettrico / Turchese (#00E0FF) - terza orbita
        new Color(1.00f, 0.72f, 0.16f, 1.0f), // Oro Solare / Ambra Caldo (#FFB829)
        new Color(0.85f, 0.28f, 1.00f, 1.0f), // Magenta Cosmico / Viola Neon (#D947FF)
        new Color(0.25f, 0.60f, 1.00f, 1.0f), // Zaffiro Profondo (#4099FF)
        new Color(1.00f, 0.48f, 0.12f, 1.0f), // Arancio Fuoco (#FF7A1F)
        new Color(0.10f, 1.00f, 0.82f, 1.0f)  // Acquamarina Brillante (#1AFFD1)
    };

    public void Setup(SectorTargetSO data, SectorProgressSaveData progress, int scans, Material dotMaterial)
    {
        Setup(data, progress, scans, data != null ? data.tierDistanceLevel : 1, 0, 1, dotMaterial);
    }

    public void Setup(SectorTargetSO data, SectorProgressSaveData progress, int scans, int tier, int tierIndex, int totalInTier, Material dotMaterial)
    {
        sectorData = data;
        progressData = progress;
        currentScans = scans;
        isCompleted = (progress != null && progress.isCompleted) || (data != null && scans >= data.requiredScans);

        // Calcola il colore neon identificativo del corpo celeste
        sphereColor = DetermineColor(data, isCompleted, tier, tierIndex);
        dotColor = sphereColor;

        // Calcola la distanza astronomica scientifica reale formattata per la telemetria HUD
        astronomicalDistance = CalculateAstronomicalDistanceString(data, tier, tierIndex, totalInTier);

        // Configurazione rotazione sul posto (Tier 5+ o esplicitamente richiesta nel SO)
        if (tier >= 5 || (data != null && data.enableSelfRotation))
        {
            enableSelfRotation = true;
            if (data != null && data.selfRotationSpeed > 0f)
            {
                selfRotationSpeed = data.selfRotationSpeed;
            }
            else
            {
                selfRotationSpeed = 16f + (tierIndex * 6f);
            }
        }

        // Configura il Collider per il tocco tattile sul pallino (hitbox generosa per Android/mobile)
        if (touchCollider == null) touchCollider = GetComponent<SphereCollider>();
        if (touchCollider != null)
        {
            touchCollider.isTrigger = true;
            touchCollider.center = Vector3.zero;
            touchCollider.radius = BASE_TOUCH_RADIUS;
        }

        // Rimuove qualsiasi mesh 3D residua per evitare sfere piene indesiderate
        var mf = GetComponent<MeshFilter>();
        if (mf != null) Destroy(mf);
        var mr = GetComponent<MeshRenderer>();
        if (mr != null) Destroy(mr);

        // 1. Configura il pallino pieno sulla mappa orbitale (simile al pianeta centrale)
        SetupMapDot();

        // 2. Configura il segmento verticale (stelo di connessione)
        SetupVerticalStem();

        // 3. Configura l'icona grafica (Sprite o Prefab) in cima allo stelo e l'eventuale targhetta
        SetupDestinationVisuals();

        // 4. Configura l'anello circolare di mira attorno all'icona
        SetupOrbitCircleRing();

        // Applica colore e stato idle
        SetColor(sphereColor);
        ResetRingToIdle();
    }

    private void SetupMapDot()
    {
        if (dotSpriteRenderer == null)
        {
            Transform existing = transform.Find("MapDot");
            if (existing != null) dotSpriteRenderer = existing.GetComponent<SpriteRenderer>();

            if (dotSpriteRenderer == null)
            {
                GameObject dotGo = new GameObject("MapDot");
                dotGo.transform.SetParent(transform, false);
                dotSpriteRenderer = dotGo.AddComponent<SpriteRenderer>();
            }
        }

        if (dotSpriteRenderer != null)
        {
            dotSpriteRenderer.sprite = dotSprite != null ? dotSprite : HolographicMap3DController.CreateProceduralCircleSprite();
            dotSpriteRenderer.color = sphereColor;

            Shader sShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sShader == null) sShader = Shader.Find("Sprites/Default");
            if (sShader != null)
            {
                dotSpriteRenderer.material = new Material(sShader);
            }
        }
    }

    private void SetupVerticalStem()
    {
        if (verticalStemLine == null)
        {
            Transform existing = transform.Find("VerticalStem");
            if (existing != null) verticalStemLine = existing.GetComponent<LineRenderer>();

            if (verticalStemLine == null)
            {
                GameObject stemGo = new GameObject("VerticalStem");
                stemGo.transform.SetParent(transform, false);
                verticalStemLine = stemGo.AddComponent<LineRenderer>();
            }
        }

        if (verticalStemLine != null)
        {
            verticalStemLine.useWorldSpace = true;
            verticalStemLine.positionCount = 2;
            verticalStemLine.startWidth = stemWidth;
            verticalStemLine.endWidth = stemWidth;
            verticalStemLine.alignment = LineAlignment.View;

            Shader sShader = Shader.Find("Aetheris/HologramAdditive");
            if (sShader == null) sShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (sShader == null) sShader = Shader.Find("Sprites/Default");
            if (sShader != null)
            {
                verticalStemLine.material = new Material(sShader);
            }

            Color effectiveStemCol = stemColor.a > 0.05f
                ? stemColor
                : new Color(sphereColor.r, sphereColor.g, sphereColor.b, 0.65f);
            verticalStemLine.startColor = effectiveStemCol;
            verticalStemLine.endColor = effectiveStemCol;
        }
    }

    private void SetupDestinationVisuals()
    {
        // 1. Contenitore dell'icona in cima allo stelo (creato direttamente con tutti i componenti UI per evitare conversioni/distruzioni)
        Transform existing = transform.Find("DestinationIconRoot");
        if (existing == null)
        {
            GameObject rootGo = new GameObject("DestinationIconRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
            rootGo.transform.SetParent(transform, false);
            iconRootTransform = rootGo.transform;
        }
        else
        {
            iconRootTransform = existing;
            if (iconRootTransform.GetComponent<Canvas>() == null)
            {
                iconRootTransform.gameObject.AddComponent<Canvas>();
            }
            if (iconRootTransform.GetComponent<CanvasGroup>() == null)
            {
                iconRootTransform.gameObject.AddComponent<CanvasGroup>();
            }
            if (iconRootTransform.GetComponent<GraphicRaycaster>() == null)
            {
                iconRootTransform.gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        // Hitbox dedicata per l'icona in cima allo stelo direttamente sul gameObject per invarianza di scala
        if (iconTouchCollider == null)
        {
            SphereCollider[] colliders = GetComponents<SphereCollider>();
            if (colliders.Length > 1) iconTouchCollider = colliders[1];
            else iconTouchCollider = gameObject.AddComponent<SphereCollider>();
            iconTouchCollider.isTrigger = true;
        }

        Sprite destSprite = GetDestinationSprite();

        // 2. Se è configurato un Prefab personalizzato per l'icona
        if (customIconPrefab != null)
        {
            try
            {
                if (iconSpriteRenderer != null && iconSpriteRenderer.gameObject != null)
                {
                    iconSpriteRenderer.gameObject.SetActive(false);
                }
            }
            catch (Exception)
            {
                iconSpriteRenderer = null;
            }

            // Se il prefab è un componente UI (contiene RectTransform / CanvasRenderer):
            // è FONDAMENTALE che DestinationIconRoot possieda un Canvas WorldSpace configurato
            bool isUIPrefab = customIconPrefab.GetComponent<RectTransform>() != null;
            Canvas iconCanvas = iconRootTransform.GetComponent<Canvas>();
            if (iconCanvas != null)
            {
                iconCanvas.enabled = isUIPrefab;
                if (isUIPrefab)
                {
                    iconCanvas.renderMode = RenderMode.WorldSpace;
                    iconCanvas.overrideSorting = true;
                    iconCanvas.sortingOrder = 50;
                    if (_targetCamera != null) iconCanvas.worldCamera = _targetCamera;
                }
            }

            CanvasGroup cg = iconRootTransform.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
            }

            if (instantiatedCustomIcon == null || instantiatedCustomIcon.name != customIconPrefab.name)
            {
                if (instantiatedCustomIcon != null) Destroy(instantiatedCustomIcon);
                instantiatedCustomIcon = Instantiate(customIconPrefab, iconRootTransform, false);
                instantiatedCustomIcon.name = customIconPrefab.name;
            }

            if (instantiatedCustomIcon != null)
            {
                instantiatedCustomIcon.SetActive(true);

                // Ripristina coordinate locali centrate (azzerando eventuali offset del prefab originale)
                RectTransform childRt = instantiatedCustomIcon.GetComponent<RectTransform>();
                RectTransform rootRt = iconRootTransform.GetComponent<RectTransform>();
                if (childRt != null)
                {
                    childRt.anchoredPosition = Vector2.zero;
                    childRt.localPosition = Vector3.zero;
                    childRt.localRotation = Quaternion.identity;
                    float pw = childRt.sizeDelta.x > 10f ? childRt.sizeDelta.x : 130f;
                    float ph = childRt.sizeDelta.y > 10f ? childRt.sizeDelta.y : 130f;
                    if (rootRt != null)
                    {
                        rootRt.sizeDelta = new Vector2(pw, ph);
                    }
                }

                // Cerca in modo mirato l'Image dell'icona (es. 'Icon_Img', 'Icon', 'Symbol') evitando di sovrascrivere lo sfondo
                Image[] allImages = instantiatedCustomIcon.GetComponentsInChildren<Image>(true);
                Image targetIconImg = null;
                Image ringImg = null;
                Image progressRingImg = null;
                for (int j = 0; j < allImages.Length; j++)
                {
                    string n = allImages[j].gameObject.name.ToLowerInvariant();
                    if (n.Contains("ringprogress"))
                    {
                        progressRingImg = allImages[j];
                    }
                    else if (n.Contains("icon") || n.Contains("symbol") || n.Contains("dest") || n.Contains("target") || n.Contains("astro"))
                    {
                        targetIconImg = allImages[j];
                    }
                    else if (n.Contains("ring") || n.Contains("border") || n.Contains("circle") || n.Contains("cerchio"))
                    {
                        ringImg = allImages[j];
                    }
                }

                // Fallback di sicurezza: se non trova un GameObject chiamato "Icon", prende il primo che non sia Background o Root trasparente
                if (targetIconImg == null && allImages.Length > 1)
                {
                    for (int j = 0; j < allImages.Length; j++)
                    {
                        string n = allImages[j].gameObject.name.ToLowerInvariant();
                        if (!n.Contains("back") && !n.Contains("ring") && allImages[j].gameObject != instantiatedCustomIcon)
                        {
                            targetIconImg = allImages[j];
                            break;
                        }
                    }
                }
                if (targetIconImg == null && allImages.Length > 0)
                {
                    targetIconImg = allImages[0];
                }

                if (targetIconImg != null)
                {
                    if (destSprite != null) targetIconImg.sprite = destSprite;
                    Color cCol = targetIconImg.color;
                    if (cCol.a < 0.1f) cCol.a = 1f;
                    targetIconImg.color = isCompleted ? new Color(0.20f, 1f, 0.70f, 1f) : cCol;
                    targetIconImg.gameObject.SetActive(true);
                }

                if (ringImg != null)
                {
                    ThemedUIElement ringTheme = ringImg.GetComponent<ThemedUIElement>();
                    if (ringTheme != null)
                    {
                        Destroy(ringTheme);
                    }

                    ringImg.type = Image.Type.Simple;
                    _ringBaseImage = ringImg;

                    if (progressRingImg == null && ringImg.transform.parent != null)
                    {
                        Transform existingProg = ringImg.transform.parent.Find("RingProgress");
                        if (existingProg != null) progressRingImg = existingProg.GetComponent<Image>();
                    }

                    if (progressRingImg == null)
                    {
                        GameObject progGo = Instantiate(ringImg.gameObject, ringImg.transform.parent, false);
                        progGo.name = "RingProgress";
                        progGo.transform.SetSiblingIndex(ringImg.transform.GetSiblingIndex() + 1);
                        ThemedUIElement progTheme = progGo.GetComponent<ThemedUIElement>();
                        if (progTheme != null) Destroy(progTheme);
                        progressRingImg = progGo.GetComponent<Image>();
                    }

                    if (progressRingImg != null)
                    {
                        progressRingImg.raycastTarget = false;
                        progressRingImg.type = Image.Type.Filled;
                        progressRingImg.fillMethod = Image.FillMethod.Radial360;
                        progressRingImg.fillOrigin = (int)Image.Origin360.Bottom;
                        progressRingImg.fillClockwise = false;
                        _ringProgressImage = progressRingImg;
                    }

                    UpdateRingProgressState(animate: false);
                }
                else
                {
                    _ringBaseImage = null;
                    _ringProgressImage = null;
                }

                var sr = instantiatedCustomIcon.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null) sr.sprite = destSprite;

                var tmp = instantiatedCustomIcon.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null && sectorData != null) tmp.text = sectorData.targetName;

                Button[] btns = instantiatedCustomIcon.GetComponentsInChildren<Button>(true);
                for (int b = 0; b < btns.Length; b++)
                {
                    Button btn = btns[b];
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(() =>
                        {
                            if (HolographicMap3DController.Instance != null)
                            {
                                HolographicMap3DController.Instance.HandleDotTapped(this);
                            }
                        });
                    }
                }
            }
        }
        else
        {
            _ringBaseImage = null;
            _ringProgressImage = null;
            if (instantiatedCustomIcon != null)
            {
                Destroy(instantiatedCustomIcon);
                instantiatedCustomIcon = null;
            }

            Canvas c = iconRootTransform != null ? iconRootTransform.GetComponent<Canvas>() : null;
            if (c != null) c.enabled = false;

            try
            {
                if (iconSpriteRenderer == null && iconRootTransform != null)
                {
                    Transform existingIcon = iconRootTransform.Find("DestinationIcon");
                    if (existingIcon != null) iconSpriteRenderer = existingIcon.GetComponent<SpriteRenderer>();

                    if (iconSpriteRenderer == null)
                    {
                        GameObject iconGo = new GameObject("DestinationIcon");
                        iconGo.transform.SetParent(iconRootTransform, false);
                        iconSpriteRenderer = iconGo.AddComponent<SpriteRenderer>();
                    }
                }

                if (iconSpriteRenderer != null)
                {
                    iconSpriteRenderer.gameObject.SetActive(true);
                    iconSpriteRenderer.sprite = destSprite;
                    iconSpriteRenderer.color = isCompleted 
                        ? new Color(0.20f, 1f, 0.70f, 1f) 
                        : new Color(0.85f, 0.96f, 1f, 0.95f);

                    Shader sShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    if (sShader == null) sShader = Shader.Find("Sprites/Default");
                    if (sShader != null)
                    {
                        iconSpriteRenderer.material = new Material(sShader);
                    }
                }
            }
            catch (Exception)
            {
                iconSpriteRenderer = null;
            }
        }

        // 3. Badge/targhetta informativa HUD (Custom Prefab o Procedurale)
        if (customLabelPrefab != null)
        {
            if (hudRootGo == null || hudRootGo.name != customLabelPrefab.name)
            {
                if (hudRootGo != null) Destroy(hudRootGo);
                hudRootGo = Instantiate(customLabelPrefab, transform, false);
                hudRootGo.name = customLabelPrefab.name;
            }

            Canvas c = hudRootGo.GetComponent<Canvas>();
            if (c == null) c = hudRootGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.overrideSorting = true;
            c.sortingOrder = 200; // Superiore alle icone (50) per visibilità garantita in primo piano assoluto
            if (_targetCamera != null) c.worldCamera = _targetCamera;

            CanvasGroup cg = hudRootGo.GetComponent<CanvasGroup>();
            if (cg != null) cg.blocksRaycasts = false;

            var texts = hudRootGo.GetComponentsInChildren<TextMeshProUGUI>(true);
            titleText = null;
            statusBadgeText = null;
            for (int i = 0; i < texts.Length; i++)
            {
                string n = texts[i].gameObject.name.ToLowerInvariant();
                if (n.Contains("name") || n.Contains("title") || n.Contains("nome"))
                {
                    titleText = texts[i];
                }
                else if (n.Contains("sub") || n.Contains("badge") || n.Contains("desc") || n.Contains("stato"))
                {
                    statusBadgeText = texts[i];
                }
            }
            if (titleText == null && texts.Length > 0) titleText = texts[0];
            if (statusBadgeText == null && texts.Length > 1) statusBadgeText = texts[1];

            badgeBgImage = hudRootGo.GetComponentInChildren<Image>(true);

            Image[] allImgs = hudRootGo.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < allImgs.Length; i++)
            {
                string n = allImgs[i].gameObject.name.ToLowerInvariant();
                if (n.Contains("type") || n.Contains("icon") || n.Contains("tipo"))
                {
                    if (destSprite != null) allImgs[i].sprite = destSprite;
                }
            }

            Button[] lblBtns = hudRootGo.GetComponentsInChildren<Button>(true);
            for (int b = 0; b < lblBtns.Length; b++)
            {
                Button btn = lblBtns[b];
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        if (HolographicMap3DController.Instance != null)
                        {
                            HolographicMap3DController.Instance.HandleDotTapped(this);
                        }
                    });
                }
            }
        }
        else if (hudRootGo == null)
        {
            Transform existingHud = transform.Find("DestinationHUD");
            if (existingHud != null) hudRootGo = existingHud.gameObject;

            if (hudRootGo == null)
            {
                hudRootGo = new GameObject("DestinationHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
                hudRootGo.transform.SetParent(transform, false);
                Canvas c = hudRootGo.GetComponent<Canvas>();
                c.renderMode = RenderMode.WorldSpace;
                c.sortingOrder = 200; // Superiore alle icone (50) per visibilità garantita in primo piano assoluto

                // Non blocca i Physics Raycast
                CanvasGroup cg = hudRootGo.GetComponent<CanvasGroup>();
                if (cg != null) cg.blocksRaycasts = false;

                RectTransform hudRt = hudRootGo.GetComponent<RectTransform>();
                hudRt.sizeDelta = new Vector2(104f, 22f);
                hudRt.pivot = new Vector2(0.5f, 1f);

                // Sfondo pill semitrasparente scuro per leggibilità garantita su qualsiasi sfondo
                GameObject bgGo = new GameObject("PillBackground", typeof(RectTransform), typeof(Image));
                bgGo.transform.SetParent(hudRootGo.transform, false);
                RectTransform bgRt = bgGo.GetComponent<RectTransform>();
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.sizeDelta = Vector2.zero;
                badgeBgImage = bgGo.GetComponent<Image>();
                badgeBgImage.color = new Color(0.015f, 0.05f, 0.12f, 0.88f);
                badgeBgImage.raycastTarget = false;

                // Titolo (Nome Destinazione)
                GameObject titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
                titleGo.transform.SetParent(hudRootGo.transform, false);
                RectTransform tRt = titleGo.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0.46f);
                tRt.anchorMax = new Vector2(1f, 0.96f);
                tRt.offsetMin = new Vector2(3f, 0f);
                tRt.offsetMax = new Vector2(-3f, 0f);
                titleText = titleGo.GetComponent<TextMeshProUGUI>();
                titleText.fontSize = 7.2f;
                titleText.fontStyle = FontStyles.Bold;
                titleText.alignment = TextAlignmentOptions.Center;
                titleText.color = Color.white;
                titleText.textWrappingMode = TextWrappingModes.NoWrap;
                titleText.overflowMode = TextOverflowModes.Ellipsis;
                titleText.raycastTarget = false;

                // Badge Progresso Scansione / Stato
                GameObject badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(TextMeshProUGUI));
                badgeGo.transform.SetParent(hudRootGo.transform, false);
                RectTransform bRt = badgeGo.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0f, 0.04f);
                bRt.anchorMax = new Vector2(1f, 0.46f);
                bRt.offsetMin = new Vector2(3f, 0f);
                bRt.offsetMax = new Vector2(-3f, 0f);
                statusBadgeText = badgeGo.GetComponent<TextMeshProUGUI>();
                statusBadgeText.fontSize = 5.8f;
                statusBadgeText.fontStyle = FontStyles.Bold;
                statusBadgeText.alignment = TextAlignmentOptions.Center;
                statusBadgeText.raycastTarget = false;
            }
            else
            {
                var texts = hudRootGo.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (texts.Length > 0) titleText = texts[0];
                if (texts.Length > 1) statusBadgeText = texts[1];
                badgeBgImage = hudRootGo.GetComponentInChildren<Image>(true);
            }
        }

        if (hudRootGo != null)
        {
            hudRootGo.SetActive(showIdleNameplate);
        }

        UpdateHUDLabels();
    }

    private Sprite GetDestinationSprite()
    {
        if (sectorData != null && sectorData.icon != null)
        {
            return sectorData.icon;
        }

        // Fallback di riserva
        Sprite s = Resources.Load<Sprite>("Icons/satellite")
                ?? Resources.Load<Sprite>("Icons/geology")
                ?? Resources.Load<Sprite>("Icons/atomic")
                ?? Resources.Load<Sprite>("satellite");

        if (s == null)
        {
            s = HolographicMap3DController.CreateProceduralCircleSprite();
        }
        return s;
    }

    private string CalculateAstronomicalDistanceString(SectorTargetSO data, int tier, int tierIndex, int totalInTier)
    {
        float normalizedStep = totalInTier > 1 ? (float)tierIndex / (totalInTier - 1) : 0.5f;

        switch (tier)
        {
            case 1:
            {
                // Scala Kilometrica (Orbita Locale - satelliti, lune, fasce interne)
                // Da 42.000 km (geostazionaria) a 384.000 km (orbita lunare)
                float km = Mathf.Lerp(42000f, 384000f, Mathf.Pow(normalizedStep, 1.15f));
                return $"{km:N0} km";
            }
            case 2:
            {
                // Scala Unità Astronomiche (AU) - Sistema Planetario Interno
                // Da 0.38 AU (Mercurio) a 2.20 AU (Fascia Principale di Asteroidi)
                float au = Mathf.Lerp(0.38f, 2.20f, Mathf.Pow(normalizedStep, 1.25f));
                return $"{au:F2} AU";
            }
            case 3:
            {
                // Scala decine di AU - Sistema Esterno / Giganti gassosi / Fascia di Kuiper
                // Da 5.2 AU (Giove) a 39.5 AU (Plutone / Kuiper)
                float au = Mathf.Lerp(5.2f, 39.5f, Mathf.Pow(normalizedStep, 1.30f));
                return $"{au:F1} AU";
            }
            case 4:
            {
                // Scala Anni Luce (A.L.) - Nube di Oort e Spazio Profondo
                if (data != null && data.distanceLightYears > 0.005f)
                {
                    return $"{data.distanceLightYears:F2} A.L.";
                }
                float ly = Mathf.Lerp(0.15f, 2.80f, Mathf.Pow(normalizedStep, 1.35f));
                return $"{ly:F2} A.L.";
            }
            default:
                if (data != null && data.distanceLightYears > 0.005f)
                {
                    return $"{data.distanceLightYears:F2} A.L.";
                }
                return "";
        }
    }

    public void UpdateHUDLabels()
    {
        if (sectorData == null) return;

        if (titleText != null)
        {
            titleText.text = sectorData.targetName;
        }

        if (statusBadgeText != null)
        {
            string distPrefix = !string.IsNullOrEmpty(astronomicalDistance)
                ? $"<color=#00E5FF>{astronomicalDistance}</color>  "
                : "";

            if (hasActiveFlightIncoming)
            {
                statusBadgeText.text = $"{distPrefix}<color=#FFB829>▲ IN VOLO</color>";
            }
            else if (isCompleted)
            {
                statusBadgeText.text = $"{distPrefix}<color=#20FF9D>● 100%</color>";
            }
            else if (currentScans > 0)
            {
                statusBadgeText.text = $"{distPrefix}<color=#00FFB8>● {currentScans}/{sectorData.requiredScans}</color>";
            }
            else
            {
                statusBadgeText.text = $"{distPrefix}<color=#84A4BD>○ INESPLORATO</color>";
            }
        }
    }

    /// <summary>
    /// Imposta il colore del mirino e dell'orbita kepleriana.
    /// Invocabile a runtime per cambiare il colore individualmente di ciascuna destinazione.
    /// </summary>
    public void SetColor(Color col)
    {
        sphereColor = col;
        dotColor = col;

        if (dotSpriteRenderer != null)
        {
            dotSpriteRenderer.color = col;
        }

        if (verticalStemLine != null && stemColor.a <= 0.05f)
        {
            Color effectiveStemCol = new Color(col.r, col.g, col.b, 0.65f);
            verticalStemLine.startColor = effectiveStemCol;
            verticalStemLine.endColor = effectiveStemCol;
        }

        if (parentOrbit != null && !parentOrbit.lockOrbitColor)
        {
            parentOrbit.SetOrbitColor(col);
        }

        if (_isSelected)
        {
            SetRingColor(col);
        }
        else
        {
            ResetRingToIdle();
        }
    }

    /// <summary>
    /// Assegna dinamicamente un prefab personalizzato per l'icona e aggiorna la grafica.
    /// </summary>
    public void SetCustomIconPrefab(GameObject prefab)
    {
        if (customIconPrefab != prefab || instantiatedCustomIcon == null)
        {
            customIconPrefab = prefab;
            if (instantiatedCustomIcon != null)
            {
                Destroy(instantiatedCustomIcon);
                instantiatedCustomIcon = null;
            }
            SetupDestinationVisuals();
        }
    }

    /// <summary>
    /// Riapplica i parametri visivi correnti (scala pallino, stelo, icona).
    /// </summary>
    public void RefreshVisuals()
    {
        if (dotSpriteRenderer != null)
        {
            if (dotSprite != null) dotSpriteRenderer.sprite = dotSprite;
            dotSpriteRenderer.color = sphereColor;
        }

        if (verticalStemLine != null)
        {
            Color effectiveStemCol = stemColor.a > 0.05f ? stemColor : new Color(sphereColor.r, sphereColor.g, sphereColor.b, 0.65f);
            verticalStemLine.startColor = effectiveStemCol;
            verticalStemLine.endColor = effectiveStemCol;
            verticalStemLine.startWidth = stemWidth;
            verticalStemLine.endWidth = stemWidth;
        }

        if (hudRootGo != null)
        {
            hudRootGo.SetActive(showIdleNameplate);
        }

        SetupDestinationVisuals();
        UpdateRingBillboard();
    }

    private void SetupOrbitCircleRing()
    {
        Transform parentT = iconRootTransform != null ? iconRootTransform : transform;
        if (orbitCircleRing == null)
        {
            Transform existing = parentT.Find("DotRing");
            if (existing != null) orbitCircleRing = existing.GetComponent<LineRenderer>();

            if (orbitCircleRing == null)
            {
                GameObject ringGo = new GameObject("DotRing");
                ringGo.transform.SetParent(parentT, false);
                orbitCircleRing = ringGo.AddComponent<LineRenderer>();
            }
        }
        else if (orbitCircleRing.transform.parent != parentT)
        {
            orbitCircleRing.transform.SetParent(parentT, false);
        }

        orbitCircleRing.useWorldSpace = false;
        orbitCircleRing.loop = true;
        orbitCircleRing.positionCount = RING_SEGMENTS;
        orbitCircleRing.startWidth = ringWidth;
        orbitCircleRing.endWidth = ringWidth;

        Shader lineShader = Shader.Find("Aetheris/HologramAdditive");
        if (lineShader == null) lineShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (lineShader == null) lineShader = Shader.Find("Sprites/Default");
        if (lineShader != null)
        {
            orbitCircleRing.material = new Material(lineShader);
            orbitCircleRing.material.SetColor("_TintColor", Color.white);
        }

        // Calcola una sola volta i vertici del cerchio in coordinate locali (zero floating-point jitter)
        for (int i = 0; i < RING_SEGMENTS; i++)
        {
            float rad = (i / (float)RING_SEGMENTS) * Mathf.PI * 2f;
            _ringPoints[i] = new Vector3(Mathf.Cos(rad) * ringRadius, Mathf.Sin(rad) * ringRadius, 0f);
        }
        orbitCircleRing.SetPositions(_ringPoints);

        ResetRingToIdle();
        UpdateRingBillboard();
    }

    public void SetCamera(Camera cam)
    {
        _targetCamera = cam;
        if (hudRootGo != null)
        {
            var c = hudRootGo.GetComponent<Canvas>();
            if (c != null) c.worldCamera = cam;
        }
        if (iconRootTransform != null)
        {
            var c = iconRootTransform.GetComponent<Canvas>();
            if (c != null) c.worldCamera = cam;
        }
    }

    public void SetSelected(bool selected)
    {
        _isSelected = selected;
        if (orbitCircleRing != null)
        {
            orbitCircleRing.enabled = selected;
        }
    }

    public void SetRingColor(Color col)
    {
        if (orbitCircleRing != null)
        {
            orbitCircleRing.startColor = col;
            orbitCircleRing.endColor = col;
        }
    }

    public void ResetRingToIdle()
    {
        _isSelected = false;
        animStemLift = 0f;
        animHorizontalShift = 0f;
        SetRingColor(idleRingColor);
        if (orbitCircleRing != null)
        {
            orbitCircleRing.enabled = false;
        }
        ApplyRingVisuals();
    }

    private void LateUpdate()
    {
        UpdateRingBillboard();

        bool needsRingUpdate = false;
        if (_isAnimatingRing)
        {
            _ringAnimTimer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_ringAnimTimer / Mathf.Max(0.01f, ringProgressAnimDuration));
            float smoothT = t * t * (3f - 2f * t);
            _displayFill = Mathf.Lerp(_animStartFill, _animEndFill, smoothT);
            if (t >= 1f)
            {
                _displayFill = _animEndFill;
                if (_displayStage < _targetStage)
                {
                    _displayStage++;
                    _displayFill = 0f;
                    _animStartFill = 0f;
                    _animEndFill = (_displayStage < _targetStage) ? 1f : _targetFill;
                    _ringAnimTimer = 0f;
                }
                else
                {
                    _isAnimatingRing = false;
                }
            }
            needsRingUpdate = true;
        }

        // Effetto beacon pulsante se c'è una sonda in volo verso questa destinazione
        if (hasActiveFlightIncoming)
        {
            if (_ringBaseImage != null || _ringProgressImage != null)
            {
                if (orbitCircleRing != null && !_isSelected) orbitCircleRing.enabled = false;
                needsRingUpdate = true;
            }
            else if (!_isSelected)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.0f);
                Color beaconCol = Color.Lerp(idleRingColor, new Color(0f, 1f, 0.95f, 1f), pulse);
                SetRingColor(beaconCol);
                if (orbitCircleRing != null) orbitCircleRing.enabled = true;
            }
        }

        if (needsRingUpdate)
        {
            ApplyRingVisuals();
        }

        if (showIdleNameplate)
        {
            UpdateHUDLabels();
        }
    }

    public void UpdateRingBillboard()
    {
        if (_targetCamera == null)
        {
            if (HolographicMap3DController.Instance != null)
                _targetCamera = HolographicMap3DController.Instance.HoloCamera;
            if (_targetCamera == null) _targetCamera = Camera.main;
        }
        if (_targetCamera == null) return;

        Vector3 camUp = _targetCamera.transform.up;
        Vector3 center = transform.position;

        float dist = Vector3.Distance(_targetCamera.transform.position, center);
        float linearRatio = dist / Mathf.Max(0.1f, referenceDistance);

        // Scala lineare rigorosa per mantenere l'icona (e lo stelo) alle STESSE IDENTICHE DIMENSIONI a schermo indipendentemente dalla distanza
        float iconScaleFactor = keepConstantScreenSize ? linearRatio : 1f;
        _lastScaleFactor = iconScaleFactor;

        // Calcolo scala del cerchietto/pallino 3D sull'orbita:
        // Quando la destinazione si allontana nello spazio profondo / lato opposto dell'orbita,
        // il cerchietto appare visibilmente più piccolo rispetto a quando si trova vicino al pianeta del giocatore
        int dotTier = parentOrbit != null ? parentOrbit.tierLevel : 1;
        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(dotTier);
        float baseTierDist = referenceDistance * tierMultiplier;
        float distRatioFromTierBase = dist / Mathf.Max(0.1f, baseTierDist);
        float dotScaleFactor = tierMultiplier * Mathf.Pow(Mathf.Max(0.01f, distRatioFromTierBase), 0.35f);

        // 1. Pallino pieno sulla mappa orbitale (cerchietto della destinazione sull'orbita)
        if (dotSpriteRenderer != null)
        {
            dotSpriteRenderer.transform.rotation = _targetCamera.transform.rotation;
            float currentDotScale = dotScale * dotScaleFactor;
            dotSpriteRenderer.transform.localScale = Vector3.one * currentDotScale;
        }

        // Hitbox del pallino sulla mappa (rende cliccabile il pallino!)
        if (touchCollider != null)
        {
            touchCollider.radius = BASE_TOUCH_RADIUS * dotScaleFactor;
            touchCollider.center = Vector3.zero;
        }

        Vector3 camRight = _targetCamera != null ? _targetCamera.transform.right : Vector3.right;

        // 2. Segmento verticale (stelo dinamico collegato all'icona)
        float currentStemHeight = stemHeight * iconScaleFactor;
        Vector3 basePos = center;
        Vector3 topPos = basePos + (Vector3.up * (currentStemHeight + animStemLift)) + (camRight * animHorizontalShift);

        if (verticalStemLine != null && verticalStemLine.enabled)
        {
            verticalStemLine.startWidth = stemWidth;
            verticalStemLine.endWidth = stemWidth;
            verticalStemLine.SetPosition(0, basePos);
            verticalStemLine.SetPosition(1, topPos);
        }

        // 3. Icona grafica della destinazione in cima allo stelo
        if (iconRootTransform == null)
        {
            Transform existing = transform.Find("DestinationIconRoot");
            if (existing != null) iconRootTransform = existing;
        }

        if (iconRootTransform != null)
        {
            iconRootTransform.position = topPos;
            if (enableSelfRotation)
            {
                _selfRotationAngle = (_selfRotationAngle + selfRotationSpeed * Time.unscaledDeltaTime) % 360f;
                if (instantiatedCustomIcon != null)
                {
                    // Per prefab 3D: rotazione continua tridimensionale nello spazio
                    iconRootTransform.rotation = _targetCamera.transform.rotation;
                    instantiatedCustomIcon.transform.localRotation = Quaternion.AngleAxis(_selfRotationAngle, selfRotationAxis.normalized);
                }
                else
                {
                    // Per sprite o billboard: rotazione continua su se stesso nello spazio
                    iconRootTransform.rotation = _targetCamera.transform.rotation * Quaternion.Euler(0f, 0f, _selfRotationAngle);
                }
            }
            else
            {
                iconRootTransform.rotation = _targetCamera.transform.rotation;
            }
            bool isUIPrefab = customIconPrefab != null && customIconPrefab.GetComponent<RectTransform>() != null;
            if (isUIPrefab)
            {
                Canvas iconCanvas = iconRootTransform.GetComponent<Canvas>();
                if (iconCanvas != null)
                {
                    if (!iconCanvas.enabled) iconCanvas.enabled = true;
                    if (iconCanvas.worldCamera == null && _targetCamera != null)
                    {
                        iconCanvas.worldCamera = _targetCamera;
                    }
                }

                RectTransform iconRt = instantiatedCustomIcon != null ? instantiatedCustomIcon.GetComponent<RectTransform>() : null;
                float pixelWidth = 130f;
                if (iconRt != null)
                {
                    if (iconRt.rect.width > 5f) pixelWidth = iconRt.rect.width;
                    else if (iconRt.sizeDelta.x > 5f) pixelWidth = iconRt.sizeDelta.x;
                }

                RectTransform rootRt = iconRootTransform.GetComponent<RectTransform>();
                if (rootRt != null)
                {
                    rootRt.sizeDelta = new Vector2(pixelWidth, pixelWidth);
                }

                float targetWorldDiameter = (ringRadius * 2.2f * iconScaleMultiplier) * iconScaleFactor;
                float uiScale = targetWorldDiameter / pixelWidth;
                iconRootTransform.localScale = Vector3.one * uiScale;
            }
            else
            {
                try
                {
                    if (iconSpriteRenderer != null && iconSpriteRenderer.gameObject != null && !iconSpriteRenderer.enabled)
                    {
                        iconSpriteRenderer.enabled = true;
                        iconSpriteRenderer.gameObject.SetActive(true);
                    }
                }
                catch (Exception)
                {
                    iconSpriteRenderer = null;
                }
                float effectiveIconScale = (ringRadius * 0.72f * iconScaleMultiplier) * iconScaleFactor;
                iconRootTransform.localScale = Vector3.one * effectiveIconScale;
            }
        }

        // Hitbox dell'icona (rende cliccabile anche l'icona in cima allo stelo!)
        if (iconTouchCollider != null)
        {
            iconTouchCollider.isTrigger = true;
            iconTouchCollider.center = (topPos - center);
            iconTouchCollider.radius = BASE_TOUCH_RADIUS * iconScaleFactor;
        }

        // 4. Cerchietto di mira HUD (attivo quando selezionato con delicato impulso tattico)
        if (orbitCircleRing != null)
        {
            if (_isSelected)
            {
                orbitCircleRing.enabled = true;
                float pulse = 1.0f + 0.08f * Mathf.Sin(Time.unscaledTime * 5.5f);
                orbitCircleRing.transform.localScale = Vector3.one * (iconScaleFactor * pulse);
                orbitCircleRing.startWidth = ringWidth * 1.2f;
                orbitCircleRing.endWidth = ringWidth * 1.2f;
            }
            else if (!hasActiveFlightIncoming || _ringBaseImage != null || _ringProgressImage != null)
            {
                orbitCircleRing.enabled = false;
            }
        }

        // 5. Targhetta informativa HUD (se showIdleNameplate è abilitata)
        if (hudRootGo != null && hudRootGo.activeSelf)
        {
            var c = hudRootGo.GetComponent<Canvas>();
            if (c != null && c.worldCamera == null) c.worldCamera = _targetCamera;

            hudRootGo.transform.rotation = _targetCamera.transform.rotation;
            Vector3 toCam = _targetCamera != null ? (_targetCamera.transform.position - topPos).normalized : Vector3.back;
            // Bias leggero verso la telecamera per garantire che l'etichetta sia sempre in primo piano rispetto all'icona
            hudRootGo.transform.position = topPos - (camUp * ((ringRadius * iconScaleFactor) + 0.05f * iconScaleFactor)) + (toCam * 0.15f * iconScaleFactor);
            float hudScale = (0.0028f * labelScaleMultiplier) * iconScaleFactor;
            hudRootGo.transform.localScale = Vector3.one * hudScale;
        }
    }

    /// <summary>
    /// Attiva o disattiva la visibilità e cliccabilità del corpo celeste in base al Tier attivo.
    /// Requisito utente: le destinazioni del tier precedente o successivo NON devono essere visibili.
    /// </summary>
    public void SetTierVisibility(bool isVisible)
    {
        gameObject.SetActive(isVisible);
    }

    private Color DetermineColor(SectorTargetSO data, bool completed, int tier, int tierIndex)
    {
        // 1. Override manuale personalizzato nel SectorTargetSO
        if (data != null && data.customOrbitColor.a > 0.05f)
        {
            return data.customOrbitColor;
        }

        // 2. Palette Monocromatica Tattica Olografica (Ciano / Blu Elettrico)
        if (useTacticalMonochrome)
        {
            if (completed)
            {
                return new Color(0.18f, 0.98f, 1.0f, 1.0f); // Ciano elettrico vivo colonizzato/completato
            }
            if (data != null)
            {
                switch (data.celestialType)
                {
                    case SectorCelestialType.RemoteStar:
                        return new Color(0.88f, 0.96f, 1.0f, 1.0f); // Bianco-ciano stellare
                    case SectorCelestialType.Singularity:
                        return new Color(0.20f, 0.70f, 1.0f, 1.0f); // Ciano profondo
                    default:
                        return new Color(0.00f, 0.92f, 1.0f, 1.0f); // Ciano tattico olografico standard
                }
            }
            return new Color(0.00f, 0.92f, 1.0f, 1.0f);
        }

        if (data == null) return SpaceEnginePalette[tierIndex % SpaceEnginePalette.Length];

        // 3. Fallback colorazione tematica per corpi speciali
        switch (data.celestialType)
        {
            case SectorCelestialType.RemoteStar:
                return new Color(1f, 0.65f, 0.15f, 1f);
            case SectorCelestialType.Singularity:
                return new Color(0.85f, 0.25f, 1f, 1f);
            case SectorCelestialType.GasGiant:
                return new Color(0.15f, 0.85f, 1f, 1f);
            default:
                if (completed)
                {
                    return new Color(0.08f, 1f, 0.60f, 1f);
                }
                else
                {
                    int paletteIndex = (tierIndex + (tier - 1) * 2) % SpaceEnginePalette.Length;
                    return SpaceEnginePalette[paletteIndex];
                }
        }
    }
}
