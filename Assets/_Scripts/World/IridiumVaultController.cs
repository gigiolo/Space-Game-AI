// --- File: _Scripts/World/IridiumVaultController.cs ---
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// Megastruttura o terminale orbitale di stoccaggio per l'Iridio puro.
/// Gestisce:
/// 1. Il foro di apertura circolare procedurale sulla superficie della sfera (Apertura dinamica tramite shader).
/// 2. Il nucleo centrale viola abbagliante (HDR Plasma Bloom) situato al centro della cavità interna.
/// 3. Il fascio/alone luminoso viola che fuoriesce nello spazio quando il foro è aperto.
/// 4. Fino a 2 aperture indipendenti simultanee se giungono sciami da direzioni opposte.
/// 5. Grace period per mantenere aperta la bocca finché tutti i frammenti vicini non sono entrati.
/// 6. Risucchio ed assorbimento con micro-flash nel nucleo centrale.
/// 7. VINCOLI: Nessun rimbalzo di scala (punch-scale) e nessun suono (spazio profondo silenzioso).
/// </summary>
public class IridiumVaultController : MonoBehaviour
{
    public static IridiumVaultController Instance
    {
        get
        {
            if (_instance == null)
            {
                #if UNITY_2023_1_OR_NEWER
                _instance = FindFirstObjectByType<IridiumVaultController>(FindObjectsInactive.Include);
                #else
                _instance = FindObjectOfType<IridiumVaultController>(true);
                #endif

                if (_instance == null)
                {
                    GameObject placeholder = new GameObject("IridiumVault (Placeholder)");
                    placeholder.transform.position = new Vector3(0f, 1.67f, 0f);
                    _instance = placeholder.AddComponent<IridiumVaultController>();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static IridiumVaultController _instance;

    [Header("Riferimenti Bocca Deposito (Opzionale / Legacy)")]
    [Tooltip("Punto opzionale di risucchio legacy (se nullo, usa il nucleo centrale al centro della sfera)")]
    [SerializeField] private Transform intakePoint;

    [Header("Stoccaggio & Capacità")]
    [Tooltip("Quantità attuale di Iridio stoccata nel deposito")]
    [SerializeField] private int currentStoredIridium = 0;

    [Tooltip("Capacità massima di stoccaggio dell'Iridio")]
    [SerializeField] private int maxCapacity = 1000;

    [Header("UI & Visuals Opzionali (No scale punch / No audio)")]
    [Tooltip("Testo UI TMP opzionale per mostrare la quantità stoccata")]
    [SerializeField] private TMP_Text capacityText;

    [Tooltip("Renderer della sfera esterna del deposito")]
    [SerializeField] private Renderer vaultRenderer;

    [Tooltip("Nome proprietà shader opzionale per livello riempimento (es. _FillAmount)")]
    [SerializeField] private string shaderFillProperty = "_FillAmount";

    [Header("Nucleo Centrale Iridio (HDR Plasma)")]
    [Tooltip("Transform del nucleo viola centrale interno")]
    [SerializeField] private Transform coreTransform;

    [Tooltip("Renderer del nucleo interno")]
    [SerializeField] private Renderer coreRenderer;

    [Tooltip("Rapporto di scala del nucleo rispetto al raggio della sfera esterna")]
    [Range(0.15f, 0.65f)]
    [SerializeField] private float coreScaleRatio = 0.38f;

    [Header("Parametri Apertura Circolare & Plasma")]
    [Tooltip("Ampiezza massima dell'apertura circolare in gradi (~42° = ~40% dell'emisfero)")]
    [Range(20f, 75f)]
    [SerializeField] private float maxApertureAngleDeg = 42f;

    [Tooltip("Tempo di transizione apertura completa (in secondi)")]
    [SerializeField] private float openDuration = 0.30f;

    [Tooltip("Tempo di transizione chiusura completa (in secondi)")]
    [SerializeField] private float closeDuration = 0.40f;

    [Tooltip("Finestra di grazia (in secondi): tempo di attesa dopo l'ultimo frammento prima di iniziare a chiudere")]
    [SerializeField] private float gracePeriod = 1.25f;

    [Tooltip("Distanza di rilevamento per aprire il foro in anticipo rispetto all'impatto")]
    [SerializeField] private float proximityTriggerDistance = 1.6f;

    [Header("Materiali e Shader")]
    [Tooltip("Materiale della sfera esterna con shader Aetheris/IridiumVaultSphere")]
    [SerializeField] private Material sphereMaterial;

    [Tooltip("Materiale del nucleo interno con shader Aetheris/IridiumCorePlasma")]
    [SerializeField] private Material coreMaterial;

    [Tooltip("Raggio mondiale della sfera (se 0, calcolato automaticamente dai bounds del mesh)")]
    [SerializeField] private float customSphereRadius = 0f;

    // Struttura dati per gestire l'apertura circolare
    [System.Serializable]
    public class ApertureChannel
    {
        public int id;
        public Vector3 worldDirection = Vector3.forward;
        public Vector3 localDirection = Vector3.forward;
        public float currentRadius = 0f;   // in radianti (0 = chiuso, maxApertureRad = completamente aperto)
        public float targetRadius = 0f;
        public float velocity = 0f;
        public float graceTimer = 0f;
        public bool isActive = false;
    }

    private readonly ApertureChannel[] _apertures = new ApertureChannel[2];
    private MaterialPropertyBlock _vaultMpb;
    private MaterialPropertyBlock _coreMpb;
    private float _coreFlashIntensity = 0f;
    private float _cachedSphereRadius = 0.1f;
    private Vector3 _cachedSphereCenterOS = Vector3.zero;

    // IDs delle proprietà shader
    private static readonly int SphereCenterOSProp = Shader.PropertyToID("_SphereCenterOS");
    private static readonly int Aperture1Prop = Shader.PropertyToID("_Aperture1_DirRadius");
    private static readonly int Aperture2Prop = Shader.PropertyToID("_Aperture2_DirRadius");
    private static readonly int AbsorptionFlashProp = Shader.PropertyToID("_AbsorptionFlash");

    // Evento per ascoltatori esterni quando l'Iridio viene depositato
    public event Action<int, int> OnIridiumDeposited;

    public int CurrentStoredIridium => currentStoredIridium;
    public int MaxCapacity => maxCapacity;
    public float FillRatio => maxCapacity > 0 ? Mathf.Clamp01((float)currentStoredIridium / maxCapacity) : 0f;

    public Transform IntakeTransform => intakePoint;
    public Vector3 CorePosition => coreTransform != null ? coreTransform.position : transform.position;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            if (_instance.gameObject.name.Contains("Placeholder"))
            {
                Destroy(_instance.gameObject);
                _instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }
        }
        _instance = this;

        InitializeSystem();
        UpdateVisuals();
    }

    private void Start()
    {
        InitializeSystem();

        if (OrbitalStationManager.Instance != null)
        {
            bool isBuilt = OrbitalStationManager.Instance.IsIridiumVaultBuilt();
            bool isBuilding = OrbitalStationManager.Instance.IsPieceUnderConstruction("mod_vault");
            SetVaultVisible(isBuilt || isBuilding, isBuilt);
        }
    }

    /// <summary>
    /// Restituisce la radice visiva del magazzino (il container padre se presente, altrimenti questo GameObject).
    /// </summary>
    public GameObject GetVaultVisualRoot()
    {
        if (transform.parent != null && transform.parent.name.Equals("Iridium_Container", StringComparison.OrdinalIgnoreCase))
        {
            return transform.parent.gameObject;
        }
        return gameObject;
    }

    /// <summary>
    /// Mostra o nasconde il magazzino orbitale nello spazio e gestisce la visibilità del nucleo interno
    /// (il nucleo viola rimane spento finché la costruzione del magazzino non è completata).
    /// </summary>
    public void SetVaultVisible(bool visible, bool isBuilt)
    {
        GameObject visualRoot = GetVaultVisualRoot();
        if (visualRoot != null && visualRoot.activeSelf != visible)
        {
            visualRoot.SetActive(visible);
        }

        if (visible)
        {
            if (coreTransform == null)
            {
                InitializeSystem();
            }

            if (coreTransform != null && coreTransform.gameObject.activeSelf != isBuilt)
            {
                coreTransform.gameObject.SetActive(isBuilt);
            }
        }
    }

    /// <summary>
    /// Configura il renderer della sfera esterna, il nucleo interno e i canali di apertura con fasci di luce.
    /// </summary>
    private void InitializeSystem()
    {
        if (_vaultMpb == null) _vaultMpb = new MaterialPropertyBlock();
        if (_coreMpb == null) _coreMpb = new MaterialPropertyBlock();

        EnsureRendererAndMaterials();
        CalculateSphereGeometry();
        EnsureCentralCore();
        EnsureApertureChannels();
    }

    private void EnsureRendererAndMaterials()
    {
        if (vaultRenderer == null)
        {
            vaultRenderer = GetComponent<Renderer>();
        }

        #if UNITY_EDITOR
        if (sphereMaterial == null)
            sphereMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_IridiumVaultSphere.mat");
        if (coreMaterial == null)
            coreMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_IridiumCorePlasma.mat");
        #endif

        if (vaultRenderer != null)
        {
            if (sphereMaterial != null && vaultRenderer.sharedMaterial != sphereMaterial)
            {
                vaultRenderer.sharedMaterial = sphereMaterial;
            }
            else if (vaultRenderer.sharedMaterial != null && !vaultRenderer.sharedMaterial.shader.name.Contains("IridiumVaultSphere"))
            {
                Shader customShader = Shader.Find("Aetheris/IridiumVaultSphere");
                if (customShader != null)
                {
                    Material upgradedMat = new Material(customShader);
                    upgradedMat.name = "Mat_IridiumVaultSphere_Runtime";
                    if (vaultRenderer.sharedMaterial.HasProperty("_BaseMap"))
                        upgradedMat.SetTexture("_BaseMap", vaultRenderer.sharedMaterial.GetTexture("_BaseMap"));
                    if (vaultRenderer.sharedMaterial.HasProperty("_BumpMap"))
                        upgradedMat.SetTexture("_BumpMap", vaultRenderer.sharedMaterial.GetTexture("_BumpMap"));
                    if (vaultRenderer.sharedMaterial.HasProperty("_MaskMap"))
                        upgradedMat.SetTexture("_MaskMap", vaultRenderer.sharedMaterial.GetTexture("_MaskMap"));

                    vaultRenderer.material = upgradedMat;
                }
            }
        }
    }

    private void CalculateSphereGeometry()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            _cachedSphereCenterOS = b.center;
            Vector3 ext = b.extents;
            float maxLocalExt = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
            float maxLossy = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
            _cachedSphereRadius = maxLocalExt * maxLossy;
        }
        else if (vaultRenderer != null)
        {
            Vector3 ext = vaultRenderer.bounds.extents;
            _cachedSphereRadius = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
            _cachedSphereCenterOS = Vector3.zero;
        }
        else
        {
            _cachedSphereRadius = 0.1f;
            _cachedSphereCenterOS = Vector3.zero;
        }

        if (customSphereRadius > 0.001f)
        {
            _cachedSphereRadius = customSphereRadius;
        }

        if (_cachedSphereRadius < 0.01f)
        {
            _cachedSphereRadius = 0.1f;
        }
    }

