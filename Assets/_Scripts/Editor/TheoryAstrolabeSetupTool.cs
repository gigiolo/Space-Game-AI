// --- File: _Scripts/Editor/TheoryAstrolabeSetupTool.cs ---
using UnityEditor;
using UnityEngine;

public static class TheoryAstrolabeSetupTool
{
    private const string PATH_CORE_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_AstrolabeCoreCircuits.mat";
    private const string PATH_RING_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_AstrolabeRing.mat";
    private const string PATH_SHELL_MAT = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Mat_AstrolabeOuterShell.mat";

    [MenuItem("Space Game/Setup Theory Astrolabe (Materials & Scene Object)")]
    public static void SetupTheoryAstrolabe()
    {
        Material coreMat = EnsureMaterial(PATH_CORE_MAT, "Aetheris/AstrolabeCoreCircuits");
        Material ringMat = EnsureMaterial(PATH_RING_MAT, "Aetheris/AstrolabeRing");
        Material shellMat = EnsureMaterial(PATH_SHELL_MAT, "Aetheris/AstrolabeOuterShell");

        if (coreMat == null || ringMat == null || shellMat == null)
        {
            Debug.LogError("[TheoryAstrolabeSetupTool] Assicurati che tutti e 3 gli shader Aetheris/Astrolabe* compilino senza errori.");
            return;
        }

        TheoryAstrolabeController existing = Object.FindFirstObjectByType<TheoryAstrolabeController>(FindObjectsInactive.Include);
        GameObject astrolabeGo;
        if (existing != null)
        {
            astrolabeGo = existing.gameObject;
        }
        else
        {
            astrolabeGo = new GameObject("TheoryAstrolabe");
            astrolabeGo.transform.position = new Vector3(1.6f, 0.25f, 0f);
            existing = astrolabeGo.AddComponent<TheoryAstrolabeController>();
        }

        SerializedObject so = new SerializedObject(existing);
        so.FindProperty("coreMaterialAsset").objectReferenceValue = coreMat;
        so.FindProperty("ringMaterialAsset").objectReferenceValue = ringMat;
        so.FindProperty("outerShellMaterialAsset").objectReferenceValue = shellMat;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(existing);
        Selection.activeGameObject = astrolabeGo;
        Debug.Log("[TheoryAstrolabeSetupTool] Materiali e TheoryAstrolabe configurati con successo!");
    }

    private static Material EnsureMaterial(string assetPath, string shaderName)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"[TheoryAstrolabeSetupTool] Shader '{shaderName}' non trovato!");
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.shader = shader;
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }
}
