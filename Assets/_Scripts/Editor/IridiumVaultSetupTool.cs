// --- File: _Scripts/Editor/IridiumVaultSetupTool.cs ---
using UnityEngine;
using UnityEditor;

public static class IridiumVaultSetupTool
{
    private const string PATH_SPHERE_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_IridiumVaultSphere.mat";
    private const string PATH_CORE_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_IridiumCorePlasma.mat";
    private const string PATH_BEAM_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_IridiumApertureBeam.mat";
    private const string PATH_SURFACE_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Space_Structures_Surface.mat";
    private const string PATH_PREFAB_AAA = "Assets/Prefabs_UI/Space_Structures_Prefabs/AAA_Orbital_Structures.prefab";

    [MenuItem("Space Game/Setup Iridium Vault (Materials & Shaders)")]
    public static void SetupIridiumVaultMaterials()
    {
        Debug.Log("[IridiumVaultSetupTool] Inizio configurazione materiali e shader del deposito d'Iridio...");

        // 1. Assicura Mat_IridiumVaultSphere.mat
        Material sphereMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_SPHERE_MAT);
        Shader sphereShader = Shader.Find("Aetheris/IridiumVaultSphere");
        if (sphereShader == null)
        {
            Debug.LogError("[IridiumVaultSetupTool] Impossibile trovare shader 'Aetheris/IridiumVaultSphere'!");
            return;
        }

        if (sphereMat == null)
        {
            sphereMat = new Material(sphereShader);
            AssetDatabase.CreateAsset(sphereMat, PATH_SPHERE_MAT);
        }
        else
        {
            sphereMat.shader = sphereShader;
        }

        // Copia texture e parametri dal materiale originale della stazione se disponibili
        Material baseMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_SURFACE_MAT);
        if (baseMat != null)
        {
            if (baseMat.HasProperty("_BaseMap")) sphereMat.SetTexture("_BaseMap", baseMat.GetTexture("_BaseMap"));
            if (baseMat.HasProperty("_BumpMap")) sphereMat.SetTexture("_BumpMap", baseMat.GetTexture("_BumpMap"));
            if (baseMat.HasProperty("_MaskMap")) sphereMat.SetTexture("_MaskMap", baseMat.GetTexture("_MaskMap"));
            if (baseMat.HasProperty("_BaseColor")) sphereMat.SetColor("_BaseColor", baseMat.GetColor("_BaseColor"));
            if (baseMat.HasProperty("_BumpScale")) sphereMat.SetFloat("_BumpScale", baseMat.GetFloat("_BumpScale"));
            if (baseMat.HasProperty("_Metallic")) sphereMat.SetFloat("_Metallic", baseMat.GetFloat("_Metallic"));
            if (baseMat.HasProperty("_Smoothness")) sphereMat.SetFloat("_Smoothness", baseMat.GetFloat("_Smoothness"));
            if (baseMat.HasProperty("_PlanetBounceColor")) sphereMat.SetColor("_PlanetBounceColor", baseMat.GetColor("_PlanetBounceColor"));
            if (baseMat.HasProperty("_RimColor")) sphereMat.SetColor("_RimColor", baseMat.GetColor("_RimColor"));
        }

        sphereMat.SetColor("_PlasmaBorderColor", new Color(2.5f, 0.45f, 3.2f, 1f));
        sphereMat.SetFloat("_PlasmaBorderWidth", 0.05f);
        sphereMat.SetFloat("_PlasmaBorderIntensity", 6.5f);
        sphereMat.SetColor("_InteriorTint", new Color(0.18f, 0.14f, 0.24f, 1f));
        EditorUtility.SetDirty(sphereMat);

        // 2. Assicura Mat_IridiumCorePlasma.mat
        Material coreMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_CORE_MAT);
        Shader coreShader = Shader.Find("Aetheris/IridiumCorePlasma");
        if (coreShader != null)
        {
            if (coreMat == null)
            {
                coreMat = new Material(coreShader);
                AssetDatabase.CreateAsset(coreMat, PATH_CORE_MAT);
            }
            else
            {
                coreMat.shader = coreShader;
            }

            coreMat.SetColor("_CoreColor", new Color(2.5f, 0.45f, 3.2f, 1f));
            coreMat.SetColor("_RimGlowColor", new Color(3.2f, 0.55f, 4.2f, 1f));
            coreMat.SetFloat("_RimPower", 2.0f);
            coreMat.SetFloat("_EmissionBoost", 1.6f);
            coreMat.SetColor("_FlashColor", new Color(4.0f, 1.0f, 5.5f, 1f));
            EditorUtility.SetDirty(coreMat);
        }

        // 3. Rimuovi eventuali trattini/beam dal prefab AAA_Orbital_Structures se presente
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(PATH_PREFAB_AAA);
        if (prefabRoot != null)
        {
            string path = AssetDatabase.GetAssetPath(prefabRoot);
            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                GameObject root = scope.prefabContentsRoot;
                var containers = root.GetComponentsInChildren<MeshRenderer>(true);
                int updatedCount = 0;
                foreach (var mr in containers)
                {
                    if (mr.gameObject.name.Contains("Iridium_container"))
                    {
                        mr.sharedMaterial = sphereMat;

                        // Rimuovi eventuali trattini residui
                        for (int c = mr.transform.childCount - 1; c >= 0; c--)
                        {
                            Transform child = mr.transform.GetChild(c);
                            if (child.name.StartsWith("ApertureBeam"))
                            {
                                Object.DestroyImmediate(child.gameObject);
                            }
                        }

                        IridiumVaultController ctrl = mr.GetComponent<IridiumVaultController>();
                        if (ctrl == null) ctrl = mr.gameObject.AddComponent<IridiumVaultController>();

                        updatedCount++;
                    }
                }
                Debug.Log($"[IridiumVaultSetupTool] Prefab AAA_Orbital_Structures aggiornato! Container configurati: {updatedCount}");
            }
        }

        // 4. Aggiorna le istanze nella scena corrente aperta e rimuovi i trattini
        #if UNITY_2023_1_OR_NEWER
        var sceneVaults = Object.FindObjectsByType<IridiumVaultController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        #else
        var sceneVaults = Object.FindObjectsOfType<IridiumVaultController>(true);
        #endif
        foreach (var v in sceneVaults)
        {
            for (int c = v.transform.childCount - 1; c >= 0; c--)
            {
                Transform child = v.transform.GetChild(c);
                if (child.name.StartsWith("ApertureBeam"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            var mr = v.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = sphereMat;
                EditorUtility.SetDirty(mr);
            }
            EditorUtility.SetDirty(v);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[IridiumVaultSetupTool] Configurazione completata con successo!");
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("Setup Deposito Iridio", "Materiali, shader ed effetti del Deposito d'Iridio configurati con successo!", "Fantastico");
        }
    }
}
