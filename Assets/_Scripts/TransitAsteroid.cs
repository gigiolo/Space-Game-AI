using UnityEngine;
using BreakInfinity;

/// <summary>
/// Controlla l'Asteroide Standard/Intermedio (Tier 2) durante la fase di Trasferimento Orbitale.
/// Puo' essere generato a monte del percorso oppure derivare dalla fratturazione di un Macro-Asteroide (Tier 1).
/// Al click, si distrugge e rilascia frammenti d'Iridio Puro collegandosi al sistema esistente ('IridiumShardPool').
/// Totalmente compatibile con l'Object Pool a zero GC.
/// </summary>
public class TransitAsteroid : MonoBehaviour
{
    [Header("--- CONFIGURAZIONE TIER 2 ---")]
    [Tooltip("Scala base dell'asteroide intermedio/standard.")]
    [SerializeField] private float baseScale = 1.0f;

    [Tooltip("Moltiplicatore ricompensa energetica.")]
    [SerializeField] private float rewardMultiplier = 15f;

    [Tooltip("Velocita' di rotazione casuale 3D (tumble).")]
    [SerializeField] private float tumbleSpeed = 70f;

    [Tooltip("Fattore di smorzamento progressivo dell'impulso di dispersione radiale.")]
    [SerializeField] private float dispersalDamping = 1.6f;

    [Tooltip("Se vero, questo asteroide conferisce ricompense raddoppiate.")]
    [SerializeField] private bool isGolden = false;

    [Header("--- COMPONENTI INTERNI ---")]
    [Tooltip("Mesh o contenitore grafico visuale dell'asteroide.")]
    [SerializeField] private GameObject visualMesh;

    [Tooltip("Collider per intercettare click e raycast.")]
    [SerializeField] private SphereCollider asteroidCollider;

    // Stato runtime
    private Vector3 _streamVelocity;
    private Vector3 _dispersalVelocity;
    private Vector3 _tumbleAxis;
    private bool _isAlive = false;
    private System.Action<TransitAsteroid> _despawnCallback;

    public bool IsAlive => _isAlive;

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
    /// Inizializza l'istanza Tier 2 con moto di rotta e opzionale impulso di dispersione radiale.
    /// </summary>
    public void Setup(Vector3 spawnPosition, Vector3 streamVelocity, Vector3 dispersalVelocity, System.Action<TransitAsteroid> despawnCallback, bool golden = false)
    {
        InitializeComponents();

        transform.position = spawnPosition;
        float randomVariance = Random.Range(0.85f, 1.15f);
        transform.localScale = Vector3.one * (baseScale * randomVariance);

        _streamVelocity = streamVelocity;
        _dispersalVelocity = dispersalVelocity;
        _despawnCallback = despawnCallback;
        _tumbleAxis = Random.onUnitSphere;
        isGolden = golden;
        _isAlive = true;

        RealisticAsteroidVisuals visuals = GetComponent<RealisticAsteroidVisuals>();
        if (visuals != null)
        {
            visuals.SetupVisuals(isGolden);
        }

        if (visualMesh != null) visualMesh.SetActive(true);
        if (asteroidCollider != null) asteroidCollider.enabled = true;

        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!_isAlive) return;

        float dt = Time.deltaTime;

        // Smorzamento progressivo della dispersione radiale per stabilizzare il moto
        if (_dispersalVelocity.sqrMagnitude > 0.001f)
        {
            _dispersalVelocity = Vector3.Lerp(_dispersalVelocity, Vector3.zero, dispersalDamping * dt);
        }

        // Movimento combinato: moto di rotta verso la retrovia + espansione radiale divergente
        transform.position += (_streamVelocity + _dispersalVelocity) * dt;

        // Tumble 3D
        if (visualMesh != null && visualMesh != gameObject)
        {
            visualMesh.transform.Rotate(_tumbleAxis, tumbleSpeed * dt, Space.Self);
        }
        else
        {
            transform.Rotate(_tumbleAxis, tumbleSpeed * dt, Space.Self);
        }

