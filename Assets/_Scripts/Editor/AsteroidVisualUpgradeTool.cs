using System.IO;
using UnityEngine;
using UnityEditor;
using SpaceGame.Procedural;

namespace SpaceGame.EditorTools
{
    public static class AsteroidVisualUpgradeTool
    {
        private const string DIR_RESOURCES_MESHES = "Assets/Resources/RealisticAsteroids";
        private const string PATH_REALISTIC_MAT = "Assets/Materials_Shader/Mat_RealisticAsteroid.mat";
        private const string PATH_URP_ASTEROID_MAT = "Assets/Resources/Planets of the Solar System 3D/Materials/URP_Asteroid.mat";
        private const string PATH_PREFAB = "Assets/Prefabs_UI/Asteroid_Final.prefab";

        [MenuItem("Space Game/Upgrade Asteroids/1. Esegui Upgrade Completo Asteroidi (Geometria + Contrasto)")]
        public static void ExecuteCompleteAsteroidUpgrade()
        {
            Debug.Log("<color=cyan><b>[AsteroidVisualUpgradeTool] === INIZIO OVERHAUL ESTETICO ASTEROIDI ===</b></color>");

            // 1. Genera Textures PBR (Albedo, Normal Tangent, Occlusion/Roughness)
            RealisticAsteroidTextureGenerator.GenerateAsteroidTextures();

            // 2. Genera e Salva le 5 Geometrie Morfologiche 3D
            Mesh[] generatedMeshes = GenerateAndSaveMorphologicalMeshes();

            // 3. Crea e Configura i Materiali ad Alto Contrasto
            Material realisticMat = SetupRealisticMaterials();

            // 4. Aggiorna il Prefab Asteroid_Final.prefab
            UpdateAsteroidPrefab(generatedMeshes, realisticMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<color=green><b>[AsteroidVisualUpgradeTool] === OVERHAUL ESTETICO COMPLETATO CON SUCCESSO! ===</b></color>");
        }

        [InitializeOnLoadMethod]
        private static void AutoCheckUpgrade()
        {
            string checkMeshObj = $"{DIR_RESOURCES_MESHES}/Asteroid_Cratered.obj";
            string checkMeshAsset = $"{DIR_RESOURCES_MESHES}/Mesh_Asteroid_Cratered.asset";
            string checkNormal = RealisticAsteroidTextureGenerator.PATH_NORMAL;

            if ((!File.Exists(checkMeshObj) && !File.Exists(checkMeshAsset)) || !File.Exists(checkNormal))
            {
                EditorApplication.delayCall += () =>
                {
                    ExecuteCompleteAsteroidUpgrade();
                };
            }
        }

        [MenuItem("Space Game/Upgrade Asteroids/2. Rigenera solo Texture PBR")]
        public static void MenuGenerateTextures()
        {
            RealisticAsteroidTextureGenerator.GenerateAsteroidTextures();
        }

        [MenuItem("Space Game/Upgrade Asteroids/3. Rigenera solo Mesh 3D Morfologiche")]
        public static void MenuGenerateMeshes()
        {
            GenerateAndSaveMorphologicalMeshes();
        }

        private static Mesh LoadMeshFallback(string baseName)
        {
            Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>($"{DIR_RESOURCES_MESHES}/Mesh_{baseName}.asset");
            if (m == null)
            {
                m = AssetDatabase.LoadAssetAtPath<Mesh>($"{DIR_RESOURCES_MESHES}/{baseName}.obj");
            }
            return m;
        }

        [MenuItem("Space Game/Upgrade Asteroids/4. Riconfigura solo Materiali & Prefab")]
        public static void MenuConfigureMaterialsAndPrefab()
        {
            Mesh[] meshes = new Mesh[]
            {
                LoadMeshFallback("Asteroid_Oblong"),
                LoadMeshFallback("Asteroid_Cratered"),
                LoadMeshFallback("Asteroid_Fragmented"),
                LoadMeshFallback("Asteroid_DiamondTop"),
                LoadMeshFallback("Asteroid_ContactBinary")
            };
            Material mat = SetupRealisticMaterials();
            UpdateAsteroidPrefab(meshes, mat);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static Mesh[] GenerateAndSaveMorphologicalMeshes()
        {
            if (!Directory.Exists(DIR_RESOURCES_MESHES))
            {
                Directory.CreateDirectory(DIR_RESOURCES_MESHES);
            }

            AsteroidMorphology[] morphologies = new AsteroidMorphology[]
            {
                AsteroidMorphology.RoundChunky,
                AsteroidMorphology.RoundCratered,
                AsteroidMorphology.RoundFaceted,
                AsteroidMorphology.RoundDiamond,
                AsteroidMorphology.RoundLumpy
            };

            Mesh[] results = new Mesh[morphologies.Length];

            for (int i = 0; i < morphologies.Length; i++)
            {
                AsteroidMorphology morph = morphologies[i];
                string assetPath = $"{DIR_RESOURCES_MESHES}/Mesh_Asteroid_{morph}.asset";

                // Risoluzione 18 segmenti = ~1600 vertici / 3200 triangoli (perfetta per mobile a 60 FPS)
                Mesh newMesh = RealisticAsteroidMeshGenerator.GenerateAsteroidMesh(morph, 100 + i * 73, resolution: 18, baseRadius: 1.25f);
                newMesh.name = $"Mesh_Asteroid_{morph}";

                Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if (existingMesh != null)
                {
                    EditorUtility.CopySerialized(newMesh, existingMesh);
                    AssetDatabase.SaveAssets();
                    results[i] = existingMesh;
                }
                else
                {
                    AssetDatabase.CreateAsset(newMesh, assetPath);
                    results[i] = newMesh;
                }

                Debug.Log($"[AsteroidVisualUpgradeTool] Salvata mesh realistica: {assetPath} ({results[i].triangles.Length / 3} triangoli)");
            }

            return results;
        }

        public static Material SetupRealisticMaterials()
        {
            Shader shader = Shader.Find("Aetheris/RealisticAsteroid");
            if (shader == null)
            {
                Debug.LogError("[AsteroidVisualUpgradeTool] Impossibile trovare shader 'Aetheris/RealisticAsteroid'!");
                return null;
            }

            Texture2D albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(RealisticAsteroidTextureGenerator.PATH_ALBEDO);
            Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(RealisticAsteroidTextureGenerator.PATH_NORMAL);
            Texture2D occTex    = AssetDatabase.LoadAssetAtPath<Texture2D>(RealisticAsteroidTextureGenerator.PATH_OCCLUSION);

            // 1. Materiale Principale Mat_RealisticAsteroid.mat
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(PATH_REALISTIC_MAT);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, PATH_REALISTIC_MAT);
            }
            else
            {
                mat.shader = shader;
            }

            ConfigureMaterialProperties(mat, albedoTex, normalTex, occTex);
            EditorUtility.SetDirty(mat);

            // 2. Aggiorna URP_Asteroid.mat per retrocompatibilità
            Material legacyMat = AssetDatabase.LoadAssetAtPath<Material>(PATH_URP_ASTEROID_MAT);
            if (legacyMat != null)
            {
                legacyMat.shader = shader;
                ConfigureMaterialProperties(legacyMat, albedoTex, normalTex, occTex);
                EditorUtility.SetDirty(legacyMat);
            }

            return mat;
        }

