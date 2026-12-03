// --- File: _Scripts/VFX/IridiumShardPool.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestore Object Pool ad alta efficienza per i frammenti d'Iridio.
/// Evita allocazioni GC a runtime e gestisce la sequenza di lancio ed accredito.
/// Garantisce la normalizzazione della gerarchia (root con scala unitaria) per prevenire
/// discrepanze visive tra Unity Editor e build Mobile.
/// </summary>
public class IridiumShardPool : MonoBehaviour
{
    public static IridiumShardPool Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<IridiumShardPool>();
                #if !UNITY_2023_1_OR_NEWER
                if (_instance == null) _instance = FindObjectOfType<IridiumShardPool>();
                #endif
                if (_instance == null)
                {
                    GameObject poolGo = new GameObject("IridiumShardPool");
                    _instance = poolGo.AddComponent<IridiumShardPool>();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static IridiumShardPool _instance;

    [Header("Configurazione Pool")]
    [Tooltip("Prefab del frammento d'iridio (se vuoto, caricato da Resources/IridiumShard_Prefab)")]
    [SerializeField] private IridiumShard shardPrefab;

    [Tooltip("Numero iniziale di frammenti pre-allocati all'avvio")]
    [SerializeField] private int initialPoolSize = 25;

    [Tooltip("Transform contenitore dei frammenti istanziati (forzato alla root con scala unitaria)")]
    [SerializeField] private Transform poolParent;

    [Header("Emissione & Inerzia dell'Asteroide")]
    [Tooltip("Se abilitato, i frammenti ereditano la velocità e l'inerzia del moto dell'asteroide d'origine con dispersione conica coerente anziché casuale.")]
    [SerializeField] private bool inheritAsteroidVelocity = true;

    [Tooltip("Angolo di semi-apertura del cono di dispersione dei frammenti attorno alla direzione dell'asteroide (in gradi)")]
    [Range(5f, 45f)]
    [SerializeField] private float coneSpreadAngle = 22f;

    [Tooltip("Variazione casuale della velocità tra i frammenti (+/- %) per scaglionare la nube di detriti")]
    [Range(0f, 0.4f)]
    [SerializeField] private float speedVariance = 0.15f;

    [Header("Configurazione Esplosione 360° (Legacy)")]
    [Tooltip("Disabilitato a favore dell'inerzia del moto. Se abilitato forza l'espulsione a raggiera su piano telecamera.")]
    [SerializeField] private bool explodeRadial360 = false;

    [Header("Aspetto Frammenti Procedurali di Fallback")]
    [Tooltip("Larghezza iniziale della scia luminosa")]
    [SerializeField] private float trailStartWidth = 0.035f;

    [Tooltip("Larghezza finale della scia luminosa")]
    [SerializeField] private float trailEndWidth = 0.002f;

    [Tooltip("Durata di persistenza della scia luminosa nello spazio")]
    [SerializeField] private float trailTime = 0.85f;

    private readonly List<IridiumShard> _pool = new List<IridiumShard>();

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        if (Application.isPlaying)
        {
            DontDestroyOnLoad(gameObject);
        }

        // Assicura che poolParent sia sempre nella root con scala unitaria
        EnsureNormalizedPoolParent();

        // Caricamento Prefab: funziona sia nell'Editor che nelle BUILD su dispositivo mobile!
        EnsurePrefabLoaded();

        InitializePool();
    }

    private void OnValidate()
    {
        EnsurePrefabLoaded();
    }

    private void EnsurePrefabLoaded()
    {
        if (shardPrefab == null)
        {
            // 1. Cerca nella cartella Resources (inclusa nei file compilati dell'APK)
            shardPrefab = Resources.Load<IridiumShard>("IridiumShard_Prefab");

            if (shardPrefab == null)
            {
                GameObject go = Resources.Load<GameObject>("IridiumShard_Prefab");
                if (go != null) shardPrefab = go.GetComponent<IridiumShard>();
            }

            #if UNITY_EDITOR
            // 2. Fallback per l'Editor se il file si trova in altre cartelle
            if (shardPrefab == null)
            {
                shardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<IridiumShard>("Assets/Resources/IridiumShard_Prefab.prefab");
                if (shardPrefab == null)
                {
                    shardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<IridiumShard>("Assets/Prefabs_UI/IridiumShard_Prefab.prefab");
                }
            }
            #endif
        }
    }

    /// <summary>
    /// Configura il contenitore poolParent posizionandolo alla root della scena
    /// con coordinate azzerate e scala Vector3.one per prevenire distorsioni di scala su mobile.
    /// </summary>
    private void EnsureNormalizedPoolParent()
    {
        if (poolParent == null)
        {
            GameObject container = new GameObject("IridiumShardPool_Container");
            poolParent = container.transform;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(container);
            }
        }

