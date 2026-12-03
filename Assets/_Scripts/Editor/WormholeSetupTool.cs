using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tool per Unity Editor per creare, configurare e ripristinare il Wormhole spazio-temporale
/// (stile Interstellar) con sfera ad alta densità poligonale e disco di lente gravitazionale di Einstein puramente attrattivo.
/// </summary>
public static class WormholeSetupTool
{
    private const string WORMHOLE_SHADER_NAME = "SpaceGame/InterstellarWormhole";
    private const string WORMHOLE_SHADER_PATH = "Assets/Materials_Shader/Shader_InterstellarWormhole.shader";
    private const string WORMHOLE_MAT_PATH = "Assets/Materials_Shader/Mat_InterstellarWormhole.mat";

    private const string GRAVITATIONAL_LENS_SHADER_NAME = "SpaceGame/GravitationalLensInward";
    private const string GRAVITATIONAL_LENS_SHADER_PATH = "Assets/Materials_Shader/Shader_GravitationalLensInward.shader";
    private const string GRAVITATIONAL_LENS_MAT_PATH = "Assets/Materials_Shader/Mat_WormholeGravitationalLens.mat";

    private const string WORMHOLE_PREFAB_DIR = "Assets/Prefabs_UI/Space_Structures_Prefabs";
    private const string WORMHOLE_PREFAB_PATH = "Assets/Prefabs_UI/Space_Structures_Prefabs/Wormhole_Interstellar.prefab";
    private const string WORMHOLE_PREFAB_PATH_ALT = "Assets/Prefabs_UI/Space_Structures_Prefabs/Wormhole_Interstellar 1.prefab";

    private const string HIGH_POLY_SPHERE_ASSET_PATH = "Assets/Prefabs_UI/Space_Structures_Prefabs/HighPolyWormholeSphere.asset";

    [InitializeOnLoadMethod]
    private static void AutoVerifyWormholeMaterial()
    {
        EditorApplication.delayCall += () =>
        {
            EnsureMaterialValid();
            EnsureLensMaterialValid();
            EnsureHighPolySphereMesh();
        };
    }

