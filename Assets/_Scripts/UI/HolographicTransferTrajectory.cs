// --- File: _Scripts\UI\HolographicTransferTrajectory.cs ---
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System;

/// <summary>
/// Gestisce la visualizzazione delle traiettorie 3D e delle sonde spaziali in volo
/// sincronizzate in tempo reale con i dati di missione di DroneManager.
/// - Andata e ritorno seguono segmenti rettilinei con intercettazione/sgancio fissi nello spazio.
/// - Le sonde di Esplorazione e Ricerca compiono orbite attorno al bersaglio in movimento
///   prima di eseguire una fionda gravitazionale tangenziale lungo il segmento di ritorno.
/// </summary>
public class HolographicTransferTrajectory : MonoBehaviour
{
    private class ActiveFlightVisual
    {
        public int slotIndex;
        public LineRenderer trajectoryLine;
        public GameObject shipInstance;
        public SpriteRenderer dotSpriteRenderer;
        public LineRenderer verticalStemLine;
        public Transform iconRootTransform;
        public GameObject instantiatedCustomIcon;
        public SpriteRenderer iconSpriteRenderer;
        public LineRenderer shipTrail;
        public readonly List<Vector3> trailPoints = new List<Vector3>();
        public Vector3 lastShipPos;
        public bool hasShipPos;
        public int lastTier = -1;
        public Color targetColor;
    }

    private enum FlightPhase
    {
        Outbound,
        Orbiting,
        Returning
    }

    [Header("Materiale Linee e Navi")]
    [SerializeField] private Material trajectoryMaterial;
    [Tooltip("Spessore omogeneo della linea di traiettoria della sonda (identico alle orbite dei pianeti).")]
    public float lineWidth = 0.10f;

    [Header("Parametri Traiettoria & Orbite Locali")]
    [Tooltip("Se true, adatta automaticamente i tempi di andata, orbite e ritorno in base alla lunghezza geometrica per mantenere velocità costante senza accelerazioni o decelerazioni.")]
    public bool matchConstantSpeedAcrossPhases = true;
    [Tooltip("Frazione della durata totale impiegata per il viaggio di andata (usata se matchConstantSpeedAcrossPhases è false).")]
    [Range(0.15f, 0.48f)] public float outboundFraction = 0.38f;
    [Tooltip("Frazione della durata totale impiegata per le orbite attorno alla destinazione (usata se matchConstantSpeedAcrossPhases è false).")]
    [Range(0.05f, 0.50f)] public float orbitPhaseFraction = 0.24f;
    [Tooltip("Numero di orbite attorno alla destinazione prima della fionda gravitazionale.")]
    [Range(1, 5)] public int targetOrbitCount = 3;
    [Tooltip("Raggio base dell'orbita locale della sonda attorno alla destinazione (scalato per Tier).")]
    public float localOrbitBaseRadius = 0.38f;
    [Tooltip("Numero di segmenti per disegnare l'anello dell'orbita locale attorno al bersaglio.")]
    [Range(24, 96)] public int localOrbitSegments = 48;
    [Tooltip("Frazione della durata totale che le sonde di Colonizzazione trascorrono sul pianeta prima di ripartire (0.15 = 15%).")]
    [Range(0f, 0.50f)] public float colonizationSurfaceStayFraction = 0.15f;

    [Header("Colori Traiettoria")]
    [Tooltip("Colore del segmento di traiettoria lato Aurelia (partenza/rientro).")]
    public Color trajectoryStartColor = new Color(0.1f, 0.95f, 1f, 0.85f);
    [Tooltip("Se true, il lato destinazione della traiettoria e l'orbita locale usano il colore del corpo celeste bersaglio.")]
    public bool useDestinationColorOnTrajectory = true;
    [Tooltip("Colore lato destinazione usato se useDestinationColorOnTrajectory è false.")]
    public Color trajectoryEndColor = new Color(0.25f, 0.95f, 1f, 0.85f);

    [Header("Scia della Sonda (Ship Trail)")]
    [Tooltip("Se true, visualizza una sottile scia dietro la sonda durante il volo e le orbite.")]
    public bool showShipTrail = true;
    [Tooltip("Numero massimo di punti nella scia dinamica della sonda.")]
    [Range(6, 48)] public int trailPointCount = 24;
    [Tooltip("Spessore alla testa della scia della sonda (scalato per Tier).")]
    public float trailWidth = 0.045f;
    [Tooltip("Rapporto spessore coda/testa della scia (0 = punta sottile, 1 = uniforme).")]
    [Range(0f, 1f)] public float trailTailWidthRatio = 0.1f;
    [Tooltip("Distanza minima tra campioni consecutivi della scia (scalata per Tier).")]
    public float trailMinStep = 0.035f;
    [Tooltip("Colore della coda della scia (solitamente trasparente per dissolvenza).")]
    public Color trailStartColor = new Color(0.2f, 1f, 0.95f, 0f);
    [Tooltip("Colore della testa della scia vicino alla sonda.")]
    public Color trailEndColor = new Color(0.2f, 1f, 0.95f, 0.80f);

    [Header("Visualizzazione Sonda 3D")]
    [Tooltip("Sprite per il pallino della sonda in volo sulla traiettoria.")]
    public Sprite probeSprite;
    [Tooltip("Colore/tinta del pallino della sonda 3D in volo.")]
    public Color probeColor = new Color(0.2f, 1f, 0.95f, 1f);
    [Tooltip("Scala del pallino della sonda nel mondo 3D.")]
    public float probeScale = 1.25f;
    [Tooltip("Se true, il pallino e il segnalatore della sonda mantengono dimensioni costanti a schermo durante lo zoom della telecamera.")]
    public bool keepConstantScreenSize = true;
    [Tooltip("Distanza focale di riferimento per il calcolo delle dimensioni costanti (Tier 1 = 18).")]
    public float referenceDistance = 18f;

