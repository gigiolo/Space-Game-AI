using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tool per Unity Editor che genera automaticamente mesh procedurali, materiali URP e i prefab 3D
/// della Stella di Neutroni / Pulsar (ispirata alla simulazione Pulsar di Stargaze / Space Engine).
/// </summary>
public static class NeutronStarSetupTool
{
    private const string MESH_DIR = "Assets/Materials_Shader/Space_Structures_Materials_Shaders";
    private const string MAT_DIR = "Assets/Materials_Shader";
    private const string PREFAB_DIR = "Assets/Prefabs_UI/Space_Structures_Prefabs";
    private const string RES_DIR = "Assets/Resources";

    // Mesh paths
    public const string MESH_CORE_LOD0_PATH = MESH_DIR + "/NeutronStar_Core_LOD0.asset";
    public const string MESH_CORE_LOD1_PATH = MESH_DIR + "/NeutronStar_Core_LOD1.asset";
    public const string MESH_CORE_LOD2_PATH = MESH_DIR + "/NeutronStar_Core_LOD2.asset";
    public const string MESH_ATMOSPHERE_PATH = MESH_DIR + "/NeutronStar_Atmosphere.asset";
    public const string MESH_JET_CORE_PATH = MESH_DIR + "/NeutronStar_JetCore.asset";
    public const string MESH_JET_SHEATH_PATH = MESH_DIR + "/NeutronStar_JetSheath.asset";
    public const string MESH_FIELD_INNER_PATH = MESH_DIR + "/NeutronStar_FieldLines_Inner.asset";
    public const string MESH_FIELD_OUTER_PATH = MESH_DIR + "/NeutronStar_FieldLines_Outer.asset";
    public const string MESH_DISK_PATH = MESH_DIR + "/NeutronStar_AccretionDisk.asset";
    public const string MESH_ARCH_UPPER_PATH = MESH_DIR + "/NeutronStar_LensedArch_Upper.asset";
    public const string MESH_ARCH_LOWER_PATH = MESH_DIR + "/NeutronStar_LensedArch_Lower.asset";

    // Shader paths & names
    public const string SHADER_SURFACE_PATH = MAT_DIR + "/Shader_NeutronStar_Surface.shader";
    public const string SHADER_SURFACE_NAME = "SpaceGame/NeutronStar/Surface";
    public const string SHADER_ATMOS_PATH = MAT_DIR + "/Shader_NeutronStar_Atmosphere.shader";
    public const string SHADER_ATMOS_NAME = "SpaceGame/NeutronStar/Atmosphere";
    public const string SHADER_JET_PATH = MAT_DIR + "/Shader_NeutronStar_PulsarJet.shader";
    public const string SHADER_JET_NAME = "SpaceGame/NeutronStar/PulsarJet";
    public const string SHADER_FIELD_PATH = MAT_DIR + "/Shader_NeutronStar_MagneticField.shader";
    public const string SHADER_FIELD_NAME = "SpaceGame/NeutronStar/MagneticField";
    public const string SHADER_DISK_PATH = MAT_DIR + "/Shader_NeutronStar_AccretionDisk.shader";
    public const string SHADER_DISK_NAME = "SpaceGame/NeutronStar/AccretionDisk";
    public const string SHADER_HALO_PATH = MAT_DIR + "/Shader_NeutronStar_LensedHalo.shader";
    public const string SHADER_HALO_NAME = "SpaceGame/NeutronStar/LensedHalo";
    public const string SHADER_LENS_PATH = MAT_DIR + "/Shader_GravitationalLensInward.shader";
    public const string SHADER_LENS_NAME = "SpaceGame/GravitationalLensInward";
    public const string SHADER_CORONA_PATH = MAT_DIR + "/Shader_SunCorona.shader";
    public const string SHADER_CORONA_NAME = "SpaceGame/SunCorona";

    // Material paths
    public const string MAT_SURFACE_PATH = MAT_DIR + "/Mat_NeutronStar_Surface.mat";
    public const string MAT_ATMOS_PATH = MAT_DIR + "/Mat_NeutronStar_Atmosphere.mat";
    public const string MAT_JET_CORE_PATH = MAT_DIR + "/Mat_NeutronStar_JetCore.mat";
    public const string MAT_JET_SHEATH_PATH = MAT_DIR + "/Mat_NeutronStar_JetSheath.mat";
    public const string MAT_FIELD_INNER_PATH = MAT_DIR + "/Mat_NeutronStar_MagneticField_Inner.mat";
    public const string MAT_FIELD_OUTER_PATH = MAT_DIR + "/Mat_NeutronStar_MagneticField_Outer.mat";
    public const string MAT_DISK_PATH = MAT_DIR + "/Mat_NeutronStar_AccretionDisk.mat";
    public const string MAT_HALO_PATH = MAT_DIR + "/Mat_NeutronStar_LensedHalo.mat";
    public const string MAT_LENS_PATH = MAT_DIR + "/Mat_NeutronStar_GravitationalLens.mat";
    public const string MAT_CORONA_PATH = MAT_DIR + "/Mat_NeutronStar_Corona.mat";

