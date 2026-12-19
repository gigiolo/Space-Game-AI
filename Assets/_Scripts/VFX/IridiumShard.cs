// --- File: _Scripts/VFX/IridiumShard.cs ---
using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Gestisce la traiettoria fisica e visiva del singolo frammento luminoso d'Iridio nello spazio profondo:
/// 1. Eredita la direzione d'inerzia dell'asteroide all'impatto con una morbida dispersione conica.
/// 2. Prosegue fluidamente senza mai fermarsi o decelerare a zero (assenza d'attrito nello spazio).
/// 3. Esegue una "Fionda Gravitazionale" (Idea 1) per aggirare il pianeta ed evitare qualsiasi compenetrazione.
/// 4. Esegue un approccio frontale alla bocca del deposito per non attraversare la struttura della stazione spaziale.
/// 5. Normalizzazione assoluta della scala e delle dimensioni per prevenire discrepanze su build mobile.
/// </summary>
public class IridiumShard : MonoBehaviour
{
    [Header("Dimensioni Assolute (Normalizzazione Mobile)")]
    [Tooltip("Scala locale assoluta forzata all'attivazione del frammento")]
    [SerializeField] private Vector3 baseLocalScale = new Vector3(0.009f, 0.009f, 0.009f);

    [Header("Scia Luminosa (Trail)")]
    [Tooltip("Se abilitato, genera una scia luminosa al passaggio del frammento (disabilitato su specifica utente)")]
    [SerializeField] private bool enableTrail = false;

    [Header("Effetti Visivi & Scintillio (Detriti Cosmici & Luccichio)")]
    [Tooltip("Intervallo medio (in secondi) tra un luccichio e il successivo")]
    [SerializeField] private float glintInterval = 2.8f;

    [Tooltip("Durata del singolo luccichio/scintillio (in secondi)")]
    [SerializeField] private float glintDuration = 0.32f;

    [Tooltip("Picco di emissione durante il luccichio (fioritura Bloom)")]
    [SerializeField] private float glintPeakEmission = 3.6f;

    [Tooltip("Emissione minima di base mentre il frammento viaggia (alone luminescente sempre visibile)")]
    [SerializeField] private float baseEmission = 1.8f;

    [Tooltip("Velocità di rollio delle sfaccettature lungo la traiettoria (zero-g tumble lento)")]
    [SerializeField] private float tumbleSpeed = 55f;

    [Tooltip("Colore incandescente del nucleo")]
    [SerializeField] private Color coreColor = new Color(0.96f, 0.55f, 1.0f, 1.0f);

    [Tooltip("Colore dell'alone iridio")]
    [SerializeField] private Color auraColor = new Color(0.88f, 0.22f, 0.98f, 1.0f);

    [Header("Inerzia del Moto & Espulsione")]
    [Tooltip("Se abilitato, il frammento eredita la velocità e l'inerzia del moto dell'asteroide d'origine")]
    [SerializeField] private bool inheritAsteroidVelocity = true;

    [Tooltip("Fattore temporale d'inerzia: determina la distanza percorsa per inerzia in proporzione alla velocità dell'asteroide (distanza P1 = velocità * inertiaTime)")]
    [SerializeField] private float inertiaTime = 0.22f;

    [Tooltip("Distanza di inerzia massima consentita per evitare che P1 superi la scena")]
    [SerializeField] private float maxInertiaDistance = 4.0f;

    [Tooltip("Espulsione a 360° legacy (disabilitato a favore dell'inerzia)")]
    [SerializeField] private bool explodeRadial360 = false;

    [Header("Riferimenti Grafici")]
    [Tooltip("Scia luminosa associata al frammento d'Iridio")]
    [SerializeField] private TrailRenderer trail;

    [Tooltip("ParticleSystem opzionale associato al frammento")]
    [SerializeField] private ParticleSystem shardParticleSystem;

    [Header("Parametri Movimento nello Spazio")]
    [Tooltip("Durata base del volo del frammento (movimento scenico verso il deposito)")]
    [SerializeField] private float flightDuration = 27.5f;

    [Tooltip("Variazione casuale della durata per scaglionare l'arrivo dei frammenti al deposito")]
    [SerializeField] private float durationVariance = 2.0f;

    [Tooltip("Ampiezza della dispersione conica iniziale")]
    [Range(0f, 1f)]
    [SerializeField] private float coneSpread = 0.25f;

