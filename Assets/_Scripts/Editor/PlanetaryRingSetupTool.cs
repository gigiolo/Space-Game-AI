using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tool di automazione per generare la mesh anulare, i materiali URP fisici
/// e i Prefab degli Anelli Planetari di Asteroidi (Saturno, Urano, Asteroidi Rocciosi).
/// </summary>
public static class PlanetaryRingSetupTool
{
    private const string MESH_DIR = "Assets/Materials_Shader/Space_Structures_Materials_Shaders";
    private const string PREFAB_DIR = "Assets/Prefabs_UI/Space_Structures_Prefabs";
    private const string RES_DIR = "Assets/Resources";

    public const string MESH_PATH = MESH_DIR + "/PlanetaryRing_Mesh.asset";
    public const string MESH_SATURN_PATH = MESH_DIR + "/PlanetaryRing_Mesh_Saturn.asset";
    public const string MESH_URANUS_PATH = MESH_DIR + "/PlanetaryRing_Mesh_Uranus.asset";

    public const string SHADER_PATH = "Assets/Materials_Shader/Shader_PlanetaryRing.shader";

    public const string MAT_ASTEROIDS_PATH = "Assets/Materials_Shader/Mat_PlanetaryRing_Asteroids.mat";
    public const string MAT_SATURN_PATH = "Assets/Materials_Shader/Mat_PlanetaryRing_Saturn.mat";
    public const string MAT_URANUS_PATH = "Assets/Materials_Shader/Mat_PlanetaryRing_Uranus.mat";
    public const string MAT_ROCKY_PATH = "Assets/Materials_Shader/Mat_PlanetaryRing_Rocky.mat";

    public const string PREFAB_ASTEROIDS_PATH = PREFAB_DIR + "/PlanetaryRing_Asteroids.prefab";
    public const string PREFAB_SATURN_PATH = PREFAB_DIR + "/PlanetaryRing_Saturn.prefab";
    public const string PREFAB_URANUS_PATH = PREFAB_DIR + "/PlanetaryRing_Uranus.prefab";
    public const string PREFAB_RES_PATH = RES_DIR + "/PlanetaryRing_Asteroids.prefab";

    public const string ASTEROID_FBX_PATH = "Assets/Resources/Planets of the Solar System 3D/Geometry/Asteroids.fbx";
    public const string ASTEROID_MAT_PATH = "Assets/Resources/Planets of the Solar System 3D/Materials/URP_Asteroid.mat";

    [InitializeOnLoadMethod]
    private static void AutoSetupRingAssets()
    {
        EditorApplication.delayCall += () =>
        {
            BuildAllRingAssets(false);
        };
    }

    [MenuItem("Space Game/Setup/Genera Prefab Anelli Asteroidi (Saturno & Urano)")]
    public static void BuildAllRingAssetsMenuItem()
    {
        BuildAllRingAssets(true);
    }

