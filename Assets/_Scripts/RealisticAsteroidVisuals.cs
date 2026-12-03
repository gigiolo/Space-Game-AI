using System.Collections.Generic;
using UnityEngine;
using SpaceGame.Procedural;

/// <summary>
/// Gestisce la resa visiva realistica dell'asteroide a runtime:
/// - Controllo dimensionale immediato tramite 'sizeMultiplier' regolabile dall'Inspector.
/// - Assegna casualmente una delle 5 morfologie 3D realistiche tondeggianti (NO noccioline).
/// - Cache statica di geometrie procedurali per zero GC e garanzia assoluta di resa (mai mesh nulle).
/// - Varia leggermente le proporzioni e l'asse di rotazione 3D naturale.
/// - Gestisce la modalita' visiva dorata ('isGolden') tramite MaterialPropertyBlock a zero allocazioni GC.
/// </summary>
public class RealisticAsteroidVisuals : MonoBehaviour
{
    [Header("--- CONTROLLO DIMENSIONI ---")]
    [Tooltip("Moltiplicatore globale delle dimensioni dell'asteroide. (Consigliato: 0.08f per dimensione contenuta ma nitidamente visibile; scendere a 0.025f per micro-asteroide).")]
    [Range(0.01f, 0.35f)]
    public float sizeMultiplier = 0.08f;

    [Tooltip("Raggio dell'area di collisione touch/click per facilitare l'esplosione al tocco o click.")]
    [Range(0.2f, 2.0f)]
    public float clickAreaRadius = 0.48f;

    [Header("--- RIFERIMENTI GRAFICI ---")]
    [Tooltip("MeshFilter su cui applicare la geometria dell'asteroide.")]
    [SerializeField] private MeshFilter targetMeshFilter;

    [Tooltip("MeshRenderer su cui applicare il materiale ad alto contrasto.")]
    [SerializeField] private MeshRenderer targetMeshRenderer;

    [Header("--- VARIAZIONI MORFOLOGICHE 3D (TONDEGGIANTI) ---")]
    [Tooltip("Elenco di varianti di mesh tondeggianti e irregolari (senza forme a nocciolina).")]
    [SerializeField] private Mesh[] meshVariations;

    [Header("--- OPZIONI VARIETA' ---")]
    [Tooltip("Se true, assegna una morfologia diversa ogni volta che l'asteroide viene riattivato dal pool.")]
    [SerializeField] private bool randomizeOnEnable = true;

    [Tooltip("Se true, applica una leggera asimmetria non-uniforme di scala (+/- 6%) per naturalezza.")]
    [SerializeField] private bool randomizeScaleProportions = true;

    // Cache MaterialPropertyBlock per zero GC
    private static MaterialPropertyBlock _propBlock;
    private static readonly int PropIsGolden = Shader.PropertyToID("_IsGolden");

    // Cache statica delle 5 morfologie tondeggianti generate proceduralmente
    // Garantisce che nessun asteroide rimanga mai senza mesh o invisibile a runtime
    private static Mesh[] _cachedMeshes;

    private bool _initialized = false;
    private int _lastVariationFrame = -1;

    private void Awake()
    {
        InitializeComponents();
        EnsureCachedMeshes();
    }

    private void OnEnable()
    {
        if (randomizeOnEnable)
        {
            ApplyRandomVisualVariation();
        }
        else
        {
            ApplyScaleOnly();
        }
    }

    private void OnValidate()
    {
        ApplyScaleOnly();
    }

    public void InitializeComponents()
    {
        if (_initialized) return;

        if (targetMeshFilter == null)
        {
            Transform meshChild = transform.Find("Asteroid");
            if (meshChild != null) targetMeshFilter = meshChild.GetComponent<MeshFilter>();
            if (targetMeshFilter == null) targetMeshFilter = GetComponentInChildren<MeshFilter>(true);
        }

        if (targetMeshRenderer == null)
        {
            if (targetMeshFilter != null) targetMeshRenderer = targetMeshFilter.GetComponent<MeshRenderer>();
            if (targetMeshRenderer == null) targetMeshRenderer = GetComponentInChildren<MeshRenderer>(true);
        }

        if (_propBlock == null)
        {
            _propBlock = new MaterialPropertyBlock();
        }

        _initialized = true;
    }

    private static void EnsureCachedMeshes()
    {
        if (_cachedMeshes != null && _cachedMeshes.Length == 5) return;

        _cachedMeshes = new Mesh[5];
        var morphologies = new AsteroidMorphology[]
        {
            AsteroidMorphology.RoundChunky,
            AsteroidMorphology.RoundCratered,
            AsteroidMorphology.RoundFaceted,
            AsteroidMorphology.RoundDiamond,
            AsteroidMorphology.RoundLumpy
        };

        for (int i = 0; i < 5; i++)
        {
            _cachedMeshes[i] = RealisticAsteroidMeshGenerator.GenerateAsteroidMesh(
                morphologies[i],
                seed: 200 + i * 137,
                resolution: 16,
                baseRadius: 1.0f
            );
            _cachedMeshes[i].name = $"ProceduralAsteroid_{morphologies[i]}";
        }
    }

