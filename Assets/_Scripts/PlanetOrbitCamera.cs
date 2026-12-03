using UnityEngine;
using System.Collections;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public enum CameraDualViewMode
{
    StationView,
    PlanetView
}

public class PlanetOrbitCamera : MonoBehaviour
{
    public static PlanetOrbitCamera Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<PlanetOrbitCamera>();
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static PlanetOrbitCamera _instance;

    [Header("CONFIGURAZIONE BASE")]
    public Transform planetTarget;
    [Tooltip("Distanza di default della camera dal centro del pianeta.")]
    public float distance = 5.0f;
    public float heightOffset = 0.0f;
    [Tooltip("Sensibilità rotazione orizzontale (Sinistra / Destra).")]
    public float sensitivity = 0.2f;
    [Tooltip("Fluidità del movimento (Lerp damping).")]
    public float damping = 5.0f;

    [Header("ROTAZIONE ORIZZONTALE")]
    [Tooltip("Regola questo valore (0-360) per ruotare la camera attorno al pianeta all'avvio.")]
    [Range(0f, 360f)]
    public float startAngle = 0.0f;

    [Header("INCLINAZIONE VERTICALE (ALTO / BASSO - NORD / SUD)")]
    [Tooltip("Abilita l'inclinazione verticale (Nord / Sud).")]
    public bool enableVerticalRotation = true;

    [Tooltip("Gradi massimi di inclinazione verso Nord (in alto, polo nord).")]
    [Range(0f, 85f)]
    public float maxVerticalAngleNorth = 30.0f;

    [Tooltip("Gradi massimi di inclinazione verso Sud (in basso, polo sud).")]
    [Range(0f, 85f)]
    public float maxVerticalAngleSouth = 30.0f;

    [Tooltip("Inclinazione iniziale all'avvio (gradi positivi = Nord, negativi = Sud).")]
    public float startVerticalAngle = 0.0f;

    [Tooltip("Sensibilità inclinazione verticale (se 0 o minore, usa la sensitivity orizzontale).")]
    public float verticalSensitivity = 0.2f;

    [Tooltip("Inverte la direzione verticale del trascinamento (Mouse / Touch).")]
    public bool invertVertical = false;

    [Header("ZOOM")]
    [Tooltip("Abilita lo zoom.")]
    public bool enableZoom = true;

    [Tooltip("Distanza minima dalla camera al target (Zoom In massimo).")]
    public float minDistance = 3.5f;

    [Tooltip("Distanza massima dalla camera al target (Zoom Out massimo).")]
    public float maxDistance = 7.5f;

    [Tooltip("Sensibilità dello zoom con la rotellina del Mouse.")]
    public float zoomSensitivityMouse = 3.0f;

    [Tooltip("Sensibilità dello zoom con pinch gesture su Mobile.")]
    public float zoomSensitivityTouch = 0.008f;

    [Header("AUTO-RESET PER INATTIVITÀ (ORBITA PLANETARIA)")]
    [Tooltip("Ritorna automaticamente ai valori standard di tilt nord-sud e di zoom dopo un periodo di inattività.")]
    public bool enableAutoReset = true;

    [Tooltip("Secondi di inattività dell'utente prima di avviare il riposizionamento automatico.")]
    public float autoResetDelay = 5.0f;

    [Tooltip("Fluidità e velocità con cui la camera ritorna ai valori standard (Lerp damping).")]
    public float autoResetDamping = 2.0f;

    [Header("AUTO-RESET IN VIAGGIO SPAZIALE (TRANSIT)")]
    [Tooltip("Abilita il reset automatico della camera all'orientamento standard durante il viaggio interplanetario.")]
    public bool enableTransitAutoReset = true;

    [Tooltip("Secondi di inattività dell'utente durante il viaggio prima di riallineare la camera alla direzione di volo (default 5s).")]
    public float transitAutoResetDelay = 5.0f;

    [Tooltip("Angolo orizzontale standard in crociera (0° = orientata a prua verso il pianeta di arrivo).")]
    public float transitStandardAngleH = 0.0f;

    [Tooltip("Inclinazione verticale standard in crociera (es. 15° = visuale dall'alto verso la nave e la rotta).")]
    public float transitStandardAngleV = 15.0f;

    [Tooltip("Distanza standard dalla stazione spaziale durante la crociera.")]
    public float transitStandardDistance = 5.0f;

    [Tooltip("Fluidità del riallineamento automatico in viaggio (Lerp damping).")]
    public float transitAutoResetDamping = 2.0f;

    // --- VARIABILE STATICA GLOBALE ---
    public static bool IsInputBlocked = false; 

    // Angoli e distanze attuali e target (per interpolazione fluida Lerp)
    private float currentAngleH = 0.0f;
    private float targetAngleH = 0.0f;

    private float currentAngleV = 0.0f;
    private float targetAngleV = 0.0f;

    private float currentDistance = 5.0f;
    private float targetDistance = 5.0f;

    private float _lastConfiguredDistance;
    private float _lastInputTime = 0.0f;

    // Flag interno per sapere se stiamo animando via script (cinematica)
    private bool _isAnimating = false;
    private bool _isInTransitMode = false;
    private bool _isExternalCinematic = false;
    public bool IsExternalCinematic => _isExternalCinematic;

    [Header("HOLOMAP 3D SEAMLESS TRANSITION")]
    [Tooltip("Abilita la transizione seamless con dolly-out tra pianeta e Mappa Olografica 3D.")]
    public bool enableHoloMapTransition = true;

    [Tooltip("Distanza di allontanamento cinematografico verso lo spazio profondo durante la transizione.")]
    public float holoMapTransitionDistance = 180.0f;

    [Tooltip("Durata in secondi dell'animazione di allontanamento e di rientro.")]
    public float holoMapTransitionDuration = 0.95f;

    [Tooltip("Soglia di overscroll del pinch-out o scroll rotellina oltre maxDistance per attivare la mappa.")]
    public float holoMapOverscrollThreshold = 60.0f;

    [Tooltip("Durata in secondi della dissolvenza dal nero verso la Mappa Olografica 3D (comparsa mappa). Regolabile dall'Inspector.")]
    public float holoMapFadeInDuration = 0.55f;

    [Tooltip("Durata in secondi della dissolvenza verso il nero della Mappa Olografica 3D (uscita verso il pianeta). Speculare all'andata.")]
    public float holoMapFadeOutDuration = 0.55f;

    [Tooltip("Durata in secondi della dissolvenza verso il nero prima di attivare la Mappa Olografica 3D.")]
    public float holoMapFadeToBlackDuration = 0.25f;

    [Tooltip("Durata in secondi della dissolvenza dal nero quando si rientra sul pianeta.")]
    public float planetFadeInDuration = 0.25f;

    [Header("EFFETTO PARTICELLARE WARP (POLVERE COSMICA)")]
    [Tooltip("Se true, applica i parametri particellari impostati qui sotto a ogni transizione, controllando direttamente SpaceWarpParticlesEffect.")]
    public bool customWarpParticlesSettings = true;

    [Tooltip("Ritardo di avvio (secondi) prima che le particelle inizino a sfilare durante l'allontanamento dal pianeta verso la mappa 3D.")]
    [Range(0f, 1f)]
    public float warpParticlesStartDelay = 0.15f;

    [Tooltip("Ritardo di avvio (secondi) prima che le particelle inizino a sfilare durante il rientro verso il pianeta.")]
    [Range(0f, 1f)]
    public float warpParticlesReturnDelay = 0.05f;

    [Tooltip("Velocità minima delle particelle durante l'allontanamento verso la mappa 3D.")]
    public float warpFlyOutSpeedMin = 14f;

    [Tooltip("Velocità massima delle particelle durante l'allontanamento verso la mappa 3D.")]
    public float warpFlyOutSpeedMax = 28f;

    [Tooltip("Velocità minima delle particelle durante il rientro verso il pianeta.")]
    public float warpFlyInSpeedMin = 16f;

    [Tooltip("Velocità massima delle particelle durante il rientro verso il pianeta.")]
    public float warpFlyInSpeedMax = 32f;

    [Tooltip("Frequenza di emissione particelle al secondo.")]
    public float warpParticlesEmissionRate = 85f;

    public event System.Action<bool> OnHoloMapModeChanged;

    private bool _isInHoloMapMode = false;
    private bool _isTransitioningHoloMap = false;
    private float _holoMapTransitionTimer = 0f;
    private float _savedAngleH;
    private float _savedAngleV;
    private float _savedDistance;
    private float _overscrollAccumulator = 0f;

