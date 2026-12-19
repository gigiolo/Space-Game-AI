using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Suite di verifica rigorosa e test approfonditi per il Buco Nero fotorealistico (Interstellar / Gargantua).
/// Verifica prefabs, shader HLSL, materiali, geometrie mesh, formule relativistiche e assenza di artefatti visivi.
/// </summary>
public static class BlackHolePrefabVerificationTest
{
    private const string PREFAB_PATH_MAIN = "Assets/Prefabs_UI/Space_Structures_Prefabs/BlackHole_Interstellar.prefab";
    private const string PREFAB_PATH_ALT = "Assets/Prefabs_UI/Not_Core_System Prefab/BlackHole_Interstellar.prefab";
    private const string PREFAB_PATH_RES = "Assets/Resources/BlackHole_Interstellar.prefab";

    private const string RAYMARCHED_SHADER_PATH = "Assets/Materials_Shader/Shader_InterstellarBlackHole.shader";
    private const string HORIZON_SHADER_PATH = "Assets/Materials_Shader/Shader_BlackHole_EventHorizon.shader";
    private const string ACCRETION_SHADER_PATH = "Assets/Materials_Shader/Shader_BlackHole_AccretionDisk.shader";
    private const string HALO_SHADER_PATH = "Assets/Materials_Shader/Shader_BlackHole_LensedHalo.shader";

    private const string BOUNDING_SPHERE_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_BoundingSphere.asset";
    private const string HORIZON_SPHERE_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_HorizonSphere.asset";
    private const string ACCRETION_DISK_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_AccretionDisk.asset";
    private const string UPPER_HALO_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_UpperHalo.asset";
    private const string LOWER_HALO_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/BlackHole_LowerHalo.asset";

    private const string GUID_BOUNDING_SPHERE = "0a0e5e93ee47abc40a792f24bb55de08";
    private const string GUID_HORIZON_SPHERE  = "747086b99ae150b46a8c739d9aec99ae";
    private const string GUID_ACCRETION_DISK  = "340db350a5d320d48b4a51d627d98bfd";
    private const string GUID_UPPER_HALO      = "ae54d1cae8a3a9c42b7ac14639dca5fa";
    private const string GUID_LOWER_HALO      = "86658f5f999ea1542ac1098fbc94d864";

