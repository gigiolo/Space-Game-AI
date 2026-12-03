using UnityEngine;

[ExecuteAlways]
public class PlanetGenerator : MonoBehaviour
{
    [Header("Materials (Must be assigned)")]
    public Material baseSurfaceMaterial;    // Shader Graph Lit (Surface)
    public Material baseAtmosphereMaterial; // Shader Graph Unlit/Transparent (Atmo)
    public Material baseCloudMaterial;      // Shader Graph Lit/Transparent (Clouds) <--- NUOVO

    [Header("Debug / Editor")]
    [Tooltip("Trascina qui un visual data per testare in Editor senza avviare il gioco.")]
    public PlanetVisualData editorPreviewData;

    // Riferimenti agli oggetti generati
    private GameObject _surfaceObj;
    private MeshRenderer _surfaceRenderer;
    private GameObject _atmosphereObj;
    private MeshRenderer _atmosphereRenderer;
    private GameObject _cloudsObj;
    private MeshRenderer _cloudsRenderer;
    private Transform _cachedSunLight;
    private float _lightSearchTimer = 1.0f;
    
    private PlanetVisualData _currentData;

    public float CurrentRadius => _currentData != null ? _currentData.radius : 1.0f;
    public Transform SurfaceTransform => _surfaceObj != null ? _surfaceObj.transform : null;

    private PlanetPopulationVisuals FindPopulationVisuals()
    {
        var pop = GetComponent<PlanetPopulationVisuals>();
        if (pop != null) return pop;
        if (transform.parent != null)
        {
            return transform.parent.GetComponentInChildren<PlanetPopulationVisuals>(true);
        }
        return null;
    }

    // Cache MaterialPropertyBlock riutilizzabili per azzerare totalmente il Garbage Collector in Update()
    private MaterialPropertyBlock _surfaceMpb;
    private MaterialPropertyBlock _atmosphereMpb;
    private MaterialPropertyBlock _cloudsMpb;

    private static readonly int SunDirID = Shader.PropertyToID("_SunDirection");
    private static readonly int PlanetPosID = Shader.PropertyToID("_PlanetPosition");
    private static readonly int CloudRotOffsetID = Shader.PropertyToID("_CloudRotationOffset");

    private void Start()
    {
        // Se siamo in Play Mode, cerchiamo i dati ufficiali dal Manager
        if (Application.isPlaying)
        {
            if (PlanetManager.Instance != null)
            {
                var planetData = PlanetManager.Instance.GetCurrentPlanetData();
                if (planetData != null && planetData.visualData != null)
                {
                    Generate(planetData.visualData);
                    return;
                }
            }

            // Fallback per test rapidi in Play Mode se PlanetManager non è presente nella scena
            if (editorPreviewData != null) Generate(editorPreviewData);
        }
        else
        {
            // In Editor Mode, usiamo i dati di preview
            if (editorPreviewData != null) Generate(editorPreviewData);
        }
    }

    private void Update()
    {
        // Aggiorna l'illuminazione solare su superficie, nuvole e atmosfera in tempo reale a ZERO allocazioni GC
        if (_surfaceRenderer != null || _cloudsRenderer != null || _atmosphereRenderer != null)
        {
            if (_cachedSunLight == null)
            {
                _lightSearchTimer += Time.deltaTime;
                if (_lightSearchTimer >= 1.0f)
                {
                    _lightSearchTimer = 0f;
                    var pop = FindPopulationVisuals();
                    if (pop != null && pop.sunLight != null) _cachedSunLight = pop.sunLight;
                    else
                    {
                        var l = FindFirstObjectByType<Light>();
                        if (l != null && l.type == LightType.Directional) _cachedSunLight = l.transform;
                    }
                }
            }

            if (_cachedSunLight != null)
            {
                Vector3 sunDir = -_cachedSunLight.forward;
                Vector3 planetPos = transform.position;

                if (_surfaceRenderer != null && _surfaceMpb != null)
                {
                    _surfaceMpb.SetVector(SunDirID, sunDir);
                    _surfaceMpb.SetVector(PlanetPosID, planetPos);
                    if (_cloudsObj != null)
                    {
                        float cloudUOffset = _cloudsObj.transform.localEulerAngles.y * (1f / 360f);
                        _surfaceMpb.SetFloat(CloudRotOffsetID, cloudUOffset);
                    }
                    _surfaceRenderer.SetPropertyBlock(_surfaceMpb);
                }

                if (_cloudsRenderer != null && _cloudsMpb != null)
                {
                    _cloudsMpb.SetVector(SunDirID, sunDir);
                    _cloudsMpb.SetVector(PlanetPosID, planetPos);
                    _cloudsRenderer.SetPropertyBlock(_cloudsMpb);
                }

                if (_atmosphereRenderer != null && _atmosphereMpb != null)
                {
                    _atmosphereMpb.SetVector(SunDirID, sunDir);
                    _atmosphereMpb.SetVector(PlanetPosID, planetPos);
                    _atmosphereRenderer.SetPropertyBlock(_atmosphereMpb);
                }
            }
        }
    }

