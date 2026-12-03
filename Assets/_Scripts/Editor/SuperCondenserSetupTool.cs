// --- File: _Scripts/Editor/SuperCondenserSetupTool.cs ---
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class SuperCondenserSetupTool
{
    private const string PATH_FLOW_MAT = "Assets/Materials_Shader/Mat_EnergySpiralFlow.mat";
    private const string PATH_CONDENSER_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_SuperCondenser.mat";
    private const string PATH_PREFAB_AAA = "Assets/Prefabs_UI/Space_Structures_Prefabs/AAA_Orbital_Structures.prefab";

    [MenuItem("Space Game/Setup Super Condensatore Orbitante")]
    public static void SetupSuperCondenser()
    {
        Debug.Log("[SuperCondenserSetupTool] Inizio configurazione materiali, prefab e controller del Super Condensatore Orbitante...");

        // 1. Materiale flusso particellare a spirale
        Shader flowShader = Shader.Find("Aetheris/EnergySpiralFlow");
        if (flowShader == null)
        {
            Debug.LogError("[SuperCondenserSetupTool] Shader 'Aetheris/EnergySpiralFlow' non trovato!");
            return;
        }

        Material flowMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_FLOW_MAT);
        if (flowMat == null)
        {
            flowMat = new Material(flowShader);
            AssetDatabase.CreateAsset(flowMat, PATH_FLOW_MAT);
        }
        else
        {
            flowMat.shader = flowShader;
        }
        EditorUtility.SetDirty(flowMat);

        // 2. Materiale placeholder Super Condensatore (compatibile con ologramma di costruzione)
        Shader emissiveShader = Shader.Find("Aetheris/SpaceStationEmissive");
        Material condenserMat = null;
        if (emissiveShader != null)
        {
            condenserMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_CONDENSER_MAT);
            if (condenserMat == null)
            {
                condenserMat = new Material(emissiveShader);
                AssetDatabase.CreateAsset(condenserMat, PATH_CONDENSER_MAT);
            }
            else
            {
                condenserMat.shader = emissiveShader;
            }
            condenserMat.SetColor("_BaseColor", new Color(0.20f, 0.26f, 0.34f, 1.0f));
            condenserMat.SetColor("_EmissionColor", new Color(0.25f, 0.85f, 1.0f, 1.0f) * 1.4f);
            condenserMat.SetFloat("_PowerProgress", 0.5f);
            EditorUtility.SetDirty(condenserMat);
        }

        // 3. Configura AAA_Orbital_Structures.prefab
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(PATH_PREFAB_AAA);
        if (prefabRoot != null)
        {
            string path = AssetDatabase.GetAssetPath(prefabRoot);
            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                ConfigureCondenserHierarchy(scope.prefabContentsRoot, flowMat, condenserMat);
            }
            Debug.Log("[SuperCondenserSetupTool] Prefab AAA_Orbital_Structures aggiornato con Super_Condenser!");
        }
        else
        {
            Debug.LogWarning($"[SuperCondenserSetupTool] Prefab non trovato in {PATH_PREFAB_AAA}");
        }

        // 4. Aggiorna eventuali istanze nella scena corrente
        var structures = Object.FindObjectsByType<OrbitalStructure>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var os in structures)
        {
            if (os != null && !PrefabUtility.IsPartOfPrefabInstance(os.gameObject))
            {
                ConfigureCondenserHierarchy(os.gameObject, flowMat, condenserMat);
                EditorUtility.SetDirty(os.gameObject);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[SuperCondenserSetupTool] Setup Super Condensatore completato!");
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog(
                "Setup Super Condensatore",
                "Materiali, shader a spirale GPU e placeholder Super_Condenser configurati su AAA_Orbital_Structures!",
                "Ok");
        }
    }

    private static void ConfigureCondenserHierarchy(GameObject root, Material flowMat, Material condenserMat)
    {
        if (root == null) return;

        Transform condenserTf = root.transform.Find("Super_Condenser");
        if (condenserTf == null)
        {
            GameObject condenserGo = new GameObject("Super_Condenser");
            condenserGo.transform.SetParent(root.transform, false);
            condenserTf = condenserGo.transform;
        }

        SuperCondenserController ctrl = condenserTf.GetComponent<SuperCondenserController>();
        if (ctrl == null)
        {
            ctrl = condenserTf.gameObject.AddComponent<SuperCondenserController>();
        }

        // VisualRoot (placeholder semplice sostituibile con modello 3D definitivo)
        Transform visualRootTf = condenserTf.Find("VisualRoot");
        if (visualRootTf == null)
        {
            GameObject visualRootGo = new GameObject("VisualRoot");
            visualRootGo.transform.SetParent(condenserTf, false);
            visualRootGo.transform.localScale = Vector3.one * 0.28f;
            visualRootTf = visualRootGo.transform;
        }

        Transform placeholderTf = visualRootTf.Find("Placeholder_Core");
        if (placeholderTf == null)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Placeholder_Core";
            sphere.transform.SetParent(visualRootTf, false);
            Collider col = sphere.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            placeholderTf = sphere.transform;
        }

        MeshRenderer coreMr = placeholderTf.GetComponent<MeshRenderer>();
        if (coreMr != null && condenserMat != null)
        {
            coreMr.sharedMaterial = condenserMat;
        }

        // ParticleSystem centralizzato per il flusso a spirale
        Transform psTf = condenserTf.Find("EnergyFlowVFX");
        if (psTf == null)
        {
            GameObject psGo = new GameObject("EnergyFlowVFX");
            psGo.transform.SetParent(condenserTf, false);
            psTf = psGo.transform;
        }

        ParticleSystem ps = psTf.GetComponent<ParticleSystem>();
        if (ps == null) ps = psTf.gameObject.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.startSpeed = 0f;
        main.maxParticles = 240;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.enabled = false;

        ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.alignment = ParticleSystemRenderSpace.View;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (flowMat != null) psr.sharedMaterial = flowMat;

            psr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.AgePercent,
                ParticleSystemVertexStream.StableRandomX,
                ParticleSystemVertexStream.Center
            });
        }

        // Collega i campi serializzati su SuperCondenserController
        SerializedObject so = new SerializedObject(ctrl);
        so.FindProperty("visualRoot").objectReferenceValue = visualRootTf.gameObject;
        so.FindProperty("energyFlowPS").objectReferenceValue = ps;
        so.FindProperty("flowMaterialAsset").objectReferenceValue = flowMat;

        SerializedProperty renderersProp = so.FindProperty("condenserRenderers");
        renderersProp.ClearArray();
        if (coreMr != null)
        {
            renderersProp.InsertArrayElementAtIndex(0);
            renderersProp.GetArrayElementAtIndex(0).objectReferenceValue = coreMr;
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        // Nascosto di default fino alla costruzione in Stazione Spaziale
        visualRootTf.gameObject.SetActive(false);
    }
}
