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
    private GameObject _backgroundHeroObj;
    private MeshRenderer _bgSurfaceRenderer;
    private MeshRenderer _bgAtmosphereRenderer;
    private Transform _cachedSunLight;
    private float _lightSearchTimer = 1.0f;
    
    private PlanetVisualData _currentData;

    public float CurrentRadius => _currentData != null ? _currentData.radius : 1.0f;
    public Transform SurfaceTransform => _surfaceObj != null ? _surfaceObj.transform : null;
    public Transform BackgroundHeroTransform => _backgroundHeroObj != null ? _backgroundHeroObj.transform : null;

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
    private MaterialPropertyBlock _bgSurfaceMpb;
    private MaterialPropertyBlock _bgAtmosphereMpb;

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
        bool hasForeground = _surfaceRenderer != null || _cloudsRenderer != null || _atmosphereRenderer != null;
        bool hasBackground = _bgSurfaceRenderer != null || _bgAtmosphereRenderer != null;
        if (hasForeground || hasBackground)
        {
            Transform sunLight = ResolveSunLight(allowPeriodicSearch: true);
            if (sunLight != null)
            {
                Vector3 sunDir = -sunLight.forward;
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

                if (_backgroundHeroObj != null)
                {
                    Vector3 bgPos = _backgroundHeroObj.transform.position;
                    if (_bgSurfaceRenderer != null && _bgSurfaceMpb != null)
                    {
                        _bgSurfaceMpb.SetVector(SunDirID, sunDir);
                        _bgSurfaceMpb.SetVector(PlanetPosID, bgPos);
                        _bgSurfaceRenderer.SetPropertyBlock(_bgSurfaceMpb);
                    }

                    if (_bgAtmosphereRenderer != null && _bgAtmosphereMpb != null)
                    {
                        _bgAtmosphereMpb.SetVector(SunDirID, sunDir);
                        _bgAtmosphereMpb.SetVector(PlanetPosID, bgPos);
                        _bgAtmosphereRenderer.SetPropertyBlock(_bgAtmosphereMpb);
                    }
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

        // 6. CORPO CELESTE GIGANTE SULLO SFONDO (Luna -> Gigante Gassoso / End-Game -> Stella o Buco Nero)
        GenerateBackgroundHero(data);

        // 7. INTEGRAZIONE LUCI CITTÀ & RETE ORBITALE
        var popVisuals = FindPopulationVisuals();
        if (popVisuals != null)
        {
            popVisuals.ApplyPlanetVisualData(data);
            if (Application.isPlaying) popVisuals.RefreshLights();
        }

        // 8. SINCRONIZZAZIONE OCCLUSIONE SOLARE CON IL RAGGIO REALE DEL PIANETA
        if (SolarExposureAdapter.Instance != null)
        {
            SolarExposureAdapter.Instance.SyncPlanetRadiusFromScene();
        }
    }

    private Transform ResolveSunLight(bool allowPeriodicSearch)
    {
        if (_cachedSunLight != null) return _cachedSunLight;

        if (allowPeriodicSearch)
        {
            _lightSearchTimer += Time.deltaTime;
            if (_lightSearchTimer < 1.0f) return null;
            _lightSearchTimer = 0f;
        }

        var pop = FindPopulationVisuals();
        if (pop != null && pop.sunLight != null)
        {
            _cachedSunLight = pop.sunLight;
        }
        else
        {
            var l = FindFirstObjectByType<Light>();
            if (l != null && l.type == LightType.Directional)
            {
                _cachedSunLight = l.transform;
            }
        }
        return _cachedSunLight;
    }

    private void GenerateBackgroundHero(PlanetVisualData data)
    {
        _backgroundHeroObj = null;
        _bgSurfaceRenderer = null;
        _bgAtmosphereRenderer = null;

        if (data == null || data.backgroundHero == null || data.backgroundHero.mode == BackgroundCelestialMode.None)
        {
            return;
        }

        BackgroundCelestialConfig bg = data.backgroundHero;

        _backgroundHeroObj = new GameObject("Proc_BackgroundHero");
        _backgroundHeroObj.transform.SetParent(transform, false);
        _backgroundHeroObj.transform.localPosition = bg.worldOffset;
        _backgroundHeroObj.transform.localRotation = Quaternion.Euler(bg.rotationEuler);
        _backgroundHeroObj.hideFlags = HideFlags.DontSaveInEditor;

        if (bg.mode == BackgroundCelestialMode.CustomPrefab)
        {
            if (bg.customPrefab != null)
            {
                GameObject customInst = Instantiate(bg.customPrefab, _backgroundHeroObj.transform, false);
                customInst.name = "Proc_BgCustomHero";
                customInst.transform.localPosition = Vector3.zero;
                customInst.transform.localRotation = Quaternion.identity;
                customInst.transform.localScale = Vector3.one * Mathf.Max(0.01f, bg.customPrefabScale);
                customInst.hideFlags = HideFlags.DontSaveInEditor;
            }
            return;
        }

        float bgRadius = Mathf.Max(0.5f, bg.radius);
        Mesh bgMesh = IcosphereCreator.Create(Mathf.Clamp(bg.resolution, 2, 6));

        GameObject bgSurface = CreateLayerOnParent(_backgroundHeroObj.transform, "Proc_BgSurface", bgRadius, bgMesh, baseSurfaceMaterial);
        _bgSurfaceRenderer = bgSurface.GetComponent<MeshRenderer>();
        if (Mathf.Abs(bg.spinSpeed) > 0.001f)
        {
            var rot = bgSurface.AddComponent<Rotator>();
            rot.rotationSpeed = new Vector3(0f, bg.spinSpeed, 0f);
        }

        if (_bgSurfaceMpb == null) _bgSurfaceMpb = new MaterialPropertyBlock();
        ConfigureSurfaceMpb(
            _bgSurfaceMpb,
            _bgSurfaceRenderer,
            bg.albedoMap,
            null,
            null,
            bg.tintColor,
            bgRadius,
            bg.isGasGiantShader,
            bg.hasAtmosphere,
            bg.atmosphereColor,
            bg.sunsetColor,
            bg.surfaceHazeIntensity,
            bg.surfaceHazePower,
            false,
            null,
            0f,
            0f,
            0f,
            false,
            0f,
            0.5f,
            Color.white,
            null,
            _backgroundHeroObj.transform.position);

        if (bg.hasAtmosphere && baseAtmosphereMaterial != null)
        {
            float atmoHeight = Mathf.Max(bg.atmosphereHeight, 1.01f);
            GameObject bgAtmo = CreateLayerOnParent(_backgroundHeroObj.transform, "Proc_BgAtmosphere", bgRadius * atmoHeight, bgMesh, baseAtmosphereMaterial);
            _bgAtmosphereRenderer = bgAtmo.GetComponent<MeshRenderer>();
            if (_bgAtmosphereRenderer != null)
            {
                _bgAtmosphereRenderer.sortingOrder = -2;
            }
            if (_bgAtmosphereMpb == null) _bgAtmosphereMpb = new MaterialPropertyBlock();
            ConfigureAtmosphereMpb(
                _bgAtmosphereMpb,
                _bgAtmosphereRenderer,
                bg.atmosphereColor,
                bg.sunsetColor,
                bg.fresnelPower,
                atmoHeight,
                _backgroundHeroObj.transform.position);
        }

        if (bg.enableRing)
        {
            CreateBackgroundRing(_backgroundHeroObj.transform, bgRadius, bg);
        }
    }

    private void CreateBackgroundRing(Transform heroRoot, float bgRadius, BackgroundCelestialConfig bg)
    {
        GameObject ringObj = null;
        if (bg.ringPrefab != null)
        {
            ringObj = Instantiate(bg.ringPrefab, heroRoot, false);
        }
        else
        {
            GameObject resPrefab = Resources.Load<GameObject>("PlanetaryRing_Asteroids");
            if (resPrefab != null)
            {
                ringObj = Instantiate(resPrefab, heroRoot, false);
            }
        }

        if (ringObj == null)
        {
            ringObj = new GameObject("Proc_BgRing");
            ringObj.transform.SetParent(heroRoot, false);
            GameObject disk = new GameObject("RingDisk");
            disk.transform.SetParent(ringObj.transform, false);
            disk.AddComponent<MeshFilter>();
            var mr = disk.AddComponent<MeshRenderer>();
            Shader ringShader = Shader.Find("SpaceGame/PlanetaryRing");
            if (ringShader != null)
            {
                mr.sharedMaterial = new Material(ringShader);
            }
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        ringObj.name = "Proc_BgRing";
        ringObj.transform.localPosition = Vector3.zero;
        ringObj.transform.localRotation = Quaternion.identity;
        ringObj.transform.localScale = Vector3.one;
        ringObj.hideFlags = HideFlags.DontSaveInEditor;

        PlanetaryRingController ringCtrl = ringObj.GetComponent<PlanetaryRingController>();
        if (ringCtrl == null)
        {
            ringCtrl = ringObj.AddComponent<PlanetaryRingController>();
        }

        ringCtrl.EnsureComponents();
        ringCtrl.planetTarget = heroRoot;
        ringCtrl.autoMatchPlanetRadius = false;
        ringCtrl.enableAsteroidParticles = false;

        if (bg.ringPrefab == null)
        {
            ringCtrl.ApplyPreset(bg.ringPreset);
        }

        ringCtrl.planetRadius = bgRadius;
        ringCtrl.innerRadiusMultiplier = Mathf.Max(1.05f, bg.ringInnerMultiplier);
        ringCtrl.outerRadiusMultiplier = Mathf.Max(ringCtrl.innerRadiusMultiplier + 0.1f, bg.ringOuterMultiplier);
        ringCtrl.innerRadius = bgRadius * ringCtrl.innerRadiusMultiplier;
        ringCtrl.outerRadius = bgRadius * ringCtrl.outerRadiusMultiplier;
        ringCtrl.ringTilt = bg.ringTilt;
        ringCtrl.RingSortingOrder = -1;
        ringCtrl.CheckRebuildMesh();
        ringCtrl.UpdateShaderProperties();
        ringCtrl.ApplySortingOrder();
    }

    private GameObject CreateLayer(string name, float scale, Mesh mesh, Material mat)
    {
        return CreateLayerOnParent(transform, name, scale, mesh, mat);
    }

    private GameObject CreateLayerOnParent(Transform parent, string name, float scale, Mesh mesh, Material mat)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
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
        ConfigureSurfaceMpb(
            _surfaceMpb,
            r,
            d.albedoMap,
            d.normalMap,
            d.emissionMap,
            d.tintColor,
            d.radius,
            false,
            d.hasAtmosphere,
            d.atmosphereColor,
            d.sunsetColor,
            d.surfaceHazeIntensity,
            d.surfaceHazePower,
            d.hasClouds,
            d.cloudTexture,
            d.cloudShadowIntensity,
            d.cloudShadowOffset,
            d.cloudDensity,
            d.hasSpecularGlint,
            d.specularIntensity,
            d.specularSmoothness,
            d.specularColor,
            d.specularMask,
            transform.position);
    }

    private void ConfigureSurfaceMpb(
        MaterialPropertyBlock mpb,
        MeshRenderer r,
        Texture2D albedoMap,
        Texture2D normalMap,
        Texture2D emissionMap,
        Color tintColor,
        float planetRadius,
        bool isGasGiantShader,
        bool hasAtmosphere,
        Color atmosphereColor,
        Color sunsetColor,
        float surfaceHazeIntensity,
        float surfaceHazePower,
        bool hasClouds,
        Texture2D cloudTexture,
        float cloudShadowIntensity,
        float cloudShadowOffset,
        float cloudDensity,
        bool hasSpecularGlint,
        float specularIntensity,
        float specularSmoothness,
        Color specularColor,
        Texture2D specularMask,
        Vector3 planetPosition)
    {
        if (r == null) return;
        mpb.Clear();

        if (albedoMap)
        {
            albedoMap.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_BaseMap", albedoMap);
        }
        if (normalMap)
        {
            normalMap.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_BumpMap", normalMap);
            mpb.SetFloat("_BumpScale", 1f);
        }
        else
        {
            mpb.SetFloat("_BumpScale", 0f);
        }
        if (emissionMap)
        {
            emissionMap.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_EmissionMap", emissionMap);
            mpb.SetColor("_EmissionColor", Color.white);
        }
        mpb.SetColor("_BaseColor", tintColor);
        mpb.SetFloat("_PlanetRadius", Mathf.Max(0.1f, planetRadius));
        mpb.SetFloat("_IsGasGiant", isGasGiantShader ? 1f : 0f);

        float effectiveHaze = hasAtmosphere ? surfaceHazeIntensity : 0f;
        mpb.SetColor("_HazeColor", atmosphereColor);
        mpb.SetColor("_HazeSunsetColor", sunsetColor);
        mpb.SetFloat("_HazeIntensity", effectiveHaze);
        mpb.SetFloat("_HazePower", surfaceHazePower);

        if (hasClouds && cloudTexture != null)
        {
            cloudTexture.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_CloudMap", cloudTexture);
            mpb.SetFloat("_CloudShadowIntensity", cloudShadowIntensity);
            mpb.SetFloat("_CloudShadowOffset", cloudShadowOffset);
            mpb.SetFloat("_CloudShadowCoverage", cloudDensity);
        }
        else
        {
            mpb.SetFloat("_CloudShadowIntensity", 0f);
        }

        if (hasSpecularGlint && specularIntensity > 0.001f)
        {
            mpb.SetFloat("_HasSpecular", 1f);
            mpb.SetFloat("_SpecularIntensity", specularIntensity);
            mpb.SetFloat("_SpecularSmoothness", specularSmoothness);
            mpb.SetColor("_SpecularColor", specularColor);

            if (specularMask != null)
            {
                specularMask.wrapMode = TextureWrapMode.Repeat;
                mpb.SetTexture("_SpecularMask", specularMask);
                mpb.SetFloat("_SpecularMaskMode", 0f);
            }
            else
            {
                mpb.SetFloat("_SpecularMaskMode", 2f);
            }
        }
        else
        {
            mpb.SetFloat("_HasSpecular", 0f);
            mpb.SetFloat("_SpecularIntensity", 0f);
        }

        Transform sunLight = ResolveSunLight(allowPeriodicSearch: false);
        if (sunLight != null)
        {
            mpb.SetVector(SunDirID, -sunLight.forward);
            mpb.SetVector(PlanetPosID, planetPosition);
        }

        r.SetPropertyBlock(mpb);
    }

    private void ApplyAtmosphereProps(MeshRenderer r, PlanetVisualData d)
    {
        if (_atmosphereMpb == null) _atmosphereMpb = new MaterialPropertyBlock();
        float atmoHeight = Mathf.Max(d.atmosphereHeight, 1.01f);
        ConfigureAtmosphereMpb(
            _atmosphereMpb,
            r,
            d.atmosphereColor,
            d.sunsetColor,
            d.fresnelPower,
            atmoHeight,
            transform.position);
    }

    private void ConfigureAtmosphereMpb(
        MaterialPropertyBlock mpb,
        MeshRenderer r,
        Color atmosphereColor,
        Color sunsetColor,
        float fresnelPower,
        float atmoHeight,
        Vector3 planetPosition)
    {
        if (r == null) return;
        mpb.Clear();

        mpb.SetColor("_BaseColor", atmosphereColor);
        mpb.SetColor("_SunsetColor", sunsetColor);
        mpb.SetFloat("_FresnelPower", fresnelPower);
        mpb.SetFloat("_AtmosphereHeight", atmoHeight);

        Transform sunLight = ResolveSunLight(allowPeriodicSearch: false);
        if (sunLight != null)
        {
            mpb.SetVector(SunDirID, -sunLight.forward);
            mpb.SetVector(PlanetPosID, planetPosition);
        }

        r.SetPropertyBlock(mpb);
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

        Transform sunLight = ResolveSunLight(allowPeriodicSearch: false);
        if (sunLight != null)
        {
            _cloudsMpb.SetVector(SunDirID, -sunLight.forward);
            _cloudsMpb.SetVector(PlanetPosID, transform.position);
        }

        r.SetPropertyBlock(_cloudsMpb);
    }
}