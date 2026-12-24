// --- File: _Scripts/Editor/SuperCondenserSetupTool.cs ---
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class SuperCondenserSetupTool
{
    private const string PATH_FLOW_MAT = "Assets/Materials_Shader/Mat_EnergySpiralFlow.mat";
    private const string PATH_RIBBON_MAT = "Assets/Materials_Shader/Mat_EnergySpiralRibbons.mat";
    private const string PATH_CORONA_MAT = "Assets/Materials_Shader/Mat_CondenserCorona.mat";
    private const string PATH_CONDENSER_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_SuperCondenser.mat";
    private const string PATH_HEXSHELL_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_SuperCondenserHexShell.mat";
    private const string PATH_HEXSHELL_MESH = "Assets/Prefabs_UI/Space_Structures_Prefabs/SuperCondenser_GeodesicHexSphere_F5.asset";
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

        Material flowMat = GetOrCreateMaterial(PATH_FLOW_MAT, flowShader, out bool flowCreated);
        if (flowCreated)
        {
            flowMat.SetFloat("_CoreSize", 0.2f);
            flowMat.SetFloat("_CoreIntensity", 1.8f);
            flowMat.SetFloat("_HaloFalloff", 2.2f);
            flowMat.SetFloat("_MasterBrightness", 1.25f);
            EditorUtility.SetDirty(flowMat);
        }

        // 1b. Materiale nastri elicoidali continui
        Material ribbonMat = null;
        Shader ribbonShader = Shader.Find("Aetheris/EnergySpiralRibbons");
        if (ribbonShader != null)
        {
            ribbonMat = GetOrCreateMaterial(PATH_RIBBON_MAT, ribbonShader, out bool ribbonCreated);
            if (ribbonCreated)
            {
                ribbonMat.SetFloat("_Opacity", 0.0f);
                ribbonMat.SetFloat("_Intensity", 1.6f);
                ribbonMat.SetFloat("_ActiveArms", 4.0f);
                EditorUtility.SetDirty(ribbonMat);
            }
        }
        else
        {
            Debug.LogWarning("[SuperCondenserSetupTool] Shader 'Aetheris/EnergySpiralRibbons' non trovato!");
        }

        // 1c. Materiale corona energetica attorno al condensatore
        Material coronaMat = null;
        Shader coronaShader = Shader.Find("Aetheris/ProbeGlowParticle");
        if (coronaShader != null)
        {
            coronaMat = GetOrCreateMaterial(PATH_CORONA_MAT, coronaShader, out bool coronaCreated);
            if (coronaCreated)
            {
                coronaMat.SetColor("_BaseColor", new Color(0.25f, 0.85f, 1.0f, 0.25f));
                coronaMat.SetColor("_CoreColor", new Color(2.2f, 2.4f, 2.8f, 1.0f));
                coronaMat.SetFloat("_Intensity", 0.6f);
                coronaMat.SetFloat("_CoreSize", 0.22f);
                coronaMat.SetFloat("_CoreIntensity", 1.2f);
                coronaMat.SetFloat("_HaloFalloff", 2.0f);
                coronaMat.SetFloat("_EdgeSoftness", 0.28f);
                EditorUtility.SetDirty(coronaMat);
            }
        }
        else
        {
            Debug.LogWarning("[SuperCondenserSetupTool] Shader 'Aetheris/ProbeGlowParticle' non trovato!");
        }

        // 2. Materiale sfera interna Super Condensatore (shader volumetrico con plasma, Fresnel, specular, planetshine e compatibilità ologramma)
        Shader coreShader = Shader.Find("Aetheris/SuperCondenserCore");
        if (coreShader == null)
        {
            coreShader = Shader.Find("Aetheris/SpaceStationEmissive");
        }
        Material condenserMat = null;
        if (coreShader != null)
        {
            condenserMat = GetOrCreateMaterial(PATH_CONDENSER_MAT, coreShader, out _);
            condenserMat.SetColor("_BaseColor", new Color(0.08f, 0.14f, 0.22f, 1f));
            condenserMat.SetColor("_EmissionColor", new Color(0.35f, 1.19f, 1.40f, 1f));
            if (condenserMat.HasProperty("_CoreHotColor"))
            {
                condenserMat.SetColor("_CoreHotColor", new Color(1.65f, 2.25f, 2.60f, 1f));
            }
            condenserMat.SetFloat("_PowerProgress", 0.5f);
            EditorUtility.SetDirty(condenserMat);
        }

        // 2b. Materiale e mesh guscio geodetico arancione olografico semitrasparente (esagoni e pentagoni)
        Material hexShellMat = null;
        Shader hexShellShader = Shader.Find("Aetheris/SuperCondenserHexShell");
        if (hexShellShader != null)
        {
            hexShellMat = GetOrCreateMaterial(PATH_HEXSHELL_MAT, hexShellShader, out _);
            hexShellMat.SetColor("_HoloColor", new Color(1.0f, 0.40f, 0.04f, 1.0f));
            hexShellMat.SetColor("_EdgeColor", new Color(2.85f, 0.98f, 0.14f, 1.0f));
            hexShellMat.SetColor("_RimColor", new Color(1.85f, 0.60f, 0.08f, 1.0f));
            hexShellMat.SetFloat("_EdgeWidth", 0.0048f);
            hexShellMat.SetFloat("_EdgeSoftness", 1.12f);
            hexShellMat.SetFloat("_EdgeAlpha", 0.907f);
            hexShellMat.SetFloat("_FaceAlpha", 0.05f);
            hexShellMat.SetFloat("_FresnelAlpha", 0.24f);
            hexShellMat.SetFloat("_FresnelPower", 2.6f);
            hexShellMat.SetFloat("_BackFaceDim", 0.42f);
            hexShellMat.SetFloat("_FacetLightStrength", 0.45f);
            hexShellMat.SetFloat("_FacetSpecStrength", 0.55f);
            hexShellMat.SetFloat("_FacetSpecPower", 28.0f);
            hexShellMat.SetColor("_CoreBounceColor", new Color(0.25f, 0.85f, 1.0f, 1.0f));
            hexShellMat.SetFloat("_CoreBounceStrength", 0.34f);
            hexShellMat.SetFloat("_InnerBounceStrength", 0.42f);
            hexShellMat.SetFloat("_PlanetBounceIntensity", 0.26f);
            hexShellMat.SetFloat("_ScanlineFreq", 36.7f);
            hexShellMat.SetFloat("_ScanlineSpeed", 2.4f);
            hexShellMat.SetFloat("_ScanlineStrength", 0.22f);
            hexShellMat.SetFloat("_PulseSpeed", 2.0f);
            hexShellMat.SetFloat("_PulseAmp", 0.14f);
            hexShellMat.SetFloat("_HoloIntensity", 0.92f);
            hexShellMat.SetFloat("_PentagonAccent", 0.141f);
            EditorUtility.SetDirty(hexShellMat);
        }
        else
        {
            Debug.LogWarning("[SuperCondenserSetupTool] Shader 'Aetheris/SuperCondenserHexShell' non trovato!");
        }

        Mesh hexShellMesh = GetOrCreateHexShellMesh(PATH_HEXSHELL_MESH, 5, 0.5f);

        // 3. Configura AAA_Orbital_Structures.prefab
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(PATH_PREFAB_AAA);
        if (prefabRoot != null)
        {
            string path = AssetDatabase.GetAssetPath(prefabRoot);
            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                ConfigureCondenserHierarchy(scope.prefabContentsRoot, flowMat, condenserMat, hexShellMat, hexShellMesh, ribbonMat, coronaMat);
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
                ConfigureCondenserHierarchy(os.gameObject, flowMat, condenserMat, hexShellMat, hexShellMesh, ribbonMat, coronaMat);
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
                "Materiali, shader a spirale GPU, nastri continui, corona e Super_Condenser configurati su AAA_Orbital_Structures!",
                "Ok");
        }
    }

    private static Material GetOrCreateMaterial(string assetPath, Shader shader, out bool created)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
            created = true;
        }
        else
        {
            mat.shader = shader;
            created = false;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh GetOrCreateHexShellMesh(string assetPath, int frequency, float radius)
    {
        Mesh generated = GeodesicHexSphereBuilder.CreateHexPentSphere(frequency, radius);
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(generated, assetPath);
            EditorUtility.SetDirty(generated);
            return generated;
        }

        existing.Clear();
        existing.name = generated.name;
        existing.SetVertices(new List<Vector3>(generated.vertices));
        existing.SetNormals(new List<Vector3>(generated.normals));

        var uv0 = new List<Vector2>();
        var uv1 = new List<Vector4>();
        var uv2 = new List<Vector2>();
        generated.GetUVs(0, uv0);
        generated.GetUVs(1, uv1);
        generated.GetUVs(2, uv2);
        existing.SetUVs(0, uv0);
        existing.SetUVs(1, uv1);
        existing.SetUVs(2, uv2);
        existing.SetTriangles(generated.triangles, 0);
        existing.bounds = generated.bounds;
        Object.DestroyImmediate(generated);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static void ConfigureCondenserHierarchy(
        GameObject root,
        Material flowMat,
        Material condenserMat,
        Material hexShellMat,
        Mesh hexShellMesh,
        Material ribbonMat,
        Material coronaMat)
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

        // VisualRoot: sfera interna + guscio geodetico esagonale/pentagonale olografico arancione
        Transform visualRootTf = condenserTf.Find("VisualRoot");
        if (visualRootTf == null)
        {
            GameObject visualRootGo = new GameObject("VisualRoot");
            visualRootGo.transform.SetParent(condenserTf, false);
            visualRootGo.transform.localScale = Vector3.one * 0.28f;
            visualRootTf = visualRootGo.transform;
        }

        string[] legacyNames = { "OuterShell_Funnel", "Condenser_Shell", "Condenser_Core", "HexCage", "PlasmaCore" };
        for (int i = 0; i < legacyNames.Length; i++)
        {
            Transform legacy = visualRootTf.Find(legacyNames[i]);
            if (legacy != null)
            {
                Object.DestroyImmediate(legacy.gameObject);
            }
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
        placeholderTf.localPosition = Vector3.zero;
        placeholderTf.localRotation = Quaternion.identity;
        placeholderTf.localScale = Vector3.one * 0.66f;

        MeshRenderer coreMr = placeholderTf.GetComponent<MeshRenderer>();
        if (coreMr != null && condenserMat != null)
        {
            coreMr.sharedMaterial = condenserMat;
        }

        Transform hexShellTf = visualRootTf.Find("Condenser_HexShell");
        if (hexShellTf == null)
        {
            GameObject shellGo = new GameObject("Condenser_HexShell");
            shellGo.transform.SetParent(visualRootTf, false);
            shellGo.AddComponent<MeshFilter>();
            shellGo.AddComponent<MeshRenderer>();
            hexShellTf = shellGo.transform;
        }
        hexShellTf.localPosition = Vector3.zero;
        hexShellTf.localRotation = Quaternion.identity;
        hexShellTf.localScale = Vector3.one;

        MeshFilter hexMf = hexShellTf.GetComponent<MeshFilter>();
        if (hexMf != null && hexShellMesh != null)
        {
            hexMf.sharedMesh = hexShellMesh;
        }

        MeshRenderer hexMr = hexShellTf.GetComponent<MeshRenderer>();
        if (hexMr != null)
        {
            hexMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hexMr.receiveShadows = false;
            hexMr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            hexMr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (hexShellMat != null)
            {
                hexMr.sharedMaterial = hexShellMat;
            }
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

        // Nastri elicoidali continui (mid/endgame)
        MeshRenderer ribbonsMr = ConfigureChildVfxRenderer(
            condenserTf,
            "EnergySpiralRibbonsVFX",
            ribbonMat);

        // Corona energetica billboard attorno al condensatore
        MeshRenderer coronaMr = ConfigureChildVfxRenderer(
            condenserTf,
            "CondenserCoronaVFX",
            coronaMat);

        // Luce puntiforme leggera del nucleo (no ombre, spenta su Low Quality in runtime)
        Transform coreLightTf = condenserTf.Find("Condenser_CoreLight");
        if (coreLightTf == null)
        {
            GameObject lightGo = new GameObject("Condenser_CoreLight");
            lightGo.transform.SetParent(condenserTf, false);
            coreLightTf = lightGo.transform;
        }
        coreLightTf.localPosition = Vector3.zero;
        Light coreLight = coreLightTf.GetComponent<Light>();
        if (coreLight == null)
        {
            coreLight = coreLightTf.gameObject.AddComponent<Light>();
        }
        coreLight.type = LightType.Point;
        coreLight.shadows = LightShadows.None;
        coreLight.renderMode = LightRenderMode.ForcePixel;
        coreLight.range = 3.2f;
        coreLight.intensity = 1.2f;
        coreLight.color = new Color(0.25f, 0.85f, 1.0f, 1.0f);
        coreLight.enabled = false;

        // Collega i campi serializzati su SuperCondenserController
        SerializedObject so = new SerializedObject(ctrl);
        so.FindProperty("visualRoot").objectReferenceValue = visualRootTf.gameObject;
        so.FindProperty("condenserLight").objectReferenceValue = coreLight;
        so.FindProperty("enableHexHoloShell").boolValue = true;
        so.FindProperty("geodesicFrequency").intValue = 5;
        so.FindProperty("hexShellRadius").floatValue = 0.5f;
        so.FindProperty("innerCoreScaleRatio").floatValue = 0.66f;
        so.FindProperty("hexShellRenderer").objectReferenceValue = hexMr;
        so.FindProperty("hexShellMaterialAsset").objectReferenceValue = hexShellMat;
        so.FindProperty("innerCoreMaterialAsset").objectReferenceValue = condenserMat;
        so.FindProperty("energyFlowPS").objectReferenceValue = ps;
        so.FindProperty("flowMaterialAsset").objectReferenceValue = flowMat;
        so.FindProperty("spiralRibbonsRenderer").objectReferenceValue = ribbonsMr;
        so.FindProperty("ribbonMaterialAsset").objectReferenceValue = ribbonMat;
        so.FindProperty("condenserCoronaRenderer").objectReferenceValue = coronaMr;
        so.FindProperty("coronaMaterialAsset").objectReferenceValue = coronaMat;
        so.FindProperty("coronaEarlyScale").floatValue = 0.72f;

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

    private static MeshRenderer ConfigureChildVfxRenderer(Transform parent, string childName, Material mat)
    {
        Transform childTf = parent.Find(childName);
        if (childTf == null)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            childTf = go.transform;
        }

        if (childTf.GetComponent<MeshFilter>() == null)
        {
            childTf.gameObject.AddComponent<MeshFilter>();
        }

        MeshRenderer mr = childTf.GetComponent<MeshRenderer>();
        if (mr == null)
        {
            mr = childTf.gameObject.AddComponent<MeshRenderer>();
        }

        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        if (mat != null)
        {
            mr.sharedMaterial = mat;
        }
        mr.enabled = false;
        return mr;
    }
}
