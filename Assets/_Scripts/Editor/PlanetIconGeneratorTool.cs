using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Utility Editor per generare automaticamente le icone/render 3D trasparenti
/// dei pianeti direttamente dai modelli procedurali e dagli anelli nelle rispettive scene.
/// </summary>
public static class PlanetIconGeneratorTool
{
    private const string PlanetsFolder = "Assets/Resources/Planets";
    private const string OutputFolder = "Assets/Resources/Icons/Planet_Icon";
    private const int BaseIconResolution = 512;
    private const int MaxIconResolution = 2048;
    private const float CameraFov = 26f;
    private const float FramingPadding = 1.14f;
    private const float RingFramingMargin = 1.06f;
    private const int IsolationLayer = 31;

    // Vista dal lato +Z verso -Z per nascondere il seam UV (che sta a -Z) sul retro del pianeta,
    // mostrando il lato superiore illuminato degli anelli e illuminazione da alto-sinistra-fronte.
    private static readonly Vector3 PortraitSunEuler = new Vector3(22f, -142f, 0f);
    private static readonly Vector3 PortraitCameraDir = new Vector3(0.08f, 0.16f, 1f).normalized;

    [MenuItem("Space Game/Tools/Rigenera Icone Pianeti (Render 3D)")]
    public static void GenerateAllPlanetIconsMenu()
    {
        GeneratePlanetIcons(null);
    }

    /// <summary>
    /// Entry-point per esecuzione da riga di comando (-executeMethod).
    /// </summary>
    public static void GenerateAllFromBatchMode()
    {
        GeneratePlanetIcons(null);
    }

    public static void GenerateSinglePlanetIcon(PlanetData targetPlanet)
    {
        if (targetPlanet == null) return;
        GeneratePlanetIcons(new List<PlanetData> { targetPlanet });
    }

    public static void GeneratePlanetIcons(List<PlanetData> specificPlanets)
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        List<PlanetData> planets = specificPlanets ?? LoadAllPlanetData();
        if (planets.Count == 0)
        {
            Debug.LogWarning("[PlanetIconGeneratorTool] Nessun asset PlanetData trovato in " + PlanetsFolder);
            return;
        }

        if (!Directory.Exists(OutputFolder))
        {
            Directory.CreateDirectory(OutputFolder);
        }

        string previousScenePath = SceneManager.GetActiveScene().path;
        var generatedOutputs = new List<(PlanetData planet, string assetPath)>();

        try
        {
            for (int i = 0; i < planets.Count; i++)
            {
                PlanetData planet = planets[i];
                if (planet == null) continue;

                if (!Application.isBatchMode)
                {
                    EditorUtility.DisplayProgressBar(
                        "Rigenera Icone Pianeti",
                        $"Rendering {planet.planetName} ({i + 1}/{planets.Count})...",
                        (float)i / planets.Count);
                }

                string outputAssetPath = $"{OutputFolder}/{planet.name}.png";
                if (RenderPlanetIcon(planet, outputAssetPath))
                {
                    generatedOutputs.Add((planet, outputAssetPath));
                }
            }
        }
        finally
        {
            if (!Application.isBatchMode)
            {
                EditorUtility.ClearProgressBar();
            }

            if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
        }

