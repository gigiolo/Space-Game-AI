// --- File: _Scripts/CargoShipFlight.cs ---
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controllore del volo e della sequenza di scarico per la Nave Cargo dell'Iridio.
/// Gestisce la macchina a stati:
/// 1. Avvicinamento (Approach): traiettoria Bézier dallo spazio profondo che segue dinamicamente l'orbita del deposito.
/// 2. Stazionamento (Hover): blocco orbitale solidale sopra il magazzino dell'iridio durante lo scarico.
/// 3. Scarico (Discharge): cascata continua di frammenti d'iridio alla stessa velocità di quelli degli asteroidi.
/// 4. Ripartenza (Departure): accelerazione lenta e maestosa lungo l'asse principale delle sfere verso lo spazio aperto.
/// </summary>
public class CargoShipFlight : MonoBehaviour
{
    public enum CargoState
    {
        Idle,
        Approaching,
        Hovering,
        Discharging,
        Departing,
        Completed
    }

    public enum AxisMode
    {
        AutoDetect,
        CustomVector
    }

    [Header("Stato Attuale")]
    [SerializeField] private CargoState currentState = CargoState.Idle;

    [Header("1. Allineamento Asse Principale (Sfere)")]
    [Tooltip("AutoDetect: rileva l'asse che attraversa le due sfere del modello orientando i motori all'indietro. CustomVector: usa customLocalForward.")]
    public AxisMode axisMode = AxisMode.AutoDetect;

    [Tooltip("Asse locale personalizzato lungo cui la nave deve avanzare (usato se axisMode == CustomVector)")]
    public Vector3 customLocalForward = new Vector3(-1f, 0f, -1f).normalized;

    [Tooltip("Inverte l'asse di avanzamento (se la nave viaggia di coda anziché di muso)")]
    public bool invertMainAxis = false;

    [Header("2. Dimensioni & Scala")]
    [Tooltip("Se true, moltiplica la scala originale definita nel Prefab. Se false, imposta la scala assoluta.")]
    public bool multiplyPrefabScale = true;

    [Tooltip("Scala o moltiplicatore della nave cargo nello spazio")]
    [Range(0.005f, 2.0f)]
    public float cargoScale = 1.0f;

    [Header("3. Altezza di Stazionamento Sopra il Deposito")]
    [Tooltip("Altezza esatta di hovering/stazionamento sopra il magazzino dell'Iridio (regolabile in tempo reale)")]
    [Range(0f, 5.0f)]
    public float hoverHeight = 1.1f;

    [Tooltip("Ampiezza del rollio/fluttuazione dolce durante lo stazionamento")]
    public float hoverFloatAmplitude = 0.025f;

    [Tooltip("Frequenza della fluttuazione in hovering")]
    public float hoverFloatFrequency = 1.5f;

    [Tooltip("Attesa prima di iniziare lo scarico dei frammenti (in secondi)")]
    public float preDischargeDelay = 0.8f;

    [Tooltip("Attesa dopo l'ultimo frammento prima di accendere i motori di ripartenza (in secondi)")]
    public float postDischargeDelay = 1.0f;

    [Header("3b. Formazione Multi-Cargo (Fino a 3 Navi)")]
    [Tooltip("Distanza laterale degli slot 1 e 2 rispetto allo slot centrale 0")]
    [Range(0.05f, 3.0f)]
    public float formationLateralSpacing = 0.42f;

    [Tooltip("Leggero arretramento in profondità ad arco degli slot laterali 1 e 2")]
    [Range(0f, 1.5f)]
    public float formationDepthOffset = 0.12f;

    [Tooltip("Leggero innalzamento verticale degli slot laterali 1 e 2")]
    [Range(0f, 1.5f)]
    public float formationHeightOffset = 0.08f;

    [Header("4. Traiettoria di Avvicinamento (Lenta & Orbitale)")]
    [Tooltip("Velocità iniziale di ingresso dallo spazio profondo (in unità/secondo)")]
    [Range(0.1f, 10.0f)]
    public float approachSpeedStart = 1.5f;