    // Prefab paths
    public const string PREFAB_MAIN_PATH = PREFAB_DIR + "/NeutronStar_Pulsar.prefab";
    public const string PREFAB_RES_PATH = RES_DIR + "/NeutronStar_Pulsar.prefab";

    [MenuItem("Space Game/Visual/Rigenera Prefab Stella di Neutroni (Pulsar)")]
    public static void BuildAllAssetsMenu()
    {
        BuildAllAssets(true);
    }

    [MenuItem("Space Game/Visual/Crea Stella di Neutroni (Pulsar) in Scena Attiva")]
    public static GameObject SpawnNeutronStarInActiveScene()
    {
        BuildAllAssets(false);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_MAIN_PATH);
        if (prefab == null)
        {
            Debug.LogError("[NeutronStarSetupTool] Prefab non trovato in " + PREFAB_MAIN_PATH);
            return null;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = "NeutronStar_Pulsar_Instance";

        if (Camera.main != null)
        {
            Transform camT = Camera.main.transform;
            instance.transform.position = camT.position + camT.forward * 28f;
            instance.transform.rotation = Quaternion.Euler(14f, camT.eulerAngles.y, -8f);
        }
        else
        {
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.Euler(14f, 0f, -8f);
        }

        Undo.RegisterCreatedObjectUndo(instance, "Create Neutron Star Pulsar");
        Selection.activeGameObject = instance;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("<color=cyan>[NeutronStarSetupTool]</color> Stella di Neutroni (Pulsar) inserita nella scena attiva!");
        return instance;
    }

    /// <summary>
    /// Entry-point utilizzabile anche in Unity batchmode: -executeMethod NeutronStarSetupTool.BuildAllAssetsBatch
    /// </summary>
    public static void BuildAllAssetsBatch()
    {
        BuildAllAssets(true);
    }

