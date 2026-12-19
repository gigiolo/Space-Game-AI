// --- File: _Scripts\UI\HolographicMap3DController.cs ---
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Controller principale per la Mappa Olografica 3D Tattica (Stile Space Engine).
/// Gestisce la scena 3D isolata, la telecamera orbitale (solo rotazione orizzontale Yaw),
/// lo zoom a scatti sui Tier, il rendering su RenderTexture, la selezione a due passaggi
/// e la modalità a schermo intero.
/// </summary>
public class HolographicMap3DController : MonoBehaviour
{
    private static bool _isApplicationQuitting = false;
    private static HolographicMap3DController _instance;
    public static HolographicMap3DController Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<HolographicMap3DController>(FindObjectsInactive.Include);
                if (_instance == null && Application.isPlaying)
                {
                    GameObject go = new GameObject("HolographicMap3DController");
                    _instance = go.AddComponent<HolographicMap3DController>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
        private set { _instance = value; }
    }

    [Header("Riferimenti UI")]
    [SerializeField] private RawImage viewportRawImage;
    [SerializeField] private Button fullscreenToggleButton;
    [SerializeField] private Image fullscreenToggleIcon;
    [SerializeField] private RectTransform compactContainer;
    [Tooltip("Se assegnato, usa questo GameObject Canvas già presente nella Scena per l'HUD della Mappa 3D.")]
    public GameObject customFullscreenHUDCanvas;
    [Tooltip("Se assegnato, istanzia questo prefab UI personalizzato per l'HUD della Mappa 3D a schermo intero anziché generarla da codice.")]
    public GameObject customFullscreenHUDPrefab;

    [Header("Configurazione Telecamera 3D")]
    [Tooltip("Inclinazione verticale di base (Pitch) in gradi attorno a cui oscilla la telecamera.")]
    public float fixedPitchAngle = 36f;
    [Tooltip("Se true, consente al giocatore di inclinare verticalmente la camera trascinando su/giù.")]
    public bool enableVerticalPitch = true;
    [Tooltip("Escursione verticale massima in gradi rispetto a fixedPitchAngle verso l'alto; verso il basso raggiunge simmetricamente lo stesso angolo sotto il piano equatoriale.")]
    [Range(0f, 60f)] public float maxPitchDeviation = 30f;
    [Tooltip("Sensibilità della rotazione verticale (se <= 0 usa rotationSensitivity).")]
    public float verticalSensitivity = 0f;
    [Tooltip("Inverte la direzione verticale del trascinamento (su/giù).")]
    public bool invertVertical = false;
    public float baseFieldOfView = 50f;
    public float rotationSensitivity = 0.25f;
    public float rotationDamping = 4.5f;
    public float idleAutoRotationSpeed = 0.8f; // Lentissima rotazione automatica zen

    [Header("Distanze Focali per i Tier (Zoom a Scatti - Ordine 10:1)")]
    public float tier1Distance = 18f;
    public float tier2Distance = 180f;
    public float tier3Distance = 1800f;
    public float tier4Distance = 18000f;
    public float tier5Distance = 180000f;
    public int maxTiers = DroneManager.DEFAULT_MAX_TIERS;

    [System.Serializable]
    public class TierVisualConfig
    {
        public int tierNumber = 1;
        public string subtitle = "";
        public string rulerValue = "";
        public string rulerSubtitle = "";
        [Tooltip("Distanza camera opzionale per questo Tier (0 = usa distanza automatica sicura).")]
        public float cameraDistance = 0f;
    }

    [Tooltip("Configurazione opzionale dei Tier (supporta 15+ Tier configurabili). Se vuoto o incompleto per un Tier, vengono usati valori predefiniti estensibili.")]
    public List<TierVisualConfig> tierConfigs = new List<TierVisualConfig>();
    [Tooltip("Durata complessiva della transizione cinematica tra i Tier (partenza lenta, accelerazione, dissolvenza al nero, decelerazione).")]
    public float tierTransitionDuration = 0.85f;

    [Header("Materiali & Personalizzazione Orbite 3D")]
    [SerializeField] private Material hologramAdditiveMaterial;
    [Tooltip("Spessore omogeneo ultra-fine delle linee delle orbite scientifiche (stile Space Engine / NASA Eyes).")]
    public float orbitLineWidth = 0.024f;
    [Tooltip("Colore base di tutte le orbite della mappa 3D (Gray 4: R=0.4, G=0.4, B=0.4, A=0.45).")]
    public Color orbitColor = new Color(0.4f, 0.4f, 0.4f, 0.45f);
    [Tooltip("Colore dell'orbita quando viene selezionata o agganciata dal mirino.")]
    public Color orbitHighlightColor = new Color(0.85f, 0.85f, 0.85f, 1.0f);
    [Tooltip("Se true, tutte le orbite della mappa 3D utilizzano rigorosamente 'orbitColor' e non vengono sovrascritte dai colori dei singoli pianeti.")]
    public bool useUnifiedOrbitColor = true;

    private Material _lineMaterial;
    private Material _particleMaterial;

    [Header("Cinematica Eliocentrica (Archi Aperti Tier 2+)")]
    [Tooltip("Direzione vettoriale orizzontale verso la Stella Centrale (Sole) per orientare gli archi eliocentrici.")]
    public Vector3 starDirection = new Vector3(-0.35f, 0f, 0.936f);
    [Tooltip("Ampiezza angolare in gradi dell'arco eliocentrico (Finestra di Trasferimento di Hohmann).")]
    public float heliocentricArcSpanDegrees = 65f;
    [Tooltip("Se true, traccia l'arco dell'orbita eliocentrica del pianeta del giocatore nei Tier 2+ per visualizzare chiaramente la differenza con le orbite interne ed esterne.")]
    public bool showPlayerHeliocentricOrbit = true;
    [Tooltip("Colore dell'orbita eliocentrica del pianeta del giocatore.")]
    public Color playerHeliocentricOrbitColor = new Color(0.25f, 0.85f, 1.0f, 0.55f);

    [Header("Griglia Astrometrica Olografica (Riferimento Mappa)")]
    [Tooltip("Se true, disegna anelli concentrici di distanza, raggi polari e tacche graduate centrati sul punto di origine sul piano equatoriale.")]
    public bool showAstrometricGrid = true;
    [Tooltip("Numero di anelli concentrici di distanza attorno al centro.")]
    [Range(2, 6)] public int astrometricRingCount = 4;
    [Tooltip("Raggio massimo dell'anello astrometrico esterno in unità base (scalato per Tier).")]
    [Range(2f, 12f)] public float astrometricOuterRadius = 6.2f;
    [Tooltip("Se true, disegna 8 raggi radiali (cardinali e diagonali) dal centro verso l'anello esterno.")]
    public bool showAstrometricSpokes = true;
    [Tooltip("Se true, disegna tacche graduate ogni 30° sul bordo esterno della mappa.")]
    public bool showAstrometricDegreeTicks = true;
    [Tooltip("Se true, mostra piccole etichette di distanza in A.L. sugli anelli concentrici.")]
    public bool showAstrometricRingLabels = true;
    [Tooltip("Colore degli anelli astrometrici interni.")]
    public Color astrometricRingColor = new Color(0.22f, 0.78f, 0.95f, 0.22f);
    [Tooltip("Colore dell'anello astrometrico esterno.")]
    public Color astrometricOuterRingColor = new Color(0.22f, 0.78f, 0.95f, 0.34f);
    [Tooltip("Colore dei raggi polari e delle tacche.")]
    public Color astrometricSpokeColor = new Color(0.22f, 0.78f, 0.95f, 0.14f);
    [Tooltip("Spessore base delle linee della griglia astrometrica (scalato per Tier).")]
    [Range(0.004f, 0.05f)] public float astrometricLineWidth = 0.014f;

    [Header("Polvere Cosmica & Stelle 3D")]
    [Tooltip("Numero totale di micro-particelle e stelle 3D nello sfondo della mappa.")]
    [Range(200, 4000)] public int backgroundParticleCount = 2800;
    [Tooltip("Dimensione base delle micro-particelle di polvere cosmica.")]
    [Range(0.01f, 0.5f)] public float backgroundParticleSize = 0.032f;
    [Tooltip("Colore/tinta della polvere cosmica minerale grigia.")]
    public Color backgroundDustColor = new Color(0.45f, 0.48f, 0.52f, 0.45f);

    [Header("Sfondo Galattico (SkySphere & Stelle dalla Scena)")]
    [Tooltip("Se true, riutilizza Mesh, Texture e Shader della SkySphere della scena principale in versione attenuata all'infinito ottico.")]
    public bool enableGalacticSkyBackground = true;
    [Tooltip("Esposizione dello sfondo galattico nella Mappa 3D (valori bassi mantengono nitide orbite e icone).")]
    [Range(0f, 2f)] public float galacticSkyExposure = 0.28f;
    [Tooltip("Curva di contrasto per mantenere profondo il nero del vuoto cosmico.")]
    [Range(0.5f, 3f)] public float galacticSkyContrast = 1.55f;
    [Tooltip("Boost HDR sulle regioni più luminose della Via Lattea/nebulose.")]
    [Range(0f, 2f)] public float galacticSkyNebulaHDRBoost = 0.15f;
    [Tooltip("Tinta colore moltiplicativa applicata alla SkySphere speculare della Mappa 3D.")]
    public Color galacticSkyTint = new Color(0.85f, 0.92f, 1.0f, 1.0f);
    [Tooltip("Se true, replica anche il layer di stelle maggiori (BrightStars) della scena principale a luminosità attenuata.")]
    public bool enableMirroredBrightStars = true;
    [Tooltip("Luminosità globale delle stelle maggiori replicate nella Mappa 3D.")]
    [Range(0f, 1f)] public float mirroredBrightStarsBrightness = 0.08f;
    [Tooltip("Materiale SkySphere di fallback se la scena attiva non contiene una SkySphere.")]
    public Material fallbackSkySphereMaterial;
    [Tooltip("Se true, all'apertura della Mappa 3D allinea lo Yaw iniziale alla telecamera del pianeta per mantenere lo sfondo stellare nella stessa posizione.")]
    public bool syncSkyBackgroundYawOnEnter = true;

    [Header("Effetti di Profondità & Post-Processing")]
    [Tooltip("Se true, emette scie di pulviscolo cosmico locale alla telecamera durante i cambi di Tier.")]
    public bool enableTierWarpParticles = true;
    [Tooltip("Frequenza di emissione particelle al secondo durante il cambio Tier.")]
    [Range(10, 200)] public int tierWarpEmissionRate = 95;
    [Tooltip("Velocità minima delle particelle di volo nei cambi Tier.")]
    public float tierWarpSpeedMin = 15f;
    [Tooltip("Velocità massima delle particelle di volo nei cambi Tier.")]
    public float tierWarpSpeedMax = 30f;
    [Tooltip("Colore del pulviscolo di transizione tra i Tier.")]
    public Color tierWarpParticleColor = new Color(0.72f, 0.84f, 0.96f, 0.72f);
    [Tooltip("Se true, allunga leggermente le particelle in direzione del moto durante il cambio Tier.")]
    public bool enableTierWarpStretch = true;
    [Tooltip("Fattore di allungamento delle scie nei cambi Tier.")]
    [Range(0.5f, 4f)] public float tierWarpStretchLength = 1.6f;
    [Tooltip("Se true, applica una leggera respirazione del Field of View durante la transizione tra i Tier.")]
    public bool enableTierFovPunch = true;
    [Tooltip("Variazione massima in gradi del Field of View al picco di velocità tra Tier.")]
    [Range(0f, 15f)] public float tierTransitionFovDelta = 6f;
    [Tooltip("Se true, abilita il post-processing URP dedicato sulla telecamera della mappa (Bloom selettivo + Vignettatura ottica).")]
    public bool enableHoloPostProcessing = true;
    [Tooltip("Attiva il Bloom selettivo HDR sulle stelle più luminose e sulla Stella Centrale.")]
    public bool enableSelectiveBloom = true;
    [Range(0.5f, 3f)] public float bloomThreshold = 1.05f;
    [Range(0f, 3f)] public float bloomIntensity = 0.85f;
    [Tooltip("Attiva una leggera vignettatura ottica ai bordi dell'inquadratura (effetto lente telescopica).")]
    public bool enableOpticalVignette = true;
    [Range(0f, 0.75f)] public float vignetteIntensity = 0.28f;
    [Range(0.1f, 1f)] public float vignetteSmoothness = 0.60f;
    [Tooltip("Se true, aggiunge un alone HDR morbido attorno alla Stella Centrale (Tier 2-4).")]
    public bool enableCentralStarHDRGlow = true;
    [ColorUsage(true, true)] public Color centralStarGlowColor = new Color(2.4f, 1.75f, 0.65f, 0.90f);

    [Header("Personalizzazione Pianeta Centrale (Cerchietto Pieno 3D)")]
    [Tooltip("Sprite per il cerchietto del pianeta centrale. Se null carica automaticamente FilledCircle o fallback procedurale.")]
    public Sprite centralPlanetSprite;
    [Tooltip("Dimensione/diametro base del cerchietto del pianeta centrale (calibrato su scala astrofisica verosimile).")]
    public float centralPlanetScale = 0.12f;
    [Tooltip("Colore del cerchietto pieno del pianeta centrale (Ciano olografico lunare).")]
    public Color centralPlanetColor = new Color(0.85f, 0.96f, 1.0f, 1.0f);
    [Tooltip("Se true, le dimensioni del cerchietto del pianeta scalano in modo calibrato (Pale Blue Dot) tra i vari Tier.")]
    public bool keepCentralPlanetConstantScreenSize = true;
    [Tooltip("Distanza focale di riferimento per le dimensioni del pianeta (default Tier 1 = 18).")]
    public float planetReferenceDistance = 18f;
    [Tooltip("Colore dell'anello atmosferico attorno al pianeta (opzionale).")]
    public Color centralAtmosphereColor = new Color(0.75f, 0.88f, 1.0f, 0.45f);
    [Tooltip("Raggio dell'anello atmosferico.")]
    public float centralAtmosphereRadius = 0.58f;
    [Tooltip("Mostra l'anello atmosferico attorno al pianeta.")]
    public bool showCentralAtmosphereRing = true;

    [Header("Indicatore Pianeta Madre (Stile Destinazioni)")]
    [Tooltip("Se true, mostra sopra al pianeta centrale uno stelo verticale con l'icona del pianeta identico a quello delle destinazioni, mantenendo dimensione costante a schermo su qualsiasi Tier.")]
    public bool showCentralPlanetIndicator = true;
    [HideInInspector]
    public bool showCentralPlanetLabel = false;
    [Tooltip("Altezza dello stelo verticale per il pianeta madre (se 0 usa destinationStemHeight).")]
    public float centralPlanetStemHeight = 0f;
    [Tooltip("Colore specifico dello stelo e dell'anello per il pianeta madre.")]
    public Color centralPlanetIndicatorColor = new Color(0f, 0.95f, 1f, 0.85f);

    [Header("Icone Destinazioni & Mirini Olografici")]
    [Tooltip("Raggio del cerchietto/mirino che circonda ciascuna destinazione.")]
    [Range(0.05f, 0.60f)] public float destinationRingRadius = 0.16f;
    [Tooltip("Spessore della linea del cerchietto di riconoscimento.")]
    [Range(0.003f, 0.05f)] public float destinationRingWidth = 0.010f;
    [Tooltip("Moltiplicatore di dimensione dell'icona sprite della destinazione.")]
    [Range(0.2f, 3.0f)] public float destinationIconScale = 1.0f;
    [Tooltip("Moltiplicatore di scala dell'etichetta testuale HUD con nome e stato scansioni.")]
    [Range(0.3f, 3.0f)] public float destinationLabelScale = 1.0f;

    [Header("Destinazioni 3D: Interazione & Aspetto Tattico")]
    [Tooltip("Se true (Opzione 1 consigliata), cliccando su una destinazione o sulla sua icona si apre direttamente il popup con i dettagli (SectorDetailPopup) a 1 tocco, senza mostrare l'etichetta 3D fluttuante.")]
    public bool directOpenDetailPopup = true;

    [Tooltip("Se true, mostra l'etichetta 3D fluttuante sopra l'astro. Se false, l'etichetta 3D è completamente disattivata per la massima pulizia visiva e leggibilità.")]
    public bool showFloatingDestinationLabel = false;

    [Tooltip("Prefab personalizzato per l'etichetta/targhetta informativa visualizzata cliccando la destinazione o la sua icona (usato solo se showFloatingDestinationLabel è true).")]
    public GameObject destinationLabelPrefab;

    [Tooltip("Prefab personalizzato per l'icona della destinazione sospesa in cima al segmento verticale. Se null, usa lo sprite standard del settore.")]
    public GameObject destinationIconPrefab;

    [Tooltip("Dimensione base del pallino pieno della destinazione sul piano dell'orbita (simile al pianeta centrale).")]
    [Range(0.02f, 0.35f)] public float destinationDotScale = 0.08f;

    [Tooltip("Altezza del segmento verticale (stelo) che collega il pallino orbitale all'icona della destinazione.")]
    [Range(0.10f, 3.0f)] public float destinationStemHeight = 0.90f;

    [Tooltip("Spessore della linea del segmento verticale.")]
    [Range(0.003f, 0.05f)] public float destinationStemWidth = 0.012f;

    [Tooltip("Colore del segmento verticale (se alpha > 0 usa questo colore, altrimenti eredita il colore della destinazione).")]
    public Color destinationStemColor = new Color(0f, 0.88f, 1f, 0.65f);

    [Tooltip("Mostra la targhetta con nome e stato sempre visibile in idle sotto la destinazione (se false, l'etichetta compare solo al tocco/selezione).")]
    public bool showIdleNameplates = false;

    [Header("Visualizzazione Sonda 3D")]
    [Tooltip("Sprite per il pallino della sonda in volo sulla traiettoria nella mappa 3D.")]
    public Sprite probeSprite;
    [Tooltip("Colore/tinta del pallino della sonda 3D in volo.")]
    public Color probeColor = new Color(0.2f, 1f, 0.95f, 1f);
    [Tooltip("Scala del pallino della sonda 3D sulla traiettoria.")]
    public float probeScale = 1.25f;
    [Tooltip("Se true, il pallino e il segnalatore della sonda mantengono dimensioni costanti a schermo durante lo zoom.")]
    public bool keepProbeConstantScreenSize = true;

    [Header("Segnalatore Sonda 3D (Stile Destinazioni)")]
    [Tooltip("Se true, mostra sopra ciascuna sonda in volo lo stelo verticale con il segnalatore identico ai settori.")]
    public bool showProbeIndicator = true;
    [Tooltip("Icona costante mostrata nel segnalatore di tutte le sonde in viaggio (se null carica automaticamente Icons/spaceship).")]
    public Sprite probeMarkerIconSprite;
    [Tooltip("Colore statico del contorno circolare del segnalatore sonda (nessuna colorazione dinamica).")]
    public Color probeIndicatorRingColor = new Color(0f, 0.95f, 1f, 0.85f);
    [Tooltip("Altezza dello stelo verticale per le sonde (se <= 0 usa destinationStemHeight).")]
    public float probeStemHeight = 0f;
    [Tooltip("Colore dello stelo verticale per le sonde (se alpha <= 0.05 usa destinationStemColor).")]
    public Color probeStemColor = new Color(0f, 0f, 0f, 0f);
    [Tooltip("Moltiplicatore di scala del segnalatore sonda rispetto alle destinazioni.")]
    [Range(0.2f, 3.0f)] public float probeIndicatorScaleMultiplier = 1.0f;

    [Header("Traiettorie, Orbite Locali & Scia Sonda")]
    [Tooltip("Se true, mantiene velocità costante tra andata, orbite attorno alla destinazione e ritorno senza accelerazioni o decelerazioni.")]
    public bool matchConstantProbeSpeed = true;
    [Tooltip("Numero di orbite attorno alla destinazione prima della fionda gravitazionale (Esplorazione/Ricerca).")]
    [Range(1, 5)] public int probeTargetOrbitCount = 3;
    [Tooltip("Raggio base dell'orbita locale della sonda attorno alla destinazione (scalato automaticamente per Tier).")]
    public float probeLocalOrbitRadius = 0.38f;
    [Tooltip("Frazione del tempo totale che le sonde di Colonizzazione trascorrono sul pianeta prima di ripartire (0.15 = 15%).")]
    [Range(0f, 0.50f)] public float colonizationSurfaceStayFraction = 0.15f;
    [Tooltip("Spessore della linea di traiettoria della sonda (se <= 0 usa orbitLineWidth).")]
    public float probeTrajectoryWidth = 0f;
    [Tooltip("Colore della traiettoria lato Aurelia (partenza e rientro, grigio al 50% di alfa).")]
    public Color probeTrajectoryStartColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
    [Tooltip("Se true, il lato destinazione della traiettoria e l'anello orbitale locale usano il colore del pianeta target.")]
    public bool useDestinationColorOnTrajectory = false;
    [Tooltip("Colore lato destinazione usato quando useDestinationColorOnTrajectory è false (grigio al 50% di alfa).")]
    public Color probeTrajectoryEndColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
    [Tooltip("Lunghezza di riferimento (in unità mondo a Tier 1) di un ciclo trattino+spazio per traiettoria e orbita locale.")]
    [Range(0.02f, 0.5f)] public float probeTrajectoryDashLength = 0.08f;
    [Tooltip("Durata in secondi della dissolvenza di comparsa/scomparsa per segmenti, anello orbitale e indicatore sonda.")]
    [Range(0.05f, 2.0f)] public float probeTrajectoryFadeDuration = 0.45f;
    [Tooltip("Se true, mostra la scia dinamica dietro la sonda in volo.")]
    public bool showProbeTrail = true;
    [Tooltip("Lunghezza della scia (numero massimo di punti registrati).")]
    [Range(6, 48)] public int probeTrailLength = 24;
    [Tooltip("Spessore della scia vicino alla sonda (scalato automaticamente per Tier).")]
    public float probeTrailWidth = 0.045f;
    [Tooltip("Rapporto spessore coda/testa della scia (0 = punta sottile, 1 = uniforme).")]
    [Range(0f, 1f)] public float probeTrailTailWidthRatio = 0.1f;
    [Tooltip("Colore coda della scia (alpha 0 per dissolvenza).")]
    public Color probeTrailStartColor = new Color(0.2f, 1f, 0.95f, 0f);
    [Tooltip("Colore testa della scia vicino alla sonda.")]
    public Color probeTrailEndColor = new Color(0.2f, 1f, 0.95f, 0.80f);

    [Header("Integrazione HUD Scena Pianeta")]
    [Tooltip("Se true, mantiene attiva l'HUD della schermata pianeta (top bar valute e dock inferiore con Hangar/Ricerca).")]
    public bool keepMainSceneHUD = true;
    [Tooltip("Se true, mantiene visibile e cliccabile il pulsante di produzione energetica manuale (tap) anche nella Mappa 3D.")]
    public bool keepEnergyTapButton = true;
    [Tooltip("Se true, mostra la barra di navigazione dei Tier. Se false, la navigazione avviene tramite gesture/rotellina/tastiera e lo stato Tier è integrato nel righello astrometrico.")]
    public bool showTierNavigationBar = false;
    [Tooltip("Altezza dal fondo dello schermo (Y offset) usata per la barra procedurale o il righello astrometrico quando keepMainSceneHUD è attivo.")]
    public float tierBarYOffset = 210f;
    [Tooltip("GameObject o Pannello personalizzato nella Canvas della scena per il selettore dei Tier. La sua posizione e le sue coordinate impostate dall'utente non vengono mai alterate.")]
    public GameObject customTierBarUI;
    [Tooltip("Pannello-carosello personalizzato per le sonde (puoi trascinare un Prefab asset oppure un oggetto gia' posizionato nella Canvas).")]
    public HoloProbeDockUI customProbeDockUI;

    [Header("Eventi")]
    public Action<SectorTargetSO> OnSectorSelected;
    public Action<int> OnTierChanged;

    // Componenti della Scena 3D isolata
    private GameObject _worldRoot;
    private Camera _holoCamera;
    public Camera HoloCamera => _holoCamera;
    private RenderTexture _renderTexture;
    private Transform _cameraOrbitPivot;
    private HolographicSelectionMarker _selectionMarker;
    public HolographicSelectionMarker SelectionMarker => _selectionMarker;
    private HolographicAsteroidBelt _asteroidBelt;
    public HolographicAsteroidBelt AsteroidBelt => _asteroidBelt;
    private HolographicTransferTrajectory _transferTrajectory;
    private GameObject _centralPlanetGo;
    private LineRenderer _centralPlanetStemLine;
    private GameObject _centralPlanetIconRoot;
    private Canvas _centralPlanetIconCanvas;
    private RectTransform _centralPlanetIconRootRt;
    private float _centralPlanetIconPixelWidth = 130f;
    private float _probeDockUpdateTimer = 0f;
    private Func<string, HolographicCelestialDot> _cachedDotLookup;
    private GameObject _centralPlanetInstantiatedIcon;
    private GameObject _centralPlanetLabelRoot;
    private LineRenderer _playerHeliocentricOrbitLine;
    private GameObject _centralStarGo;
    private LineRenderer _centralStarReticleLine;
    private SpriteRenderer _centralStarSymbolRenderer;
    private float _playerHeliocentricAnomalyDeg = 0f;
    private float _playerOrbitalPeriodSeconds = 45f;

    // Griglia astrometrica olografica centrata sull'origine (piano y = 0)
    private GameObject _astrometricGridRoot;
    private readonly List<LineRenderer> _astrometricRingLines = new List<LineRenderer>();
    private readonly List<LineRenderer> _astrometricSpokeLines = new List<LineRenderer>();
    private readonly List<LineRenderer> _astrometricTickLines = new List<LineRenderer>();
    private readonly List<TextMeshPro> _astrometricRingLabels = new List<TextMeshPro>();
    private int _builtAstrometricRingCount = -1;
    private float _builtAstrometricOuterRadius = -1f;

    // Specchio leggero della SkySphere e delle BrightStars della scena principale
    private GameObject _holoSkyMirrorGo;
    private MeshFilter _holoSkyMirrorMeshFilter;
    private MeshRenderer _holoSkyMirrorRenderer;
    private Material _holoSkySourceMaterial;
    private Material _holoSkyMaterialInstance;
    private GameObject _holoBrightStarsMirrorGo;
    private MeshFilter _holoBrightStarsMirrorMeshFilter;
    private MeshRenderer _holoBrightStarsMirrorRenderer;
    private Material _holoBrightStarsSourceMaterial;
    private Material _holoBrightStarsMaterialInstance;
    private Quaternion _holoSkyBaseRotation = Quaternion.identity;

    // Effetti di profondità nei cambi Tier & Post-Processing dedicato (Punto 5)
    private ParticleSystem _tierWarpParticles;
    private ParticleSystemRenderer _tierWarpRenderer;
    private Material _tierWarpMaterial;
    private Coroutine _tierWarpRoutine;
    private Volume _holoPostProcessVolume;
    private VolumeProfile _holoVolumeProfile;
    private Bloom _holoBloom;
    private Vignette _holoVignette;
    private SpriteRenderer _centralStarGlowRenderer;
    private static Sprite _cachedSoftDotSprite;
    private bool _tierTransitionZoomingOut = true;

    private readonly List<HolographicOrbitRenderer> _activeOrbits = new List<HolographicOrbitRenderer>();
    private readonly Dictionary<string, HolographicCelestialDot> _activeDots = new Dictionary<string, HolographicCelestialDot>();
    private readonly Dictionary<int, Button> _customTierButtons = new Dictionary<int, Button>();
    private Button _customPrevBtn;
    private Button _customNextBtn;

    // Metodi rapidi di selezione Tier (perfetti da collegare nell'Inspector a Unity Button OnClick)
    public void SetTier(int tier) => SnapToTierDistance(tier);
    public void SetTier1() => SetTier(1);
    public void SetTier2() => SetTier(2);
    public void SetTier3() => SetTier(3);
    public void SetTier4() => SetTier(4);
    public void SetTier5() => SetTier(5);
    public void NextTier()
    {
        if (_isTransitioningTier) return;
        int next = _currentTier + 1;
        if (CanNavigateToTier(next))
        {
            SnapToTierDistance(next);
        }
        else if (_isFullscreen)
        {
            TriggerTierBlockedFeedback(next);
        }
    }
    public void PrevTier()
    {
        if (_isTransitioningTier) return;
        int prev = _currentTier - 1;
        if (CanNavigateToTier(prev))
        {
            SnapToTierDistance(prev);
        }
    }

    // Stato Navigazione
    private int _currentTier = 1;
    public int CurrentTier => _currentTier;
    private int _currentPlanetIndex = 0;
    private float _currentYaw = 0f;
    private float _angularVelocityYaw = 0f;
    private float _currentPitch = 36f;
    private float _targetPitch = 36f;
    private float _targetDistance = 18f;
    private float _currentDistance = 18f;
    private bool _isTransitioningTier = false;
    public bool IsTransitioningTier => _isTransitioningTier;
    private bool _isReturningToPlanet = false;
    private bool _isEnteringMap = false;
    private float _tierTransitionTimer = 0f;
    private float _tierStartDistance = 18f;
    private float _transitionLogStartPhase1 = 0f;
    private float _transitionLogMidPhase1 = 0f;
    private float _transitionLogMidPhase2 = 0f;
    private float _transitionLogTargetPhase2 = 0f;
    private int _pendingTier = 1;
    private bool _tierSwitchedAtMidpoint = false;

