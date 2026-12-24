// --- File: _Scripts/Editor/OrbitalRingSetupTool.cs ---
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Strumento Editor per generare e rigenerare in un clic le mesh procedurali (.asset),
/// il materiale semi-trasparente dell'Anello 3 e l'intera gerarchia OrbitalRing_Procedural
/// dentro AAA_Orbital_Structures.prefab (in parallelo ai vecchi Level_1..Level_8 disattivati).
/// </summary>
public static class OrbitalRingSetupTool
{
    private const string PREFAB_AAA_PATH = "Assets/Prefabs_UI/Space_Structures_Prefabs/AAA_Orbital_Structures.prefab";
    private const string MESH_DIR = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/OrbitalRing_Meshes";
    private const string MAT_DIR = "Assets/Materials_Shader/Space_Structures_Materials_Shaders";

    private const string PATH_HULL_MAT = MAT_DIR + "/Space_Structures_Surface.mat";
    private const string PATH_BLUE_MAT = MAT_DIR + "/BlueLight.mat";
    private const string PATH_BLUE_SOFT_MAT = MAT_DIR + "/Mat_OrbitalRing_BlueLight_Soft.mat";
    private const string PATH_PURPLE_MAT = MAT_DIR + "/PurpleLight.mat";
    private const string PATH_PURPLE_SOFT_MAT = MAT_DIR + "/Mat_OrbitalRing_PurpleLight_Soft.mat";
    private const string PATH_RED_MAT = MAT_DIR + "/RedLight_Superpower.mat";
    private const string PATH_FIELD_MAT = MAT_DIR + "/Mat_OrbitalRing_FieldArc.mat";

    private const string ROOT_NAME = "OrbitalRing_Procedural";

