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
        public LineRenderer outboundLine;
        public LineRenderer orbitRingLine;
        public LineRenderer returnLine;
        public GameObject shipInstance;
        public SpriteRenderer dotSpriteRenderer;
        public LineRenderer verticalStemLine;
        public Transform iconRootTransform;
        public CanvasGroup iconCanvasGroup;
        public GameObject instantiatedCustomIcon;
        public SpriteRenderer iconSpriteRenderer;
        public SpriteRenderer customIconSpriteRenderer;
        public Image customIconImage;
        public Image customRingImage;
        public LineRenderer shipTrail;
        public readonly List<Vector3> trailPoints = new List<Vector3>();
        public Vector3 lastShipPos;
        public bool hasShipPos;
        public int lastTier = -1;
        public Color targetColor;

        // Geometria memorizzata per permettere la dissolvenza in uscita senza scatti
        public bool hasOutboundSegment;
        public Vector3 outboundStart;
        public Vector3 outboundEnd;

        public bool hasOrbitRing;
        public Vector3 orbitCenter;
        public float orbitRadius;
        public Vector3 orbitAxisU = Vector3.right;
        public Vector3 orbitAxisV = Vector3.forward;

        public bool hasReturnSegment;
        public Vector3 returnStart;
        public Vector3 returnEnd;

        // Progresso dissolvenza normalizzato (0 = invisibile, 1 = opacita' target)
        public float outboundFadeProgress;
        public float orbitRingFadeProgress;
        public float returnFadeProgress;
        public float indicatorFadeProgress;

        public float targetOutboundFade;
        public float targetOrbitRingFade;
        public float targetReturnFade;
        public float targetIndicatorFade;

        public int lastLineFadeFrame = -1;
        public int lastIndicatorFadeFrame = -1;
        public bool isFadingOutToDestroy;

        public bool HasAnyVisibleAlpha()
        {
            return outboundFadeProgress > 0.001f
                || orbitRingFadeProgress > 0.001f
                || returnFadeProgress > 0.001f
                || indicatorFadeProgress > 0.001f;
        }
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

    [Header("Colori e Stile Traiettoria")]
    [Tooltip("Colore del segmento di traiettoria lato Aurelia (grigio al 50% di alfa).")]
    public Color trajectoryStartColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
    [Tooltip("Se true, il lato destinazione della traiettoria e l'orbita locale usano il colore del corpo celeste bersaglio.")]
    public bool useDestinationColorOnTrajectory = false;
    [Tooltip("Colore lato destinazione usato se useDestinationColorOnTrajectory è false (grigio al 50% di alfa).")]
    public Color trajectoryEndColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
    [Tooltip("Lunghezza di riferimento (in unità mondo a Tier 1) di un ciclo completo trattino+spazio.")]
    [Range(0.02f, 0.5f)] public float dashCycleLength = 0.08f;
    [Tooltip("Durata in secondi della dissolvenza di comparsa/scomparsa per segmenti, anello orbitale e indicatore sonda.")]
    [Range(0.05f, 2.0f)] public float fadeDuration = 0.45f;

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
    public float stemHeight = 0.90f;
    [Tooltip("Spessore del segmento verticale.")]
    public float stemWidth = 0.012f;
    [Tooltip("Colore del segmento verticale (se alpha <= 0.05 eredita probeColor).")]
    public Color stemColor = new Color(0.7f, 0.7f, 0.7f, 1f);
    [Tooltip("Raggio di riferimento dell'anello per calcolare la scala dell'icona (allineato ai settori).")]
    public float ringRadius = 0.16f;
    [Tooltip("Moltiplicatore di scala per l'icona del segnalatore sonda.")]
    public float iconScaleMultiplier = 1.0f;

    private const int STRAIGHT_SEGMENT_POINT_COUNT = 11; // 10 tratti uguali al 10%: estremità 0..10% e 90..100% sfumate da alpha 0, parte centrale 80% piena
    private const float ENDPOINT_FADE_FRACTION = 0.10f;

    private Camera _holoCamera;
    private Sprite _cachedProceduralCircleSprite;
    private Sprite _cachedSpaceshipSprite;
    private Texture2D _cachedDashTexture;
    private Material _sharedDashedTrajectoryMaterial;
    private Material _sharedSpriteMaterial;
    private Material _sharedStemMaterial;
    private int _currentTier = 1;
    private readonly Dictionary<int, ActiveFlightVisual> _activeFlights = new Dictionary<int, ActiveFlightVisual>();
    private readonly HashSet<HolographicCelestialDot> _trackedIncomingDots = new HashSet<HolographicCelestialDot>();
    private readonly HashSet<int> _tempCurrentSlots = new HashSet<int>();
    private readonly HashSet<HolographicCelestialDot> _tempActiveDots = new HashSet<HolographicCelestialDot>();
    private readonly List<int> _tempToRemoveSlots = new List<int>();
    private Vector3[] _orbitRingPoints;
    private readonly Vector3[] _segmentPoints = new Vector3[STRAIGHT_SEGMENT_POINT_COUNT];
    private Gradient _segmentGradient;
    private readonly GradientColorKey[] _segmentColorKeys = new GradientColorKey[2];
    private readonly GradientAlphaKey[] _segmentAlphaKeys = new GradientAlphaKey[4];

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
            var visual = kvp.Value;
            if (visual == null) continue;
            float indicatorAlpha = SmoothStep01(visual.indicatorFadeProgress);
            if (visual.dotSpriteRenderer != null)
            {
                if (dotSprite != null) visual.dotSpriteRenderer.sprite = dotSprite;
                visual.dotSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * indicatorAlpha);
            }
            if (visual.customIconImage != null)
            {
                visual.customIconImage.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a);
            }
            if (visual.customRingImage != null)
            {
                visual.customRingImage.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a);
            }
            if (visual.iconSpriteRenderer != null)
            {
                visual.iconSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * indicatorAlpha);
            }
            if (visual.customIconSpriteRenderer != null)
            {
                visual.customIconSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * indicatorAlpha);
            }
            if (visual.shipTrail != null)
            {
                ApplyTrailColors(visual.shipTrail, indicatorAlpha);
            }
        }
    }

    public void RefreshActiveProbeMarkers()
    {
        Sprite dotSprite = GetProbeDotSprite();

        foreach (var kvp in _activeFlights)
        {
            var visual = kvp.Value;
            if (visual == null) continue;

            float indicatorAlpha = SmoothStep01(visual.indicatorFadeProgress);

            if (visual.dotSpriteRenderer != null)
            {
                if (dotSprite != null) visual.dotSpriteRenderer.sprite = dotSprite;
                visual.dotSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * indicatorAlpha);
            }
            if (visual.customIconImage != null)
            {
                visual.customIconImage.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a);
            }
            if (visual.customRingImage != null)
            {
                visual.customRingImage.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a);
            }
            if (visual.iconSpriteRenderer != null)
            {
                visual.iconSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * indicatorAlpha);
            }
            if (visual.customIconSpriteRenderer != null)
            {
                visual.customIconSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * indicatorAlpha);
            }

            if (visual.verticalStemLine != null)
            {
                ApplyStemVisual(visual, indicatorAlpha);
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
            var visual = kvp.Value;
            if (visual == null) continue;
            SetTrajectoryLineWidth(visual.outboundLine, effectiveWidth);
            SetTrajectoryLineWidth(visual.orbitRingLine, effectiveWidth);
            SetTrajectoryLineWidth(visual.returnLine, effectiveWidth);
            if (visual.shipTrail != null)
            {
                visual.shipTrail.startWidth = effectiveTrailWidth * trailTailWidthRatio;
                visual.shipTrail.endWidth = effectiveTrailWidth;
            }
        }
    }

    private static void SetTrajectoryLineWidth(LineRenderer line, float width)
    {
        if (line == null) return;
        line.startWidth = width;
        line.endWidth = width;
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

            // Calcolo progresso temporale (0.0 -> 1.0)
            double totalDuration = (drone.returnTime - drone.launchTime).TotalSeconds;
            if (totalDuration <= 0.001) totalDuration = drone.targetData.durationSeconds;
            if (totalDuration <= 0.001) totalDuration = 1.0;
            double elapsed = (now - drone.launchTime).TotalSeconds;
            double remainingSeconds = totalDuration - elapsed;
            float t = Mathf.Clamp01((float)(elapsed / totalDuration));
            if (t >= 1f || drone.isLanding) continue;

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
            visual.isFadingOutToDestroy = false;

            if (visual.lastTier != currentTier)
            {
                visual.trailPoints.Clear();
                visual.lastTier = currentTier;
                visual.outboundFadeProgress = 0f;
                visual.orbitRingFadeProgress = 0f;
                visual.returnFadeProgress = 0f;
                visual.indicatorFadeProgress = 0f;
            }

            if (visual.shipInstance != null && !visual.shipInstance.activeSelf)
                visual.shipInstance.SetActive(true);

            Vector3 originPos = HolographicMap3DController.Instance != null
                ? HolographicMap3DController.Instance.GetPlayerPlanetPosition()
                : transform.position;

            bool useOrbitalSlingshot = drone.missionType != DroneMissionType.Colonization;
            float localOrbitRadius = localOrbitBaseRadius * tierMultiplier;
            float endFadeWindow = Mathf.Min(fadeDuration, Mathf.Max(0.05f, (float)totalDuration * 0.25f));
            bool isEndingFade = remainingSeconds <= endFadeWindow;

            Vector3 shipPos;
            Vector3 segmentFocusPos;

            if (useOrbitalSlingshot)
            {
                shipPos = EvaluateOrbitalSlingshotFlight(
                    drone, dot, visual, originPos, totalDuration, now, t, tierMultiplier, localOrbitRadius, isEndingFade, out segmentFocusPos);
            }
            else
            {
                shipPos = EvaluateDirectRoundTripFlight(
                    drone, dot, visual, originPos, totalDuration, now, t, tierMultiplier, isEndingFade, out segmentFocusPos);
            }

            visual.targetIndicatorFade = isEndingFade ? 0f : 1f;
            StepLineFades(visual);
            ApplyAllPhaseTrajectoryLines(visual, tierMultiplier);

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

        // Gestione voli conclusi o rimossi: esegue prima la dissolvenza a 0 prima di distruggere
        _tempToRemoveSlots.Clear();
        foreach (var kvp in _activeFlights)
        {
            if (_tempCurrentSlots.Contains(kvp.Key))
                continue;

            var vis = kvp.Value;
            if (vis != null && vis.lastTier == currentTier && vis.HasAnyVisibleAlpha())
            {
                vis.isFadingOutToDestroy = true;
                vis.targetOutboundFade = 0f;
                vis.targetOrbitRingFade = 0f;
                vis.targetReturnFade = 0f;
                vis.targetIndicatorFade = 0f;
                StepLineFades(vis);
                ApplyAllPhaseTrajectoryLines(vis, tierMultiplier);
                if (vis.shipTrail != null && vis.shipTrail.enabled)
                {
                    float trailAlpha = SmoothStep01(vis.indicatorFadeProgress);
                    if (trailAlpha <= 0.001f) vis.shipTrail.enabled = false;
                    else ApplyTrailColors(vis.shipTrail, trailAlpha);
                }
                if (vis.hasShipPos)
                {
                    UpdateShipVisual(vis, vis.lastShipPos);
                }
            }
            else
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
        bool isEndingFade,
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
            visual.hasOutboundSegment = true;
            visual.outboundStart = originPos;
            visual.outboundEnd = arrivalPos;
            visual.targetOutboundFade = isEndingFade ? 0f : 1f;
            visual.targetOrbitRingFade = 0f;
            visual.targetReturnFade = 0f;
            return Vector3.Lerp(originPos, arrivalPos, u);
        }

        if (t < stayEndT)
        {
            // Sosta sulla superficie del pianeta: segue il moto di rivoluzione del bersaglio
            Vector3 currentCenter = dot != null ? dot.transform.position : arrivalPos;
            segmentEndpoint = currentCenter;
            visual.targetOutboundFade = 0f;
            visual.targetOrbitRingFade = 0f;
            visual.targetReturnFade = 0f;
            return currentCenter;
        }

        // Ritorno rettilineo fisso nello spazio dal punto di decollo ad Aurelia
        float retProgress = Mathf.Clamp01((t - stayEndT) / Mathf.Max(0.0001f, fRet));
        segmentEndpoint = departurePos;
        visual.hasReturnSegment = true;
        visual.returnStart = departurePos;
        visual.returnEnd = originPos;
        visual.targetOutboundFade = 0f;
        visual.targetOrbitRingFade = 0f;
        visual.targetReturnFade = isEndingFade ? 0f : 1f;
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
        bool isEndingFade,
        out Vector3 segmentFocusPos)
    {
        float fOut = Mathf.Clamp(outboundFraction, 0.10f, 0.45f);
        float fOrb = Mathf.Clamp(orbitPhaseFraction, 0.05f, 1f - fOut - 0.10f);
        float fRet = Mathf.Max(0.05f, 1f - fOut - fOrb);

        Vector3 arrivalCenter = originPos;
        Vector3 departureCenter = originPos;
        Vector3 entryPos = originPos;
        Vector3 departurePos = originPos;
        Vector3 arrivalAxisU = Vector3.right;
        Vector3 arrivalAxisV = Vector3.forward;
        Vector3 departureAxisU = Vector3.right;
        Vector3 departureAxisV = Vector3.forward;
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

            // Base ortonormale del piano orbitale "a rampa" inclinato lungo la retta Aurelia -> bersaglio (senza rollio laterale)
            ComputeRampOrbitAxes(originPos, arrivalCenter, out arrivalAxisU, out arrivalAxisV);
            ComputeRampOrbitAxes(originPos, departureCenter, out departureAxisU, out departureAxisV);

            // Angoli di ingresso e uscita tangenziali nel piano orbitale inclinato locale (u = direzione radiale 3D, v = laterale orizzontale)
            float arrivalDist3D = Vector3.Distance(originPos, arrivalCenter);
            float departureDist3D = Vector3.Distance(originPos, departureCenter);
            entryAngleRad = ComputeLocalTangentAngleRad(arrivalDist3D, localOrbitRadius, isArrival: true);
            exitAngleRad = ComputeLocalTangentAngleRad(departureDist3D, localOrbitRadius, isArrival: false);

            entryPos = arrivalCenter + (arrivalAxisU * Mathf.Cos(entryAngleRad) + arrivalAxisV * Mathf.Sin(entryAngleRad)) * localOrbitRadius;
            departurePos = departureCenter + (departureAxisU * Mathf.Cos(exitAngleRad) + departureAxisV * Mathf.Sin(exitAngleRad)) * localOrbitRadius;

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
            visual.hasOutboundSegment = true;
            visual.outboundStart = originPos;
            visual.outboundEnd = entryPos;
            visual.targetOutboundFade = isEndingFade ? 0f : 1f;
            visual.targetOrbitRingFade = 0f;
            visual.targetReturnFade = 0f;
            return Vector3.Lerp(originPos, entryPos, u);
        }

        if (phase == FlightPhase.Orbiting)
        {
            float u = Mathf.Clamp01((t - fOut) / Mathf.Max(0.0001f, fOrb));
            Vector3 currentCenter = dot != null ? dot.transform.position : arrivalCenter;
            segmentFocusPos = currentCenter;

            // Aggiorna fluidamente l'inclinazione del piano orbitale lungo la posizione attuale del bersaglio
            ComputeRampOrbitAxes(originPos, currentCenter, out Vector3 currentAxisU, out Vector3 currentAxisV);

            float currentTheta = entryAngleRad + (totalSweep * u);
            visual.hasOrbitRing = true;
            visual.orbitCenter = currentCenter;
            visual.orbitRadius = localOrbitRadius;
            visual.orbitAxisU = currentAxisU;
            visual.orbitAxisV = currentAxisV;
            visual.targetOutboundFade = 0f;
            visual.targetOrbitRingFade = isEndingFade ? 0f : 1f;
            visual.targetReturnFade = 0f;

            return currentCenter + (currentAxisU * Mathf.Cos(currentTheta) + currentAxisV * Mathf.Sin(currentTheta)) * localOrbitRadius;
        }

        // Fase di Ritorno: traiettoria rettilinea fissa nello spazio dal punto di sgancio ad Aurelia
        float retProgress = Mathf.Clamp01((t - orbitEndT) / Mathf.Max(0.0001f, fRet));
        segmentFocusPos = departurePos;
        if (visual.hasOrbitRing && dot != null && visual.orbitRingFadeProgress > 0.001f)
        {
            // Mantiene l'anello orbitale centrato e inclinato verso il bersaglio durante la dissolvenza in uscita
            Vector3 fadeCenter = dot.transform.position;
            ComputeRampOrbitAxes(originPos, fadeCenter, out Vector3 fadeAxisU, out Vector3 fadeAxisV);
            visual.orbitCenter = fadeCenter;
            visual.orbitAxisU = fadeAxisU;
            visual.orbitAxisV = fadeAxisV;
        }
        visual.hasReturnSegment = true;
        visual.returnStart = departurePos;
        visual.returnEnd = originPos;
        visual.targetOutboundFade = 0f;
        visual.targetOrbitRingFade = 0f;
        visual.targetReturnFade = isEndingFade ? 0f : 1f;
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

    private static void ComputeRampOrbitAxes(Vector3 originPos, Vector3 planetCenter, out Vector3 axisU, out Vector3 axisV)
    {
        Vector3 delta = planetCenter - originPos;
        if (delta.sqrMagnitude < 0.000001f)
        {
            axisU = Vector3.right;
            axisV = Vector3.forward;
            return;
        }

        axisU = delta.normalized;
        Vector3 side = Vector3.Cross(axisU, Vector3.up);
        if (side.sqrMagnitude < 0.0001f)
        {
            // Fallback se il bersaglio si trova esattamente sopra o sotto Aurelia lungo la verticale
            side = Vector3.right;
        }
        else
        {
            side.Normalize();
        }
        axisV = side;
    }

    private float ComputeLocalTangentAngleRad(float dist3D, float orbitRadius, bool isArrival)
    {
        float ratio = Mathf.Clamp(orbitRadius / Mathf.Max(0.001f, dist3D), 0f, 0.95f);
        float asinRatio = Mathf.Asin(ratio);

        // Nel sistema locale (axisU = Aurelia -> bersaglio, axisV = asse laterale orizzontale):
        // - ingresso (isArrival): alpha = 0 -> -(pi/2 + asinRatio)
        // - uscita  (!isArrival): alpha = pi -> pi/2 + asinRatio
        // Mantiene la stessa direzione antioraria (CCW) del piano XZ originale ed è tangente esatto in 3D.
        return isArrival
            ? -((Mathf.PI * 0.5f) + asinRatio)
            : (Mathf.PI * 0.5f) + asinRatio;
    }

    private static float RepeatRadians(float rad)
    {
        const float twoPi = Mathf.PI * 2f;
        float r = rad % twoPi;
        return r < 0f ? r + twoPi : r;
    }

    private static float StepFade(float current, float target, float duration)
    {
        if (duration <= 0.001f) return target;
        return Mathf.MoveTowards(current, target, Time.unscaledDeltaTime / duration);
    }

    private static float SmoothStep01(float x)
    {
        float t = Mathf.Clamp01(x);
        return t * t * (3f - 2f * t);
    }

    private void StepLineFades(ActiveFlightVisual visual)
    {
        if (visual == null || visual.lastLineFadeFrame == Time.frameCount) return;
        visual.lastLineFadeFrame = Time.frameCount;
        visual.outboundFadeProgress = StepFade(visual.outboundFadeProgress, visual.targetOutboundFade, fadeDuration);
        visual.orbitRingFadeProgress = StepFade(visual.orbitRingFadeProgress, visual.targetOrbitRingFade, fadeDuration);
        visual.returnFadeProgress = StepFade(visual.returnFadeProgress, visual.targetReturnFade, fadeDuration);
    }

    private void ApplyAllPhaseTrajectoryLines(ActiveFlightVisual visual, float tierMultiplier)
    {
        if (visual == null) return;

        float outAlpha = SmoothStep01(visual.outboundFadeProgress);
        if (visual.hasOutboundSegment && outAlpha > 0.001f)
        {
            UpdateStraightSegment(visual.outboundLine, visual.outboundStart, visual.outboundEnd, isReturning: false, visual.targetColor, tierMultiplier, outAlpha);
        }
        else if (visual.outboundLine != null && visual.outboundLine.enabled)
        {
            visual.outboundLine.enabled = false;
        }

        float orbitAlpha = SmoothStep01(visual.orbitRingFadeProgress);
        if (visual.hasOrbitRing && orbitAlpha > 0.001f)
        {
            UpdateLocalOrbitGeometry(visual.orbitRingLine, visual.orbitCenter, visual.orbitRadius, visual.orbitAxisU, visual.orbitAxisV, visual.targetColor, tierMultiplier, orbitAlpha);
        }
        else if (visual.orbitRingLine != null && visual.orbitRingLine.enabled)
        {
            visual.orbitRingLine.enabled = false;
        }

        float retAlpha = SmoothStep01(visual.returnFadeProgress);
        if (visual.hasReturnSegment && retAlpha > 0.001f)
        {
            UpdateStraightSegment(visual.returnLine, visual.returnStart, visual.returnEnd, isReturning: true, visual.targetColor, tierMultiplier, retAlpha);
        }
        else if (visual.returnLine != null && visual.returnLine.enabled)
        {
            visual.returnLine.enabled = false;
        }
    }

    private Color GetEffectiveDestinationColor(Color targetColor, float alpha)
    {
        Color baseCol = useDestinationColorOnTrajectory ? targetColor : trajectoryEndColor;
        return new Color(Mathf.Max(0.02f, baseCol.r), Mathf.Max(0.02f, baseCol.g), Mathf.Max(0.02f, baseCol.b), alpha);
    }

    private void UpdateStraightSegment(LineRenderer line, Vector3 start, Vector3 end, bool isReturning, Color targetColor, float tierMultiplier, float fadeAlpha)
    {
        if (line == null) return;

        if (!line.enabled) line.enabled = true;

        float effectiveLineWidth = lineWidth * tierMultiplier;
        line.loop = false;
        line.positionCount = STRAIGHT_SEGMENT_POINT_COUNT;
        line.startWidth = effectiveLineWidth;
        line.endWidth = effectiveLineWidth;

        for (int i = 0; i < STRAIGHT_SEGMENT_POINT_COUNT; i++)
        {
            float frac = i / (float)(STRAIGHT_SEGMENT_POINT_COUNT - 1);
            _segmentPoints[i] = Vector3.Lerp(start, end, frac);
        }
        line.SetPositions(_segmentPoints);

        float length = Vector3.Distance(start, end);
        float dashCycleWorld = Mathf.Max(0.001f, dashCycleLength * tierMultiplier);
        float dashCount = Mathf.Max(2f, Mathf.Round(length / dashCycleWorld));
        line.textureMode = LineTextureMode.Stretch;
        line.textureScale = new Vector2(dashCount, 1f);

        float clampedFade = Mathf.Clamp01(fadeAlpha);
        Color startCol = new Color(
            Mathf.Max(0.02f, trajectoryStartColor.r),
            Mathf.Max(0.02f, trajectoryStartColor.g),
            Mathf.Max(0.02f, trajectoryStartColor.b),
            trajectoryStartColor.a * clampedFade);
        Color destCol = GetEffectiveDestinationColor(targetColor, (useDestinationColorOnTrajectory ? trajectoryStartColor.a : trajectoryEndColor.a) * clampedFade);

        Color firstCol = isReturning ? destCol : startCol;
        Color lastCol = isReturning ? startCol : destCol;

        if (_segmentGradient == null)
        {
            _segmentGradient = new Gradient();
            _segmentGradient.mode = GradientMode.Blend;
        }

        _segmentColorKeys[0] = new GradientColorKey(new Color(firstCol.r, firstCol.g, firstCol.b, 1f), 0f);
        _segmentColorKeys[1] = new GradientColorKey(new Color(lastCol.r, lastCol.g, lastCol.b, 1f), 1f);

        float midAlphaStart = Mathf.Lerp(firstCol.a, lastCol.a, ENDPOINT_FADE_FRACTION);
        float midAlphaEnd = Mathf.Lerp(firstCol.a, lastCol.a, 1f - ENDPOINT_FADE_FRACTION);
        _segmentAlphaKeys[0] = new GradientAlphaKey(0f, 0f);
        _segmentAlphaKeys[1] = new GradientAlphaKey(midAlphaStart, ENDPOINT_FADE_FRACTION);
        _segmentAlphaKeys[2] = new GradientAlphaKey(midAlphaEnd, 1f - ENDPOINT_FADE_FRACTION);
        _segmentAlphaKeys[3] = new GradientAlphaKey(0f, 1f);

        _segmentGradient.SetKeys(_segmentColorKeys, _segmentAlphaKeys);
        line.colorGradient = _segmentGradient;
    }

    private void UpdateLocalOrbitGeometry(LineRenderer line, Vector3 center, float radius, Vector3 axisU, Vector3 axisV, Color targetColor, float tierMultiplier, float fadeAlpha)
    {
        if (line == null) return;

        if (!line.enabled) line.enabled = true;

        int segments = Mathf.Max(16, localOrbitSegments);
        if (_orbitRingPoints == null || _orbitRingPoints.Length != segments)
        {
            _orbitRingPoints = new Vector3[segments];
        }

        for (int i = 0; i < segments; i++)
        {
            float rad = (i / (float)segments) * Mathf.PI * 2f;
            _orbitRingPoints[i] = center + (axisU * Mathf.Cos(rad) + axisV * Mathf.Sin(rad)) * radius;
        }

        float effectiveLineWidth = lineWidth * tierMultiplier;
        line.loop = true;
        line.positionCount = segments;
        line.startWidth = effectiveLineWidth;
        line.endWidth = effectiveLineWidth;
        line.SetPositions(_orbitRingPoints);

        float circumference = Mathf.PI * 2f * Mathf.Max(0.001f, radius);
        float dashCycleWorld = Mathf.Max(0.001f, dashCycleLength * tierMultiplier);
        int dashCount = Mathf.Max(8, Mathf.RoundToInt(circumference / dashCycleWorld));
        line.textureMode = LineTextureMode.Stretch;
        line.textureScale = new Vector2(dashCount, 1f);

        float clampedFade = Mathf.Clamp01(fadeAlpha);
        float baseAlpha = trajectoryStartColor.a * clampedFade;
        Color startBase = new Color(
            Mathf.Max(0.02f, trajectoryStartColor.r),
            Mathf.Max(0.02f, trajectoryStartColor.g),
            Mathf.Max(0.02f, trajectoryStartColor.b),
            baseAlpha);
        Color destCol = GetEffectiveDestinationColor(targetColor, (useDestinationColorOnTrajectory ? trajectoryStartColor.a : trajectoryEndColor.a) * clampedFade);
        Color orbitTint = Color.Lerp(startBase, destCol, 0.5f);
        line.startColor = orbitTint;
        line.endColor = orbitTint;
    }

    private bool IsIndicatorHiddenNearCamera(Vector3 shipPos)
    {
        if (_holoCamera == null || HolographicMap3DController.Instance == null) return false;
        if (!HolographicMap3DController.Instance.IsReturningToPlanet && !HolographicMap3DController.Instance.IsEnteringMap)
            return false;
        float dist = Vector3.Distance(_holoCamera.transform.position, shipPos);
        return dist < 7.0f;
    }

    private void ApplyStemVisual(ActiveFlightVisual visual, float indicatorAlpha, float widthScale = 1f)
    {
        if (visual == null || visual.verticalStemLine == null) return;
        float effectiveAlpha = showProbeIndicator ? indicatorAlpha : 0f;
        Color baseStem = GetEffectiveStemColor();
        float finalAlpha = baseStem.a * effectiveAlpha;
        bool visible = finalAlpha > 0.001f;
        visual.verticalStemLine.enabled = visible;
        if (!visible) return;

        float safeScale = Mathf.Max(0.01f, widthScale);
        visual.verticalStemLine.startWidth = stemWidth * safeScale;
        visual.verticalStemLine.endWidth = stemWidth * 2f * safeScale;
        Color c = new Color(Mathf.Max(0.02f, baseStem.r), Mathf.Max(0.02f, baseStem.g), Mathf.Max(0.02f, baseStem.b), finalAlpha);
        visual.verticalStemLine.startColor = c;
        visual.verticalStemLine.endColor = c;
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

        float indicatorAlpha = SmoothStep01(visual.indicatorFadeProgress);

        // 1. Pallino pieno sulla traiettoria (analogo al MapDot dei settori)
        if (visual.dotSpriteRenderer != null)
        {
            float dotAlpha = probeColor.a * indicatorAlpha;
            bool dotVisible = dotAlpha > 0.001f;
            visual.dotSpriteRenderer.enabled = dotVisible;
            if (dotVisible)
            {
                visual.dotSpriteRenderer.transform.localPosition = Vector3.zero;
                visual.dotSpriteRenderer.transform.rotation = _holoCamera.transform.rotation;
                float effectiveDotScale = keepConstantScreenSize
                    ? (probeScale * dotScaleFactor)
                    : (probeScale * tierMultiplier);
                visual.dotSpriteRenderer.transform.localScale = Vector3.one * effectiveDotScale;
                visual.dotSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, dotAlpha);
            }
        }

        // 2. Segmento verticale (stelo)
        float currentStemHeight = stemHeight * iconScaleFactor;
        Vector3 basePos = shipPos;
        Vector3 topPos = basePos + (Vector3.up * currentStemHeight);

        if (visual.verticalStemLine != null)
        {
            ApplyStemVisual(visual, indicatorAlpha, iconScaleFactor);
            if (visual.verticalStemLine.enabled)
            {
                visual.verticalStemLine.SetPosition(0, basePos);
                visual.verticalStemLine.SetPosition(1, topPos);
            }
        }

        // 3. Segnalatore grafico della sonda in cima allo stelo (identico ai settori, senza contorno dinamico)
        if (visual.iconRootTransform != null)
        {
            float iconAlphaFactor = showProbeIndicator ? indicatorAlpha : 0f;
            bool iconActive = iconAlphaFactor > 0.001f;

            if (visual.iconCanvasGroup != null)
            {
                visual.iconCanvasGroup.alpha = iconAlphaFactor;
            }
            if (visual.customIconImage != null)
            {
                visual.customIconImage.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a);
            }
            if (visual.customRingImage != null)
            {
                visual.customRingImage.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a);
            }
            if (visual.iconSpriteRenderer != null)
            {
                visual.iconSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * iconAlphaFactor);
            }
            if (visual.customIconSpriteRenderer != null)
            {
                visual.customIconSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * iconAlphaFactor);
            }

            if (visual.iconRootTransform.gameObject.activeSelf != iconActive)
            {
                visual.iconRootTransform.gameObject.SetActive(iconActive);
            }

            if (iconActive)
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

            bool hideNearCam = IsIndicatorHiddenNearCamera(visual.lastShipPos);
            float effectiveTarget = (visual.isFadingOutToDestroy || hideNearCam) ? 0f : visual.targetIndicatorFade;
            if (visual.lastIndicatorFadeFrame != Time.frameCount)
            {
                visual.lastIndicatorFadeFrame = Time.frameCount;
                visual.indicatorFadeProgress = StepFade(visual.indicatorFadeProgress, effectiveTarget, fadeDuration);
            }

            UpdateShipVisual(visual, visual.lastShipPos);
        }
    }

    private void ApplyTrailColors(LineRenderer trail, float indicatorAlpha)
    {
        if (trail == null) return;
        float clamped = Mathf.Clamp01(indicatorAlpha);
        trail.startColor = new Color(trailStartColor.r, trailStartColor.g, trailStartColor.b, trailStartColor.a * clamped);
        trail.endColor = new Color(trailEndColor.r, trailEndColor.g, trailEndColor.b, trailEndColor.a * clamped);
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

        float indicatorAlpha = SmoothStep01(visual.indicatorFadeProgress);
        if (pts.Count < 2 || indicatorAlpha <= 0.001f)
        {
            visual.shipTrail.enabled = false;
            return;
        }

        float effectiveTrailWidth = trailWidth * tierMultiplier;
        visual.shipTrail.enabled = true;
        visual.shipTrail.startWidth = effectiveTrailWidth * trailTailWidthRatio;
        visual.shipTrail.endWidth = effectiveTrailWidth;
        ApplyTrailColors(visual.shipTrail, indicatorAlpha);
        visual.shipTrail.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++)
        {
            visual.shipTrail.SetPosition(i, pts[i]);
        }
    }

    private Texture2D GetDashedLineTexture()
    {
        if (_cachedDashTexture == null)
        {
            const int width = 64;
            const int height = 4;
            _cachedDashTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            _cachedDashTexture.name = "ProceduralDashedTrajectoryTex";
            _cachedDashTexture.wrapMode = TextureWrapMode.Repeat;
            _cachedDashTexture.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[width * height];
            for (int x = 0; x < width; x++)
            {
                float mask;
                if (x >= 5 && x <= 35) mask = 1f;
                else if (x == 4 || x == 36) mask = 0.5f;
                else mask = 0f;

                Color c = new Color(mask, mask, mask, mask);
                for (int y = 0; y < height; y++)
                {
                    pixels[y * width + x] = c;
                }
            }

            _cachedDashTexture.SetPixels(pixels);
            _cachedDashTexture.Apply();
        }
        return _cachedDashTexture;
    }

    private Material GetSharedDashedTrajectoryMaterial()
    {
        if (_sharedDashedTrajectoryMaterial == null)
        {
            Shader shader = (trajectoryMaterial != null && trajectoryMaterial.shader != null)
                ? trajectoryMaterial.shader
                : Shader.Find("Aetheris/HologramAdditive");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                Texture2D dashTex = GetDashedLineTexture();
                _sharedDashedTrajectoryMaterial = new Material(shader);
                _sharedDashedTrajectoryMaterial.color = Color.white;
                _sharedDashedTrajectoryMaterial.mainTexture = dashTex;
                if (_sharedDashedTrajectoryMaterial.HasProperty("_BaseMap"))
                    _sharedDashedTrajectoryMaterial.SetTexture("_BaseMap", dashTex);
                if (_sharedDashedTrajectoryMaterial.HasProperty("_TintColor"))
                    _sharedDashedTrajectoryMaterial.SetColor("_TintColor", Color.white);
                if (_sharedDashedTrajectoryMaterial.HasProperty("_BaseColor"))
                    _sharedDashedTrajectoryMaterial.SetColor("_BaseColor", Color.white);
                if (shader.name.StartsWith("Universal Render Pipeline/"))
                {
                    _sharedDashedTrajectoryMaterial.SetFloat("_Surface", 1.0f);
                    _sharedDashedTrajectoryMaterial.SetFloat("_Blend", 1.0f);
                    _sharedDashedTrajectoryMaterial.SetOverrideTag("RenderType", "Transparent");
                    _sharedDashedTrajectoryMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _sharedDashedTrajectoryMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    _sharedDashedTrajectoryMaterial.SetInt("_ZWrite", 0);
                    _sharedDashedTrajectoryMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
                    _sharedDashedTrajectoryMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                }
            }
        }
        return _sharedDashedTrajectoryMaterial;
    }

    private LineRenderer CreateDashedTrajectoryLine(string goName, float effectiveLineWidth, int cornerVertices = 2)
    {
        GameObject lineGo = new GameObject(goName);
        lineGo.transform.SetParent(transform, false);
        LineRenderer lr = lineGo.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.alignment = LineAlignment.View;
        lr.numCapVertices = 0;
        lr.numCornerVertices = cornerVertices;
        lr.textureMode = LineTextureMode.Stretch;
        lr.positionCount = 2;
        lr.startWidth = effectiveLineWidth;
        lr.endWidth = effectiveLineWidth;

        Material dashedMat = GetSharedDashedTrajectoryMaterial();
        if (dashedMat != null) lr.sharedMaterial = dashedMat;
        else if (trajectoryMaterial != null) lr.sharedMaterial = trajectoryMaterial;

        Color hiddenGrey = new Color(
            Mathf.Max(0.02f, trajectoryStartColor.r),
            Mathf.Max(0.02f, trajectoryStartColor.g),
            Mathf.Max(0.02f, trajectoryStartColor.b),
            0f);
        lr.startColor = hiddenGrey;
        lr.endColor = hiddenGrey;
        lr.enabled = false;
        return lr;
    }

    private ActiveFlightVisual CreateFlightVisual(int slotIndex, Color targetColor)
    {
        ActiveFlightVisual visual = new ActiveFlightVisual();
        visual.slotIndex = slotIndex;
        visual.targetColor = targetColor;
        visual.lastTier = _currentTier;

        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(_currentTier);
        float effectiveLineWidth = lineWidth * tierMultiplier;

        // 1. LineRenderer dedicati per andata, anello orbitale e ritorno (tratteggiati, con dissolvenza indipendente da alpha = 0)
        visual.outboundLine = CreateDashedTrajectoryLine($"TrajectoryOutbound_Slot_{slotIndex}", effectiveLineWidth, cornerVertices: 0);
        visual.orbitRingLine = CreateDashedTrajectoryLine($"TrajectoryOrbitRing_Slot_{slotIndex}", effectiveLineWidth, cornerVertices: 2);
        visual.returnLine = CreateDashedTrajectoryLine($"TrajectoryReturn_Slot_{slotIndex}", effectiveLineWidth, cornerVertices: 0);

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
        ApplyTrailColors(visual.shipTrail, 0f);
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

        float indicatorAlpha = SmoothStep01(visual.indicatorFadeProgress);
        visual.dotSpriteRenderer.sprite = GetProbeDotSprite();
        visual.dotSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * indicatorAlpha);
        visual.dotSpriteRenderer.enabled = (probeColor.a * indicatorAlpha) > 0.001f;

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
        visual.verticalStemLine.endWidth = stemWidth * 2f;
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

        ApplyStemVisual(visual, SmoothStep01(visual.indicatorFadeProgress));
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
            visual.iconCanvasGroup = cg;
            float iconAlphaFactor = showProbeIndicator ? SmoothStep01(visual.indicatorFadeProgress) : 0f;
            if (cg != null)
            {
                cg.alpha = iconAlphaFactor;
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

                visual.customIconImage = targetIconImg;
                if (targetIconImg != null)
                {
                    ThemedUIElement iconTheme = targetIconImg.GetComponent<ThemedUIElement>();
                    if (iconTheme != null)
                    {
                        Destroy(iconTheme);
                    }
                    if (shipIconSprite != null) targetIconImg.sprite = shipIconSprite;
                    targetIconImg.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a);
                    targetIconImg.gameObject.SetActive(true);
                }

                visual.customRingImage = ringImg;
                if (ringImg != null)
                {
                    ThemedUIElement ringTheme = ringImg.GetComponent<ThemedUIElement>();
                    if (ringTheme != null)
                    {
                        Destroy(ringTheme);
                    }
                    ringImg.type = Image.Type.Simple;
                    ringImg.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a);
                }

                var sr = visual.instantiatedCustomIcon.GetComponentInChildren<SpriteRenderer>(true);
                visual.customIconSpriteRenderer = sr;
                if (sr != null)
                {
                    if (shipIconSprite != null) sr.sprite = shipIconSprite;
                    sr.color = new Color(probeColor.r, probeColor.g, probeColor.b, showProbeIndicator ? probeColor.a * SmoothStep01(visual.indicatorFadeProgress) : 0f);
                }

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

            if (visual.iconRootTransform != null)
            {
                bool shouldShow = showProbeIndicator && SmoothStep01(visual.indicatorFadeProgress) > 0.001f;
                visual.iconRootTransform.gameObject.SetActive(shouldShow);
            }
        }
        else
        {
            visual.customIconSpriteRenderer = null;
            visual.customIconImage = null;
            visual.customRingImage = null;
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
                float iconAlphaFactor = showProbeIndicator ? SmoothStep01(visual.indicatorFadeProgress) : 0f;
                visual.iconSpriteRenderer.gameObject.SetActive(true);
                visual.iconSpriteRenderer.sprite = shipIconSprite;
                visual.iconSpriteRenderer.color = new Color(probeColor.r, probeColor.g, probeColor.b, probeColor.a * iconAlphaFactor);
                Material spriteMat = GetSharedSpriteMaterial();
                if (spriteMat != null)
                {
                    visual.iconSpriteRenderer.sharedMaterial = spriteMat;
                }
            }

            if (visual.iconRootTransform != null)
            {
                bool shouldShow = showProbeIndicator && SmoothStep01(visual.indicatorFadeProgress) > 0.001f;
                visual.iconRootTransform.gameObject.SetActive(shouldShow);
            }
        }
    }

    private void OnDestroy()
    {
        if (_sharedDashedTrajectoryMaterial != null)
        {
            Destroy(_sharedDashedTrajectoryMaterial);
            _sharedDashedTrajectoryMaterial = null;
        }
        if (_cachedDashTexture != null)
        {
            Destroy(_cachedDashTexture);
            _cachedDashTexture = null;
        }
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
        if (visual.outboundLine != null) Destroy(visual.outboundLine.gameObject);
        if (visual.orbitRingLine != null) Destroy(visual.orbitRingLine.gameObject);
        if (visual.returnLine != null) Destroy(visual.returnLine.gameObject);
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