    public bool IsInHoloMapMode => _isInHoloMapMode || (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen);
    public bool IsTransitioningHoloMap => _isTransitioningHoloMap || (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsReturningToPlanet);

    // Riferimenti e valori predefiniti per switch dinamico del target
    private Transform _defaultPlanetTarget;
    private float _defaultMinDistance;
    private float _defaultMaxDistance;
    private float _defaultDistance;
    private float _defaultHeightOffset;
    private bool _hasCapturedDefaults = false;
    private Vector3 _currentFocusPoint;
    private bool _hasFocusInitialized = false;

    [Header("DUAL-VIEW (PIANETI GIGANTI / SATELLITE DISTACCATO)")]
    [Tooltip("Se VERO, abilita la transizione fluida tramite pinch/scroll o tasto UI tra vista Stazione e vista Pianeta.")]
    public bool enableDualView = true;

    public event System.Action<CameraDualViewMode> OnDualViewModeChanged;

    private CameraDualViewMode _currentDualViewMode = CameraDualViewMode.StationView;
    private bool _isDualViewActive = false;
    private Transform _stationTransform;
    private Transform _planetTransform;

    private float _stationMinDist = 3.0f;
    private float _stationMaxDist = 7.5f;
    private float _stationDefaultDist = 5.0f;

    private float _planetMinDist = 8.0f;
    private float _planetMaxDist = 25.0f;
    private float _planetDefaultDist = 14.0f;
    private Vector3 _lastStationOrbitalDir = Vector3.zero;

    public CameraDualViewMode CurrentDualViewMode => _currentDualViewMode;
    public bool IsDualViewActive => _isDualViewActive;

    // Proprietà pubbliche di comodo per lettura stato
    public float CurrentAngleH => currentAngleH;
    public float CurrentAngleV => currentAngleV;
    public float CurrentDistance => currentDistance;
    public Transform CurrentTarget => planetTarget;
    public bool IsInTransitMode => _isInTransitMode;

    private void EnsureDefaultSettingsCaptured()
    {
        if (_hasCapturedDefaults) return;
        _defaultPlanetTarget = planetTarget;
        _defaultMinDistance = minDistance;
        _defaultMaxDistance = maxDistance;
        _defaultDistance = distance;
        _defaultHeightOffset = heightOffset;
        _hasCapturedDefaults = true;
    }

    private void Awake()
    {
        if (_instance == null) _instance = this;
        EnsureDefaultSettingsCaptured();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void OnValidate()
    {
        if (minDistance < 0.1f) minDistance = 0.1f;
        if (maxDistance < minDistance) maxDistance = minDistance;
        maxVerticalAngleNorth = Mathf.Clamp(maxVerticalAngleNorth, 0f, 85f);
        maxVerticalAngleSouth = Mathf.Clamp(maxVerticalAngleSouth, 0f, 85f);
        startVerticalAngle = Mathf.Clamp(startVerticalAngle, -maxVerticalAngleSouth, maxVerticalAngleNorth);
        if (autoResetDelay < 0f) autoResetDelay = 0f;
        if (autoResetDamping < 0.1f) autoResetDamping = 0.1f;
        if (transitAutoResetDelay < 0f) transitAutoResetDelay = 0f;
        if (transitAutoResetDamping < 0.1f) transitAutoResetDamping = 0.1f;
        transitStandardAngleV = Mathf.Clamp(transitStandardAngleV, -maxVerticalAngleSouth, maxVerticalAngleNorth);
    }

    // --- LOGICA DI SICUREZZA CAMBIO SCENA ---
    private void OnEnable()
    {
        IsInputBlocked = false;
        _lastInputTime = Time.time;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnPlanetChanged -= CheckAndApplyPlanetMode;
        }
        _isTransitioningHoloMap = false;
        _isAnimating = false;
        _isExternalCinematic = false;
        IsInputBlocked = false;
        _holoMapTransitionTimer = 0f;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        IsInputBlocked = false;
        _isAnimating = false;
        _isExternalCinematic = false;
        _isInTransitMode = false;
        _isInHoloMapMode = false;
        _isTransitioningHoloMap = false;
        _overscrollAccumulator = 0f;
        _lastInputTime = Time.time;

        Camera cam = GetComponent<Camera>();
        if (cam != null) cam.enabled = true;
    }

