// --- File: _Scripts/VFX/AsteroidFresnelShockwave.cs ---
using UnityEngine;

/// <summary>
/// Sfera Fresnel ad espansione rapida per l'esplosione degli asteroidi nel vuoto:
/// bordo luminoso sottilissimo e interno quasi invisibile, leggibile da qualsiasi angolo di camera.
/// </summary>
public class AsteroidFresnelShockwave : MonoBehaviour
{
    [Header("Material & Geometry")]
    [SerializeField] private Material shockwaveMaterial;
    [Range(2, 4)]
    [SerializeField] private int icosphereSubdivisions = 3;

    [Header("Vacuum Expansion")]
    [SerializeField] private float duration = 0.45f;
    [SerializeField] private float startRadius = 0.12f;
    [SerializeField] private float endRadius = 1.20f;

    [Header("Plasma Rim Look")]
    [ColorUsage(true, true)]
    [SerializeField] private Color rimColor = new Color(0.40f, 0.90f, 1.0f, 1.0f);
    [ColorUsage(true, true)]
    [SerializeField] private Color hotEdgeColor = new Color(1.0f, 0.98f, 0.92f, 1.0f);
    [Range(0.03f, 0.40f)]
    [SerializeField] private float rimWidth = 0.16f;
    [Range(0.5f, 12.0f)]
    [SerializeField] private float rimIntensity = 5.5f;
    [Range(0.0f, 0.15f)]
    [SerializeField] private float innerOpacity = 0.015f;

    private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
    private static readonly int PropHotEdgeColor = Shader.PropertyToID("_HotEdgeColor");
    private static readonly int PropRimWidth = Shader.PropertyToID("_RimWidth");
    private static readonly int PropRimIntensity = Shader.PropertyToID("_RimIntensity");
    private static readonly int PropInnerOpacity = Shader.PropertyToID("_InnerOpacity");
    private static readonly int PropFade = Shader.PropertyToID("_Fade");

    private GameObject _bubbleObject;
    private Transform _bubbleTransform;
    private MeshRenderer _bubbleRenderer;
    private MaterialPropertyBlock _mpb;
    private Material _runtimeFallbackMaterial;

    private bool _isPlaying;
    private float _elapsed;
    private Vector3 _impactWorldPos;

    private void Awake()
    {
        EnsureBubbleObject();
        StopAndHide();
    }

    private void OnDisable()
    {
        StopAndHide();
    }

    private void OnDestroy()
    {
        if (_runtimeFallbackMaterial != null)
        {
            Destroy(_runtimeFallbackMaterial);
            _runtimeFallbackMaterial = null;
        }
    }

    /// <summary>
    /// Avvia la bolla Fresnel di plasma al punto d'impatto nel mondo.
    /// </summary>
    public void Play(Vector3 worldOrigin)
    {
        EnsureBubbleObject();
        if (_bubbleObject == null) return;

        _impactWorldPos = worldOrigin;
        _elapsed = 0f;
        _isPlaying = true;

        _bubbleTransform.position = _impactWorldPos;
        _bubbleTransform.rotation = Quaternion.identity;
        _bubbleTransform.localScale = Vector3.one * startRadius;

        ApplyMaterialProperties(1f);
        _bubbleObject.SetActive(true);
    }

    /// <summary>
    /// Arresta e nasconde immediatamente la bolla (utile al reset dal pool).
    /// </summary>
    public void StopAndHide()
    {
        _isPlaying = false;
        _elapsed = 0f;
        if (_bubbleObject != null)
        {
            _bubbleObject.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (!_isPlaying || _bubbleObject == null) return;

        _elapsed += Time.deltaTime;
        float safeDuration = Mathf.Max(0.05f, duration);
        float t = Mathf.Clamp01(_elapsed / safeDuration);

        // Nel vuoto non c'e' attrito dell'aria: espansione radiale rapida e costante
        float radius = Mathf.Lerp(startRadius, endRadius, t);
        float fade = Mathf.Pow(1f - t, 1.35f);

        _bubbleTransform.position = _impactWorldPos;
        _bubbleTransform.rotation = Quaternion.identity;
        _bubbleTransform.localScale = Vector3.one * radius;
        ApplyMaterialProperties(fade);

        if (t >= 1f)
        {
            StopAndHide();
        }
    }

    private void EnsureBubbleObject()
    {
        if (_mpb == null)
        {
            _mpb = new MaterialPropertyBlock();
        }

        if (_bubbleObject != null) return;

        Transform existing = transform.Find("FresnelShockwave");
        if (existing != null)
        {
            _bubbleObject = existing.gameObject;
        }
        else
        {
            _bubbleObject = new GameObject("FresnelShockwave");
            _bubbleObject.transform.SetParent(transform, false);
        }

        _bubbleTransform = _bubbleObject.transform;

        MeshFilter mf = _bubbleObject.GetComponent<MeshFilter>();
        if (mf == null) mf = _bubbleObject.AddComponent<MeshFilter>();
        mf.sharedMesh = IcosphereCreator.Create(icosphereSubdivisions);

        _bubbleRenderer = _bubbleObject.GetComponent<MeshRenderer>();
        if (_bubbleRenderer == null) _bubbleRenderer = _bubbleObject.AddComponent<MeshRenderer>();
        _bubbleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _bubbleRenderer.receiveShadows = false;
        _bubbleRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        _bubbleRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        if (shockwaveMaterial != null)
        {
            _bubbleRenderer.sharedMaterial = shockwaveMaterial;
        }
        else
        {
            Shader shader = Shader.Find("Aetheris/AsteroidShockwaveFresnel");
            if (shader != null)
            {
                _runtimeFallbackMaterial = new Material(shader);
                _bubbleRenderer.sharedMaterial = _runtimeFallbackMaterial;
            }
        }
    }

    private void ApplyMaterialProperties(float fade)
    {
        if (_bubbleRenderer == null) return;

        _bubbleRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor(PropRimColor, rimColor);
        _mpb.SetColor(PropHotEdgeColor, hotEdgeColor);
        _mpb.SetFloat(PropRimWidth, rimWidth);
        _mpb.SetFloat(PropRimIntensity, rimIntensity);
        _mpb.SetFloat(PropInnerOpacity, innerOpacity);
        _mpb.SetFloat(PropFade, fade);
        _bubbleRenderer.SetPropertyBlock(_mpb);
    }
}