    [MenuItem("Space Game/Setup/Istantanea Anelli Asteroidi nella Scena Attiva")]
    public static void SpawnRingInActiveScene()
    {
        BuildAllRingAssets(false);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_ASTEROIDS_PATH);
        if (prefab != null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "PlanetaryRing_Instance";
            instance.transform.position = Vector3.zero;
            Selection.activeGameObject = instance;
            Undo.RegisterCreatedObjectUndo(instance, "Spawn Planetary Ring");
            Debug.Log("<color=#00FFAA>[PlanetaryRing]</color> Prefab istanziato con successo nella scena attiva!");
        }
    }

    public static void BuildAllRingAssets(bool verbose = false)
    {
        EnsureDirectories();

        // 1. Carica Shader
        Shader ringShader = AssetDatabase.LoadAssetAtPath<Shader>(SHADER_PATH);
        if (ringShader == null)
        {
            ringShader = Shader.Find("SpaceGame/PlanetaryRing");
        }

        if (ringShader == null)
        {
            Debug.LogError("[PlanetaryRingSetupTool] Impossibile trovare lo shader 'SpaceGame/PlanetaryRing'!");
            return;
        }

        // 2. Crea/Verifica Mesh Anulari Condivise per i vari Preset
        Mesh ringMesh = CreateOrUpdateRingMesh(MESH_PATH, 1.40f, 2.50f, 96);
        Mesh ringMeshSaturn = CreateOrUpdateRingMesh(MESH_SATURN_PATH, 1.35f, 2.45f, 96);
        Mesh ringMeshUranus = CreateOrUpdateRingMesh(MESH_URANUS_PATH, 1.55f, 1.95f, 96);

        // 3. Crea/Verifica Materiali
        Material matSaturn = CreateOrUpdateMaterial(MAT_SATURN_PATH, ringShader, PlanetaryRingPreset.Saturn_GoldenRing);
        Material matUranus = CreateOrUpdateMaterial(MAT_URANUS_PATH, ringShader, PlanetaryRingPreset.Uranus_IcyRing);
        Material matAsteroids = CreateOrUpdateMaterial(MAT_ASTEROIDS_PATH, ringShader, PlanetaryRingPreset.Saturn_GoldenRing);
        Material matRocky = CreateOrUpdateMaterial(MAT_ROCKY_PATH, ringShader, PlanetaryRingPreset.RockyAsteroid_Belt);

        // 4. Carica sub-mesh di asteroidi e materiale per il ParticleSystem
        Mesh[] asteroidMeshes = LoadAsteroidMeshes();
        Material asteroidMat = AssetDatabase.LoadAssetAtPath<Material>(ASTEROID_MAT_PATH);

        // Salva mesh e materiali prima di costruire/copiare i prefab, garantendo nomi main-object allineati ai file
        AssetDatabase.SaveAssets();

        // 5. Costruisci i Prefab con le rispettive geometrie calibrate
        CreateRingPrefab(PREFAB_ASTEROIDS_PATH, ringMesh, matAsteroids, asteroidMeshes, asteroidMat, PlanetaryRingPreset.Saturn_GoldenRing);
        CreateRingPrefab(PREFAB_SATURN_PATH, ringMeshSaturn, matSaturn, asteroidMeshes, asteroidMat, PlanetaryRingPreset.Saturn_GoldenRing);
        CreateRingPrefab(PREFAB_URANUS_PATH, ringMeshUranus, matUranus, asteroidMeshes, asteroidMat, PlanetaryRingPreset.Uranus_IcyRing);

        AssetDatabase.SaveAssets();

        // Copia il prefab principale anche in Resources per caricamento dinamico
        if (File.Exists(PREFAB_ASTEROIDS_PATH))
        {
            if (File.Exists(PREFAB_RES_PATH))
            {
                AssetDatabase.DeleteAsset(PREFAB_RES_PATH);
            }
            AssetDatabase.CopyAsset(PREFAB_ASTEROIDS_PATH, PREFAB_RES_PATH);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (verbose)
        {
            Debug.Log("<color=#00FFAA>[PlanetaryRingSetupTool]</color> Generazione completata con successo!");
            Debug.Log("-> Prefab Principale: " + PREFAB_ASTEROIDS_PATH);
            Debug.Log("-> Prefab Saturno: " + PREFAB_SATURN_PATH);
            Debug.Log("-> Prefab Urano: " + PREFAB_URANUS_PATH);
            Debug.Log("-> Prefab Resources: " + PREFAB_RES_PATH);
        }
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists(MESH_DIR)) Directory.CreateDirectory(MESH_DIR);
        if (!Directory.Exists(PREFAB_DIR)) Directory.CreateDirectory(PREFAB_DIR);
        if (!Directory.Exists(RES_DIR)) Directory.CreateDirectory(RES_DIR);
    }

    public static Mesh CreateOrUpdateRingMesh(string path, float innerRadius, float outerRadius, int segments)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = (mesh == null);
        string expectedName = Path.GetFileNameWithoutExtension(path);

        if (isNew)
        {
            mesh = new Mesh();
        }
        else
        {
            mesh.Clear();
        }
        mesh.name = expectedName;

        int vertCount = (segments + 1) * 2;
        int triCount = segments * 6;

        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector4[] tangents = new Vector4[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] triangles = new int[triCount];

        float angleStep = (2f * Mathf.PI) / segments;
        int vertIndex = 0;
        int triIndex = 0;

        for (int i = 0; i <= segments; i++)
        {
            float angle = i * angleStep;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            float uAngle = (float)i / segments;

            // Vertice interno (UV.x = 0, UV.y = uAngle)
            vertices[vertIndex] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
            normals[vertIndex] = Vector3.up;
            tangents[vertIndex] = new Vector4(-sin, 0f, cos, 1f);
            uvs[vertIndex] = new Vector2(0f, uAngle);

            // Vertice esterno (UV.x = 1, UV.y = uAngle)
            vertices[vertIndex + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);
            normals[vertIndex + 1] = Vector3.up;
            tangents[vertIndex + 1] = new Vector4(-sin, 0f, cos, 1f);
            uvs[vertIndex + 1] = new Vector2(1f, uAngle);

            if (i < segments)
            {
                int currentInner = vertIndex;
                int currentOuter = vertIndex + 1;
                int nextInner = vertIndex + 2;
                int nextOuter = vertIndex + 3;

                // Primo triangolo
                triangles[triIndex++] = currentInner;
                triangles[triIndex++] = nextInner;
                triangles[triIndex++] = currentOuter;

                // Secondo triangolo
                triangles[triIndex++] = currentOuter;
                triangles[triIndex++] = nextInner;
                triangles[triIndex++] = nextOuter;
            }

            vertIndex += 2;
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        if (isNew)
        {
            AssetDatabase.CreateAsset(mesh, path);
        }
        else
        {
            EditorUtility.SetDirty(mesh);
        }

        return mesh;
    }

    private static Material CreateOrUpdateMaterial(string path, Shader shader, PlanetaryRingPreset preset)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = (mat == null);
        string expectedName = Path.GetFileNameWithoutExtension(path);

        if (isNew)
        {
            mat = new Material(shader);
        }
        else
        {
            mat.shader = shader;
        }
        mat.name = expectedName;

        // Configurazione valori base in base al preset
        switch (preset)
        {
            case PlanetaryRingPreset.Saturn_GoldenRing:
                mat.SetColor("_BaseColor", new Color(0.92f, 0.86f, 0.74f, 0.95f));
                mat.SetColor("_InnerColor", new Color(0.72f, 0.65f, 0.55f, 0.60f));
                mat.SetColor("_OuterColor", new Color(0.85f, 0.80f, 0.70f, 0.82f));
                mat.SetColor("_ShadowColor", new Color(0.015f, 0.015f, 0.025f, 1.0f));
                mat.SetColor("_ForwardScatterTint", new Color(1.0f, 0.95f, 0.85f, 1.0f));
                mat.SetFloat("_InnerRadius", 1.35f);
                mat.SetFloat("_OuterRadius", 2.45f);
                mat.SetFloat("_EdgeFeather", 0.035f);
                mat.SetFloat("_RingDensity", 1.0f);
                mat.SetFloat("_UseProceduralBands", 1.0f);
                mat.SetFloat("_BandFrequency", 34.0f);
                mat.SetFloat("_BandContrast", 0.65f);
                mat.SetFloat("_CassiniPosition", 0.68f);
                mat.SetFloat("_CassiniWidth", 0.038f);
                mat.SetFloat("_CassiniDepth", 0.03f);
                mat.SetFloat("_EnckePosition", 0.865f);
                mat.SetFloat("_EnckeWidth", 0.012f);
                mat.SetFloat("_ForwardScatterStrength", 1.35f);
                mat.SetFloat("_ForwardScatterExponent", 4.5f);
                break;

            case PlanetaryRingPreset.Uranus_IcyRing:
                mat.SetColor("_BaseColor", new Color(0.65f, 0.82f, 0.92f, 0.75f));
                mat.SetColor("_InnerColor", new Color(0.50f, 0.70f, 0.85f, 0.50f));
                mat.SetColor("_OuterColor", new Color(0.68f, 0.85f, 0.95f, 0.70f));
                mat.SetColor("_ShadowColor", new Color(0.01f, 0.015f, 0.03f, 1.0f));
                mat.SetColor("_ForwardScatterTint", new Color(0.80f, 0.92f, 1.0f, 1.0f));
                mat.SetFloat("_InnerRadius", 1.55f);
                mat.SetFloat("_OuterRadius", 1.95f);
                mat.SetFloat("_EdgeFeather", 0.025f);
                mat.SetFloat("_RingDensity", 0.85f);
                mat.SetFloat("_UseProceduralBands", 1.0f);
                mat.SetFloat("_BandFrequency", 52.0f);
                mat.SetFloat("_BandContrast", 0.85f);
                mat.SetFloat("_CassiniPosition", 0.72f);
                mat.SetFloat("_CassiniWidth", 0.025f);
                mat.SetFloat("_CassiniDepth", 0.02f);
                mat.SetFloat("_EnckePosition", 0.88f);
                mat.SetFloat("_EnckeWidth", 0.008f);
                mat.SetFloat("_ForwardScatterStrength", 1.70f);
                mat.SetFloat("_ForwardScatterExponent", 5.0f);
                break;

            case PlanetaryRingPreset.RockyAsteroid_Belt:
                mat.SetColor("_BaseColor", new Color(0.62f, 0.56f, 0.50f, 0.88f));
                mat.SetColor("_InnerColor", new Color(0.48f, 0.42f, 0.38f, 0.55f));
                mat.SetColor("_OuterColor", new Color(0.58f, 0.52f, 0.46f, 0.75f));
                mat.SetColor("_ShadowColor", new Color(0.01f, 0.01f, 0.015f, 1.0f));
                mat.SetColor("_ForwardScatterTint", new Color(0.90f, 0.85f, 0.78f, 1.0f));
                mat.SetFloat("_InnerRadius", 1.60f);
                mat.SetFloat("_OuterRadius", 2.80f);
                mat.SetFloat("_EdgeFeather", 0.045f);
                mat.SetFloat("_RingDensity", 0.90f);
                mat.SetFloat("_UseProceduralBands", 1.0f);
                mat.SetFloat("_BandFrequency", 24.0f);
                mat.SetFloat("_BandContrast", 0.50f);
                mat.SetFloat("_CassiniPosition", 0.60f);
                mat.SetFloat("_CassiniWidth", 0.050f);
                mat.SetFloat("_CassiniDepth", 0.08f);
                mat.SetFloat("_ForwardScatterStrength", 0.85f);
                mat.SetFloat("_ForwardScatterExponent", 3.5f);
                break;
        }

        mat.SetVector("_SunDirection", Vector4.zero);
        mat.SetVector("_StarPosition", Vector4.zero);
        mat.renderQueue = 3030;

        if (isNew)
        {
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            EditorUtility.SetDirty(mat);
        }

        return mat;
    }

    private static Mesh[] LoadAsteroidMeshes()
    {
        List<Mesh> meshes = new List<Mesh>();
        var allAssets = AssetDatabase.LoadAllAssetsAtPath(ASTEROID_FBX_PATH);
        if (allAssets != null)
        {
            foreach (var a in allAssets)
            {
                if (a is Mesh m && !m.name.StartsWith("__preview__"))
                {
                    meshes.Add(m);
                }
            }
        }
        return meshes.ToArray();
    }

    private static void CreateRingPrefab(string prefabPath, Mesh ringMesh, Material ringMat, Mesh[] asteroidMeshes, Material asteroidMat, PlanetaryRingPreset preset)
    {
        // Crea Root GameObject
        string rootName = Path.GetFileNameWithoutExtension(prefabPath);
        GameObject root = new GameObject(rootName);

        // 1. Child: RingDisk (Macro Ring) creato PRIMA del controller per evitare componenti duplicati sul root
        GameObject diskObj = new GameObject("RingDisk");
        diskObj.transform.SetParent(root.transform, false);

        var mf = diskObj.AddComponent<MeshFilter>();
        mf.sharedMesh = ringMesh;

        var mr = diskObj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ringMat;
        mr.sortingOrder = 30;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // 2. Child: AsteroidParticles (Micro Asteroid 3D Layer)
        GameObject pObj = new GameObject("AsteroidParticles");
        pObj.transform.SetParent(root.transform, false);

        var ps = pObj.AddComponent<ParticleSystem>();
        var psr = pObj.GetComponent<ParticleSystemRenderer>();

        // Configurazione ParticleSystemRenderer
        psr.sortingOrder = 30;
        if (asteroidMeshes != null && asteroidMeshes.Length > 0 && asteroidMat != null)
        {
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.sharedMaterial = asteroidMat;
            psr.SetMeshes(asteroidMeshes);
            psr.enableGPUInstancing = true;
        }
        else if (asteroidMat != null)
        {
            psr.sharedMaterial = asteroidMat;
        }

        // 3. Controller Component sul root: aggancia immediatamente RingDisk ed AsteroidParticles
        var controller = root.AddComponent<PlanetaryRingController>();
        controller.RingSortingOrder = 30;
        controller.EnsureComponents();
        controller.ApplyPreset(preset);
        mf.sharedMesh = ringMesh; // Preserva il riferimento al file asset su disco nel Prefab
        mr.sharedMaterial = ringMat; // Preserva il materiale dell'anello su RingDisk

        // Salva Prefab
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);

        // Pulizia GameObject temporaneo
        GameObject.DestroyImmediate(root);
    }
}
