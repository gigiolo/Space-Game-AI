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
            "Assets/Materials_Shader/Shader_WormholeGeodesicSky.shader"
        };
        string[] shaderNames =
        {
            "SpaceGame/WormholeGeodesicPortal",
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

        // 3. Deflessione multi-giro vicino alla sfera di fotoni |b| -> rho quando a > 0 (senza plateau a 8*PI)
        var grazingB = WormholeGeodesicLutGenerator.EvaluateGeodesic(lNeg, psiCrit * 0.995, rho, a, w);
        Assert.Greater(grazingB.DeltaPhi, Mathf.PI * 2.0, "Vicino a |b| = rho con a > 0 devono comparire avvolgimenti multipli > 2*PI.");

        var deepNeckRing = WormholeGeodesicLutGenerator.EvaluateGeodesic(0.0, 87.5 * System.Math.PI / 180.0, rho, a, w);
        Assert.Greater(deepNeckRing.DeltaPhi, 35.0, "Nel collo a 87.5° la deflessione deve superare 8*PI preservando gli anelli annidati.");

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

            // Verifica che a psi = PI (riga 63) R=deltaPhi valga ~0 e che al centro del collo (colonna 31/32, riga 31) la caustica sia forte
            Assert.Less(pixels[63 * 64 + 0].r, 0.05f, "A psi=PI deltaPhi deve essere ~0 senza salto discontinuo.");
            Assert.Greater(pixels[31 * 64 + 31].b, 0.5f, "Nella fascia equatoriale del collo la caustica deve restare attiva.");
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
        Material skyMat = Resources.Load<Material>(WormholeGeodesicController.DEFAULT_SKY_MAT_RESOURCES_PATH);
        Assert.IsNotNull(portalMat, "Mat_WormholeGeodesicPortal deve essere caricabile da Resources.");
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
            Material surfMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Shader Graphs_Shader_Planet.mat");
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
        GameObject customPrefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        PlanetVisualData customVisual = ScriptableObject.CreateInstance<PlanetVisualData>();

        try
        {
            var gen = planetRoot.AddComponent<PlanetGenerator>();
            Material surfMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Shader Graphs_Shader_Planet.mat");
            if (surfMat == null) surfMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gen.baseSurfaceMaterial = surfMat;
            gen.baseAtmosphereMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials_Shader/Mat_Atmosphere_Base.mat");

            if (planet4 != null)
            {
                Assert.AreEqual(1f, planet4.radius, 0.01f, "Planet_4 deve avere raggio normalizzato 1.0 come luna.");
                Assert.AreEqual(BackgroundCelestialMode.ProceduralPlanet, planet4.backgroundHero.mode,
                    "Planet_4 deve avere il gigante gassoso sullo sfondo.");

                gen.Generate(planet4);
                Transform bgHero = planetRoot.transform.Find("Proc_BackgroundHero");
                Assert.IsNotNull(bgHero, "Generate(Planet_4) deve creare Proc_BackgroundHero.");
                Assert.IsNotNull(bgHero.Find("Proc_BgSurface"), "Il gigante sullo sfondo deve avere Proc_BgSurface.");
                Assert.IsNotNull(bgHero.Find("Proc_BgRing"), "Planet_4 deve generare l'anello sul gigante di sfondo.");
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
}
#endif
