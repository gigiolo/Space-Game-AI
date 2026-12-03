using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tool di automazione per generare mesh procedurali continue, materiali URP e il Prefab 3D
/// della Stella Fotorealistica ottimizzata per dispositivi Mobile.
/// </summary>
public static class PhotorealisticStarSetupTool
{
    private const string MESH_DIR = "Assets/Materials_Shader/Space_Structures_Materials_Shaders";
    private const string PREFAB_DIR = "Assets/Prefabs_UI/Space_Structures_Prefabs";
    private const string RES_DIR = "Assets/Resources";

    public const string MESH_LOD0_PATH = MESH_DIR + "/Star_Sphere_LOD0.asset";
    public const string MESH_LOD1_PATH = MESH_DIR + "/Star_Sphere_LOD1.asset";
    public const string MESH_LOD2_PATH = MESH_DIR + "/Star_Sphere_LOD2.asset";
    public const string MESH_PROMINENCE_PATH = MESH_DIR + "/Star_Prominences_Mesh.asset";

    public const string MAT_STAR_PATH = "Assets/Materials_Shader/Mat_PhotorealisticStar_Sun.mat";
    public const string MAT_PROMINENCE_PATH = "Assets/Materials_Shader/Mat_StarProminences.mat";
    public const string MAT_CORONA_PATH = "Assets/Materials_Shader/Mat_StarCorona.mat";

    public const string SHADER_STAR_PATH = "Assets/Materials_Shader/Shader_PhotorealisticStar.shader";
    public const string SHADER_PROMINENCE_PATH = "Assets/Materials_Shader/Shader_StarProminences.shader";
    public const string SHADER_CORONA_PATH = "Assets/Materials_Shader/Shader_SunCorona.shader";

    public const string PREFAB_MAIN_PATH = PREFAB_DIR + "/PhotorealisticStar.prefab";
    public const string PREFAB_RES_PATH = RES_DIR + "/PhotorealisticStar.prefab";

    [InitializeOnLoadMethod]
    private static void AutoSetupStarAssets()
    {
        EditorApplication.delayCall += () =>
        {
            BuildAllStarAssets(false);
            PhotorealisticStarVerificationTest.RunFullVerification();
        };
    }

    [MenuItem("Space Game/Visual/Rigenera Prefab Stella Fotorealistica")]
    public static void BuildAllStarAssetsMenuItem()
    {
        BuildAllStarAssets(true);
    }