    public float GetSphereWorldRadius()
    {
        if (_cachedSphereRadius < 0.01f)
        {
            CalculateSphereGeometry();
        }
        return _cachedSphereRadius;
    }

    /// <summary>
    /// Crea o collega il nucleo centrale viola ad alta emissione HDR all'interno della cavità.
    /// </summary>
    private void EnsureCentralCore()
    {
        if (coreTransform == null)
        {
            Transform existing = transform.Find("Iridium_Core");
            if (existing != null)
            {
                coreTransform = existing;
                coreRenderer = existing.GetComponent<Renderer>();
            }
        }

        if (coreTransform == null)
        {
            GameObject coreObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coreObj.name = "Iridium_Core";
            coreObj.transform.SetParent(transform, false);
            coreObj.transform.localPosition = _cachedSphereCenterOS;

            // Rimuovi collider per non interferire con altre fisiche
            Collider col = coreObj.GetComponent<Collider>();
            if (col != null) Destroy(col);

            // Calcola diametro nucleo in base alla scala della sfera
            float localSphereRadius = _cachedSphereRadius / Mathf.Max(0.001f, transform.lossyScale.x);
            float coreDiameter = localSphereRadius * 2f * coreScaleRatio;
            coreObj.transform.localScale = Vector3.one * coreDiameter;

            // Materiale HDR plasma
            if (coreMaterial != null)
            {
                coreObj.GetComponent<Renderer>().sharedMaterial = coreMaterial;
            }
            else
            {
                Shader plasmaShader = Shader.Find("Aetheris/IridiumCorePlasma");
                if (plasmaShader != null)
                {
                    Material coreMat = new Material(plasmaShader);
                    coreMat.name = "Mat_IridiumCore_Runtime";
                    coreObj.GetComponent<Renderer>().material = coreMat;
                }
            }

            coreTransform = coreObj.transform;
            coreRenderer = coreObj.GetComponent<Renderer>();
        }

        // Assicura che il renderer usi sempre il materiale aggiornato del nucleo viola
        if (coreRenderer != null && coreMaterial != null && coreRenderer.sharedMaterial != coreMaterial)
        {
            coreRenderer.sharedMaterial = coreMaterial;
        }
    }

