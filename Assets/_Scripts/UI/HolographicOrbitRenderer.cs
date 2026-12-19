// --- File: _Scripts\UI\HolographicOrbitRenderer.cs ---
using UnityEngine;

/// <summary>
/// Gestisce la geometria e la rivoluzione delle orbite nella Mappa Olografica 3D (Stile Space Engine).
/// Supporta due cinematiche astrofisiche coerenti:
/// 1. Cinematica Geocentrica (Tier 1 - Spazio Locale):
///    Anello ellittico chiuso a 360° attorno al pianeta centrale Aurelia (Lune, Stazioni orbitali, Satelliti).
/// 2. Cinematica Eliocentrica ad Arco Aperto (Tier 2+ - Sistema Solare e Spazio Profondo):
///    Ampio arco aperto che curva attorno alla Stella Centrale (Sole) e attraversa la regione del pianeta
///    senza circondare il pianeta del giocatore (Finestra di Trasferimento di Hohmann con dissolvenza soffusa ai bordi).
/// </summary>
public class HolographicOrbitRenderer : MonoBehaviour
{
    [Header("Riferimenti Componenti")]
    [SerializeField] private LineRenderer lineRenderer;
    public HolographicCelestialDot celestialDot;
    [Tooltip("Se false, la linea dell'orbita non viene tracciata (destinazione senza linea visibile).")]
    public bool hasEllipticalOrbit = true;

    [Header("Cinematica Eliocentrica vs Geocentrica")]
    [Tooltip("Se true, l'orbita è un arco aperto eliocentrico curvato verso la Stella Centrale (Soluzione 1 + 2). Se false, è un anello chiuso a 360° attorno ad Aurelia.")]
    public bool isHeliocentricArc = false;

    [Tooltip("Se true, indica un corpo celeste statico senza orbita (Tier 5 o anomalia deep space), fermo sul posto con rotazione sul proprio asse.")]
    public bool isStationarySpaceObject = false;

    [Tooltip("Se true, l'orbita eliocentrica è esterna rispetto a quella del pianeta del giocatore (Tier 2+). Se false, è interna o geocentrica.")]
    public bool isExternalOrbit = false;

    [Tooltip("Direzione vettoriale nel piano orizzontale XZ verso la Stella Centrale (Sole).")]
    public Vector3 starDirection = new Vector3(-0.35f, 0f, 0.936f);

    [Tooltip("Ampiezza angolare dell'arco eliocentrico visibile in gradi (Finestra di Trasferimento di Hohmann).")]
    [Range(25f, 110f)]
    public float heliocentricArcSpanDegrees = 65f;

    [Tooltip("Percentuale di scorrimento del pianeta lungo l'arco durante la rivoluzione (rimane sempre nella zona luminosa dell'arco).")]
    [Range(0.15f, 0.65f)]
    public float planetTravelFraction = 0.35f;

    [Header("Parametri Orbitali Kepleriani 3D")]
    public float semiMajorAxis = 10f;
    public float eccentricity = 0.15f;
    public float inclinationDegrees = 12f;
    public float argumentOfPeriapsis = 45f;
    public float currentAnomalyDegrees = 0f;
    public float orbitalPeriodSeconds = 120f; // Rivoluzione dolce e zen
    [Tooltip("Spessore omogeneo ultra-fine della linea dell'orbita scientifica.")]
    public float lineWidth = 0.038f;

    [Tooltip("Colore dell'orbita a riposo (Gray 4: R=0.4, G=0.4, B=0.4, A=0.45).")]
    public Color baseOrbitColor = new Color(0.4f, 0.4f, 0.4f, 0.45f);
    [Tooltip("Colore dell'orbita quando selezionata: ciano vivo a massima brillantezza.")]
    public Color highlightColor = new Color(0.85f, 0.85f, 0.85f, 1.0f);
    [Tooltip("Se true, l'orbita blocca il proprio colore e ignora la sovrascrittura automatica dal colore del pianeta.")]
    public bool lockOrbitColor = true;
    public int tierLevel = 1;

    // Telemetria Eliocentrica calcolata
    public Vector3 starCenterPosition { get; private set; }
    public float heliocentricRadius { get; private set; }
    public Vector3 tangentVelocityDirection { get; private set; }

    private bool _isHighlighted = false;
    private Quaternion _orbitalPlaneRotation;
    private const int GEOCENTRIC_SEGMENTS = 72;
    private const int HELIOCENTRIC_SEGMENTS = 72;
    private Vector3[] _orbitPoints;