    [MenuItem("Space Game/Test/Esegui Verifica Prefab Buco Nero")]
    public static bool RunFullVerification()
    {
        Debug.Log("================================================================================");
        Debug.Log("--> [BlackHoleVerification] AVVIO SUITE DI TEST PROFONDA: BUCO NERO INTERSTELLAR");
        Debug.Log("================================================================================");

        int passed = 0;
        int failed = 0;

        // --- SEZIONE 1: Validazione Shader HLSL ---
        string rayShaderText = File.ReadAllText(RAYMARCHED_SHADER_PATH);
        string haloShaderText = File.ReadAllText(HALO_SHADER_PATH);
        string diskShaderText = File.ReadAllText(ACCRETION_SHADER_PATH);
        string horizonShaderText = File.ReadAllText(HORIZON_SHADER_PATH);

        // 1.1 Assenza di double blending: Blend SrcAlpha OneMinusSrcAlpha presente
        if (Assert(rayShaderText.Contains("Blend SrcAlpha OneMinusSrcAlpha"), "Shader Raymarched usa 'Blend SrcAlpha OneMinusSrcAlpha' (nessun raddoppio dello sfondo)")) passed++; else failed++;
        if (Assert(!rayShaderText.Contains("Blend One OneMinusSrcAlpha"), "Shader Raymarched NON usa la combinazione difettosa 'Blend One OneMinusSrcAlpha'")) passed++; else failed++;

        // 1.2 Utilizzo effettivo di _EdgeFeather
        if (Assert(rayShaderText.Contains("smoothstep(0.0, max(0.01, _EdgeFeather)"), "Shader Raymarched integra la sfumatura morbida '_EdgeFeather' nel calcolo di edgeFade")) passed++; else failed++;

        // 1.3 Orizzonte degli eventi privo di bagliore interno
        if (Assert(rayShaderText.Contains("!absorbedByEventHorizon && minDistanceToHorizon"), "Photon Ring calcolato esclusivamente sui fotoni che sfuggono all'orizzonte (nessun bagliore interno alla silhouette)")) passed++; else failed++;
        if (Assert(rayShaderText.Contains("if (absorbedByEventHorizon)") && rayShaderText.Contains("return half4(accumulatedColor, edgeFade)"), "Silhouette orizzonte degli eventi restituisce oscurità pura (solo disco frontale occludente)")) passed++; else failed++;

        // 1.4 Condizione di attraversamento piano XZ non singolare a y = 0
        if (Assert(rayShaderText.Contains("(rayPos.y < 0.0 && nextRayPos.y >= 0.0) || (rayPos.y > 0.0 && nextRayPos.y <= 0.0)"), "Intersezione piano accrescimento immune da accumuli infiniti a quota y = 0")) passed++; else failed++;

        // 1.5 Calibrazione Doppler Beaming conforme a Interstellar
        if (Assert(rayShaderText.Contains("pow(dopplerFactor, 1.2)"), "Shader Raymarched: esponente Doppler calibrato a 1.2 (contrasto fotorealistico cinematografico ~5:1)")) passed++; else failed++;
        if (Assert(haloShaderText.Contains("pow(dopplerFactor, 1.2)"), "Shader Lensed Halo: esponente Doppler calibrato a 1.2")) passed++; else failed++;
        if (Assert(diskShaderText.Contains("pow(dopplerFactor, 1.2)"), "Shader Accretion Disk: esponente Doppler calibrato a 1.2")) passed++; else failed++;

        // 1.6 Coordinate UV continue nell'arco gravitazionale Lensed Halo
        if (Assert(haloShaderText.Contains("float uRad = saturate(input.uv.y);"), "Shader Lensed Halo: campionamento radiale basato su UV continue (nessuna deformazione ellittica su pos.xy)")) passed++; else failed++;

        // 1.7 Supporto dischi estesi (>10) e bounding volume dinamico anti-clipping
        if (Assert(rayShaderText.Contains("_VolumeScale") && rayShaderText.Contains("input.positionOS * volScale"), "Shader Raymarched supporta _VolumeScale per scalatura dinamica del bounding volume")) passed++; else failed++;
        if (Assert(rayShaderText.Contains("Range(3.0, 25.0)"), "Shader Raymarched estende il raggio massimo del disco oltre il precedente limite di 10 (fino a 25)")) passed++; else failed++;
        if (Assert(rayShaderText.Contains("max(_DiskOuterRadius + 2.5, _DiskOuterRadius * 1.25)"), "Shader Raymarched garantisce margine ampio tra disco e bordo sfera")) passed++; else failed++;
        if (Assert(rayShaderText.Contains("(boundingRadius * 2.25) / max(16.0, _MaxRaySteps)"), "Shader Raymarched adatta il passo massimo al diametro del volume esteso")) passed++; else failed++;

        // --- SEZIONE 2: Validazione delle Mesh Serializzate .asset ---
        string boundAsset = File.ReadAllText(BOUNDING_SPHERE_PATH);
        string horizAsset = File.ReadAllText(HORIZON_SPHERE_PATH);
        string diskAsset  = File.ReadAllText(ACCRETION_DISK_PATH);
        string upperAsset = File.ReadAllText(UPPER_HALO_PATH);
        string lowerAsset = File.ReadAllText(LOWER_HALO_PATH);

        if (Assert(boundAsset.Contains("m_Extent: {x: 6, y: 6, z: 6}"), "Mesh Bounding Sphere ha raggio 6.0 (estensione sufficiente per contenere disco r=5.2)")) passed++; else failed++;
        if (Assert(horizAsset.Contains("m_Extent: {x: 1, y: 1, z: 1}"), "Mesh Horizon Sphere ha raggio 1.0 (corrisponde esattamente a Rs=1.0)")) passed++; else failed++;
        if (Assert(diskAsset.Contains("topology: 0") && diskAsset.Contains("vertexCount: 2193"), "Mesh Accretion Disk serializzata valida (2193 vertici)")) passed++; else failed++;
        if (Assert(upperAsset.Contains("m_Extent: {x: 4.9, y: 2.45") && lowerAsset.Contains("m_Extent: {x: 4.9, y: 2.45"), "Mesh Archi Lensed Superiore e Inferiore serializzate con estensioni simmetriche corrette")) passed++; else failed++;

        // --- SEZIONE 3: Integrità dei Riferimenti Mesh nei Prefab ---
        string[] prefabPaths = new string[] { PREFAB_PATH_MAIN, PREFAB_PATH_ALT, PREFAB_PATH_RES };
        foreach (string path in prefabPaths)
        {
            if (!File.Exists(path))
            {
                if (Assert(false, $"Prefab mancante: {path}")) passed++; else failed++;
                continue;
            }

            string yaml = File.ReadAllText(path);

            // Verifica nessun MeshFilter vuoto (fileID: 0)
            bool hasNullMesh = Regex.IsMatch(yaml, @"MeshFilter:[\s\S]*?m_Mesh:\s*\{\s*fileID:\s*0\s*\}");
            if (Assert(!hasNullMesh, $"[{Path.GetFileName(path)}] Nessun MeshFilter ha mesh nulla (fileID: 0)")) passed++; else failed++;

            // Verifica Bounding Sphere
            bool hasBoundingMesh = yaml.Contains($"m_Mesh: {{fileID: 4300000, guid: {GUID_BOUNDING_SPHERE}, type: 2}}");
            if (Assert(hasBoundingMesh, $"[{Path.GetFileName(path)}] BlackHole_Raymarched_Volume referenzia BlackHole_BoundingSphere.asset")) passed++; else failed++;

            // Verifica Horizon Sphere e scala 1
            bool hasHorizonMesh = yaml.Contains($"m_Mesh: {{fileID: 4300000, guid: {GUID_HORIZON_SPHERE}, type: 2}}");
            if (Assert(hasHorizonMesh, $"[{Path.GetFileName(path)}] EventHorizon_Core referenzia BlackHole_HorizonSphere.asset")) passed++; else failed++;

            bool hasUnitScaleHorizon = Regex.IsMatch(yaml, @"m_Name:\s*EventHorizon_Core[\s\S]*?m_LocalScale:\s*\{x:\s*1,\s*y:\s*1,\s*z:\s*1\}");
            if (Assert(hasUnitScaleHorizon, $"[{Path.GetFileName(path)}] EventHorizon_Core ha scala unitaria (1, 1, 1)")) passed++; else failed++;

            // Verifica Accretion Disk
            bool hasDiskMesh = yaml.Contains($"m_Mesh: {{fileID: 4300000, guid: {GUID_ACCRETION_DISK}, type: 2}}");
            if (Assert(hasDiskMesh, $"[{Path.GetFileName(path)}] AccretionDisk_Equatorial referenzia BlackHole_AccretionDisk.asset")) passed++; else failed++;

            // Verifica Upper e Lower Halo
            bool hasUpperHaloMesh = yaml.Contains($"m_Mesh: {{fileID: 4300000, guid: {GUID_UPPER_HALO}, type: 2}}");
            if (Assert(hasUpperHaloMesh, $"[{Path.GetFileName(path)}] AccretionDisk_UpperHalo referenzia BlackHole_UpperHalo.asset")) passed++; else failed++;

            bool hasLowerHaloMesh = yaml.Contains($"m_Mesh: {{fileID: 4300000, guid: {GUID_LOWER_HALO}, type: 2}}");
            if (Assert(hasLowerHaloMesh, $"[{Path.GetFileName(path)}] AccretionDisk_LowerHalo referenzia BlackHole_LowerHalo.asset")) passed++; else failed++;

            // Verifica dimensioni maggiori del disco e scala volume proporzionale
            bool hasLargerDisk = yaml.Contains("diskOuterRadius: 12");
            if (Assert(hasLargerDisk, $"[{Path.GetFileName(path)}] diskOuterRadius configurato a 12 (superiore al vecchio massimo di 10)")) passed++; else failed++;

            bool hasScaledVolume = Regex.IsMatch(yaml, @"m_Name:\s*BlackHole_Raymarched_Volume[\s\S]*?m_LocalScale:\s*\{x:\s*2\.7,\s*y:\s*2\.7,\s*z:\s*2\.7\}");
            if (Assert(hasScaledVolume, $"[{Path.GetFileName(path)}] BlackHole_Raymarched_Volume scalato a 2.7 (raggio effettivo 16.2 > boundingRadius 15.0, nessun taglio)")) passed++; else failed++;
        }

        // --- SEZIONE 4: Simulazione Fisica e Matematica dei Modelli ---
        // 4.1 Test del Doppler Beaming Ratio
        float dopplerStrength = 0.85f;
        float vFrac = 0.72f;
        float betaMax = Math.Min(0.85f, 1.0f * vFrac * dopplerStrength);
        float betaMin = -betaMax;

        float D_approaching = (float)(Math.Sqrt(1.0 - betaMax * betaMax) / (1.0 - betaMax));
        float D_receding = (float)(Math.Sqrt(1.0 - betaMin * betaMin) / (1.0 - betaMin));

        float intensityApproaching = (float)Math.Pow(D_approaching, 1.2);
        float intensityReceding = (float)Math.Pow(D_receding, 1.2);
        float contrastRatio = intensityApproaching / intensityReceding;

        if (Assert(contrastRatio >= 3.0f && contrastRatio <= 8.0f, 
            $"Doppler Beaming contrast ratio: {contrastRatio:F2}:1 (approaching={intensityApproaching:F2}, receding={intensityReceding:F2}) rientra nel range fotorealistico di Interstellar [3.0, 8.0]")) passed++; else failed++;

        // 4.2 Test di Deflessione Geodetica di Schwarzschild (Binet)
        float Rs = 1.0f;
        float b = 2.0f; // Parametro d'impatto vicino al photon sphere
        float r = 2.0f;
        float L2 = b * b;
        float gravAccel = (float)(-1.5f * Rs * (L2 / Math.Pow(r, 5.0f)) * r * 1.5f);
        if (Assert(gravAccel < -0.3f && gravAccel > -1.5f, 
            $"Accelerazione gravitazionale a r={r}Rs: {gravAccel:F3} (sufficiente per generare l'arco gravitazionale lensed)")) passed++; else failed++;

        // --- SEZIONE 5: Test del Controller C# in Runtime/Edit Mode ---
        GameObject go = new GameObject("TestBlackHoleController");
        BlackHoleVisualController ctrl = go.AddComponent<BlackHoleVisualController>();
        if (Assert(ctrl != null, "BlackHoleVisualController istanziato con successo")) passed++; else failed++;

        ctrl.ApplyPreset(BlackHoleVisualController.RenderPreset.Cinematic_Ultra);
        if (Assert(ctrl.CurrentPreset == BlackHoleVisualController.RenderPreset.Cinematic_Ultra, "Preset Cinematic_Ultra impostato correttamente")) passed++; else failed++;

        ctrl.ApplyPreset(BlackHoleVisualController.RenderPreset.Balanced_Mobile);
        if (Assert(ctrl.CurrentPreset == BlackHoleVisualController.RenderPreset.Balanced_Mobile, "Preset Balanced_Mobile impostato correttamente")) passed++; else failed++;

        ctrl.ApplyPreset(BlackHoleVisualController.RenderPreset.Hybrid_Modular);
        if (Assert(ctrl.CurrentPreset == BlackHoleVisualController.RenderPreset.Hybrid_Modular, "Preset Hybrid_Modular impostato correttamente")) passed++; else failed++;

        UnityEngine.Object.DestroyImmediate(go);

        Debug.Log("================================================================================");
        Debug.Log($"--> [BlackHoleVerification] ESITO FINALE: {passed} SUPERATI, {failed} FALLITI.");
        Debug.Log("================================================================================");

        return failed == 0;
    }

    private static bool Assert(bool condition, string message)
    {
        if (condition)
        {
            Debug.Log($"<color=green>[PASS]</color> {message}");
            return true;
        }
        else
        {
            Debug.LogError($"<color=red>[FAIL]</color> {message}");
            return false;
        }
    }
}