    /// <summary>
    /// Configura lo stato dell'asteroide (dorato o standard) e la variazione visiva.
    /// </summary>
    public void SetupVisuals(bool isGolden)
    {
        InitializeComponents();

        ApplyRandomVisualVariation();
        SetGoldenState(isGolden);
    }

    /// <summary>
    /// Applica solo il dimensionamento senza cambiare mesh.
    /// </summary>
    public void ApplyScaleOnly()
    {
        InitializeComponents();

        if (targetMeshFilter != null)
        {
            float sx = randomizeScaleProportions ? Random.Range(0.94f, 1.06f) : 1.0f;
            float sy = randomizeScaleProportions ? Random.Range(0.94f, 1.06f) : 1.0f;
            float sz = randomizeScaleProportions ? Random.Range(0.94f, 1.06f) : 1.0f;
            targetMeshFilter.transform.localScale = new Vector3(sizeMultiplier * sx, sizeMultiplier * sy, sizeMultiplier * sz);
        }

        SphereCollider col = GetComponent<SphereCollider>();
        if (col == null) col = GetComponentInChildren<SphereCollider>(true);
        if (col != null)
        {
            // Raggio collisione touch generoso per facilitare il tocco da mobile e click del mouse
            col.radius = Mathf.Max(clickAreaRadius, sizeMultiplier * 3.5f);
        }
    }

    /// <summary>
    /// Seleziona una morfologia tondeggiante e applica la scala con leggera asimmetria.
    /// Operazione a ZERO garbage collection e ZERO caricamento da disco (usa cache RAM pre-allocata).
    /// </summary>
    public void ApplyRandomVisualVariation()
    {
        // Evita doppie esecuzioni nello stesso frame sulla stessa istanza
        if (Time.frameCount == _lastVariationFrame && targetMeshFilter != null && targetMeshFilter.sharedMesh != null)
        {
            return;
        }
        _lastVariationFrame = Time.frameCount;

        InitializeComponents();
        EnsureCachedMeshes();

        // 1. Cerca prima se ci sono mesh valide assegnate nell'Inspector (zero GC, nessun List allocato)
        Mesh chosenMesh = null;
        if (meshVariations != null && meshVariations.Length > 0)
        {
            int validCount = 0;
            for (int i = 0; i < meshVariations.Length; i++)
            {
                if (meshVariations[i] != null) validCount++;
            }
            if (validCount > 0)
            {
                int pick = Random.Range(0, validCount);
                for (int i = 0; i < meshVariations.Length; i++)
                {
                    if (meshVariations[i] != null)
                    {
                        if (pick == 0) { chosenMesh = meshVariations[i]; break; }
                        pick--;
                    }
                }
            }
        }

        // 2. Fallback istantaneo dalla cache procedurale in RAM (mai nullo, 0 I/O da disco, 0 allocazioni GC)
        if (chosenMesh == null && _cachedMeshes != null && _cachedMeshes.Length > 0)
        {
            int randomIndex = Random.Range(0, _cachedMeshes.Length);
            chosenMesh = _cachedMeshes[randomIndex];
        }

        // 3. Assegna la mesh e assicura che il Renderer e il GameObject siano attivi
        if (targetMeshFilter != null && chosenMesh != null)
        {
            targetMeshFilter.sharedMesh = chosenMesh;
            targetMeshFilter.gameObject.SetActive(true);
        }

        if (targetMeshRenderer != null)
        {
            targetMeshRenderer.enabled = true;
        }

        // 4. Applica scala e collider proporzionati
        ApplyScaleOnly();
    }

    /// <summary>
    /// Imposta lo shader in modalita' dorata (oro/iridio emissivo) o roccia standard.
    /// </summary>
    public void SetGoldenState(bool isGolden)
    {
        if (targetMeshRenderer == null) return;

        if (_propBlock == null) _propBlock = new MaterialPropertyBlock();

        targetMeshRenderer.GetPropertyBlock(_propBlock);
        _propBlock.SetFloat(PropIsGolden, isGolden ? 1.0f : 0.0f);
        targetMeshRenderer.SetPropertyBlock(_propBlock);
    }

    /// <summary>
    /// Assegna l'elenco delle mesh di variante dall'editor o al setup.
    /// </summary>
    public void SetMeshVariations(Mesh[] meshes)
    {
        meshVariations = meshes;
    }
}
