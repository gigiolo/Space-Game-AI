// --- File: _Scripts\OrbitalStructure.cs ---
using UnityEngine;

public class OrbitalStructure : MonoBehaviour
{
    [Header("Riferimenti")]
    [Tooltip("Trascina qui il pianeta. Se lo lasci vuoto, userà il centro della scena (0,0,0).")]
    public Transform planetTarget;

    [Header("Impostazioni Orbita (Anello Concentrico)")]
    [Tooltip("Quanto è distante l'orbita dal centro del pianeta?")]
    public float orbitDistance = 5.0f;
    
    [Tooltip("Velocità di rivoluzione (Gradi al secondo). Valori negativi per girare al contrario.")]
    public float orbitSpeed = 15.0f;

    [Tooltip("L'inclinazione dell'orbita. \n(0, 1, 0) = Equatore.\n(1, 0, 0) = Poli.\n(1, 1, 0) = Diagonale.")]
    public Vector3 orbitAxis = Vector3.up;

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

    /// <summary>
    /// Configura i parametri orbitali e la posa canonica della stazione attorno al pianeta.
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
        transform.position = center;
        transform.localRotation = _canonicalLocalRotation;
        isCruising = false;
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

        Vector3 center = planetTarget != null ? planetTarget.position : Vector3.zero;
        transform.position = center;
        transform.localRotation = _canonicalLocalRotation;
        isCruising = false;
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

        transform.position = dockedPosition;
        transform.rotation = dockedRotation;
        isCruising = false;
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
