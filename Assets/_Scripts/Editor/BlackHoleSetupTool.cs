using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tool per Unity Editor per creare, configurare, verificare e rigenerare il Buco Nero fotorealistico
/// (Gargantua - stile Interstellar) sia in modalità Raymarched volumetrica sia in modalità ibrida modulare.
/// </summary>
public static class BlackHoleSetupTool
{
    private const string RAYMARCHED_SHADER_NAME = "SpaceGame/InterstellarBlackHole";
    private const string RAYMARCHED_SHADER_PATH = "Assets/Materials_Shader/Shader_InterstellarBlackHole.shader";
    private const string RAYMARCHED_MAT_PATH = "Assets/Materials_Shader/Mat_InterstellarBlackHole_Raymarched.mat";

    private const string HORIZON_SHADER_NAME = "SpaceGame/BlackHole/EventHorizon";
    private const string HORIZON_SHADER_PATH = "Assets/Materials_Shader/Shader_BlackHole_EventHorizon.shader";
    private const string HORIZON_MAT_PATH = "Assets/Materials_Shader/Mat_BlackHole_EventHorizon.mat";

    private const string ACCRETION_SHADER_NAME = "SpaceGame/BlackHole/AccretionDisk";
    private const string ACCRETION_SHADER_PATH = "Assets/Materials_Shader/Shader_BlackHole_AccretionDisk.shader";
    private const string ACCRETION_MAT_PATH = "Assets/Materials_Shader/Mat_BlackHole_AccretionDisk.mat";

    private const string HALO_SHADER_NAME = "SpaceGame/BlackHole/LensedHalo";
    private const string HALO_SHADER_PATH = "Assets/Materials_Shader/Shader_BlackHole_LensedHalo.shader";
    private const string HALO_MAT_PATH = "Assets/Materials_Shader/Mat_BlackHole_LensedHalo.mat";

    private const string LENS_SHADER_NAME = "SpaceGame/GravitationalLensInward";
    private const string LENS_SHADER_PATH = "Assets/Materials_Shader/Shader_GravitationalLensInward.shader";
    private const string LENS_MAT_PATH = "Assets/Materials_Shader/Mat_BlackHole_GravitationalLens.mat";

    private const string PREFAB_DIR = "Assets/Prefabs_UI/Space_Structures_Prefabs";
    private const string PREFAB_PATH = "Assets/Prefabs_UI/Space_Structures_Prefabs/BlackHole_Interstellar.prefab";
    private const string PREFAB_ALT_PATH = "Assets/Prefabs_UI/Not_Core_System Prefab/BlackHole_Interstellar.prefab";
    private const string PREFAB_RESOURCE_PATH = "Assets/Resources/BlackHole_Interstellar.prefab";

    private const string MESH_DIR = "Assets/Materials_Shader/Space_Structures_Materials_Shaders";
    private const string BOUNDING_SPHERE_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_BoundingSphere.asset";
    private const string HORIZON_SPHERE_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_HorizonSphere.asset";
    private const string ACCRETION_DISK_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_AccretionDisk.asset";
    private const string UPPER_HALO_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_UpperHalo.asset";
    private const string LOWER_HALO_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_LowerHalo.asset";

    [InitializeOnLoadMethod]
    private static void AutoVerifyBlackHoleAssets()
    {
        EditorApplication.delayCall += () =>
        {
            EnsureAllMaterials();
            EnsureAllMeshes();
        };
    }

