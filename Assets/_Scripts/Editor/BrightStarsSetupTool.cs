using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tool di utilità editoriale per verificare, configurare e sincronizzare il layer
/// di stelle maggiori (BrightStarsLayerController) con SkySphere, SolarExposureAdapter
/// e SpaceTransitBackgroundController sia nel Prefab che nelle scene attive.
/// </summary>
public static class BrightStarsSetupTool
{
    private const string SKYSPHERE_PREFAB_PATH = "Assets/Prefabs_UI/Not_Core_System Prefab/SkySphere.prefab";
    private const string SHADER_PATH = "Assets/Materials_Shader/Shader_BrightStars.shader";
    private const string MAT_PATH = "Assets/Materials_Shader/Mat_BrightStars.mat";

    [InitializeOnLoadMethod]
    private static void AutoVerifyBrightStars()
    {
        EditorApplication.delayCall += () =>
        {
            EnsureMaterialValid();
            EnsurePrefabConfigured();
            ConfigureActiveSceneSkySpheres();
        };
    }

    public static void ConfigureActiveSceneSkySpheres()
    {
        Material mat = EnsureMaterialValid();
        GameObject[] skySpheres = GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        int configuredCount = 0;

        foreach (var go in skySpheres)
        {
            if (go.name == "SkySphere" || go.GetComponent<SpaceTransitBackgroundController>() != null)
            {
                if (ConfigureSkySphereInstance(go, mat))
                {
                    configuredCount++;
                }
            }
        }

        if (configuredCount > 0 && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
    }

    /// <summary>
    /// Verifica e garantisce che lo shader e il materiale siano validi e compilati.
    /// </summary>
    public static Material EnsureMaterialValid()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MAT_PATH);
        Shader shader = Shader.Find("SpaceGame/BrightStars");
        if (shader == null)
        {
            shader = AssetDatabase.LoadAssetAtPath<Shader>(SHADER_PATH);
        }

        if (mat == null)
        {
            if (shader != null)
            {
                mat = new Material(shader);
                mat.name = "Mat_BrightStars";
                AssetDatabase.CreateAsset(mat, MAT_PATH);
                AssetDatabase.SaveAssets();
            }
        }
        else if (mat.shader != shader && shader != null)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }

        return mat;
    }

    [MenuItem("Space Game/Visual/Configura Layer Stelle Maggiori nello Sfondo")]
    public static void SetupBrightStarsInSceneAndPrefab()
    {
        Material mat = EnsureMaterialValid();
        EnsurePrefabConfigured();

        // Configura anche gli oggetti SkySphere presenti nella scena attiva
        GameObject[] skySpheres = GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        int configuredCount = 0;

        foreach (var go in skySpheres)
        {
            if (go.name == "SkySphere" || go.GetComponent<SpaceTransitBackgroundController>() != null)
            {
                ConfigureSkySphereInstance(go, mat);
                configuredCount++;
            }
        }

        if (configuredCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=cyan>[BrightStarsSetupTool]</color> Layer Stelle Maggiori verificato e sincronizzato! ({configuredCount} istanze in scena aggiornate)");
    }

    public static void EnsurePrefabConfigured()
    {
        if (!System.IO.File.Exists(SKYSPHERE_PREFAB_PATH)) return;

        Material mat = EnsureMaterialValid();
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(SKYSPHERE_PREFAB_PATH);
        if (prefabRoot != null)
        {
            try
            {
                bool modified = ConfigureSkySphereInstance(prefabRoot, mat);
                if (modified)
                {
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, SKYSPHERE_PREFAB_PATH);
                    Debug.Log("<color=green>[BrightStarsSetupTool]</color> Prefab SkySphere aggiornato con successo con il nuovo child BrightStars_Layer!");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }
    }

    private static bool ConfigureSkySphereInstance(GameObject skySphereGO, Material mat)
    {
        bool modified = false;

        // Assicura che SkySphere sia posizionata a (0,0,0) per evitare offset eccentrici nella volta celeste
        if (skySphereGO.transform.localPosition.sqrMagnitude > 0.001f)
        {
            skySphereGO.transform.localPosition = Vector3.zero;
            modified = true;
        }

        // Cerca o crea il figlio "BrightStars_Layer"
        Transform childT = skySphereGO.transform.Find("BrightStars_Layer");
        GameObject layerGO;
        if (childT == null)
        {
            layerGO = new GameObject("BrightStars_Layer");
            layerGO.transform.SetParent(skySphereGO.transform, false);
            layerGO.transform.localPosition = Vector3.zero;
            layerGO.transform.localRotation = Quaternion.identity;
            layerGO.transform.localScale = Vector3.one;
            modified = true;
        }
        else
        {
            layerGO = childT.gameObject;
        }

        MeshFilter mf = layerGO.GetComponent<MeshFilter>();
        if (mf == null)
        {
            mf = layerGO.AddComponent<MeshFilter>();
            modified = true;
        }

        MeshRenderer mr = layerGO.GetComponent<MeshRenderer>();
        if (mr == null)
        {
            mr = layerGO.AddComponent<MeshRenderer>();
            modified = true;
        }

        if (mat != null && mr.sharedMaterial != mat)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            modified = true;
        }

        BrightStarsLayerController controller = layerGO.GetComponent<BrightStarsLayerController>();
        if (controller == null)
        {
            controller = layerGO.AddComponent<BrightStarsLayerController>();
            modified = true;
        }

        controller.BuildStarsMesh();
        controller.ApplyMaterialProperties();

        // Collega a SolarExposureAdapter se presente su SkySphere
        SolarExposureAdapter adapter = skySphereGO.GetComponent<SolarExposureAdapter>();
        if (adapter != null)
        {
            if (adapter.BrightStarsLayer != controller)
            {
                adapter.BrightStarsLayer = controller;
                EditorUtility.SetDirty(adapter);
                modified = true;
            }
        }

        if (modified)
        {
            EditorUtility.SetDirty(layerGO);
            EditorUtility.SetDirty(skySphereGO);
        }

        return modified;
    }
}