    private float _nominalHelioAngleRad;
    private float _nominalY;
    private float _heightOffsetWorld;
    private Vector3 _stationaryPosition;

    private SectorTargetSO _sectorRef;
    private int _cachedTier = 1;
    private int _cachedTierIndex = 0;
    private int _cachedTotalInTier = 1;
    private float _lastDistMult = 1f;
    private float _lastAngleDeg = 0f;
    private float _lastHeightOffset = 0f;
    private float _lastOverrideAxis = 0f;

    private void Awake()
    {
        if (lineRenderer == null) lineRenderer = GetComponent<LineRenderer>();
    }

    public void Setup(SectorTargetSO sector, HolographicCelestialDot dot, int tier, int tierIndex, int totalInTier, Material lineMaterial)
    {
        _sectorRef = sector;
        _cachedTier = tier;
        _cachedTierIndex = tierIndex;
        _cachedTotalInTier = totalInTier;

        celestialDot = dot;
        tierLevel = tier;
        if (dot != null) dot.parentOrbit = this;

        if (lineRenderer == null)
        {
            lineRenderer = gameObject.AddComponent<LineRenderer>();
        }

        // Determina cinematica:
        // Tutti i Tier (1..15+) in modalità Auto o StationarySpaceObject sono corpi celesti statici
        // nello spazio profondo con rotazione assiale e nessuna orbita attorno al centro.
        if (sector != null && sector.kinematicType == SectorTargetSO.OrbitKinematicType.GeocentricClosedRing)
        {
            isHeliocentricArc = false;
            isStationarySpaceObject = false;
            hasEllipticalOrbit = sector.hasEllipticalOrbit;
        }
        else if (sector != null && sector.kinematicType == SectorTargetSO.OrbitKinematicType.HeliocentricOpenArc)
        {
            isHeliocentricArc = true;
            isStationarySpaceObject = false;
            hasEllipticalOrbit = sector.hasEllipticalOrbit;
        }
        else
        {
            // Default Auto & StationarySpaceObject: tutti i Tier sono oggetti statici senza orbita attorno al centro
            isHeliocentricArc = false;
            isStationarySpaceObject = true;
            hasEllipticalOrbit = false;
        }

        lineRenderer.useWorldSpace = false;
        lineRenderer.alignment = LineAlignment.View;
        lineRenderer.numCapVertices = 4;
        lineRenderer.numCornerVertices = 4;

        if (isStationarySpaceObject || !hasEllipticalOrbit)
        {
            lineRenderer.enabled = false;
            lineRenderer.positionCount = 0;
        }
        else if (isHeliocentricArc)
        {
            // Anello Chiuso Eliocentrico a 360° (Tier 2, 3, 4)
            lineRenderer.loop = true;
            lineRenderer.positionCount = HELIOCENTRIC_SEGMENTS;
            _orbitPoints = new Vector3[HELIOCENTRIC_SEGMENTS];
        }
        else
        {
            // Anello Chiuso Geocentrico a 360° (Tier 1)
            lineRenderer.loop = true;
            lineRenderer.positionCount = GEOCENTRIC_SEGMENTS + 1;
            _orbitPoints = new Vector3[GEOCENTRIC_SEGMENTS + 1];
        }

        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(tier);
        float effectiveLineWidth = lineWidth * tierMultiplier;
        lineRenderer.startWidth = effectiveLineWidth;
        lineRenderer.endWidth = effectiveLineWidth;
        if (lineMaterial != null) lineRenderer.sharedMaterial = lineMaterial;

        // Calcolo parametri orbitali
        CalculateKeplerianParameters(sector, tier, tierIndex, totalInTier);
        if (isStationarySpaceObject)
        {
            hasEllipticalOrbit = false;
        }
        else if (sector != null)
        {
            hasEllipticalOrbit = sector.hasEllipticalOrbit;
        }
        if (lineRenderer != null) lineRenderer.enabled = hasEllipticalOrbit && !isStationarySpaceObject;

        // Colori individuali o monocromatici
        if (!lockOrbitColor)
        {
            Color dotCol = dot != null ? dot.dotColor : new Color(0.4f, 0.4f, 0.4f, 1f);
            baseOrbitColor = new Color(dotCol.r, dotCol.g, dotCol.b, 0.45f);
            highlightColor = new Color(dotCol.r, dotCol.g, dotCol.b, 1.0f);
        }

        ApplyColor(baseOrbitColor, lineWidth);

        // Genera la geometria 3D (Arco aperto o ellisse chiusa)
        RebuildOrbitGeometry();

        // Posiziona il corpo celeste sull'orbita
        UpdateDotPosition();
    }