    /// <summary>
    /// Configura i canali di apertura e rimuove eventuali trattini/fasci legacy.
    /// </summary>
    private void EnsureApertureChannels()
    {
        RemoveLegacyBeams();

        for (int i = 0; i < 2; i++)
        {
            if (_apertures[i] == null)
            {
                _apertures[i] = new ApertureChannel
                {
                    id = i,
                    worldDirection = i == 0 ? transform.forward : -transform.forward,
                    localDirection = i == 0 ? Vector3.forward : -Vector3.forward,
                    currentRadius = 0f,
                    targetRadius = 0f,
                    velocity = 0f,
                    graceTimer = 0f,
                    isActive = false
                };
            }
        }
    }

    /// <summary>
    /// Rimuove qualsiasi oggetto beam/trattino per garantire che l'apertura circolare sia pura e pulita.
    /// </summary>
    private void RemoveLegacyBeams()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child != null && child.name.StartsWith("ApertureBeam"))
            {
                #if UNITY_EDITOR
                if (!Application.isPlaying) DestroyImmediate(child.gameObject);
                else Destroy(child.gameObject);
                #else
                Destroy(child.gameObject);
                #endif
            }
        }
    }

    /// <summary>
    /// Restituisce true se l'unico varco del deposito è attualmente aperto o in fase di apertura.
    /// </summary>
    public bool HasActiveAperture => _apertures[0] != null && (_apertures[0].isActive || _apertures[0].currentRadius > 0.005f);

    /// <summary>
    /// Restituisce la posizione esatta 3D sulla superficie della sfera del varco attualmente aperto.
    /// </summary>
    public Vector3 GetApertureSurfacePosition()
    {
        if (_apertures[0] != null && HasActiveAperture)
        {
            return CorePosition + (_apertures[0].worldDirection * GetSphereWorldRadius());
        }
        return CorePosition;
    }

    /// <summary>
    /// Restituisce la direzione normale uscente nello spazio del varco attualmente aperto.
    /// </summary>
    public Vector3 GetApertureWorldDirection()
    {
        if (_apertures[0] != null && HasActiveAperture)
        {
            return _apertures[0].worldDirection;
        }

        Vector3 corePos = CorePosition;
        Vector3 planetPos = Vector3.zero;
        if (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.planetTarget != null)
        {
            planetPos = PlanetOrbitCamera.Instance.planetTarget.position;
        }
        Vector3 outward = (corePos - planetPos).normalized;
        return outward != Vector3.zero ? outward : transform.forward;
    }

    private void Update()
    {
        float maxRad = maxApertureAngleDeg * Mathf.Deg2Rad;
        float worldRadius = GetSphereWorldRadius();

        // -------------------------------------------------------------
        // Gestione Unico Varco (Apertura Singola Fissa)
        // -------------------------------------------------------------
        ApertureChannel ch = _apertures[0];
        if (ch != null)
        {
            // Grace timer: se scade (nessun altro frammento in arrivo o entrato), avvia la chiusura
            if (ch.graceTimer > 0f)
            {
                ch.graceTimer -= Time.deltaTime;
                if (ch.graceTimer <= 0f)
                {
                    ch.targetRadius = 0f;
                }
            }

            // Animazione fluida SmoothDamp del raggio del foro
            float smoothTime = ch.targetRadius > ch.currentRadius ? openDuration : closeDuration;
            ch.currentRadius = Mathf.SmoothDamp(ch.currentRadius, ch.targetRadius, ref ch.velocity, Mathf.Max(0.05f, smoothTime));

            // Sigilla completamente e azzera la velocità quando il cerchio si chiude sotto la soglia minima
            if (ch.targetRadius <= 0.0001f && ch.currentRadius < 0.002f)
            {
                ch.currentRadius = 0f;
                ch.velocity = 0f;
                ch.isActive = false;
            }

            // Mantiene la direzione orientata solidalmente con la sfera (non si sposta sulla superficie della sfera)
            ch.worldDirection = transform.TransformDirection(ch.localDirection).normalized;
        }

        // Il secondo canale viene tenuto rigorosamente disattivato per garantire un singolo varco
        if (_apertures[1] != null)
        {
            _apertures[1].currentRadius = 0f;
            _apertures[1].targetRadius = 0f;
            _apertures[1].isActive = false;
        }

        // Applica i parametri del varco allo shader della sfera esterna
        if (vaultRenderer != null && _vaultMpb != null)
        {
            vaultRenderer.GetPropertyBlock(_vaultMpb);
            _vaultMpb.SetVector(SphereCenterOSProp, _cachedSphereCenterOS);

            if (ch != null)
            {
                Vector4 ap1Vec = new Vector4(ch.localDirection.x, ch.localDirection.y, ch.localDirection.z, ch.currentRadius);
                _vaultMpb.SetVector(Aperture1Prop, ap1Vec);
            }

            // Secondo varco a zero
            _vaultMpb.SetVector(Aperture2Prop, Vector4.zero);

            vaultRenderer.SetPropertyBlock(_vaultMpb);
        }

        // Dissolvenza del micro-flash sul nucleo dopo l'assorbimento di un frammento
        if (_coreFlashIntensity > 0.001f)
        {
            _coreFlashIntensity = Mathf.MoveTowards(_coreFlashIntensity, 0f, Time.deltaTime * 6f);
            if (coreRenderer != null && _coreMpb != null)
            {
                coreRenderer.GetPropertyBlock(_coreMpb);
                _coreMpb.SetFloat(AbsorptionFlashProp, _coreFlashIntensity);
                coreRenderer.SetPropertyBlock(_coreMpb);
            }
        }
    }

    /// <summary>
    /// Chiamato da un frammento in volo quando si trova in avvicinamento:
    /// - Se il varco è chiuso: si apre UN SOLO varco orientato verso il primo frammento in arrivo.
    ///   La direzione del varco viene fissata stabilmente e NON si sposta più.
    /// - Se il varco è già aperto: NON si apre un secondo varco; viene rinnovato il grace timer e
    ///   viene restituita la posizione del varco già esistente affinché tutti i frammenti successivi convergano lì.
    /// </summary>
    public Vector3 NotifyShardApproaching(IridiumShard shard, Vector3 shardPos)
    {
        Vector3 corePos = CorePosition;
        float maxRad = maxApertureAngleDeg * Mathf.Deg2Rad;
        ApertureChannel ch = _apertures[0];

        if (ch == null)
        {
            return corePos;
        }

        if (HasActiveAperture)
        {
            // Il varco è già aperto: rimane fisso dov'è stato creato.
            // Rinnova il grace timer per consentire l'ingresso di tutti i frammenti successivi.
            ch.graceTimer = gracePeriod;
            ch.targetRadius = maxRad;
            return corePos + (ch.worldDirection * GetSphereWorldRadius());
        }

        // Il varco era chiuso: questo è il primo frammento.
        // Fissiamo in modo permanente per questa apertura la direzione solidale alla sfera.
        Vector3 toShard = shardPos - corePos;
        Vector3 approachDir = toShard.sqrMagnitude > 0.0001f ? toShard.normalized : transform.forward;

        ch.localDirection = transform.InverseTransformDirection(approachDir).normalized;
        ch.worldDirection = transform.TransformDirection(ch.localDirection).normalized;
        ch.targetRadius = maxRad;
        ch.graceTimer = gracePeriod;
        ch.isActive = true;

        return corePos + (ch.worldDirection * GetSphereWorldRadius());
    }

    /// <summary>
    /// Notifica che un frammento ha varcato il foro esterno ed è entrato nel nucleo.
    /// Rinnova il grace timer per mantenere aperta la porta per i compagni successivi.
    /// </summary>
    public void NotifyShardEntered(IridiumShard shard, Vector3 entryPoint)
    {
        ApertureChannel ch = _apertures[0];
        if (ch != null && (ch.isActive || ch.currentRadius > 0.005f))
        {
            ch.graceTimer = gracePeriod;
            ch.targetRadius = maxApertureAngleDeg * Mathf.Deg2Rad;
        }
    }

    /// <summary>
    /// Attiva un micro-lampo ad alta intensità nel nucleo centrale viola quando il frammento si dissolve.
    /// </summary>
    public void TriggerCoreAbsorptionFlash()
    {
        _coreFlashIntensity = 1.0f;
        if (coreRenderer != null && _coreMpb != null)
        {
            coreRenderer.GetPropertyBlock(_coreMpb);
            _coreMpb.SetFloat(AbsorptionFlashProp, _coreFlashIntensity);
            coreRenderer.SetPropertyBlock(_coreMpb);
        }
    }

    /// <summary>
    /// Restituisce la posizione globale del punto d'ingresso dei frammenti:
    /// - Se il varco è aperto, restituisce esattamente la posizione del varco sulla superficie.
    /// - Altrimenti restituisce il punto di intake/nucleo.
    /// </summary>
    public Vector3 GetIntakePosition()
    {
        if (HasActiveAperture)
        {
            return GetApertureSurfacePosition();
        }
        if (intakePoint != null && intakePoint != transform)
        {
            return intakePoint.position;
        }
        return CorePosition;
    }

    /// <summary>
    /// Restituisce la direzione frontale o radiale verso lo spazio della bocca del deposito:
    /// - Se il varco è aperto, restituisce la normale uscente del varco.
    /// - Altrimenti restituisce la direzione radiale uscente dal centro del pianeta.
    /// </summary>
    public Vector3 GetIntakeForward()
    {
        if (HasActiveAperture)
        {
            return GetApertureWorldDirection();
        }
        if (intakePoint != null && intakePoint != transform)
        {
            return intakePoint.forward;
        }

        Vector3 intakePos = CorePosition;
        Vector3 planetPos = Vector3.zero;
        if (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.planetTarget != null)
        {
            planetPos = PlanetOrbitCamera.Instance.planetTarget.position;
        }

        Vector3 radialOutward = (intakePos - planetPos).normalized;
        return radialOutward != Vector3.zero ? radialOutward : transform.forward;
    }

    /// <summary>
    /// Riceve un frammento d'iridio nel deposito:
    /// - Incrementa lo stoccaggio locale (senza superare maxCapacity).
    /// - Trasferisce la risorsa al bilancio permanente tramite GameManager.Instance.AddPureIridium(amount).
    /// - Aggiorna testi o proprietà shader connesse.
    /// - VINCOLO: Nessun rimbalzo di scala (punch-scale) e nessun suono metallico/click.
    /// </summary>
    public void Deposit(int amount)
    {
        Deposit(amount, true);
    }

    /// <summary>
    /// Deposita iridio con opzione per silenziare il feedback a schermo (utile per flussi continui di frammenti).
    /// </summary>
    public void Deposit(int amount, bool showFeedback)
    {
        if (amount <= 0) return;

        currentStoredIridium = Mathf.Min(maxCapacity, currentStoredIridium + amount);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddPureIridium(amount);
        }

        UpdateVisuals();

        if (showFeedback && UIManager.Instance != null)
        {
            UIManager.Instance.ShowPureIridiumFeedback(amount);
        }

        OnIridiumDeposited?.Invoke(currentStoredIridium, maxCapacity);
    }

    /// <summary>
    /// Aggiorna il testo a video o il parametro shader del serbatoio se collegati.
    /// </summary>
    public void UpdateVisuals()
    {
        if (capacityText != null)
        {
            capacityText.text = $"{currentStoredIridium} / {maxCapacity}";
        }

        if (vaultRenderer != null && !string.IsNullOrEmpty(shaderFillProperty))
        {
            if (vaultRenderer.material.HasProperty(shaderFillProperty))
            {
                vaultRenderer.material.SetFloat(shaderFillProperty, FillRatio);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.85f, 0.2f, 1f, 0.85f);
        Vector3 core = CorePosition;
        float r = GetSphereWorldRadius();
        Gizmos.DrawWireSphere(core, r);

        Gizmos.color = new Color(0.2f, 1f, 0.6f, 0.35f);
        Gizmos.DrawWireSphere(core, proximityTriggerDistance);

        if (Application.isPlaying)
        {
            for (int i = 0; i < 2; i++)
            {
                if (_apertures[i] != null && _apertures[i].currentRadius > 0.001f)
                {
                    Gizmos.color = i == 0 ? Color.cyan : Color.magenta;
                    Vector3 apCenter = core + (_apertures[i].worldDirection * r);
                    Gizmos.DrawSphere(apCenter, r * 0.25f);
                    Gizmos.DrawRay(apCenter, _apertures[i].worldDirection * (r * 2f));
                }
            }
        }
    }
}