    // Input Drag / Click / Pinch
    private bool _isPointerDownOnMap = false;
    private Vector2 _pointerDownPos;
    private Vector2 _lastPointerPos;
    private float _pointerDownTime;
    private bool _hasDraggedSignificantly = false;
    private const float DRAG_THRESHOLD_PIXELS = 12f;
    private bool _isPinching = false;
    private float _pinchLastDistance = 0f;
    private float _pinchAccumulatedDelta = 0f;
    private bool _pinchTriggeredThisGesture = false;

    // Feedback visivo / elastico per cambio Tier bloccato o limite
    private float _pinchPreviewDistanceScale = 1f;
    private float _tierBounceVelocity = 0f;
    private float _tierBounceOffset = 0f;
    private float _rulerFeedbackTimer = 0f;
    private string _rulerFeedbackMessage = null;
    private Color _rulerDefaultOutlineColor = new Color(0f, 0.85f, 1f, 0.35f);
    private Color _rulerDefaultSubColor = new Color(0.55f, 0.82f, 1.0f, 0.78f);

    // Schermo Intero
    private bool _isFullscreen = false;
    public bool IsFullscreen => _isFullscreen;
    public bool IsReturningToPlanet => _isReturningToPlanet;
    public bool IsEnteringMap => _isEnteringMap;
    private Transform _originalParent;
    private Vector2 _originalAnchorMin;
    private Vector2 _originalAnchorMax;
    private Vector2 _originalSizeDelta;
    private Vector2 _originalAnchoredPosition;
    private Button _fullscreenExitButton;
    private GameObject _fullscreenTierBar;
    private Button _fsPrevTierBtn;
    private Button _fsNextTierBtn;
    private GameObject _fullscreenCanvasGo;
    private Canvas _fullscreenCanvas;
    private CanvasScaler _fullscreenCanvasScaler;
    private TextMeshProUGUI _tierTitleText;
    private TextMeshProUGUI _tierSubtitleText;
    private GameObject _fullscreenAstrometricRulerGo;
    private TextMeshProUGUI _rulerValueText;
    private TextMeshProUGUI _rulerSubtitleText;
    private Outline _rulerOutline;
    private RectTransform _rulerTierPipsRoot;
    private readonly List<Image> _rulerTierPips = new List<Image>();
    private int _builtRulerPipCount = -1;
    private GameObject _fullscreenHeaderGo;
    private TextMeshProUGUI _fullscreenHeaderSubtitleText;
    private GameObject _fullscreenProbeDock;
    private TextMeshProUGUI _probeDockSummaryText;
    private HoloProbeDockUI _probeDockUI;
    private SectorTargetSO _pendingFocusSector;
    private bool _isAutoRotatingYaw = false;
    private float _autoTargetYaw = 0f;
    private static Texture2D _cachedDotTexture;
    private DroneManager _subscribedDroneManager;
    private PlanetManager _subscribedPlanetManager;
    private List<SectorTargetSO> _cachedUniversalSectors;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            // Se l'istanza precedentemente registrata è stata creata al volo da codice, distruggila
            // a favore di questo GameObject persistente della scena configurato dall'utente
            if (string.IsNullOrEmpty(_instance.gameObject.scene.name))
            {
                Destroy(_instance.gameObject);
                _instance = this;
            }
            else
            {
                enabled = false;
                Destroy(gameObject);
                return;
            }
        }
        _instance = this;
        _isApplicationQuitting = false;
        _isReturningToPlanet = false;
        _isEnteringMap = false;

        InitShadersAndMaterials();
        showCentralPlanetLabel = false;
        BuildIsolated3DScene();
        EnsureDroneManagerSubscription();
        EnsurePlanetManagerSubscription();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoadedForSky;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoadedForSky;
        QualityManager.OnQualityChanged -= HandleQualityChangedForHoloMap;
        QualityManager.OnQualityChanged += HandleQualityChangedForHoloMap;

        ResolveCustomTierBar();
        if (customTierBarUI != null && !_isFullscreen)
        {
            customTierBarUI.SetActive(false);
        }
        if (customProbeDockUI != null && customProbeDockUI.gameObject.scene.IsValid() && !_isFullscreen)
        {
            customProbeDockUI.SetDockVisible(false);
        }
    }

    private void Start()
    {
        if (_instance != null && _instance != this) return;
        if (maxTiers < DroneManager.DEFAULT_MAX_TIERS)
        {
            maxTiers = DroneManager.DEFAULT_MAX_TIERS;
        }
        EnsureWorldRootExists();
        EnsureDroneManagerSubscription();
        EnsurePlanetManagerSubscription();
        EnsurePopulated();
        ResolveCustomTierBar();
        if (customTierBarUI != null && !_isFullscreen)
        {
            customTierBarUI.SetActive(false);
        }
        if (customProbeDockUI != null && customProbeDockUI.gameObject.scene.IsValid() && !_isFullscreen)
        {
            customProbeDockUI.SetDockVisible(false);
        }
    }

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    public void EnsureWorldRootExists()
    {
        if (_isApplicationQuitting) return;
        if (_worldRoot == null)
        {
            BuildIsolated3DScene();
        }
    }

    private static void ConfigureUrpAdditiveMaterial(Material mat)
    {
        if (mat == null || mat.shader == null) return;
        mat.SetFloat("_Surface", 1.0f); // 1 = Transparent
        mat.SetFloat("_Blend", 1.0f);   // 1 = Additive
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (mat.HasProperty("_BaseMap") && mat.mainTexture != null)
        {
            mat.SetTexture("_BaseMap", mat.mainTexture);
        }
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", mat.color);
        }
    }

    private void InitShadersAndMaterials()
    {
        Shader holoShader = Shader.Find("Aetheris/HologramAdditive");
        if (holoShader == null) holoShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (holoShader == null) holoShader = Shader.Find("Sprites/Default");

        if (hologramAdditiveMaterial == null)
        {
            hologramAdditiveMaterial = new Material(holoShader);
            hologramAdditiveMaterial.color = Color.white;
            hologramAdditiveMaterial.mainTexture = Texture2D.whiteTexture;
        }
        hologramAdditiveMaterial.SetColor("_TintColor", Color.white);
        if (hologramAdditiveMaterial.shader != null && hologramAdditiveMaterial.shader.name.StartsWith("Universal Render Pipeline/"))
        {
            ConfigureUrpAdditiveMaterial(hologramAdditiveMaterial);
        }

        if (_lineMaterial == null)
        {
            _lineMaterial = new Material(holoShader);
            _lineMaterial.color = Color.white;
            _lineMaterial.mainTexture = Texture2D.whiteTexture;
        }
        _lineMaterial.SetColor("_TintColor", Color.white);
        if (_lineMaterial.shader != null && _lineMaterial.shader.name.StartsWith("Universal Render Pipeline/"))
        {
            ConfigureUrpAdditiveMaterial(_lineMaterial);
        }

        if (_cachedDotTexture == null)
        {
            _cachedDotTexture = CreateSoftDotTexture();
        }

        if (_particleMaterial == null)
        {
            _particleMaterial = new Material(holoShader);
            _particleMaterial.color = Color.white;
        }
        Texture2D dotTex = _cachedDotTexture != null ? _cachedDotTexture : Texture2D.whiteTexture;
        _particleMaterial.mainTexture = dotTex;
        if (_particleMaterial.HasProperty("_BaseMap")) _particleMaterial.SetTexture("_BaseMap", dotTex);
        _particleMaterial.SetColor("_TintColor", Color.white);
        if (_particleMaterial.HasProperty("_BaseColor")) _particleMaterial.SetColor("_BaseColor", Color.white);
        if (_particleMaterial.shader != null && _particleMaterial.shader.name.StartsWith("Universal Render Pipeline/"))
        {
            ConfigureUrpAdditiveMaterial(_particleMaterial);
        }
    }

    public static Texture2D GetOrCreateSoftDotTexture()
    {
        if (_cachedDotTexture == null)
        {
            _cachedDotTexture = CreateSoftDotTexture();
        }
        return _cachedDotTexture;
    }

    public static Texture2D CreateSoftDotTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] colors = new Color[size * size];
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float maxRadius = size * 0.5f - 1.0f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float t = Mathf.Clamp01(dist / maxRadius);
                // Profilo gaussiano morbido con decadimento armonico al bordo (garantisce trasparenza periferica totale)
                float alpha = (t >= 1f) ? 0f : Mathf.Exp(-t * t * 4.5f) * Mathf.Cos(t * Mathf.PI * 0.5f);
                colors[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(colors);
        tex.Apply();
        return tex;
    }

    private void BuildIsolated3DScene()
    {
        if (_isApplicationQuitting) return;

        if (_worldRoot != null)
        {
            Destroy(_worldRoot);
            _worldRoot = null;
        }
        _holoSkyMirrorGo = null;
        _holoSkyMirrorMeshFilter = null;
        _holoSkyMirrorRenderer = null;
        _holoBrightStarsMirrorGo = null;
        _holoBrightStarsMirrorMeshFilter = null;
        _holoBrightStarsMirrorRenderer = null;
        DestroyMaterialSafe(ref _holoSkyMaterialInstance);
        DestroyMaterialSafe(ref _holoBrightStarsMaterialInstance);
        _holoSkySourceMaterial = null;
        _holoBrightStarsSourceMaterial = null;
        StopTierWarpParticles();
        _tierWarpParticles = null;
        _tierWarpRenderer = null;
        DestroyMaterialSafe(ref _tierWarpMaterial);
        _holoPostProcessVolume = null;
        _holoBloom = null;
        _holoVignette = null;
        _centralStarGlowRenderer = null;
        if (_holoVolumeProfile != null)
        {
            if (Application.isPlaying) Destroy(_holoVolumeProfile);
            else DestroyImmediate(_holoVolumeProfile);
            _holoVolumeProfile = null;
        }

        if (_renderTexture != null)
        {
            if (_holoCamera != null) _holoCamera.targetTexture = null;
            _renderTexture.Release();
            Destroy(_renderTexture);
            _renderTexture = null;
        }

        _activeOrbits.Clear();
        _activeDots.Clear();
        _astrometricGridRoot = null;
        _astrometricRingLines.Clear();
        _astrometricSpokeLines.Clear();
        _astrometricTickLines.Clear();
        _astrometricRingLabels.Clear();
        _builtAstrometricRingCount = -1;
        _builtAstrometricOuterRadius = -1f;

        // 1. Root posizionato a coordinate isolate (0, 5000, 0) per preservare la massima precisione float
        _worldRoot = new GameObject("HolographicMap3D_WorldRoot");
        _worldRoot.transform.position = new Vector3(0f, 5000f, 0f);
        if (Application.isPlaying)
        {
            DontDestroyOnLoad(_worldRoot);
        }

        // 2. Pivot e Camera 3D
        GameObject pivotGo = new GameObject("OrbitPivot");
        pivotGo.transform.SetParent(_worldRoot.transform, false);
        _cameraOrbitPivot = pivotGo.transform;

        GameObject camGo = new GameObject("HolographicMap_Camera");
        camGo.transform.SetParent(_cameraOrbitPivot, false);
        _holoCamera = camGo.AddComponent<Camera>();
        _holoCamera.clearFlags = CameraClearFlags.SolidColor;
        _holoCamera.backgroundColor = Color.black; // Sfondo nero profondo e puro concordato in /grill-me
        _holoCamera.fieldOfView = baseFieldOfView;
        _holoCamera.nearClipPlane = 0.5f;
        _holoCamera.farClipPlane = 1000000f; // Ampio frustum per ospitare distanze elevate nei tier più alti

        // 3. RenderTexture (1024x1024 HDR quando supportato per Bloom selettivo, ad alte prestazioni per mobile)
        RenderTextureFormat rtFormat = (enableHoloPostProcessing && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR))
            ? RenderTextureFormat.DefaultHDR
            : RenderTextureFormat.ARGB32;
        _renderTexture = new RenderTexture(1024, 1024, 16, rtFormat);
        _renderTexture.name = "HolographicMap_RT";
        _renderTexture.antiAliasing = 2;
        _holoCamera.targetTexture = _renderTexture;

        // 4. Pianeta Centrale (cerchietto pieno sprite 3D billboard con scala costante su schermo)
        BuildCentralPlanet();
        BuildCentralStar();
        BuildAstrometricGrid();

        // 5. Fascia di asteroidi particellare (Space Engine Style)
        GameObject beltGo = new GameObject("AsteroidBelt");
        beltGo.transform.SetParent(_worldRoot.transform, false);
        _asteroidBelt = beltGo.AddComponent<HolographicAsteroidBelt>();
        _asteroidBelt.particleCount = backgroundParticleCount;
        _asteroidBelt.particleSize = backgroundParticleSize;
        _asteroidBelt.dustColor = backgroundDustColor;
        _asteroidBelt.Setup(_holoCamera, _particleMaterial);

        // 6. Controller Traiettorie e Navi in Volo
        GameObject trajGo = new GameObject("TransferTrajectories");
        trajGo.transform.SetParent(_worldRoot.transform, false);
        _transferTrajectory = trajGo.AddComponent<HolographicTransferTrajectory>();
        _transferTrajectory.Setup(_holoCamera, _lineMaterial, probeSprite, probeColor, probeScale);
        ApplyTransferTrajectorySettings();

        // 7. Mirino Olografico (Cerchio + Segmento + Targhetta informativa)
        GameObject markerGo = new GameObject("SelectionMarker");
        markerGo.transform.SetParent(_worldRoot.transform, false);
        _selectionMarker = markerGo.AddComponent<HolographicSelectionMarker>();
        _selectionMarker.Setup(_holoCamera, _lineMaterial);
        _selectionMarker.showFloatingLabel = showFloatingDestinationLabel;
        _selectionMarker.SetCustomTooltipPrefab(destinationLabelPrefab);
        _selectionMarker.OnConfirmSelection += HandleConfirmSectorSelection;

        // 8. Orbita Eliocentrica del Pianeta del Giocatore (visibile nei Tier 2+)
        GameObject playerOrbitGo = new GameObject("PlayerHeliocentricOrbit");
        playerOrbitGo.transform.SetParent(_worldRoot.transform, false);
        _playerHeliocentricOrbitLine = playerOrbitGo.AddComponent<LineRenderer>();
        _playerHeliocentricOrbitLine.useWorldSpace = false;
        _playerHeliocentricOrbitLine.alignment = LineAlignment.View;
        _playerHeliocentricOrbitLine.numCapVertices = 4;
        _playerHeliocentricOrbitLine.numCornerVertices = 4;
        _playerHeliocentricOrbitLine.loop = false;
        if (_lineMaterial != null) _playerHeliocentricOrbitLine.sharedMaterial = _lineMaterial;
        _playerHeliocentricOrbitLine.enabled = false;

        // 9. Specchio SkySphere Galattica & BrightStars (riutilizzo asset dalla scena principale)
        BuildGalacticSkyMirror();

        // 10. Particelle di volo locale sui cambi Tier & Post-Processing URP dedicato (Punto 5)
        BuildTierWarpParticles();
        BuildHoloPostProcessingVolume();

        // Inizializza posizione camera
        _currentPitch = fixedPitchAngle;
        _targetPitch = fixedPitchAngle;
        _targetDistance = tier1Distance;
        _currentDistance = tier1Distance;
        if (_holoCamera != null) _holoCamera.fieldOfView = baseFieldOfView;
        UpdateCameraTransform();

        if (viewportRawImage != null)
        {
            viewportRawImage.texture = _renderTexture;
        }

        // Disattiva la camera di default fino all'apertura del radar
        SetCameraActive(false);
        SetTransitionFadeAlpha(0f);
    }

    private SpriteRenderer _centralPlanetSpriteRenderer;
    private Sprite _cachedPlanetCircleSprite;

    private Sprite GetPlanetCircleSprite()
    {
        if (centralPlanetSprite != null) return centralPlanetSprite;
        if (_cachedPlanetCircleSprite == null)
        {
            _cachedPlanetCircleSprite = Resources.Load<Sprite>("FilledCircle");
            if (_cachedPlanetCircleSprite == null)
            {
                _cachedPlanetCircleSprite = Resources.Load<Sprite>("Icons/FilledCircle");
            }
            if (_cachedPlanetCircleSprite == null)
            {
                _cachedPlanetCircleSprite = CreateProceduralCircleSprite();
            }
        }
        return _cachedPlanetCircleSprite;
    }

    public static Sprite CreateProceduralCircleSprite()
    {
        int res = 128;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.name = "ProceduralFilledCircle";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 center = new Vector2(res * 0.5f, res * 0.5f);
        float radius = res * 0.46f;

        Color[] colors = new Color[res * res];
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float alpha = Mathf.Clamp01((radius - d) / 1.5f + 0.5f);
                colors[y * res + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(colors);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), 128f);
    }

    private void BuildCentralPlanet()
    {
        if (_worldRoot == null) return;
        _centralPlanetGo = new GameObject("CentralHomePlanet");
        _centralPlanetGo.transform.SetParent(_worldRoot.transform, false);

        _centralPlanetSpriteRenderer = _centralPlanetGo.AddComponent<SpriteRenderer>();
        _centralPlanetSpriteRenderer.sprite = GetPlanetCircleSprite();
        _centralPlanetSpriteRenderer.color = centralPlanetColor;

        Shader spriteShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (spriteShader == null) spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
        {
            _centralPlanetSpriteRenderer.material = new Material(spriteShader);
        }

        // Hitbox per tocco sul pianeta centrale
        var sphereCol = _centralPlanetGo.AddComponent<SphereCollider>();
        sphereCol.isTrigger = true;
        sphereCol.radius = 1.0f;

        // Anello orbitale locale attorno al pianeta madre (opzionale)
        GameObject ringGo = new GameObject("PlanetAtmosphereRing");
        ringGo.transform.SetParent(_centralPlanetGo.transform, false);
        var ringLine = ringGo.AddComponent<LineRenderer>();
        ringLine.useWorldSpace = false;
        ringLine.alignment = LineAlignment.View;
        ringLine.loop = true;
        ringLine.positionCount = 36;
        ringLine.startWidth = 0.015f;
        ringLine.endWidth = 0.015f;
        ringLine.material = _lineMaterial != null ? _lineMaterial : hologramAdditiveMaterial;

        // Indicatore in stile destinazione (Stelo verticale + Icona del pianeta + Targhetta)
        BuildCentralPlanetIndicator();

        UpdateCentralPlanetVisuals();
    }

    private void BuildCentralPlanetIndicator()
    {
        if (_worldRoot == null) return;

        // 1. Stelo verticale
        if (_centralPlanetStemLine == null)
        {
            GameObject stemGo = new GameObject("CentralPlanet_Stem");
            stemGo.transform.SetParent(_worldRoot.transform, false);
            _centralPlanetStemLine = stemGo.AddComponent<LineRenderer>();
            _centralPlanetStemLine.useWorldSpace = true;
            _centralPlanetStemLine.positionCount = 2;
            _centralPlanetStemLine.alignment = LineAlignment.View;
            _centralPlanetStemLine.material = _lineMaterial != null ? _lineMaterial : hologramAdditiveMaterial;
            Color sCol = centralPlanetIndicatorColor.a > 0.05f ? centralPlanetIndicatorColor : destinationStemColor;
            _centralPlanetStemLine.startColor = sCol;
            _centralPlanetStemLine.endColor = sCol;
        }

        // 2. Contenitore dell'icona in cima allo stelo
        if (_centralPlanetIconRoot == null)
        {
            _centralPlanetIconRoot = new GameObject("CentralPlanet_IconRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
            _centralPlanetIconRoot.transform.SetParent(_worldRoot.transform, false);

            Canvas iconCanvas = _centralPlanetIconRoot.GetComponent<Canvas>();
            iconCanvas.renderMode = RenderMode.WorldSpace;
            iconCanvas.overrideSorting = true;
            iconCanvas.sortingOrder = 60; // Superiore a icone ordinarie (50)
            if (_holoCamera != null) iconCanvas.worldCamera = _holoCamera;

            CanvasGroup cg = _centralPlanetIconRoot.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
            }

            _centralPlanetIconCanvas = iconCanvas;
            _centralPlanetIconRootRt = _centralPlanetIconRoot.GetComponent<RectTransform>();

            SphereCollider sc = _centralPlanetIconRoot.GetComponent<SphereCollider>();
            if (sc == null) sc = _centralPlanetIconRoot.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 1.0f;
        }

        UpdateCentralPlanetIndicatorVisuals();
    }

    private Sprite GetCurrentPlanetIcon()
    {
        if (PlanetManager.Instance != null)
        {
            var pData = PlanetManager.Instance.GetCurrentPlanetData();
            if (pData != null && pData.planetIcon != null) return pData.planetIcon;
        }

        PlanetData fallback = Resources.Load<PlanetData>($"Planets/Planet_{_currentPlanetIndex + 1}")
                           ?? Resources.Load<PlanetData>("Planets/Planet_1");
        if (fallback != null && fallback.planetIcon != null) return fallback.planetIcon;

        return GetPlanetCircleSprite();
    }

    private string GetCurrentPlanetDisplayName()
    {
        if (PlanetManager.Instance != null)
        {
            var pData = PlanetManager.Instance.GetCurrentPlanetData();
            if (pData != null && !string.IsNullOrEmpty(pData.planetName)) return pData.planetName;
            return $"Pianeta #{PlanetManager.Instance.currentPlanetIndex + 1}";
        }
        return $"Pianeta #{Mathf.Max(0, _currentPlanetIndex) + 1}";
    }

    public void UpdateCentralPlanetIndicatorVisuals()
    {
        if (_centralPlanetIconRoot == null) return;

        Sprite pSprite = GetCurrentPlanetIcon();
        string pName = GetCurrentPlanetDisplayName();

        if (destinationIconPrefab != null)
        {
            if (_centralPlanetInstantiatedIcon == null || _centralPlanetInstantiatedIcon.name != destinationIconPrefab.name)
            {
                if (_centralPlanetInstantiatedIcon != null) Destroy(_centralPlanetInstantiatedIcon);
                _centralPlanetInstantiatedIcon = Instantiate(destinationIconPrefab, _centralPlanetIconRoot.transform, false);
                _centralPlanetInstantiatedIcon.name = destinationIconPrefab.name;
            }

            if (_centralPlanetInstantiatedIcon != null)
            {
                _centralPlanetInstantiatedIcon.SetActive(true);
                RectTransform childRt = _centralPlanetInstantiatedIcon.GetComponent<RectTransform>();
                if (childRt != null)
                {
                    childRt.anchoredPosition = Vector2.zero;
                    childRt.localPosition = Vector3.zero;
                    childRt.localRotation = Quaternion.identity;
                    if (childRt.rect.width > 5f) _centralPlanetIconPixelWidth = childRt.rect.width;
                    else if (childRt.sizeDelta.x > 5f) _centralPlanetIconPixelWidth = childRt.sizeDelta.x;
                }

                if (_centralPlanetIconRootRt == null && _centralPlanetIconRoot != null)
                {
                    _centralPlanetIconRootRt = _centralPlanetIconRoot.GetComponent<RectTransform>();
                }
                if (_centralPlanetIconRootRt != null)
                {
                    _centralPlanetIconRootRt.sizeDelta = new Vector2(_centralPlanetIconPixelWidth, _centralPlanetIconPixelWidth);
                }

                Image[] allImages = _centralPlanetInstantiatedIcon.GetComponentsInChildren<Image>(true);
                Image targetIconImg = null;
                Image ringImg = null;
                for (int j = 0; j < allImages.Length; j++)
                {
                    string n = allImages[j].gameObject.name.ToLowerInvariant();
                    if (n.Contains("ringprogress"))
                    {
                        allImages[j].gameObject.SetActive(false);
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
                if (targetIconImg == null && allImages.Length > 0)
                {
                    targetIconImg = allImages[allImages.Length - 1];
                }

                if (targetIconImg != null)
                {
                    if (pSprite != null) targetIconImg.sprite = pSprite;
                    Color cCol = targetIconImg.color;
                    if (cCol.a < 0.1f) cCol.a = 1f;
                    targetIconImg.color = cCol;
                    targetIconImg.gameObject.SetActive(true);
                }

                if (ringImg != null)
                {
                    ThemedUIElement ringTheme = ringImg.GetComponent<ThemedUIElement>();
                    if (ringTheme != null) Destroy(ringTheme);
                    ringImg.type = Image.Type.Simple;
                    ringImg.color = centralPlanetIndicatorColor;
                }

                var sr = _centralPlanetInstantiatedIcon.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null && pSprite != null) sr.sprite = pSprite;

                Button[] btns = _centralPlanetInstantiatedIcon.GetComponentsInChildren<Button>(true);
                for (int b = 0; b < btns.Length; b++)
                {
                    Button btn = btns[b];
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(ReturnToPlanet);
                    }
                }
            }
        }
        else
        {
            Transform existingSR = _centralPlanetIconRoot.transform.Find("PlanetIcon_Sprite");
            SpriteRenderer sr = existingSR != null ? existingSR.GetComponent<SpriteRenderer>() : null;
            if (sr == null)
            {
                GameObject srGo = new GameObject("PlanetIcon_Sprite");
                srGo.transform.SetParent(_centralPlanetIconRoot.transform, false);
                sr = srGo.AddComponent<SpriteRenderer>();
                Shader sShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (sShader == null) sShader = Shader.Find("Sprites/Default");
                if (sShader != null) sr.material = new Material(sShader);
            }
            if (sr != null)
            {
                sr.sprite = pSprite;
                sr.color = Color.white;
            }
        }

        // Targhetta informativa rimossa: l'indicatore mostra ESCLUSIVAMENTE il cerchietto con l'icona
        showCentralPlanetLabel = false;
        if (_centralPlanetLabelRoot != null)
        {
            Destroy(_centralPlanetLabelRoot);
            _centralPlanetLabelRoot = null;
        }
        if (_worldRoot != null)
        {
            if (destinationLabelPrefab != null)
            {
                Transform existingLabel = _worldRoot.transform.Find(destinationLabelPrefab.name);
                if (existingLabel != null) Destroy(existingLabel.gameObject);
            }
            Transform existingFallback = _worldRoot.transform.Find("HoloTooltipPrefab");
            if (existingFallback != null) Destroy(existingFallback.gameObject);
        }
    }

    private void BuildCentralStar()
    {
        if (_worldRoot == null) return;
        _centralStarGo = new GameObject("CentralStarReticle");
        _centralStarGo.transform.SetParent(_worldRoot.transform, false);
        _centralStarGo.transform.localPosition = Vector3.zero;

        // 1. Mirino circolare geometrico esterno
        GameObject circleGo = new GameObject("ReticleCircle");
        circleGo.transform.SetParent(_centralStarGo.transform, false);
        _centralStarReticleLine = circleGo.AddComponent<LineRenderer>();
        _centralStarReticleLine.useWorldSpace = false;
        _centralStarReticleLine.alignment = LineAlignment.View;
        _centralStarReticleLine.loop = true;
        _centralStarReticleLine.positionCount = 36;
        _centralStarReticleLine.startWidth = 0.025f;
        _centralStarReticleLine.endWidth = 0.025f;
        _centralStarReticleLine.material = _lineMaterial != null ? _lineMaterial : hologramAdditiveMaterial;

        Color solarColor = new Color(1.0f, 0.82f, 0.28f, 0.90f);
        _centralStarReticleLine.startColor = solarColor;
        _centralStarReticleLine.endColor = solarColor;

        Vector3[] circlePts = new Vector3[36];
        for (int i = 0; i < 36; i++)
        {
            float a = (i / 36f) * Mathf.PI * 2f;
            circlePts[i] = new Vector3(Mathf.Cos(a) * 0.45f, 0f, Mathf.Sin(a) * 0.45f);
        }
        _centralStarReticleLine.SetPositions(circlePts);

        // 2. Simbolo solare centrale (pallino radioso ☉) + alone HDR selettivo
        GameObject dotGo = new GameObject("CentralStarDot");
        dotGo.transform.SetParent(_centralStarGo.transform, false);
        _centralStarSymbolRenderer = dotGo.AddComponent<SpriteRenderer>();
        _centralStarSymbolRenderer.sprite = GetPlanetCircleSprite();
        _centralStarSymbolRenderer.color = solarColor;
        Shader spriteShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (spriteShader == null) spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null) _centralStarSymbolRenderer.material = new Material(spriteShader);
        dotGo.transform.localScale = Vector3.one * 0.12f;

        GameObject glowGo = new GameObject("CentralStarGlow");
        glowGo.transform.SetParent(_centralStarGo.transform, false);
        glowGo.transform.localPosition = new Vector3(0f, 0f, 0.01f);
        _centralStarGlowRenderer = glowGo.AddComponent<SpriteRenderer>();
        _centralStarGlowRenderer.sprite = GetOrCreateSoftDotSprite();
        _centralStarGlowRenderer.color = centralStarGlowColor;
        if (_particleMaterial != null) _centralStarGlowRenderer.sharedMaterial = _particleMaterial;
        glowGo.transform.localScale = Vector3.one * 1.15f;
        glowGo.SetActive(enableCentralStarHDRGlow);

        _centralStarGo.SetActive(false);
    }

    private bool HasHeliocentricOrbitInTier(int tier)
    {
        bool foundAnyInTier = false;
        for (int i = 0; i < _activeOrbits.Count; i++)
        {
            var orbit = _activeOrbits[i];
            if (orbit == null || orbit.tierLevel != tier) continue;
            foundAnyInTier = true;
            if (orbit.isHeliocentricArc && !orbit.isStationarySpaceObject)
            {
                return true;
            }
        }
        if (!foundAnyInTier)
        {
            return false;
        }
        return false;
    }

    public void UpdateCentralStarVisuals()
    {
        if (_centralStarGo == null) return;
        bool shouldBeActive = HasHeliocentricOrbitInTier(_currentTier);
        if (_centralStarGo.activeSelf != shouldBeActive)
        {
            _centralStarGo.SetActive(shouldBeActive);
        }

        if (!shouldBeActive || _holoCamera == null) return;

        float tierMultiplier = GetTierScaleMultiplier(_currentTier);
        float starDistance = 2.45f * (5.5f * tierMultiplier);
        Vector3 dir = (starDirection != Vector3.zero ? starDirection.normalized : new Vector3(-0.35f, 0f, 0.936f).normalized);
        Vector3 starPos = dir * starDistance;
        _centralStarGo.transform.localPosition = starPos;

        float dist = Vector3.Distance(_holoCamera.transform.position, starPos);
        float ratio = dist / (18f * tierMultiplier);
        float scaleFactor = tierMultiplier * Mathf.Pow(Mathf.Max(0.01f, ratio), 0.75f);

        _centralStarGo.transform.localScale = Vector3.one * (scaleFactor * 1.5f);
        _centralStarGo.transform.rotation = _holoCamera.transform.rotation;
    }

    public void UpdateCentralPlanetVisuals()
    {
        if (_centralPlanetGo == null) return;

        if (_centralPlanetSpriteRenderer == null)
            _centralPlanetSpriteRenderer = _centralPlanetGo.GetComponent<SpriteRenderer>();

        if (_centralPlanetSpriteRenderer != null)
        {
            _centralPlanetSpriteRenderer.sprite = GetPlanetCircleSprite();
            _centralPlanetSpriteRenderer.color = centralPlanetColor;
        }

        Transform ring = _centralPlanetGo.transform.Find("PlanetAtmosphereRing");
        if (ring != null)
        {
            ring.gameObject.SetActive(showCentralAtmosphereRing);
            var ringLine = ring.GetComponent<LineRenderer>();
            if (ringLine != null)
            {
                ringLine.startColor = centralAtmosphereColor;
                ringLine.endColor = centralAtmosphereColor;
                Vector3[] ringPts = new Vector3[36];
                for (int i = 0; i < 36; i++)
                {
                    float rad = (i / 36f) * Mathf.PI * 2f;
                    ringPts[i] = new Vector3(Mathf.Cos(rad) * centralAtmosphereRadius, 0f, Mathf.Sin(rad) * centralAtmosphereRadius);
                }
                ringLine.SetPositions(ringPts);
            }
        }

        UpdateCentralPlanetIndicatorVisuals();
        UpdateCentralPlanetTransform();
        UpdateFullscreenHeaderText();
    }

    public void UpdateCentralPlanetTransform()
    {
        if (_centralPlanetGo == null || _holoCamera == null) return;

        // Aurelia (pianeta del giocatore) è SEMPRE centrata a Vector3.zero in tutti i Tier
        _centralPlanetGo.transform.localPosition = Vector3.zero;

        // Billboard: sempre rivolto verso la camera
        _centralPlanetGo.transform.rotation = _holoCamera.transform.rotation;

        float dist = Vector3.Distance(_holoCamera.transform.position, _centralPlanetGo.transform.position);

        if (keepCentralPlanetConstantScreenSize)
        {
            // Curva astronomica calibrata sub-lineare (Effetto "Pale Blue Dot"):
            // Nel Tier 1 (distanza 18) il pianeta è ben visibile ed evidente al centro (~70px).
            // Nei Tier successivi (180, 1800, 18000), il pianeta si rimpicciolisce progressivamente
            // trasmettendo la reale vertigine dell'allontanamento nello spazio profondo,
            // fino a diventare un minuscolo punto focale luminoso scintillante nel Tier 4.
            float ratio = dist / Mathf.Max(0.1f, planetReferenceDistance);
            float scaleFactor = Mathf.Pow(ratio, 0.65f);
            _centralPlanetGo.transform.localScale = Vector3.one * (centralPlanetScale * scaleFactor);
        }
        else
        {
            _centralPlanetGo.transform.localScale = Vector3.one * centralPlanetScale;
        }

        // Aggiorna l'indicatore in stile destinazione (Stelo verticale + Icona pianeta in cima)
        if (showCentralPlanetIndicator)
        {
            if ((_isReturningToPlanet || _isEnteringMap) && dist < 7.0f)
            {
                if (_centralPlanetStemLine != null) _centralPlanetStemLine.enabled = false;
                if (_centralPlanetIconRoot != null) _centralPlanetIconRoot.SetActive(false);
            }
            else
            {
                float indRatio = dist / Mathf.Max(0.1f, 18f);
                float indScale = indRatio; // Rigorosamente lineare per preservare dimensioni costanti a schermo

                float sHeight = (centralPlanetStemHeight > 0.05f ? centralPlanetStemHeight : destinationStemHeight) * indScale;
                Vector3 basePos = _centralPlanetGo.transform.position;
                Vector3 topPos = basePos + (Vector3.up * sHeight);

                // 1. Linea stelo
                if (_centralPlanetStemLine != null)
                {
                    _centralPlanetStemLine.enabled = true;
                    _centralPlanetStemLine.startWidth = destinationStemWidth;
                    _centralPlanetStemLine.endWidth = destinationStemWidth * 2f;
                    _centralPlanetStemLine.SetPosition(0, basePos);
                    _centralPlanetStemLine.SetPosition(1, topPos);
                }

                // 2. Icona in cima allo stelo
                if (_centralPlanetIconRoot != null)
                {
                    if (!_centralPlanetIconRoot.activeSelf) _centralPlanetIconRoot.SetActive(true);
                    _centralPlanetIconRoot.transform.position = topPos;
                    _centralPlanetIconRoot.transform.rotation = _holoCamera.transform.rotation;

                    float targetWorldDiameter = (destinationRingRadius * 2.2f * destinationIconScale) * indScale;
                    float uiScale = targetWorldDiameter / _centralPlanetIconPixelWidth;
                    _centralPlanetIconRoot.transform.localScale = Vector3.one * uiScale;
                }
            }

            if (_centralPlanetLabelRoot != null)
            {
                Destroy(_centralPlanetLabelRoot);
                _centralPlanetLabelRoot = null;
            }
        }
        else
        {
            if (_centralPlanetStemLine != null) _centralPlanetStemLine.enabled = false;
            if (_centralPlanetIconRoot != null) _centralPlanetIconRoot.SetActive(false);
            if (_centralPlanetLabelRoot != null)
            {
                Destroy(_centralPlanetLabelRoot);
                _centralPlanetLabelRoot = null;
            }
        }
    }

    /// <summary>
    /// Applica i parametri visivi delle destinazioni (raggio mirino, spessore, scala icona, scala testo)
    /// a tutti i corpi celesti attivi sulla mappa 3D.
    /// </summary>
    public void ApplyDestinationVisualSettings()
    {
        if (_selectionMarker != null)
        {
            _selectionMarker.showFloatingLabel = showFloatingDestinationLabel;
            _selectionMarker.SetCustomTooltipPrefab(destinationLabelPrefab);
        }

        foreach (var kvp in _activeDots)
        {
            var dot = kvp.Value;
            if (dot == null) continue;
            dot.ringRadius = destinationRingRadius;
            dot.ringWidth = destinationRingWidth;
            dot.iconScaleMultiplier = destinationIconScale;
            dot.labelScaleMultiplier = destinationLabelScale;
            dot.dotScale = destinationDotScale;
            dot.stemHeight = destinationStemHeight;
            dot.stemWidth = destinationStemWidth;
            dot.stemColor = destinationStemColor;
            dot.showIdleNameplate = showIdleNameplates;
            dot.customLabelPrefab = destinationLabelPrefab;
            dot.SetCustomIconPrefab(destinationIconPrefab);
            if (dot.dotSprite == null)
            {
                dot.dotSprite = GetPlanetCircleSprite();
            }
            dot.RefreshVisuals();
        }

        for (int i = 0; i < _activeOrbits.Count; i++)
        {
            var orbit = _activeOrbits[i];
            if (orbit == null) continue;
            orbit.lineWidth = orbitLineWidth;
            orbit.SetLineWidth(orbitLineWidth);
            if (useUnifiedOrbitColor)
            {
                orbit.lockOrbitColor = true;
                orbit.baseOrbitColor = orbitColor;
                orbit.highlightColor = orbitHighlightColor;
                orbit.SetOrbitColor(orbitColor, force: true);
            }
            else
            {
                orbit.lockOrbitColor = false;
            }
        }

        UpdatePlayerHeliocentricOrbit(_currentTier);
        UpdateAstrometricGrid(_currentTier);
        ApplyTransferTrajectorySettings();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            ApplyDestinationVisualSettings();
            ApplyTransferTrajectorySettings();
            UpdateCentralPlanetVisuals();
            UpdateCentralPlanetTransform();
            UpdateAstrometricGrid(_currentTier);
            ApplyGalacticSkyVisualSettings();
            ApplyHoloPostProcessingSettings();
            if (_centralStarGlowRenderer != null)
            {
                _centralStarGlowRenderer.gameObject.SetActive(enableCentralStarHDRGlow);
                _centralStarGlowRenderer.color = centralStarGlowColor;
            }
            _targetPitch = GetClampedPitch(_targetPitch);
            if (!enableVerticalPitch)
            {
                _currentPitch = fixedPitchAngle;
                _targetPitch = fixedPitchAngle;
            }
            UpdateCameraTransform();
        }
    }