    private void CalculateKeplerianParameters(SectorTargetSO sector, int tier, int tierIndex, int totalInTier)
    {
        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(tier);
        float minRadius = 1.9f * tierMultiplier;
        float maxRadius = 5.5f * tierMultiplier;

        if (sector != null && sector.overrideSemiMajorAxis > 0f)
        {
            semiMajorAxis = sector.overrideSemiMajorAxis;
        }
        else
        {
            float normalizedStep = totalInTier > 1 ? (float)tierIndex / (totalInTier - 1) : 0.5f;
            // Spaziatura geometrica logaritmica reale (Legge di Titius-Bode)
            float logRatio = Mathf.Pow(maxRadius / minRadius, normalizedStep);
            semiMajorAxis = minRadius * logRatio;
        }

        float distMult = sector != null ? Mathf.Clamp(sector.mapDistanceMultiplier, 0.2f, 2.0f) : 1.0f;
        semiMajorAxis *= distMult;
        _heightOffsetWorld = sector != null ? (sector.mapHeightOffset * 2.5f * tierMultiplier) : 0f;

        if (sector != null)
        {
            _lastDistMult = sector.mapDistanceMultiplier;
            _lastAngleDeg = sector.orbitAngleDegrees;
            _lastHeightOffset = sector.mapHeightOffset;
            _lastOverrideAxis = sector.overrideSemiMajorAxis;
        }

        // Eccentricità
        if (sector != null && sector.overrideEccentricity >= 0f)
        {
            eccentricity = Mathf.Clamp(sector.overrideEccentricity, 0f, 0.25f);
        }
        else
        {
            float[] presetEccentricities = new float[] { 0.04f, 0.08f, 0.06f, 0.11f, 0.07f };
            eccentricity = presetEccentricities[tierIndex % presetEccentricities.Length];
        }

        // Inclinazione 3D
        if (sector != null && sector.overrideInclinationDegrees > -360f)
        {
            inclinationDegrees = sector.overrideInclinationDegrees;
        }
        else
        {
            float[] presetInclinations = new float[] { 5f, -8f, 10f, -4f, 8f };
            inclinationDegrees = presetInclinations[tierIndex % presetInclinations.Length];
        }

        // Orientamento del perielio e angolo polare/anomalia iniziale
        float[] presetPeriapsis = new float[] { 20f, 140f, 260f, 80f, 200f };
        argumentOfPeriapsis = presetPeriapsis[tierIndex % presetPeriapsis.Length];

        float angularStep = 360f / Mathf.Max(1, totalInTier);
        currentAnomalyDegrees = sector != null
            ? Mathf.Repeat(sector.orbitAngleDegrees, 360f)
            : ((tierIndex * angularStep + 45f) % 360f);

        // Terza Legge di Keplero per il periodo di rivoluzione
        float normalizedA = semiMajorAxis / (1.9f * tierMultiplier);
        orbitalPeriodSeconds = Mathf.Clamp(45f * Mathf.Pow(normalizedA, 1.5f), 40f, 260f);

        _orbitalPlaneRotation = Quaternion.Euler(inclinationDegrees, argumentOfPeriapsis, 0f);

        if (isStationarySpaceObject)
        {
            // Coordinate cilindriche dirette rispetto al pianeta centrale:
            // distanza radiale (semiMajorAxis), angolo (orbitAngleDegrees) e altezza (mapHeightOffset)
            orbitalPeriodSeconds = 0f;
            float nominalRad = currentAnomalyDegrees * Mathf.Deg2Rad;
            _stationaryPosition = new Vector3(
                Mathf.Cos(nominalRad) * semiMajorAxis,
                _heightOffsetWorld,
                Mathf.Sin(nominalRad) * semiMajorAxis);
            return;
        }

        if (isHeliocentricArc)
        {
            // --- CINEMATICA ELIOCENTRICA A 360° (Tier 2, 3, 4) ---
            // Determina se l'orbita è esterna o interna rispetto al pianeta del giocatore
            bool isExternal = false;
            if (sector != null && (sector.isExternalOrbit || sector.heliocentricOrbitRelation == SectorTargetSO.HeliocentricOrbitRelation.External))
            {
                isExternal = true;
            }
            else if (sector != null && sector.heliocentricOrbitRelation == SectorTargetSO.HeliocentricOrbitRelation.Internal)
            {
                isExternal = false;
            }
            else
            {
                isExternal = (tierIndex % 2 == 1) || (totalInTier >= 3 && tierIndex == 2);
            }
            isExternalOrbit = isExternal;

            Vector3 dir = (starDirection != Vector3.zero ? starDirection.normalized : new Vector3(-0.35f, 0f, 0.936f).normalized);
            float starDistance = 2.45f * (5.5f * tierMultiplier);
            starCenterPosition = dir * starDistance;
            float playerOrbitRadius = starDistance;

            float playerAngleRad = Mathf.Atan2(-dir.z, -dir.x);

            // Spaziatura radiale per le orbite interne ed esterne rispetto ad Aurelia
            float normalizedStep = totalInTier > 1 ? (float)tierIndex / (totalInTier - 1) : 0.5f;
            float radialOffset = Mathf.Lerp(1.8f, 5.0f, normalizedStep) * tierMultiplier * distMult;

            if (isExternal)
            {
                // Orbita ESTERNA: passa all'esterno di Aurelia a distanza radialOffset
                heliocentricRadius = playerOrbitRadius + radialOffset;
            }
            else
            {
                // Orbita INTERNA: passa all'interno di Aurelia a distanza radialOffset
                heliocentricRadius = Mathf.Max(playerOrbitRadius * 0.35f, playerOrbitRadius - radialOffset);
            }

            // Terza Legge di Keplero: T = T_player * (R / R_player)^1.5
            // Calibrato sul ritmo scelto dall'utente: Tier 2 (30-45s), Tier 3 (60-90s), Tier 4 (90-120s)
            float playerPeriod = GetPlayerBasePeriod(tier);
            float rRatio = heliocentricRadius / playerOrbitRadius;
            orbitalPeriodSeconds = Mathf.Clamp(playerPeriod * Mathf.Pow(rRatio, 1.5f), 15f, 600f);

            // Distribuzione angolare iniziale su 360° (rispetta orbitAngleDegrees del settore)
            float initialAngleOffsetDeg = sector != null
                ? Mathf.Repeat(sector.orbitAngleDegrees, 360f)
                : Mathf.Repeat((360f / Mathf.Max(1, totalInTier)) * tierIndex, 360f);
            _nominalHelioAngleRad = playerAngleRad + (initialAngleOffsetDeg * Mathf.Deg2Rad);
            currentAnomalyDegrees = 0f;

            // Quota Y per inclinazione + altezza manuale del settore
            _nominalY = _heightOffsetWorld + Mathf.Sin((tierIndex + 1) * 1.3f) * (inclinationDegrees * 0.035f * tierMultiplier);
        }

        // Nel Tier 2, 3 e 4 le velocità angolari delle destinazioni sono ridotte a 1/3 (periodo triplicato)
        if (tier >= 2 && tier <= 4)
        {
            orbitalPeriodSeconds *= 3f;
        }
    }