    void Start()
    {
        _lastInputTime = Time.time;
        EnsureDefaultSettingsCaptured();

        if (planetTarget != null)
        {
            _currentFocusPoint = planetTarget.position + (Vector3.up * heightOffset);
            _hasFocusInitialized = true;

            currentAngleH = startAngle;
            targetAngleH = startAngle;

            currentAngleV = Mathf.Clamp(startVerticalAngle, -maxVerticalAngleSouth, maxVerticalAngleNorth);
            targetAngleV = currentAngleV;

            // Coerenza min/max distance
            if (minDistance > maxDistance)
            {
                float temp = minDistance;
                minDistance = maxDistance;
                maxDistance = temp;
            }

            // Protezione nel caso in cui una scena esistente abbia configurato una distance al di fuori dei limiti di default
            if (distance < minDistance) minDistance = Mathf.Max(0.5f, distance * 0.7f);
            if (distance > maxDistance) maxDistance = distance * 1.4f;

            targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            currentDistance = targetDistance;
            _lastConfiguredDistance = distance;

            UpdateCameraPosition();
        }

        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnPlanetChanged += CheckAndApplyPlanetMode;
            CheckAndApplyPlanetMode();
        }
    }

    void LateUpdate()
    {
        if (_isExternalCinematic || !planetTarget) return;

        // Failsafe timeout transizione HoloMap: previene il blocco permanente dell'input della telecamera
        if (_isTransitioningHoloMap)
        {
            _holoMapTransitionTimer += Time.unscaledDeltaTime;
            if (_holoMapTransitionTimer > holoMapTransitionDuration + 4.0f)
            {
                Debug.LogWarning("[PlanetOrbitCamera] Failsafe: timeout transizione HoloMap raggiunto. Sblocco forzato della telecamera.");
                _isTransitioningHoloMap = false;
                _isAnimating = false;
                IsInputBlocked = false;
                _holoMapTransitionTimer = 0f;
            }
        }
        else
        {
            _holoMapTransitionTimer = 0f;
        }

        // Se l'utente modifica 'distance' nell'Inspector a runtime durante il Play Mode
        if (Mathf.Abs(distance - _lastConfiguredDistance) > 0.001f)
        {
            _lastConfiguredDistance = distance;
            targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
        }

        // Gestiamo l'input manuale solo se NON stiamo animando automaticamente
        if (!_isAnimating)
        {
            HandleInput();
        }
        else
        {
            _lastInputTime = Time.time;
        }

        // Auto-reset ai valori standard dopo un periodo di inattività (distinto per orbita planetaria e viaggio interplanetario)
        if (!_isAnimating && !IsInputBlocked)
        {
            if (_isInTransitMode)
            {
                // In viaggio spaziale: dopo inattività la telecamera si riallinea sia in yaw (direzione di arrivo), pitch e zoom
                if (enableTransitAutoReset && (Time.time - _lastInputTime >= transitAutoResetDelay))
                {
                    // Calcolo shortest-path per l'angolo orizzontale verso la rotta standard
                    float deltaH = Mathf.DeltaAngle(targetAngleH, transitStandardAngleH);
                    targetAngleH = Mathf.Lerp(targetAngleH, targetAngleH + deltaH, Time.deltaTime * transitAutoResetDamping);

                    float clampedResetV = Mathf.Clamp(transitStandardAngleV, -maxVerticalAngleSouth, maxVerticalAngleNorth);
                    targetAngleV = Mathf.Lerp(targetAngleV, clampedResetV, Time.deltaTime * transitAutoResetDamping);

                    float clampedResetDist = Mathf.Clamp(transitStandardDistance, minDistance, maxDistance);
                    targetDistance = Mathf.Lerp(targetDistance, clampedResetDist, Time.deltaTime * transitAutoResetDamping);

                    if (Mathf.Abs(deltaH) < 0.05f) targetAngleH += deltaH;
                    if (Mathf.Abs(targetAngleV - clampedResetV) < 0.01f) targetAngleV = clampedResetV;
                    if (Mathf.Abs(targetDistance - clampedResetDist) < 0.005f) targetDistance = clampedResetDist;
                }
            }
            else if (enableAutoReset)
            {
                // In orbita planetaria: l'auto-reset riallinea l'inclinazione Nord/Sud e lo Zoom predefiniti
                if (Time.time - _lastInputTime >= autoResetDelay)
                {
                    float targetResetV = Mathf.Clamp(startVerticalAngle, -maxVerticalAngleSouth, maxVerticalAngleNorth);
                    float targetResetDist = Mathf.Clamp(distance, minDistance, maxDistance);

                    targetAngleV = Mathf.Lerp(targetAngleV, targetResetV, Time.deltaTime * autoResetDamping);
                    targetDistance = Mathf.Lerp(targetDistance, targetResetDist, Time.deltaTime * autoResetDamping);

                    if (Mathf.Abs(targetAngleV - targetResetV) < 0.01f) targetAngleV = targetResetV;
                    if (Mathf.Abs(targetDistance - targetResetDist) < 0.005f) targetDistance = targetResetDist;
                }
            }
        }

        // In StationView su satelliti distaccati, la telecamera segue la rivoluzione orbitale della stazione attorno al pianeta
        // mantenendo il gigante sullo sfondo dietro la stazione.
        if (_isDualViewActive && _currentDualViewMode == CameraDualViewMode.StationView &&
            !_isInTransitMode && !_isInHoloMapMode && !_isAnimating &&
            _stationTransform != null && _planetTransform != null)
        {
            Vector3 currentRadial = _stationTransform.position - _planetTransform.position;
            currentRadial.y = 0f;
            if (currentRadial.sqrMagnitude > 0.001f)
            {
                currentRadial.Normalize();
                if (_lastStationOrbitalDir.sqrMagnitude > 0.5f)
                {
                    float deltaYaw = Vector3.SignedAngle(_lastStationOrbitalDir, currentRadial, Vector3.up);
                    if (Mathf.Abs(deltaYaw) > 0.0001f && Mathf.Abs(deltaYaw) < 30f)
                    {
                        currentAngleH += deltaYaw;
                        targetAngleH += deltaYaw;
                    }
                }
                _lastStationOrbitalDir = currentRadial;
            }
        }
        else
        {
            _lastStationOrbitalDir = Vector3.zero;
        }

        // Movimento fluido (Lerp) per tutti gli assi e per lo zoom
        currentAngleH = Mathf.Lerp(currentAngleH, targetAngleH, Time.deltaTime * damping);
        currentAngleV = Mathf.Lerp(currentAngleV, targetAngleV, Time.deltaTime * damping);
        currentDistance = Mathf.Lerp(currentDistance, targetDistance, Time.deltaTime * damping);

        UpdateCameraPosition();
    }

    void UpdateCameraPosition()
    {
        Vector3 targetFocus = planetTarget != null ? planetTarget.position + (Vector3.up * heightOffset) : Vector3.zero;
        if (!_hasFocusInitialized)
        {
            _currentFocusPoint = targetFocus;
            _hasFocusInitialized = true;
        }
        else
        {
            _currentFocusPoint = Vector3.Lerp(_currentFocusPoint, targetFocus, Time.deltaTime * damping);
        }

        Quaternion rotation = Quaternion.Euler(currentAngleV, currentAngleH, 0.0f);
        Vector3 direction = new Vector3(0.0f, 0.0f, -currentDistance);
        Vector3 position = _currentFocusPoint + (rotation * direction);

        transform.position = position;
        transform.LookAt(_currentFocusPoint);
    }
    
    void HandleInput()
    {
        if (IsInputBlocked || _isInHoloMapMode || _isTransitioningHoloMap)
        {
            _lastInputTime = Time.time;
            return;
        }

        // Tasto di test rapido M per alternare tra Pianeta e Mappa Olografica 3D
        if (enableHoloMapTransition && Input.GetKeyDown(KeyCode.M) && !_isInTransitMode)
        {
            ToggleHoloMap();
            return;
        }

        if (IsPointerOverUIObject())
        {
            // Se l'utente sta interagendo con elementi dell'interfaccia, resettiamo il timer di inattività
            if (Input.touchCount > 0 || Input.GetMouseButton(0) || Input.GetMouseButton(1))
            {
                _lastInputTime = Time.time;
            }
            return;
        }

        // --- 1. ZOOM (Rotellina Mouse + Tasti ausiliari +/-) ---
        if (enableZoom)
        {
            // Supporta sia mouseScrollDelta.y (hardware raw) sia Mouse ScrollWheel (asse virtuale)
            float rawScroll = Input.mouseScrollDelta.y;
            float axisScroll = Input.GetAxis("Mouse ScrollWheel");
            float scroll = Mathf.Abs(rawScroll) > 0.01f ? (rawScroll * 0.2f) : axisScroll;

            if (Mathf.Abs(scroll) > 0.0001f)
            {
                _lastInputTime = Time.time;

                if (_isDualViewActive)
                {
                    // Se siamo in StationView e stiamo zoomando indietro al limite massimo
                    if (_currentDualViewMode == CameraDualViewMode.StationView && scroll < -0.05f && targetDistance >= (maxDistance - 0.15f))
                    {
                        SetDualViewMode(CameraDualViewMode.PlanetView, immediate: false);
                        return;
                    }
                    // Se siamo in PlanetView e stiamo zoomando avanti al limite minimo
                    else if (_currentDualViewMode == CameraDualViewMode.PlanetView && scroll > 0.05f && targetDistance <= (minDistance + 0.15f))
                    {
                        SetDualViewMode(CameraDualViewMode.StationView, immediate: false);
                        return;
                    }
                }

                // Rilevamento Overscroll per transizione verso la Mappa Olografica 3D
                if (enableHoloMapTransition && !_isDualViewActive && !_isInTransitMode)
                {
                    if (scroll < -0.05f && targetDistance >= (maxDistance - 0.15f))
                    {
                        _overscrollAccumulator += Mathf.Abs(scroll) * 30f;
                        if (_overscrollAccumulator >= holoMapOverscrollThreshold)
                        {
                            _overscrollAccumulator = 0f;
                            StartTransitionToHoloMap();
                            return;
                        }
                    }
                    else if (scroll > 0.05f)
                    {
                        _overscrollAccumulator = 0f;
                    }
                }

                targetDistance -= scroll * zoomSensitivityMouse;
                targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
            }

            // Supporto tastiera ausiliario per test/accessibilità (+/- o tastierino)
            if (Input.GetKey(KeyCode.KeypadPlus) || Input.GetKey(KeyCode.Plus) || Input.GetKey(KeyCode.Equals))
            {
                _lastInputTime = Time.time;
                targetDistance -= zoomSensitivityMouse * Time.deltaTime * 3.0f;
                targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
            }
            else if (Input.GetKey(KeyCode.KeypadMinus) || Input.GetKey(KeyCode.Minus))
            {
                _lastInputTime = Time.time;
                targetDistance -= zoomSensitivityMouse * Time.deltaTime * 3.0f;
                targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
            }
        }

        // --- 2. INPUT TOUCH (Mobile) ---
        if (Input.touchCount > 0)
        {
            _lastInputTime = Time.time;

            // Singolo tocco -> Rotazione Orizzontale + Inclinazione Verticale
            if (Input.touchCount == 1)
            {
                Touch touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Moved)
                {
                    targetAngleH += touch.deltaPosition.x * sensitivity;

                    if (enableVerticalRotation)
                    {
                        float vSens = verticalSensitivity > 0f ? verticalSensitivity : sensitivity;
                        float vDelta = touch.deltaPosition.y * vSens;
                        // Direzione consensuale allo swipe: trascinando in alto il pianeta sale, trascinando in basso il pianeta scende
                        targetAngleV += invertVertical ? vDelta : -vDelta;
                        targetAngleV = Mathf.Clamp(targetAngleV, -maxVerticalAngleSouth, maxVerticalAngleNorth);
                    }
                }
            }
            // Due o più tocchi -> Pinch-to-Zoom
            else if (Input.touchCount >= 2 && enableZoom)
            {
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);

                if (t0.phase == TouchPhase.Moved || t1.phase == TouchPhase.Moved)
                {
                    Vector2 prev0 = t0.position - t0.deltaPosition;
                    Vector2 prev1 = t1.position - t1.deltaPosition;

                    float prevDist = Vector2.Distance(prev0, prev1);
                    float currDist = Vector2.Distance(t0.position, t1.position);
                    float deltaDist = currDist - prevDist;

                    if (_isDualViewActive)
                    {
                        // Pinch-out / dita si avvicinano (currDist < prevDist, deltaDist < 0 -> zoom out)
                        if (_currentDualViewMode == CameraDualViewMode.StationView && deltaDist < -30f && targetDistance >= (maxDistance - 0.25f))
                        {
                            SetDualViewMode(CameraDualViewMode.PlanetView, immediate: false);
                            return;
                        }
                        // Pinch-in / dita si allontanano (currDist > prevDist, deltaDist > 0 -> zoom in)
                        else if (_currentDualViewMode == CameraDualViewMode.PlanetView && deltaDist > 30f && targetDistance <= (minDistance + 0.25f))
                        {
                            SetDualViewMode(CameraDualViewMode.StationView, immediate: false);
                            return;
                        }
                    }

                    // Rilevamento Overscroll pinch-out verso la Mappa Olografica 3D
                    if (enableHoloMapTransition && !_isDualViewActive && !_isInTransitMode)
                    {
                        // deltaDist < 0: dita si avvicinano / pinch-out (zoom out)
                        if (deltaDist < -8f && targetDistance >= (maxDistance - 0.2f))
                        {
                            _overscrollAccumulator += Mathf.Abs(deltaDist);
                            if (_overscrollAccumulator >= holoMapOverscrollThreshold)
                            {
                                _overscrollAccumulator = 0f;
                                StartTransitionToHoloMap();
                                return;
                            }
                        }
                        else if (deltaDist > 8f)
                        {
                            _overscrollAccumulator = 0f;
                        }
                    }

                    // Allargando le dita (currDist > prevDist), ci si avvicina (Zoom In -> distanza diminuisce)
                    targetDistance -= deltaDist * zoomSensitivityTouch;
                    targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
                }
            }
        }
        // --- 3. INPUT MOUSE (Desktop / Editor / Simulator) ---
        else if (Input.GetMouseButton(0))
        {
            _lastInputTime = Time.time;

            bool isShiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            // Se si tiene premuto SHIFT e si trascina il mouse, effettua lo Zoom (ideale nel Device Simulator o Editor)
            if (isShiftHeld && enableZoom)
            {
                float deltaY = Input.GetAxis("Mouse Y");
                if (_isDualViewActive)
                {
                    if (_currentDualViewMode == CameraDualViewMode.StationView && deltaY < -0.1f && targetDistance >= (maxDistance - 0.2f))
                    {
                        SetDualViewMode(CameraDualViewMode.PlanetView, immediate: false);
                        return;
                    }
                    else if (_currentDualViewMode == CameraDualViewMode.PlanetView && deltaY > 0.1f && targetDistance <= (minDistance + 0.2f))
                    {
                        SetDualViewMode(CameraDualViewMode.StationView, immediate: false);
                        return;
                    }
                }

                // Rilevamento Overscroll per transizione Mappa 3D da Shift+Drag (ideale nel Device Simulator)
                if (enableHoloMapTransition && !_isDualViewActive && !_isInTransitMode)
                {
                    if (deltaY < -0.05f && targetDistance >= (maxDistance - 0.2f))
                    {
                        _overscrollAccumulator += Mathf.Abs(deltaY) * 25f;
                        if (_overscrollAccumulator >= holoMapOverscrollThreshold)
                        {
                            _overscrollAccumulator = 0f;
                            StartTransitionToHoloMap();
                            return;
                        }
                    }
                    else if (deltaY > 0.05f)
                    {
                        _overscrollAccumulator = 0f;
                    }
                }

                targetDistance -= deltaY * (zoomSensitivityMouse * 0.5f);
                targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
            }
            else
            {
                targetAngleH += Input.GetAxis("Mouse X") * sensitivity * 5.0f;

                if (enableVerticalRotation)
                {
                    float vSens = verticalSensitivity > 0f ? verticalSensitivity : sensitivity;
                    float vDelta = Input.GetAxis("Mouse Y") * vSens * 5.0f;
                    // Direzione consensuale al drag: muovendo il mouse in alto il pianeta sale, in basso scende
                    targetAngleV += invertVertical ? vDelta : -vDelta;
                    targetAngleV = Mathf.Clamp(targetAngleV, -maxVerticalAngleSouth, maxVerticalAngleNorth);
                }
            }
        }
        else if (Input.GetMouseButton(1) && enableZoom)
        {
            _lastInputTime = Time.time;

            // Trascina con il Tasto Destro del Mouse per zoomare (standard Unity / editor 3D)
            float deltaY = Input.GetAxis("Mouse Y");

            if (enableHoloMapTransition && !_isDualViewActive && !_isInTransitMode)
            {
                if (deltaY < -0.05f && targetDistance >= (maxDistance - 0.2f))
                {
                    _overscrollAccumulator += Mathf.Abs(deltaY) * 25f;
                    if (_overscrollAccumulator >= holoMapOverscrollThreshold)
                    {
                        _overscrollAccumulator = 0f;
                        StartTransitionToHoloMap();
                        return;
                    }
                }
                else if (deltaY > 0.05f)
                {
                    _overscrollAccumulator = 0f;
                }
            }

            targetDistance -= deltaY * (zoomSensitivityMouse * 0.5f);
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
        }
    }

    private bool IsPointerOverUIObject()
    {
        if (EventSystem.current == null) return false;

        if (Input.touchCount > 0)
        {
            return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        }
        return EventSystem.current.IsPointerOverGameObject();
    }

    public void AnimateToLookAt(Vector3 worldPoint, float angleOffset, float duration, System.Action onComplete)
    {
        StopAllCoroutines();
        StartCoroutine(AnimateRotationRoutine(worldPoint, angleOffset, duration, onComplete));
    }

    private IEnumerator AnimateRotationRoutine(Vector3 worldPoint, float offset, float duration, System.Action onComplete)
    {
        _isAnimating = true;
        IsInputBlocked = true; 

        Vector3 directionFromCenter = (worldPoint - _currentFocusPoint).normalized;
        Quaternion targetLookRotation = Quaternion.LookRotation(-directionFromCenter);
        float targetBaseAngleH = targetLookRotation.eulerAngles.y;
        float finalAngleH = targetBaseAngleH + offset;

        float startRotationH = currentAngleH;
        float deltaAngleH = Mathf.DeltaAngle(startRotationH, finalAngleH);

        // Calcola l'inclinazione verticale necessaria per inquadrare il punto al centro
        float targetPitch = currentAngleV;
        if (enableVerticalRotation)
        {
            targetPitch = Mathf.Asin(Mathf.Clamp(directionFromCenter.y, -1f, 1f)) * Mathf.Rad2Deg;
            targetPitch = Mathf.Clamp(targetPitch, -maxVerticalAngleSouth, maxVerticalAngleNorth);
        }

        float startRotationV = currentAngleV;
        float deltaAngleV = targetPitch - startRotationV;
        
        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = timer / duration;
            t = t * t * (3f - 2f * t); // Smoothstep

            targetAngleH = startRotationH + (deltaAngleH * t);
            currentAngleH = targetAngleH; 

            targetAngleV = startRotationV + (deltaAngleV * t);
            currentAngleV = targetAngleV;

            yield return null;
        }

        targetAngleH = startRotationH + deltaAngleH;
        currentAngleH = targetAngleH; 

        targetAngleV = startRotationV + deltaAngleV;
        currentAngleV = targetAngleV;
        
        _isAnimating = false;
        IsInputBlocked = false;
        onComplete?.Invoke();
    }

    /// <summary>
    /// Ruota panoramicamente la camera attorno al pianeta fino a inquadrare obliquamente il dock delle sonde,
    /// fornendo una splendida inquadratura cinematica per ammirare il decollo.
    /// </summary>
    public void AnimateToPanoramicDockView(Vector3 dockWorldPos, float angleOffset = 35f, float pitchAngle = 18f, float targetDist = 5.2f, float duration = 1.0f, System.Action onComplete = null)
    {
        StopAllCoroutines();
        StartCoroutine(AnimateToPanoramicDockViewRoutine(dockWorldPos, angleOffset, pitchAngle, targetDist, duration, onComplete));
    }

    private IEnumerator AnimateToPanoramicDockViewRoutine(Vector3 dockWorldPos, float angleOffset, float pitchAngle, float targetDist, float duration, System.Action onComplete)
    {
        _isAnimating = true;
        IsInputBlocked = true;

        Vector3 center = planetTarget != null ? planetTarget.position : _currentFocusPoint;
        Vector3 directionFromCenter = dockWorldPos - center;
        if (directionFromCenter.sqrMagnitude < 0.01f)
        {
            directionFromCenter = Vector3.forward;
        }
        else
        {
            directionFromCenter.Normalize();
        }

        // Calcola l'angolo orizzontale in cui posizionarsi per inquadrare il dock
        Quaternion targetLookRotation = Quaternion.LookRotation(-directionFromCenter);
        float baseAngleH = targetLookRotation.eulerAngles.y;
        float finalAngleH = baseAngleH + angleOffset; // Prospettiva obliqua cinematica

        float startH = currentAngleH;
        float deltaH = Mathf.DeltaAngle(startH, finalAngleH);

        // Visuale obliqua dall'alto (pitch)
        float clampedTargetV = Mathf.Clamp(pitchAngle, -maxVerticalAngleSouth, maxVerticalAngleNorth);
        float startV = currentAngleV;
        float deltaV = clampedTargetV - startV;

        // Distanza panoramica
        float clampedTargetDist = targetDist > 0f ? Mathf.Clamp(targetDist, minDistance, maxDistance) : currentDistance;
        float startDist = currentDistance;
        float deltaDist = clampedTargetDist - startDist;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float smoothT = t * t * (3f - 2f * t); // Smoothstep

            currentAngleH = startH + (deltaH * smoothT);
            targetAngleH = currentAngleH;

            currentAngleV = startV + (deltaV * smoothT);
            targetAngleV = currentAngleV;

            currentDistance = startDist + (deltaDist * smoothT);
            targetDistance = currentDistance;

            yield return null;
        }

        currentAngleH = startH + deltaH;
        targetAngleH = currentAngleH;

        currentAngleV = clampedTargetV;
        targetAngleV = currentAngleV;

        currentDistance = clampedTargetDist;
        targetDistance = currentDistance;

        _isAnimating = false;
        IsInputBlocked = false;
        _lastInputTime = Time.time;
        onComplete?.Invoke();
    }

    /// <summary>
    /// Anima forzatamente la telecamera verso un orientamento (yaw orizzontale, pitch verticale)
    /// e distanza precisi con blocco input temporaneo per cinematica o cambio modalità.
    /// </summary>
    public void AnimateToPose(float targetH, float targetV, float targetDist, float duration, System.Action onComplete)
    {
        StopAllCoroutines();
        StartCoroutine(AnimateToPoseRoutine(targetH, targetV, targetDist, duration, onComplete));
    }

    private IEnumerator AnimateToPoseRoutine(float targetH, float targetV, float targetDist, float duration, System.Action onComplete)
    {
        _isAnimating = true;
        IsInputBlocked = true;

        float startH = currentAngleH;
        float deltaH = Mathf.DeltaAngle(startH, targetH);

        float clampedTargetV = Mathf.Clamp(targetV, -maxVerticalAngleSouth, maxVerticalAngleNorth);
        float startV = currentAngleV;
        float deltaV = clampedTargetV - startV;

        float clampedTargetDist = targetDist > 0f ? Mathf.Clamp(targetDist, minDistance, maxDistance) : currentDistance;
        float startDist = currentDistance;
        float deltaDist = clampedTargetDist - startDist;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float smoothT = t * t * (3f - 2f * t); // Smoothstep

            currentAngleH = startH + (deltaH * smoothT);
            targetAngleH = currentAngleH;

            currentAngleV = startV + (deltaV * smoothT);
            targetAngleV = currentAngleV;

            currentDistance = startDist + (deltaDist * smoothT);
            targetDistance = currentDistance;

            yield return null;
        }

        currentAngleH = startH + deltaH;
        targetAngleH = currentAngleH;

        currentAngleV = clampedTargetV;
        targetAngleV = currentAngleV;

        currentDistance = clampedTargetDist;
        targetDistance = currentDistance;

        _isAnimating = false;
        onComplete?.Invoke();
    }

    /// <summary>
    /// Cambia il bersaglio focale della telecamera (es. stazione spaziale durante la crociera).
    /// </summary>
    public void SetTarget(Transform newTarget, float customDistance = -1f, float customMinDistance = -1f, float customMaxDistance = -1f, float customHeight = 0f)
    {
        if (newTarget == null) return;
        EnsureDefaultSettingsCaptured();
        planetTarget = newTarget;
        heightOffset = customHeight;
        if (customMinDistance > 0f) minDistance = customMinDistance;
        if (customMaxDistance > 0f) maxDistance = customMaxDistance;
        if (customDistance > 0f)
        {
            targetDistance = Mathf.Clamp(customDistance, minDistance, maxDistance);
            distance = targetDistance;
            _lastConfiguredDistance = distance;
        }
    }

    /// <summary>
    /// Ripristina il bersaglio planetario e le distanze di default configurate in scena, disattivando la modalità transit.
    /// </summary>
    public void RestoreDefaultPlanetTarget()
    {
        RestoreDefaultPlanetTarget(null, snapDistance: true);
    }

    public void RestoreDefaultPlanetTarget(PlanetVisualData visualData, bool snapDistance = true)
    {
        EnsureDefaultSettingsCaptured();
        _isInTransitMode = false;
        if (_defaultPlanetTarget != null)
        {
            planetTarget = _defaultPlanetTarget;
            heightOffset = _defaultHeightOffset;
        }

        float baseMin = _defaultMinDistance > 0.05f ? _defaultMinDistance : 3.5f;
        float baseMax = _defaultMaxDistance > baseMin ? _defaultMaxDistance : Mathf.Max(baseMin + 1f, 7.5f);
        float baseDist = _defaultDistance > 0.05f ? _defaultDistance : 5.0f;

        if (visualData != null && visualData.radius > 1.25f)
        {
            float atmoMult = visualData.hasAtmosphere ? Mathf.Max(1.0f, visualData.atmosphereHeight) : 1.0f;
            float safePlanetR = visualData.radius * atmoMult;
            minDistance = Mathf.Max(baseMin, safePlanetR * 2.2f);
            float scaledDefault = Mathf.Max(baseDist, safePlanetR * 3.8f);
            maxDistance = Mathf.Max(baseMax, scaledDefault * 1.6f);
            targetDistance = Mathf.Clamp(scaledDefault, minDistance, maxDistance);
        }
        else
        {
            minDistance = baseMin;
            maxDistance = baseMax;
            targetDistance = Mathf.Clamp(baseDist, minDistance, maxDistance);
        }

        distance = targetDistance;
        _lastConfiguredDistance = distance;
        if (snapDistance)
        {
            currentDistance = targetDistance;
        }
        else
        {
            currentDistance = Mathf.Clamp(currentDistance, minDistance, maxDistance);
        }
    }

    /// <summary>
    /// Attiva o disattiva la modalità telecamera per il viaggio interplanetario.
    /// Quando attiva, dopo il periodo di inattività (es. 5s) la telecamera si riallinea automaticamente
    /// alla rotta standard verso il pianeta di arrivo.
    /// </summary>
    public void SetTransitCameraMode(bool inTransit, float standardH = 0f, float standardV = 15f, float standardDist = 5f, float resetDelay = 5f)
    {
        _isInTransitMode = inTransit;
        if (inTransit)
        {
            transitStandardAngleH = standardH;
            transitStandardAngleV = standardV;
            transitStandardDistance = standardDist;
            transitAutoResetDelay = resetDelay;
            _lastInputTime = Time.time;
        }
    }

    /// <summary>
    /// Notifica alla telecamera che c'è stata attività dell'utente (reimposta il timer per l'auto-reset).
    /// </summary>
    public void NotifyUserActivity()
    {
        _lastInputTime = Time.time;
    }

    /// <summary>
    /// Imposta manualmente il livello di zoom (distanza) della camera.
    /// </summary>
    public void SetZoom(float newDistance, bool immediate = false)
    {
        targetDistance = Mathf.Clamp(newDistance, minDistance, maxDistance);
        if (immediate) currentDistance = targetDistance;
    }

    /// <summary>
    /// Imposta manualmente l'angolo verticale (inclinazione Nord/Sud).
    /// </summary>
    public void SetVerticalAngle(float newAngleV, bool immediate = false)
    {
        targetAngleV = Mathf.Clamp(newAngleV, -maxVerticalAngleSouth, maxVerticalAngleNorth);
        if (immediate) currentAngleV = targetAngleV;
    }

    /// <summary>
    /// Reimposta la camera ai valori angolari e di zoom predefiniti.
    /// </summary>
    public void ResetCamera(bool immediate = false)
    {
        if (_isDualViewActive && _currentDualViewMode == CameraDualViewMode.StationView)
        {
            AlignStationViewToCurrentOrbitalPose(immediate);
            return;
        }

        targetAngleH = startAngle;
        targetAngleV = Mathf.Clamp(startVerticalAngle, -maxVerticalAngleSouth, maxVerticalAngleNorth);
        targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
        if (immediate)
        {
            SnapFocusToTarget();
            currentAngleH = targetAngleH;
            currentAngleV = targetAngleV;
            currentDistance = targetDistance;
            UpdateCameraPosition();
        }
    }

    private void SnapFocusToTarget()
    {
        if (planetTarget != null)
        {
            _currentFocusPoint = planetTarget.position + (Vector3.up * heightOffset);
            _hasFocusInitialized = true;
        }
    }

    #region Dual-View Architecture (Giganti / Satellite Distaccato)
    /// <summary>
    /// Attiva il controllo cinematico esterno (es. coreografia Wormhole di InterplanetaryTransitManager),
    /// sospendendo l'aggiornamento orbitale di LateUpdate senza disattivare il componente.
    /// </summary>
    public void BeginExternalCinematic()
    {
        StopAllCoroutines();
        _isExternalCinematic = true;
        _isAnimating = true;
        IsInputBlocked = true;
    }

    /// <summary>
    /// Rilascia il controllo cinematico esterno, riallineando opzionalmente angoli e distanza
    /// dalla posa corrente del Transform per evitare qualunque scatto visivo al rientro in orbita.
    /// </summary>
    public void EndExternalCinematic(bool syncFromCurrentTransform = true)
    {
        _isExternalCinematic = false;
        _isAnimating = false;
        _lastInputTime = Time.time;

        if (syncFromCurrentTransform && planetTarget != null)
        {
            Vector3 focus = planetTarget.position + (Vector3.up * heightOffset);
            _currentFocusPoint = focus;
            _hasFocusInitialized = true;

            Vector3 toFocus = focus - transform.position;
            float dist = toFocus.magnitude;
            if (dist > 0.05f)
            {
                Quaternion lookRot = Quaternion.LookRotation(toFocus.normalized, Vector3.up);
                Vector3 euler = lookRot.eulerAngles;
                float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
                float yaw = euler.y;

                currentAngleH = yaw;
                targetAngleH = yaw;

                float clampedPitch = Mathf.Clamp(pitch, -maxVerticalAngleSouth, maxVerticalAngleNorth);
                currentAngleV = clampedPitch;
                targetAngleV = clampedPitch;

                float clampedDist = Mathf.Clamp(dist, minDistance, maxDistance);
                currentDistance = clampedDist;
                targetDistance = clampedDist;
                _lastConfiguredDistance = distance;
            }
        }
    }

    /// <summary>
    /// Controlla il pianeta corrente e attiva la configurazione Dual-View se è un satellite distaccato.
    /// </summary>
    public void CheckAndApplyPlanetMode()
    {
        if (_isExternalCinematic) return;
        CheckAndApplyPlanetMode(snapImmediately: true);
    }

    public void CheckAndApplyPlanetMode(bool snapImmediately)
    {
        if (PlanetManager.Instance == null) return;
        PlanetData pData = PlanetManager.Instance.GetCurrentPlanetData();
        if (pData != null && pData.visualData != null)
        {
            ConfigureDualView(pData.visualData, snapImmediately);
        }
        else
        {
            _isDualViewActive = false;
            RestoreDefaultPlanetTarget(null, snapDistance: snapImmediately);
        }
    }

    /// <summary>
    /// Configura il sistema Dual-View per il pianeta corrente in base ai dati di PlanetVisualData.
    /// </summary>
    public void ConfigureDualView(PlanetVisualData visualData)
    {
        ConfigureDualView(visualData, snapImmediately: true);
    }

    public void ConfigureDualView(PlanetVisualData visualData, bool snapImmediately)
    {
        EnsureDefaultSettingsCaptured();

        if (visualData != null && visualData.stationMode == OrbitalStationMode.DetachedSatellite && enableDualView)
        {
            OrbitalStructure station = FindFirstObjectByType<OrbitalStructure>();
            if (station != null)
            {
                _stationTransform = station.transform;
            }

            if (_defaultPlanetTarget != null && _defaultPlanetTarget != _stationTransform)
            {
                _planetTransform = _defaultPlanetTarget;
            }
            else
            {
                var pVisuals = FindFirstObjectByType<PlanetPopulationVisuals>();
                if (pVisuals != null) _planetTransform = pVisuals.transform;
                else if (planetTarget != _stationTransform) _planetTransform = planetTarget;
            }

            float orbitDist = OrbitalStructure.GetEffectiveDetachedOrbitDistance(visualData);

            // Assicura che la stazione sia posizionata alla giusta quota orbitale anche se PlanetOrbitCamera gira prima di OrbitalStructure.Start()
            if (station != null && _planetTransform != null && !station.IsCruising)
            {
                float currentStationDist = Vector3.Distance(station.transform.position, _planetTransform.position);
                if (station.stationMode != OrbitalStationMode.DetachedSatellite || Mathf.Abs(currentStationDist - orbitDist) > 0.25f)
                {
                    station.ConfigureForPlanet(visualData, _planetTransform);
                }
            }

            float safeRadius = visualData.radius > 0.1f ? visualData.radius : 1.0f;
            _planetMinDist = Mathf.Max(4.0f, safeRadius * 1.75f);
            _planetDefaultDist = Mathf.Max(orbitDist * 1.55f, safeRadius * 2.4f);
            _planetMaxDist = Mathf.Max(orbitDist * 2.8f, _planetDefaultDist * 1.6f);

            _isDualViewActive = true;
            if (snapImmediately)
            {
                SetDualViewMode(CameraDualViewMode.StationView, immediate: true);
            }
            else
            {
                _currentDualViewMode = CameraDualViewMode.StationView;
                if (_stationTransform != null) planetTarget = _stationTransform;
                heightOffset = 0f;
                minDistance = _stationMinDist;
                maxDistance = _stationMaxDist;
                distance = _stationDefaultDist;
                targetDistance = _stationDefaultDist;
                _lastConfiguredDistance = distance;
                currentDistance = Mathf.Clamp(currentDistance, minDistance, maxDistance);

                if (_stationTransform != null && _planetTransform != null)
                {
                    Vector3 radial = _stationTransform.position - _planetTransform.position;
                    Vector3 horizRadial = new Vector3(radial.x, 0f, radial.z);
                    _lastStationOrbitalDir = horizRadial.sqrMagnitude > 0.001f ? horizRadial.normalized : Vector3.zero;
                }

                OnDualViewModeChanged?.Invoke(_currentDualViewMode);
            }
        }
        else
        {
            _isDualViewActive = false;
            RestoreDefaultPlanetTarget(visualData, snapDistance: snapImmediately);
        }
    }

    /// <summary>
    /// Imposta la modalità visuale della camera sui pianeti a satellite distaccato (StationView o PlanetView).
    /// </summary>
    public void SetDualViewMode(CameraDualViewMode mode, bool immediate = false)
    {
        EnsureDefaultSettingsCaptured();
        _currentDualViewMode = mode;
        _lastInputTime = Time.time;

        if (mode == CameraDualViewMode.StationView)
        {
            if (_stationTransform != null)
            {
                planetTarget = _stationTransform;
            }

            heightOffset = 0f;
            minDistance = _stationMinDist;
            maxDistance = _stationMaxDist;
            distance = _stationDefaultDist;
            targetDistance = _stationDefaultDist;
            _lastConfiguredDistance = distance;

            AlignStationViewToCurrentOrbitalPose(immediate);

            OnDualViewModeChanged?.Invoke(_currentDualViewMode);
            Debug.Log("[PlanetOrbitCamera] Passato a StationView (Hero Shot verso il gigante).");
        }
        else
        {
            if (_planetTransform != null)
            {
                planetTarget = _planetTransform;
            }

            heightOffset = _defaultHeightOffset;
            minDistance = _planetMinDist;
            maxDistance = _planetMaxDist;
            distance = _planetDefaultDist;
            targetDistance = _planetDefaultDist;
            _lastConfiguredDistance = distance;
            targetAngleV = 15.0f;

            if (immediate)
            {
                SnapFocusToTarget();
                currentDistance = targetDistance;
                currentAngleV = targetAngleV;
                UpdateCameraPosition();
            }

            OnDualViewModeChanged?.Invoke(_currentDualViewMode);
            Debug.Log("[PlanetOrbitCamera] Passato a PlanetView (Panoramica globale).");
        }
    }

    /// <summary>
    /// Riallinea la camera in StationView per inquadrare la stazione con il pianeta sullo sfondo.
    /// </summary>
    public void AlignStationViewToCurrentOrbitalPose(bool immediate = false)
    {
        if (_stationTransform != null && _planetTransform != null)
        {
            Vector3 toPlanet = _planetTransform.position - _stationTransform.position;
            if (toPlanet.sqrMagnitude > 0.001f)
            {
                Vector3 dirToCam = -toPlanet.normalized;
                float heroYaw = Mathf.Atan2(-dirToCam.x, -dirToCam.z) * Mathf.Rad2Deg;
                targetAngleH = heroYaw;
                targetAngleV = 12.0f;

                Vector3 horizRadial = new Vector3(dirToCam.x, 0f, dirToCam.z);
                _lastStationOrbitalDir = horizRadial.sqrMagnitude > 0.001f ? horizRadial.normalized : Vector3.zero;
            }
        }

        if (immediate)
        {
            SnapFocusToTarget();
            currentAngleH = targetAngleH;
            currentAngleV = targetAngleV;
            currentDistance = targetDistance;
            UpdateCameraPosition();
        }
    }

    /// <summary>
    /// Alterna la visuale tra Stazione e Pianeta (utilizzabile da UI Button o Swipe).
    /// </summary>
    public void ToggleDualView()
    {
        if (!_isDualViewActive) return;
        SetDualViewMode(_currentDualViewMode == CameraDualViewMode.StationView 
            ? CameraDualViewMode.PlanetView 
            : CameraDualViewMode.StationView, immediate: false);
    }
    #endregion

    #region HOLOMAP 3D SEAMLESS TRANSITION METHODS
    /// <summary>
    /// Alterna tra la visuale del Pianeta e la Mappa Olografica 3D con animazione seamless.
    /// </summary>
    [ContextMenu("Test Transizione: Alterna Mappa / Pianeta")]
    public void ToggleHoloMap()
    {
        if (_isTransitioningHoloMap || _isInTransitMode) return;

        if (_isInHoloMapMode)
        {
            StartTransitionFromHoloMap();
        }
        else
        {
            StartTransitionToHoloMap();
        }
    }

    /// <summary>
    /// Avvia l'allontanamento cinematografico (dolly-out) verso lo spazio profondo e apre la Mappa Olografica 3D.
    /// </summary>
    public void StartTransitionToHoloMap()
    {
        if (!enableHoloMapTransition || _isInHoloMapMode || _isTransitioningHoloMap || _isInTransitMode) return;
        StartCoroutine(TransitionToHoloMapRoutine());
    }

    private IEnumerator TransitionToHoloMapRoutine()
    {
        _isTransitioningHoloMap = true;
        _isAnimating = true;
        IsInputBlocked = true;

        // 1. Memorizza l'orientamento orizzontale, verticale e la distanza pre-transizione
        _savedAngleH = currentAngleH;
        _savedAngleV = currentAngleV;
        _savedDistance = targetDistance;

        // 2. L'HUD del pianeta PRIMA scompare completamente (Requisito utente rigoroso)
        // La schermata deve essere al 100% libera e pulita da ogni UI prima che la camera inizi a muoversi
        if (UIManager.Instance != null && UIManager.Instance.mainHUDGroup != null)
        {
            CanvasGroup hudGroup = UIManager.Instance.mainHUDGroup;
            CanvasGroup energyGroup = null;
            if (UIManager.Instance.mainEnergyButtonObj != null &&
                !UIManager.Instance.mainEnergyButtonObj.transform.IsChildOf(hudGroup.transform))
            {
                energyGroup = UIManager.Instance.mainEnergyButtonObj.GetComponent<CanvasGroup>();
            }

            hudGroup.blocksRaycasts = false;
            hudGroup.interactable = false;
            if (energyGroup != null)
            {
                energyGroup.blocksRaycasts = false;
                energyGroup.interactable = false;
            }

            float hudFadeTimer = 0f;
            float hudFadeDuration = 0.20f;
            float startAlpha = hudGroup.alpha;
            float startEnergyAlpha = energyGroup != null ? energyGroup.alpha : 0f;

            while (hudFadeTimer < hudFadeDuration)
            {
                hudFadeTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(hudFadeTimer / hudFadeDuration);
                hudGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                if (energyGroup != null) energyGroup.alpha = Mathf.Lerp(startEnergyAlpha, 0f, t);
                yield return null;
            }
            hudGroup.alpha = 0f;
            hudGroup.gameObject.SetActive(false);
            if (energyGroup != null)
            {
                energyGroup.alpha = 0f;
                energyGroup.gameObject.SetActive(false);
            }
        }

        // 3. Spazio-tempo e allontanamento cinematografico ad altissima velocità ("Camera sparata nello spazio")
        float startAngleV = currentAngleV;
        float targetAngleVFinal = 36.0f; // Stesso pitch fisso della mappa olografica 3D

        float startDist = currentDistance;
        float endDist = Mathf.Max(startDist * 3.5f, holoMapTransitionDistance);
        float duration = holoMapTransitionDuration;

        // Attiva la polvere cosmica discreta (micro-particelle grigie opache che sfilano accanto alla camera)
        if (SpaceWarpParticlesEffect.Instance != null)
        {
            if (customWarpParticlesSettings)
            {
                SpaceWarpParticlesEffect.Instance.PlayWarpOut(
                    duration,
                    warpParticlesStartDelay,
                    warpFlyOutSpeedMin,
                    warpFlyOutSpeedMax,
                    warpParticlesEmissionRate
                );
            }
            else
            {
                SpaceWarpParticlesEffect.Instance.PlayWarpOut(duration);
            }
        }

        float fadeToBlackDuration = holoMapFadeToBlackDuration;
        float fadeStartTime = Mathf.Max(0f, duration - fadeToBlackDuration);
        bool fadeStarted = false;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Curva di accelerazione esponenziale: accelerazione rapida iniziale, decelerazione morbida in orbita profonda
            float smoothT = Mathf.Pow(t, 2.2f);

            currentDistance = Mathf.Lerp(startDist, endDist, smoothT);
            targetDistance = currentDistance;

            currentAngleV = Mathf.Lerp(startAngleV, targetAngleVFinal, t);
            targetAngleV = currentAngleV;

            UpdateCameraPosition();

            // Verso la fine del volo nello spazio, dissolvenza rapida verso il nero puro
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

        currentDistance = endDist;
        targetDistance = endDist;
        currentAngleV = targetAngleVFinal;
        targetAngleV = targetAngleVFinal;
        UpdateCameraPosition();

        // Assicura la copertura di nero puro al 100% prima del cambio di scena
        if (ScreenFadeOverlay.Instance != null)
        {
            ScreenFadeOverlay.Instance.SetAlpha(1f);
        }

        if (SpaceWarpParticlesEffect.Instance != null)
        {
            SpaceWarpParticlesEffect.Instance.StopWarpImmediate();
        }

        // 4. In pieno nero puro: attiva la Mappa Olografica 3D (posizionata vicina al pianeta per lo zoom di allontanamento)
        if (HolographicMap3DController.Instance != null)
        {
            HolographicMap3DController.Instance.EnterFullscreenMapMode(fadeHUD: false, prepareForEntryZoom: true);
            HolographicMap3DController.Instance.FadeFullscreenHUD(0f, 0f);
        }

        // 5. Mette in pausa il rendering della telecamera del pianeta per azzerare il carico GPU/batteria
        Camera cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.enabled = false;
        }

        _isInHoloMapMode = true;
        _isTransitioningHoloMap = false;
        _isAnimating = false;
        IsInputBlocked = false;

        // 6. Dissolvenza DAL NERO combinata con lo zoom di allontanamento (rimpicciolimento della mappa: veloce poi frena morbida)
        if (HolographicMap3DController.Instance != null)
        {
            float zoomDuration = holoMapTransitionDuration > 0.1f ? holoMapTransitionDuration : 0.95f;
            float fadeInDuration = holoMapFadeInDuration > 0.05f ? holoMapFadeInDuration : 0.45f;
            yield return StartCoroutine(HolographicMap3DController.Instance.PlayEntryZoomRoutine(zoomDuration, fadeInDuration));
        }
        else if (ScreenFadeOverlay.Instance != null)
        {
            yield return StartCoroutine(ScreenFadeOverlay.Instance.FadeFromBlackRoutine(holoMapFadeInDuration));
        }

        // 7. Solo ORA che la mappa 3D è comparsa a schermo, compare dolcemente l'HUD della mappa 3D
        if (HolographicMap3DController.Instance != null)
        {
            HolographicMap3DController.Instance.FadeFullscreenHUD(1f, 0.22f);
        }

        OnHoloMapModeChanged?.Invoke(true);
        Debug.Log($"[PlanetOrbitCamera] Entrato in Mappa Olografica 3D con dissolvenza. Distanza: {endDist:F1}u.");
    }

    private System.Action _onHoloMapReturnCallbacks;
    private bool _restoreHUDOnHoloMapReturn = true;

    /// <summary>
    /// Avvia l'avvicinamento cinematografico tornando all'esatto angolo e distanza dal pianeta pre-transizione.
    /// </summary>
    public void StartTransitionFromHoloMap()
    {
        StartTransitionFromHoloMap(restoreMainHUD: true, onComplete: null);
    }

    /// <summary>
    /// Avvia l'avvicinamento cinematografico tornando all'esatto angolo e distanza dal pianeta pre-transizione.
    /// Supporta la soppressione del ripristino dell'HUD (es. per passaggio diretto alla modalità transito) e callback di fine animazione.
    /// </summary>
    public void StartTransitionFromHoloMap(bool restoreMainHUD, System.Action onComplete = null)
    {
        if (onComplete != null)
        {
            _onHoloMapReturnCallbacks += onComplete;
        }

        if (!restoreMainHUD)
        {
            _restoreHUDOnHoloMapReturn = false;
        }

        bool isCurrentlyInHolo = _isInHoloMapMode || (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen);

        if (!isCurrentlyInHolo && !_isTransitioningHoloMap)
        {
            InvokeReturnCallbacks();
            return;
        }

        if (_isTransitioningHoloMap)
        {
            return;
        }

        if (_savedDistance < 0.1f)
        {
            _savedDistance = (distance > 0.1f ? distance : 5.0f);
        }
        if (Mathf.Abs(_savedAngleH) < 0.001f && Mathf.Abs(_savedAngleV) < 0.001f)
        {
            _savedAngleH = currentAngleH;
            _savedAngleV = currentAngleV;
        }

        _restoreHUDOnHoloMapReturn = restoreMainHUD;
        StartCoroutine(TransitionFromHoloMapRoutine());
    }

    private void InvokeReturnCallbacks()
    {
        var callbacks = _onHoloMapReturnCallbacks;
        _onHoloMapReturnCallbacks = null;
        callbacks?.Invoke();
    }

    private IEnumerator TransitionFromHoloMapRoutine()
    {
        _isTransitioningHoloMap = true;
        _isAnimating = true;
        IsInputBlocked = true;

        // 1. Animazione cinematica di rientro con zoom della Mappa 3D verso il pianeta madre prima della dissolvenza al nero
        if (HolographicMap3DController.Instance != null)
        {
            float zoomDuration = holoMapTransitionDuration > 0.1f ? holoMapTransitionDuration : 0.95f;
            float fadeDuration = holoMapFadeToBlackDuration > 0.05f ? holoMapFadeToBlackDuration : 0.28f;
            yield return StartCoroutine(HolographicMap3DController.Instance.PlayReturnZoomRoutine(zoomDuration, fadeDuration));
        }
        else if (ScreenFadeOverlay.Instance != null)
        {
            yield return StartCoroutine(ScreenFadeOverlay.Instance.FadeToBlackRoutine(holoMapFadeOutDuration));
        }

        // 2. In pieno nero: chiude la Mappa 3D e ripristina la telecamera planetaria in orbita profonda
        // Passiamo restoreMainHUD: false per non far scattare l'HUD prima del completamento del tuffo
        if (HolographicMap3DController.Instance != null)
        {
            HolographicMap3DController.Instance.ExitFullscreenMapMode(restoreMainHUD: false);
        }

        Camera cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.enabled = true;
        }

        currentAngleH = _savedAngleH;
        targetAngleH = _savedAngleH;
        currentAngleV = 36.0f; // Parte dallo stesso pitch della mappa per continuità fluida
        targetAngleV = _savedAngleV;

        float startDist = Mathf.Max(_savedDistance * 3.5f, holoMapTransitionDistance);
        float endDist = _savedDistance;
        currentDistance = startDist;
        targetDistance = endDist;
        UpdateCameraPosition();

        float duration = holoMapTransitionDuration;
        if (SpaceWarpParticlesEffect.Instance != null)
        {
            if (customWarpParticlesSettings)
            {
                SpaceWarpParticlesEffect.Instance.PlayWarpIn(
                    duration,
                    warpParticlesReturnDelay,
                    warpFlyInSpeedMin,
                    warpFlyInSpeedMax,
                    warpParticlesEmissionRate
                );
            }
            else
            {
                SpaceWarpParticlesEffect.Instance.PlayWarpIn(duration);
            }
        }

        // 3. Dissolve dal nero mentre la telecamera si tuffa verso il pianeta
        if (ScreenFadeOverlay.Instance != null)
        {
            ScreenFadeOverlay.Instance.FadeFromBlack(planetFadeInDuration);
        }

        // Tuffo gravitazionale fluido verso il pianeta (decelerazione cubica morbida)
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = 1f - Mathf.Pow(1f - t, 3f);

            currentDistance = Mathf.Lerp(startDist, endDist, smoothT);
            currentAngleV = Mathf.Lerp(36.0f, _savedAngleV, smoothT);
            targetAngleV = currentAngleV;

            UpdateCameraPosition();
            yield return null;
        }

        currentDistance = endDist;
        targetDistance = endDist;
        currentAngleV = _savedAngleV;
        targetAngleV = _savedAngleV;
        UpdateCameraPosition();

        if (SpaceWarpParticlesEffect.Instance != null)
        {
            SpaceWarpParticlesEffect.Instance.StopWarpImmediate();
        }

        // 4. Solo DOPO che la telecamera è atterrata/ritornata in orbita planetaria, l'HUD del pianeta ricompare gradualmente
        if (_restoreHUDOnHoloMapReturn && UIManager.Instance != null && UIManager.Instance.mainHUDGroup != null)
        {
            CanvasGroup hudGroup = UIManager.Instance.mainHUDGroup;
            CanvasGroup energyGroup = null;
            if (UIManager.Instance.mainEnergyButtonObj != null &&
                !UIManager.Instance.mainEnergyButtonObj.transform.IsChildOf(hudGroup.transform))
            {
                energyGroup = UIManager.Instance.mainEnergyButtonObj.GetComponent<CanvasGroup>();
            }

            hudGroup.gameObject.SetActive(true);
            if (energyGroup != null)
            {
                energyGroup.gameObject.SetActive(true);
                energyGroup.alpha = 0f;
            }

            float fadeTimer = 0f;
            float fadeDuration = 0.25f;
            while (fadeTimer < fadeDuration)
            {
                fadeTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(fadeTimer / fadeDuration);
                hudGroup.alpha = Mathf.Lerp(0f, 1f, t);
                if (energyGroup != null) energyGroup.alpha = Mathf.Lerp(0f, 1f, t);
                yield return null;
            }
            hudGroup.alpha = 1f;
            hudGroup.blocksRaycasts = true;
            hudGroup.interactable = true;
            if (energyGroup != null)
            {
                energyGroup.alpha = 1f;
                energyGroup.blocksRaycasts = true;
                energyGroup.interactable = true;
            }
        }

        _isInHoloMapMode = false;
        _isTransitioningHoloMap = false;
        _isAnimating = false;
        IsInputBlocked = false;
        _lastInputTime = Time.time;

        OnHoloMapModeChanged?.Invoke(false);
        Debug.Log("[PlanetOrbitCamera] Rientrato sul Pianeta all'orientamento memorizzato con dissolvenza.");

        InvokeReturnCallbacks();
    }
    #endregion
}