    /// <summary>
    /// Genera o recupera l'asset della mesh sferica ad altissima densità (Icosphere Subdiv 5, 20.480 triangoli, raggio 0.5f).
    /// </summary>
    public static Mesh EnsureHighPolySphereMesh(bool forceRegenerate = false)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(HIGH_POLY_SPHERE_ASSET_PATH);
        if (mesh == null || forceRegenerate)
        {
            if (!AssetDatabase.IsValidFolder(WORMHOLE_PREFAB_DIR))
            {
                System.IO.Directory.CreateDirectory(WORMHOLE_PREFAB_DIR);
                AssetDatabase.Refresh();
            }

            // Subdiv 4 = 5.120 triangoli e 2.562 vertici: curvatura liscia e perfetta a 60 FPS su smartphone
            Mesh newMesh = ProceduralSphereBuilder.CreateIcosphere(4, 0.5f, "HighPolyWormholeSphere");

            if (mesh != null)
            {
                mesh.Clear();
                EditorUtility.CopySerialized(newMesh, mesh);
                EditorUtility.SetDirty(mesh);
            }
            else
            {
                AssetDatabase.CreateAsset(newMesh, HIGH_POLY_SPHERE_ASSET_PATH);
                mesh = newMesh;
            }

            AssetDatabase.SaveAssets();
        }
        return mesh;
    }

    /// <summary>
    /// Verifica e riallinea il materiale e lo shader della sfera del Wormhole.
    /// </summary>
    public static Material EnsureMaterialValid()
    {
        Shader shader = Shader.Find(WORMHOLE_SHADER_NAME);
        if (shader == null)
        {
            AssetDatabase.ImportAsset(WORMHOLE_SHADER_PATH, ImportAssetOptions.ForceUpdate);
            shader = Shader.Find(WORMHOLE_SHADER_NAME);
        }

        Material wormholeMat = AssetDatabase.LoadAssetAtPath<Material>(WORMHOLE_MAT_PATH);
        if (wormholeMat == null && shader != null)
        {
            wormholeMat = new Material(shader);
            AssetDatabase.CreateAsset(wormholeMat, WORMHOLE_MAT_PATH);
            AssetDatabase.SaveAssets();
        }
        else if (wormholeMat != null && shader != null)
        {
            if (wormholeMat.shader != shader)
            {
                wormholeMat.shader = shader;
                EditorUtility.SetDirty(wormholeMat);
                AssetDatabase.SaveAssets();
            }
        }

        return wormholeMat;
    }

    /// <summary>
    /// Verifica e riallinea il materiale e lo shader del disco di lente gravitazionale Einstein puramente attrattivo.
    /// </summary>
    public static Material EnsureLensMaterialValid()
    {
        Shader shader = Shader.Find(GRAVITATIONAL_LENS_SHADER_NAME);
        if (shader == null)
        {
            AssetDatabase.ImportAsset(GRAVITATIONAL_LENS_SHADER_PATH, ImportAssetOptions.ForceUpdate);
            shader = Shader.Find(GRAVITATIONAL_LENS_SHADER_NAME);
        }

        Material lensMat = AssetDatabase.LoadAssetAtPath<Material>(GRAVITATIONAL_LENS_MAT_PATH);
        if (lensMat == null && shader != null)
        {
            lensMat = new Material(shader);
            lensMat.SetFloat("_DistortionStrength", 2.5f);
            lensMat.SetFloat("_InnerRadius", 0.0f);
            lensMat.SetFloat("_OuterRadius", 0.49f);
            lensMat.SetFloat("_FalloffPower", 2.0f);
            lensMat.SetFloat("_InnerFeather", 0.015f);
            lensMat.SetFloat("_OuterFeather", 0.06f);
            lensMat.SetFloat("_ChromaticAberration", 0.004f);
            lensMat.SetFloat("_LensingGlow", 0.25f);
            lensMat.SetFloat("_EdgeMargin", 10.0f);
            AssetDatabase.CreateAsset(lensMat, GRAVITATIONAL_LENS_MAT_PATH);
            AssetDatabase.SaveAssets();
        }
        else if (lensMat != null && shader != null)
        {
            if (lensMat.shader != shader)
            {
                lensMat.shader = shader;
            }
            lensMat.SetFloat("_InnerRadius", 0.0f);
            lensMat.SetFloat("_FalloffPower", 2.0f);
            lensMat.SetFloat("_EdgeMargin", 10.0f);
            EditorUtility.SetDirty(lensMat);
            AssetDatabase.SaveAssets();
        }

        return lensMat;
    }

    [MenuItem("Space Game/Visual/Ripara e Ricarica Materiali Wormhole")]
    public static void RepairAndReloadWormholeMaterial()
    {
        Material mat = EnsureMaterialValid();
        Material lensMat = EnsureLensMaterialValid();
        Mesh highPolyMesh = EnsureHighPolySphereMesh();

        if (mat == null)
        {
            Debug.LogError($"[WormholeSetupTool] Impossibile trovare lo shader '{WORMHOLE_SHADER_NAME}'!");
            return;
        }

        WormholeVisualController[] controllers = Object.FindObjectsByType<WormholeVisualController>(FindObjectsSortMode.None);
        foreach (var c in controllers)
        {
            // 1. Sfera
            Transform sphere = c.transform.Find("Wormhole_Sphere");
            if (sphere != null)
            {
                MeshRenderer smr = sphere.GetComponent<MeshRenderer>();
                if (smr != null && mat != null)
                {
                    smr.sharedMaterial = mat;
                    EditorUtility.SetDirty(smr);
                }

                MeshFilter smf = sphere.GetComponent<MeshFilter>();
                if (smf != null && highPolyMesh != null)
                {
                    smf.sharedMesh = highPolyMesh;
                    EditorUtility.SetDirty(smf);
                }
            }
            c.SyncPropertiesToMaterial();

            // 2. Anello di Einstein
            Transform ring = c.transform.Find("Einstein's_Ring");
            if (ring != null)
            {
                ring.localScale = new Vector3(2.6f, 2.6f, 1f);
                MeshRenderer rmr = ring.GetComponent<MeshRenderer>();
                if (rmr != null && lensMat != null)
                {
                    rmr.sharedMaterial = lensMat;
                    EditorUtility.SetDirty(rmr);
                }
                GravityDistortionController gdc = ring.GetComponent<GravityDistortionController>();
                if (gdc != null)
                {
                    gdc.useFixedDistortion = true;
                    gdc.fixedDistortion = 2.5f;
                    gdc.billboardEffect = true;
                    EditorUtility.SetDirty(gdc);
                }
            }
        }

        UpdatePrefabSphereMesh(WORMHOLE_PREFAB_PATH, highPolyMesh);
        UpdatePrefabSphereMesh(WORMHOLE_PREFAB_PATH_ALT, highPolyMesh);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("<color=green>[WormholeSetupTool]</color> Shader, Materiali e Sfera High-Poly del Wormhole ricollegati con successo!");
    }

    [MenuItem("Space Game/Visual/Applica Sfera High-Poly al Wormhole")]
    public static void ApplyHighPolySphereMenu()
    {
        Mesh highPolyMesh = EnsureHighPolySphereMesh(true);
        UpdatePrefabSphereMesh(WORMHOLE_PREFAB_PATH, highPolyMesh);
        UpdatePrefabSphereMesh(WORMHOLE_PREFAB_PATH_ALT, highPolyMesh);

        WormholeVisualController[] controllers = Object.FindObjectsByType<WormholeVisualController>(FindObjectsSortMode.None);
        foreach (var c in controllers)
        {
            Transform sphere = c.transform.Find("Wormhole_Sphere");
            if (sphere != null)
            {
                MeshFilter smf = sphere.GetComponent<MeshFilter>();
                if (smf != null && highPolyMesh != null)
                {
                    smf.sharedMesh = highPolyMesh;
                    EditorUtility.SetDirty(smf);
                }
            }
            c.EnsureHighPolyMesh(true);
            EditorUtility.SetDirty(c);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("<color=green>[WormholeSetupTool]</color> Sfera Mobile-Optimized (Icosphere Subdiv 4, 5.120 triangoli) applicata con successo a prefab e scena!");
    }

    private static void UpdatePrefabSphereMesh(string prefabPath, Mesh highPolyMesh)
    {
        if (System.IO.File.Exists(prefabPath) && highPolyMesh != null)
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            if (prefabRoot != null)
            {
                Transform sphereT = prefabRoot.transform.Find("Wormhole_Sphere");
                if (sphereT != null)
                {
                    MeshFilter mf = sphereT.GetComponent<MeshFilter>();
                    if (mf != null)
                    {
                        mf.sharedMesh = highPolyMesh;
                    }
                }
                WormholeVisualController wvc = prefabRoot.GetComponent<WormholeVisualController>();
                if (wvc != null)
                {
                    wvc.EnsureComponents();
                }
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }
    }

    [MenuItem("Space Game/Visual/Crea Wormhole (Interstellar) in Scena Attiva")]
    public static GameObject CreateWormholeInCurrentScene()
    {
        Material wormholeMat = EnsureMaterialValid();
        Material lensMat = EnsureLensMaterialValid();
        Mesh highPolyMesh = EnsureHighPolySphereMesh();

        if (wormholeMat == null)
        {
            Debug.LogError($"[WormholeSetupTool] Materiale Wormhole non trovato o shader non compilato: {WORMHOLE_MAT_PATH}");
            return null;
        }

        if (lensMat == null)
        {
            Debug.LogError($"[WormholeSetupTool] Materiale Einstein Ring non trovato o shader non compilato: {GRAVITATIONAL_LENS_MAT_PATH}");
            return null;
        }

        // 1. Root GameObject
        GameObject root = new GameObject("Wormhole_Interstellar");

        // 2. Sfera interna con mesh procedurale High-Poly
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Wormhole_Sphere";
        sphere.transform.SetParent(root.transform, false);
        sphere.transform.localPosition = Vector3.zero;
        sphere.transform.localScale = Vector3.one;

        Collider sphereCol = sphere.GetComponent<Collider>();
        if (sphereCol != null) UnityEngine.Object.DestroyImmediate(sphereCol);

        MeshFilter sphereFilter = sphere.GetComponent<MeshFilter>();
        if (sphereFilter != null && highPolyMesh != null)
        {
            sphereFilter.sharedMesh = highPolyMesh;
        }

        MeshRenderer sphereRenderer = sphere.GetComponent<MeshRenderer>();
        sphereRenderer.sharedMaterial = wormholeMat;
        sphereRenderer.shadowCastingMode = ShadowCastingMode.Off;
        sphereRenderer.receiveShadows = false;
        sphereRenderer.lightProbeUsage = LightProbeUsage.Off;
        sphereRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // Controller sulla radice
        WormholeVisualController controller = root.AddComponent<WormholeVisualController>();
        controller.EnsureComponents();

        // 3. Disco di Einstein (Quad con lente gravitazionale puramente attrattiva verso il centro)
        GameObject ringGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ringGO.name = "Einstein's_Ring";
        ringGO.transform.SetParent(root.transform, false);
        ringGO.transform.localPosition = Vector3.zero;
        // Scala 2.6x per avvolgere la sfera e distorcere la SkySphere circostante
        ringGO.transform.localScale = new Vector3(2.6f, 2.6f, 1f);

        Collider ringCol = ringGO.GetComponent<Collider>();
        if (ringCol != null) UnityEngine.Object.DestroyImmediate(ringCol);

        MeshRenderer ringRenderer = ringGO.GetComponent<MeshRenderer>();
        ringRenderer.sharedMaterial = lensMat;
        ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
        ringRenderer.receiveShadows = false;
        ringRenderer.lightProbeUsage = LightProbeUsage.Off;
        ringRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // Configurazione GravityDistortionController con distorsione fissa
        GravityDistortionController ringController = ringGO.AddComponent<GravityDistortionController>();
        ringController.ringRenderer = ringRenderer;
        ringController.useFixedDistortion = true;
        ringController.fixedDistortion = 2.5f;
        ringController.billboardEffect = true;

        // Posizionamento nel mondo di fronte alla telecamera
        if (Camera.main != null)
        {
            Transform camT = Camera.main.transform;
            root.transform.position = camT.position + camT.forward * 45f;
        }
        else
        {
            root.transform.position = new Vector3(0f, 0f, 40f);
        }

        root.transform.localScale = new Vector3(15f, 15f, 15f);

        Undo.RegisterCreatedObjectUndo(root, "Create Interstellar Wormhole with High-Poly Sphere and Inward Einstein Ring");
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log("<color=cyan>[WormholeSetupTool]</color> Wormhole con sfera High-Poly e disco di lente gravitazionale creato e selezionato con successo!");
        return root;
    }

    [MenuItem("Space Game/Visual/Rigenera Prefab Wormhole_Interstellar")]
    public static void GenerateOrUpdateWormholePrefab()
    {
        if (!AssetDatabase.IsValidFolder(WORMHOLE_PREFAB_DIR))
        {
            System.IO.Directory.CreateDirectory(WORMHOLE_PREFAB_DIR);
            AssetDatabase.Refresh();
        }

        Material wormholeMat = EnsureMaterialValid();
        Material lensMat = EnsureLensMaterialValid();
        Mesh highPolyMesh = EnsureHighPolySphereMesh();

        if (wormholeMat == null || lensMat == null)
        {
            Debug.LogError($"[WormholeSetupTool] Impossibile trovare i materiali necessari per rigenerare il prefab!");
            return;
        }

        GameObject root = new GameObject("Wormhole_Interstellar");

        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Wormhole_Sphere";
        sphere.transform.SetParent(root.transform, false);
        sphere.transform.localPosition = Vector3.zero;
        sphere.transform.localScale = Vector3.one;

        Collider sphereCol = sphere.GetComponent<Collider>();
        if (sphereCol != null) UnityEngine.Object.DestroyImmediate(sphereCol);

        MeshFilter sphereFilter = sphere.GetComponent<MeshFilter>();
        if (sphereFilter != null && highPolyMesh != null)
        {
            sphereFilter.sharedMesh = highPolyMesh;
        }

        MeshRenderer sphereRenderer = sphere.GetComponent<MeshRenderer>();
        sphereRenderer.sharedMaterial = wormholeMat;
        sphereRenderer.shadowCastingMode = ShadowCastingMode.Off;
        sphereRenderer.receiveShadows = false;
        sphereRenderer.lightProbeUsage = LightProbeUsage.Off;
        sphereRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        WormholeVisualController controller = root.AddComponent<WormholeVisualController>();
        controller.EnsureComponents();

        GameObject ringGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ringGO.name = "Einstein's_Ring";
        ringGO.transform.SetParent(root.transform, false);
        ringGO.transform.localPosition = Vector3.zero;
        ringGO.transform.localScale = new Vector3(2.6f, 2.6f, 1f);

        Collider ringCol = ringGO.GetComponent<Collider>();
        if (ringCol != null) UnityEngine.Object.DestroyImmediate(ringCol);

        MeshRenderer ringRenderer = ringGO.GetComponent<MeshRenderer>();
        ringRenderer.sharedMaterial = lensMat;
        ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
        ringRenderer.receiveShadows = false;
        ringRenderer.lightProbeUsage = LightProbeUsage.Off;
        ringRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        GravityDistortionController ringController = ringGO.AddComponent<GravityDistortionController>();
        ringController.ringRenderer = ringRenderer;
        ringController.useFixedDistortion = true;
        ringController.fixedDistortion = 2.5f;
        ringController.billboardEffect = true;

        root.transform.localScale = new Vector3(15f, 15f, 15f);

        PrefabUtility.SaveAsPrefabAsset(root, WORMHOLE_PREFAB_PATH);
        if (System.IO.File.Exists(WORMHOLE_PREFAB_PATH_ALT))
        {
            PrefabUtility.SaveAsPrefabAsset(root, WORMHOLE_PREFAB_PATH_ALT);
        }

        UnityEngine.Object.DestroyImmediate(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=cyan>[WormholeSetupTool]</color> Prefab completo con Sfera High-Poly e lente attrattiva salvato in {WORMHOLE_PREFAB_PATH}!");
    }
}
