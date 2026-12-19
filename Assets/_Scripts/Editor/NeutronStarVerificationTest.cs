using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Suite di verifica approfondita per il Prefab 3D della Stella di Neutroni / Pulsar.
/// Controlla compilazione shader HLSL (zero errori), compatibilità SRP Batcher, protezione anti-NaN,
/// integrità matematica delle mesh procedurali (dipolo magnetico, getti conici, LOD),
/// materiali, gerarchia prefab, preset runtime e simulazione continua della rotazione.
/// </summary>
public static class NeutronStarVerificationTest
{
    private static int _passed;
    private static int _failed;
    private static System.Text.StringBuilder _log = new System.Text.StringBuilder();

    [MenuItem("Space Game/Test/Esegui Verifica Prefab Stella di Neutroni (Pulsar)")]
    public static bool RunFullVerification()
    {
        _passed = 0;
        _failed = 0;
        _log.Clear();

        LogLine("================================================================================");
        LogLine("--> [NeutronStarVerification] AVVIO SUITE DI TEST: STELLA DI NEUTRONI (PULSAR)");
        LogLine("================================================================================");

        // 1. Validazione Shader HLSL + compilazione reale Unity
        VerifyShader(NeutronStarSetupTool.SHADER_SURFACE_PATH, NeutronStarSetupTool.SHADER_SURFACE_NAME, true);
        VerifyShader(NeutronStarSetupTool.SHADER_ATMOS_PATH, NeutronStarSetupTool.SHADER_ATMOS_NAME, true);
        VerifyShader(NeutronStarSetupTool.SHADER_JET_PATH, NeutronStarSetupTool.SHADER_JET_NAME, true);
        VerifyShader(NeutronStarSetupTool.SHADER_FIELD_PATH, NeutronStarSetupTool.SHADER_FIELD_NAME, true);
        VerifyShader(NeutronStarSetupTool.SHADER_DISK_PATH, NeutronStarSetupTool.SHADER_DISK_NAME, true);
        VerifyShader(NeutronStarSetupTool.SHADER_HALO_PATH, NeutronStarSetupTool.SHADER_HALO_NAME, true);
        VerifyShader(NeutronStarSetupTool.SHADER_LENS_PATH, NeutronStarSetupTool.SHADER_LENS_NAME, false);
        VerifyShader(NeutronStarSetupTool.SHADER_CORONA_PATH, NeutronStarSetupTool.SHADER_CORONA_NAME, false);

        // 2. Validazione matematica e serializzazione Mesh .asset
        VerifyMesh(NeutronStarSetupTool.MESH_CORE_LOD0_PATH, 2000, 4000);
        VerifyMesh(NeutronStarSetupTool.MESH_CORE_LOD1_PATH, 500, 1000);
        VerifyMesh(NeutronStarSetupTool.MESH_CORE_LOD2_PATH, 150, 300);
        VerifyMesh(NeutronStarSetupTool.MESH_ATMOSPHERE_PATH, 500, 1000);
        VerifyJetMesh(NeutronStarSetupTool.MESH_JET_CORE_PATH, 0.04f, 0.55f);
        VerifyJetMesh(NeutronStarSetupTool.MESH_JET_SHEATH_PATH, 0.08f, 2.0f);
        VerifyDipoleMesh(NeutronStarSetupTool.MESH_FIELD_INNER_PATH, 0.45f, 2.2f);
        VerifyDipoleMesh(NeutronStarSetupTool.MESH_FIELD_OUTER_PATH, 0.45f, 4.0f);
        VerifyMesh(NeutronStarSetupTool.MESH_DISK_PATH, 1500, 3500);
        VerifyMesh(NeutronStarSetupTool.MESH_ARCH_UPPER_PATH, 1000, 1800);
        VerifyMesh(NeutronStarSetupTool.MESH_ARCH_LOWER_PATH, 1000, 1800);

        // 3. Validazione Materiali .mat
        VerifyMaterial(NeutronStarSetupTool.MAT_SURFACE_PATH, NeutronStarSetupTool.SHADER_SURFACE_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_ATMOS_PATH, NeutronStarSetupTool.SHADER_ATMOS_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_JET_CORE_PATH, NeutronStarSetupTool.SHADER_JET_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_JET_SHEATH_PATH, NeutronStarSetupTool.SHADER_JET_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_FIELD_INNER_PATH, NeutronStarSetupTool.SHADER_FIELD_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_FIELD_OUTER_PATH, NeutronStarSetupTool.SHADER_FIELD_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_DISK_PATH, NeutronStarSetupTool.SHADER_DISK_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_HALO_PATH, NeutronStarSetupTool.SHADER_HALO_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_LENS_PATH, NeutronStarSetupTool.SHADER_LENS_NAME);
        VerifyMaterial(NeutronStarSetupTool.MAT_CORONA_PATH, NeutronStarSetupTool.SHADER_CORONA_NAME);

        // 4. Validazione Prefab (sia Space_Structures_Prefabs sia Resources)
        VerifyPrefab(NeutronStarSetupTool.PREFAB_MAIN_PATH);
        VerifyPrefab(NeutronStarSetupTool.PREFAB_RES_PATH);

        // 5. Test runtime controller e simulazione spin
        VerifyControllerRuntime();

        LogLine("================================================================================");
        LogLine($"--> [NeutronStarVerification] ESITO FINALE: {_passed} SUPERATI, {_failed} FALLITI.");
        LogLine("================================================================================");

        try
        {
            File.WriteAllText("Assets/neutron_star_verification_result.txt", _log.ToString());
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Impossibile salvare neutron_star_verification_result.txt: " + ex.Message);
        }

        if (_failed > 0 && Application.isBatchMode)
        {
            EditorApplication.Exit(1);
        }
        return _failed == 0;
    }