        if (generatedOutputs.Count == 0)
        {
            Debug.LogWarning("[PlanetIconGeneratorTool] Nessuna icona generata.");
            return;
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        foreach (var entry in generatedOutputs)
        {
            ConfigureSpriteImporter(entry.assetPath);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(entry.assetPath);
            if (sprite != null && entry.planet != null)
            {
                entry.planet.planetIcon = sprite;
                EditorUtility.SetDirty(entry.planet);
                Debug.Log($"[PlanetIconGeneratorTool] Icona rigenerata e collegata: {entry.planet.name} -> {entry.assetPath}");
            }
            else
            {
                Debug.LogWarning($"[PlanetIconGeneratorTool] Impossibile caricare lo Sprite da {entry.assetPath}");
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static List<PlanetData> LoadAllPlanetData()
    {
        var result = new List<PlanetData>();
        string[] guids = AssetDatabase.FindAssets("t:PlanetData", new[] { PlanetsFolder });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            PlanetData data = AssetDatabase.LoadAssetAtPath<PlanetData>(path);
            if (data != null)
            {
                result.Add(data);
            }
        }
        result.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    private static bool RenderPlanetIcon(PlanetData planet, string outputAssetPath)
    {
        string scenePath = $"Assets/Scenes/{planet.sceneName}.unity";
        if (string.IsNullOrEmpty(planet.sceneName) || !File.Exists(scenePath))
        {
            Debug.LogWarning($"[PlanetIconGeneratorTool] Scena non trovata per {planet.name}: {scenePath}");
            return false;
        }

        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        PlanetGenerator generator = UnityEngine.Object.FindFirstObjectByType<PlanetGenerator>();
        if (generator == null)
        {
            Debug.LogWarning($"[PlanetIconGeneratorTool] Nessun PlanetGenerator trovato in {scenePath}");
            return false;
        }

        // Trova luce solare principale nella scena
        Light sunLight = null;
        var popVisuals = generator.GetComponent<PlanetPopulationVisuals>();
        if (popVisuals != null && popVisuals.sunLight != null)
        {
            sunLight = popVisuals.sunLight.GetComponent<Light>();
        }
        if (sunLight == null)
        {
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional)
                {
                    sunLight = l;
                    break;
                }
            }
        }

        bool createdTempLight = false;
        Quaternion originalLightRot = Quaternion.identity;
        float originalLightIntensity = 1f;
        int originalLightMask = -1;

        if (sunLight != null)
        {
            originalLightRot = sunLight.transform.rotation;
            originalLightIntensity = sunLight.intensity;
            originalLightMask = sunLight.cullingMask;

            sunLight.transform.rotation = Quaternion.Euler(PortraitSunEuler);
            sunLight.cullingMask |= (1 << IsolationLayer);
        }
        else
        {
            GameObject lightGo = new GameObject("Temp_PortraitSunLight");
            sunLight = lightGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.intensity = 1.2f;
            sunLight.color = Color.white;
            sunLight.transform.rotation = Quaternion.Euler(PortraitSunEuler);
            createdTempLight = true;
        }

        var originalLayers = new Dictionary<GameObject, int>();
        var isolatedRenderers = new List<Renderer>();
        GameObject tempCamGo = null;

        try
        {
            if (planet.visualData != null)
            {
                generator.Generate(planet.visualData);
            }

            // Raccogli solo i layer puri del pianeta (superficie, nuvole, atmosfera) escludendo reti/citta'
            var sphereRenderers = new List<Renderer>();
            CollectChildRenderers(generator.transform, "Proc_Surface", sphereRenderers);
            CollectChildRenderers(generator.transform, "Proc_Clouds", sphereRenderers);
            CollectChildRenderers(generator.transform, "Proc_Atmosphere", sphereRenderers);
            isolatedRenderers.AddRange(sphereRenderers);

            // Includi eventuali anelli planetari presenti nella scena (es. Planet_2)
            PlanetaryRingController[] rings = UnityEngine.Object.FindObjectsByType<PlanetaryRingController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (PlanetaryRingController ring in rings)
            {
                if (ring == null || !ring.gameObject.activeInHierarchy) continue;

                ring.starTarget = null;
                ring.sunLight = sunLight;
                ring.EnsureComponents();
                ring.SyncPlanetDimensions();
                ring.CheckRebuildMesh();
                ring.UpdateShaderProperties();

                MeshRenderer ringMr = ring.GetComponentInChildren<MeshRenderer>();
                if (ringMr != null && ringMr.enabled)
                {
                    isolatedRenderers.Add(ringMr);
                }
            }

            if (isolatedRenderers.Count == 0 || sphereRenderers.Count == 0)
            {
                Debug.LogWarning($"[PlanetIconGeneratorTool] Nessun renderer planetario trovato in {scenePath}");
                return false;
            }

            Bounds sphereBounds = sphereRenderers[0].bounds;
            for (int i = 1; i < sphereRenderers.Count; i++)
            {
                sphereBounds.Encapsulate(sphereRenderers[i].bounds);
            }

            Bounds combinedBounds = sphereBounds;
            for (int i = 0; i < isolatedRenderers.Count; i++)
            {
                Renderer r = isolatedRenderers[i];
                combinedBounds.Encapsulate(r.bounds);
                SetLayerRecursively(r.gameObject, IsolationLayer, originalLayers);
            }

            // Assicura che eventuali MaterialPropertyBlock abbiano la direzione luce aggiornata
            var sunDirMethod = typeof(PlanetGenerator).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            sunDirMethod?.Invoke(generator, null);

            tempCamGo = new GameObject("Temp_PlanetIconCamera");
            Camera cam = tempCamGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.cullingMask = (1 << IsolationLayer);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            var urpCamData = cam.GetUniversalAdditionalCameraData();
            if (urpCamData != null)
            {
                urpCamData.renderPostProcessing = false;
                urpCamData.antialiasing = AntialiasingMode.None;
            }

            // 1. La distanza e' fissata ESCLUSIVAMENTE sul raggio della sfera del pianeta,
            //    cosi' la faccia centrale avra' esattamente la stessa dimensione angolare su tutte le icone.
            Vector3 center = sphereBounds.center;
            Vector3 lookForward = -PortraitCameraDir;
            Vector3 camRight = Vector3.Cross(Vector3.up, lookForward).normalized;
            Vector3 camUp = Vector3.Cross(lookForward, camRight).normalized;

            float halfFovRad = (CameraFov * 0.5f) * Mathf.Deg2Rad;
            float baseTanHalfFov = Mathf.Tan(halfFovRad);
            float sphereRadius = Mathf.Max(sphereBounds.extents.x, Mathf.Max(sphereBounds.extents.y, sphereBounds.extents.z));
            float distance = (sphereRadius * FramingPadding) / Mathf.Sin(halfFovRad);

            Vector3 camPos = center + PortraitCameraDir * distance;
            tempCamGo.transform.position = camPos;
            tempCamGo.transform.LookAt(center, Vector3.up);

            // 2. Se ci sono elementi esterni (es. anelli), espandiamo FOV e risoluzione nella stessa
            //    proporzione esatta: gli anelli entrano nell'immagine senza rimpicciolire la sfera centrale.
            float canvasScale = 1f;
            if (isolatedRenderers.Count > sphereRenderers.Count)
            {
                Vector3 ext = combinedBounds.extents;
                Vector3 bCenter = combinedBounds.center;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = bCenter + new Vector3(ext.x * sx, ext.y * sy, ext.z * sz);
                            Vector3 toCorner = corner - camPos;
                            float depth = Mathf.Max(0.1f, Vector3.Dot(toCorner, lookForward));
                            float baseHalfSpan = depth * baseTanHalfFov;
                            float normX = Mathf.Abs(Vector3.Dot(toCorner, camRight)) / baseHalfSpan;
                            float normY = Mathf.Abs(Vector3.Dot(toCorner, camUp)) / baseHalfSpan;
                            canvasScale = Mathf.Max(canvasScale, Mathf.Max(normX, normY) * RingFramingMargin);
                        }
                    }
                }
            }

