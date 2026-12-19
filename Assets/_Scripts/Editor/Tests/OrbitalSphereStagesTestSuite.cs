// --- File: _Scripts/Editor/Tests/OrbitalSphereStagesTestSuite.cs ---
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

[TestFixture]
public class OrbitalSphereStagesTestSuite
{
    [Test]
    public void Test01_ProfileRadiusProgression_MatchesConfigurableGrowthPercent()
    {
        OrbitalSphereScaleProfile profile = ScriptableObject.CreateInstance<OrbitalSphereScaleProfile>();
        try
        {
            profile.baseRadiusLevel1 = 0.20f;
            profile.radiusGrowthPercentPerLevel = 0.30f;

            Assert.AreEqual(0.20f, profile.GetRadiusForLevel(1), 1e-4f);
            Assert.AreEqual(0.26f, profile.GetRadiusForLevel(2), 1e-4f);
            Assert.AreEqual(0.338f, profile.GetRadiusForLevel(3), 1e-4f);
            Assert.AreEqual(0.4394f, profile.GetRadiusForLevel(4), 1e-4f);
            Assert.AreEqual(0.57122f, profile.GetRadiusForLevel(5), 1e-4f);

            // Modifica dinamica della percentuale di incremento
            profile.radiusGrowthPercentPerLevel = 0.20f;
            Assert.AreEqual(0.20f, profile.GetRadiusForLevel(1), 1e-4f);
            Assert.AreEqual(0.24f, profile.GetRadiusForLevel(2), 1e-4f);
            Assert.AreEqual(0.288f, profile.GetRadiusForLevel(3), 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(profile);
        }
    }

    [Test]
    public void Test02_AllThreeSpheres_MatchExactStandardRadiusPerLevel()
    {
        OrbitalSphereScaleProfile profile = ScriptableObject.CreateInstance<OrbitalSphereScaleProfile>();
        OrbitalSphereScaleProfile.SetActiveOverride(profile);

        var prevCond = SuperCondenserController.Instance;
        var prevVault = IridiumVaultController.Instance;
        var prevAstro = TheoryAstrolabeController.Instance;
        var prevOsm = OrbitalStationManager.Instance;
        var prevDm = DroneManager.Instance;

        GameObject goOsm = new GameObject("Test_OSM");
        GameObject goDm = new GameObject("Test_DM");

        GameObject condRoot = new GameObject("Super_Condenser");
        GameObject condVisual = new GameObject("VisualRoot");
        condVisual.transform.SetParent(condRoot.transform, false);

        GameObject vaultParent = new GameObject("Iridium_Container");
        GameObject vaultSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        vaultSphere.name = "Iridium_container";
        vaultSphere.transform.SetParent(vaultParent.transform, false);

        GameObject astroRoot = new GameObject("TheoryAstrolabe");

        try
        {
            OrbitalStationManager osm = goOsm.AddComponent<OrbitalStationManager>();
            DroneManager dm = goDm.AddComponent<DroneManager>();
            SetStaticInstance(typeof(OrbitalStationManager), osm);
            SetStaticInstance(typeof(DroneManager), dm);
            osm.InitializeDatabase();

            // Setup SuperCondenser
            SuperCondenserController cond = condRoot.AddComponent<SuperCondenserController>();
            SetPrivateField(cond, "visualRoot", condVisual);
            SetStaticInstance(typeof(SuperCondenserController), cond);

            // Setup IridiumVault
            IridiumVaultController vault = vaultSphere.AddComponent<IridiumVaultController>();
            SetStaticInstance(typeof(IridiumVaultController), vault);

            // Setup TheoryAstrolabe
            TheoryAstrolabeController astro = astroRoot.AddComponent<TheoryAstrolabeController>();
            SetStaticInstance(typeof(TheoryAstrolabeController), astro);

            float prevCoreScale = -1f;
            int prevCondFreq = 0;
            int prevVaultSubdiv = 0;

            for (int lvl = 1; lvl <= 5; lvl++)
            {
                float expectedRadius = profile.GetRadiusForLevel(lvl);

                osm.GetPiece("mod_condenser").currentLevel = lvl;
                osm.GetPiece("mod_vault").currentLevel = lvl;
                osm.GetPiece("mod_astrolabe").currentLevel = lvl;

                cond.ApplyStageLevel(lvl, instant: true);
                vault.ApplyStageLevel(lvl, instant: true);
                astro.ApplyStageLevel(lvl, instant: true);

                // 1. Tutte e tre le sfere hanno lo stesso identico raggio standard
                float condOuterRadius = condVisual.transform.lossyScale.x * 0.5f;
                float vaultOuterRadius = vault.GetSphereWorldRadius();
                float astroOuterRadius = astro.CurrentOuterRadius;

                Assert.AreEqual(expectedRadius, condOuterRadius, 0.002f, $"SuperCondenser raggio errato al Lv.{lvl}");
                Assert.AreEqual(expectedRadius, vaultOuterRadius, 0.002f, $"IridiumVault raggio errato al Lv.{lvl}");
                Assert.AreEqual(expectedRadius, astroOuterRadius, 0.002f, $"TheoryAstrolabe raggio errato al Lv.{lvl}");

                // 2. SuperCondenser: cresce anche la sfera centrale e aumentano gli esagoni/pentagoni
                Transform condCore = condVisual.transform.Find("Placeholder_Core");
                Assert.IsNotNull(condCore);
                float condCoreRadius = condCore.lossyScale.x * 0.5f;
                Assert.Greater(condCoreRadius, prevCoreScale, $"Il nucleo del SuperCondensatore deve crescere al Lv.{lvl}");
                prevCoreScale = condCoreRadius;

                int condFreq = GetPrivateField<int>(cond, "geodesicFrequency");
                Assert.Greater(condFreq, prevCondFreq, $"geodesicFrequency deve aumentare al Lv.{lvl}");
                prevCondFreq = condFreq;

                // 3. IridiumVault: aumentano le suddivisioni delle tessere mantenendo costante la dimensione tessera
                int vaultSubdiv = GetPrivateField<int>(vault, "tileSubdivisions");
                Assert.Greater(vaultSubdiv, prevVaultSubdiv, $"tileSubdivisions deve aumentare al Lv.{lvl}");
                prevVaultSubdiv = vaultSubdiv;

                // 4. Astrolabio: L anelli attivi, ogni anello i dentro R(i), e dimensioni base costanti
                Transform ringsContainer = astroRoot.transform.Find("Astrolabe_Rings");
                Assert.IsNotNull(ringsContainer);
                int activeRings = 0;
                for (int r = 0; r < ringsContainer.childCount; r++)
                {
                    if (ringsContainer.GetChild(r).gameObject.activeSelf) activeRings++;
                }
                Assert.AreEqual(lvl, activeRings, $"Astrolabio Lv.{lvl} deve avere esattamente {lvl} anelli visibili.");
                Assert.AreEqual(lvl, dm.GetMaxActiveTheories(), $"Astrolabio Lv.{lvl} deve sbloccare {lvl} slot teoria.");

                float astroCoreDiameter = GetPrivateField<MeshRenderer>(astro, "coreRenderer").transform.localScale.x;
                Assert.AreEqual(profile.astrolabeCoreRadius * 2f, astroCoreDiameter, 0.0005f, "Il nucleo dell'Astrolabio deve restare fisso.");

                float ringCenterR = profile.GetAstrolabeRingRadius(lvl - 1);
                float ringMaxExtent = ringCenterR + Mathf.Max(profile.astrolabeRingRadialThickness * 0.5f, profile.astrolabeLevelNodeRadius);
                Assert.Less(ringMaxExtent, expectedRadius, $"L'anello {lvl} con le gemme deve restare dentro R({lvl}) = {expectedRadius}.");
            }
        }
        finally
        {
            OrbitalSphereScaleProfile.SetActiveOverride(null);
            SetStaticInstance(typeof(SuperCondenserController), prevCond);
            SetStaticInstance(typeof(IridiumVaultController), prevVault);
            SetStaticInstance(typeof(TheoryAstrolabeController), prevAstro);
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(DroneManager), prevDm);

            Object.DestroyImmediate(goOsm);
            Object.DestroyImmediate(goDm);
            Object.DestroyImmediate(condRoot);
            Object.DestroyImmediate(vaultParent);
            Object.DestroyImmediate(astroRoot);
            Object.DestroyImmediate(profile);
        }
    }

