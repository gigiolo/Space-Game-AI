using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Controller ottico runtime del Wormhole relativistico (James–Thorne / Interstellar).
/// Gestisce:
/// 1. Il materiale runtime Shader_WormholeGeodesicPortal applicato al clone di Wormhole_Sphere
///    (senza modificare mai Wormhole_Interstellar 1.prefab su disco).
/// 2. La cupola celeste geodetica a 360° (Shader_WormholeGeodesicSky) centrata sulla camera
///    durante ingresso, traversata del collo S²×R e apertura in Universo B, senza pareti fisiche.
/// </summary>
public class WormholeGeodesicController : MonoBehaviour
{
    public const string DEFAULT_PORTAL_MAT_RESOURCES_PATH = "Wormhole/Mat_WormholeGeodesicPortal";
    public const string DEFAULT_OUTER_LENS_MAT_RESOURCES_PATH = "Wormhole/Mat_WormholeGeodesicOuterLens";
    public const string DEFAULT_SKY_MAT_RESOURCES_PATH = "Wormhole/Mat_WormholeGeodesicSky";
    public const float OuterLensScaleMultiplier = 3.0f;

    private static readonly int GeodesicLutProp = Shader.PropertyToID("_GeodesicLUT");
    private static readonly int CubeAProp = Shader.PropertyToID("_CubeUniverseA");
    private static readonly int CubeBProp = Shader.PropertyToID("_CubeUniverseB");
    private static readonly int CamLUProp = Shader.PropertyToID("_CamLU");
    private static readonly int CritPsiNormProp = Shader.PropertyToID("_CritPsiNorm");
    private static readonly int WormholeForwardWSProp = Shader.PropertyToID("_WormholeForwardWS");
    private static readonly int PortalCollapseScaleProp = Shader.PropertyToID("_PortalCollapseScale");
    private static readonly int ChromaticProp = Shader.PropertyToID("_ChromaticAberration");
    private static readonly int PhotonGlowProp = Shader.PropertyToID("_PhotonRingGlow");
    private static readonly int EdgePsiFactorProp = Shader.PropertyToID("_EdgePsiFactor");
    private static readonly int RimIntensityProp = Shader.PropertyToID("_RimIntensity");

    private Texture2D _geodesicLut;
    private Material _portalMatInstance;
    private Material _outerLensMatInstance;
    private Material _skyMatInstance;
    private GameObject _outerLensObj;
    private Mesh _outerLensMesh;
    private GameObject _attachedSphereObj;
    private GameObject _skyDomeObj;
    private Mesh _skyDomeMesh;
    private MeshRenderer _skyDomeRenderer;

    private MeshRenderer _cachedSceneSkyRenderer;
    private MeshRenderer _cachedBrightStarsRenderer;
    private MeshRenderer _cachedSunCoronaRenderer;
    private LensFlareComponentSRP _cachedSunLensFlare;
    private bool _sceneSkySuppressed = false;
    private bool _prevSceneSkyEnabled = true;
    private bool _prevBrightStarsEnabled = true;
    private bool _prevSunCoronaEnabled = true;
    private bool _prevSunLensFlareEnabled = true;

    public Material PortalMaterialInstance => _portalMatInstance;
    public Material OuterLensMaterialInstance => _outerLensMatInstance;
    public Material SkyMaterialInstance => _skyMatInstance;
    public bool IsGeodesicSkyActive => _skyDomeObj != null && _skyDomeObj.activeSelf;

    public void Initialize(
        Texture cubeA,
        Texture cubeB,
        float neckHalfLengthRatio = WormholeGeodesicLutGenerator.DefaultNeckHalfLengthRatio,
        float transitionWidthRatio = WormholeGeodesicLutGenerator.DefaultTransitionWidthRatio)
    {
        _geodesicLut = WormholeGeodesicLutGenerator.LoadOrCreateRuntimeLut(neckHalfLengthRatio, transitionWidthRatio);

        EnsurePortalMaterial(cubeA, cubeB);
        EnsureOuterLensMaterial(cubeA, cubeB);
        EnsureSkyDome(cubeA, cubeB);
        SetGeodesicSkyActive(false);
    }

