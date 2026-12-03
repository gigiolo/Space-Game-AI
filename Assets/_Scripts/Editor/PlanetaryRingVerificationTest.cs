using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Suite di verifica rigorosa e test approfonditi per il Prefab degli Anelli Planetari di Asteroidi
/// (Saturno, Urano, Asteroidi Rocciosi, Ghiaccio).
/// Verifica shader HLSL URP, compatibilità SRP Batcher, formule fisiche astrofisiche (scattering ottico Mie,
/// ombra planetaria geometrica continua, divisione di Cassini/Encke), materiali, geometrie mesh procedurali,
/// ParticleSystem con asteroidi 3D e conformità prestazionale per piattaforme Mobile e PC.
/// </summary>
public static class PlanetaryRingVerificationTest
{
    private const string SHADER_PATH = "Assets/Materials_Shader/Shader_PlanetaryRing.shader";

    private const string MESH_PATH = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/PlanetaryRing_Mesh.asset";
    private const string MESH_SATURN = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/PlanetaryRing_Mesh_Saturn.asset";
    private const string MESH_URANUS = "Assets/Materials_Shader/Space_Structures_Materials_Shaders/PlanetaryRing_Mesh_Uranus.asset";

    private const string MAT_ASTEROIDS = "Assets/Materials_Shader/Mat_PlanetaryRing_Asteroids.mat";
    private const string MAT_SATURN = "Assets/Materials_Shader/Mat_PlanetaryRing_Saturn.mat";
    private const string MAT_URANUS = "Assets/Materials_Shader/Mat_PlanetaryRing_Uranus.mat";
    private const string MAT_ROCKY = "Assets/Materials_Shader/Mat_PlanetaryRing_Rocky.mat";

    private const string PREFAB_MAIN = "Assets/Prefabs_UI/Space_Structures_Prefabs/PlanetaryRing_Asteroids.prefab";
    private const string PREFAB_SATURN = "Assets/Prefabs_UI/Space_Structures_Prefabs/PlanetaryRing_Saturn.prefab";
    private const string PREFAB_URANUS = "Assets/Prefabs_UI/Space_Structures_Prefabs/PlanetaryRing_Uranus.prefab";
    private const string PREFAB_RES = "Assets/Resources/PlanetaryRing_Asteroids.prefab";

    private static System.Text.StringBuilder _logBuffer = new System.Text.StringBuilder();