    [Header("Curvatura Traiettoria (Raggio Traente)")]
    [Tooltip("Fattore di curvatura progressiva verso il punto di raccolta (0.1 = dritto, 0.8 = curva dolce e ampia)")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float curveFactor = 0.65f;

    [Header("Fionda Gravitazionale & Evitamento Ostacoli (Idea 1)")]
    [Tooltip("Centro del pianeta (se Vector3.zero, aggancia in automatico il target della camera orbitale o l'origine)")]
    [SerializeField] private Vector3 planetCenter = Vector3.zero;

    [Tooltip("Raggio della sfera di sicurezza del pianeta (superficie + atmosfera): se la rotta lo attraversa, si attiva la fionda gravitazionale")]
    [SerializeField] private float planetAvoidanceRadius = 1.15f;

    [Tooltip("Margine aggiuntivo esterno all'orbita del pianeta lungo cui incurvare la traiettoria di bypass")]
    [SerializeField] private float slingshotMargin = 0.25f;

    [Tooltip("Distanza di allineamento frontale alla bocca del deposito (evita di impattare la stazione spaziale da sotto/dietro)")]
    [SerializeField] private float stationApproachOffset = 0.25f;

    private static readonly int CoreColorProp = Shader.PropertyToID("_CoreColor");
    private static readonly int GlowColorProp = Shader.PropertyToID("_GlowColor");
    private static readonly int IntensityProp = Shader.PropertyToID("_Intensity");
    private static readonly int SparkleIntProp = Shader.PropertyToID("_SparkleIntensity");
    private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorProp = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

    private Coroutine _flyCoroutine;
    private MaterialPropertyBlock _mpb;
    private Renderer _meshRenderer;
    private float _shardSeed;
    private float _rollAngle;
    private static Camera _cachedMainCamera;
    private float _customFlightDuration = -1f;
    private int _assignedVaultChannel = -1;

    private void Awake()
    {
        EnsureComponents();
        if (baseLocalScale == Vector3.one && transform.localScale != Vector3.one)
        {
            baseLocalScale = transform.localScale;
        }
    }

    private void OnValidate()
    {
        // Se l'utente modifica la scala nel componente Transform dell'Inspector, sincronizzala automaticamente con baseLocalScale
        if (transform.localScale != Vector3.one && transform.localScale != baseLocalScale)
        {
            baseLocalScale = transform.localScale;
        }
    }

    private void EnsureComponents()
    {
        if (trail == null)
        {
            trail = GetComponentInChildren<TrailRenderer>(true);
        }

        if (shardParticleSystem == null)
        {
            shardParticleSystem = GetComponentInChildren<ParticleSystem>(true);
        }

        if (_meshRenderer == null)
        {
            _meshRenderer = GetComponent<MeshRenderer>();
        }

        if (_mpb == null)
        {
            _mpb = new MaterialPropertyBlock();
        }

        if (_meshRenderer != null && _meshRenderer.sharedMaterial != null)
        {
            _meshRenderer.sharedMaterial.EnableKeyword("_EMISSION");
        }

        if (shardParticleSystem == null && Application.isPlaying && enableTrail)
        {
            shardParticleSystem = CreateSparkleEmitter();
        }
    }

    /// <summary>
    /// Genera a runtime un emettitore particellare leggero per le micro-scintille (stardust glitter) se assente nel prefab.
    /// </summary>
    private ParticleSystem CreateSparkleEmitter()
    {
        GameObject emitterGO = new GameObject("SparkleEmitter");
        emitterGO.transform.SetParent(transform, false);
        emitterGO.transform.localPosition = Vector3.zero;
        emitterGO.transform.localRotation = Quaternion.identity;
        emitterGO.transform.localScale = Vector3.one;

        ParticleSystem ps = emitterGO.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.04f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
        main.maxParticles = 30;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.rateOverTime = 0f; // Nessuna scia particellare continua lungo il percorso

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.005f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 1f, 1f), 0f),
                new GradientColorKey(new Color(0.98f, 0.25f, 1f), 0.45f),
                new GradientColorKey(new Color(0.2f, 0.8f, 1f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        col.color = grad;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 0.2f);
        sizeCurve.AddKey(0.25f, 1.0f);
        sizeCurve.AddKey(1f, 0f);
        sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var rol = ps.rotationOverLifetime;
        rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-180f * Mathf.Deg2Rad, 180f * Mathf.Deg2Rad);