    [Header("Segnalatore Sonda 3D (Stile Destinazioni)")]
    [Tooltip("Se true, mostra sopra ciascuna sonda in volo lo stelo verticale con il segnalatore identico ai settori.")]
    public bool showProbeIndicator = true;
    [Tooltip("Prefab personalizzato dell'icona da istanziare in cima al segmento verticale (es. HoloIconPrefab).")]
    public GameObject customIconPrefab;
    [Tooltip("Icona costante mostrata nel segnalatore di tutte le sonde in viaggio (se null carica Icons/spaceship).")]
    public Sprite probeMarkerIconSprite;
    [Tooltip("Colore statico del contorno circolare del segnalatore sonda (nessuna colorazione dinamica).")]
    public Color probeIndicatorRingColor = new Color(0f, 0.95f, 1f, 0.85f);
    [Tooltip("Altezza base dello stelo verticale che sale dalla traiettoria verso l'icona.")]
    public float stemHeight = 0.45f;
    [Tooltip("Spessore del segmento verticale.")]
    public float stemWidth = 0.012f;
    [Tooltip("Colore del segmento verticale (se alpha <= 0.05 eredita probeColor).")]
    public Color stemColor = new Color(0.7f, 0.7f, 0.7f, 1f);
    [Tooltip("Raggio di riferimento dell'anello per calcolare la scala dell'icona (allineato ai settori).")]
    public float ringRadius = 0.16f;
    [Tooltip("Moltiplicatore di scala per l'icona del segnalatore sonda.")]
    public float iconScaleMultiplier = 1.0f;

    private Camera _holoCamera;
    private Sprite _cachedProceduralCircleSprite;
    private Sprite _cachedSpaceshipSprite;
    private Material _sharedSpriteMaterial;
    private Material _sharedStemMaterial;
    private int _currentTier = 1;
    private readonly Dictionary<int, ActiveFlightVisual> _activeFlights = new Dictionary<int, ActiveFlightVisual>();
    private readonly HashSet<HolographicCelestialDot> _trackedIncomingDots = new HashSet<HolographicCelestialDot>();
    private readonly HashSet<int> _tempCurrentSlots = new HashSet<int>();
    private readonly HashSet<HolographicCelestialDot> _tempActiveDots = new HashSet<HolographicCelestialDot>();
    private readonly List<int> _tempToRemoveSlots = new List<int>();
    private Vector3[] _orbitRingPoints;
    private readonly Vector3[] _segmentPoints = new Vector3[2];

    public void Setup(Camera cam, Material mat, Sprite customSprite = null, Color? customColor = null, float? customScale = null)
    {
        _holoCamera = cam;
        trajectoryMaterial = mat;
        if (customSprite != null) probeSprite = customSprite;
        if (customColor.HasValue) probeColor = customColor.Value;
        if (customScale.HasValue) probeScale = customScale.Value;
    }

    public Sprite GetProbeSprite()
    {
        return GetProbeDotSprite();
    }

    public Sprite GetProbeDotSprite()
    {
        if (probeSprite != null) return probeSprite;

        if (_cachedProceduralCircleSprite == null)
        {
            _cachedProceduralCircleSprite = HolographicMap3DController.CreateProceduralCircleSprite();
        }
        return _cachedProceduralCircleSprite;
    }

    public Sprite GetProbeMarkerIconSprite()
    {
        if (probeMarkerIconSprite != null) return probeMarkerIconSprite;

        if (_cachedSpaceshipSprite == null)
        {
            _cachedSpaceshipSprite = Resources.Load<Sprite>("Icons/spaceship")
                                  ?? Resources.Load<Sprite>("spaceship");
        }
        return _cachedSpaceshipSprite;
    }

    public void SetProbeVisuals(Sprite sprite, Color? color = null, float? scale = null)
    {
        if (sprite != null) probeSprite = sprite;
        if (color.HasValue) probeColor = color.Value;
        if (scale.HasValue) probeScale = scale.Value;

        Sprite dotSprite = GetProbeDotSprite();
        foreach (var kvp in _activeFlights)
        {
            if (kvp.Value == null) continue;
            if (kvp.Value.dotSpriteRenderer != null)
            {
                if (dotSprite != null) kvp.Value.dotSpriteRenderer.sprite = dotSprite;
                kvp.Value.dotSpriteRenderer.color = probeColor;
            }
            if (kvp.Value.shipTrail != null)
            {
                kvp.Value.shipTrail.startColor = trailStartColor;
                kvp.Value.shipTrail.endColor = trailEndColor;
            }
        }
    }

    public void RefreshActiveProbeMarkers()
    {
        Sprite dotSprite = GetProbeDotSprite();
        Color effectiveStemCol = GetEffectiveStemColor();

        foreach (var kvp in _activeFlights)
        {
            var visual = kvp.Value;
            if (visual == null) continue;

            if (visual.dotSpriteRenderer != null)
            {
                if (dotSprite != null) visual.dotSpriteRenderer.sprite = dotSprite;
                visual.dotSpriteRenderer.color = probeColor;
            }

            if (visual.verticalStemLine != null)
            {
                visual.verticalStemLine.startWidth = stemWidth;
                visual.verticalStemLine.endWidth = stemWidth;
                visual.verticalStemLine.startColor = effectiveStemCol;
                visual.verticalStemLine.endColor = effectiveStemCol;
            }

            SetupProbeIconVisuals(visual);

            if (visual.hasShipPos && visual.shipInstance != null && visual.shipInstance.activeSelf)
            {
                UpdateShipVisual(visual, visual.lastShipPos);
            }
        }
    }

    public void SetLineWidth(float w)
    {
        lineWidth = w;
        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(_currentTier);
        float effectiveWidth = w * tierMultiplier;
        float effectiveTrailWidth = trailWidth * tierMultiplier;
        foreach (var kvp in _activeFlights)
        {
            if (kvp.Value == null) continue;
            if (kvp.Value.trajectoryLine != null)
            {
                kvp.Value.trajectoryLine.startWidth = effectiveWidth;
                kvp.Value.trajectoryLine.endWidth = effectiveWidth;
            }
            if (kvp.Value.shipTrail != null)
            {
                kvp.Value.shipTrail.startWidth = effectiveTrailWidth * trailTailWidthRatio;
                kvp.Value.shipTrail.endWidth = effectiveTrailWidth;
            }
        }
    }

