// --- File: _Scripts/Editor/IridiumPrefabGenerator.cs ---
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tool editor per generare con un click l'asset Prefab del frammento d'Iridio
/// e il relativo materiale emissivo nella cartella Resources (inclusa nei build mobile).
/// </summary>
public static class IridiumPrefabGenerator
{
    private const string RESOURCES_DIR = "Assets/Resources";
    private const string PREFAB_PATH = "Assets/Resources/IridiumShard_Prefab.prefab";
    private const string MATERIAL_PATH = "Assets/Materials_Shader/Mat_IridiumShard.mat";
    private const string SPARKLE_MAT_PATH = "Assets/Materials_Shader/Mat_IridiumSparkle.mat";

    [MenuItem("Tools/Space Inc/Genera Prefab Frammento Iridio")]
    public static void GenerateShardPrefab()
    {
        // 1. Assicura esistenza cartelle
        if (!Directory.Exists(RESOURCES_DIR))
        {
            Directory.CreateDirectory(RESOURCES_DIR);
        }

        // 2. Crea o carica il materiale con shader luminescente URP
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Standard");

            mat = new Material(shader);
            mat.SetColor("_BaseColor", new Color(1.0f, 0.35f, 1.0f, 1.0f));
            mat.SetColor("_EmissionColor", new Color(2.5f, 0.8f, 3.0f, 1.0f));
            mat.EnableKeyword("_EMISSION");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");

            AssetDatabase.CreateAsset(mat, MATERIAL_PATH);
        }

        Material sparkleMat = AssetDatabase.LoadAssetAtPath<Material>(SPARKLE_MAT_PATH);

        // 3. Istanzia GameObject temporaneo
        GameObject tempGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        tempGO.name = "IridiumShard_Prefab";
        tempGO.transform.localScale = new Vector3(0.009f, 0.009f, 0.009f);

        // Rimuove collider fisico
        Collider col = tempGO.GetComponent<Collider>();
        if (col != null)
        {
            Object.DestroyImmediate(col);
        }

        // Assegna renderer e materiale luminescente
        Renderer rend = tempGO.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = mat;
        }

        // Scia luminosa disabilitata
        TrailRenderer trail = tempGO.AddComponent<TrailRenderer>();
        trail.enabled = false;
        trail.emitting = false;
        trail.time = 0.85f;
        trail.startWidth = 0.035f;
        trail.endWidth = 0.002f;
        trail.widthMultiplier = 1f;
        trail.sharedMaterial = mat;
        trail.autodestruct = false;
        trail.minVertexDistance = 0.002f;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 1f, 1f), 0f),                         // Diamante incandescente
                new GradientColorKey(new Color(0.98f, 0.25f, 1f), 0.35f),                 // Magenta Iridio
                new GradientColorKey(new Color(0.6f, 0.15f, 0.95f), 0.75f),              // Viola cosmico
                new GradientColorKey(new Color(0.2f, 0.8f, 1f), 1f)                      // Ciano stellare
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.4f),
                new GradientAlphaKey(0.4f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        trail.colorGradient = gradient;

        // Configura ParticleSystem per scintille stardust (glitter)
        GameObject emitterGO = new GameObject("SparkleEmitter");
        emitterGO.transform.SetParent(tempGO.transform, false);
        emitterGO.transform.localPosition = Vector3.zero;
        emitterGO.transform.localRotation = Quaternion.identity;
        emitterGO.transform.localScale = Vector3.one;

        ParticleSystem ps = emitterGO.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.04f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
        main.maxParticles = 30;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.rateOverTime = 0f; // Nessuna scia particellare continua

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.005f;

        var colModule = ps.colorOverLifetime;
        colModule.enabled = true;
        Gradient psGrad = new Gradient();
        psGrad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 1f, 1f), 0f),
                new GradientColorKey(new Color(0.98f, 0.25f, 1f), 0.45f),
                new GradientColorKey(new Color(0.2f, 0.8f, 1f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colModule.color = psGrad;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 0.2f);
        sizeCurve.AddKey(0.25f, 1.0f);
        sizeCurve.AddKey(1f, 0f);
        sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var rol = ps.rotationOverLifetime;
        rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-180f * Mathf.Deg2Rad, 180f * Mathf.Deg2Rad);

        ParticleSystemRenderer psRend = emitterGO.GetComponent<ParticleSystemRenderer>();
        if (psRend != null && sparkleMat != null)
        {
            psRend.sharedMaterial = sparkleMat;
        }

        // Aggiunge componente IridiumShard
        IridiumShard shard = tempGO.AddComponent<IridiumShard>();

        // 4. Salva il Prefab nel Project (in Assets/Resources per essere incluso nella build mobile)
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempGO, PREFAB_PATH);
        Object.DestroyImmediate(tempGO);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 5. Seleziona ed evidenzia il prefab nel Project window
        Selection.activeObject = savedPrefab;
        EditorGUIUtility.PingObject(savedPrefab);

        Debug.Log($"<color=#00E5FF><b>[Space Inc]</b></color> Prefab Frammento Iridio generato con successo in Resources: <b>{PREFAB_PATH}</b>");
    }
}
#endif