    [MenuItem("Space Game/Setup Procedural Orbital Ring (40 Stages)")]
    public static void SetupProceduralOrbitalRing()
    {
        EnsureDirectory(MESH_DIR);

        Material hullMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_HULL_MAT);
        Material blueMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_BLUE_MAT);
        Material purpleMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_PURPLE_MAT);
        Material redMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_RED_MAT);
        Material fieldMat = EnsureFieldArcMaterial();
        Material blueSoftMat = EnsureSoftEmissiveVariant(blueMat, PATH_BLUE_SOFT_MAT, "Mat_OrbitalRing_BlueLight_Soft", intensityMultiplier: 0.16f);
        Material purpleSoftMat = EnsureSoftEmissiveVariant(purpleMat, PATH_PURPLE_SOFT_MAT, "Mat_OrbitalRing_PurpleLight_Soft", intensityMultiplier: 0.22f);

        if (hullMat == null || blueMat == null || blueSoftMat == null || purpleMat == null || purpleSoftMat == null || redMat == null || fieldMat == null)
        {
            Debug.LogError("[OrbitalRingSetupTool] Materiali base mancanti! Verifica Space_Structures_Surface, BlueLight, PurpleLight, RedLight_Superpower e shader Aetheris/AstrolabeOuterShell.");
            return;
        }

        // 1. Genera e salva le 7 mesh procedurali condivise
        Mesh ring1Mesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateRing1SegmentMesh(innerRadius: 1.30f, outerRadius: 1.35f, height: 0.10f, arcDeg: 20f, arcSteps: 8),
            MESH_DIR + "/Ring1_Segment_20deg.asset");

        Mesh ring2HullMesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateRing2HullSegmentMesh(centerRadius: 2.18f, width: 0.10f, height: 0.14f, arcDeg: 60f, arcSteps: 18),
            MESH_DIR + "/Ring2_Hull_60deg.asset");

        Mesh ring2CoilsMesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateRing2PlasmaCoilSegmentMesh(centerRadius: 2.18f, hullWidth: 0.10f, hullHeight: 0.14f, arcDeg: 60f),
            MESH_DIR + "/Ring2_PlasmaCoils_60deg.asset");

        Mesh ring2VanesMesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateRing2VanesSegmentMesh(centerRadius: 2.18f, hullHeight: 0.14f, arcDeg: 60f),
            MESH_DIR + "/Ring2_Vanes_60deg.asset");

        Mesh ring3FieldMesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateRing3FieldArcMesh(centerRadius: 2.38f, width: 0.075f, height: 0.055f, arcDeg: 90f, arcSteps: 28),
            MESH_DIR + "/Ring3_FieldArc_90deg.asset");

        Mesh ring1GantryRightMesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateConstructionGantryMesh(innerRadius: 1.30f, outerRadius: 1.35f, hullHeight: 0.10f, arcSpanDeg: 9.8f, bays: 4, extendClockwise: true),
            MESH_DIR + "/Ring1_Gantry_Right.asset");

        Mesh ring1GantryLeftMesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateConstructionGantryMesh(innerRadius: 1.30f, outerRadius: 1.35f, hullHeight: 0.10f, arcSpanDeg: 9.8f, bays: 4, extendClockwise: false),
            MESH_DIR + "/Ring1_Gantry_Left.asset");

        Mesh ring2GantryRightMesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateConstructionGantryMesh(innerRadius: 2.13f, outerRadius: 2.23f, hullHeight: 0.14f, arcSpanDeg: 10f, bays: 6, extendClockwise: true),
            MESH_DIR + "/Ring2_Gantry_Right.asset");

        Mesh ring2GantryLeftMesh = SaveOrReplaceMesh(
            OrbitalRingMeshBuilder.CreateConstructionGantryMesh(innerRadius: 2.13f, outerRadius: 2.23f, hullHeight: 0.14f, arcSpanDeg: 10f, bays: 6, extendClockwise: false),
            MESH_DIR + "/Ring2_Gantry_Left.asset");

        AssetDatabase.SaveAssets();

        // 2. Monta OrbitalRing_Procedural dentro AAA_Orbital_Structures.prefab in parallelo ai vecchi Level_1..Level_8
        if (!File.Exists(PREFAB_AAA_PATH))
        {
            Debug.LogError($"[OrbitalRingSetupTool] Prefab non trovato: {PREFAB_AAA_PATH}");
            return;
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PREFAB_AAA_PATH);
        try
        {
            // Rimuove eventuale versione precedente di OrbitalRing_Procedural per una rigenerazione pulita
            Transform oldProc = prefabRoot.transform.Find(ROOT_NAME);
            if (oldProc != null)
            {
                Object.DestroyImmediate(oldProc.gameObject);
            }

            // Disattiva (senza cancellare!) i vecchi Level_1..Level_8 per test parallelo sicuro
            for (int lvl = 1; lvl <= 8; lvl++)
            {
                Transform legacy = prefabRoot.transform.Find($"Level_{lvl}");
                if (legacy != null)
                {
                    legacy.gameObject.SetActive(false);
                }
            }

            GameObject procRootGo = new GameObject(ROOT_NAME);
            procRootGo.transform.SetParent(prefabRoot.transform, false);
            OrbitalRingController controller = procRootGo.AddComponent<OrbitalRingController>();

            Transform ring1Root = CreateChildContainer(procRootGo.transform, "Ring1_Inner");
            Transform outerRoot = CreateChildContainer(procRootGo.transform, "OuterAssembly_Ring2_Ring3");
            Transform ring2HullRoot = CreateChildContainer(outerRoot, "Ring2_Hull");
            Transform ring2CoilsRoot = CreateChildContainer(outerRoot, "Ring2_PlasmaCoils");
            Transform ring2VanesRoot = CreateChildContainer(outerRoot, "Ring2_Vanes");
            Transform ring3FieldRoot = CreateChildContainer(outerRoot, "Ring3_FieldArcs");

            const float anchorDeg = 60f; // Ore 2
            var orderedStages = new List<GameObject>(OrbitalRingController.TotalStages);

            // Stadi 1-18: Anello 1 (18 x 20°, crescita a tenaglia da Ore 2)
            for (int i = 0; i < OrbitalRingController.Ring1Count; i++)
            {
                float startDeg = OrbitalRingController.GetPincerStartAngle(i, OrbitalRingController.Ring1Count, anchorDeg);
                GameObject seg = CreateMeshNode(
                    $"Stage_{i + 1:D2}_Ring1_{NormalizeDeg(startDeg):0}deg",
                    ring1Root,
                    ring1Mesh,
                    new Material[] { hullMat, blueMat, blueSoftMat },
                    startDeg,
                    active: i == 0);
                orderedStages.Add(seg);
            }

            // Stadi 19-24: Anello 2 Scafo (6 x 60°, crescita a tenaglia da Ore 2)
            for (int i = 0; i < OrbitalRingController.Ring2HullCount; i++)
            {
                float startDeg = OrbitalRingController.GetPincerStartAngle(i, OrbitalRingController.Ring2HullCount, anchorDeg);
                GameObject seg = CreateMeshNode(
                    $"Stage_{19 + i:D2}_Ring2Hull_{NormalizeDeg(startDeg):0}deg",
                    ring2HullRoot,
                    ring2HullMesh,
                    new Material[] { hullMat, blueMat, blueSoftMat },
                    startDeg,
                    active: false);
                orderedStages.Add(seg);
            }

            // Stadi 25-30: Anello 2 Bobine/Plasma (6 x 60°)
            for (int i = 0; i < OrbitalRingController.Ring2CoilsCount; i++)
            {
                float startDeg = OrbitalRingController.GetPincerStartAngle(i, OrbitalRingController.Ring2CoilsCount, anchorDeg);
                GameObject seg = CreateMeshNode(
                    $"Stage_{25 + i:D2}_Ring2Coil_{NormalizeDeg(startDeg):0}deg",
                    ring2CoilsRoot,
                    ring2CoilsMesh,
                    new Material[] { hullMat, blueMat, blueSoftMat },
                    startDeg,
                    active: false);
                orderedStages.Add(seg);
            }

            // Stadi 31-36: Anello 2 Vele Verticali + accenti viola (6 x 60°)
            for (int i = 0; i < OrbitalRingController.Ring2VanesCount; i++)
            {
                float startDeg = OrbitalRingController.GetPincerStartAngle(i, OrbitalRingController.Ring2VanesCount, anchorDeg);
                GameObject seg = CreateMeshNode(
                    $"Stage_{31 + i:D2}_Ring2Vane_{NormalizeDeg(startDeg):0}deg",
                    ring2VanesRoot,
                    ring2VanesMesh,
                    new Material[] { hullMat, purpleMat, purpleSoftMat },
                    startDeg,
                    active: false);
                orderedStages.Add(seg);
            }

            // Stadi 37-40: Anello 3 Campo Energetico semi-trasparente (4 x 90°)
            for (int i = 0; i < OrbitalRingController.Ring3FieldCount; i++)
            {
                float startDeg = OrbitalRingController.GetPincerStartAngle(i, OrbitalRingController.Ring3FieldCount, anchorDeg);
                GameObject seg = CreateMeshNode(
                    $"Stage_{37 + i:D2}_Ring3Field_{NormalizeDeg(startDeg):0}deg",
                    ring3FieldRoot,
                    ring3FieldMesh,
                    new Material[] { fieldMat },
                    startDeg,
                    active: false);
                orderedStages.Add(seg);
            }

            // Cantieri mobili riutilizzabili (2 speculari per Anello 1 + 2 speculari per Anello 2)
            Transform r1GantryRight = CreateMeshNode(
                "Site_Inner_Right",
                ring1Root,
                ring1GantryRightMesh,
                new Material[] { hullMat, redMat },
                70f,
                active: true).transform;

            Transform r1GantryLeft = CreateMeshNode(
                "Site_Inner_Left",
                ring1Root,
                ring1GantryLeftMesh,
                new Material[] { hullMat, redMat },
                50f,
                active: true).transform;

            Transform r2GantryRight = CreateMeshNode(
                "Site_Outer_Right",
                outerRoot,
                ring2GantryRightMesh,
                new Material[] { hullMat, redMat },
                90f,
                active: false).transform;

            Transform r2GantryLeft = CreateMeshNode(
                "Site_Outer_Left",
                outerRoot,
                ring2GantryLeftMesh,
                new Material[] { hullMat, redMat },
                30f,
                active: false).transform;

            controller.ConfigureHierarchy(
                ring1Root,
                outerRoot,
                ring2HullRoot,
                ring2CoilsRoot,
                ring2VanesRoot,
                ring3FieldRoot,
                r1GantryRight,
                r1GantryLeft,
                r2GantryRight,
                r2GantryLeft,
                orderedStages,
                anchorDeg);

            controller.ApplyStage(1);

            // Collega OrbitalMegastructureManager al nuovo controller procedurale
            OrbitalMegastructureManager mega = prefabRoot.GetComponent<OrbitalMegastructureManager>();
            if (mega != null)
            {
                SerializedObject so = new SerializedObject(mega);
                SerializedProperty prop = so.FindProperty("proceduralRingController");
                if (prop != null)
                {
                    prop.objectReferenceValue = controller;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(mega);
            }

            EditorUtility.SetDirty(controller);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PREFAB_AAA_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("<color=cyan>[OrbitalRingSetupTool]</color> Anello Orbitale Procedurale (40 stadi) creato con successo in AAA_Orbital_Structures.prefab! Vecchi Level_1..Level_8 mantenuti disattivati per sicurezza.");
    }

    private static Material EnsureSoftEmissiveVariant(Material source, string assetPath, string matName, float intensityMultiplier)
    {
        if (source == null) return null;

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(source) { name = matName };
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.CopyPropertiesFromMaterial(source);
            mat.name = matName;
        }

        if (mat.HasProperty("_EmissionColor"))
        {
            Color baseEmission = source.GetColor("_EmissionColor");
            // Riduce l'intensità HDR mantenendo la stessa tinta per un bagliore soffuso sulle 3 facce esterne/superiore/inferiore
            mat.SetColor("_EmissionColor", new Color(
                baseEmission.r * intensityMultiplier,
                baseEmission.g * intensityMultiplier,
                baseEmission.b * intensityMultiplier,
                baseEmission.a));
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material EnsureFieldArcMaterial()
    {
        Shader shader = Shader.Find("Aetheris/AstrolabeOuterShell");
        if (shader == null)
        {
            Debug.LogError("[OrbitalRingSetupTool] Shader 'Aetheris/AstrolabeOuterShell' non trovato!");
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(PATH_FIELD_MAT);
        if (mat == null)
        {
            mat = new Material(shader) { name = "Mat_OrbitalRing_FieldArc" };
            AssetDatabase.CreateAsset(mat, PATH_FIELD_MAT);
        }
        else
        {
            mat.shader = shader;
        }

        // Tinta ciano/viola olografica semi-trasparente
        mat.SetColor("_RimColor", new Color(0.58f, 0.85f, 1.45f, 1.0f));
        mat.SetColor("_InnerGlowColor", new Color(0.45f, 0.22f, 1.05f, 1.0f));
        mat.SetFloat("_RimPower", 2.4f);
        mat.SetFloat("_RimAlpha", 0.72f);
        mat.SetFloat("_CenterAlpha", 0.14f);
        mat.SetFloat("_InnerGlowStrength", 0.85f);
        mat.SetFloat("_ScanSpeed", 0.9f);
        mat.SetFloat("_ScanStrength", 0.18f);
        mat.SetFloat("_PowerProgress", 1.0f);
        mat.SetFloat("_FadeAlpha", 1.0f);
        mat.SetFloat("_HologramBlend", 0.0f);
        mat.SetColor("_HologramColor", new Color(0.0f, 0.85f, 1.0f, 1.0f));

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh SaveOrReplaceMesh(Mesh newMesh, string assetPath)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(newMesh, existing);
            Object.DestroyImmediate(newMesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        AssetDatabase.CreateAsset(newMesh, assetPath);
        return newMesh;
    }

    private static Transform CreateChildContainer(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static GameObject CreateMeshNode(string name, Transform parent, Mesh mesh, Material[] materials, float yAngleDeg, bool active)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.Euler(0f, yAngleDeg, 0f);
        go.SetActive(active);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = materials;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;

        return go;
    }

    private static void EnsureDirectory(string assetFolderPath)
    {
        string normalized = assetFolderPath.Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(normalized)) return;

        string[] parts = normalized.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static float NormalizeDeg(float angle)
    {
        float r = angle % 360f;
        return r < 0f ? r + 360f : r;
    }
}