    public void RebuildOrbitGeometry()
    {
        if (lineRenderer == null) return;
        lineRenderer.useWorldSpace = false;

        if (isStationarySpaceObject || !hasEllipticalOrbit)
        {
            lineRenderer.positionCount = 0;
            lineRenderer.enabled = false;
            return;
        }

        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(tierLevel);

        if (isHeliocentricArc)
        {
            // --- GENERAZIONE ANELLO CHIUSO ELIOCENTRICO A 360° (Tier 2, 3, 4) ---
            if (_orbitPoints == null || _orbitPoints.Length != HELIOCENTRIC_SEGMENTS)
            {
                _orbitPoints = new Vector3[HELIOCENTRIC_SEGMENTS];
            }

            for (int k = 0; k < HELIOCENTRIC_SEGMENTS; k++)
            {
                float a = (k / (float)HELIOCENTRIC_SEGMENTS) * Mathf.PI * 2f;
                float x = starCenterPosition.x + heliocentricRadius * Mathf.Cos(a);
                float z = starCenterPosition.z + heliocentricRadius * Mathf.Sin(a);
                float y = _nominalY + Mathf.Sin(a) * (inclinationDegrees * 0.035f * tierMultiplier);
                _orbitPoints[k] = new Vector3(x, y, z);
            }

            lineRenderer.loop = true;
            lineRenderer.positionCount = HELIOCENTRIC_SEGMENTS;
            lineRenderer.SetPositions(_orbitPoints);
        }
        else
        {
            // --- GENERAZIONE ANELLO CHIUSO GEOCENTRICO (Tier 1) ---
            float b = semiMajorAxis * Mathf.Sqrt(Mathf.Max(0.01f, 1f - (eccentricity * eccentricity)));
            float c = semiMajorAxis * eccentricity;

            if (_orbitPoints == null || _orbitPoints.Length != GEOCENTRIC_SEGMENTS + 1)
            {
                _orbitPoints = new Vector3[GEOCENTRIC_SEGMENTS + 1];
            }

            for (int i = 0; i <= GEOCENTRIC_SEGMENTS; i++)
            {
                float theta = (i / (float)GEOCENTRIC_SEGMENTS) * Mathf.PI * 2f;
                float x = (semiMajorAxis * Mathf.Cos(theta)) - c;
                float z = b * Mathf.Sin(theta);

                Vector3 localPoint = new Vector3(x, 0f, z);
                _orbitPoints[i] = (_orbitalPlaneRotation * localPoint) + new Vector3(0f, _heightOffsetWorld, 0f);
            }

            lineRenderer.loop = true;
            lineRenderer.positionCount = GEOCENTRIC_SEGMENTS + 1;
            lineRenderer.SetPositions(_orbitPoints);
        }
    }