        // Posiziona sempre alla root della scena, svincolandolo da parent con scala alterata
        poolParent.SetParent(null);
        poolParent.position = Vector3.zero;
        poolParent.rotation = Quaternion.identity;
        poolParent.localScale = Vector3.one;
    }

    private void InitializePool()
    {
        for (int i = 0; i < initialPoolSize; i++)
        {
            CreateNewShard();
        }
    }

    private IridiumShard CreateNewShard()
    {
        // Ricontrolla che poolParent sia valido e normalizzato
        if (poolParent == null || poolParent.parent != null || poolParent.localScale != Vector3.one)
        {
            EnsureNormalizedPoolParent();
        }

        EnsurePrefabLoaded();

        IridiumShard shard = null;

        if (shardPrefab != null)
        {
            shard = Instantiate(shardPrefab, poolParent);
        }
        else
        {
            // Fallback procedurale di sicurezza con le dimensioni minuscole corrette
            shard = CreateProceduralShard();
            if (shard != null && poolParent != null)
            {
                shard.transform.SetParent(poolParent);
            }
        }

        if (shard != null)
        {
            // Forza la scala unitaria di partenza; la scala effettiva verrà imposta da baseLocalScale all'atto di Launch()
            shard.transform.localScale = Vector3.one;
            shard.gameObject.SetActive(false);
            _pool.Add(shard);
        }

        return shard;
    }

    public IridiumShard GetAvailableShard()
    {
        for (int i = 0; i < _pool.Count; i++)
        {
            if (_pool[i] != null && !_pool[i].gameObject.activeInHierarchy)
            {
                return _pool[i];
            }
        }

        // Se tutti i frammenti sono occupati, espande dinamicamente la pool
        return CreateNewShard();
    }

    /// <summary>
    /// Genera frammenti d'Iridio che ereditano la velocità e l'inerzia del moto dell'asteroide originario,
    /// con una dispersione conica coerente anziché casuale.
    /// </summary>
    /// <param name="origin">Punto di impatto dell'asteroide</param>
    /// <param name="initialVelocity">Vettore velocità fisica dell'asteroide (direzione + magnitudo)</param>
    /// <param name="count">Numero di frammenti da generare</param>
    /// <param name="iridiumPerShard">Valore base per frammento</param>
    /// <param name="remainder">Eventuale resto distribuito sui primi frammenti</param>
    public void SpawnShards(Vector3 origin, Vector3 initialVelocity, int count, int iridiumPerShard, int remainder = 0)
    {
        Vector3 targetPos = IridiumVaultController.Instance != null
            ? IridiumVaultController.Instance.GetIntakePosition()
            : Vector3.zero;

        float asteroidSpeed = initialVelocity.magnitude;
        if (asteroidSpeed <= 0.001f)
        {
            initialVelocity = Vector3.forward * 10f;
            asteroidSpeed = 10f;
        }
        else if (asteroidSpeed <= 1.05f)
        {
            // Se è stato fornito un vettore puramente unitario/normalizzato, imposta la velocità tipica di crociera
            asteroidSpeed = 10f;
        }

        Camera cam = Camera.main;
        Vector3 camForward = cam != null ? cam.transform.forward : Vector3.forward;
        Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
        Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;

        // Proiezione della velocità dell'asteroide nel sistema di riferimento visivo della telecamera
        float dotRight = Vector3.Dot(initialVelocity, camRight);
        float dotUp = Vector3.Dot(initialVelocity, camUp);
        float dotForward = Vector3.Dot(initialVelocity, camForward);

        // Movimento visibile sul piano dello schermo (2D viewport motion)
        Vector3 screenVel = (camRight * dotRight) + (camUp * dotUp);
        if (screenVel.sqrMagnitude < 0.1f)
        {
            // Se l'asteroide viaggiava quasi perpendicolare allo schermo, aggiunge una morbida deriva visiva
            screenVel = (camRight * 0.45f - camUp * 0.55f) * Mathf.Max(5f, asteroidSpeed);
        }

        // Profondità sicura: se la velocità punta verso la telecamera (dotForward < 0),
        // la smorziamo drasticamente affinché i frammenti NON vengano scagliati dietro la telecamera o nel piano di clipping
        float safeDepth = Mathf.Max(dotForward * 0.08f, -0.15f);
        Vector3 forwardAxis = (screenVel.normalized + (camForward * safeDepth)).normalized;

        // Assi ortogonali nel piano di vista per la dispersione a ventaglio
        Vector3 rightAxis = camRight;
        Vector3 upAxis = camUp;

        float angleStep = 360f / Mathf.Max(1, count);
        float baseAngleOffset = Random.Range(0f, 360f);

        for (int i = 0; i < count; i++)
        {
            IridiumShard shard = GetAvailableShard();
            if (shard == null) continue;

            int depositAmount = iridiumPerShard + (i < remainder ? 1 : 0);

            Vector3 shardVelocity;
            if (inheritAsteroidVelocity)
            {
                // Dispersione controllata a cono armonico: i frammenti mantengono la traiettoria visibile dell'asteroide
                // con una lieve apertura radiale per formare un cluster di detriti elegante
                float angle = (baseAngleOffset + (i * angleStep) + Random.Range(-angleStep * 0.15f, angleStep * 0.15f)) * Mathf.Deg2Rad;
                Vector3 lateralDir = (rightAxis * Mathf.Cos(angle) + upAxis * Mathf.Sin(angle));

                float spreadFactor = Mathf.Tan(coneSpreadAngle * Mathf.Deg2Rad);
                Vector3 shardDir = (forwardAxis + lateralDir * spreadFactor).normalized;

                // Modulazione della velocità con leggera variazione per frammento (conservazione dell'inerzia)
                float shardSpeed = asteroidSpeed * (1f + Random.Range(-speedVariance, speedVariance));
                shardVelocity = shardDir * shardSpeed;
            }
            else if (explodeRadial360)
            {
                // Fallback legacy: dispersione a 360 gradi su piano telecamera
                float angle = (baseAngleOffset + (i * angleStep)) * Mathf.Deg2Rad;
                Vector3 planarDir = (camRight * Mathf.Cos(angle) + camUp * Mathf.Sin(angle));
                shardVelocity = (planarDir + camForward * Random.Range(-0.35f, 0.35f)).normalized * asteroidSpeed;
            }
            else
            {
                shardVelocity = initialVelocity;
            }

            shard.Launch(origin, targetPos, shardVelocity, () =>
            {
                if (IridiumVaultController.Instance != null)
                {
                    IridiumVaultController.Instance.Deposit(depositAmount);
                }
                else
                {
                    if (GameManager.Instance != null)
                    {
                        GameManager.Instance.AddPureIridium(depositAmount);
                    }
                    if (UIManager.Instance != null)
                    {
                        UIManager.Instance.ShowPureIridiumFeedback(depositAmount);
                    }
                }
            });
        }
    }

    /// <summary>
    /// Overload compatibile che non specifica la direzione iniziale (usa Vector3.forward).
    /// </summary>
    public void SpawnShards(Vector3 origin, int count, int iridiumPerShard, int remainder = 0)
    {
        SpawnShards(origin, Vector3.forward, count, iridiumPerShard, remainder);
    }

    /// <summary>
    /// Crea un frammento procedurale di emergenza con TrailRenderer e mesh proporzionata.
    /// </summary>
    private IridiumShard CreateProceduralShard()
    {
        GameObject shardGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shardGO.name = "IridiumShard_Procedural";
        shardGO.transform.localScale = new Vector3(0.009f, 0.009f, 0.009f);

        // Rimuove collider: nessun calcolo fisico pesante
        Collider col = shardGO.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);
        }

        // Materiale luminescente Iridio (carica l'asset se disponibile, altrimenti crea un materiale Unlit additivo)
        Material mat = Resources.Load<Material>("Mat_IridiumShard");
        #if UNITY_EDITOR
        if (mat == null)
        {
            mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_IridiumShard.mat");
        }
        #endif
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Standard");

            mat = new Material(shader);
            mat.SetColor("_BaseColor", new Color(0.98f, 0.25f, 1f, 1f));
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(2.5f, 0.8f, 3.0f, 1f));
            }
        }

        Renderer rend = shardGO.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = mat;
        }

        // Scia luminosa disabilitata
        TrailRenderer trail = shardGO.AddComponent<TrailRenderer>();
        trail.enabled = false;
        trail.emitting = false;
        trail.time = trailTime;
        trail.widthMultiplier = 1f;
        trail.startWidth = trailStartWidth;
        trail.endWidth = trailEndWidth;
        trail.material = mat;
        trail.minVertexDistance = 0.002f;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 1f, 1f), 0f),                         // Diamante incandescente
                new GradientColorKey(new Color(0.98f, 0.25f, 1f), 0.35f),                 // Magenta Iridio
                new GradientColorKey(new Color(0.6f, 0.15f, 0.95f), 0.75f),              // Viola cosmico
                new GradientColorKey(new Color(0.2f, 0.8f, 1f), 1f)                      // Ciano stellare
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.4f),
                new GradientAlphaKey(0.4f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        trail.colorGradient = gradient;

        IridiumShard shard = shardGO.AddComponent<IridiumShard>();
        return shard;
    }
}
