using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class SunVisualEffectSetup
{
    private const string CORONA_SHADER_PATH = "Assets/Materials_Shader/Shader_SunCorona.shader";
    private const string CORONA_MAT_PATH = "Assets/Materials_Shader/Mat_SunCorona.mat";
    private const string STAR_MAT_PATH = "Assets/Materials_Shader/Mat_Star.mat";
    private const string LENS_FLARE_DATA_PATH = "Assets/Materials_Shader/Sun_LensFlareData.asset";

    [MenuItem("Space Game/Visual/Setup Realistic Sun in Current Scene")]
    public static void SetupRealisticSunInCurrentScene()
    {
        SetupSunInOpenScene();
    }

    [MenuItem("Space Game/Visual/Setup Realistic Sun in All Scenes")]
    public static void SetupRealisticSunInAllScenes()
    {
        string currentPath = EditorSceneManager.GetActiveScene().path;
        for (int i = 1; i <= 6; i++)
        {
            string scenePath = $"Assets/Scenes/Scene_planet{i}.unity";
            if (System.IO.File.Exists(scenePath))
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                SetupSunInOpenScene();
                EditorSceneManager.SaveScene(scene);
            }
        }

        if (!string.IsNullOrEmpty(currentPath) && System.IO.File.Exists(currentPath))
        {
            EditorSceneManager.OpenScene(currentPath, OpenSceneMode.Single);
        }

        Debug.Log("<color=cyan>[SunVisualEffectSetup]</color> Effetti solari fotorealistici ottimizzati per Mobile applicati a tutte le scene!");
    }

    [MenuItem("Space Game/Visual/Rebuild Photorealistic Lens Flare Asset")]
    public static LensFlareDataSRP CreatePhotorealisticLensFlareAsset()
    {
        LensFlareDataSRP flareData = AssetDatabase.LoadAssetAtPath<LensFlareDataSRP>(LENS_FLARE_DATA_PATH);
        if (flareData == null)
        {
            flareData = ScriptableObject.CreateInstance<LensFlareDataSRP>();
            AssetDatabase.CreateAsset(flareData, LENS_FLARE_DATA_PATH);
        }

        List<LensFlareDataElementSRP> elements = new List<LensFlareDataElementSRP>();

        // 0. Sottile fascio anamorfico orizzontale (Spikes orizzontale)
        elements.Add(new LensFlareDataElementSRP
        {
            visible = true,
            flareType = SRPLensFlareType.Circle,
            position = 0.0f,
            sizeXY = new Vector2(2.2f, 0.015f),
            tint = new Color(0.92f, 0.96f, 1.0f, 0.60f),
            localIntensity = 0.35f,
            fallOff = 0.70f,
            blendMode = SRPLensFlareBlendMode.Additive,
            modulateByLightColor = true
        });

        // 1. Spillo di diffrazione verticale (per completare l'effetto a croce ottica +)
        elements.Add(new LensFlareDataElementSRP
        {
            visible = true,
            flareType = SRPLensFlareType.Circle,
            position = 0.0f,
            sizeXY = new Vector2(0.015f, 2.2f),
            tint = new Color(0.92f, 0.96f, 1.0f, 0.45f),
            localIntensity = 0.30f,
            fallOff = 0.70f,
            blendMode = SRPLensFlareBlendMode.Additive,
            modulateByLightColor = true
        });

        // 2. Bagliore centrale solare compatto
        elements.Add(new LensFlareDataElementSRP
        {
            visible = true,
            flareType = SRPLensFlareType.Circle,
            position = 0.0f,
            sizeXY = new Vector2(0.35f, 0.35f),
            tint = new Color(1.0f, 1.0f, 1.0f, 0.50f),
            localIntensity = 0.40f,
            fallOff = 0.85f,
            blendMode = SRPLensFlareBlendMode.Additive,
            modulateByLightColor = true
        });

        // 3. Piccolo ghost ciano/smeraldo morbido (lungo l'asse ottico)
        elements.Add(new LensFlareDataElementSRP
        {
            visible = true,
            flareType = SRPLensFlareType.Circle,
            position = 0.32f,
            sizeXY = new Vector2(0.12f, 0.12f),
            tint = new Color(0.20f, 0.85f, 0.72f, 0.30f),
            localIntensity = 0.25f,
            fallOff = 0.60f,
            blendMode = SRPLensFlareBlendMode.Additive,
            modulateByLightColor = true
        });

        // 3. Ghost viola mediano morbido
        elements.Add(new LensFlareDataElementSRP
        {
            visible = true,
            flareType = SRPLensFlareType.Circle,
            position = 0.55f,
            sizeXY = new Vector2(0.25f, 0.25f),
            tint = new Color(0.45f, 0.22f, 0.60f, 0.20f),
            localIntensity = 0.20f,
            fallOff = 0.75f,
            blendMode = SRPLensFlareBlendMode.Additive,
            modulateByLightColor = true
        });

        // 5. ICONICO ALONE VIOLA / MAGENTA DIFFUSO (Morbido, ~10% altezza schermo, mai invasivo)
        elements.Add(new LensFlareDataElementSRP
        {
            visible = true,
            flareType = SRPLensFlareType.Circle,
            position = 0.88f,
            sizeXY = new Vector2(1.10f, 1.10f),
            tint = new Color(0.65f, 0.08f, 0.72f, 0.25f),
            localIntensity = 0.35f,
            fallOff = 0.92f,
            blendMode = SRPLensFlareBlendMode.Additive,
            modulateByLightColor = true
        });

        flareData.elements = elements.ToArray();
        EditorUtility.SetDirty(flareData);
        AssetDatabase.SaveAssets();

        Debug.Log("<color=magenta>[SunVisualEffectSetup]</color> Asset Sun_LensFlareData rigenerato con 6 elementi (con croce ottica completa) ultra-ottimizzati per Mobile!");
        return flareData;
    }

    public static void SetupSunInOpenScene()
    {
        // 1. Trova Sun_Mesh o Sun_Light
        GameObject sunMesh = GameObject.Find("Sun_Mesh");
        GameObject sunLight = GameObject.Find("Sun_Light");

        if (sunMesh == null && sunLight != null)
        {
            if (sunLight.transform.parent != null)
                sunMesh = sunLight.transform.parent.gameObject;
            else
                sunMesh = sunLight;
        }

        if (sunMesh == null)
        {
            Debug.LogWarning("[SunVisualEffectSetup] Sun_Mesh non trovato nella scena aperta!");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(sunMesh, "Setup Realistic Sun Effects");

        // 2. Materiale Sferico Stella (Equilibrato HDR, niente accecamento)
        Material starMat = AssetDatabase.LoadAssetAtPath<Material>(STAR_MAT_PATH);
        if (starMat != null)
        {
            starMat.SetColor("_EmissionColor", new Color(3.5f, 3.8f, 4.2f, 1f));
            starMat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(starMat);
        }

        // 3. Materiale Corona
        Material coronaMat = AssetDatabase.LoadAssetAtPath<Material>(CORONA_MAT_PATH);
        if (coronaMat == null)
        {
            Shader coronaShader = AssetDatabase.LoadAssetAtPath<Shader>(CORONA_SHADER_PATH);
            if (coronaShader != null)
            {
                coronaMat = new Material(coronaShader) { name = "Mat_SunCorona" };
                AssetDatabase.CreateAsset(coronaMat, CORONA_MAT_PATH);
            }
        }

        // 4. Child Sun_Corona (Billboard Starburst & Anamorphic Streak)
        Transform coronaChild = sunMesh.transform.Find("Sun_Corona");
        GameObject coronaGO;
        if (coronaChild == null)
        {
            coronaGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
            coronaGO.name = "Sun_Corona";
            coronaGO.transform.SetParent(sunMesh.transform, false);
            
            Collider col = coronaGO.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }
        else
        {
            coronaGO = coronaChild.gameObject;
        }

        coronaGO.transform.localPosition = Vector3.zero;
        coronaGO.transform.localRotation = Quaternion.identity;
        // Scala 12x su Sun_Mesh (scala 3) dà 36 unità in world space:
        // rapporto perfetto con la stella (3 unità), riduce l'overdraw di oltre l'80%!
        coronaGO.transform.localScale = new Vector3(14.0f, 14.0f, 14.0f);

        // Rimuoviamo o disabilitiamo Billboard.cs: lo shader orienta già in View Space al 100% in hardware,
        // risparmiando calcoli CPU in LateUpdate ad ogni frame!
        Billboard billboardComp = coronaGO.GetComponent<Billboard>();
        if (billboardComp != null)
        {
            billboardComp.enabled = false;
        }

        MeshRenderer mr = coronaGO.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.enabled = true;
            mr.sharedMaterial = coronaMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // Regolatore diretto intuitivo sull'oggetto Sun_Corona
        SunHaloController haloCtrl = coronaGO.GetComponent<SunHaloController>();
        if (haloCtrl == null)
        {
            haloCtrl = coronaGO.AddComponent<SunHaloController>();
        }
        haloCtrl.haloSize = 14.0f;
        haloCtrl.overallIntensity = 1.0f;
        haloCtrl.coronaIntensity = 1.0f;
        haloCtrl.rayIntensity = 2.2f;
        haloCtrl.streakIntensity = 2.8f;
        haloCtrl.maxLumaClamp = 10.0f;
        haloCtrl.ApplyDirectly();
        EditorUtility.SetDirty(haloCtrl);

        // 5. Lens Flare Component SRP (Ultra-leggero per Mobile)
        LensFlareDataSRP flareData = AssetDatabase.LoadAssetAtPath<LensFlareDataSRP>(LENS_FLARE_DATA_PATH);
        if (flareData == null || flareData.elements == null || flareData.elements.Length == 0)
        {
            flareData = CreatePhotorealisticLensFlareAsset();
        }
        
        LensFlareComponentSRP flareComp = sunMesh.GetComponent<LensFlareComponentSRP>();
        if (flareComp == null)
        {
            flareComp = sunMesh.AddComponent<LensFlareComponentSRP>();
        }

        if (flareComp != null)
        {
            flareComp.lensFlareData = flareData;
            flareComp.intensity = 1.2f;
            flareComp.maxAttenuationDistance = 10000f;
            flareComp.maxAttenuationScale = 10000f;
            flareComp.distanceAttenuationCurve = AnimationCurve.Constant(0f, 1f, 1f);
            flareComp.scaleByDistanceCurve = AnimationCurve.Constant(0f, 1f, 1f);
            flareComp.attenuationByLightShape = false;
            // CRITICO MOBILE: useOcclusion disabilitato per eliminare 32 campionamenti depth buffer per frame!
            // L'occlusione del pianeta viene gestita analiticamente in C# da SolarExposureAdapter a costo 0.
            flareComp.useOcclusion = false;
            flareComp.sampleCount = 1;
            flareComp.occlusionRadius = 1.5f;
            flareComp.occlusionOffset = 3.0f;
            flareComp.lightOverride = null;
            flareComp.allowOffScreen = false;

            EditorUtility.SetDirty(flareComp);
        }

        // 6. Configura Volume Post-Processing (Bloom con Clamp di sicurezza anti-schermo bianco)
        Volume volume = Object.FindFirstObjectByType<Volume>();
        if (volume != null && volume.profile != null)
        {
            if (volume.profile.TryGet<Tonemapping>(out var tonemapping))
            {
                tonemapping.mode.value = TonemappingMode.ACES;
                tonemapping.mode.overrideState = true;
            }
            if (volume.profile.TryGet<Bloom>(out var bloom))
            {
                bloom.threshold.overrideState = true;
                bloom.threshold.value = 0.9f;
                bloom.intensity.overrideState = true;
                bloom.intensity.value = 1.0f;
                bloom.scatter.overrideState = true;
                bloom.scatter.value = 0.70f;
                bloom.clamp.overrideState = true;
                bloom.clamp.value = 8.0f; // Clamp per evitare l'abbaglio totale / whiteout
            }
            EditorUtility.SetDirty(volume.profile);
        }

        // 7. Configura SolarExposureAdapter su SkySphere
        GameObject skySphere = GameObject.Find("SkySphere");
        if (skySphere != null)
        {
            SolarExposureAdapter exposureAdapter = skySphere.GetComponent<SolarExposureAdapter>();
            if (exposureAdapter == null)
            {
                exposureAdapter = skySphere.AddComponent<SolarExposureAdapter>();
            }
            if (exposureAdapter != null)
            {
                exposureAdapter.HaloSize = 14.0f;
                exposureAdapter.HaloOverallIntensity = 1.0f;
                exposureAdapter.HaloCoronaIntensity = 1.0f;
                exposureAdapter.HaloRayIntensity = 2.2f;
                exposureAdapter.HaloStreakIntensity = 2.8f;
                exposureAdapter.HaloMaxLumaClamp = 10.0f;
                exposureAdapter.AutoDetectReferences();
                EditorUtility.SetDirty(exposureAdapter);
                EditorUtility.SetDirty(skySphere);
            }
        }

        EditorUtility.SetDirty(sunMesh);
        Debug.Log("<color=cyan>[SunVisualEffectSetup]</color> Effetto Sole Mobile-Optimized configurato con successo su: " + sunMesh.name);
    }
}
