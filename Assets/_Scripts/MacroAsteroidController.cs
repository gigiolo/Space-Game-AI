using UnityEngine;

/// <summary>
/// Controlla il Macro-Asteroide (Tier 1) durante la fase di Trasferimento Orbitale.
/// Dimensione maggiorata (~2.5x - 3.0x rispetto all'asteroide standard).
/// Non rilascia subito iridio: al click/tocco si frattura generando da 2 a 3 asteroidi Tier 2
/// con un impulso di dispersione radiale a ventaglio.
/// Gestito interamente tramite Object Pool per azzerare il garbage collection.
/// </summary>
public class MacroAsteroidController : MonoBehaviour
{
    [Header("--- CONFIGURAZIONE MACRO (TIER 1) ---")]
    [Tooltip("Fattore di scala visiva rispetto all'asteroide standard (circa 2.5x - 3.0x).")]
    [SerializeField] private float visualScale = 2.7f;

    [Tooltip("Numero di colpi per fratturare il macro-asteroide (default 1).")]
    [SerializeField] private int hitsToBreak = 1;

    [Tooltip("Velocita' di rotazione casuale (tumble 3D).")]
    [SerializeField] private float tumbleSpeed = 40f;

    [Header("--- COMPONENTI INTERNI ---")]
    [Tooltip("Mesh o contenitore grafico visuale dell'asteroide.")]
    [SerializeField] private GameObject visualMesh;

    [Tooltip("Collider per intercettare click e raycast.")]
    [SerializeField] private SphereCollider asteroidCollider;

    // Stato runtime (Zero Garbage Collection)
    private int _remainingHits;
    private Vector3 _streamVelocity;
    private Vector3 _tumbleAxis;
    private bool _isAlive = false;
    private System.Action<MacroAsteroidController> _despawnCallback;

    public bool IsAlive => _isAlive;
    public float VisualScale => visualScale;

    private void Awake()
    {
        InitializeComponents();
    }

    private void InitializeComponents()
    {
        if (visualMesh == null)
        {
            Transform meshChild = transform.Find("Asteroid");
            if (meshChild != null) visualMesh = meshChild.gameObject;
            else if (transform.childCount > 0) visualMesh = transform.GetChild(0).gameObject;
            else visualMesh = gameObject;
        }

        if (asteroidCollider == null)
        {
            asteroidCollider = GetComponent<SphereCollider>();
            if (asteroidCollider == null)
            {
                asteroidCollider = gameObject.AddComponent<SphereCollider>();
                asteroidCollider.radius = 1.5f;
            }
        }
    }

    /// <summary>
    /// Inizializza l'istanza estratta dal pool.
    /// </summary>
    public void Setup(Vector3 spawnPosition, Vector3 streamVelocity, System.Action<MacroAsteroidController> despawnCallback)
    {
        InitializeComponents();

        transform.position = spawnPosition;
        transform.localScale = Vector3.one * visualScale;

        _streamVelocity = streamVelocity;
        _despawnCallback = despawnCallback;
        _remainingHits = hitsToBreak;
        _tumbleAxis = Random.onUnitSphere;
        _isAlive = true;

        RealisticAsteroidVisuals visuals = GetComponent<RealisticAsteroidVisuals>();
        if (visuals != null)
        {
            visuals.SetupVisuals(false);
        }

        if (visualMesh != null) visualMesh.SetActive(true);
        if (asteroidCollider != null) asteroidCollider.enabled = true;

        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!_isAlive) return;

        float dt = Time.deltaTime;

        // Avanzamento secondo il moto relativo della rotta
        transform.position += _streamVelocity * dt;

        // Tumble 3D nello spazio
        if (visualMesh != null && visualMesh != gameObject)
        {
            visualMesh.transform.Rotate(_tumbleAxis, tumbleSpeed * dt, Space.Self);
        }
        else
        {
            transform.Rotate(_tumbleAxis, tumbleSpeed * dt, Space.Self);
        }

        // Verifica superamento della nave / uscita dal campo visivo per culling
        if (TransitAsteroidSpawner.Instance != null && TransitAsteroidSpawner.Instance.IsBeyondDespawnBoundary(transform.position))
        {
            Despawn();
        }
    }

    /// <summary>
    /// Riceve il click/tocco e gestisce la fratturazione in frammenti Tier 2.
    /// </summary>
    public void OnHit()
    {
        if (!_isAlive) return;

        _remainingHits--;
        if (_remainingHits <= 0)
        {
            Fracture();
        }
    }

    private void OnMouseDown()
    {
        OnHit();
    }

    private void Fracture()
    {
        _isAlive = false;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RecordAsteroidDestroyed();
        }

        if (asteroidCollider != null) asteroidCollider.enabled = false;
        if (visualMesh != null) visualMesh.SetActive(false);

        // Notifica lo spawner per istanziare i 2-3 frammenti Tier 2 dal pool
        if (TransitAsteroidSpawner.Instance != null)
        {
            TransitAsteroidSpawner.Instance.FractureMacroAsteroid(this, _streamVelocity);
        }

        Despawn();
    }

    /// <summary>
    /// Disattiva e ricicla l'istanza nel pool corrispondente.
    /// </summary>
    public void Despawn()
    {
        _isAlive = false;
        gameObject.SetActive(false);
        _despawnCallback?.Invoke(this);
    }
}

