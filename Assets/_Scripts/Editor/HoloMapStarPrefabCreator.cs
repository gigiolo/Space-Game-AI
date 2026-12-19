#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class HoloMapStarPrefabCreator
{
    private const string FlareShaderName = "Aetheris/HoloMapStarFlare";
    private const string FlareMaterialPath = "Assets/Materials_Shader/Mat_HoloMapStarFlare.mat";
    private const string CoreMaterialPath = "Assets/Materials_Shader/Mat_HoloMapStarCore.mat";
    private const string PrefabPath = "Assets/Resources/HoloMapStar.prefab";

    [MenuItem("Tools/Space Inc/Create HoloMap Star Prefab")]
    public static void CreatePrefabMenu()
    {
        CreateOrUpdatePrefab();
    }

    public static void CreatePrefabBatch()
    {
        CreateOrUpdatePrefab();
        Debug.Log("[HoloMapStarPrefabCreator] HoloMapStar.prefab creato/aggiornato con successo.");
    }

    public static void CreateOrUpdatePrefab()
    {
        Shader flareShader = Shader.Find(FlareShaderName);
        if (flareShader == null)
        {
            flareShader = Shader.Find("Aetheris/HologramAdditive");
        }
        if (flareShader == null)
        {
            Debug.LogError("[HoloMapStarPrefabCreator] Impossibile trovare shader Aetheris/HoloMapStarFlare.");
            return;
        }

        Material flareMat = AssetDatabase.LoadAssetAtPath<Material>(FlareMaterialPath);
        if (flareMat == null)
        {
            flareMat = new Material(flareShader);
            AssetDatabase.CreateAsset(flareMat, FlareMaterialPath);
        }
        else if (flareMat.shader != flareShader)
        {
            flareMat.shader = flareShader;
        }
        EditorUtility.SetDirty(flareMat);

        Shader coreShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (coreShader == null) coreShader = Shader.Find("Sprites/Default");
        Material coreMat = AssetDatabase.LoadAssetAtPath<Material>(CoreMaterialPath);
        if (coreMat == null)
        {
            coreMat = new Material(coreShader);
            coreMat.color = Color.white;
            if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", Color.white);
            AssetDatabase.CreateAsset(coreMat, CoreMaterialPath);
        }
        else
        {
            if (coreShader != null) coreMat.shader = coreShader;
            coreMat.color = Color.white;
            if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", Color.white);
        }
        EditorUtility.SetDirty(coreMat);

        GameObject root = new GameObject("HoloMapStar");
        try
        {
            HoloMapStarVisual starVisual = root.AddComponent<HoloMapStarVisual>();
            starVisual.colorMode = HoloMapStarVisual.SpectralColorMode.TemperatureSlider;
            starVisual.spectralTemperature = 0.25f;
            starVisual.glowIntensity = 2.1f;
            starVisual.coreRadius = 0.085f;
            starVisual.haloFalloff = 4.6f;
            starVisual.haloStrength = 0.55f;
            starVisual.crossThickness = 44.0f;
            starVisual.crossLengthFalloff = 3.2f;
            starVisual.crossStrength = 1.35f;
            starVisual.coreSphereDiameter = 0.18f;
            starVisual.flareQuadScale = 2.0f;

            // 1. Sfera centrale luminosa 3D
            GameObject coreGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coreGo.name = "StarCore_Sphere";
            Object.DestroyImmediate(coreGo.GetComponent<Collider>());
            coreGo.transform.SetParent(root.transform, false);
            coreGo.transform.localPosition = Vector3.zero;
            coreGo.transform.localScale = Vector3.one * starVisual.coreSphereDiameter;
            MeshRenderer coreMr = coreGo.GetComponent<MeshRenderer>();
            coreMr.shadowCastingMode = ShadowCastingMode.Off;
            coreMr.receiveShadows = false;
            coreMr.sharedMaterial = coreMat;

            // 2. Quad billboard con alone + croce a 4 punte
            GameObject flareGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flareGo.name = "StarFlare_Billboard";
            Object.DestroyImmediate(flareGo.GetComponent<Collider>());
            flareGo.transform.SetParent(root.transform, false);
            flareGo.transform.localPosition = Vector3.zero;
            flareGo.transform.localScale = Vector3.one * starVisual.flareQuadScale;
            MeshRenderer flareMr = flareGo.GetComponent<MeshRenderer>();
            flareMr.shadowCastingMode = ShadowCastingMode.Off;
            flareMr.receiveShadows = false;
            flareMr.sharedMaterial = flareMat;

            // Collega riferimenti serializzati
            SerializedObject so = new SerializedObject(starVisual);
            so.FindProperty("coreSphereRenderer").objectReferenceValue = coreMr;
            so.FindProperty("flareQuadRenderer").objectReferenceValue = flareMr;
            so.FindProperty("flareBillboardTransform").objectReferenceValue = flareGo.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
#endif
