using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using BreakInfinity;

/// <summary>
/// Gestore del cambio pianeta tramite Wormhole di trasferta in-scene ("Space Inc.").
/// Esegue una transizione cinematica continua in-scene (~11.9s totali senza schermate di caricamento):
/// 1. Apertura del Wormhole (Wormhole_Interstellar 1) a fianco al pianeta + allineamento camera perpendicolare all'anello.
/// 2. Sfilamento dell'anello lungo l'asse normale (senza collisioni), camera che aggira lateralmente il pianeta,
///    avvicinamento obliquo e ingresso nel tunnel dietro la stazione.
/// 3. Attraversamento del tunnel spazio-temporale (~4.5s) con proiezione di stelle e galassie sulla parete interna
///    fino a intravedere il nuovo pianeta e la nuova scena.
/// 4. Uscita dal tunnel, ritorno perpendicolare al nuovo pianeta e avanzamento fino all'ancoraggio orbitale.
/// </summary>
public class InterplanetaryTransitManager : MonoBehaviour
{
    public static InterplanetaryTransitManager Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<InterplanetaryTransitManager>();
                if (_instance == null && Application.isPlaying)
                {
                    GameObject go = new GameObject("[InterplanetaryTransitManager]");
                    _instance = go.AddComponent<InterplanetaryTransitManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static InterplanetaryTransitManager _instance;
    private static bool _isApplicationQuitting = false;

    public const string DEFAULT_WORMHOLE_PREFAB_PATH = "Assets/Prefabs_UI/Space_Structures_Prefabs/Wormhole_Interstellar 1.prefab";
    public const string DEFAULT_SPACE_TEX_RESOURCES_PATH = "Textures/Skybox/CelestsCorps/Sfondo spazio";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapTransitArchitecture()
    {
        if (_isApplicationQuitting) return;

        if (_instance == null)
        {
            _instance = FindFirstObjectByType<InterplanetaryTransitManager>();
            if (_instance == null && Application.isPlaying)
            {
                GameObject go = new GameObject("[InterplanetaryTransitManager]");
                _instance = go.AddComponent<InterplanetaryTransitManager>();
                DontDestroyOnLoad(go);
            }
        }

        Debug.Log("[InterplanetaryTransitManager] Bootstrap Wormhole interplanetario verificato.");
    }

    public event Action OnTransitStarted;
    public event Action OnTransitCompleted;

    [Header("--- RIFERIMENTI UI & PREFAB WORMHOLE ---")]
    [Tooltip("Riferimento opzionale al popup di conferma (se nullo, cerca TransitConfirmationModalUI.Instance).")]
    [SerializeField] private TransitConfirmationModalUI confirmationModalUI;

    [Tooltip("Prefab Wormhole_Interstellar 1 da istanziare (usato senza modificarlo).")]
    [SerializeField] private GameObject wormholePrefab;

    [Header("--- PARAMETRI DI NAVIGAZIONE ---")]
    [SerializeField] private string currentPlanetId = "planet_1";
    [SerializeField] private string targetPlanetId = "planet_2";
    [SerializeField] private float transitDurationSeconds = 0f;
    [SerializeField] private long transitStartTimestampUTC = 0;
    [SerializeField] private GameFlowState flowState = GameFlowState.OrbitingPlanet;

    [Header("--- CINEMATICA WORMHOLE CONTINUA IN-SCENE (~11.9s) ---")]
    [Tooltip("Fase 1: generazione/espansione del Wormhole a fianco al pianeta e posizionamento perpendicolare all'anello.")]
    [SerializeField] private float phase1OpenDuration = 2.2f;

    [Tooltip("Fase 2: sfilamento dell'anello lungo l'asse normale, aggiramento laterale del pianeta e ingresso nella sfera geodetica.")]
    [SerializeField] private float phase2ApproachDuration = 2.8f;

    [Tooltip("Fase 3: durata regolabile dei secondi centrali attraverso il collo relativistico S²×R (default 4.5s).")]
    [Range(1.0f, 30.0f)]
    [SerializeField] private float phase3TunnelDuration = 4.5f;

    [Tooltip("Fase 4: apertura nello spazio piatto di Universo B, allineamento perpendicolare al nuovo pianeta e ancoraggio.")]
    [SerializeField] private float phase4ExitDockDuration = 2.4f;

    [Header("--- OTTICA RELATIVISTICA JAMES–THORNE (WORMHOLE) ---")]
    [Tooltip("Semi-lunghezza normalizzata del collo cilindrico (a / rho). Valori > 0 generano gli anelli concentrici 360° stile Interstellar.")]
    [Range(0.0f, 3.5f)]
    [SerializeField] private float wormholeNeckHalfLengthRatio = WormholeGeodesicLutGenerator.DefaultNeckHalfLengthRatio;

    [Tooltip("Ampiezza normalizzata della zona di transizione della metrica (W / rho).")]
    [Range(0.1f, 1.5f)]
    [SerializeField] private float wormholeTransitionWidthRatio = WormholeGeodesicLutGenerator.DefaultTransitionWidthRatio;

    [Tooltip("Dispersione cromatica RGB lungo la caustica della sfera di fotoni.")]
    [Range(0.0f, 0.06f)]
    [SerializeField] private float wormholeChromaticAberration = 0.015f;

    [Tooltip("Intensità del bagliore relativistico lungo gli anelli di Einstein sulla caustica.")]
    [Range(0.0f, 2.5f)]
    [SerializeField] private float wormholePhotonRingGlow = 0.85f;

    [Tooltip("Risoluzione delle Cubemap dinamiche per la cattura dei due universi (Universo A / B).")]
    [SerializeField] private int wormholeCubemapResolution = WormholeUniverseCapture.DefaultCubemapResolution;

    [Header("--- DIMENSIONAMENTO WORMHOLE ---")]
    [Tooltip("Raggio minimo di riferimento per la stazione se non ci sono ancora moduli/anelli costruiti.")]
    [SerializeField] private float minStationBoundingRadius = 1.45f;

    [Tooltip("Moltiplicatore del raggio stazione per calcolare il raggio della gola del wormhole.")]
    [SerializeField] private float tunnelRadiusMultiplier = 2.65f;

    [Tooltip("Distanza dell'imboccatura del Wormhole dal pianeta di partenza lungo l'asse normale dell'anello.")]
    [SerializeField] private float wormholeMouthDistance = 8.8f;

    [Tooltip("Distorsione gravitazionale dell'Anello di Einstein all'imboccatura del Wormhole.")]
    [SerializeField] private float wormholePeakDistortion = 4.8f;

    [Header("--- DEBUG & OVERRIDE ---")]
    [Tooltip("Se true, consente l'attivazione del Wormhole anche senza raggiungere l'Energy Production Value.")]
    [SerializeField] private bool debugOverridePropulsionComplete = false;
    [SerializeField] private bool overrideWithFixedDuration = false;

    [Header("--- TRAIETTORIA DI RIFERIMENTO ---")]
    [SerializeField] private Vector3 transitFlightDirection = Vector3.forward;
    [SerializeField] private float arrivalApproachDistance = 80f;
    [SerializeField] private float tangentialOffsetDistance = 18.0f;
    [SerializeField] private float verticalOffsetDistance = 5.0f;
    [SerializeField] private bool invertTangentialDirection = false;

    private bool _isLaunchSequenceInProgress = false;
    private bool _arrivalCommittedForCurrentJump = false;
    private GameObject _departurePlanetObj;
    private GameObject _activeWormholeInstance;
    private GameObject _activeExitWormholeInstance;
    private GameObject _activeGeodesicSystemObj;
    private WormholeGeodesicController _activeGeodesicController;
    private WormholeUniverseCapture _activeUniverseCapture;
    private Coroutine _activeJumpCoroutine;

    #region Proprieta' Pubbliche
    public GameFlowState CurrentFlowState => flowState;
    public string CurrentPlanetId => currentPlanetId;
    public string TargetPlanetId => targetPlanetId;
    public long TransitStartTimestampUTC => transitStartTimestampUTC;
    public float TransitDurationSeconds => transitDurationSeconds;
    public bool InTransit => flowState == GameFlowState.InterplanetaryTransit || _isLaunchSequenceInProgress;
    public bool DebugOverridePropulsion => debugOverridePropulsionComplete;
    public bool OverrideWithFixedDuration => overrideWithFixedDuration;
    public float TotalCinematicDuration =>
        Mathf.Max(0.4f, phase1OpenDuration) +
        Mathf.Max(0.4f, phase2ApproachDuration) +
        Mathf.Max(0.8f, phase3TunnelDuration) +
        Mathf.Max(0.4f, phase4ExitDockDuration);

    public float Phase1OpenDuration => phase1OpenDuration;
    public float Phase2ApproachDuration => phase2ApproachDuration;
    public float Phase3TunnelDuration => phase3TunnelDuration;
    public float Phase4ExitDockDuration => phase4ExitDockDuration;

    public void SetPhase3TunnelDuration(float seconds)
    {
        phase3TunnelDuration = Mathf.Clamp(seconds, 0.8f, 60.0f);
    }

    public float WormholeNeckHalfLengthRatio => wormholeNeckHalfLengthRatio;
    public float WormholeTransitionWidthRatio => wormholeTransitionWidthRatio;

    public Vector3 TransitFlightDirection
    {
        get => transitFlightDirection.sqrMagnitude > 0.001f ? transitFlightDirection.normalized : Vector3.forward;
        set => transitFlightDirection = value.sqrMagnitude > 0.001f ? value.normalized : Vector3.forward;
    }
    public float TangentialOffsetDistance => tangentialOffsetDistance;
    public float VerticalOffsetDistance => verticalOffsetDistance;
    public bool InvertTangentialDirection => invertTangentialDirection;

    public void GetTrajectoryAxes(out Vector3 forwardAxis, out Vector3 tangentAxis, out Vector3 upAxis)
    {
        forwardAxis = TransitFlightDirection;
        upAxis = Vector3.up;
        OrbitalStructure station = FindFirstObjectByType<OrbitalStructure>();
        if (station != null && station.orbitAxis.sqrMagnitude > 0.001f)
        {
            upAxis = station.orbitAxis.normalized;
        }

        tangentAxis = Vector3.Cross(upAxis, forwardAxis).normalized;
        if (tangentAxis.sqrMagnitude < 0.001f)
        {
            tangentAxis = Vector3.Cross(Vector3.forward, Vector3.up).normalized;
            if (tangentAxis.sqrMagnitude < 0.001f) tangentAxis = Vector3.right;
        }

        if (invertTangentialDirection)
        {
            tangentAxis = -tangentAxis;
        }
    }

    public Vector3 GetDestinationPoint(float distance = -1f)
    {
        float dist = distance > 0f ? distance : arrivalApproachDistance;
        GetTrajectoryAxes(out Vector3 forwardAxis, out Vector3 tangentAxis, out Vector3 upAxis);
        OrbitalStructure station = FindFirstObjectByType<OrbitalStructure>();
        Vector3 origin = station != null ? station.transform.position : Vector3.zero;
        return origin + (forwardAxis * dist) + (tangentAxis * tangentialOffsetDistance) + (upAxis * verticalOffsetDistance);
    }
    #endregion

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        if (transform.parent == null)
        {
            DontDestroyOnLoad(gameObject);
        }
        _isApplicationQuitting = false;

        if (confirmationModalUI == null)
        {
            confirmationModalUI = FindFirstObjectByType<TransitConfirmationModalUI>(FindObjectsInactive.Include);
        }

        TryResolveWormholePrefab();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (wormholePrefab == null)
        {
            wormholePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(DEFAULT_WORMHOLE_PREFAB_PATH);
        }
    }
#endif

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Start()
    {
        if (flowState == GameFlowState.InterplanetaryTransit)
        {
            flowState = GameFlowState.OrbitingPlanet;
        }

        SetPlanetVisualsActive(true);
        SyncCurrentPlanetVisualsInScene();

        if (TransitUIManager.Instance != null)
        {
            TransitUIManager.Instance.ShowPlanetaryHUD();
        }
    }