    public void AttachPortalToWormholeSphere(GameObject wormholeInstance)
    {
        if (wormholeInstance == null || _portalMatInstance == null) return;

        Transform sphereT = wormholeInstance.transform.Find("Wormhole_Sphere");
        if (sphereT == null) return;

        _attachedSphereObj = sphereT.gameObject;

        MeshRenderer mr = sphereT.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = _portalMatInstance;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // Disattiva sull'istanza runtime il quad screen-space fittizio: la lente esterna usa la LUT geodetica reale
        Transform legacyRing = wormholeInstance.transform.Find("Einstein's_Ring");
        if (legacyRing != null)
        {
            legacyRing.gameObject.SetActive(false);
        }

        AttachOuterLensShell(wormholeInstance.transform, sphereT);
    }

    public void SetPortalAndOuterLensActive(bool active)
    {
        if (_attachedSphereObj != null)
        {
            _attachedSphereObj.SetActive(active);
        }
        if (_outerLensObj != null)
        {
            _outerLensObj.SetActive(active);
        }
    }

    public void SetGeodesicSkyActive(bool active)
    {
        if (_skyDomeObj != null)
        {
            _skyDomeObj.SetActive(active);
        }

        if (active && !_sceneSkySuppressed)
        {
            SuppressSceneSkyAndStars();
        }
        else if (!active && _sceneSkySuppressed)
        {
            RestoreSceneSkyAndStars();
        }
    }

    public void UpdateOpticalState(
        float lCam,
        Vector3 wormholeForwardWS,
        Vector3 cameraWorldPos,
        float neckHalfLengthRatio = WormholeGeodesicLutGenerator.DefaultNeckHalfLengthRatio,
        float transitionWidthRatio = WormholeGeodesicLutGenerator.DefaultTransitionWidthRatio,
        float chromaticAberration = 0.009f,
        float photonRingGlow = 0.22f,
        float edgePsiFactor = 1.0f,
        float rimIntensity = 0.0f,
        float portalCollapseScale = 1.0f)
    {
        float camLU = WormholeGeodesicLutGenerator.CameraLToLutU(lCam);
        float critPsiNorm = WormholeGeodesicLutGenerator.ComputeCriticalPsiNormalized(
            lCam,
            WormholeGeodesicLutGenerator.DefaultThroatRadiusRatio,
            neckHalfLengthRatio,
            transitionWidthRatio);
        float clampedCritPsi = Mathf.Clamp(critPsiNorm, 0.005f, 0.495f);

        Vector3 fwd = wormholeForwardWS.sqrMagnitude > 0.0001f ? wormholeForwardWS.normalized : Vector3.forward;

        if (_portalMatInstance != null)
        {
            _portalMatInstance.SetFloat(CamLUProp, camLU);
            _portalMatInstance.SetFloat(CritPsiNormProp, clampedCritPsi);
            _portalMatInstance.SetFloat(ChromaticProp, chromaticAberration);
            _portalMatInstance.SetFloat(PhotonGlowProp, photonRingGlow);
            _portalMatInstance.SetFloat(EdgePsiFactorProp, Mathf.Clamp(edgePsiFactor, 0.95f, 1.35f));
            _portalMatInstance.SetFloat(RimIntensityProp, Mathf.Max(0f, rimIntensity));
        }

        if (_outerLensMatInstance != null)
        {
            _outerLensMatInstance.SetFloat(CamLUProp, camLU);
            _outerLensMatInstance.SetFloat(CritPsiNormProp, clampedCritPsi);
            _outerLensMatInstance.SetFloat(ChromaticProp, chromaticAberration);
            _outerLensMatInstance.SetFloat(PhotonGlowProp, photonRingGlow);
        }

        if (_skyMatInstance != null)
        {
            _skyMatInstance.SetFloat(CamLUProp, camLU);
            _skyMatInstance.SetVector(WormholeForwardWSProp, new Vector4(fwd.x, fwd.y, fwd.z, 0f));
            _skyMatInstance.SetFloat(PortalCollapseScaleProp, Mathf.Clamp01(portalCollapseScale));
            _skyMatInstance.SetFloat(ChromaticProp, chromaticAberration);
            _skyMatInstance.SetFloat(PhotonGlowProp, photonRingGlow);
        }

        if (_skyDomeObj != null && _skyDomeObj.activeSelf)
        {
            _skyDomeObj.transform.position = cameraWorldPos;
        }
    }