    // Aggiornamento automatico in Editor quando cambi i valori
    private void OnValidate()
    {
        if (!Application.isPlaying && editorPreviewData != null)
        {
            // Delay per evitare errori durante la compilazione o il trascinamento
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () => 
            {
                if (this != null) Generate(editorPreviewData);
            };
            #endif
        }
    }

    [ContextMenu("Force Regenerate")]
    public void Regenerate()
    {
        IcosphereCreator.ClearCache();
        if (editorPreviewData != null) Generate(editorPreviewData);
    }

    public void Generate(PlanetVisualData data)
    {
        _currentData = data;

        // 1. PULIZIA
        // Rimuoviamo solo i figli creati da questo script (che iniziano con "Proc_")
        var children = new System.Collections.Generic.List<GameObject>();
        foreach (Transform child in transform)
        {
            if (child.name.StartsWith("Proc_")) children.Add(child.gameObject);
        }
        foreach (var child in children)
        {
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }

        // 2. CREAZIONE MESH (Singola mesh condivisa per Surface e Atmo; aumenta la tassellazione per i pianeti giganti)
        int effectiveResolution = data.resolution;
        if (data.radius >= 5.0f) effectiveResolution = Mathf.Max(effectiveResolution, 6);
        else if (data.radius >= 2.5f) effectiveResolution = Mathf.Max(effectiveResolution, 5);
        Mesh planetMesh = IcosphereCreator.Create(effectiveResolution);

        // 3. LAYER SUPERFICIE
        _surfaceObj = CreateLayer("Proc_Surface", data.radius, planetMesh, baseSurfaceMaterial);
        _surfaceRenderer = _surfaceObj.GetComponent<MeshRenderer>();
        ApplySurfaceProps(_surfaceRenderer, data);

        // Sincronizza l'eventuale SphereCollider sul nodo del pianeta in modo che corrisponda al raggio reale
        SphereCollider planetCollider = GetComponent<SphereCollider>();
        if (planetCollider == null && transform.parent != null)
        {
            planetCollider = transform.parent.GetComponent<SphereCollider>();
        }
        if (planetCollider != null && data.radius > 0.05f)
        {
            planetCollider.radius = data.radius;
        }

        // 4. LAYER ATMOSFERA
        if (data.hasAtmosphere)
        {
            float atmoHeight = Mathf.Max(data.atmosphereHeight, 1.01f);
            float atmoRadius = data.radius * atmoHeight;
            _atmosphereObj = CreateLayer("Proc_Atmosphere", atmoRadius, planetMesh, baseAtmosphereMaterial);
            _atmosphereRenderer = _atmosphereObj.GetComponent<MeshRenderer>();
            ApplyAtmosphereProps(_atmosphereRenderer, data);

            if (_atmosphereRenderer != null)
            {
                _atmosphereRenderer.sortingOrder = 20; // Atmosfera sopra a tutto
            }
        }
        else
        {
            _atmosphereObj = null;
            _atmosphereRenderer = null;
        }

        // 5. LAYER NUVOLE
        if (data.hasClouds && data.cloudTexture != null && baseCloudMaterial != null)
        {
            // Le nuvole usano la stessa sfera, leggermente sopra la superficie ma sotto l'atmosfera
            float cloudHeight = Mathf.Max(data.cloudHeight, 1.004f);
            float cloudRadius = data.radius * cloudHeight;
            _cloudsObj = CreateLayer("Proc_Clouds", cloudRadius, planetMesh, baseCloudMaterial);
            _cloudsRenderer = _cloudsObj.GetComponent<MeshRenderer>();
            ApplyCloudProps(_cloudsRenderer, data);

            // IMPORTANTE: sortingOrder = 12 posiziona le nuvole SOPRA la rete di emitter (10), linee (5) e città (2)
            if (_cloudsRenderer != null)
            {
                _cloudsRenderer.sortingOrder = 12;
            }

            // Aggiungiamo il componente Rotator per farle girare indipendentemente
            var cloudRotator = _cloudsObj.AddComponent<Rotator>();
            cloudRotator.rotationSpeed = new Vector3(0, data.cloudRotationSpeed, 0); 
        }
        else
        {
            _cloudsObj = null;
            _cloudsRenderer = null;
        }

        // 6. INTEGRAZIONE LUCI CITTÀ & RETE ORBITALE
        var popVisuals = FindPopulationVisuals();
        if (popVisuals != null)
        {
            popVisuals.ApplyPlanetVisualData(data);
            if (Application.isPlaying) popVisuals.RefreshLights();
        }

        // 7. SINCRONIZZAZIONE OCCLUSIONE SOLARE CON IL RAGGIO REALE DEL PIANETA
        if (SolarExposureAdapter.Instance != null)
        {
            SolarExposureAdapter.Instance.SyncPlanetRadiusFromScene();
        }
    }

