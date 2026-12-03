// --- File: _Scripts\UI\HolographicTransferTrajectory.cs ---
using UnityEngine;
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
        public LineRenderer shipTrail;
        public readonly List<Vector3> trailPoints = new List<Vector3>();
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
    [Tooltip("Sprite per l'icona della sonda in volo. Se null, viene cercata la configurazione da RadarCartograficoController o da Resources.")]
    public Sprite probeSprite;
    [Tooltip("Colore/tinta della sonda 3D in volo.")]
    public Color probeColor = new Color(0.2f, 1f, 0.95f, 1f);
    [Tooltip("Scala dell'icona della sonda nel mondo 3D.")]
    public float probeScale = 1.25f;
    [Tooltip("Se true, l'icona della sonda mantiene dimensioni costanti a schermo durante lo zoom della telecamera.")]
    public bool keepConstantScreenSize = true;
    [Tooltip("Distanza focale di riferimento per il calcolo delle dimensioni costanti (Tier 1 = 18).")]
    public float referenceDistance = 18f;

    private Camera _holoCamera;
    private Sprite _cachedSatelliteSprite;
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
        if (probeSprite != null) return probeSprite;

        if (RadarCartograficoController.Instance != null && RadarCartograficoController.Instance.ProbeIconSprite != null)
        {
            return RadarCartograficoController.Instance.ProbeIconSprite;
        }

        if (NotificationManager.Instance != null && NotificationManager.Instance.probeIcon != null)
        {
            return NotificationManager.Instance.probeIcon;
        }

        if (_cachedSatelliteSprite == null)
        {
            _cachedSatelliteSprite = Resources.Load<Sprite>("Icons/probe_voyager")
                                  ?? Resources.Load<Sprite>("Icons/probe_pathfinder")
                                  ?? Resources.Load<Sprite>("Icons/probe_orbital")
                                  ?? Resources.Load<Sprite>("Icons/satellite")
                                  ?? Resources.Load<Sprite>("satellite");
        }
        return _cachedSatelliteSprite;
    }

    public void SetProbeVisuals(Sprite sprite, Color? color = null, float? scale = null)
    {
        if (sprite != null) probeSprite = sprite;
        if (color.HasValue) probeColor = color.Value;
        if (scale.HasValue) probeScale = scale.Value;

        Sprite current = GetProbeSprite();
        foreach (var kvp in _activeFlights)
        {
            if (kvp.Value == null) continue;
            if (kvp.Value.shipInstance != null)
            {
                var sr = kvp.Value.shipInstance.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    if (current != null) sr.sprite = current;
                    sr.color = probeColor;
                }
            }
            if (kvp.Value.shipTrail != null)
            {
                kvp.Value.shipTrail.startColor = trailStartColor;
                kvp.Value.shipTrail.endColor = trailEndColor;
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
        if (visual.shipInstance == null) return;

        visual.shipInstance.transform.position = shipPos;
        if (_holoCamera == null) return;

        visual.shipInstance.transform.rotation = _holoCamera.transform.rotation;
        float dist = Vector3.Distance(_holoCamera.transform.position, shipPos);
        float scaleFactor = dist / Mathf.Max(0.1f, referenceDistance);
        visual.shipInstance.transform.localScale = keepConstantScreenSize
            ? Vector3.one * (probeScale * scaleFactor)
            : Vector3.one * probeScale;

        var sRing = visual.shipInstance.GetComponentInChildren<LineRenderer>();
        if (sRing != null)
        {
            sRing.startWidth = 0.05f * scaleFactor;
            sRing.endWidth = 0.05f * scaleFactor;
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

        // 3. Icona Sonda / Satellite in volo (SpriteRenderer billboard + alone luminoso)
        GameObject shipGo = new GameObject($"Ship_Slot_{slotIndex}");
        shipGo.transform.SetParent(transform, false);

        Sprite currentSprite = GetProbeSprite();
        if (currentSprite != null)
        {
            var sr = shipGo.AddComponent<SpriteRenderer>();
            sr.sprite = currentSprite;
            sr.color = probeColor;
            shipGo.transform.localScale = Vector3.one * probeScale;
        }
        else
        {
            var sphereMesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mf = shipGo.AddComponent<MeshFilter>();
            mf.sharedMesh = sphereMesh.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(sphereMesh);
            var mr = shipGo.AddComponent<MeshRenderer>();
            if (trajectoryMaterial != null) mr.sharedMaterial = trajectoryMaterial;
            shipGo.transform.localScale = Vector3.one * 0.7f;
        }

        // Anello luminoso attorno alla sonda in volo (LineAlignment.View)
        GameObject ringGo = new GameObject("ShipGlowRing");
        ringGo.transform.SetParent(shipGo.transform, false);
        var sRing = ringGo.AddComponent<LineRenderer>();
        sRing.useWorldSpace = false;
        sRing.alignment = LineAlignment.View;
        sRing.loop = true;
        sRing.positionCount = 20;
        sRing.startWidth = 0.08f;
        sRing.endWidth = 0.08f;
        if (trajectoryMaterial != null) sRing.sharedMaterial = trajectoryMaterial;
        sRing.startColor = new Color(0f, 1f, 0.9f, 0.95f);
        sRing.endColor = new Color(0f, 1f, 0.9f, 0.95f);

        Vector3[] rPts = new Vector3[20];
        for (int k = 0; k < 20; k++)
        {
            float rad = (k / 20f) * Mathf.PI * 2f;
            rPts[k] = new Vector3(Mathf.Cos(rad) * 0.55f, Mathf.Sin(rad) * 0.55f, 0f);
        }
        sRing.SetPositions(rPts);

        visual.shipInstance = shipGo;
        return visual;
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