    private void Update()
    {
        if (_sectorRef != null)
        {
            bool posParamsChanged =
                !Mathf.Approximately(_sectorRef.mapDistanceMultiplier, _lastDistMult) ||
                !Mathf.Approximately(_sectorRef.orbitAngleDegrees, _lastAngleDeg) ||
                !Mathf.Approximately(_sectorRef.mapHeightOffset, _lastHeightOffset) ||
                !Mathf.Approximately(_sectorRef.overrideSemiMajorAxis, _lastOverrideAxis);

            if (posParamsChanged)
            {
                CalculateKeplerianParameters(_sectorRef, _cachedTier, _cachedTierIndex, _cachedTotalInTier);
                RebuildOrbitGeometry();
                UpdateDotPosition();
            }
        }

        // Rivoluzione orbitale zen continua (disattivata per oggetti statici nello spazio profondo)
        if (!isStationarySpaceObject && orbitalPeriodSeconds > 0.01f)
        {
            float deltaAnomaly = (360f / orbitalPeriodSeconds) * Time.unscaledDeltaTime;
            currentAnomalyDegrees = (currentAnomalyDegrees + deltaAnomaly) % 360f;
            UpdateDotPosition();
        }
    }

    private void UpdateDotPosition()
    {
        if (celestialDot == null) return;

        celestialDot.transform.localPosition = CalculateLocalPositionForAnomaly(currentAnomalyDegrees);

        if (isStationarySpaceObject)
        {
            tangentVelocityDirection = Vector3.forward;
        }
        else if (isHeliocentricArc)
        {
            float currentAngle = _nominalHelioAngleRad + (currentAnomalyDegrees * Mathf.Deg2Rad);
            tangentVelocityDirection = new Vector3(-Mathf.Sin(currentAngle), 0f, Mathf.Cos(currentAngle)).normalized;
        }
        else
        {
            Vector3 rotatedLocal = celestialDot.transform.localPosition;
            tangentVelocityDirection = Vector3.Cross(rotatedLocal, Vector3.up).normalized;
        }
    }

    /// <summary>
    /// Calcola la posizione 3D in coordinate locali del corpo celeste data una specifica anomalia orbitale in gradi.
    /// </summary>
    public Vector3 CalculateLocalPositionForAnomaly(float anomalyDeg)
    {
        if (isStationarySpaceObject)
        {
            return _stationaryPosition;
        }

        if (isHeliocentricArc)
        {
            float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(tierLevel);
            float currentAngle = _nominalHelioAngleRad + (anomalyDeg * Mathf.Deg2Rad);

            float x = starCenterPosition.x + heliocentricRadius * Mathf.Cos(currentAngle);
            float z = starCenterPosition.z + heliocentricRadius * Mathf.Sin(currentAngle);
            float y = _nominalY + Mathf.Sin(currentAngle) * (inclinationDegrees * 0.035f * tierMultiplier);

            return new Vector3(x, y, z);
        }
        else
        {
            float theta = anomalyDeg * Mathf.Deg2Rad;
            float b = semiMajorAxis * Mathf.Sqrt(Mathf.Max(0.01f, 1f - (eccentricity * eccentricity)));
            float c = semiMajorAxis * eccentricity;

            float x = (semiMajorAxis * Mathf.Cos(theta)) - c;
            float z = b * Mathf.Sin(theta);

            Vector3 localPoint = new Vector3(x, 0f, z);
            return (_orbitalPlaneRotation * localPoint) + new Vector3(0f, _heightOffsetWorld, 0f);
        }
    }