        ParticleSystemRenderer psRend = emitterGO.GetComponent<ParticleSystemRenderer>();
        if (psRend != null)
        {
            Material sparkleMat = null;
            #if UNITY_EDITOR
            sparkleMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_IridiumSparkle.mat");
            #endif
            if (sparkleMat == null && _meshRenderer != null)
            {
                sparkleMat = _meshRenderer.sharedMaterial;
            }
            if (sparkleMat != null)
            {
                psRend.sharedMaterial = sparkleMat;
            }
        }

        return ps;
    }

    /// <summary>
    /// Avvia il volo diretto e lento dal ventre di una nave cargo verso il deposito (senza traiettorie a S o fionde).
    /// </summary>
    public void LaunchDirectDrop(Vector3 spawnPos, Vector3 targetPos, Vector3 downwardDir, float duration, float emitSpreadRadius, Action onReachedTarget)
    {
        PrepareForLaunch(spawnPos);
        _flyCoroutine = StartCoroutine(DirectDropSequence(spawnPos, targetPos, downwardDir, duration, emitSpreadRadius, onReachedTarget));
    }

    /// <summary>
    /// Avvia il volo del frammento con durata personalizzata (utile per scarico cargo o percorsi ravvicinati).
    /// </summary>
    public void Launch(Vector3 spawnPos, Vector3 targetPos, Vector3 initialVelocity, float customFlightDuration, Action onReachedTarget)
    {
        _customFlightDuration = customFlightDuration;
        Launch(spawnPos, targetPos, initialVelocity, onReachedTarget);
    }

    /// <summary>
    /// Avvia il volo del frammento ereditando la velocità e l'inerzia del moto dell'asteroide.
    /// Forza le dimensioni assolute e normalizza TrailRenderer e ParticleSystem per build mobile.
    /// </summary>
    public void Launch(Vector3 spawnPos, Vector3 targetPos, Vector3 initialVelocity, Action onReachedTarget)
    {
        PrepareForLaunch(spawnPos);
        _flyCoroutine = StartCoroutine(FlySequence(spawnPos, targetPos, initialVelocity, onReachedTarget));
    }

    private void PrepareForLaunch(Vector3 spawnPos)
    {
        if (_flyCoroutine != null)
        {
            StopCoroutine(_flyCoroutine);
            _flyCoroutine = null;
        }

        // Assicura l'acquisizione dei componenti anche se Awake non è ancora stato eseguito
        EnsureComponents();

        transform.position = spawnPos;

        // Inizializza seed e roll per sfalsare scintillio e rotazioni tra frammenti
        _shardSeed = UnityEngine.Random.Range(0f, 1000f);
        _rollAngle = UnityEngine.Random.Range(0f, 360f);

        // Fail-safe per evitare valori nulli o non inizializzati (scala ridotta dell'80%)
        if (baseLocalScale.x < 0.001f || baseLocalScale.y < 0.001f || baseLocalScale.z < 0.001f)
        {
            baseLocalScale = new Vector3(0.009f, 0.009f, 0.009f);
        }

        // 1. Forza esplicitamente la scala locale assoluta prima dell'attivazione
        transform.localScale = baseLocalScale;

        // Inizializza immediatamente il MaterialPropertyBlock con il bagliore iniziale di nascita all'esplosione
        if (_meshRenderer != null)
        {
            _meshRenderer.GetPropertyBlock(_mpb);
            Color initialColor = Color.Lerp(auraColor * 0.85f, coreColor, 0.85f);
            _mpb.SetColor(BaseColorProp, initialColor);
            _mpb.SetColor(ColorProp, initialColor);
            _mpb.SetColor(EmissionColorProp, initialColor * glintPeakEmission);
            _meshRenderer.SetPropertyBlock(_mpb);
        }

        // 2. Rimozione completa della scia (TrailRenderer disabilitato)
        if (trail != null)
        {
            trail.Clear();
            trail.emitting = false;
            trail.enabled = false;
        }

        // Attiva l'oggetto
        gameObject.SetActive(true);

        // 3. Normalizzazione del ParticleSystem (nessuna scia particellare)
        if (shardParticleSystem != null)
        {
            shardParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    /// <summary>
    /// Overload compatibile senza specificare la velocità iniziale.
    /// </summary>
    public void Launch(Vector3 spawnPos, Vector3 targetPos, Action onReachedTarget)
    {
        Launch(spawnPos, targetPos, Vector3.forward * 10f, onReachedTarget);
    }

    private Vector3 GetEffectivePlanetCenter()
    {
        if (planetCenter != Vector3.zero) return planetCenter;

        if (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.planetTarget != null)
        {
            return PlanetOrbitCamera.Instance.planetTarget.position;
        }

        return Vector3.zero;
    }

    /// <summary>
    /// Calcola il punto di controllo P2 per la fionda gravitazionale:
    /// Se il segmento P1 -> P3 interseca il volume del pianeta, sposta P2 verso l'esterno dell'orbita.
    /// Inoltre allinea l'arrivo frontalmente all'intake point per evitare compenetrazioni con la stazione spaziale.
    /// </summary>
    private Vector3 CalculateSlingshotControlPoint(Vector3 p1, Vector3 p3, Vector3 intakeForward, Vector3 planetPos)
    {
        // 1. Allineamento frontale con la bocca del deposito per non colpire la fusoliera della stazione
        Vector3 approachPoint = p3 + (intakeForward * stationApproachOffset);

        // 2. Controllo intersezione del segmento con la sfera di sicurezza del pianeta
        Vector3 segment = approachPoint - p1;
        float segSqr = segment.sqrMagnitude;
        float tClosest = segSqr > 0.0001f ? Mathf.Clamp01(Vector3.Dot(planetPos - p1, segment) / segSqr) : 0.5f;
        Vector3 closestPoint = p1 + (segment * tClosest);
        float distToPlanet = Vector3.Distance(closestPoint, planetPos);

        // 3. Se la rotta diretta collide con il pianeta, spingiamo P2 verso la fionda gravitazionale
        if (distToPlanet < planetAvoidanceRadius)
        {
            Vector3 outwardDir = closestPoint - planetPos;

            // Se la traiettoria passa esattamente per il centro
            if (outwardDir.sqrMagnitude < 0.001f)
            {
                outwardDir = Vector3.Cross(segment, Vector3.up);
                if (outwardDir.sqrMagnitude < 0.001f)
                {
                    outwardDir = Vector3.Cross(segment, Vector3.forward);
                }
            }
            outwardDir.Normalize();

            // Calcolo del waypoint orbitale esterno
            float safeOrbitDistance = planetAvoidanceRadius + slingshotMargin;
            Vector3 slingshotPoint = planetPos + (outwardDir * safeOrbitDistance);

            // Integrazione morbida tra aggiramento planetario e corridoio d'ingresso frontale
            return Vector3.Lerp(slingshotPoint, approachPoint, 0.45f);
        }

        // Se il percorso è già libero, punta verso il corridoio d'ingresso frontale
        return Vector3.Lerp(p1, approachPoint, curveFactor);
    }

    private IEnumerator FlySequence(Vector3 spawnPos, Vector3 targetPos, Vector3 initialVelocity, Action onReachedTarget)
    {
        Vector3 planetPos = GetEffectivePlanetCenter();

        // -----------------------------------------------------------------
        // 1. Calcolo vettore velocità e direzione iniziale (inerzia dell'asteroide)
        // -----------------------------------------------------------------
        float speed = initialVelocity.magnitude;
        Vector3 forwardDir;
        if (speed > 0.001f)
        {
            forwardDir = initialVelocity.normalized;
        }
        else
        {
            forwardDir = Vector3.forward;
            speed = 10f;
        }

        // Se è stato passato un vettore puramente unitario/normalizzato, assegna una velocità base di crociera (10 m/s)
        if (speed <= 1.05f)
        {
            speed = 10f;
        }

        if (!inheritAsteroidVelocity && explodeRadial360)
        {
            forwardDir = UnityEngine.Random.onUnitSphere;
        }
        else if (!inheritAsteroidVelocity)
        {
            Vector3 randomSpread = UnityEngine.Random.insideUnitSphere * coneSpread;
            forwardDir = (forwardDir + randomSpread).normalized;
        }

        // -----------------------------------------------------------------
        // 2. Durata del volo con leggera variazione per sfalsare gli impatti
        // -----------------------------------------------------------------
        float actualDuration = _customFlightDuration > 0.05f
            ? _customFlightDuration
            : Mathf.Max(1.0f, flightDuration + UnityEngine.Random.Range(-durationVariance, durationVariance));

        // -----------------------------------------------------------------
        // 3. Calcolo punto di controllo P1 (Inerzia fisica del moto dell'asteroide)
        // -----------------------------------------------------------------
        float distanceToTarget = Vector3.Distance(spawnPos, targetPos);

        // La distanza percorsa per inerzia è direttamente proporzionale alla velocità effettiva dell'asteroide
        float calculatedReach = speed * inertiaTime;
        float forwardReach = Mathf.Clamp(calculatedReach, 0.4f, Mathf.Min(distanceToTarget * 0.45f, maxInertiaDistance));
        Vector3 p0 = spawnPos;
        Vector3 p1 = p0 + (forwardDir * forwardReach);

        // Garanzia di sicurezza: P1 non deve mai finire dietro o troppo vicino alla telecamera
        Camera mainCam = _cachedMainCamera != null ? _cachedMainCamera : Camera.main;
        if (mainCam != null)
        {
            Vector3 p1Cam = mainCam.transform.InverseTransformPoint(p1);
            float p0CamZ = mainCam.transform.InverseTransformPoint(p0).z;
            if (p1Cam.z < 1.2f)
            {
                p1Cam.z = Mathf.Max(1.2f, p0CamZ * 0.9f);
                p1 = mainCam.transform.TransformPoint(p1Cam);
            }
        }

        // Se P1 punta direttamente dentro il pianeta, spostalo alla quota di sicurezza
        float p1Dist = Vector3.Distance(p1, planetPos);
        if (p1Dist < planetAvoidanceRadius)
        {
            Vector3 p1Outward = (p1 - planetPos).normalized;
            if (p1Outward == Vector3.zero) p1Outward = Vector3.up;
            p1 = planetPos + (p1Outward * planetAvoidanceRadius);
        }

        float elapsed = 0f;
        _assignedVaultChannel = -1;

        // -----------------------------------------------------------------
        // 4. Volo continuo senza soste né decelerazione a zero (Nessun attrito)
        // -----------------------------------------------------------------
        if (_cachedMainCamera == null)
        {
            _cachedMainCamera = Camera.main;
        }

        float lastAppliedGlint = -1f;

        while (elapsed < actualDuration)
        {
            elapsed += Time.deltaTime;
            float tau = Mathf.Clamp01(elapsed / actualDuration);

            // Transizione fluida e continua
            float t = Mathf.Lerp(tau, tau * tau, 0.25f);

            var vault = IridiumVaultController.Instance;

            // Posizione e orientamento dinamico della bocca assegnata (o lato di approccio naturale)
            Vector3 p3;
            Vector3 intakeForward;
            if (vault != null)
            {
                if (_assignedVaultChannel >= 0)
                {
                    p3 = vault.GetApertureSurfacePosition(_assignedVaultChannel);
                    intakeForward = vault.GetApertureWorldDirection(_assignedVaultChannel);
                }
                else
                {
                    vault.GetApproachIntakePose(transform.position, out p3, out intakeForward);
                }
            }
            else
            {
                p3 = targetPos;
                intakeForward = Vector3.forward;
            }

            // Calcolo punto di controllo P2 con Fionda Gravitazionale (Idea 1) + Approccio Stazione
            Vector3 p2 = CalculateSlingshotControlPoint(p1, p3, intakeForward, planetPos);

            // Interpolazione Cubica di Bézier:
            // B(t) = (1-t)^3 * P0 + 3(1-t)^2 * t * P1 + 3(1-t) * t^2 * P2 + t^3 * P3
            float u = 1f - t;
            float uu = u * u;
            float uuu = uu * u;
            float tt = t * t;
            float ttt = tt * t;

            Vector3 currentPos = (uuu * p0) + (3f * uu * t * p1) + (3f * u * tt * p2) + (ttt * p3);

            // Garanzia fail-safe: il frammento non può mai oltrepassare la barriera della superficie planetaria
            float distFromCenter = Vector3.Distance(currentPos, planetPos);
            float targetDist = Vector3.Distance(p3, planetPos);
            float minAllowedDist = Mathf.Min(planetAvoidanceRadius * 0.95f, targetDist * 0.95f);
            if (distFromCenter < minAllowedDist)
            {
                Vector3 safeDir = (currentPos - planetPos).normalized;
                if (safeDir == Vector3.zero) safeDir = Vector3.up;
                currentPos = planetPos + (safeDir * minAllowedDist);
            }

            UpdateVisualEffects(currentPos, elapsed, vault, ref lastAppliedGlint);

            transform.position = currentPos;
            yield return null;
        }

        yield return AbsorbIntoVaultRoutine(targetPos, onReachedTarget);
    }

    /// <summary>
    /// Traiettoria diretta, lenta e senza curve a S per i frammenti rilasciati dal ventre della nave cargo.
    /// </summary>
    private IEnumerator DirectDropSequence(Vector3 spawnPos, Vector3 targetPos, Vector3 downwardDir, float duration, float emitSpreadRadius, Action onReachedTarget)
    {
        float actualDuration = Mathf.Max(0.25f, duration);
        Vector3 emitDir = downwardDir.sqrMagnitude > 0.001f ? downwardDir.normalized : -Vector3.up;

        // Piccola dispersione laterale sul piano ortogonale alla direzione di discesa
        Vector3 orthoA = Vector3.Cross(emitDir, Vector3.up);
        if (orthoA.sqrMagnitude < 0.001f) orthoA = Vector3.Cross(emitDir, Vector3.forward);
        orthoA.Normalize();
        Vector3 orthoB = Vector3.Cross(emitDir, orthoA).normalized;

        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        float radius = UnityEngine.Random.Range(0f, Mathf.Max(0f, emitSpreadRadius));
        Vector3 radialJitter = (orthoA * Mathf.Cos(angle) + orthoB * Mathf.Sin(angle)) * radius;

        Vector3 p0 = spawnPos + radialJitter * 0.35f;
        float elapsed = 0f;
        float lastAppliedGlint = -1f;
        _assignedVaultChannel = -1;

        while (elapsed < actualDuration)
        {
            elapsed += Time.deltaTime;
            float tau = Mathf.Clamp01(elapsed / actualDuration);

            // Partenza molto lenta e ingresso morbido senza accelerazioni brusche
            float t = Mathf.Lerp(tau, tau * tau, 0.2f);

            var vault = IridiumVaultController.Instance;
            Vector3 p3;
            if (vault != null)
            {
                if (_assignedVaultChannel >= 0)
                {
                    p3 = vault.GetApertureSurfacePosition(_assignedVaultChannel);
                }
                else
                {
                    vault.GetApproachIntakePose(p0, out p3, out _);
                }
            }
            else
            {
                p3 = targetPos;
            }

            float currentDist = Vector3.Distance(p0, p3);
            Vector3 directDir = (p3 - p0).sqrMagnitude > 0.0001f ? (p3 - p0).normalized : emitDir;

            // Punto di controllo singolo tra p0 e p3 lungo la discesa: impedisce qualsiasi curva a S
            Vector3 p1 = p0 + (Vector3.Slerp(emitDir, directDir, 0.45f) * (currentDist * 0.42f)) + (radialJitter * (1f - tau));

            float u = 1f - t;
            Vector3 currentPos = (u * u * p0) + (2f * u * t * p1) + (t * t * p3);

            UpdateVisualEffects(currentPos, elapsed, vault, ref lastAppliedGlint);

            transform.position = currentPos;
            yield return null;
        }

        yield return AbsorbIntoVaultRoutine(targetPos, onReachedTarget);
    }

    private void UpdateVisualEffects(Vector3 currentPos, float elapsed, IridiumVaultController vault, ref float lastAppliedGlint)
    {
        // 1. Orientamento e lento tumble zero-g (rotazione naturale nello spazio)
        _rollAngle += tumbleSpeed * Time.deltaTime;
        Vector3 moveDelta = currentPos - transform.position;
        if (moveDelta.sqrMagnitude > 0.00001f)
        {
            transform.rotation = Quaternion.LookRotation(moveDelta) * Quaternion.Euler(0f, 0f, _rollAngle);
        }

        // 2. Calcolo del luccichio: flash di nascita all'esplosione + glint periodico durante il tragitto cosmico
        float birthFactor = Mathf.Clamp01(1.0f - (elapsed / 0.75f));
        float birthGlint = birthFactor * birthFactor;

        float effectiveInterval = Mathf.Max(0.5f, glintInterval);
        float cycleTime = (Time.time + _shardSeed) % effectiveInterval;
        float periodicGlint = 0f;

        if (cycleTime < glintDuration)
        {
            float normGlint = cycleTime / glintDuration;
            float sinGlint = Mathf.Sin(normGlint * Mathf.PI);
            periodicGlint = sinGlint * sinGlint;
        }

        float effectiveGlint = Mathf.Max(periodicGlint, birthGlint);

        // 3. Scala: micro-espansione ottica durante il luccichio + anti-subpixel culling a grande distanza
        Vector3 currentScale = baseLocalScale * (1f + effectiveGlint * 0.35f);
        Camera cam = _cachedMainCamera;
        if (cam == null) cam = _cachedMainCamera = Camera.main;

        if (cam != null)
        {
            float distToCam = Vector3.Distance(currentPos, cam.transform.position);
            float distFactor = Mathf.Clamp(distToCam / 5.5f, 1.0f, 1.4f);
            currentScale *= distFactor;
        }
        transform.localScale = currentScale;

        // 4. Modulazione colore ed emissione HDR
        if (_meshRenderer != null && (effectiveGlint > 0.001f || lastAppliedGlint != 0f))
        {
            _meshRenderer.GetPropertyBlock(_mpb);

            Color baseDebrisColor = auraColor * 0.85f;
            Color dynamicColor = Color.Lerp(baseDebrisColor, coreColor, effectiveGlint);
            _mpb.SetColor(BaseColorProp, dynamicColor);
            _mpb.SetColor(ColorProp, dynamicColor);

            float currentEmission = Mathf.Lerp(baseEmission, glintPeakEmission, effectiveGlint);
            Color dynamicEmission = dynamicColor * currentEmission;
            _mpb.SetColor(EmissionColorProp, dynamicEmission);

            _meshRenderer.SetPropertyBlock(_mpb);
            lastAppliedGlint = effectiveGlint <= 0.001f ? 0f : effectiveGlint;
        }

        // Se in prossimità del deposito, assegna o riusa il canale iride corrispondente alla direzione di arrivo
        if (vault != null)
        {
            float distToVault = Vector3.Distance(currentPos, vault.CorePosition);
            if (distToVault < 2.5f)
            {
                if (_assignedVaultChannel < 0)
                {
                    _assignedVaultChannel = vault.AssignOrReuseApertureChannel(currentPos);
                }
                else
                {
                    vault.KeepApertureAlive(_assignedVaultChannel);
                }
            }
        }
    }

    private IEnumerator AbsorbIntoVaultRoutine(Vector3 fallbackTargetPos, Action onReachedTarget)
    {
        var vault = IridiumVaultController.Instance;
        if (vault != null && _assignedVaultChannel < 0)
        {
            _assignedVaultChannel = vault.AssignOrReuseApertureChannel(transform.position);
        }

        // Posizionamento sulla superficie della sfera in corrispondenza dell'iride assegnata
        Vector3 surfaceEntrance = vault != null
            ? vault.GetApertureSurfacePosition(_assignedVaultChannel)
            : fallbackTargetPos;
        transform.position = surfaceEntrance;

        // Attraversamento del foro e risucchio accelerato nel nucleo centrale
        if (vault != null)
        {
            vault.NotifyShardEntered(_assignedVaultChannel);

            Vector3 coreTarget = vault.CorePosition;
            float transitDuration = 0.22f;
            float transitElapsed = 0f;
            Vector3 startTransitPos = transform.position;

            while (transitElapsed < transitDuration)
            {
                transitElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(transitElapsed / transitDuration);
                float easeIn = progress * progress * progress;

                coreTarget = vault.CorePosition;
                transform.position = Vector3.Lerp(startTransitPos, coreTarget, easeIn);
                transform.localScale = baseLocalScale * Mathf.Lerp(1.0f, 0.2f, easeIn);

                yield return null;
            }

            transform.position = coreTarget;
            vault.TriggerCoreAbsorptionFlash(_assignedVaultChannel);
        }

        if (trail != null)
        {
            trail.emitting = false;
        }

        if (shardParticleSystem != null)
        {
            shardParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        onReachedTarget?.Invoke();

        _flyCoroutine = null;
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        _customFlightDuration = -1f;
        _assignedVaultChannel = -1;

        if (_flyCoroutine != null)
        {
            StopCoroutine(_flyCoroutine);
            _flyCoroutine = null;
        }

        if (trail != null)
        {
            trail.Clear();
            trail.emitting = false;
        }

        if (shardParticleSystem != null)
        {
            shardParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.25f);
        Vector3 center = GetEffectivePlanetCenter();
        Gizmos.DrawWireSphere(center, planetAvoidanceRadius);
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.15f);
        Gizmos.DrawWireSphere(center, planetAvoidanceRadius + slingshotMargin);
    }
}