    public void UpdateFlights(int currentTier, int currentPlanetIdx, Func<string, HolographicCelestialDot> dotFinder)
    {
        _currentTier = currentTier;
        if (DroneManager.Instance == null || DroneManager.Instance.activeDrones == null)
        {
            ClearAllFlights();
            return;
        }

        var activeDrones = DroneManager.Instance.activeDrones;
        _tempCurrentSlots.Clear();
        _tempActiveDots.Clear();
        DateTime now = DateTime.UtcNow;
        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(currentTier);

        for (int i = 0; i < activeDrones.Count; i++)
        {
            var drone = activeDrones[i];
            if (drone == null || drone.targetData == null) continue;
            if (drone.isCompleted) continue;

            // Filtro: visualizza tutte le sonde in volo appartenenti al Tier visualizzato
            if (drone.targetData.tierDistanceLevel != currentTier)
                continue;

            // Se la missione è programmata in attesa di finestra, la sonda è ancora in rampa di lancio
            if (now < drone.launchTime)
            {
                if (_activeFlights.TryGetValue(drone.slotIndex, out var preVisual))
                {
                    if (preVisual.trajectoryLine != null) preVisual.trajectoryLine.enabled = false;
                    if (preVisual.shipInstance != null) preVisual.shipInstance.SetActive(false);
                    if (preVisual.shipTrail != null) preVisual.shipTrail.enabled = false;
                    preVisual.hasShipPos = false;
                    preVisual.trailPoints.Clear();
                }
                continue;
            }

            // Calcolo progresso temporale (0.0 -> 1.0)
            double totalDuration = (drone.returnTime - drone.launchTime).TotalSeconds;
            if (totalDuration <= 0.001) totalDuration = drone.targetData.durationSeconds;
            if (totalDuration <= 0.001) totalDuration = 1.0;
            double elapsed = (now - drone.launchTime).TotalSeconds;
            float t = Mathf.Clamp01((float)(elapsed / totalDuration));
            if (t >= 1f) continue;

            _tempCurrentSlots.Add(drone.slotIndex);

            HolographicCelestialDot dot = dotFinder != null ? dotFinder(drone.targetData.id) : null;
            if (dot != null)
            {
                _tempActiveDots.Add(dot);
                dot.hasActiveFlightIncoming = true;
            }

            Color targetColor = dot != null ? dot.dotColor : Color.cyan;
            if (!_activeFlights.TryGetValue(drone.slotIndex, out ActiveFlightVisual visual))
            {
                visual = CreateFlightVisual(drone.slotIndex, targetColor);
                _activeFlights[drone.slotIndex] = visual;
            }
            visual.targetColor = targetColor;

            if (visual.lastTier != currentTier)
            {
                visual.trailPoints.Clear();
                visual.lastTier = currentTier;
            }

            if (visual.trajectoryLine != null && !visual.trajectoryLine.enabled)
                visual.trajectoryLine.enabled = true;
            if (visual.shipInstance != null && !visual.shipInstance.activeSelf)
                visual.shipInstance.SetActive(true);

            Vector3 originPos = HolographicMap3DController.Instance != null
                ? HolographicMap3DController.Instance.GetPlayerPlanetPosition()
                : transform.position;

            bool useOrbitalSlingshot = drone.missionType != DroneMissionType.Colonization;
            float localOrbitRadius = localOrbitBaseRadius * tierMultiplier;
            Vector3 shipPos;
            Vector3 segmentFocusPos;

            if (useOrbitalSlingshot)
            {
                shipPos = EvaluateOrbitalSlingshotFlight(
                    drone, dot, visual, originPos, totalDuration, now, t, tierMultiplier, localOrbitRadius, out segmentFocusPos);
            }
            else
            {
                shipPos = EvaluateDirectRoundTripFlight(
                    drone, dot, visual, originPos, totalDuration, now, t, tierMultiplier, out segmentFocusPos);
            }

            // Evita che la sonda si sovrapponga al pianeta madre al lancio e all'atterraggio finale
            float minPlanetRadius = 0.20f * tierMultiplier;
            if (Vector3.Distance(shipPos, originPos) < minPlanetRadius)
            {
                Vector3 dir = segmentFocusPos - originPos;
                Vector3 launchDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
                shipPos = originPos + (launchDir * (minPlanetRadius * 1.05f));
            }

            UpdateShipVisual(visual, shipPos);
            UpdateShipTrail(visual, shipPos, tierMultiplier, localOrbitRadius);
        }

        // Resetta lo stato di incoming per i dot che non hanno più sonde in volo
        foreach (var dot in _trackedIncomingDots)
        {
            if (dot != null && !_tempActiveDots.Contains(dot))
            {
                dot.hasActiveFlightIncoming = false;
                dot.ResetRingToIdle();
            }
        }
        _trackedIncomingDots.Clear();
        foreach (var dot in _tempActiveDots)
        {
            _trackedIncomingDots.Add(dot);
        }

        // Rimuovi voli non più attivi in questo tier o completati
        _tempToRemoveSlots.Clear();
        foreach (var kvp in _activeFlights)
        {
            if (!_tempCurrentSlots.Contains(kvp.Key))
            {
                _tempToRemoveSlots.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _tempToRemoveSlots.Count; i++)
        {
            int slot = _tempToRemoveSlots[i];
            if (_activeFlights.TryGetValue(slot, out var vis))
            {
                DestroyFlightVisual(vis);
                _activeFlights.Remove(slot);
            }
        }
    }

    private Vector3 EvaluateDirectRoundTripFlight(
        DroneManager.ActiveDrone drone,
        HolographicCelestialDot dot,
        ActiveFlightVisual visual,
        Vector3 originPos,
        double totalDuration,
        DateTime now,
        float t,
        float tierMultiplier,
        out Vector3 segmentEndpoint)
    {
        float fStay = Mathf.Clamp(colonizationSurfaceStayFraction, 0f, 0.50f);
        float travelBudget = Mathf.Max(0.10f, 1f - fStay);
        float fOut = travelBudget * 0.5f;
        float fRet = travelBudget * 0.5f;

        Vector3 arrivalPos = originPos;
        Vector3 departurePos = originPos;
        int iterations = matchConstantSpeedAcrossPhases ? 3 : 1;

        for (int iter = 0; iter < iterations; iter++)
        {
            DateTime arrivalTime = drone.launchTime.AddSeconds(totalDuration * fOut);
            DateTime departureTime = drone.launchTime.AddSeconds(totalDuration * (fOut + fStay));
            float secToArrival = (float)(arrivalTime - now).TotalSeconds;
            float secToDeparture = (float)(departureTime - now).TotalSeconds;

            arrivalPos = PredictDotPosition(dot, secToArrival, originPos, tierMultiplier);
            departurePos = PredictDotPosition(dot, secToDeparture, originPos, tierMultiplier);

            if (matchConstantSpeedAcrossPhases)
            {
                float lenOut = Vector3.Distance(originPos, arrivalPos);
                float lenRet = Vector3.Distance(departurePos, originPos);
                float totalLen = Mathf.Max(0.001f, lenOut + lenRet);
                fOut = travelBudget * (lenOut / totalLen);
                fRet = Mathf.Max(0.001f, travelBudget - fOut);
            }
        }

        float stayEndT = fOut + fStay;

        if (t < fOut)
        {
            float u = Mathf.Clamp01(t / Mathf.Max(0.0001f, fOut));
            segmentEndpoint = arrivalPos;
            if (visual.trajectoryLine != null) visual.trajectoryLine.enabled = true;
            UpdateStraightSegment(visual.trajectoryLine, originPos, arrivalPos, isReturning: false, visual.targetColor, tierMultiplier);
            return Vector3.Lerp(originPos, arrivalPos, u);
        }

        if (t < stayEndT)
        {
            // Sosta sulla superficie del pianeta: segue il moto di rivoluzione del bersaglio
            Vector3 currentCenter = dot != null ? dot.transform.position : arrivalPos;
            segmentEndpoint = currentCenter;
            if (visual.trajectoryLine != null) visual.trajectoryLine.enabled = false;
            return currentCenter;
        }

        // Ritorno rettilineo fisso nello spazio dal punto di decollo ad Aurelia
        float retProgress = Mathf.Clamp01((t - stayEndT) / Mathf.Max(0.0001f, fRet));
        segmentEndpoint = departurePos;
        if (visual.trajectoryLine != null) visual.trajectoryLine.enabled = true;
        UpdateStraightSegment(visual.trajectoryLine, departurePos, originPos, isReturning: true, visual.targetColor, tierMultiplier);
        return Vector3.Lerp(departurePos, originPos, retProgress);
    }

    private Vector3 EvaluateOrbitalSlingshotFlight(
        DroneManager.ActiveDrone drone,
        HolographicCelestialDot dot,
        ActiveFlightVisual visual,
        Vector3 originPos,
        double totalDuration,
        DateTime now,
        float t,
        float tierMultiplier,
        float localOrbitRadius,
        out Vector3 segmentFocusPos)
    {
        float fOut = Mathf.Clamp(outboundFraction, 0.10f, 0.45f);
        float fOrb = Mathf.Clamp(orbitPhaseFraction, 0.05f, 1f - fOut - 0.10f);
        float fRet = Mathf.Max(0.05f, 1f - fOut - fOrb);

        Vector3 arrivalCenter = originPos;
        Vector3 departureCenter = originPos;
        Vector3 entryPos = originPos;
        Vector3 departurePos = originPos;
        float entryAngleRad = 0f;
        float exitAngleRad = 0f;
        float totalSweep = 0f;

        int iterations = matchConstantSpeedAcrossPhases ? 3 : 1;
        int safeOrbits = Mathf.Max(1, targetOrbitCount);

        for (int iter = 0; iter < iterations; iter++)
        {
            float iterOrbitEndT = fOut + fOrb;
            DateTime arrivalTime = drone.launchTime.AddSeconds(totalDuration * fOut);
            DateTime departureTime = drone.launchTime.AddSeconds(totalDuration * iterOrbitEndT);
            float secToArrival = (float)(arrivalTime - now).TotalSeconds;
            float secToDeparture = (float)(departureTime - now).TotalSeconds;

            arrivalCenter = PredictDotPosition(dot, secToArrival, originPos, tierMultiplier);
            departureCenter = PredictDotPosition(dot, secToDeparture, originPos, tierMultiplier);

            // Angoli di ingresso e uscita tangenziali sul piano orbitale XZ attorno alla destinazione
            entryAngleRad = ComputeTangentOrbitAngleRad(originPos, arrivalCenter, localOrbitRadius, isArrival: true);
            exitAngleRad = ComputeTangentOrbitAngleRad(originPos, departureCenter, localOrbitRadius, isArrival: false);

            entryPos = arrivalCenter + new Vector3(Mathf.Cos(entryAngleRad), 0f, Mathf.Sin(entryAngleRad)) * localOrbitRadius;
            departurePos = departureCenter + new Vector3(Mathf.Cos(exitAngleRad), 0f, Mathf.Sin(exitAngleRad)) * localOrbitRadius;

            float deltaAlign = RepeatRadians(exitAngleRad - entryAngleRad);
            int fullTurns = deltaAlign > Mathf.PI ? (safeOrbits - 1) : safeOrbits;
            totalSweep = (fullTurns * Mathf.PI * 2f) + deltaAlign;

            if (matchConstantSpeedAcrossPhases)
            {
                float lenOut = Vector3.Distance(originPos, entryPos);
                float lenOrb = localOrbitRadius * totalSweep;
                float lenRet = Vector3.Distance(departurePos, originPos);
                float totalLen = Mathf.Max(0.001f, lenOut + lenOrb + lenRet);

                fOut = lenOut / totalLen;
                fOrb = lenOrb / totalLen;
                fRet = Mathf.Max(0.001f, lenRet / totalLen);
            }
        }

        float orbitEndT = fOut + fOrb;

        FlightPhase phase;
        if (t < fOut) phase = FlightPhase.Outbound;
        else if (t < orbitEndT) phase = FlightPhase.Orbiting;
        else phase = FlightPhase.Returning;

        if (phase == FlightPhase.Outbound)
        {
            float u = Mathf.Clamp01(t / Mathf.Max(0.0001f, fOut));
            segmentFocusPos = entryPos;
            UpdateStraightSegment(visual.trajectoryLine, originPos, entryPos, isReturning: false, visual.targetColor, tierMultiplier);
            return Vector3.Lerp(originPos, entryPos, u);
        }

        if (phase == FlightPhase.Orbiting)
        {
            float u = Mathf.Clamp01((t - fOut) / Mathf.Max(0.0001f, fOrb));
            Vector3 currentCenter = dot != null ? dot.transform.position : arrivalCenter;
            segmentFocusPos = currentCenter;

            float currentTheta = entryAngleRad + (totalSweep * u);
            UpdateLocalOrbitGeometry(visual.trajectoryLine, currentCenter, localOrbitRadius, visual.targetColor, tierMultiplier);

            return currentCenter + new Vector3(Mathf.Cos(currentTheta), 0f, Mathf.Sin(currentTheta)) * localOrbitRadius;
        }

        // Fase di Ritorno: traiettoria rettilinea fissa nello spazio dal punto di sgancio ad Aurelia
        float retProgress = Mathf.Clamp01((t - orbitEndT) / Mathf.Max(0.0001f, fRet));
        segmentFocusPos = departurePos;
        UpdateStraightSegment(visual.trajectoryLine, departurePos, originPos, isReturning: true, visual.targetColor, tierMultiplier);
        return Vector3.Lerp(departurePos, originPos, retProgress);
    }

    private Vector3 PredictDotPosition(HolographicCelestialDot dot, float offsetSeconds, Vector3 originPos, float tierMultiplier)
    {
        if (dot == null)
        {
            return originPos + Vector3.forward * (10f * tierMultiplier);
        }

        if (dot.parentOrbit != null)
        {
            return dot.parentOrbit.PredictPosition(offsetSeconds);
        }

        return dot.transform.position;
    }

    private float ComputeTangentOrbitAngleRad(Vector3 originPos, Vector3 planetCenter, float orbitRadius, bool isArrival)
    {
        Vector3 delta = isArrival ? (planetCenter - originPos) : (originPos - planetCenter);
        float distXZ = Mathf.Sqrt((delta.x * delta.x) + (delta.z * delta.z));
        float alpha = Mathf.Atan2(delta.z, delta.x);
        float ratio = Mathf.Clamp(orbitRadius / Mathf.Max(0.001f, distXZ), 0f, 0.95f);
        float asinRatio = Mathf.Asin(ratio);

        // Orbita antioraria (CCW) nel piano XZ: ingresso ed uscita risultano tangenti senza discontinuità
        return isArrival
            ? alpha - ((Mathf.PI * 0.5f) + asinRatio)
            : alpha - ((Mathf.PI * 0.5f) - asinRatio);
    }

    private static float RepeatRadians(float rad)
    {
        const float twoPi = Mathf.PI * 2f;
        float r = rad % twoPi;
        return r < 0f ? r + twoPi : r;
    }

    private Color GetEffectiveDestinationColor(Color targetColor, float alpha)
    {
        Color baseCol = useDestinationColorOnTrajectory ? targetColor : trajectoryEndColor;
        return new Color(baseCol.r, baseCol.g, baseCol.b, alpha);
    }

    private void UpdateStraightSegment(LineRenderer line, Vector3 start, Vector3 end, bool isReturning, Color targetColor, float tierMultiplier)
    {
        if (line == null) return;

        float effectiveLineWidth = lineWidth * tierMultiplier;
        line.loop = false;
        line.positionCount = 2;
        line.startWidth = effectiveLineWidth;
        line.endWidth = effectiveLineWidth;

        _segmentPoints[0] = start;
        _segmentPoints[1] = end;
        line.SetPositions(_segmentPoints);

        Color startCol = trajectoryStartColor;
        Color destCol = GetEffectiveDestinationColor(targetColor, trajectoryStartColor.a);
        line.startColor = isReturning ? destCol : startCol;
        line.endColor = isReturning ? startCol : destCol;
    }

    private void UpdateLocalOrbitGeometry(LineRenderer line, Vector3 center, float radius, Color targetColor, float tierMultiplier)
    {
        if (line == null) return;

        int segments = Mathf.Max(16, localOrbitSegments);
        if (_orbitRingPoints == null || _orbitRingPoints.Length != segments)
        {
            _orbitRingPoints = new Vector3[segments];
        }

        for (int i = 0; i < segments; i++)
        {
            float rad = (i / (float)segments) * Mathf.PI * 2f;
            _orbitRingPoints[i] = center + new Vector3(Mathf.Cos(rad) * radius, 0f, Mathf.Sin(rad) * radius);
        }

        float effectiveLineWidth = lineWidth * tierMultiplier;
        line.loop = true;
        line.positionCount = segments;
        line.startWidth = effectiveLineWidth;
        line.endWidth = effectiveLineWidth;
        line.SetPositions(_orbitRingPoints);

        float orbitAlpha = Mathf.Min(1f, trajectoryStartColor.a * 0.85f);
        Color destCol = GetEffectiveDestinationColor(targetColor, orbitAlpha);
        Color orbitTint = Color.Lerp(new Color(trajectoryStartColor.r, trajectoryStartColor.g, trajectoryStartColor.b, orbitAlpha), destCol, 0.5f);
        line.startColor = orbitTint;
        line.endColor = orbitTint;
    }

    private void UpdateShipVisual(ActiveFlightVisual visual, Vector3 shipPos)
    {
        if (visual == null || visual.shipInstance == null) return;

        visual.lastShipPos = shipPos;
        visual.hasShipPos = true;
        visual.shipInstance.transform.position = shipPos;

        if (_holoCamera == null) return;

        float dist = Vector3.Distance(_holoCamera.transform.position, shipPos);
        float linearRatio = dist / Mathf.Max(0.1f, referenceDistance);
        float iconScaleFactor = keepConstantScreenSize ? linearRatio : 1f;

        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(_currentTier);
        float baseTierDist = referenceDistance * tierMultiplier;
        float distRatioFromTierBase = dist / Mathf.Max(0.1f, baseTierDist);
        float dotScaleFactor = tierMultiplier * Mathf.Pow(Mathf.Max(0.01f, distRatioFromTierBase), 0.35f);

        // 1. Pallino pieno sulla traiettoria (analogo al MapDot dei settori)
        if (visual.dotSpriteRenderer != null)
        {
            visual.dotSpriteRenderer.transform.localPosition = Vector3.zero;
            visual.dotSpriteRenderer.transform.rotation = _holoCamera.transform.rotation;
            float effectiveDotScale = keepConstantScreenSize
                ? (probeScale * dotScaleFactor)
                : (probeScale * tierMultiplier);
            visual.dotSpriteRenderer.transform.localScale = Vector3.one * effectiveDotScale;
        }

        bool hideIndicatorNearCamera = HolographicMap3DController.Instance != null
            && (HolographicMap3DController.Instance.IsReturningToPlanet || HolographicMap3DController.Instance.IsEnteringMap)
            && dist < 7.0f;
        bool indicatorActive = showProbeIndicator && !hideIndicatorNearCamera;

        // 2. Segmento verticale (stelo)
        float currentStemHeight = stemHeight * iconScaleFactor;
        Vector3 basePos = shipPos;
        Vector3 topPos = basePos + (Vector3.up * currentStemHeight);

        if (visual.verticalStemLine != null)
        {
            visual.verticalStemLine.enabled = indicatorActive;
            if (indicatorActive)
            {
                visual.verticalStemLine.startWidth = stemWidth;
                visual.verticalStemLine.endWidth = stemWidth;
                visual.verticalStemLine.SetPosition(0, basePos);
                visual.verticalStemLine.SetPosition(1, topPos);
            }
        }

        // 3. Segnalatore grafico della sonda in cima allo stelo (identico ai settori, senza contorno dinamico)
        if (visual.iconRootTransform != null)
        {
            if (visual.iconRootTransform.gameObject.activeSelf != indicatorActive)
            {
                visual.iconRootTransform.gameObject.SetActive(indicatorActive);
            }

            if (indicatorActive)
            {
                visual.iconRootTransform.position = topPos;
                visual.iconRootTransform.rotation = _holoCamera.transform.rotation;

                bool isUIPrefab = customIconPrefab != null && customIconPrefab.GetComponent<RectTransform>() != null;
                if (isUIPrefab)
                {
                    Canvas iconCanvas = visual.iconRootTransform.GetComponent<Canvas>();
                    if (iconCanvas != null)
                    {
                        if (!iconCanvas.enabled) iconCanvas.enabled = true;
                        if (iconCanvas.worldCamera != _holoCamera) iconCanvas.worldCamera = _holoCamera;
                    }

                    RectTransform iconRt = visual.instantiatedCustomIcon != null
                        ? visual.instantiatedCustomIcon.GetComponent<RectTransform>()
                        : null;
                    float pixelWidth = 130f;
                    if (iconRt != null)
                    {
                        if (iconRt.rect.width > 5f) pixelWidth = iconRt.rect.width;
                        else if (iconRt.sizeDelta.x > 5f) pixelWidth = iconRt.sizeDelta.x;
                    }

                    RectTransform rootRt = visual.iconRootTransform.GetComponent<RectTransform>();
                    if (rootRt != null)
                    {
                        rootRt.sizeDelta = new Vector2(pixelWidth, pixelWidth);
                    }

                    float targetWorldDiameter = (ringRadius * 2.2f * iconScaleMultiplier) * iconScaleFactor;
                    float uiScale = targetWorldDiameter / pixelWidth;
                    visual.iconRootTransform.localScale = Vector3.one * uiScale;
                }
                else
                {
                    if (visual.iconSpriteRenderer != null && !visual.iconSpriteRenderer.enabled)
                    {
                        visual.iconSpriteRenderer.enabled = true;
                        visual.iconSpriteRenderer.gameObject.SetActive(true);
                    }
                    float effectiveIconScale = (ringRadius * 0.72f * iconScaleMultiplier) * iconScaleFactor;
                    visual.iconRootTransform.localScale = Vector3.one * effectiveIconScale;
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (_holoCamera == null) return;

        foreach (var kvp in _activeFlights)
        {
            var visual = kvp.Value;
            if (visual == null || !visual.hasShipPos || visual.shipInstance == null || !visual.shipInstance.activeSelf)
                continue;

            UpdateShipVisual(visual, visual.lastShipPos);
        }
    }

    private void UpdateShipTrail(ActiveFlightVisual visual, Vector3 shipPos, float tierMultiplier, float localOrbitRadius)
    {
        if (visual.shipTrail == null) return;

        if (!showShipTrail)
        {
            visual.shipTrail.enabled = false;
            return;
        }

        var pts = visual.trailPoints;
        float minStep = Mathf.Max(0.002f, trailMinStep) * tierMultiplier;
        float maxJump = Mathf.Max(2.5f * localOrbitRadius, 2.0f * tierMultiplier);

        if (pts.Count == 0)
        {
            pts.Add(shipPos);
            pts.Add(shipPos);
        }
        else
        {
            Vector3 anchor = pts.Count >= 2 ? pts[pts.Count - 2] : pts[0];
            if (Vector3.Distance(anchor, shipPos) > maxJump)
            {
                pts.Clear();
                pts.Add(shipPos);
                pts.Add(shipPos);
            }
            else
            {
                pts[pts.Count - 1] = shipPos;
                if (Vector3.Distance(anchor, shipPos) >= minStep)
                {
                    pts.Add(shipPos);
                }
            }
        }

        int maxPoints = Mathf.Max(4, trailPointCount);
        while (pts.Count > maxPoints)
        {
            pts.RemoveAt(0);
        }

        if (pts.Count < 2)
        {
            visual.shipTrail.enabled = false;
            return;
        }

        float effectiveTrailWidth = trailWidth * tierMultiplier;
        visual.shipTrail.enabled = true;
        visual.shipTrail.startWidth = effectiveTrailWidth * trailTailWidthRatio;
        visual.shipTrail.endWidth = effectiveTrailWidth;
        visual.shipTrail.startColor = trailStartColor;
        visual.shipTrail.endColor = trailEndColor;
        visual.shipTrail.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++)
        {
            visual.shipTrail.SetPosition(i, pts[i]);
        }
    }

    private ActiveFlightVisual CreateFlightVisual(int slotIndex, Color targetColor)
    {
        ActiveFlightVisual visual = new ActiveFlightVisual();
        visual.slotIndex = slotIndex;
        visual.targetColor = targetColor;
        visual.lastTier = _currentTier;

        // 1. LineRenderer della traiettoria (Segmento rettilineo in volo / Anello locale in orbita)
        GameObject lineGo = new GameObject($"TrajectoryArc_Slot_{slotIndex}");
        lineGo.transform.SetParent(transform, false);
        visual.trajectoryLine = lineGo.AddComponent<LineRenderer>();
        visual.trajectoryLine.useWorldSpace = true;
        visual.trajectoryLine.alignment = LineAlignment.View;
        visual.trajectoryLine.numCapVertices = 4;
        visual.trajectoryLine.numCornerVertices = 4;
        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(_currentTier);
        float effectiveLineWidth = lineWidth * tierMultiplier;
        visual.trajectoryLine.positionCount = 2;
        visual.trajectoryLine.startWidth = effectiveLineWidth;
        visual.trajectoryLine.endWidth = effectiveLineWidth;
        if (trajectoryMaterial != null) visual.trajectoryLine.sharedMaterial = trajectoryMaterial;

        Color arcColor = new Color(0.1f, 0.95f, 1f, 0.85f);
        visual.trajectoryLine.startColor = arcColor;
        visual.trajectoryLine.endColor = new Color(targetColor.r, targetColor.g, targetColor.b, 0.85f);

        // 2. Scia dinamica dietro la sonda
        GameObject trailGo = new GameObject($"ShipTrail_Slot_{slotIndex}");
        trailGo.transform.SetParent(transform, false);
        visual.shipTrail = trailGo.AddComponent<LineRenderer>();
        visual.shipTrail.useWorldSpace = true;
        visual.shipTrail.alignment = LineAlignment.View;
        visual.shipTrail.numCapVertices = 4;
        visual.shipTrail.numCornerVertices = 4;
        float effectiveTrailWidth = trailWidth * tierMultiplier;
        visual.shipTrail.startWidth = effectiveTrailWidth * trailTailWidthRatio;
        visual.shipTrail.endWidth = effectiveTrailWidth;
        if (trajectoryMaterial != null) visual.shipTrail.sharedMaterial = trajectoryMaterial;
        visual.shipTrail.startColor = trailStartColor;
        visual.shipTrail.endColor = trailEndColor;
        visual.shipTrail.enabled = false;

        // 3. Struttura Segnalatore Sonda (identica ai settori: pallino su traiettoria + stelo verticale + icona spaceship)
        GameObject shipGo = new GameObject($"Ship_Slot_{slotIndex}");
        shipGo.transform.SetParent(transform, false);
        visual.shipInstance = shipGo;

        SetupProbeMapDot(visual);
        SetupProbeVerticalStem(visual);
        SetupProbeIconVisuals(visual);

        return visual;
    }

    private Material GetSharedSpriteMaterial()
    {
        if (_sharedSpriteMaterial == null)
        {
            Shader sShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sShader == null) sShader = Shader.Find("Sprites/Default");
            if (sShader != null)
            {
                _sharedSpriteMaterial = new Material(sShader);
            }
        }
        return _sharedSpriteMaterial;
    }

    private Material GetSharedStemMaterial()
    {
        if (_sharedStemMaterial == null)
        {
            Shader sShader = Shader.Find("Aetheris/HologramAdditive");
            if (sShader == null) sShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (sShader == null) sShader = Shader.Find("Sprites/Default");
            if (sShader != null)
            {
                _sharedStemMaterial = new Material(sShader);
            }
        }
        return _sharedStemMaterial;
    }

    private Color GetEffectiveStemColor()
    {
        return stemColor.a > 0.05f
            ? stemColor
            : new Color(probeColor.r, probeColor.g, probeColor.b, 0.65f);
    }

    private void SetupProbeMapDot(ActiveFlightVisual visual)
    {
        if (visual == null || visual.shipInstance == null) return;

        if (visual.dotSpriteRenderer == null)
        {
            GameObject dotGo = new GameObject("MapDot");
            dotGo.transform.SetParent(visual.shipInstance.transform, false);
            visual.dotSpriteRenderer = dotGo.AddComponent<SpriteRenderer>();
        }

        visual.dotSpriteRenderer.sprite = GetProbeDotSprite();
        visual.dotSpriteRenderer.color = probeColor;

        Material spriteMat = GetSharedSpriteMaterial();
        if (spriteMat != null)
        {
            visual.dotSpriteRenderer.sharedMaterial = spriteMat;
        }
    }

    private void SetupProbeVerticalStem(ActiveFlightVisual visual)
    {
        if (visual == null || visual.shipInstance == null) return;

        if (visual.verticalStemLine == null)
        {
            GameObject stemGo = new GameObject("VerticalStem");
            stemGo.transform.SetParent(visual.shipInstance.transform, false);
            visual.verticalStemLine = stemGo.AddComponent<LineRenderer>();
        }

        visual.verticalStemLine.useWorldSpace = true;
        visual.verticalStemLine.positionCount = 2;
        visual.verticalStemLine.startWidth = stemWidth;
        visual.verticalStemLine.endWidth = stemWidth;
        visual.verticalStemLine.alignment = LineAlignment.View;

        Material stemMat = GetSharedStemMaterial();
        if (stemMat != null)
        {
            visual.verticalStemLine.sharedMaterial = stemMat;
        }
        else if (trajectoryMaterial != null)
        {
            visual.verticalStemLine.sharedMaterial = trajectoryMaterial;
        }

        Color effectiveStemCol = GetEffectiveStemColor();
        visual.verticalStemLine.startColor = effectiveStemCol;
        visual.verticalStemLine.endColor = effectiveStemCol;
    }

    private void SetupProbeIconVisuals(ActiveFlightVisual visual)
    {
        if (visual == null || visual.shipInstance == null) return;

        if (visual.iconRootTransform == null)
        {
            GameObject rootGo = new GameObject("ProbeIconRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            rootGo.transform.SetParent(visual.shipInstance.transform, false);
            visual.iconRootTransform = rootGo.transform;
        }
        else
        {
            if (visual.iconRootTransform.GetComponent<Canvas>() == null)
            {
                visual.iconRootTransform.gameObject.AddComponent<Canvas>();
            }
            if (visual.iconRootTransform.GetComponent<CanvasGroup>() == null)
            {
                visual.iconRootTransform.gameObject.AddComponent<CanvasGroup>();
            }
        }

        Sprite shipIconSprite = GetProbeMarkerIconSprite();

        if (customIconPrefab != null)
        {
            if (visual.iconSpriteRenderer != null && visual.iconSpriteRenderer.gameObject != null)
            {
                visual.iconSpriteRenderer.gameObject.SetActive(false);
            }

            bool isUIPrefab = customIconPrefab.GetComponent<RectTransform>() != null;
            Canvas iconCanvas = visual.iconRootTransform.GetComponent<Canvas>();
            if (iconCanvas != null)
            {
                iconCanvas.enabled = isUIPrefab;
                if (isUIPrefab)
                {
                    iconCanvas.renderMode = RenderMode.WorldSpace;
                    iconCanvas.overrideSorting = true;
                    iconCanvas.sortingOrder = 55;
                    if (_holoCamera != null) iconCanvas.worldCamera = _holoCamera;
                }
            }

            CanvasGroup cg = visual.iconRootTransform.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = false;
                cg.interactable = false;
            }

            if (visual.instantiatedCustomIcon == null || visual.instantiatedCustomIcon.name != customIconPrefab.name)
            {
                if (visual.instantiatedCustomIcon != null) Destroy(visual.instantiatedCustomIcon);
                visual.instantiatedCustomIcon = Instantiate(customIconPrefab, visual.iconRootTransform, false);
                visual.instantiatedCustomIcon.name = customIconPrefab.name;
            }

            if (visual.instantiatedCustomIcon != null)
            {
                visual.instantiatedCustomIcon.SetActive(true);

                RectTransform childRt = visual.instantiatedCustomIcon.GetComponent<RectTransform>();
                RectTransform rootRt = visual.iconRootTransform.GetComponent<RectTransform>();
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

                Image[] allImages = visual.instantiatedCustomIcon.GetComponentsInChildren<Image>(true);
                Image targetIconImg = null;
                Image ringImg = null;
                for (int j = 0; j < allImages.Length; j++)
                {
                    allImages[j].raycastTarget = false;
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

                if (targetIconImg == null && allImages.Length > 1)
                {
                    for (int j = 0; j < allImages.Length; j++)
                    {
                        string n = allImages[j].gameObject.name.ToLowerInvariant();
                        if (!n.Contains("back") && !n.Contains("ring") && !n.Contains("ringprogress") && allImages[j].gameObject != visual.instantiatedCustomIcon)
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
                    if (shipIconSprite != null) targetIconImg.sprite = shipIconSprite;
                    Color cCol = targetIconImg.color;
                    if (cCol.a < 0.1f) cCol.a = 1f;
                    targetIconImg.color = cCol;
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
                    ringImg.color = probeIndicatorRingColor;
                }

                var sr = visual.instantiatedCustomIcon.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null && shipIconSprite != null) sr.sprite = shipIconSprite;

                Button[] btns = visual.instantiatedCustomIcon.GetComponentsInChildren<Button>(true);
                for (int b = 0; b < btns.Length; b++)
                {
                    if (btns[b] != null)
                    {
                        btns[b].onClick.RemoveAllListeners();
                        btns[b].interactable = false;
                    }
                }
            }
        }
        else
        {
            if (visual.instantiatedCustomIcon != null)
            {
                Destroy(visual.instantiatedCustomIcon);
                visual.instantiatedCustomIcon = null;
            }

            Canvas c = visual.iconRootTransform.GetComponent<Canvas>();
            if (c != null) c.enabled = false;

            if (visual.iconSpriteRenderer == null)
            {
                Transform existingIcon = visual.iconRootTransform.Find("ProbeIcon");
                if (existingIcon != null) visual.iconSpriteRenderer = existingIcon.GetComponent<SpriteRenderer>();

                if (visual.iconSpriteRenderer == null)
                {
                    GameObject iconGo = new GameObject("ProbeIcon");
                    iconGo.transform.SetParent(visual.iconRootTransform, false);
                    visual.iconSpriteRenderer = iconGo.AddComponent<SpriteRenderer>();
                }
            }

            if (visual.iconSpriteRenderer != null)
            {
                visual.iconSpriteRenderer.gameObject.SetActive(true);
                visual.iconSpriteRenderer.sprite = shipIconSprite;
                visual.iconSpriteRenderer.color = new Color(0.85f, 0.96f, 1f, 0.95f);
                Material spriteMat = GetSharedSpriteMaterial();
                if (spriteMat != null)
                {
                    visual.iconSpriteRenderer.sharedMaterial = spriteMat;
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (_sharedSpriteMaterial != null)
        {
            Destroy(_sharedSpriteMaterial);
            _sharedSpriteMaterial = null;
        }
        if (_sharedStemMaterial != null)
        {
            Destroy(_sharedStemMaterial);
            _sharedStemMaterial = null;
        }
    }

    private void DestroyFlightVisual(ActiveFlightVisual visual)
    {
        if (visual == null) return;
        if (visual.trajectoryLine != null) Destroy(visual.trajectoryLine.gameObject);
        if (visual.shipTrail != null) Destroy(visual.shipTrail.gameObject);
        if (visual.shipInstance != null) Destroy(visual.shipInstance);
        visual.trailPoints.Clear();
    }

    public void ClearAllFlights()
    {
        foreach (var dot in _trackedIncomingDots)
        {
            if (dot != null)
            {
                dot.hasActiveFlightIncoming = false;
                dot.ResetRingToIdle();
            }
        }
        _trackedIncomingDots.Clear();

        foreach (var kvp in _activeFlights)
        {
            DestroyFlightVisual(kvp.Value);
        }
        _activeFlights.Clear();
    }

    private void OnDisable()
    {
        ClearAllFlights();
    }
}
