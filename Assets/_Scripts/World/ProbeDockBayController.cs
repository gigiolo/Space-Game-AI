// --- File: _Scripts/World/ProbeDockBayController.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controlla la singola sfera-toroide di attracco/lancio sonde (1 istanza per ciascun pad):
/// 1. Geometria statica a foro centrale costante e ampio (default 60% del diametro della sfera),
///    senza animazione di apertura/chiusura.
/// 2. Ruota lentamente attorno al proprio asse locale Y (asse del cilindro centrale, perpendicolare
///    al raggio di rivoluzione attorno al pianeta).
/// 3. Quando una sonda parte o arriva, attiva un lieve impulso luminoso (_TransitActive) sulle
///    strisce longitudinali ambra interne.
/// 4. Forza 1 solo slot materiale (elimina eventuali residui PurpleLight/BlueLight dei vecchi tubi).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ProbeDockBayController : MonoBehaviour
{
    [Header("Geometria Sfera-Toroide (Foro Costante)")]
    [Tooltip("Se attivo, legge il raggio esterno da OrbitalSphereScaleProfile.baseRadiusLevel1 (omogeneo alle altre sfere).")]
    [SerializeField] private bool useProfileRadius = true;

    [Tooltip("Raggio esterno manuale (usato solo se useProfileRadius è disattivato).")]
    [Min(0.05f)]
    [SerializeField] private float customOuterRadius = 0.14f;

    [Tooltip("Rapporto tra diametro/raggio del foro cilindrico e della sfera (0.60 = 60% del diametro).")]
    [Range(0.25f, 0.78f)]
    [SerializeField] private float boreRadiusRatio = ProbeDockSphereBuilder.DefaultBoreRadiusRatio;

    [Tooltip("Rapporto del raggio di raccordo (fillet) tra la sfera esterna e il cilindro interno.")]
    [Range(0.04f, 0.20f)]
    [SerializeField] private float filletRadiusRatio = ProbeDockSphereBuilder.DefaultFilletRadiusRatio;

    [Range(16, 128)]
    [SerializeField] private int radialSegments = 64;

    [Range(6, 48)]
    [SerializeField] private int sphereArcSegments = 20;

    [Range(4, 24)]
    [SerializeField] private int filletArcSegments = 10;

    [Range(2, 32)]
    [SerializeField] private int boreSegments = 12;

    [Tooltip("Numero di pinze/agganci radiali scuri su ciascun bordo del foro (0 = disattivati, default 3).")]
    [Range(0, 12)]
    [SerializeField] private int anchorClampCount = ProbeDockSphereBuilder.DefaultAnchorClampCount;

    [Header("Scala, Rotazione & Materiale")]
    [Tooltip("Mantiene la sfera perfettamente sferica anche se un oggetto padre ha scala non uniforme.")]
    [SerializeField] private bool compensateParentScale = true;

    [Tooltip("Fa ruotare lentamente la struttura attorno all'asse locale Y del cilindro centrale.")]
    [SerializeField] private bool enableIdleSpin = true;

    [Tooltip("Velocità di rotazione attorno all'asse del cilindro centrale (gradi/sec).")]
    [SerializeField] private float idleSpinSpeedDeg = 8f;

    [Tooltip("Riferimento opzionale al materiale con shader Aetheris/ProbeDockSphere.")]
    [SerializeField] private Material dockMaterialAsset;

    [Header("Impulso Luminoso in Transito")]
    [Tooltip("Durata predefinita del boost luminoso sulle strisce interne al lancio/arrivo (secondi).")]
    [SerializeField] private float defaultTransitDuration = 2.4f;

    [Tooltip("Durata della dissolvenza dell'impulso a fine transito (secondi).")]
    [SerializeField] private float transitFadeOutDuration = 0.8f;

    private static readonly Dictionary<string, Mesh> SharedMeshCache = new Dictionary<string, Mesh>();

    private MeshFilter _meshFilter;
    private MeshRenderer _meshRenderer;
    private OrbitalSphereRingLayout _ringLayout;
    private OrbitalStructure _orbitalStructure;
    private Material _runtimeFallbackMaterial;
    private MaterialPropertyBlock _mpb;

    private bool _isTransitActive = false;
    private float _transitElapsed = 0f;
    private float _transitDuration = 2.4f;
    private float _lastTransitValue = -1f;
    private bool _mpbDirty = true;

    private static readonly int PropTransitActive = Shader.PropertyToID("_TransitActive");
    private static readonly int PropDockCenterWS = Shader.PropertyToID("_DockCenterWS");
    private static readonly int PropToPlanetDirWS = Shader.PropertyToID("_ToPlanetDirWS");

    public float EffectiveOuterRadius
    {
        get
        {
            if (useProfileRadius && OrbitalSphereScaleProfile.Instance != null)
            {
                return Mathf.Max(0.05f, OrbitalSphereScaleProfile.Instance.baseRadiusLevel1);
            }
            return Mathf.Max(0.05f, customOuterRadius);
        }
    }

    public float BoreRadiusRatio => boreRadiusRatio;
    public float FilletRadiusRatio => filletRadiusRatio;

    private void Awake()
    {
        CacheComponents();
        DisableLegacyRotator();
        EnsureVisualSetup();
        ApplyParentScaleCompensation();
        ResetVisualsImmediate();
    }

    private void OnEnable()
    {
        CacheComponents();
        DisableLegacyRotator();
        EnsureVisualSetup();
        ApplyParentScaleCompensation();
        _mpbDirty = true;
    }

    private void OnDestroy()
    {
        if (_runtimeFallbackMaterial != null)
        {
            if (Application.isPlaying) Destroy(_runtimeFallbackMaterial);
            else DestroyImmediate(_runtimeFallbackMaterial);
            _runtimeFallbackMaterial = null;
        }
    }

    private void LateUpdate()
    {
        if (compensateParentScale)
        {
            ApplyParentScaleCompensation();
        }

        if (!Application.isPlaying)
        {
            PushDockMpb(0f, includePlanetFacing: true);
            _mpbDirty = false;
            return;
        }

        // Rotazione continua attorno all'asse locale Y del cilindro centrale
        if (enableIdleSpin && Mathf.Abs(idleSpinSpeedDeg) > 0.001f)
        {
            transform.Rotate(Vector3.up, idleSpinSpeedDeg * Time.deltaTime, Space.Self);
        }

        float transitVal = 0f;
        if (_isTransitActive)
        {
            _transitElapsed += Time.deltaTime;
            float activeEnd = _transitDuration;
            float totalEnd = _transitDuration + Mathf.Max(0.1f, transitFadeOutDuration);

            if (_transitElapsed <= activeEnd)
            {
                transitVal = Mathf.Clamp01(_transitElapsed / 0.25f);
            }
            else if (_transitElapsed <= totalEnd)
            {
                float fadeOutT = Mathf.Clamp01((_transitElapsed - activeEnd) / Mathf.Max(0.1f, transitFadeOutDuration));
                transitVal = 1f - Mathf.SmoothStep(0f, 1f, fadeOutT);
            }
            else
            {
                _isTransitActive = false;
                _transitElapsed = 0f;
                transitVal = 0f;
            }
        }

        // Aggiorna sempre centro e direzione pianeta così l'arco luminoso resta agganciato verso il pianeta anche durante rotazione/orbita
        PushDockMpb(transitVal, includePlanetFacing: true);
        _mpbDirty = false;
    }

    /// <summary>
    /// Attiva il boost luminoso discreto sulle strisce ambra interne durante il passaggio di una sonda.
    /// </summary>
    public void TriggerTransitPulse(float duration = -1f)
    {
        _transitDuration = Mathf.Max(0.4f, duration > 0f ? duration : defaultTransitDuration);
        _transitElapsed = 0f;
        _isTransitActive = true;
        _mpbDirty = false;
        PushTransitMpb(1f);
    }

    private void ResetVisualsImmediate()
    {
        _isTransitActive = false;
        _transitElapsed = 0f;
        _mpbDirty = false;
        PushTransitMpb(0f);
    }

    private void PushTransitMpb(float transitActive)
    {
        PushDockMpb(transitActive, includePlanetFacing: true);
    }

    private void PushDockMpb(float transitActive, bool includePlanetFacing)
    {
        CacheComponents();
        if (_meshRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        _meshRenderer.GetPropertyBlock(_mpb);
        float clampedTransit = Mathf.Clamp01(transitActive);
        if (_mpbDirty || !Mathf.Approximately(_lastTransitValue, clampedTransit))
        {
            _mpb.SetFloat(PropTransitActive, clampedTransit);
            _lastTransitValue = clampedTransit;
        }

        if (includePlanetFacing)
        {
            Vector3 dockPos = transform.position;
            Vector3 planetCenter = ResolvePlanetCenterWS();
            Vector3 planeNormal = _ringLayout != null ? _ringLayout.transform.up : Vector3.up;
            Vector3 toPlanet = Vector3.ProjectOnPlane(planetCenter - dockPos, planeNormal);
            if (toPlanet.sqrMagnitude < 1e-6f)
            {
                toPlanet = planetCenter - dockPos;
            }
            Vector3 toPlanetDir = toPlanet.sqrMagnitude > 1e-6f ? toPlanet.normalized : Vector3.zero;

            _mpb.SetVector(PropDockCenterWS, new Vector4(dockPos.x, dockPos.y, dockPos.z, 0f));
            _mpb.SetVector(PropToPlanetDirWS, new Vector4(toPlanetDir.x, toPlanetDir.y, toPlanetDir.z, 0f));
        }

        _meshRenderer.SetPropertyBlock(_mpb);
    }

    private Vector3 ResolvePlanetCenterWS()
    {
        if (_ringLayout != null) return _ringLayout.transform.position;
        if (_orbitalStructure != null && _orbitalStructure.planetTarget != null)
        {
            return _orbitalStructure.planetTarget.position;
        }
        return Vector3.zero;
    }

    private void CacheComponents()
    {
        if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
        if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
        if (_ringLayout == null) _ringLayout = GetComponentInParent<OrbitalSphereRingLayout>(true);
        if (_orbitalStructure == null) _orbitalStructure = GetComponentInParent<OrbitalStructure>(true);
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
    }

    private void DisableLegacyRotator()
    {
        Rotator rot = GetComponent<Rotator>();
        if (rot != null && rot.enabled)
        {
            rot.enabled = false;
        }
    }

    [ContextMenu("Ricostruisci Mesh Toroide (60%)")]
    public void RebuildMeshNow()
    {
        CacheComponents();
        EnsureVisualSetup(forceRebuildMesh: true);
        ApplyParentScaleCompensation();
    }

    [ContextMenu("Test Impulso Transito")]
    private void DebugTestTransit() => TriggerTransitPulse(defaultTransitDuration);

    public void ConfigureParameters(
        bool useProfile,
        float customRadius,
        float boreRatio,
        float filletRatio,
        Material materialAsset = null)
    {
        useProfileRadius = useProfile;
        customOuterRadius = Mathf.Max(0.05f, customRadius);
        boreRadiusRatio = Mathf.Clamp(boreRatio, 0.25f, 0.78f);
        filletRadiusRatio = Mathf.Clamp(filletRatio, 0.04f, 0.20f);
        if (materialAsset != null) dockMaterialAsset = materialAsset;

        CacheComponents();
        DisableLegacyRotator();
        EnsureVisualSetup(forceRebuildMesh: false);
        ApplyParentScaleCompensation();
        _mpbDirty = true;
    }

    public void EnsureVisualSetup(bool forceRebuildMesh = false)
    {
        CacheComponents();
        if (_meshFilter == null || _meshRenderer == null) return;

        var pbComp = GetComponent("ProBuilderMesh") as Behaviour;
        if (pbComp != null && pbComp.enabled)
        {
            pbComp.enabled = false;
        }

        // Sostituisce automaticamente eventuali vecchie mesh senza pinze o con prefisso legacy
        string expectedClampSuffix = $"_C{Mathf.Clamp(anchorClampCount, 0, 12)}";
        bool needsMesh = forceRebuildMesh ||
                         _meshFilter.sharedMesh == null ||
                         !_meshFilter.sharedMesh.name.StartsWith(ProbeDockSphereBuilder.StaticMeshNamePrefix) ||
                         !_meshFilter.sharedMesh.name.EndsWith(expectedClampSuffix);
        if (needsMesh)
        {
            _meshFilter.sharedMesh = GetOrCreateSharedMesh(forceRebuildMesh);
        }

        if (dockMaterialAsset == null)
        {
            #if UNITY_EDITOR
            dockMaterialAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_ProbeDockSphere.mat");
            #endif
        }

        Material targetMat = dockMaterialAsset;
        if (targetMat == null)
        {
            Shader s = Shader.Find("Aetheris/ProbeDockSphere");
            #if UNITY_EDITOR
            if (s == null)
            {
                s = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(
                    "Assets/Materials_Shader/Space_Structures_Materials_Shaders/ProbeDockSphere.shader");
            }
            #endif
            if (s != null)
            {
                if (_runtimeFallbackMaterial == null)
                {
                    _runtimeFallbackMaterial = new Material(s) { name = "Mat_ProbeDockSphere_Runtime" };
                }
                targetMat = _runtimeFallbackMaterial;
            }
        }

        // Forza 1 solo slot materiale per rimuovere eventuali residui PurpleLight.mat / BlueLight.mat
        if (targetMat != null)
        {
            Material[] currentMats = _meshRenderer.sharedMaterials;
            if (currentMats == null || currentMats.Length != 1 || currentMats[0] != targetMat)
            {
                _meshRenderer.sharedMaterials = new Material[] { targetMat };
            }
        }
    }

    private Mesh GetOrCreateSharedMesh(bool forceRebuild)
    {
        float rOuter = EffectiveOuterRadius;
        int clamps = Mathf.Clamp(anchorClampCount, 0, 12);
        string key = $"{rOuter:F3}_{boreRadiusRatio:F3}_{filletRadiusRatio:F3}_{radialSegments}_{sphereArcSegments}_{filletArcSegments}_{boreSegments}_C{clamps}";

        if (!forceRebuild && SharedMeshCache.TryGetValue(key, out Mesh cached) && cached != null)
        {
            return cached;
        }

        Mesh generated = ProbeDockSphereBuilder.CreateTorusBoreSphere(
            rOuter,
            boreRadiusRatio,
            filletRadiusRatio,
            radialSegments,
            sphereArcSegments,
            filletArcSegments,
            boreSegments,
            clamps);

        SharedMeshCache[key] = generated;
        return generated;
    }

    private void ApplyParentScaleCompensation()
    {
        if (!compensateParentScale || transform.parent == null)
        {
            return;
        }

        Vector3 ps = transform.parent.lossyScale;
        float sx = Mathf.Abs(ps.x) > 0.0001f ? (1f / Mathf.Abs(ps.x)) : 1f;
        float sy = Mathf.Abs(ps.y) > 0.0001f ? (1f / Mathf.Abs(ps.y)) : 1f;
        float sz = Mathf.Abs(ps.z) > 0.0001f ? (1f / Mathf.Abs(ps.z)) : 1f;

        Vector3 targetScale = new Vector3(sx, sy, sz);
        if (_meshFilter != null && _meshFilter.sharedMesh != null)
        {
            float meshMaxExt = Mathf.Max(_meshFilter.sharedMesh.bounds.extents.x, _meshFilter.sharedMesh.bounds.extents.z);
            if (meshMaxExt > 0.001f)
            {
                float ratio = EffectiveOuterRadius / meshMaxExt;
                targetScale *= ratio;
            }
        }

        if ((transform.localScale - targetScale).sqrMagnitude > 1e-8f)
        {
            transform.localScale = targetScale;
        }
    }
}