    /// <summary>
    /// Calcola la posizione 3D in coordinate globali (World Space) del corpo celeste data una specifica anomalia orbitale in gradi.
    /// </summary>
    public Vector3 CalculateWorldPositionForAnomaly(float anomalyDeg)
    {
        return transform.TransformPoint(CalculateLocalPositionForAnomaly(anomalyDeg));
    }

    /// <summary>
    /// Predice la posizione 3D nel mondo del corpo celeste tra 'futureSeconds' secondi rispetto al frame attuale.
    /// Supporta anche valori negativi per calcolare dove si trovava il corpo nel passato (es. all'incontro orbitale durante il rientro).
    /// </summary>
    public Vector3 PredictPosition(float futureSeconds)
    {
        if (isStationarySpaceObject || orbitalPeriodSeconds <= 0.01f)
        {
            return celestialDot != null ? celestialDot.transform.position : transform.position;
        }

        float deltaAnomaly = (360f / orbitalPeriodSeconds) * futureSeconds;
        float futureAnomaly = Mathf.Repeat(currentAnomalyDegrees + deltaAnomaly, 360f);
        return CalculateWorldPositionForAnomaly(futureAnomaly);
    }

    public static float GetPlayerBasePeriod(int tier)
    {
        if (tier <= 2) return 45f;
        return 45f * (tier - 1);
    }

    public void SetHighlighted(bool highlighted)
    {
        _isHighlighted = highlighted;
        if (hasEllipticalOrbit && !isStationarySpaceObject && lineRenderer != null)
        {
            float targetWidth = highlighted ? lineWidth * 1.35f : lineWidth;
            ApplyColor(highlighted ? highlightColor : baseOrbitColor, targetWidth);
        }
    }

    public void SetLineWidth(float w)
    {
        lineWidth = w;
        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(tierLevel);
        float effectiveWidth = (_isHighlighted ? w * 1.35f : w) * tierMultiplier;
        if (lineRenderer != null)
        {
            lineRenderer.startWidth = effectiveWidth;
            lineRenderer.endWidth = effectiveWidth;
        }
    }

    public void SetOrbitColor(Color col, bool force = false)
    {
        if (lockOrbitColor && !force) return;
        baseOrbitColor = new Color(col.r, col.g, col.b, col.a > 0.001f ? col.a : 0.45f);
        highlightColor = new Color(Mathf.Min(1f, col.r * 1.5f + 0.2f), Mathf.Min(1f, col.g * 1.5f + 0.2f), Mathf.Min(1f, col.b * 1.5f + 0.2f), 1.0f);
        ApplyColor(_isHighlighted ? highlightColor : baseOrbitColor, _isHighlighted ? lineWidth * 1.35f : lineWidth);
    }

    private void ApplyColor(Color col, float width)
    {
        if (lineRenderer == null) return;
        float tierMultiplier = HolographicMap3DController.GetTierScaleMultiplier(tierLevel);
        float effectiveWidth = width * tierMultiplier;
        lineRenderer.startWidth = effectiveWidth;
        lineRenderer.endWidth = effectiveWidth;

        lineRenderer.startColor = col;
        lineRenderer.endColor = col;
    }

    public void SetTierVisibility(bool isCurrentTier)
    {
        // Se non appartiene alla fascia corrente, nasconde sia la linea che il puntino
        if (lineRenderer != null) lineRenderer.enabled = isCurrentTier && hasEllipticalOrbit && !isStationarySpaceObject;
        if (celestialDot != null) celestialDot.SetTierVisibility(isCurrentTier);
    }

    public Vector3 GetCurrentPosition()
    {
        return celestialDot != null ? celestialDot.transform.position : transform.position;
    }
}
