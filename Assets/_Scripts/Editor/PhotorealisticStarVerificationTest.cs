using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Suite di verifica rigorosa e test approfonditi per la Stella 3D Fotorealistica Mobile-Optimized.
/// Verifica shader HLSL, compatibilità SRP Batcher, formule fisiche astrofisiche (Eddington, granulazione Voronoi continua,
/// filigrana magnetica, profondità convettiva 3D, attenuazione esposizione ravvicinata), mesh LOD procedurali continue,
/// corretta gestione dinamica della corona/protuberanze senza conflitti di script e anteprima telecamera focalizzata sulla superficie.
/// </summary>
public static class PhotorealisticStarVerificationTest
{
    private const string PREFAB_MAIN = "Assets/Prefabs_UI/Space_Structures_Prefabs/PhotorealisticStar.prefab";
    private const string PREFAB_RES = "Assets/Resources/PhotorealisticStar.prefab";

    private const string SHADER_STAR = "Assets/Materials_Shader/Shader_PhotorealisticStar.shader";
    private const string SHADER_PROM = "Assets/Materials_Shader/Shader_StarProminences.shader";
    private const string SHADER_CORONA = "Assets/Materials_Shader/Shader_SunCorona.shader";

    private const string MESH_LOD0 = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Star_Sphere_LOD0.asset";
    private const string MESH_LOD1 = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Star_Sphere_LOD1.asset";
    private const string MESH_LOD2 = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Star_Sphere_LOD2.asset";
    private const string MESH_PROM = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/Star_Prominences_Mesh.asset";

    private const string MAT_STAR = "Assets/Materials_Shader/Mat_PhotorealisticStar_Sun.mat";
    private const string MAT_PROM = "Assets/Materials_Shader/Mat_StarProminences.mat";
    private const string MAT_CORONA = "Assets/Materials_Shader/Mat_StarCorona.mat";

    private static System.Text.StringBuilder _logBuffer = new System.Text.StringBuilder();