    /// <summary>
    /// Entry-point batchmode che rigenera tutto, esegue la suite e termina con exit code 0/1.
    /// </summary>
    public static void BuildAndVerifyBatch()
    {
        NeutronStarSetupTool.BuildAllAssets(true);
        bool ok = RunFullVerification();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    private static void VerifyShader(string path, string expectedName, bool checkAntiNaN)
    {
        Assert(File.Exists(path), $"Shader file esiste: {path}");
        if (!File.Exists(path)) return;

        string text = File.ReadAllText(path);
        Assert(text.Contains($"Shader \"{expectedName}\""), $"Shader dichiara nome esatto '{expectedName}'");
        Assert(text.Contains("CBUFFER_START(UnityPerMaterial)") && text.Contains("CBUFFER_END"), $"[{expectedName}] CBUFFER UnityPerMaterial presente (SRP Batcher)");

        if (checkAntiNaN)
        {
            bool hasPerChannelGuard =
                text.Contains(".r >= 0.0 &&") && text.Contains(".r <= ") &&
                text.Contains(".g >= 0.0 &&") && text.Contains(".g <= ") &&
                text.Contains(".b >= 0.0 &&") && text.Contains(".b <= ");
            bool hasAlphaGuard = !text.Contains("float alpha =") ||
                (text.Contains("alpha >= 0.0 &&") && text.Contains("alpha <= 1.0"));
            Assert(hasPerChannelGuard && hasAlphaGuard, $"[{expectedName}] Protezione anti-NaN / anti-Inf intervallare per singolo canale presente");
        }

        if (expectedName == NeutronStarSetupTool.SHADER_SURFACE_NAME || expectedName == NeutronStarSetupTool.SHADER_ATMOS_NAME)
        {
            Assert(text.Contains("(-0.469, 0.883, 0.0, 0.0)"), $"[{expectedName}] Default _MagneticAxisOS allineato a Quaternion.Euler(0,0,28)*up");
        }
        if (expectedName == NeutronStarSetupTool.SHADER_SURFACE_NAME)
        {
            Assert(!text.Contains("pow((magLat - 0.87)"), $"[{expectedName}] Nessun pow(negativo, 2.0) nell'anello aurorale");
        }

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
        Assert(shader != null, $"[{expectedName}] Asset Shader caricato correttamente");
        if (shader != null)
        {
            bool hasErr = ShaderUtil.ShaderHasError(shader);
            Assert(!hasErr, $"[{expectedName}] Compilazione HLSL senza errori (ShaderHasError == false)");
            ShaderMessage[] messages = ShaderUtil.GetShaderMessages(shader);
            int errCount = 0;
            int warnCount = 0;
            if (messages != null)
            {
                for (int i = 0; i < messages.Length; i++)
                {
                    var sev = messages[i].severity;
                    if (sev == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    {
                        errCount++;
                        LogLine($"    [SHADER ERROR] {expectedName} (L{messages[i].line}): {messages[i].message}");
                    }
                    else if (sev == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Warning)
                    {
                        warnCount++;
                        LogLine($"    [SHADER WARNING] {expectedName} (L{messages[i].line}): {messages[i].message}");
                    }
                }
            }
            Assert(errCount == 0 && warnCount == 0, $"[{expectedName}] ShaderUtil.GetShaderMessages: {errCount} errori, {warnCount} warning");
        }
    }

    private static void VerifyMesh(string path, int minVerts, int minTris)
    {
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        Assert(m != null, $"Mesh caricata: {Path.GetFileName(path)}");
        if (m == null) return;

        string expectedAssetName = Path.GetFileNameWithoutExtension(path);
        Assert(m.name == expectedAssetName, $"[{expectedAssetName}] Nome asset mesh normalizzato = '{m.name}' (atteso '{expectedAssetName}')");

        int tris = m.triangles.Length / 3;
        Assert(m.vertexCount >= minVerts, $"[{m.name}] vertexCount={m.vertexCount} >= {minVerts}");
        Assert(tris >= minTris, $"[{m.name}] triangles={tris} >= {minTris}");

        bool allFinite = true;
        foreach (var v in m.vertices)
        {
            if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z))
            {
                allFinite = false;
                break;
            }
        }
        Assert(allFinite, $"[{m.name}] Tutti i vertici sono finiti (nessun NaN/Inf)");
        Assert(m.normals.Length == m.vertexCount, $"[{m.name}] Normali presenti per ogni vertice ({m.normals.Length})");
        Assert(m.uv.Length == m.vertexCount, $"[{m.name}] Coordinate UV presenti per ogni vertice ({m.uv.Length})");
    }