    private GameObject CreateLayer(string name, float scale, Mesh mesh, Material mat)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(transform, false);
        obj.transform.localScale = Vector3.one * scale;
        
        // DontSaveInEditor evita che Unity salvi la mesh generata nel file .unity, mantenendolo leggero
        obj.hideFlags = HideFlags.DontSaveInEditor; 

        var mf = obj.AddComponent<MeshFilter>();
        mf.mesh = mesh;

        var mr = obj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;

        // Disabilita ombre su tutti i layer planetari per eliminare artefatti di shadow cascade / moiré
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        return obj;
    }

    // --- APPLICAZIONE PROPRIETÀ MATERIALI (MaterialPropertyBlock) ---

    private void ApplySurfaceProps(MeshRenderer r, PlanetVisualData d)
    {
        if (_surfaceMpb == null) _surfaceMpb = new MaterialPropertyBlock();
        _surfaceMpb.Clear();

        if (d.albedoMap) 
        {
            d.albedoMap.wrapMode = TextureWrapMode.Repeat;
            _surfaceMpb.SetTexture("_BaseMap", d.albedoMap);
        }
        if (d.normalMap) 
        {
            d.normalMap.wrapMode = TextureWrapMode.Repeat;
            _surfaceMpb.SetTexture("_BumpMap", d.normalMap);
            _surfaceMpb.SetFloat("_BumpScale", 1f);
        }
        else
        {
            _surfaceMpb.SetFloat("_BumpScale", 0f);
        }
        // Emission rimossa come da richiesta precedente, ma il codice rimane sicuro
        if (d.emissionMap) 
        {
            d.emissionMap.wrapMode = TextureWrapMode.Repeat;
            _surfaceMpb.SetTexture("_EmissionMap", d.emissionMap);
            _surfaceMpb.SetColor("_EmissionColor", Color.white);
        }
        _surfaceMpb.SetColor("_BaseColor", d.tintColor);
        _surfaceMpb.SetFloat("_PlanetRadius", Mathf.Max(0.1f, d.radius));
        _surfaceMpb.SetFloat("_IsGasGiant", d.planetType == PlanetType.GasGiant ? 1f : 0f);

        // Foschia atmosferica sul bordo (Aerial perspective)
        float effectiveHaze = (d.hasAtmosphere) ? d.surfaceHazeIntensity : 0f;
        _surfaceMpb.SetColor("_HazeColor", d.atmosphereColor);
        _surfaceMpb.SetColor("_HazeSunsetColor", d.sunsetColor);
        _surfaceMpb.SetFloat("_HazeIntensity", effectiveHaze);
        _surfaceMpb.SetFloat("_HazePower", d.surfaceHazePower);

        // Ombre proiettate dalle nuvole sulla superficie
        if (d.hasClouds && d.cloudTexture != null)
        {
            d.cloudTexture.wrapMode = TextureWrapMode.Repeat;
            _surfaceMpb.SetTexture("_CloudMap", d.cloudTexture);
            _surfaceMpb.SetFloat("_CloudShadowIntensity", d.cloudShadowIntensity);
            _surfaceMpb.SetFloat("_CloudShadowOffset", d.cloudShadowOffset);
            _surfaceMpb.SetFloat("_CloudShadowCoverage", d.cloudDensity);
        }
        else
        {
            _surfaceMpb.SetFloat("_CloudShadowIntensity", 0f);
        }

        // Riflesso speculare solare (Specular Glint su Oceani / Ghiaccio)
        if (d.hasSpecularGlint && d.specularIntensity > 0.001f)
        {
            _surfaceMpb.SetFloat("_HasSpecular", 1f);
            _surfaceMpb.SetFloat("_SpecularIntensity", d.specularIntensity);
            _surfaceMpb.SetFloat("_SpecularSmoothness", d.specularSmoothness);
            _surfaceMpb.SetColor("_SpecularColor", d.specularColor);

            if (d.specularMask != null)
            {
                d.specularMask.wrapMode = TextureWrapMode.Repeat;
                _surfaceMpb.SetTexture("_SpecularMask", d.specularMask);
                _surfaceMpb.SetFloat("_SpecularMaskMode", 0f);
            }
            else
            {
                _surfaceMpb.SetFloat("_SpecularMaskMode", 2f);
            }
        }
        else
        {
            _surfaceMpb.SetFloat("_HasSpecular", 0f);
            _surfaceMpb.SetFloat("_SpecularIntensity", 0f);
        }

        // Inizializza subito direzione luce solare se disponibile
        if (_cachedSunLight == null)
        {
            var pop = FindPopulationVisuals();
            if (pop != null && pop.sunLight != null) _cachedSunLight = pop.sunLight;
            else
            {
                var l = FindFirstObjectByType<Light>();
                if (l != null && l.type == LightType.Directional) _cachedSunLight = l.transform;
            }
        }
        if (_cachedSunLight != null)
        {
            _surfaceMpb.SetVector(SunDirID, -_cachedSunLight.forward);
            _surfaceMpb.SetVector(PlanetPosID, transform.position);
        }

        r.SetPropertyBlock(_surfaceMpb);
    }

    private void ApplyAtmosphereProps(MeshRenderer r, PlanetVisualData d)
    {
        if (_atmosphereMpb == null) _atmosphereMpb = new MaterialPropertyBlock();
        _atmosphereMpb.Clear();

        float atmoHeight = Mathf.Max(d.atmosphereHeight, 1.01f);
        _atmosphereMpb.SetColor("_BaseColor", d.atmosphereColor);
        _atmosphereMpb.SetColor("_SunsetColor", d.sunsetColor);
        _atmosphereMpb.SetFloat("_FresnelPower", d.fresnelPower);
        _atmosphereMpb.SetFloat("_AtmosphereHeight", atmoHeight);

        // Inizializza subito la direzione della luce solare se disponibile
        if (_cachedSunLight == null)
        {
            var pop = FindPopulationVisuals();
            if (pop != null && pop.sunLight != null) _cachedSunLight = pop.sunLight;
            else
            {
                var l = FindFirstObjectByType<Light>();
                if (l != null && l.type == LightType.Directional) _cachedSunLight = l.transform;
            }
        }
        if (_cachedSunLight != null)
        {
            _atmosphereMpb.SetVector(SunDirID, -_cachedSunLight.forward);
            _atmosphereMpb.SetVector(PlanetPosID, transform.position);
        }

        r.SetPropertyBlock(_atmosphereMpb);
    }

    private void ApplyCloudProps(MeshRenderer r, PlanetVisualData d)
    {
        if (_cloudsMpb == null) _cloudsMpb = new MaterialPropertyBlock();
        _cloudsMpb.Clear();

        if (d.cloudTexture) 
        {
            d.cloudTexture.wrapMode = TextureWrapMode.Repeat;
            _cloudsMpb.SetTexture("_BaseMap", d.cloudTexture);
            _cloudsMpb.SetTexture("_MainTex", d.cloudTexture);
        }
        _cloudsMpb.SetColor("_BaseColor", d.cloudColor);
        _cloudsMpb.SetColor("_CloudColor", d.cloudColor);
        _cloudsMpb.SetFloat("_CloudCoverage", d.cloudDensity);

        // Inizializza subito la direzione della luce solare se disponibile
        if (_cachedSunLight == null)
        {
            var pop = FindPopulationVisuals();
            if (pop != null && pop.sunLight != null) _cachedSunLight = pop.sunLight;
            else
            {
                var l = FindFirstObjectByType<Light>();
                if (l != null && l.type == LightType.Directional) _cachedSunLight = l.transform;
            }
        }
        if (_cachedSunLight != null)
        {
            _cloudsMpb.SetVector(SunDirID, -_cachedSunLight.forward);
            _cloudsMpb.SetVector(PlanetPosID, transform.position);
        }

        r.SetPropertyBlock(_cloudsMpb);
    }
}