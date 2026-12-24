// --- File: _Scripts/Editor/ProbeDockSetupTool.cs ---
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tool Editor per configurare le Dock Sonde come 1 / 2 / 3 Sfere-Toroidi separate (foro centrale ampio 2/3 R):
/// 1. Genera/aggiorna la mesh condivisa ProbeDock_TorusBoreSphere.asset.
/// 2. Crea/aggiorna il materiale Mat_ProbeDockSphere.mat riusando le texture SpaceHull_* della stazione.
/// 3. Aggiorna i pad Spaceship_Dock_Pipe_* in AAA_Orbital_Structures.prefab lasciando intatti
///    gli slot/angoli di OrbitalRingSlotItem così puoi posizionarli nel quadrante quando preferisci.
/// </summary>
public static class ProbeDockSetupTool
{
    private const string DIR_ASSETS = "Assets/Materials_Shader/Space_Structures_Materials_Shaders";
    private const string PATH_SHADER = DIR_ASSETS + "/ProbeDockSphere.shader";
    private const string PATH_MESH = DIR_ASSETS + "/ProbeDock_TorusBoreSphere.asset";
    private const string PATH_MAT = DIR_ASSETS + "/Mat_ProbeDockSphere.mat";
    private const string PATH_SURFACE_MAT = DIR_ASSETS + "/Space_Structures_Surface.mat";
    private const string PATH_PREFAB_AAA = "Assets/Prefabs_UI/Space_Structures_Prefabs/AAA_Orbital_Structures.prefab";

