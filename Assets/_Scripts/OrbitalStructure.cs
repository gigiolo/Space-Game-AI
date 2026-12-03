// --- File: _Scripts\OrbitalStructure.cs ---
using UnityEngine;

public class OrbitalStructure : MonoBehaviour
{
    [Header("Riferimenti")]
    [Tooltip("Trascina qui il pianeta. Se lo lasci vuoto, userà il centro della scena (0,0,0).")]
    public Transform planetTarget;

    [Header("Modalita' Stazione")]
    [Tooltip("ConcentricRing: anello equatoriale concentrico attorno al pianeta; DetachedSatellite: satellite a quota fissa con disco perpendicolare al raggio planetario.")]
    public OrbitalStationMode stationMode = OrbitalStationMode.ConcentricRing;

    [Header("Impostazioni Orbita (Standard / Concentrico)")]
    [Tooltip("Quanto è distante l'orbita dal centro del pianeta?")]
    public float orbitDistance = 5.0f;
    
    [Tooltip("Velocità di rivoluzione (Gradi al secondo). Valori negativi per girare al contrario.")]
    public float orbitSpeed = 15.0f;

    [Tooltip("L'inclinazione dell'orbita. \n(0, 1, 0) = Equatore.\n(1, 0, 0) = Poli.\n(1, 1, 0) = Diagonale.")]
    public Vector3 orbitAxis = Vector3.up;

    [Header("Impostazioni Satellite Distaccato (Pianeti Giganti)")]
    [Tooltip("Quota orbitale dal centro del pianeta gigante.")]
    public float detachedOrbitDistance = 5.5f;

    [Tooltip("Velocità di rivoluzione orbitale attorno al pianeta gigante (gradi/sec).")]
    public float detachedOrbitSpeed = 3.5f;

    [Tooltip("Asse di rivoluzione orbitale attorno al pianeta gigante.")]
    public Vector3 detachedOrbitAxis = Vector3.up;

    [Header("Orientamento")]
    [Tooltip("Se VERO, l'oggetto guarderà costantemente il centro del pianeta.")]
    public bool alwaysFacePlanet = true;

    [Header("Stato Crociera Interplanetaria")]
    [Tooltip("Se VERO, la stazione è in viaggio sub-luce nello spazio profondo e non ruota attorno al pianeta.")]
    [SerializeField] private bool isCruising = false;

    public bool IsCruising => isCruising;

    // Posa canonica originale della megastruttura
    private Vector3 _canonicalLocalPosition = Vector3.zero;
    private Quaternion _canonicalLocalRotation = Quaternion.Euler(45f, -45f, -90f);

    /// <summary>Rotazione locale canonica della megastruttura in modalità ConcentricRing.</summary>
    public Quaternion CanonicalLocalRotation => _canonicalLocalRotation;

    /// <summary>Restituisce la rotazione world canonica della megastruttura (considerando l'eventuale parent).</summary>
    public Quaternion GetCanonicalWorldRotation()
    {
        return transform.parent != null
            ? transform.parent.rotation * _canonicalLocalRotation
            : _canonicalLocalRotation;
    }

    private void Awake()
    {
        _canonicalLocalPosition = transform.localPosition;
        _canonicalLocalRotation = transform.localRotation;
    }

    private void Start()
    {
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnPlanetChanged += OnPlanetChanged;
        }