    public static void BuildAllAssets(bool forceRegenerate = true)
    {
        EnsureDirectories();
        EnsureAllMeshes(forceRegenerate);
        bool materialsOk = EnsureAllMaterials();
        BuildAndSavePrefabs();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        if (materialsOk)
        {
            Debug.Log($"<color=green>[NeutronStarSetupTool]</color> Asset e Prefab Stella di Neutroni (Pulsar) salvati con successo in {PREFAB_MAIN_PATH} e {PREFAB_RES_PATH}!");
        }
        else
        {
            Debug.LogError($"[NeutronStarSetupTool] Build completato con errori shader/materiale. Controllare la console.");
        }
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists(MESH_DIR)) Directory.CreateDirectory(MESH_DIR);
        if (!Directory.Exists(MAT_DIR)) Directory.CreateDirectory(MAT_DIR);
        if (!Directory.Exists(PREFAB_DIR)) Directory.CreateDirectory(PREFAB_DIR);
        if (!Directory.Exists(RES_DIR)) Directory.CreateDirectory(RES_DIR);
    }

    public static void EnsureAllMeshes(bool forceRegenerate = false)
    {
        // Nucleo compatto ad altissima risoluzione (3 LOD geodetici continui senza convergenza polare)
        EnsureSavedMesh(MESH_CORE_LOD0_PATH, () => ProceduralSphereBuilder.CreateIcosphere(4, 0.5f, "NeutronStar_Core_LOD0"), forceRegenerate);
        EnsureSavedMesh(MESH_CORE_LOD1_PATH, () => ProceduralSphereBuilder.CreateIcosphere(3, 0.5f, "NeutronStar_Core_LOD1"), forceRegenerate);
        EnsureSavedMesh(MESH_CORE_LOD2_PATH, () => ProceduralSphereBuilder.CreateIcosphere(2, 0.5f, "NeutronStar_Core_LOD2"), forceRegenerate);

        // Guscio atmosferico / magnetosferico sottile
        EnsureSavedMesh(MESH_ATMOSPHERE_PATH, () => ProceduralSphereBuilder.CreateIcosphere(3, 0.548f, "NeutronStar_Atmosphere"), forceRegenerate);

        // Getti bipolari relativistici: nucleo stretto accecante + guaina esterna svasata
        EnsureSavedMesh(MESH_JET_CORE_PATH, () => ProceduralPulsarBuilder.CreateJetConeMesh(0.055f, 0.62f, 14.5f, 0.43f, 1.08f, 44, 24, "NeutronStar_JetCore"), forceRegenerate);
        EnsureSavedMesh(MESH_JET_SHEATH_PATH, () => ProceduralPulsarBuilder.CreateJetConeMesh(0.11f, 2.35f, 16.0f, 0.41f, 1.24f, 48, 28, "NeutronStar_JetSheath"), forceRegenerate);

        // Linee di campo magnetico dipolare reali r = Rmax * sin^2(theta)
        EnsureSavedMesh(MESH_FIELD_INNER_PATH, () => ProceduralPulsarBuilder.CreateDipoleFieldLinesMesh(10, 1.85f, 0.47f, 0.014f, 0.34f, 44, 6, 0.10f, 101, "NeutronStar_FieldLines_Inner"), forceRegenerate);
        EnsureSavedMesh(MESH_FIELD_OUTER_PATH, () => ProceduralPulsarBuilder.CreateDipoleFieldLinesMesh(14, 3.25f, 0.47f, 0.019f, 0.52f, 52, 6, 0.16f, 202, "NeutronStar_FieldLines_Outer"), forceRegenerate);

        // Disco di accrescimento equatoriale troncato al raggio di Alfvén
        EnsureSavedMesh(MESH_DISK_PATH, () => ProceduralDiskBuilder.CreateAnnularDisk(0.92f, 5.4f, 128, 18, "NeutronStar_AccretionDisk"), forceRegenerate);

        // Archi gravitazionali superiore e inferiore
        EnsureSavedMesh(MESH_ARCH_UPPER_PATH, () => ProceduralPulsarBuilder.CreateLensedArchMesh(0.72f, 4.6f, 80, 14, true, "NeutronStar_LensedArch_Upper"), forceRegenerate);
        EnsureSavedMesh(MESH_ARCH_LOWER_PATH, () => ProceduralPulsarBuilder.CreateLensedArchMesh(0.72f, 4.6f, 80, 14, false, "NeutronStar_LensedArch_Lower"), forceRegenerate);
    }

    private static Mesh EnsureSavedMesh(string assetPath, Func<Mesh> generator, bool forceRegenerate)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing == null || forceRegenerate)
        {
            Mesh created = generator();
            string expectedName = Path.GetFileNameWithoutExtension(assetPath);
            if (!string.IsNullOrEmpty(expectedName))
            {
                created.name = expectedName;
            }
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(created, existing);
                UnityEngine.Object.DestroyImmediate(created);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }
        return existing;
    }

    private static Material EnsureMaterial(string shaderName, string shaderPath, string matPath)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            AssetDatabase.ImportAsset(shaderPath, ImportAssetOptions.ForceUpdate);
            shader = Shader.Find(shaderName);
        }
        if (shader == null)
        {
            shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            if (shader == null)
            {
                Debug.LogError($"[NeutronStarSetupTool] Shader non trovato: {shaderName} ({shaderPath})");
                return null;
            }
            mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(matPath) };
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static bool EnsureAllMaterials()
    {
        bool allOk = true;
        Vector3 defaultMagAxis = (Quaternion.Euler(0f, 0f, 28f) * Vector3.up).normalized;

        // 1. Superficie stella di neutroni
        Material surfaceMat = EnsureMaterial(SHADER_SURFACE_NAME, SHADER_SURFACE_PATH, MAT_SURFACE_PATH);
        if (surfaceMat == null || surfaceMat.shader == null || ShaderUtil.ShaderHasError(surfaceMat.shader)) allOk = false;
        if (surfaceMat != null)
        {
            surfaceMat.SetColor("_CoreColor", new Color(4.2f, 4.8f, 5.8f, 1f));
            surfaceMat.SetColor("_PhotosphereColor", new Color(1.3f, 2.5f, 4.8f, 1f));
            surfaceMat.SetColor("_CrustDarkColor", new Color(0.08f, 0.14f, 0.42f, 1f));
            surfaceMat.SetColor("_FissureColor", new Color(1.9f, 3.1f, 5.8f, 1f));
            surfaceMat.SetColor("_LimbColor", new Color(1.6f, 2.9f, 6.2f, 1f));
            surfaceMat.SetVector("_MagneticAxisOS", new Vector4(defaultMagAxis.x, defaultMagAxis.y, defaultMagAxis.z, 0f));
            surfaceMat.SetColor("_PolarHotspotColor", new Color(5.5f, 6.2f, 7.5f, 1f));
            surfaceMat.SetColor("_AuroraColor", new Color(2.2f, 1.0f, 4.8f, 1f));
            surfaceMat.SetFloat("_PolarSpotSize", 22.0f);
            surfaceMat.SetFloat("_PolarSpotIntensity", 3.2f);
            surfaceMat.SetFloat("_AuroraIntensity", 1.6f);
            surfaceMat.SetFloat("_GranulationScale", 20.0f);
            surfaceMat.SetFloat("_MicroScale", 78.0f);
            surfaceMat.SetFloat("_FissureSharpness", 3.8f);
            surfaceMat.SetFloat("_CrustRelief", 0.75f);
            surfaceMat.SetFloat("_BoilingSpeed", 1.1f);
            surfaceMat.SetFloat("_DriftSpeed", 0.18f);
            surfaceMat.SetFloat("_StarquakeFlicker", 0.12f);
            surfaceMat.SetFloat("_LimbBrighteningPower", 2.8f);
            surfaceMat.SetFloat("_LimbBrighteningIntensity", 2.2f);
            surfaceMat.SetFloat("_EmissionMultiplier", 1.65f);
            surfaceMat.SetFloat("_ProximityExposureDamping", 0.45f);
            surfaceMat.SetFloat("_StarRadius", 0.5f);
            surfaceMat.renderQueue = 2000;
            EditorUtility.SetDirty(surfaceMat);
        }

        // 2. Atmosfera magnetosferica
        Material atmosMat = EnsureMaterial(SHADER_ATMOS_NAME, SHADER_ATMOS_PATH, MAT_ATMOS_PATH);
        if (atmosMat == null || atmosMat.shader == null || ShaderUtil.ShaderHasError(atmosMat.shader)) allOk = false;
        if (atmosMat != null)
        {
            atmosMat.SetColor("_InnerRimColor", new Color(2.6f, 4.2f, 6.2f, 1f));
            atmosMat.SetColor("_OuterHaloColor", new Color(0.8f, 1.2f, 4.4f, 1f));
            atmosMat.SetVector("_MagneticAxisOS", new Vector4(defaultMagAxis.x, defaultMagAxis.y, defaultMagAxis.z, 0f));
            atmosMat.SetFloat("_FresnelPower", 2.6f);
            atmosMat.SetFloat("_OuterFadePower", 2.1f);
            atmosMat.SetFloat("_PolarBoost", 1.25f);
            atmosMat.SetFloat("_WispSpeed", 0.85f);
            atmosMat.SetFloat("_Intensity", 0.95f);
            atmosMat.renderQueue = 3005;
            EditorUtility.SetDirty(atmosMat);
        }

        // 3. Getto relativistico - Core interno collimato
        Material jetCoreMat = EnsureMaterial(SHADER_JET_NAME, SHADER_JET_PATH, MAT_JET_CORE_PATH);
        if (jetCoreMat == null || jetCoreMat.shader == null || ShaderUtil.ShaderHasError(jetCoreMat.shader)) allOk = false;
        if (jetCoreMat != null)
        {
            jetCoreMat.SetColor("_CoreColor", new Color(5.2f, 6.0f, 7.6f, 1f));
            jetCoreMat.SetColor("_MidColor", new Color(1.4f, 3.1f, 6.5f, 1f));
            jetCoreMat.SetColor("_OuterColor", new Color(1.3f, 0.65f, 4.2f, 1f));
            jetCoreMat.SetFloat("_Intensity", 2.65f);
            jetCoreMat.SetFloat("_EdgeSoftness", 1.85f);
            jetCoreMat.SetFloat("_BaseFadeEnd", 0.045f);
            jetCoreMat.SetFloat("_TipFadePower", 1.75f);
            jetCoreMat.SetFloat("_FlowSpeed", 4.2f);
            jetCoreMat.SetFloat("_HelixTwist", 3.4f);
            jetCoreMat.SetFloat("_StreakFrequency", 6.0f);
            jetCoreMat.SetFloat("_ShockKnotFrequency", 7.0f);
            jetCoreMat.SetFloat("_RelativisticBeaming", 1.25f);
            jetCoreMat.SetFloat("_PulseAmplitude", 0.14f);
            jetCoreMat.renderQueue = 3020;
            EditorUtility.SetDirty(jetCoreMat);
        }

        // 4. Getto relativistico - Guaina esterna svasata
        Material jetSheathMat = EnsureMaterial(SHADER_JET_NAME, SHADER_JET_PATH, MAT_JET_SHEATH_PATH);
        if (jetSheathMat == null || jetSheathMat.shader == null || ShaderUtil.ShaderHasError(jetSheathMat.shader)) allOk = false;
        if (jetSheathMat != null)
        {
            jetSheathMat.SetColor("_CoreColor", new Color(2.6f, 4.0f, 6.6f, 1f));
            jetSheathMat.SetColor("_MidColor", new Color(0.9f, 2.0f, 5.2f, 1f));
            jetSheathMat.SetColor("_OuterColor", new Color(1.45f, 0.45f, 3.9f, 1f));
            jetSheathMat.SetFloat("_Intensity", 1.25f);
            jetSheathMat.SetFloat("_EdgeSoftness", 2.65f);
            jetSheathMat.SetFloat("_BaseFadeEnd", 0.075f);
            jetSheathMat.SetFloat("_TipFadePower", 2.35f);
            jetSheathMat.SetFloat("_FlowSpeed", 3.5f);
            jetSheathMat.SetFloat("_HelixTwist", -2.8f);
            jetSheathMat.SetFloat("_StreakFrequency", 9.0f);
            jetSheathMat.SetFloat("_ShockKnotFrequency", 5.5f);
            jetSheathMat.SetFloat("_RelativisticBeaming", 0.85f);
            jetSheathMat.SetFloat("_PulseAmplitude", 0.11f);
            jetSheathMat.renderQueue = 3020;
            EditorUtility.SetDirty(jetSheathMat);
        }

        // 5. Linee di campo magnetico (interne & esterne)
        Material fieldInnerMat = EnsureMaterial(SHADER_FIELD_NAME, SHADER_FIELD_PATH, MAT_FIELD_INNER_PATH);
        if (fieldInnerMat == null || fieldInnerMat.shader == null || ShaderUtil.ShaderHasError(fieldInnerMat.shader)) allOk = false;
        if (fieldInnerMat != null)
        {
            fieldInnerMat.SetColor("_PoleColor", new Color(3.0f, 4.6f, 6.5f, 1f));
            fieldInnerMat.SetColor("_ArcColor", new Color(0.85f, 2.3f, 5.4f, 1f));
            fieldInnerMat.SetColor("_OuterArcColor", new Color(1.4f, 0.55f, 4.3f, 1f));
            fieldInnerMat.SetFloat("_Intensity", 1.05f);
            fieldInnerMat.SetFloat("_BaseOpacity", 0.36f);
            fieldInnerMat.SetFloat("_PulseSpeed", 1.75f);
            fieldInnerMat.SetFloat("_PulseFrequency", 3.0f);
            fieldInnerMat.SetFloat("_PulseSharpness", 5.5f);
            fieldInnerMat.SetFloat("_EdgeFadePower", 1.35f);
            fieldInnerMat.SetFloat("_PoleFadeMargin", 0.055f);
            fieldInnerMat.renderQueue = 3012;
            EditorUtility.SetDirty(fieldInnerMat);
        }

        Material fieldOuterMat = EnsureMaterial(SHADER_FIELD_NAME, SHADER_FIELD_PATH, MAT_FIELD_OUTER_PATH);
        if (fieldOuterMat == null || fieldOuterMat.shader == null || ShaderUtil.ShaderHasError(fieldOuterMat.shader)) allOk = false;
        if (fieldOuterMat != null)
        {
            fieldOuterMat.SetColor("_PoleColor", new Color(2.4f, 3.8f, 6.0f, 1f));
            fieldOuterMat.SetColor("_ArcColor", new Color(0.65f, 1.8f, 4.6f, 1f));
            fieldOuterMat.SetColor("_OuterArcColor", new Color(1.5f, 0.45f, 4.2f, 1f));
            fieldOuterMat.SetFloat("_Intensity", 0.72f);
            fieldOuterMat.SetFloat("_BaseOpacity", 0.25f);
            fieldOuterMat.SetFloat("_PulseSpeed", 1.35f);
            fieldOuterMat.SetFloat("_PulseFrequency", 2.0f);
            fieldOuterMat.SetFloat("_PulseSharpness", 4.5f);
            fieldOuterMat.SetFloat("_EdgeFadePower", 1.45f);
            fieldOuterMat.SetFloat("_PoleFadeMargin", 0.065f);
            fieldOuterMat.renderQueue = 3012;
            EditorUtility.SetDirty(fieldOuterMat);
        }

        // 6. Disco di accrescimento equatoriale
        Material diskMat = EnsureMaterial(SHADER_DISK_NAME, SHADER_DISK_PATH, MAT_DISK_PATH);
        if (diskMat == null || diskMat.shader == null || ShaderUtil.ShaderHasError(diskMat.shader)) allOk = false;
        if (diskMat != null)
        {
            diskMat.SetFloat("_InnerRadius", 0.92f);
            diskMat.SetFloat("_OuterRadius", 5.4f);
            diskMat.SetColor("_CoreColor", new Color(4.2f, 5.0f, 6.2f, 1f));
            diskMat.SetColor("_MidColor", new Color(1.1f, 2.3f, 5.2f, 1f));
            diskMat.SetColor("_OuterColor", new Color(0.95f, 0.35f, 2.8f, 1f));
            diskMat.SetColor("_DustColor", new Color(0.03f, 0.04f, 0.12f, 1f));
            diskMat.SetFloat("_RotationSpeed", 1.9f);
            diskMat.SetFloat("_DopplerStrength", 1.15f);
            diskMat.SetFloat("_TurbulenceScale", 4.6f);
            diskMat.SetFloat("_TurbulenceSpeed", 1.55f);
            diskMat.SetFloat("_MagneticSweepModulation", 0.55f);
            diskMat.SetFloat("_EmissionBoost", 1.85f);
            diskMat.SetFloat("_AlphaMultiplier", 1.05f);
            diskMat.renderQueue = 3010;
            EditorUtility.SetDirty(diskMat);
        }

        // 7. Archi gravitazionali lensed
        Material haloMat = EnsureMaterial(SHADER_HALO_NAME, SHADER_HALO_PATH, MAT_HALO_PATH);
        if (haloMat == null || haloMat.shader == null || ShaderUtil.ShaderHasError(haloMat.shader)) allOk = false;
        if (haloMat != null)
        {
            haloMat.SetFloat("_InnerRadius", 0.72f);
            haloMat.SetFloat("_OuterRadius", 4.6f);
            haloMat.SetFloat("_ArchElevation", 0.92f);
            haloMat.SetColor("_CoreColor", new Color(3.4f, 4.4f, 5.8f, 1f));
            haloMat.SetColor("_MidColor", new Color(0.95f, 2.1f, 4.8f, 1f));
            haloMat.SetColor("_OuterColor", new Color(0.85f, 0.32f, 2.5f, 1f));
            haloMat.SetFloat("_RotationSpeed", 1.75f);
            haloMat.SetFloat("_DopplerStrength", 1.0f);
            haloMat.SetFloat("_TurbulenceScale", 4.2f);
            haloMat.SetFloat("_EmissionBoost", 1.05f);
            haloMat.SetFloat("_AlphaMultiplier", 0.65f);
            haloMat.renderQueue = 3014;
            EditorUtility.SetDirty(haloMat);
        }

        // 8. Lente gravitazionale di Einstein
        Material lensMat = EnsureMaterial(SHADER_LENS_NAME, SHADER_LENS_PATH, MAT_LENS_PATH);
        if (lensMat == null || lensMat.shader == null || ShaderUtil.ShaderHasError(lensMat.shader)) allOk = false;
        if (lensMat != null)
        {
            lensMat.SetFloat("_DistortionStrength", 1.8f);
            lensMat.SetFloat("_FalloffPower", 2.2f);
            lensMat.SetFloat("_OuterRadius", 0.48f);
            // Taglia il disco stellare (r=0.5 / scale=4.2 ≈ 0.119) per non sfocare la crosta con la OpaqueTexture downsampled
            lensMat.SetFloat("_InnerRadius", 0.115f);
            lensMat.SetFloat("_InnerFeather", 0.035f);
            lensMat.SetFloat("_OuterFeather", 0.08f);
            lensMat.SetFloat("_ChromaticAberration", 0.008f);
            lensMat.SetFloat("_LensingGlow", 0.28f);
            lensMat.SetColor("_Tint", new Color(0.75f, 0.88f, 1.0f, 1f));
            lensMat.renderQueue = 3000;
            EditorUtility.SetDirty(lensMat);
        }

        // 9. Corona ottica billboard (riusando lo shader SpaceGame/SunCorona del progetto)
        Material coronaMat = EnsureMaterial(SHADER_CORONA_NAME, SHADER_CORONA_PATH, MAT_CORONA_PATH);
        if (coronaMat == null || coronaMat.shader == null || ShaderUtil.ShaderHasError(coronaMat.shader)) allOk = false;
        if (coronaMat != null)
        {
            coronaMat.SetColor("_CoreColor", new Color(3.6f, 4.2f, 5.2f, 1f));
            coronaMat.SetColor("_CoronaColor", new Color(0.95f, 1.75f, 3.4f, 1f));
            coronaMat.SetColor("_RaysColor", new Color(1.4f, 2.4f, 4.2f, 1f));
            coronaMat.SetColor("_StreakColor", new Color(1.6f, 2.8f, 4.8f, 1f));
            coronaMat.SetColor("_CrossColor", new Color(2.4f, 3.3f, 4.8f, 1f));
            coronaMat.SetFloat("_OverallIntensity", 0.85f);
            coronaMat.SetFloat("_CoronaIntensity", 0.95f);
            coronaMat.SetFloat("_RayIntensity", 1.35f);
            coronaMat.SetFloat("_CrossIntensity", 1.9f);
            coronaMat.SetFloat("_StreakIntensity", 2.6f);
            coronaMat.SetFloat("_StarRadius", 0.5f);
            coronaMat.SetFloat("_MaxOutputLuma", 8.5f);
            coronaMat.SetFloat("_PlanetOcclusionEnabled", 0.0f);
            // Evita pareggio di renderQueue con AccretionDisk (3010) e PulsarJet (3020)
            coronaMat.renderQueue = 3025;
            EditorUtility.SetDirty(coronaMat);
        }
        return allOk;
    }

    public static void BuildAndSavePrefabs()
    {
        GameObject root = BuildNeutronStarHierarchy();
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.Euler(14f, 0f, -8f);
        root.transform.localScale = Vector3.one;

        PrefabUtility.SaveAsPrefabAsset(root, PREFAB_MAIN_PATH);
        PrefabUtility.SaveAsPrefabAsset(root, PREFAB_RES_PATH);

        UnityEngine.Object.DestroyImmediate(root);
    }

    public static GameObject BuildNeutronStarHierarchy()
    {
        Mesh lod0Mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_CORE_LOD0_PATH);
        Mesh lod1Mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_CORE_LOD1_PATH);
        Mesh lod2Mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_CORE_LOD2_PATH);
        Mesh atmosMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_ATMOSPHERE_PATH);
        Mesh jetCoreMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_JET_CORE_PATH);
        Mesh jetSheathMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_JET_SHEATH_PATH);
        Mesh fieldInnerMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_FIELD_INNER_PATH);
        Mesh fieldOuterMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_FIELD_OUTER_PATH);
        Mesh diskMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_DISK_PATH);
        Mesh archUpperMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_ARCH_UPPER_PATH);
        Mesh archLowerMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_ARCH_LOWER_PATH);

        Material surfaceMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_SURFACE_PATH);
        Material atmosMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_ATMOS_PATH);
        Material jetCoreMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_JET_CORE_PATH);
        Material jetSheathMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_JET_SHEATH_PATH);
        Material fieldInnerMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_FIELD_INNER_PATH);
        Material fieldOuterMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_FIELD_OUTER_PATH);
        Material diskMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_DISK_PATH);
        Material haloMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_HALO_PATH);
        Material lensMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_LENS_PATH);
        Material coronaMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_CORONA_PATH);

        // 1. Radice
        GameObject root = new GameObject("NeutronStar_Pulsar");
        SphereCollider triggerCol = root.AddComponent<SphereCollider>();
        triggerCol.isTrigger = true;
        triggerCol.radius = 0.6f;

        LODGroup lodGroup = root.AddComponent<LODGroup>();
        lodGroup.fadeMode = LODFadeMode.CrossFade;
        lodGroup.animateCrossFading = true;

        NeutronStarVisualController controller = root.AddComponent<NeutronStarVisualController>();

        // 2. Pivot di rotazione (Spin Axis = local +Y)
        GameObject spinPivot = new GameObject("Spin_Pivot");
        spinPivot.transform.SetParent(root.transform, false);

        // 2a. Nucleo compatto LOD0/LOD1/LOD2
        MeshRenderer mrLod0 = CreateMeshChild(spinPivot.transform, "NeutronStar_Core_LOD0", lod0Mesh, surfaceMat);
        MeshRenderer mrLod1 = CreateMeshChild(spinPivot.transform, "NeutronStar_Core_LOD1", lod1Mesh, surfaceMat);
        MeshRenderer mrLod2 = CreateMeshChild(spinPivot.transform, "NeutronStar_Core_LOD2", lod2Mesh, surfaceMat);

        LOD[] lods = new LOD[3];
        lods[0] = new LOD(0.28f, new Renderer[] { mrLod0 });
        lods[1] = new LOD(0.10f, new Renderer[] { mrLod1 });
        lods[2] = new LOD(0.01f, new Renderer[] { mrLod2 });
        lodGroup.SetLODs(lods);
        lodGroup.RecalculateBounds();

        // 2b. Atmosfera magnetosferica sottile
        CreateMeshChild(spinPivot.transform, "NeutronStar_Atmosphere", atmosMesh, atmosMat);

        // 2c. Pivot dell'asse magnetico inclinato (28° default)
        GameObject magPivot = new GameObject("Magnetic_Axis_Pivot");
        magPivot.transform.SetParent(spinPivot.transform, false);
        magPivot.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);

        // Getti relativistici bipolari (Nord +Y e Sud -Y)
        CreateMeshChild(magPivot.transform, "PulsarJet_North_Core", jetCoreMesh, jetCoreMat);
        CreateMeshChild(magPivot.transform, "PulsarJet_North_Sheath", jetSheathMesh, jetSheathMat);

        MeshRenderer southCore = CreateMeshChild(magPivot.transform, "PulsarJet_South_Core", jetCoreMesh, jetCoreMat);
        southCore.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
        MeshRenderer southSheath = CreateMeshChild(magPivot.transform, "PulsarJet_South_Sheath", jetSheathMesh, jetSheathMat);
        southSheath.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);

        // Linee di campo magnetico dipolare 3D
        CreateMeshChild(magPivot.transform, "MagneticField_Inner", fieldInnerMesh, fieldInnerMat);
        CreateMeshChild(magPivot.transform, "MagneticField_Outer", fieldOuterMesh, fieldOuterMat);

        // 3. Disco di accrescimento equatoriale (non inclinato con l'asse magnetico)
        CreateMeshChild(root.transform, "NeutronStar_AccretionDisk", diskMesh, diskMat);

        // 4. Archi di lente gravitazionale
        CreateMeshChild(root.transform, "NeutronStar_LensedHalo_Upper", archUpperMesh, haloMat);
        CreateMeshChild(root.transform, "NeutronStar_LensedHalo_Lower", archLowerMesh, haloMat);

        // 5. Quad di distorsione lente gravitazionale di Einstein
        GameObject lensGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        lensGO.name = "NeutronStar_GravitationalLens";
        lensGO.transform.SetParent(root.transform, false);
        lensGO.transform.localScale = new Vector3(4.2f, 4.2f, 1f);
        Collider lensCol = lensGO.GetComponent<Collider>();
        if (lensCol != null) UnityEngine.Object.DestroyImmediate(lensCol);
        ConfigureRenderer(lensGO.GetComponent<MeshRenderer>(), lensMat);

        // 6. Corona ottica billboard (bagliore stella compatta / diffraction spikes)
        GameObject coronaGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        coronaGO.name = "NeutronStar_Corona";
        coronaGO.transform.SetParent(root.transform, false);
        coronaGO.transform.localScale = new Vector3(9.5f, 9.5f, 1f);
        Collider coronaCol = coronaGO.GetComponent<Collider>();
        if (coronaCol != null) UnityEngine.Object.DestroyImmediate(coronaCol);
        ConfigureRenderer(coronaGO.GetComponent<MeshRenderer>(), coronaMat);

        // 7. Sorgente luminosa puntiforme blu-bianca
        GameObject lightGO = new GameObject("NeutronStar_Light");
        lightGO.transform.SetParent(root.transform, false);
        Light pointLight = lightGO.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(0.62f, 0.80f, 1.0f, 1f);
        pointLight.intensity = 4.5f;
        pointLight.range = 60f;
        pointLight.shadows = LightShadows.None;

        // 8. Collega controller e sincronizza preset predefinito
        controller.EnsureComponentReferences();
        controller.ApplyPulsarPreset(NeutronStarVisualController.PulsarPreset.MillisecondPulsar);

        return root;
    }

    private static MeshRenderer CreateMeshChild(Transform parent, string name, Mesh mesh, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        ConfigureRenderer(mr, mat);
        return mr;
    }

    private static void ConfigureRenderer(MeshRenderer mr, Material mat)
    {
        if (mr == null) return;
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }
}
