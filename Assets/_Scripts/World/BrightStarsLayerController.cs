using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controlla il layer di stelle maggiori ad alta luminosità ("Bright Major Stars") nello sfondo.
/// Genera un mesh cluster combinato di quad stellari distribuiti con precisione astrofisica
/// (sfera di Fibonacci con perturbazione deterministica), classificati per magnitudine (1ª, 2ª, 3ª grandezza)
/// e classi spettrali reali (O/B azzurre, A/F bianche, G giallo solare, K/M ambra e giganti rosse).
/// 
/// Posizionato a raggio 920 (all'interno della SkySphere di raggio 1000) per garantire che le stelle
/// non vengano mai occluse dal depth-test della SkySphere pur rimanendo occluse correttamente dai pianeti.
/// 
/// Garantisce il rendering dell'intera popolazione con 1 SOLA DRAW CALL ad altissime prestazioni per mobile.
/// Integra la modulazione dell'esposizione solare (SolarExposureAdapter) e la rotazione di sfondo (SkySphere).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class BrightStarsLayerController : MonoBehaviour
{
    public static BrightStarsLayerController Instance { get; private set; }

    [Header("--- PARAMETRI POPOLAZIONE STELLARE ---")]
    [Tooltip("Numero totale di stelle maggiori cospicue sulla volta celeste (consigliato: 140 - 250).")]
    [Range(30, 450)]
    [SerializeField] private int starCount = 180;

    [Tooltip("Raggio della sfera celestiale (posizionato a 920 per essere all'interno della SkySphere di raggio 1000, evitando l'occlusione del depth test).")]
    [Range(200f, 1500f)]
    [SerializeField] private float celestialRadius = 920f;

    [Tooltip("Seme pseudo-casuale deterministico per la mappa stellare. Cambiandolo si rimescolano le costellazioni.")]
    [SerializeField] private int randomSeed = 42;

    [Tooltip("Se attivo, concentra le stelle verso il piano equatoriale/galattico. Disattivato di default (false) per garantire una distribuzione perfettamente uniforme e omnidirezionale a 360° su tutta la volta celeste.")]
    [SerializeField] private bool biasTowardsGalacticPlane = false;

    [Header("--- GERARCHIA DI MAGNITUDINE (DIMENSIONI E PICCHI) ---")]
    [Tooltip("Frazione di stelle super-brillanti di 1ª grandezza (dotate di picchi di diffrazione a croce evidenti).")]
    [Range(0.02f, 0.25f)]
    [SerializeField] private float tier1Ratio = 0.10f;

    [Tooltip("Frazione di stelle luminose di 2ª grandezza.")]
    [Range(0.10f, 0.45f)]
    [SerializeField] private float tier2Ratio = 0.30f;

    [Tooltip("Dimensione visiva base delle stelle di 1ª grandezza (quad world size).")]
    [Range(10f, 80f)]
    [SerializeField] private float tier1Size = 38f;

    [Tooltip("Dimensione visiva base delle stelle di 2ª grandezza.")]
    [Range(5f, 50f)]
    [SerializeField] private float tier2Size = 24f;

    [Tooltip("Dimensione visiva base delle stelle di 3ª grandezza.")]
    [Range(2f, 30f)]
    [SerializeField] private float tier3Size = 14f;

    [Tooltip("Moltiplicatore luminosità HDR per stelle di 1ª grandezza (attiva il Bloom).")]
    [Range(1.5f, 10.0f)]
    [SerializeField] private float tier1Brightness = 4.5f;

    [Tooltip("Moltiplicatore luminosità HDR per stelle di 2ª grandezza.")]
    [Range(1.0f, 6.0f)]
    [SerializeField] private float tier2Brightness = 2.8f;

    [Tooltip("Moltiplicatore luminosità HDR per stelle di 3ª grandezza.")]
    [Range(0.5f, 4.0f)]
    [SerializeField] private float tier3Brightness = 1.6f;

    [Tooltip("Ampiezza dei picchi di diffrazione per stelle di 1ª grandezza.")]
    [Range(0.2f, 2.5f)]
    [SerializeField] private float spikeScaleTier1 = 1.0f;

    [Tooltip("Ampiezza dei picchi di diffrazione per stelle di 2ª grandezza.")]
    [Range(0.0f, 1.5f)]
    [SerializeField] private float spikeScaleTier2 = 0.45f;

    [Header("--- VARIETÀ SPETTRALE (CLASSI DI TEMPERATURA) ---")]
    [Tooltip("Percentuale stimata stelle calde azzurre/bianco-azzurre (Classi O/B, es. Rigel, Spica).")]
    [Range(0.05f, 0.50f)]
    [SerializeField] private float blueStarRatio = 0.25f;

    [Tooltip("Percentuale stimata stelle bianche brillanti (Classi A/F, es. Sirio, Vega).")]
    [Range(0.10f, 0.60f)]
    [SerializeField] private float whiteStarRatio = 0.40f;

    [Tooltip("Percentuale stimata stelle giallo solare (Classe G, es. Sole, Capella, Alfa Centauri).")]
    [Range(0.05f, 0.40f)]
    [SerializeField] private float yellowStarRatio = 0.20f;

    [Tooltip("Percentuale stimata giganti arancioni e rosse (Classi K/M, es. Betelgeuse, Aldebaran, Antares).")]
    [Range(0.05f, 0.30f)]
    [SerializeField] private float redAmberStarRatio = 0.15f;

    [Header("--- REGOLAZIONI GLOBALI OTTICA E SHADER ---")]
    [Tooltip("Luminosità globale del layer stellare (consigliato: 0.10 - 0.20 per fotorealismo delicato ed elegante).")]
    [Range(0.01f, 2.0f)]
    [SerializeField] private float globalBrightness = 0.15f;

    [Tooltip("Intensità complessiva dei picchi a croce di diffrazione.")]
    [Range(0.0f, 3.0f)]
    [SerializeField] private float spikeIntensity = 1.0f;

    [Tooltip("Sottigliezza dei bracci della croce di diffrazione.")]
    [Range(2.0f, 50.0f)]
    [SerializeField] private float spikeSharpness = 18.0f;

    [Tooltip("Velocità della scintillazione ottica asincrona.")]
    [Range(0.0f, 5.0f)]
    [SerializeField] private float twinkleSpeed = 1.5f;

    [Tooltip("Ampiezza della fluttuazione luminosa (0 = scintillazione spenta, 0.25 = respiro ottico naturale).")]
    [Range(0.0f, 1.0f)]
    [SerializeField] private float twinkleAmount = 0.25f;

    [Tooltip("Fattore di esposizione solare corrente [0..1] modulato da SolarExposureAdapter.")]
    [Range(0.0f, 1.0f)]
    [SerializeField] private float exposure = 1.0f;

    [Header("--- MATERIALE E COMPONENTI ---")]
    [Tooltip("Materiale URP additivo Mat_BrightStars associato.")]
    [SerializeField] private Material starMaterial;

    [SerializeField] private MeshFilter meshFilter;
    [SerializeField] private MeshRenderer meshRenderer;

    // Colori spettrali fotometrici accurati (HDR)
    private static readonly Color ColorBlueO_B = new Color(0.72f, 0.88f, 1.35f, 1.0f);
    private static readonly Color ColorWhiteA_F = new Color(1.15f, 1.15f, 1.20f, 1.0f);
    private static readonly Color ColorYellowG = new Color(1.25f, 1.10f, 0.80f, 1.0f);
    private static readonly Color ColorAmberM = new Color(1.35f, 0.75f, 0.45f, 1.0f);

    // ID proprietà shader per ottimizzazione a runtime
    private static readonly int GlobalBrightnessID = Shader.PropertyToID("_GlobalBrightness");
    private static readonly int SpikeIntensityID = Shader.PropertyToID("_SpikeIntensity");
    private static readonly int SpikeSharpnessID = Shader.PropertyToID("_SpikeSharpness");
    private static readonly int TwinkleSpeedID = Shader.PropertyToID("_TwinkleSpeed");
    private static readonly int TwinkleAmountID = Shader.PropertyToID("_TwinkleAmount");
    private static readonly int ExposureID = Shader.PropertyToID("_Exposure");

    private MaterialPropertyBlock _propertyBlock;
    private Mesh _runtimeMesh;

    #region Proprietà Pubbliche
    public int StarCount { get => starCount; set { starCount = Mathf.Clamp(value, 30, 450); RegenerateLayer(); } }
    public float CelestialRadius { get => celestialRadius; set { celestialRadius = Mathf.Clamp(value, 200f, 1500f); RegenerateLayer(); } }
    public int RandomSeed { get => randomSeed; set { randomSeed = value; RegenerateLayer(); } }
    public float GlobalBrightness { get => globalBrightness; set { globalBrightness = Mathf.Clamp(value, 0.01f, 2.0f); ApplyMaterialProperties(); } }
    public bool BiasTowardsGalacticPlane { get => biasTowardsGalacticPlane; set { biasTowardsGalacticPlane = value; RegenerateLayer(); } }
    public float SpikeIntensity { get => spikeIntensity; set { spikeIntensity = Mathf.Clamp(value, 0f, 3f); ApplyMaterialProperties(); } }
    public float TwinkleSpeed { get => twinkleSpeed; set { twinkleSpeed = Mathf.Clamp(value, 0f, 5f); ApplyMaterialProperties(); } }
    public float TwinkleAmount { get => twinkleAmount; set { twinkleAmount = Mathf.Clamp(value, 0f, 1f); ApplyMaterialProperties(); } }
    public float Exposure => exposure;
    #endregion

    private void Awake()
    {
        if (Application.isPlaying)
        {
            Instance = this;
        }

        EnsureInitialized();
    }

    private void OnEnable()
    {
        EnsureInitialized();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        CleanupMesh();
    }

    private void OnValidate()
    {
        if (starCount < 30) starCount = 30;
        if (celestialRadius < 100f) celestialRadius = 100f;
        BuildStarsMesh();
        ApplyMaterialProperties();
    }

    private void LateUpdate()
    {
        // Garanzia assoluta: il layer deve rimanere sempre perfettamente centrato all'origine locale (0,0,0)
        if (transform.localPosition.sqrMagnitude > 0.0001f)
        {
            transform.localPosition = Vector3.zero;
        }

        // Se il parent SkySphere è decentrato, riallinealo a (0,0,0) per eliminare qualsiasi eccentricità
        if (transform.parent != null && transform.parent.name.Contains("SkySphere"))
        {
            if (transform.parent.localPosition.sqrMagnitude > 0.001f)
            {
                transform.parent.localPosition = Vector3.zero;
            }
        }
    }

    public void EnsureInitialized()
    {
        // Garanzia di posizionamento centrato all'origine:
        // Se il parent SkySphere è decentrato (es. trascinamento accidentale in scene view),
        // riallinea la SkySphere a (0,0,0) per eliminare qualsiasi eccentricità visiva della volta a 360°.
        if (transform.parent != null && transform.parent.name.Contains("SkySphere"))
        {
            if (transform.parent.localPosition.sqrMagnitude > 0.001f)
            {
                Debug.Log($"[BrightStarsLayerController] Riallineata SkySphere da {transform.parent.localPosition} a (0,0,0) per simmetria celestiale 360°.");
                transform.parent.localPosition = Vector3.zero;
            }
        }
        transform.localPosition = Vector3.zero;

        InitializeReferences();
        EnsureMaterialAssigned();
        BuildStarsMesh();
        ApplyMaterialProperties();
    }

    private void InitializeReferences()
    {
        if (meshFilter == null)
        {
            meshFilter = GetComponent<MeshFilter>();
        }
        if (meshRenderer == null)
        {
            meshRenderer = GetComponent<MeshRenderer>();
        }

        if (meshRenderer != null)
        {
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
    }

    public void EnsureMaterialAssigned()
    {
        if (starMaterial == null)
        {
            starMaterial = Resources.Load<Material>("Mat_BrightStars");
#if UNITY_EDITOR
            if (starMaterial == null)
            {
                starMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_BrightStars.mat");
            }
#endif
            if (starMaterial == null)
            {
                Shader brightStarShader = Shader.Find("SpaceGame/BrightStars");
                if (brightStarShader != null)
                {
                    starMaterial = new Material(brightStarShader);
                    starMaterial.name = "Mat_BrightStars_RuntimeInstance";
                }
            }
        }

        if (meshRenderer != null && starMaterial != null && meshRenderer.sharedMaterial != starMaterial)
        {
            meshRenderer.sharedMaterial = starMaterial;
        }
    }

    /// <summary>
    /// Modula in tempo reale l'esposizione del layer stellare (chiamato ad esempio da SolarExposureAdapter).
    /// </summary>
    public void SetExposure(float newExposure)
    {
        exposure = Mathf.Clamp01(newExposure);
        ApplyMaterialProperties();
    }

    /// <summary>
    /// Applica i parametri shader a costo zero tramite MaterialPropertyBlock e direttamente al materiale.
    /// </summary>
    public void ApplyMaterialProperties()
    {
        if (meshRenderer == null) return;

        if (_propertyBlock == null)
        {
            _propertyBlock = new MaterialPropertyBlock();
        }

        meshRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetFloat(GlobalBrightnessID, globalBrightness);
        _propertyBlock.SetFloat(SpikeIntensityID, spikeIntensity);
        _propertyBlock.SetFloat(SpikeSharpnessID, spikeSharpness);
        _propertyBlock.SetFloat(TwinkleSpeedID, twinkleSpeed);
        _propertyBlock.SetFloat(TwinkleAmountID, twinkleAmount);
        _propertyBlock.SetFloat(ExposureID, exposure);
        meshRenderer.SetPropertyBlock(_propertyBlock);

        // In Edit Mode, aggiorna anche le proprietà di default del materiale condiviso per massima robustezza visiva
        if (!Application.isPlaying && meshRenderer.sharedMaterial != null)
        {
            Material mat = meshRenderer.sharedMaterial;
            if (mat.HasProperty(GlobalBrightnessID)) mat.SetFloat(GlobalBrightnessID, globalBrightness);
            if (mat.HasProperty(SpikeIntensityID)) mat.SetFloat(SpikeIntensityID, spikeIntensity);
            if (mat.HasProperty(ExposureID)) mat.SetFloat(ExposureID, exposure);
        }
    }

    /// <summary>
    /// Rigenera la maglia poligonale di quad stellari con un seed opzionale.
    /// </summary>
    public void RegenerateLayer(int newSeed = -1)
    {
        if (newSeed >= 0)
        {
            randomSeed = newSeed;
        }

        InitializeReferences();
        EnsureMaterialAssigned();
        BuildStarsMesh();
        ApplyMaterialProperties();

#if UNITY_EDITOR
        if (!Application.isPlaying && gameObject.scene.IsValid())
        {
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.EditorUtility.SetDirty(gameObject);
        }
#endif
    }

    /// <summary>
    /// Genera la singola mesh combinata contenente tutti i quad stellari orientati verso il centro.
    /// </summary>
    public void BuildStarsMesh()
    {
        InitializeReferences();
        CleanupMesh();

        _runtimeMesh = new Mesh();
        _runtimeMesh.name = $"BrightStars_Mesh_S{randomSeed}_N{starCount}";

        // Compensazione automatica della scala del parent (es. SkySphere a scala 2000)
        // Se parentScale = 2000, 920 world units equivalgono a 920 / 2000 = 0.46 in coordinate locali!
        float parentScale = transform.lossyScale.x;
        float scaleComp = (parentScale > 0.001f && Mathf.Abs(parentScale - 1f) > 0.01f) ? (1f / parentScale) : 1f;
        float effectiveRadius = celestialRadius * scaleComp;

        // Liste per i dati dei vertici combinati
        int totalVertices = starCount * 4;
        // 12 indici per stella (4 triangoli: 2 frontali, 2 posteriori per geometria double-sided immune al culling)
        int totalTriangles = starCount * 12;

        Vector3[] vertices = new Vector3[totalVertices];
        Vector2[] uvs = new Vector2[totalVertices];
        Color[] colors = new Color[totalVertices];
        Vector2[] uv2Custom = new Vector2[totalVertices];
        int[] triangles = new int[totalTriangles];

        // Generatore deterministico basato su seed
        Random.State previousState = Random.state;
        Random.InitState(randomSeed);

        // Calcolo quote per ciascun Tier di magnitudine
        int tier1Count = Mathf.RoundToInt(starCount * tier1Ratio);
        int tier2Count = Mathf.RoundToInt(starCount * tier2Ratio);
        if (tier1Count < 2) tier1Count = 2;
        if (tier2Count < 5) tier2Count = 5;

        // ASSEGNAZIONE ISOTROPICA DEI TIERS:
        // Creiamo un array di Tiers e applichiamo uno shuffle Fisher-Yates deterministico.
        // In questo modo stelle di 1ª grandezza (super-brillanti con spikes), 2ª grandezza e 3ª grandezza
        // sono sparse uniformemente su TUTTA la sfera a 360°, senza polarizzarsi nell'emisfero nord o sud!
        int[] starTiers = new int[starCount];
        for (int k = 0; k < starCount; k++)
        {
            if (k < tier1Count) starTiers[k] = 1;
            else if (k < tier1Count + tier2Count) starTiers[k] = 2;
            else starTiers[k] = 3;
        }

        for (int k = starCount - 1; k > 0; k--)
        {
            int swapIdx = Random.Range(0, k + 1);
            int temp = starTiers[k];
            starTiers[k] = starTiers[swapIdx];
            starTiers[swapIdx] = temp;
        }

        // Angolo aureo per la sfera di Fibonacci: 2 * PI * (1 - 1/phi) ~ 2.39996323 radianti
        float goldenAngle = Mathf.PI * (3.0f - Mathf.Sqrt(5.0f));
        float stepY = 2.0f / Mathf.Max(1, starCount - 1);

        for (int i = 0; i < starCount; i++)
        {
            // 1. Coordinate sferiche di Fibonacci distribuite uniformemente a 360°
            float y = 1.0f - (i / (float)(starCount - 1)) * 2.0f; // da +1 (Polo Nord) a -1 (Polo Sud)
            if (biasTowardsGalacticPlane)
            {
                // Opzionale: appiattisce leggermente la distribuzione verso il piano equatoriale
                y = Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), 1.25f);
            }
            else
            {
                // Morbida perturbazione controllata proporzionale al passo tra stelle per preservare l'isotropia sferica
                y = Mathf.Clamp(y + (Random.value - 0.5f) * stepY * 0.7f, -0.999f, 0.999f);
            }

            float radiusAtY = Mathf.Sqrt(Mathf.Max(0.0001f, 1.0f - y * y));
            float theta = goldenAngle * i + (Random.value - 0.5f) * 0.15f;

            float x = Mathf.Cos(theta) * radiusAtY;
            float z = Mathf.Sin(theta) * radiusAtY;

            Vector3 direction = new Vector3(x, y, z).normalized;
            Vector3 starPosition = direction * effectiveRadius;

            // 2. Calcolo orientamento quad tangente alla sfera (rivolto verso l'origine/telecamera)
            Vector3 quadUp = Vector3.up;
            if (Mathf.Abs(Vector3.Dot(direction, quadUp)) > 0.92f)
            {
                quadUp = Vector3.forward;
            }
            Vector3 quadRight = Vector3.Cross(direction, quadUp).normalized;
            quadUp = Vector3.Cross(quadRight, direction).normalized;

            // 3. Assegnazione Magnitudine (Tier) da mappa distribuita omnidirezionalmente
            int tier = starTiers[i];
            float starSize;
            float starBrightness;
            float spikeScale;

            if (tier == 1)
            {
                // Tier 1: Super-brillanti (1ª grandezza)
                starSize = tier1Size * Random.Range(0.9f, 1.30f);
                starBrightness = tier1Brightness * Random.Range(0.9f, 1.20f);
                spikeScale = spikeScaleTier1;
            }
            else if (tier == 2)
            {
                // Tier 2: Medie (2ª grandezza)
                starSize = tier2Size * Random.Range(0.85f, 1.20f);
                starBrightness = tier2Brightness * Random.Range(0.85f, 1.10f);
                spikeScale = spikeScaleTier2;
            }
            else
            {
                // Tier 3: Distinte (3ª grandezza)
                starSize = tier3Size * Random.Range(0.85f, 1.20f);
                starBrightness = tier3Brightness * Random.Range(0.90f, 1.15f);
                spikeScale = 0.0f; // niente spike per non appesantire visivamente
            }

            // 4. Selezione Colore Spettrale
            Color spectralColor = PickSpectralColor();

            // 5. Scintillazione (fase casuale 0..2PI)
            float twinklePhase = Random.Range(0.0f, Mathf.PI * 2.0f);

            // 6. Costruzione del Quad (4 vertici)
            starSize *= scaleComp;
            float halfSize = starSize * 0.5f;
            int vIndex = i * 4;

            vertices[vIndex + 0] = starPosition + (-quadRight - quadUp) * halfSize;
            vertices[vIndex + 1] = starPosition + ( quadRight - quadUp) * halfSize;
            vertices[vIndex + 2] = starPosition + ( quadRight + quadUp) * halfSize;
            vertices[vIndex + 3] = starPosition + (-quadRight + quadUp) * halfSize;

            uvs[vIndex + 0] = new Vector2(0f, 0f);
            uvs[vIndex + 1] = new Vector2(1f, 0f);
            uvs[vIndex + 2] = new Vector2(1f, 1f);
            uvs[vIndex + 3] = new Vector2(0f, 1f);

            Color vertColor = new Color(spectralColor.r, spectralColor.g, spectralColor.b, starBrightness);
            colors[vIndex + 0] = vertColor;
            colors[vIndex + 1] = vertColor;
            colors[vIndex + 2] = vertColor;
            colors[vIndex + 3] = vertColor;

            Vector2 custom = new Vector2(twinklePhase, spikeScale);
            uv2Custom[vIndex + 0] = custom;
            uv2Custom[vIndex + 1] = custom;
            uv2Custom[vIndex + 2] = custom;
            uv2Custom[vIndex + 3] = custom;

            // Triangoli del quad a geometria double-sided (4 triangoli, 12 indici)
            // Visibili sia dall'interno che dall'esterno della volta celeste sotto qualunque API grafica
            int tIndex = i * 12;

            // Faccia 1 (visibile dall'interno verso la volta)
            triangles[tIndex + 0] = vIndex + 0;
            triangles[tIndex + 1] = vIndex + 2;
            triangles[tIndex + 2] = vIndex + 1;

            triangles[tIndex + 3] = vIndex + 0;
            triangles[tIndex + 4] = vIndex + 3;
            triangles[tIndex + 5] = vIndex + 2;

            // Faccia 2 (visibile con winding opposto/retrovisiva)
            triangles[tIndex + 6] = vIndex + 0;
            triangles[tIndex + 7] = vIndex + 1;
            triangles[tIndex + 8] = vIndex + 2;

            triangles[tIndex + 9] = vIndex + 0;
            triangles[tIndex + 10] = vIndex + 2;
            triangles[tIndex + 11] = vIndex + 3;
        }

        // Ripristina lo stato precedente del generatore casuale
        Random.state = previousState;

        _runtimeMesh.vertices = vertices;
        _runtimeMesh.uv = uvs;
        _runtimeMesh.colors = colors;
        _runtimeMesh.uv2 = uv2Custom;
        _runtimeMesh.triangles = triangles;
        _runtimeMesh.RecalculateBounds();
        // Assicura che i bounds racchiudano abbondantemente l'intera sfera per evitare culling accidentale della telecamera
        _runtimeMesh.bounds = new Bounds(Vector3.zero, Vector3.one * (effectiveRadius * 3.0f));

        if (meshFilter != null)
        {
            meshFilter.sharedMesh = _runtimeMesh;
        }
    }

    private Color PickSpectralColor()
    {
        float total = blueStarRatio + whiteStarRatio + yellowStarRatio + redAmberStarRatio;
        if (total <= 0.001f) return ColorWhiteA_F;

        float roll = Random.value * total;

        if (roll < blueStarRatio)
        {
            // O/B Class
            float blend = Random.Range(0.85f, 1.15f);
            return new Color(ColorBlueO_B.r * blend, ColorBlueO_B.g * blend, ColorBlueO_B.b * blend, 1f);
        }
        roll -= blueStarRatio;

        if (roll < whiteStarRatio)
        {
            // A/F Class
            float blend = Random.Range(0.95f, 1.1f);
            return new Color(ColorWhiteA_F.r * blend, ColorWhiteA_F.g * blend, ColorWhiteA_F.b * blend, 1f);
        }
        roll -= whiteStarRatio;

        if (roll < yellowStarRatio)
        {
            // G Class
            float blend = Random.Range(0.9f, 1.15f);
            return new Color(ColorYellowG.r * blend, ColorYellowG.g * blend, ColorYellowG.b * blend, 1f);
        }

        // K/M Class
        float blendM = Random.Range(0.9f, 1.2f);
        return new Color(ColorAmberM.r * blendM, ColorAmberM.g * blendM, ColorAmberM.b * blendM, 1f);
    }

    private void CleanupMesh()
    {
        if (_runtimeMesh != null)
        {
            if (Application.isPlaying)
            {
                Destroy(_runtimeMesh);
            }
            else
            {
                DestroyImmediate(_runtimeMesh);
            }
            _runtimeMesh = null;
        }
    }

    #region Preset Rapidi
    public void PresetDelicateRealistic()
    {
        starCount = 180;
        celestialRadius = 920f;
        biasTowardsGalacticPlane = false;
        globalBrightness = 0.10f;
        spikeIntensity = 0.65f;
        twinkleSpeed = 1.0f;
        twinkleAmount = 0.18f;
        tier1Brightness = 3.5f;
        tier2Brightness = 2.0f;
        tier3Brightness = 1.3f;
        tier1Size = 34f;
        tier2Size = 20f;
        tier3Size = 12f;
        RegenerateLayer();
    }

    public void PresetCinematicHDR()
    {
        starCount = 200;
        celestialRadius = 920f;
        biasTowardsGalacticPlane = false;
        globalBrightness = 0.18f;
        spikeIntensity = 1.10f;
        twinkleSpeed = 1.6f;
        twinkleAmount = 0.25f;
        tier1Brightness = 5.0f;
        tier2Brightness = 3.0f;
        tier3Brightness = 1.8f;
        tier1Size = 40f;
        tier2Size = 26f;
        tier3Size = 15f;
        RegenerateLayer();
    }

    public void PresetRichCluster()
    {
        starCount = 260;
        celestialRadius = 920f;
        biasTowardsGalacticPlane = false;
        globalBrightness = 0.22f;
        spikeIntensity = 1.35f;
        twinkleSpeed = 2.0f;
        twinkleAmount = 0.30f;
        tier1Brightness = 6.0f;
        tier2Brightness = 3.5f;
        tier3Brightness = 2.0f;
        tier1Size = 45f;
        tier2Size = 28f;
        tier3Size = 16f;
        RegenerateLayer();
    }

    [ContextMenu("Debug: Rigenera Mesh e Stelle")]
    public void DebugRebuild() => RegenerateLayer();

    [ContextMenu("Debug: Preset Visibilità Massima")]
    public void DebugPresetMaxVisibility()
    {
        starCount = 200;
        celestialRadius = 920f;
        biasTowardsGalacticPlane = false;
        globalBrightness = 0.8f;
        tier1Brightness = 5.5f;
        tier1Size = 50f;
        tier2Size = 32f;
        spikeIntensity = 1.6f;
        RegenerateLayer();
    }
    #endregion
}