    [Test]
    public void Test03_UpgradeHoloPreview_SpawnsExternalShellAtTargetRadiusAndFadesCleanly()
    {
        OrbitalSphereScaleProfile profile = ScriptableObject.CreateInstance<OrbitalSphereScaleProfile>();
        OrbitalSphereScaleProfile.SetActiveOverride(profile);

        var prevCond = SuperCondenserController.Instance;
        var prevVault = IridiumVaultController.Instance;
        var prevAstro = TheoryAstrolabeController.Instance;
        var prevOsm = OrbitalStationManager.Instance;
        var prevVisual = StationConstructionVisualController.Instance;

        GameObject goOsm = new GameObject("Test_OSM");
        GameObject goVisual = new GameObject("Test_VisualCtrl");
        GameObject condRoot = new GameObject("Super_Condenser");
        GameObject condVisual = new GameObject("VisualRoot");
        condVisual.transform.SetParent(condRoot.transform, false);
        GameObject astroRoot = new GameObject("TheoryAstrolabe");

        try
        {
            OrbitalStationManager osm = goOsm.AddComponent<OrbitalStationManager>();
            SetStaticInstance(typeof(OrbitalStationManager), osm);
            osm.InitializeDatabase();
            osm.GetPiece("mod_condenser").currentLevel = 1;
            osm.GetPiece("mod_astrolabe").currentLevel = 1;

            SuperCondenserController cond = condRoot.AddComponent<SuperCondenserController>();
            SetPrivateField(cond, "visualRoot", condVisual);
            SetStaticInstance(typeof(SuperCondenserController), cond);
            cond.ApplyStageLevel(1, instant: true);

            TheoryAstrolabeController astro = astroRoot.AddComponent<TheoryAstrolabeController>();
            SetStaticInstance(typeof(TheoryAstrolabeController), astro);
            astro.ApplyStageLevel(1, instant: true);

            StationConstructionVisualController vCtrl = goVisual.AddComponent<StationConstructionVisualController>();
            SetStaticInstance(typeof(StationConstructionVisualController), vCtrl);
            SetPrivateField(vCtrl, "_mpb", new MaterialPropertyBlock());

            // Simula upgrade Liv. 1 -> Liv. 2 del Supercondensatore
            var condJob = new StationConstructionJob { pieceId = "mod_condenser", targetLevel = 2, durationSeconds = 10f };
            InvokePrivateMethod(vCtrl, "PrepareVisualsForJob", condJob);

            GameObject condHoloShell = GameObject.Find("UpgradeHoloShell_mod_condenser");
            Assert.IsNotNull(condHoloShell, "Deve comparire il guscio olografico esterno per mod_condenser Liv. 2.");
            float expectedR2 = profile.GetRadiusForLevel(2);
            Assert.AreEqual(expectedR2, condHoloShell.transform.lossyScale.x * 0.5f, 0.002f, "Il guscio olografico deve avere esattamente il raggio R(2).");
            // Il modello reale resta al raggio Liv. 1 durante il cantiere
            Assert.AreEqual(profile.GetRadiusForLevel(1), condVisual.transform.lossyScale.x * 0.5f, 0.002f);

            // Simula upgrade Liv. 1 -> Liv. 2 dell'Astrolabio (guscio R(2) + 2° anello olografico)
            var astroJob = new StationConstructionJob { pieceId = "mod_astrolabe", targetLevel = 2, durationSeconds = 10f };
            InvokePrivateMethod(vCtrl, "PrepareVisualsForJob", astroJob);

            GameObject astroHoloShell = GameObject.Find("UpgradeHoloShell_mod_astrolabe");
            Assert.IsNotNull(astroHoloShell, "Deve comparire il guscio olografico esterno per mod_astrolabe Liv. 2.");
            Assert.AreEqual(expectedR2, astroHoloShell.transform.lossyScale.x * 0.5f, 0.002f);

            Transform ringsContainer = astroRoot.transform.Find("Astrolabe_Rings");
            Assert.IsNotNull(ringsContainer);
            Assert.GreaterOrEqual(ringsContainer.childCount, 2, "Durante l'upgrade al Liv. 2 deve comparire il 2° anello in anteprima.");
            Assert.IsTrue(ringsContainer.GetChild(1).gameObject.activeSelf);

            InvokePrivateMethod(vCtrl, "ResetVisualsForPiece", "mod_condenser");
            InvokePrivateMethod(vCtrl, "ResetVisualsForPiece", "mod_astrolabe");
            Assert.IsNull(GameObject.Find("UpgradeHoloShell_mod_condenser"));
            Assert.IsNull(GameObject.Find("UpgradeHoloShell_mod_astrolabe"));
        }
        finally
        {
            OrbitalSphereScaleProfile.SetActiveOverride(null);
            SetStaticInstance(typeof(SuperCondenserController), prevCond);
            SetStaticInstance(typeof(IridiumVaultController), prevVault);
            SetStaticInstance(typeof(TheoryAstrolabeController), prevAstro);
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(StationConstructionVisualController), prevVisual);

            Object.DestroyImmediate(goOsm);
            Object.DestroyImmediate(goVisual);
            Object.DestroyImmediate(condRoot);
            Object.DestroyImmediate(astroRoot);
            Object.DestroyImmediate(profile);
        }
    }

    [Test]
    public void Test04_SaveLoadRoundTrip_PreservesAstrolabeLevelAndEquippedTheories()
    {
        var prevOsm = OrbitalStationManager.Instance;
        var prevDm = DroneManager.Instance;
        var prevSb = StationBonuses.Instance;

        GameObject goOsm = new GameObject("Test_OSM");
        GameObject goDm = new GameObject("Test_DM");
        GameObject goSb = new GameObject("Test_SB");

        try
        {
            OrbitalStationManager osm = goOsm.AddComponent<OrbitalStationManager>();
            DroneManager dm = goDm.AddComponent<DroneManager>();
            StationBonuses sb = goSb.AddComponent<StationBonuses>();
            SetStaticInstance(typeof(OrbitalStationManager), osm);
            SetStaticInstance(typeof(DroneManager), dm);
            SetStaticInstance(typeof(StationBonuses), sb);

            osm.InitializeDatabase();
            PhysicalTheorySO[] loadedTheories = Resources.LoadAll<PhysicalTheorySO>("PhysicalTheories");
            dm.allTheories = new List<PhysicalTheorySO>(loadedTheories);
            foreach (var th in loadedTheories)
            {
                dm.theoryDatabase[th.id] = new DroneManager.RuntimeTheory { level = 1, accumulatedData = 0 };
            }

            osm.GetPiece("mod_astrolabe").currentLevel = 4;
            dm.SyncMaxActiveTheories();
            Assert.AreEqual(4, dm.GetMaxActiveTheories());
            Assert.IsTrue(dm.TryEquipTheory(loadedTheories[0].id, 0));
            Assert.IsTrue(dm.TryEquipTheory(loadedTheories[1].id, 1));
            Assert.IsTrue(dm.TryEquipTheory(loadedTheories[2].id, 2));
            Assert.IsTrue(dm.TryEquipTheory(loadedTheories[3].id, 3));

            SaveData data = new SaveData();
            osm.SaveData(data);
            dm.SaveData(data);
            Assert.AreEqual(4, data.stationAstrolabeLevel);

            // Reset e ricaricamento nell'ordine corretto (OrbitalStationManager -> DroneManager)
            osm.ResetAllForHardReset();
            dm.ResetAllForHardReset();
            Assert.AreEqual(0, dm.GetMaxActiveTheories());

            osm.LoadData(data);
            dm.LoadData(data);

            Assert.AreEqual(4, osm.GetPieceLevel("mod_astrolabe"));
            Assert.AreEqual(4, dm.GetMaxActiveTheories());
            Assert.AreEqual(4, dm.activeTheoryIDs.Count, "Tutte e 4 le teorie equipaggiate devono restare intatte al caricamento.");
        }
        finally
        {
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(DroneManager), prevDm);
            SetStaticInstance(typeof(StationBonuses), prevSb);

            Object.DestroyImmediate(goOsm);
            Object.DestroyImmediate(goDm);
            Object.DestroyImmediate(goSb);
        }
    }

    private static void SetStaticInstance(System.Type type, object value)
    {
        FieldInfo field = type.GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
        if (field != null) field.SetValue(null, value);
    }

    private static void InvokePrivateMethod(object target, string methodName, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, $"Metodo {methodName} non trovato su {target.GetType().Name}");
        method.Invoke(target, args);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field != null) field.SetValue(target, value);
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        return field != null ? (T)field.GetValue(target) : default;
    }
}
#endif