    private void EnsurePortalMaterial(Texture cubeA, Texture cubeB)
    {
        if (_portalMatInstance == null)
        {
            Material template = Resources.Load<Material>(DEFAULT_PORTAL_MAT_RESOURCES_PATH);
            if (template != null)
            {
                _portalMatInstance = new Material(template);
            }
            else
            {
                Shader s = Shader.Find("SpaceGame/WormholeGeodesicPortal");
                if (s != null)
                {
                    _portalMatInstance = new Material(s);
                }
            }
        }

        if (_portalMatInstance != null)
        {
            if (_geodesicLut != null) _portalMatInstance.SetTexture(GeodesicLutProp, _geodesicLut);
            if (cubeA != null) _portalMatInstance.SetTexture(CubeAProp, cubeA);
            if (cubeB != null) _portalMatInstance.SetTexture(CubeBProp, cubeB);
        }
    }

    private void EnsureOuterLensMaterial(Texture cubeA, Texture cubeB)
    {
        if (_outerLensMatInstance == null)
        {
            Material template = Resources.Load<Material>(DEFAULT_OUTER_LENS_MAT_RESOURCES_PATH);
            if (template != null)
            {
                _outerLensMatInstance = new Material(template);
            }
            else
            {
                Shader s = Shader.Find("SpaceGame/WormholeGeodesicOuterLens");
                if (s != null)
                {
                    _outerLensMatInstance = new Material(s);
                }
            }
        }

        if (_outerLensMatInstance != null)
        {
            if (_geodesicLut != null) _outerLensMatInstance.SetTexture(GeodesicLutProp, _geodesicLut);
            if (cubeA != null) _outerLensMatInstance.SetTexture(CubeAProp, cubeA);
            if (cubeB != null) _outerLensMatInstance.SetTexture(CubeBProp, cubeB);
        }
    }

