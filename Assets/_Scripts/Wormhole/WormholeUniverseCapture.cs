using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Cattura dinamicamente in due RenderTexture cubiche (CubemapA e CubemapB):
/// - Universo A (partenza): SkySphere A + BrightStars + Pianeta di partenza reale
/// - Universo B (destinazione): SkySphere B + BrightStars + Pianeta di arrivo reale 3D
///
/// La stazione orbitale e il wormhole vengono esclusi durante la cattura.
/// Tutte le modifiche temporanee necessarie per il rendering di Universo B vengono
/// ripristinate nello stesso frame in blocco try/finally senza alcuno stacco visivo.
/// </summary>
public class WormholeUniverseCapture : MonoBehaviour
{
    public const int DefaultCubemapResolution = 1024;
    public const int MobileEcoCubemapResolution = 512;

    private static readonly int BaseMapID = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexID = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");
    private static readonly int NebulaColorID = Shader.PropertyToID("_NebulaColor");

    [SerializeField] private int cubemapResolution = DefaultCubemapResolution;

    private RenderTexture _cubemapA;
    private RenderTexture _cubemapB;
    private Camera _captureCamera;

    public RenderTexture CubemapA => _cubemapA;
    public RenderTexture CubemapB => _cubemapB;
    public int CubemapResolution => cubemapResolution;

    public void Initialize(int resolution = DefaultCubemapResolution)
    {
        int clamped = Mathf.ClosestPowerOfTwo(Mathf.Clamp(resolution, 128, 2048));
        if (_cubemapA != null && _cubemapB != null && cubemapResolution == clamped)
        {
            return;
        }

        cubemapResolution = clamped;
        ReleaseCubemaps();

        RenderTextureFormat rtFormat = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
            ? RenderTextureFormat.ARGBHalf
            : RenderTextureFormat.DefaultHDR;

        if (!SystemInfo.SupportsRenderTextureFormat(rtFormat))
        {
            rtFormat = RenderTextureFormat.Default;
        }

        _cubemapA = CreateCubemapRT("Wormhole_CubemapUniverseA", cubemapResolution, rtFormat);
        _cubemapB = CreateCubemapRT("Wormhole_CubemapUniverseB", cubemapResolution, rtFormat);

        EnsureCaptureCamera();
    }

    private static RenderTexture CreateCubemapRT(string rtName, int size, RenderTextureFormat format)
    {
        RenderTexture rt = new RenderTexture(size, size, 16, format);
        rt.name = rtName;
        rt.dimension = TextureDimension.Cube;
        rt.useMipMap = true;
        rt.autoGenerateMips = true;
        rt.filterMode = FilterMode.Trilinear;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.Create();
        return rt;
    }

    private void EnsureCaptureCamera()
    {
        if (_captureCamera != null) return;

        GameObject camGO = new GameObject("Wormhole_CaptureCamera");
        camGO.transform.SetParent(transform, false);
        _captureCamera = camGO.AddComponent<Camera>();
        _captureCamera.enabled = false;
        _captureCamera.clearFlags = CameraClearFlags.SolidColor;
        _captureCamera.backgroundColor = Color.black;
        _captureCamera.nearClipPlane = 0.05f;
        _captureCamera.farClipPlane = 4500f;
        _captureCamera.allowHDR = true;
        _captureCamera.allowMSAA = false;

        int uiLayer = LayerMask.NameToLayer("UI");
        _captureCamera.cullingMask = uiLayer >= 0 ? ~(1 << uiLayer) : ~0;
    }