    [Tooltip("Velocità finale di frenata all'arrivo sopra il deposito (molto bassa per attracco dolce)")]
    [Range(0.01f, 2.0f)]
    public float approachSpeedEnd = 0.05f;

    [Tooltip("Distanza iniziale di spawn nello spazio profondo")]
    [Range(10f, 60f)]
    public float spawnDistance = 20.0f;

    [Tooltip("Altezza dell'arco della curva di avvicinamento")]
    public float curveHeight = 3.0f;

    [Tooltip("Distanza tangenziale di guida per garantire che l'arrivo sia morbidamente allineato alla rotta")]
    public float tangentLeadDistance = 6.0f;

    [Tooltip("Curva di decelerazione dall'ingresso all'arrivo")]
    public AnimationCurve approachCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("5. Scarico Iridio & Velocità Frammenti")]
    [Tooltip("Velocità costante dei frammenti in unità/secondo (molto lenta verso la bocca del deposito)")]
    [Range(0.1f, 2.0f)]
    public float shardSpeed = 0.45f;

    [Tooltip("Piccolo raggio di emissione attorno al punto di rilascio ventrale")]
    [Range(0f, 0.35f)]
    public float emissionRadius = 0.08f;

    [Tooltip("Frequenza di emissione dei frammenti (frammenti al secondo)")]
    [Range(1.0f, 12.0f)]
    public float shardsPerSecond = 4.5f;

    [Tooltip("Numero minimo di frammenti visivi emessi")]
    public int minVisualShards = 10;

    [Tooltip("Numero massimo di frammenti visivi emessi")]
    public int maxVisualShards = 15;

    [Tooltip("Punto di rilascio dal ventre della nave (se null, calcolato automaticamente tra le due sfere)")]
    public Transform bellyEjectionPoint;

    [Header("6. Ripartenza & Fuga nello Spazio (Molto Lenta)")]
    [Tooltip("Velocità iniziale al momento dell'accensione dei propulsori (molto bassa, partenza da fermo)")]
    [Range(0.01f, 1.0f)]
    public float departureSpeedStart = 0.05f;

    [Tooltip("Velocità massima di crociera raggiunta in allontanamento (circa 1/10 di quella precedente)")]
    [Range(0.5f, 6.0f)]
    public float departureSpeedEnd = 1.5f;

    [Tooltip("Tempo in secondi della transizione di virata verso lo spazio aperto (virata molto ampia e graduale)")]
    public float departureCurveDuration = 10.0f;

    [Tooltip("Durata totale del volo di allontanamento prima della distruzione")]
    public float departureLifetime = 16.0f;

    [Tooltip("Curva di accelerazione durante la partenza")]
    public AnimationCurve departureAcceleration = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Tooltip("Secondi finali durante i quali la nave svanisce progressivamente")]
    public float fadeDuration = 3.5f;

    [Header("7. Riferimenti Visivi & Motori")]
    [Tooltip("Renderer dello scafo per gestire la dissolvenza")]
    public Renderer[] shipRenderers;

    [Tooltip("Scie dei motori (TrailRenderer) posti nella parte posteriore")]
    public TrailRenderer[] engineTrails;

    [Tooltip("Sistemi particellari del propulsore posteriore")]
    public ParticleSystem[] engineParticles;

    // Riferimenti e stato interno
    private Transform _targetTransform;
    private string _colonyName = "Avamposto";
    private int _totalIridium = 10;
    private int _dockSlotIndex = 0;
    private Action _onSlotReleasedCallback;
    private Action _onCompletedCallback;
    private bool _slotReleased = false;

    private Vector3 _modelLocalForward = Vector3.forward;
    private Vector3 _originalLocalScale = Vector3.one;
    private Vector3 _localBellyPoint = Vector3.zero;
    private Vector3 _spawnPosition;
    private float _approachProgress = 0f;

    public CargoState CurrentState => currentState;
    public float ApproachDuration
    {
        get
        {
            float avgSpeed = Mathf.Max(0.1f, (approachSpeedStart + approachSpeedEnd) * 0.5f);
            float estimatedLength = Mathf.Max(1f, spawnDistance + curveHeight * 0.5f);
            return estimatedLength / avgSpeed;
        }
    }

    public float RemainingApproachTime => currentState == CargoState.Approaching
        ? Mathf.Max(0f, ApproachDuration * (1f - _approachProgress))
        : 0f;

    /// <summary>
    /// Copia i parametri di volo e scarico da un componente template (es. configurato in scena su CargoShipManager).
    /// </summary>
    public void CopySettingsFrom(CargoShipFlight template)
    {
        if (template == null || template == this) return;

        axisMode = template.axisMode;
        customLocalForward = template.customLocalForward;
        invertMainAxis = template.invertMainAxis;

        multiplyPrefabScale = template.multiplyPrefabScale;
        cargoScale = template.cargoScale;

        hoverHeight = template.hoverHeight;
        hoverFloatAmplitude = template.hoverFloatAmplitude;
        hoverFloatFrequency = template.hoverFloatFrequency;
        preDischargeDelay = template.preDischargeDelay;
        postDischargeDelay = template.postDischargeDelay;

        formationLateralSpacing = template.formationLateralSpacing;
        formationDepthOffset = template.formationDepthOffset;
        formationHeightOffset = template.formationHeightOffset;

        approachSpeedStart = template.approachSpeedStart;
        approachSpeedEnd = template.approachSpeedEnd;
        spawnDistance = template.spawnDistance;
        curveHeight = template.curveHeight;
        tangentLeadDistance = template.tangentLeadDistance;
        if (template.approachCurve != null)
            approachCurve = new AnimationCurve(template.approachCurve.keys);

        shardSpeed = template.shardSpeed;
        emissionRadius = template.emissionRadius;
        shardsPerSecond = template.shardsPerSecond;
        minVisualShards = template.minVisualShards;
        maxVisualShards = template.maxVisualShards;

        departureSpeedStart = template.departureSpeedStart;
        departureSpeedEnd = template.departureSpeedEnd;
        departureCurveDuration = template.departureCurveDuration;
        departureLifetime = template.departureLifetime;
        if (template.departureAcceleration != null)
            departureAcceleration = new AnimationCurve(template.departureAcceleration.keys);
        fadeDuration = template.fadeDuration;
    }

    private void Awake()
    {
        _originalLocalScale = transform.localScale;
        EnsureVisualComponents();
        DetectMainAxis();
    }

    /// <summary>
    /// Identifica l'asse principale che passa per le due sfere del modello e trova il verso frontale.
    /// </summary>
    private void DetectMainAxis()
    {
        if (axisMode == AxisMode.CustomVector)
        {
            _modelLocalForward = customLocalForward.sqrMagnitude > 0.001f ? customLocalForward.normalized : Vector3.forward;
            if (invertMainAxis) _modelLocalForward = -_modelLocalForward;
            return;
        }

        List<Transform> sphereTransforms = new List<Transform>();
        Transform thrusterTransform = null;

        Transform[] allChildren = GetComponentsInChildren<Transform>(true);
        foreach (var t in allChildren)
        {
            if (t == transform) continue;

            string lower = t.name.ToLower();
            if (lower.Contains("sphere"))
            {
                sphereTransforms.Add(t);
            }
            else if (lower.Contains("cylinder (1)") || lower.Contains("thruster") || lower.Contains("nozzle") || lower.Contains("propulsore") || lower.Contains("engine"))
            {
                thrusterTransform = t;
            }
        }

        if (sphereTransforms.Count >= 2)
        {
            Transform sphereA = sphereTransforms[0];
            Transform sphereB = sphereTransforms[1];
            float maxDistSq = 0f;

            for (int i = 0; i < sphereTransforms.Count; i++)
            {
                for (int j = i + 1; j < sphereTransforms.Count; j++)
                {
                    float dSq = (sphereTransforms[i].localPosition - sphereTransforms[j].localPosition).sqrMagnitude;
                    if (dSq > maxDistSq)
                    {
                        maxDistSq = dSq;
                        sphereA = sphereTransforms[i];
                        sphereB = sphereTransforms[j];
                    }
                }
            }

            Transform frontSphere = sphereA;
            Transform rearSphere = sphereB;

            if (thrusterTransform != null)
            {
                float distA = Vector3.Distance(sphereA.localPosition, thrusterTransform.localPosition);
                float distB = Vector3.Distance(sphereB.localPosition, thrusterTransform.localPosition);
                if (distA < distB)
                {
                    rearSphere = sphereA;
                    frontSphere = sphereB;
                }
                else
                {
                    rearSphere = sphereB;
                    frontSphere = sphereA;
                }
            }
            else
            {
                if (sphereA.localPosition.z > sphereB.localPosition.z)
                {
                    frontSphere = sphereA;
                    rearSphere = sphereB;
                }
            }

            Vector3 axis = (frontSphere.localPosition - rearSphere.localPosition).normalized;
            _modelLocalForward = axis != Vector3.zero ? axis : Vector3.forward;

            Vector3 midPoint = (frontSphere.localPosition + rearSphere.localPosition) * 0.5f;
            _localBellyPoint = midPoint - Vector3.up * 0.35f;
        }
        else
        {
            _modelLocalForward = Vector3.forward;
            _localBellyPoint = -Vector3.up * 0.35f;
        }

        if (invertMainAxis)
        {
            _modelLocalForward = -_modelLocalForward;
        }
    }

    /// <summary>
    /// Ruota l'oggetto nello spazio in modo che il suo asse principale delle sfere combaci con targetDir.
    /// </summary>
    private void OrientShipTo(Vector3 targetDir, Vector3 targetUp)
    {
        if (targetDir.sqrMagnitude < 0.001f) return;

        Vector3 localFwd = _modelLocalForward;
        Vector3 localUp = Vector3.up;
        if (Mathf.Abs(Vector3.Dot(localFwd, localUp)) > 0.85f)
        {
            localUp = Vector3.forward;
        }
        localUp = Vector3.ProjectOnPlane(localUp, localFwd).normalized;

        Quaternion localModelBaseRot = Quaternion.LookRotation(localFwd, localUp);
        Quaternion desiredWorldRot = Quaternion.LookRotation(targetDir, targetUp);
        transform.rotation = desiredWorldRot * Quaternion.Inverse(localModelBaseRot);
    }

    /// <summary>
    /// Calcola in tempo reale la posizione e l'orientamento di attracco solidali con il magazzino in orbita.
    /// </summary>
    private void GetDynamicDockPose(out Vector3 dockPos, out Vector3 dockNormal, out Vector3 dockForward)
    {
        Transform target = _targetTransform != null ? _targetTransform : transform;
        Vector3 targetWorldPos = target.position;

        Vector3 planetCenter = Vector3.zero;
        if (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.planetTarget != null)
        {
            planetCenter = PlanetOrbitCamera.Instance.planetTarget.position;
        }

        Vector3 outwardFromPlanet = (targetWorldPos - planetCenter).normalized;
        if (outwardFromPlanet == Vector3.zero) outwardFromPlanet = Vector3.up;

        Vector3 normal = target.forward;
        if (Vector3.Dot(normal, outwardFromPlanet) < 0.2f)
        {
            normal = outwardFromPlanet;
        }

        dockNormal = normal;
        dockPos = targetWorldPos + (normal * hoverHeight);

        // Vettore tangenziale all'orbita (muso rivolto in avanti verso lo spazio aperto)
        Vector3 tangent = Vector3.Cross(normal, Vector3.up);
        if (tangent.sqrMagnitude < 0.01f)
        {
            tangent = Vector3.Cross(normal, Vector3.forward);
        }
        tangent.Normalize();

        dockForward = (tangent + normal * 0.12f).normalized;

        // Formazione ad arco/ventaglio per arrivi simultanei (Slot 0 = centro, Slot 1 = sinistra, Slot 2 = destra)
        if (_dockSlotIndex == 1 || _dockSlotIndex == 2)
        {
            Vector3 right = Vector3.Cross(dockNormal, dockForward).normalized;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;

            float sideSign = (_dockSlotIndex == 1) ? -1f : 1f;
            dockPos += (right * (sideSign * formationLateralSpacing))
                     - (dockForward * formationDepthOffset)
                     + (dockNormal * formationHeightOffset);
        }
    }

    /// <summary>
    /// Avvia la missione completa della nave cargo nello slot 0 (compatibilità).
    /// </summary>
    public void BeginDelivery(string colonyName, int iridiumAmount, Action onCompleted)
    {
        BeginDelivery(colonyName, iridiumAmount, 0, null, onCompleted);
    }

    /// <summary>
    /// Avvia la missione completa della nave cargo su uno slot specifico della formazione (0, 1 o 2).
    /// </summary>
    public void BeginDelivery(string colonyName, int iridiumAmount, int slotIndex, Action onSlotReleased, Action onCompleted)
    {
        _colonyName = !string.IsNullOrEmpty(colonyName) ? colonyName : "Avamposto";
        _totalIridium = Mathf.Max(1, iridiumAmount);
        _dockSlotIndex = Mathf.Clamp(slotIndex, 0, 2);
        _onSlotReleasedCallback = onSlotReleased;
        _onCompletedCallback = onCompleted;
        _slotReleased = false;
        _approachProgress = 0f;

        if (multiplyPrefabScale)
        {
            transform.localScale = _originalLocalScale * cargoScale;
        }
        else
        {
            transform.localScale = Vector3.one * cargoScale;
        }

        // Acquisizione del target dinamico del deposito
        IridiumVaultController vault = IridiumVaultController.Instance;
        if (vault != null && vault.IntakeTransform != null)
        {
            _targetTransform = vault.IntakeTransform;
        }
        else if (vault != null)
        {
            _targetTransform = vault.transform;
        }

        DetectMainAxis();

        // Calcolo posizione di spawn iniziale nello spazio profondo, leggermente aperta a ventaglio per evitare collisioni in ingresso
        GetDynamicDockPose(out Vector3 initialDockPos, out Vector3 initialNormal, out Vector3 initialForward);
        Vector3 right = Vector3.Cross(initialNormal, initialForward).normalized;
        float lateralBias = _dockSlotIndex == 1 ? -0.35f : (_dockSlotIndex == 2 ? 0.35f : 0.15f);
        Vector3 spawnDirection = (-initialForward + initialNormal * 0.35f + right * lateralBias).normalized;
        _spawnPosition = initialDockPos + (spawnDirection * spawnDistance);

        transform.position = _spawnPosition;
        OrientShipTo((initialDockPos - _spawnPosition).normalized, initialNormal);

        StartCoroutine(FullMissionRoutine());
    }

    private IEnumerator FullMissionRoutine()
    {
        // =========================================================================
        // FASE 1: AVVICINAMENTO DINAMICO ALL'ORBITA (Velocità Start -> End)
        // =========================================================================
        currentState = CargoState.Approaching;
        SetEngineEmission(true);

        Vector3 p0 = _spawnPosition;
        float s = 0f;
        _approachProgress = 0f;

        while (s < 0.999f)
        {
            // AGGIORNAMENTO DINAMICO: P3 e P2 inseguono la rotazione orbitale del magazzino ogni singolo frame!
            GetDynamicDockPose(out Vector3 currentDockPos, out Vector3 currentNormal, out Vector3 currentForward);

            Vector3 p3 = currentDockPos;
            Vector3 p2 = currentDockPos - (currentForward * tangentLeadDistance);
            Vector3 midPoint = Vector3.Lerp(p0, p2, 0.5f);
            Vector3 p1 = midPoint + (currentNormal * curveHeight);

            // Calcolo della velocità istantanea tra approachSpeedStart e approachSpeedEnd
            float curveFactor = approachCurve != null ? approachCurve.Evaluate(s) : s;
            float currentSpeed = Mathf.Max(0.02f, Mathf.Lerp(approachSpeedStart, approachSpeedEnd, curveFactor));

            // Avanzamento proporzionale alla lunghezza d'arco locale della curva Bézier
            float dsStep = 0.005f;
            Vector3 posA = CalculateCubicBezier(s, p0, p1, p2, p3);
            Vector3 posB = CalculateCubicBezier(Mathf.Min(1f, s + dsStep), p0, p1, p2, p3);
            float arcRate = Vector3.Distance(posA, posB) / dsStep;

            float ds = (currentSpeed * Time.deltaTime) / Mathf.Max(0.1f, arcRate);
            s = Mathf.Clamp01(s + ds);
            _approachProgress = s;

            Vector3 currentPos = CalculateCubicBezier(s, p0, p1, p2, p3);
            transform.position = currentPos;

            // Orientamento dinamico lungo la tangente della traiettoria
            float lookAheadS = Mathf.Clamp01(s + 0.01f);
            Vector3 nextPos = CalculateCubicBezier(lookAheadS, p0, p1, p2, p3);
            Vector3 tangentDir = (nextPos - currentPos).normalized;
            if (tangentDir == Vector3.zero) tangentDir = currentForward;

            OrientShipTo(tangentDir, currentNormal);

            yield return null;
        }

        // =========================================================================
        // FASE 2: STAZIONAMENTO E NOTIFICA LOGISTICA (Solidale all'orbita)
        // =========================================================================
        currentState = CargoState.Hovering;
        _approachProgress = 1f;

        if (ShipTerminalController.Instance != null)
        {
            ShipTerminalController.Instance.ShowLog($"CARGO ATTRACCATO IN QUOTA DA {_colonyName.ToUpper()}. SCARICO IRIDIO...", LogCategory.Logistics, true);
        }

        // Allerta in anticipo il deposito dell'Iridio affinché spalanchi la bocca verso il cargo
        if (IridiumVaultController.Instance != null)
        {
            GetDynamicDockPose(out Vector3 curDock, out _, out _);
            IridiumVaultController.Instance.NotifyShardApproaching(null, curDock);
        }

        float preWait = 0f;
        while (preWait < preDischargeDelay)
        {
            preWait += Time.deltaTime;
            UpdateOrbitalHover();
            yield return null;
        }

        // =========================================================================
        // FASE 3: SCARICO A CASCATA (Inseguimento orbitale + Stessa velocità asteroidi)
        // =========================================================================
        currentState = CargoState.Discharging;

        int shardCount = Mathf.Clamp(_totalIridium, minVisualShards, maxVisualShards);
        int basePerShard = _totalIridium / shardCount;
        int remainder = _totalIridium % shardCount;
        float interval = 1f / Mathf.Max(1f, shardsPerSecond);

        int absorbedCount = 0;

        for (int i = 0; i < shardCount; i++)
        {
            int shardAmount = basePerShard + (i < remainder ? 1 : 0);
            
            // Bersaglio esatto del deposito aggiornato dinamicamente
            Vector3 intakeTarget = _targetTransform != null 
                ? _targetTransform.position 
                : (IridiumVaultController.Instance != null ? IridiumVaultController.Instance.GetIntakePosition() : transform.position);

            SpawnBellyShard(intakeTarget, shardAmount, () =>
            {
                absorbedCount++;
            });

            // Attesa cadenzata mantenendo la nave perfettamente in orbita sopra il deposito
            float waitTimer = 0f;
            while (waitTimer < interval)
            {
                waitTimer += Time.deltaTime;
                UpdateOrbitalHover();
                yield return null;
            }
        }

        // Attende che l'ultimo frammento sia entrato completamente nel nucleo del deposito
        float failsafeTimer = 0f;
        while (absorbedCount < shardCount && failsafeTimer < 12.0f)
        {
            failsafeTimer += Time.deltaTime;
            UpdateOrbitalHover();
            yield return null;
        }

        // Mostra il feedback a schermo del totale complessivo depositato
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowPureIridiumFeedback(_totalIridium);
        }

        if (ShipTerminalController.Instance != null)
        {
            ShipTerminalController.Instance.ShowLog($"SCARICO COMPLETATO (+{_totalIridium} IRIDIO). CARGO IN PARTENZA.", LogCategory.Logistics, true);
        }

        // Breve pausa a motori al minimo prima di avviare la lenta ripartenza
        float postWait = 0f;
        while (postWait < postDischargeDelay)
        {
            postWait += Time.deltaTime;
            UpdateOrbitalHover();
            yield return null;
        }

        // =========================================================================
        // FASE 4: RIPARTENZA VERSO LO SPAZIO PROFONDO (Molto Lenta & Graduale)
        // =========================================================================
        currentState = CargoState.Departing;
        ReleaseDockSlot();
        SetEngineEmission(true);

        GetDynamicDockPose(out _, out Vector3 depNormal, out Vector3 depForward);
        Vector3 outwardSpaceDir = (depForward + depNormal * 0.35f).normalized;

        float depTimer = 0f;

        while (depTimer < departureLifetime)
        {
            depTimer += Time.deltaTime;
            float tDep = Mathf.Clamp01(depTimer / departureLifetime);
            float speedMultiplier = departureAcceleration != null ? departureAcceleration.Evaluate(tDep) : tDep;
            float currentSpeed = Mathf.Lerp(departureSpeedStart, departureSpeedEnd, speedMultiplier);

            // Incurvatura graduale della rotta in allontanamento
            float curveProgress = Mathf.Clamp01(depTimer / departureCurveDuration);
            Vector3 currentFlightDir = Vector3.Slerp(depForward, outwardSpaceDir, curveProgress);

            if (currentFlightDir != Vector3.zero)
            {
                OrientShipTo(currentFlightDir, depNormal);
            }

            // Moto RIGOROSAMENTE in avanti lungo l'asse principale delle due sfere (a circa 1/10 della velocità)
            Vector3 effectiveMoveDir = transform.TransformDirection(_modelLocalForward);
            transform.position += effectiveMoveDir * currentSpeed * Time.deltaTime;

            // Dissolvenza progressiva nella fase finale di fuga
            if (depTimer >= departureLifetime - fadeDuration)
            {
                float fadeAlpha = Mathf.Clamp01((departureLifetime - depTimer) / fadeDuration);
                ApplyFadeOut(fadeAlpha);
            }

            yield return null;
        }

        currentState = CargoState.Completed;
        ReleaseDockSlot();
        _onCompletedCallback?.Invoke();
        Destroy(gameObject);
    }

    private void ReleaseDockSlot()
    {
        if (_slotReleased) return;
        _slotReleased = true;
        _onSlotReleasedCallback?.Invoke();
        _onSlotReleasedCallback = null;
    }

    private void OnDestroy()
    {
        ReleaseDockSlot();
    }

    /// <summary>
    /// Mantiene la nave agganciata all'orbita del magazzino in tempo reale con fluttuazione dolce.
    /// </summary>
    private void UpdateOrbitalHover()
    {
        GetDynamicDockPose(out Vector3 dockPos, out Vector3 dockNormal, out Vector3 dockForward);

        float offset = Mathf.Sin(Time.time * hoverFloatFrequency) * hoverFloatAmplitude;
        transform.position = dockPos + (dockNormal * offset);
        OrientShipTo(dockForward, dockNormal);
    }

    private void SpawnBellyShard(Vector3 targetPos, int amount, Action onAbsorbed)
    {
        IridiumShard shard = null;
        if (IridiumShardPool.Instance != null)
        {
            shard = IridiumShardPool.Instance.GetAvailableShard();
        }

        GetDynamicDockPose(out _, out Vector3 dockNormal, out _);
        Vector3 spawnPos = bellyEjectionPoint != null
            ? bellyEjectionPoint.position
            : transform.position - (dockNormal * 0.08f);

        // Direzione rigorosamente verso il basso (verso il deposito)
        Vector3 downwardDir = (targetPos - spawnPos).sqrMagnitude > 0.001f
            ? (targetPos - spawnPos).normalized
            : -dockNormal;

        // Durata di volo lenta e lineare proporzionale alla quota della nave
        float distToTarget = Vector3.Distance(spawnPos, targetPos);
        float calculatedDuration = Mathf.Clamp(distToTarget / Mathf.Max(0.1f, shardSpeed), 0.6f, 8.0f);

        if (shard != null)
        {
            shard.LaunchDirectDrop(spawnPos, targetPos, downwardDir, calculatedDuration, emissionRadius, () =>
            {
                if (IridiumVaultController.Instance != null)
                {
                    IridiumVaultController.Instance.Deposit(amount, false);
                }
                else if (GameManager.Instance != null)
                {
                    GameManager.Instance.AddPureIridium(amount);
                }

                onAbsorbed?.Invoke();
            });
        }
        else
        {
            if (IridiumVaultController.Instance != null)
            {
                IridiumVaultController.Instance.Deposit(amount, false);
            }
            onAbsorbed?.Invoke();
        }
    }

    private Vector3 CalculateCubicBezier(float t, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
    {
        float u = 1f - t;
        float tt = t * t;
        float uu = u * u;
        float uuu = uu * u;
        float ttt = tt * t;

        return (uuu * p0) + (3f * uu * t * p1) + (3f * u * tt * p2) + (ttt * p3);
    }

    private void SetEngineEmission(bool active)
    {
        if (engineTrails != null)
        {
            foreach (var tr in engineTrails)
            {
                if (tr != null) tr.emitting = active;
            }
        }

        if (engineParticles != null)
        {
            foreach (var ps in engineParticles)
            {
                if (ps != null)
                {
                    if (active) ps.Play();
                    else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }
    }

    private void ApplyFadeOut(float alpha)
    {
        Vector3 baseScale = multiplyPrefabScale ? (_originalLocalScale * cargoScale) : (Vector3.one * cargoScale);
        transform.localScale = baseScale * alpha;

        if (engineTrails != null)
        {
            foreach (var tr in engineTrails)
            {
                if (tr != null) tr.emitting = false;
            }
        }

        if (shipRenderers != null)
        {
            foreach (var r in shipRenderers)
            {
                if (r == null) continue;
                foreach (var mat in r.materials)
                {
                    if (mat.HasProperty("_BaseColor"))
                    {
                        Color c = mat.GetColor("_BaseColor");
                        c.a = alpha;
                        mat.SetColor("_BaseColor", c);
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        Color c = mat.color;
                        c.a = alpha;
                        mat.color = c;
                    }
                }
            }
        }
    }

    private void EnsureVisualComponents()
    {
        if (shipRenderers == null || shipRenderers.Length == 0)
        {
            shipRenderers = GetComponentsInChildren<Renderer>(true);
        }

        if (engineTrails == null || engineTrails.Length == 0)
        {
            engineTrails = GetComponentsInChildren<TrailRenderer>(true);
        }

        if (engineParticles == null || engineParticles.Length == 0)
        {
            engineParticles = GetComponentsInChildren<ParticleSystem>(true);
        }
    }
}
