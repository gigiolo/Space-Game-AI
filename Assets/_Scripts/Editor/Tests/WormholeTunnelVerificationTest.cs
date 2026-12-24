#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Suite di test di verifica per la simulazione ottica relativistica del Wormhole (James–Thorne / Interstellar),
/// cattura doppia Cubemap A/B, durata centrale regolabile e rispetto dei vincoli di progetto.
/// </summary>
[TestFixture]
public class WormholeTunnelVerificationTest
{
    private const string WORMHOLE_PREFAB_PATH = "Assets/Prefabs_UI/Space_Structures_Prefabs/Wormhole_Interstellar 1.prefab";

    [Test]
    public void Test01_OriginalWormholePrefab_ExistsAndRemainsUnmodified()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WORMHOLE_PREFAB_PATH);
        Assert.IsNotNull(prefab, "Wormhole_Interstellar 1.prefab deve esistere al percorso previsto.");
        Assert.IsNotNull(prefab.GetComponent<WormholeVisualController>(), "Il prefab originale deve mantenere WormholeVisualController.");

        Transform sphere = prefab.transform.Find("Wormhole_Sphere");
        Assert.IsNotNull(sphere, "Il prefab originale deve mantenere Wormhole_Sphere.");
        Assert.IsNotNull(prefab.transform.Find("Einstein's_Ring"), "Il prefab originale deve mantenere Einstein's_Ring.");

        Assert.IsNull(prefab.GetComponentInChildren<WormholeGeodesicController>(true),
            "Il prefab originale Wormhole_Interstellar 1.prefab NON deve essere modificato su disco.");
        Assert.IsNull(prefab.GetComponentInChildren<WormholeUniverseCapture>(true),
            "Il prefab originale Wormhole_Interstellar 1.prefab NON deve contenere componenti runtime di cattura.");

        MeshRenderer sphereMr = sphere.GetComponent<MeshRenderer>();
        Assert.IsNotNull(sphereMr);
        Assert.IsNotNull(sphereMr.sharedMaterial);
        Assert.AreEqual("SpaceGame/InterstellarWormhole", sphereMr.sharedMaterial.shader.name,
            "Il materiale serializzato sul prefab originale deve restare invariato su disco.");
    }

    [Test]
    public void Test02_GeodesicShaders_ExistCompileWithoutErrorsAndSupportURPBatcher()
    {
        string[] shaderPaths =
        {
            "Assets/Materials_Shader/Shader_WormholeGeodesicPortal.shader",
            "Assets/Materials_Shader/Shader_WormholeGeodesicOuterLens.shader",
            "Assets/Materials_Shader/Shader_WormholeGeodesicSky.shader"
        };
        string[] shaderNames =
        {
            "SpaceGame/WormholeGeodesicPortal",
            "SpaceGame/WormholeGeodesicOuterLens",
            "SpaceGame/WormholeGeodesicSky"
        };

        for (int i = 0; i < shaderPaths.Length; i++)
        {
            Assert.IsTrue(File.Exists(shaderPaths[i]), "Shader mancante: " + shaderPaths[i]);
            string text = File.ReadAllText(shaderPaths[i]);
            Assert.IsTrue(text.Contains("\"RenderPipeline\" = \"UniversalPipeline\""), "Tag UniversalPipeline mancante in " + shaderPaths[i]);
            Assert.IsTrue(text.Contains("CBUFFER_START(UnityPerMaterial)"), "CBUFFER UnityPerMaterial mancante in " + shaderPaths[i]);

            Shader s = Shader.Find(shaderNames[i]);
            Assert.IsNotNull(s, "Shader non trovato da Shader.Find: " + shaderNames[i]);
            Assert.IsFalse(ShaderUtil.ShaderHasError(s), "Shader presenta errori di compilazione: " + shaderNames[i]);
        }

        // Verifica rimozione del vecchio tunnel fisico
        Assert.IsFalse(File.Exists("Assets/Materials_Shader/Shader_WormholeTunnel.shader"),
            "Il vecchio shader del tunnel cilindrico deve essere stato sostituito/rimosso.");
    }

    [Test]
    public void Test03_GeodesicLutGenerator_SatisfiesMorrisThornePhysicsAndSymmetry()
    {
        double rho = WormholeGeodesicLutGenerator.DefaultThroatRadiusRatio;
        double a = WormholeGeodesicLutGenerator.DefaultNeckHalfLengthRatio;
        double w = WormholeGeodesicLutGenerator.DefaultTransitionWidthRatio;

        // 1. Funzione di forma r(l): costante nel collo |l| <= a, crescente e piatta all'infinito
        Assert.AreEqual(rho, WormholeGeodesicLutGenerator.ComputeRadius(0.0, rho, a, w), 1e-6);
        Assert.AreEqual(rho, WormholeGeodesicLutGenerator.ComputeRadius(-a, rho, a, w), 1e-6);
        Assert.AreEqual(rho, WormholeGeodesicLutGenerator.ComputeRadius(a, rho, a, w), 1e-6);
        Assert.Greater(WormholeGeodesicLutGenerator.ComputeRadius(a + 1.0, rho, a, w), rho);
        Assert.AreEqual(1.0, WormholeGeodesicLutGenerator.ComputeRadiusDerivative(1000.0, w), 0.005,
            "Asintoticamente dr/d|l| deve tendere a 1.0 (spazio piatto).");

        // 2. Separazione Universo B (|b| < rho) vs riflessione Universo A (|b| > rho)
        double lNeg = -8.0;
        double rCam = WormholeGeodesicLutGenerator.ComputeRadius(lNeg, rho, a, w);
        double psiCrit = System.Math.Asin(rho / rCam);

        var passThrough = WormholeGeodesicLutGenerator.EvaluateGeodesic(lNeg, psiCrit * 0.6, rho, a, w);
        Assert.Less(passThrough.ImpactParameterB, rho);
        Assert.AreEqual(1.0, passThrough.UniverseMask, 1e-6, "Per |b| < rho il raggio deve attraversare in Universo B (mask=1).");

        var reflected = WormholeGeodesicLutGenerator.EvaluateGeodesic(lNeg, psiCrit * 1.25, rho, a, w);
        Assert.Greater(reflected.ImpactParameterB, rho);
        Assert.AreEqual(0.0, reflected.UniverseMask, 1e-6, "Per |b| > rho il raggio deve riflettersi in Universo A (mask=0).");

        // 3. Deflessione geodetica sulla porta sferica (a = 0) e verifica opzionale multi-giro per collo a > 0
        Assert.AreEqual(0.0, a, 1e-6, "Il default deve essere la porta sferica pura senza parte cilindrica (a = 0).");
        var grazingB = WormholeGeodesicLutGenerator.EvaluateGeodesic(lNeg, psiCrit * 0.999, rho, a, w);
        Assert.Greater(grazingB.DeltaPhi, Mathf.PI, "Vicino a |b| = rho la lente sferica deve produrre forte deflessione oltre PI.");

        var deepNeckRing = WormholeGeodesicLutGenerator.EvaluateGeodesic(0.0, 87.5 * System.Math.PI / 180.0, rho, 1.8, 0.45);
        Assert.Greater(deepNeckRing.DeltaPhi, 35.0, "Con collo a > 0 a 87.5° la deflessione deve superare 8*PI preservando gli anelli annidati.");

        // 4. Inversione simmetrica l_cam <-> -l_cam, psi <-> PI - psi
        double testPsi = 0.72;
        var sNeg = WormholeGeodesicLutGenerator.EvaluateGeodesic(-3.2, testPsi, rho, a, w);
        var sPos = WormholeGeodesicLutGenerator.EvaluateGeodesic(+3.2, Mathf.PI - testPsi, rho, a, w);
        Assert.AreEqual(1.0 - sNeg.UniverseMask, sPos.UniverseMask, 1e-6, "Simmetria maschera universo tra -l e +l.");
        Assert.AreEqual(Mathf.PI - sNeg.ThetaOut, sPos.ThetaOut, 1e-5, "Simmetria thetaOut tra -l e +l.");

        // 5. Invertibilità mappa non-lineare CameraL <-> LUT U
        float[] testLs = { -24f, -8.5f, -1.8f, 0f, 1.8f, 8.5f, 24f };
        for (int i = 0; i < testLs.Length; i++)
        {
            float u = WormholeGeodesicLutGenerator.CameraLToLutU(testLs[i]);
            float back = WormholeGeodesicLutGenerator.LutUToCameraL(u);
            Assert.AreEqual(testLs[i], back, 0.002f, "Mappa CameraL <-> LUT U deve essere invertibile con precisione.");
        }
    }

    [Test]
    public void Test04_GeodesicLutTexture_AndSetupMaterials_AreValidRGBAHalf()
    {
        Texture2D lut = WormholeGeodesicLutGenerator.BakeLutTexture(64, 64);
        try
        {
            Assert.IsNotNull(lut);
            Assert.AreEqual(TextureFormat.RGBAHalf, lut.format);
            Assert.AreEqual(FilterMode.Bilinear, lut.filterMode);
            Assert.AreEqual(TextureWrapMode.Clamp, lut.wrapMode);

            Assert.IsTrue(WormholeGeodesicLutGenerator.IsLutTextureCompatible(lut), "La LUT generata deve superare il check di compatibilità.");

            Color[] pixels = lut.GetPixels();
            Assert.AreEqual(64 * 64, pixels.Length);
            for (int i = 0; i < pixels.Length; i++)
            {
                Assert.IsFalse(float.IsNaN(pixels[i].r) || float.IsInfinity(pixels[i].r));
                Assert.GreaterOrEqual(pixels[i].r, 0f, "Il canale R (deltaPhi continuo) non deve mai essere negativo.");
                Assert.GreaterOrEqual(pixels[i].g, 0f);
                Assert.LessOrEqual(pixels[i].g, 1f);
                Assert.GreaterOrEqual(pixels[i].a, 0.5f);
            }

            // Verifica che a psi = PI (riga 63) R=deltaPhi valga ~0 e che vicino alla sfera di fotoni (colonna 31) la caustica sia forte
            Assert.Less(pixels[63 * 64 + 0].r, 0.05f, "A psi=PI deltaPhi deve essere ~0 senza salto discontinuo.");
            float maxEquatorialCaustic = 0f;
            for (int iy = 26; iy <= 37; iy++)
            {
                maxEquatorialCaustic = Mathf.Max(maxEquatorialCaustic, pixels[iy * 64 + 31].b);
            }
            Assert.Greater(maxEquatorialCaustic, 0.5f, "Nella fascia della sfera di fotoni la caustica deve restare attiva.");
        }
        finally
        {
            Object.DestroyImmediate(lut);
        }

        Texture2D staleLut = new Texture2D(32, 32, TextureFormat.RGBAHalf, false, true);
        try
        {
            staleLut.SetPixel(0, 31, new Color(Mathf.PI, 0f, 0f, 1f));
            staleLut.Apply(false, false);
            Assert.IsFalse(WormholeGeodesicLutGenerator.IsLutTextureCompatible(staleLut), "Una LUT legacy con thetaOut=PI deve essere rilevata come obsoleta.");
        }
        finally
        {
            Object.DestroyImmediate(staleLut);
        }

        WormholeGeodesicLutAssetTool.EnsureGeodesicMaterials(saveAssets: true);
        Material portalMat = Resources.Load<Material>(WormholeGeodesicController.DEFAULT_PORTAL_MAT_RESOURCES_PATH);
        Material outerLensMat = Resources.Load<Material>(WormholeGeodesicController.DEFAULT_OUTER_LENS_MAT_RESOURCES_PATH);
        Material skyMat = Resources.Load<Material>(WormholeGeodesicController.DEFAULT_SKY_MAT_RESOURCES_PATH);
        Assert.IsNotNull(portalMat, "Mat_WormholeGeodesicPortal deve essere caricabile da Resources.");
        Assert.IsNotNull(outerLensMat, "Mat_WormholeGeodesicOuterLens deve essere caricabile da Resources.");
        Assert.IsNotNull(skyMat, "Mat_WormholeGeodesicSky deve essere caricabile da Resources.");
    }

    [Test]
    public void Test05_GeodesicController_ManagesPortalAndSkyDomeWithoutPhysicalWalls()
    {
        GameObject go = new GameObject("TestGeodesicCtrl");
        Cubemap dummyA = new Cubemap(16, TextureFormat.RGBA32, false);
        Cubemap dummyB = new Cubemap(16, TextureFormat.RGBA32, false);

        try
        {
            WormholeGeodesicController ctrl = go.AddComponent<WormholeGeodesicController>();
            ctrl.Initialize(dummyA, dummyB);

            Assert.IsNotNull(ctrl.PortalMaterialInstance);
            Assert.IsNotNull(ctrl.OuterLensMaterialInstance);
            Assert.IsNotNull(ctrl.SkyMaterialInstance);
            Assert.IsFalse(ctrl.IsGeodesicSkyActive);

            ctrl.SetGeodesicSkyActive(true);
            Assert.IsTrue(ctrl.IsGeodesicSkyActive, "La cupola geodetica 360° deve attivarsi su richiesta.");

            Vector3 camPos = new Vector3(1f, 2f, -4f);
            ctrl.UpdateOpticalState(-1.2f, Vector3.forward, camPos);

            float expectedU = WormholeGeodesicLutGenerator.CameraLToLutU(-1.2f);
            Assert.AreEqual(expectedU, ctrl.SkyMaterialInstance.GetFloat("_CamLU"), 0.001f);
            Assert.AreEqual(expectedU, ctrl.PortalMaterialInstance.GetFloat("_CamLU"), 0.001f);

            Transform domeT = go.transform.Find("Wormhole_GeodesicSkyDome");
            Assert.IsNotNull(domeT);
            Assert.AreEqual(camPos, domeT.position, "La cupola geodetica deve restare centrata sulla camera.");

            ctrl.SetGeodesicSkyActive(false);
            Assert.IsFalse(ctrl.IsGeodesicSkyActive);
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(dummyA);
            Object.DestroyImmediate(dummyB);
        }
    }

    [Test]
    public void Test06_SyncBuiltStationVisuals_DoesNotArtificiallyEnableUnbuiltOrbitalRing()
    {
        GameObject mgrGo = new GameObject("TestStationMgr");
        GameObject stationGo = new GameObject("TestStation");
        GameObject stage0 = new GameObject("Stage0");
        GameObject stage7 = new GameObject("Stage7");
        stage0.transform.SetParent(stationGo.transform);
        stage7.transform.SetParent(stationGo.transform);
        stage0.SetActive(false);
        stage7.SetActive(false);

        try
        {
            var stationMgr = mgrGo.AddComponent<OrbitalStationManager>();
            stationMgr.InitializeDatabase();

            stationGo.AddComponent<OrbitalStructure>();
            var megaMgr = stationGo.AddComponent<OrbitalMegastructureManager>();
            megaMgr.constructionStages.Add(new MegastructureStage { stageName = "S1", visualModel = stage0 });
            megaMgr.constructionStages.Add(new MegastructureStage { stageName = "S8", visualModel = stage7 });

            var ringPiece = stationMgr.GetPiece("orbital_ring");
            Assert.IsNotNull(ringPiece);
            ringPiece.currentLevel = 0;

            InterplanetaryTransitManager.SyncBuiltStationVisuals(stationMgr, megaMgr);
            Assert.IsFalse(stage0.activeSelf, "L'Anello Orbitale non costruito NON deve essere acceso artificialmente.");
            Assert.IsFalse(stage7.activeSelf, "L'Anello Orbitale non costruito NON deve accendere lo stadio massimo.");

            ringPiece.currentLevel = 1;
            InterplanetaryTransitManager.SyncBuiltStationVisuals(stationMgr, megaMgr);
            Assert.IsTrue(stage0.activeSelf, "Lo stadio effettivamente costruito deve essere visibile.");
            Assert.IsFalse(stage7.activeSelf, "Gli stadi superiori non costruiti devono rimanere spenti.");
        }
        finally
        {
            Object.DestroyImmediate(stationGo);
            Object.DestroyImmediate(mgrGo);
        }
    }

    [Test]
    public void Test07_StationSizingAndWormholeScale_ContainAllBuiltStructuresWithoutScalingStation()
    {
        GameObject stationGo = new GameObject("TestStationSizing");
        try
        {
            var station = stationGo.AddComponent<OrbitalStructure>();
            station.transform.localScale = Vector3.one;

            GameObject module = GameObject.CreatePrimitive(PrimitiveType.Cube);
            module.transform.SetParent(stationGo.transform, false);
            module.transform.localPosition = new Vector3(2.0f, 0f, 0f);
            module.transform.localScale = new Vector3(0.8f, 0.4f, 0.8f);

            float measuredRadius = InterplanetaryTransitManager.ComputeStationBoundingRadius(station, station.transform.up, 1.45f);
            Assert.GreaterOrEqual(measuredRadius, 2.35f, "Deve rilevare l'estensione reale dei moduli costruiti.");
            Assert.AreEqual(Vector3.one, station.transform.localScale, "La scala della stazione non deve mai essere modificata.");

            float throatRadius = InterplanetaryTransitManager.ComputeTunnelRadius(measuredRadius, 2.65f);
            float wormholeScale = InterplanetaryTransitManager.ComputeWormholePrefabScale(throatRadius);

            Assert.Greater(throatRadius, measuredRadius * 2.0f, "Il raggio della gola deve contenere comodamente tutta la stazione.");
            Assert.AreEqual(throatRadius, wormholeScale * 0.5f, 0.001f, "La gola del Wormhole deve combaciare con la scala del prefab.");
        }
        finally
        {
            Object.DestroyImmediate(stationGo);
        }
    }

    [Test]
    public void Test08_ChoreographyMath_SidestepsPlanetAndEntersWormholeObliquely()
    {
        Vector3 planetPos = Vector3.zero;
        float planetRadius = 1.0f;
        float minClearance = planetRadius + 1.6f;
        Vector3 travelAxis = Vector3.forward;
        Vector3 upAxis = Vector3.up;
        Vector3 lateralAxis = Vector3.right;

        float throatRadius = 3.84f;
        float followDist = 3.9f;
        float mouthDist = 8.8f;

        Vector3 camPerpPos = planetPos - travelAxis * 5.8f;
        Vector3 obliqueOffset = InterplanetaryTransitManager.ComputeObliqueTunnelCameraOffset(throatRadius, followDist, lateralAxis, upAxis);

        float radialInsideThroat = Vector3.ProjectOnPlane(obliqueOffset, travelAxis).magnitude;
        Assert.Less(radialInsideThroat, throatRadius * 0.65f, "La camera deve restare ben dentro la gola del wormhole.");

        Vector3 viewInThroat = (travelAxis * (followDist + 0.85f) - obliqueOffset).normalized;
        float angleFromAxisDeg = Vector3.Angle(viewInThroat, travelAxis);
        Assert.GreaterOrEqual(angleFromAxisDeg, 12f, "La camera deve inquadrare obliquamente per mostrare la stazione di scorcio.");

        Vector3 camEntryPos = travelAxis * (mouthDist + 0.65f) + obliqueOffset;
        for (int step = 0; step <= 40; step++)
        {
            float u = step / 40f;
            Vector3 pos = InterplanetaryTransitManager.ComputePhase2CameraPosition(
                u, camPerpPos, camEntryPos, planetPos,
                travelAxis, lateralAxis, upAxis, 3.6f, mouthDist, minClearance);

            float distToPlanet = Vector3.Distance(pos, planetPos);
            Assert.GreaterOrEqual(distToPlanet, minClearance - 0.001f,
                $"A u={u:F2} la camera deve mantenersi fuori dal pianeta (dist={distToPlanet:F2}).");
        }
    }

    [Test]
    public void Test09_TransitDurationsConfigurableCentralTraversalAndCameraHandoff_MatchRequirements()
    {
        GameObject transitGo = new GameObject("TestTransitMgr");
        GameObject camGo = new GameObject("TestOrbitCam");
        GameObject targetGo = new GameObject("TestPlanetTarget");
        GameObject stationGo = new GameObject("TestStationDock");

        try
        {
            var transit = transitGo.AddComponent<InterplanetaryTransitManager>();
            Assert.GreaterOrEqual(transit.TotalCinematicDuration, 9.5f);
            Assert.LessOrEqual(transit.TotalCinematicDuration, 13.0f);
            Assert.GreaterOrEqual(transit.Phase3TunnelDuration, 4.0f);
            Assert.LessOrEqual(transit.Phase3TunnelDuration, 5.0f);

            // Verifica regolazione durata centrale (più corta e più lunga)
            transit.SetPhase3TunnelDuration(2.0f);
            Assert.AreEqual(2.0f, transit.Phase3TunnelDuration, 0.001f);
            Assert.AreEqual(2.2f + 2.8f + 2.0f + 2.4f, transit.TotalCinematicDuration, 0.01f);

            transit.SetPhase3TunnelDuration(12.0f);
            Assert.AreEqual(12.0f, transit.Phase3TunnelDuration, 0.001f);
            Assert.AreEqual(2.2f + 2.8f + 12.0f + 2.4f, transit.TotalCinematicDuration, 0.01f);

            var orbitCam = camGo.AddComponent<PlanetOrbitCamera>();
            orbitCam.planetTarget = targetGo.transform;
            orbitCam.minDistance = 3.5f;
            orbitCam.maxDistance = 10f;
            orbitCam.distance = 5.5f;

            orbitCam.BeginExternalCinematic();
            Assert.IsTrue(orbitCam.IsExternalCinematic);

            camGo.transform.position = new Vector3(0f, 0f, -6.0f);
            camGo.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

            orbitCam.EndExternalCinematic(true);
            Assert.IsFalse(orbitCam.IsExternalCinematic);
            Assert.AreEqual(0f, Mathf.DeltaAngle(orbitCam.CurrentAngleH, 0f), 0.1f);
            Assert.AreEqual(0f, orbitCam.CurrentAngleV, 0.1f);
            Assert.AreEqual(6.0f, orbitCam.CurrentDistance, 0.01f);

            var station = stationGo.AddComponent<OrbitalStructure>();
            station.StartTransitCruise();
            Assert.IsTrue(station.IsCruising);
            Vector3 dockedPos = new Vector3(0f, 0f, -5.5f);
            Quaternion dockedRot = Quaternion.Euler(0f, 90f, 0f);
            station.DockAfterTransit(targetGo.transform, dockedPos, dockedRot);
            Assert.IsFalse(station.IsCruising);
            Assert.AreEqual(dockedPos, station.transform.position);
            Assert.AreEqual(0f, Quaternion.Angle(dockedRot, station.transform.rotation), 0.01f);
        }
        finally
        {
            Object.DestroyImmediate(transitGo);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(stationGo);
        }
    }

    [Test]
    public void Test10_PlanetSkyVisuals_DifferentiateUniversesAndProtectDefaultTint()
    {
        PlanetVisualData vData = ScriptableObject.CreateInstance<PlanetVisualData>();
        try
        {
            vData.skyTint = new Color(0f, 0f, 0f, 0f);
            Assert.AreEqual(Color.white, vData.GetEffectiveSkyTint(),
                "Un asset esistente senza skyTint serializzato deve restituire Color.white.");

            Color customTint = new Color(0.75f, 0.85f, 1.0f, 1.0f);
            vData.skyTint = customTint;
            Assert.AreEqual(customTint, vData.GetEffectiveSkyTint());

            Texture2D tex0 = SpaceTransitBackgroundController.ResolveSkyTextureForPlanet(null, 0);
            Texture2D tex1 = SpaceTransitBackgroundController.ResolveSkyTextureForPlanet(null, 1);
            Assert.IsNotNull(tex0);
            Assert.IsNotNull(tex1);
            Assert.AreEqual(tex0.height * 2, tex0.width, "La skybox di fallback deve essere una equirettangolare 2:1 per non deformare la SkySphere.");
            Assert.AreEqual(tex1.height * 2, tex1.width, "Anche la skybox dell'Universo B deve essere equirettangolare 2:1.");

            Quaternion rot0 = SpaceTransitBackgroundController.ResolveSkyRotationForPlanet(null, 0);
            Quaternion rot1 = SpaceTransitBackgroundController.ResolveSkyRotationForPlanet(null, 1);
            Assert.Greater(Quaternion.Angle(rot0, rot1), 10f, "La rotazione della volta celeste deve differenziare gli universi.");
            Assert.Greater(Vector3.Dot(rot1 * Vector3.up, Vector3.up), 0.999f,
                "La rotazione automatica di fallback deve avvenire solo lungo l'asse longitudinale (Y) senza inclinare i poli UV nella camera.");

            Color tint0 = SpaceTransitBackgroundController.ResolveSkyTintForPlanet(null, 0);
            Color tint1 = SpaceTransitBackgroundController.ResolveSkyTintForPlanet(null, 1);
            Assert.AreNotEqual(tint0, tint1, "Universo A e Universo B devono avere tinta spettrale distinta di default.");
        }
        finally
        {
            Object.DestroyImmediate(vData);
        }
    }

    [Test]
    public void Test12_PlanetOrbitCamera_PreservesSceneDefaultsAcrossPlanetSwitches()
    {
        GameObject planetObj = new GameObject("TestPlanet");
        GameObject camObj = new GameObject("TestOrbitCamera");
        PlanetVisualData standardVisual = ScriptableObject.CreateInstance<PlanetVisualData>();
        PlanetVisualData largeVisual = ScriptableObject.CreateInstance<PlanetVisualData>();

        try
        {
            var cam = camObj.AddComponent<PlanetOrbitCamera>();
            camObj.AddComponent<Camera>();

            cam.planetTarget = planetObj.transform;
            cam.minDistance = 4.0f;
            cam.maxDistance = 8.0f;
            cam.distance = 5.0f;

            // Verifica scaling automatico sicuro per pianeti con raggio > 1.25
            largeVisual.radius = 4.0f;
            largeVisual.hasAtmosphere = false;
            cam.RestoreDefaultPlanetTarget(largeVisual, snapDistance: true);
            Assert.GreaterOrEqual(cam.minDistance, 8.8f, "Pianeta largo deve scalare minDistance oltre l'atmosfera.");
            Assert.GreaterOrEqual(cam.distance, cam.minDistance);
            Assert.LessOrEqual(cam.distance, cam.maxDistance);

            // Verifica ripristino ai default catturati quando si torna a un pianeta/luna standard (radius = 1.0)
            standardVisual.radius = 1.0f;
            cam.RestoreDefaultPlanetTarget(standardVisual, snapDistance: true);

            Assert.IsTrue(ReferenceEquals(planetObj.transform, cam.planetTarget),
                "Deve mantenere il target planetario originale.");
            Assert.AreEqual(4.0f, cam.minDistance, 0.001f);
            Assert.AreEqual(8.0f, cam.maxDistance, 0.001f);
            Assert.AreEqual(5.0f, cam.distance, 0.001f);
        }
        finally
        {
            Object.DestroyImmediate(standardVisual);
            Object.DestroyImmediate(largeVisual);
            Object.DestroyImmediate(camObj);
            Object.DestroyImmediate(planetObj);
        }
    }

    [Test]
    public void Test11_ResolveAndRegeneratePlanetGenerator_WorksWhenPlanetIsInactiveDuringTransit()
    {
        GameObject planetRoot = new GameObject("TestPlanetInactive");
        PlanetVisualData visual2 = Resources.Load<PlanetVisualData>("Visuals/Planet_2");
        try
        {
            var gen = planetRoot.AddComponent<PlanetGenerator>();
            Material surfMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_Surface_Base.mat");
            if (surfMat == null) surfMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gen.baseSurfaceMaterial = surfMat;

            planetRoot.SetActive(false);

            PlanetGenerator resolved = InterplanetaryTransitManager.ResolvePlanetGenerator(planetRoot);
            Assert.AreEqual(gen, resolved, "ResolvePlanetGenerator deve trovare PlanetGenerator anche quando il pianeta è disattivato in Fase 3.");

            if (visual2 != null)
            {
                resolved.Generate(visual2);
                Transform procSurface = planetRoot.transform.Find("Proc_Surface");
                Assert.IsNotNull(procSurface, "Generate() deve rigenerare Proc_Surface per Planet_2 anche da oggetto inattivo.");
            }
        }
        finally
        {
            Object.DestroyImmediate(planetRoot);
        }
    }

    [Test]
    public void Test12_SyncBuiltStationVisuals_PreservesUnderConstructionRing()
    {
        GameObject mgrGo = new GameObject("TestStationMgrConst");
        GameObject stationGo = new GameObject("TestStationConst");
        GameObject stage0 = new GameObject("Stage0");
        stage0.transform.SetParent(stationGo.transform);
        stage0.SetActive(true);

        try
        {
            var stationMgr = mgrGo.AddComponent<OrbitalStationManager>();
            stationMgr.InitializeDatabase();

            var megaMgr = stationGo.AddComponent<OrbitalMegastructureManager>();
            megaMgr.constructionStages.Add(new MegastructureStage { stageName = "S1", visualModel = stage0 });

            var ringPiece = stationMgr.GetPiece("orbital_ring");
            Assert.IsNotNull(ringPiece);
            ringPiece.currentLevel = 0;

            stationMgr.activeJobs.Add(new StationConstructionJob
            {
                pieceId = "orbital_ring",
                targetLevel = 1,
                startTimestampUTC = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                durationSeconds = 60f
            });

            InterplanetaryTransitManager.SyncBuiltStationVisuals(stationMgr, megaMgr);
            Assert.IsTrue(stage0.activeSelf,
                "SyncBuiltStationVisuals non deve disattivare l'ologramma di un anello in costruzione attiva.");

            stationMgr.activeJobs.Clear();
            InterplanetaryTransitManager.SyncBuiltStationVisuals(stationMgr, megaMgr);
            Assert.IsFalse(stage0.activeSelf,
                "Terminato/rimosso il cantiere con livello 0, lo stadio non costruito deve tornare spento.");
        }
        finally
        {
            Object.DestroyImmediate(stationGo);
            Object.DestroyImmediate(mgrGo);
        }
    }

    [Test]
    public void Test13_OrbitalStructure_MaintainsCanonicalConcentricPoseAcrossPlanetSwitches()
    {
        GameObject parentGo = new GameObject("TestStationParent");
        parentGo.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
        GameObject stationGo = new GameObject("TestStationOrientation");
        stationGo.transform.SetParent(parentGo.transform, false);
        stationGo.transform.localRotation = Quaternion.Euler(45f, -45f, -90f);

        GameObject planetGo = new GameObject("TestPlanetTarget");
        planetGo.transform.position = new Vector3(3f, -1f, 2f);
        PlanetVisualData moonVisual = ScriptableObject.CreateInstance<PlanetVisualData>();
        moonVisual.radius = 1f;
        moonVisual.backgroundHero.mode = BackgroundCelestialMode.ProceduralPlanet;
        moonVisual.backgroundHero.radius = 15f;

        try
        {
            OrbitalStructure station = stationGo.AddComponent<OrbitalStructure>();
            Quaternion expectedCanonicalWorld = parentGo.transform.rotation * station.CanonicalLocalRotation;
            Assert.Less(Quaternion.Angle(expectedCanonicalWorld, station.GetCanonicalWorldRotation()), 0.01f,
                "GetCanonicalWorldRotation deve riflettere parent.rotation * CanonicalLocalRotation.");

            station.ConfigureForPlanet(moonVisual, planetGo.transform);
            Assert.AreEqual(0f, Vector3.Distance(planetGo.transform.position, station.transform.position), 0.001f,
                "La stazione deve restare centrata attorno alla luna/pianeta giocabile.");
            Assert.Less(Quaternion.Angle(expectedCanonicalWorld, station.transform.rotation), 0.01f,
                "La stazione deve mantenere sempre la rotazione canonica equatoriale.");
        }
        finally
        {
            Object.DestroyImmediate(moonVisual);
            Object.DestroyImmediate(planetGo);
            Object.DestroyImmediate(parentGo);
        }
    }

    [Test]
    public void Test15_PlanetGenerator_GeneratesAndCleansUpBackgroundHero()
    {
        GameObject planetRoot = new GameObject("TestBackgroundHeroPlanet");
        PlanetVisualData planet4 = Resources.Load<PlanetVisualData>("Visuals/Planet_4");
        PlanetVisualData planet2 = Resources.Load<PlanetVisualData>("Visuals/Planet_2");
        PlanetVisualData planet1 = Resources.Load<PlanetVisualData>("Visuals/Planet_1");
        GameObject customPrefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        PlanetVisualData customVisual = ScriptableObject.CreateInstance<PlanetVisualData>();

        try
        {
            var gen = planetRoot.AddComponent<PlanetGenerator>();
            Material surfMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_Surface_Base.mat");
            if (surfMat == null) surfMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gen.baseSurfaceMaterial = surfMat;
            gen.baseAtmosphereMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_Atmosphere_Base.mat");
            gen.baseCloudMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_Clouds_Base.mat");

            if (planet4 != null)
            {
                Assert.AreEqual(1f, planet4.radius, 0.01f, "Planet_4 deve avere raggio normalizzato 1.0 come luna.");
                Assert.AreEqual(BackgroundCelestialMode.ProceduralPlanet, planet4.backgroundHero.mode,
                    "Planet_4 deve avere il gigante gassoso sullo sfondo.");
                Assert.IsFalse(planet4.hasClouds, "La luna di Planet_4 non deve avere nuvole proprie.");
                Assert.IsTrue(planet4.backgroundHero.hasClouds, "Il gigante gassoso sullo sfondo di Planet_4 deve avere nuvole indipendenti.");

                gen.Generate(planet4);
                Assert.IsNull(planetRoot.transform.Find("Proc_Clouds"), "La luna senza nuvole non deve generare Proc_Clouds.");
                Transform bgHero = planetRoot.transform.Find("Proc_BackgroundHero");
                Assert.IsNotNull(bgHero, "Generate(Planet_4) deve creare Proc_BackgroundHero.");
                Assert.IsNotNull(bgHero.Find("Proc_BgSurface"), "Il gigante sullo sfondo deve avere Proc_BgSurface.");
                Assert.IsNotNull(bgHero.Find("Proc_BgAtmosphere"), "Il gigante sullo sfondo deve avere atmosfera separata Proc_BgAtmosphere.");
                Assert.IsNotNull(bgHero.Find("Proc_BgClouds"), "Il gigante sullo sfondo deve avere nuvole separate Proc_BgClouds.");
                Assert.IsNotNull(bgHero.Find("Proc_BgRing"), "Planet_4 deve generare l'anello sul gigante di sfondo.");
            }

            if (planet1 != null)
            {
                customVisual.radius = 1.0f;
                customVisual.backgroundHero.mode = BackgroundCelestialMode.VisualDataAsset;
                customVisual.backgroundHero.backgroundVisualAsset = planet1;
                customVisual.backgroundHero.visualAssetScaleMultiplier = 10f;
                gen.Generate(customVisual);
                Transform assetHero = planetRoot.transform.Find("Proc_BackgroundHero");
                Assert.IsNotNull(assetHero, "VisualDataAsset deve generare Proc_BackgroundHero.");
                Transform assetSurf = assetHero.Find("Proc_BgSurface");
                Assert.IsNotNull(assetSurf, "VisualDataAsset deve generare Proc_BgSurface.");
                Assert.AreEqual(planet1.radius * 10f, assetSurf.localScale.x, 0.01f);
                if (planet1.hasClouds && planet1.cloudTexture != null && gen.baseCloudMaterial != null)
                {
                    Assert.IsNotNull(assetHero.Find("Proc_BgClouds"), "VisualDataAsset con nuvole deve generare Proc_BgClouds.");
                }
            }

            customVisual.radius = 1.0f;
            customVisual.backgroundHero.mode = BackgroundCelestialMode.CustomPrefab;
            customVisual.backgroundHero.customPrefab = customPrefab;
            customVisual.backgroundHero.customPrefabScale = 2.5f;
            gen.Generate(customVisual);
            Transform customHero = planetRoot.transform.Find("Proc_BackgroundHero");
            Assert.IsNotNull(customHero, "CustomPrefab deve generare Proc_BackgroundHero.");
            Transform customChild = customHero.Find("Proc_BgCustomHero");
            Assert.IsNotNull(customChild, "CustomPrefab deve istanziare Proc_BgCustomHero.");
            Assert.AreEqual(2.5f, customChild.localScale.x, 0.001f);

            if (planet2 != null)
            {
                gen.Generate(planet2);
                Assert.IsNull(planetRoot.transform.Find("Proc_BackgroundHero"),
                    "Passando a un pianeta senza sfondo, Proc_BackgroundHero deve essere ripulito.");
            }
        }
        finally
        {
            Object.DestroyImmediate(customVisual);
            Object.DestroyImmediate(customPrefab);
            Object.DestroyImmediate(planetRoot);
        }
    }

    [Test]
    public void Test14_OrbitalStationManager_LoadDataWithZeroRingLevel_ResetsMegastructureStage()
    {
        OrbitalMegastructureManager preexistingMega = Object.FindFirstObjectByType<OrbitalMegastructureManager>();
        int prevStage = preexistingMega != null ? preexistingMega.CurrentActiveStageIndex : -1;

        GameObject stationGo = preexistingMega == null ? new GameObject("TestMegastructure") : null;
        GameObject stage0 = null;
        if (stationGo != null)
        {
            stage0 = new GameObject("Stage0");
            stage0.transform.SetParent(stationGo.transform);
            stage0.SetActive(true);
        }

        GameObject mgrGo = new GameObject("TestStationMgrLoad");
        try
        {
            OrbitalMegastructureManager targetMega = preexistingMega;
            if (targetMega == null)
            {
                targetMega = stationGo.AddComponent<OrbitalMegastructureManager>();
                targetMega.constructionStages.Add(new MegastructureStage { stageName = "S1", visualModel = stage0 });
            }

            if (targetMega.constructionStages != null && targetMega.constructionStages.Count > 0)
            {
                targetMega.SetStage(0);
            }

            var stationMgr = mgrGo.AddComponent<OrbitalStationManager>();
            stationMgr.InitializeDatabase();

            SaveData emptySave = new SaveData();
            stationMgr.LoadData(emptySave);

            Assert.AreEqual(-1, targetMega.CurrentActiveStageIndex,
                "LoadData senza anelli costruiti deve riportare OrbitalMegastructureManager allo stadio -1.");
            if (stage0 != null)
            {
                Assert.IsFalse(stage0.activeSelf,
                    "LoadData senza anelli costruiti deve spegnere eventuali stadi attivi residui.");
            }
        }
        finally
        {
            if (preexistingMega != null)
            {
                preexistingMega.SetStage(prevStage);
            }
            Object.DestroyImmediate(mgrGo);
            if (stationGo != null) Object.DestroyImmediate(stationGo);
        }
    }

    [Test]
    public void Test16_FreeOrbitCamera_IdentityAnd360OrbitAndZoomBounds()
    {
        Vector3 target = Vector3.zero;
        Vector3 baseCam = new Vector3(0f, 0f, -6f);
        Vector3 up = Vector3.up;

        // Identità esatta quando l'utente non tocca la camera
        Vector3 identityPos = InterplanetaryTransitManager.ComputeFreeOrbitCameraPosition(
            baseCam, target, up, 0f, 0f, 1f, 2.4f, 2.2f, Vector3.right, out Vector3 identityUp);
        Assert.AreEqual(0f, Vector3.Distance(baseCam, identityPos), 0.0001f);
        Assert.Greater(Vector3.Dot(identityUp, Vector3.up), 0.9999f);

        // Rotazione di 180° (guardare indietro verso Universo A)
        Vector3 backPos = InterplanetaryTransitManager.ComputeFreeOrbitCameraPosition(
            baseCam, target, up, 180f, 0f, 1f, 2.4f, 2.2f, Vector3.right, out _);
        Assert.AreEqual(0f, Vector3.Distance(new Vector3(0f, 0f, 6f), backPos), 0.001f);

        // Clamp zoom minimo e massimo
        Vector3 zoomedIn = InterplanetaryTransitManager.ComputeFreeOrbitCameraPosition(
            baseCam, target, up, 0f, 0f, 0.1f, 2.4f, 2.2f, Vector3.right, out _);
        Assert.AreEqual(2.4f, Vector3.Distance(target, zoomedIn), 0.001f);

        Vector3 zoomedOut = InterplanetaryTransitManager.ComputeFreeOrbitCameraPosition(
            baseCam, target, up, 0f, 0f, 5.0f, 2.4f, 2.2f, Vector3.right, out _);
        Assert.AreEqual(6f * 2.2f, Vector3.Distance(target, zoomedOut), 0.001f);

        // Pitch positivo solleva la camera verso il polo nord
        Vector3 pitchedUp = InterplanetaryTransitManager.ComputeFreeOrbitCameraPosition(
            baseCam, target, up, 0f, 45f, 1f, 2.4f, 2.2f, Vector3.right, out _);
        Assert.Greater(pitchedUp.y, 4.0f);
    }

    [Test]
    public void Test17_ResolvePlanetCollision_PreventsPenetrationAndTunnelingDuringStationDeparture()
    {
        Vector3 planetPos = Vector3.zero;
        float minClearance = 2.6f;
        Vector3 lateralAxis = Vector3.right;

        // 1. Fase 1: zoom diretto verso il pianeta si ferma esattamente su minClearance
        Vector3 prevPhase1 = new Vector3(0f, 0f, -4.0f);
        Vector3 desiredInside = new Vector3(0f, 0f, -1.0f);
        Vector3 clampedPhase1 = InterplanetaryTransitManager.ResolvePlanetCollision(
            desiredInside, prevPhase1, planetPos, minClearance, lateralAxis, planetPos);
        Assert.GreaterOrEqual(Vector3.Distance(clampedPhase1, planetPos), minClearance - 0.001f);
        Assert.IsFalse(InterplanetaryTransitManager.SegmentIntersectsSphere(prevPhase1, clampedPhase1, planetPos, minClearance - 0.01f));

        // 2. Fase 2: stazione in partenza, camera che tenta di attraversare il pianeta frontalmente (antipodale)
        Vector3 prevRear = new Vector3(0f, 0f, -3.2f);
        Vector3 stationMoving = new Vector3(0f, 0f, 8.0f);
        Vector3 desiredOpposite = new Vector3(0f, 0f, 3.2f);

        Vector3 curr = prevRear;
        for (int i = 0; i < 60; i++)
        {
            Vector3 next = InterplanetaryTransitManager.ResolvePlanetCollision(
                desiredOpposite, curr, planetPos, minClearance, lateralAxis, stationMoving);

            Assert.GreaterOrEqual(Vector3.Distance(next, planetPos), minClearance - 0.001f,
                $"Step {i}: la camera non deve mai penetrare la sfera del vecchio pianeta.");
            Assert.IsFalse(InterplanetaryTransitManager.SegmentIntersectsSphere(curr, next, planetPos, minClearance - 0.01f),
                $"Step {i}: la traiettoria tra due frame non deve attraversare il vecchio pianeta.");

            curr = next;
        }
        Assert.Less(Vector3.Distance(curr, desiredOpposite), 0.1f,
            "La camera deve aggirare fluidamente il vecchio pianeta fino a raggiungere il lato opposto.");

        // 3. Stress test: rotazione libera 360° mentre la stazione si allontana dal pianeta
        curr = new Vector3(0f, 0f, -5.8f);
        for (int step = 0; step <= 80; step++)
        {
            float u = step / 80f;
            Vector3 stationPos = Vector3.Lerp(Vector3.zero, new Vector3(0f, 0f, 12.5f), u);
            Vector3 baseCam = InterplanetaryTransitManager.ComputePhase2CameraPosition(
                u, new Vector3(0f, 0f, -5.8f), stationPos - new Vector3(0f, 0f, 3.9f) + new Vector3(1.9f, 1.0f, 0f),
                planetPos, Vector3.forward, lateralAxis, Vector3.up, 3.6f, 8.8f, minClearance);

            float userYaw = u * 360f * 2f; // Due giri completi durante la partenza
            float userPitch = Mathf.Sin(u * Mathf.PI * 4f) * 65f;
            Vector3 desiredCam = InterplanetaryTransitManager.ComputeFreeOrbitCameraPosition(
                baseCam, stationPos, Vector3.up, userYaw, userPitch, 0.6f, 2.4f, 2.2f, lateralAxis, out _);

            Vector3 resolved = InterplanetaryTransitManager.ResolvePlanetCollision(
                desiredCam, curr, planetPos, minClearance, lateralAxis, stationPos);

            Assert.GreaterOrEqual(Vector3.Distance(resolved, planetPos), minClearance - 0.001f,
                $"Stress step {step} (u={u:F2}): violata distanza minima dal vecchio pianeta.");
            Assert.IsFalse(InterplanetaryTransitManager.SegmentIntersectsSphere(curr, resolved, planetPos, minClearance - 0.01f),
                $"Stress step {step} (u={u:F2}): tunneling attraverso il vecchio pianeta rilevato.");

            curr = resolved;
        }
    }

    [Test]
    public void Test18_PlanetOrbitCamera_EndExternalCinematicPreservesCurrentPitchForSmoothClamp()
    {
        GameObject camGo = new GameObject("TestOrbitSmoothHandoff");
        GameObject targetGo = new GameObject("TestPlanetHandoff");
        try
        {
            var orbitCam = camGo.AddComponent<PlanetOrbitCamera>();
            orbitCam.planetTarget = targetGo.transform;
            orbitCam.maxVerticalAngleNorth = 30f;
            orbitCam.maxVerticalAngleSouth = 30f;
            orbitCam.minDistance = 3.5f;
            orbitCam.maxDistance = 8.0f;

            orbitCam.BeginExternalCinematic();
            // Simula uscita dalla cinematica guardando dall'alto a ~55°
            Quaternion steep = Quaternion.Euler(55f, 20f, 0f);
            camGo.transform.position = targetGo.transform.position + steep * new Vector3(0f, 0f, -6f);
            camGo.transform.LookAt(targetGo.transform.position);

            orbitCam.EndExternalCinematic(syncFromCurrentTransform: true);
            Assert.Greater(orbitCam.CurrentAngleV, 50f,
                "EndExternalCinematic deve preservare il pitch corrente per un rientro fluido senza scatti.");
        }
        finally
        {
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(targetGo);
        }
    }

    [Test]
    public void Test19_Phase4WormholeCollapse_ShrinksSmoothlyToZeroBeforeCleanup()
    {
        float prevL = 0f;
        float prevScale = 1.0f;
        bool cleanupTriggered = false;

        for (int i = 0; i <= 100; i++)
        {
            float u = i / 100f;
            InterplanetaryTransitManager.ComputePhase4WormholeOpticalState(
                u, 14.0f, out float lCam, out float collapseScale, out bool shouldCleanup);

            Assert.GreaterOrEqual(lCam, prevL - 1e-5f, $"A u={u:F2} lCam non deve tornare indietro.");
            Assert.LessOrEqual(collapseScale, prevScale + 1e-5f, $"A u={u:F2} la scala di chiusura deve ridursi monotonicamente.");
            Assert.GreaterOrEqual(collapseScale, 0f);
            Assert.LessOrEqual(collapseScale, 1f);

            if (u < InterplanetaryTransitManager.Phase4CollapseEndU)
            {
                Assert.IsFalse(shouldCleanup, $"A u={u:F2} il varco non ha ancora finito di ridursi a 0 e non deve essere distrutto.");
            }
            if (shouldCleanup)
            {
                cleanupTriggered = true;
                Assert.AreEqual(0f, collapseScale, 0.0001f, "Il cleanup deve avvenire solo dopo che la scala del varco è scesa a 0.");
            }

            prevL = lCam;
            prevScale = collapseScale;
        }

        Assert.IsTrue(cleanupTriggered, "La cupola geodetica deve chiudersi al termine della riduzione.");
        Assert.AreEqual(0f, prevScale, 0.0001f);

        GameObject go = new GameObject("TestGeodesicCollapseProp");
        Cubemap dummyA = new Cubemap(16, TextureFormat.RGBA32, false);
        Cubemap dummyB = new Cubemap(16, TextureFormat.RGBA32, false);
        try
        {
            var ctrl = go.AddComponent<WormholeGeodesicController>();
            ctrl.Initialize(dummyA, dummyB);
            Assert.AreEqual(1.0f, ctrl.SkyMaterialInstance.GetFloat("_PortalCollapseScale"), 0.001f);

            ctrl.UpdateOpticalState(24f, Vector3.forward, Vector3.zero, portalCollapseScale: 0.35f);
            Assert.AreEqual(0.35f, ctrl.SkyMaterialInstance.GetFloat("_PortalCollapseScale"), 0.001f);
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(dummyA);
            Object.DestroyImmediate(dummyB);
        }
    }

    [Test]
    public void Test20_Phase4ForcedForwardCamera_TurnsSmoothlyToNewPlanetByShortestArc()
    {
        // Prima della soglia di ritorno forzato il controllo rimane libero
        bool forcedEarly = InterplanetaryTransitManager.ComputePhase4ForcedForwardCameraOffsets(
            0.25f, 180f, 35f, 0.7f, out float y0, out float p0, out float z0);
        Assert.IsFalse(forcedEarly);
        Assert.AreEqual(180f, y0, 0.001f);
        Assert.AreEqual(35f, p0, 0.001f);
        Assert.AreEqual(0.7f, z0, 0.001f);

        // Quando scatta il ritorno forzato da 180° indietro (o anche > 360°), ruota tramite arco più corto fino a 0°
        float prevAbsYaw = 180f;
        for (int i = 50; i <= 100; i++)
        {
            float u = i / 100f;
            bool forced = InterplanetaryTransitManager.ComputePhase4ForcedForwardCameraOffsets(
                u, 540f, -40f, 1.8f, out float yaw, out float pitch, out float zoom);
            Assert.IsTrue(forced);
            Assert.LessOrEqual(Mathf.Abs(yaw), prevAbsYaw + 1e-4f, $"A u={u:F2} yaw deve convergere monotonicamente verso 0.");
            prevAbsYaw = Mathf.Abs(yaw);

            if (u >= InterplanetaryTransitManager.Phase4ForceForwardEndU)
            {
                Assert.AreEqual(0f, yaw, 0.0001f);
                Assert.AreEqual(0f, pitch, 0.0001f);
                Assert.AreEqual(1f, zoom, 0.0001f);
            }
        }

        // Arco più corto per 350° -> deve passare da -10° a 0°, non tornare indietro di 350°
        InterplanetaryTransitManager.ComputePhase4ForcedForwardCameraOffsets(
            0.71f, 350f, 0f, 1f, out float shortArcYaw, out _, out _);
        Assert.Less(shortArcYaw, 0f);
        Assert.Greater(shortArcYaw, -10f);
    }

    [Test]
    public void Test21_SuperCondenser_PreservesPositionBetweenIridiumAndAstrolabeDuringCruise()
    {
        GameObject planetGo = new GameObject("TestPlanetCenter");
        GameObject stationGo = new GameObject("TestStationRoot");
        GameObject iridiumGo = new GameObject("Iridium_Container");
        GameObject astrolabeGo = new GameObject("TheoryAstrolabe");
        GameObject condenserGo = new GameObject("Super_Condenser");

        try
        {
            planetGo.transform.position = Vector3.zero;
            stationGo.transform.position = Vector3.zero;
            stationGo.transform.rotation = Quaternion.Euler(45f, -45f, -90f);

            var station = stationGo.AddComponent<OrbitalStructure>();
            station.planetTarget = planetGo.transform;

            iridiumGo.transform.SetParent(stationGo.transform, false);
            iridiumGo.transform.localPosition = new Vector3(-1.4029613f, 0f, -0.8099999f);

            astrolabeGo.transform.SetParent(stationGo.transform, false);
            astrolabeGo.transform.localPosition = new Vector3(-0.80999994f, 0f, -1.4029611f);

            condenserGo.transform.SetParent(stationGo.transform, false);
            var condenser = condenserGo.AddComponent<SuperCondenserController>();

            // 1. Posa orbitale iniziale (stazione ferma sul pianeta)
            condenser.SyncAdaptiveTransformImmediate();
            Vector3 orbitOffsetFromStation = condenserGo.transform.position - stationGo.transform.position;
            Vector3 orbitOffsetFromIridium = condenserGo.transform.position - iridiumGo.transform.position;
            Vector3 orbitOffsetFromAstrolabe = condenserGo.transform.position - astrolabeGo.transform.position;

            // Equidistante tra sfera dell'Iridio e sfera dei Dati (Astrolabio)
            Assert.AreEqual(
                Vector3.Distance(condenserGo.transform.position, iridiumGo.transform.position),
                Vector3.Distance(condenserGo.transform.position, astrolabeGo.transform.position),
                0.01f);

            // 2. Avvio crociera e spostamento lungo il varco spazio-temporale
            station.StartTransitCruise();
            stationGo.transform.position = new Vector3(4.2f, -1.5f, 18.5f);
            condenser.SyncAdaptiveTransformImmediate();

            Vector3 cruiseOffsetFromStation = condenserGo.transform.position - stationGo.transform.position;
            Vector3 cruiseOffsetFromIridium = condenserGo.transform.position - iridiumGo.transform.position;
            Vector3 cruiseOffsetFromAstrolabe = condenserGo.transform.position - astrolabeGo.transform.position;

            Assert.AreEqual(0f, Vector3.Distance(orbitOffsetFromStation, cruiseOffsetFromStation), 0.0001f,
                "Durante la crociera il SuperCondensatore deve mantenere la stessa posizione relativa alla stazione.");
            Assert.AreEqual(0f, Vector3.Distance(orbitOffsetFromIridium, cruiseOffsetFromIridium), 0.0001f,
                "Durante la crociera il SuperCondensatore deve restare alla stessa distanza relativa dalla sfera dell'Iridio.");
            Assert.AreEqual(0f, Vector3.Distance(orbitOffsetFromAstrolabe, cruiseOffsetFromAstrolabe), 0.0001f,
                "Durante la crociera il SuperCondensatore deve restare alla stessa distanza relativa dall'Astrolabio.");

            // 3. Attracco al nuovo pianeta (stessa posizione senza scatti)
            station.DockAfterTransit(planetGo.transform, Vector3.zero, stationGo.transform.rotation);
            condenser.SyncAdaptiveTransformImmediate();
            Assert.AreEqual(0f, Vector3.Distance(orbitOffsetFromStation, condenserGo.transform.position - stationGo.transform.position), 0.0001f);
        }
        finally
        {
            Object.DestroyImmediate(condenserGo);
            Object.DestroyImmediate(astrolabeGo);
            Object.DestroyImmediate(iridiumGo);
            Object.DestroyImmediate(stationGo);
            Object.DestroyImmediate(planetGo);
        }
    }
}
#endif
