using UnityEngine;

/// <summary>
/// Controller per il Wormhole con effetto lente spaziale.
/// Gestisce sia la sincronizzazione delle proprietà del materiale, sia la generazione/assegnazione
/// di una mesh sferica a risoluzione controllabile (ottimizzata specificamente per smartphone).
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public class WormholeVisualController : MonoBehaviour
{
    public enum MobilePolyPreset
    {
        [Tooltip("~1.280 triangoli, 642 vertici - Ultraleggero, ideale per smartphone low-end")]
        MobileEco_1280Tris,

        [Tooltip("~5.120 triangoli, 2.562 vertici - (CONSIGLIATO) Profilo circolare perfetto su smartphone 1080p-1440p")]
        MobileBalanced_5120Tris,

        [Tooltip("~9.024 triangoli, 4.657 vertici - Altissima qualità per smartphone di fascia alta")]
        MobileHigh_9000Tris,

        [Tooltip("~20.480 triangoli, 10.242 vertici - Massimo dettaglio (PC / Flagship)")]
        PC_Ultra_20480Tris,

        [Tooltip("Controllo manuale libero di topologia, anelli e segmenti")]
        Custom
    }

    [Header("Riferimenti Componenti")]
    [Tooltip("MeshRenderer della sfera. Se vuoto viene rilevato automaticamente.")]
    [SerializeField] private MeshRenderer wormholeRenderer;

    [Tooltip("MeshFilter della sfera. Se vuoto viene rilevato automaticamente.")]
    [SerializeField] private MeshFilter meshFilter;

    [Header("Ottimizzazione Poligoni (Mobile Target)")]
    [Tooltip("Seleziona il profilo di complessità poligonale target per smartphone.")]
    [SerializeField] private MobilePolyPreset polyPreset = MobilePolyPreset.MobileBalanced_5120Tris;

    [Tooltip("Topologia geometrica (Icosphere geodetica o UV Sphere a meridiani/paralleli).")]
    [SerializeField] private ProceduralSphereBuilder.SphereTopology sphereTopology = ProceduralSphereBuilder.SphereTopology.Icosphere;

    [Tooltip("Livello di suddivisione Icosphere (Subdiv 3 = 1.280 tris; Subdiv 4 = 5.120 tris CONSIGLIATO).")]
    [Range(2, 5)]
    [SerializeField] private int icosphereSubdivisions = 4;

    [Tooltip("Numero di anelli per UV Sphere (meridiani).")]
    [Range(16, 128)]
    [SerializeField] private int uvRings = 36;

    [Tooltip("Numero di segmenti per UV Sphere (paralleli).")]
    [Range(32, 256)]
    [SerializeField] private int uvSegments = 72;

    [Tooltip("Raggio geometrico della sfera (0.5 = diametro 1.0, identico alla sfera standard di Unity).")]
    [SerializeField] private float sphereRadius = 0.5f;

    [Tooltip("Se vero, sostituisce automaticamente all'avvio la sfera low-poly standard di Unity.")]
    [SerializeField] private bool autoApplyAtStart = true;

    // Proprietà pubbliche per l'Editor
    public MobilePolyPreset PolyPreset => polyPreset;
    public ProceduralSphereBuilder.SphereTopology SphereTopology => sphereTopology;
    public int IcosphereSubdivisions => icosphereSubdivisions;
    public int UvRings => uvRings;
    public int UvSegments => uvSegments;
    public float SphereRadius => sphereRadius;
    public MeshFilter TargetMeshFilter => meshFilter;

    private void Awake()
    {
        EnsureComponents();
        if (autoApplyAtStart)
        {
            EnsureHighPolyMesh(false);
        }
    }

    private void Start()
    {
        EnsureComponents();
        if (autoApplyAtStart)
        {
            EnsureHighPolyMesh(false);
        }
    }

    private void OnValidate()
    {
        EnsureComponents();
        ApplyPresetValues();

        #if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && autoApplyAtStart)
                {
                    EnsureHighPolyMesh(false);
                }
            };
        }
        #endif
    }

    /// <summary>
    /// Applica i parametri geometrici in base al preset mobile selezionato.
    /// </summary>
    public void ApplyPresetValues()
    {
        switch (polyPreset)
        {
            case MobilePolyPreset.MobileEco_1280Tris:
                sphereTopology = ProceduralSphereBuilder.SphereTopology.Icosphere;
                icosphereSubdivisions = 3;
                break;

            case MobilePolyPreset.MobileBalanced_5120Tris:
                sphereTopology = ProceduralSphereBuilder.SphereTopology.Icosphere;
                icosphereSubdivisions = 4;
                break;

            case MobilePolyPreset.MobileHigh_9000Tris:
                sphereTopology = ProceduralSphereBuilder.SphereTopology.UVSphere;
                uvRings = 48;
                uvSegments = 96;
                break;

            case MobilePolyPreset.PC_Ultra_20480Tris:
                sphereTopology = ProceduralSphereBuilder.SphereTopology.Icosphere;
                icosphereSubdivisions = 5;
                break;

            case MobilePolyPreset.Custom:
                // I valori vengono modificati liberamente tramite gli slider
                break;
        }
    }

    public void SetPreset(MobilePolyPreset newPreset)
    {
        polyPreset = newPreset;
        ApplyPresetValues();
        EnsureHighPolyMesh(true);
    }

    public void SetCustomIcosphere(int subdivisions)
    {
        polyPreset = MobilePolyPreset.Custom;
        sphereTopology = ProceduralSphereBuilder.SphereTopology.Icosphere;
        icosphereSubdivisions = Mathf.Clamp(subdivisions, 2, 5);
        EnsureHighPolyMesh(true);
    }

    public void SetCustomUVSphere(int rings, int segments)
    {
        polyPreset = MobilePolyPreset.Custom;
        sphereTopology = ProceduralSphereBuilder.SphereTopology.UVSphere;
        uvRings = Mathf.Clamp(rings, 16, 128);
        uvSegments = Mathf.Clamp(segments, 32, 256);
        EnsureHighPolyMesh(true);
    }

    public void EnsureComponents()
    {
        if (wormholeRenderer == null)
        {
            Transform sphereT = transform.Find("Wormhole_Sphere");
            if (sphereT != null) wormholeRenderer = sphereT.GetComponent<MeshRenderer>();
            if (wormholeRenderer == null) wormholeRenderer = GetComponent<MeshRenderer>();
            if (wormholeRenderer == null) wormholeRenderer = GetComponentInChildren<MeshRenderer>();
        }

        if (meshFilter == null)
        {
            Transform sphereT = transform.Find("Wormhole_Sphere");
            if (sphereT != null) meshFilter = sphereT.GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = GetComponentInChildren<MeshFilter>();
        }
    }

    /// <summary>
    /// Verifica e applica la mesh procedurale con la complessità poligonale selezionata.
    /// </summary>
    public void EnsureHighPolyMesh(bool forceRegenerate = false)
    {
        EnsureComponents();
        if (meshFilter == null) return;

        Mesh current = meshFilter.sharedMesh;
        bool isUnityDefaultSphere = current == null || current.vertexCount == 515 || current.vertexCount < 600;

        if (isUnityDefaultSphere || forceRegenerate)
        {
            Mesh generated = GenerateMesh();
            meshFilter.sharedMesh = generated;
        }
    }

    [ContextMenu("Rigenera Sfera Procedurale")]
    public void RegenerateHighPolyMesh()
    {
        ApplyPresetValues();
        EnsureHighPolyMesh(true);
    }

    /// <summary>
    /// Genera la mesh procedurale in base ai parametri correnti.
    /// </summary>
    public Mesh GenerateMesh()
    {
        if (sphereTopology == ProceduralSphereBuilder.SphereTopology.UVSphere)
        {
            return ProceduralSphereBuilder.CreateUVSphere(uvRings, uvSegments, sphereRadius);
        }
        else
        {
            return ProceduralSphereBuilder.CreateIcosphere(icosphereSubdivisions, sphereRadius);
        }
    }

    /// <summary>
    /// Stima teorica del numero di poligoni e vertici per la configurazione selezionata.
    /// </summary>
    public (int vertices, int triangles) GetEstimatedPolyCount()
    {
        if (sphereTopology == ProceduralSphereBuilder.SphereTopology.UVSphere)
        {
            int verts = (uvRings + 1) * (uvSegments + 1);
            int tris = uvRings * uvSegments * 2 - (2 * uvSegments);
            return (verts, tris);
        }
        else
        {
            int tris = 20 * (int)Mathf.Pow(4, icosphereSubdivisions);
            int verts = (tris / 2) + 2;
            return (verts, tris);
        }
    }

    /// <summary>
    /// Conta effettivo di vertici e triangoli della mesh attualmente montata nel MeshFilter.
    /// </summary>
    public (int vertices, int triangles) GetCurrentMeshPolyCount()
    {
        EnsureComponents();
        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            Mesh m = meshFilter.sharedMesh;
            return (m.vertexCount, m.triangles.Length / 3);
        }
        return (0, 0);
    }

    /// <summary>
    /// Metodo di sincronizzazione chiamato dai tool dell'Editor.
    /// </summary>
    public void SyncPropertiesToMaterial()
    {
        EnsureComponents();
        EnsureHighPolyMesh(false);
    }
}
