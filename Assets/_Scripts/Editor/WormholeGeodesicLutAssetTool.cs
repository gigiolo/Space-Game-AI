using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tool Editor per generare la LUT geodetica 2D (512x512 RGBAHalf) del modello James–Thorne
/// e garantire i materiali in Assets/Resources/Wormhole (così gli shader sono inclusi nelle build).
/// </summary>
[InitializeOnLoad]
public static class WormholeGeodesicLutAssetTool
{
    public const string RESOURCES_WORMHOLE_DIR = "Assets/Resources/Wormhole";
    public const string LUT_ASSET_PATH = RESOURCES_WORMHOLE_DIR + "/WormholeGeodesicLUT.asset";
    public const string PORTAL_MAT_PATH = RESOURCES_WORMHOLE_DIR + "/Mat_WormholeGeodesicPortal.mat";
    public const string OUTER_LENS_MAT_PATH = RESOURCES_WORMHOLE_DIR + "/Mat_WormholeGeodesicOuterLens.mat";
    public const string SKY_MAT_PATH = RESOURCES_WORMHOLE_DIR + "/Mat_WormholeGeodesicSky.mat";

    static WormholeGeodesicLutAssetTool()
    {
        EditorApplication.delayCall += () =>
        {
            if (!Application.isPlaying)
            {
                EnsureGeodesicAssets(bakeLutIfMissing: true, saveAssets: true);
            }
        };
    }

    [MenuItem("Aetheris/Wormhole/Bake Geodesic LUT (512x512)")]
    public static void BakeDefaultGeodesicLutMenu()
    {
        BakeAndSaveLut(
            512,
            512,
            WormholeGeodesicLutGenerator.DefaultThroatRadiusRatio,
            WormholeGeodesicLutGenerator.DefaultNeckHalfLengthRatio,
            WormholeGeodesicLutGenerator.DefaultTransitionWidthRatio);
        EnsureGeodesicMaterials(saveAssets: true);
        Debug.Log("<color=cyan>[WormholeGeodesicLutAssetTool]</color> LUT 512x512 (RGBAHalf) e materiali salvati in " + RESOURCES_WORMHOLE_DIR);
    }

    public static void EnsureGeodesicAssets(bool bakeLutIfMissing = true, bool saveAssets = true)
    {
        if (!Directory.Exists(RESOURCES_WORMHOLE_DIR))
        {
            Directory.CreateDirectory(RESOURCES_WORMHOLE_DIR);
            AssetDatabase.Refresh();
        }

        bool dirty = EnsureGeodesicMaterials(saveAssets: false);

        Texture2D existingLut = AssetDatabase.LoadAssetAtPath<Texture2D>(LUT_ASSET_PATH);
        if (bakeLutIfMissing && !WormholeGeodesicLutGenerator.IsLutTextureCompatible(existingLut))
        {
            BakeAndSaveLut(
                512,
                512,
                WormholeGeodesicLutGenerator.DefaultThroatRadiusRatio,
                WormholeGeodesicLutGenerator.DefaultNeckHalfLengthRatio,
                WormholeGeodesicLutGenerator.DefaultTransitionWidthRatio,
                saveAssets: false);
            dirty = true;
        }

        if (saveAssets && dirty)
        {
            AssetDatabase.SaveAssets();
        }
    }

    public static bool EnsureGeodesicMaterials(bool saveAssets = true)
    {
        if (!Directory.Exists(RESOURCES_WORMHOLE_DIR))
        {
            Directory.CreateDirectory(RESOURCES_WORMHOLE_DIR);
            AssetDatabase.Refresh();
        }

        bool dirty = false;
        Texture2D lut = AssetDatabase.LoadAssetAtPath<Texture2D>(LUT_ASSET_PATH);

        Shader portalShader = Shader.Find("SpaceGame/WormholeGeodesicPortal");
        if (portalShader != null)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(PORTAL_MAT_PATH);
            if (mat == null)
            {
                mat = new Material(portalShader);
                if (lut != null) mat.SetTexture("_GeodesicLUT", lut);
                AssetDatabase.CreateAsset(mat, PORTAL_MAT_PATH);
                dirty = true;
            }
            else if (mat.shader != portalShader || (lut != null && mat.GetTexture("_GeodesicLUT") != lut))
            {
                mat.shader = portalShader;
                if (lut != null) mat.SetTexture("_GeodesicLUT", lut);
                EditorUtility.SetDirty(mat);
                dirty = true;
            }
        }