    private static void VerifyJetMesh(string path, float minBaseRadius, float minTipRadius)
    {
        VerifyMesh(path, 300, 500);
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m == null) return;

        float baseR = 0f, tipR = 0f;
        int baseCount = 0, tipCount = 0;
        var verts = m.vertices;
        var uvs = m.uv;
        for (int i = 0; i < verts.Length; i++)
        {
            float r = Mathf.Sqrt(verts[i].x * verts[i].x + verts[i].z * verts[i].z);
            if (uvs[i].y < 0.001f) { baseR += r; baseCount++; }
            else if (uvs[i].y > 0.999f) { tipR += r; tipCount++; }
        }
        baseR = baseCount > 0 ? baseR / baseCount : 0f;
        tipR = tipCount > 0 ? tipR / tipCount : 0f;
        Assert(baseR >= minBaseRadius && tipR >= minTipRadius && tipR > baseR * 4f,
            $"[{m.name}] Svasatura getto valida (baseR={baseR:F3}, tipR={tipR:F3})");
    }

    private static void VerifyDipoleMesh(string path, float minSurfR, float maxAllowedR)
    {
        VerifyMesh(path, 1500, 2500);
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m == null) return;

        float minR = float.MaxValue;
        float maxR = 0f;
        foreach (var v in m.vertices)
        {
            float r = v.magnitude;
            if (r < minR) minR = r;
            if (r > maxR) maxR = r;
        }
        Assert(minR >= minSurfR * 0.85f && maxR <= maxAllowedR && maxR > minSurfR * 2.5f,
            $"[{m.name}] Raggio archi dipolari coerente (minR={minR:F2}, maxR={maxR:F2})");
        Assert(m.colors.Length == m.vertexCount, $"[{m.name}] Vertex colors presenti per fasi impulsi ({m.colors.Length})");

        // Verifica winding outward-facing per Cull Back (dot(cross(v1-v0, v2-v0), avgNormal) > 0)
        var verts = m.vertices;
        var norms = m.normals;
        var tris = m.triangles;
        int outwardCount = 0;
        int totalTris = tris.Length / 3;
        for (int t = 0; t < tris.Length; t += 3)
        {
            Vector3 v0 = verts[tris[t]];
            Vector3 v1 = verts[tris[t + 1]];
            Vector3 v2 = verts[tris[t + 2]];
            Vector3 avgN = (norms[tris[t]] + norms[tris[t + 1]] + norms[tris[t + 2]]) / 3f;
            Vector3 faceN = Vector3.Cross(v1 - v0, v2 - v0);
            if (Vector3.Dot(faceN, avgN) > 0f) outwardCount++;
        }
        Assert(totalTris > 0 && outwardCount == totalTris,
            $"[{m.name}] Winding tubi dipolari outward-facing ({outwardCount}/{totalTris})");

        // Verifica continuità del frame di trasporto parallelo (nessun twist/snap brusco > 35° tra anelli consecutivi)
        var uvs = m.uv;
        float maxTwistDeg = 0f;
        int twistJumps = 0;
        bool hasPrevRing = false;
        Vector3 prevRingN = Vector3.zero;
        for (int i = 0; i < verts.Length; i++)
        {
            if (Mathf.Abs(uvs[i].y) > 0.0001f) continue;
            if (uvs[i].x <= 0.0001f)
            {
                prevRingN = norms[i];
                hasPrevRing = true;
                continue;
            }
            if (hasPrevRing)
            {
                float ang = Vector3.Angle(prevRingN, norms[i]);
                if (ang > maxTwistDeg) maxTwistDeg = ang;
                if (ang > 35f) twistJumps++;
            }
            prevRingN = norms[i];
            hasPrevRing = true;
        }
        Assert(maxTwistDeg < 35f && twistJumps == 0,
            $"[{m.name}] Continuità frame tubi dipolari (maxTwist={maxTwistDeg:F1}°, salti>35°={twistJumps})");
    }

    private static void VerifyMaterial(string path, string expectedShaderName)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Assert(mat != null, $"Materiale caricato: {Path.GetFileName(path)}");
        if (mat == null) return;

        Assert(mat.shader != null && mat.shader.name == expectedShaderName,
            $"[{mat.name}] Shader assegnato = '{mat.shader?.name}' (atteso '{expectedShaderName}')");
        Assert(mat.shader != null && !string.IsNullOrEmpty(mat.shader.name) && mat.shader.name != "Hidden/InternalErrorShader",
            $"[{mat.name}] Materiale non è vuoto né error shader");

        if (path == NeutronStarSetupTool.MAT_DISK_PATH || path == NeutronStarSetupTool.MAT_HALO_PATH)
        {
            Assert(mat.HasProperty("_InnerRadius") && mat.HasProperty("_OuterRadius") &&
                   mat.HasProperty("_CoreColor") && mat.HasProperty("_EmissionBoost") &&
                   mat.GetFloat("_EmissionBoost") > 0f,
                $"[{mat.name}] Proprietà serializzate valide (_InnerRadius/_OuterRadius/_CoreColor/_EmissionBoost)");
        }
        if (path == NeutronStarSetupTool.MAT_LENS_PATH)
        {
            float innerR = mat.GetFloat("_InnerRadius");
            Assert(innerR > 0.05f,
                $"[{mat.name}] _InnerRadius={innerR:F3} protegge il nucleo stellare da sfocatura OpaqueTexture");
        }
        if (path == NeutronStarSetupTool.MAT_SURFACE_PATH)
            Assert(mat.renderQueue == 2000, $"[{mat.name}] renderQueue esatto = {mat.renderQueue} (atteso 2000)");
        else if (path == NeutronStarSetupTool.MAT_LENS_PATH)
            Assert(mat.renderQueue == 3000, $"[{mat.name}] renderQueue esatto = {mat.renderQueue} (atteso 3000)");
        else if (path == NeutronStarSetupTool.MAT_ATMOS_PATH)
            Assert(mat.renderQueue == 3005, $"[{mat.name}] renderQueue esatto = {mat.renderQueue} (atteso 3005)");
        else if (path == NeutronStarSetupTool.MAT_DISK_PATH)
            Assert(mat.renderQueue == 3010, $"[{mat.name}] renderQueue esatto = {mat.renderQueue} (atteso 3010)");
        else if (path == NeutronStarSetupTool.MAT_FIELD_INNER_PATH || path == NeutronStarSetupTool.MAT_FIELD_OUTER_PATH)
            Assert(mat.renderQueue == 3012, $"[{mat.name}] renderQueue esatto = {mat.renderQueue} (atteso 3012)");
        else if (path == NeutronStarSetupTool.MAT_HALO_PATH)
            Assert(mat.renderQueue == 3014, $"[{mat.name}] renderQueue esatto = {mat.renderQueue} (atteso 3014)");
        else if (path == NeutronStarSetupTool.MAT_JET_CORE_PATH || path == NeutronStarSetupTool.MAT_JET_SHEATH_PATH)
            Assert(mat.renderQueue == 3020, $"[{mat.name}] renderQueue esatto = {mat.renderQueue} (atteso 3020)");
        else if (path == NeutronStarSetupTool.MAT_CORONA_PATH)
        {
            Material lensMat = AssetDatabase.LoadAssetAtPath<Material>(NeutronStarSetupTool.MAT_LENS_PATH);
            Material atmosMat = AssetDatabase.LoadAssetAtPath<Material>(NeutronStarSetupTool.MAT_ATMOS_PATH);
            Material diskMat = AssetDatabase.LoadAssetAtPath<Material>(NeutronStarSetupTool.MAT_DISK_PATH);
            Material fieldMat = AssetDatabase.LoadAssetAtPath<Material>(NeutronStarSetupTool.MAT_FIELD_INNER_PATH);
            Material haloMat = AssetDatabase.LoadAssetAtPath<Material>(NeutronStarSetupTool.MAT_HALO_PATH);
            Material jetMat = AssetDatabase.LoadAssetAtPath<Material>(NeutronStarSetupTool.MAT_JET_CORE_PATH);
            bool orderOk = lensMat != null && atmosMat != null && diskMat != null && fieldMat != null && haloMat != null && jetMat != null
                && lensMat.renderQueue < atmosMat.renderQueue
                && atmosMat.renderQueue < diskMat.renderQueue
                && diskMat.renderQueue < fieldMat.renderQueue
                && fieldMat.renderQueue < haloMat.renderQueue
                && haloMat.renderQueue < jetMat.renderQueue
                && jetMat.renderQueue < mat.renderQueue;
            Assert(mat.renderQueue == 3025 && orderOk,
                $"[{mat.name}] renderQueue esatto = 3025 e ordine trasparenti stretto (Lens {lensMat?.renderQueue} < Atmos {atmosMat?.renderQueue} < Disk {diskMat?.renderQueue} < Field {fieldMat?.renderQueue} < Halo {haloMat?.renderQueue} < Jet {jetMat?.renderQueue} < Corona {mat.renderQueue})");
        }
    }

    private static void VerifyPrefab(string path)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert(prefab != null, $"Prefab caricato: {path}");
        if (prefab == null) return;

        string tag = Path.GetFileName(path);
        Assert(prefab.GetComponent<NeutronStarVisualController>() != null, $"[{tag}] Controller NeutronStarVisualController presente");

        LODGroup lg = prefab.GetComponent<LODGroup>();
        Assert(lg != null && lg.lodCount == 3 && lg.fadeMode == LODFadeMode.CrossFade, $"[{tag}] LODGroup 3 livelli con CrossFade");

        SphereCollider sc = prefab.GetComponent<SphereCollider>();
        Assert(sc != null && sc.isTrigger, $"[{tag}] SphereCollider trigger presente");

        string[] requiredPaths =
        {
            "Spin_Pivot",
            "Spin_Pivot/NeutronStar_Core_LOD0",
            "Spin_Pivot/NeutronStar_Core_LOD1",
            "Spin_Pivot/NeutronStar_Core_LOD2",
            "Spin_Pivot/NeutronStar_Atmosphere",
            "Spin_Pivot/Magnetic_Axis_Pivot",
            "Spin_Pivot/Magnetic_Axis_Pivot/PulsarJet_North_Core",
            "Spin_Pivot/Magnetic_Axis_Pivot/PulsarJet_North_Sheath",
            "Spin_Pivot/Magnetic_Axis_Pivot/PulsarJet_South_Core",
            "Spin_Pivot/Magnetic_Axis_Pivot/PulsarJet_South_Sheath",
            "Spin_Pivot/Magnetic_Axis_Pivot/MagneticField_Inner",
            "Spin_Pivot/Magnetic_Axis_Pivot/MagneticField_Outer",
            "NeutronStar_AccretionDisk",
            "NeutronStar_LensedHalo_Upper",
            "NeutronStar_LensedHalo_Lower",
            "NeutronStar_GravitationalLens",
            "NeutronStar_Corona",
            "NeutronStar_Light"
        };

        foreach (string childPath in requiredPaths)
        {
            Assert(prefab.transform.Find(childPath) != null, $"[{tag}] Child '{childPath}' presente");
        }

        // Nessun MeshFilter con mesh nulla
        MeshFilter[] mfs = prefab.GetComponentsInChildren<MeshFilter>(true);
        bool allMeshesOk = mfs.Length >= 13;
        foreach (var mf in mfs)
        {
            if (mf.sharedMesh == null) { allMeshesOk = false; break; }
        }
        Assert(allMeshesOk, $"[{tag}] Tutti i {mfs.Length} MeshFilter hanno mesh valida");

        // Nessun Renderer con materiale nullo o error shader
        Renderer[] rends = prefab.GetComponentsInChildren<Renderer>(true);
        bool allMatsOk = rends.Length >= 13;
        foreach (var r in rends)
        {
            if (r.sharedMaterial == null || r.sharedMaterial.shader == null ||
                string.IsNullOrEmpty(r.sharedMaterial.shader.name) ||
                r.sharedMaterial.shader.name == "Hidden/InternalErrorShader")
            {
                allMatsOk = false;
                break;
            }
        }
        Assert(allMatsOk, $"[{tag}] Tutti i {rends.Length} Renderer hanno materiale/shader valido");

        // Verifica assenza di Collider fisici solidi sui figli decorativi
        Collider[] allCols = prefab.GetComponentsInChildren<Collider>(true);
        Assert(allCols.Length == 1 && allCols[0].isTrigger, $"[{tag}] Un solo collider (trigger sulla radice), nessun collider residuo sui figli");
    }

    private static void VerifyControllerRuntime()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NeutronStarSetupTool.PREFAB_MAIN_PATH);
        if (prefab == null)
        {
            Assert(false, "Runtime: Prefab sorgente mancante");
            return;
        }

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        NeutronStarVisualController ctrl = inst.GetComponent<NeutronStarVisualController>();
        Assert(ctrl != null, "Runtime: Istanza prefab ha NeutronStarVisualController");

        // Test tutti i preset astrofisici
        ctrl.ApplyPulsarPreset(NeutronStarVisualController.PulsarPreset.Magnetar);
        Assert(ctrl.CurrentPreset == NeutronStarVisualController.PulsarPreset.Magnetar, "Runtime: Preset Magnetar applicato");

        ctrl.ApplyPulsarPreset(NeutronStarVisualController.PulsarPreset.ClassicPulsar);
        Assert(ctrl.CurrentPreset == NeutronStarVisualController.PulsarPreset.ClassicPulsar && !ctrl.AccretionDiskEnabled,
            "Runtime: Preset ClassicPulsar disabilita il disco di accrescimento");

        ctrl.ApplyPulsarPreset(NeutronStarVisualController.PulsarPreset.AccretingXRayPulsar);
        Assert(ctrl.CurrentPreset == NeutronStarVisualController.PulsarPreset.AccretingXRayPulsar && ctrl.AccretionDiskEnabled,
            "Runtime: Preset AccretingXRayPulsar riabilita il disco di accrescimento");

        ctrl.ApplyPulsarPreset(NeutronStarVisualController.PulsarPreset.MillisecondPulsar);
        Assert(ctrl.CurrentPreset == NeutronStarVisualController.PulsarPreset.MillisecondPulsar, "Runtime: Ripristino MillisecondPulsar");

        // Test quality presets e visibilità gerarchia
        Transform outerField = inst.transform.Find("Spin_Pivot/Magnetic_Axis_Pivot/MagneticField_Outer");
        Transform lens = inst.transform.Find("NeutronStar_GravitationalLens");
        ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Lightweight);
        Assert(outerField != null && !outerField.gameObject.activeSelf && lens != null && !lens.gameObject.activeSelf,
            "Runtime: QualityPreset Lightweight disabilita layer secondari pesanti");

        ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Balanced_Mobile);
        Assert(outerField != null && outerField.gameObject.activeSelf && lens != null && !lens.gameObject.activeSelf,
            "Runtime: QualityPreset Balanced_Mobile riabilita linee magnetiche esterne e mantiene lente disabilitata");

        bool supportsLensTex = NeutronStarVisualController.ActivePipelineSupportsLensTextures();
        ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Cinematic_Ultra);
        Assert(lens != null && lens.gameObject.activeSelf == supportsLensTex,
            $"Runtime: QualityPreset Cinematic_Ultra rispetta supporto texture URP per lente gravitazionale (active={lens != null && lens.gameObject.activeSelf}, atteso={supportsLensTex})");

        var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        Assert(urpAsset != null, "Runtime: Pipeline attiva è UniversalRenderPipelineAsset (necessaria per verificare guard lente)");
        if (urpAsset != null)
        {
            bool savedOpaque = urpAsset.supportsCameraOpaqueTexture;
            bool savedDepth = urpAsset.supportsCameraDepthTexture;
            bool wasDirty = EditorUtility.IsDirty(urpAsset);
            var updateMethod = typeof(NeutronStarVisualController).GetMethod("Update",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            try
            {
                urpAsset.supportsCameraOpaqueTexture = false;
                urpAsset.supportsCameraDepthTexture = true;
                ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Cinematic_Ultra);
                Assert(lens != null && !lens.gameObject.activeSelf,
                    "Runtime: Guard disabilita lente gravitazionale senza OpaqueTexture");

                urpAsset.supportsCameraOpaqueTexture = true;
                urpAsset.supportsCameraDepthTexture = false;
                ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Cinematic_Ultra);
                Assert(lens != null && !lens.gameObject.activeSelf,
                    "Runtime: Guard disabilita lente gravitazionale senza DepthTexture");

                urpAsset.supportsCameraOpaqueTexture = true;
                urpAsset.supportsCameraDepthTexture = true;
                ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Cinematic_Ultra);
                Assert(lens != null && lens.gameObject.activeSelf,
                    "Runtime: Guard abilita lente gravitazionale con OpaqueTexture e DepthTexture attive");

                urpAsset.supportsCameraOpaqueTexture = false;
                urpAsset.supportsCameraDepthTexture = false;
                ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Cinematic_Ultra);
                Assert(lens != null && !lens.gameObject.activeSelf,
                    "Runtime: Guard disabilita lente gravitazionale quando mancano entrambe le texture URP");

                // Test guard live in Update() senza chiamare ApplyQualityPreset
                Assert(updateMethod != null, "Runtime: Metodo Update() trovato per test live-switch URP");
                if (updateMethod != null)
                {
                    urpAsset.supportsCameraOpaqueTexture = true;
                    urpAsset.supportsCameraDepthTexture = true;
                    updateMethod.Invoke(ctrl, null);
                    Assert(lens != null && lens.gameObject.activeSelf,
                        "Runtime: Update() riabilita lente gravitazionale quando entrambe le texture URP tornano attive");

                    urpAsset.supportsCameraOpaqueTexture = false;
                    updateMethod.Invoke(ctrl, null);
                    Assert(lens != null && !lens.gameObject.activeSelf,
                        "Runtime: Update() disabilita lente gravitazionale quando OpaqueTexture viene disattivata live");
                }
            }
            finally
            {
                urpAsset.supportsCameraOpaqueTexture = savedOpaque;
                urpAsset.supportsCameraDepthTexture = savedDepth;
                if (!wasDirty) EditorUtility.ClearDirty(urpAsset);
                ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Cinematic_Ultra);
            }

            // Test live switch reale tra Mobile_RPAsset e PC_RPAsset via QualitySettings.renderPipeline
            var mobileAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            var pcAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (mobileAsset != null && pcAsset != null && updateMethod != null)
            {
                RenderPipelineAsset savedQualityRp = QualitySettings.renderPipeline;
                try
                {
                    QualitySettings.renderPipeline = mobileAsset;
                    updateMethod.Invoke(ctrl, null);
                    Assert(lens != null && !lens.gameObject.activeSelf,
                        "Runtime: Switch live a Mobile_RPAsset disabilita lente gravitazionale anche in Cinematic_Ultra");

                    QualitySettings.renderPipeline = pcAsset;
                    updateMethod.Invoke(ctrl, null);
                    Assert(lens != null && lens.gameObject.activeSelf,
                        "Runtime: Switch live a PC_RPAsset riabilita lente gravitazionale in Cinematic_Ultra");
                }
                finally
                {
                    QualitySettings.renderPipeline = savedQualityRp;
                    ctrl.ApplyQualityPreset(NeutronStarVisualController.QualityPreset.Cinematic_Ultra);
                }
            }
        }

        // Test obliquità, clamp limite [0, 80] e sincronizzazione shader MPB
        ctrl.SetMagneticObliquity(120f);
        Assert(Mathf.Approximately(ctrl.MagneticObliquity, 80f), "Runtime: Obliquità magnetica clampata al massimo di 80°");
        ctrl.SetMagneticObliquity(-15f);
        Assert(Mathf.Approximately(ctrl.MagneticObliquity, 0f), "Runtime: Obliquità magnetica clampata al minimo di 0°");
        ctrl.SetMagneticObliquity(28f);

        Renderer coreLod0 = inst.transform.Find("Spin_Pivot/NeutronStar_Core_LOD0")?.GetComponent<Renderer>();
        Renderer diskRend = inst.transform.Find("NeutronStar_AccretionDisk")?.GetComponent<Renderer>();
        MaterialPropertyBlock checkMpb = new MaterialPropertyBlock();
        Vector4 expectedMagAxis = (Quaternion.Euler(0f, 0f, 28f) * Vector3.up).normalized;
        if (coreLod0 != null) coreLod0.GetPropertyBlock(checkMpb);
        Vector4 actualMagAxis = checkMpb.GetVector("_MagneticAxisOS");
        Assert(coreLod0 != null && Vector3.Distance(actualMagAxis, expectedMagAxis) < 0.01f,
            $"Runtime: _MagneticAxisOS sincronizzato sul core ({actualMagAxis.x:F3}, {actualMagAxis.y:F3}, {actualMagAxis.z:F3})");

        // Test simulazione spin continuo su 200 frame (verifica wrap [0, 360), fase disco e assenza di NaN)
        bool spinOk = true;
        Transform spinPivot = inst.transform.Find("Spin_Pivot");
        for (int i = 0; i < 200; i++)
        {
            ctrl.SimulateSpinStep(0.016f);
            float a = ctrl.CurrentSpinAngleDeg;
            if (float.IsNaN(a) || float.IsInfinity(a) || a < 0f || a >= 360f)
            {
                spinOk = false;
                break;
            }
        }
        Assert(spinOk && spinPivot != null, "Runtime: Simulazione spin continua (200 frame) senza NaN e con wrap [0, 360)");

        MaterialPropertyBlock diskMpb = new MaterialPropertyBlock();
        if (diskRend != null) diskRend.GetPropertyBlock(diskMpb);
        float sweepPhase = diskMpb.GetFloat("_MagneticSweepPhase");
        Assert(diskRend != null && !float.IsNaN(sweepPhase) && !float.IsInfinity(sweepPhase),
            $"Runtime: _MagneticSweepPhase finito sul disco ({sweepPhase:F3} rad)");

        UnityEngine.Object.DestroyImmediate(inst);
    }

    private static void LogLine(string msg)
    {
        Debug.Log(msg);
        _log.AppendLine(msg);
    }

    private static void Assert(bool cond, string msg)
    {
        if (cond)
        {
            _passed++;
            LogLine($"  [PASS] {msg}");
        }
        else
        {
            _failed++;
            LogLine($"  [FAIL] {msg}");
        }
    }
}