    private void AttachOuterLensShell(Transform wormholeRoot, Transform sphereT)
    {
        if (wormholeRoot == null || sphereT == null || _outerLensMatInstance == null) return;

        if (_outerLensObj != null)
        {
            if (Application.isPlaying) Destroy(_outerLensObj); else DestroyImmediate(_outerLensObj);
            _outerLensObj = null;
        }

        _outerLensObj = new GameObject("Wormhole_OuterLens");
        _outerLensObj.transform.SetParent(wormholeRoot, false);
        _outerLensObj.transform.localPosition = sphereT.localPosition;
        _outerLensObj.transform.localRotation = sphereT.localRotation;
        _outerLensObj.transform.localScale = sphereT.localScale * OuterLensScaleMultiplier;

        MeshFilter mf = _outerLensObj.AddComponent<MeshFilter>();
        if (_outerLensMesh == null)
        {
            _outerLensMesh = ProceduralSphereBuilder.CreateIcosphere(4, 0.5f, "WormholeOuterLens_Mesh");
        }
        mf.sharedMesh = _outerLensMesh;

        MeshRenderer mr = _outerLensObj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = _outerLensMatInstance;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void EnsureSkyDome(Texture cubeA, Texture cubeB)
    {
        if (_skyMatInstance == null)
        {
            Material template = Resources.Load<Material>(DEFAULT_SKY_MAT_RESOURCES_PATH);
            if (template != null)
            {
                _skyMatInstance = new Material(template);
            }
            else
            {
                Shader s = Shader.Find("SpaceGame/WormholeGeodesicSky");
                if (s != null)
                {
                    _skyMatInstance = new Material(s);
                }
            }
        }

        if (_skyMatInstance != null)
        {
            if (_geodesicLut != null) _skyMatInstance.SetTexture(GeodesicLutProp, _geodesicLut);
            if (cubeA != null) _skyMatInstance.SetTexture(CubeAProp, cubeA);
            if (cubeB != null) _skyMatInstance.SetTexture(CubeBProp, cubeB);
            _skyMatInstance.SetFloat(PortalCollapseScaleProp, 1.0f);
        }

        if (_skyDomeObj == null)
        {
            _skyDomeObj = new GameObject("Wormhole_GeodesicSkyDome");
            _skyDomeObj.transform.SetParent(transform, false);
            _skyDomeObj.transform.localPosition = Vector3.zero;
            _skyDomeObj.transform.localRotation = Quaternion.identity;
            _skyDomeObj.transform.localScale = Vector3.one;

            MeshFilter mf = _skyDomeObj.AddComponent<MeshFilter>();
            _skyDomeMesh = ProceduralSphereBuilder.CreateIcosphere(3, 400f, "WormholeGeodesicSkyDome_Mesh");
            mf.sharedMesh = _skyDomeMesh;

            _skyDomeRenderer = _skyDomeObj.AddComponent<MeshRenderer>();
            _skyDomeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _skyDomeRenderer.receiveShadows = false;
            _skyDomeRenderer.lightProbeUsage = LightProbeUsage.Off;
            _skyDomeRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        if (_skyDomeRenderer != null && _skyMatInstance != null)
        {
            _skyDomeRenderer.sharedMaterial = _skyMatInstance;
        }
    }

    private void SuppressSceneSkyAndStars()
    {
        var bgCtrl = SpaceTransitBackgroundController.Instance;
        _cachedSceneSkyRenderer = bgCtrl != null && bgCtrl.SkyRenderer != null
            ? bgCtrl.SkyRenderer
            : GameObject.Find("SkySphere")?.GetComponent<MeshRenderer>();

        BrightStarsLayerController brightStars = FindFirstObjectByType<BrightStarsLayerController>(FindObjectsInactive.Include);
        _cachedBrightStarsRenderer = brightStars != null ? brightStars.GetComponent<MeshRenderer>() : null;

        SunHaloController sunHalo = FindFirstObjectByType<SunHaloController>(FindObjectsInactive.Include);
        _cachedSunCoronaRenderer = sunHalo != null
            ? sunHalo.GetComponent<MeshRenderer>()
            : GameObject.Find("Sun_Corona")?.GetComponent<MeshRenderer>();
        _cachedSunLensFlare = FindFirstObjectByType<LensFlareComponentSRP>(FindObjectsInactive.Include);

        if (SolarExposureAdapter.Instance != null)
        {
            SolarExposureAdapter.Instance.SetExternalSuppression(true);
        }

        if (_cachedSceneSkyRenderer != null)
        {
            _prevSceneSkyEnabled = _cachedSceneSkyRenderer.enabled;
            _cachedSceneSkyRenderer.enabled = false;
        }
        if (_cachedBrightStarsRenderer != null)
        {
            _prevBrightStarsEnabled = _cachedBrightStarsRenderer.enabled;
            _cachedBrightStarsRenderer.enabled = false;
        }
        if (_cachedSunCoronaRenderer != null)
        {
            _prevSunCoronaEnabled = _cachedSunCoronaRenderer.enabled;
            _cachedSunCoronaRenderer.enabled = false;
        }
        if (_cachedSunLensFlare != null)
        {
            _prevSunLensFlareEnabled = _cachedSunLensFlare.enabled;
            _cachedSunLensFlare.enabled = false;
        }

        _sceneSkySuppressed = true;
    }

    public void RestoreSceneSkyAndStars()
    {
        if (!_sceneSkySuppressed) return;

        if (_cachedSceneSkyRenderer != null)
        {
            _cachedSceneSkyRenderer.enabled = _prevSceneSkyEnabled;
        }
        if (_cachedBrightStarsRenderer != null)
        {
            _cachedBrightStarsRenderer.enabled = _prevBrightStarsEnabled;
        }
        if (_cachedSunCoronaRenderer != null)
        {
            _cachedSunCoronaRenderer.enabled = _prevSunCoronaEnabled;
        }
        if (_cachedSunLensFlare != null)
        {
            _cachedSunLensFlare.enabled = _prevSunLensFlareEnabled;
        }
        if (SolarExposureAdapter.Instance != null)
        {
            SolarExposureAdapter.Instance.SetExternalSuppression(false);
        }
        _sceneSkySuppressed = false;
    }

    private void OnDestroy()
    {
        RestoreSceneSkyAndStars();

        if (_skyDomeMesh != null)
        {
            if (Application.isPlaying) Destroy(_skyDomeMesh); else DestroyImmediate(_skyDomeMesh);
            _skyDomeMesh = null;
        }
        if (_outerLensMesh != null)
        {
            if (Application.isPlaying) Destroy(_outerLensMesh); else DestroyImmediate(_outerLensMesh);
            _outerLensMesh = null;
        }
        if (_portalMatInstance != null)
        {
            if (Application.isPlaying) Destroy(_portalMatInstance); else DestroyImmediate(_portalMatInstance);
            _portalMatInstance = null;
        }
        if (_outerLensMatInstance != null)
        {
            if (Application.isPlaying) Destroy(_outerLensMatInstance); else DestroyImmediate(_outerLensMatInstance);
            _outerLensMatInstance = null;
        }
        if (_skyMatInstance != null)
        {
            if (Application.isPlaying) Destroy(_skyMatInstance); else DestroyImmediate(_skyMatInstance);
            _skyMatInstance = null;
        }
    }
}
