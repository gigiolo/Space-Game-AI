// --- File: _Scripts/Editor/OrbitalSphereScaleProfileSetup.cs ---
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class OrbitalSphereScaleProfileSetup
{
    public const string AssetPath = "Assets/Resources/OrbitalSphereScaleProfile.asset";

    static OrbitalSphereScaleProfileSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (AssetDatabase.LoadAssetAtPath<OrbitalSphereScaleProfile>(AssetPath) == null)
            {
                EnsureProfileAsset();
            }
        };
    }

    [MenuItem("Space Game/Setup Orbital Sphere Scale Profile")]
    public static OrbitalSphereScaleProfile EnsureProfileAsset()
    {
        OrbitalSphereScaleProfile existing = AssetDatabase.LoadAssetAtPath<OrbitalSphereScaleProfile>(AssetPath);
        if (existing != null)
        {
            Selection.activeObject = existing;
            return existing;
        }

        string dir = Path.GetDirectoryName(AssetPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }

        OrbitalSphereScaleProfile asset = ScriptableObject.CreateInstance<OrbitalSphereScaleProfile>();
        AssetDatabase.CreateAsset(asset, AssetPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = asset;
        Debug.Log($"[OrbitalSphereScaleProfileSetup] Creato profilo standard in '{AssetPath}'.");
        return asset;
    }

    public static void BatchCreateProfileAsset()
    {
        EnsureProfileAsset();
    }
}
#endif