    /// <summary>
    /// Compatibilità con salvataggi legacy che potevano risultare in stato InterplanetaryTransit:
    /// risolve immediatamente lo stato in orbita sul pianeta di destinazione.
    /// </summary>
    public static void PerformBootCheck(SaveData data)
    {
        if (data == null) return;

        bool wasInLegacyTransit = data.flowState == GameFlowState.InterplanetaryTransit || data.isTraveling;
        if (!wasInLegacyTransit && !data.isPreparingForLaunch) return;

        if (wasInLegacyTransit)
        {
            if (PlanetManager.Instance != null && PlanetManager.Instance.planets != null && PlanetManager.Instance.planets.Count > 0)
            {
                int targetIdx = !string.IsNullOrEmpty(data.targetPlanetId)
                    ? PlanetManager.Instance.planets.FindIndex(p => p != null && p.planetName.Equals(data.targetPlanetId, StringComparison.OrdinalIgnoreCase))
                    : -1;

                if (targetIdx >= 0)
                {
                    data.currentPlanetIndex = targetIdx;
                }
                else if (data.currentPlanetIndex + 1 < PlanetManager.Instance.planets.Count)
                {
                    data.currentPlanetIndex++;
                }

                var curr = PlanetManager.Instance.planets[Mathf.Clamp(data.currentPlanetIndex, 0, PlanetManager.Instance.planets.Count - 1)];
                if (curr != null && !string.IsNullOrEmpty(curr.planetName))
                {
                    data.currentPlanetId = curr.planetName.ToLowerInvariant();
                }

                if (data.currentPlanetIndex + 1 < PlanetManager.Instance.planets.Count)
                {
                    var next = PlanetManager.Instance.planets[data.currentPlanetIndex + 1];
                    if (next != null && !string.IsNullOrEmpty(next.planetName))
                    {
                        data.targetPlanetId = next.planetName.ToLowerInvariant();
                    }
                }
            }
            else
            {
                data.currentPlanetIndex++;
            }
        }

        data.flowState = GameFlowState.OrbitingPlanet;
        data.transitStartTimestampUTC = 0;
        data.transitDurationSeconds = 0f;
        data.isTraveling = false;
        data.lockedTravelDuration = 0;
        data.isPreparingForLaunch = false;
        data.launchPreparationProgress = "0";
        data.lockedLaunchRequirement = "0";

        if (wasInLegacyTransit && data.currentPlanetIndex > 0 && data.emitterCount <= 0)
        {
            data.emitterCount = GameManager.GetInitialEmitterCountForPlanet(data.currentPlanetIndex);
        }

        SaveManager.Save(data);
    }

    public bool IsPropulsionModuleComplete()
    {
        if (debugOverridePropulsionComplete) return true;
        return PlanetManager.Instance != null && PlanetManager.Instance.IsPreparationComplete();
    }

    /// <summary>
    /// Verifica il requisito di Energy Production Value e apre la modale di conferma per il salto Wormhole.
    /// </summary>
    public bool RequestTransitLaunch()
    {
        if (_isLaunchSequenceInProgress || InTransit)
        {
            return false;
        }

        if (!IsPropulsionModuleComplete())
        {
            Debug.LogWarning("[InterplanetaryTransitManager] Impossibile attivare il Wormhole: Energy Production Value insufficiente.");
            return false;
        }

        PlanetData nextPlanet = PlanetManager.Instance != null ? PlanetManager.Instance.GetNextPlanetData() : null;
        if (nextPlanet == null)
        {
            Debug.LogWarning("[InterplanetaryTransitManager] Nessun pianeta successivo disponibile per il salto Wormhole.");
            return false;
        }

        string targetDisplayName = !string.IsNullOrEmpty(nextPlanet.planetName) ? nextPlanet.planetName : "Nuovo Pianeta";
        if (PlanetManager.Instance != null)
        {
            PlanetData currentPlanet = PlanetManager.Instance.GetCurrentPlanetData();
            if (currentPlanet != null && !string.IsNullOrEmpty(currentPlanet.planetName))
            {
                currentPlanetId = currentPlanet.planetName.ToLowerInvariant();
            }
            targetPlanetId = targetDisplayName.ToLowerInvariant();
        }

        TransitConfirmationModalUI modal = confirmationModalUI != null ? confirmationModalUI : TransitConfirmationModalUI.Instance;
        if (modal != null)
        {
            modal.Show(targetDisplayName, 0f, 0, () =>
            {
                ExecuteTransitLaunch();
            });
            return true;
        }

        ExecuteTransitLaunch();
        return true;
    }

    public bool IsPlayerInHoloMap()
    {
        if (PlanetOrbitCamera.Instance != null && (PlanetOrbitCamera.Instance.IsInHoloMapMode || PlanetOrbitCamera.Instance.IsTransitioningHoloMap))
        {
            return true;
        }
        if (HolographicMap3DController.Instance != null && (HolographicMap3DController.Instance.IsFullscreen || HolographicMap3DController.Instance.IsReturningToPlanet))
        {
            return true;
        }
        return false;
    }

    public void ExecuteTransitLaunch()
    {
        if (flowState == GameFlowState.InterplanetaryTransit || _isLaunchSequenceInProgress)
        {
            return;
        }

        if (PlanetManager.Instance != null && PlanetManager.Instance.GetNextPlanetData() == null && !debugOverridePropulsionComplete)
        {
            return;
        }

        _isLaunchSequenceInProgress = true;

        if (IsPlayerInHoloMap())
        {
            ReturnToPlanetBeforeLaunch(() =>
            {
                ProceedWithTransitLaunch();
            });
            return;
        }

        ProceedWithTransitLaunch();
    }

    private void ReturnToPlanetBeforeLaunch(Action onComplete)
    {
        PlanetOrbitCamera.IsInputBlocked = true;

        CloseAllOverlayPopups();

        if (PlanetOrbitCamera.Instance != null && (PlanetOrbitCamera.Instance.IsInHoloMapMode || PlanetOrbitCamera.Instance.IsTransitioningHoloMap))
        {
            PlanetOrbitCamera.Instance.StartTransitionFromHoloMap(restoreMainHUD: false, onComplete: () =>
            {
                onComplete?.Invoke();
            });
        }
        else if (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen)
        {
            HolographicMap3DController.Instance.ReturnToPlanet(restoreMainHUD: false, onComplete: () =>
            {
                onComplete?.Invoke();
            });
        }
        else
        {
            onComplete?.Invoke();
        }
    }