        CheckAndApplyCurrentPlanetMode();
    }

    private void OnDestroy()
    {
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnPlanetChanged -= OnPlanetChanged;
        }
    }

    private void OnPlanetChanged()
    {
        if (InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit)
        {
            return;
        }
        CheckAndApplyCurrentPlanetMode();
    }

    public void CheckAndApplyCurrentPlanetMode()
    {
        if (PlanetManager.Instance == null) return;
        PlanetData pData = PlanetManager.Instance.GetCurrentPlanetData();
        if (pData != null && pData.visualData != null)
        {
            ConfigureForPlanet(pData.visualData, planetTarget);
        }
    }

    void Update()
    {
        // Se la stazione è in crociera interplanetaria, non orbita attorno al vecchio pianeta
        if (isCruising)
        {
            return;
        }

        // Definisci il centro (se non hai assegnato il pianeta, usa il centro dell'universo)
        Vector3 center = planetTarget != null ? planetTarget.position : Vector3.zero;

        if (stationMode == OrbitalStationMode.ConcentricRing)
        {
            // --- 1. MODALITÀ ANNELLO CONCENTRICO (Terra, Marte) ---
            transform.RotateAround(center, orbitAxis, orbitSpeed * Time.deltaTime);

            float currentDist = Vector3.Distance(transform.position, center);
            if (currentDist > 0.1f)
            {
                Vector3 directionFromCenter = (transform.position - center).normalized;
                transform.position = center + (directionFromCenter * orbitDistance);
            }
            else
            {
                transform.position = center;
            }

            if (alwaysFacePlanet)
            {
                Vector3 directionFromCenter = (transform.position - center).normalized;
                if (directionFromCenter != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(-directionFromCenter, Vector3.up);
                }
            }
        }
        else
        {
            // --- 2. MODALITÀ SATELLITE DISTACCATO (Giove, Giganti) ---
            Vector3 currentAxis = detachedOrbitAxis.sqrMagnitude > 0.001f ? detachedOrbitAxis.normalized : Vector3.up;

            // 1. Rivoluzione orbitale dinamica attorno al pianeta gigante
            transform.RotateAround(center, currentAxis, detachedOrbitSpeed * Time.deltaTime);

            // 2. Mantenimento rigoroso della quota orbitale
            Vector3 dirFromCenter = transform.position - center;
            if (dirFromCenter.sqrMagnitude < 0.01f)
            {
                dirFromCenter = Vector3.forward * detachedOrbitDistance;
                transform.position = center + dirFromCenter;
            }
            else
            {
                transform.position = center + (dirFromCenter.normalized * detachedOrbitDistance);
            }

            // 3. Orientamento del disco: la superficie dell'anello è perpendicolare al raggio planetario
            // Il normale del disco (asse locale Y della stazione) punta direttamente verso il centro del pianeta
            Vector3 dirToCenter = (center - transform.position).normalized;
            if (dirToCenter.sqrMagnitude > 0.001f)
            {
                Vector3 tangent = Vector3.Cross(currentAxis, dirToCenter).normalized;
                if (tangent.sqrMagnitude > 0.001f)
                {
                    // Forward = direzione del moto orbitale; Up = verso il centro del pianeta
                    transform.rotation = Quaternion.LookRotation(tangent, dirToCenter);
                }
            }
        }
    }

    /// <summary>
    /// Configura i parametri orbitali e la posa della stazione in base ai dati visivi del pianeta.
    /// </summary>
    public void ConfigureForPlanet(PlanetVisualData visualData, Transform newPlanetTarget = null)
    {
        if (newPlanetTarget != null)
        {
            planetTarget = newPlanetTarget;
        }
        else if (planetTarget == null)
        {
            var pVisuals = FindFirstObjectByType<PlanetPopulationVisuals>();
            if (pVisuals != null) planetTarget = pVisuals.transform;
        }

        Vector3 center = planetTarget != null ? planetTarget.position : Vector3.zero;

        if (visualData != null)
        {
            stationMode = visualData.stationMode;
            detachedOrbitDistance = GetEffectiveDetachedOrbitDistance(visualData);
            detachedOrbitSpeed = visualData.detachedOrbitSpeed;
            if (visualData.detachedOrbitAxis.sqrMagnitude > 0.001f)
            {
                detachedOrbitAxis = visualData.detachedOrbitAxis.normalized;
            }
        }
        else
        {
            stationMode = OrbitalStationMode.ConcentricRing;
        }

        if (stationMode == OrbitalStationMode.ConcentricRing)
        {
            transform.position = center;
            transform.localRotation = _canonicalLocalRotation;
        }
        else
        {
            Vector3 currentAxis = detachedOrbitAxis.sqrMagnitude > 0.001f ? detachedOrbitAxis.normalized : Vector3.up;
            float safeOrbitDist = detachedOrbitDistance;

            Vector3 offset = ResolveIlluminatedOrbitalOffset(center, currentAxis);
            transform.position = center + (offset * safeOrbitDist);

            Vector3 dirToCenter = (center - transform.position).normalized;
            if (dirToCenter.sqrMagnitude > 0.001f)
            {
                Vector3 tangent = Vector3.Cross(currentAxis, dirToCenter).normalized;
                if (tangent.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(tangent, dirToCenter);
                }
            }
        }

        isCruising = false;

        if (stationMode == OrbitalStationMode.DetachedSatellite &&
            PlanetOrbitCamera.Instance != null &&
            PlanetOrbitCamera.Instance.IsDualViewActive &&
            PlanetOrbitCamera.Instance.CurrentDualViewMode == CameraDualViewMode.StationView)
        {
            PlanetOrbitCamera.Instance.AlignStationViewToCurrentOrbitalPose(immediate: true);
        }
    }

    private Vector3 ResolveIlluminatedOrbitalOffset(Vector3 planetCenter, Vector3 orbitAxis)
    {
        Vector3 sunDir = Vector3.zero;

        var popVisuals = FindFirstObjectByType<PlanetPopulationVisuals>();
        if (popVisuals != null && popVisuals.sunLight != null)
        {
            sunDir = -popVisuals.sunLight.forward;
        }
        else
        {
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].isActiveAndEnabled && lights[i].type == LightType.Directional)
                {
                    sunDir = -lights[i].transform.forward;
                    break;
                }
            }
        }

        if (sunDir.sqrMagnitude < 0.001f)
        {
            GameObject sunMesh = GameObject.Find("Sun_Mesh");
            if (sunMesh != null)
            {
                sunDir = (sunMesh.transform.position - planetCenter).normalized;
            }
        }

        if (sunDir.sqrMagnitude > 0.001f)
        {
            Vector3 sunOnPlane = Vector3.ProjectOnPlane(sunDir.normalized, orbitAxis);
            if (sunOnPlane.sqrMagnitude > 0.001f)
            {
                // Posiziona la stazione a ~52° dal lato illuminato (tre-quarti diurno con terminatore visibile)
                // evitando il lato di mezzanotte dove il pianeta apparirebbe completamente nero.
                return (Quaternion.AngleAxis(52f, orbitAxis) * sunOnPlane.normalized).normalized;
            }
        }

        Vector3 fallback = Vector3.Cross(orbitAxis, Vector3.right);
        return fallback.sqrMagnitude > 0.01f ? fallback.normalized : Vector3.forward;
    }

    /// <summary>
    /// Avvia la modalità crociera: stacca la stazione dall'orbita planetaria.
    /// </summary>
    public void StartTransitCruise()
    {
        isCruising = true;
    }

    /// <summary>
    /// Conclude la crociera: riaggancia la stazione all'orbita del nuovo corpo celeste
    /// riprendendo la rivoluzione orbitale dalla sua rotazione attuale SENZA alcuno scatto o flip.
    /// </summary>
    public void StopTransitCruise(Transform newPlanetTarget)
    {
        if (newPlanetTarget != null)
        {
            planetTarget = newPlanetTarget;
        }

        PlanetData currentPlanet = PlanetManager.Instance != null ? PlanetManager.Instance.GetCurrentPlanetData() : null;
        if (currentPlanet != null && currentPlanet.visualData != null)
        {
            ConfigureForPlanet(currentPlanet.visualData, planetTarget);
        }
        else
        {
            Vector3 center = planetTarget != null ? planetTarget.position : Vector3.zero;
            transform.position = center;
            isCruising = false;
        }
    }

    /// <summary>
    /// Riaggancia la stazione al termine della cinematica Wormhole mantenendo esattamente
    /// la posizione e rotazione di attracco raggiunte, senza scatti visivi.
    /// </summary>
    public void DockAfterTransit(Transform newPlanetTarget, Vector3 dockedPosition, Quaternion dockedRotation)
    {
        if (newPlanetTarget != null)
        {
            planetTarget = newPlanetTarget;
        }

        PlanetData currentPlanet = PlanetManager.Instance != null ? PlanetManager.Instance.GetCurrentPlanetData() : null;
        if (currentPlanet != null && currentPlanet.visualData != null)
        {
            PlanetVisualData visualData = currentPlanet.visualData;
            stationMode = visualData.stationMode;
            detachedOrbitDistance = GetEffectiveDetachedOrbitDistance(visualData);
            detachedOrbitSpeed = visualData.detachedOrbitSpeed;
            if (visualData.detachedOrbitAxis.sqrMagnitude > 0.001f)
            {
                detachedOrbitAxis = visualData.detachedOrbitAxis.normalized;
            }
        }
        else
        {
            stationMode = OrbitalStationMode.ConcentricRing;
        }

        transform.position = dockedPosition;
        transform.rotation = dockedRotation;
        isCruising = false;
    }

    /// <summary>
    /// Calcola la quota orbitale sicura per un satellite distaccato, mantenendolo sempre oltre
    /// superficie, atmosfera e rete orbitale degli emettitori planetari.
    /// </summary>
    public static float GetEffectiveDetachedOrbitDistance(PlanetVisualData visualData)
    {
        if (visualData == null) return 5.5f;

        float rawDist = visualData.detachedOrbitDistance > 0f
            ? visualData.detachedOrbitDistance
            : (visualData.radius + 3.5f);

        if (visualData.radius <= 0.1f) return rawDist;

        float atmoRadius = visualData.hasAtmosphere
            ? visualData.radius * Mathf.Max(1.01f, visualData.atmosphereHeight)
            : visualData.radius;
        float networkRadius = visualData.radius * Mathf.Max(1.05f, visualData.orbitalAltitudeMultiplier);
        float minSafeDist = Mathf.Max(
            visualData.radius * 1.60f,
            atmoRadius + 3.0f,
            networkRadius + 2.2f);

        return Mathf.Max(rawDist, minSafeDist);
    }

    /// <summary>
    /// Ripristina la stazione nella posizione esatta centrata attorno al pianeta
    /// con la sua rotazione canonica.
    /// </summary>
    public void ResetToCanonicalOrbitalPose(Transform targetPlanet = null)
    {
        if (targetPlanet != null)
        {
            planetTarget = targetPlanet;
        }
        Vector3 center = planetTarget != null ? planetTarget.position : Vector3.zero;
        transform.position = center;
        transform.localRotation = _canonicalLocalRotation;
        isCruising = false;
    }
}