            float expandedHalfFovRad = Mathf.Atan(baseTanHalfFov * canvasScale);
            cam.fieldOfView = 2f * expandedHalfFovRad * Mathf.Rad2Deg;

            int outputResolution = Mathf.CeilToInt(BaseIconResolution * canvasScale);
            outputResolution = Mathf.Clamp(((outputResolution + 3) / 4) * 4, BaseIconResolution, MaxIconResolution);

            Texture2D finalTex = RenderWithDifferenceMatting(cam, outputResolution);
            byte[] pngBytes = finalTex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(finalTex);

            string fullPath = Path.GetFullPath(outputAssetPath);
            File.WriteAllBytes(fullPath, pngBytes);
            return true;
        }
        finally
        {
            foreach (var kvp in originalLayers)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.layer = kvp.Value;
                }
            }

            if (tempCamGo != null)
            {
                UnityEngine.Object.DestroyImmediate(tempCamGo);
            }

            if (createdTempLight && sunLight != null)
            {
                UnityEngine.Object.DestroyImmediate(sunLight.gameObject);
            }
            else if (sunLight != null)
            {
                sunLight.transform.rotation = originalLightRot;
                sunLight.intensity = originalLightIntensity;
                sunLight.cullingMask = originalLightMask;
            }
        }
    }

    private static void CollectChildRenderers(Transform parent, string childName, List<Renderer> targetList)
    {
        Transform child = parent.Find(childName);
        if (child == null) return;
        Renderer r = child.GetComponent<Renderer>();
        if (r != null && r.enabled)
        {
            targetList.Add(r);
        }
    }

    private static void SetLayerRecursively(GameObject go, int layer, Dictionary<GameObject, int> savedLayers)
    {
        if (!savedLayers.ContainsKey(go))
        {
            savedLayers[go] = go.layer;
        }
        go.layer = layer;

        foreach (Transform child in go.transform)
        {
            SetLayerRecursively(child.gameObject, layer, savedLayers);
        }
    }

    private static Texture2D RenderWithDifferenceMatting(Camera cam, int size)
    {
        RenderTexture blackRt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture whiteRt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);

        RenderTexture prevActive = RenderTexture.active;
        RenderTexture prevTarget = cam.targetTexture;

        Texture2D blackTex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        Texture2D whiteTex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        Texture2D resultTex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);

        try
        {
            cam.backgroundColor = Color.black;
            cam.targetTexture = blackRt;
            cam.Render();
            RenderTexture.active = blackRt;
            blackTex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            blackTex.Apply(false, false);

            cam.backgroundColor = Color.white;
            cam.targetTexture = whiteRt;
            cam.Render();
            RenderTexture.active = whiteRt;
            whiteTex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            whiteTex.Apply(false, false);

            Color[] bPixels = blackTex.GetPixels();
            Color[] wPixels = whiteTex.GetPixels();
            Color[] outPixels = new Color[bPixels.Length];

            for (int i = 0; i < bPixels.Length; i++)
            {
                Color b = bPixels[i];
                Color w = wPixels[i];

                // Da differenza Black/White: W - B = (1 - alpha) * (1, 1, 1)
                float diffAvg = ((w.r - b.r) + (w.g - b.g) + (w.b - b.b)) / 3f;
                float alpha = Mathf.Clamp01(1f - diffAvg);

                if (alpha <= 0.004f)
                {
                    outPixels[i] = new Color(0f, 0f, 0f, 0f);
                }
                else
                {
                    float r = Mathf.Clamp01(b.r / alpha);
                    float g = Mathf.Clamp01(b.g / alpha);
                    float bl = Mathf.Clamp01(b.b / alpha);
                    outPixels[i] = new Color(r, g, bl, alpha);
                }
            }

            resultTex.SetPixels(outPixels);
            resultTex.Apply(false, false);
            return resultTex;
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(blackRt);
            RenderTexture.ReleaseTemporary(whiteRt);
            UnityEngine.Object.DestroyImmediate(blackTex);
            UnityEngine.Object.DestroyImmediate(whiteTex);
        }
    }

    private static void ConfigureSpriteImporter(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }
        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            changed = true;
        }
        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            changed = true;
        }
        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            changed = true;
        }
        if (importer.maxTextureSize != MaxIconResolution)
        {
            importer.maxTextureSize = MaxIconResolution;
            changed = true;
        }
        if (importer.filterMode != FilterMode.Bilinear)
        {
            importer.filterMode = FilterMode.Bilinear;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }
}

[CustomEditor(typeof(PlanetData))]
public class PlanetDataIconEditor : Editor
{
    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Icona Render 3D", EditorStyles.boldLabel);

        PlanetData planet = (PlanetData)target;
        if (GUILayout.Button("Rigenera Icona di Questo Pianeta", GUILayout.Height(28)))
        {
            PlanetIconGeneratorTool.GenerateSinglePlanetIcon(planet);
        }

        if (GUILayout.Button("Rigenera Tutte le Icone Pianeti", GUILayout.Height(24)))
        {
            PlanetIconGeneratorTool.GenerateAllPlanetIconsMenu();
        }
    }
}

[CustomEditor(typeof(PlanetVisualData))]
public class PlanetVisualDataIconEditor : Editor
{
    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Sincronizzazione Icone Carosello", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Se hai modificato l'aspetto di questo pianeta, usa il pulsante qui sotto per aggiornare i render 2D usati nel Planet Status e nei caricamenti.", MessageType.Info);

        if (GUILayout.Button("Rigenera Icone Pianeti (Render 3D)", GUILayout.Height(28)))
        {
            PlanetIconGeneratorTool.GenerateAllPlanetIconsMenu();
        }
    }
}