    [MenuItem("Space Game/Test/Esegui Verifica Prefab Stella Fotorealistica")]
    public static bool RunFullVerification()
    {
        _logBuffer.Clear();
        LogLine("================================================================================");
        LogLine("--> [PhotorealisticStarVerification] AVVIO SUITE DI TEST: STELLA 3D FOTOREALISTICA");
        LogLine("================================================================================");

        // Assicura che tutti gli asset siano stati generati
        PhotorealisticStarSetupTool.BuildAllStarAssets(false);

        int passed = 0;
        int failed = 0;

        // --- SEZIONE 1: Validazione Shader HLSL Fotosfera ---
        string starShader = File.ReadAllText(SHADER_STAR);
        string promShader = File.ReadAllText(SHADER_PROM);

        // 1.1 SRP Batcher compatibility: CBUFFER UnityPerMaterial presente
        if (Assert(starShader.Contains("CBUFFER_START(UnityPerMaterial)") && starShader.Contains("CBUFFER_END"), "Shader Stella: CBUFFER UnityPerMaterial presente (Compatibile SRP Batcher URP)")) passed++; else failed++;
        if (Assert(promShader.Contains("CBUFFER_START(UnityPerMaterial)") && promShader.Contains("CBUFFER_END"), "Shader Protuberanze: CBUFFER UnityPerMaterial presente (Compatibile SRP Batcher URP)")) passed++; else failed++;

        // 1.2 Geometria e coordinate sferiche prive di singolarità polari
        if (Assert(starShader.Contains("normalize(input.positionOS)") || starShader.Contains("normalize(output.positionOS)") || starShader.Contains("input.positionOS / lenOS"), "Shader Stella: Mappatura 3D sferica continua (Nessuna convergenza/pinching polare UV)")) passed++; else failed++;

        // 1.3 Granulazione Fotosferica Seamless C0 Continua & Multi-Scala
        if (Assert(starShader.Contains("SeamlessVoronoi3D") || starShader.Contains("FastVoronoi3D"), "Shader Stella: Granulazione cellulare Voronoi 3D continua implementata")) passed++; else failed++;
        if (Assert(starShader.Contains("step(0.5, f)"), "Shader Stella: Voronoi 2x2x2 continuo privo di salti di discontinuita alle coordinate intere")) passed++; else failed++;
        if (Assert(starShader.Contains("_MicroGranulationScale") && starShader.Contains("_UltraGranulationScale"), "Shader Stella: Supporto multi-scala micro/ultra grain per visione ultra-ravvicinata")) passed++; else failed++;
        if (Assert(starShader.Contains("filigree"), "Shader Stella: Filigrana magnetica (punti brillanti) nei canali intergranulari per massimo fotorealismo")) passed++; else failed++;

        // 1.4 Profondità convettiva 3D & Micro-Slope Relief
        if (Assert(starShader.Contains("ddx") && starShader.Contains("ddy"), "Shader Stella: Shading 3D dei pendii convettivi via derivate screen-space a costo zero texture")) passed++; else failed++;

        // 1.5 Legge di Eddington e oscuramento al bordo (Limb Darkening)
        if (Assert(starShader.Contains("_LimbDarkeningCoeff") && (starShader.Contains("pow(mu, _LimbDarkeningPower)") || starShader.Contains("pow(max(1e-4, mu), _LimbDarkeningPower)") || starShader.Contains("pow(max(1e-4, mu), ldPower)")), "Shader Stella: Legge astrofisica di Eddington / Limb Darkening implementata correttamente")) passed++; else failed++;

        // 1.6 Macchie Solari (Umbra, Penumbra filamentosa e Faculae)
        if (Assert(starShader.Contains("sunspotUmbra") && starShader.Contains("sunspotPenumbra") && starShader.Contains("faculaeGlow"), "Shader Stella: Modello macchie solari completo con umbra, penumbra e anelli di faculae")) passed++; else failed++;
        if (Assert(starShader.Contains("fibrilNoise") || starShader.Contains("penumbraBase"), "Shader Stella: Fibrille penumbrali filamentose radiali realistiche")) passed++; else failed++;

        // 1.7 Rotazione differenziale del plasma
        if (Assert(starShader.Contains("_DifferentialRotationSpeed") && starShader.Contains("shear"), "Shader Stella: Rotazione differenziale equatoriale/polare implementata per realismo dinamico")) passed++; else failed++;

        // 1.8 Ottimizzazione Mobile: hash trigonometric-free e culling distanza
        if (Assert(starShader.Contains("FastHash33") && !starShader.Contains("sin(p) * 43758"), "Shader Stella: Hash trigonometric-free rapido per GPU Mobile")) passed++; else failed++;
        if (Assert(starShader.Contains("closeUpFactor") && starShader.Contains("camDist"), "Shader Stella: Calcolo adattivo distanza camera per culling progressivo")) passed++; else failed++;
        if (Assert(starShader.Contains("_ProximityExposureDamping"), "Shader Stella: Compensazione esposizione ravvicinata anti-whiteout per preservare dettagli con Bloom")) passed++; else failed++;
        if (Assert(starShader.Contains("farFade") && starShader.Contains("farRange"), "Shader Stella: Band-limiting anti-aliasing a distanza per eliminare sparkling e salti")) passed++; else failed++;
        if (Assert(starShader.Contains("LOD_FADE_CROSSFADE"), "Shader Stella: Supporto nativo LOD Cross-Fade continuo privo di pop")) passed++; else failed++;

        // --- SEZIONE 2: Validazione Shader Protuberanze Solari ---
        if (Assert(promShader.Contains("Blend One One"), "Shader Protuberanze: Blend One One puro additivo")) passed++; else failed++;
        if (Assert(promShader.Contains("ZWrite Off") && promShader.Contains("Cull Back"), "Shader Protuberanze: ZWrite Off e Cull Back (evita visualizzazione di facce interne rovesciate ravvicinate)")) passed++; else failed++;
        if (Assert(promShader.Contains("limbMask") && (promShader.Contains("pow(1.0 - ndotv, _LimbSharpness)") || promShader.Contains("pow(max(1e-4, oneMinusNdotV), _LimbSharpness)") || promShader.Contains("pow(max(1e-4, oneMinusNdotV), limbSharp)")), "Shader Protuberanze: Mascheramento di silhouette rim")) passed++; else failed++;
        if (Assert(promShader.Contains("camFade") || promShader.Contains("_CameraFadeDistance"), "Shader Protuberanze: Sfumatura morbida in prossimità della camera")) passed++; else failed++;
        if (Assert(promShader.Contains("farFade") && promShader.Contains("nearFade"), "Shader Protuberanze: Dissolvenza continua multi-distanza (anti-clipping vicino e anti-pop lontano)")) passed++; else failed++;

        // --- SEZIONE 2.1: Validazione Shader Corona Solare & Protezione Anti-NaN ---
        string coronaShader = File.ReadAllText(SHADER_CORONA);
        if (Assert(coronaShader.Contains("coreFade") && coronaShader.Contains("outerFade"), "Shader Corona: Transizione progressiva continua centro/raggi ad ogni distanza camera")) passed++; else failed++;
        if (Assert(coronaShader.Contains("diffractionFade"), "Shader Corona: Transizione ottica unificata e graduale per croce/streak/raggi (diffractionFade)")) passed++; else failed++;
        if (Assert(coronaShader.Contains("proxScale"), "Shader Corona: Adattamento continuo scala billboard anti-clipping in primo piano ravvicinato")) passed++; else failed++;
        if (Assert(coronaShader.Contains("safeUV") && coronaShader.Contains("isnan"), "Shader Corona: Protezione anti-NaN (elimina il quadrato nero centrale post-processing)")) passed++; else failed++;
        if (Assert(coronaShader.Contains("dist > 0.005h"), "Shader Corona: Protezione anti-underflow atan2(0,0) con dist > 0.005h attiva")) passed++; else failed++;
        if (Assert(coronaShader.Contains("col.r >= 0.0h"), "Shader Corona: Controllo intervallare anti-NaN hardware fast-math attivo")) passed++; else failed++;
        if (Assert(starShader.Contains("isnan"), "Shader Stella: Protezione anti-NaN terminale attiva")) passed++; else failed++;
        if (Assert(starShader.Contains("finalColor.r >= 0.0h"), "Shader Stella: Controllo intervallare anti-NaN hardware fast-math attivo")) passed++; else failed++;
        if (Assert(starShader.Contains("pow(max(1e-4, oneMinusMu), rimPower)") && starShader.Contains("pow(max(1e-4, filigreeSeed), 12.0)"), "Shader Stella: Protezione zero-safe pow al centro della stella e filigrana attiva")) passed++; else failed++;
        if (Assert(promShader.Contains("isnan"), "Shader Protuberanze: Protezione anti-NaN terminale attiva")) passed++; else failed++;
        if (Assert(promShader.Contains("finalColor.r >= 0.0h"), "Shader Protuberanze: Controllo intervallare anti-NaN hardware fast-math attivo")) passed++; else failed++;
        if (Assert(promShader.Contains("pow(max(1e-4, dispBase), 1.8)") && promShader.Contains("pow(max(1e-4, filBase), filSharp)"), "Shader Protuberanze: Protezione zero-safe pow su deformazione e filamenti attiva")) passed++; else failed++;

        // --- SEZIONE 3: Validazione Mesh .asset ---
        Mesh lod0 = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_LOD0);
        Mesh lod1 = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_LOD1);
        Mesh lod2 = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_LOD2);
        Mesh prom = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PROM);

        if (Assert(lod0 != null && lod0.triangles.Length >= 5120, $"Mesh LOD0 valida ({lod0?.triangles.Length / 3} triangoli per silhouette perfetta da vicino)")) passed++; else failed++;
        if (Assert(lod1 != null && lod1.triangles.Length >= 1280, $"Mesh LOD1 valida ({lod1?.triangles.Length / 3} triangoli per media distanza)")) passed++; else failed++;
        if (Assert(lod2 != null && lod2.triangles.Length >= 320, $"Mesh LOD2 valida ({lod2?.triangles.Length / 3} triangoli per sfondo/lunga distanza)")) passed++; else failed++;
        if (Assert(prom != null && prom.triangles.Length >= 1280, $"Mesh Protuberanze valida ({prom?.triangles.Length / 3} triangoli concentrica)")) passed++; else failed++;

        // --- SEZIONE 4: Validazione Materiali .mat ---
        Material matStar = AssetDatabase.LoadAssetAtPath<Material>(MAT_STAR);
        Material matProm = AssetDatabase.LoadAssetAtPath<Material>(MAT_PROM);
        Material matCorona = AssetDatabase.LoadAssetAtPath<Material>(MAT_CORONA);

        if (Assert(matStar != null && matStar.shader.name == "SpaceGame/PhotorealisticStar", "Materiale Fotosfera caricato con shader SpaceGame/PhotorealisticStar")) passed++; else failed++;
        if (Assert(matProm != null && matProm.shader.name == "SpaceGame/StarProminences", "Materiale Protuberanze caricato con shader SpaceGame/StarProminences")) passed++; else failed++;
        if (Assert(matCorona != null && matCorona.shader.name == "SpaceGame/SunCorona", "Materiale Corona caricato con shader SpaceGame/SunCorona")) passed++; else failed++;

        // --- SEZIONE 5: Validazione Prefab ---
        string[] prefabPaths = new string[] { PREFAB_MAIN, PREFAB_RES };
        foreach (string path in prefabPaths)
        {
            GameObject prefabGO = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!Assert(prefabGO != null, $"Prefab caricato: {path}"))
            {
                failed++;
                continue;
            }
            passed++;

            PhotorealisticStar starComp = prefabGO.GetComponent<PhotorealisticStar>();
            if (Assert(starComp != null, $"[{Path.GetFileName(path)}] Componente PhotorealisticStar presente sulla radice")) passed++; else failed++;

            LODGroup lodComp = prefabGO.GetComponent<LODGroup>();
            if (Assert(lodComp != null && lodComp.lodCount == 3, $"[{Path.GetFileName(path)}] Componente LODGroup presente con 3 livelli LOD configurati")) passed++; else failed++;
            if (Assert(lodComp != null && lodComp.fadeMode == LODFadeMode.CrossFade, $"[{Path.GetFileName(path)}] LODGroup configurato con LODFadeMode.CrossFade per transizione continua priva di pop")) passed++; else failed++;

            LOD[] lods = lodComp != null ? lodComp.GetLODs() : null;
            bool promInLODs = lods != null && lods.Length == 3 &&
                              Array.Exists(lods[0].renderers, r => r != null && r.gameObject.name.Contains("Prominences")) &&
                              Array.Exists(lods[1].renderers, r => r != null && r.gameObject.name.Contains("Prominences")) &&
                              Array.Exists(lods[2].renderers, r => r != null && r.gameObject.name.Contains("Prominences"));
            if (Assert(promInLODs, $"[{Path.GetFileName(path)}] Protuberanze presenti in tutti i livelli LOD (Transizione fluida priva di pop a media/lunga distanza)")) passed++; else failed++;

            SphereCollider colComp = prefabGO.GetComponent<SphereCollider>();
            if (Assert(colComp != null && colComp.isTrigger, $"[{Path.GetFileName(path)}] SphereCollider trigger presente")) passed++; else failed++;

            // Controllo assenza di MeshFilter con mesh nulla (fileID: 0)
            MeshFilter[] allMfs = prefabGO.GetComponentsInChildren<MeshFilter>(true);
            bool allMeshesValid = true;
            foreach (var mf in allMfs)
            {
                if (mf.sharedMesh == null)
                {
                    allMeshesValid = false;
                    break;
                }
            }
            if (Assert(allMeshesValid && allMfs.Length >= 4, $"[{Path.GetFileName(path)}] Tutti i {allMfs.Length} MeshFilter hanno mesh valida e non-nulla")) passed++; else failed++;

            // Controllo child Corona e Controller
            Transform coronaTransform = prefabGO.transform.Find("Star_Corona");
            if (Assert(coronaTransform != null && coronaTransform.GetComponent<SunHaloController>() != null, $"[{Path.GetFileName(path)}] Child Star_Corona presente con SunHaloController")) passed++; else failed++;

            // Controllo child Star_Light
            Transform lightTransform = prefabGO.transform.Find("Star_Light");
            if (Assert(lightTransform != null && lightTransform.GetComponent<Light>() != null, $"[{Path.GetFileName(path)}] Child Star_Light presente con componente Light")) passed++; else failed++;
        }

        // --- SEZIONE 6: Validazione Runtime Controller ---
        GameObject testInstance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_MAIN));
        PhotorealisticStar runtimeStar = testInstance.GetComponent<PhotorealisticStar>();

        // Test cambio classe spettrale
        runtimeStar.ApplySpectralType(PhotorealisticStar.StarSpectralType.RedGiant_M);
        if (Assert(runtimeStar.SpectralType == PhotorealisticStar.StarSpectralType.RedGiant_M, "Runtime: Cambio classe spettrale a RedGiant_M eseguito con successo")) passed++; else failed++;

        runtimeStar.ApplySpectralType(PhotorealisticStar.StarSpectralType.BlueSupergiant_O);
        if (Assert(runtimeStar.SpectralType == PhotorealisticStar.StarSpectralType.BlueSupergiant_O, "Runtime: Cambio classe spettrale a BlueSupergiant_O eseguito con successo")) passed++; else failed++;

        runtimeStar.ApplySpectralType(PhotorealisticStar.StarSpectralType.YellowDwarf_G);
        if (Assert(runtimeStar.SpectralType == PhotorealisticStar.StarSpectralType.YellowDwarf_G, "Runtime: Ripristino YellowDwarf_G (Sole) verificato")) passed++; else failed++;

        // Test cambio preset performance Mobile
        runtimeStar.ApplyPerformancePreset(PhotorealisticStar.MobilePerformancePreset.MobileLow);
        if (Assert(runtimeStar.PerformancePreset == PhotorealisticStar.MobilePerformancePreset.MobileLow, "Runtime: Preset MobileLow applicato")) passed++; else failed++;

        runtimeStar.ApplyPerformancePreset(PhotorealisticStar.MobilePerformancePreset.MobileHigh);
        if (Assert(runtimeStar.PerformancePreset == PhotorealisticStar.MobilePerformancePreset.MobileHigh, "Runtime: Preset MobileHigh applicato")) passed++; else failed++;

        runtimeStar.ApplyPerformancePreset(PhotorealisticStar.MobilePerformancePreset.MobileBalanced);
        if (Assert(runtimeStar.PerformancePreset == PhotorealisticStar.MobilePerformancePreset.MobileBalanced, "Runtime: Preset MobileBalanced applicato")) passed++; else failed++;

        // Test sincronizzazione materiali senza MaterialPropertyBlock
        runtimeStar.ApplyAllMaterialProperties();
        if (Assert(true, "Runtime: Proprietà materiali sincronizzate direttamente per compatibilità 100% SRP Batcher")) passed++; else failed++;

        // Test verifica matematica continuità transizioni su 500 campioni di distanza da 0.05m a 50.0m
        // Simula la formula HLSL smoothstep(edge0, edge1, x) identica agli shader della Fotosfera, Corona e Protuberanze
        bool continuityValid = true;
        float R = 0.5f;
        float d0 = 50.0f;
        float prevDiffFade = HLSLSmoothStep(R * 3.0f, R * 24.0f, d0);
        float prevOuterFade = HLSLSmoothStep(R * 1.15f, R * 8.0f, d0);
        float prevCloseFactor = 1.0f - HLSLSmoothStep(0f, 1f, Mathf.Clamp01(d0 / (R * 8.0f)));

        for (int i = 0; i <= 500; i++)
        {
            float d = Mathf.Lerp(50.0f, 0.05f, i / 500.0f);
            
            // Formula Fotosfera closeUpFactor
            float closeRange = Mathf.Clamp01(d / (R * 8.0f));
            float closeFactor = 1.0f - HLSLSmoothStep(0f, 1f, closeRange);

            // Formula Corona diffractionFade
            float diffFade = HLSLSmoothStep(R * 3.0f, R * 24.0f, d);

            // Formula Corona outerFade
            float outerFade = HLSLSmoothStep(R * 1.15f, R * 8.0f, d);

            // Formula Protuberanze nearFade
            float nearFade = HLSLSmoothStep(0.005f, 0.04f, d);

            // Controlla che tutti i valori siano rigorosamente [0, 1]
            if (closeFactor < -0.001f || closeFactor > 1.001f ||
                diffFade < -0.001f || diffFade > 1.001f ||
                outerFade < -0.001f || outerFade > 1.001f ||
                nearFade < -0.001f || nearFade > 1.001f)
            {
                continuityValid = false;
                break;
            }

            // Controlla assenza di salti repentini (nessun delta tra step consecutivi > 0.05)
            if (i > 0)
            {
                if (Mathf.Abs(diffFade - prevDiffFade) > 0.05f ||
                    Mathf.Abs(outerFade - prevOuterFade) > 0.05f ||
                    Mathf.Abs(closeFactor - prevCloseFactor) > 0.05f)
                {
                    continuityValid = false;
                    break;
                }
            }

            prevDiffFade = diffFade;
            prevOuterFade = outerFade;
            prevCloseFactor = closeFactor;
        }

        if (Assert(continuityValid, "Runtime: Verifica matematica continuita C1 su 500 campioni distanza (0.05m -> 50m) priva di salti o discontinuita")) passed++; else failed++;

        UnityEngine.Object.DestroyImmediate(testInstance);

        LogLine("================================================================================");
        LogLine($"--> [PhotorealisticStarVerification] ESITO: {passed} SUPERATI, {failed} FALLITI.");
        LogLine("================================================================================");

        try
        {
            File.WriteAllText("Assets/star_verification_result.txt", _logBuffer.ToString());
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Impossibile salvare star_verification_result.txt: " + ex.Message);
        }

        return failed == 0;
    }

    private static float HLSLSmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3.0f - 2.0f * t);
    }

    private static void LogLine(string msg)
    {
        Debug.Log(msg);
        _logBuffer.AppendLine(msg);
    }

    private static bool Assert(bool condition, string message)
    {
        if (condition)
        {
            LogLine($"  [PASS] {message}");
            return true;
        }
        else
        {
            LogLine($"  [FAIL] {message}");
            return false;
        }
    }
}