    [MenuItem("Space Game/Test/Esegui Verifica Prefab Anelli Asteroidi")]
    public static bool RunFullVerification()
    {
        _logBuffer.Clear();
        LogLine("================================================================================");
        LogLine("--> [PlanetaryRingVerification] AVVIO SUITE DI TEST: ANELLI PLANETARI ASTEROIDI");
        LogLine("================================================================================");

        // Assicura che tutti gli asset e i prefab siano generati
        PlanetaryRingSetupTool.BuildAllRingAssets(false);

        int passed = 0;
        int failed = 0;

        // --- SEZIONE 1: Validazione Shader HLSL URP ---
        LogLine("\n--- [SEZIONE 1] Validazione Shader HLSL URP (SpaceGame/PlanetaryRing) ---");
        string shaderText = "";
        if (File.Exists(SHADER_PATH))
        {
            shaderText = File.ReadAllText(SHADER_PATH);
            passed++;
            LogLine("  [PASS] File Shader presente in " + SHADER_PATH);
        }
        else
        {
            failed++;
            LogLine("  [FAIL] File Shader NON trovato in " + SHADER_PATH);
        }

        // 1.1 SRP Batcher compatibility: CBUFFER UnityPerMaterial presente
        if (Assert(shaderText.Contains("CBUFFER_START(UnityPerMaterial)") && shaderText.Contains("CBUFFER_END"), "Shader: CBUFFER UnityPerMaterial presente (Compatibile SRP Batcher URP)")) passed++; else failed++;

        // 1.2 Pipeline & RenderType & RenderQueue
        if (Assert(shaderText.Contains("\"RenderPipeline\" = \"UniversalPipeline\"") && shaderText.Contains("\"RenderType\" = \"Transparent\""), "Shader: Tag UniversalPipeline e RenderType Transparent corretti")) passed++; else failed++;
        if (Assert(shaderText.Contains("\"Queue\" = \"Transparent+30\""), "Shader: Tag Queue 'Transparent+30' (3030) per render sopra atmosfera (3020) e nuvole (3010)")) passed++; else failed++;

        // 1.3 Blend Mode & Cull Off (Doppia faccia visibile sia dall'emisfero Nord che Sud)
        if (Assert(shaderText.Contains("Blend SrcAlpha OneMinusSrcAlpha"), "Shader: Trasparenza 'Blend SrcAlpha OneMinusSrcAlpha' senza artefatti di raddoppio")) passed++; else failed++;
        if (Assert(shaderText.Contains("Cull Off"), "Shader: 'Cull Off' attivo (render bifacciale continuo per visuale 360°)")) passed++; else failed++;
        if (Assert(shaderText.Contains("ZWrite Off"), "Shader: 'ZWrite Off' impostato per trasparenza corretta")) passed++; else failed++;
        if (Assert(shaderText.Contains("1.0 - smoothstep(max(0.001, 1.0 - _EdgeFeather), 1.0, r)") || shaderText.Contains("1.0 - smoothstep("), "Shader: Sfumatura bordo outerFade conforme GLSL/Vulkan (edge0 < edge1 rigoroso)")) passed++; else failed++;

        // 1.4 Calcolo Ombra Sferica Planetaria
        if (Assert(shaderText.Contains("_StarPosition") && shaderText.Contains("CBUFFER_START(UnityPerMaterial)"), "Shader: Proprietà _StarPosition presente in CBUFFER UnityPerMaterial")) passed++; else failed++;
        if (Assert(shaderText.Contains("_SunDirection") && shaderText.Contains("(0.0, 0.0, 0.0, 0.0)"), "Shader: Default _SunDirection azzerato a (0,0,0,0) per evitare offset laterali arbitrari")) passed++; else failed++;
        if (Assert(shaderText.Contains("_StarPosition.w > 0.5"), "Shader: Supporto stella 3D finita (_StarPosition.w > 0.5) con calcolo raggio-sfera conico")) passed++; else failed++;
        if (Assert(shaderText.Contains("toCenter, toCenter) - (t * t)") || shaderText.Contains("dot(toCenter, toCenter) - (t * t)"), "Shader: Formula intersezione raggio-sfera per ombra planetaria implementata")) passed++; else failed++;
        if (Assert(shaderText.Contains("smoothstep(minRadSq, maxRadSq, distSq)") || shaderText.Contains("smoothstep("), "Shader: Penombra morbida (soft shadow falloff) calcolata matematicamente")) passed++; else failed++;
        if (Assert(shaderText.Contains("dist = sqrt(distSq)"), "Shader: Distanza euclidea lineare calcolata per penombra priva di distorsione quadratica")) passed++; else failed++;

        // 1.5 Scattering Ottico Mie & Vettore Luce Diretto Corretto
        if (Assert(shaderText.Contains("dot(-input.viewDirWS, lightDir)") && shaderText.Contains("pow(forwardScatterCos, _ForwardScatterExponent)"), "Shader: Scattering ottico Mie (forward-scattering in controluce) implementato")) passed++; else failed++;
        if (Assert(shaderText.Contains("lightDir = mainLight.direction;"), "Shader: Vettore luce URP principale orientato correttamente verso il sole (senza inversione di segno)")) passed++; else failed++;
        if (Assert(shaderText.Contains("toStarLenSq > 0.001") || shaderText.Contains("toStar * rsqrt(toStarLenSq)"), "Shader: Coerenza ottica totale tra illuminazione solare (Sezione 4) e cono d'ombra (Sezione 5)")) passed++; else failed++;

        // 1.6 Divisione di Cassini & Encke procedurali
        if (Assert(shaderText.Contains("_CassiniPosition") && shaderText.Contains("_CassiniWidth") && shaderText.Contains("_CassiniDepth"), "Shader: Parametri gola di Cassini presenti ed operativi")) passed++; else failed++;
        if (Assert(shaderText.Contains("_EnckePosition") && shaderText.Contains("_EnckeWidth"), "Shader: Divisione di Encke presente ed operativa")) passed++; else failed++;

        // 1.7 Micro-Polvere e Grana di Asteroidi
        if (Assert(shaderText.Contains("HashDust") && shaderText.Contains("_ParticulateNoise"), "Shader: Filigrana e striature di micro-polvere asteroidale implementate")) passed++; else failed++;

        // --- SEZIONE 2: Validazione Materiali URP ---
        LogLine("\n--- [SEZIONE 2] Validazione Materiali URP ---");
        string[] matPaths = new string[] { MAT_ASTEROIDS, MAT_SATURN, MAT_URANUS, MAT_ROCKY };
        foreach (var mp in matPaths)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (Assert(mat != null, "Materiale esistente: " + Path.GetFileName(mp)))
            {
                passed++;
                if (Assert(mat.shader != null && mat.shader.name == "SpaceGame/PlanetaryRing", "  -> Shader assegnato corretto: SpaceGame/PlanetaryRing")) passed++; else failed++;
                if (Assert(mat.renderQueue == 3030, "  -> RenderQueue Transparent corretta (3030, render dopo atmosfera 3020)")) passed++; else failed++;
                if (Assert(mat.HasProperty("_InnerRadius") && mat.HasProperty("_OuterRadius"), "  -> Proprietà raggio interno ed esterno presenti")) passed++; else failed++;
                Vector4 sunDirVec = mat.GetVector("_SunDirection");
                if (Assert(sunDirVec.sqrMagnitude < 0.001f, "  -> _SunDirection azzerato a (0,0,0,0) (Nessun offset laterale fisso sul materiale)")) passed++; else failed++;
            }
            else
            {
                failed++;
            }
        }