        Shader outerLensShader = Shader.Find("SpaceGame/WormholeGeodesicOuterLens");
        if (outerLensShader != null)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(OUTER_LENS_MAT_PATH);
            if (mat == null)
            {
                mat = new Material(outerLensShader);
                if (lut != null) mat.SetTexture("_GeodesicLUT", lut);
                AssetDatabase.CreateAsset(mat, OUTER_LENS_MAT_PATH);
                dirty = true;
            }
            else if (mat.shader != outerLensShader || (lut != null && mat.GetTexture("_GeodesicLUT") != lut))
            {
                mat.shader = outerLensShader;
                if (lut != null) mat.SetTexture("_GeodesicLUT", lut);
                EditorUtility.SetDirty(mat);
                dirty = true;
            }
        }

        Shader skyShader = Shader.Find("SpaceGame/WormholeGeodesicSky");
        if (skyShader != null)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SKY_MAT_PATH);
            if (mat == null)
            {
                mat = new Material(skyShader);
                if (lut != null) mat.SetTexture("_GeodesicLUT", lut);
                AssetDatabase.CreateAsset(mat, SKY_MAT_PATH);
                dirty = true;
            }
            else if (mat.shader != skyShader || (lut != null && mat.GetTexture("_GeodesicLUT") != lut))
            {
                mat.shader = skyShader;
                if (lut != null) mat.SetTexture("_GeodesicLUT", lut);
                EditorUtility.SetDirty(mat);
                dirty = true;
            }
        }

        if (saveAssets && dirty)
        {
            AssetDatabase.SaveAssets();
        }
        return dirty;
    }

    public static Texture2D BakeAndSaveLut(
        int width,
        int height,
        float throatRadiusRatio,
        float neckHalfLengthRatio,
        float transitionWidthRatio,
        bool saveAssets = true)
    {
        if (!Directory.Exists(RESOURCES_WORMHOLE_DIR))
        {
            Directory.CreateDirectory(RESOURCES_WORMHOLE_DIR);
            AssetDatabase.Refresh();
        }

        Texture2D baked = WormholeGeodesicLutGenerator.BakeLutTexture(
            width,
            height,
            throatRadiusRatio,
            neckHalfLengthRatio,
            transitionWidthRatio);

        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(LUT_ASSET_PATH);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(LUT_ASSET_PATH);
        }

        AssetDatabase.CreateAsset(baked, LUT_ASSET_PATH);
        EnsureGeodesicMaterials(saveAssets: false);

        if (saveAssets)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        return baked;
    }
}

public class WormholeGeodesicLutStudioWindow : EditorWindow
{
    private float _throatRadiusRatio = WormholeGeodesicLutGenerator.DefaultThroatRadiusRatio;
    private float _neckHalfLengthRatio = WormholeGeodesicLutGenerator.DefaultNeckHalfLengthRatio;
    private float _transitionWidthRatio = WormholeGeodesicLutGenerator.DefaultTransitionWidthRatio;
    private int _resolution = 512;

    [MenuItem("Aetheris/Wormhole/Geodesic LUT Studio")]
    public static void ShowWindow()
    {
        GetWindow<WormholeGeodesicLutStudioWindow>("Wormhole LUT Studio");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Modello James–Thorne (Interstellar AJP 2015)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Regola i parametri geometrici normalizzati del wormhole e rigenera la LUT geodetica 2D (RGBAHalf).", MessageType.Info);

        _throatRadiusRatio = EditorGUILayout.Slider("Raggio Gola (rho)", _throatRadiusRatio, 0.5f, 2.0f);
        _neckHalfLengthRatio = EditorGUILayout.Slider("Semi-Lunghezza Collo (a / rho)", _neckHalfLengthRatio, 0.0f, 3.5f);
        _transitionWidthRatio = EditorGUILayout.Slider("Ampiezza Transizione (W / rho)", _transitionWidthRatio, 0.1f, 1.5f);
        _resolution = EditorGUILayout.IntPopup("Risoluzione LUT", _resolution, new[] { "256x256", "512x512" }, new[] { 256, 512 });

        EditorGUILayout.Space(10);
        if (GUILayout.Button("Rigenera e Salva WormholeGeodesicLUT.asset", GUILayout.Height(36)))
        {
            WormholeGeodesicLutAssetTool.BakeAndSaveLut(_resolution, _resolution, _throatRadiusRatio, _neckHalfLengthRatio, _transitionWidthRatio);
            Debug.Log($"[WormholeGeodesicLutStudio] LUT {_resolution}x{_resolution} rigenerata (rho={_throatRadiusRatio:F2}, a={_neckHalfLengthRatio:F2}, W={_transitionWidthRatio:F2}).");
        }
    }
}