    [MenuItem("Space Game/Visual/Istantanea Stella nella Scena Attiva")]
    public static void SpawnStarInActiveScene()
    {
        BuildAllStarAssets(false);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_MAIN_PATH);
        if (prefab != null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "PhotorealisticStar_Instance";
            instance.transform.position = Vector3.zero;
            Selection.activeGameObject = instance;
            Undo.RegisterCreatedObjectUndo(instance, "Spawn Photorealistic Star");
            Debug.Log("<color=green>[PhotorealisticStarSetupTool]</color> Stella fotorealistica spawnata nella scena attiva!");
        }
    }

    public static void BuildAllStarAssets(bool forceRegenerate = true)
    {
        Debug.Log("<color=yellow>[PhotorealisticStarSetupTool]</color> Avvio generazione asset Stella Fotorealistica...");

        EnsureDirectories();
        EnsureMeshes(forceRegenerate);
        EnsureMaterials(forceRegenerate);
        CreateOrUpdatePrefabs();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("<color=cyan>[PhotorealisticStarSetupTool]</color> Prefab Stella Fotorealistica completato con successo!");
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists(MESH_DIR)) Directory.CreateDirectory(MESH_DIR);
        if (!Directory.Exists(PREFAB_DIR)) Directory.CreateDirectory(PREFAB_DIR);
        if (!Directory.Exists(RES_DIR)) Directory.CreateDirectory(RES_DIR);
    }

    private static void EnsureMeshes(bool forceRegenerate)
    {
        // 1. LOD 0: Geodesic Icosphere subdiv 4 (5.120 tris) - curvatura perfetta da 0.05m di distanza
        EnsureSavedMesh(MESH_LOD0_PATH, () => ProceduralSphereBuilder.CreateIcosphere(4, 0.5f, "Star_Sphere_LOD0"), forceRegenerate);

        // 2. LOD 1: Subdiv 3 (1.280 tris) - media distanza
        EnsureSavedMesh(MESH_LOD1_PATH, () => ProceduralSphereBuilder.CreateIcosphere(3, 0.5f, "Star_Sphere_LOD1"), forceRegenerate);

        // 3. LOD 2: Subdiv 2 (320 tris) - background e lunga distanza mobile
        EnsureSavedMesh(MESH_LOD2_PATH, () => ProceduralSphereBuilder.CreateIcosphere(2, 0.5f, "Star_Sphere_LOD2"), forceRegenerate);

        // 4. Mesh guscio protuberanze (raggio 0.515, concentrica)
        EnsureSavedMesh(MESH_PROMINENCE_PATH, () => ProceduralSphereBuilder.CreateIcosphere(4, 0.515f, "Star_Prominences_Mesh"), forceRegenerate);
    }

    private static Mesh EnsureSavedMesh(string assetPath, Func<Mesh> generator, bool forceRegenerate)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (mesh == null || forceRegenerate)
        {
            Mesh newMesh = generator();
            if (mesh != null)
            {
                mesh.Clear();
                EditorUtility.CopySerialized(newMesh, mesh);
                UnityEngine.Object.DestroyImmediate(newMesh);
            }
            else
            {
                mesh = newMesh;
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
            EditorUtility.SetDirty(mesh);
        }
        return mesh;
    }

    private static void EnsureMaterials(bool forceRegenerate)
    {
        // 1. Materiale Fotosfera Stella
        Shader starShader = Shader.Find("SpaceGame/PhotorealisticStar");
        if (starShader == null) starShader = AssetDatabase.LoadAssetAtPath<Shader>(SHADER_STAR_PATH);

        Material starMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_STAR_PATH);
        if (starMat == null)
        {
            starMat = new Material(starShader) { name = "Mat_PhotorealisticStar_Sun" };
            AssetDatabase.CreateAsset(starMat, MAT_STAR_PATH);
        }
        else if (starMat.shader != starShader && starShader != null)
        {
            starMat.shader = starShader;
        }

        starMat.SetColor("_CoreColor", new Color(3.8f, 3.8f, 3.5f, 1f));
        starMat.SetColor("_PhotosphereColor", new Color(2.8f, 2.1f, 0.65f, 1f));
        starMat.SetColor("_LimbColor", new Color(1.9f, 0.85f, 0.15f, 1f));
        starMat.SetColor("_IntergranularColor", new Color(0.65f, 0.22f, 0.05f, 1f));
        starMat.SetColor("_ChromosphereColor", new Color(3.5f, 1.1f, 0.35f, 1f));

        starMat.SetFloat("_LimbDarkeningCoeff", 0.38f);
        starMat.SetFloat("_LimbDarkeningPower", 1.25f);
        starMat.SetFloat("_RimIntensity", 1.8f);
        starMat.SetFloat("_RimPower", 3.5f);

        starMat.SetFloat("_GranulationScale", 36.0f);
        starMat.SetFloat("_GranulationContrast", 1.3f);
        starMat.SetFloat("_MicroGranulationScale", 140.0f);
        starMat.SetFloat("_MicroGranulationStrength", 0.85f);
        starMat.SetFloat("_UltraGranulationScale", 480.0f);
        starMat.SetFloat("_UltraGranulationStrength", 0.50f);
        starMat.SetFloat("_NormalRelief", 0.65f);

        starMat.SetFloat("_BoilingSpeed", 0.45f);
        starMat.SetFloat("_DifferentialRotationSpeed", 0.08f);

        starMat.SetFloat("_SunspotIntensity", 0.70f);
        starMat.SetFloat("_SunspotScale", 5.5f);
        starMat.SetFloat("_SunspotThreshold", 0.46f);

        starMat.SetFloat("_EmissionMultiplier", 2.6f);
        starMat.SetFloat("_ProximityExposureDamping", 0.60f);
        starMat.SetFloat("_CloseUpDistance", 6.0f);
        starMat.SetFloat("_FarDistance", 35.0f);
        starMat.SetFloat("_StarRadius", 0.5f);
        starMat.EnableKeyword("_SUNSPOTS_ON");
        starMat.EnableKeyword("_MOBILE_BALANCED");
        EditorUtility.SetDirty(starMat);

        // 2. Materiale Protuberanze Solari
        Shader promShader = Shader.Find("SpaceGame/StarProminences");
        if (promShader == null) promShader = AssetDatabase.LoadAssetAtPath<Shader>(SHADER_PROMINENCE_PATH);

        Material promMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_PROMINENCE_PATH);
        if (promMat == null)
        {
            promMat = new Material(promShader) { name = "Mat_StarProminences" };
            AssetDatabase.CreateAsset(promMat, MAT_PROMINENCE_PATH);
        }
        else if (promMat.shader != promShader && promShader != null)
        {
            promMat.shader = promShader;
        }

        promMat.SetColor("_ProminenceColor", new Color(3.5f, 0.7f, 0.25f, 1.0f));
        promMat.SetColor("_CoreFlareColor", new Color(4.5f, 3.8f, 2.2f, 1.0f));
        promMat.SetColor("_CoronaMistColor", new Color(1.2f, 0.5f, 0.1f, 1.0f));
        promMat.SetFloat("_EruptionHeight", 0.08f);
        promMat.SetFloat("_LoopDensity", 10.0f);
        promMat.SetFloat("_FilamentSharpness", 4.0f);
        promMat.SetFloat("_AnimationSpeed", 0.35f);
        promMat.SetFloat("_LimbSharpness", 3.2f);
        promMat.SetFloat("_ProminenceIntensity", 2.4f);
        promMat.SetFloat("_CameraFadeDistance", 0.04f);
        promMat.SetFloat("_FarFadeDistance", 30.0f);
        promMat.SetFloat("_StarRadius", 0.5f);
        EditorUtility.SetDirty(promMat);

        // 3. Materiale Corona Stella
        Shader coronaShader = Shader.Find("SpaceGame/SunCorona");
        if (coronaShader == null) coronaShader = AssetDatabase.LoadAssetAtPath<Shader>(SHADER_CORONA_PATH);

        Material coronaMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_CORONA_PATH);
        if (coronaMat == null)
        {
            coronaMat = new Material(coronaShader) { name = "Mat_StarCorona" };
            AssetDatabase.CreateAsset(coronaMat, MAT_CORONA_PATH);
        }
        else if (coronaMat.shader != coronaShader && coronaShader != null)
        {
            coronaMat.shader = coronaShader;
        }

        coronaMat.SetColor("_CoreColor", new Color(3.5f, 3.8f, 4.2f, 1.0f));
        coronaMat.SetColor("_CoronaColor", new Color(1.8f, 2.0f, 2.4f, 1.0f));
        coronaMat.SetColor("_RaysColor", new Color(2.2f, 2.5f, 3.0f, 1.0f));
        coronaMat.SetColor("_StreakColor", new Color(2.5f, 2.8f, 3.4f, 1.0f));
        coronaMat.SetColor("_CrossColor", new Color(3.0f, 3.2f, 3.8f, 1.0f));
        coronaMat.SetFloat("_OverallIntensity", 1.0f);
        coronaMat.SetFloat("_CoronaIntensity", 0.9f);
        coronaMat.SetFloat("_RayIntensity", 2.1f);
        coronaMat.SetFloat("_CrossIntensity", 2.5f);
        coronaMat.SetFloat("_StreakIntensity", 3.0f);
        coronaMat.SetFloat("_StarRadius", 0.5f);
        EditorUtility.SetDirty(coronaMat);
    }

    private static void CreateOrUpdatePrefabs()
    {
        Mesh meshLOD0 = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_LOD0_PATH);
        Mesh meshLOD1 = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_LOD1_PATH);
        Mesh meshLOD2 = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_LOD2_PATH);
        Mesh meshProm = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PROMINENCE_PATH);

        Material matStar = AssetDatabase.LoadAssetAtPath<Material>(MAT_STAR_PATH);
        Material matProm = AssetDatabase.LoadAssetAtPath<Material>(MAT_PROMINENCE_PATH);
        Material matCorona = AssetDatabase.LoadAssetAtPath<Material>(MAT_CORONA_PATH);

        // Costruisci Gerarchia GameObject
        GameObject root = new GameObject("PhotorealisticStar");

        // 1. Controller Stella
        PhotorealisticStar starCtrl = root.AddComponent<PhotorealisticStar>();

        // 2. Sphere Collider
        SphereCollider collider = root.AddComponent<SphereCollider>();
        collider.radius = 0.5f;
        collider.isTrigger = true;

        // 3. LODGroup
        LODGroup lodGroup = root.AddComponent<LODGroup>();

        // Child LOD 0
        GameObject lod0GO = new GameObject("Star_Photosphere_LOD0");
        lod0GO.transform.SetParent(root.transform, false);
        MeshFilter mf0 = lod0GO.AddComponent<MeshFilter>();
        mf0.sharedMesh = meshLOD0;
        MeshRenderer mr0 = lod0GO.AddComponent<MeshRenderer>();
        mr0.sharedMaterial = matStar;
        mr0.shadowCastingMode = ShadowCastingMode.Off;
        mr0.receiveShadows = false;

        // Child LOD 1
        GameObject lod1GO = new GameObject("Star_Photosphere_LOD1");
        lod1GO.transform.SetParent(root.transform, false);
        MeshFilter mf1 = lod1GO.AddComponent<MeshFilter>();
        mf1.sharedMesh = meshLOD1;
        MeshRenderer mr1 = lod1GO.AddComponent<MeshRenderer>();
        mr1.sharedMaterial = matStar;
        mr1.shadowCastingMode = ShadowCastingMode.Off;
        mr1.receiveShadows = false;

        // Child LOD 2
        GameObject lod2GO = new GameObject("Star_Photosphere_LOD2");
        lod2GO.transform.SetParent(root.transform, false);
        MeshFilter mf2 = lod2GO.AddComponent<MeshFilter>();
        mf2.sharedMesh = meshLOD2;
        MeshRenderer mr2 = lod2GO.AddComponent<MeshRenderer>();
        mr2.sharedMaterial = matStar;
        mr2.shadowCastingMode = ShadowCastingMode.Off;
        mr2.receiveShadows = false;

        // Child Protuberanze Solari
        GameObject promGO = new GameObject("Star_Prominences");
        promGO.transform.SetParent(root.transform, false);
        MeshFilter mfProm = promGO.AddComponent<MeshFilter>();
        mfProm.sharedMesh = meshProm;
        MeshRenderer mrProm = promGO.AddComponent<MeshRenderer>();
        mrProm.sharedMaterial = matProm;
        mrProm.shadowCastingMode = ShadowCastingMode.Off;
        mrProm.receiveShadows = false;

        // Configura LODGroup con soglie ottimizzate e transizione continua priva di pop
        LOD[] lods = new LOD[3];
        lods[0] = new LOD(0.08f, new Renderer[] { mr0, mrProm });
        lods[1] = new LOD(0.02f, new Renderer[] { mr1, mrProm });
        lods[2] = new LOD(0.002f, new Renderer[] { mr2, mrProm });
        lodGroup.SetLODs(lods);
        lodGroup.fadeMode = LODFadeMode.CrossFade;
        lodGroup.animateCrossFading = true;
        lodGroup.RecalculateBounds();

        // Child Corona
        GameObject coronaGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        coronaGO.name = "Star_Corona";
        coronaGO.transform.SetParent(root.transform, false);
        coronaGO.transform.localScale = new Vector3(14.0f, 14.0f, 14.0f);
        Collider coronaCol = coronaGO.GetComponent<Collider>();
        if (coronaCol != null) UnityEngine.Object.DestroyImmediate(coronaCol);

        MeshRenderer mrCorona = coronaGO.GetComponent<MeshRenderer>();
        mrCorona.sharedMaterial = matCorona;
        mrCorona.shadowCastingMode = ShadowCastingMode.Off;
        mrCorona.receiveShadows = false;

        SunHaloController haloCtrl = coronaGO.AddComponent<SunHaloController>();
        haloCtrl.haloSize = 14.0f;
        haloCtrl.overallIntensity = 1.0f;
        haloCtrl.coronaIntensity = 1.0f;
        haloCtrl.rayIntensity = 2.2f;
        haloCtrl.streakIntensity = 2.8f;
        haloCtrl.maxLumaClamp = 10.0f;

        // Child Luce Stellare
        GameObject lightGO = new GameObject("Star_Light");
        lightGO.transform.SetParent(root.transform, false);
        Light lightComp = lightGO.AddComponent<Light>();
        lightComp.type = LightType.Point;
        lightComp.color = new Color(1.0f, 0.96f, 0.88f);
        lightComp.intensity = 3.0f;
        lightComp.range = 500f;
        lightComp.shadows = LightShadows.None;

        // Aggiorna riferimenti nel controller
        starCtrl.AutoFindReferences();
        starCtrl.ApplySpectralType(PhotorealisticStar.StarSpectralType.YellowDwarf_G);
        starCtrl.ApplyPerformancePreset(PhotorealisticStar.MobilePerformancePreset.MobileBalanced);
        starCtrl.ApplyAllMaterialProperties();

        // Salva come Prefab
        PrefabUtility.SaveAsPrefabAsset(root, PREFAB_MAIN_PATH);
        PrefabUtility.SaveAsPrefabAsset(root, PREFAB_RES_PATH);

        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log("<color=green>[PhotorealisticStarSetupTool]</color> Prefab serializzati in: " + PREFAB_MAIN_PATH + " e " + PREFAB_RES_PATH);
    }
}
