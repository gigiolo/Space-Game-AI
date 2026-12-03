// --- File: _Scripts\VFX\SpaceWarpParticlesEffect.cs ---
using UnityEngine;
using System.Collections;

/// <summary>
/// Effetto particellare di polvere cosmica durante i trasferimenti della telecamera.
/// Genera particelle discrete di polvere grigia opaca che sfilano accanto alla telecamera
/// durante l'allontanamento e l'avvicinamento, chiaramente visibili nell'inquadratura verticale senza coprire il pianeta.
/// </summary>
public class SpaceWarpParticlesEffect : MonoBehaviour
{
    private static SpaceWarpParticlesEffect _instance;
    public static SpaceWarpParticlesEffect Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<SpaceWarpParticlesEffect>();
                if (_instance == null)
                {
                    Transform parentCam = null;
                    if (PlanetOrbitCamera.Instance != null)
                    {
                        parentCam = PlanetOrbitCamera.Instance.transform;
                    }
                    else if (Camera.main != null)
                    {
                        parentCam = Camera.main.transform;
                    }

                    GameObject go = new GameObject("SpaceWarpParticlesEffect");
                    if (parentCam != null)
                    {
                        go.transform.SetParent(parentCam, false);
                    }
                    _instance = go.AddComponent<SpaceWarpParticlesEffect>();
                }
            }
            return _instance;
        }
        private set { _instance = value; }
    }

    [Header("Configurazione Polvere Cosmica")]
    [Tooltip("Numero massimo di particelle contemporanee.")]
    public int maxParticles = 160;

    [Tooltip("Colore della polvere cosmica (Grigio opaco minerale).")]
    public Color dustColor = new Color(0.65f, 0.68f, 0.72f, 0.85f);

    [Tooltip("Se VERO, inverte la direzione di moto durante l'allontanamento dal pianeta.")]
    public bool invertFlyOutDirection = false;

    [Header("Ritardo di Partenza (Start Delay)")]
    [Tooltip("Ritardo di avvio (in secondi) prima che le particelle inizino a sfilare durante l'allontanamento verso la mappa 3D.")]
    [Range(0f, 1f)]
    public float flyOutStartDelay = 0.15f;

    [Tooltip("Ritardo di avvio (in secondi) prima che le particelle inizino a sfilare durante il rientro verso il pianeta.")]
    [Range(0f, 1f)]
    public float flyInStartDelay = 0.05f;

    [Header("Velocità di Movimento")]
    [Tooltip("Velocità minima delle particelle durante l'allontanamento verso la mappa 3D.")]
    public float flyOutSpeedMin = 14f;

    [Tooltip("Velocità massima delle particelle durante l'allontanamento verso la mappa 3D.")]
    public float flyOutSpeedMax = 28f;

    [Tooltip("Velocità minima delle particelle durante il rientro verso il pianeta.")]
    public float flyInSpeedMin = 16f;

    [Tooltip("Velocità massima delle particelle durante il rientro verso il pianeta.")]
    public float flyInSpeedMax = 32f;

    [Header("Emissione & Dimensioni")]
    [Tooltip("Frequenza di emissione (particelle al secondo durante l'animazione).")]
    public float emissionRate = 85f;

    [Tooltip("Dimensione minima delle particelle.")]
    public float startSizeMin = 0.10f;

    [Tooltip("Dimensione massima delle particelle.")]
    public float startSizeMax = 0.18f;

    [Header("Stile Scie Warp (Stretch opzionale)")]
    [Tooltip("Se VERO, allunga le particelle in scie proporzionalmente alla velocità (effetto iperspazio/warp).")]
    public bool enableSpeedStretch = false;

    [Tooltip("Fattore di allungamento delle particelle se enableSpeedStretch è attivo.")]
    public float lengthScale = 1.8f;

    [Tooltip("Fattore di scala velocità se enableSpeedStretch è attivo.")]
    public float velocityScale = 0.04f;

    private ParticleSystem _particleSys;
    private ParticleSystemRenderer _particleRenderer;
    private Material _particleMaterial;
    private Coroutine _activeWarpRoutine;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        EnsureInitialized();
    }

    public void EnsureInitialized()
    {
        // Se non è ancora figlia della telecamera orbitale, agganciala
        if (PlanetOrbitCamera.Instance != null && transform.parent != PlanetOrbitCamera.Instance.transform)
        {
            transform.SetParent(PlanetOrbitCamera.Instance.transform, false);
        }

        if (_particleSys != null) return;

        _particleSys = GetComponent<ParticleSystem>();
        if (_particleSys == null)
        {
            _particleSys = gameObject.AddComponent<ParticleSystem>();
        }

        _particleRenderer = GetComponent<ParticleSystemRenderer>();
        if (_particleRenderer == null)
        {
            _particleRenderer = gameObject.AddComponent<ParticleSystemRenderer>();
        }

        // Shader Alpha-Blended per polvere opaca grigia
        Shader dustShader = Shader.Find("Aetheris/CosmicDustParticle");
        if (dustShader == null) dustShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (dustShader == null) dustShader = Shader.Find("Aetheris/HologramAdditive");
        if (dustShader == null) dustShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (dustShader == null) dustShader = Shader.Find("Sprites/Default");

        Texture2D dotTex = HolographicMap3DController.GetOrCreateSoftDotTexture();

        _particleMaterial = new Material(dustShader);
        _particleMaterial.color = dustColor;
        if (_particleMaterial.HasProperty("_Color")) _particleMaterial.SetColor("_Color", dustColor);
        if (_particleMaterial.HasProperty("_BaseColor")) _particleMaterial.SetColor("_BaseColor", dustColor);
        if (_particleMaterial.HasProperty("_TintColor")) _particleMaterial.SetColor("_TintColor", dustColor);

        _particleMaterial.mainTexture = dotTex;
        if (_particleMaterial.HasProperty("_BaseMap")) _particleMaterial.SetTexture("_BaseMap", dotTex);

        // Se è attivo un fallback URP standard, imposta esplicitamente la superficie trasparente e il blending
        if (_particleMaterial.shader != null && _particleMaterial.shader.name.StartsWith("Universal Render Pipeline/"))
        {
            _particleMaterial.SetFloat("_Surface", 1.0f); // 1 = Transparent
            _particleMaterial.SetFloat("_Blend", 0.0f);   // 0 = Alpha Blend
            _particleMaterial.SetOverrideTag("RenderType", "Transparent");
            _particleMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _particleMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _particleMaterial.SetInt("_ZWrite", 0);
            _particleMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 50;
            _particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }

        _particleRenderer.material = _particleMaterial;
        _particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        _particleRenderer.alignment = ParticleSystemRenderSpace.View;

        // Configurazione Modulo Principale
        var main = _particleSys.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = maxParticles;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 14f);
        // Dimensione bilanciata e nitida in vista verticale mobile
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);
        main.startColor = dustColor;

        // Emissione disattivata a riposo
        var emission = _particleSys.emission;
        emission.enabled = false;
        emission.rateOverTime = 0f;

        // Forma volumetrica adattata al frustum verticale (9:16)
        var shape = _particleSys.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.8f, 3.2f, 2.5f);

        // Modulo Color Over Lifetime per dissolvenza morbida di ogni singola particella
        var colOverLifetime = _particleSys.colorOverLifetime;
        colOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.20f),
                new GradientAlphaKey(1f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colOverLifetime.color = new ParticleSystem.MinMaxGradient(grad);

        // Posizionamento nel cono visivo utile
        transform.localPosition = new Vector3(0f, 0f, 3.6f);
        transform.localRotation = Quaternion.identity;
    }

    /// <summary>
    /// Avvia la polvere cosmica durante l'allontanamento nello spazio (Fly-Out).
    /// Supporta l'override opzionale di ritardo, velocità ed emissione.
    /// </summary>
    public void PlayWarpOut(float duration, float overrideDelay = -1f, float overrideSpeedMin = -1f, float overrideSpeedMax = -1f, float overrideEmissionRate = -1f)
    {
        EnsureInitialized();
        if (_activeWarpRoutine != null) StopCoroutine(_activeWarpRoutine);
        _activeWarpRoutine = StartCoroutine(DustRoutine(duration, isFlyOut: true, overrideDelay, overrideSpeedMin, overrideSpeedMax, overrideEmissionRate));
    }

    /// <summary>
    /// Avvia la polvere cosmica durante il tuffo di avvicinamento verso il pianeta (Dive-In).
    /// Supporta l'override opzionale di ritardo, velocità ed emissione.
    /// </summary>
    public void PlayWarpIn(float duration, float overrideDelay = -1f, float overrideSpeedMin = -1f, float overrideSpeedMax = -1f, float overrideEmissionRate = -1f)
    {
        EnsureInitialized();
        if (_activeWarpRoutine != null) StopCoroutine(_activeWarpRoutine);
        _activeWarpRoutine = StartCoroutine(DustRoutine(duration, isFlyOut: false, overrideDelay, overrideSpeedMin, overrideSpeedMax, overrideEmissionRate));
    }

    /// <summary>
    /// Arresta immediatamente qualsiasi emissione e ripulisce le particelle residue.
    /// </summary>
    public void StopWarpImmediate()
    {
        if (_activeWarpRoutine != null)
        {
            StopCoroutine(_activeWarpRoutine);
            _activeWarpRoutine = null;
        }

        if (_particleSys != null)
        {
            var emission = _particleSys.emission;
            emission.enabled = false;
            emission.rateOverTime = 0f;
            _particleSys.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private IEnumerator DustRoutine(float duration, bool isFlyOut, float overrideDelay = -1f, float overrideSpeedMin = -1f, float overrideSpeedMax = -1f, float overrideEmissionRate = -1f)
    {
        if (_particleSys == null) yield break;

        var main = _particleSys.main;
        var shape = _particleSys.shape;
        var emission = _particleSys.emission;

        // Calcolo ritardo effettivo di partenza
        float delay = overrideDelay >= 0f ? overrideDelay : (isFlyOut ? flyOutStartDelay : flyInStartDelay);
        delay = Mathf.Clamp(delay, 0f, Mathf.Max(0f, duration - 0.05f));

        // Calcolo velocità effettive
        float spdMin = overrideSpeedMin >= 0f ? overrideSpeedMin : (isFlyOut ? flyOutSpeedMin : flyInSpeedMin);
        float spdMax = overrideSpeedMax >= 0f ? overrideSpeedMax : (isFlyOut ? flyOutSpeedMax : flyInSpeedMax);
        float rate = overrideEmissionRate >= 0f ? overrideEmissionRate : emissionRate;

        // Configurazione rendering particelle (Billboard standard o Stretch scia ad alta velocità)
        if (_particleRenderer != null)
        {
            if (enableSpeedStretch)
            {
                _particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                _particleRenderer.lengthScale = lengthScale;
                _particleRenderer.velocityScale = velocityScale;
            }
            else
            {
                _particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        main.startSize = new ParticleSystem.MinMaxCurve(startSizeMin, startSizeMax);
        main.startColor = dustColor;

        if (isFlyOut)
        {
            // Allontanamento dal pianeta: moto in senso opposto rispetto al rientro
            // Le particelle nascono vicine alla camera e si allontanano in avanti verso la profondità (+Z)
            Quaternion targetRot = invertFlyOutDirection ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            transform.localPosition = new Vector3(0f, 0f, 1.2f);
            transform.localRotation = targetRot;
            shape.scale = new Vector3(1.6f, 2.8f, 2.0f);
        }
        else
        {
            // Rientro verso il pianeta: tuffo rapido verso il pianeta
            // Le particelle nascono a distanza e sfilano verso la camera (-Z)
            transform.localPosition = new Vector3(0f, 0f, 3.8f);
            transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            shape.scale = new Vector3(1.8f, 3.2f, 2.5f);
        }

        // Calcola durata di vita in base al tempo di volo attivo
        float activeDuration = Mathf.Max(0.05f, duration - delay);
        main.startLifetime = Mathf.Clamp(activeDuration * 0.65f, 0.25f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(spdMin, spdMax);

        // Se c'è un ritardo di avvio, mantieni l'emissione spenta per quel tempo
        if (delay > 0f)
        {
            emission.enabled = false;
            emission.rateOverTime = 0f;
            float delayTimer = 0f;
            while (delayTimer < delay)
            {
                delayTimer += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        // Avvio emissione particelle
        emission.enabled = true;
        emission.rateOverTime = rate;
        _particleSys.Play();

        float elapsed = 0f;
        while (elapsed < activeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        StopWarpImmediate();
    }
}