        private static void ConfigureMaterialProperties(Material mat, Texture2D albedo, Texture2D normal, Texture2D occ)
        {
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            if (normal != null) mat.SetTexture("_BumpMap", normal);
            if (occ != null)    mat.SetTexture("_OcclusionMap", occ);

            mat.SetColor("_BaseColor", new Color(0.58f, 0.57f, 0.55f, 1.0f));
            mat.SetFloat("_BumpScale", 0.75f);
            mat.SetFloat("_OcclusionStrength", 0.85f);

            // Illuminazione spaziale ad alto contrasto chiaroscuro e diffusione regolite
            mat.SetFloat("_SunIntensity", 1.8f);
            mat.SetFloat("_NightAmbient", 0.12f);       // Luce starlight/earthshine che preserva la leggibilita' della silhouette
            mat.SetFloat("_RegolithScatter", 0.6f);      // Dispersione Lommel-Seeliger per polvere minerale opaca
            mat.SetVector("_SunDirection", new Vector4(-0.45f, 0.65f, -0.6f, 0f));

            // Modalita' oro
            mat.SetColor("_GoldColor", new Color(1.0f, 0.78f, 0.18f, 1.0f));
            mat.SetFloat("_GoldGlow", 2.5f);
        }

        public static void UpdateAsteroidPrefab(Mesh[] meshes, Material material)
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PATH_PREFAB);
            if (prefabRoot == null)
            {
                Debug.LogError($"[AsteroidVisualUpgradeTool] Impossibile aprire prefab in {PATH_PREFAB}");
                return;
            }

            // 1. Configura il GameObject figlio "Asteroid"
            Transform meshChild = prefabRoot.transform.Find("Asteroid");
            if (meshChild == null && prefabRoot.transform.childCount > 0)
            {
                meshChild = prefabRoot.transform.GetChild(0);
            }

            if (meshChild != null)
            {
                MeshFilter mf = meshChild.GetComponent<MeshFilter>();
                if (mf == null) mf = meshChild.gameObject.AddComponent<MeshFilter>();
                
                // Assegna la mesh Cratered come predefinita
                if (meshes != null && meshes.Length > 1 && meshes[1] != null)
                {
                    mf.sharedMesh = meshes[1];
                }
                else if (meshes != null && meshes.Length > 0)
                {
                    mf.sharedMesh = meshes[0];
                }

                // Scala calibrata per dimensione contenuta ma nitidamente visibile a schermo
                meshChild.localScale = Vector3.one * 0.08f;
                meshChild.localPosition = Vector3.zero;

                MeshRenderer mr = meshChild.GetComponent<MeshRenderer>();
                if (mr == null) mr = meshChild.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = true;

                // 2. Aggiunge e configura il componente RealisticAsteroidVisuals sulla radice
                RealisticAsteroidVisuals visuals = prefabRoot.GetComponent<RealisticAsteroidVisuals>();
                if (visuals == null) visuals = prefabRoot.AddComponent<RealisticAsteroidVisuals>();

                visuals.sizeMultiplier = 0.08f;
                visuals.InitializeComponents();
                visuals.SetMeshVariations(meshes);
            }

            // 3. Regola il collider sulla radice per allinearsi perfettamente alle nuove dimensioni
            SphereCollider collider = prefabRoot.GetComponent<SphereCollider>();
            if (collider != null)
            {
                collider.radius = 0.25f;
                collider.center = Vector3.zero;
            }

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PATH_PREFAB);
            PrefabUtility.UnloadPrefabContents(prefabRoot);

            Debug.Log($"[AsteroidVisualUpgradeTool] Prefab {PATH_PREFAB} aggiornato con successo con scala calibrata (0.025 = 1/10) e materiale opaco!");
        }
    }
}
