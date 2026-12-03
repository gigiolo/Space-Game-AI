using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tool editoriale per configurare, ottimizzare e sincronizzare la SkySphere per dispositivi Mobile.
/// 1. Sostituisce lo shader Lit pesante con lo shader dedicato SpaceGame/SkySphereMobile (Unlit, Anti-Banding, TBDR Culling).
/// 2. Genera una Icosphere geodetica invertita (senza distorsione polare) da assegnare a MeshFilter.
/// 3. Imposta la Render Queue corretta (Geometry+500 / 2500) per eliminare l'overdraw.
/// </summary>
public static class SkySphereOptimizationTool
{
    private const string PREFAB_PATH = "Assets/Prefabs_UI/Not_Core_System Prefab/SkySphere.prefab";
    private const string MAT_PATH = "Assets/Materials_Shader/Mat_SkySphere.mat";
    private const string SHADER_PATH = "Assets/Materials_Shader/Shader_SkySphereMobile.shader";
    private const string ICOSPHERE_ASSET_PATH = "Assets/Prefabs_UI/Not_Core_System Prefab/InvertedSkyIcosphere.asset";

    [MenuItem("Tools/Space Game/Optimize SkySphere for Mobile (Full Setup)")]
    public static void OptimizeSkySphereFullSetup()
    {
        EnsureShaderAndMaterialValid();
        Mesh icosphereMesh = GetOrCreateInvertedIcosphere();
        ConfigurePrefab(icosphereMesh);
        ConfigureActiveSceneInstances(icosphereMesh);
        Debug.Log("<color=green>[SkySphereOptimizationTool]</color> SkySphere ottimizzata con successo per Mobile!");
    }

    [MenuItem("Tools/Space Game/Generate Inverted Icosphere Mesh Asset")]
    public static void GenerateIcosphereAssetMenu()
    {
        Mesh mesh = GetOrCreateInvertedIcosphere(forceRegenerate: true);
        Debug.Log($"<color=cyan>[SkySphereOptimizationTool]</color> Icosphere generata e salvata in: {AssetDatabase.GetAssetPath(mesh)} ({mesh.vertexCount} vertici, {mesh.triangles.Length / 3} triangoli)");
    }

    public static Material EnsureShaderAndMaterialValid()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MAT_PATH);
        Shader mobileShader = Shader.Find("SpaceGame/SkySphereMobile");
        if (mobileShader == null)
        {
            mobileShader = AssetDatabase.LoadAssetAtPath<Shader>(SHADER_PATH);
        }

        if (mat != null && mobileShader != null)
        {
            if (mat.shader != mobileShader)
            {
                mat.shader = mobileShader;
                EditorUtility.SetDirty(mat);
            }
            mat.renderQueue = 2500; // Geometry+500
        }
        return mat;
    }

    public static Mesh GetOrCreateInvertedIcosphere(bool forceRegenerate = false)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(ICOSPHERE_ASSET_PATH);
        if (existing != null && !forceRegenerate)
        {
            return existing;
        }

        // Genera una Icosphere con suddivisione 3 (1280 triangoli, densità ideale per sfondo mobile)
        Mesh baseMesh = ProceduralSphereBuilder.CreateIcosphere(subdivisions: 3, radius: 0.5f, meshName: "InvertedSkyIcosphere");

        // Inversione per visione a 360° dall'interno:
        // 1. Inverte l'ordine dei triangoli (winding order)
        int[] tris = baseMesh.triangles;
        for (int i = 0; i < tris.Length; i += 3)
        {
            int temp = tris[i];
            tris[i] = tris[i + 2];
            tris[i + 2] = temp;
        }

        // 2. Inverte le normali
        Vector3[] normals = baseMesh.normals;
        for (int i = 0; i < normals.Length; i++)
        {
            normals[i] = -normals[i];
        }

        // 3. Specchia l'asse U per preservare l'orientamento orizzontale reale visto dall'interno
        Vector2[] uvs = baseMesh.uv;
        for (int i = 0; i < uvs.Length; i++)
        {
            uvs[i] = new Vector2(1.0f - uvs[i].x, uvs[i].y);
        }

        Mesh invertedMesh = new Mesh();
        invertedMesh.name = "InvertedSkyIcosphere_Subdiv3";
        invertedMesh.vertices = baseMesh.vertices;
        invertedMesh.triangles = tris;
        invertedMesh.normals = normals;
        invertedMesh.uv = uvs;
        invertedMesh.RecalculateBounds();

        if (existing != null)
        {
            AssetDatabase.DeleteAsset(ICOSPHERE_ASSET_PATH);
        }
        AssetDatabase.CreateAsset(invertedMesh, ICOSPHERE_ASSET_PATH);
        AssetDatabase.SaveAssets();

        return invertedMesh;
    }

    public static void ConfigurePrefab(Mesh mesh)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
        if (prefab == null) return;

        MeshFilter mf = prefab.GetComponent<MeshFilter>();
        MeshRenderer mr = prefab.GetComponent<MeshRenderer>();
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MAT_PATH);

        bool modified = false;

        if (mf != null && mesh != null && mf.sharedMesh != mesh)
        {
            mf.sharedMesh = mesh;
            modified = true;
        }

        if (mr != null && mat != null)
        {
            if (mr.sharedMaterial != mat)
            {
                mr.sharedMaterial = mat;
                modified = true;
            }
        }

        if (modified)
        {
            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("<color=green>[SkySphereOptimizationTool]</color> Prefab SkySphere aggiornato con la nuova Icosphere e Materiale Mobile!");
        }
    }

    public static void ConfigureActiveSceneInstances(Mesh mesh)
    {
        GameObject[] roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MAT_PATH);
        int updated = 0;

        foreach (var root in roots)
        {
            var controllers = root.GetComponentsInChildren<SpaceTransitBackgroundController>(true);
            foreach (var ctrl in controllers)
            {
                MeshFilter mf = ctrl.GetComponent<MeshFilter>();
                MeshRenderer mr = ctrl.GetComponent<MeshRenderer>();

                if (mf != null && mesh != null && mf.sharedMesh != mesh)
                {
                    Undo.RecordObject(mf, "Update SkySphere Mesh");
                    mf.sharedMesh = mesh;
                    updated++;
                }

                if (mr != null && mat != null && mr.sharedMaterial != mat)
                {
                    Undo.RecordObject(mr, "Update SkySphere Material");
                    mr.sharedMaterial = mat;
                    updated++;
                }
            }
        }

        if (updated > 0 && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"<color=cyan>[SkySphereOptimizationTool]</color> {updated} istanze aggiornate nella scena attiva.");
        }
    }
}