    /// <summary>
    /// Cattura nello stesso frame CubemapA (da capturePosA) e CubemapB (da capturePosB con il vero Pianeta B).
    /// </summary>
    public bool CaptureDualUniverses(
        Vector3 capturePosA,
        Vector3 capturePosB,
        Vector3 planetPos,
        GameObject departurePlanetObj,
        PlanetVisualData departureVisualData,
        int departurePlanetIndex,
        PlanetVisualData arrivalVisualData,
        int arrivalPlanetIndex,
        OrbitalStructure station,
        GameObject activeWormholeObj)
    {
        Initialize(cubemapResolution);
        if (_captureCamera == null || _cubemapA == null || _cubemapB == null)
        {
            return false;
        }

        // Raccogli renderer da nascondere temporaneamente (stazione, wormhole, space dust, corona billboard)
        var disabledRenderers = new List<(Renderer r, bool prevEnabled)>();
        HideHierarchyRenderers(station != null ? station.gameObject : null, disabledRenderers);
        HideHierarchyRenderers(activeWormholeObj, disabledRenderers);

        var bgCtrl = SpaceTransitBackgroundController.Instance;
        if (bgCtrl != null && bgCtrl.SpaceDustParticles != null)
        {
            HideHierarchyRenderers(bgCtrl.SpaceDustParticles.gameObject, disabledRenderers);
        }

        SunHaloController sunHalo = FindFirstObjectByType<SunHaloController>(FindObjectsInactive.Exclude);
        if (sunHalo != null)
        {
            HideHierarchyRenderers(sunHalo.gameObject, disabledRenderers);
        }
        else
        {
            GameObject sunCorona = GameObject.Find("Sun_Corona");
            if (sunCorona != null) HideHierarchyRenderers(sunCorona, disabledRenderers);
        }

        SolarExposureAdapter solarAdapter = SolarExposureAdapter.Instance;
        if (solarAdapter != null)
        {
            solarAdapter.SetExternalSuppression(true);
        }

        // Gestione esposizione stelle / SkySphere durante la cattura (sempre piena esposizione non abbagliata)
        BrightStarsLayerController brightStars = FindFirstObjectByType<BrightStarsLayerController>(FindObjectsInactive.Include);
        float prevStarExposure = brightStars != null ? brightStars.Exposure : 1f;

        Transform skyTransform = bgCtrl != null && bgCtrl.SkySphereTransform != null
            ? bgCtrl.SkySphereTransform
            : GameObject.Find("SkySphere")?.transform;
        MeshRenderer skyRenderer = bgCtrl != null && bgCtrl.SkyRenderer != null
            ? bgCtrl.SkyRenderer
            : (skyTransform != null ? skyTransform.GetComponent<MeshRenderer>() : null);

        Material skyMat = skyRenderer != null ? (Application.isPlaying ? skyRenderer.material : skyRenderer.sharedMaterial) : null;
        Texture prevSkyBaseMap = (skyMat != null && skyMat.HasProperty(BaseMapID)) ? skyMat.GetTexture(BaseMapID) : null;
        Texture prevSkyMainTex = (skyMat != null && skyMat.HasProperty(MainTexID)) ? skyMat.GetTexture(MainTexID) : null;
        Color prevSkyBaseColor = (skyMat != null && skyMat.HasProperty(BaseColorID)) ? skyMat.GetColor(BaseColorID) : Color.white;
        Color prevSkyNebulaColor = (skyMat != null && skyMat.HasProperty(NebulaColorID)) ? skyMat.GetColor(NebulaColorID) : Color.white;
        Quaternion prevSkyRot = skyTransform != null ? skyTransform.rotation : Quaternion.identity;

        bool prevDepartureActive = departurePlanetObj != null && departurePlanetObj.activeSelf;
        GameObject tempArrivalPlanet = null;

        try
        {
            if (brightStars != null)
            {
                brightStars.SetExposure(1.0f);
            }

            if (skyMat != null)
            {
                if (skyMat.HasProperty(BaseColorID))
                {
                    Color captureBase = solarAdapter != null
                        ? solarAdapter.OriginalBaseColor
                        : (prevSkyBaseColor.maxColorComponent < 0.5f ? Color.white : prevSkyBaseColor);
                    skyMat.SetColor(BaseColorID, captureBase);
                }
                if (skyMat.HasProperty(NebulaColorID))
                {
                    Color departureTint = departureVisualData != null
                        ? departureVisualData.GetEffectiveSkyTint()
                        : (solarAdapter != null ? solarAdapter.OriginalNebulaColor : Color.white);
                    skyMat.SetColor(NebulaColorID, departureTint);
                }
            }

            // 1. CATTURA UNIVERSO A (partenza)
            _captureCamera.transform.position = capturePosA;
            _captureCamera.transform.rotation = Quaternion.identity;
            bool okA = _captureCamera.RenderToCubemap(_cubemapA);

            // 2. CATTURA UNIVERSO B (destinazione con il vero Pianeta 3D B + Skybox B)
            if (departurePlanetObj != null)
            {
                departurePlanetObj.SetActive(false);
            }

            if (arrivalVisualData != null)
            {
                PlanetGenerator sourceGen = departurePlanetObj != null
                    ? departurePlanetObj.GetComponentInChildren<PlanetGenerator>(true)
                    : null;
                if (sourceGen == null)
                {
                    sourceGen = FindFirstObjectByType<PlanetGenerator>(FindObjectsInactive.Include);
                }

                if (sourceGen != null)
                {
                    tempArrivalPlanet = new GameObject("Wormhole_TempCapturePlanetB");
                    tempArrivalPlanet.transform.position = planetPos;
                    tempArrivalPlanet.transform.rotation = departurePlanetObj != null
                        ? departurePlanetObj.transform.rotation
                        : Quaternion.identity;

                    PlanetGenerator tempGen = tempArrivalPlanet.AddComponent<PlanetGenerator>();
                    tempGen.baseSurfaceMaterial = sourceGen.baseSurfaceMaterial;
                    tempGen.baseAtmosphereMaterial = sourceGen.baseAtmosphereMaterial;
                    tempGen.baseCloudMaterial = sourceGen.baseCloudMaterial;
                    tempGen.Generate(arrivalVisualData);
                }
            }

            ApplySkyVisualsDirect(skyTransform, skyMat, arrivalVisualData, arrivalPlanetIndex, prevSkyRot);

            _captureCamera.transform.position = capturePosB;
            _captureCamera.transform.rotation = Quaternion.identity;
            bool okB = _captureCamera.RenderToCubemap(_cubemapB);

            return okA && okB;
        }
        finally
        {
            if (tempArrivalPlanet != null)
            {
                tempArrivalPlanet.SetActive(false);
                if (Application.isPlaying) Destroy(tempArrivalPlanet);
                else DestroyImmediate(tempArrivalPlanet);
            }

            if (departurePlanetObj != null)
            {
                departurePlanetObj.SetActive(prevDepartureActive);
            }

            if (SolarExposureAdapter.Instance != null)
            {
                SolarExposureAdapter.Instance.SyncPlanetRadiusFromScene();
            }

            if (skyTransform != null)
            {
                skyTransform.rotation = prevSkyRot;
            }
            if (skyMat != null)
            {
                if (skyMat.HasProperty(BaseMapID)) skyMat.SetTexture(BaseMapID, prevSkyBaseMap);
                if (skyMat.HasProperty(MainTexID)) skyMat.SetTexture(MainTexID, prevSkyMainTex);
                if (skyMat.HasProperty(BaseColorID)) skyMat.SetColor(BaseColorID, prevSkyBaseColor);
                if (skyMat.HasProperty(NebulaColorID)) skyMat.SetColor(NebulaColorID, prevSkyNebulaColor);
            }

            if (brightStars != null)
            {
                brightStars.SetExposure(prevStarExposure);
            }

            for (int i = 0; i < disabledRenderers.Count; i++)
            {
                if (disabledRenderers[i].r != null)
                {
                    disabledRenderers[i].r.enabled = disabledRenderers[i].prevEnabled;
                }
            }

            if (solarAdapter != null)
            {
                solarAdapter.SetExternalSuppression(false);
            }
        }
    }