        // Culling e riciclo quando l'asteroide supera la nave
        if (TransitAsteroidSpawner.Instance != null && TransitAsteroidSpawner.Instance.IsBeyondDespawnBoundary(transform.position))
        {
            Despawn();
        }
    }

    /// <summary>
    /// Riceve il click/tocco ed esegue l'esplosione e il rilascio dell'Iridio verso la nave.
    /// </summary>
    public void OnHit()
    {
        if (!_isAlive) return;
        _isAlive = false;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RecordAsteroidDestroyed();
        }

        if (asteroidCollider != null) asteroidCollider.enabled = false;
        if (visualMesh != null) visualMesh.SetActive(false);

        // 1. Riproduce effetto particellare ed audio d'impatto dal pool
        if (TransitAsteroidSpawner.Instance != null)
        {
            TransitAsteroidSpawner.Instance.PlayExplosionVFX(transform.position);
        }

        // 2. Calcola ricompensa energetica e genera frammenti fisici d'Iridio verso la nave
        GiveRewardAndSpawnIridiumShards();

        Despawn();
    }

    private void OnMouseDown()
    {
        OnHit();
    }

    private void GiveRewardAndSpawnIridiumShards()
    {
        // Ricompensa energetica
        BigDouble energyReward = GameManager.Instance != null 
            ? GameManager.Instance.EffectiveIncomePerSec * rewardMultiplier 
            : 15;
        if (energyReward <= 0) energyReward = 15;

        if (isGolden)
        {
            energyReward *= 5;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddEnergy(energyReward);
        }

        // I frammenti di iridio vengono prodotti solo dopo l'acquisto e il completamento del Magazzino Iridio
        if (!OrbitalStationManager.IsIridiumVaultReady()) return;

        // Iridio Base
        int baseIridium = Random.Range(3, 11);

        // Bonus Teoria (DroneManager) e Modulo Vault (StationBonuses)
        float iridiumBonus = DroneManager.Instance != null 
            ? (float)DroneManager.Instance.GetTheoryBonus(TheoryBonusType.AsteroidIridiumReward) 
            : 0f;
        float vaultMultiplier = StationBonuses.Instance != null 
            ? StationBonuses.Instance.GetVaultIridiumMultiplier() 
            : 1f;
        float globalIri = (GameManager.Instance != null && GameManager.Instance.globalIridiumYieldMultiplier > 0)
            ? GameManager.Instance.globalIridiumYieldMultiplier
            : 1f;
        int iridiumReward = Mathf.RoundToInt(baseIridium * (1f + iridiumBonus) * vaultMultiplier * globalIri);

        if (isGolden)
        {
            iridiumReward *= 2;
        }

        // Calcola il vettore velocità fisica effettivo dell'asteroide al momento dell'impatto (inerzia del moto)
        Vector3 asteroidVelocity = _streamVelocity + _dispersalVelocity;
        if (asteroidVelocity.sqrMagnitude < 0.001f)
        {
            asteroidVelocity = transform.forward * 10f;
        }

        // Distribuzione frammenti Iridio
        int shardCount = Mathf.Clamp(iridiumReward, 3, 8);
        int iridiumPerShard = Mathf.Max(1, iridiumReward / shardCount);
        int remainder = iridiumReward % shardCount;

        // Collegamento con IridiumShardPool per far convergere i frammenti verso la nave ereditando l'inerzia dell'asteroide
        if (IridiumShardPool.Instance != null)
        {
            IridiumShardPool.Instance.SpawnShards(transform.position, asteroidVelocity, shardCount, iridiumPerShard, remainder);
        }
        else if (GameManager.Instance != null)
        {
            GameManager.Instance.AddPureIridium(iridiumReward);
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowPureIridiumFeedback(iridiumReward);
            }
        }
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