    /// <summary>
    /// Verifica o crea uno shader/materiale assegnandone i parametri iniziali di default.
    /// </summary>
    public static Material EnsureMaterial(string shaderName, string shaderPath, string matPath)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            AssetDatabase.ImportAsset(shaderPath, ImportAssetOptions.ForceUpdate);
            shader = Shader.Find(shaderName);
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null && shader != null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
        }
        else if (mat != null && shader != null && mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }

        return mat;
    }

    /// <summary>
    /// Garantisce la corretta configurazione e persistenza di tutti i materiali del buco nero.
    /// </summary>
    public static void EnsureAllMaterials()
    {
        EnsureMaterial(RAYMARCHED_SHADER_NAME, RAYMARCHED_SHADER_PATH, RAYMARCHED_MAT_PATH);
        EnsureMaterial(HORIZON_SHADER_NAME, HORIZON_SHADER_PATH, HORIZON_MAT_PATH);
        EnsureMaterial(ACCRETION_SHADER_NAME, ACCRETION_SHADER_PATH, ACCRETION_MAT_PATH);
        EnsureMaterial(HALO_SHADER_NAME, HALO_SHADER_PATH, HALO_MAT_PATH);

        Material lensMat = EnsureMaterial(LENS_SHADER_NAME, LENS_SHADER_PATH, LENS_MAT_PATH);
        if (lensMat != null)
        {
            lensMat.SetFloat("_DistortionStrength", 3.0f);
            lensMat.SetFloat("_FalloffPower", 2.0f);
            lensMat.SetFloat("_OuterRadius", 0.49f);
            lensMat.SetFloat("_ChromaticAberration", 0.005f);
            lensMat.SetFloat("_LensingGlow", 0.35f);
            EditorUtility.SetDirty(lensMat);
        }
    }

    /// <summary>
    /// Genera e memorizza le mesh procedurali necessarie per il buco nero.
    /// </summary>
    public static void EnsureAllMeshes(bool forceRegenerate = false)
    {
        if (!AssetDatabase.IsValidFolder(MESH_DIR))
        {
            System.IO.Directory.CreateDirectory(MESH_DIR);
            AssetDatabase.Refresh();
        }

        // 1. Bounding Sphere (Icosphere subdiv 3, r=6.0)
        EnsureSavedMesh(BOUNDING_SPHERE_PATH, () => ProceduralSphereBuilder.CreateIcosphere(3, 6.0f, "BlackHole_BoundingSphere"), forceRegenerate);

        // 2. Horizon Sphere (Icosphere subdiv 4, r=1.0)
        EnsureSavedMesh(HORIZON_SPHERE_PATH, () => ProceduralSphereBuilder.CreateIcosphere(4, 1.0f, "BlackHole_HorizonSphere"), forceRegenerate);

        // 3. Accretion Disk (Anulare XZ)
        EnsureSavedMesh(ACCRETION_DISK_PATH, () => ProceduralDiskBuilder.CreateAnnularDisk(1.55f, 5.2f, 128, 16, "BlackHole_AccretionDisk"), forceRegenerate);

        // 4. Upper Halo
        EnsureSavedMesh(UPPER_HALO_PATH, () => ProceduralDiskBuilder.CreateCurvedLensedHalo(1.35f, 4.9f, 96, 12, true, "BlackHole_UpperHalo"), forceRegenerate);

        // 5. Lower Halo
        EnsureSavedMesh(LOWER_HALO_PATH, () => ProceduralDiskBuilder.CreateCurvedLensedHalo(1.35f, 4.9f, 96, 12, false, "BlackHole_LowerHalo"), forceRegenerate);
    }

    private static Mesh EnsureSavedMesh(string assetPath, System.Func<Mesh> meshGenerator, bool forceRegenerate)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (mesh == null || forceRegenerate)
        {
            Mesh newMesh = meshGenerator();
            if (mesh != null)
            {
                mesh.Clear();
                EditorUtility.CopySerialized(newMesh, mesh);
                EditorUtility.SetDirty(mesh);
            }
            else
            {
                AssetDatabase.CreateAsset(newMesh, assetPath);
                mesh = newMesh;
            }
            AssetDatabase.SaveAssets();
        }
        return mesh;
    }

    [MenuItem("Space Game/Visual/Crea Buco Nero (Interstellar) in Scena Attiva")]
    public static GameObject CreateBlackHoleInActiveScene()
    {
        EnsureAllMaterials();
        EnsureAllMeshes();

        GameObject root = BuildBlackHoleHierarchy();

        if (Camera.main != null)
        {
            Transform camT = Camera.main.transform;
            root.transform.position = camT.position + camT.forward * 45f;
            // Leggera inclinazione di 15 gradi per ammirare sia il disco frontale che gli archi gravitazionali
            root.transform.rotation = Quaternion.Euler(15f, camT.eulerAngles.y, 0f);
        }
        else
        {
            root.transform.position = new Vector3(0f, 0f, 40f);
            root.transform.rotation = Quaternion.Euler(15f, 0f, 0f);
        }

        root.transform.localScale = Vector3.one * 5.0f;

        Undo.RegisterCreatedObjectUndo(root, "Create Interstellar Black Hole");
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log("<color=cyan>[BlackHoleSetupTool]</color> Buco Nero Gargantua (Interstellar) creato e posizionato con successo nella scena attiva!");
        return root;
    }

    [MenuItem("Space Game/Visual/Rigenera Prefab Buco Nero (Interstellar)")]
    public static void RegenerateBlackHolePrefabMenu()
    {
        EnsureAllMaterials();
        EnsureAllMeshes();

        if (!AssetDatabase.IsValidFolder(PREFAB_DIR))
        {
            System.IO.Directory.CreateDirectory(PREFAB_DIR);
            AssetDatabase.Refresh();
        }

        GameObject root = BuildBlackHoleHierarchy();
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.Euler(15f, 0f, 0f);
        root.transform.localScale = Vector3.one * 5.0f;

        PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);

        if (System.IO.Directory.Exists("Assets/Prefabs_UI/Not_Core_System Prefab"))
        {
            PrefabUtility.SaveAsPrefabAsset(root, PREFAB_ALT_PATH);
        }

        if (System.IO.Directory.Exists("Assets/Resources"))
        {
            PrefabUtility.SaveAsPrefabAsset(root, PREFAB_RESOURCE_PATH);
        }

        Object.DestroyImmediate(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=green>[BlackHoleSetupTool]</color> Prefab Buco Nero (Interstellar) salvato con successo in {PREFAB_PATH}!");
    }

    [MenuItem("Space Game/Visual/Ripara e Ricarica Materiali Buco Nero")]
    public static void RepairAndReloadBlackHoleMenu()
    {
        EnsureAllMaterials();
        EnsureAllMeshes(true);

        BlackHoleVisualController[] controllers = Object.FindObjectsByType<BlackHoleVisualController>(FindObjectsSortMode.None);
        foreach (var c in controllers)
        {
            c.EnsureComponentReferences();
            c.SyncMaterialProperties();
            EditorUtility.SetDirty(c);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("<color=green>[BlackHoleSetupTool]</color> Materiali, Shader e Mesh del Buco Nero ricaricati con successo!");
    }

    /// <summary>
    /// Costruisce l'intera gerarchia di GameObject per il buco nero fotorealistico.
    /// </summary>
    public static GameObject BuildBlackHoleHierarchy()
    {
        Material raymarchedMat = AssetDatabase.LoadAssetAtPath<Material>(RAYMARCHED_MAT_PATH);
        Material horizonMat = AssetDatabase.LoadAssetAtPath<Material>(HORIZON_MAT_PATH);
        Material accretionMat = AssetDatabase.LoadAssetAtPath<Material>(ACCRETION_MAT_PATH);
        Material haloMat = AssetDatabase.LoadAssetAtPath<Material>(HALO_MAT_PATH);
        Material lensMat = AssetDatabase.LoadAssetAtPath<Material>(LENS_MAT_PATH);

        Mesh boundingSphereMesh = AssetDatabase.LoadAssetAtPath<Mesh>(BOUNDING_SPHERE_PATH);
        Mesh horizonSphereMesh = AssetDatabase.LoadAssetAtPath<Mesh>(HORIZON_SPHERE_PATH);
        Mesh accretionDiskMesh = AssetDatabase.LoadAssetAtPath<Mesh>(ACCRETION_DISK_PATH);
        Mesh upperHaloMesh = AssetDatabase.LoadAssetAtPath<Mesh>(UPPER_HALO_PATH);
        Mesh lowerHaloMesh = AssetDatabase.LoadAssetAtPath<Mesh>(LOWER_HALO_PATH);

        // 1. Radice
        GameObject root = new GameObject("BlackHole_Interstellar");
        BlackHoleVisualController controller = root.AddComponent<BlackHoleVisualController>();

        // 2. Volume Raymarched (Default Mode: Cinematic Ultra)
        GameObject volumeGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        volumeGO.name = "BlackHole_Raymarched_Volume";
        volumeGO.transform.SetParent(root.transform, false);
        volumeGO.transform.localPosition = Vector3.zero;
        float initBoundRadius = controller.GetBoundingRadius();
        float initVolScale = (initBoundRadius * 1.08f) / 6.0f;
        volumeGO.transform.localScale = Vector3.one * initVolScale;

        Collider colVol = volumeGO.GetComponent<Collider>();
        if (colVol != null) Object.DestroyImmediate(colVol);

        MeshFilter mfVol = volumeGO.GetComponent<MeshFilter>();
        if (mfVol != null && boundingSphereMesh != null) mfVol.sharedMesh = boundingSphereMesh;

        MeshRenderer mrVol = volumeGO.GetComponent<MeshRenderer>();
        mrVol.sharedMaterial = raymarchedMat;
        mrVol.shadowCastingMode = ShadowCastingMode.Off;
        mrVol.receiveShadows = false;
        mrVol.lightProbeUsage = LightProbeUsage.Off;
        mrVol.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // 3. Gruppo Modulare Geometria (per modalità ibrida o mobile)
        GameObject modGroup = new GameObject("BlackHole_Modular_Group");
        modGroup.transform.SetParent(root.transform, false);
        modGroup.transform.localPosition = Vector3.zero;

        // 3a. Orizzonte degli Eventi (Sfera nera centrale)
        GameObject horizonGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        horizonGO.name = "EventHorizon_Core";
        horizonGO.transform.SetParent(modGroup.transform, false);
        horizonGO.transform.localPosition = Vector3.zero;
        horizonGO.transform.localScale = Vector3.one;

        Collider colHor = horizonGO.GetComponent<Collider>();
        if (colHor != null) Object.DestroyImmediate(colHor);

        MeshFilter mfHor = horizonGO.GetComponent<MeshFilter>();
        if (mfHor != null && horizonSphereMesh != null) mfHor.sharedMesh = horizonSphereMesh;

        MeshRenderer mrHor = horizonGO.GetComponent<MeshRenderer>();
        mrHor.sharedMaterial = horizonMat;
        mrHor.shadowCastingMode = ShadowCastingMode.Off;
        mrHor.receiveShadows = false;

        // 3b. Disco di Accrescimento Equatoriale
        GameObject diskGO = new GameObject("AccretionDisk_Equatorial");
        diskGO.transform.SetParent(modGroup.transform, false);
        diskGO.transform.localPosition = Vector3.zero;

        MeshFilter mfDisk = diskGO.AddComponent<MeshFilter>();
        if (accretionDiskMesh != null) mfDisk.sharedMesh = accretionDiskMesh;

        MeshRenderer mrDisk = diskGO.AddComponent<MeshRenderer>();
        mrDisk.sharedMaterial = accretionMat;
        mrDisk.shadowCastingMode = ShadowCastingMode.Off;
        mrDisk.receiveShadows = false;

        // 3c. Arco Lensed Superiore
        GameObject upperHaloGO = new GameObject("AccretionDisk_UpperHalo");
        upperHaloGO.transform.SetParent(modGroup.transform, false);
        upperHaloGO.transform.localPosition = Vector3.zero;

        MeshFilter mfUpper = upperHaloGO.AddComponent<MeshFilter>();
        if (upperHaloMesh != null) mfUpper.sharedMesh = upperHaloMesh;

        MeshRenderer mrUpper = upperHaloGO.AddComponent<MeshRenderer>();
        mrUpper.sharedMaterial = haloMat;
        mrUpper.shadowCastingMode = ShadowCastingMode.Off;
        mrUpper.receiveShadows = false;

        // 3d. Arco Lensed Inferiore
        GameObject lowerHaloGO = new GameObject("AccretionDisk_LowerHalo");
        lowerHaloGO.transform.SetParent(modGroup.transform, false);
        lowerHaloGO.transform.localPosition = Vector3.zero;

        MeshFilter mfLower = lowerHaloGO.AddComponent<MeshFilter>();
        if (lowerHaloMesh != null) mfLower.sharedMesh = lowerHaloMesh;

        MeshRenderer mrLower = lowerHaloGO.AddComponent<MeshRenderer>();
        mrLower.sharedMaterial = haloMat;
        mrLower.shadowCastingMode = ShadowCastingMode.Off;
        mrLower.receiveShadows = false;

        // 3e. Quad Lente Gravitazionale di Einstein (distorsione sfondo)
        GameObject lensGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        lensGO.name = "Einstein_GravitationalLens";
        lensGO.transform.SetParent(modGroup.transform, false);
        lensGO.transform.localPosition = Vector3.zero;
        float lensDiameter = initBoundRadius * 2.2f;
        lensGO.transform.localScale = new Vector3(lensDiameter, lensDiameter, 1f);

        Collider colLens = lensGO.GetComponent<Collider>();
        if (colLens != null) Object.DestroyImmediate(colLens);

        MeshRenderer mrLens = lensGO.GetComponent<MeshRenderer>();
        mrLens.sharedMaterial = lensMat;
        mrLens.shadowCastingMode = ShadowCastingMode.Off;
        mrLens.receiveShadows = false;

        GravityDistortionController gdc = lensGO.AddComponent<GravityDistortionController>();
        gdc.ringRenderer = mrLens;
        gdc.useFixedDistortion = true;
        gdc.fixedDistortion = 3.0f;
        gdc.billboardEffect = true;

        // Configura il controller e sincronizza
        controller.EnsureComponentReferences();
        controller.ApplyPreset(BlackHoleVisualController.RenderPreset.Cinematic_Ultra);
        controller.SyncMaterialProperties();

        return root;
    }
}
