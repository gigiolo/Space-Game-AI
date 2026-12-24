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
    private GameObject _bgSurfaceObj;
    private MeshRenderer _bgSurfaceRenderer;
    private GameObject _bgAtmosphereObj;
    private MeshRenderer _bgAtmosphereRenderer;
    private GameObject _bgCloudsObj;
    private MeshRenderer _bgCloudsRenderer;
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
    private MaterialPropertyBlock _bgCloudsMpb;

    private struct BodyVisualParams
    {
        public int resolution;
        public float radius;
        public Texture2D albedoMap;
        public Texture2D normalMap;
        public Texture2D emissionMap;
        public Color tintColor;
        public bool isGasGiantShader;
        public bool hasSpecularGlint;
        public Texture2D specularMask;
        public float specularIntensity;
        public float specularSmoothness;
        public Color specularColor;
        public bool hasAtmosphere;
        public Color atmosphereColor;
        public Color sunsetColor;
        public float atmosphereHeight;
        public float fresnelPower;
        public float surfaceHazeIntensity;
        public float surfaceHazePower;
        public bool hasClouds;
        public Texture2D cloudTexture;
        public Color cloudColor;
        public float cloudDensity;
        public float cloudHeight;
        public float cloudRotationSpeed;
        public float cloudShadowIntensity;
        public float cloudShadowOffset;

        public static BodyVisualParams FromVisualData(PlanetVisualData d, float radiusScale = 1f, bool isGasGiant = false)
        {
            return new BodyVisualParams
            {
                resolution = d.resolution,
                radius = Mathf.Max(0.05f, d.radius * radiusScale),
                albedoMap = d.albedoMap,
                normalMap = d.normalMap,
                emissionMap = d.emissionMap,
                tintColor = d.tintColor,
                isGasGiantShader = isGasGiant,
                hasSpecularGlint = d.hasSpecularGlint,
                specularMask = d.specularMask,
                specularIntensity = d.specularIntensity,
                specularSmoothness = d.specularSmoothness,
                specularColor = d.specularColor,
                hasAtmosphere = d.hasAtmosphere,
                atmosphereColor = d.atmosphereColor,
                sunsetColor = d.sunsetColor,
                atmosphereHeight = d.atmosphereHeight,
                fresnelPower = d.fresnelPower,
                surfaceHazeIntensity = d.surfaceHazeIntensity,
                surfaceHazePower = d.surfaceHazePower,
                hasClouds = d.hasClouds,
                cloudTexture = d.cloudTexture,
                cloudColor = d.cloudColor,
                cloudDensity = d.cloudDensity,
                cloudHeight = d.cloudHeight,
                cloudRotationSpeed = d.cloudRotationSpeed,
                cloudShadowIntensity = d.cloudShadowIntensity,
                cloudShadowOffset = d.cloudShadowOffset
            };
        }

        public static BodyVisualParams FromBackgroundConfig(BackgroundCelestialConfig bg)
        {
            return new BodyVisualParams
            {
                resolution = bg.resolution,
                radius = Mathf.Max(0.5f, bg.radius),
                albedoMap = bg.albedoMap,
                normalMap = bg.normalMap,
                emissionMap = bg.emissionMap,
                tintColor = bg.tintColor,
                isGasGiantShader = bg.isGasGiantShader,
                hasSpecularGlint = bg.hasSpecularGlint,
                specularMask = bg.specularMask,
                specularIntensity = bg.specularIntensity,
                specularSmoothness = bg.specularSmoothness,
                specularColor = bg.specularColor,
                hasAtmosphere = bg.hasAtmosphere,
                atmosphereColor = bg.atmosphereColor,
                sunsetColor = bg.sunsetColor,
                atmosphereHeight = bg.atmosphereHeight,
                fresnelPower = bg.fresnelPower,
                surfaceHazeIntensity = bg.surfaceHazeIntensity,
                surfaceHazePower = bg.surfaceHazePower,
                hasClouds = bg.hasClouds,
                cloudTexture = bg.cloudTexture,
                cloudColor = bg.cloudColor,
                cloudDensity = bg.cloudDensity,
                cloudHeight = bg.cloudHeight,
                cloudRotationSpeed = bg.cloudRotationSpeed,
                cloudShadowIntensity = bg.cloudShadowIntensity,
                cloudShadowOffset = bg.cloudShadowOffset
            };
        }
    }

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
        bool hasBackground = _bgSurfaceRenderer != null || _bgCloudsRenderer != null || _bgAtmosphereRenderer != null;
        if (hasForeground || hasBackground)
        {
            Transform sunLight = ResolveSunLight(allowPeriodicSearch: true);
            if (sunLight != null)
            {
                Vector3 sunDir = -sunLight.forward;
                if (hasForeground)
                {
                    UpdateBodyLighting(
                        transform.position,
                        _surfaceRenderer, _surfaceMpb, _surfaceObj != null ? _surfaceObj.transform : null,
                        _cloudsRenderer, _cloudsMpb, _cloudsObj != null ? _cloudsObj.transform : null,
                        _atmosphereRenderer, _atmosphereMpb,
                        sunDir);
                }

                if (_backgroundHeroObj != null && hasBackground)
                {
                    UpdateBodyLighting(
                        _backgroundHeroObj.transform.position,
                        _bgSurfaceRenderer, _bgSurfaceMpb, _bgSurfaceObj != null ? _bgSurfaceObj.transform : null,
                        _bgCloudsRenderer, _bgCloudsMpb, _bgCloudsObj != null ? _bgCloudsObj.transform : null,
                        _bgAtmosphereRenderer, _bgAtmosphereMpb,
                        sunDir);
                }
            }
        }
    }

    private void UpdateBodyLighting(
        Vector3 bodyPos,
        MeshRenderer surfaceRenderer,
        MaterialPropertyBlock surfaceMpb,
        Transform surfaceTransform,
        MeshRenderer cloudsRenderer,
        MaterialPropertyBlock cloudsMpb,
        Transform cloudsTransform,
        MeshRenderer atmosphereRenderer,
        MaterialPropertyBlock atmosphereMpb,
        Vector3 sunDir)
    {
        if (surfaceRenderer != null && surfaceMpb != null)
        {
            surfaceMpb.SetVector(SunDirID, sunDir);
            surfaceMpb.SetVector(PlanetPosID, bodyPos);
            if (cloudsTransform != null)
            {
                float surfaceYaw = surfaceTransform != null ? surfaceTransform.localEulerAngles.y : 0f;
                float cloudUOffset = (cloudsTransform.localEulerAngles.y - surfaceYaw) * (1f / 360f);
                surfaceMpb.SetFloat(CloudRotOffsetID, cloudUOffset);
            }
            surfaceRenderer.SetPropertyBlock(surfaceMpb);
        }

        if (cloudsRenderer != null && cloudsMpb != null)
        {
            cloudsMpb.SetVector(SunDirID, sunDir);
            cloudsMpb.SetVector(PlanetPosID, bodyPos);
            cloudsRenderer.SetPropertyBlock(cloudsMpb);
        }

        if (atmosphereRenderer != null && atmosphereMpb != null)
        {
            atmosphereMpb.SetVector(SunDirID, sunDir);
            atmosphereMpb.SetVector(PlanetPosID, bodyPos);
            atmosphereRenderer.SetPropertyBlock(atmosphereMpb);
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

        // 2. CREAZIONE MESH E LAYER DEL CORPO PRINCIPALE (LUNA / PIANETA)
        if (_surfaceMpb == null) _surfaceMpb = new MaterialPropertyBlock();
        if (_atmosphereMpb == null) _atmosphereMpb = new MaterialPropertyBlock();
        if (_cloudsMpb == null) _cloudsMpb = new MaterialPropertyBlock();

        BodyVisualParams fgParams = BodyVisualParams.FromVisualData(data, radiusScale: 1f, isGasGiant: false);
        int effectiveResolution = fgParams.resolution;
        if (fgParams.radius >= 5.0f) effectiveResolution = Mathf.Max(effectiveResolution, 6);
        else if (fgParams.radius >= 2.5f) effectiveResolution = Mathf.Max(effectiveResolution, 5);
        fgParams.resolution = effectiveResolution;

        BuildBodyLayers(
            transform,
            fgParams,
            "Proc_Surface",
            "Proc_Atmosphere",
            "Proc_Clouds",
            20,
            12,
            0f,
            _surfaceMpb,
            _atmosphereMpb,
            _cloudsMpb,
            out _surfaceObj,
            out _surfaceRenderer,
            out _atmosphereObj,
            out _atmosphereRenderer,
            out _cloudsObj,
            out _cloudsRenderer);

        if (_atmosphereRenderer != null) _atmosphereRenderer.sortingOrder = 20;
        if (_cloudsRenderer != null) _cloudsRenderer.sortingOrder = 12;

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
            Light fallback = null;
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null || !l.enabled || l.type != LightType.Directional) continue;
                if (l.gameObject.name == "Sun_Light")
                {
                    _cachedSunLight = l.transform;
                    return _cachedSunLight;
                }
                if (fallback == null) fallback = l;
            }
            if (fallback != null)
            {
                _cachedSunLight = fallback.transform;
            }
        }
        return _cachedSunLight;
    }

    private void GenerateBackgroundHero(PlanetVisualData data)
    {
        _backgroundHeroObj = null;
        _bgSurfaceObj = null;
        _bgSurfaceRenderer = null;
        _bgAtmosphereObj = null;
        _bgAtmosphereRenderer = null;
        _bgCloudsObj = null;
        _bgCloudsRenderer = null;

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

        BodyVisualParams bgParams;
        if (bg.mode == BackgroundCelestialMode.VisualDataAsset)
        {
            if (bg.backgroundVisualAsset == null)
            {
                Debug.LogWarning("[PlanetGenerator] BackgroundCelestialMode.VisualDataAsset attivo ma backgroundVisualAsset non assegnato.");
                return;
            }
            bgParams = BodyVisualParams.FromVisualData(
                bg.backgroundVisualAsset,
                Mathf.Max(0.1f, bg.visualAssetScaleMultiplier),
                bg.isGasGiantShader);
        }
        else
        {
            bgParams = BodyVisualParams.FromBackgroundConfig(bg);
        }

        if (_bgSurfaceMpb == null) _bgSurfaceMpb = new MaterialPropertyBlock();
        if (_bgAtmosphereMpb == null) _bgAtmosphereMpb = new MaterialPropertyBlock();
        if (_bgCloudsMpb == null) _bgCloudsMpb = new MaterialPropertyBlock();

        BuildBodyLayers(
            _backgroundHeroObj.transform,
            bgParams,
            "Proc_BgSurface",
            "Proc_BgAtmosphere",
            "Proc_BgClouds",
            -2,
            -3,
            bg.spinSpeed,
            _bgSurfaceMpb,
            _bgAtmosphereMpb,
            _bgCloudsMpb,
            out _bgSurfaceObj,
            out _bgSurfaceRenderer,
            out _bgAtmosphereObj,
            out _bgAtmosphereRenderer,
            out _bgCloudsObj,
            out _bgCloudsRenderer);

        if (bg.enableRing)
        {
            CreateBackgroundRing(_backgroundHeroObj.transform, bgParams.radius, bg);
        }
    }

    private void BuildBodyLayers(
        Transform parent,
        BodyVisualParams p,
        string surfaceName,
        string atmosphereName,
        string cloudsName,
        int atmosphereSortingOrder,
        int cloudsSortingOrder,
        float surfaceSpinSpeed,
        MaterialPropertyBlock surfaceMpb,
        MaterialPropertyBlock atmosphereMpb,
        MaterialPropertyBlock cloudsMpb,
        out GameObject surfaceObj,
        out MeshRenderer surfaceRenderer,
        out GameObject atmosphereObj,
        out MeshRenderer atmosphereRenderer,
        out GameObject cloudsObj,
        out MeshRenderer cloudsRenderer)
    {
        Mesh bodyMesh = IcosphereCreator.Create(Mathf.Clamp(p.resolution, 2, 6));
        Vector3 bodyPos = parent.position;

        surfaceObj = CreateLayerOnParent(parent, surfaceName, p.radius, bodyMesh, baseSurfaceMaterial);
        surfaceRenderer = surfaceObj.GetComponent<MeshRenderer>();
        if (Mathf.Abs(surfaceSpinSpeed) > 0.001f)
        {
            var rot = surfaceObj.AddComponent<Rotator>();
            rot.rotationSpeed = new Vector3(0f, surfaceSpinSpeed, 0f);
        }
        ConfigureSurfaceMpb(surfaceMpb, surfaceRenderer, p, bodyPos);

        if (p.hasAtmosphere && baseAtmosphereMaterial != null)
        {
            float atmoHeight = Mathf.Max(p.atmosphereHeight, 1.01f);
            atmosphereObj = CreateLayerOnParent(parent, atmosphereName, p.radius * atmoHeight, bodyMesh, baseAtmosphereMaterial);
            atmosphereRenderer = atmosphereObj.GetComponent<MeshRenderer>();
            ConfigureAtmosphereMpb(atmosphereMpb, atmosphereRenderer, p, atmoHeight, bodyPos);
            if (atmosphereRenderer != null)
            {
                atmosphereRenderer.sortingOrder = atmosphereSortingOrder;
            }
        }
        else
        {
            atmosphereObj = null;
            atmosphereRenderer = null;
        }

        if (p.hasClouds && p.cloudTexture != null && baseCloudMaterial != null)
        {
            float cloudHeight = Mathf.Max(p.cloudHeight, 1.004f);
            cloudsObj = CreateLayerOnParent(parent, cloudsName, p.radius * cloudHeight, bodyMesh, baseCloudMaterial);
            cloudsRenderer = cloudsObj.GetComponent<MeshRenderer>();
            ConfigureCloudMpb(cloudsMpb, cloudsRenderer, p, bodyPos);
            if (cloudsRenderer != null)
            {
                cloudsRenderer.sortingOrder = cloudsSortingOrder;
            }

            var cloudRotator = cloudsObj.AddComponent<Rotator>();
            cloudRotator.rotationSpeed = new Vector3(0f, p.cloudRotationSpeed, 0f);
        }
        else
        {
            cloudsObj = null;
            cloudsRenderer = null;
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

    private void ConfigureSurfaceMpb(
        MaterialPropertyBlock mpb,
        MeshRenderer r,
        BodyVisualParams p,
        Vector3 planetPosition)
    {
        if (r == null) return;
        mpb.Clear();

        if (p.albedoMap)
        {
            p.albedoMap.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_BaseMap", p.albedoMap);
        }
        if (p.normalMap)
        {
            p.normalMap.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_BumpMap", p.normalMap);
            mpb.SetFloat("_BumpScale", 1f);
        }
        else
        {
            mpb.SetFloat("_BumpScale", 0f);
        }
        if (p.emissionMap)
        {
            p.emissionMap.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_EmissionMap", p.emissionMap);
            mpb.SetColor("_EmissionColor", Color.white);
        }
        mpb.SetColor("_BaseColor", p.tintColor);
        mpb.SetFloat("_PlanetRadius", Mathf.Max(0.1f, p.radius));
        mpb.SetFloat("_IsGasGiant", p.isGasGiantShader ? 1f : 0f);

        float effectiveHaze = p.hasAtmosphere ? p.surfaceHazeIntensity : 0f;
        mpb.SetColor("_HazeColor", p.atmosphereColor);
        mpb.SetColor("_HazeSunsetColor", p.sunsetColor);
        mpb.SetFloat("_HazeIntensity", effectiveHaze);
        mpb.SetFloat("_HazePower", p.surfaceHazePower);

        if (p.hasClouds && p.cloudTexture != null)
        {
            p.cloudTexture.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_CloudMap", p.cloudTexture);
            mpb.SetFloat("_CloudShadowIntensity", p.cloudShadowIntensity);
            mpb.SetFloat("_CloudShadowOffset", p.cloudShadowOffset);
            mpb.SetFloat("_CloudShadowCoverage", p.cloudDensity);
        }
        else
        {
            mpb.SetFloat("_CloudShadowIntensity", 0f);
        }

        if (p.hasSpecularGlint && p.specularIntensity > 0.001f)
        {
            mpb.SetFloat("_HasSpecular", 1f);
            mpb.SetFloat("_SpecularIntensity", p.specularIntensity);
            mpb.SetFloat("_SpecularSmoothness", p.specularSmoothness);
            mpb.SetColor("_SpecularColor", p.specularColor);

            if (p.specularMask != null)
            {
                p.specularMask.wrapMode = TextureWrapMode.Repeat;
                mpb.SetTexture("_SpecularMask", p.specularMask);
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

    private void ConfigureAtmosphereMpb(
        MaterialPropertyBlock mpb,
        MeshRenderer r,
        BodyVisualParams p,
        float atmoHeight,
        Vector3 planetPosition)
    {
        if (r == null) return;
        mpb.Clear();

        mpb.SetColor("_BaseColor", p.atmosphereColor);
        mpb.SetColor("_SunsetColor", p.sunsetColor);
        mpb.SetFloat("_FresnelPower", p.fresnelPower);
        mpb.SetFloat("_AtmosphereHeight", atmoHeight);

        Transform sunLight = ResolveSunLight(allowPeriodicSearch: false);
        if (sunLight != null)
        {
            mpb.SetVector(SunDirID, -sunLight.forward);
            mpb.SetVector(PlanetPosID, planetPosition);
        }

        r.SetPropertyBlock(mpb);
    }

    private void ConfigureCloudMpb(
        MaterialPropertyBlock mpb,
        MeshRenderer r,
        BodyVisualParams p,
        Vector3 planetPosition)
    {
        if (r == null) return;
        mpb.Clear();

        if (p.cloudTexture)
        {
            p.cloudTexture.wrapMode = TextureWrapMode.Repeat;
            mpb.SetTexture("_BaseMap", p.cloudTexture);
            mpb.SetTexture("_MainTex", p.cloudTexture);
        }
        mpb.SetColor("_BaseColor", p.cloudColor);
        mpb.SetColor("_CloudColor", p.cloudColor);
        mpb.SetFloat("_CloudCoverage", p.cloudDensity);

        Transform sunLight = ResolveSunLight(allowPeriodicSearch: false);
        if (sunLight != null)
        {
            mpb.SetVector(SunDirID, -sunLight.forward);
            mpb.SetVector(PlanetPosID, planetPosition);
        }

        r.SetPropertyBlock(mpb);
    }
}