    private void CloseAllOverlayPopups()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.CloseAllMenusExcept(null);
            if (UIManager.Instance.planetTravelPanel != null)
            {
                UIManager.Instance.planetTravelPanel.SetActive(false);
            }
        }

        PlanetStatusPopup planetPopup = FindFirstObjectByType<PlanetStatusPopup>(FindObjectsInactive.Include);
        if (planetPopup != null)
        {
            planetPopup.ClosePopup();
            if (planetPopup.contentPanel != null)
            {
                planetPopup.contentPanel.SetActive(false);
            }
        }

        SectorDetailPopup sectorPopup = FindFirstObjectByType<SectorDetailPopup>(FindObjectsInactive.Include);
        if (sectorPopup != null && sectorPopup.gameObject.activeInHierarchy)
        {
            sectorPopup.Close(false);
        }
    }

    /// <summary>
    /// Sincronizza esclusivamente le strutture orbitali effettivamente costruite dal giocatore.
    /// Non attiva MAI artificialmente l'Anello Orbitale se non è stato costruito.
    /// </summary>
    public static void SyncBuiltStationVisuals()
    {
        SyncBuiltStationVisuals(OrbitalStationManager.Instance, OrbitalMegastructureManager.Instance);
    }

    /// <summary>
    /// Overload esplicito per sincronizzare una coppia specifica di manager (utile anche nei test EditMode isolati dalla scena aperta).
    /// </summary>
    public static void SyncBuiltStationVisuals(OrbitalStationManager stationMgr, OrbitalMegastructureManager megaMgr)
    {
        StationConstructionVisualController visualCtrl = Application.isPlaying
            ? StationConstructionVisualController.Instance
            : null;

        if (stationMgr != null)
        {
            bool isRingBuilding = stationMgr.IsPieceUnderConstruction("orbital_ring") ||
                                  (visualCtrl != null && visualCtrl.IsPiecePoweringUp("orbital_ring"));

            int highestRingStage = stationMgr.GetHighestBuiltRingStageIndex();
            if (megaMgr != null && !isRingBuilding)
            {
                if (highestRingStage >= 0)
                {
                    megaMgr.UpdateVisuals(highestRingStage);
                }
                else
                {
                    megaMgr.SetStage(-1);
                }
            }

            if (Application.isPlaying)
            {
                bool isDockBuilding = stationMgr.IsPieceUnderConstruction("probe_dock") ||
                                      (visualCtrl != null && visualCtrl.IsPiecePoweringUp("probe_dock"));
                int dockLevel = stationMgr.GetPieceLevel("probe_dock");
                if (OrbitalDockManager.Instance != null && !isDockBuilding)
                {
                    OrbitalDockManager.Instance.UpdateVisuals(dockLevel);
                }

                stationMgr.UpdateAllModuleVisualsInScene();

                if (visualCtrl != null)
                {
                    visualCtrl.SyncActiveConstructionsImmediate();
                }
            }
        }
        else if (megaMgr != null)
        {
            // Senza OrbitalStationManager, preserva strettamente lo stadio già sbloccato (mai forzare max stage se -1)
            if (megaMgr.CurrentActiveStageIndex >= 0 ||
                megaMgr.MaxUnlockedStageIndex >= 0)
            {
                megaMgr.EnsureActiveModelVisible();
            }
            else
            {
                megaMgr.SetStage(-1);
            }
        }
    }

    /// <summary>
    /// Avvia la sequenza cinematica continua in-scene del Wormhole + Tunnel.
    /// </summary>
    public void ProceedWithTransitLaunch()
    {
        CloseAllOverlayPopups();

        _isLaunchSequenceInProgress = true;
        flowState = GameFlowState.InterplanetaryTransit;
        transitStartTimestampUTC = 0;
        transitDurationSeconds = 0f;

        // Mostra esattamente e solo ciò che il giocatore ha costruito
        SyncBuiltStationVisuals();

        PlanetOrbitCamera.IsInputBlocked = true;
        OnTransitStarted?.Invoke();

        if (_activeJumpCoroutine != null)
        {
            StopCoroutine(_activeJumpCoroutine);
        }
        _activeJumpCoroutine = StartCoroutine(WormholeJumpSequenceRoutine());
    }

    #region Calcoli Geometrici Statici (Testabili)
    /// <summary>
    /// Misura il raggio radiale massimo di tutte le strutture orbitali attive sulla stazione
    /// sul piano perpendicolare a ringNormal, senza mai modificare la scala della stazione.
    /// </summary>
    public static float ComputeStationBoundingRadius(OrbitalStructure station, Vector3 ringNormal, float minRadius = 1.45f)
    {
        float maxRadial = minRadius;
        if (station == null) return maxRadial;

        Vector3 normal = ringNormal.sqrMagnitude > 0.0001f ? ringNormal.normalized : station.transform.up.normalized;
        Vector3 center = station.transform.position;

        Renderer[] renderers = station.GetComponentsInChildren<Renderer>(false);
        if (renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;

                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 0.00001f) continue;

                Vector3 ext = b.extents;
                Vector3 bCenter = b.center;

                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = bCenter + new Vector3(ext.x * sx, ext.y * sy, ext.z * sz);
                            Vector3 radial = Vector3.ProjectOnPlane(corner - center, normal);
                            float dist = radial.magnitude;
                            if (dist > maxRadial) maxRadial = dist;
                        }
                    }
                }
            }
        }

        return maxRadial;
    }

    public static float ComputeTunnelRadius(float stationRadius, float multiplier = 2.65f)
    {
        return Mathf.Max(3.6f, stationRadius * Mathf.Max(1.6f, multiplier));
    }

    public static float ComputeWormholePrefabScale(float tunnelRadius)
    {
        // Nel prefab Wormhole_Interstellar 1, Wormhole_Sphere ha raggio geometrico 0.5
        return Mathf.Max(1.0f, tunnelRadius * 2.0f);
    }

    public static Vector3 ComputeObliqueTunnelCameraOffset(
        float tunnelRadius,
        float followDist,
        Vector3 lateralAxis,
        Vector3 upAxis)
    {
        // Offset radiale obliquo marcato dentro il tunnel (mantenuto < 0.65 R per restare ben dentro la parete)
        // così la camera inquadra la stazione di scorcio verso la parete curva anziché puntare al foro circolare d'uscita
        float lat = tunnelRadius * 0.50f;
        float up = tunnelRadius * 0.28f;
        return (lateralAxis.normalized * lat) + (upAxis.normalized * up);
    }

    public static Vector3 ComputePhase2CameraPosition(
        float u,
        Vector3 camPerpPos,
        Vector3 camTunnelEntryPos,
        Vector3 planetPos,
        Vector3 travelAxis,
        Vector3 lateralAxis,
        Vector3 upAxis,
        float sidestepClearance,
        float mouthDistance,
        float minPlanetClearance)
    {
        float clampedU = Mathf.Clamp01(u);
        Vector3 p0 = camPerpPos;
        Vector3 p1 = planetPos - (travelAxis * 1.2f) + (lateralAxis * sidestepClearance) + (upAxis * (sidestepClearance * 0.28f));
        Vector3 p2 = planetPos + (travelAxis * Mathf.Max(2.0f, mouthDistance - 2.6f)) + (lateralAxis * (sidestepClearance * 0.72f)) + (upAxis * (sidestepClearance * 0.22f));
        Vector3 p3 = camTunnelEntryPos;

        float inv = 1f - clampedU;
        Vector3 pos =
            (inv * inv * inv) * p0 +
            (3f * inv * inv * clampedU) * p1 +
            (3f * inv * clampedU * clampedU) * p2 +
            (clampedU * clampedU * clampedU) * p3;

        // Garanzia geometrica anti-attraversamento del pianeta
        Vector3 fromPlanet = pos - planetPos;
        float distFromPlanet = fromPlanet.magnitude;
        if (distFromPlanet < minPlanetClearance)
        {
            Vector3 pushDir = fromPlanet.sqrMagnitude > 0.0001f ? fromPlanet.normalized : lateralAxis;
            pos = planetPos + pushDir * minPlanetClearance;
        }

        return pos;
    }
    #endregion

    private IEnumerator WormholeJumpSequenceRoutine()
    {
        _arrivalCommittedForCurrentJump = false;
        EnsureDeparturePlanetReference();
        OrbitalStructure station = FindFirstObjectByType<OrbitalStructure>();
        Camera mainCam = PlanetOrbitCamera.Instance != null
            ? PlanetOrbitCamera.Instance.GetComponent<Camera>()
            : Camera.main;

        // Ferma eventuali particelle residue da transizioni precedenti (es. HoloMap) senza creare un nuovo oggetto
        SpaceWarpParticlesEffect existingWarp = FindFirstObjectByType<SpaceWarpParticlesEffect>();
        if (existingWarp != null)
        {
            existingWarp.StopWarpImmediate();
        }
        if (SpaceTransitBackgroundController.Instance != null)
        {
            SpaceTransitBackgroundController.Instance.SetTransitMode(false, 0f);
        }

        // Assicura assenza di schermo nero
        if (ScreenFadeOverlay.Instance != null)
        {
            ScreenFadeOverlay.Instance.SetAlpha(0f);
        }

        // Nascondi HUD planetaria e indicatore base per lasciare il campo cinematografico pulito
        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetHUDVisibility(false, 0.25f);
        }
        SetBaseIndicatorActive(false);

        if (PlanetOrbitCamera.Instance != null)
        {
            PlanetOrbitCamera.Instance.SetTransitCameraMode(true);
            PlanetOrbitCamera.Instance.BeginExternalCinematic();
        }

        // Riferimenti posizionali di partenza (NON tocchiamo mai la scala della stazione!)
        Vector3 planetStartPos = _departurePlanetObj != null ? _departurePlanetObj.transform.position : Vector3.zero;
        Vector3 stationStartPos = station != null ? station.transform.position : planetStartPos;
        Quaternion stationStartRot = station != null ? station.transform.rotation : Quaternion.identity;
        bool isDetachedDeparture = Vector3.Distance(stationStartPos, planetStartPos) > 0.5f;

        Vector3 camStartPos = mainCam != null ? mainCam.transform.position : (stationStartPos - Vector3.forward * 5.5f);
        Quaternion camStartRot = mainCam != null ? mainCam.transform.rotation : Quaternion.identity;

        // Calcolo asse perpendicolare all'anello della stazione (in AAA_Orbital_Structures l'anello giace nel piano locale XZ -> normal = transform.up)
        Vector3 travelAxis;
        if (station != null)
        {
            Vector3 ringNormal = station.transform.up.normalized;
            if (isDetachedDeparture)
            {
                Vector3 awayFromPlanet = (stationStartPos - planetStartPos).normalized;
                travelAxis = Vector3.Dot(ringNormal, awayFromPlanet) >= 0f ? ringNormal : -ringNormal;
            }
            else
            {
                Vector3 camToStation = stationStartPos - camStartPos;
                if (camToStation.sqrMagnitude > 0.001f && Vector3.Dot(ringNormal, camToStation) < 0f)
                {
                    ringNormal = -ringNormal;
                }
                travelAxis = ringNormal;
            }
        }
        else
        {
            travelAxis = mainCam != null ? mainCam.transform.forward.normalized : Vector3.forward;
        }

        // Sospendiamo la rivoluzione orbitale mantenendo l'orientamento esatto di partenza
        if (station != null)
        {
            station.StartTransitCruise();
            station.transform.position = stationStartPos;
            station.transform.rotation = stationStartRot;
        }

        // Base ortonormale stabile (lateralAxis, upAxis, travelAxis)
        Vector3 upProj = Vector3.ProjectOnPlane(Vector3.up, travelAxis);
        if (upProj.sqrMagnitude < 0.01f)
        {
            upProj = Vector3.ProjectOnPlane(mainCam != null ? mainCam.transform.up : Vector3.forward, travelAxis);
        }
        if (upProj.sqrMagnitude < 0.01f) upProj = Vector3.forward;
        Vector3 upAxis = upProj.normalized;

        Vector3 lateralAxis = Vector3.Cross(upAxis, travelAxis).normalized;
        if (Vector3.Dot(lateralAxis, camStartPos - stationStartPos) < 0f)
        {
            lateralAxis = -lateralAxis;
        }

        // Dimensionamento dinamico su tutte le strutture orbitali costruite (senza scalarle)
        float departurePlanetRadius = MeasurePlanetRadius(_departurePlanetObj);
        float stationRadius = ComputeStationBoundingRadius(station, travelAxis, minStationBoundingRadius);
        float tunnelRadius = ComputeTunnelRadius(stationRadius, tunnelRadiusMultiplier);
        float wormholeScale = ComputeWormholePrefabScale(tunnelRadius);

        // Distanza perpendicolare di Fase 1 (inquadratura completa del cerchio con il pianeta al centro)
        float camPerpDist = !isDetachedDeparture
            ? Mathf.Max(5.8f, stationRadius * 4.0f, departurePlanetRadius * 4.6f)
            : Mathf.Clamp(stationRadius * 3.5f, 3.2f, Mathf.Max(3.2f, Vector3.Distance(stationStartPos, planetStartPos) - departurePlanetRadius - 0.8f));

        Vector3 camPerpPos = stationStartPos - (travelAxis * camPerpDist);
        Quaternion camPerpRot = Quaternion.LookRotation(travelAxis, upAxis);

        // Posizione imboccatura Wormhole davanti lungo l'asse normale (nessuna collisione col pianeta)
        float effectiveMouthDist = Mathf.Max(wormholeMouthDistance, departurePlanetRadius * 3.0f + tunnelRadius * 1.25f);
        Vector3 wormholeMouthPos = stationStartPos + (travelAxis * effectiveMouthDist);
        Vector3 wormholeSphereCenter = wormholeMouthPos + (travelAxis * tunnelRadius);

        // Istanziazione del prefab originale Wormhole_Interstellar 1 senza modificarlo
        GameObject entranceWormhole = InstantiateWormholeInstance(wormholeSphereCenter);
        _activeWormholeInstance = entranceWormhole;
        GravityDistortionController entranceDistortion = entranceWormhole != null
            ? entranceWormhole.GetComponentInChildren<GravityDistortionController>(true)
            : null;

        if (entranceWormhole != null)
        {
            entranceWormhole.transform.localScale = Vector3.one * 0.05f;
        }
        if (entranceDistortion != null)
        {
            entranceDistortion.useFixedDistortion = true;
            entranceDistortion.fixedDistortion = 0.05f;
        }

        // Pre-calcolo posa finale d'arrivo per allineare 1:1 CubemapB al Pianeta B reale in Fase 4
        int departurePlanetIdx = PlanetManager.Instance != null ? PlanetManager.Instance.currentPlanetIndex : 0;
        PlanetData departurePlanetData = PlanetManager.Instance != null ? PlanetManager.Instance.GetCurrentPlanetData() : null;
        PlanetData arrivalPlanetData = PlanetManager.Instance != null ? PlanetManager.Instance.GetNextPlanetData() : null;
        int arrivalPlanetIdx = PlanetManager.Instance != null && PlanetManager.Instance.planets != null && PlanetManager.Instance.planets.Count > 0
            ? Mathf.Min(departurePlanetIdx + 1, PlanetManager.Instance.planets.Count - 1)
            : departurePlanetIdx + 1;

        PlanetVisualData departureVisualData = departurePlanetData != null ? departurePlanetData.visualData : null;
        PlanetVisualData arrivalVisualData = arrivalPlanetData != null ? arrivalPlanetData.visualData : departureVisualData;

        float arrivalPlanetRadiusPreview = arrivalVisualData != null && arrivalVisualData.radius > 0.1f
            ? arrivalVisualData.radius * (arrivalVisualData.hasAtmosphere ? Mathf.Max(1f, arrivalVisualData.atmosphereHeight) : 1f)
            : departurePlanetRadius;

        bool isDetachedArrival = arrivalVisualData != null && arrivalVisualData.stationMode == OrbitalStationMode.DetachedSatellite;
        float finalOrbitDistPreview = GetFinalOrbitCameraDistance(stationRadius, arrivalPlanetRadiusPreview, isDetachedArrival);
        float arrivalDetachedOffset = isDetachedArrival
            ? OrbitalStructure.GetEffectiveDetachedOrbitDistance(arrivalVisualData)
            : 0f;
        float finalCameraDistToPlanet = arrivalDetachedOffset + finalOrbitDistPreview;
        float phase4TravelDist = Mathf.Max(5.5f, arrivalPlanetRadiusPreview * 3.0f);
        float phase4CameraStartDist = finalCameraDistToPlanet + phase4TravelDist;

        // Cattura dinamica dei due universi reali in CubemapA (da wormholeSphereCenter) e CubemapB (dal punto di arrivo Fase 4)
        CreateOrResetGeodesicSystem(
            wormholeSphereCenter,
            planetStartPos - (travelAxis * phase4CameraStartDist),
            planetStartPos,
            departureVisualData,
            departurePlanetIdx,
            arrivalVisualData,
            arrivalPlanetIdx,
            station,
            entranceWormhole);

        if (_activeGeodesicController != null && entranceWormhole != null)
        {
            _activeGeodesicController.AttachPortalToWormholeSphere(entranceWormhole);
        }

        // =========================================================================
        // FASE 1: GENERAZIONE/ESPANSIONE WORMHOLE + CAMERA PERPENDICOLARE ALL'ANELLO
        // =========================================================================
        Vector3 camStartDir = (camStartPos - stationStartPos).sqrMagnitude > 0.001f
            ? (camStartPos - stationStartPos).normalized
            : -travelAxis;
        if (Vector3.Dot(camStartDir, -travelAxis) < -0.98f)
        {
            camStartDir = (camStartDir + lateralAxis * 0.16f).normalized;
        }
        float camStartDist = Mathf.Max(1.5f, Vector3.Distance(camStartPos, stationStartPos));
        Vector3 camStartLookTarget = camStartPos + (camStartRot * Vector3.forward) * camStartDist;

        float dur1 = Mathf.Max(0.4f, phase1OpenDuration);
        float elapsed = 0f;
        while (elapsed < dur1)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur1);

            // Il Wormhole cresce nella prima parte della fase, ben visibile a fianco al pianeta
            float whT = Mathf.Clamp01(u / 0.72f);
            float whEase = 1f - Mathf.Pow(1f - whT, 3f);
            float currentWormholeScale = Mathf.Lerp(0.05f, wormholeScale, whEase);
            if (entranceWormhole != null)
            {
                entranceWormhole.transform.localScale = Vector3.one * currentWormholeScale;
            }
            if (entranceDistortion != null)
            {
                entranceDistortion.fixedDistortion = Mathf.Lerp(0.05f, wormholePeakDistortion * 0.65f, whEase);
            }

            // La camera si porta sul piano perpendicolare all'anello (con il pianeta al centro)
            float camT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.15f) / 0.85f));
            Vector3 camPos = camPerpPos;
            if (mainCam != null)
            {
                Vector3 dir = Vector3.Slerp(camStartDir, -travelAxis, camT).normalized;
                float dist = Mathf.Lerp(camStartDist, camPerpDist, camT);
                camPos = stationStartPos + dir * dist;

                // Sicurezza per non intersecare il pianeta durante l'orbita della camera
                float minSafeDist = departurePlanetRadius + 1.4f;
                Vector3 fromPlanet = camPos - planetStartPos;
                if (fromPlanet.magnitude < minSafeDist)
                {
                    camPos = planetStartPos + (fromPlanet.sqrMagnitude > 0.001f ? fromPlanet.normalized : lateralAxis) * minSafeDist;
                }

                Vector3 lookTarget = Vector3.Lerp(camStartLookTarget, stationStartPos, camT);
                Vector3 lookFwd = (lookTarget - camPos).sqrMagnitude > 0.0001f ? (lookTarget - camPos).normalized : travelAxis;
                Quaternion rot = Quaternion.LookRotation(lookFwd, Vector3.Slerp(camStartRot * Vector3.up, upAxis, camT));

                mainCam.transform.position = camPos;
                mainCam.transform.rotation = rot;
            }

            if (_activeGeodesicController != null)
            {
                float currentSphereRadius = Mathf.Max(0.1f, currentWormholeScale * 0.5f);
                float distToSphere = Vector3.Distance(camPos, wormholeSphereCenter);
                float rRatio = Mathf.Max(1.0f, distToSphere / currentSphereRadius);
                float lCam = WormholeGeodesicLutGenerator.RadiusToNegativeCameraL(
                    rRatio,
                    WormholeGeodesicLutGenerator.DefaultThroatRadiusRatio,
                    wormholeNeckHalfLengthRatio,
                    wormholeTransitionWidthRatio);
                Vector3 axisToSphere = (wormholeSphereCenter - camPos).sqrMagnitude > 0.0001f
                    ? (wormholeSphereCenter - camPos).normalized
                    : travelAxis;
                _activeGeodesicController.UpdateOpticalState(
                    lCam, axisToSphere, camPos,
                    wormholeNeckHalfLengthRatio, wormholeTransitionWidthRatio,
                    wormholeChromaticAberration, wormholePhotonRingGlow);
            }

            yield return null;
        }

        if (mainCam != null)
        {
            mainCam.transform.position = camPerpPos;
            mainCam.transform.rotation = camPerpRot;
        }
        if (entranceWormhole != null)
        {
            entranceWormhole.transform.localScale = Vector3.one * wormholeScale;
        }

        // =========================================================================
        // FASE 2: ANELLO SFILA LUNGO L'ASSE, CAMERA AGGIRA IL PIANETA E ENTRA NELLA SFERA
        // =========================================================================
        float camTunnelFollowDist = Mathf.Max(3.8f, stationRadius * 2.65f);
        Vector3 obliqueOffset = ComputeObliqueTunnelCameraOffset(tunnelRadius, camTunnelFollowDist, lateralAxis, upAxis);

        Vector3 stationPhase2End = wormholeMouthPos + travelAxis * (camTunnelFollowDist + 0.65f);
        Vector3 camPhase2End = stationPhase2End - (travelAxis * camTunnelFollowDist) + obliqueOffset;

        float sidestepClearance = Mathf.Max(departurePlanetRadius + 2.5f, 3.6f);
        float minPlanetClearance = departurePlanetRadius + 1.6f;

        bool geodesicSkyActivated = false;
        Vector3 handoffStartForward = travelAxis;
        float handoffStartU = 0.7f;
        float handoffTriggerDist = -Mathf.Max(0.8f, stationRadius * 0.9f);
        float lastPhase2LCam = -wormholeNeckHalfLengthRatio * 0.65f;
        float dur2 = Mathf.Max(0.4f, phase2ApproachDuration);
        elapsed = 0f;

        while (elapsed < dur2)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float u = Mathf.Clamp01(elapsed / dur2);

            // L'anello accelera dolcemente lungo l'asse normale (velocità continua verso la gola)
            float sCurve = u * u * (1.5f - 0.5f * u);
            Vector3 stationPos = Vector3.Lerp(stationStartPos, stationPhase2End, sCurve);
            if (station != null)
            {
                station.transform.position = stationPos;
            }

            // La camera aggira lateralmente il pianeta, inquadra sempre la stazione, poi si avvicina obliquamente
            Vector3 camPos = camPerpPos;
            if (mainCam != null)
            {
                camPos = ComputePhase2CameraPosition(
                    u,
                    camPerpPos,
                    camPhase2End,
                    planetStartPos,
                    travelAxis,
                    lateralAxis,
                    upAxis,
                    sidestepClearance,
                    effectiveMouthDist,
                    minPlanetClearance);

                float lookU = Mathf.SmoothStep(0.45f, 1.0f, u);
                Vector3 lookTarget = stationPos + (travelAxis * Mathf.Lerp(0f, 0.25f, lookU)) - (lateralAxis * (tunnelRadius * 0.08f * lookU));
                Vector3 lookDir = (lookTarget - camPos).sqrMagnitude > 0.0001f ? (lookTarget - camPos).normalized : travelAxis;

                mainCam.transform.position = camPos;
                mainCam.transform.rotation = Quaternion.LookRotation(lookDir, upAxis);
            }

            // Prima che la stazione entri dentro Wormhole_Sphere, passiamo senza stacco alla Cupola Geodetica 360°
            // (angolo critico identico alla sfera 3D, nessuna parete fisica né occlusione della stazione)
            float distPastMouth = Vector3.Dot(stationPos - wormholeMouthPos, travelAxis);
            if (!geodesicSkyActivated && distPastMouth >= handoffTriggerDist)
            {
                geodesicSkyActivated = true;
                handoffStartU = Mathf.Min(0.95f, u);
                Vector3 dirToSphere = wormholeSphereCenter - camPos;
                handoffStartForward = dirToSphere.sqrMagnitude > 0.0001f ? dirToSphere.normalized : travelAxis;

                if (entranceWormhole != null)
                {
                    Transform sphereChild = entranceWormhole.transform.Find("Wormhole_Sphere");
                    if (sphereChild != null) sphereChild.gameObject.SetActive(false);
                    ConfigureRuntimeEinsteinRingCutout(entranceWormhole, 0.248f, 0.02f);
                }
                if (entranceDistortion != null)
                {
                    entranceDistortion.fixedDistortion = wormholePeakDistortion;
                }
                if (_activeGeodesicController != null)
                {
                    _activeGeodesicController.SetGeodesicSkyActive(true);
                }
            }

            if (geodesicSkyActivated && entranceWormhole != null)
            {
                float ringAlignT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((distPastMouth + 1.0f) / 1.6f));
                entranceWormhole.transform.position = Vector3.Lerp(wormholeSphereCenter, wormholeMouthPos, ringAlignT);

                float camPastMouth = Vector3.Dot(camPos - wormholeMouthPos, travelAxis);
                if (entranceDistortion != null)
                {
                    float distBeforeMouth = Mathf.Max(0f, -camPastMouth);
                    float lensFade = Mathf.Clamp01(distBeforeMouth / 2.2f);
                    entranceDistortion.fixedDistortion = wormholePeakDistortion * lensFade;
                }
            }

            if (_activeGeodesicController != null)
            {
                float camAxialFromCenter = Vector3.Dot(camPos - wormholeSphereCenter, travelAxis);
                float lCam;
                if (camAxialFromCenter < -tunnelRadius)
                {
                    float distToSphere = Vector3.Distance(camPos, wormholeSphereCenter);
                    float rRatio = Mathf.Max(1.0f, distToSphere / tunnelRadius);
                    lCam = WormholeGeodesicLutGenerator.RadiusToNegativeCameraL(
                        rRatio,
                        WormholeGeodesicLutGenerator.DefaultThroatRadiusRatio,
                        wormholeNeckHalfLengthRatio,
                        wormholeTransitionWidthRatio);
                }
                else
                {
                    float insideT = Mathf.InverseLerp(-tunnelRadius, 0f, camAxialFromCenter);
                    lCam = Mathf.Lerp(-wormholeNeckHalfLengthRatio, -wormholeNeckHalfLengthRatio * 0.65f, insideT);
                }
                lastPhase2LCam = lCam;

                Vector3 whForward;
                if (!geodesicSkyActivated)
                {
                    Vector3 toSphere = wormholeSphereCenter - camPos;
                    whForward = toSphere.sqrMagnitude > 0.0001f ? toSphere.normalized : travelAxis;
                }
                else
                {
                    float alignFwdT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(handoffStartU, 1.0f, u));
                    whForward = Vector3.Slerp(handoffStartForward, travelAxis, alignFwdT).normalized;
                }

                // Rampa fluida pre-ingresso su Wormhole_Sphere: allinea il raggio di Universe B a psi_crit (1.0)
                // e azzera il rim Fresnel prima dello switch alla Cupola 360° per eliminare ogni stacco visivo.
                float preHandoffBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(handoffTriggerDist - 3.2f, handoffTriggerDist, distPastMouth));
                float edgePsiFactor = Mathf.Lerp(1.06f, 1.0f, preHandoffBlend);
                float rimIntensity = Mathf.Lerp(1.1f, 0.0f, preHandoffBlend);

                _activeGeodesicController.UpdateOpticalState(
                    lCam, whForward, camPos,
                    wormholeNeckHalfLengthRatio, wormholeTransitionWidthRatio,
                    wormholeChromaticAberration, wormholePhotonRingGlow,
                    edgePsiFactor, rimIntensity);
            }

            yield return null;
        }

        // =========================================================================
        // FASE 3: ATTRAVERSAMENTO RELATIVISTICO S²×R SENZA PARETI (DURATA REGOLABILE)
        // =========================================================================
        CleanupEntranceWormholeOnly();
        if (_activeGeodesicController != null)
        {
            _activeGeodesicController.SetGeodesicSkyActive(true);
        }

        // Nascondiamo il pianeta fisico durante la traversata interna del collo:
        // entrambi i pianeti reali (A alle spalle, B davanti) sono visibili attraverso le due Cubemap geodetiche.
        if (_departurePlanetObj != null)
        {
            _departurePlanetObj.SetActive(false);
        }

        // Posizionamento continuo verso il punto di arrivo Fase 4 (allineato esattamente a capturePosB)
        float camEndAxialPhase3 = -phase4CameraStartDist;
        Vector3 camPhase3End = planetStartPos + (travelAxis * camEndAxialPhase3);
        Vector3 stationPhase3End = camPhase3End + (travelAxis * camTunnelFollowDist);
        Vector3 stationPhase3Start = stationPhase3End - (travelAxis * Mathf.Max(22f, tunnelRadius * 6.5f));

        if (station != null)
        {
            station.transform.position = stationPhase3Start;
        }
        if (mainCam != null)
        {
            Vector3 cStart = stationPhase3Start - (travelAxis * camTunnelFollowDist) + obliqueOffset;
            Vector3 lStart = stationPhase3Start + (travelAxis * 0.25f) - (lateralAxis * (tunnelRadius * 0.08f));
            mainCam.transform.position = cStart;
            mainCam.transform.rotation = Quaternion.LookRotation((lStart - cStart).normalized, upAxis);
        }

        float dur3 = Mathf.Max(0.8f, phase3TunnelDuration);

        float phase3StartL = Mathf.Min(lastPhase2LCam, -wormholeNeckHalfLengthRatio * 0.5f);
        float phase3MidL = wormholeNeckHalfLengthRatio;
        float phase3EndL = Mathf.Max(14.0f, wormholeNeckHalfLengthRatio + 12.0f);
        bool arrivalCommitted = false;

        elapsed = 0f;
        while (elapsed < dur3)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float u = Mathf.Clamp01(elapsed / dur3);

            // Progressione fluida lungo il collo cilindrico (70% nel collo per ammirare anelli 360° e crescita Pianeta B,
            // poi accelerazione fluida nella svasatura di uscita verso lo spazio piatto di Universo B)
            float lCam;
            if (u < 0.70f)
            {
                float neckU = u / 0.70f;
                lCam = Mathf.Lerp(phase3StartL, phase3MidL, neckU);
            }
            else
            {
                float flareU = (u - 0.70f) / 0.30f;
                float flareEase = flareU * flareU * (3f - 2f * flareU);
                lCam = Mathf.Lerp(phase3MidL, phase3EndL, flareEase);
            }

            // Quando l_cam attraversa 0 (metà gola), scambiamo in background i dati del pianeta di arrivo
            // senza alcun taglio visivo della camera (il pianeta fisico resta nascosto fino all'apertura in Fase 4)
            if (!arrivalCommitted && lCam >= 0f)
            {
                arrivalCommitted = true;
                CommitPlanetDataAndVisualsForArrival(station, planetStartPos, keepPlanetHidden: true);
            }

            float travelT = Mathf.Lerp(u, Mathf.SmoothStep(0f, 1f, u), 0.35f);
            Vector3 stationPos = Vector3.Lerp(stationPhase3Start, stationPhase3End, travelT);
            if (station != null)
            {
                station.transform.position = stationPos;
            }

            // Nell'ultimo quarto della traversata, la camera si riallinea sull'asse esatto di capturePosB
            float centerAlignT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 1.0f, u));
            Vector3 currentOblique = Vector3.Lerp(obliqueOffset, Vector3.zero, centerAlignT);

            Vector3 camPos = stationPos - (travelAxis * camTunnelFollowDist) + currentOblique;
            if (mainCam != null)
            {
                Vector3 obliqueLook = stationPos + (travelAxis * 0.25f) - (lateralAxis * (tunnelRadius * 0.08f));
                Vector3 alignedLook = planetStartPos;
                Vector3 lookTarget = Vector3.Lerp(obliqueLook, alignedLook, centerAlignT);
                Vector3 lookDir = (lookTarget - camPos).sqrMagnitude > 0.0001f ? (lookTarget - camPos).normalized : travelAxis;

                mainCam.transform.position = camPos;
                mainCam.transform.rotation = Quaternion.LookRotation(lookDir, upAxis);
            }

            if (_activeGeodesicController != null)
            {
                _activeGeodesicController.UpdateOpticalState(
                    lCam, travelAxis, camPos,
                    wormholeNeckHalfLengthRatio, wormholeTransitionWidthRatio,
                    wormholeChromaticAberration, wormholePhotonRingGlow);
            }

            yield return null;
        }

        if (!arrivalCommitted)
        {
            CommitPlanetDataAndVisualsForArrival(station, planetStartPos, keepPlanetHidden: true);
        }

        // =========================================================================
        // FASE 4: APERTURA NELLO SPAZIO PIATTO B & ANCORAGGIO AL NUOVO PIANETA 3D
        // =========================================================================
        GetArrivalDockPose(station, travelAxis, upAxis, planetStartPos, isDetachedDeparture,
            out Vector3 dockTargetPos, out Quaternion dockTargetRot, out float arrivalPlanetRadius);

        // Attiva il vero Pianeta 3D di destinazione esattamente sovrapposto a CubemapB (zero stacchi)
        if (_departurePlanetObj != null)
        {
            _departurePlanetObj.transform.position = planetStartPos;
            _departurePlanetObj.SetActive(true);
        }

        Vector3 stationPhase4Start = stationPhase3End;
        bool arrivedDetached = PlanetManager.Instance != null &&
            PlanetManager.Instance.GetCurrentPlanetData()?.visualData?.stationMode == OrbitalStationMode.DetachedSatellite;
        float finalOrbitDist = GetFinalOrbitCameraDistance(stationRadius, arrivalPlanetRadius, arrivedDetached);
        Vector3 camPhase4End = dockTargetPos - (travelAxis * finalOrbitDist);
        float camStartAxial = Vector3.Dot(camPhase3End - dockTargetPos, travelAxis);
        float camEndAxial = -finalOrbitDist;

        bool geodesicSkyClosed = false;
        float dur4 = Mathf.Max(0.4f, phase4ExitDockDuration);
        elapsed = 0f;

        while (elapsed < dur4)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur4);

            // La stazione avanza dolcemente fino ad ancorarsi al nuovo pianeta (completa al ~92% della fase)
            float dockT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.92f));
            Vector3 stationPos = Vector3.Lerp(stationPhase4Start, dockTargetPos, dockT);
            Quaternion stationRot = Quaternion.Slerp(stationStartRot, dockTargetRot, dockT);
            if (station != null)
            {
                station.transform.position = stationPos;
                station.transform.rotation = stationRot;
            }

            // La camera avanza perpendicolare dietro la stazione fino alla distanza orbitale finale
            float camAxialT = Mathf.SmoothStep(0f, 1f, u);
            float camAxial = Mathf.Lerp(camStartAxial, camEndAxial, camAxialT);
            Vector3 camPos = dockTargetPos + (travelAxis * camAxial);

            if (mainCam != null)
            {
                Vector3 lookDir = (dockTargetPos - camPos).sqrMagnitude > 0.0001f ? (dockTargetPos - camPos).normalized : travelAxis;
                mainCam.transform.position = camPos;
                mainCam.transform.rotation = Quaternion.LookRotation(lookDir, upAxis);
            }

            if (!geodesicSkyClosed)
            {
                if (u >= 0.22f)
                {
                    geodesicSkyClosed = true;
                    CleanupGeodesicSystem();
                }
                else if (_activeGeodesicController != null)
                {
                    float flatT = u / 0.22f;
                    float lCam = Mathf.Lerp(phase3EndL, WormholeGeodesicLutGenerator.DefaultMaxCameraL, flatT);
                    _activeGeodesicController.UpdateOpticalState(
                        lCam, travelAxis, camPos,
                        wormholeNeckHalfLengthRatio, wormholeTransitionWidthRatio,
                        wormholeChromaticAberration, wormholePhotonRingGlow);
                }
            }

            yield return null;
        }

        CleanupGeodesicSystem();

        if (mainCam != null)
        {
            mainCam.transform.position = camPhase4End;
            mainCam.transform.rotation = Quaternion.LookRotation(travelAxis, upAxis);
        }

        FinalizeArrivalAndResumeOrbit(station, dockTargetPos, dockTargetRot, restoreImmediateCamera: false);
    }

    private void CommitPlanetDataAndVisualsForArrival(OrbitalStructure station, Vector3 planetPos, bool keepPlanetHidden = false)
    {
        _arrivalCommittedForCurrentJump = true;
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.isTraveling = false;
            PlanetManager.Instance.currentLockedDuration = 0;
            PlanetManager.Instance.isPreparingForLaunch = false;
            PlanetManager.Instance.launchPreparationProgress = 0;
            PlanetManager.Instance.lockedLaunchRequirement = 0;

            if (PlanetManager.Instance.planets != null && PlanetManager.Instance.planets.Count > 0)
            {
                PlanetManager.Instance.currentPlanetIndex = Mathf.Min(
                    PlanetManager.Instance.currentPlanetIndex + 1,
                    PlanetManager.Instance.planets.Count - 1
                );

                PlanetData curr = PlanetManager.Instance.GetCurrentPlanetData();
                if (curr != null && !string.IsNullOrEmpty(curr.planetName))
                {
                    currentPlanetId = curr.planetName.ToLowerInvariant();
                }

                PlanetData next = PlanetManager.Instance.GetNextPlanetData();
                targetPlanetId = (next != null && !string.IsNullOrEmpty(next.planetName))
                    ? next.planetName.ToLowerInvariant()
                    : currentPlanetId;
            }
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.PerformPlanetChangeReset();
            int currentPlanetIdx = PlanetManager.Instance != null ? PlanetManager.Instance.currentPlanetIndex : 1;
            GameManager.Instance.OverrideEmitterCount(GameManager.GetInitialEmitterCountForPlanet(currentPlanetIdx));
        }

        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.UpdatePlanetMusic();
            PlanetManager.Instance.NotifyPlanetChanged();
        }

        SyncBuiltStationVisuals();

        if (_departurePlanetObj != null)
        {
            _departurePlanetObj.transform.position = planetPos;
            _departurePlanetObj.SetActive(!keepPlanetHidden);
        }

        UpdatePlanetSceneVisuals();

        if (_departurePlanetObj != null && keepPlanetHidden)
        {
            _departurePlanetObj.SetActive(false);
        }

        if (StationBonuses.Instance != null)
        {
            StationBonuses.Instance.ApplyAllBonuses();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ForceUIUpdate();
            GameManager.Instance.SaveGame();
        }
        else
        {
            SaveData data = SaveManager.Load() ?? new SaveData();
            SaveData(data);
            SaveManager.Save(data);
        }
    }

    private void FinalizeArrivalAndResumeOrbit(
        OrbitalStructure station,
        Vector3 dockTargetPos,
        Quaternion dockTargetRot,
        bool restoreImmediateCamera)
    {
        CleanupWormholeInstance();

        Transform planetTransform = _departurePlanetObj != null ? _departurePlanetObj.transform : null;
        if (station != null)
        {
            if (restoreImmediateCamera)
            {
                station.StopTransitCruise(planetTransform);
            }
            else
            {
                station.DockAfterTransit(planetTransform, dockTargetPos, dockTargetRot);
            }
        }

        if (PlanetOrbitCamera.Instance != null)
        {
            PlanetOrbitCamera.Instance.SetTransitCameraMode(false);
            PlanetOrbitCamera.Instance.CheckAndApplyPlanetMode(snapImmediately: restoreImmediateCamera);
            PlanetOrbitCamera.Instance.EndExternalCinematic(syncFromCurrentTransform: !restoreImmediateCamera);
            if (restoreImmediateCamera)
            {
                PlanetOrbitCamera.Instance.ResetCamera(immediate: true);
            }
        }

        SetBaseIndicatorActive(true);

        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetHUDVisibility(true, restoreImmediateCamera ? 0f : 0.35f);
        }

        if (ScreenFadeOverlay.Instance != null)
        {
            ScreenFadeOverlay.Instance.SetAlpha(0f);
        }

        flowState = GameFlowState.OrbitingPlanet;
        _isLaunchSequenceInProgress = false;
        _activeJumpCoroutine = null;
        PlanetOrbitCamera.IsInputBlocked = false;

        OnTransitCompleted?.Invoke();
        Debug.Log($"[InterplanetaryTransitManager] Salto Wormhole completato. In orbita attorno a: {currentPlanetId}.");
    }

    private void GetArrivalDockPose(
        OrbitalStructure station,
        Vector3 travelAxis,
        Vector3 upAxis,
        Vector3 planetPos,
        bool wasDetachedDeparture,
        out Vector3 dockTargetPos,
        out Quaternion dockTargetRot,
        out float arrivalPlanetRadius)
    {
        PlanetData currentPlanet = PlanetManager.Instance != null ? PlanetManager.Instance.GetCurrentPlanetData() : null;
        PlanetVisualData visualData = currentPlanet != null ? currentPlanet.visualData : null;

        arrivalPlanetRadius = visualData != null && visualData.radius > 0.1f
            ? visualData.radius * (visualData.hasAtmosphere ? Mathf.Max(1f, visualData.atmosphereHeight) : 1f)
            : MeasurePlanetRadius(_departurePlanetObj);

        if (visualData != null && visualData.stationMode == OrbitalStationMode.DetachedSatellite)
        {
            float detachedDist = OrbitalStructure.GetEffectiveDetachedOrbitDistance(visualData);
            dockTargetPos = planetPos - (travelAxis * detachedDist);

            Vector3 orbAxis = visualData.detachedOrbitAxis.sqrMagnitude > 0.001f
                ? visualData.detachedOrbitAxis.normalized
                : Vector3.up;
            Vector3 tangent = Vector3.Cross(orbAxis, travelAxis).normalized;
            if (tangent.sqrMagnitude < 0.001f)
            {
                tangent = Vector3.Cross(upAxis, travelAxis).normalized;
            }
            dockTargetRot = Quaternion.LookRotation(tangent, travelAxis);
        }
        else
        {
            dockTargetPos = planetPos;
            dockTargetRot = (wasDetachedDeparture && station != null)
                ? station.GetCanonicalWorldRotation()
                : (station != null ? station.transform.rotation : Quaternion.identity);
        }
    }

    private float GetFinalOrbitCameraDistance(float stationRadius, float planetRadius, bool isDetachedSatellite = false)
    {
        float preferred = PlanetOrbitCamera.Instance != null ? PlanetOrbitCamera.Instance.distance : 5.0f;
        float minBound = PlanetOrbitCamera.Instance != null ? PlanetOrbitCamera.Instance.minDistance : 3.5f;
        float maxBound = PlanetOrbitCamera.Instance != null ? PlanetOrbitCamera.Instance.maxDistance : 7.5f;

        if (isDetachedSatellite)
        {
            // In StationView su giganti gassosi, la camera orbita la stazione (min 3.0, max 7.5) e non il pianeta:
            // manteniamo la distanza dentro i limiti di StationView così EndExternalCinematic non esegue alcuno snap.
            float detachedTarget = Mathf.Max(preferred, stationRadius * 3.0f);
            return Mathf.Clamp(detachedTarget, 3.0f, 7.5f);
        }

        if (planetRadius > 1.25f)
        {
            float scaledMin = Mathf.Max(minBound, planetRadius * 2.2f);
            float scaledDefault = Mathf.Max(preferred, planetRadius * 3.8f, stationRadius * 3.4f);
            float scaledMax = Mathf.Max(maxBound, scaledDefault * 1.6f);
            return Mathf.Clamp(scaledDefault, scaledMin, scaledMax);
        }

        float target = Mathf.Max(preferred, stationRadius * 3.4f, planetRadius * 4.2f);
        if (PlanetOrbitCamera.Instance != null && maxBound > minBound)
        {
            return Mathf.Clamp(target, minBound, maxBound);
        }
        return Mathf.Clamp(target, minBound, Mathf.Max(maxBound, target));
    }

    private float MeasurePlanetRadius(GameObject planetObj)
    {
        float radius = 1.0f;
        PlanetData currentPlanet = PlanetManager.Instance != null ? PlanetManager.Instance.GetCurrentPlanetData() : null;
        if (currentPlanet != null && currentPlanet.visualData != null && currentPlanet.visualData.radius > 0.05f)
        {
            float atmoMult = currentPlanet.visualData.hasAtmosphere
                ? Mathf.Max(1.0f, currentPlanet.visualData.atmosphereHeight)
                : 1.0f;
            radius = currentPlanet.visualData.radius * atmoMult;
        }
        else if (planetObj != null)
        {
            Renderer[] rends = planetObj.GetComponentsInChildren<Renderer>(false);
            if (rends != null)
            {
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] == null || !rends[i].enabled) continue;
                    float maxExt = Mathf.Max(rends[i].bounds.extents.x, Mathf.Max(rends[i].bounds.extents.y, rends[i].bounds.extents.z));
                    if (maxExt > radius && maxExt < 25f) radius = maxExt;
                }
            }
        }

        PlanetaryRingController ring = FindFirstObjectByType<PlanetaryRingController>();
        if (ring != null && ring.gameObject.activeInHierarchy && ring.outerRadius > radius)
        {
            radius = ring.outerRadius;
        }

        return Mathf.Max(0.8f, radius);
    }

    private void SetBaseIndicatorActive(bool active)
    {
        BaseIndicatorController baseIndicator = FindFirstObjectByType<BaseIndicatorController>(FindObjectsInactive.Include);
        if (baseIndicator != null)
        {
            baseIndicator.gameObject.SetActive(active);
        }
    }

    public void CompleteTransit()
    {
        if (!InTransit) return;

        if (_activeJumpCoroutine != null)
        {
            StopCoroutine(_activeJumpCoroutine);
            _activeJumpCoroutine = null;
        }
        StopAllCoroutines();

        OrbitalStructure station = FindFirstObjectByType<OrbitalStructure>();
        EnsureDeparturePlanetReference();
        Vector3 planetPos = _departurePlanetObj != null ? _departurePlanetObj.transform.position : Vector3.zero;

        if (!_arrivalCommittedForCurrentJump)
        {
            CommitPlanetDataAndVisualsForArrival(station, planetPos, keepPlanetHidden: false);
        }
        else if (_departurePlanetObj != null)
        {
            _departurePlanetObj.transform.position = planetPos;
            _departurePlanetObj.SetActive(true);
        }
        _arrivalCommittedForCurrentJump = false;

        FinalizeArrivalAndResumeOrbit(station, planetPos, station != null ? station.transform.rotation : Quaternion.identity, restoreImmediateCamera: true);
    }

    /// <summary>
    /// Riallinea la grafica del pianeta nella scena corrente al currentPlanetIndex caricato dal salvataggio.
    /// </summary>
    public void SyncCurrentPlanetVisualsInScene()
    {
        if (PlanetManager.Instance == null) return;

        int planetIndex = PlanetManager.Instance.currentPlanetIndex;
        PlanetData currentPlanet = PlanetManager.Instance.GetCurrentPlanetData();

        if (planetIndex > 0)
        {
            UpdatePlanetSceneVisuals();
        }
        else if (SpaceTransitBackgroundController.Instance != null)
        {
            SpaceTransitBackgroundController.Instance.ApplyPlanetSkyVisuals(
                currentPlanet != null ? currentPlanet.visualData : null,
                planetIndex);
        }

        OrbitalStructure station = FindFirstObjectByType<OrbitalStructure>();
        if (station != null)
        {
            station.CheckAndApplyCurrentPlanetMode();
        }

        if (PlanetOrbitCamera.Instance != null)
        {
            PlanetOrbitCamera.Instance.CheckAndApplyPlanetMode();
        }
    }

    /// <summary>
    /// Aggiorna gli identificatori di pianeta corrente e successivo leggendoli da PlanetManager.
    /// </summary>
    public void RefreshPlanetIdentifiersFromPlanetManager()
    {
        if (PlanetManager.Instance == null) return;

        PlanetData currentPlanet = PlanetManager.Instance.GetCurrentPlanetData();
        if (currentPlanet != null && !string.IsNullOrEmpty(currentPlanet.planetName))
        {
            currentPlanetId = currentPlanet.planetName.ToLowerInvariant();
        }

        PlanetData nextPlanet = PlanetManager.Instance.GetNextPlanetData();
        targetPlanetId = (nextPlanet != null && !string.IsNullOrEmpty(nextPlanet.planetName))
            ? nextPlanet.planetName.ToLowerInvariant()
            : currentPlanetId;
    }

    public static PlanetGenerator ResolvePlanetGenerator(GameObject preferredPlanetObj = null)
    {
        PlanetGenerator generator = preferredPlanetObj != null
            ? preferredPlanetObj.GetComponentInChildren<PlanetGenerator>(true)
            : null;
        if (generator == null)
        {
            generator = FindFirstObjectByType<PlanetGenerator>(FindObjectsInactive.Include);
        }
        return generator;
    }

    private void UpdatePlanetSceneVisuals()
    {
        PlanetData currentPlanet = PlanetManager.Instance != null ? PlanetManager.Instance.GetCurrentPlanetData() : null;

        PlanetPopulationVisuals popVisuals = GameManager.Instance != null && GameManager.Instance.planetVisuals != null
            ? GameManager.Instance.planetVisuals
            : (_departurePlanetObj != null
                ? _departurePlanetObj.GetComponentInChildren<PlanetPopulationVisuals>(true)
                : FindFirstObjectByType<PlanetPopulationVisuals>(FindObjectsInactive.Include));

        if (popVisuals != null)
        {
            popVisuals.ResetVisuals();
        }

        // Importante: durante la Fase 3 il pianeta è temporaneamente disattivato (keepPlanetHidden=true),
        // quindi è indispensabile includere anche gli oggetti inattivi nel lookup di PlanetGenerator.
        PlanetGenerator generator = ResolvePlanetGenerator(_departurePlanetObj);
        if (generator != null && currentPlanet != null && currentPlanet.visualData != null)
        {
            generator.Generate(currentPlanet.visualData);
            Debug.Log($"[InterplanetaryTransitManager] Grafica procedurale rigenerata per il pianeta: {currentPlanet.planetName}");
        }

        if (SpaceTransitBackgroundController.Instance != null)
        {
            int idx = PlanetManager.Instance != null ? PlanetManager.Instance.currentPlanetIndex : 0;
            SpaceTransitBackgroundController.Instance.ApplyPlanetSkyVisuals(
                currentPlanet != null ? currentPlanet.visualData : null,
                idx);
        }
    }

    private static void ConfigureRuntimeEinsteinRingCutout(GameObject wormholeInstance, float innerRadius, float innerFeather)
    {
        if (wormholeInstance == null) return;
        Transform ringT = wormholeInstance.transform.Find("Einstein's_Ring");
        if (ringT == null) return;

        MeshRenderer mr = ringT.GetComponent<MeshRenderer>();
        if (mr != null && mr.material != null)
        {
            if (mr.material.HasProperty("_InnerRadius")) mr.material.SetFloat("_InnerRadius", innerRadius);
            if (mr.material.HasProperty("_InnerFeather")) mr.material.SetFloat("_InnerFeather", innerFeather);
        }
    }

    private void CreateOrResetGeodesicSystem(
        Vector3 capturePosA,
        Vector3 capturePosB,
        Vector3 planetPos,
        PlanetVisualData departureVisualData,
        int departurePlanetIdx,
        PlanetVisualData arrivalVisualData,
        int arrivalPlanetIdx,
        OrbitalStructure station,
        GameObject entranceWormhole)
    {
        CleanupGeodesicSystem();

        _activeGeodesicSystemObj = new GameObject("Wormhole_GeodesicSystem");
        _activeUniverseCapture = _activeGeodesicSystemObj.AddComponent<WormholeUniverseCapture>();
        _activeUniverseCapture.Initialize(wormholeCubemapResolution);

        _activeUniverseCapture.CaptureDualUniverses(
            capturePosA,
            capturePosB,
            planetPos,
            _departurePlanetObj,
            departureVisualData,
            departurePlanetIdx,
            arrivalVisualData,
            arrivalPlanetIdx,
            station,
            entranceWormhole);

        _activeGeodesicController = _activeGeodesicSystemObj.AddComponent<WormholeGeodesicController>();
        _activeGeodesicController.Initialize(
            _activeUniverseCapture.CubemapA,
            _activeUniverseCapture.CubemapB,
            wormholeNeckHalfLengthRatio,
            wormholeTransitionWidthRatio);
    }

    private void TryResolveWormholePrefab()
    {
        if (wormholePrefab != null) return;

#if UNITY_EDITOR
        wormholePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(DEFAULT_WORMHOLE_PREFAB_PATH);
#endif
        if (wormholePrefab == null)
        {
            wormholePrefab = Resources.Load<GameObject>("Prefabs_UI/Space_Structures_Prefabs/Wormhole_Interstellar 1");
        }
        if (wormholePrefab == null)
        {
            wormholePrefab = Resources.Load<GameObject>("Wormhole_Interstellar 1");
        }
    }

    private GameObject InstantiateWormholeInstance(Vector3 worldPos)
    {
        TryResolveWormholePrefab();

        if (wormholePrefab != null)
        {
            GameObject instance = Instantiate(wormholePrefab, worldPos, Quaternion.identity);
            WormholeVisualController wvc = instance.GetComponent<WormholeVisualController>();
            if (wvc != null)
            {
                wvc.EnsureHighPolyMesh(false);
            }
            return instance;
        }

        // Fallback procedurale identico a Wormhole_Interstellar 1 se non serializzato in build
        GameObject root = new GameObject("Wormhole_Interstellar_Runtime");
        root.transform.position = worldPos;

        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Wormhole_Sphere";
        sphere.transform.SetParent(root.transform, false);
        Collider sphereCol = sphere.GetComponent<Collider>();
        if (sphereCol != null) Destroy(sphereCol);

        MeshFilter sphereFilter = sphere.GetComponent<MeshFilter>();
        if (sphereFilter != null)
        {
            sphereFilter.sharedMesh = ProceduralSphereBuilder.CreateIcosphere(4, 0.5f, "RuntimeWormholeSphere");
        }

        MeshRenderer sphereRenderer = sphere.GetComponent<MeshRenderer>();
        Shader whShader = Shader.Find("SpaceGame/InterstellarWormhole");
        if (sphereRenderer != null && whShader != null)
        {
            Material whMat = new Material(whShader);
            Texture2D spaceTex = Resources.Load<Texture2D>(DEFAULT_SPACE_TEX_RESOURCES_PATH);
            if (spaceTex != null) whMat.SetTexture("_SpaceTex", spaceTex);
            whMat.SetFloat("_Exposure", 2.75f);
            whMat.SetFloat("_DistortionStrength", 2.01f);
            whMat.SetFloat("_DistortionPower", 2.08f);
            whMat.SetFloat("_EinsteinRingRadius", 0.823f);
            whMat.SetFloat("_EinsteinRingWidth", 0.063f);
            whMat.SetFloat("_EinsteinRingPower", 6.45f);
            whMat.SetFloat("_EinsteinRingGlow", 0.41f);
            whMat.SetFloat("_RimPower", 15f);
            whMat.SetFloat("_RimIntensity", 1.25f);

            sphereRenderer.sharedMaterial = whMat;
            sphereRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sphereRenderer.receiveShadows = false;
            sphereRenderer.lightProbeUsage = LightProbeUsage.Off;
            sphereRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        WormholeVisualController controller = root.AddComponent<WormholeVisualController>();
        controller.EnsureComponents();

        GameObject ringGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ringGO.name = "Einstein's_Ring";
        ringGO.transform.SetParent(root.transform, false);
        ringGO.transform.localScale = new Vector3(2.0f, 2.0f, 0.77f);
        Collider ringCol = ringGO.GetComponent<Collider>();
        if (ringCol != null) Destroy(ringCol);

        MeshRenderer ringRenderer = ringGO.GetComponent<MeshRenderer>();
        Shader lensShader = Shader.Find("SpaceGame/GravitationalLensInward");
        if (ringRenderer != null && lensShader != null)
        {
            Material lensMat = new Material(lensShader);
            lensMat.SetFloat("_DistortionStrength", 3.3f);
            lensMat.SetFloat("_InnerRadius", 0.0f);
            lensMat.SetFloat("_OuterRadius", 0.49f);
            lensMat.SetFloat("_FalloffPower", 2.0f);
            lensMat.SetFloat("_InnerFeather", 0.015f);
            lensMat.SetFloat("_OuterFeather", 0.06f);
            lensMat.SetFloat("_ChromaticAberration", 0.004f);
            lensMat.SetFloat("_LensingGlow", 0.25f);
            lensMat.SetFloat("_EdgeMargin", 10.0f);
            ringRenderer.sharedMaterial = lensMat;
            ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
            ringRenderer.lightProbeUsage = LightProbeUsage.Off;
            ringRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        GravityDistortionController gdc = ringGO.AddComponent<GravityDistortionController>();
        gdc.ringRenderer = ringRenderer;
        gdc.useFixedDistortion = true;
        gdc.fixedDistortion = 3.3f;
        gdc.billboardEffect = true;

        return root;
    }

    private void CleanupEntranceWormholeOnly()
    {
        if (_activeWormholeInstance != null)
        {
            Destroy(_activeWormholeInstance);
            _activeWormholeInstance = null;
        }
    }

    private void CleanupGeodesicSystem()
    {
        if (_activeGeodesicController != null)
        {
            _activeGeodesicController.SetGeodesicSkyActive(false);
            _activeGeodesicController = null;
        }
        if (_activeUniverseCapture != null)
        {
            _activeUniverseCapture.ReleaseCubemaps();
            _activeUniverseCapture = null;
        }
        if (_activeGeodesicSystemObj != null)
        {
            Destroy(_activeGeodesicSystemObj);
            _activeGeodesicSystemObj = null;
        }
    }

    private void CleanupWormholeInstance()
    {
        CleanupEntranceWormholeOnly();
        if (_activeExitWormholeInstance != null)
        {
            Destroy(_activeExitWormholeInstance);
            _activeExitWormholeInstance = null;
        }
        CleanupGeodesicSystem();
    }

    private void EnsureDeparturePlanetReference()
    {
        if (_departurePlanetObj == null)
        {
            GameObject trackingObj = GameObject.FindWithTag("TrackingObject");
            if (trackingObj != null) _departurePlanetObj = trackingObj;

            if (_departurePlanetObj == null && PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.planetTarget != null)
            {
                _departurePlanetObj = PlanetOrbitCamera.Instance.planetTarget.gameObject;
            }

            if (_departurePlanetObj == null) _departurePlanetObj = GameObject.Find("Planet");

            if (_departurePlanetObj == null)
            {
                PlanetGenerator gen = FindFirstObjectByType<PlanetGenerator>(FindObjectsInactive.Include);
                if (gen != null)
                {
                    _departurePlanetObj = (gen.transform.parent != null && gen.transform.parent.name.Contains("Planet"))
                        ? gen.transform.parent.gameObject
                        : gen.gameObject;
                }
            }

            if (_departurePlanetObj == null) _departurePlanetObj = GameObject.Find("Planet_Procedural");
        }

        if (_departurePlanetObj != null)
        {
            GameObject cityLights = GameObject.Find("CityLights");
            if (cityLights == null)
            {
                var pop = FindFirstObjectByType<PlanetPopulationVisuals>(FindObjectsInactive.Include);
                if (pop != null) cityLights = pop.gameObject;
            }
            if (cityLights != null && cityLights.transform.parent != _departurePlanetObj.transform)
            {
                cityLights.transform.SetParent(_departurePlanetObj.transform, true);
            }

            GameObject launchSite = GameObject.Find("LaunchSiteSystem");
            if (launchSite != null && launchSite.transform.parent != _departurePlanetObj.transform)
            {
                launchSite.transform.SetParent(_departurePlanetObj.transform, true);
            }
        }
    }

    private void SetPlanetVisualsActive(bool active)
    {
        EnsureDeparturePlanetReference();

        if (_departurePlanetObj != null) _departurePlanetObj.SetActive(active);

        GameObject cityLights = GameObject.Find("CityLights");
        if (cityLights == null)
        {
            var pop = FindFirstObjectByType<PlanetPopulationVisuals>(FindObjectsInactive.Include);
            if (pop != null) cityLights = pop.gameObject;
        }
        if (cityLights != null) cityLights.SetActive(active);

        GameObject launchSite = GameObject.Find("LaunchSiteSystem");
        if (launchSite != null) launchSite.SetActive(active);

        BaseIndicatorController baseIndicator = FindFirstObjectByType<BaseIndicatorController>(FindObjectsInactive.Include);
        if (baseIndicator != null)
        {
            baseIndicator.gameObject.SetActive(active && flowState == GameFlowState.OrbitingPlanet);
        }
    }

    #region Metodi di Calcolo e Supporto (Compatibilità)
    public float GetRemainingTransitSeconds() => 0f;
    public float GetTransitProgressNormalized() => InTransit ? 1f : 0f;
    public bool HasReachedDestination() => false;

    public void SetDebugOverridePropulsion(bool complete)
    {
        debugOverridePropulsionComplete = complete;
    }

    public void SetOverrideWithFixedDuration(bool enable, float customDuration = -1f)
    {
        overrideWithFixedDuration = enable;
        if (customDuration > 0f) transitDurationSeconds = customDuration;
    }
    #endregion

    #region Serializzazione SaveData
    public void SaveData(SaveData data)
    {
        if (data == null) return;
        data.flowState = GameFlowState.OrbitingPlanet;
        data.currentPlanetId = currentPlanetId;
        data.targetPlanetId = targetPlanetId;
        data.transitStartTimestampUTC = 0;
        data.transitDurationSeconds = 0f;

        if (OrbitalMegastructureManager.Instance != null)
        {
            OrbitalMegastructureManager.Instance.SaveStage(data);
        }
    }

    public void LoadData(SaveData data)
    {
        if (data == null) return;
        flowState = GameFlowState.OrbitingPlanet;
        if (!string.IsNullOrEmpty(data.currentPlanetId)) currentPlanetId = data.currentPlanetId;
        if (!string.IsNullOrEmpty(data.targetPlanetId)) targetPlanetId = data.targetPlanetId;
        transitStartTimestampUTC = 0;
        transitDurationSeconds = 0f;

        if (OrbitalMegastructureManager.Instance != null)
        {
            OrbitalMegastructureManager.Instance.LoadStage(data);
        }

        SyncBuiltStationVisuals();

        PlanetData currentPlanet = PlanetManager.Instance != null ? PlanetManager.Instance.GetCurrentPlanetData() : null;
        bool isDetached = currentPlanet != null && currentPlanet.visualData != null && currentPlanet.visualData.stationMode == OrbitalStationMode.DetachedSatellite;

        OrbitalStructure station = FindFirstObjectByType<OrbitalStructure>();
        if (station != null && !isDetached)
        {
            station.ResetToCanonicalOrbitalPose();
        }

        if (TransitUIManager.Instance != null)
        {
            TransitUIManager.Instance.ShowPlanetaryHUD();
        }

        if (SpaceTransitBackgroundController.Instance != null)
        {
            SpaceTransitBackgroundController.Instance.SetTransitMode(false, 0f);
        }

        if (PlanetOrbitCamera.Instance != null && !isDetached)
        {
            PlanetOrbitCamera.Instance.RestoreDefaultPlanetTarget();
        }

        SyncCurrentPlanetVisualsInScene();
    }
    #endregion
}