    [MenuItem("Space Game/Setup Probe Dock Spheres (Mesh, Material & Prefab)")]
    public static void SetupProbeDockSpheres()
    {
        float outerRadius = OrbitalSphereScaleProfile.Instance != null
            ? Mathf.Max(0.05f, OrbitalSphereScaleProfile.Instance.baseRadiusLevel1)
            : 0.14f;

        // 1. Mesh condivisa Sfera-Toroide (foro = 2/3 del raggio esterno)
        Mesh mesh = EnsureSharedMesh(outerRadius, ProbeDockSphereBuilder.DefaultBoreRadiusRatio, ProbeDockSphereBuilder.DefaultFilletRadiusRatio);
        if (mesh == null)
        {
            Debug.LogError("[ProbeDockSetupTool] Errore nella generazione della mesh ProbeDock_TorusBoreSphere.");
            return;
        }

        // 2. Materiale Mat_ProbeDockSphere.mat
        Material mat = EnsureDockMaterial();
        if (mat == null)
        {
            Debug.LogError("[ProbeDockSetupTool] Impossibile creare o trovare Mat_ProbeDockSphere.mat.");
            return;
        }

        // 3. Aggiorna AAA_Orbital_Structures.prefab senza modificare sector/fineAngleOffsetDeg
        int updatedPads = ApplyToOrbitalPrefab(mesh, mat, outerRadius);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ProbeDockSetupTool] Completato! R={outerRadius:F3}, foro=60% D ({outerRadius * ProbeDockSphereBuilder.DefaultBoreRadiusRatio:F3}), pad aggiornati: {updatedPads}.");
    }

    private static Mesh EnsureSharedMesh(float outerRadius, float boreRatio, float filletRatio)
    {
        if (!Directory.Exists(DIR_ASSETS))
        {
            Directory.CreateDirectory(DIR_ASSETS);
        }

        int clampCount = ProbeDockSphereBuilder.DefaultAnchorClampCount;
        Mesh generated = ProbeDockSphereBuilder.CreateTorusBoreSphere(
            outerRadius,
            boreRatio,
            filletRatio,
            radialSegments: 64,
            sphereArcSegments: 20,
            filletArcSegments: 10,
            boreSegments: 12,
            anchorClampCount: clampCount);
        generated.name = $"{ProbeDockSphereBuilder.StaticMeshNamePrefix}_R{outerRadius:F3}_B{boreRatio:F2}_C{clampCount}";

        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(PATH_MESH);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(generated, PATH_MESH);
            return generated;
        }

        string savedName = generated.name;
        EditorUtility.CopySerialized(generated, existing);
        existing.name = savedName;
        Object.DestroyImmediate(generated);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static Material EnsureDockMaterial()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(PATH_SHADER);
        if (shader == null)
        {
            AssetDatabase.ImportAsset(PATH_SHADER, ImportAssetOptions.ForceSynchronousImport);
            shader = AssetDatabase.LoadAssetAtPath<Shader>(PATH_SHADER);
        }
        if (shader == null)
        {
            shader = Shader.Find("Aetheris/ProbeDockSphere");
        }
        if (shader == null)
        {
            Debug.LogError($"[ProbeDockSetupTool] Shader 'Aetheris/ProbeDockSphere' non trovato né in '{PATH_SHADER}' né tramite Shader.Find!");
            return null;
        }
        if (ShaderUtil.ShaderHasError(shader))
        {
            ShaderMessage[] messages = ShaderUtil.GetShaderMessages(shader);
            if (messages != null && messages.Length > 0)
            {
                for (int i = 0; i < messages.Length; i++)
                {
                    ShaderMessage msg = messages[i];
                    Debug.LogError($"[ProbeDockSetupTool] Shader error (line {msg.line}): {msg.message} {msg.messageDetails}");
                }
            }
            else
            {
                Debug.LogError($"[ProbeDockSetupTool] Lo shader '{PATH_SHADER}' contiene errori di compilazione! Controlla la Console di Unity.");
            }
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(PATH_MAT);
        bool isNewMaterial = mat == null;
        if (isNewMaterial)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, PATH_MAT);
        }
        else
        {
            mat.shader = shader;
        }

        // Copia texture SpaceHull_* dal materiale base della stazione se mancanti
        Material baseMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_SURFACE_MAT);
        if (baseMat != null && isNewMaterial)
        {
            if (baseMat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseMat.GetTexture("_BaseMap"));
            if (baseMat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", baseMat.GetTexture("_BumpMap"));
            if (baseMat.HasProperty("_MaskMap")) mat.SetTexture("_MaskMap", baseMat.GetTexture("_MaskMap"));
        }

        // Preserva i valori personalizzati dall'Inspector se il materiale esiste già
        if (isNewMaterial)
        {
            mat.SetColor("_BaseColor", new Color(0.42f, 0.44f, 0.48f, 1f));
            mat.SetFloat("_BumpScale", 0.35f);
            mat.SetFloat("_Metallic", 0.18f);
            mat.SetFloat("_Smoothness", 0.22f);
            mat.SetFloat("_OcclusionStrength", 1.0f);
            mat.SetFloat("_DeepSpaceAmbient", 0.055f);

            mat.SetColor("_PlanetBounceColor", new Color(0.35f, 0.28f, 0.22f, 1f));
            mat.SetFloat("_PlanetBounceIntensity", 0.22f);
            mat.SetColor("_RimColor", new Color(0.72f, 0.76f, 0.82f, 1f));
            mat.SetFloat("_RimPower", 4.6f);
            mat.SetFloat("_RimIntensity", 0.24f);

            mat.SetFloat("_OuterLonSegments", 12f);
            mat.SetFloat("_OuterSeamStrength", 0.26f);

            mat.SetColor("_CollarTint", new Color(0.70f, 0.74f, 0.78f, 1f));
            mat.SetColor("_BoreInteriorTint", new Color(0.10f, 0.11f, 0.14f, 1f));

            mat.SetColor("_AccentColor", new Color(1.15f, 0.78f, 0.18f, 1f));
            mat.SetFloat("_ApertureRingWidth", 0.0239f);
            mat.SetFloat("_ApertureRingIntensity", 0.30f);
            mat.SetFloat("_SecondaryRingPos", 0.927f);
            mat.SetFloat("_SecondaryRingWidth", 0.0341f);
            mat.SetFloat("_SecondaryRingIntensity", 0.092f);
            mat.SetFloat("_EqDashCount", 32f);
            mat.SetFloat("_EqDashDuty", 0.228f);
            mat.SetFloat("_EqDashWidth", 0.0215f);
            mat.SetFloat("_EqDashIntensity", 0.718f);
            mat.SetFloat("_StripeCount", 12f);
            mat.SetFloat("_StripeWidth", 0.1279f);
            mat.SetFloat("_StripeBaseIntensity", 1.373f);
            mat.SetFloat("_StripeActiveBoost", 1.75f);
            mat.SetFloat("_PulseSpeed", 6f);

            mat.SetFloat("_TransitActive", 0f);
            mat.SetFloat("_PlanetFacingEnabled", 1f);
            mat.SetFloat("_FacingSoftness", 0.45f);
            mat.SetFloat("_InnerDashDuty", 1f);
            mat.SetFloat("_InnerEqWidthScale", 1.85f);
            mat.SetFloat("_InnerEqIntensityScale", 1.65f);
            mat.SetFloat("_OuterDashDutyScale", 0.55f);
            mat.SetFloat("_OuterEqWidthScale", 0.65f);
            mat.SetFloat("_OuterEqIntensityScale", 0.50f);
            mat.SetFloat("_InnerPolarRingScale", 1.65f);
            mat.SetFloat("_OuterPolarRingScale", 0.45f);
            mat.SetFloat("_PowerProgress", 1f);
            mat.SetFloat("_FadeAlpha", 1f);
            mat.SetFloat("_HologramBlend", 0f);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static int ApplyToOrbitalPrefab(Mesh mesh, Material mat, float outerRadius)
    {
        if (!File.Exists(PATH_PREFAB_AAA))
        {
            Debug.LogWarning($"[ProbeDockSetupTool] Prefab '{PATH_PREFAB_AAA}' non trovato.");
            return 0;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PATH_PREFAB_AAA);
        int count = 0;
        try
        {
            Transform dockRoot = root.transform.Find("Dock");
            if (dockRoot == null)
            {
                Debug.LogWarning("[ProbeDockSetupTool] Nodo 'Dock' non trovato dentro AAA_Orbital_Structures.prefab.");
                return 0;
            }

            string[] stageNames = { "Level_1", "Level_2", "Level_3" };
            foreach (string stageName in stageNames)
            {
                Transform stageTf = dockRoot.Find(stageName);
                if (stageTf == null) continue;

                // Rimuove scala legacy (0.07, 0.5, 0.07) dei vecchi tubi così gizmo e sfere risultano puliti
                stageTf.localScale = Vector3.one;

                for (int i = 0; i < stageTf.childCount; i++)
                {
                    Transform padTf = stageTf.GetChild(i);
                    if (padTf == null) continue;

                    // Disabilita eventuale ProBuilderMesh e Rotator legacy (la sfera ora si orienta dinamicamente verso la sonda)
                    var pbComp = padTf.GetComponent("ProBuilderMesh") as Behaviour;
                    if (pbComp != null) pbComp.enabled = false;
                    Rotator rotComp = padTf.GetComponent<Rotator>();
                    if (rotComp != null) rotComp.enabled = false;

                    MeshFilter mf = padTf.GetComponent<MeshFilter>();
                    if (mf == null) mf = padTf.gameObject.AddComponent<MeshFilter>();
                    mf.sharedMesh = mesh;

                    MeshRenderer mr = padTf.GetComponent<MeshRenderer>();
                    if (mr == null) mr = padTf.gameObject.AddComponent<MeshRenderer>();
                    // CRITICO: rimuove eventuali slot materiale residui (PurpleLight.mat / BlueLight.mat dei vecchi tubi)
                    mr.sharedMaterials = new Material[] { mat };

                    padTf.localScale = Vector3.one;

                    // NON tocca OrbitalRingSlotItem (sector / fineAngleOffsetDeg / followSlot restano invariati)
                    ProbeDockBayController bay = padTf.GetComponent<ProbeDockBayController>();
                    if (bay == null) bay = padTf.gameObject.AddComponent<ProbeDockBayController>();
                    bay.ConfigureParameters(
                        useProfile: true,
                        customRadius: outerRadius,
                        boreRatio: ProbeDockSphereBuilder.DefaultBoreRadiusRatio,
                        filletRatio: ProbeDockSphereBuilder.DefaultFilletRadiusRatio,
                        materialAsset: mat);

                    count++;
                }
            }

            // Riallinea gli OrbitalRingSlotItem rispetto al nuovo scale (1,1,1) di Level_1..3
            OrbitalSphereRingLayout layout = root.GetComponent<OrbitalSphereRingLayout>();
            if (layout != null)
            {
                layout.ApplyLayout(allowOutsideScene: true);
            }

            PrefabUtility.SaveAsPrefabAsset(root, PATH_PREFAB_AAA);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return count;
    }
}