    private static void ApplySkyVisualsDirect(
        Transform skyTransform,
        Material skyMat,
        PlanetVisualData visualData,
        int planetIndex,
        Quaternion baseSkyRotation)
    {
        Texture2D tex = SpaceTransitBackgroundController.ResolveSkyTextureForPlanet(visualData, planetIndex);
        if (skyMat != null && tex != null)
        {
            if (skyMat.HasProperty(BaseMapID)) skyMat.SetTexture(BaseMapID, tex);
            if (skyMat.HasProperty(MainTexID)) skyMat.SetTexture(MainTexID, tex);
        }

        if (skyMat != null && skyMat.HasProperty(NebulaColorID))
        {
            Color tint = SpaceTransitBackgroundController.ResolveSkyTintForPlanet(visualData, planetIndex);
            skyMat.SetColor(NebulaColorID, tint);
        }

        if (skyTransform != null)
        {
            skyTransform.rotation = SpaceTransitBackgroundController.ResolveSkyRotationForPlanet(visualData, planetIndex, baseSkyRotation);
        }
    }

    private static void HideHierarchyRenderers(GameObject root, List<(Renderer r, bool prevEnabled)> record)
    {
        if (root == null) return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers == null) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            record.Add((r, r.enabled));
            r.enabled = false;
        }
    }

    public void ReleaseCubemaps()
    {
        if (_cubemapA != null)
        {
            _cubemapA.Release();
            if (Application.isPlaying) Destroy(_cubemapA); else DestroyImmediate(_cubemapA);
            _cubemapA = null;
        }
        if (_cubemapB != null)
        {
            _cubemapB.Release();
            if (Application.isPlaying) Destroy(_cubemapB); else DestroyImmediate(_cubemapB);
            _cubemapB = null;
        }
    }

    private void OnDestroy()
    {
        ReleaseCubemaps();
    }
}