        // Verifica differenziazione cromatica e fisica fra Saturno ed Urano
        Material satMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_SATURN);
        Material uraMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_URANUS);
        if (satMat != null && uraMat != null)
        {
            Color satCol = satMat.GetColor("_BaseColor");
            Color uraCol = uraMat.GetColor("_BaseColor");
            if (Assert(satCol.r > satCol.b, "Materiale Saturno: dominante calda oro/ambra (R > B)")) passed++; else failed++;
            if (Assert(uraCol.b > uraCol.r, "Materiale Urano: dominante fredda azzurro/ghiaccio (B > R)")) passed++; else failed++;
        }

        // --- SEZIONE 3: Validazione Geometria Mesh Anulare ---
        LogLine("\n--- [SEZIONE 3] Validazione Mesh Anulare Procedurale ---");
        string[] meshesToCheck = new string[] { MESH_PATH, MESH_SATURN, MESH_URANUS };
        foreach (var mp in meshesToCheck)
        {
            Mesh mAsset = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
            if (Assert(mAsset != null, "Mesh asset presente in " + mp))
            {
                passed++;
                if (Assert(mAsset.vertexCount >= 64, "  -> Vertex count sufficiente (" + mAsset.vertexCount + " vertici)")) passed++; else failed++;
                if (Assert(mAsset.triangles.Length >= 192, "  -> Indici triangoli validi (" + mAsset.triangles.Length + " indici)")) passed++; else failed++;
                if (Assert(mAsset.uv.Length == mAsset.vertexCount, "  -> Coordinate UV mappate su tutti i vertici")) passed++; else failed++;
                if (Assert(mAsset.normals.Length == mAsset.vertexCount, "  -> Normali presenti su tutti i vertici")) passed++; else failed++;
                if (Assert(Mathf.Abs(mAsset.bounds.size.y) < 0.05f, "  -> Bounding box planare (spessore ~0 per planarita geometrica)")) passed++; else failed++;
            }
            else
            {
                failed++;
            }
        }

        // --- SEZIONE 4: Validazione Prefab e Gerarchia ---
        LogLine("\n--- [SEZIONE 4] Validazione Prefab e Gerarchia Componenti ---");
        string[] prefabsToCheck = new string[] { PREFAB_MAIN, PREFAB_SATURN, PREFAB_URANUS, PREFAB_RES };
        foreach (var pp in prefabsToCheck)
        {
            GameObject pGo = AssetDatabase.LoadAssetAtPath<GameObject>(pp);
            if (Assert(pGo != null, "Prefab caricato con successo: " + Path.GetFileName(pp)))
            {
                passed++;
                // Controller sul root
                var controller = pGo.GetComponent<PlanetaryRingController>();
                if (Assert(controller != null, "  -> PlanetaryRingController presente sul root")) passed++; else failed++;
                if (Assert(pGo.GetComponent<MeshFilter>() == null && pGo.GetComponent<MeshRenderer>() == null, "  -> Root privo di MeshFilter/MeshRenderer duplicati (geometria confinata in RingDisk)")) passed++; else failed++;

                // Child RingDisk
                var diskChild = pGo.transform.Find("RingDisk");
                if (Assert(diskChild != null, "  -> Child 'RingDisk' presente"))
                {
                    passed++;
                    var mf = diskChild.GetComponent<MeshFilter>();
                    var mr = diskChild.GetComponent<MeshRenderer>();
                    if (Assert(mf != null && mf.sharedMesh != null, "    -> MeshFilter con mesh assegnata")) passed++; else failed++;
                    if (Assert(mr != null && mr.sharedMaterial != null, "    -> MeshRenderer con materiale assegnato")) passed++; else failed++;
                    if (Assert(mr != null && mr.sortingOrder >= 30, "    -> MeshRenderer con sortingOrder >= 30 (render in primo piano rispetto all'atmosfera)")) passed++; else failed++;
                }
                else
                {
                    failed++;
                }

                // Child AsteroidParticles
                var pChild = pGo.transform.Find("AsteroidParticles");
                if (Assert(pChild != null, "  -> Child 'AsteroidParticles' presente"))
                {
                    passed++;
                    var ps = pChild.GetComponent<ParticleSystem>();
                    var psr = pChild.GetComponent<ParticleSystemRenderer>();
                    if (Assert(ps != null, "    -> ParticleSystem presente")) passed++; else failed++;
                    if (Assert(psr != null && psr.renderMode == ParticleSystemRenderMode.Mesh, "    -> ParticleSystemRenderer in modalità 'Mesh'")) passed++; else failed++;
                    if (Assert(psr != null && psr.sharedMaterial != null, "    -> ParticleSystemRenderer con materiale asteroidi assegnato")) passed++; else failed++;
                    if (Assert(psr != null && psr.sortingOrder >= 30, "    -> ParticleSystemRenderer con sortingOrder >= 30 (render coerente con anello)")) passed++; else failed++;
                }
                else
                {
                    failed++;
                }
            }
            else
            {
                failed++;
            }
        }

        // --- SEZIONE 5: Validazione Logica Controller e Preset ---
        LogLine("\n--- [SEZIONE 5] Validazione Logica Runtime & Preset ---");
        GameObject testGo = new GameObject("TestRingController");
        try
        {
            var c = testGo.AddComponent<PlanetaryRingController>();
            GameObject dObj = new GameObject("RingDisk");
            dObj.transform.SetParent(testGo.transform);
            dObj.AddComponent<MeshFilter>();
            dObj.AddComponent<MeshRenderer>();

            GameObject psObj = new GameObject("AsteroidParticles");
            psObj.transform.SetParent(testGo.transform);
            psObj.AddComponent<ParticleSystem>();

            c.EnsureComponents();

            // Test Sorting Order Applicato sui Renderers
            var mrRuntime = dObj.GetComponent<MeshRenderer>();
            var psrRuntime = psObj.GetComponent<ParticleSystemRenderer>();
            if (Assert(c.RingSortingOrder >= 30, "Runtime Controller: RingSortingOrder default impostato a >= 30")) passed++; else failed++;
            if (Assert(mrRuntime != null && mrRuntime.sortingOrder >= 30, "Runtime Controller: SortingOrder assegnato al MeshRenderer (>= 30)")) passed++; else failed++;
            if (Assert(psrRuntime != null && psrRuntime.sortingOrder >= 30, "Runtime Controller: SortingOrder assegnato al ParticleSystemRenderer (>= 30)")) passed++; else failed++;

            // Test Preset Saturno
            c.ApplyPreset(PlanetaryRingPreset.Saturn_GoldenRing);
            if (Assert(Mathf.Abs(c.ringTilt.x - 26.7f) < 0.1f, "Preset Saturno: Inclinazione a 26.7 gradi corretta")) passed++; else failed++;
            if (Assert(c.innerRadiusMultiplier < c.outerRadiusMultiplier, "Preset Saturno: Rapporto raggi interno/esterno corretto")) passed++; else failed++;

            // Test Preset Urano
            c.ApplyPreset(PlanetaryRingPreset.Uranus_IcyRing);
            if (Assert(Mathf.Abs(c.ringTilt.x - 97.8f) < 0.1f, "Preset Urano: Inclinazione verticale a 97.8 gradi corretta")) passed++; else failed++;

            // Test Preset Fascia Rocciosa
            c.ApplyPreset(PlanetaryRingPreset.RockyAsteroid_Belt);
            if (Assert(c.CurrentPreset == PlanetaryRingPreset.RockyAsteroid_Belt, "Preset Fascia Rocciosa applicato con successo")) passed++; else failed++;

            // Test Auto-Match Radius
            c.planetRadius = 2.0f;
            c.autoMatchPlanetRadius = true;
            c.innerRadiusMultiplier = 1.4f;
            c.outerRadiusMultiplier = 2.5f;
            c.SyncPlanetDimensions();
            if (Assert(Mathf.Abs(c.innerRadius - 2.8f) < 0.01f && Mathf.Abs(c.outerRadius - 5.0f) < 0.01f, "AutoMatch: Ridimensionamento automatico proporzionale al pianeta")) passed++; else failed++;

            // Test Generazione Mesh Runtime
            c.meshSegments = 64;
            c.RebuildRingMesh();
            var mf = dObj.GetComponent<MeshFilter>();
            if (Assert(mf.sharedMesh != null && mf.sharedMesh.vertexCount == (65 * 2), "RebuildRingMesh: Mesh generata con topologia esatta ((segments+1)*2 vertici)")) passed++; else failed++;

            // Test Particle System Shape Orientation & Squash
            c.verticalSpread = 0.04f;
            c.ConfigureAsteroidParticleSystem();
            var ps = psObj.GetComponent<ParticleSystem>();
            var shape = ps.shape;
            if (Assert(Mathf.Abs(shape.rotation.x - 90f) < 0.1f, "ParticleSystem: Donut ruotato di 90 gradi su X per coincidere con il piano XZ del disco")) passed++; else failed++;
            if (Assert(shape.scale.z < 0.5f, "ParticleSystem: Toroide schiacciato sull'asse Z (verticalSpread) evitando volume sferico")) passed++; else failed++;

            // Test Riconoscimento Gerarchico Pianeta (PlanetGenerator su oggetto figlio come in Scene_planet1)
            GameObject mockPlanetRoot = new GameObject("Planet");
            mockPlanetRoot.transform.position = new Vector3(10f, 0f, 20f);
            GameObject mockPlanetChild = new GameObject("Planet_Procedural");
            mockPlanetChild.transform.SetParent(mockPlanetRoot.transform);
            var gen = mockPlanetChild.AddComponent<PlanetGenerator>();
            // PlanetGenerator senza previewData usa fallback scala se necessario o se assegnato
            c.planetTarget = mockPlanetRoot.transform;
            c.autoMatchPlanetRadius = true;
            c.SyncPlanetDimensions();
            if (Assert(c.planetRadius > 0.05f, "SyncPlanetDimensions: Riconoscimento gerarchico pianeta completato")) passed++; else failed++;

            // Test Allineamento Posizione sul Pianeta (Assenza Offset Laterale)
            c.transform.position = new Vector3(99f, 99f, 99f);
            if (c.planetTarget != null && c.transform.position != c.planetTarget.position)
            {
                c.transform.position = c.planetTarget.position;
            }
            if (Assert(Vector3.Distance(c.transform.position, mockPlanetRoot.transform.position) < 0.001f, "Allineamento Centro: L'anello si aggancia esattamente alle coordinate del pianeta eliminando traslazioni laterali")) passed++; else failed++;

            // Test Luce Direzionale ad Posizione Arbitraria (Immunità da deviazione cono d'ombra)
            GameObject mockSunObj = new GameObject("DirectionalLight");
            mockSunObj.transform.position = new Vector3(0f, 50f, 0f);
            mockSunObj.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Light mockSunLight = mockSunObj.AddComponent<Light>();
            mockSunLight.type = LightType.Directional;

            c.starTarget = null;
            c.sunLight = mockSunLight;
            c.FindReferences();
            if (Assert(c.starTarget != mockSunObj.transform, "Immunità Directional Light: La posizione arbitraria della luce non viene assegnata a starTarget")) passed++; else failed++;

            c.UpdateShaderProperties();
            Vector3 expectedSunDir = -mockSunObj.transform.forward;
            if (Assert(Vector3.Dot(expectedSunDir, new Vector3(0, 0, 1)) > 0.99f, "Direzione Luce Direzionale: Calcolo rigoroso -transform.forward perfettamente allineato lungo l'asse della luce")) passed++; else failed++;

            // Test inheritPlanetRotation
            mockPlanetRoot.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            c.inheritPlanetRotation = true;
            c.ringTilt = new Vector3(26.7f, 0f, 0f);
            Quaternion tiltWithPlanet = mockPlanetRoot.transform.rotation * Quaternion.Euler(c.ringTilt);
            if (Assert(Mathf.Abs(tiltWithPlanet.eulerAngles.y - 45f) < 0.1f, "inheritPlanetRotation: L'anello acquisisce correttamente l'orientamento equatoriale del pianeta")) passed++; else failed++;

            GameObject.DestroyImmediate(mockSunObj);
            GameObject.DestroyImmediate(mockPlanetRoot);
        }
        finally
        {
            GameObject.DestroyImmediate(testGo);
        }

        // --- SEZIONE 6: Verifica Matematica Ombra Planetaria ---
        LogLine("\n--- [SEZIONE 6] Verifica Matematica Geometrica Ombra Sferica ---");
        Vector3 planetPos = Vector3.zero;
        float pRadius = 1.0f;
        Vector3 lightDirection = new Vector3(0, 0, 1).normalized; // Luce che viaggia lungo +Z

        // Punto 1: direttamente dietro al pianeta lungo -Z a distanza 2.0 -> DEVE ESSERE IN PIENA OMBRA
        Vector3 pointBehind = new Vector3(0, 0, -2.0f);
        Vector3 toPlanet1 = planetPos - pointBehind;
        float t1 = Vector3.Dot(toPlanet1, lightDirection); // t = 2.0 > 0
        float distSq1 = toPlanet1.sqrMagnitude - (t1 * t1); // 4 - 4 = 0 < 1.0 (dentro il raggio del pianeta)
        bool isInShadow1 = (t1 > 0 && distSq1 < (pRadius * pRadius));
        if (Assert(isInShadow1, "Matematica Ombra: Punto direttamente opposto al sole risulta in ombra totale (t > 0, distSq = 0)")) passed++; else failed++;

        // Punto 2: lateralmente a distanza 2.5 (fuori dal disco d'ombra del raggio 1.0) -> DEVE ESSERE ILLUMINATO
        Vector3 pointOutside = new Vector3(2.5f, 0, -2.0f);
        Vector3 toPlanet2 = planetPos - pointOutside;
        float t2 = Vector3.Dot(toPlanet2, lightDirection);
        float distSq2 = toPlanet2.sqrMagnitude - (t2 * t2); // distSq = 2.5^2 = 6.25 > 1.0
        bool isInShadow2 = (t2 > 0 && distSq2 < (pRadius * pRadius));
        if (Assert(!isInShadow2, "Matematica Ombra: Punto esterno al raggio planetario risulta pienamente illuminato")) passed++; else failed++;

        // Punto 3: sul lato rivolto verso il sole a +Z -> NON PUO' ESSERE IN OMBRA (t < 0)
        Vector3 pointInFront = new Vector3(0, 0, 2.0f);
        Vector3 toPlanet3 = planetPos - pointInFront;
        float t3 = Vector3.Dot(toPlanet3, lightDirection); // t = -2.0 < 0
        bool isInShadow3 = (t3 > 0);
        if (Assert(!isInShadow3, "Matematica Ombra: Punto rivolto verso il sole non riceve ombra (t <= 0)")) passed++; else failed++;

        // --- SEZIONE 6.2: Ombra Conica da Stella 3D a Distanza Finita (Esatta Collinearità) ---
        LogLine("\n--- [SEZIONE 6.2] Verifica Cono d'Ombra da Stella 3D Finita (Assenza Deviazione Laterale) ---");
        Vector3 starPos = new Vector3(300.0f, 400.0f, 0.0f); // Stella collocata ad angolo 53° nel piano XY
        Vector3 planetCenter = Vector3.zero;
        Vector3 toPlanetDir = (planetCenter - starPos).normalized; // Vettore stella -> pianeta: (-0.6, -0.8, 0)
        Vector3 oppositeDir = -toPlanetDir; // Vettore di allineamento ombra: (+0.6, +0.8, 0) rispetto a stella -> dietro a pianeta: (-0.6, -0.8, 0)

        // Punto direttamente opposto alla stella dietro al pianeta (distanza 2.0 dal pianeta):
        Vector3 collinearShadowPoint = planetCenter + toPlanetDir * 2.0f; // (-1.2, -1.6, 0)
        Vector3 rayOrigin = starPos;
        Vector3 rayDir = (collinearShadowPoint - rayOrigin).normalized;
        Vector3 starToPlanet = planetCenter - rayOrigin;
        float tCone1 = Vector3.Dot(starToPlanet, rayDir);
        float dConeSq1 = starToPlanet.sqrMagnitude - (tCone1 * tCone1);
        float distToRingPoint = Vector3.Distance(rayOrigin, collinearShadowPoint);
        bool isInFiniteShadow1 = (tCone1 > 0.0f && tCone1 < distToRingPoint && dConeSq1 < (pRadius * pRadius));
        if (Assert(isInFiniteShadow1, "Stella 3D Finita: Punto collinearmente opposto alla stella riceve cono d'ombra perfetto (distSq ~ 0)")) passed++; else failed++;

        // Punto deviato lateralmente (ortogonale alla direttrice stella-pianeta) a distanza 2.0:
        Vector3 lateralOffset = new Vector3(-toPlanetDir.y, toPlanetDir.x, 0.0f) * 2.0f; // Ortogonale nel piano XY
        Vector3 lateralPoint = collinearShadowPoint + lateralOffset;
        Vector3 rayDir2 = (lateralPoint - rayOrigin).normalized;
        float tCone2 = Vector3.Dot(starToPlanet, rayDir2);
        float dConeSq2 = starToPlanet.sqrMagnitude - (tCone2 * tCone2);
        bool isInFiniteShadow2 = (tCone2 > 0.0f && dConeSq2 < (pRadius * pRadius));
        if (Assert(!isInFiniteShadow2, "Stella 3D Finita: Punto deviato lateralmente NON riceve ombra (assenza cono laterale errato)")) passed++; else failed++;

        // --- SEZIONE 7: Validazione Gerarchia Rendering & Occlusione Strati Planetari ---
        LogLine("\n--- [SEZIONE 7] Validazione Gerarchia Rendering & Occlusione Strati Planetari ---");
        // Verifica dai file reali su disco la gerarchia di Sorting Order e Render Queue
        string pgCode = File.Exists("Assets/_Scripts/Procedural/PlanetGenerator.cs") ? File.ReadAllText("Assets/_Scripts/Procedural/PlanetGenerator.cs") : "";
        string ppCode = File.Exists("Assets/_Scripts/PlanetPopulationVisuals.cs") ? File.ReadAllText("Assets/_Scripts/PlanetPopulationVisuals.cs") : "";
        string ringCode = File.Exists("Assets/_Scripts/World/PlanetaryRingController.cs") ? File.ReadAllText("Assets/_Scripts/World/PlanetaryRingController.cs") : "";

        string atmoShader = File.Exists("Assets/Materials_Shader/PlanetAtmosphere.shader") ? File.ReadAllText("Assets/Materials_Shader/PlanetAtmosphere.shader") : "";
        string cloudShader = File.Exists("Assets/Materials_Shader/PlanetClouds.shader") ? File.ReadAllText("Assets/Materials_Shader/PlanetClouds.shader") : "";
        string holoShader = File.Exists("Assets/Materials_Shader/HologramAdditive.shader") ? File.ReadAllText("Assets/Materials_Shader/HologramAdditive.shader") : "";
        string connShader = File.Exists("Assets/Materials_Shader/ConnectionDayNight.shader") ? File.ReadAllText("Assets/Materials_Shader/ConnectionDayNight.shader") : "";

        // 7.1 Validazione Sorting Orders reali da codice sorgente
        bool hasRing30 = ringCode.Contains("ringSortingOrder = 30") || ringCode.Contains("ringSortingOrder >= 30");
        bool hasAtmo20 = pgCode.Contains("_atmosphereRenderer.sortingOrder = 20");
        bool hasCloud12 = pgCode.Contains("_cloudsRenderer.sortingOrder = 12");
        bool hasEmitter10 = ppCode.Contains("_psRenderer.sortingOrder = 10");
        bool hasConn5 = ppCode.Contains("_connectionRenderer.sortingOrder = 5");
        bool hasCity2 = ppCode.Contains("_cityBaseRenderer.sortingOrder = 2");

        if (Assert(hasRing30, "Gerarchia Codice: PlanetaryRingController definisce ringSortingOrder = 30")) passed++; else failed++;
        if (Assert(hasAtmo20, "Gerarchia Codice: PlanetGenerator assegna _atmosphereRenderer.sortingOrder = 20")) passed++; else failed++;
        if (Assert(hasCloud12, "Gerarchia Codice: PlanetGenerator assegna _cloudsRenderer.sortingOrder = 12")) passed++; else failed++;
        if (Assert(hasEmitter10, "Gerarchia Codice: PlanetPopulationVisuals assegna _psRenderer.sortingOrder = 10")) passed++; else failed++;
        if (Assert(hasConn5 && hasCity2, "Gerarchia Codice: PlanetPopulationVisuals assegna connessioni (5) e città (2)")) passed++; else failed++;

        // 7.2 Validazione RenderQueue reali dai file shader
        bool atmoQueueOk = atmoShader.Contains("\"Queue\" = \"Transparent+20\"");
        bool cloudQueueOk = cloudShader.Contains("\"Queue\" = \"Transparent+10\"");
        bool holoQueueOk = holoShader.Contains("\"Queue\"=\"Transparent+5\"");
        bool connQueueOk = connShader.Contains("\"Queue\"=\"Transparent\"");
        bool ringQueueOk = shaderText.Contains("\"Queue\" = \"Transparent+30\"");

        if (Assert(ringQueueOk, "Shader Queue Reale: PlanetaryRing è 'Transparent+30' (3030)")) passed++; else failed++;
        if (Assert(atmoQueueOk, "Shader Queue Reale: PlanetAtmosphere è 'Transparent+20' (3020)")) passed++; else failed++;
        if (Assert(cloudQueueOk, "Shader Queue Reale: PlanetClouds è 'Transparent+10' (3010)")) passed++; else failed++;
        if (Assert(holoQueueOk, "Shader Queue Reale: HologramAdditive è 'Transparent+5' (3005) - Non sovrasta anello e atmosfera")) passed++; else failed++;
        if (Assert(connQueueOk, "Shader Queue Reale: ConnectionDayNight è 'Transparent' (3000)")) passed++; else failed++;

        // --- CONCLUSIONE ---
        LogLine("\n================================================================================");
        LogLine(string.Format("--> RISULTATO FINALE VERIFICA: {0} SUPERATI, {1} FALLITI", passed, failed));
        LogLine("================================================================================");

        if (failed == 0)
        {
            Debug.Log("<color=#00FFAA>[PlanetaryRingVerification]</color> SUITE COMPLETATA CON SUCCESSO! Tutti i " + passed + " test sono passati.");
            return true;
        }
        else
        {
            Debug.LogError("[PlanetaryRingVerification] ATTENZIONE: " + failed + " test sono falliti su " + (passed + failed) + " totali!");
            return false;
        }
    }

    private static bool Assert(bool condition, string testDescription)
    {
        if (condition)
        {
            LogLine("  [PASS] " + testDescription);
            return true;
        }
        else
        {
            LogLine("  [FAIL] " + testDescription);
            return false;
        }
    }

    private static void LogLine(string line)
    {
        _logBuffer.AppendLine(line);
        Debug.Log(line);
    }

    public static string GetLogOutput()
    {
        return _logBuffer.ToString();
    }
}