#endif

    public void BindViewport(RawImage rawImage, RectTransform container, Button fullscreenBtn = null)
    {
        viewportRawImage = rawImage;
        compactContainer = container;

        if (viewportRawImage != null)
        {
            viewportRawImage.texture = _renderTexture;
            viewportRawImage.color = Color.white;
        }

        if (fullscreenBtn != null)
        {
            fullscreenToggleButton = fullscreenBtn;
            fullscreenToggleButton.onClick.RemoveAllListeners();
            fullscreenToggleButton.onClick.AddListener(ToggleFullscreen);
        }
    }

    public void SetCameraActive(bool active)
    {
        bool wasInactive = (_worldRoot == null || !_worldRoot.activeSelf || _holoCamera == null || !_holoCamera.enabled);
        if (active)
        {
            EnsureWorldRootExists();
        }

        if (_worldRoot != null && _worldRoot.activeSelf != active)
        {
            _worldRoot.SetActive(active);
        }

        if (_holoCamera != null && _holoCamera.enabled != active)
        {
            _holoCamera.enabled = active;
        }

        enabled = active;

        if (active)
        {
            EnsureDroneManagerSubscription();
            EnsurePlanetManagerSubscription();
            SyncGalacticSkyFromScene();
            if (wasInactive && !_isFullscreen)
            {
                SyncCameraYawFromPlanetCamera();
                UpdateCameraTransform();
            }
            ApplyHoloPostProcessingSettings();
            EnsurePopulated();
            RefreshAllDotsProgress(immediate: true);
            UpdateCentralPlanetVisuals();
            UpdateTierUI(_currentTier);
            UpdateGalacticSkyMirrorTransform();
        }
        else
        {
            StopTierWarpParticles();
            if (_holoCamera != null) _holoCamera.fieldOfView = baseFieldOfView;
            ApplyHoloPostProcessingSettings();
        }
    }

    private void EnsurePlanetManagerSubscription()
    {
        PlanetManager pm = PlanetManager.Instance;
        if (_subscribedPlanetManager == pm) return;

        if (_subscribedPlanetManager != null)
        {
            _subscribedPlanetManager.OnPlanetChanged -= HandlePlanetChanged;
        }

        _subscribedPlanetManager = pm;
        if (_subscribedPlanetManager != null)
        {
            _subscribedPlanetManager.OnPlanetChanged += HandlePlanetChanged;
        }
    }

    private void HandlePlanetChanged()
    {
        _currentPlanetIndex = PlanetManager.Instance != null ? PlanetManager.Instance.currentPlanetIndex : 0;
        // Al cambio pianeta aggiorna solo il pianeta centrale attivo (icona/nome),
        // mantiene il Tier attuale senza resettare a Tier 1 e mostra tutte le sonde in volo del Tier visualizzato.
        if (_worldRoot != null)
        {
            UpdateCentralPlanetVisuals();
            UpdateTierUI(_currentTier);
            if (_worldRoot.activeInHierarchy)
            {
                RefreshFlightsImmediate();
            }
        }
    }

    private void EnsureDroneManagerSubscription()
    {
        DroneManager dm = DroneManager.Instance;
        if (_subscribedDroneManager == dm) return;

        if (_subscribedDroneManager != null)
        {
            _subscribedDroneManager.OnSectorProgressUpdated -= HandleSectorProgressUpdated;
        }

        _subscribedDroneManager = dm;
        if (_subscribedDroneManager != null)
        {
            _subscribedDroneManager.OnSectorProgressUpdated += HandleSectorProgressUpdated;
        }
    }

    private void HandleSectorProgressUpdated(string sectorId)
    {
        if (string.IsNullOrEmpty(sectorId) || DroneManager.Instance == null) return;
        if (_activeDots.TryGetValue(sectorId, out HolographicCelestialDot dot) && dot != null)
        {
            DroneManager.Instance.sectorDatabase.TryGetValue(sectorId, out SectorProgressSaveData progress);
            int scans = progress != null ? progress.currentScans : 0;
            bool animate = _worldRoot != null && _worldRoot.activeInHierarchy;
            dot.SyncProgress(progress, scans, animate);
        }
        UpdateTierUI(_currentTier);
        if (RadarCartograficoController.Instance != null)
        {
            RadarCartograficoController.Instance.UpdateTierProgressionAndUI();
        }
    }

    public void RefreshAllDotsProgress(bool immediate = true)
    {
        if (DroneManager.Instance == null || DroneManager.Instance.sectorDatabase == null) return;
        foreach (var kvp in _activeDots)
        {
            if (kvp.Value == null || string.IsNullOrEmpty(kvp.Key)) continue;
            DroneManager.Instance.sectorDatabase.TryGetValue(kvp.Key, out SectorProgressSaveData progress);
            int scans = progress != null ? progress.currentScans : 0;
            kvp.Value.SyncProgress(progress, scans, !immediate);
        }
    }

    public List<SectorTargetSO> GetUniversalSectorsList()
    {
        if (DroneManager.Instance != null)
        {
            return DroneManager.Instance.EnsureUniversalSectorsLoaded();
        }

        if (_cachedUniversalSectors != null)
        {
            _cachedUniversalSectors.RemoveAll(s => s == null);
        }

        if (_cachedUniversalSectors == null || _cachedUniversalSectors.Count == 0)
        {
            SectorTargetSO[] fromRes = Resources.LoadAll<SectorTargetSO>("Sectors");
            _cachedUniversalSectors = fromRes != null ? new List<SectorTargetSO>(fromRes) : new List<SectorTargetSO>();
            _cachedUniversalSectors.RemoveAll(s => s == null);
        }
        return _cachedUniversalSectors;
    }

    private IReadOnlyDictionary<string, SectorProgressSaveData> GetSectorDatabase()
    {
        return DroneManager.Instance != null ? DroneManager.Instance.sectorDatabase : null;
    }

    public int GetEffectiveMaxTiers()
    {
        return Mathf.Max(1, maxTiers);
    }

    public int GetMaxPopulatedTier()
    {
        int highest = DroneManager.GetHighestPopulatedTier(GetUniversalSectorsList(), GetEffectiveMaxTiers());
        return Mathf.Max(1, highest);
    }

    public int GetHighestUnlockedPopulatedTier()
    {
        return DroneManager.GetHighestUnlockedPopulatedTier(GetUniversalSectorsList(), GetSectorDatabase(), GetEffectiveMaxTiers());
    }

    public bool IsTierPopulated(int tier)
    {
        return DroneManager.IsTierPopulated(GetUniversalSectorsList(), tier);
    }

    public bool CanNavigateToTier(int targetTier)
    {
        return DroneManager.CanNavigateToTier(GetUniversalSectorsList(), GetSectorDatabase(), targetTier, GetEffectiveMaxTiers());
    }

    public static float GetTierScaleMultiplier(int tier)
    {
        int safeTier = Mathf.Max(1, tier);
        // Mantiene la scala reale 10:1 fino al Tier 5 e fissa la scala mondo a 10^4 dai Tier 5+
        // evitando overflow di precisione float e frustum per i Tier futuri 6..15+.
        return Mathf.Pow(10f, Mathf.Min(safeTier, 5) - 1);
    }

    /// <summary>
    /// Popola la mappa con le destinazioni universali in modo autonomo e autosufficiente
    /// senza dipendere dallo stato attivo/inattivo del pannello Hangar.
    /// </summary>
    public void EnsurePopulated()
    {
        EnsureWorldRootExists();
        if (_activeOrbits.Count > 0) return;

        int pIdx = PlanetManager.Instance != null ? PlanetManager.Instance.currentPlanetIndex : 0;
        List<SectorTargetSO> allSectorsList = GetUniversalSectorsList();

        PopulateMap(pIdx, _currentTier, allSectorsList);
    }

    /// <summary>
    /// Popola la mappa 3D con il set universale di destinazioni (condiviso tra tutti i pianeti),
    /// applicando il filtro rigoroso per Tier e limitando la navigazione ai soli Tier popolati e sbloccati (>= 80%).
    /// </summary>
    public void PopulateMap(int planetIndex, int tier, List<SectorTargetSO> allSectors)
    {
        EnsureWorldRootExists();
        _currentPlanetIndex = planetIndex;

        ClearOrbits();

        if (allSectors == null || allSectors.Count == 0)
        {
            allSectors = GetUniversalSectorsList();
        }
        else
        {
            _cachedUniversalSectors = new List<SectorTargetSO>(allSectors);
            _cachedUniversalSectors.RemoveAll(s => s == null);
            allSectors = _cachedUniversalSectors;
        }
        if (allSectors == null) allSectors = new List<SectorTargetSO>();

        int effectiveMax = GetEffectiveMaxTiers();

        // Raggruppa tutte le destinazioni universali per Tier (senza filtrare per pianeta e senza generare fallback per Tier non popolati)
        Dictionary<int, List<SectorTargetSO>> sectorsByTier = new Dictionary<int, List<SectorTargetSO>>();
        for (int i = 0; i < allSectors.Count; i++)
        {
            var sector = allSectors[i];
            if (sector == null) continue;
            if (sector.tierDistanceLevel < 1 || sector.tierDistanceLevel > effectiveMax) continue;

            int t = sector.tierDistanceLevel;
            if (!sectorsByTier.ContainsKey(t)) sectorsByTier[t] = new List<SectorTargetSO>();
            sectorsByTier[t].Add(sector);
        }

        // Valida il Tier iniziale richiesto: mantiene il Tier corrente se popolato e sbloccato, altrimenti ripiega sul massimo sbloccato
        var db = GetSectorDatabase();
        int validatedTier = Mathf.Clamp(tier, 1, effectiveMax);
        if (!DroneManager.CanNavigateToTier(allSectors, db, validatedTier, effectiveMax))
        {
            validatedTier = DroneManager.GetHighestUnlockedPopulatedTier(allSectors, db, effectiveMax);
        }
        _currentTier = validatedTier;

        foreach (var kvp in sectorsByTier)
        {
            int t = kvp.Key;
            List<SectorTargetSO> list = kvp.Value;
            if (list == null || list.Count == 0) continue;

            // Ordina per distanza in anni luce crescente
            list.Sort((a, b) => a.distanceLightYears.CompareTo(b.distanceLightYears));

            for (int i = 0; i < list.Count; i++)
            {
                var sector = list[i];
                if (sector == null) continue;

                // Istanzia l'orbita e il puntino celeste dedicato
                GameObject orbitGo = new GameObject($"Orbit_T{t}_{sector.id}");
                if (_worldRoot != null)
                {
                    orbitGo.transform.SetParent(_worldRoot.transform, false);
                }

                var orbitRenderer = orbitGo.AddComponent<HolographicOrbitRenderer>();

                GameObject dotGo = new GameObject($"Dot_{sector.id}");
                dotGo.transform.SetParent(orbitGo.transform, false);
                var dot = dotGo.AddComponent<HolographicCelestialDot>();
                dot.dotSprite = GetPlanetCircleSprite();
                dot.dotScale = destinationDotScale;
                dot.stemHeight = destinationStemHeight;
                dot.stemWidth = destinationStemWidth;
                dot.stemColor = destinationStemColor;
                dot.showIdleNameplate = showIdleNameplates;
                dot.customIconPrefab = destinationIconPrefab;
                dot.customLabelPrefab = destinationLabelPrefab;
                dot.SetCamera(_holoCamera);

                int scans = 0;
                SectorProgressSaveData progress = null;
                if (DroneManager.Instance != null && DroneManager.Instance.sectorDatabase.TryGetValue(sector.id, out progress))
                {
                    if (progress != null) scans = progress.currentScans;
                }

                dot.Setup(sector, progress, scans, t, i, list.Count, _lineMaterial);
                dot.ringRadius = destinationRingRadius;
                dot.ringWidth = destinationRingWidth;
                dot.iconScaleMultiplier = destinationIconScale;
                dot.labelScaleMultiplier = destinationLabelScale;
                orbitRenderer.starDirection = starDirection;
                orbitRenderer.heliocentricArcSpanDegrees = heliocentricArcSpanDegrees;
                orbitRenderer.lineWidth = orbitLineWidth;
                if (useUnifiedOrbitColor)
                {
                    orbitRenderer.baseOrbitColor = orbitColor;
                    orbitRenderer.highlightColor = orbitHighlightColor;
                    orbitRenderer.lockOrbitColor = true;
                }
                // Assegna indice nel gruppo (0, 1, 2) e totale per garantire orbite individuali separate al 100%
                orbitRenderer.Setup(sector, dot, t, i, list.Count, _lineMaterial);
                if (useUnifiedOrbitColor)
                {
                    orbitRenderer.SetOrbitColor(orbitColor, force: true);
                }

                _activeOrbits.Add(orbitRenderer);
                if (!string.IsNullOrEmpty(sector.id))
                {
                    _activeDots[sector.id] = dot;
                }
            }
        }

        // Applica visibilità rigorosa per Tier
        ApplyTierFilter(_currentTier);

        // Imposta distanza focale del Tier
        SnapToTierDistance(_currentTier, immediate: true);

        // Resetta selezione se il corpo precedente non appartiene al nuovo tier
        if (_selectionMarker != null && _selectionMarker.currentTarget != null)
        {
            if (_selectionMarker.currentTarget.sectorData.tierDistanceLevel != _currentTier)
            {
                _selectionMarker.HideImmediate();
            }
        }

        Debug.Log($"[HoloMap3D] Popolamento completato: {_activeOrbits.Count} orbite attive registrate.");
    }

    /// <summary>
    /// Aggiorna lo spessore omogeneo di tutte le linee delle orbite e delle traiettorie delle sonde in volo.
    /// </summary>
    public void SetLineWidth(float w)
    {
        orbitLineWidth = w;
        for (int i = 0; i < _activeOrbits.Count; i++)
        {
            if (_activeOrbits[i] != null) _activeOrbits[i].SetLineWidth(w);
        }
        if (_transferTrajectory != null)
        {
            float effectiveTrajWidth = probeTrajectoryWidth > 0.0001f ? probeTrajectoryWidth : w;
            _transferTrajectory.SetLineWidth(effectiveTrajWidth);
        }
    }

    /// <summary>
    /// Aggiorna l'icona, il colore e la scala delle sonde in volo nella scena 3D.
    /// </summary>
    public void SetProbeVisuals(Sprite sprite, Color? color = null, float? scale = null)
    {
        if (sprite != null) probeSprite = sprite;
        if (color.HasValue) probeColor = color.Value;
        if (scale.HasValue) probeScale = scale.Value;
        if (_transferTrajectory != null)
        {
            _transferTrajectory.SetProbeVisuals(probeSprite, probeColor, probeScale);
        }
    }

    public void ApplyTierFilter(int tier)
    {
        _currentTier = tier;
        for (int i = 0; i < _activeOrbits.Count; i++)
        {
            var orbit = _activeOrbits[i];
            if (orbit == null) continue;

            // Requisito: solo le destinazioni del tier corrente rimangono visibili e cliccabili
            bool isCurrentTier = (orbit.tierLevel == tier);
            orbit.SetTierVisibility(isCurrentTier);
        }

        UpdatePlayerHeliocentricOrbit(tier);
        UpdateAstrometricGrid(tier);
    }

    private void BuildAstrometricGrid()
    {
        if (_worldRoot == null) return;

        if (_astrometricGridRoot != null)
        {
            Destroy(_astrometricGridRoot);
            _astrometricGridRoot = null;
        }
        _astrometricRingLines.Clear();
        _astrometricSpokeLines.Clear();
        _astrometricTickLines.Clear();
        _astrometricRingLabels.Clear();

        _astrometricGridRoot = new GameObject("AstrometricPolarGrid");
        _astrometricGridRoot.transform.SetParent(_worldRoot.transform, false);
        _astrometricGridRoot.transform.localPosition = Vector3.zero;

        int rings = Mathf.Clamp(astrometricRingCount, 2, 6);
        float outerR = Mathf.Max(2f, astrometricOuterRadius);
        _builtAstrometricRingCount = rings;
        _builtAstrometricOuterRadius = outerR;

        Material mat = _lineMaterial != null ? _lineMaterial : hologramAdditiveMaterial;

        // 1. Anelli concentrici di distanza sul piano equatoriale (y = 0)
        const int RING_SEGMENTS = 72;
        for (int i = 0; i < rings; i++)
        {
            float t = (i + 1) / (float)rings;
            float radius = outerR * t;

            GameObject ringGo = new GameObject($"AstrometricRing_{i + 1}");
            ringGo.transform.SetParent(_astrometricGridRoot.transform, false);
            LineRenderer lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.alignment = LineAlignment.View;
            lr.loop = true;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.positionCount = RING_SEGMENTS;
            if (mat != null) lr.sharedMaterial = mat;

            Vector3[] pts = new Vector3[RING_SEGMENTS];
            for (int s = 0; s < RING_SEGMENTS; s++)
            {
                float a = (s / (float)RING_SEGMENTS) * Mathf.PI * 2f;
                pts[s] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            lr.SetPositions(pts);
            _astrometricRingLines.Add(lr);

            // Etichetta di distanza appoggiata lungo l'asse +X leggermente sopra l'anello
            GameObject lblGo = new GameObject($"RingLabel_{i + 1}");
            lblGo.transform.SetParent(_astrometricGridRoot.transform, false);
            lblGo.transform.localPosition = new Vector3(radius + 0.12f, 0.06f, 0f);
            TextMeshPro tmp = lblGo.AddComponent<TextMeshPro>();
            tmp.fontSize = 2.2f;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = new Color(astrometricOuterRingColor.r, astrometricOuterRingColor.g, astrometricOuterRingColor.b, 0.55f);
            tmp.text = "";
            RectTransform rt = tmp.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(3.0f, 0.8f);
            }
            _astrometricRingLabels.Add(tmp);
        }

        // 2. 8 raggi radiali (cardinali + diagonali)
        float innerSpokeR = outerR * 0.14f;
        for (int k = 0; k < 8; k++)
        {
            float rad = (k * 45f) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));

            GameObject spokeGo = new GameObject($"AstrometricSpoke_{k}");
            spokeGo.transform.SetParent(_astrometricGridRoot.transform, false);
            LineRenderer lr = spokeGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.alignment = LineAlignment.View;
            lr.loop = false;
            lr.positionCount = 2;
            if (mat != null) lr.sharedMaterial = mat;
            lr.SetPosition(0, dir * innerSpokeR);
            lr.SetPosition(1, dir * outerR);
            _astrometricSpokeLines.Add(lr);
        }

        // 3. 12 tacche graduate ogni 30° sul bordo esterno
        for (int k = 0; k < 12; k++)
        {
            float deg = k * 30f;
            float rad = deg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
            bool isCardinal = (k % 3 == 0);
            float innerTick = outerR * (isCardinal ? 0.94f : 0.965f);
            float outerTick = outerR * (isCardinal ? 1.05f : 1.025f);

            GameObject tickGo = new GameObject($"AstrometricTick_{deg:0}");
            tickGo.transform.SetParent(_astrometricGridRoot.transform, false);
            LineRenderer lr = tickGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.alignment = LineAlignment.View;
            lr.loop = false;
            lr.positionCount = 2;
            if (mat != null) lr.sharedMaterial = mat;
            lr.SetPosition(0, dir * innerTick);
            lr.SetPosition(1, dir * outerTick);
            _astrometricTickLines.Add(lr);
        }

        UpdateAstrometricGrid(_currentTier);
    }

    private float GetTierRepresentativeMaxLightYears(int tier)
    {
        float maxLy = 0f;
        foreach (var kvp in _activeDots)
        {
            var dot = kvp.Value;
            if (dot == null || dot.sectorData == null) continue;
            if (dot.sectorData.tierDistanceLevel == tier && dot.sectorData.distanceLightYears > maxLy)
            {
                maxLy = dot.sectorData.distanceLightYears;
            }
        }
        if (maxLy > 0.05f) return maxLy;

        switch (tier)
        {
            case 1: return 1.0f;
            case 2: return 4.0f;
            case 3: return 8.0f;
            case 4: return 11.2f;
            case 5: return 35.0f;
            default: return 35.0f * Mathf.Pow(2f, Mathf.Max(0, tier - 5));
        }
    }

    private void UpdateAstrometricGrid(int tier)
    {
        if (_astrometricGridRoot == null) return;

        int desiredRings = Mathf.Clamp(astrometricRingCount, 2, 6);
        float desiredOuter = Mathf.Max(2f, astrometricOuterRadius);
        if (desiredRings != _builtAstrometricRingCount || !Mathf.Approximately(desiredOuter, _builtAstrometricOuterRadius))
        {
            BuildAstrometricGrid();
            return;
        }

        _astrometricGridRoot.SetActive(showAstrometricGrid);
        if (!showAstrometricGrid) return;

        float tierMultiplier = GetTierScaleMultiplier(tier);
        _astrometricGridRoot.transform.localScale = Vector3.one * tierMultiplier;

        float baseW = Mathf.Max(0.002f, astrometricLineWidth) * tierMultiplier;
        int ringCount = _astrometricRingLines.Count;
        float tierMaxLy = GetTierRepresentativeMaxLightYears(tier);

        for (int i = 0; i < ringCount; i++)
        {
            bool isOuter = (i == ringCount - 1);
            LineRenderer lr = _astrometricRingLines[i];
            if (lr != null)
            {
                float w = isOuter ? baseW * 1.3f : baseW;
                lr.startWidth = w;
                lr.endWidth = w;
                Color c = isOuter ? astrometricOuterRingColor : astrometricRingColor;
                lr.startColor = c;
                lr.endColor = c;
            }

            if (i < _astrometricRingLabels.Count && _astrometricRingLabels[i] != null)
            {
                TextMeshPro lbl = _astrometricRingLabels[i];
                lbl.gameObject.SetActive(showAstrometricRingLabels);
                if (showAstrometricRingLabels)
                {
                    float ringFrac = (i + 1) / (float)ringCount;
                    float ringLy = tierMaxLy * ringFrac;
                    lbl.text = ringLy >= 10f ? $"{ringLy:F0} A.L." : $"{ringLy:F1} A.L.";
                    lbl.color = new Color(astrometricOuterRingColor.r, astrometricOuterRingColor.g, astrometricOuterRingColor.b, isOuter ? 0.62f : 0.42f);
                }
            }
        }

        for (int k = 0; k < _astrometricSpokeLines.Count; k++)
        {
            LineRenderer lr = _astrometricSpokeLines[k];
            if (lr == null) continue;
            lr.enabled = showAstrometricSpokes;
            if (!showAstrometricSpokes) continue;
            bool isCardinal = (k % 2 == 0);
            float w = isCardinal ? baseW * 0.95f : baseW * 0.70f;
            lr.startWidth = w;
            lr.endWidth = w;
            Color cStart = astrometricSpokeColor;
            Color cEnd = new Color(cStart.r, cStart.g, cStart.b, cStart.a * 0.45f);
            lr.startColor = cStart;
            lr.endColor = cEnd;
        }

        for (int k = 0; k < _astrometricTickLines.Count; k++)
        {
            LineRenderer lr = _astrometricTickLines[k];
            if (lr == null) continue;
            lr.enabled = showAstrometricDegreeTicks;
            if (!showAstrometricDegreeTicks) continue;
            bool isCardinal = (k % 3 == 0);
            float w = isCardinal ? baseW * 1.25f : baseW * 0.9f;
            lr.startWidth = w;
            lr.endWidth = w;
            Color c = isCardinal ? astrometricOuterRingColor : astrometricRingColor;
            lr.startColor = c;
            lr.endColor = c;
        }

        UpdateAstrometricLabelOrientations();
    }

    private void UpdateAstrometricLabelOrientations()
    {
        if (!showAstrometricGrid || !showAstrometricRingLabels || _holoCamera == null) return;
        Quaternion camRot = _holoCamera.transform.rotation;
        for (int i = 0; i < _astrometricRingLabels.Count; i++)
        {
            if (_astrometricRingLabels[i] != null && _astrometricRingLabels[i].gameObject.activeSelf)
            {
                _astrometricRingLabels[i].transform.rotation = camRot;
            }
        }
    }

    private void UpdatePlayerHeliocentricOrbit(int tier)
    {
        if (_playerHeliocentricOrbitLine == null) return;
        if (!showPlayerHeliocentricOrbit || !HasHeliocentricOrbitInTier(tier))
        {
            _playerHeliocentricOrbitLine.enabled = false;
            return;
        }

        _playerHeliocentricOrbitLine.enabled = true;
        float tierMultiplier = GetTierScaleMultiplier(tier);
        float effectiveLineWidth = orbitLineWidth * tierMultiplier * 1.25f;
        _playerHeliocentricOrbitLine.startWidth = effectiveLineWidth;
        _playerHeliocentricOrbitLine.endWidth = effectiveLineWidth;

        // Aurelia si trova a (0,0,0). La Stella si trova a starDirection * starDistance.
        // L'orbita eliocentrica di Aurelia ha raggio starDistance ed è centrata sulla Stella,
        // passando esattamente per (0,0,0) sotto il pianeta Aurelia.
        Vector3 dir = (starDirection != Vector3.zero ? starDirection.normalized : new Vector3(-0.35f, 0f, 0.936f).normalized);
        float starDistance = 2.45f * (5.5f * tierMultiplier);
        Vector3 starCenter = dir * starDistance;
        float playerOrbitRadius = starDistance;

        const int SEGMENTS = 72;
        _playerHeliocentricOrbitLine.loop = true;
        _playerHeliocentricOrbitLine.positionCount = SEGMENTS;
        Vector3[] points = new Vector3[SEGMENTS];
        for (int k = 0; k < SEGMENTS; k++)
        {
            float a = (k / (float)SEGMENTS) * Mathf.PI * 2f;
            float x = starCenter.x + playerOrbitRadius * Mathf.Cos(a);
            float z = starCenter.z + playerOrbitRadius * Mathf.Sin(a);
            points[k] = new Vector3(x, 0f, z);
        }
        _playerHeliocentricOrbitLine.SetPositions(points);

        Color pColor = useUnifiedOrbitColor ? orbitColor : playerHeliocentricOrbitColor;
        _playerHeliocentricOrbitLine.startColor = pColor;
        _playerHeliocentricOrbitLine.endColor = pColor;
    }

    public float GetTierDistance(int tier)
    {
        if (tierConfigs != null)
        {
            for (int i = 0; i < tierConfigs.Count; i++)
            {
                if (tierConfigs[i] != null && tierConfigs[i].tierNumber == tier && tierConfigs[i].cameraDistance > 0f)
                {
                    return tierConfigs[i].cameraDistance;
                }
            }
        }

        switch (tier)
        {
            case 1: return tier1Distance;
            case 2: return tier2Distance;
            case 3: return tier3Distance;
            case 4: return tier4Distance;
            case 5: return tier5Distance;
            default:
                return tier > 5 ? tier5Distance : tier1Distance;
        }
    }

    public void SnapToTierDistance(int tier, bool immediate = false)
    {
        if (_activeOrbits.Count == 0)
        {
            EnsurePopulated();
        }

        int effectiveMax = GetEffectiveMaxTiers();
        int targetTier = Mathf.Clamp(tier, 1, effectiveMax);

        if (immediate)
        {
            if (!CanNavigateToTier(targetTier))
            {
                targetTier = Mathf.Clamp(GetHighestUnlockedPopulatedTier(), 1, effectiveMax);
            }

            _currentTier = targetTier;
            _pendingTier = targetTier;
            _targetDistance = GetTierDistance(_currentTier);
            _currentDistance = _targetDistance;
            _isTransitioningTier = false;
            _tierSwitchedAtMidpoint = false;
            SetTransitionFadeAlpha(0f);
            StopTierWarpParticles();
            if (_holoCamera != null) _holoCamera.fieldOfView = baseFieldOfView;

            if (_asteroidBelt != null)
            {
                float tierMultiplier = GetTierScaleMultiplier(_currentTier);
                _asteroidBelt.transform.localScale = Vector3.one * tierMultiplier;
            }
            if (_transferTrajectory != null)
            {
                _transferTrajectory.SetLineWidth(orbitLineWidth);
            }

            ApplyTierFilter(_currentTier);
            UpdatePlayerHeliocentricOrbit(_currentTier);
            UpdateTierUI(_currentTier);
            OnTierChanged?.Invoke(_currentTier);
            UpdateCameraTransform();
            return;
        }

        // Controllo rigoroso: il Tier deve essere popolato da destinazioni e sbloccato (>= 80% dei Tier precedenti)
        if (_isTransitioningTier) return;
        if (!CanNavigateToTier(targetTier))
        {
            UpdateTierUI(_currentTier);
            return;
        }

        // Transizione cinematica fluida con curva di accelerazione, dissolvenza al nero e decelerazione
        if (targetTier == _currentTier) return;

        _pendingTier = targetTier;
        _targetDistance = GetTierDistance(_pendingTier);
        _tierStartDistance = _currentDistance;

        float logStart = Mathf.Log(Mathf.Max(0.001f, _tierStartDistance));
        float logTarget = Mathf.Log(Mathf.Max(0.001f, _targetDistance));
        if (Mathf.Approximately(_tierStartDistance, _targetDistance))
        {
            float halfLogStep = Mathf.Log(3.1622777f); // sqrt(10) per mantenere la sensazione cinematica 10:1 tra Tier 5 e Tier 6..15+
            if (_pendingTier >= _currentTier)
            {
                _transitionLogStartPhase1 = logStart;
                _transitionLogMidPhase1 = logStart + halfLogStep;
                _transitionLogMidPhase2 = logTarget - halfLogStep;
                _transitionLogTargetPhase2 = logTarget;
            }
            else
            {
                _transitionLogStartPhase1 = logStart;
                _transitionLogMidPhase1 = logStart - halfLogStep;
                _transitionLogMidPhase2 = logTarget + halfLogStep;
                _transitionLogTargetPhase2 = logTarget;
            }
        }
        else
        {
            float logMid = (logStart + logTarget) * 0.5f;
            _transitionLogStartPhase1 = logStart;
            _transitionLogMidPhase1 = logMid;
            _transitionLogMidPhase2 = logMid;
            _transitionLogTargetPhase2 = logTarget;
        }

        _tierTransitionTimer = 0f;
        _isTransitioningTier = true;
        _tierSwitchedAtMidpoint = false;
        _tierTransitionZoomingOut = (_pendingTier >= _currentTier);
        if (enableTierWarpParticles)
        {
            PlayTierWarpParticles(_tierTransitionZoomingOut, Mathf.Max(0.1f, tierTransitionDuration));
        }
    }

    private void ClearOrbits()
    {
        if (_selectionMarker != null) _selectionMarker.Hide();
        for (int i = 0; i < _activeOrbits.Count; i++)
        {
            if (_activeOrbits[i] != null) Destroy(_activeOrbits[i].gameObject);
        }
        _activeOrbits.Clear();
        _activeDots.Clear();
        _astrometricGridRoot = null;
        _astrometricRingLines.Clear();
        _astrometricSpokeLines.Clear();
        _astrometricTickLines.Clear();
        _astrometricRingLabels.Clear();
        _builtAstrometricRingCount = -1;
        _builtAstrometricOuterRadius = -1f;
    }

    private void Update()
    {
        if (_worldRoot == null || !_worldRoot.activeSelf || _holoCamera == null || !_holoCamera.enabled) return;

        if (_activeOrbits.Count == 0)
        {
            EnsurePopulated();
        }

        HandleCameraMovement();
        HandleTouchAndMouseInput();
        UpdateTierFeedback();
        UpdateFlights();
        if (_isFullscreen && !_isReturningToPlanet && !_isEnteringMap)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ReturnToPlanet();
            }
            else if (!_isTransitioningTier && (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)))
            {
                PrevTier();
            }
            else if (!_isTransitioningTier && (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)))
            {
                NextTier();
            }

            _probeDockUpdateTimer += Time.unscaledDeltaTime;
            if (_probeDockUpdateTimer >= 0.25f)
            {
                _probeDockUpdateTimer = 0f;
                UpdateFullscreenProbeDock();
            }
        }
    }

    private void HandleCameraMovement()
    {
        if (_isReturningToPlanet || _isEnteringMap) return;
        // 1. Transizione fluida distanza Tier: curva cinematica a due fasi con dissolvenza al nero a metà percorso
        // Sequenza: camera parte lenta -> accelera al massimo -> sfuma al nero -> cambio tier al buio -> sfuma dal nero -> decelera dolce fino allo stop
        if (_isTransitioningTier)
        {
            _tierTransitionTimer += Time.unscaledDeltaTime;
            float totalDuration = Mathf.Max(0.1f, tierTransitionDuration);
            float halfDuration = totalDuration * 0.5f;

            if (_tierTransitionTimer < halfDuration)
            {
                // === FASE 1: Partenza lenta e accelerazione progressiva verso la velocità massima ===
                float p = Mathf.Clamp01(_tierTransitionTimer / halfDuration);
                // Curva EaseIn cubica: allontanamento/avvicinamento inizialmente lento, poi sempre più rapido
                float ease = p * p * p;
                _currentDistance = Mathf.Exp(Mathf.Lerp(_transitionLogStartPhase1, _transitionLogMidPhase1, ease));

                // Dissolvenza verso il nero: inizia nella seconda metà della Fase 1 (quando la camera sta correndo veloce)
                // Da p = 0.4 a 1.0, fadeAlpha va dolcemente da 0.0 a 1.0 (schermo 100% nero al culmine)
                float fadeP = Mathf.Clamp01((p - 0.4f) / 0.6f);
                float fadeAlpha = fadeP * fadeP * (3f - 2f * fadeP); // Smoothstep privo di spigoli
                SetTransitionFadeAlpha(fadeAlpha);
            }
            else
            {
                // === PUNTO MEDIO (Schermo 100% Nero): Scambio istantaneo del Tier invisibile all'utente ===
                if (!_tierSwitchedAtMidpoint)
                {
                    _tierSwitchedAtMidpoint = true;
                    _currentTier = _pendingTier;

                    if (_asteroidBelt != null)
                    {
                        float tierMultiplier = GetTierScaleMultiplier(_currentTier);
                        _asteroidBelt.transform.localScale = Vector3.one * tierMultiplier;
                    }
                    if (_transferTrajectory != null)
                    {
                        _transferTrajectory.SetLineWidth(orbitLineWidth);
                    }

                    ApplyTierFilter(_currentTier);
                    UpdatePlayerHeliocentricOrbit(_currentTier);
                    UpdateTierUI(_currentTier);
                    OnTierChanged?.Invoke(_currentTier);

                    if (_selectionMarker != null)
                    {
                        _selectionMarker.HideImmediate();
                    }
                }

                // === FASE 2: Camera veloce che decelera progressivamente fino a fermarsi dolce alla distanza target ===
                float p = Mathf.Clamp01((_tierTransitionTimer - halfDuration) / halfDuration);
                // Curva EaseOut cubica: parte a velocità massima (continuità C1 col picco di Fase 1) e frena morbida
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                _currentDistance = Mathf.Exp(Mathf.Lerp(_transitionLogMidPhase2, _transitionLogTargetPhase2, ease));

                // Dissolvenza dal nero al nuovo Tier: rivela la nuova fascia orbitale mentre la camera frena
                // Da p = 0.0 a 0.6, fadeAlpha scende da 1.0 a 0.0 (visuale completamente nitida prima dello stop)
                float fadeP = Mathf.Clamp01(p / 0.6f);
                float fadeAlpha = 1f - (fadeP * fadeP * (3f - 2f * fadeP)); // Smoothstep
                SetTransitionFadeAlpha(fadeAlpha);

                if (_tierTransitionTimer >= totalDuration)
                {
                    _currentDistance = _targetDistance;
                    _isTransitioningTier = false;
                    SetTransitionFadeAlpha(0f);
                    if (_holoCamera != null) _holoCamera.fieldOfView = baseFieldOfView;

                    if (_pendingFocusSector != null && _pendingFocusSector.tierDistanceLevel == _currentTier)
                    {
                        var toFocus = _pendingFocusSector;
                        _pendingFocusSector = null;
                        ApplySectorFocus(toFocus);
                    }
                }
            }

            if (_isTransitioningTier && enableTierFovPunch && _holoCamera != null && tierTransitionFovDelta > 0.01f)
            {
                float totalP = Mathf.Clamp01(_tierTransitionTimer / totalDuration);
                float fovBell = Mathf.Sin(totalP * Mathf.PI);
                float deltaFov = _tierTransitionZoomingOut
                    ? fovBell * tierTransitionFovDelta
                    : -fovBell * (tierTransitionFovDelta * 0.75f);
                _holoCamera.fieldOfView = Mathf.Clamp(baseFieldOfView + deltaFov, 25f, 95f);
            }
        }

        // 2. Rotazione orizzontale (Yaw) e inclinazione verticale (Pitch ±maxPitchDeviation)
        // Decelerazione inerziale fluida o rotazione automatica verso settore inquadrato
        if (_isPointerDownOnMap)
        {
            _isAutoRotatingYaw = false;
        }

        if (_isAutoRotatingYaw)
        {
            _currentYaw = Mathf.LerpAngle(_currentYaw, _autoTargetYaw, Time.unscaledDeltaTime * 7f);
            _angularVelocityYaw = 0f;
            if (Mathf.Abs(Mathf.DeltaAngle(_currentYaw, _autoTargetYaw)) < 0.4f)
            {
                _currentYaw = _autoTargetYaw;
                _isAutoRotatingYaw = false;
            }
        }
        else
        {
            if (!_isPointerDownOnMap)
            {
                _angularVelocityYaw = Mathf.Lerp(_angularVelocityYaw, idleAutoRotationSpeed, Time.unscaledDeltaTime * rotationDamping);
            }

            _currentYaw += _angularVelocityYaw * Time.unscaledDeltaTime;
        }

        if (enableVerticalPitch)
        {
            float clampedTarget = GetClampedPitch(_targetPitch);
            _currentPitch = Mathf.Lerp(_currentPitch, clampedTarget, Time.unscaledDeltaTime * Mathf.Max(1f, rotationDamping * 2.5f));
        }
        else
        {
            _currentPitch = fixedPitchAngle;
            _targetPitch = fixedPitchAngle;
        }

        UpdateCameraTransform();

        if (HasHeliocentricOrbitInTier(_currentTier))
        {
            _playerOrbitalPeriodSeconds = HolographicOrbitRenderer.GetPlayerBasePeriod(_currentTier);
            float deltaDeg = (360f / Mathf.Max(0.1f, _playerOrbitalPeriodSeconds)) * Time.unscaledDeltaTime;
            _playerHeliocentricAnomalyDeg = (_playerHeliocentricAnomalyDeg + deltaDeg) % 360f;
        }
        UpdateCentralStarVisuals();
    }

    public Vector3 GetPlayerPlanetPosition()
    {
        return _centralPlanetGo != null ? _centralPlanetGo.transform.position : Vector3.zero;
    }

    public float GetPlayerPlanetOrbitalAngleDeg()
    {
        Vector3 dir = (starDirection != Vector3.zero ? starDirection.normalized : new Vector3(-0.35f, 0f, 0.936f).normalized);
        return Mathf.Repeat(Mathf.Atan2(-dir.z, -dir.x) * Mathf.Rad2Deg, 360f);
    }

    public float GetPlayerOrbitalPeriodSeconds()
    {
        return _playerOrbitalPeriodSeconds;
    }

    public HolographicCelestialDot GetCelestialDot(string sectorId)
    {
        if (string.IsNullOrEmpty(sectorId)) return null;
        if (_activeDots.TryGetValue(sectorId, out var dot)) return dot;
        return null;
    }

    private float GetClampedPitch(float pitch)
    {
        float deviation = Mathf.Max(0f, maxPitchDeviation);
        if (deviation <= 0.01f)
        {
            return Mathf.Clamp(fixedPitchAngle, -85f, 85f);
        }

        // Consente alla camera di scendere sotto il piano equatoriale tanto quanto può salire sopra di esso
        // (es. con fixedPitchAngle = 30 e maxPitchDeviation = 30 -> range simmetrico [-60°, +60°]).
        float maxExtent = Mathf.Clamp(Mathf.Abs(fixedPitchAngle) + deviation, 0f, 85f);
        return Mathf.Clamp(pitch, -maxExtent, maxExtent);
    }

    private void UpdateCameraTransform()
    {
        if (_cameraOrbitPivot == null || _holoCamera == null) return;

        // Inclinazione verticale (Pitch ±maxPitchDeviation attorno a fixedPitchAngle)
        // e rotazione orizzontale Yaw fluida
        float activePitch = enableVerticalPitch ? GetClampedPitch(_currentPitch) : fixedPitchAngle;
        _cameraOrbitPivot.rotation = Quaternion.Euler(activePitch, _currentYaw, 0f);

        // Posiziona la telecamera lungo l'asse Z negativo alla distanza corrente (con leggero feedback elastico del pinch/blocco)
        float previewDist = _isTransitioningTier
            ? _currentDistance
            : Mathf.Max(1.0f, _currentDistance * _pinchPreviewDistanceScale * (1f + _tierBounceOffset));
        _holoCamera.transform.localPosition = new Vector3(0f, 0f, -previewDist);
        _holoCamera.transform.localRotation = Quaternion.identity;
        _holoCamera.nearClipPlane = Mathf.Max(0.5f, previewDist * 0.001f);
        _holoCamera.farClipPlane = Mathf.Max(1000000f, previewDist * 20f);

        UpdateGalacticSkyMirrorTransform();
        UpdateCentralPlanetTransform();
        UpdateAstrometricLabelOrientations();
    }

    private void HandleTouchAndMouseInput()
    {
        if (_isReturningToPlanet || _isEnteringMap) return;
        if (_worldRoot == null || !_worldRoot.activeSelf || _holoCamera == null || !_holoCamera.enabled) return;
        if (ArtifactsMenuUI.Instance != null && ArtifactsMenuUI.Instance.IsDetailsPopupOpen) return;

        if (!_isFullscreen && (viewportRawImage == null || !viewportRawImage.gameObject.activeInHierarchy)) return;

        // Se il cursore/tocco e' sopra un elemento UI (es. bottone chiusura o cambio fascia), ignora l'input 3D
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            if (Input.touchCount > 0 && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId)) return;
            if (Input.touchCount == 0 && (Input.GetMouseButtonDown(0) || Input.GetMouseButton(0)) && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;
        }

        // Supporto Touch (Mobile)
        if (Input.touchCount == 1)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase == TouchPhase.Began)
            {
                if (IsScreenPointInsideViewport(touch.position))
                {
                    BeginPointer(touch.position);
                }
            }
            else if (touch.phase == TouchPhase.Moved && _isPointerDownOnMap)
            {
                UpdatePointerDrag(touch.position);
            }
            else if ((touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) && _isPointerDownOnMap)
            {
                EndPointer(touch.position);
            }
            return;
        }

        // Se il tocco/cursore e' stato rilasciato dal pinch, resetta lo stato
        if (Input.touchCount < 2 && _isPinching)
        {
            _isPinching = false;
            _pinchAccumulatedDelta = 0f;
            _pinchTriggeredThisGesture = false;
        }

        // Supporto Pinch 2 dita cumulativo e normalizzato per DPI (1 scatto per gesto)
        if (Input.touchCount == 2)
        {
            Touch t0 = Input.GetTouch(0);
            Touch t1 = Input.GetTouch(1);
            float currDist = Vector2.Distance(t0.position, t1.position);

            if (!_isPinching || t0.phase == TouchPhase.Began || t1.phase == TouchPhase.Began)
            {
                _isPinching = true;
                _pinchLastDistance = currDist;
                _pinchAccumulatedDelta = 0f;
                _pinchTriggeredThisGesture = false;
            }
            else if (t0.phase == TouchPhase.Moved || t1.phase == TouchPhase.Moved)
            {
                float frameDelta = currDist - _pinchLastDistance;
                _pinchLastDistance = currDist;
                _pinchAccumulatedDelta += frameDelta;

                float dpi = (Screen.dpi > 1f) ? Screen.dpi : 160f;
                float tierThreshold = Mathf.Clamp(dpi * 0.42f, 55f, 160f);
                float exitThreshold = tierThreshold * 1.25f;

                if (!_isTransitioningTier && !_pinchTriggeredThisGesture)
                {
                    // Leggera anteprima elastica della distanza durante il gesto prima dello scatto
                    float normalized = Mathf.Clamp(_pinchAccumulatedDelta / tierThreshold, -1f, 1f);
                    _pinchPreviewDistanceScale = 1f - normalized * 0.14f;

                    if (_pinchAccumulatedDelta >= tierThreshold)
                    {
                        if (_currentTier > 1)
                        {
                            _pinchTriggeredThisGesture = true;
                            _pinchPreviewDistanceScale = 1f;
                            PrevTier(); // Pinch out (dita che si allargano) = zoom in
                        }
                        else if (_currentTier == 1 && _pinchAccumulatedDelta >= exitThreshold)
                        {
                            _pinchTriggeredThisGesture = true;
                            _pinchPreviewDistanceScale = 1f;
                            ReturnToPlanet();
                        }
                    }
                    else if (_pinchAccumulatedDelta <= -tierThreshold)
                    {
                        _pinchTriggeredThisGesture = true;
                        _pinchPreviewDistanceScale = 1f;
                        NextTier(); // Pinch in (dita che si avvicinano) = zoom out (mostra feedback se bloccato)
                    }
                }
            }
            else if (t0.phase == TouchPhase.Ended || t0.phase == TouchPhase.Canceled ||
                     t1.phase == TouchPhase.Ended || t1.phase == TouchPhase.Canceled)
            {
                _isPinching = false;
                _pinchAccumulatedDelta = 0f;
                _pinchTriggeredThisGesture = false;
            }

            _isPointerDownOnMap = false;
            return;
        }

        // Supporto Mouse (PC / Editor)
        if (Input.GetMouseButtonDown(0))
        {
            if (IsScreenPointInsideViewport(Input.mousePosition))
            {
                BeginPointer(Input.mousePosition);
            }
        }
        else if (Input.GetMouseButton(0) && _isPointerDownOnMap)
        {
            UpdatePointerDrag(Input.mousePosition);
        }
        else if (Input.GetMouseButtonUp(0) && _isPointerDownOnMap)
        {
            EndPointer(Input.mousePosition);
        }

        // Mouse scroll wheel per test Tier in Editor
        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.1f && !_isTransitioningTier && IsScreenPointInsideViewport(Input.mousePosition))
        {
            if (scroll > 0f)
            {
                PrevTier();
            }
            else if (scroll < 0f)
            {
                NextTier();
            }
        }
    }

    private void TriggerTierBlockedFeedback(int attemptedTier)
    {
        int maxPopulated = GetMaxPopulatedTier();
        if (attemptedTier > maxPopulated)
        {
            _rulerFeedbackMessage = "LIMITE MASSIMO RAGGIUNTO";
        }
        else
        {
            _rulerFeedbackMessage = $"FASCIA {attemptedTier} BLOCCATA";
        }
        _rulerFeedbackTimer = 1.85f;
        _tierBounceOffset = 0.08f;
        _tierBounceVelocity = 0.35f;
        ApplyRulerFeedbackVisuals();
    }

    private void UpdateTierFeedback()
    {
        float dt = Time.unscaledDeltaTime;

        // Ritorno morbido dell'anteprima distanza del pinch quando il gesto non è attivo o dopo lo scatto
        if (!_isPinching || _pinchTriggeredThisGesture || _isTransitioningTier)
        {
            _pinchPreviewDistanceScale = Mathf.Lerp(_pinchPreviewDistanceScale, 1f, dt * 12f);
            if (Mathf.Abs(_pinchPreviewDistanceScale - 1f) < 0.001f)
                _pinchPreviewDistanceScale = 1f;
        }

        // Molla smorzata per il rimbalzo elastico sui Tier bloccati
        if (Mathf.Abs(_tierBounceOffset) > 0.0005f || Mathf.Abs(_tierBounceVelocity) > 0.0005f)
        {
            float stiffness = 180f;
            float damping = 16f;
            float accel = -stiffness * _tierBounceOffset - damping * _tierBounceVelocity;
            _tierBounceVelocity += accel * dt;
            _tierBounceOffset += _tierBounceVelocity * dt;
            if (Mathf.Abs(_tierBounceOffset) < 0.0005f && Mathf.Abs(_tierBounceVelocity) < 0.005f)
            {
                _tierBounceOffset = 0f;
                _tierBounceVelocity = 0f;
            }
        }

        // Timeout del messaggio temporaneo sul righello astrometrico
        if (_rulerFeedbackTimer > 0f)
        {
            _rulerFeedbackTimer -= dt;
            if (_rulerFeedbackTimer <= 0f)
            {
                _rulerFeedbackTimer = 0f;
                _rulerFeedbackMessage = null;
                UpdateTierUI(_currentTier);
            }
            else
            {
                ApplyRulerFeedbackVisuals();
            }
        }
    }

    private void ApplyRulerFeedbackVisuals()
    {
        if (_rulerFeedbackTimer <= 0f || string.IsNullOrEmpty(_rulerFeedbackMessage)) return;

        Color warnColor = new Color(1f, 0.68f, 0.22f, 0.95f);
        float blend = Mathf.Clamp01(_rulerFeedbackTimer / 0.35f);
        if (_rulerSubtitleText != null)
        {
            _rulerSubtitleText.text = _rulerFeedbackMessage;
            _rulerSubtitleText.color = Color.Lerp(_rulerDefaultSubColor, warnColor, blend);
        }
        if (_rulerOutline != null)
        {
            Color warnOutline = new Color(1f, 0.65f, 0.18f, 0.85f);
            _rulerOutline.effectColor = Color.Lerp(_rulerDefaultOutlineColor, warnOutline, blend);
        }
    }

    private bool IsScreenPointInsideViewport(Vector2 screenPos)
    {
        if (_isFullscreen || (_holoCamera != null && _holoCamera.targetTexture == null)) return true;
        if (viewportRawImage == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(viewportRawImage.rectTransform, screenPos, null);
    }

    private void BeginPointer(Vector2 screenPos)
    {
        _isPointerDownOnMap = true;
        _pointerDownPos = screenPos;
        _lastPointerPos = screenPos;
        _pointerDownTime = Time.unscaledTime;
        _hasDraggedSignificantly = false;
    }

    private void UpdatePointerDrag(Vector2 screenPos)
    {
        Vector2 delta = screenPos - _lastPointerPos;
        _lastPointerPos = screenPos;

        if ((screenPos - _pointerDownPos).magnitude > DRAG_THRESHOLD_PIXELS)
        {
            _hasDraggedSignificantly = true;
        }

        if (_hasDraggedSignificantly)
        {
            // Rotazione orizzontale Yaw + inclinazione verticale Pitch entro ±maxPitchDeviation
            _angularVelocityYaw = delta.x * (rotationSensitivity * 40f);
            if (enableVerticalPitch && maxPitchDeviation > 0.01f)
            {
                float vSens = verticalSensitivity > 0f ? verticalSensitivity : rotationSensitivity;
                float pitchDelta = delta.y * vSens;
                _targetPitch = GetClampedPitch(_targetPitch + (invertVertical ? pitchDelta : -pitchDelta));
            }
        }
    }

    private void EndPointer(Vector2 screenPos)
    {
        _isPointerDownOnMap = false;
        float duration = Time.unscaledTime - _pointerDownTime;

        // Se non c'è stato drag significativo ed è stato un tocco breve, è un TAP di selezione
        if (!_hasDraggedSignificantly && duration < 0.35f)
        {
            PerformRaycastSelection(screenPos);
        }
    }

    private void PerformRaycastSelection(Vector2 screenPos)
    {
        if (_holoCamera == null) return;

        Ray ray;
        if (_isFullscreen || _holoCamera.targetTexture == null)
        {
            // Rendering nativo diretto a schermo intero
            ray = _holoCamera.ScreenPointToRay(screenPos);
        }
        else
        {
            // Rendering su RenderTexture / RawImage
            if (viewportRawImage == null) return;
            RectTransform rawRect = viewportRawImage.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rawRect, screenPos, null, out Vector2 localPoint))
                return;

            Rect r = rawRect.rect;
            float u = (localPoint.x - r.xMin) / r.width;
            float v = (localPoint.y - r.yMin) / r.height;
            if (u < 0f || u > 1f || v < 0f || v > 1f) return;

            ray = _holoCamera.ViewportPointToRay(new Vector3(u, v, 0f));
        }

        float maxRayDist = Mathf.Max(200000f, _currentDistance * 4f);
        if (Physics.Raycast(ray, out RaycastHit hit, maxRayDist))
        {
            // 1. Tocco sulla targhetta / etichetta informativa del mirino
            HolographicSelectionMarker marker = hit.collider.GetComponentInParent<HolographicSelectionMarker>();
            if (marker != null && marker.currentTarget != null && marker.currentTarget.sectorData != null)
            {
                HandleConfirmSectorSelection(marker.currentTarget.sectorData);
                return;
            }

            // 2. Tocco sul corpo celeste o sulla sua icona
            HolographicCelestialDot dot = hit.collider.GetComponentInParent<HolographicCelestialDot>();
            if (dot != null && dot.gameObject.activeInHierarchy)
            {
                HandleDotTapped(dot);
                return;
            }
        }

        // Tocco nel vuoto: deseleziona se non si è cliccato un astro
        if (_selectionMarker != null && _selectionMarker.currentTarget != null)
        {
            DeselectCurrent();
        }
    }

    public void HandleDotTapped(HolographicCelestialDot dot)
    {
        if (dot == null) return;

        // Opzione 1 (Consigliata): Apertura diretta del popup dettagli a 1 tocco
        if (directOpenDetailPopup)
        {
            SelectDot(dot);
            HandleConfirmSectorSelection(dot.sectorData);
            return;
        }

        // Modalità a due tocchi (se directOpenDetailPopup è false e l'etichetta 3D è abilitata):
        // 1° Tocco: il cerchietto si colora e compare l'etichetta
        // 2° Tocco: apre il popup dettagli (SectorDetailPopup)
        if (_selectionMarker != null && _selectionMarker.currentTarget == dot && _selectionMarker.IsActiveOrRevealing)
        {
            HandleConfirmSectorSelection(dot.sectorData);
            return;
        }

        SelectDot(dot);
    }

    public void SelectDot(HolographicCelestialDot dot)
    {
        if (dot == null) return;

        if (_selectionMarker != null)
        {
            // Se c'era un astro precedente diverso, disattiva il suo highlight orbitale
            if (_selectionMarker.currentTarget != null && _selectionMarker.currentTarget != dot)
            {
                if (_selectionMarker.currentTarget.parentOrbit != null)
                {
                    _selectionMarker.currentTarget.parentOrbit.SetHighlighted(false);
                }
            }

            _selectionMarker.AttachTo(dot);
        }

        if (dot.parentOrbit != null)
        {
            dot.parentOrbit.SetHighlighted(true);
        }
    }

    public void DeselectCurrent()
    {
        if (_selectionMarker != null)
        {
            if (_selectionMarker.currentTarget != null && _selectionMarker.currentTarget.parentOrbit != null)
            {
                _selectionMarker.currentTarget.parentOrbit.SetHighlighted(false);
            }
            _selectionMarker.HideAnimated();
        }
    }

    public void HandleConfirmSectorSelection(SectorTargetSO sector)
    {
        if (sector == null) return;
        OnSectorSelected?.Invoke(sector);

        // Se nessun listener esterno ha già aperto il popup, apriamo direttamente la finestra dei dettagli
        var popup = FindFirstObjectByType<SectorDetailPopup>(FindObjectsInactive.Include);
        if (popup != null)
        {
            popup.Open(sector);
        }
        else
        {
            GameObject prefab = Resources.Load<GameObject>("Prefabs_UI/SectorDetailPopupPrefab") 
                             ?? Resources.Load<GameObject>("SectorDetailPopupPrefab");
#if UNITY_EDITOR
            if (prefab == null)
            {
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs_UI/SectorDetailPopupPrefab.prefab");
            }
#endif
            if (prefab != null)
            {
                Canvas mainCanvas = FindFirstObjectByType<Canvas>();
                if (mainCanvas != null)
                {
                    GameObject pInst = Instantiate(prefab, mainCanvas.transform, false);
                    popup = pInst.GetComponent<SectorDetailPopup>();
                    if (popup != null) popup.Open(sector);
                }
            }
        }
    }

    public void ApplyTransferTrajectorySettings()
    {
        if (_transferTrajectory == null) return;

        float effectiveWidth = probeTrajectoryWidth > 0.0001f ? probeTrajectoryWidth : orbitLineWidth;
        _transferTrajectory.keepConstantScreenSize = keepProbeConstantScreenSize;
        _transferTrajectory.matchConstantSpeedAcrossPhases = matchConstantProbeSpeed;
        _transferTrajectory.targetOrbitCount = Mathf.Clamp(probeTargetOrbitCount, 1, 5);
        _transferTrajectory.localOrbitBaseRadius = Mathf.Max(0.05f, probeLocalOrbitRadius);
        _transferTrajectory.colonizationSurfaceStayFraction = Mathf.Clamp(colonizationSurfaceStayFraction, 0f, 0.50f);
        _transferTrajectory.trajectoryStartColor = probeTrajectoryStartColor;
        _transferTrajectory.useDestinationColorOnTrajectory = useDestinationColorOnTrajectory;
        _transferTrajectory.trajectoryEndColor = probeTrajectoryEndColor;
        _transferTrajectory.dashCycleLength = Mathf.Max(0.02f, probeTrajectoryDashLength);
        _transferTrajectory.fadeDuration = Mathf.Max(0.05f, probeTrajectoryFadeDuration);
        _transferTrajectory.showShipTrail = showProbeTrail;
        _transferTrajectory.trailPointCount = Mathf.Clamp(probeTrailLength, 6, 48);
        _transferTrajectory.trailWidth = Mathf.Max(0.001f, probeTrailWidth);
        _transferTrajectory.trailTailWidthRatio = Mathf.Clamp01(probeTrailTailWidthRatio);
        _transferTrajectory.trailStartColor = probeTrailStartColor;
        _transferTrajectory.trailEndColor = probeTrailEndColor;

        _transferTrajectory.showProbeIndicator = showProbeIndicator;
        _transferTrajectory.customIconPrefab = destinationIconPrefab;
        _transferTrajectory.probeMarkerIconSprite = probeMarkerIconSprite;
        _transferTrajectory.probeIndicatorRingColor = probeIndicatorRingColor;
        _transferTrajectory.stemHeight = probeStemHeight > 0.05f ? probeStemHeight : destinationStemHeight;
        _transferTrajectory.stemWidth = destinationStemWidth;
        _transferTrajectory.stemColor = probeStemColor.a > 0.05f ? probeStemColor : destinationStemColor;
        _transferTrajectory.ringRadius = destinationRingRadius;
        _transferTrajectory.iconScaleMultiplier = destinationIconScale * probeIndicatorScaleMultiplier;

        _transferTrajectory.SetLineWidth(effectiveWidth);
        _transferTrajectory.SetProbeVisuals(probeSprite, probeColor, probeScale);
        _transferTrajectory.RefreshActiveProbeMarkers();
    }

    private void UpdateFlights()
    {
        if (_transferTrajectory != null)
        {
            if (_cachedDotLookup == null)
            {
                _cachedDotLookup = id =>
                {
                    HolographicCelestialDot dot;
                    _activeDots.TryGetValue(id, out dot);
                    return dot;
                };
            }
            _transferTrajectory.UpdateFlights(_currentTier, _currentPlanetIndex, _cachedDotLookup);
        }
    }

    /// <summary>
    /// Alterna tra modalità compatta all'interno del pannello Hangar e Schermo Intero immersivo.
    /// </summary>
    public void ToggleFullscreen()
    {
        SetFullscreen(!_isFullscreen);
    }

    /// <summary>
    /// Avvia la modalita' Mappa Olografica 3D a schermo intero integrata con la telecamera orbitale.
    /// Il rendering avviene direttamente a schermo intero nativo (targetTexture = null) a massime prestazioni e fedeltà visiva.
    /// </summary>
    public void EnterFullscreenMapMode(bool fadeHUD = false, bool prepareForEntryZoom = false)
    {
        EnsureWorldRootExists();
        EnsurePopulated();

        if (!CanNavigateToTier(_currentTier))
        {
            _currentTier = Mathf.Clamp(GetHighestUnlockedPopulatedTier(), 1, GetEffectiveMaxTiers());
        }

        _isFullscreen = true;
        _isReturningToPlanet = false;
        _isEnteringMap = prepareForEntryZoom;
        _isTransitioningTier = false;
        _currentPitch = fixedPitchAngle;
        _targetPitch = fixedPitchAngle;
        SyncCameraYawFromPlanetCamera();

        if (prepareForEntryZoom)
        {
            _targetDistance = GetTierDistance(_currentTier);
            _currentDistance = Mathf.Min(2.2f, _targetDistance * 0.15f);
            if (_asteroidBelt != null)
            {
                _asteroidBelt.transform.localScale = Vector3.one * GetTierScaleMultiplier(_currentTier);
            }
            ApplyTierFilter(_currentTier);
            UpdatePlayerHeliocentricOrbit(_currentTier);
            UpdateCameraTransform();
        }
        else
        {
            SnapToTierDistance(_currentTier, immediate: true);
        }

        SetCameraActive(true);

        // Chiude eventuali notifiche di arrivo sonde rimaste aperte (ora visibili nel carosello)
        // prima di nascondere l'HUD standard della scena dei pianeti
        if (NotificationManager.Instance != null)
        {
            NotificationManager.Instance.DismissAllNotificationsByCategory(NotificationCategory.ProbeArrival);
        }

        // 1. Sopprime completamente l'HUD standard della scena dei pianeti
        SetStandardSceneUIActive(false);

        // 2. Sincronizza lo specchio galattico prima di disattivare la SkySphere della scena principale
        SyncGalacticSkyFromScene();
        UpdateGalacticSkyMirrorTransform();

        // 3. Rimuove la SkySphere e le stelle di sfondo originali (esclusivamente nella mappa 3D)
        SetSkySphereActive(false);

        // Rendering nativo diretto a schermo intero (depth 15 sovrapposto al 3D del pianeta, targetTexture = null)
        if (_holoCamera != null)
        {
            _holoCamera.targetTexture = null;
            _holoCamera.depth = 15;
            _holoCamera.clearFlags = CameraClearFlags.SolidColor;
            _holoCamera.backgroundColor = Color.black;
            if (Screen.width > 0 && Screen.height > 0)
            {
                _holoCamera.aspect = (float)Screen.width / (float)Screen.height;
            }
        }

        if (RadarCartograficoController.Instance != null)
        {
            RadarCartograficoController.Instance.EnsureHolographic3D();
            RadarCartograficoController.Instance.currentTier = _currentTier;
            RadarCartograficoController.Instance.UpdateTierProgressionAndUI();
        }

        // Attiva o crea la UI dedicata a schermo intero indipendente e sempre visibile in primo piano
        EnsureDedicatedFullscreenUI();
        if (_probeDockUI != null)
        {
            _probeDockUI.SetDockVisible(true);
            _probeDockUI.OnMapOpened(smartExpand: true);
            if (fadeHUD) _probeDockUI.SetAlpha(0f, false);
            else _probeDockUI.SetAlpha(1f, true);
        }
        if (_fullscreenCanvasGo != null)
        {
            _fullscreenCanvasGo.SetActive(true);
            CanvasGroup cg = _fullscreenCanvasGo.GetComponent<CanvasGroup>();
            if (showTierNavigationBar && customTierBarUI != null)
            {
                CanvasGroup customCg = customTierBarUI.GetComponent<CanvasGroup>();
                if (customCg == null) customCg = customTierBarUI.AddComponent<CanvasGroup>();
                if (fadeHUD) customCg.alpha = 0f;
                else customCg.alpha = 1f;
            }
            if (_fullscreenAstrometricRulerGo != null)
            {
                CanvasGroup rulerCg = _fullscreenAstrometricRulerGo.GetComponent<CanvasGroup>();
                if (rulerCg == null) rulerCg = _fullscreenAstrometricRulerGo.AddComponent<CanvasGroup>();
                rulerCg.blocksRaycasts = false;
                rulerCg.interactable = false;
                if (fadeHUD) rulerCg.alpha = 0f;
                else rulerCg.alpha = 1f;
            }
            if (fadeHUD)
            {
                if (cg != null) cg.alpha = 0f;
                FadeFullscreenHUD(1f, 0.28f);
            }
            else
            {
                if (cg != null) cg.alpha = 1f;
            }
        }

        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.NotifyHangarOpened();
        }

        UpdateTierUI(_currentTier);
        UpdateFullscreenProbeDock();
        UpdateCentralPlanetVisuals();
        RefreshFlightsImmediate();
    }

    /// <summary>
    /// Chiude la modalita' Mappa Olografica 3D a schermo intero e disattiva la camera isolata.
    /// </summary>
    public void ExitFullscreenMapMode(bool restoreMainHUD = true)
    {
        _isFullscreen = false;
        _isReturningToPlanet = false;
        _isEnteringMap = false;
        _pendingFocusSector = null;
        _isAutoRotatingYaw = false;

        // 1. Ripristina completamente l'HUD standard della scena dei pianeti
        SetStandardSceneUIActive(true, restoreMainHUD);

        // 2. Ripristina la SkySphere e lo sfondo stellare della scena standard
        SetSkySphereActive(true);

        // Disattiva la UI dedicata a schermo intero
        if (_fullscreenCanvasGo != null)
        {
            _fullscreenCanvasGo.SetActive(false);
        }

        if (_probeDockUI != null)
        {
            _probeDockUI.SetDockVisible(false);
        }

        if (customTierBarUI != null)
        {
            customTierBarUI.SetActive(false);
        }

        if (_fullscreenAstrometricRulerGo != null)
        {
            _fullscreenAstrometricRulerGo.SetActive(false);
        }
        _rulerFeedbackTimer = 0f;
        _rulerFeedbackMessage = null;
        _isPinching = false;
        _pinchAccumulatedDelta = 0f;
        _pinchTriggeredThisGesture = false;
        _pinchPreviewDistanceScale = 1f;
        _tierBounceOffset = 0f;
        _tierBounceVelocity = 0f;

        if (_selectionMarker != null)
        {
            _selectionMarker.HideImmediate();
        }

        // Se era associata a una RenderTexture (modalita' hangar compatta legacy), ripristinala
        if (_holoCamera != null)
        {
            if (viewportRawImage != null && _renderTexture != null)
            {
                _holoCamera.targetTexture = _renderTexture;
                _holoCamera.depth = -1;
            }
            else
            {
                _holoCamera.targetTexture = null;
            }
        }

        SetCameraActive(false);
        SetTransitionFadeAlpha(0f);
    }

    private void OnDisable()
    {
        if (_isApplicationQuitting) return;
        _isEnteringMap = false;
        _isReturningToPlanet = false;
        StopTierWarpParticles();
        if (_holoCamera != null) _holoCamera.fieldOfView = baseFieldOfView;
        SetTransitionFadeAlpha(0f);
    }

    /// <summary>
    /// Applica l'alpha di dissolvenza sia a schermo intero (tramite ScreenFadeOverlay)
    /// sia in modalità finestra (tramite tint nero della viewport RawImage).
    /// </summary>
    public void SetTransitionFadeAlpha(float alpha)
    {
        if (_isApplicationQuitting) return;
        if (_isFullscreen)
        {
            if (ScreenFadeOverlay.Instance != null)
            {
                ScreenFadeOverlay.Instance.SetAlpha(alpha);
            }
        }
        else
        {
            if (viewportRawImage != null)
            {
                viewportRawImage.color = Color.Lerp(Color.white, Color.black, alpha);
            }
        }
    }

    public void RefreshFlightsImmediate()
    {
        UpdateFlights();
    }

    private Coroutine _hudFadeRoutine;

    /// <summary>
    /// Esegue una dissolvenza fluida (Fade) del CanvasGroup dell'HUD della mappa a schermo intero.
    /// </summary>
    public void FadeFullscreenHUD(float targetAlpha, float duration, Action onComplete = null)
    {
        EnsureDedicatedFullscreenUI();
        if (_fullscreenCanvasGo == null)
        {
            onComplete?.Invoke();
            return;
        }

        CanvasGroup cg = _fullscreenCanvasGo.GetComponent<CanvasGroup>();
        if (cg == null) cg = _fullscreenCanvasGo.AddComponent<CanvasGroup>();

        ResolveCustomTierBar();
        if (customTierBarUI != null)
        {
            if (showTierNavigationBar)
            {
                if (targetAlpha > 0.01f)
                {
                    customTierBarUI.SetActive(true);
                    Transform p = customTierBarUI.transform.parent;
                    while (p != null)
                    {
                        if (!p.gameObject.activeSelf) p.gameObject.SetActive(true);
                        p = p.parent;
                    }
                }
                CanvasGroup ccg = customTierBarUI.GetComponent<CanvasGroup>();
                if (ccg == null) ccg = customTierBarUI.AddComponent<CanvasGroup>();
                if (targetAlpha > 0.01f)
                {
                    ccg.blocksRaycasts = true;
                    ccg.interactable = true;
                }
            }
            else
            {
                customTierBarUI.SetActive(false);
            }
        }
        if (_fullscreenAstrometricRulerGo != null)
        {
            CanvasGroup rcg = _fullscreenAstrometricRulerGo.GetComponent<CanvasGroup>();
            if (rcg == null) rcg = _fullscreenAstrometricRulerGo.AddComponent<CanvasGroup>();
            rcg.blocksRaycasts = false;
            rcg.interactable = false;
        }

        if (UIManager.Instance != null && UIManager.Instance.mainHUDGroup != null)
        {
            if (targetAlpha > 0.01f)
            {
                UIManager.Instance.mainHUDGroup.gameObject.SetActive(true);
                UIManager.Instance.mainHUDGroup.blocksRaycasts = true;
                UIManager.Instance.mainHUDGroup.interactable = true;
                if (keepEnergyTapButton && UIManager.Instance.mainEnergyButtonObj != null)
                {
                    UIManager.Instance.mainEnergyButtonObj.SetActive(true);
                    CanvasGroup ecg = UIManager.Instance.mainEnergyButtonObj.GetComponent<CanvasGroup>();
                    if (ecg != null && UIManager.Instance.mainEnergyButtonObj.transform.IsChildOf(UIManager.Instance.mainHUDGroup.transform))
                    {
                        ecg.alpha = 1f;
                    }
                }
            }
        }

        if (_hudFadeRoutine != null) StopCoroutine(_hudFadeRoutine);
        _hudFadeRoutine = StartCoroutine(FadeHUDCoroutine(cg, targetAlpha, duration, onComplete));
    }

    private System.Collections.IEnumerator FadeHUDCoroutine(CanvasGroup cg, float targetAlpha, float duration, Action onComplete)
    {
        float startAlpha = cg != null ? cg.alpha : 0f;
        CanvasGroup mainHUD = (UIManager.Instance != null) ? UIManager.Instance.mainHUDGroup : null;
        float startMainAlpha = mainHUD != null ? mainHUD.alpha : 0f;
        CanvasGroup customCg = (showTierNavigationBar && customTierBarUI != null) ? customTierBarUI.GetComponent<CanvasGroup>() : null;
        float startCustomAlpha = customCg != null ? customCg.alpha : 0f;
        CanvasGroup rulerCg = (_fullscreenAstrometricRulerGo != null && _fullscreenAstrometricRulerGo.transform.parent != (_fullscreenCanvasGo != null ? _fullscreenCanvasGo.transform : null))
            ? _fullscreenAstrometricRulerGo.GetComponent<CanvasGroup>()
            : null;
        float startRulerAlpha = rulerCg != null ? rulerCg.alpha : 0f;
        CanvasGroup dockCg = _probeDockUI != null ? _probeDockUI.GetComponent<CanvasGroup>() : null;
        float startDockAlpha = dockCg != null ? dockCg.alpha : 0f;

        CanvasGroup energyCg = null;
        if (keepEnergyTapButton && UIManager.Instance != null && UIManager.Instance.mainEnergyButtonObj != null)
        {
            if (mainHUD == null || !UIManager.Instance.mainEnergyButtonObj.transform.IsChildOf(mainHUD.transform))
            {
                energyCg = UIManager.Instance.mainEnergyButtonObj.GetComponent<CanvasGroup>();
            }
        }
        float startEnergyAlpha = energyCg != null ? energyCg.alpha : 0f;

        float elapsed = 0f;
        if (targetAlpha <= 0.01f)
        {
            if (cg != null) cg.blocksRaycasts = false;
            if (mainHUD != null) mainHUD.blocksRaycasts = false;
            if (customCg != null) customCg.blocksRaycasts = false;
            if (dockCg != null) dockCg.blocksRaycasts = false;
            if (_probeDockUI != null) _probeDockUI.SetAlpha(startDockAlpha, false);
            if (energyCg != null) energyCg.blocksRaycasts = false;
        }

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (cg != null) cg.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            if (mainHUD != null) mainHUD.alpha = Mathf.Lerp(startMainAlpha, targetAlpha, t);
            if (customCg != null) customCg.alpha = Mathf.Lerp(startCustomAlpha, targetAlpha, t);
            if (rulerCg != null) rulerCg.alpha = Mathf.Lerp(startRulerAlpha, targetAlpha, t);
            if (_probeDockUI != null) _probeDockUI.SetAlpha(Mathf.Lerp(startDockAlpha, targetAlpha, t), false);
            else if (dockCg != null) dockCg.alpha = Mathf.Lerp(startDockAlpha, targetAlpha, t);
            if (energyCg != null) energyCg.alpha = Mathf.Lerp(startEnergyAlpha, targetAlpha, t);
            yield return null;
        }

        if (cg != null) cg.alpha = targetAlpha;
        if (mainHUD != null) mainHUD.alpha = targetAlpha;
        if (customCg != null) customCg.alpha = targetAlpha;
        if (rulerCg != null) rulerCg.alpha = targetAlpha;
        if (_probeDockUI != null) _probeDockUI.SetAlpha(targetAlpha, targetAlpha >= 0.99f);
        else if (dockCg != null) dockCg.alpha = targetAlpha;
        if (energyCg != null) energyCg.alpha = targetAlpha;

        if (targetAlpha >= 0.99f)
        {
            if (cg != null)
            {
                cg.blocksRaycasts = true;
                cg.interactable = true;
            }
            if (mainHUD != null)
            {
                mainHUD.blocksRaycasts = true;
                mainHUD.interactable = true;
            }
            if (customCg != null)
            {
                customCg.blocksRaycasts = true;
                customCg.interactable = true;
            }
            if (dockCg != null)
            {
                dockCg.blocksRaycasts = true;
                dockCg.interactable = true;
            }
            if (energyCg != null)
            {
                energyCg.blocksRaycasts = true;
                energyCg.interactable = true;
            }
        }
        else if (targetAlpha <= 0.01f)
        {
            if (cg != null)
            {
                cg.blocksRaycasts = false;
                cg.interactable = false;
            }
            if (mainHUD != null)
            {
                mainHUD.blocksRaycasts = false;
                mainHUD.interactable = false;
            }
            if (customCg != null)
            {
                customCg.blocksRaycasts = false;
                customCg.interactable = false;
            }
            if (dockCg != null)
            {
                dockCg.blocksRaycasts = false;
                dockCg.interactable = false;
            }
            if (energyCg != null)
            {
                energyCg.blocksRaycasts = false;
                energyCg.interactable = false;
            }
        }

        _hudFadeRoutine = null;
        onComplete?.Invoke();
    }

    private System.Action _onReturnToPlanetComplete;

    /// <summary>
    /// Ritorna alla visuale del pianeta tramite la transizione cinematica con zoom della Mappa 3D e rientro della telecamera.
    /// </summary>
    public void ReturnToPlanet()
    {
        ReturnToPlanet(restoreMainHUD: true, onComplete: null);
    }

    /// <summary>
    /// Ritorna alla visuale del pianeta tramite la transizione cinematica con zoom della Mappa 3D e rientro della telecamera,
    /// invocando il callback al termine dell'animazione.
    /// </summary>
    public void ReturnToPlanet(System.Action onComplete)
    {
        ReturnToPlanet(restoreMainHUD: true, onComplete: onComplete);
    }

    /// <summary>
    /// Ritorna alla visuale del pianeta tramite la transizione cinematica con zoom della Mappa 3D e rientro della telecamera,
    /// supportando la soppressione del ripristino dell'HUD (es. per passaggio diretto alla modalità transito/viaggio) e callback al termine.
    /// </summary>
    public void ReturnToPlanet(bool restoreMainHUD, System.Action onComplete = null)
    {
        if (onComplete != null)
        {
            _onReturnToPlanetComplete += onComplete;
        }

        if (_isReturningToPlanet) return;

        if (PlanetOrbitCamera.Instance != null && (PlanetOrbitCamera.Instance.IsInHoloMapMode || PlanetOrbitCamera.Instance.IsTransitioningHoloMap || _isFullscreen))
        {
            // Avvia la transizione cinematica speculare gestita da PlanetOrbitCamera
            PlanetOrbitCamera.Instance.StartTransitionFromHoloMap(restoreMainHUD: restoreMainHUD, onComplete: () =>
            {
                InvokeReturnToPlanetCallbacks();
            });
        }
        else
        {
            StartCoroutine(FallbackReturnRoutine(restoreMainHUD));
        }
    }

    private void InvokeReturnToPlanetCallbacks()
    {
        var cb = _onReturnToPlanetComplete;
        _onReturnToPlanetComplete = null;
        cb?.Invoke();
    }

    private IEnumerator FallbackReturnRoutine(bool restoreMainHUD = true)
    {
        yield return StartCoroutine(PlayReturnZoomRoutine(0.85f, 0.28f));
        ExitFullscreenMapMode(restoreMainHUD: restoreMainHUD);
        if (ScreenFadeOverlay.Instance != null)
        {
            ScreenFadeOverlay.Instance.FadeFromBlack(0.28f);
        }
        _isReturningToPlanet = false;
        InvokeReturnToPlanetCallbacks();
    }

    /// <summary>
    /// Esegue lo zoom cinematografico della Mappa 3D verso il pianeta madre prima e durante la dissolvenza verso il nero.
    /// Funziona fluidamente da qualsiasi Tier di distanza (Tier 1 .. 5).
    /// </summary>
    public IEnumerator PlayReturnZoomRoutine(float zoomDuration = 0.95f, float fadeToBlackDuration = 0.28f)
    {
        _isReturningToPlanet = true;
        _isTransitioningTier = false;
        SetTransitionFadeAlpha(0f);

        // 1. Sfuma subito l'HUD della mappa 3D per lasciare l'inquadratura libera e pulita
        FadeFullscreenHUD(0f, 0.15f);
        if (_selectionMarker != null)
        {
            _selectionMarker.HideImmediate();
        }

        // 2. Calcola distanza iniziale e bersaglio (tuffo ad altissima velocità verso il pianeta centrale)
        float startDist = Mathf.Max(0.1f, _currentDistance);
        float targetDist = Mathf.Min(2.2f, Mathf.Max(0.5f, startDist * 0.15f));
        if (startDist <= 2.2f)
        {
            targetDist = Mathf.Max(0.5f, startDist * 0.4f);
        }

        float logStart = Mathf.Log(startDist);
        float logTarget = Mathf.Log(targetDist);

        float fadeStartTime = Mathf.Max(0f, zoomDuration - fadeToBlackDuration);
        bool fadeStarted = false;

        float elapsed = 0f;
        while (elapsed < zoomDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / zoomDuration);

            // Curva EaseIn cubica/esponenziale: inizio morbido e accelerazione sempre più rapida verso il pianeta
            float ease = Mathf.Pow(t, 2.4f);

            _currentDistance = Mathf.Exp(Mathf.Lerp(logStart, logTarget, ease));
            UpdateCameraTransform();

            // Quando la telecamera è lanciata a piena velocità verso il pianeta, inizia la dissolvenza verso il nero
            if (!fadeStarted && elapsed >= fadeStartTime)
            {
                fadeStarted = true;
                if (ScreenFadeOverlay.Instance != null)
                {
                    ScreenFadeOverlay.Instance.FadeToBlack(fadeToBlackDuration);
                }
            }

            yield return null;
        }

        _currentDistance = targetDist;
        UpdateCameraTransform();

        // Assicura schermo nero puro al 100% prima del cambio camera
        if (ScreenFadeOverlay.Instance != null)
        {
            ScreenFadeOverlay.Instance.SetAlpha(1f);
        }
    }

    /// <summary>
    /// Esegue lo zoom cinematografico di apertura della Mappa 3D: parte da una distanza ravvicinata al pianeta
    /// e si allontana (la mappa si rimpicciolisce su schermo) prima veloce e poi sempre più lentamente fino
    /// a fermarsi morbida sul punto di osservazione definito dal Tier corrente.
    /// </summary>
    public IEnumerator PlayEntryZoomRoutine(float zoomDuration = 0.95f, float fadeInDuration = 0.45f)
    {
        _isEnteringMap = true;
        _isReturningToPlanet = false;
        _isTransitioningTier = false;
        SetTransitionFadeAlpha(0f);

        // Assicura che l'HUD rimanga invisibile durante l'animazione di apertura
        FadeFullscreenHUD(0f, 0f);
        if (_selectionMarker != null)
        {
            _selectionMarker.HideImmediate();
        }

        float targetDist = GetTierDistance(_currentTier);
        float startDist = Mathf.Min(2.2f, targetDist * 0.15f);

        _currentDistance = startDist;
        _targetDistance = targetDist;
        UpdateCameraTransform();

        float logStart = Mathf.Log(Mathf.Max(0.001f, startDist));
        float logTarget = Mathf.Log(Mathf.Max(0.001f, targetDist));

        // Avvia la dissolvenza DAL nero contestualmente all'apertura dello zoom
        if (ScreenFadeOverlay.Instance != null)
        {
            ScreenFadeOverlay.Instance.FadeFromBlack(fadeInDuration);
        }

        float elapsed = 0f;
        while (elapsed < zoomDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / zoomDuration);

            // Curva cinematica EaseOut: parte a velocità massima e decelera progressivamente fino a fermarsi dolce
            float ease = 1f - Mathf.Pow(1f - t, 2.6f);

            _currentDistance = Mathf.Exp(Mathf.Lerp(logStart, logTarget, ease));
            UpdateCameraTransform();

            yield return null;
        }

        _currentDistance = targetDist;
        UpdateCameraTransform();
        _isEnteringMap = false;
    }

    public void SetFullscreen(bool fullscreen)
    {
        if (fullscreen)
        {
            EnterFullscreenMapMode();
        }
        else
        {
            ExitFullscreenMapMode();

            // Ripristina l'eventuale RawImage nel suo contenitore compatto originale
            if (viewportRawImage != null && _originalParent != null)
            {
                RectTransform rawRect = viewportRawImage.rectTransform;
                rawRect.SetParent(_originalParent, true);
                rawRect.anchorMin = _originalAnchorMin;
                rawRect.anchorMax = _originalAnchorMax;
                rawRect.sizeDelta = _originalSizeDelta;
                rawRect.anchoredPosition = _originalAnchoredPosition;
                UpdateAspectRatioAndRenderTexture(false);
            }
        }
    }

    private readonly List<Canvas> _temporarilyDisabledCanvases = new List<Canvas>();
    private readonly List<GameObject> _temporarilyDisabledUIObjects = new List<GameObject>();
    private bool _isStandardUIHidden = false;

    /// <summary>
    /// Sopprime completamente l'HUD standard della scena dei pianeti (valute, tasti produzione, dock)
    /// quando la mappa 3D olografica e' attiva a schermo intero, e la ripristina all'uscita.
    /// </summary>
    private void SetStandardSceneUIActive(bool active, bool restoreMainHUD = true)
    {
        if (active)
        {
            if (!_isStandardUIHidden) return;
            _isStandardUIHidden = false;

            if (keepMainSceneHUD)
            {
                if (UIManager.Instance != null)
                {
                    if (restoreMainHUD && UIManager.Instance.mainHUDGroup != null)
                    {
                        UIManager.Instance.mainHUDGroup.gameObject.SetActive(true);
                        UIManager.Instance.mainHUDGroup.alpha = 1f;
                        UIManager.Instance.mainHUDGroup.blocksRaycasts = true;
                        UIManager.Instance.mainHUDGroup.interactable = true;
                    }
                    if (keepEnergyTapButton && UIManager.Instance.mainEnergyButtonObj != null)
                    {
                        UIManager.Instance.mainEnergyButtonObj.SetActive(true);
                        CanvasGroup ecg = UIManager.Instance.mainEnergyButtonObj.GetComponent<CanvasGroup>();
                        if (ecg != null)
                        {
                            ecg.alpha = 1f;
                            ecg.blocksRaycasts = true;
                            ecg.interactable = true;
                        }
                    }
                    else if (!keepEnergyTapButton)
                    {
                        UIManager.Instance.SetZenMapHUD(false);
                    }
                }
                return;
            }

            // 1. Ripristina UIManager e MainHUD (se richiesto dal chiamante, altrimenti gestito dalla transizione)
            if (UIManager.Instance != null)
            {
                if (restoreMainHUD && UIManager.Instance.mainHUDGroup != null)
                {
                    UIManager.Instance.mainHUDGroup.gameObject.SetActive(true);
                    UIManager.Instance.mainHUDGroup.alpha = 1f;
                    UIManager.Instance.mainHUDGroup.blocksRaycasts = true;
                    UIManager.Instance.mainHUDGroup.interactable = true;
                }
                UIManager.Instance.SetZenMapHUD(false);
            }

            // 2. Riattiva tutti i Canvas temporaneamente disattivati
            for (int i = 0; i < _temporarilyDisabledCanvases.Count; i++)
            {
                var c = _temporarilyDisabledCanvases[i];
                if (c != null)
                {
                    c.enabled = true;
                }
            }
            _temporarilyDisabledCanvases.Clear();

            // 3. Riattiva eventuali GameObject UI specifici
            for (int i = 0; i < _temporarilyDisabledUIObjects.Count; i++)
            {
                var go = _temporarilyDisabledUIObjects[i];
                if (go != null)
                {
                    go.SetActive(true);
                }
            }
            _temporarilyDisabledUIObjects.Clear();
        }
        else
        {
            if (_isStandardUIHidden) return;
            _isStandardUIHidden = true;

            ResolveCustomTierBar();
            Canvas customBarCanvas = customTierBarUI != null ? customTierBarUI.GetComponentInParent<Canvas>(true) : null;

            if (keepMainSceneHUD)
            {
                // Mantiene intatta l'HUD standard della scena (valute in alto, dock con Hangar/Ricerca in basso).
                if (UIManager.Instance != null)
                {
                    if (!keepEnergyTapButton)
                    {
                        UIManager.Instance.SetZenMapHUD(true);
                    }
                    else
                    {
                        if (UIManager.Instance.mainEnergyButtonObj != null)
                        {
                            UIManager.Instance.mainEnergyButtonObj.SetActive(true);
                            CanvasGroup ecg = UIManager.Instance.mainEnergyButtonObj.GetComponent<CanvasGroup>();
                            if (ecg != null)
                            {
                                ecg.alpha = 1f;
                                ecg.blocksRaycasts = true;
                                ecg.interactable = true;
                            }
                        }
                    }

                    if (UIManager.Instance.mainHUDGroup != null)
                    {
                        UIManager.Instance.mainHUDGroup.gameObject.SetActive(true);
                        UIManager.Instance.mainHUDGroup.alpha = 1f;
                        UIManager.Instance.mainHUDGroup.blocksRaycasts = true;
                        UIManager.Instance.mainHUDGroup.interactable = true;
                    }
                }

                if (showTierNavigationBar && customTierBarUI != null)
                {
                    customTierBarUI.SetActive(true);
                }
                else if (customTierBarUI != null)
                {
                    customTierBarUI.SetActive(false);
                }
                return;
            }

            _temporarilyDisabledCanvases.Clear();
            _temporarilyDisabledUIObjects.Clear();

            // 1. Gestione UIManager.mainHUDGroup
            if (UIManager.Instance != null)
            {
                bool customBarInsideMainHUD = (showTierNavigationBar && customTierBarUI != null && UIManager.Instance.mainHUDGroup != null && customTierBarUI.transform.IsChildOf(UIManager.Instance.mainHUDGroup.transform));
                if (customBarInsideMainHUD)
                {
                    UIManager.Instance.mainHUDGroup.gameObject.SetActive(true);
                    UIManager.Instance.mainHUDGroup.alpha = 1f;
                    UIManager.Instance.mainHUDGroup.blocksRaycasts = true;
                    UIManager.Instance.mainHUDGroup.interactable = true;
                    UIManager.Instance.SetZenMapHUD(true);
                    customTierBarUI.SetActive(true);
                }
                else if (UIManager.Instance.mainHUDGroup != null && UIManager.Instance.mainHUDGroup.gameObject.activeSelf)
                {
                    _temporarilyDisabledUIObjects.Add(UIManager.Instance.mainHUDGroup.gameObject);
                    UIManager.Instance.mainHUDGroup.alpha = 0f;
                    UIManager.Instance.mainHUDGroup.blocksRaycasts = false;
                    UIManager.Instance.mainHUDGroup.interactable = false;
                    UIManager.Instance.mainHUDGroup.gameObject.SetActive(false);
                    UIManager.Instance.SetZenMapHUD(true);
                }
            }

            // 2. Trova tutti i Canvas della scena standard (escludendo la UI della mappa olografica, popup e overlay di fade)
            Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                Canvas c = allCanvases[i];
                if (c == null) continue;

                // Non disattivare il canvas a schermo intero della mappa 3D né la barra custom dell'utente né popup/fade
                if (c.gameObject == _fullscreenCanvasGo) continue;
                if (customBarCanvas != null && c == customBarCanvas) continue;
                if (c.transform.IsChildOf(transform) || (_worldRoot != null && c.transform.IsChildOf(_worldRoot.transform))) continue;
                if (c.GetComponentInParent<SectorDetailPopup>() != null) continue;
                if (c.name.Contains("HoloMap") || c.name.Contains("DestinationHUD")) continue;
                if (c.name.Contains("ScreenFade") || c.GetComponent<ScreenFadeOverlay>() != null || c.GetComponentInParent<ScreenFadeOverlay>() != null) continue;

                // È un canvas della scena standard: disabilitalo temporaneamente
                _temporarilyDisabledCanvases.Add(c);
                c.enabled = false;
            }
        }
    }

    private readonly List<GameObject> _disabledSkyObjects = new List<GameObject>();
    private bool _isSkyHidden = false;

    /// <summary>
    /// Rimuove la SkySphere e le stelle di sfondo esclusivamente nella mappa 3D olografica,
    /// lasciando lo spazio nero profondo e ripristinandoli all'uscita verso la scena dei pianeti.
    /// </summary>
    private void SetSkySphereActive(bool active)
    {
        if (active)
        {
            if (!_isSkyHidden) return;
            _isSkyHidden = false;

            for (int i = 0; i < _disabledSkyObjects.Count; i++)
            {
                var go = _disabledSkyObjects[i];
                if (go != null)
                {
                    go.SetActive(true);
                }
            }
            _disabledSkyObjects.Clear();
        }
        else
        {
            if (_isSkyHidden) return;
            _isSkyHidden = true;

            _disabledSkyObjects.Clear();

            // 1. Trova SkySphere
            GameObject skySphere = GameObject.Find("SkySphere");
            if (skySphere != null && skySphere.activeInHierarchy)
            {
                _disabledSkyObjects.Add(skySphere);
                skySphere.SetActive(false);
            }

            // Cerca eventuali altri oggetti radice legati allo sfondo stellare/celeste
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (activeScene.isLoaded)
            {
                GameObject[] rootObjects = activeScene.GetRootGameObjects();
                for (int i = 0; i < rootObjects.Length; i++)
                {
                    GameObject root = rootObjects[i];
                    if (root == null) continue;
                    string n = root.name.ToLowerInvariant();
                    if (n.Contains("skysphere") || n.Contains("skybox") || n.Contains("spacebackground"))
                    {
                        if (root.activeInHierarchy && !_disabledSkyObjects.Contains(root))
                        {
                            _disabledSkyObjects.Add(root);
                            root.SetActive(false);
                        }
                    }
                }
            }

            // 2. Trova BrightStarsLayerController
            var brightStars = FindObjectsByType<BrightStarsLayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < brightStars.Length; i++)
            {
                if (brightStars[i] != null && brightStars[i].gameObject.activeInHierarchy)
                {
                    if (!_disabledSkyObjects.Contains(brightStars[i].gameObject))
                    {
                        _disabledSkyObjects.Add(brightStars[i].gameObject);
                        brightStars[i].gameObject.SetActive(false);
                    }
                }
            }
        }
    }

    private void HandleSceneLoadedForSky(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (_isApplicationQuitting || _worldRoot == null) return;
        SyncGalacticSkyFromScene();
        UpdateGalacticSkyMirrorTransform();
    }

    private static void DestroyMaterialSafe(ref Material mat)
    {
        if (mat != null)
        {
            if (Application.isPlaying) Destroy(mat);
            else DestroyImmediate(mat);
            mat = null;
        }
    }

    private static void ConfigureMirrorRenderer(MeshRenderer mr)
    {
        if (mr == null) return;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    private void BuildGalacticSkyMirror()
    {
        if (_worldRoot == null) return;

        if (_holoSkyMirrorGo == null)
        {
            _holoSkyMirrorGo = new GameObject("HoloSkySphere_Mirror");
            _holoSkyMirrorGo.transform.SetParent(_worldRoot.transform, false);
            _holoSkyMirrorMeshFilter = _holoSkyMirrorGo.AddComponent<MeshFilter>();
            _holoSkyMirrorRenderer = _holoSkyMirrorGo.AddComponent<MeshRenderer>();
            ConfigureMirrorRenderer(_holoSkyMirrorRenderer);
        }

        if (_holoBrightStarsMirrorGo == null)
        {
            _holoBrightStarsMirrorGo = new GameObject("HoloBrightStars_Mirror");
            _holoBrightStarsMirrorGo.transform.SetParent(_holoSkyMirrorGo.transform, false);
            _holoBrightStarsMirrorMeshFilter = _holoBrightStarsMirrorGo.AddComponent<MeshFilter>();
            _holoBrightStarsMirrorRenderer = _holoBrightStarsMirrorGo.AddComponent<MeshRenderer>();
            ConfigureMirrorRenderer(_holoBrightStarsMirrorRenderer);
        }

        SyncGalacticSkyFromScene();
        UpdateGalacticSkyMirrorTransform();
    }

    private MeshRenderer FindSceneSkySphereRenderer(out Transform skyTransform)
    {
        skyTransform = null;

        for (int i = 0; i < _disabledSkyObjects.Count; i++)
        {
            GameObject go = _disabledSkyObjects[i];
            if (go == null) continue;
            string n = go.name.ToLowerInvariant();
            if (!n.Contains("skysphere") && !n.Contains("skybox") && !n.Contains("spacebackground")) continue;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                skyTransform = go.transform;
                return mr;
            }
        }

        if (SpaceTransitBackgroundController.Instance != null && SpaceTransitBackgroundController.Instance.SkyRenderer != null)
        {
            skyTransform = SpaceTransitBackgroundController.Instance.SkySphereTransform != null
                ? SpaceTransitBackgroundController.Instance.SkySphereTransform
                : SpaceTransitBackgroundController.Instance.SkyRenderer.transform;
            return SpaceTransitBackgroundController.Instance.SkyRenderer;
        }

        GameObject foundGo = GameObject.Find("SkySphere");
        if (foundGo != null)
        {
            MeshRenderer mr = foundGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                skyTransform = foundGo.transform;
                return mr;
            }
        }

        var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (activeScene.isLoaded)
        {
            GameObject[] rootObjects = activeScene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                GameObject root = rootObjects[i];
                if (root == null) continue;
                string n = root.name.ToLowerInvariant();
                if (n.Contains("skysphere") || n.Contains("skybox") || n.Contains("spacebackground"))
                {
                    MeshRenderer mr = root.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        skyTransform = root.transform;
                        return mr;
                    }
                }
            }
        }

        return null;
    }

    private BrightStarsLayerController FindSceneBrightStarsLayer()
    {
        for (int i = 0; i < _disabledSkyObjects.Count; i++)
        {
            if (_disabledSkyObjects[i] == null) continue;
            var bs = _disabledSkyObjects[i].GetComponent<BrightStarsLayerController>();
            if (bs != null) return bs;
        }

        if (BrightStarsLayerController.Instance != null) return BrightStarsLayerController.Instance;
        return FindFirstObjectByType<BrightStarsLayerController>(FindObjectsInactive.Include);
    }

    public void SyncGalacticSkyFromScene()
    {
        if (_holoSkyMirrorGo == null || _holoSkyMirrorMeshFilter == null || _holoSkyMirrorRenderer == null) return;

        // 1. Copia Mesh, Rotazione base e Materiale/Texture dalla SkySphere della scena attiva
        MeshRenderer sourceSkyRenderer = FindSceneSkySphereRenderer(out Transform sourceSkyTransform);
        Mesh sourceMesh = sourceSkyTransform != null ? sourceSkyTransform.GetComponent<MeshFilter>()?.sharedMesh : null;
        if (sourceMesh == null)
        {
            sourceMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        }
        if (sourceMesh != null && _holoSkyMirrorMeshFilter.sharedMesh != sourceMesh)
        {
            _holoSkyMirrorMeshFilter.sharedMesh = sourceMesh;
        }

        if (sourceSkyTransform != null)
        {
            _holoSkyBaseRotation = sourceSkyTransform.rotation;
        }

        Material sourceMat = sourceSkyRenderer != null ? sourceSkyRenderer.sharedMaterial : null;
        if (sourceMat == null)
        {
            sourceMat = fallbackSkySphereMaterial != null ? fallbackSkySphereMaterial : Resources.Load<Material>("Mat_SkySphere");
        }

        if (sourceMat != null && (_holoSkyMaterialInstance == null || _holoSkySourceMaterial != sourceMat))
        {
            DestroyMaterialSafe(ref _holoSkyMaterialInstance);
            _holoSkySourceMaterial = sourceMat;
            _holoSkyMaterialInstance = new Material(sourceMat);
            _holoSkyMaterialInstance.name = "Mat_HoloMap_SkySphere_Runtime";
            _holoSkyMirrorRenderer.sharedMaterial = _holoSkyMaterialInstance;
        }
        else if (_holoSkyMaterialInstance != null && _holoSkyMirrorRenderer.sharedMaterial != _holoSkyMaterialInstance)
        {
            _holoSkyMirrorRenderer.sharedMaterial = _holoSkyMaterialInstance;
        }

        // 2. Copia Mesh e Materiale delle stelle maggiori (BrightStarsLayerController) dalla scena
        if (_holoBrightStarsMirrorGo != null && _holoBrightStarsMirrorMeshFilter != null && _holoBrightStarsMirrorRenderer != null)
        {
            BrightStarsLayerController sourceBrightStars = FindSceneBrightStarsLayer();
            if (sourceBrightStars != null)
            {
                MeshFilter bsFilter = sourceBrightStars.GetComponent<MeshFilter>();
                MeshRenderer bsRenderer = sourceBrightStars.GetComponent<MeshRenderer>();
                Mesh bsMesh = bsFilter != null ? bsFilter.sharedMesh : null;
                Material bsMat = bsRenderer != null ? bsRenderer.sharedMaterial : null;

                if (bsMesh != null)
                {
                    _holoBrightStarsMirrorMeshFilter.sharedMesh = bsMesh;
                }

                if (bsMat != null && (_holoBrightStarsMaterialInstance == null || _holoBrightStarsSourceMaterial != bsMat))
                {
                    DestroyMaterialSafe(ref _holoBrightStarsMaterialInstance);
                    _holoBrightStarsSourceMaterial = bsMat;
                    _holoBrightStarsMaterialInstance = new Material(bsMat);
                    _holoBrightStarsMaterialInstance.name = "Mat_HoloMap_BrightStars_Runtime";
                    _holoBrightStarsMirrorRenderer.sharedMaterial = _holoBrightStarsMaterialInstance;
                }

                if (sourceSkyTransform != null && sourceBrightStars.transform.IsChildOf(sourceSkyTransform))
                {
                    _holoBrightStarsMirrorGo.transform.localPosition = sourceBrightStars.transform.localPosition;
                    _holoBrightStarsMirrorGo.transform.localRotation = sourceBrightStars.transform.localRotation;
                    _holoBrightStarsMirrorGo.transform.localScale = sourceBrightStars.transform.localScale;
                }
                else
                {
                    float skyScaleRef = sourceSkyTransform != null ? Mathf.Max(0.001f, sourceSkyTransform.lossyScale.x) : 2000f;
                    float relScale = sourceBrightStars.transform.lossyScale.x / skyScaleRef;
                    _holoBrightStarsMirrorGo.transform.localPosition = Vector3.zero;
                    _holoBrightStarsMirrorGo.transform.localRotation = Quaternion.Inverse(_holoSkyBaseRotation) * sourceBrightStars.transform.rotation;
                    _holoBrightStarsMirrorGo.transform.localScale = Vector3.one * relScale;
                }
            }
        }

        ApplyGalacticSkyVisualSettings();
    }

    public void ApplyGalacticSkyVisualSettings()
    {
        if (_holoSkyMirrorGo != null)
        {
            bool hasSky = enableGalacticSkyBackground && _holoSkyMaterialInstance != null && _holoSkyMirrorMeshFilter != null && _holoSkyMirrorMeshFilter.sharedMesh != null;
            if (_holoSkyMirrorGo.activeSelf != hasSky)
            {
                _holoSkyMirrorGo.SetActive(hasSky);
            }
        }

        if (_holoSkyMaterialInstance != null)
        {
            if (_holoSkyMaterialInstance.HasProperty("_BaseColor"))
                _holoSkyMaterialInstance.SetColor("_BaseColor", galacticSkyTint);
            if (_holoSkyMaterialInstance.HasProperty("_NebulaColor"))
                _holoSkyMaterialInstance.SetColor("_NebulaColor", Color.white);
            if (_holoSkyMaterialInstance.HasProperty("_Exposure"))
                _holoSkyMaterialInstance.SetFloat("_Exposure", Mathf.Max(0f, galacticSkyExposure));
            if (_holoSkyMaterialInstance.HasProperty("_Contrast"))
                _holoSkyMaterialInstance.SetFloat("_Contrast", Mathf.Max(0.5f, galacticSkyContrast));
            if (_holoSkyMaterialInstance.HasProperty("_NebulaHDRBoost"))
                _holoSkyMaterialInstance.SetFloat("_NebulaHDRBoost", Mathf.Max(0f, galacticSkyNebulaHDRBoost));
            if (_holoSkyMaterialInstance.HasProperty("_VelocityOffset"))
                _holoSkyMaterialInstance.SetVector("_VelocityOffset", Vector4.zero);
            if (_holoSkyMaterialInstance.HasProperty("_TransitStreak"))
                _holoSkyMaterialInstance.SetFloat("_TransitStreak", 0f);
        }

        if (_holoBrightStarsMirrorGo != null)
        {
            bool hasStars = enableGalacticSkyBackground && enableMirroredBrightStars
                && _holoBrightStarsMaterialInstance != null
                && _holoBrightStarsMirrorMeshFilter != null && _holoBrightStarsMirrorMeshFilter.sharedMesh != null;
            if (_holoBrightStarsMirrorGo.activeSelf != hasStars)
            {
                _holoBrightStarsMirrorGo.SetActive(hasStars);
            }
        }

        if (_holoBrightStarsMaterialInstance != null)
        {
            if (_holoBrightStarsMaterialInstance.HasProperty("_GlobalBrightness"))
                _holoBrightStarsMaterialInstance.SetFloat("_GlobalBrightness", Mathf.Max(0f, mirroredBrightStarsBrightness));
            if (_holoBrightStarsMaterialInstance.HasProperty("_Exposure"))
                _holoBrightStarsMaterialInstance.SetFloat("_Exposure", 1.0f);
            if (_holoBrightStarsMaterialInstance.HasProperty("_GlobalTint"))
                _holoBrightStarsMaterialInstance.SetColor("_GlobalTint", galacticSkyTint);
        }
    }

    private void SyncCameraYawFromPlanetCamera()
    {
        if (!syncSkyBackgroundYawOnEnter) return;
        if (PlanetOrbitCamera.Instance == null) return;

        _currentYaw = PlanetOrbitCamera.Instance.CurrentAngleH;
        _angularVelocityYaw = 0f;
        _isAutoRotatingYaw = false;
    }

    private void UpdateGalacticSkyMirrorTransform()
    {
        if (_holoSkyMirrorGo == null || _holoCamera == null || !enableGalacticSkyBackground) return;

        // Centra lo specchio galattico esattamente sulla telecamera della mappa e lo mantiene
        // all'infinito ottico (sempre compreso tra nearClipPlane e farClipPlane per tutti i Tier).
        _holoSkyMirrorGo.transform.position = _holoCamera.transform.position;
        _holoSkyMirrorGo.transform.rotation = _holoSkyBaseRotation;
        float skyScale = Mathf.Max(2000f, _currentDistance * 6f);
        _holoSkyMirrorGo.transform.localScale = Vector3.one * skyScale;
    }

    public static Sprite GetOrCreateSoftDotSprite()
    {
        if (_cachedSoftDotSprite == null)
        {
            Texture2D tex = GetOrCreateSoftDotTexture();
            if (tex != null)
            {
                _cachedSoftDotSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            }
        }
        return _cachedSoftDotSprite;
    }

    private void BuildTierWarpParticles()
    {
        if (_holoCamera == null) return;

        GameObject warpGo = new GameObject("HoloTierWarpParticles");
        warpGo.transform.SetParent(_holoCamera.transform, false);

        _tierWarpParticles = warpGo.AddComponent<ParticleSystem>();
        _tierWarpRenderer = warpGo.GetComponent<ParticleSystemRenderer>();

        Shader dustShader = Shader.Find("Aetheris/CosmicDustParticle");
        if (dustShader == null) dustShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (dustShader == null) dustShader = Shader.Find("Sprites/Default");

        Texture2D dotTex = GetOrCreateSoftDotTexture();
        _tierWarpMaterial = new Material(dustShader);
        _tierWarpMaterial.name = "Mat_HoloTierWarpParticles_Runtime";
        _tierWarpMaterial.color = tierWarpParticleColor;
        if (_tierWarpMaterial.HasProperty("_Color")) _tierWarpMaterial.SetColor("_Color", tierWarpParticleColor);
        if (_tierWarpMaterial.HasProperty("_BaseColor")) _tierWarpMaterial.SetColor("_BaseColor", tierWarpParticleColor);
        _tierWarpMaterial.mainTexture = dotTex;
        if (_tierWarpMaterial.HasProperty("_BaseMap")) _tierWarpMaterial.SetTexture("_BaseMap", dotTex);

        if (_tierWarpMaterial.shader != null && _tierWarpMaterial.shader.name.StartsWith("Universal Render Pipeline/"))
        {
            _tierWarpMaterial.SetFloat("_Surface", 1.0f);
            _tierWarpMaterial.SetFloat("_Blend", 0.0f);
            _tierWarpMaterial.SetOverrideTag("RenderType", "Transparent");
            _tierWarpMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _tierWarpMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _tierWarpMaterial.SetInt("_ZWrite", 0);
            _tierWarpMaterial.renderQueue = (int)RenderQueue.Transparent + 50;
            _tierWarpMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }

        _tierWarpRenderer.sharedMaterial = _tierWarpMaterial;
        _tierWarpRenderer.renderMode = enableTierWarpStretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        _tierWarpRenderer.alignment = ParticleSystemRenderSpace.View;
        _tierWarpRenderer.lengthScale = tierWarpStretchLength;
        _tierWarpRenderer.velocityScale = 0.03f;

        var main = _tierWarpParticles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 200;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.60f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(tierWarpSpeedMin, tierWarpSpeedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = tierWarpParticleColor;

        var emission = _tierWarpParticles.emission;
        emission.enabled = false;
        emission.rateOverTime = 0f;

        var shape = _tierWarpParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.8f, 3.2f, 2.2f);

        var colOverLife = _tierWarpParticles.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.22f),
                new GradientAlphaKey(1f, 0.72f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);
    }

    private void PlayTierWarpParticles(bool zoomingOut, float duration)
    {
        if (_tierWarpParticles == null || !gameObject.activeInHierarchy) return;
        if (_tierWarpRoutine != null)
        {
            StopCoroutine(_tierWarpRoutine);
            _tierWarpRoutine = null;
        }
        _tierWarpRoutine = StartCoroutine(TierWarpRoutine(zoomingOut, duration));
    }

    private IEnumerator TierWarpRoutine(bool zoomingOut, float duration)
    {
        if (_tierWarpParticles == null) yield break;

        var main = _tierWarpParticles.main;
        var shape = _tierWarpParticles.shape;
        var emission = _tierWarpParticles.emission;

        if (_tierWarpMaterial != null)
        {
            _tierWarpMaterial.color = tierWarpParticleColor;
            if (_tierWarpMaterial.HasProperty("_Color")) _tierWarpMaterial.SetColor("_Color", tierWarpParticleColor);
            if (_tierWarpMaterial.HasProperty("_BaseColor")) _tierWarpMaterial.SetColor("_BaseColor", tierWarpParticleColor);
        }

        if (_tierWarpRenderer != null)
        {
            _tierWarpRenderer.renderMode = enableTierWarpStretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            _tierWarpRenderer.lengthScale = tierWarpStretchLength;
            _tierWarpRenderer.velocityScale = 0.03f;
        }

        if (zoomingOut)
        {
            _tierWarpParticles.transform.localPosition = new Vector3(0f, 0f, 1.2f);
            _tierWarpParticles.transform.localRotation = Quaternion.identity;
            shape.scale = new Vector3(1.6f, 2.8f, 2.0f);
        }
        else
        {
            _tierWarpParticles.transform.localPosition = new Vector3(0f, 0f, 4.0f);
            _tierWarpParticles.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            shape.scale = new Vector3(1.8f, 3.2f, 2.5f);
        }

        float activeDuration = Mathf.Max(0.15f, duration);
        main.startLifetime = Mathf.Clamp(activeDuration * 0.60f, 0.22f, 0.70f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(tierWarpSpeedMin, tierWarpSpeedMax);
        main.startColor = tierWarpParticleColor;

        emission.enabled = true;
        emission.rateOverTime = tierWarpEmissionRate;
        _tierWarpParticles.Play();

        float elapsed = 0f;
        while (elapsed < activeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        StopTierWarpParticles();
    }

    private void StopTierWarpParticles()
    {
        if (_tierWarpRoutine != null)
        {
            StopCoroutine(_tierWarpRoutine);
            _tierWarpRoutine = null;
        }

        if (_tierWarpParticles != null)
        {
            var emission = _tierWarpParticles.emission;
            emission.enabled = false;
            emission.rateOverTime = 0f;
            _tierWarpParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void BuildHoloPostProcessingVolume()
    {
        if (_worldRoot == null) return;

        if (_holoPostProcessVolume == null)
        {
            GameObject volGo = new GameObject("HoloMap_PostProcessVolume");
            volGo.transform.SetParent(_worldRoot.transform, false);
            _holoPostProcessVolume = volGo.AddComponent<Volume>();
            _holoPostProcessVolume.isGlobal = true;
            _holoPostProcessVolume.priority = 50f;
        }

        if (_holoVolumeProfile == null)
        {
            _holoVolumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _holoVolumeProfile.name = "HoloMap_VolumeProfile_Runtime";
            _holoBloom = _holoVolumeProfile.Add<Bloom>(true);
            _holoVignette = _holoVolumeProfile.Add<Vignette>(true);
            _holoPostProcessVolume.sharedProfile = _holoVolumeProfile;
        }

        ApplyHoloPostProcessingSettings();
    }

    private void HandleQualityChangedForHoloMap(bool isLowQuality)
    {
        ApplyHoloPostProcessingSettings();
    }

    public void ApplyHoloPostProcessingSettings()
    {
        bool lowQualitySuppress = QualityManager.IsLowQuality &&
            (QualityManager.Instance == null || QualityManager.Instance.disablePostProcessingOnLow);
        bool postEnabled = enableHoloPostProcessing && !lowQualitySuppress;
        bool mapActive = _worldRoot != null && _worldRoot.activeSelf && _holoCamera != null && _holoCamera.enabled;

        if (_holoCamera != null)
        {
            _holoCamera.allowHDR = postEnabled;
            var camData = _holoCamera.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = postEnabled;
            }
        }

        if (_holoPostProcessVolume != null)
        {
            _holoPostProcessVolume.enabled = postEnabled && mapActive;
        }

        if (_holoBloom != null)
        {
            _holoBloom.active = postEnabled && enableSelectiveBloom;
            _holoBloom.threshold.Override(Mathf.Max(0.2f, bloomThreshold));
            _holoBloom.intensity.Override(Mathf.Max(0f, bloomIntensity));
            _holoBloom.scatter.Override(0.65f);
            _holoBloom.clamp.Override(10f);
            _holoBloom.highQualityFiltering.Override(true);
        }

        if (_holoVignette != null)
        {
            _holoVignette.active = postEnabled && enableOpticalVignette && vignetteIntensity > 0.001f;
            _holoVignette.color.Override(Color.black);
            _holoVignette.center.Override(new Vector2(0.5f, 0.5f));
            _holoVignette.intensity.Override(Mathf.Clamp01(vignetteIntensity));
            _holoVignette.smoothness.Override(Mathf.Clamp(vignetteSmoothness, 0.05f, 1f));
            _holoVignette.rounded.Override(true);
        }
    }

    private void EnsureDedicatedFullscreenUI()
    {
        // Se l'utente ha collegato un Canvas della scena esistente
        if (customFullscreenHUDCanvas != null)
        {
            _fullscreenCanvasGo = customFullscreenHUDCanvas;
            _fullscreenCanvas = _fullscreenCanvasGo.GetComponent<Canvas>();
            if (_fullscreenCanvas == null) _fullscreenCanvas = _fullscreenCanvasGo.AddComponent<Canvas>();
            _fullscreenCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _fullscreenCanvas.sortingOrder = 9999;

            var cg = _fullscreenCanvasGo.GetComponent<CanvasGroup>();
            if (cg == null) _fullscreenCanvasGo.AddComponent<CanvasGroup>();

            WireCustomHUD(_fullscreenCanvasGo.transform);
            return;
        }

        if (_fullscreenCanvasGo == null)
        {
            _fullscreenCanvasGo = new GameObject("HoloMap_FullscreenCanvas");
            DontDestroyOnLoad(_fullscreenCanvasGo);

            _fullscreenCanvas = _fullscreenCanvasGo.AddComponent<Canvas>();
            _fullscreenCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _fullscreenCanvas.sortingOrder = 9999; // In primo piano assoluto sopra qualsiasi HUD di gioco

            _fullscreenCanvasScaler = _fullscreenCanvasGo.AddComponent<CanvasScaler>();
            _fullscreenCanvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _fullscreenCanvasScaler.referenceResolution = new Vector2(1080, 1920);
            _fullscreenCanvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _fullscreenCanvasScaler.matchWidthOrHeight = 0.5f;
            if (_fullscreenCanvasGo.GetComponent<ResponsiveCanvasScaler>() == null)
            {
                _fullscreenCanvasGo.AddComponent<ResponsiveCanvasScaler>();
            }

            _fullscreenCanvasGo.AddComponent<GraphicRaycaster>();
            _fullscreenCanvasGo.AddComponent<CanvasGroup>();
        }

        Transform ct = _fullscreenCanvasGo.transform;

        // Se l'utente ha configurato un Prefab personalizzato per l'HUD della mappa 3D nell'Inspector, lo istanzia
        if (customFullscreenHUDPrefab != null)
        {
            Transform existing = ct.Find(customFullscreenHUDPrefab.name);
            if (existing == null)
            {
                var hudObj = Instantiate(customFullscreenHUDPrefab, ct, false);
                hudObj.name = customFullscreenHUDPrefab.name;
                WireCustomHUD(hudObj.transform);
            }
            else
            {
                WireCustomHUD(existing);
            }
            return;
        }

        // 1. GESTIONE BARRA DEI TIER (disabilitata di default: solo gesture + righello astrometrico minimale)
        ResolveCustomTierBar();
        if (showTierNavigationBar)
        {
            if (customTierBarUI != null)
            {
                if (_fullscreenTierBar != null) _fullscreenTierBar.SetActive(false);

                customTierBarUI.SetActive(true);

                // Riattiva l'intera catena gerarchica di genitori fino al Canvas per garantire che sia visibile a schermo
                Transform p = customTierBarUI.transform.parent;
                while (p != null)
                {
                    if (!p.gameObject.activeSelf) p.gameObject.SetActive(true);
                    p = p.parent;
                }

                Canvas parentCanvas = customTierBarUI.GetComponentInParent<Canvas>(true);
                if (parentCanvas != null && !parentCanvas.enabled) parentCanvas.enabled = true;

                CanvasGroup cg = customTierBarUI.GetComponent<CanvasGroup>();
                if (cg == null) cg = customTierBarUI.AddComponent<CanvasGroup>();
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
                cg.interactable = true;

                customTierBarUI.transform.SetAsLastSibling();
                WireCustomTierBar(customTierBarUI);
                UpdateTierUI(_currentTier);
            }
            else
            {
                EnsureFullscreenTierBar(ct);
            }
        }
        else
        {
            if (customTierBarUI != null) customTierBarUI.SetActive(false);
            if (_fullscreenTierBar != null) _fullscreenTierBar.SetActive(false);
        }

        // 2. GESTIONE ALTRI ELEMENTI HUD (Header, Exit Button, Probe Dock, Astrometric Ruler)
        bool isMainHUDActiveInHierarchy = (UIManager.Instance != null && UIManager.Instance.mainHUDGroup != null && UIManager.Instance.mainHUDGroup.gameObject.activeInHierarchy);

        if (keepMainSceneHUD && isMainHUDActiveInHierarchy)
        {
            if (_fullscreenHeaderGo != null) _fullscreenHeaderGo.SetActive(false);
            if (_fullscreenExitButton != null) _fullscreenExitButton.gameObject.SetActive(false);
            if (_fullscreenProbeDock != null) _fullscreenProbeDock.SetActive(false);

            Transform mainOverlayParent = (customProbeDockUI != null && customProbeDockUI.transform.parent != null && customProbeDockUI.gameObject.scene.IsValid())
                ? customProbeDockUI.transform.parent
                : ((customTierBarUI != null && customTierBarUI.transform.parent != null)
                    ? customTierBarUI.transform.parent
                    : ct);

            EnsureFullscreenAstrometricRuler(mainOverlayParent, aboveMainHUD: true);
            EnsureFullscreenProbeDock(mainOverlayParent);

            // Mantieni il righello passivo dietro la dock sonde (così il pannello espanso non viene mai coperto)
            if (_fullscreenAstrometricRulerGo != null && _probeDockUI != null &&
                _fullscreenAstrometricRulerGo.transform.parent == _probeDockUI.transform.parent)
            {
                int dockIdx = _probeDockUI.transform.GetSiblingIndex();
                if (_fullscreenAstrometricRulerGo.transform.GetSiblingIndex() > dockIdx)
                {
                    _fullscreenAstrometricRulerGo.transform.SetSiblingIndex(dockIdx);
                }
            }
            UpdateTierUI(_currentTier);
        }
        else
        {
            EnsureFullscreenExitButton(ct);
            EnsureFullscreenProbeDock(ct);
            EnsureFullscreenAstrometricRuler(ct, aboveMainHUD: false);
            EnsureFullscreenHeader(ct);
            UpdateTierUI(_currentTier);
        }
    }

    /// <summary>
    /// Rileva e collega automaticamente i bottoni e i testi in un Canvas o Prefab personalizzato dell'utente.
    /// </summary>
    private void WireCustomHUD(Transform root)
    {
        if (root == null) return;

        _customTierButtons.Clear();
        _customPrevBtn = null;
        _customNextBtn = null;
        int effectiveMax = GetEffectiveMaxTiers();

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;
            string n = btn.gameObject.name.ToLowerInvariant();

            if (TryParseExplicitTierButtonName(n, effectiveMax, out int parsedTier))
            {
                int capturedTier = parsedTier;
                _customTierButtons[capturedTier] = btn;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => SetTier(capturedTier));
            }
            else if (n.Contains("prev") || n.Contains("left") || n.Contains("indietro") || n.Contains("back"))
            {
                _customPrevBtn = btn;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(PrevTier);
            }
            else if (n.Contains("next") || n.Contains("right") || n.Contains("avanti"))
            {
                _customNextBtn = btn;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(NextTier);
            }
            else if (n.Contains("fleet") || n.Contains("flotta") || n.Contains("drone") || n.Contains("probes"))
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => SetProbeDockExpanded(true));
            }
            else if (n.Contains("planet") || n.Contains("exit") || n.Contains("pianeta") || n.Contains("close") || n.Contains("chiudi") || n.Contains("esci"))
            {
                btn.onClick.RemoveListener(ReturnToPlanet);
                btn.onClick.AddListener(ReturnToPlanet);
            }
        }

        TextMeshProUGUI[] texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TextMeshProUGUI txt = texts[i];
            if (txt == null) continue;
            string n = txt.gameObject.name.ToLowerInvariant();

            if ((n.Contains("fascia") || n.Contains("tier")) && !n.Contains("sub"))
            {
                _tierTitleText = txt;
            }
            else if (n.Contains("sub") || n.Contains("desc"))
            {
                _tierSubtitleText = txt;
            }
            else if (n.Contains("probe") || n.Contains("sonda") || n.Contains("fleet"))
            {
                _probeDockSummaryText = txt;
            }
        }

        UpdateTierUI(_currentTier);
        UpdateFullscreenProbeDock();
    }

    private void UpdateFullscreenHeaderText()
    {
        if (_fullscreenHeaderSubtitleText == null) return;
        string pName = GetCurrentPlanetDisplayName().ToUpperInvariant();
        _fullscreenHeaderSubtitleText.text = $"{pName} // SELEZIONE SETTORI";
    }

    private void EnsureFullscreenHeader(Transform canvasTransform)
    {
        if (_fullscreenHeaderGo != null)
        {
            if (_fullscreenHeaderGo.transform.parent != canvasTransform)
            {
                _fullscreenHeaderGo.transform.SetParent(canvasTransform, false);
            }
            if (_fullscreenHeaderSubtitleText == null)
            {
                Transform sub = _fullscreenHeaderGo.transform.Find("Subtitle");
                if (sub != null) _fullscreenHeaderSubtitleText = sub.GetComponent<TextMeshProUGUI>();
            }
            _fullscreenHeaderGo.SetActive(true);
            UpdateFullscreenHeaderText();
            return;
        }

        _fullscreenHeaderGo = new GameObject("FullscreenHeader", typeof(RectTransform));
        _fullscreenHeaderGo.transform.SetParent(canvasTransform, false);

        RectTransform hRt = _fullscreenHeaderGo.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0f, 1f);
        hRt.anchorMax = new Vector2(0f, 1f);
        hRt.pivot = new Vector2(0f, 1f);
        hRt.anchoredPosition = new Vector2(30f, -55f);
        hRt.sizeDelta = new Vector2(320f, 50f);

        GameObject t1Go = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        t1Go.transform.SetParent(_fullscreenHeaderGo.transform, false);
        RectTransform t1Rt = t1Go.GetComponent<RectTransform>();
        t1Rt.anchorMin = new Vector2(0f, 0.45f);
        t1Rt.anchorMax = new Vector2(1f, 1f);
        t1Rt.offsetMin = Vector2.zero;
        t1Rt.offsetMax = Vector2.zero;

        var t1 = t1Go.GetComponent<TextMeshProUGUI>();
        t1.text = "MAPPA OLOGRAFICA 3D";
        t1.fontSize = 17f;
        t1.fontStyle = FontStyles.Bold;
        t1.color = new Color(0f, 0.95f, 1f, 1f);
        t1.alignment = TextAlignmentOptions.MidlineLeft;

        GameObject t2Go = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        t2Go.transform.SetParent(_fullscreenHeaderGo.transform, false);
        RectTransform t2Rt = t2Go.GetComponent<RectTransform>();
        t2Rt.anchorMin = new Vector2(0f, 0f);
        t2Rt.anchorMax = new Vector2(1f, 0.45f);
        t2Rt.offsetMin = Vector2.zero;
        t2Rt.offsetMax = Vector2.zero;

        _fullscreenHeaderSubtitleText = t2Go.GetComponent<TextMeshProUGUI>();
        _fullscreenHeaderSubtitleText.fontSize = 11.5f;
        _fullscreenHeaderSubtitleText.fontStyle = FontStyles.Normal;
        _fullscreenHeaderSubtitleText.color = new Color(0.6f, 0.85f, 1f, 0.75f);
        _fullscreenHeaderSubtitleText.alignment = TextAlignmentOptions.MidlineLeft;
        UpdateFullscreenHeaderText();
    }

    private void EnsureFullscreenExitButton(Transform canvasTransform)
    {
        if (_fullscreenExitButton != null)
        {
            if (_fullscreenExitButton.transform.parent != canvasTransform)
            {
                _fullscreenExitButton.transform.SetParent(canvasTransform, false);
            }
            _fullscreenExitButton.gameObject.SetActive(true);
            return;
        }

        GameObject exitBtnGo = new GameObject("BTN_ExitFullscreen", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        exitBtnGo.transform.SetParent(canvasTransform, false);

        RectTransform exitRt = exitBtnGo.GetComponent<RectTransform>();
        exitRt.anchorMin = new Vector2(1f, 1f);
        exitRt.anchorMax = new Vector2(1f, 1f);
        exitRt.pivot = new Vector2(1f, 1f);
        exitRt.anchoredPosition = new Vector2(-30f, -55f);
        exitRt.sizeDelta = new Vector2(150f, 46f);

        Image bgImg = exitBtnGo.GetComponent<Image>();
        bgImg.color = new Color(0.04f, 0.14f, 0.28f, 0.95f);

        Outline outline = exitBtnGo.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0.9f, 1f, 0.7f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // Testo di ritorno "< PIANETA"
        GameObject txtGo = new GameObject("Label_Exit", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(exitBtnGo.transform, false);
        RectTransform txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        tmp.text = "< PIANETA";
        tmp.fontSize = 16f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0f, 0.95f, 1f, 1f);

        _fullscreenExitButton = exitBtnGo.GetComponent<Button>();
        _fullscreenExitButton.onClick.RemoveAllListeners();
        _fullscreenExitButton.onClick.AddListener(ReturnToPlanet);
    }

    private void EnsureFullscreenTierBar(Transform canvasTransform)
    {
        bool isMainHUDActive = (UIManager.Instance != null && UIManager.Instance.mainHUDGroup != null && UIManager.Instance.mainHUDGroup.gameObject.activeInHierarchy);
        float yPos = (keepMainSceneHUD && isMainHUDActive) ? tierBarYOffset : 48f;

        if (_fullscreenTierBar != null)
        {
            if (_fullscreenTierBar.transform.parent != canvasTransform)
            {
                _fullscreenTierBar.transform.SetParent(canvasTransform, false);
            }
            RectTransform existingRt = _fullscreenTierBar.GetComponent<RectTransform>();
            if (existingRt != null)
            {
                existingRt.anchoredPosition = new Vector2(0f, yPos);
            }
            _fullscreenTierBar.SetActive(true);

            if (_tierTitleText == null)
            {
                Transform t = _fullscreenTierBar.transform.Find("Label_FS_Tier");
                if (t != null) _tierTitleText = t.GetComponent<TextMeshProUGUI>();
            }
            if (_tierSubtitleText == null)
            {
                Transform s = _fullscreenTierBar.transform.Find("Label_FS_Sub");
                if (s != null) _tierSubtitleText = s.GetComponent<TextMeshProUGUI>();
            }
            if (_fsPrevTierBtn == null)
            {
                Transform pb = _fullscreenTierBar.transform.Find("BTN_FS_PrevTier");
                if (pb != null) _fsPrevTierBtn = pb.GetComponent<Button>();
            }
            if (_fsNextTierBtn == null)
            {
                Transform nb = _fullscreenTierBar.transform.Find("BTN_FS_NextTier");
                if (nb != null) _fsNextTierBtn = nb.GetComponent<Button>();
            }

            UpdateTierUI(_currentTier);
            return;
        }

        _fullscreenTierBar = new GameObject("FullscreenTierBar", typeof(RectTransform), typeof(Image), typeof(Outline));
        _fullscreenTierBar.transform.SetParent(canvasTransform, false);

        RectTransform barRt = _fullscreenTierBar.GetComponent<RectTransform>();
        barRt.anchorMin = new Vector2(0.5f, 0f);
        barRt.anchorMax = new Vector2(0.5f, 0f);
        barRt.pivot = new Vector2(0.5f, 0f);
        barRt.anchoredPosition = new Vector2(0f, yPos);
        barRt.sizeDelta = new Vector2(446f, 58f);

        Image bgImg = _fullscreenTierBar.GetComponent<Image>();
        bgImg.color = new Color(0.03f, 0.12f, 0.22f, 0.94f);

        Outline outline = _fullscreenTierBar.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0.85f, 1f, 0.6f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // Bottone Ritorno Rapido al Pianeta ("◄ PIANETA")
        GameObject planetBtnGo = new GameObject("BTN_FS_ExitToPlanet", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        planetBtnGo.transform.SetParent(_fullscreenTierBar.transform, false);
        RectTransform plRt = planetBtnGo.GetComponent<RectTransform>();
        plRt.anchorMin = new Vector2(0f, 0.5f);
        plRt.anchorMax = new Vector2(0f, 0.5f);
        plRt.pivot = new Vector2(0f, 0.5f);
        plRt.anchoredPosition = new Vector2(8f, 0f);
        plRt.sizeDelta = new Vector2(106f, 44f);

        Image plImg = planetBtnGo.GetComponent<Image>();
        plImg.color = new Color(0.05f, 0.18f, 0.32f, 0.95f);

        Outline plOutline = planetBtnGo.GetComponent<Outline>();
        plOutline.effectColor = new Color(0f, 0.85f, 1f, 0.55f);
        plOutline.effectDistance = new Vector2(1f, -1f);

        GameObject plTxtGo = new GameObject("Txt", typeof(RectTransform), typeof(TextMeshProUGUI));
        plTxtGo.transform.SetParent(planetBtnGo.transform, false);
        RectTransform plTxtRt = plTxtGo.GetComponent<RectTransform>();
        plTxtRt.anchorMin = Vector2.zero;
        plTxtRt.anchorMax = Vector2.one;
        plTxtRt.sizeDelta = Vector2.zero;
        var plTmp = plTxtGo.GetComponent<TextMeshProUGUI>();
        plTmp.text = "◄ PIANETA";
        plTmp.fontSize = 13.5f;
        plTmp.fontStyle = FontStyles.Bold;
        plTmp.alignment = TextAlignmentOptions.Center;
        plTmp.color = new Color(0f, 0.95f, 1f, 1f);

        Button plBtn = planetBtnGo.GetComponent<Button>();
        plBtn.onClick.RemoveAllListeners();
        plBtn.onClick.AddListener(ReturnToPlanet);

        // Bottone Freccia Sinistra (<)
        GameObject prevBtnGo = new GameObject("BTN_FS_PrevTier", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        prevBtnGo.transform.SetParent(_fullscreenTierBar.transform, false);
        RectTransform prevRt = prevBtnGo.GetComponent<RectTransform>();
        prevRt.anchorMin = new Vector2(0f, 0.5f);
        prevRt.anchorMax = new Vector2(0f, 0.5f);
        prevRt.pivot = new Vector2(0f, 0.5f);
        prevRt.anchoredPosition = new Vector2(120f, 0f);
        prevRt.sizeDelta = new Vector2(44f, 44f);

        Image prevImg = prevBtnGo.GetComponent<Image>();
        prevImg.color = new Color(0.06f, 0.22f, 0.38f, 0.95f);

        Outline prevOutline = prevBtnGo.GetComponent<Outline>();
        prevOutline.effectColor = new Color(0f, 0.9f, 1f, 0.5f);
        prevOutline.effectDistance = new Vector2(1f, -1f);

        GameObject prevTxtGo = new GameObject("Txt", typeof(RectTransform), typeof(TextMeshProUGUI));
        prevTxtGo.transform.SetParent(prevBtnGo.transform, false);
        RectTransform pTxtRt = prevTxtGo.GetComponent<RectTransform>();
        pTxtRt.anchorMin = Vector2.zero;
        pTxtRt.anchorMax = Vector2.one;
        pTxtRt.sizeDelta = Vector2.zero;
        var pTmp = prevTxtGo.GetComponent<TextMeshProUGUI>();
        pTmp.text = "<";
        pTmp.fontSize = 24f;
        pTmp.fontStyle = FontStyles.Bold;
        pTmp.alignment = TextAlignmentOptions.Center;
        pTmp.color = Color.cyan;

        Button prevBtn = prevBtnGo.GetComponent<Button>();
        _fsPrevTierBtn = prevBtn;
        prevBtn.onClick.RemoveAllListeners();
        prevBtn.onClick.AddListener(PrevTier);

        // Contenitore Testo Fascia Attuale + Sottotitolo descrittivo
        GameObject labelGo = new GameObject("Label_FS_Tier", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(_fullscreenTierBar.transform, false);
        RectTransform lRt = labelGo.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0f, 0.5f);
        lRt.anchorMax = new Vector2(0f, 0.5f);
        lRt.pivot = new Vector2(0.5f, 0.5f);
        lRt.anchoredPosition = new Vector2(279f, 10f);
        lRt.sizeDelta = new Vector2(214f, 26f);
        _tierTitleText = labelGo.GetComponent<TextMeshProUGUI>();
        _tierTitleText.text = $"FASCIA {_currentTier} / {GetMaxPopulatedTier()}";
        _tierTitleText.fontSize = 16f;
        _tierTitleText.fontStyle = FontStyles.Bold;
        _tierTitleText.alignment = TextAlignmentOptions.Center;
        _tierTitleText.color = Color.white;

        GameObject subGo = new GameObject("Label_FS_Sub", typeof(RectTransform), typeof(TextMeshProUGUI));
        subGo.transform.SetParent(_fullscreenTierBar.transform, false);
        RectTransform sRt = subGo.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 0.5f);
        sRt.anchorMax = new Vector2(0f, 0.5f);
        sRt.pivot = new Vector2(0.5f, 0.5f);
        sRt.anchoredPosition = new Vector2(279f, -12f);
        sRt.sizeDelta = new Vector2(214f, 20f);
        _tierSubtitleText = subGo.GetComponent<TextMeshProUGUI>();
        _tierSubtitleText.fontSize = 11f;
        _tierSubtitleText.fontStyle = FontStyles.Normal;
        _tierSubtitleText.alignment = TextAlignmentOptions.Center;
        _tierSubtitleText.color = new Color(0f, 0.9f, 1f, 0.85f);

        // Bottone Freccia Destra (>)
        GameObject nextBtnGo = new GameObject("BTN_FS_NextTier", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        nextBtnGo.transform.SetParent(_fullscreenTierBar.transform, false);
        RectTransform nextRt = nextBtnGo.GetComponent<RectTransform>();
        nextRt.anchorMin = new Vector2(1f, 0.5f);
        nextRt.anchorMax = new Vector2(1f, 0.5f);
        nextRt.pivot = new Vector2(1f, 0.5f);
        nextRt.anchoredPosition = new Vector2(-8f, 0f);
        nextRt.sizeDelta = new Vector2(44f, 44f);

        Image nextImg = nextBtnGo.GetComponent<Image>();
        nextImg.color = new Color(0.06f, 0.22f, 0.38f, 0.95f);

        Outline nextOutline = nextBtnGo.GetComponent<Outline>();
        nextOutline.effectColor = new Color(0f, 0.9f, 1f, 0.5f);
        nextOutline.effectDistance = new Vector2(1f, -1f);

        GameObject nextTxtGo = new GameObject("Txt", typeof(RectTransform), typeof(TextMeshProUGUI));
        nextTxtGo.transform.SetParent(nextBtnGo.transform, false);
        RectTransform nTxtRt = nextTxtGo.GetComponent<RectTransform>();
        nTxtRt.anchorMin = Vector2.zero;
        nTxtRt.anchorMax = Vector2.one;
        nTxtRt.sizeDelta = Vector2.zero;
        var nTmp = nextTxtGo.GetComponent<TextMeshProUGUI>();
        nTmp.text = ">";
        nTmp.fontSize = 24f;
        nTmp.fontStyle = FontStyles.Bold;
        nTmp.alignment = TextAlignmentOptions.Center;
        nTmp.color = Color.cyan;

        Button nextBtn = nextBtnGo.GetComponent<Button>();
        _fsNextTierBtn = nextBtn;
        nextBtn.onClick.RemoveAllListeners();
        nextBtn.onClick.AddListener(NextTier);

        UpdateTierUI(_currentTier);
    }

    /// <summary>
    /// Trova e aggancia automaticamente la barra di selezione dei Tier personalizzata dell'utente
    /// (TierSelectionBar o TierSelectorBar) all'interno dell'HUD principale.
    /// </summary>
    public void ResolveCustomTierBar()
    {
        if (customTierBarUI != null) return;

        // 1. Cerca per nome esatto nella scena (inclusi disattivi)
        GameObject bar = GameObject.Find("TierSelectionBar");
        if (bar == null) bar = GameObject.Find("TierSelectorBar");

        // 2. Cerca nei figli di UIManager.mainHUDGroup
        if (bar == null && UIManager.Instance != null && UIManager.Instance.mainHUDGroup != null)
        {
            Transform found = UIManager.Instance.mainHUDGroup.transform.Find("TierSelectionBar");
            if (found == null) found = UIManager.Instance.mainHUDGroup.transform.Find("TierSelectorBar");
            if (found == null)
            {
                var allT = UIManager.Instance.mainHUDGroup.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allT.Length; i++)
                {
                    string n = allT[i].gameObject.name.ToLowerInvariant();
                    if (n == "tierselectionbar" || n == "tierselectorbar" || n.Contains("tierselect"))
                    {
                        found = allT[i];
                        break;
                    }
                }
            }
            if (found != null) bar = found.gameObject;
        }

        // 3. Cerca in tutta la scena (anche oggetti inattivi)
        if (bar == null)
        {
            Transform[] allScene = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allScene.Length; i++)
            {
                string n = allScene[i].gameObject.name.ToLowerInvariant();
                if (n == "tierselectionbar" || n == "tierselectorbar" || n.Contains("tierselect"))
                {
                    bar = allScene[i].gameObject;
                    break;
                }
            }
        }

        if (bar != null)
        {
            customTierBarUI = bar;
            Debug.Log($"[HoloMap3D] ResolveCustomTierBar: agganciata con successo '{bar.name}'!");
        }
    }

    /// <summary>
    /// Rileva e collega automaticamente i pulsanti e i testi in un GameObject personalizzato nella Canvas
    /// senza mai alterarne la posizione, l'ancoraggio o le coordinate impostate dall'utente.
    /// </summary>
    private void WireCustomTierBar(GameObject barGo)
    {
        if (barGo == null) return;
        _customTierButtons.Clear();
        _customPrevBtn = null;
        _customNextBtn = null;

        Button[] buttons = barGo.GetComponentsInChildren<Button>(true);
        if (buttons == null || buttons.Length == 0) return;

        // 1. Protezione anti-conflitto: se uno dei bottoni ha il componente HoloMapToggleButtonUI
        // (es. duplicato da un bottone HUD per riutilizzare la grafica), disabilitalo per evitare
        // che al click invochi accidentalmente ToggleHoloMap() e ritorni al pianeta!
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;
            HoloMapToggleButtonUI toggleUI = btn.GetComponent<HoloMapToggleButtonUI>();
            if (toggleUI != null && toggleUI.enabled)
            {
                toggleUI.enabled = false;
                Debug.Log($"[HoloMap3D] Disabilitato HoloMapToggleButtonUI su '{btn.gameObject.name}' per prevenire chiusure accidentali della mappa.");
            }
        }

        bool anyMatched = false;
        int effectiveMax = GetEffectiveMaxTiers();

        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;
            string n = btn.gameObject.name.ToLowerInvariant();

            // Rilevamento Tier espliciti (supporta dinamicamente 1..maxTiers, es. 1..15+)
            if (TryParseExplicitTierButtonName(n, effectiveMax, out int parsedTier))
            {
                int capturedTier = parsedTier;
                _customTierButtons[capturedTier] = btn;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => SetTier(capturedTier));
                anyMatched = true;
            }
            // Rilevamento Frecce / Scorrimento Tier (Prev / Next)
            // NOTA FONDAMENTALE: "back" e "indietro" in una barra dei tier significano "Tier Precedente", MAI "ReturnToPlanet"!
            else if (n.Contains("prev") || n.Contains("left") || n.Contains("indietro") || n.Contains("back") || n.Contains("sinistra") || n.Contains("meno") || n == "-" || n == "<")
            {
                _customPrevBtn = btn;
                btn.onClick.RemoveListener(PrevTier);
                btn.onClick.AddListener(PrevTier);
                anyMatched = true;
            }
            else if (n.Contains("next") || n.Contains("right") || n.Contains("avanti") || n.Contains("forward") || n.Contains("destra") || n.Contains("piu") || n == "+" || n == ">")
            {
                _customNextBtn = btn;
                btn.onClick.RemoveListener(NextTier);
                btn.onClick.AddListener(NextTier);
                anyMatched = true;
            }
            // Tasto esplicito di uscita / chiusura (SOLO se il nome contiene esplicitamente exit/planet/pianeta/close/chiudi e NON contiene tier/back/indietro)
            else if ((n.Contains("planet") || n.Contains("pianeta") || n.Contains("exit") || n.Contains("esci") || n.Contains("close") || n.Contains("chiudi")) && !n.Contains("tier") && !n.Contains("back") && !n.Contains("indietro"))
            {
                btn.onClick.RemoveListener(ReturnToPlanet);
                btn.onClick.AddListener(ReturnToPlanet);
                anyMatched = true;
            }
        }

        // Se l'utente ha 2 soli pulsanti (es. frecce < e >) ma i loro nomi sono generici (es. "Button", "Button (1)"):
        // Li ordiniamo in base alla posizione orizzontale: il primo a sinistra diventa PrevTier, il secondo a destra diventa NextTier!
        if (!anyMatched && buttons.Length == 2)
        {
            Button leftBtn = buttons[0];
            Button rightBtn = buttons[1];
            if (leftBtn.transform.position.x > rightBtn.transform.position.x)
            {
                leftBtn = buttons[1];
                rightBtn = buttons[0];
            }

            _customPrevBtn = leftBtn;
            leftBtn.onClick.RemoveListener(PrevTier);
            leftBtn.onClick.AddListener(PrevTier);

            _customNextBtn = rightBtn;
            rightBtn.onClick.RemoveListener(NextTier);
            rightBtn.onClick.AddListener(NextTier);

            Debug.Log($"[HoloMap3D] CustomTierBar: rilevati 2 bottoni generici. Assegnato '{leftBtn.gameObject.name}' a PrevTier e '{rightBtn.gameObject.name}' a NextTier.");
        }
        // Se l'utente ha 3+ pulsanti generici (es. [1][2]...[N] fino a maxTiers):
        else if (!anyMatched && buttons.Length >= 3 && buttons.Length <= effectiveMax)
        {
            System.Array.Sort(buttons, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            for (int t = 1; t <= buttons.Length; t++)
            {
                int tierIdx = t;
                Button b = buttons[t - 1];
                _customTierButtons[tierIdx] = b;
                b.onClick.RemoveAllListeners();
                b.onClick.AddListener(() => SetTier(tierIdx));
            }
            Debug.Log($"[HoloMap3D] CustomTierBar: rilevati {buttons.Length} bottoni generici ordinati da sinistra a destra (Tier 1..{buttons.Length}).");
        }

        TextMeshProUGUI[] texts = barGo.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TextMeshProUGUI txt = texts[i];
            if (txt == null) continue;
            string n = txt.gameObject.name.ToLowerInvariant();

            if ((n.Contains("fascia") || n.Contains("tier") || n.Contains("indicator") || n.Contains("level") || n.Contains("title")) && !n.Contains("sub"))
            {
                _tierTitleText = txt;
            }
            else if (n.Contains("sub") || n.Contains("desc"))
            {
                _tierSubtitleText = txt;
            }
        }
        if (_tierTitleText == null && texts.Length > 0)
        {
            _tierTitleText = texts[0];
        }

        UpdateTierUI(_currentTier);
    }

    private static bool TryParseExplicitTierButtonName(string lowerName, int maxAllowedTier, out int tier)
    {
        tier = 0;
        if (string.IsNullOrEmpty(lowerName)) return false;

        if (int.TryParse(lowerName, out int directNum))
        {
            if (directNum >= 1 && directNum <= maxAllowedTier)
            {
                tier = directNum;
                return true;
            }
            return false;
        }

        string[] prefixes = new string[] { "tier", "fascia", "t" };
        for (int p = 0; p < prefixes.Length; p++)
        {
            string prefix = prefixes[p];
            int searchFrom = 0;
            while (searchFrom < lowerName.Length)
            {
                int idx = lowerName.IndexOf(prefix, searchFrom, StringComparison.Ordinal);
                if (idx < 0) break;

                bool validBoundary = prefix != "t" || idx == 0 || !char.IsLetterOrDigit(lowerName[idx - 1]);
                int numStart = idx + prefix.Length;
                if (validBoundary)
                {
                    while (numStart < lowerName.Length && (lowerName[numStart] == '_' || lowerName[numStart] == '-' || lowerName[numStart] == ' '))
                    {
                        numStart++;
                    }
                    int numEnd = numStart;
                    while (numEnd < lowerName.Length && char.IsDigit(lowerName[numEnd]))
                    {
                        numEnd++;
                    }

                    if (numEnd > numStart && int.TryParse(lowerName.Substring(numStart, numEnd - numStart), out int parsed))
                    {
                        if (parsed >= 1 && parsed <= maxAllowedTier)
                        {
                            tier = parsed;
                            return true;
                        }
                    }
                }
                searchFrom = idx + prefix.Length;
            }
        }

        return false;
    }

    private TierVisualConfig GetTierVisualConfig(int tier)
    {
        if (tierConfigs != null)
        {
            for (int i = 0; i < tierConfigs.Count; i++)
            {
                if (tierConfigs[i] != null && tierConfigs[i].tierNumber == tier)
                {
                    return tierConfigs[i];
                }
            }
        }
        return null;
    }

    private void UpdateTierUI(int tier)
    {
        bool canGoPrev = CanNavigateToTier(tier - 1);
        bool canGoNext = CanNavigateToTier(tier + 1);
        int maxPopulatedTier = GetMaxPopulatedTier();

        foreach (var kvp in _customTierButtons)
        {
            int t = kvp.Key;
            Button b = kvp.Value;
            if (b == null) continue;
            bool canSelect = CanNavigateToTier(t);
            b.interactable = canSelect;
            Image img = b.targetGraphic as Image;
            if (img == null) img = b.GetComponent<Image>();
            if (img != null)
            {
                if (t == tier)
                    img.color = new Color(0f, 0.9f, 1f, 1f);
                else if (canSelect)
                    img.color = new Color(0.2f, 0.3f, 0.45f, 0.85f);
                else
                    img.color = new Color(0.15f, 0.18f, 0.24f, 0.45f);
            }
        }

        if (_customPrevBtn != null)
        {
            _customPrevBtn.interactable = canGoPrev;
        }
        if (_customNextBtn != null)
        {
            _customNextBtn.interactable = canGoNext;
        }
        if (_fsPrevTierBtn != null)
        {
            _fsPrevTierBtn.interactable = canGoPrev;
        }
        if (_fsNextTierBtn != null)
        {
            _fsNextTierBtn.interactable = canGoNext;
        }

        if (_tierTitleText != null)
        {
            _tierTitleText.text = $"FASCIA {tier} / {maxPopulatedTier}";
        }

        // Aggiorna l'indicatore minimale a tacche/pallini dei Tier dentro il righello astrometrico
        UpdateRulerTierPips(tier, maxPopulatedTier);

        TierVisualConfig cfg = GetTierVisualConfig(tier);
        string tierShortLabel = $"FASCIA {tier}/{maxPopulatedTier}";
        string descSubtitle;
        if (cfg != null && !string.IsNullOrEmpty(cfg.subtitle))
        {
            descSubtitle = cfg.subtitle;
        }
        else
        {
            switch (tier)
            {
                case 1: descSubtitle = "LIMITE INTERSTELLARE"; break;
                case 2: descSubtitle = "STELLE VICINE"; break;
                case 3: descSubtitle = "BRACCIO LOCALE"; break;
                case 4: descSubtitle = "SPAZIO PROFONDO"; break;
                case 5: descSubtitle = "ANOMALIE STATICHE"; break;
                default: descSubtitle = "SETTORE REMOTO"; break;
            }
        }

        if (_tierSubtitleText != null)
        {
            _tierSubtitleText.text = descSubtitle;
        }

        if (_rulerValueText != null)
        {
            if (cfg != null && !string.IsNullOrEmpty(cfg.rulerValue))
            {
                _rulerValueText.text = cfg.rulerValue;
            }
            else
            {
                switch (tier)
                {
                    case 1: _rulerValueText.text = "|----------- 0.75 A.L. -----------|"; break;
                    case 2: _rulerValueText.text = "|----------- 3.0 A.L. -----------|"; break;
                    case 3: _rulerValueText.text = "|----------- 6.5 A.L. -----------|"; break;
                    case 4: _rulerValueText.text = "|----------- 10.0 A.L. -----------|"; break;
                    case 5: _rulerValueText.text = "|----------- 25.0 A.L. -----------|"; break;
                    default: _rulerValueText.text = $"|---------- FASCIA {tier} (A.L.) ----------|"; break;
                }
            }
        }

        // Se c'è un feedback temporaneo attivo (es. fascia bloccata), non sovrascriverlo con la descrizione base
        if (_rulerSubtitleText != null && _rulerFeedbackTimer <= 0f)
        {
            string rulerDesc = (cfg != null && !string.IsNullOrEmpty(cfg.rulerSubtitle))
                ? cfg.rulerSubtitle
                : descSubtitle;
            _rulerSubtitleText.text = $"{tierShortLabel}  //  {rulerDesc}";
            _rulerSubtitleText.color = _rulerDefaultSubColor;
        }
        if (_rulerOutline != null && _rulerFeedbackTimer <= 0f)
        {
            _rulerOutline.effectColor = _rulerDefaultOutlineColor;
        }
    }

    private void UpdateRulerTierPips(int currentTier, int maxPopulatedTier)
    {
        if (_rulerTierPipsRoot == null) return;

        int pipCount = Mathf.Clamp(maxPopulatedTier, 1, 16);
        if (_builtRulerPipCount != pipCount || _rulerTierPips.Count != pipCount)
        {
            for (int i = _rulerTierPipsRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_rulerTierPipsRoot.GetChild(i).gameObject);
            }
            _rulerTierPips.Clear();
            _builtRulerPipCount = pipCount;

            for (int i = 0; i < pipCount; i++)
            {
                GameObject pipGo = new GameObject($"TierPip_{i + 1}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                pipGo.transform.SetParent(_rulerTierPipsRoot, false);
                Image img = pipGo.GetComponent<Image>();
                img.raycastTarget = false;
                LayoutElement le = pipGo.GetComponent<LayoutElement>();
                le.preferredWidth = 10f;
                le.preferredHeight = 4f;
                le.minWidth = 8f;
                le.minHeight = 3f;
                _rulerTierPips.Add(img);
            }
        }

        for (int i = 0; i < _rulerTierPips.Count; i++)
        {
            Image img = _rulerTierPips[i];
            if (img == null) continue;
            LayoutElement le = img.GetComponent<LayoutElement>();
            int pipTier = i + 1;
            bool isActive = (pipTier == currentTier);
            bool isUnlocked = CanNavigateToTier(pipTier);

            if (isActive)
            {
                img.color = new Color(0.10f, 0.96f, 1.0f, 1.0f);
                if (le != null) { le.preferredWidth = 22f; le.preferredHeight = 4.5f; }
            }
            else if (isUnlocked)
            {
                img.color = new Color(0.25f, 0.80f, 0.95f, 0.50f);
                if (le != null) { le.preferredWidth = 10f; le.preferredHeight = 3.5f; }
            }
            else
            {
                img.color = new Color(0.45f, 0.52f, 0.62f, 0.25f);
                if (le != null) { le.preferredWidth = 8f; le.preferredHeight = 3f; }
            }
        }
    }

    private void EnsureFullscreenAstrometricRuler(Transform canvasTransform, bool aboveMainHUD = false)
    {
        float yPos = aboveMainHUD ? Mathf.Max(195f, tierBarYOffset - 40f) : 168f;

        if (_fullscreenAstrometricRulerGo != null)
        {
            if (_fullscreenAstrometricRulerGo.transform.parent != canvasTransform)
            {
                _fullscreenAstrometricRulerGo.transform.SetParent(canvasTransform, false);
            }
            RectTransform existingRt = _fullscreenAstrometricRulerGo.GetComponent<RectTransform>();
            if (existingRt != null)
            {
                existingRt.anchoredPosition = new Vector2(0f, yPos);
            }
            CanvasGroup existingCg = _fullscreenAstrometricRulerGo.GetComponent<CanvasGroup>();
            if (existingCg == null) existingCg = _fullscreenAstrometricRulerGo.AddComponent<CanvasGroup>();
            existingCg.blocksRaycasts = false;
            existingCg.interactable = false;
            _fullscreenAstrometricRulerGo.SetActive(true);
            return;
        }

        _fullscreenAstrometricRulerGo = new GameObject("FullscreenAstrometricRuler", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Outline));
        _fullscreenAstrometricRulerGo.transform.SetParent(canvasTransform, false);

        CanvasGroup rulerCg = _fullscreenAstrometricRulerGo.GetComponent<CanvasGroup>();
        rulerCg.blocksRaycasts = false;
        rulerCg.interactable = false;

        RectTransform rRt = _fullscreenAstrometricRulerGo.GetComponent<RectTransform>();
        rRt.anchorMin = new Vector2(0.5f, 0f);
        rRt.anchorMax = new Vector2(0.5f, 0f);
        rRt.pivot = new Vector2(0.5f, 0f);
        rRt.anchoredPosition = new Vector2(0f, yPos);
        rRt.sizeDelta = new Vector2(400f, 52f);

        Image bgImg = _fullscreenAstrometricRulerGo.GetComponent<Image>();
        bgImg.color = new Color(0.02f, 0.08f, 0.16f, 0.72f);
        bgImg.raycastTarget = false;

        _rulerOutline = _fullscreenAstrometricRulerGo.GetComponent<Outline>();
        _rulerOutline.effectColor = _rulerDefaultOutlineColor;
        _rulerOutline.effectDistance = new Vector2(1f, -1f);

        TMP_FontAsset sharedFont = null;
        TextMeshProUGUI sampleTmp = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        if (sampleTmp != null && sampleTmp.font != null) sharedFont = sampleTmp.font;

        // Testo del Righello (Scala Metrica Calibrata)
        GameObject valGo = new GameObject("RulerValue", typeof(RectTransform), typeof(TextMeshProUGUI));
        valGo.transform.SetParent(_fullscreenAstrometricRulerGo.transform, false);
        RectTransform vRt = valGo.GetComponent<RectTransform>();
        vRt.anchorMin = new Vector2(0.03f, 0.56f);
        vRt.anchorMax = new Vector2(0.97f, 0.96f);
        vRt.offsetMin = Vector2.zero;
        vRt.offsetMax = Vector2.zero;

        _rulerValueText = valGo.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) _rulerValueText.font = sharedFont;
        _rulerValueText.text = "|----------- 0.75 A.L. -----------|";
        _rulerValueText.fontSize = 11.5f;
        _rulerValueText.fontStyle = FontStyles.Bold;
        _rulerValueText.alignment = TextAlignmentOptions.Center;
        _rulerValueText.color = new Color(0.1f, 0.96f, 1.0f, 1f);
        _rulerValueText.raycastTarget = false;

        // Indicatore minimale a tacche/pallini per i Tier
        GameObject pipsGo = new GameObject("TierPips", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        pipsGo.transform.SetParent(_fullscreenAstrometricRulerGo.transform, false);
        _rulerTierPipsRoot = pipsGo.GetComponent<RectTransform>();
        _rulerTierPipsRoot.anchorMin = new Vector2(0.08f, 0.36f);
        _rulerTierPipsRoot.anchorMax = new Vector2(0.92f, 0.56f);
        _rulerTierPipsRoot.offsetMin = Vector2.zero;
        _rulerTierPipsRoot.offsetMax = Vector2.zero;

        HorizontalLayoutGroup hlg = pipsGo.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // Sottotitolo integrato con indicatore Fascia X/Y e feedback blocchi
        GameObject subGo = new GameObject("RulerSub", typeof(RectTransform), typeof(TextMeshProUGUI));
        subGo.transform.SetParent(_fullscreenAstrometricRulerGo.transform, false);
        RectTransform sRt = subGo.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0.03f, 0.04f);
        sRt.anchorMax = new Vector2(0.97f, 0.36f);
        sRt.offsetMin = Vector2.zero;
        sRt.offsetMax = Vector2.zero;

        _rulerSubtitleText = subGo.GetComponent<TextMeshProUGUI>();
        if (sharedFont != null) _rulerSubtitleText.font = sharedFont;
        _rulerSubtitleText.text = "FASCIA 1/1  //  LIMITE INTERSTELLARE";
        _rulerSubtitleText.fontSize = 9.0f;
        _rulerSubtitleText.fontStyle = FontStyles.Normal;
        _rulerSubtitleText.alignment = TextAlignmentOptions.Center;
        _rulerSubtitleText.color = _rulerDefaultSubColor;
        _rulerSubtitleText.raycastTarget = false;
        _builtRulerPipCount = -1;
    }

    private void EnsureFullscreenProbeDock(Transform canvasTransform)
    {
        if (canvasTransform == null) return;

        if (_fullscreenProbeDock != null)
        {
            _fullscreenProbeDock.SetActive(false);
        }

        if (_probeDockUI == null)
        {
            if (customProbeDockUI != null)
            {
                if (customProbeDockUI.gameObject.scene.IsValid())
                {
                    _probeDockUI = customProbeDockUI;
                }
                else
                {
                    _probeDockUI = Instantiate(customProbeDockUI, canvasTransform, false);
                    _probeDockUI.name = customProbeDockUI.name;
                }
            }
            else
            {
                _probeDockUI = FindFirstObjectByType<HoloProbeDockUI>(FindObjectsInactive.Include);
            }

            if (_probeDockUI == null)
            {
                GameObject dockGo = new GameObject("HoloProbeDockUI", typeof(RectTransform), typeof(CanvasGroup));
                dockGo.transform.SetParent(canvasTransform, false);
                _probeDockUI = dockGo.AddComponent<HoloProbeDockUI>();
            }

            _probeDockUI.Initialize(this);
        }
        else if (!_probeDockUI.UsesCustomLayout && _probeDockUI.transform.parent != canvasTransform)
        {
            _probeDockUI.transform.SetParent(canvasTransform, false);
        }

        if (showTierNavigationBar && !_probeDockUI.UsesCustomLayout && customTierBarUI != null && customTierBarUI.transform.parent == canvasTransform)
        {
            int tierIdx = customTierBarUI.transform.GetSiblingIndex();
            _probeDockUI.transform.SetSiblingIndex(tierIdx);
        }

        _probeDockUI.gameObject.SetActive(true);
        RectTransform anchorRt = showTierNavigationBar
            ? (customTierBarUI != null ? customTierBarUI.GetComponent<RectTransform>() : (_fullscreenTierBar != null ? _fullscreenTierBar.GetComponent<RectTransform>() : null))
            : (_fullscreenAstrometricRulerGo != null ? _fullscreenAstrometricRulerGo.GetComponent<RectTransform>() : null);
        _probeDockUI.UpdateDockPosition(anchorRt);
    }

    private void UpdateFullscreenProbeDock()
    {
        if (_probeDockUI == null || !_probeDockUI.gameObject.activeSelf) return;

        RectTransform anchorRt = showTierNavigationBar
            ? (customTierBarUI != null ? customTierBarUI.GetComponent<RectTransform>() : (_fullscreenTierBar != null ? _fullscreenTierBar.GetComponent<RectTransform>() : null))
            : (_fullscreenAstrometricRulerGo != null ? _fullscreenAstrometricRulerGo.GetComponent<RectTransform>() : null);
        _probeDockUI.UpdateDockPosition(anchorRt);
        _probeDockUI.RefreshData(forceRebuild: false);
    }

    public void SetProbeDockExpanded(bool expanded)
    {
        if (_probeDockUI != null)
        {
            _probeDockUI.gameObject.SetActive(true);
            _probeDockUI.SetExpanded(expanded, rebuildImmediate: true);
        }
    }

    public void RefreshProbeDockImmediate(bool autoExpandOnFlight = false)
    {
        if (_probeDockUI == null) return;
        _probeDockUI.RefreshData(forceRebuild: true);
        if (autoExpandOnFlight && DroneManager.Instance != null && DroneManager.Instance.activeDrones != null && DroneManager.Instance.activeDrones.Count > 0)
        {
            _probeDockUI.SetExpanded(true, rebuildImmediate: false);
        }
    }

    public void FocusOnSector(SectorTargetSO sector)
    {
        if (sector == null) return;
        EnsurePopulated();

        int targetTier = Mathf.Clamp(sector.tierDistanceLevel, 1, GetEffectiveMaxTiers());
        if (_currentTier != targetTier)
        {
            if (CanNavigateToTier(targetTier))
            {
                _pendingFocusSector = sector;
                SetTier(targetTier);
            }
            return;
        }

        _pendingFocusSector = null;
        ApplySectorFocus(sector);
    }

    private void ApplySectorFocus(SectorTargetSO sector)
    {
        if (sector == null) return;
        HolographicCelestialDot dot = GetCelestialDot(sector.id);
        if (dot == null) return;

        Vector3 pivotOrigin = _worldRoot != null ? _worldRoot.transform.position : Vector3.zero;
        Vector3 rel = dot.DotWorldPosition - pivotOrigin;
        rel.y = 0f;
        if (rel.sqrMagnitude > 0.0001f)
        {
            // Posiziona la telecamera sul lato del pianeta target (primo piano, non ostruito dal pianeta centrale)
            _autoTargetYaw = Mathf.Atan2(-rel.x, -rel.z) * Mathf.Rad2Deg;
            _isAutoRotatingYaw = true;
            _angularVelocityYaw = 0f;
        }

        SelectDot(dot);
    }

    /// <summary>
    /// Sincronizza l'aspect ratio della telecamera e le dimensioni della RenderTexture
    /// per garantire che cerchi e orbite non siano MAI deformati o stirati in nessuna risoluzione.
    /// </summary>
    public void UpdateAspectRatioAndRenderTexture(bool fullscreen)
    {
        int targetW, targetH;

        if (fullscreen)
        {
            targetW = Screen.width > 0 ? Screen.width : 1080;
            targetH = Screen.height > 0 ? Screen.height : 1920;
        }
        else
        {
            if (compactContainer != null && compactContainer.rect.width > 10f && compactContainer.rect.height > 10f)
            {
                targetW = Mathf.RoundToInt(compactContainer.rect.width);
                targetH = Mathf.RoundToInt(compactContainer.rect.height);
            }
            else
            {
                targetW = 1024;
                targetH = 1024;
            }
        }

        // Limita a max 1600 per preservare GPU e frame rate a 60 FPS su mobile
        float maxDim = 1600f;
        if (Mathf.Max(targetW, targetH) > maxDim)
        {
            float scale = maxDim / Mathf.Max(targetW, targetH);
            targetW = Mathf.RoundToInt(targetW * scale);
            targetH = Mathf.RoundToInt(targetH * scale);
        }
        targetW = Mathf.Max(256, targetW);
        targetH = Mathf.Max(256, targetH);

        // Aspect ratio geometrico esatto: elimina ogni stiramento/deformazione
        float aspect = (float)targetW / (float)targetH;
        if (_holoCamera != null)
        {
            _holoCamera.aspect = aspect;
        }

        // Aggiorna o ricrea la RenderTexture se le dimensioni differiscono
        if (_renderTexture == null || _renderTexture.width != targetW || _renderTexture.height != targetH)
        {
            if (_renderTexture != null)
            {
                if (_holoCamera != null) _holoCamera.targetTexture = null;
                _renderTexture.Release();
                Destroy(_renderTexture);
            }

            RenderTextureFormat rtFormat = (enableHoloPostProcessing && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR))
                ? RenderTextureFormat.DefaultHDR
                : RenderTextureFormat.ARGB32;
            _renderTexture = new RenderTexture(targetW, targetH, 16, rtFormat);
            _renderTexture.name = "HolographicMap_RT";
            _renderTexture.antiAliasing = 2;

            if (_holoCamera != null)
            {
                _holoCamera.targetTexture = _renderTexture;
            }
            if (viewportRawImage != null)
            {
                viewportRawImage.texture = _renderTexture;
            }
        }
    }

    private void OnDestroy()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoadedForSky;
        QualityManager.OnQualityChanged -= HandleQualityChangedForHoloMap;

        if (_subscribedDroneManager != null)
        {
            _subscribedDroneManager.OnSectorProgressUpdated -= HandleSectorProgressUpdated;
            _subscribedDroneManager = null;
        }
        if (_subscribedPlanetManager != null)
        {
            _subscribedPlanetManager.OnPlanetChanged -= HandlePlanetChanged;
            _subscribedPlanetManager = null;
        }

        if (_instance != this) return;
        _instance = null;

        if (!_isApplicationQuitting)
        {
            SetStandardSceneUIActive(true);
            SetSkySphereActive(true);
        }

        if (_renderTexture != null)
        {
            if (_holoCamera != null) _holoCamera.targetTexture = null;
            _renderTexture.Release();
            Destroy(_renderTexture);
            _renderTexture = null;
        }

        if (_fullscreenCanvasGo != null)
        {
            Destroy(_fullscreenCanvasGo);
            _fullscreenCanvasGo = null;
        }

        if (_worldRoot != null)
        {
            Destroy(_worldRoot);
            _worldRoot = null;
        }
        _holoSkyMirrorGo = null;
        _holoSkyMirrorMeshFilter = null;
        _holoSkyMirrorRenderer = null;
        _holoBrightStarsMirrorGo = null;
        _holoBrightStarsMirrorMeshFilter = null;
        _holoBrightStarsMirrorRenderer = null;
        DestroyMaterialSafe(ref _holoSkyMaterialInstance);
        DestroyMaterialSafe(ref _holoBrightStarsMaterialInstance);
        _holoSkySourceMaterial = null;
        _holoBrightStarsSourceMaterial = null;
        StopTierWarpParticles();
        _tierWarpParticles = null;
        _tierWarpRenderer = null;
        DestroyMaterialSafe(ref _tierWarpMaterial);
        _holoPostProcessVolume = null;
        _holoBloom = null;
        _holoVignette = null;
        _centralStarGlowRenderer = null;
        if (_holoVolumeProfile != null)
        {
            if (Application.isPlaying) Destroy(_holoVolumeProfile);
            else DestroyImmediate(_holoVolumeProfile);
            _holoVolumeProfile = null;
        }
    }
}
